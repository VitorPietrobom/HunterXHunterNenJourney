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
        }

        /// <summary>The body is in plain locomotion (not attacking, dodging, posing…): the procedural layer may act fully.</summary>
        public bool InLocomotion => hasState && (state == State.Locomotion || state == State.Idle || state == State.Run || state == State.Sprint);
        public bool Airborne => airborne;
        public PlayerPose CurrentPose => Pose;

        void Start()
        {
            lastPosition = transform.position;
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

        void OnHitTaken() => hitTimer = Length(State.HitReact) * 0.8f;

        void OnJumped()
        {
            airborne = true;
            airTime = 0f;
            Enter(State.Jump, jumpTakeoff, true);
        }

        void OnDodged()
        {
            dodgeTimer = player.Motor.DodgeDuration * dodgeDurationScale;
            Enter(State.Dodge, 0f, true);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            Vector3 delta = transform.position - lastPosition;
            lastPosition = transform.position;
            delta.y = 0f;
            groundSpeed = Mathf.Lerp(groundSpeed, delta.magnitude / dt, 1f - Mathf.Exp(-12f * dt));

            hitTimer -= dt;
            dodgeTimer -= dt;
            repTimer -= dt;
            if (airborne)
            {
                airTime += dt;
                if (player.Motor.IsGrounded && airTime > 0.1f) airborne = false;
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
            if (hasLocomotion)
            {
                // Pace: 0 standing, 1 at running speed, 2 at sprinting speed — blended, so speed changes never cut.
                var p = GameSession.Instance.Progression;
                double speedStat = p.GetAttribute(AttributeId.Speed);
                float run = Mathf.Max(0.5f, StatEffects.RunSpeed(speedStat) * p.Fatigue.PerformanceMultiplier);
                float sprint = Mathf.Max(run + 0.5f, StatEffects.SprintSpeed(speedStat) * p.Fatigue.PerformanceMultiplier);
                float target = groundSpeed < idleThreshold ? 0f
                    : groundSpeed <= run ? groundSpeed / run
                    : 1f + Mathf.Clamp01((groundSpeed - run) / (sprint - run));
                if (motor.IsSprinting) target = Mathf.Max(target, 1.2f); // leaning into the sprint from its first step
                pace = Mathf.Lerp(pace, target, 1f - Mathf.Exp(-8f * Time.deltaTime));
                animator.SetFloat(PaceParam, pace);
                // Play the blend at the speed the feet need: the clips' own root speeds, mixed like the blend.
                float clipSpeed = pace <= 1f ? runClipSpeed : Mathf.Lerp(runClipSpeed, sprintClipSpeed, pace - 1f);
                playback = pace < 0.2f ? 1f : Mathf.Clamp(groundSpeed / (clipSpeed * scale), 0.6f, 2.4f);
                return State.Locomotion;
            }

            if (groundSpeed < idleThreshold) return State.Idle;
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
