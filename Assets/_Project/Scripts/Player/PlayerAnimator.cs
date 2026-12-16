using System.Collections.Generic;
using UnityEngine;

namespace HunterAwakening
{
    public enum PlayerPose { None, Rest, Lift, Meditate }

    /// <summary>
    /// Drives the Humanoid Animator from gameplay state. Gameplay owns timing: one-shot clips are time-scaled so their
    /// key frame (fist impact, take-off) lines up with the gameplay event instead of the other way round.
    /// </summary>
    public class PlayerAnimator : MonoBehaviour
    {
        enum State { Idle, Run, Sprint, Jump, Dodge, PunchLight, PunchHeavy, Block, HitReact, KnockedDown, SitIdle, Squat, Locomotion }

        static readonly int PaceParam = Animator.StringToHash("Pace");

        [SerializeField] Animator animator;
        [SerializeField] float crossFade = 0.15f;
        [SerializeField] float actionCrossFade = 0.06f;

        [Header("Locomotion: clip root speed at 1× (humanoid units, set by the scene builder)")]
        [SerializeField] float runClipSpeed = 5.58f;
        [SerializeField] float sprintClipSpeed = 5.05f;
        [SerializeField] float idleThreshold = 0.3f;

        [Header("Key moments (normalized clip time, measured from the Mixamo clips)")]
        [SerializeField] float lightImpact = 0.55f;
        [SerializeField] float lightEnd = 0.85f;
        [SerializeField] float heavyImpact = 0.32f;
        [SerializeField] float heavyEnd = 0.8f;
        [SerializeField] float jumpTakeoff = 0.33f;
        [SerializeField] float jumpLanding = 0.6f;
        [Tooltip("Run/Sprint cycle points of the widest stride (both feet off the ground): a running jump holds the nearest one.")]
        [SerializeField] float strideA = 0.2f;
        [SerializeField] float strideB = 0.72f;
        [Tooltip("Ground speed (m/s) above which a jump is a running leap instead of the standing tuck jump.")]
        [SerializeField] float runningJumpSpeed = 2.5f;
        [SerializeField] float blockHold = 0.35f;
        [SerializeField] float dodgeEnd = 0.85f;
        [Tooltip("The roll keeps playing this many times longer than the gameplay dodge, unless another action interrupts it.")]
        [SerializeField] float dodgeDurationScale = 2.2f;
        [SerializeField] float squatEnd = 0.85f;
        [Tooltip("Jajanken: the heavy punch is wound back to here and held, fist cocked, while the chant builds.")]
        [SerializeField] float rockHold = 0.24f;

        static readonly int[] Hashes = BuildHashes();

        readonly Dictionary<State, float> lengths = new Dictionary<State, float>();
        PlayerContext player;
        State state;
        bool hasState;
        float hitTimer, dodgeTimer, repTimer, repDuration = 1f, airTime;
        bool airborne;
        Vector3 lastPosition;
        float groundSpeed;
        /// <summary>0 idle, 1 running, 2 sprinting: drives the Locomotion blend tree (when the controller has it).</summary>
        float pace;
        bool hasLocomotion;
        ProceduralMotion procedural;

        public PlayerPose Pose { get; set; }
        /// <summary>The model's Humanoid Animator (for attaching props such as the barbell to bones).</summary>
        public Animator Animator => animator;

        /// <summary>Drives another model (a created Hunter's body). All bodies share the controller and clips.</summary>
        public void UseModel(Animator model)
        {
            if (model == null || model == animator) return;
            animator = model;
            animator.applyRootMotion = false;
            hasState = false;
            hasLocomotion = animator.HasState(0, Hashes[(int)State.Locomotion]);
            AttachProcedural();
        }

        static int[] BuildHashes()
        {
            var names = System.Enum.GetNames(typeof(State));
            var hashes = new int[names.Length];
            for (int i = 0; i < names.Length; i++) hashes[i] = Animator.StringToHash(names[i]);
            return hashes;
        }

        void Awake()
        {
            player = GetComponent<PlayerContext>();
            if (animator == null || animator.runtimeAnimatorController == null)
            {
                enabled = false;
                return;
            }
            foreach (var clip in animator.runtimeAnimatorController.animationClips)
                if (System.Enum.TryParse(clip.name, out State s)) lengths[s] = clip.length;
            animator.applyRootMotion = false;
            hasLocomotion = animator.HasState(0, Hashes[(int)State.Locomotion]);
            AttachProcedural();
        }

