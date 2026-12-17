using System;
using System.Collections.Generic;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Sparring rival with fixed stats (never scaled to the player). One readable telegraphed attack, a guard that
    /// adapts to repeated player patterns it can *see*, and a punishable recovery window.
    /// </summary>
    [RequireComponent(typeof(CharacterController), typeof(Health))]
    public class EnemyController : MonoBehaviour
    {
        public static readonly List<EnemyController> All = new List<EnemyController>();

        enum State { Inactive, Chase, Telegraph, Recovery, Stagger, Guard, Defeated }

        [Header("Fixed stats — never scaled to the player")]
        [SerializeField] string displayName = "Sparring Rival";
        [SerializeField] float maxHealth = 240f;
        [SerializeField] float moveSpeed = 3.4f;
        [SerializeField] float attackDamage = 24f;
        [SerializeField] float attackRange = 2.1f;
        [SerializeField] float telegraphTime = 0.8f;
        [SerializeField] float recoveryTime = 1.0f;
        [SerializeField] float attackCooldown = 1.1f;
        [SerializeField] float telegraphTurnSpeed = 90f;
        [SerializeField] float damageReduction = 0.1f;
        [SerializeField] float radius = 0.5f;
        [Tooltip("Ren output (aura/s) this opponent can face without hesitating.")]
        [SerializeField] float presence = 16f;
        [SerializeField] float ambushStagger = 1.2f;
        [Header("Attack patterns")]
        [Tooltip("Strikes per flurry (follow-ups wind up much faster).")]
        [SerializeField] int chain = 1;
        [Tooltip("Chance an attack is an unblockable power strike.")]
        [SerializeField, Range(0f, 1f)] float powerChance;
        [Tooltip("Keeps its distance and throws stones.")]
        [SerializeField] bool ranged;
        [SerializeField] float preferredRange = 7f;

        [Header("Guard & adaptation")]
        [SerializeField] float baseGuardChance = 0.2f;
        [SerializeField] float adaptationGuardBonus = 0.55f;
        [SerializeField] int adaptationThreshold = 3;
        [SerializeField] int patternMemory = 6;
        [SerializeField] float lightGuardMultiplier = 0.15f;
        [SerializeField] float guardBreakMultiplier = 0.6f;
        [SerializeField] float guardBreakStagger = 0.9f;

        [Header("Visuals")]
        [SerializeField] Renderer bodyRenderer;
        [SerializeField] GameObject guardVisual;
        [Tooltip("Coloured light cue for telegraph / opening / guard (works with textured models, unlike body tint).")]
        [SerializeField] Light cueLight;
        [Tooltip("Rotate the body flat on defeat. Off when an animated model plays its own knockdown.")]
        [SerializeField] bool tipOverOnDefeat = true;
        [SerializeField] Color guardColor = new Color(0.3f, 0.55f, 1f);
        [SerializeField] Color baseColor = new Color(0.75f, 0.3f, 0.3f);
        [SerializeField] Color telegraphColor = new Color(1f, 0.1f, 0.05f);
        [SerializeField] Color vulnerableColor = new Color(0.95f, 0.85f, 0.3f);

        readonly Queue<TechniqueId> recentPlayerAttacks = new Queue<TechniqueId>();
        CharacterController controller;
        Health health;
        PlayerCombat player;
        AuraController playerAura;
        bool intimidationAnnounced;
        Material material;
        State state = State.Inactive;
        float stateTimer;
        float cooldown;
        float verticalVelocity;
        float flashTimer;
        Vector3 knockback;
        Vector3 spawnPosition;
        Quaternion spawnRotation;
        // The wind-up in progress: its length, whether it's a power strike, a flurry follow-up, and strikes still to come.
        float telegraphLength;
        bool power, followUp;
        int chainLeft;

        // ------------------------------------------------------------------ Moves (EnemyMoves)
        EnemyMove[] moves = { EnemyMove.Strike };
        EnemyMove move;
        readonly Dictionary<EnemyMove, float> moveReadyAt = new Dictionary<EnemyMove, float>();
        DangerZone zone;
        Vector3 slamPoint, slamFrom, lungeDir;
        float lungeLength;
        bool leapt;
        float flareUntil, kenUntil;
        bool boss;
        int phase = 1;
        string tierId = "";
        float circleSign = 1f;

        const float SlamRadius = 2.6f;

        /// <summary>The move being wound up (or the last one).</summary>
        public EnemyMove CurrentMove => move;
        /// <summary>What to call the wind-up in progress, over the opponent's head.</summary>
        public string MoveLabel => EnemyMoves.Label(move, power);
        /// <summary>Winding up something for itself (Ren, Ken), not an attack: nothing to dodge.</summary>
        public bool IsGathering => state == State.Telegraph && (move == EnemyMove.Flare || move == EnemyMove.Ken);
        /// <summary>Its aura erupted in Ren: harder, faster blows for a while.</summary>
        public bool IsFlaring => Time.time < flareUntil;
        /// <summary>Its aura is hardened in Ken: blows barely land until a Ren heavy breaks it.</summary>
        public bool KenUp => Time.time < kenUntil;
        /// <summary>A boss fighter: it turns to a new phase at 60% and 25% health.</summary>
        public bool IsBoss => boss;

        SkinnedMeshRenderer[] skins;
        float labelHeight = -1f;

        /// <summary>
        /// How high above its feet the foe's name sits: just over the top of its body, so a child-sized fighter's
        /// label doesn't float a head above them and a big beast's isn't buried in its chest. Smoothed (the pose moves).
        /// </summary>
        public float LabelHeight
        {
            get
            {
                skins ??= GetComponentsInChildren<SkinnedMeshRenderer>(true);
                float top = float.MinValue;
                foreach (var s in skins)
                    if (s != null && s.enabled && s.gameObject.activeInHierarchy) top = Mathf.Max(top, s.bounds.max.y);
                float want = top > float.MinValue ? Mathf.Clamp(top - transform.position.y + 0.25f, 1.0f, 5f) : 1.6f;
                labelHeight = labelHeight < 0f ? want : Mathf.Lerp(labelHeight, want, 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime));
                return labelHeight;
            }
        }
        public int Phase => phase;
        public string TierId => tierId;

        /// <summary>Makes this fighter a boss (the King): phases, a roar between them, and a bar at the top of the screen.</summary>
        public void SetBoss(bool value)
        {
            boss = value;
            phase = 1;
        }

        float SpeedFactor => (boss ? 1f + 0.15f * (phase - 1) : 1f) * (IsFlaring ? 1.15f : 1f);
        float WindFactor => (boss ? 1f - 0.1f * (phase - 1) : 1f) * (IsFlaring ? 0.9f : 1f);
        float CoolFactor => boss ? 1f - 0.15f * (phase - 1) : 1f;
        float DamageFactor => IsFlaring ? 1.25f : 1f;
        int Chain => chain + (boss && phase >= 3 ? 1 : 0);

        static bool NenKnown
        {
            get
            {
                var s = GameSession.Instance;
                return s != null && Quests.NenKnown(s.Progression);
            }
        }

        Color AuraColor => TryGetComponent(out RivalAura aura) ? aura.LookColor : new Color(1f, 0.4f, 0.3f);

        public string DisplayName => displayName;
        public Health Health => health;
        public float Radius => radius;
        public bool IsActive => state != State.Inactive && state != State.Defeated;
        /// <summary>Fighting, or a field opponent waiting at its post that a strike would provoke.</summary>
        public bool IsTargetable => IsActive || (state == State.Inactive && Provoked != null && gameObject.activeInHierarchy);
        public bool IsTelegraphing => state == State.Telegraph;
        public bool IsVulnerable => state == State.Recovery || state == State.Stagger;
        public bool IsGuarding => state == State.Guard;
        public bool IsStaggered => state == State.Stagger;
        public bool IsRecovering => state == State.Recovery;
        public bool IsDefeated => state == State.Defeated;
        public float TelegraphProgress => state == State.Telegraph ? 1f - stateTimer / Mathf.Max(0.01f, telegraphLength) : 0f;
        /// <summary>Length of the wind-up in progress (or of a normal one, between attacks).</summary>
        public float TelegraphTime => state == State.Telegraph ? telegraphLength : telegraphTime;
        /// <summary>The wind-up in progress can't be blocked: dodge it.</summary>
        public bool IsPowerStrike => state == State.Telegraph && power;
        public bool IsRanged => ranged;
        public float RecoveryTime => recoveryTime;
        /// <summary>Length of the current stagger, for timing the hit reaction.</summary>
        public float StaggerDuration { get; private set; }
        public float AttackDamage => attackDamage;
        /// <summary>How strong this opponent's aura is (0 for someone who can't use Nen).</summary>
        public float Presence => presence;
        /// <summary>Seconds until the current wind-up connects (Gyo read-out), or -1.</summary>
        public float TimeToImpact => state == State.Telegraph ? Mathf.Max(0f, stateTimer) : -1f;
        /// <summary>Seconds until the rival may start its next attack (Gyo read-out).</summary>
        public float AttackCooldownRemaining => Mathf.Max(0f, cooldown);
        /// <summary>The player is hiding in Zetsu beyond detection range.</summary>
        public bool LostTrack { get; private set; }
        /// <summary>The player's Ren exceeds this opponent's presence: it hesitates and guards more.</summary>
        public bool Intimidated { get; private set; }

        public event Action Defeated;
        public event Action TelegraphStarted;
        public event Action Staggered;
        public event Action AttackLaunched;
        public event Action PatternRead;
        /// <summary>Struck while waiting at its post (field encounters engage the whole group).</summary>
        public event Action Provoked;

        /// <summary>Any opponent took a hit (after damage): the target, the hit, how it landed and the damage dealt.</summary>
        public static event Action<EnemyController, HitInfo, HitResult, float> AnyHit;
        /// <summary>Any opponent fell.</summary>
        public static event Action<EnemyController> AnyDefeated;

        // ------------------------------------------------------------------ Nen effects (put on by a Hatsu)
        float slowFactor = 1f, slowUntil, exposeFactor = 1f, exposeUntil, weakenFactor = 1f, weakenUntil, rootUntil;

        /// <summary>How fast this opponent's time runs: below 1 while slowed (moves, winds up and recovers slower).</summary>
        public float TimeScale => Time.time < slowUntil ? slowFactor : 1f;
        public bool IsRooted => Time.time < rootUntil;
        /// <summary>Damage taken multiplier (above 1 while exposed).</summary>
        public float ExposeFactor => Time.time < exposeUntil ? exposeFactor : 1f;
        /// <summary>Damage dealt multiplier (below 1 while weakened).</summary>
        public float WeakenFactor => Time.time < weakenUntil ? weakenFactor : 1f;

        public void Slow(float factor, float seconds)
        {
            slowFactor = Mathf.Clamp(factor, 0.2f, 1f);
            slowUntil = Time.time + Mathf.Clamp(seconds, 0f, 10f);
        }

        public void Expose(float factor, float seconds)
        {
            exposeFactor = Mathf.Clamp(factor, 1f, 1.6f);
            exposeUntil = Time.time + Mathf.Clamp(seconds, 0f, 10f);
        }

        public void Weaken(float factor, float seconds)
        {
            weakenFactor = Mathf.Clamp(factor, 0.4f, 1f);
            weakenUntil = Time.time + Mathf.Clamp(seconds, 0f, 10f);
        }

        /// <summary>Held in place (it can still turn and strike what's in reach).</summary>
        public void Root(float seconds) => rootUntil = Time.time + Mathf.Clamp(seconds, 0f, 6f);

        bool dummy;
        /// <summary>A practice dummy (Hatsu practice): it stands still and never attacks or guards.</summary>
        public bool IsDummy => dummy;

        public void MakeDummy(string name, float hp)
        {
            dummy = true;
            displayName = name;
            maxHealth = hp;
            health.SetMax(hp, false);
            health.RestoreFull();
            baseGuardChance = adaptationGuardBonus = damageReduction = presence = 0f;
        }

        void ClearNenEffects() => slowUntil = exposeUntil = weakenUntil = rootUntil = 0f;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            health = GetComponent<Health>();
            health.SetMax(maxHealth, false);
            health.RestoreFull();
            if (bodyRenderer != null) material = bodyRenderer.material;
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
            SetColor(baseColor);
            if (guardVisual != null) guardVisual.SetActive(false);
            // Animated fighters show their aura; the capsule fallback keeps its colour cues only.
            if (GetComponent<EnemyAnimator>() != null && GetComponent<RivalAura>() == null) gameObject.AddComponent<RivalAura>();
            hitFlash = GetComponent<HitFlash>();
            if (hitFlash == null) hitFlash = gameObject.AddComponent<HitFlash>();
        }

        void Start()
        {
            // Real physics on defeat: rigged fighters ragdoll; creatures with no fall of their own (wolves, dummies,
            // capsules) topple as one body. Swamp beasts and ants keep their hand-made falls.
            if (TryGetComponent(out EnemyAnimator driver))
                Ragdoll.Attach(gameObject, () => IsDefeated, () => driver.Model, LaunchVelocity, true, driver);
            else if (GetComponent<BeastAnimator>() == null && GetComponent<CreatureAnimator>() == null)
                Ragdoll.Attach(gameObject, () => IsDefeated, () => null, LaunchVelocity, true);
        }

        HitInfo lastHit;
        Vector3 lastHitFrom;
        bool hasLastHit;

        /// <summary>How the finishing blow throws the body: away from the attacker, harder for heavies, Ren and knockback.</summary>
        Vector3 LaunchVelocity()
        {
            Vector3 from = hasLastHit ? lastHitFrom : transform.position + transform.forward;
            Vector3 away = transform.position - from;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = -transform.forward;
            float speed = !hasLastHit ? 1f
                : 2.2f + (lastHit.heavy ? 1.6f : 0f) + (lastHit.ren ? 2f : 0f) + lastHit.knockback * 0.35f + (lastHit.ambush ? 1f : 0f);
            return away.normalized * speed + Vector3.up * speed * 0.35f;
        }

        void OnEnable() => All.Add(this);
        void OnDisable()
        {
            All.Remove(this);
            ClearZone();
        }

        // A destroyed opponent (a practice dummy, say) must stop listening to the player's attacks.
        void OnDestroy()
        {
            if (player != null) player.AttackStarted -= OnPlayerAttackStarted;
            player = null;
        }
        HitFlash hitFlash;

        /// <summary>Loads an opponent tier's fixed stats (only between matches).</summary>
        public void ApplyTier(RivalTier tier)
        {
            if (tier == null) return;
            displayName = tier.displayName;
            maxHealth = tier.maxHealth;
            moveSpeed = tier.moveSpeed;
            attackDamage = tier.attackDamage;
            telegraphTime = tier.telegraphTime;
            recoveryTime = tier.recoveryTime;
            attackCooldown = tier.attackCooldown;
            baseGuardChance = tier.baseGuardChance;
            damageReduction = tier.damageReduction;
            presence = tier.presence;
            attackRange = tier.attackRange;
            chain = Mathf.Max(1, tier.chain);
            powerChance = tier.powerChance;
            ranged = tier.ranged;
            tierId = tier.id ?? "";
            moves = EnemyMoves.For(tierId);
            phase = 1;
            flareUntil = kenUntil = 0f;
            moveReadyAt.Clear();
            if (TryGetComponent(out RivalModels models)) models.Show(tier.id);
            if (TryGetComponent(out RivalAura aura)) aura.SetTier(tier);
            health.SetMax(maxHealth, false);
            health.RestoreFull();
        }

        /// <summary>Starts a fresh fight from the spawn point with full health (arena matches).</summary>
        public void Activate(PlayerCombat target)
        {
            Engage(target);
            controller.enabled = false;
            transform.SetPositionAndRotation(spawnPosition, spawnRotation);
            controller.enabled = true;
            health.RestoreFull();
        }

        /// <summary>Turns on the player from wherever this opponent stands (field encounters).</summary>
        public void Engage(PlayerCombat target)
        {
            if (IsDefeated) return;
            Deactivate();
            player = target;
            playerAura = player.GetComponent<AuraController>();
            intimidationAnnounced = false;
            LostTrack = Intimidated = false;
            player.AttackStarted += OnPlayerAttackStarted;
            recentPlayerAttacks.Clear();
            knockback = Vector3.zero;
            cooldown = 1.2f + UnityEngine.Random.Range(0f, 0.8f);
            circleSign = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            Enter(State.Chase, 0f);
        }

        public Vector3 SpawnPosition => spawnPosition;

        public void Deactivate()
        {
            if (player != null) player.AttackStarted -= OnPlayerAttackStarted;
            player = null;
            if (state != State.Defeated) Enter(State.Inactive, 0f);
        }

        public void ResetToIdle()
        {
            Deactivate();
            controller.enabled = false;
            transform.SetPositionAndRotation(spawnPosition, spawnRotation);
            controller.enabled = true;
            health.RestoreFull();
            knockback = Vector3.zero;
            Enter(State.Inactive, 0f);
            ClearNenEffects();
            phase = 1;
            if (boss) moves = EnemyMoves.For(tierId);
            flareUntil = kenUntil = 0f;
            moveReadyAt.Clear();
        }

        /// <summary>Shaken (its leader fell): it backs off and can't attack for a moment.</summary>
        public void Falter(float seconds)
        {
            if (!IsActive || boss || state == State.Telegraph) return;
            Enter(State.Recovery, seconds);
            cooldown = Mathf.Max(cooldown, seconds + 0.5f);
            DamageNumbers.Callout(transform.position + Vector3.up * 2.2f, "FALTERS");
        }

        /// <summary>Shoves the opponent (Hatsu effects); it slides and slows like any knockback.</summary>
        public void Push(Vector3 velocity)
        {
            if (!IsActive) return;
            velocity.y = 0f;
            knockback += Vector3.ClampMagnitude(velocity, 20f);
        }

        public void Stagger(float duration)
        {
            if (!IsActive) return;
            Enter(State.Stagger, duration);
        }

        void OnPlayerAttackStarted(PlayerCombat.AttackSpec spec)
        {
            recentPlayerAttacks.Enqueue(spec.technique);
            while (recentPlayerAttacks.Count > patternMemory) recentPlayerAttacks.Dequeue();
            if (state != State.Chase) return; // committed to attacking or open to punishment

            Vector3 to = player.transform.position - transform.position;
            to.y = 0f;
            if (to.magnitude > 4f) return;

            int repeats = 0;
            foreach (var t in recentPlayerAttacks)
                if (t == spec.technique) repeats++;
            bool adapted = repeats >= adaptationThreshold;
            float chance = baseGuardChance + (adapted ? adaptationGuardBonus : 0f) + (Intimidated ? 0.15f : 0f);
            if (UnityEngine.Random.value >= chance) return;

            FaceTowards(player.transform.position, 1000f);
            Enter(State.Guard, spec.startup + spec.active + 0.2f);
            if (adapted) PatternRead?.Invoke();
        }

        // ------------------------------------------------------------------ Voice

        float lastVoice = -10f;
        int beastFlag = -1;
        bool IsBeast
        {
            get
            {
                // Wolves, swamp beasts and Chimera Ants (insects) snarl and yelp rather than shout.
                if (beastFlag < 0) beastFlag = GetComponent<Quadruped>() != null || GetComponent<BeastAnimator>() != null
                                               || GetComponent<CreatureAnimator>() != null ? 1 : 0;
                return beastFlag == 1;
            }
        }

        /// <summary>Each opponent keeps one voice: from its name, deeper the more presence it has.</summary>
        float VoicePitch
        {
            get
            {
                int h = 17;
                foreach (char c in displayName ?? "") h = h * 31 + c;
                float spread = 0.88f + (Mathf.Abs(h) % 1000) / 1000f * 0.3f;
                return Mathf.Clamp(spread - presence * 0.006f, 0.72f, 1.2f);
            }
        }

        /// <summary>0 effort (winding up), 1 pain, 2 going down. Pain is rate-limited so combos don't turn into a choir.</summary>
        void Speak(int kind)
        {
            if (dummy) return; // straw doesn't shout
            if (kind == 1 && Time.time - lastVoice < 0.45f) return;
            lastVoice = Time.time;
            switch (kind)
            {
                case 0: ImpactEffects.Effort(VoicePitch, IsBeast); break;
                case 1: ImpactEffects.Pain(VoicePitch, IsBeast); break;
                default: ImpactEffects.Down(VoicePitch, IsBeast); break;
            }
        }

        public HitResult ReceiveHit(HitInfo hit, out float dealt)
        {
            dealt = 0f;
            if (state == State.Inactive) Provoked?.Invoke();
            if (!IsActive) return HitResult.None;
            float damage = hit.damage * (1f - damageReduction) * ExposeFactor;
            var result = HitResult.Landed;
            if (state == State.Telegraph && move == EnemyMove.Roar)
            {
                // A boss turning to its next phase: its aura is erupting, nothing gets through.
                damage = 0f;
                DamageNumbers.Callout(transform.position + Vector3.up * 2.4f, "NO EFFECT");
            }
            else if (KenUp)
            {
                if (hit.heavy && hit.ren)
                {
                    kenUntil = 0f;
                    DamageNumbers.Callout(transform.position + Vector3.up * 2.4f, "KEN BROKEN");
                    ImpactEffects.GuardBreak(transform.position + Vector3.up * 0.8f);
                    Enter(State.Stagger, 1f);
                    result = HitResult.GuardBroken;
                }
                else
                {
                    damage *= 0.4f;
                    result = HitResult.Guarded;
                }
            }

            if (hit.ambush)
            {
                // Unseen: no guard, no wind-up armour.
                bool longAmbush = GameSession.Instance.Progression.HasMastery(TechniqueId.Zetsu, MasteryMilestones.ZetsuLongAmbush);
                Enter(State.Stagger, ambushStagger * (longAmbush ? 1.5f : 1f));
            }
            else if (state == State.Guard && result == HitResult.Landed)
            {
                if (hit.heavy || hit.ren)
                {
                    damage *= guardBreakMultiplier;
                    bool longStagger = GameSession.Instance.Progression.HasMastery(TechniqueId.HeavyAttack, MasteryMilestones.HeavyLongStagger);
                    Enter(State.Stagger, guardBreakStagger * (longStagger ? 1.5f : 1f));
                    result = HitResult.GuardBroken;
                }
                else
                {
                    damage *= lightGuardMultiplier;
                    result = HitResult.Guarded;
                }
            }
            else if (hit.heavy && state == State.Chase)
            {
                Enter(State.Stagger, 0.35f); // heavies interrupt movement; the telegraph has armour (only a Ren heavy breaks it)
            }

            // Ren hits, combo finishers and counters throw the opponent back.
            if ((hit.ren || hit.knockback > 0f) && result != HitResult.Guarded)
            {
                Vector3 away = transform.position - player.transform.position;
                away.y = 0f;
                knockback = away.normalized * hit.knockback;
                // A wind-up has armour: only a Ren heavy breaks through it.
                bool armoured = state == State.Telegraph && (!hit.heavy || !hit.ren);
                if (!armoured && state != State.Stagger) Enter(State.Stagger, hit.renStagger);
            }

            lastHit = hit;
            lastHitFrom = player != null ? player.transform.position : transform.position - transform.forward;
            hasLastHit = true;
            dealt = health.TakeDamage(damage);
            flashTimer = 0.08f;
            if (health.IsDead) Speak(2);
            else if (result != HitResult.Guarded && dealt > 0f) Speak(1);
            if (result != HitResult.Guarded && dealt > 0f) hitFlash.Flash();
            if (boss && !health.IsDead) CheckPhase();
            if (health.IsDead)
            {
                Enter(State.Defeated, 0f);
                if (tipOverOnDefeat && GetComponent<Ragdoll>() == null) transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 90f);
                ClearNenEffects();
                Defeated?.Invoke();
                AnyDefeated?.Invoke(this);
            }
            AnyHit?.Invoke(this, hit, result, dealt);
            return result;
        }

        void Update()
        {
            float dt = Time.deltaTime * TimeScale;
            if (controller.enabled && state != State.Defeated)
            {
                verticalVelocity = controller.isGrounded ? -2f : verticalVelocity - 22f * dt;
                controller.Move((knockback + Vector3.up * verticalVelocity) * dt);
            }
            knockback = Vector3.MoveTowards(knockback, Vector3.zero, 14f * dt);

            stateTimer -= dt;
            switch (state)
            {
                case State.Chase: TickChase(dt); break;
                case State.Telegraph:
                    TickWindUp(dt);
                    SetColor(Color.Lerp(baseColor, telegraphColor, TelegraphProgress));
                    if (stateTimer <= 0f) ResolveAttack();
                    break;
                case State.Recovery:
                case State.Stagger:
                case State.Guard:
                    if (stateTimer <= 0f) Enter(State.Chase, 0f);
                    break;
            }

            if (flashTimer > 0f)
            {
                flashTimer -= dt;
                if (flashTimer <= 0f) RefreshColor();
                else SetColor(Color.white);
            }
            UpdateCue();
        }

        void TickChase(float dt)
        {
            if (player == null || dummy) return;
            Vector3 to = player.transform.position - transform.position;
            to.y = 0f;
            float distance = to.magnitude;

            // Zetsu: a player with sealed aura is lost beyond detection range; the rival holds and searches.
            var p = GameSession.Instance.Progression;
            LostTrack = playerAura != null && playerAura.ZetsuActive
                        && distance > StatEffects.ZetsuDetectionRange(p.GetMastery(TechniqueId.Zetsu));
            if (LostTrack)
            {
                cooldown -= dt;
                return;
            }

            // Ren stronger than this opponent's presence: it hesitates (slower to commit) and guards more.
            Intimidated = playerAura != null && playerAura.RenActive
                          && StatEffects.RenOutput(p.GetAttribute(AttributeId.MaxOutput)) * playerAura.Output > presence;
            if (Intimidated && !intimidationAnnounced)
            {
                intimidationAnnounced = true;
                GameSession.Instance.PushNotice($"The {displayName} hesitates before your Ren.", 2.5f);
            }
            // A chanting Jajanken user is rooted and open: rivals rush to punish it.
            cooldown -= dt * (Intimidated ? 0.4f : 1f) * (player.IsChargingRock ? 1.8f : 1f);

            FaceTowards(player.transform.position, 540f * dt);
            Vector3 move = Vector3.zero;
            float speed = moveSpeed * SpeedFactor;
            Vector3 dir = distance > 0.01f ? to / distance : transform.forward;
            // In a group, one wind-up at a time: the others circle and wait their turn.
            // Only the two nearest press in; the rest hold the ring until one of them falls back.
            int rank = ranged || boss ? 0 : PressRank(distance);
            bool ready = cooldown <= 0f && !player.IsDefeated && !OtherIsWindingUp() && rank < 2;
            if (IsRooted) { }
            else if (ranged)
            {
                // Keep a throwing distance: close in from afar, back off when rushed (slower than you run), drift sideways between.
                if (distance > preferredRange + 1.5f) move = dir * speed;
                else if (distance < preferredRange * 0.6f && distance > attackRange * 0.9f) move = -dir * speed * 0.7f;
                else move = Vector3.Cross(Vector3.up, dir) * (Mathf.Sin(Time.time * 0.7f + spawnPosition.x) > 0f ? 1f : -1f) * speed * 0.35f;
            }
            else if (!ready && !boss && distance < attackRange + 5f)
            {
                // Waiting its turn: hold a ring just out of reach and circle, working round to your side or back.
                float ring = attackRange + 1.4f + (rank >= 2 ? 1.2f : 0f);
                float radial = Mathf.Clamp(distance - ring, -1f, 1f);
                Vector3 side = Vector3.Cross(Vector3.up, dir) * FlankSign(dir);
                move = (dir * radial * 0.9f + side * 0.5f) * speed;
            }
            else if (distance > attackRange * 0.85f) move = dir * speed;
            move += Separation() * moveSpeed;
            if (move.sqrMagnitude > 0.0001f) controller.Move(move * dt);
            if (!ready) return;
            var pick = PickMove(distance);
            if (pick.HasValue) Begin(pick.Value, distance);
        }

        /// <summary>
        /// Which way to circle: round toward the player's flank or back when it stands in front of them (so a group
        /// ends up around you, not in a line), otherwise keep going the way it was.
        /// </summary>
        float FlankSign(Vector3 dir)
        {
            // Try a small step each way round the player; keep the one that spreads the group out (and, alone, gets behind).
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            Vector3 fromPlayer = -dir;
            float plus = SpreadScore(fromPlayer + side * 0.15f), minus = SpreadScore(fromPlayer - side * 0.15f);
            if (Mathf.Abs(plus - minus) > 0.5f) circleSign = plus > minus ? 1f : -1f;
            return circleSign;
        }

        /// <summary>How well placed a spot around the player is: far (in angle) from the others, and off the player's front.</summary>
        float SpreadScore(Vector3 fromPlayer)
        {
            float mine = Mathf.Atan2(fromPlayer.x, fromPlayer.z) * Mathf.Rad2Deg;
            float nearest = 180f;
            foreach (var e in All)
            {
                if (e == this || !e.IsActive || e.player != player) continue;
                Vector3 v = e.transform.position - player.transform.position;
                nearest = Mathf.Min(nearest, Mathf.Abs(Mathf.DeltaAngle(mine, Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg)));
            }
            float offFront = Vector3.Angle(player.transform.forward, fromPlayer);
            return nearest + 0.25f * offFront;
        }

        /// <summary>How many fighting allies (melee, after the same player) stand closer to the player than this one.</summary>
        int PressRank(float myDistance)
        {
            int rank = 0;
            foreach (var e in All)
            {
                if (e == this || !e.IsActive || e.player != player || e.ranged) continue;
                Vector3 v = e.transform.position - player.transform.position;
                v.y = 0f;
                if (v.magnitude < myDistance - 0.01f) rank++;
            }
            return rank;
        }

        /// <summary>Picks a move that fits the distance, weighted, skipping ones used too recently.</summary>
        EnemyMove? PickMove(float distance)
        {
            bool nen = NenKnown;
            float total = 0f;
            var options = new List<(EnemyMove m, float w)>();
            foreach (var m in moves)
            {
                if (EnemyMoves.IsNen(m) && !nen) continue;
                if (moveReadyAt.TryGetValue(m, out float at) && Time.time < at) continue;
                float w = m switch
                {
                    EnemyMove.Strike => distance <= (ranged ? preferredRange + 4f : attackRange) ? 3f : 0f,
                    EnemyMove.Lunge => distance > attackRange + 0.8f && distance < 7.5f ? 3f : 0f,
                    EnemyMove.Sweep => distance <= attackRange + 0.6f ? 1.6f : 0f,
                    EnemyMove.Slam => distance > 2.5f && distance < (tierId == "brawler" ? 5.5f : 9f) ? 2f : 0f,
                    EnemyMove.Grab => distance <= attackRange ? 1.3f : 0f,
                    EnemyMove.Blast => distance > 4.5f && distance < 16f ? 2.2f : 0f,
                    EnemyMove.Flare => distance < 12f && !IsFlaring ? 1.5f : 0f,
                    EnemyMove.Ken => health.Fraction < 0.7f && !KenUp && distance < 7f ? 1.2f : 0f,
                    _ => 0f,
                };
                if (w <= 0f) continue;
                options.Add((m, w));
                total += w;
            }
            if (options.Count == 0) return null;
            float r = UnityEngine.Random.value * total;
            foreach (var (m, w) in options)
            {
                r -= w;
                if (r <= 0f) return m;
            }
            return options[options.Count - 1].m;
        }

        /// <summary>Starts winding a move up, painting its danger area on the ground.</summary>
        void Begin(EnemyMove m, float distance)
        {
            move = m;
            power = m == EnemyMove.Strike && UnityEngine.Random.value < powerChance && !(ranged && distance > attackRange);
            followUp = false;
            chainLeft = m == EnemyMove.Strike && !power ? Chain - 1 : 0;
            float again = EnemyMoves.Cooldown(m);
            if (again > 0f) moveReadyAt[m] = Time.time + again;
            ClearZone();
            Vector3 me = transform.position;
            Vector3 to = player.transform.position - me;
            to.y = 0f;
            Vector3 dir = to.sqrMagnitude > 0.001f ? to.normalized : transform.forward;
            var red = new Color(1f, 0.12f, 0.05f);
            switch (m)
            {
                case EnemyMove.Lunge:
                    lungeDir = dir;
                    lungeLength = Mathf.Min(distance + 1.5f, 8f);
                    zone = DangerZone.Lane(me, dir, lungeLength, 1.4f, red);
                    break;
                case EnemyMove.Sweep:
                    zone = DangerZone.Wedge(me, transform.forward, attackRange + 1.3f, 220f, new Color(1f, 0.5f, 0.05f));
                    break;
                case EnemyMove.Slam:
                    slamPoint = player.transform.position;
                    slamFrom = me;
                    leapt = false;
                    zone = DangerZone.Circle(slamPoint, SlamRadius, red);
                    break;
                case EnemyMove.Grab:
                    zone = DangerZone.Wedge(me, transform.forward, attackRange + 0.4f, 70f, new Color(0.85f, 0.15f, 0.9f));
                    break;
                case EnemyMove.Blast:
                    zone = DangerZone.Lane(me, dir, distance + 1f, 0.7f, AuraColor);
                    break;
                case EnemyMove.Roar:
                    zone = DangerZone.Circle(me, 6f, AuraColor);
                    break;
            }
            BeginTelegraph(telegraphTime * WindFactor * EnemyMoves.WindUp(m) * (power ? 1.35f : 1f));
        }

        /// <summary>Each frame of a wind-up: turn to the player, fill the danger area, keep a lane on target until late.</summary>
        void TickWindUp(float dt)
        {
            float t = TelegraphProgress;
            if (move != EnemyMove.Slam && move != EnemyMove.Roar) FaceTowards(player.transform.position, telegraphTurnSpeed * dt);
            if (zone != null)
            {
                zone.Fill(t);
                Vector3 to = player.transform.position - transform.position;
                to.y = 0f;
                // A lane tracks you until the last quarter: then it's committed, and a side-step beats it.
                if ((move == EnemyMove.Lunge || move == EnemyMove.Blast) && t < 0.75f && to.sqrMagnitude > 0.01f)
                {
                    lungeDir = to.normalized;
                    zone.Aim(transform.position, lungeDir);
                }
                if (move == EnemyMove.Sweep || move == EnemyMove.Grab) zone.Aim(transform.position, transform.forward);
            }
            if (move == EnemyMove.Slam && t >= 0.45f && !IsRooted)
            {
                // The leap: up and over onto the marked spot, landing as the wind-up ends.
                float remaining = Mathf.Max(0.05f, stateTimer);
                if (!leapt)
                {
                    leapt = true;
                    verticalVelocity = 11f * remaining;
                    ImpactEffects.Swing(true);
                }
                Vector3 flat = slamPoint - transform.position;
                flat.y = 0f;
                controller.Move(Vector3.ClampMagnitude(flat / remaining * dt, flat.magnitude));
                FaceTowards(slamPoint, 720f * dt);
            }
        }

        void ClearZone()
        {
            if (zone != null) Destroy(zone.gameObject);
            zone = null;
        }

        /// <summary>A boss turns to its next phase at 60% and 25% health: it roars, its aura erupts for good, and it learns more.</summary>
        void CheckPhase()
        {
            int next = health.Fraction <= 0.25f ? 3 : health.Fraction <= 0.6f ? 2 : 1;
            if (next <= phase || player == null) return;
            phase = next;
            if (tierId == "king") moves = EnemyMoves.KingPhase(phase);
            flareUntil = float.MaxValue;
            kenUntil = 0f;
            GameSession.Instance.PushNotice(phase == 2
                ? $"{displayName}'s aura erupts — he's faster, and his tail is in play."
                : $"{displayName} goes all out. Survive the storm: every flurry leaves him open.", 3.5f);
            HitFeedback.Shake(0.7f);
            Begin(EnemyMove.Roar, 0f);
        }

        void BeginTelegraph(float length)
        {
            telegraphLength = length;
            Enter(State.Telegraph, length);
            TelegraphStarted?.Invoke();
            Vector3 fist = transform.position + Vector3.up * 1.3f + transform.forward * 0.4f;
            if (move != EnemyMove.Strike)
            {
                if (move == EnemyMove.Slam || move == EnemyMove.Grab || move == EnemyMove.Roar) ImpactEffects.PowerTell(fist);
                else if (EnemyMoves.IsNen(move)) ImpactEffects.RivalFlare(Mathf.Clamp(presence / 12f, 1f, 4f));
                else ImpactEffects.Tell(fist, true);
                DamageNumbers.Callout(transform.position + Vector3.up * 2.5f, EnemyMoves.Label(move, false).Split(' ')[0]);
            }
            else if (power)
            {
                // Red flare, a horn and a warning: this one goes through a guard.
                ImpactEffects.PowerTell(fist);
                DamageNumbers.Callout(transform.position + Vector3.up * 2.5f, "UNBLOCKABLE");
            }
            // The tell: a sharp glint and a ring on the fist that's about to come at you.
            else ImpactEffects.Tell(fist, attackDamage >= 30f && !followUp);
            if (power || UnityEngine.Random.value < (IsBeast ? 0.7f : 0.5f)) Speak(0);
        }

        bool OtherIsWindingUp()
        {
            foreach (var e in All)
                if (e != this && e.player == player && e.state == State.Telegraph) return true;
            return false;
        }

        /// <summary>A push away from nearby allies so a group spreads around the player instead of stacking.</summary>
        Vector3 Separation()
        {
            Vector3 push = Vector3.zero;
            foreach (var e in All)
            {
                if (e == this || !e.IsActive) continue;
                Vector3 away = transform.position - e.transform.position;
                away.y = 0f;
                float gap = radius + e.radius + 0.6f;
                float d = away.magnitude;
                if (d < gap && d > 0.001f) push += away / d * (1f - d / gap);
            }
            return Vector3.ClampMagnitude(push, 0.8f);
        }

        void ResolveAttack()
        {
            if (move != EnemyMove.Strike)
            {
                ResolveMove();
                return;
            }
            AttackLaunched?.Invoke();
            Vector3 to = player.transform.position - transform.position;
            to.y = 0f;
            float damage = attackDamage * WeakenFactor * DamageFactor * (power ? 1.6f : 1f) * (followUp ? 0.7f : 1f);
            if (ranged && to.magnitude > attackRange + 0.4f)
            {
                ThrownStone.Throw(this, player, transform.position + Vector3.up * 1.5f + transform.forward * 0.5f, damage);
                ImpactEffects.Throw();
            }
            else if (to.magnitude <= attackRange + 0.4f && Vector3.Angle(transform.forward, to) < 70f)
                player.ReceiveHit(damage, this, power);
            cooldown = attackCooldown * CoolFactor;
            if (state != State.Telegraph) return; // a parry may already have staggered us
            if (chainLeft > 0 && !player.IsDefeated)
            {
                // Flurry: the next strike comes almost at once.
                chainLeft--;
                followUp = true;
                BeginTelegraph(telegraphTime * WindFactor * 0.45f);
                return;
            }
            // A big swing leaves a big opening; a boss at its last phase is spent after every flurry.
            Enter(State.Recovery, recoveryTime * (power ? 1.4f : 1f) * (boss && phase >= 3 ? 1.5f : 1f));
        }

        /// <summary>Lands a special move: each checks its own area, and each leaves its own opening.</summary>
        void ResolveMove()
        {
            var m = move;
            Vector3 me = transform.position, pp = player.transform.position;
            Vector3 to = pp - me;
            to.y = 0f;
            float distance = to.magnitude;
            float damage = attackDamage * WeakenFactor * DamageFactor;
            var motor = player.GetComponent<PlayerMotor>();
            bool airborne = motor != null && !motor.IsGrounded;
            zone?.Release();
            zone = null;
            if (m != EnemyMove.Flare && m != EnemyMove.Ken) AttackLaunched?.Invoke();
            float recovery = recoveryTime;
            switch (m)
            {
                case EnemyMove.Lunge:
                {
                    // Dash down the lane; anyone still in it is hit.
                    knockback = lungeDir * Mathf.Sqrt(2f * 14f * lungeLength);
                    Vector3 rel = pp - me;
                    rel.y = 0f;
                    float along = Vector3.Dot(rel, lungeDir);
                    float across = (rel - lungeDir * along).magnitude;
                    if (along > -0.5f && along < lungeLength + 0.5f && across < 1.1f) player.ReceiveHit(damage * 1.1f, this);
                    ImpactEffects.Swing(true);
                    recovery *= 1.2f;
                    break;
                }
                case EnemyMove.Sweep:
                    ImpactEffects.Swing(true, 1.5f);
                    if (distance <= attackRange + 1.7f && Vector3.Angle(transform.forward, to) < 112f)
                    {
                        if (airborne) DamageNumbers.Callout(pp + Vector3.up * 1.8f, "OVER IT");
                        else player.ReceiveHit(damage * 1.15f, this);
                    }
                    recovery *= 1.2f;
                    break;
                case EnemyMove.Slam:
                {
                    Vector3 flat = pp - slamPoint;
                    flat.y = 0f;
                    if (flat.magnitude <= SlamRadius + 0.3f && pp.y - slamPoint.y < 2.5f)
                    {
                        player.ReceiveHit(damage * 1.5f, this, true);
                        motor?.Shove((flat.sqrMagnitude > 0.01f ? flat.normalized : -transform.forward) * 7f);
                    }
                    HitFeedback.Shake(0.6f);
                    ImpactEffects.Land(DangerZone.Ground(slamPoint), 1f, ImpactEffects.Surface.Stone);
                    ImpactEffects.Hit(slamPoint, true, false);
                    recovery *= 1.6f; // it lands heavily: your opening
                    break;
                }
                case EnemyMove.Grab:
                    if (distance <= attackRange + 0.5f && Vector3.Angle(transform.forward, to) < 50f)
                    {
                        player.ReceiveHit(damage * 1.35f, this, true);
                        motor?.Shove((distance > 0.01f ? to / distance : transform.forward) * 8f);
                        DamageNumbers.Callout(pp + Vector3.up * 1.8f, "THROWN");
                    }
                    else ImpactEffects.Swing(false);
                    recovery *= 1.3f;
                    break;
                case EnemyMove.Blast:
                    NenBlast.Fire(this, player, me + Vector3.up * 0.4f + transform.forward * 0.6f, damage * 0.9f, AuraColor);
                    ImpactEffects.Throw();
                    break;
                case EnemyMove.Flare:
                    flareUntil = Mathf.Max(flareUntil, Time.time + 8f);
                    DamageNumbers.Callout(me + Vector3.up * 2.5f, "REN — it hits harder");
                    cooldown = 0.6f;
                    Enter(State.Chase, 0f);
                    return;
                case EnemyMove.Ken:
                    kenUntil = Time.time + 4.5f;
                    DamageNumbers.Callout(me + Vector3.up * 2.5f, "KEN — break it with a Ren heavy");
                    cooldown = 0.4f;
                    Enter(State.Chase, 0f);
                    return;
                case EnemyMove.Roar:
                    if (distance < 6f)
                    {
                        player.ReceiveHit(damage * 0.4f, this, true);
                        motor?.Shove((distance > 0.01f ? to / distance : transform.forward) * 9f);
                    }
                    HitFeedback.Shake(1f);
                    ImpactEffects.RivalFlare(4f);
                    cooldown = 1f;
                    Enter(State.Chase, 0f);
                    return;
            }
            cooldown = attackCooldown * CoolFactor;
            if (state == State.Telegraph) Enter(State.Recovery, recovery * (boss && phase >= 3 ? 1.3f : 1f));
        }

        void Enter(State next, float duration)
        {
            if (next != State.Telegraph) ClearZone(); // a wind-up cut short leaves no mark behind
            state = next;
            stateTimer = duration;
            if (guardVisual != null) guardVisual.SetActive(next == State.Guard);
            RefreshColor();
            if (next == State.Stagger)
            {
                StaggerDuration = duration;
                Staggered?.Invoke();
            }
        }

        void UpdateCue()
        {
            if (cueLight == null) return;
            switch (state)
            {
                case State.Telegraph:
                    cueLight.enabled = true;
                    cueLight.color = telegraphColor;
                    cueLight.intensity = Mathf.Lerp(1f, 8f, TelegraphProgress);
                    break;
                case State.Recovery:
                case State.Stagger:
                    cueLight.enabled = true;
                    cueLight.color = vulnerableColor;
                    cueLight.intensity = 3f;
                    break;
                case State.Guard:
                    cueLight.enabled = true;
                    cueLight.color = guardColor;
                    cueLight.intensity = 3f;
                    break;
                default:
                    cueLight.enabled = false;
                    break;
            }
        }

        void RefreshColor()
        {
            SetColor(state switch
            {
                State.Telegraph => telegraphColor,
                State.Recovery or State.Stagger => vulnerableColor,
                State.Defeated or State.Inactive => baseColor * 0.7f,
                _ => baseColor
            });
        }

        void SetColor(Color c)
        {
            if (material != null) material.color = c;
        }

        void FaceTowards(Vector3 target, float maxDegrees)
        {
            Vector3 to = target - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude < 0.001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to, Vector3.up), maxDegrees);
        }
    }
}
