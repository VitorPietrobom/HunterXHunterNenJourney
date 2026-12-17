using System;
using System.Collections.Generic;
using System.Globalization;
using MoonSharp.Interpreter;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Runs a created Hunter's Hatsu: a Lua script (see HatsuLibrary for the format and the generated ones) executed by
    /// MoonSharp in a sandbox — no files, network, OS or code loading — with a step budget on every call so a runaway
    /// loop is stopped instead of freezing the game. The script talks to the world only through the <c>nen</c> table
    /// below. Power is real but bounded: every strike scales with the Hunter's stats, and everything a use does — hits,
    /// binds, shields, blinks, damage over time — is paid from that use's power, which its aura cost buys.
    ///
    /// A Hatsu can have a main ability (hatsu.activate, on V), up to three techniques (hatsu.techniques, on 1 / 2 / 3),
    /// passive reactions (hatsu.on_hit, on_hurt, on_kill, on_parry, on_dodge, on_tick — paid from a small reserve that
    /// refills by itself), conjured things that live on after the use (nen.conjure, nen.zone, nen.tether), and a memory
    /// that survives saving (nen.store / nen.recall). Lua globals also persist between uses within a session.
    /// </summary>
    [DefaultExecutionOrder(100)] // after PlayerCombat, so charging can slow the walk it sets
    public partial class HatsuRuntime : MonoBehaviour
    {
        const int StepBudget = 200000;
        const int MaxTimers = 64;
        const int MaxConstructs = 24;
        const int MaxMemory = 64;
        const float HeavyBase = 20f;
        const float PassiveCap = 3f, PassiveRefill = 0.25f; // power per second
        const float TickInterval = 0.5f;

        public struct TechniqueMeta
        {
            public string name;
            /// <summary>What the move does, in plain words for the player (its how = "..."), if the script says.</summary>
            public string how;
            public float cost, cooldown, charge;
            /// <summary>Its icon (how = ..., icon = { shapes }), if the script draws one.</summary>
            public List<HatsuIcon.Shape> icon;
        }

        public struct Meta
        {
            public string name, vow, description;
            /// <summary>What the main move (V) does, in plain words (hatsu.how), if the script says.</summary>
            public string how;
            /// <summary>What each passive does, in plain words (hatsu.how_passive = { on_hit = "...", ... }).</summary>
            public Dictionary<string, string> passiveHow;
            /// <summary>The main move's icon (hatsu.icon), if the script draws one.</summary>
            public List<HatsuIcon.Shape> icon;
            public float cost, cooldown, charge;
            /// <summary>The Nen type the script declares (hatsu.type), if any.</summary>
            public NenType? type;
            /// <summary>False for a Hatsu made only of techniques and/or passives.</summary>
            public bool hasActivate;
            public TechniqueMeta[] techniques;
            /// <summary>The passive reactions the script defines (on_hit, on_kill, …).</summary>
            public string[] passives;
            /// <summary>The aura the script gives its Hunter (hatsu.aura = { color, temper, size }), where it says.</summary>
            public Color? auraColor;
            public float? auraTemper, auraSize;

            /// <summary>One line for the UI: cost, cooldown, techniques and passives.</summary>
            public string Summary()
            {
                var parts = new List<string>();
                if (hasActivate) parts.Add($"V: cost {cost:0} · cooldown {cooldown:0.#}s{(charge > 0f ? $" · charge {charge:0.#}s" : "")}");
                if (techniques != null)
                    for (int i = 0; i < techniques.Length; i++)
                        parts.Add($"{i + 1}: {techniques[i].name} (cost {techniques[i].cost:0}, {techniques[i].cooldown:0.#}s)");
                if (passives != null && passives.Length > 0) parts.Add("passive: " + string.Join(", ", passives));
                return string.Join(" · ", parts);
            }
        }

        /// <summary>A usable ability: the main one (slot 0, V) or a technique (slots 1–3).</summary>
        public class Ability
        {
            public string name;
            public float cost, cooldown, charge, cooldownUntil;
            public DynValue fn;
            /// <summary>Its icon's shapes: the script's own, else (V) its type's, else none.</summary>
            public List<HatsuIcon.Shape> icon;
            public float CooldownRemaining => Mathf.Max(0f, cooldownUntil - Time.time);
        }

        /// <summary>The power one use (or the passive reserve) has left to spend.</summary>
        class Use
        {
            public float power;
        }

        class Timer
        {
            public float due, interval;
            public int remaining;
            public DynValue fn;
            public Use use;
        }

        class Dot
        {
            public EnemyController target;
            public float perTick, interval, next;
            public int ticks;
        }

        static readonly string[] HookNames = { "on_hit", "on_hurt", "on_kill", "on_parry", "on_dodge", "on_tick", "on_attack", "on_charge" };

        PlayerContext player;
        Script script;
        readonly Ability[] abilities = new Ability[1 + InputReader.TechniqueSlots];
        readonly Dictionary<string, DynValue> hooks = new Dictionary<string, DynValue>();
        readonly List<Timer> timers = new List<Timer>();
        readonly List<Dot> dots = new List<Dot>();
        readonly Dictionary<int, EnemyController> handles = new Dictionary<int, EnemyController>();
        readonly Dictionary<EnemyController, int> ids = new Dictionary<EnemyController, int>();
        readonly Dictionary<int, HatsuConstruct> constructs = new Dictionary<int, HatsuConstruct>();
        readonly Dictionary<EnemyController, Dictionary<string, float>> marks = new Dictionary<EnemyController, Dictionary<string, float>>();
        int lastId, lastConstruct;
        /// <summary>True only during an ability's function: nen.cancel can refund the use then, not from a later timer.</summary>
        bool canRefund;
        Ability firing;
        /// <summary>Game time for nen.after / nen.every: it stops while the game is paused.</summary>
        float clock, nextTick, nextChargeHook;
        Use current = new Use();
        readonly Use passive = new Use { power = PassiveCap };
        bool striking;
        int hookDepth;
        int chargingSlot = -1;
        float chargeStart;
        float damageBuff = 1f, speedBuff = 1f, defenseBuff = 1f, buffUntil;
        float shield, shieldUntil;
        HatsuConstruct shieldVisual;

        /// <summary>The script's last print() lines and errors, newest last (shown on the Hatsu page).</summary>
        public static readonly List<string> Output = new List<string>();

        static void Log(string line)
        {
            Output.Add($"[{Time.time:0.0}] {line}");
            if (Output.Count > 14) Output.RemoveAt(0);
        }

        public Meta Info { get; private set; }
        public bool Loaded => script != null;
        public string LastError { get; private set; }
        public bool IsCharging => chargingSlot >= 0;
        public Ability ChargingAbility => IsCharging ? abilities[chargingSlot] : null;
        public float Charge => IsCharging && abilities[chargingSlot].charge > 0f
            ? Mathf.Clamp01((Time.time - chargeStart) / abilities[chargingSlot].charge) : 0f;
        public float CooldownRemaining => abilities[0] != null ? abilities[0].CooldownRemaining : 0f;
        /// <summary>The ability in a slot (0 = V, 1–3 = techniques), or null.</summary>
        public Ability Slot(int i) => i >= 0 && i < abilities.Length ? abilities[i] : null;
        public float Shield => Time.time < shieldUntil ? shield : 0f;

        /// <summary>Multipliers a Hatsu can grant for a while (nen.buff).</summary>
        public float DamageMultiplier => Time.time < buffUntil ? damageBuff : 1f;
        public float SpeedMultiplier => Time.time < buffUntil ? speedBuff : 1f;
        public float DefenseMultiplier => Time.time < buffUntil ? defenseBuff : 1f;

        ProgressionService P => GameSession.Instance.Progression;
        /// <summary>The Hatsu can be used now: learned in the story, or during practice (HatsuPractice).</summary>
        public bool Usable => Loaded && P.IsCustomHunter && (player.Aura.JajankenUnlocked || HatsuPractice.Current != null);
        bool Active => Usable;

        void Awake() => player = GetComponent<PlayerContext>();

        void Start()
        {
            if (GetComponent<WeaponSwing>() == null) gameObject.AddComponent<WeaponSwing>();
            Reload();
            if (player.Combat != null)
            {
                player.Combat.Hurt += OnHurt;
                player.Combat.Parried += OnParried;
                player.Combat.PerfectDodged += OnDodged;
                player.Combat.AttackStarted += OnAttack;
            }
        }

        void OnEnable()
        {
            EnemyController.AnyHit += OnEnemyHit;
            EnemyController.AnyDefeated += OnEnemyDefeated;
        }

        void OnDisable()
        {
            EnemyController.AnyHit -= OnEnemyHit;
            EnemyController.AnyDefeated -= OnEnemyDefeated;
        }

        void OnDestroy()
        {
            if (player != null && player.Combat != null)
            {
                player.Combat.Hurt -= OnHurt;
                player.Combat.Parried -= OnParried;
                player.Combat.PerfectDodged -= OnDodged;
                player.Combat.AttackStarted -= OnAttack;
            }
            ClearWorld();
        }

        /// <summary>(Re)loads the Hunter's Hatsu from the save. Gon has none here (he uses Jajanken).</summary>
        public void Reload()
        {
            script = null;
            Array.Clear(abilities, 0, abilities.Length);
            hooks.Clear();
            timers.Clear();
            dots.Clear();
            sequences.Clear();
            ClearWorld();
            chargingSlot = -1;
            LastError = null;
            if (GameSession.Instance == null || !P.IsCustomHunter || string.IsNullOrWhiteSpace(P.Hunter.hatsuSource)) return;
            HatsuSound.LoadFiles(); // the player's own sounds, in the background
            if (!Compile(P.Hunter.hatsuSource, this, out var s, out var meta, out var error))
            {
                LastError = error;
                return;
            }
            script = s;
            Info = meta;
            var t = s.Globals.Get("hatsu").Table;
            if (meta.hasActivate)
                abilities[0] = new Ability { name = meta.name, cost = meta.cost, cooldown = meta.cooldown, charge = meta.charge, fn = t.Get("activate"),
                    icon = meta.icon ?? HatsuIcon.ForType(meta.type ?? P.Hunter.nenType) };
            var list = t.Get("techniques");
            for (int i = 0; meta.techniques != null && i < meta.techniques.Length; i++)
            {
                var m = meta.techniques[i];
                abilities[i + 1] = new Ability { name = m.name, cost = m.cost, cooldown = m.cooldown, charge = m.charge, fn = list.Table.Get(i + 1).Table.Get("activate"),
                    icon = m.icon };
            }
            foreach (var hook in HookNames)
            {
                var fn = t.Get(hook);
                if (fn.Type == DataType.Function) hooks[hook] = fn;
            }
        }

        void ClearWorld()
        {
            foreach (var c in constructs.Values)
                if (c != null) Destroy(c.gameObject);
            constructs.Clear();
            marks.Clear();
            shield = 0f;
            imbue = null;
            gauges.Clear();
        }

        /// <summary>Checks a script without running its effects: syntax, the hatsu table, and its numbers.</summary>
        public static bool Validate(string source, out Meta meta, out string error) => Compile(source, null, out _, out meta, out error);

        static bool Compile(string source, HatsuRuntime host, out Script script, out Meta meta, out string error)
        {
            script = new Script(CoreModules.Preset_SoftSandbox);
            meta = default;
            error = null;
            var log = host;
            script.Options.DebugPrint = text =>
            {
                if (log == null) return;
                Debug.Log("[Hatsu] " + text);
                Log(text);
            };
            script.Globals["nen"] = host != null ? host.BuildApi(script) : StubApi(script);
            try
            {
                var chunk = script.LoadString(source ?? "", null, "hatsu");
                if (!RunGuarded(script, chunk, out error)) return false;
            }
            catch (InterpreterException e)
            {
                error = e.DecoratedMessage ?? e.Message;
                return false;
            }
            error = CheckApiNames(source);
            if (error != null) return false;
            var hatsu = script.Globals.Get("hatsu");
            if (hatsu.Type != DataType.Table)
            {
                error = "The script must define a table called hatsu.";
                return false;
            }
            var t = hatsu.Table;
            var activate = t.Get("activate");
            bool hasActivate = activate.Type == DataType.Function;
            if (!activate.IsNil() && !hasActivate)
            {
                error = "hatsu.activate must be a function: it runs when the Hatsu is used (V).";
                return false;
            }

            NenType? declared = null;
            var typeValue = t.Get("type");
            if (typeValue.Type == DataType.String)
            {
                if (Enum.TryParse(typeValue.String.Trim(), true, out NenType parsed)) declared = parsed;
                else
                {
                    error = $"hatsu.type \"{typeValue.String}\" isn't a Nen type: use Enhancer, Transmuter, Emitter, Conjurer, Manipulator or Specialist.";
                    return false;
                }
            }

            var techniques = new List<TechniqueMeta>();
            var list = t.Get("techniques");
            if (!list.IsNil())
            {
                if (list.Type != DataType.Table)
                {
                    error = "hatsu.techniques must be a list of tables: { { name = ..., cost = ..., activate = function(power) ... end }, ... }";
                    return false;
                }
                int n = list.Table.Length;
                if (n > InputReader.TechniqueSlots)
                {
                    error = $"A Hatsu can have at most {InputReader.TechniqueSlots} techniques (keys 1, 2, 3); this one has {n}.";
                    return false;
                }
                for (int i = 1; i <= n; i++)
                {
                    var entry = list.Table.Get(i);
                    if (entry.Type != DataType.Table || entry.Table.Get("activate").Type != DataType.Function)
                    {
                        error = $"hatsu.techniques[{i}] needs an activate function.";
                        return false;
                    }
                    techniques.Add(new TechniqueMeta
                    {
                        name = entry.Table.Get("name").CastToString() ?? $"Technique {i}",
                        how = entry.Table.Get("how").Type == DataType.String ? entry.Table.Get("how").String : null,
                        icon = HatsuIcon.Parse(entry.Table.Get("icon")),
                        cost = Mathf.Clamp((float)(entry.Table.Get("cost").CastToNumber() ?? 25), 5f, 150f),
                        cooldown = Mathf.Clamp((float)(entry.Table.Get("cooldown").CastToNumber() ?? 2), 0.3f, 30f),
                        charge = Mathf.Clamp((float)(entry.Table.Get("charge").CastToNumber() ?? 0), 0f, 3f),
                    });
                }
            }

            var passives = new List<string>();
            foreach (var hook in HookNames)
            {
                var fn = t.Get(hook);
                if (fn.IsNil()) continue;
                if (fn.Type != DataType.Function)
                {
                    error = $"hatsu.{hook} must be a function.";
                    return false;
                }
                passives.Add(hook);
            }

            error = ValidateExpression(t);
            if (error != null) return false;

            if (!hasActivate && techniques.Count == 0 && passives.Count == 0)
            {
                error = "The Hatsu does nothing yet: give it hatsu.activate (V), hatsu.techniques (1–3) or a passive like hatsu.on_hit.";
                return false;
            }

            meta = new Meta
            {
                name = t.Get("name").CastToString() ?? "Hatsu",
                vow = t.Get("vow").CastToString() ?? "",
                description = t.Get("description").CastToString() ?? "",
                how = t.Get("how").Type == DataType.String ? t.Get("how").String : null,
                passiveHow = new Dictionary<string, string>(),
                icon = HatsuIcon.Parse(t.Get("icon")),
                type = declared,
                cost = Mathf.Clamp((float)(t.Get("cost").CastToNumber() ?? 40), 10f, 150f),
                cooldown = Mathf.Clamp((float)(t.Get("cooldown").CastToNumber() ?? 3), 0.5f, 30f),
                charge = Mathf.Clamp((float)(t.Get("charge").CastToNumber() ?? 0), 0f, 3f),
                hasActivate = hasActivate,
                techniques = techniques.ToArray(),
                passives = passives.ToArray(),
            };
            var passiveHow = t.Get("how_passive");
            if (passiveHow.Type == DataType.Table)
                foreach (var pair in passiveHow.Table.Pairs)
                    if (pair.Key.Type == DataType.String && pair.Value.Type == DataType.String)
                        meta.passiveHow[pair.Key.String] = pair.Value.String;
            var aura = t.Get("aura");
            if (aura.Type == DataType.Table)
            {
                var colorValue = aura.Table.Get("color");
                if (TryColor(colorValue, out var auraColor)) meta.auraColor = auraColor;
                else if (!colorValue.IsNil())
                {
                    error = $"hatsu.aura.color '{colorValue.ToPrintString()}' isn't a colour: use '#rrggbb', a colour name or {{ r, g, b }}.";
                    return false;
                }
                else if (System.Text.RegularExpressions.Regex.IsMatch(source, @"\baura\s*=\s*\{[^}]*\bcolor\s*="))
                {
                    error = "hatsu.aura.color came out empty. If it names a variable (like VIOLET), define that variable above the hatsu table: Lua runs top to bottom.";
                    return false;
                }
                if (aura.Table.Get("temper").Type == DataType.Number) meta.auraTemper = Mathf.Clamp01((float)aura.Table.Get("temper").Number);
                if (aura.Table.Get("size").Type == DataType.Number) meta.auraSize = Mathf.Clamp((float)aura.Table.Get("size").Number, 0.8f, 1.25f);
            }
            return true;
        }

        /// <summary>
        /// For checking a script outside the game: every nen.* call does nothing and returns nil (nen.recall returns its
        /// default), so a script that reads its memory at load time still validates.
        /// </summary>
        static Table StubApi(Script script)
        {
            var nen = new Table(script);
            var meta = new Table(script);
            meta["__index"] = DynValue.NewCallback((c, a) =>
            {
                bool recall = a.Count > 1 && a[1].Type == DataType.String && a[1].String == "recall";
                return DynValue.NewCallback((c2, args) => recall && args.Count > 1 ? args[1] : DynValue.Nil);
            });
            nen.MetaTable = meta;
            return nen;
        }

        /// <summary>Runs a Lua function as a coroutine with a step budget: a runaway loop is stopped, not hung on.</summary>
        static bool RunGuarded(Script script, DynValue fn, out string error, params DynValue[] args)
        {
            var state = Resume(NewGuardedCoroutine(script, fn), args, out error);
            if (state == RunState.Waiting)
            {
                error = "The script paused (coroutine.yield) while it was loading: only abilities, passives and callbacks can wait.";
                return false;
            }
            return state == RunState.Done;
        }

        /// <summary>
        /// Calls into the script with a given pool of power to spend. The call runs as a sequence: if it waits
        /// (nen.wait), it carries on later with the same power.
        /// </summary>
        bool Call(Use use, DynValue fn, params DynValue[] args)
        {
            if (script == null || fn == null || fn.Type != DataType.Function) return false;
            // A callback from a script that has since been replaced (Save & use while a shot was in flight): drop it.
            if (fn.Function.OwnerScript != script) return false;
            return Drive(new Sequence { co = NewGuardedCoroutine(script, fn), use = use ?? new Use(), started = clock }, args);
        }

        void Fail(string error)
        {
            LastError = error;
            Debug.LogWarning("[Hatsu] " + error);
            Log("ERROR " + error);
            GameSession.Instance.PushNotice($"Your Hatsu faltered: {error}  (its code is in the journal: Tab → Hatsu → Advanced)", 6f);
        }

        // ------------------------------------------------------------------ Using it

        void Update()
        {
            if (GameSession.Instance == null) return;
            clock += Time.deltaTime;
            RunTimers();
            RunSequences();
            RunDots();
            if (!Active) return;

            passive.power = Mathf.Min(PassiveCap, passive.power + PassiveRefill * Time.deltaTime);
            if (hooks.ContainsKey("on_tick") && clock >= nextTick)
            {
                nextTick = clock + TickInterval;
                Hook("on_tick", DynValue.NewNumber(TickInterval));
            }

            var session = GameSession.Instance;
            bool blocked = session.InputBlocked || player.Motor.Locked || player.Combat.IsDefeated;
            var input = player.Input;
            if (IsCharging)
            {
                player.Motor.MoveMultiplier = 0.3f;
                if (blocked) chargingSlot = -1;
                else if (!Held(input, chargingSlot)) Release();
                else if (hooks.ContainsKey("on_charge") && clock >= nextChargeHook)
                {
                    nextChargeHook = clock + 0.2f;
                    Hook("on_charge", DynValue.NewNumber(Charge), DynValue.NewString(abilities[chargingSlot].name ?? ""));
                }
                return;
            }
            if (blocked || player.Combat.IsAttacking) return;
            for (int slot = 0; slot < abilities.Length; slot++)
                if (abilities[slot] != null && Pressed(input, slot))
                {
                    TryUse(slot);
                    return;
                }
        }

        static bool Pressed(InputReader input, int slot) => slot == 0 ? input.HatsuPressed : input.TechniquePressed(slot - 1);
        static bool Held(InputReader input, int slot) => slot == 0 ? input.HatsuHeld : input.TechniqueHeld(slot - 1);

        /// <summary>Hatsu mastery a slot needs: the main ability (V) none, techniques 1–3 more and more. Practice ignores it.</summary>
        public static float RequiredMastery(int slot) =>
            slot <= 0 ? 0f : MasteryMilestones.HatsuTechniqueMastery[Mathf.Min(slot, MasteryMilestones.HatsuTechniqueMastery.Length) - 1];
        public bool SlotUnlocked(int slot) => HatsuPractice.Current != null || P.GetMastery(TechniqueId.Jajanken) >= RequiredMastery(slot);

        /// <summary>What an ability costs now (Signature Move makes every Hatsu cheaper).</summary>
        public float CostOf(Ability a) => a.cost * (P.HasBreakthrough(Breakthroughs.SignatureMove) ? Breakthroughs.SignatureCostFactor : 1f);

        void TryUse(int slot)
        {
            var a = abilities[slot];
            var session = GameSession.Instance;
            if (Time.time < a.cooldownUntil)
            {
                session.PushNotice($"{a.name} is still recovering ({a.CooldownRemaining:0.0}s).", 1.2f);
                return;
            }
            if (player.Aura.ZetsuActive)
            {
                session.PushNotice("Zetsu has sealed your aura — release it first (Z).", 2f);
                return;
            }
            if (!SlotUnlocked(slot))
            {
                session.PushNotice($"{a.name} isn't within your reach yet: master your Hatsu further ({P.GetMastery(TechniqueId.Jajanken):0} / {RequiredMastery(slot):0} mastery).", 2.5f);
                return;
            }
            if (player.Aura.Current < CostOf(a))
            {
                session.PushNotice($"Not enough aura for {a.name} ({CostOf(a):0} needed). Rest or sleep to recover it.", 2f);
                return;
            }
            if (a.charge > 0f)
            {
                chargingSlot = slot;
                chargeStart = Time.time;
                nextChargeHook = clock;
                ImpactEffects.ChantBeat(0);
                return;
            }
            Fire(a, 1f);
        }

        void Release()
        {
            var a = abilities[chargingSlot];
            float charge = Charge;
            chargingSlot = -1;
            player.Motor.MoveMultiplier = 1f;
            Fire(a, Mathf.Max(0.25f, charge));
        }

        void Fire(Ability a, float power)
        {
            if (!player.Aura.TrySpend(CostOf(a))) return;
            a.cooldownUntil = Time.time + a.cooldown;
            // What one use may deal in total: a heavy's worth per 10 aura spent, more with a vow, and more as it's mastered.
            var use = new Use { power = a.cost / 10f * (string.IsNullOrEmpty(Info.vow) ? 1f : 1.25f) * MasteryFactor(P.GetMastery(TechniqueId.Jajanken)) };
            canRefund = true;
            firing = a;
            Call(use, a.fn, DynValue.NewNumber(power));
            firing = null;
            if (!canRefund) return; // cancelled: no mastery for a use that didn't happen
            canRefund = false;
            if (!player.Aura.JajankenUnlocked) return; // practice: no mastery
            ImpactEffects.RenRaise(1.5f);
            P.ApplyMastery(TechniqueId.Jajanken, 0.6f + 0.6f * power);
            P.ApplyMastery(TechniqueId.Ren, 0.4f);
        }

        /// <summary>A Hatsu grows with use: up to 1.5x the power per use at mastery 100.</summary>
        public static float MasteryFactor(float mastery) => 1f + 0.5f * Mathf.Clamp01(mastery / 100f);

        void RunTimers()
        {
            for (int i = timers.Count - 1; i >= 0; i--)
            {
                if (i >= timers.Count) continue;
                var t = timers[i];
                if (clock < t.due) continue;
                t.remaining--;
                if (t.remaining <= 0) timers.RemoveAt(i);
                else t.due += t.interval;
                Call(t.use, t.fn);
            }
        }

        void RunDots()
        {
            for (int i = dots.Count - 1; i >= 0; i--)
            {
                var d = dots[i];
                if (d.target == null || !d.target.IsTargetable || d.ticks <= 0)
                {
                    dots.RemoveAt(i);
                    continue;
                }
                if (clock < d.next) continue;
                d.next += d.interval;
                d.ticks--;
                var use = new Use { power = d.perTick };
                var saved = current;
                current = use;
                Strike(d.target, d.perTick, 0f, 0f, quiet: true);
                current = saved;
            }
        }

        // ------------------------------------------------------------------ Passives

        void Hook(string name, params DynValue[] args)
        {
            if (!Active || hookDepth > 2 || !hooks.TryGetValue(name, out var fn)) return;
            hookDepth++;
            try { Call(passive, fn, args); }
            finally { hookDepth--; }
        }

        void OnEnemyHit(EnemyController e, HitInfo hit, HitResult result, float dealt)
        {
            if (striking || script == null || !hooks.ContainsKey("on_hit")) return;
            var info = new Table(script);
            info["damage"] = dealt;
            info["heavy"] = hit.heavy;
            info["ren"] = hit.ren;
            info["guarded"] = result == HitResult.Guarded;
            info["guard_broken"] = result == HitResult.GuardBroken;
            info["ambush"] = hit.ambush;
            info["technique"] = hit.technique.ToString();
            Hook("on_hit", DynValue.NewTable(Handle(script, e)), DynValue.NewTable(info));
        }

        void OnEnemyDefeated(EnemyController e)
        {
            marks.Remove(e);
            if (script == null || !hooks.ContainsKey("on_kill")) return;
            Hook("on_kill", DynValue.NewTable(Handle(script, e)));
        }

        void OnHurt(float amount, EnemyController attacker)
        {
            if (script == null || !hooks.ContainsKey("on_hurt")) return;
            Hook("on_hurt", DynValue.NewNumber(amount), attacker != null ? DynValue.NewTable(Handle(script, attacker)) : DynValue.Nil);
        }

        void OnAttack(PlayerCombat.AttackSpec spec)
        {
            if (script == null || !hooks.ContainsKey("on_attack") || spec == null) return;
            var info = new Table(script);
            info["heavy"] = spec.heavy;
            info["name"] = spec.name ?? "";
            var move = player.Combat.CurrentWeaponMove;
            if (move != null)
            {
                info["weapon"] = player.Combat.CurrentWeapon.WeaponKind;
                info["move"] = move.name;
            }
            Hook("on_attack", DynValue.NewTable(info));
        }

        void OnParried() => Hook("on_parry");
        void OnDodged() => Hook("on_dodge");

        /// <summary>A conjured shield soaks up damage first. Returns what gets through.</summary>
        public float Absorb(float damage)
        {
            if (Shield <= 0f) return damage;
            float soaked = Mathf.Min(shield, damage);
            shield -= soaked;
            DamageNumbers.Callout(transform.position + Vector3.up * 2f, shield > 0f ? "SHIELD" : "SHIELD BROKEN");
            if (shield <= 0f && shieldVisual != null) shieldVisual.End();
            return damage - soaked;
        }

        // ------------------------------------------------------------------ The nen API: helpers

        float StrikeDamage(float power)
        {
            var p = P;
            double maxOutput = p.GetAttribute(AttributeId.MaxOutput);
            float affinity = p.Hunter.nenType == NenType.Enhancer ? StatEffects.EnhancerStrikeMultiplier : 1.15f;
            return HeavyBase * power
                   * StatEffects.NenStrikeStrengthFactor(p.GetAttribute(AttributeId.Strength))
                   * StatEffects.RenDamageFactor(maxOutput, p.GetAttribute(AttributeId.ControlPrecision))
                   * StatEffects.HunterLevelDamageFactor(p.HunterLevel)
                   * Mathf.Lerp(0.8f, 1f, p.Fatigue.Readiness)
                   * affinity * DamageMultiplier;
        }

        /// <summary>Takes up to <paramref name="amount"/> power from the current use. Returns what it got.</summary>
        float Draw(float amount)
        {
            float got = Mathf.Clamp(amount, 0f, current.power);
            current.power -= got;
            return got;
        }

        /// <summary>Lands part of the current use's power on one opponent. Returns the damage dealt.</summary>
        float Strike(EnemyController target, float power, float stagger, float knockback, bool quiet = false)
        {
            if (target == null || !target.IsTargetable) return 0f;
            float allowed = Draw(Mathf.Clamp(power, 0f, 10f));
            if (allowed <= 0.01f)
            {
                if (!quiet) DamageNumbers.Callout(target.transform.position + Vector3.up * 2.2f, "SPENT");
                return 0f;
            }
            var hit = new HitInfo
            {
                damage = StrikeDamage(allowed), technique = TechniqueId.Jajanken, heavy = allowed >= 1.5f, ren = !quiet,
                renStagger = Mathf.Clamp(stagger, 0f, 3f), knockback = Mathf.Clamp(knockback, 0f, 12f),
            };
            striking = true;
            HitResult result;
            float dealt;
            try { result = target.ReceiveHit(hit, out dealt); }
            finally { striking = false; }
            player.Combat.Tracker?.RegisterPlayerHit(result, dealt, hit.heavy, true, target.IsVulnerable);
            DamageNumbers.Show(target.transform.position + Vector3.up * 1.5f, dealt, quiet ? DamageNumbers.Kind.Hit : DamageNumbers.Kind.Finisher);
            if (!quiet)
            {
                ImpactEffects.Hit(target.transform.position + Vector3.up * 0.6f, hit.heavy, true);
                HitFeedback.Impact(0.04f + 0.02f * allowed, 0.2f + 0.1f * allowed);
            }
            return dealt;
        }

        Table Handle(Script s, EnemyController e)
        {
            if (!ids.TryGetValue(e, out int id))
            {
                id = ids[e] = ++lastId;
                handles[id] = e;
            }
            Vector3 d = e.transform.position - transform.position;
            d.y = 0f;
            var t = new Table(s);
            t["id"] = id;
            t["name"] = e.DisplayName;
            t["x"] = e.transform.position.x;
            t["z"] = e.transform.position.z;
            t["distance"] = d.magnitude;
            t["hp"] = e.Health.Current;
            t["max_hp"] = e.Health.Max;
            t["open"] = e.IsVulnerable;
            t["attacking"] = e.IsTelegraphing && !e.IsGathering;
            t["time_to_impact"] = e.TimeToImpact;
            t["move"] = e.IsTelegraphing ? e.CurrentMove.ToString().ToLowerInvariant() : "";
            t["ken"] = e.KenUp;
            t["flaring"] = e.IsFlaring;
            t["guarding"] = e.IsGuarding;
            t["staggered"] = e.IsStaggered;
            t["slowed"] = e.TimeScale < 1f;
            t["rooted"] = e.IsRooted;
            t["exposed"] = e.ExposeFactor > 1f;
            t["weakened"] = e.WeakenFactor < 1f;
            t["boss"] = e.Health.Max >= 600f;
            return t;
        }

        EnemyController Resolve(DynValue v)
        {
            if (v.Type != DataType.Table) return null;
            var id = v.Table.Get("id");
            return id.Type == DataType.Number && handles.TryGetValue((int)id.Number, out var e) && e != null ? e : null;
        }

        HatsuConstruct ResolveObject(DynValue v)
        {
            if (v.Type != DataType.Table) return null;
            var id = v.Table.Get("object");
            return id.Type == DataType.Number && constructs.TryGetValue((int)id.Number, out var c) && c != null && c.Alive ? c : null;
        }

        /// <summary>"me", an opponent or a conjured object, as a transform (for tethers and following).</summary>
        Transform ResolveAnchor(DynValue v)
        {
            if (v.Type == DataType.String)
            {
                string name = v.String.Trim().ToLowerInvariant();
                return name == "me" ? transform : Bone(name);
            }
            var e = Resolve(v);
            if (e != null) return e.transform;
            var c = ResolveObject(v);
            return c != null ? c.transform : null;
        }

        Table ObjectHandle(Script s, HatsuConstruct c)
        {
            var t = new Table(s);
            t["object"] = c.Id;
            t["x"] = c.transform.position.x;
            t["z"] = c.transform.position.z;
            t["y"] = c.transform.position.y - transform.position.y;
            t["kind"] = c.Kind.ToString().ToLowerInvariant();
            t["seconds_left"] = c.LifeLeft;
            t["size"] = c.Size;
            t["held"] = c.Attached;
            return t;
        }

        static float Num(CallbackArguments a, int i, float fallback) =>
            a.Count > i && a[i].Type == DataType.Number ? (float)a[i].Number : fallback;

        static float Opt(DynValue table, string key, float fallback)
        {
            if (table.Type != DataType.Table) return fallback;
            var v = table.Table.Get(key);
            return v.Type == DataType.Number ? (float)v.Number : fallback;
        }

        static DynValue OptValue(DynValue table, string key) => table.Type == DataType.Table ? table.Table.Get(key) : DynValue.Nil;

        static DynValue Arg(CallbackArguments a, int i) => a.Count > i ? a[i] : DynValue.Nil;

        DynValue List(Script s, IEnumerable<EnemyController> enemies)
        {
            var list = new List<EnemyController>(enemies);
            list.Sort((a, b) => Distance(a).CompareTo(Distance(b)));
            var t = new Table(s);
            for (int i = 0; i < list.Count; i++) t[i + 1] = Handle(s, list[i]);
            return DynValue.NewTable(t);
        }

        float Distance(EnemyController e)
        {
            Vector3 d = e.transform.position - transform.position;
            d.y = 0f;
            return d.magnitude;
        }

        IEnumerable<EnemyController> Near(Vector3 center, float radius)
        {
            foreach (var e in EnemyController.All)
            {
                if (!e.IsTargetable) continue;
                Vector3 d = e.transform.position - center;
                d.y = 0f;
                if (d.magnitude <= radius + e.Radius) yield return e;
            }
        }

        IEnumerable<EnemyController> Ahead(float range, float halfAngle)
        {
            foreach (var e in EnemyController.All)
            {
                if (!e.IsTargetable) continue;
                Vector3 d = e.transform.position - transform.position;
                d.y = 0f;
                if (d.magnitude <= range + e.Radius && Vector3.Angle(transform.forward, d) <= halfAngle) yield return e;
            }
        }

        Color AuraColor => P.Hunter.auraColor;

        /// <summary>A colour from "#rrggbb", a colour name, or {r, g, b} (0–1 or 0–255).</summary>
        public static bool TryParseColor(DynValue v, out Color c) => TryColor(v, out c);

        static bool TryColor(DynValue v, out Color c)
        {
            c = default;
            if (v.Type == DataType.String) return ColorUtility.TryParseHtmlString(v.String.Trim(), out c);
            if (v.Type != DataType.Table) return false;
            float r = Opt(v, "r", 1f), g = Opt(v, "g", 1f), b = Opt(v, "b", 1f);
            if (r > 1f || g > 1f || b > 1f) { r /= 255f; g /= 255f; b /= 255f; }
            c = new Color(Mathf.Clamp01(r), Mathf.Clamp01(g), Mathf.Clamp01(b));
            return true;
        }

        /// <summary>A colour from "#rrggbb", a colour name, or {r, g, b} (0–1 or 0–255); the aura colour otherwise.</summary>
        Color ParseColor(DynValue v)
        {
            if (v.Type == DataType.String && ColorUtility.TryParseHtmlString(v.String.Trim(), out var c)) return c;
            if (v.Type == DataType.Table)
            {
                float r = Opt(v, "r", 1f), g = Opt(v, "g", 1f), b = Opt(v, "b", 1f);
                if (r > 1f || g > 1f || b > 1f) { r /= 255f; g /= 255f; b /= 255f; }
                return new Color(Mathf.Clamp01(r), Mathf.Clamp01(g), Mathf.Clamp01(b));
            }
            return AuraColor;
        }

        /// <summary>A point on the ground from opts: x/z, an "at" opponent/object/"me", or <paramref name="ahead"/> m in front.</summary>
        Vector3 Point(DynValue opts, float ahead)
        {
            var anchor = ResolveAnchor(OptValue(opts, "at"));
            if (anchor != null) return anchor.position;
            if (OptValue(opts, "x").Type == DataType.Number && OptValue(opts, "z").Type == DataType.Number)
                return new Vector3(Opt(opts, "x", 0f), transform.position.y, Opt(opts, "z", 0f));
            return transform.position + transform.forward * Opt(opts, "ahead", ahead);
        }

        /// <summary>Spends power for an effect that lasts: stronger and longer costs more. Returns the seconds it can afford.</summary>
        float PayForEffect(float strength, float seconds)
        {
            float wanted = 0.35f * Mathf.Max(0.05f, strength) * seconds;
            if (wanted <= 0f) return seconds;
            float got = Draw(wanted);
            return seconds * got / wanted;
        }

        /// <summary>The weapon the Hunter is holding in a fist (the right hand's first), or null.</summary>
        public HatsuConstruct HeldWeapon
        {
            get
            {
                HatsuConstruct best = null;
                var anim = BodyAnimator;
                var right = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
                foreach (var c in constructs.Values)
                {
                    if (c == null || !c.Alive || c.WeaponKind == null || !c.InFist) continue;
                    if (c.HeldBone == right) return c;
                    if (best == null) best = c;
                }
                return best;
            }
        }

        /// <summary>A swing of a held weapon cut <paramref name="foe"/>: its touch callback runs.</summary>
        public void WeaponStruck(HatsuConstruct weapon, EnemyController foe)
        {
            if (weapon != null && weapon.Alive && foe != null) weapon.Touched?.Invoke(foe);
        }

        HatsuConstruct Register(HatsuConstruct c)
        {
            c.Id = ++lastConstruct;
            constructs[c.Id] = c;
            c.Ended += () => constructs.Remove(c.Id);
            return c;
        }

        int LiveConstructs()
        {
            int n = 0;
            foreach (var c in constructs.Values)
                if (c != null && c.Alive) n++;
            return n;
        }

        static readonly Dictionary<string, PlayerAnimator.Gesture> Gestures = new Dictionary<string, PlayerAnimator.Gesture>
        {
            ["thrust"] = PlayerAnimator.Gesture.Thrust, ["punch"] = PlayerAnimator.Gesture.Thrust, ["strike"] = PlayerAnimator.Gesture.Thrust,
            ["jab"] = PlayerAnimator.Gesture.Jab, ["point"] = PlayerAnimator.Gesture.Jab,
            ["slam"] = PlayerAnimator.Gesture.Slam, ["ground"] = PlayerAnimator.Gesture.Slam, ["crouch"] = PlayerAnimator.Gesture.Slam,
            ["brace"] = PlayerAnimator.Gesture.Brace, ["guard"] = PlayerAnimator.Gesture.Brace,
            ["focus"] = PlayerAnimator.Gesture.Focus, ["charge"] = PlayerAnimator.Gesture.Focus, ["windup"] = PlayerAnimator.Gesture.Focus,
            ["leap"] = PlayerAnimator.Gesture.Leap, ["jump"] = PlayerAnimator.Gesture.Leap,
            ["evade"] = PlayerAnimator.Gesture.Evade, ["sidestep"] = PlayerAnimator.Gesture.Evade,
            ["kneel"] = PlayerAnimator.Gesture.Kneel, ["meditate"] = PlayerAnimator.Gesture.Kneel, ["none"] = PlayerAnimator.Gesture.None,
        };

        static readonly Dictionary<string, HatsuConstruct.Shape> Shapes = new Dictionary<string, HatsuConstruct.Shape>
        {
            ["spear"] = HatsuConstruct.Shape.Spear, ["lance"] = HatsuConstruct.Shape.Spear, ["arrow"] = HatsuConstruct.Shape.Spear, ["needle"] = HatsuConstruct.Shape.Spear,
            ["spikes"] = HatsuConstruct.Shape.Spikes, ["thorns"] = HatsuConstruct.Shape.Spikes, ["eruption"] = HatsuConstruct.Shape.Spikes,
            ["dome"] = HatsuConstruct.Shape.Dome, ["barrier"] = HatsuConstruct.Shape.Dome,
            ["star"] = HatsuConstruct.Shape.Star, ["shuriken"] = HatsuConstruct.Shape.Star,
            ["fist"] = HatsuConstruct.Shape.Fist, ["hand"] = HatsuConstruct.Shape.Fist,
            ["sphere"] = HatsuConstruct.Shape.Sphere, ["ball"] = HatsuConstruct.Shape.Sphere, ["orb"] = HatsuConstruct.Shape.Sphere,
            ["cube"] = HatsuConstruct.Shape.Cube, ["box"] = HatsuConstruct.Shape.Cube, ["wall"] = HatsuConstruct.Shape.Cube,
            ["ring"] = HatsuConstruct.Shape.Ring, ["zone"] = HatsuConstruct.Shape.Ring,
            ["pillar"] = HatsuConstruct.Shape.Pillar, ["column"] = HatsuConstruct.Shape.Pillar,
            ["blade"] = HatsuConstruct.Shape.Blade,
            ["disc"] = HatsuConstruct.Shape.Disc, ["circle"] = HatsuConstruct.Shape.Disc,
        };

        /// <summary>nen.conjure / nen.zone: builds the object, then wires its motion and callbacks from the options.</summary>
        DynValue Conjure(Script s, DynValue opts, HatsuConstruct.Shape? forced = null)
        {
            if (LiveConstructs() >= MaxConstructs) return DynValue.Nil;
            var shape = forced ?? (Shapes.TryGetValue((OptValue(opts, "shape").CastToString() ?? "sphere").Trim().ToLowerInvariant(), out var sh)
                ? sh : HatsuConstruct.Shape.Sphere);
            float size = Mathf.Clamp(Opt(opts, "size", Opt(opts, "radius", shape == HatsuConstruct.Shape.Ring ? 3f : 1f)), 0.1f, 12f);
            var dims = new Vector3(Mathf.Clamp(Opt(opts, "width", size), 0.1f, 12f), Mathf.Clamp(Opt(opts, "height", size), 0.1f, 8f),
                Mathf.Clamp(Opt(opts, "length", size), 0.1f, 12f));
            bool grounded = shape == HatsuConstruct.Shape.Ring || shape == HatsuConstruct.Shape.Disc || shape == HatsuConstruct.Shape.Pillar
                            || shape == HatsuConstruct.Shape.Spikes || shape == HatsuConstruct.Shape.Dome;
            float lift = Mathf.Clamp(Opt(opts, "lift", grounded ? 0f : 1.1f), -1f, 8f);
            Vector3 at = Point(opts, 1.5f);
            var atAnchor = ResolveAnchor(OptValue(opts, "at"));
            at.y = IsBone(atAnchor) ? atAnchor.position.y + Opt(opts, "lift", 0f) : transform.position.y + lift;
            float seconds = Mathf.Clamp(Opt(opts, "seconds", 3f), 0.1f, 20f);
            var built = BuildConstruct(opts, shape, at, dims, seconds, out string shapeError);
            if (built == null)
            {
                Log("nen.conjure: " + shapeError);
                return DynValue.Nil;
            }
            var c = Register(built);
            c.Face(transform.forward);

            // Motion: follow / orbit something, fly off, glide to a point, spin.
            var followAnchor = ResolveAnchor(OptValue(opts, "follow"));
            float orbit = Opt(opts, "orbit", 0f);
            if (IsBone(followAnchor)) c.transform.position = followAnchor.position; // orbit / hold at the bone's height
            if (IsBone(followAnchor) && orbit <= 0f)
            {
                // Held: a conjured sword in the hand, a crown on the head. It points along the limb.
                string boneName = OptValue(opts, "follow").String.Trim().ToLowerInvariant();
                var turn = new Vector3(Opt(opts, "pitch", 0f), Opt(opts, "yaw", 0f), Opt(opts, "roll", 0f));
                if (c.WeaponKind != null && (boneName == "right_hand" || boneName == "left_hand")
                    && HatsuWeapons.TryFist(BodyAnimator, boneName == "right_hand", out var fist))
                {
                    // Held where that weapon is held: a sword by its grip, a spear part-way up the shaft.
                    var profile = HatsuWeapons.ProfileFor(c.WeaponKind);
                    c.Attach(followAnchor, AimFrom(boneName), transform, Opt(opts, "grip", profile != null ? -profile.mainHold * c.WeaponScale : 0f),
                        turn, fist);
                }
                else
                    c.Attach(followAnchor, AimFrom(boneName), transform,
                        Opt(opts, "grip", shape == HatsuConstruct.Shape.Blade ? dims.z * 0.5f : 0f), turn);
                // A held weapon strikes when you swing it, not by standing next to someone (idle_touch = true: always).
                // A weapon in the fist touches whoever its swings cut (PlayerCombat says who).
                if (!OptValue(opts, "idle_touch").CastToBool())
                    c.TouchGate = c.InFist ? (Func<bool>)(() => false) : () => player != null && player.Combat != null && player.Combat.IsAttacking;
            }
            else if (orbit > 0f)
                c.Orbit(followAnchor != null ? followAnchor : transform, orbit, Opt(opts, "orbit_speed", 180f), Opt(opts, "angle", 0f));
            else if (followAnchor != null)
            {
                Vector3 local = followAnchor == transform ? new Vector3(Opt(opts, "side", 0f), 0f, Opt(opts, "ahead", 0f)) : Vector3.zero;
                c.Follow(followAnchor, local);
            }
            else if (Opt(opts, "speed", 0f) != 0f)
            {
                Vector3 dir = Quaternion.Euler(0f, Opt(opts, "angle", 0f), 0f) * transform.forward;
                var target = Resolve(OptValue(opts, "target"));
                if (target != null) dir = target.transform.position - at;
                dir.y = 0f;
                c.Fly(dir.normalized * Opt(opts, "speed", 0f));
            }
            if (Opt(opts, "spin", 0f) != 0f) c.Spin(Opt(opts, "spin", 0f));
            if (OptValue(opts, "glow").Type == DataType.Number) c.SetGlow(Opt(opts, "glow", 1.5f));
            if (OptValue(opts, "pulse").Type == DataType.Number) c.Pulse(Opt(opts, "pulse", 0.15f), Opt(opts, "pulse_rate", 1.5f));
            var trail = OptValue(opts, "trail");
            if (trail.CastToBool())
                c.AddTrail(trail.Type == DataType.Table ? ParseColor(OptValue(trail, "color")) : ParseColor(OptValue(opts, "color")),
                    Opt(trail, "width", Mathf.Min(1f, dims.x * 0.6f)), Opt(trail, "seconds", 0.4f));

            // Callbacks run on the power of the use that conjured it.
            var use = current;
            var touch = OptValue(opts, "touch");
            if (touch.Type == DataType.Function)
                c.Touched = e => { if (script != null) Call(use, touch, DynValue.NewTable(Handle(script, e)), DynValue.NewTable(ObjectHandle(script, c))); };
            var tick = OptValue(opts, "on_tick");
            if (tick.Type == DataType.Function)
            {
                c.TickInterval = Mathf.Clamp(Opt(opts, "every", 0.5f), 0.1f, 5f);
                c.Ticked = inside => { if (script != null) Call(use, tick, List(script, inside), DynValue.NewTable(ObjectHandle(script, c))); };
            }
            var end = OptValue(opts, "on_end");
            if (end.Type == DataType.Function)
                c.Ended += () => { if (script != null) Call(use, end, DynValue.NewTable(ObjectHandle(script, c))); };
            return DynValue.NewTable(ObjectHandle(s, c));
        }

        void Mark(EnemyController e, string name, float seconds)
        {
            if (!marks.TryGetValue(e, out var set)) marks[e] = set = new Dictionary<string, float>();
            set[name] = clock + seconds;
        }

        float MarkLeft(EnemyController e, string name) =>
            e != null && marks.TryGetValue(e, out var set) && set.TryGetValue(name, out float until) ? Mathf.Max(0f, until - clock) : 0f;

        // ------------------------------------------------------------------ Memory

        static string Encode(DynValue v)
        {
            switch (v.Type)
            {
                case DataType.Number: return "n:" + v.Number.ToString("R", CultureInfo.InvariantCulture);
                case DataType.Boolean: return v.Boolean ? "b:1" : "b:0";
                case DataType.String: return "s:" + (v.String.Length > 200 ? v.String.Substring(0, 200) : v.String);
                default: return null;
            }
        }

        static DynValue Decode(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length < 2) return DynValue.Nil;
            string body = s.Substring(2);
            switch (s[0])
            {
                case 'n': return double.TryParse(body, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? DynValue.NewNumber(d) : DynValue.Nil;
                case 'b': return DynValue.NewBoolean(body == "1");
                case 's': return DynValue.NewString(body);
                default: return DynValue.Nil;
            }
        }

        // ------------------------------------------------------------------ The nen API

        Table BuildApi(Script s)
        {
            var nen = new Table(s);
            void Fn(string name, Func<CallbackArguments, DynValue> f) => nen[name] = DynValue.NewCallback((c, a) => f(a));

            // --- Sensing
            Fn("enemies", a => List(s, Near(transform.position, Mathf.Clamp(Num(a, 0, 10f), 0f, 40f))));
            Fn("enemies_near", a =>
            {
                var anchor = ResolveAnchor(Arg(a, 0));
                Vector3 at = anchor != null ? anchor.position : new Vector3(Num(a, 0, transform.position.x), 0f, Num(a, 1, transform.position.z));
                float radius = Mathf.Clamp(anchor != null ? Num(a, 1, 4f) : Num(a, 2, 4f), 0f, 30f);
                return List(s, Near(at, radius));
            });
            Fn("ahead", a => List(s, Ahead(Mathf.Clamp(Num(a, 0, 4f), 0f, 30f), Mathf.Clamp(Num(a, 1, 45f), 1f, 180f))));
            Fn("nearest", a =>
            {
                EnemyController best = null;
                foreach (var e in Near(transform.position, Mathf.Clamp(Num(a, 0, 15f), 0f, 40f)))
                    if (best == null || Distance(e) < Distance(best)) best = e;
                if (player.Combat.LockTarget != null && player.Combat.LockTarget.IsTargetable) best = player.Combat.LockTarget;
                return best != null ? DynValue.NewTable(Handle(s, best)) : DynValue.Nil;
            });
            Fn("target", a =>
            {
                var e = player.Combat.LockTarget;
                return e != null && e.IsTargetable ? DynValue.NewTable(Handle(s, e)) : DynValue.Nil;
            });
            Fn("refresh", a =>
            {
                var e = Resolve(Arg(a, 0));
                return e != null && e.IsTargetable ? DynValue.NewTable(Handle(s, e)) : DynValue.Nil;
            });
            Fn("me", a =>
            {
                var t = new Table(s);
                t["x"] = transform.position.x;
                t["z"] = transform.position.z;
                t["facing_x"] = transform.forward.x;
                t["facing_z"] = transform.forward.z;
                t["hp"] = player.Health.Current;
                t["max_hp"] = player.Health.Max;
                t["aura"] = player.Aura.Current;
                t["max_aura"] = player.Aura.Capacity;
                t["stamina"] = player.Vitals.Stamina;
                t["ren"] = player.Aura.RenActive;
                t["ten"] = player.Aura.TenActive;
                t["in_fight"] = player.Combat.Tracker != null;
                t["shield"] = Shield;
                t["imbued"] = ImbuedHits;
                t["level"] = P.HunterLevel;
                t["type"] = P.Hunter.nenType.ToString();
                t["name"] = P.Hunter.name;
                return DynValue.NewTable(t);
            });
            Fn("stat", a =>
            {
                string name = (Arg(a, 0).CastToString() ?? "").Replace("_", "").Replace(" ", "");
                return Enum.TryParse(name, true, out AttributeId id) ? DynValue.NewNumber(P.GetAttribute(id)) : DynValue.Nil;
            });
            Fn("power_left", a => DynValue.NewNumber(current.power));
            Fn("mastery", a => DynValue.NewNumber(P.GetMastery(TechniqueId.Jajanken)));
            Fn("time", a => DynValue.NewNumber(clock));
            Fn("distance", a =>
            {
                var from = ResolveAnchor(Arg(a, 0));
                var to = ResolveAnchor(Arg(a, 1));
                if (from == null || to == null) return DynValue.Nil;
                Vector3 d = to.position - from.position;
                d.y = 0f;
                return DynValue.NewNumber(d.magnitude);
            });

            // --- Acting on opponents
            Fn("strike", a =>
            {
                var opts = Arg(a, 2);
                return DynValue.NewNumber(Strike(Resolve(Arg(a, 0)), Num(a, 1, 1f), Opt(opts, "stagger", 0.3f), Opt(opts, "knockback", 2f)));
            });
            Fn("burst", a =>
            {
                Vector3 at = new Vector3(Num(a, 0, transform.position.x), transform.position.y, Num(a, 1, transform.position.z));
                float radius = Mathf.Clamp(Num(a, 2, 3f), 0.5f, 8f), power = Num(a, 3, 1f);
                var opts = Arg(a, 4);
                int count = 0;
                foreach (var e in new List<EnemyController>(Near(at, radius)))
                {
                    Strike(e, power, Opt(opts, "stagger", 0.4f), Opt(opts, "knockback", 3f));
                    count++;
                }
                ImpactEffects.Ko(at + Vector3.up * 0.4f);
                return DynValue.NewNumber(count);
            });
            Fn("beam", a =>
            {
                var opts = Arg(a, 0);
                float range = Mathf.Clamp(Opt(opts, "range", 12f), 1f, 30f), width = Mathf.Clamp(Opt(opts, "width", 1f), 0.2f, 4f);
                Vector3 dir = Quaternion.Euler(0f, Opt(opts, "angle", 0f), 0f) * transform.forward;
                var target = Resolve(OptValue(opts, "target"));
                if (target != null) dir = target.transform.position - transform.position;
                dir.y = 0f;
                dir.Normalize();
                Vector3 from = transform.position;
                int count = 0;
                foreach (var e in new List<EnemyController>(EnemyController.All))
                {
                    if (!e.IsTargetable) continue;
                    Vector3 d = e.transform.position - from;
                    d.y = 0f;
                    float along = Vector3.Dot(d, dir);
                    if (along < 0f || along > range + e.Radius) continue;
                    if ((d - dir * along).magnitude > width * 0.5f + e.Radius) continue;
                    Strike(e, Opt(opts, "power", 1f), Opt(opts, "stagger", 0.3f), Opt(opts, "knockback", 2f));
                    count++;
                }
                Vector3 up = Vector3.up * 1.1f;
                var origin = ResolveAnchor(OptValue(opts, "from"));
                Vector3 start = origin != null ? origin.position + (IsBone(origin) ? Vector3.zero : up) : from + up + dir * 0.5f;
                Register(HatsuConstruct.CreateFlashLine(start, from + up + dir * range, ParseColor(OptValue(opts, "color")), width * 0.6f));
                ImpactEffects.Swing(true);
                return DynValue.NewNumber(count);
            });
            Fn("stagger", a =>
            {
                var e = Resolve(Arg(a, 0));
                if (e == null) return DynValue.Nil;
                float seconds = PayForEffect(0.86f, Mathf.Clamp(Num(a, 1, 1f), 0f, 3f)); // 0.3 power a second, as before
                if (seconds > 0.05f) e.Stagger(seconds);
                return DynValue.NewNumber(seconds);
            });
            Fn("push", a =>
            {
                var e = Resolve(Arg(a, 0));
                if (e == null) return DynValue.Nil;
                Vector3 to = new Vector3(Num(a, 1, 0f), 0f, Num(a, 2, 0f)) - e.transform.position;
                to.y = 0f;
                // A positive force pushes away from the point; a negative one pulls toward it.
                float force = Mathf.Clamp(Num(a, 3, 6f), -15f, 15f);
                e.Push(-to.normalized * force);
                return DynValue.Nil;
            });
            Fn("pull", a =>
            {
                var e = Resolve(Arg(a, 0));
                if (e == null) return DynValue.Nil;
                Vector3 to = transform.position - e.transform.position;
                to.y = 0f;
                e.Push(to.normalized * Mathf.Clamp(Num(a, 1, 8f), 0f, 15f));
                return DynValue.Nil;
            });
            Fn("slow", a =>
            {
                var e = Resolve(Arg(a, 0));
                if (e == null) return DynValue.Nil;
                float factor = Mathf.Clamp(Num(a, 1, 0.5f), 0.2f, 1f);
                float seconds = PayForEffect(1f - factor, Mathf.Clamp(Num(a, 2, 3f), 0f, 10f));
                e.Slow(factor, seconds);
                return DynValue.NewNumber(seconds);
            });
            Fn("root", a =>
            {
                var e = Resolve(Arg(a, 0));
                if (e == null) return DynValue.Nil;
                float seconds = PayForEffect(0.6f, Mathf.Clamp(Num(a, 1, 2f), 0f, 6f));
                e.Root(seconds);
                return DynValue.NewNumber(seconds);
            });
            Fn("expose", a =>
            {
                var e = Resolve(Arg(a, 0));
                if (e == null) return DynValue.Nil;
                float factor = Mathf.Clamp(Num(a, 1, 1.25f), 1f, 1.6f);
                float seconds = PayForEffect((factor - 1f) * 2f, Mathf.Clamp(Num(a, 2, 4f), 0f, 10f));
                e.Expose(factor, seconds);
                return DynValue.NewNumber(seconds);
            });
            Fn("weaken", a =>
            {
                var e = Resolve(Arg(a, 0));
                if (e == null) return DynValue.Nil;
                float factor = Mathf.Clamp(Num(a, 1, 0.7f), 0.4f, 1f);
                float seconds = PayForEffect(1f - factor, Mathf.Clamp(Num(a, 2, 4f), 0f, 10f));
                e.Weaken(factor, seconds);
                return DynValue.NewNumber(seconds);
            });
            Fn("dot", a =>
            {
                var e = Resolve(Arg(a, 0));
                if (e == null) return DynValue.Nil;
                float total = Draw(Mathf.Clamp(Num(a, 1, 1f), 0f, 10f));
                float seconds = Mathf.Clamp(Num(a, 2, 3f), 0.5f, 10f);
                float every = Mathf.Clamp(Opt(Arg(a, 3), "every", 0.5f), 0.2f, 2f);
                int ticks = Mathf.Max(1, Mathf.RoundToInt(seconds / every));
                // Over time is worth a little more than all at once: you pay with waiting.
                if (total > 0f) dots.Add(new Dot { target = e, perTick = total * 1.2f / ticks, ticks = ticks, interval = every, next = clock + every });
                return DynValue.NewNumber(total);
            });
            Fn("mark", a =>
            {
                var e = Resolve(Arg(a, 0));
                if (e == null) return DynValue.Nil;
                string name = Arg(a, 1).CastToString() ?? "mark";
                float seconds = Mathf.Clamp(Num(a, 2, 10f), 0.1f, 120f);
                Mark(e, name, seconds);
                var opts = Arg(a, 3);
                if (!(OptValue(opts, "show").Type == DataType.Boolean && !OptValue(opts, "show").Boolean) && LiveConstructs() < MaxConstructs)
                {
                    var c = Register(HatsuConstruct.Create(HatsuConstruct.Shape.Sphere, e.transform.position, Vector3.one * 0.3f,
                        ParseColor(OptValue(opts, "color")), Mathf.Min(seconds, 20f)));
                    // Above the head, whatever the opponent's size.
                    var body = e.GetComponent<CharacterController>();
                    c.Follow(e.transform, Vector3.up * (body != null ? body.height + 0.4f : 2.4f));
                }
                return DynValue.Nil;
            });
            Fn("marked", a =>
            {
                float left = MarkLeft(Resolve(Arg(a, 0)), Arg(a, 1).CastToString() ?? "mark");
                return left > 0f ? DynValue.NewNumber(left) : DynValue.False;
            });
            Fn("unmark", a =>
            {
                var e = Resolve(Arg(a, 0));
                if (e != null && marks.TryGetValue(e, out var set)) set.Remove(Arg(a, 1).CastToString() ?? "mark");
                return DynValue.Nil;
            });
            Fn("projectile", a =>
            {
                var opts = Arg(a, 0);
                if (opts.Type != DataType.Table) return DynValue.Nil;
                float angle = Opt(opts, "angle", 0f);
                Vector3 dir = Quaternion.Euler(0f, angle, 0f) * transform.forward;
                var target = Resolve(opts.Table.Get("target"));
                var fromAnchor = ResolveAnchor(opts.Table.Get("from"));
                Vector3 origin = fromAnchor == null ? transform.position + transform.forward * 0.6f + Vector3.up * 1.1f
                    : fromAnchor.position + (IsBone(fromAnchor) ? Vector3.zero : Vector3.up * 1.1f);
                if (target != null) dir = target.transform.position + Vector3.up * 1.1f - origin;
                float power = Opt(opts, "power", 1f), stagger = Opt(opts, "stagger", 0.3f), knock = Opt(opts, "knockback", 2f);
                var onHit = opts.Table.Get("on_hit");
                var use = current;
                AuraShot.LaunchCustom(player.Combat, origin, dir, ParseColor(opts.Table.Get("color")),
                    Opt(opts, "size", 0.5f), Opt(opts, "speed", 20f), Mathf.Clamp(Opt(opts, "range", 20f), 2f, 40f),
                    (hit, point) =>
                    {
                        var saved = current;
                        current = use;
                        try { if (hit != null) Strike(hit, power, stagger, knock); }
                        finally { current = saved; }
                        if (onHit.Type == DataType.Function && script != null)
                        {
                            var p = new Table(script);
                            p["x"] = point.x;
                            p["z"] = point.z;
                            Call(use, onHit, hit != null ? DynValue.NewTable(Handle(script, hit)) : DynValue.Nil, DynValue.NewTable(p));
                        }
                    });
                return DynValue.Nil;
            });

            // --- Conjuring
            Fn("conjure", a => Conjure(s, Arg(a, 0)));
            Fn("zone", a => Conjure(s, Arg(a, 0), HatsuConstruct.Shape.Ring));
            Fn("tether", a =>
            {
                var from = ResolveAnchor(Arg(a, 0));
                var to = ResolveAnchor(Arg(a, 1));
                if (from == null || to == null || LiveConstructs() >= MaxConstructs) return DynValue.Nil;
                var opts = Arg(a, 2);
                var c = Register(HatsuConstruct.CreateLine(from, to, ParseColor(OptValue(opts, "color")), Opt(opts, "width", 0.12f),
                    Mathf.Clamp(Opt(opts, "seconds", 3f), 0.4f, 20f), IsBone(from) ? 0f : 1.1f, IsBone(to) ? 0f : 1.1f));
                return DynValue.NewTable(ObjectHandle(s, c));
            });
            Fn("move", a =>
            {
                var c = ResolveObject(Arg(a, 0));
                if (c == null) return DynValue.False;
                var anchor = ResolveAnchor(Arg(a, 1));
                Vector3 to = anchor != null ? anchor.position : new Vector3(Num(a, 1, c.transform.position.x), 0f, Num(a, 2, c.transform.position.z));
                c.GlideTo(to, Mathf.Clamp(anchor != null ? Num(a, 2, 0.4f) : Num(a, 3, 0.4f), 0.05f, 10f));
                return DynValue.True;
            });
            Fn("launch", a =>
            {
                var c = ResolveObject(Arg(a, 0));
                if (c == null) return DynValue.False;
                var target = Resolve(Arg(a, 1));
                Vector3 dir = target != null ? target.transform.position - c.transform.position
                    : Quaternion.Euler(0f, Num(a, 1, 0f), 0f) * transform.forward;
                dir.y = 0f;
                c.Fly(dir.normalized * Mathf.Clamp(Num(a, 2, 15f), 1f, 40f));
                return DynValue.True;
            });
            Fn("remove", a =>
            {
                var c = ResolveObject(Arg(a, 0));
                if (c != null) c.End();
                return DynValue.Nil;
            });
            Fn("where", a =>
            {
                var c = ResolveObject(Arg(a, 0));
                return c != null ? DynValue.NewTable(ObjectHandle(s, c)) : DynValue.Nil;
            });

            // --- Acting on yourself
            Fn("heal", a =>
            {
                float amount = Mathf.Clamp(Num(a, 0, 10f), 0f, player.Health.Max * 0.4f);
                // Healing is paid for too: 15 health per power.
                float paid = Draw(amount / 15f) * 15f;
                player.Health.Heal(paid);
                return DynValue.NewNumber(paid);
            });
            Fn("buff", a =>
            {
                var opts = Arg(a, 0);
                damageBuff = Mathf.Clamp(Opt(opts, "damage", 1f), 0.5f, 1.6f);
                speedBuff = Mathf.Clamp(Opt(opts, "speed", 1f), 0.5f, 1.5f);
                defenseBuff = Mathf.Clamp(Opt(opts, "defense", 1f), 0.4f, 1.5f); // damage taken
                buffUntil = Time.time + Mathf.Clamp(Opt(opts, "seconds", 5f), 0f, 15f);
                return DynValue.Nil;
            });
            Fn("shield", a =>
            {
                float wanted = Mathf.Clamp(Num(a, 0, 30f), 0f, player.Health.Max);
                float amount = Draw(wanted / 15f) * 15f; // 15 points of shield per power
                if (amount <= 0f) return DynValue.NewNumber(0);
                shield = amount;
                shieldUntil = Time.time + Mathf.Clamp(Num(a, 1, 6f), 0.5f, 20f);
                if (shieldVisual != null) shieldVisual.End();
                shieldVisual = ShieldVisual(Arg(a, 2), shieldUntil - Time.time);
                if (shieldVisual != null) Register(shieldVisual);
                return DynValue.NewNumber(amount);
            });
            Fn("dash", a =>
            {
                float distance = Mathf.Clamp(Num(a, 0, 4f), -8f, 8f);
                var cc = GetComponent<CharacterController>();
                if (cc != null) cc.Move(transform.forward * distance);
                ImpactEffects.Dodge();
                return DynValue.Nil;
            });
            Fn("blink", a =>
            {
                // Vanish and reappear up to 10 m away (behind an opponent, at a conjured object…). Costs half a power.
                var anchor = ResolveAnchor(Arg(a, 0));
                Vector3 to = anchor != null ? anchor.position - anchor.forward * Num(a, 1, 1.2f)
                    : a.Count >= 2 ? new Vector3(Num(a, 0, 0f), transform.position.y, Num(a, 1, 0f))
                    : transform.position + transform.forward * Num(a, 0, 5f);
                Vector3 d = to - transform.position;
                d.y = 0f;
                if (d.magnitude > 10f) d = d.normalized * 10f;
                if (Draw(0.5f) < 0.5f) return DynValue.False;
                ImpactEffects.PerfectDodge(transform.position + Vector3.up * 0.3f);
                player.Motor.Teleport(transform.position + d + Vector3.up * 0.1f, anchor != null && anchor != transform
                    ? Quaternion.LookRotation(Flat(anchor.position - (transform.position + d))).eulerAngles.y : transform.eulerAngles.y);
                ImpactEffects.Dodge();
                return DynValue.True;
            });
            Fn("face", a =>
            {
                var anchor = ResolveAnchor(Arg(a, 0));
                if (anchor == null) return DynValue.Nil;
                var d = Flat(anchor.position - transform.position);
                if (d.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(d);
                return DynValue.Nil;
            });
            Fn("spend", a =>
            {
                float amount = Mathf.Clamp(Num(a, 0, 0f), 0f, 200f);
                bool ok = player.Aura.TrySpend(amount);
                if (ok) current.power += amount / 10f;
                return DynValue.NewBoolean(ok);
            });
            Fn("cancel", a =>
            {
                // The use fizzled (no target, a vow not kept): give the aura back and allow it again at once.
                if (canRefund && firing != null)
                {
                    canRefund = false;
                    P.SetAuraCurrent(player.Aura.Current + CostOf(firing), player.Aura.Capacity);
                    firing.cooldownUntil = Time.time;
                    current.power = 0f;
                }
                return DynValue.Nil;
            });

            // --- Time
            Fn("after", a =>
            {
                if (timers.Count < MaxTimers && a.Count > 1 && a[1].Type == DataType.Function)
                    timers.Add(new Timer { due = clock + Mathf.Clamp(Num(a, 0, 0.5f), 0f, 30f), remaining = 1, fn = a[1], use = current });
                return DynValue.Nil;
            });
            Fn("every", a =>
            {
                if (timers.Count < MaxTimers && a.Count > 2 && a[2].Type == DataType.Function)
                {
                    float interval = Mathf.Clamp(Num(a, 0, 0.5f), 0.1f, 10f);
                    timers.Add(new Timer { due = clock + interval, interval = interval, remaining = Mathf.Clamp((int)Num(a, 1, 3f), 1, 60), fn = a[2], use = current });
                }
                return DynValue.Nil;
            });

            // --- Memory (saved with the game)
            Fn("store", a =>
            {
                string key = Arg(a, 0).CastToString();
                if (string.IsNullOrEmpty(key)) return DynValue.False;
                var h = P.Hunter;
                int i = h.memoryKeys.IndexOf(key);
                string value = Encode(Arg(a, 1));
                if (value == null)
                {
                    if (i >= 0) { h.memoryKeys.RemoveAt(i); h.memoryValues.RemoveAt(i); }
                    return DynValue.True;
                }
                if (i >= 0) h.memoryValues[i] = value;
                else if (h.memoryKeys.Count < MaxMemory) { h.memoryKeys.Add(key); h.memoryValues.Add(value); }
                else return DynValue.False;
                return DynValue.True;
            });
            Fn("recall", a =>
            {
                string key = Arg(a, 0).CastToString();
                var h = P.Hunter;
                int i = key != null ? h.memoryKeys.IndexOf(key) : -1;
                return i >= 0 ? Decode(h.memoryValues[i]) : Arg(a, 1);
            });

            // --- Show
            Fn("say", a =>
            {
                GameSession.Instance.PushNotice(Arg(a, 0).CastToString() ?? "", 2.5f);
                return DynValue.Nil;
            });
            Fn("callout", a =>
            {
                var anchor = ResolveAnchor(Arg(a, 1));
                DamageNumbers.Callout((anchor != null ? anchor.position : transform.position) + Vector3.up * 2.4f, Arg(a, 0).CastToString() ?? "");
                return DynValue.Nil;
            });
            Fn("flash", a =>
            {
                var anchor = ResolveAnchor(Arg(a, 0));
                Vector3 at = anchor != null ? anchor.position
                    : a.Count >= 2 ? new Vector3(Num(a, 0, 0f), transform.position.y, Num(a, 1, 0f)) : transform.position;
                ImpactEffects.Ko(at + Vector3.up * 0.6f);
                HitFeedback.Shake(0.25f);
                return DynValue.Nil;
            });
            Fn("shake", a =>
            {
                HitFeedback.Shake(Mathf.Clamp(Num(a, 0, 0.3f), 0f, 1f));
                return DynValue.Nil;
            });
            Fn("slowmo", a =>
            {
                HitFeedback.SlowMotion(Mathf.Clamp(Num(a, 0, 0.5f), 0.3f, 1f), Mathf.Clamp(Num(a, 1, 0.4f), 0f, 1f));
                return DynValue.Nil;
            });
            AddExpressionApi(s, nen);
            AddFlowApi(s, nen);
            AddBodyApi(s, nen);
            GuardUnknownNames(s, nen);
            return nen;
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }
    }
}