        /// <summary>The procedural layer (lean, look-at, foot placement) lives on the Animator's own object.</summary>
        void AttachProcedural()
        {
            if (procedural != null) procedural.enabled = false;
            procedural = animator.GetComponent<ProceduralMotion>();
            if (procedural == null) procedural = animator.gameObject.AddComponent<ProceduralMotion>();
            procedural.enabled = true;
            procedural.Bind(player != null ? player : GetComponent<PlayerContext>(), this);
            if (calm != null) calm.enabled = false;
            calm = animator.GetComponent<CalmPose>();
            if (calm == null) calm = animator.gameObject.AddComponent<CalmPose>();
            calm.enabled = true;
            calm.Bind(player != null ? player : GetComponent<PlayerContext>(), this);
        }

        CalmPose calm;

        /// <summary>Standing still in the idle clip (not posing, acting or moving).</summary>
        public bool IdleState => hasState && state == State.Idle && !airborne;

        /// <summary>The body is in plain locomotion (not attacking, dodging, posing…): the procedural layer may act fully.</summary>
        public bool InLocomotion => hasState && (state == State.Locomotion || state == State.Idle || state == State.Run || state == State.Sprint);
        public bool Airborne => airborne;
        public PlayerPose CurrentPose => Pose;

        void Start()
        {
            lastPosition = transform.position;
            // Knocked out, the Hunter falls as a ragdoll, thrown away from the nearest opponent; the pose comes back
            // when they're revived.
            Ragdoll.Attach(player.gameObject, () => player.Combat.IsDefeated, () => animator, () =>
            {
                EnemyController nearest = null;
                float best = float.MaxValue;
                foreach (var e in EnemyController.All)
                {
                    if (e == null) continue;
                    float d = (e.transform.position - transform.position).sqrMagnitude;
                    if (d < best) { best = d; nearest = e; }
                }
                Vector3 away = nearest != null ? transform.position - nearest.transform.position : -transform.forward;
                away.y = 0f;
                return (away.sqrMagnitude > 0.01f ? away.normalized : -transform.forward) * 3f + Vector3.up * 1.2f;
            }, false, this);
            player.Combat.HitTaken += OnHitTaken;
            player.Combat.AttackStarted += OnAttackStarted;
            player.Motor.Jumped += OnJumped;
            player.Motor.Dodged += OnDodged;
        }

        void OnDestroy()
        {
            if (player == null || player.Combat == null) return;
            player.Combat.HitTaken -= OnHitTaken;
            player.Combat.AttackStarted -= OnAttackStarted;
            player.Motor.Jumped -= OnJumped;
            player.Motor.Dodged -= OnDodged;
        }

        // ------------------------------------------------------------------ Gestures (Hatsu: nen.pose)

        /// <summary>The body moves a Hatsu can ask for, built from the clips the character already has.</summary>
        public enum Gesture { None, Thrust, Jab, Slam, Brace, Focus, Leap, Evade, Kneel }

        Gesture gesture;
        float gestureTimer, gestureDuration;

        /// <summary>
        /// Plays a gesture over <paramref name="seconds"/> (it overrides locomotion, not attacks, hits or dodges).
        /// Thrust and Jab punch through; Slam drops into a crouch with the palms down; Brace raises the guard and holds;
        /// Focus draws the fist back and holds it cocked; Leap is a tuck jump; Evade a sidestep; Kneel sits.
        /// </summary>
        public void PlayGesture(Gesture g, float seconds)
        {
            gesture = g;
            gestureDuration = gestureTimer = Mathf.Clamp(seconds, 0.2f, 4f);
            if (g == Gesture.None) { gestureTimer = 0f; return; }
            Enter(GestureState(g), 0f, true);
        }

        static State GestureState(Gesture g) => g switch
        {
            Gesture.Thrust or Gesture.Focus => State.PunchHeavy,
            Gesture.Jab => State.PunchLight,
            Gesture.Slam => State.Squat,
            Gesture.Brace => State.Block,
            Gesture.Leap => State.Jump,
            Gesture.Evade => State.Dodge,
            _ => State.SitIdle,
        };

        /// <summary>How far through its clip a gesture plays (then holds there until its time is up).</summary>
        float GestureEnd(Gesture g) => g switch
        {
            Gesture.Thrust => heavyEnd,
            Gesture.Jab => lightEnd,
            Gesture.Slam => 0.45f, // the bottom of the squat
            Gesture.Brace => blockHold,
            Gesture.Focus => rockHold,
            Gesture.Leap => jumpLanding,
            Gesture.Evade => dodgeEnd,
            _ => 1f,
        };

