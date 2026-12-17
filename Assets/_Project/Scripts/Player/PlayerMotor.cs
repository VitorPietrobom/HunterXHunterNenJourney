using System;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>Third-person CharacterController movement. Speeds come from attributes via StatEffects.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMotor : MonoBehaviour
    {
        [SerializeField] Transform cameraTransform;
        [SerializeField] float gravity = -22f;
        [SerializeField] float turnSpeed = 14f;
        [SerializeField] float jumpStaminaCost = 6f;

        [Header("Feel")]
        [Tooltip("How fast you reach running speed, and how fast you stop (m/s²).")]
        [SerializeField] float groundAccel = 48f, groundDecel = 60f, airAccel = 10f;
        [Tooltip("How fast the direction of travel swings round (radians/s) on the ground and in the air.")]
        [SerializeField] float groundTurnRate = 13f, airTurnRate = 3.5f;
        [Tooltip("A jump still works this long after running off an edge.")]
        [SerializeField] float coyoteTime = 0.12f;
        [Tooltip("A jump pressed this long before landing happens on landing.")]
        [SerializeField] float jumpBuffer = 0.14f;
        [Tooltip("Stay on the ground over bumps and down slopes instead of hopping off them.")]
        [SerializeField] float groundSnap = 0.45f;

        [Header("Dodge")]
        [SerializeField] float dodgeDuration = 0.32f;
        [SerializeField] float dodgeSpeedMultiplier = 2.4f;
        [SerializeField] float dodgeStaminaCost = 18f;
        [SerializeField] float dodgeCooldown = 0.15f;
        [SerializeField] float iFrameStart = 0.03f;
        [SerializeField] float iFrameEnd = 0.2f;

        CharacterController controller;
        HatsuRuntime hatsu;
        InputReader input;
        PlayerVitals vitals;
        PlayerCombat combat;
        AuraController aura;
        float verticalVelocity;
        float dodgeTimer;
        float dodgeCooldownTimer;
        Vector3 dodgeDirection;
        Vector3 planarVelocity;
        float lastGroundedTime = -1f, jumpPressedTime = -1f, airTime, fallSpeed;
        bool wasGrounded = true;

        public bool Locked { get; private set; }
        public bool IsSprinting { get; private set; }
        public bool IsWalking { get; private set; }
        public const float WalkSpeed = 1.6f;
        public bool IsMoving { get; private set; }
        public bool IsGrounded => controller.isGrounded;
        public bool IsDodging => dodgeTimer > 0f;
        public float MoveMultiplier { get; set; } = 1f;

        public bool IsInvulnerable
        {
            get
            {
                if (!IsDodging) return false;
                float elapsed = dodgeDuration - dodgeTimer;
                return elapsed >= iFrameStart && elapsed <= IFrameEnd;
            }
        }

        public Vector3 FeetPosition => transform.position + controller.center - Vector3.up * (controller.height * 0.5f);
        public float DodgeDuration => dodgeDuration;

        /// <summary>Time from take-off to landing on flat ground for the current jump height.</summary>
        public float ExpectedAirTime => 2f * Mathf.Sqrt(2f * StatEffects.JumpHeight(GameSession.Instance.Progression.GetAttribute(AttributeId.Mobility)) / -gravity);

        public event Action Dodged;
        public event Action Jumped;
        /// <summary>Touched down after a real fall; the argument is the downward speed at impact (m/s).</summary>
        public event Action<float> Landed;

        /// <summary>Current ground-plane velocity (m/s).</summary>
        public Vector3 PlanarVelocity => planarVelocity;

        Vector3 shove;

        /// <summary>Throws the body along the ground (a slam's shock, a throw, a roar); it slides to a stop.</summary>
        public void Shove(Vector3 velocity)
        {
            velocity.y = 0f;
            shove = Vector3.ClampMagnitude(shove + velocity, 18f);
        }

        float IFrameEnd
        {
            get
            {
                var p = GameSession.Instance.Progression;
                float bonus = StatEffects.DodgeWindowBonus(p.GetAttribute(AttributeId.Coordination));
                if (p.HasMastery(TechniqueId.Dodge, MasteryMilestones.DodgeLongIFrames)) bonus += 0.06f;
                if (aura != null) bonus += aura.DodgeWindowBonus;
                return iFrameEnd + bonus;
            }
        }

        void Awake()
        {
            hatsu = GetComponent<HatsuRuntime>();
            controller = GetComponent<CharacterController>();
            input = GetComponent<InputReader>();
            vitals = GetComponent<PlayerVitals>();
            combat = GetComponent<PlayerCombat>();
            aura = GetComponent<AuraController>();
            if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
        }

        public void SetLocked(bool locked)
        {
            Locked = locked;
            if (locked) dodgeTimer = 0f;
        }

        void Update()
        {
            var session = GameSession.Instance;
            var p = session.Progression;
            float dt = Time.deltaTime;
            bool blocked = Locked || session.InputBlocked || (combat != null && combat.IsDefeated);

            Vector2 raw = blocked ? Vector2.zero : input.Move;
            Vector3 direction = CameraRelative(raw);
            IsMoving = direction.sqrMagnitude > 0.01f;

            double speedStat = p.GetAttribute(AttributeId.Speed);
            double endurance = p.GetAttribute(AttributeId.Endurance);
            float performance = Gear.SpeedMultiplier(p) * p.Fatigue.PerformanceMultiplier * (aura != null ? aura.SpeedMultiplier : 1f) * (hatsu != null ? hatsu.SpeedMultiplier : 1f) * p.StrainPenalty(BodyArea.Lower);

            bool wantsSprint = input.SprintHeld && IsMoving && !blocked && !vitals.IsExhausted
                               && (combat == null || (!combat.IsBlocking && !combat.IsAttacking));
            IsSprinting = wantsSprint && vitals.Stamina > 0f;
            if (IsSprinting)
            {
                float sprintCost = StatEffects.SprintStaminaCost(endurance) * (p.HasBreakthrough(Breakthroughs.TenInMotion) ? 0.8f : 1f);
                vitals.Drain(sprintCost * dt);
                p.AddExertion(0.25f * dt);
            }

            float speed = (IsSprinting ? StatEffects.SprintSpeed(speedStat) : StatEffects.RunSpeed(speedStat)) * performance * MoveMultiplier;
            // Walking (held key, or a half-pushed stick) is slow and quiet.
            IsWalking = !IsSprinting && IsMoving && (input.WalkHeld || raw.magnitude < 0.5f);
            if (IsWalking) speed = Mathf.Min(speed, WalkSpeed);
            Vector3 wanted = direction * speed;
            bool grounded = controller.isGrounded;
            if (grounded) lastGroundedTime = Time.time;

            // Speed builds and bleeds off instead of snapping; the heading swings round quickly, and a hard reversal
            // on the ground skids (loses most of the speed) rather than pivoting on the spot.
            float current = planarVelocity.magnitude;
            float targetSpeed = wanted.magnitude;
            Vector3 heading = current > 0.05f ? planarVelocity / current : (targetSpeed > 0.01f ? wanted / targetSpeed : transform.forward);
            if (targetSpeed > 0.01f)
            {
                Vector3 want = wanted / targetSpeed;
                if (grounded && current > 2f && Vector3.Dot(heading, want) < -0.6f) current *= 0.35f;
                heading = Vector3.RotateTowards(heading, want, (grounded ? groundTurnRate : airTurnRate) * dt, 0f);
            }
            float rate = grounded ? (targetSpeed > current ? groundAccel : groundDecel) : airAccel;
            current = Mathf.MoveTowards(current, targetSpeed, rate * dt);
            planarVelocity = heading * current;
            Vector3 horizontal = planarVelocity + shove;
            shove = Vector3.MoveTowards(shove, Vector3.zero, 16f * dt);

            dodgeCooldownTimer -= dt;
            if (!blocked && input.DodgePressed && !IsDodging && dodgeCooldownTimer <= 0f && controller.isGrounded
                && (combat == null || combat.CanDodge))
            {
                float cost = dodgeStaminaCost * (p.HasMastery(TechniqueId.Footwork, MasteryMilestones.FootworkCheapDodge) ? 0.7f : 1f);
                if (vitals.TrySpend(cost))
                {
                    dodgeDirection = IsMoving ? direction.normalized : -transform.forward;
                    dodgeTimer = dodgeDuration;
                    ImpactEffects.Dodge();
                    Dodged?.Invoke();
                }
            }

            if (IsDodging)
            {
                dodgeTimer -= dt;
                if (dodgeTimer <= 0f) dodgeCooldownTimer = dodgeCooldown;
                horizontal = dodgeDirection * StatEffects.RunSpeed(speedStat) * dodgeSpeedMultiplier * performance;
                // Come out of the roll still moving (at running pace at most), not from a standstill.
                planarVelocity = dodgeDirection * Mathf.Min(horizontal.magnitude, StatEffects.RunSpeed(speedStat) * performance);
            }

            if (grounded && verticalVelocity < 0f) verticalVelocity = -2f;
            if (!blocked && input.JumpPressed) jumpPressedTime = Time.time;
            bool jumped = false;
            bool canLeave = grounded || (Time.time - lastGroundedTime <= coyoteTime && verticalVelocity <= 0f);
            if (!blocked && Time.time - jumpPressedTime <= jumpBuffer && canLeave && !IsDodging && (combat == null || !combat.IsChargingRock)
                && vitals.TrySpend(jumpStaminaCost))
            {
                verticalVelocity = Mathf.Sqrt(2f * StatEffects.JumpHeight(p.GetAttribute(AttributeId.Mobility)) * -gravity);
                jumpPressedTime = lastGroundedTime = -1f;
                jumped = true;
                Jumped?.Invoke();
            }
            verticalVelocity += gravity * dt;

            controller.Move((horizontal + Vector3.up * verticalVelocity) * dt);

            // Running over a crest or down a slope: hold the ground instead of sailing off it for a moment.
            if (wasGrounded && !controller.isGrounded && !jumped && verticalVelocity <= 0f
                && Physics.Raycast(FeetPosition + Vector3.up * 0.1f, Vector3.down, out var below, groundSnap + 0.1f, ~0, QueryTriggerInteraction.Ignore))
                controller.Move(Vector3.down * (below.distance - 0.1f + 0.02f));

            bool nowGrounded = controller.isGrounded;
            if (!nowGrounded)
            {
                airTime += dt;
                fallSpeed = Mathf.Max(0f, -verticalVelocity);
            }
            else
            {
                if (!wasGrounded && airTime > 0.2f) Landed?.Invoke(fallSpeed);
                airTime = 0f;
            }
            wasGrounded = nowGrounded;

            var lockTarget = combat != null ? combat.LockTarget : null;
            if (lockTarget != null && !IsDodging && !combat.IsAttacking)
            {
                // Locked on: keep facing the opponent and strafe around them.
                Vector3 to = lockTarget.transform.position - transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to, Vector3.up), 1f - Mathf.Exp(-turnSpeed * dt));
            }
            else if (IsMoving && !IsDodging && (combat == null || !combat.IsAttacking))
            {
                var target = Quaternion.LookRotation(direction, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, target, 1f - Mathf.Exp(-turnSpeed * dt));
            }
        }

        Vector3 CameraRelative(Vector2 raw)
        {
            if (raw.sqrMagnitude < 0.0001f) return Vector3.zero;
            Vector3 forward = cameraTransform != null ? cameraTransform.forward : Vector3.forward;
            Vector3 right = cameraTransform != null ? cameraTransform.right : Vector3.right;
            forward.y = 0f;
            right.y = 0f;
            Vector3 dir = forward.normalized * raw.y + right.normalized * raw.x;
            return Vector3.ClampMagnitude(dir, 1f);
        }

        public void FaceTowards(Vector3 worldPosition)
        {
            Vector3 to = worldPosition - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(to, Vector3.up);
        }

        public void Teleport(Vector3 position, float yaw)
        {
            controller.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            controller.enabled = true;
            verticalVelocity = 0f;
            planarVelocity = Vector3.zero;
            airTime = 0f;
            wasGrounded = true;
        }
    }
}
