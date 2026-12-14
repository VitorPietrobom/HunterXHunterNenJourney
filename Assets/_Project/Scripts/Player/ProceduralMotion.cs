using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Secondary motion layered over the player's animation clips, so the body reacts to what is happening instead of
    /// playing canned loops (it sits on the Animator's own object; PlayerAnimator adds it):
    /// <list type="bullet">
    /// <item><b>Look-at</b> (IK pass): head and eyes follow the lock-on target, an opponent winding up, or someone
    /// nearby to talk to.</item>
    /// <item><b>Foot placement</b> (IK pass): planted feet sit on the real ground and tilt with it; the hips drop to
    /// let the lower foot reach on slopes.</item>
    /// <item><b>Lean</b>: the spine banks into turns and tips with acceleration and braking.</item>
    /// <item><b>Landing dip and flinch</b>: the body absorbs a landing and recoils from a hit, on top of the clips.</item>
    /// <item><b>Breathing</b>: the chest rises and falls, harder when stamina is low.</item>
    /// </list>
    /// Everything is weighted down during actions (punches, dodges, poses) so the clips keep their shape.
    /// </summary>
    [DefaultExecutionOrder(200)] // after the animator-driving scripts
    public class ProceduralMotion : MonoBehaviour
    {
        [Header("Look-at")]
        [SerializeField] float lookRange = 10f;
        [SerializeField] float talkRange = 4.5f;

        [Header("Feet")]
        [SerializeField] float footRay = 0.7f;
        [SerializeField] float maxHipDrop = 0.35f;

        [Header("Lean")]
        [SerializeField] float maxBank = 8f;
        [SerializeField] float maxPitch = 5f;

        Animator animator;
        PlayerContext player;
        PlayerAnimator driver;
        Transform spine, chest, hips;

        float lookWeight;
        Vector3 lookPoint;
        float hipOffset;
        float bank, tilt;
        Vector3 lastVelocity, lastPosition;
        float lastYaw;
        float dip, airTime, feetWeight, yawRateSmoothed;
        Vector3 smoothVelocity, smoothAccel;
        float flinch;
        bool wasAirborne;
        float breathPhase;
        Mentor mentor;
        int groundMask;

        public void Bind(PlayerContext context, PlayerAnimator owner)
        {
            player = context;
            driver = owner;
        }

        void Awake()
        {
            animator = GetComponent<Animator>();
            if (animator == null || !animator.isHuman)
            {
                enabled = false;
                return;
            }
            spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            if (chest == null) chest = spine;
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            // Feet stand on the world, not on characters, triggers or aura.
            groundMask = ~(1 << 2); // everything but Ignore Raycast
        }

        void Start()
        {
            lastPosition = transform.position;
            lastYaw = transform.eulerAngles.y;
            mentor = FindAnyObjectByType<Mentor>();
            if (player != null && player.Combat != null) player.Combat.HitTaken += OnHit;
        }

        /// <summary>Frame time for the next pass (0 = the engine's): tools stepping the animation by hand set it.</summary>
        public float OverrideDeltaTime { get; set; }
        float Dt => OverrideDeltaTime > 0f ? OverrideDeltaTime : Time.deltaTime;

        void OnDestroy()
        {
            if (player != null && player.Combat != null) player.Combat.HitTaken -= OnHit;
        }

        void OnHit() => flinch = 1f;

        /// <summary>1 in plain locomotion, low during actions, 0 when knocked down, posing or on the title screen.</summary>
        float Freedom()
        {
            if (player == null || driver == null) return 0f;
            if (player.Combat.IsDefeated || driver.Pose != PlayerPose.None) return 0f;
            if (GameSession.Instance != null && (GameSession.Instance.TitleOpen || GameSession.Instance.IsResting)) return 0f;
            return driver.InLocomotion ? 1f : 0.35f;
        }

        // ------------------------------------------------------------------ Look-at and feet (IK pass)

        void OnAnimatorIK(int layer)
        {
            if (player == null) return;
            float dt = Dt;
            float freedom = Freedom();

            // Look-at.
            bool has = FindLookTarget(out var target);
            float wanted = has ? freedom : 0f;
            lookWeight = Mathf.MoveTowards(lookWeight, wanted, 3f * dt);
            if (has) lookPoint = lookWeight < 0.05f ? target : Vector3.Lerp(lookPoint, target, 1f - Mathf.Exp(-10f * dt));
            if (lookWeight > 0.001f)
            {
                animator.SetLookAtWeight(lookWeight, 0.12f, 0.6f, 1f, 0.55f);
                animator.SetLookAtPosition(lookPoint);
            }
            else animator.SetLookAtWeight(0f);

            // Feet on the ground — only when standing (nearly) still: mid-stride, the clip's own feet look better than
            // feet pulled to the ground. Faded in and out so a landing or a first step never snaps the legs.
            bool grounded = player.Motor.IsGrounded && !driver.Airborne && !player.Motor.IsDodging;
            float feetTarget = grounded && SpeedNow() < 1f ? freedom : 0f;
            feetWeight = Mathf.MoveTowards(feetWeight, feetTarget, 3f * dt);
            float feet = feetWeight;
            float dropL = PlaceFoot(AvatarIKGoal.LeftFoot, feet);
            float dropR = PlaceFoot(AvatarIKGoal.RightFoot, feet);
            // The hips sink by the lower foot's reach (never rise), plus the landing dip.
            float hipTarget = Mathf.Clamp(Mathf.Min(dropL, dropR, 0f), -maxHipDrop, 0f) * feet;
            hipOffset = Mathf.Lerp(hipOffset, hipTarget, 1f - Mathf.Exp(-10f * dt));
            animator.bodyPosition += Vector3.up * (hipOffset - dip);
        }

        /// <summary>Puts a foot on the ground below it. Returns how far the ground is below where the clip put it (negative = lower).</summary>
        float PlaceFoot(AvatarIKGoal goal, float weight)
        {
            if (weight <= 0.001f)
            {
                animator.SetIKPositionWeight(goal, 0f);
                animator.SetIKRotationWeight(goal, 0f);
                return 0f;
            }
            Vector3 foot = animator.GetIKPosition(goal);
            Quaternion rotation = animator.GetIKRotation(goal);
            float sole = goal == AvatarIKGoal.LeftFoot ? animator.leftFeetBottomHeight : animator.rightFeetBottomHeight;
            // How lifted this foot is in the clip: a raised foot (mid-stride) is left alone.
            float lift = (foot.y - sole) - transform.position.y;
            float planted = 1f - Mathf.Clamp01(lift / 0.18f);
            Vector3 origin = foot + Vector3.up * footRay;
            if (!GroundBelow(origin, footRay * 2f, out var hit))
            {
                animator.SetIKPositionWeight(goal, 0f);
                animator.SetIKRotationWeight(goal, 0f);
                return 0f;
            }
            float drop = hit.point.y - transform.position.y; // where the ground is, against where the body stands
            Vector3 placed = new Vector3(foot.x, hit.point.y + sole + Mathf.Max(0f, lift), foot.z);
            Quaternion tilted = Quaternion.FromToRotation(Vector3.up, hit.normal) * rotation;
            float w = weight * Mathf.Lerp(0.4f, 1f, planted);
            animator.SetIKPositionWeight(goal, w);
            animator.SetIKRotationWeight(goal, w * planted);
            animator.SetIKPosition(goal, placed);
            animator.SetIKRotation(goal, tilted);
            return drop;
        }

        bool GroundBelow(Vector3 origin, float distance, out RaycastHit ground)
        {
            ground = default;
            var hits = Physics.RaycastAll(origin, Vector3.down, distance, groundMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            foreach (var h in hits)
            {
                if (h.collider is CharacterController || h.distance >= best) continue;
                best = h.distance;
                ground = h;
            }
            return best < float.MaxValue;
        }

        bool FindLookTarget(out Vector3 point)
        {
            point = default;
            var combat = player.Combat;
            if (combat.LockTarget != null && combat.LockTarget.IsTargetable)
            {
                point = Head(combat.LockTarget.transform, combat.LockTarget.GetComponent<CharacterController>());
                return true;
            }
            // The most urgent opponent: one winding up an attack beats one that's merely close.
            EnemyController best = null;
            float bestScore = float.MaxValue;
            foreach (var e in EnemyController.All)
            {
                if (e == null || !e.IsTargetable) continue;
                float d = Vector3.Distance(e.transform.position, transform.position);
                if (d > lookRange) continue;
                if (!e.IsActive && d > lookRange * 0.6f) continue;
                float score = d - (e.IsTelegraphing ? 6f : 0f) - (e.IsActive ? 2f : 0f);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = e;
                }
            }
            if (best != null && InFront(best.transform.position, 110f))
            {
                point = Head(best.transform, best.GetComponent<CharacterController>());
                return true;
            }
            // Someone to talk to.
            if (mentor != null && Vector3.Distance(mentor.transform.position, transform.position) < talkRange && InFront(mentor.transform.position, 100f))
            {
                point = mentor.transform.position + Vector3.up * 1.6f;
                return true;
            }
            return false;
        }

        bool InFront(Vector3 at, float maxAngle)
        {
            Vector3 to = at - transform.position;
            to.y = 0f;
            return to.sqrMagnitude > 0.01f && Vector3.Angle(transform.forward, to) < maxAngle;
        }

        static Vector3 Head(Transform t, CharacterController body) =>
            t.position + Vector3.up * (body != null ? body.height * 0.9f : 1.6f);

        float SpeedNow()
        {
            Vector3 v = lastVelocity;
            v.y = 0f;
            return v.magnitude;
        }

        // ------------------------------------------------------------------ Lean, dip, flinch, breathing (bones)

        void LateUpdate()
        {
            if (player == null || driver == null) return;
            float dt = Dt;
            if (dt <= 0f) return;
            float freedom = Freedom();

            // Motion in the body's own frame. Keyboard movement starts, stops and turns instantly, so the raw numbers
            // spike; everything is smoothed before it moves the spine, or each key press would jerk it.
            Vector3 velocity = (transform.position - lastPosition) / dt;
            lastPosition = transform.position;
            velocity.y = 0f;
            if (velocity.sqrMagnitude > 2500f) velocity = smoothVelocity; // a teleport, not a sprint
            Vector3 previous = smoothVelocity;
            smoothVelocity = Vector3.Lerp(smoothVelocity, velocity, 1f - Mathf.Exp(-6f * dt));
            smoothAccel = Vector3.Lerp(smoothAccel, (smoothVelocity - previous) / dt, 1f - Mathf.Exp(-6f * dt));
            lastVelocity = smoothVelocity;
            float yaw = transform.eulerAngles.y;
            yawRateSmoothed = Mathf.Lerp(yawRateSmoothed, Mathf.Clamp(Mathf.DeltaAngle(lastYaw, yaw) / dt, -540f, 540f), 1f - Mathf.Exp(-6f * dt));
            lastYaw = yaw;
            float speed = smoothVelocity.magnitude;
            float forwardAccel = Vector3.Dot(smoothAccel, transform.forward);

            // Bank into the turn (more the faster you go), tip forward when speeding up and back when braking.
            // Only on the ground: in the air the jump clip owns the body.
            bool airborne = driver.Airborne;
            float lean = airborne ? 0f : freedom;
            float bankTarget = Mathf.Clamp(-yawRateSmoothed * speed * 0.004f, -maxBank, maxBank) * lean;
            float tiltTarget = Mathf.Clamp(forwardAccel * 0.15f + speed * 0.12f, -maxPitch * 0.6f, maxPitch) * lean;
            bank = Mathf.Lerp(bank, bankTarget, 1f - Mathf.Exp(-5f * dt));
            tilt = Mathf.Lerp(tilt, tiltTarget, 1f - Mathf.Exp(-4f * dt));

            // Landing: the hips give a little (more after a longer fall) and settle back, without bouncing.
            if (airborne) airTime += dt;
            else if (wasAirborne) dip = Mathf.Min(0.09f, 0.03f + 0.06f * airTime);
            if (!airborne) airTime = 0f;
            wasAirborne = airborne;
            dip = Mathf.Lerp(dip, 0f, 1f - Mathf.Exp(-7f * dt));

            flinch = Mathf.MoveTowards(flinch, 0f, 4f * dt);
            float flinchAngle = -10f * flinch * flinch; // a sharp recoil backwards

            if (spine != null)
            {
                Vector3 right = transform.right, forward = transform.forward;
                spine.rotation = Quaternion.AngleAxis(bank * 0.6f, forward) * Quaternion.AngleAxis((tilt + flinchAngle) * 0.6f, right) * spine.rotation;
                if (chest != null && chest != spine)
                    chest.rotation = Quaternion.AngleAxis(bank * 0.4f, forward) * Quaternion.AngleAxis((tilt + flinchAngle) * 0.4f, right) * chest.rotation;
            }

            // Breathing: faster and deeper when winded, only while standing still-ish.
            if (chest != null && freedom > 0f)
            {
                float stamina = player.Vitals.Fraction;
                float winded = 1f - Mathf.Clamp01(stamina);
                breathPhase += dt * Mathf.Lerp(1.6f, 4.2f, winded);
                float still = 1f - Mathf.Clamp01(speed / 2f);
                float amount = Mathf.Lerp(1.2f, 4f, winded) * still * freedom;
                chest.rotation = Quaternion.AngleAxis(-Mathf.Sin(breathPhase) * amount, transform.right) * chest.rotation;
            }
        }
    }
}