        /// <summary>Plays one squat rep over the given duration (lift drill).</summary>
        public void PlayRep(float duration)
        {
            repDuration = Mathf.Max(0.1f, duration);
            repTimer = repDuration;
            Enter(State.Squat, 0f, true);
        }

        // A chained follow-up replays its punch from the start (the same clip would otherwise just keep running).
        // Jajanken releases continue from the cocked fist instead.
        void OnAttackStarted(PlayerCombat.AttackSpec spec)
        {
            if (spec.technique == TechniqueId.Jajanken) return;
            Enter(spec.heavy ? State.PunchHeavy : State.PunchLight, 0f, true);
        }

        void OnHitTaken()
        {
            hitTimer = Length(State.HitReact) * 0.8f;
            StopHatsuMotion();
        }

        /// <summary>A flinch or a dodge cuts a Hatsu's own animation short.</summary>
        void StopHatsuMotion()
        {
            var motion = animator != null ? animator.GetComponent<HatsuMotion>() : null;
            if (motion != null) motion.Stop(0.08f);
        }

        /// <summary>A jump taken on the move: the run cycle holds its widest stride through the flight (a leap).</summary>
        bool runningJump;

        void OnJumped()
        {
            airborne = true;
            airTime = 0f;
            // The jump clip is a standing tuck jump (crouch, knees to the chest): from a run it reads wrong.
            runningJump = hasLocomotion && groundSpeed > runningJumpSpeed && state == State.Locomotion;
            if (!runningJump) Enter(State.Jump, jumpTakeoff, true);
        }

        void OnDodged()
        {
            dodgeTimer = player.Motor.DodgeDuration * dodgeDurationScale;
            Enter(State.Dodge, 0f, true);
            StopHatsuMotion();
        }

        void Update() => Step(Time.deltaTime);

        /// <summary>The frame time in use (Update's, or a tool stepping the animation by hand).</summary>
        float stepDt;

        /// <summary>One frame of animation decisions (Update; tools can step it by hand while frames are frozen).</summary>
        public void Step(float dt)
        {
            stepDt = dt;
            if (dt <= 0f) return;

            Vector3 delta = transform.position - lastPosition;
            lastPosition = transform.position;
            delta.y = 0f;
            groundSpeed = Mathf.Lerp(groundSpeed, delta.magnitude / dt, 1f - Mathf.Exp(-12f * dt));

            hitTimer -= dt;
            dodgeTimer -= dt;
            gestureTimer -= dt;
            repTimer -= dt;
            if (airborne)
            {
                airTime += dt;
                if (player.Motor.IsGrounded && airTime > 0.1f) airborne = runningJump = false;
            }

            State next = Decide(out float playback);
            Enter(next, next == State.Jump ? jumpTakeoff : 0f, false);
            animator.speed = playback;
        }

        State Decide(out float playback)
        {
            var combat = player.Combat;
            var motor = player.Motor;
            playback = 1f;

            if (combat.IsDefeated) return State.KnockedDown;

            switch (Pose)
            {
                case PlayerPose.Rest:
                case PlayerPose.Meditate:
                    return State.SitIdle;
                case PlayerPose.Lift:
                    // Between reps the clip is held on its standing frame.
                    playback = repTimer > 0f ? Length(State.Squat) * squatEnd / repDuration : 0f;
                    return State.Squat;
            }

            // Walking or running off cancels a standing gesture (a frozen punch sliding along reads as a glitch).
            if (gestureTimer > 0f && groundSpeed > 1.5f && gesture != Gesture.Leap && gesture != Gesture.Evade) gestureTimer = 0f;
            // Blocking, attacking, flinching and dodging all outrank a gesture (it resumes if time is left).
            if (gestureTimer > 0f && !combat.IsAttacking && !combat.IsBlocking && hitTimer <= 0f && !motor.IsDodging)
            {
                var gs = GestureState(gesture);
                if (gesture == Gesture.Kneel) return gs;
                var info = animator.GetCurrentAnimatorStateInfo(0);
                bool done = info.shortNameHash == Hashes[(int)gs] && info.normalizedTime >= GestureEnd(gesture);
                // Reach the gesture's key frame in the first ~60% of its time, then hold it.
                playback = done ? 0f : GestureEnd(gesture) * Length(gs) / Mathf.Max(0.12f, gestureDuration * 0.6f);
                return gs;
            }

            if (combat.IsChargingRock)
            {
                // Wind back over the first part of the chant, then hold; releasing snaps into the punch.
                var info = animator.GetCurrentAnimatorStateInfo(0);
                bool cocked = info.shortNameHash == Hashes[(int)State.PunchHeavy] && info.normalizedTime >= rockHold;
                playback = cocked ? 0f : rockHold * Length(State.PunchHeavy) / Mathf.Max(0.2f, combat.RockChargeTime * 0.4f);
                return State.PunchHeavy;
            }

            if (combat.IsAttacking)
            {
                bool heavy = combat.IsHeavyAttack;
                var attack = heavy ? State.PunchHeavy : State.PunchLight;
                float impact = heavy ? heavyImpact : lightImpact;
                float end = heavy ? heavyEnd : lightEnd;
                float length = Length(attack);
                playback = combat.CurrentPhase == PlayerCombat.Phase.Startup
                    ? impact * length / Mathf.Max(0.05f, combat.StartupDuration)
                    : (end - impact) * length / Mathf.Max(0.05f, combat.FollowThroughDuration);
                return attack;
            }

            if (hitTimer > 0f) return State.HitReact;

            if (motor.IsDodging || dodgeTimer > 0f)
            {
                playback = Length(State.Dodge) * dodgeEnd / Mathf.Max(0.05f, motor.DodgeDuration * dodgeDurationScale);
                return State.Dodge;
            }

            if (airborne && runningJump)
            {
                // Let the cycle run on to the nearest widest stride, then hold it until landing; the run carries on after.
                float phase = animator.GetCurrentAnimatorStateInfo(0).normalizedTime % 1f;
                bool atStride = Mathf.Abs(phase - strideA) < 0.03f || Mathf.Abs(phase - strideB) < 0.03f;
                playback = atStride ? 0f : 1.6f;
                return State.Locomotion;
            }
            if (airborne)
            {
                playback = (jumpLanding - jumpTakeoff) * Length(State.Jump) / Mathf.Max(0.2f, motor.ExpectedAirTime);
                return State.Jump;
            }

            if (combat.IsBlocking)
            {
                var info = animator.GetCurrentAnimatorStateInfo(0);
                bool raised = info.shortNameHash == Hashes[(int)State.Block] && info.normalizedTime >= blockHold;
                playback = raised ? 0f : 1f;
                return State.Block;
            }

            float scale = animator.humanScale * animator.transform.lossyScale.y;
            if (groundSpeed < idleThreshold) return State.Idle;

            if (hasLocomotion)
            {
                // Only Run (1) and Sprint (2) blend; standing still is its own clip, faded to as before. Blending the
                // idle fighting stance into the run by speed left the guard half-raised whenever speed and clip disagreed.
                float target = motor.IsSprinting ? 2f : 1f;
                pace = Mathf.Clamp(Mathf.Lerp(Mathf.Max(pace, 1f), target, 1f - Mathf.Exp(-6f * stepDt)), 1f, 2f);
                animator.SetFloat(PaceParam, pace);
                // Play the blend at the speed the feet need: the clips' own root speeds, mixed like the blend.
                float clipSpeed = Mathf.Lerp(runClipSpeed, sprintClipSpeed, pace - 1f);
                playback = Mathf.Clamp(groundSpeed / (clipSpeed * scale), 0.6f, 2.4f);
                return State.Locomotion;
            }

            if (motor.IsSprinting)
            {
                playback = Mathf.Clamp(groundSpeed / (sprintClipSpeed * scale), 0.6f, 2.4f);
                return State.Sprint;
            }
            playback = Mathf.Clamp(groundSpeed / (runClipSpeed * scale), 0.4f, 2f);
            return State.Run;
        }

        void Enter(State next, float normalizedStart, bool restart)
        {
            if (hasState && next == state && !restart) return;
            int hash = Hashes[(int)next];
            if (hasState && next == state) animator.Play(hash, 0, normalizedStart);
            else animator.CrossFadeInFixedTime(hash, IsAction(next) ? actionCrossFade : crossFade, 0, normalizedStart * Length(next));
            state = next;
            hasState = true;
        }

        static bool IsAction(State s) => s == State.PunchLight || s == State.PunchHeavy || s == State.Dodge
                                         || s == State.HitReact || s == State.Jump || s == State.Block;

        float Length(State s) => lengths.TryGetValue(s, out float l) && l > 0f ? l : 1f;
    }
}
