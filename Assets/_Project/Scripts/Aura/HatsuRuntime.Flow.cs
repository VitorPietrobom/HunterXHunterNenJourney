using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using MoonSharp.Interpreter;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// How a Hatsu flows: sequences (nen.wait pauses an ability, a passive or a callback and carries on later, so a move
    /// reads top to bottom instead of as nested timers), the body as anchors ('right_hand', 'head'...), reshaping
    /// conjured things after the fact (nen.morph), and catching misspelled nen.* names when the script is imported.
    /// </summary>
    public partial class HatsuRuntime
    {
        const int MaxSequences = 16;
        const float MaxSequenceSeconds = 60f, MaxWait = 10f;

        /// <summary>One running call into the script: it may pause (nen.wait) and resume later on the same power.</summary>
        class Sequence
        {
            public DynValue co;
            public Use use;
            public float due, started;
        }

        readonly List<Sequence> sequences = new List<Sequence>();
        /// <summary>The sequence running right now (null while the script loads: it can't wait then).</summary>
        Sequence running;
        float pendingWait = -1f;

        public enum RunState { Done, Waiting, Failed }

        static DynValue NewGuardedCoroutine(Script s, DynValue fn)
        {
            var co = s.CreateCoroutine(fn);
            co.Coroutine.AutoYieldCounter = StepBudget;
            return co;
        }

        /// <summary>
        /// Resumes a guarded coroutine: Done when it finished, Waiting when it paused (nen.wait or coroutine.yield),
        /// Failed with the error when it broke or ran past its step budget.
        /// </summary>
        public static RunState Resume(DynValue co, DynValue[] args, out string error)
        {
            error = null;
            try
            {
                co.Coroutine.Resume(args ?? Array.Empty<DynValue>());
                switch (co.Coroutine.State)
                {
                    case CoroutineState.Dead: return RunState.Done;
                    case CoroutineState.Suspended: return RunState.Waiting;
                    default:
                        error = "The Hatsu ran too long (an endless loop?) and was stopped.";
                        return RunState.Failed;
                }
            }
            catch (InterpreterException e)
            {
                error = e.DecoratedMessage ?? e.Message;
                return RunState.Failed;
            }
        }

        /// <summary>A guarded coroutine for tests and tools: runs <paramref name="fn"/> with the same step budget.</summary>
        public static DynValue GuardedCoroutine(Script s, DynValue fn) => NewGuardedCoroutine(s, fn);

        bool Drive(Sequence seq, DynValue[] args)
        {
            var savedUse = current;
            var savedSeq = running;
            current = seq.use;
            running = seq;
            pendingWait = -1f;
            try
            {
                var state = Resume(seq.co, args, out var error);
                if (state == RunState.Failed)
                {
                    Fail(error);
                    return false;
                }
                if (state == RunState.Done) return true;
                float wait = Mathf.Max(0f, pendingWait); // a bare coroutine.yield waits a frame
                pendingWait = -1f;
                if (sequences.Count >= MaxSequences)
                {
                    Fail($"Too many Hatsu sequences were waiting at once (at most {MaxSequences}); the newest was stopped.");
                    return false;
                }
                seq.due = clock + wait;
                sequences.Add(seq);
                return true;
            }
            finally
            {
                current = savedUse;
                running = savedSeq;
            }
        }

        void RunSequences()
        {
            if (sequences.Count == 0) return;
            List<Sequence> due = null;
            for (int i = 0; i < sequences.Count; i++)
                if (clock >= sequences[i].due) (due ??= new List<Sequence>()).Add(sequences[i]);
            if (due == null) return;
            foreach (var seq in due)
            {
                sequences.Remove(seq);
                if (script != null) Drive(seq, null);
            }
        }

        // ------------------------------------------------------------------ The body as anchors

        static readonly Dictionary<string, HumanBodyBones> BoneNames = new Dictionary<string, HumanBodyBones>
        {
            ["right_hand"] = HumanBodyBones.RightHand, ["left_hand"] = HumanBodyBones.LeftHand,
            ["right_elbow"] = HumanBodyBones.RightLowerArm, ["left_elbow"] = HumanBodyBones.LeftLowerArm,
            ["right_foot"] = HumanBodyBones.RightFoot, ["left_foot"] = HumanBodyBones.LeftFoot,
            ["right_knee"] = HumanBodyBones.RightLowerLeg, ["left_knee"] = HumanBodyBones.LeftLowerLeg,
            ["head"] = HumanBodyBones.Head, ["chest"] = HumanBodyBones.Chest, ["hips"] = HumanBodyBones.Hips,
        };

        /// <summary>What a held thing points away from: a hand points along the forearm, a foot along the shin.</summary>
        static readonly Dictionary<string, HumanBodyBones> AimBones = new Dictionary<string, HumanBodyBones>
        {
            ["right_hand"] = HumanBodyBones.RightLowerArm, ["left_hand"] = HumanBodyBones.LeftLowerArm,
            ["right_elbow"] = HumanBodyBones.RightUpperArm, ["left_elbow"] = HumanBodyBones.LeftUpperArm,
            ["right_foot"] = HumanBodyBones.RightLowerLeg, ["left_foot"] = HumanBodyBones.LeftLowerLeg,
            ["right_knee"] = HumanBodyBones.RightUpperLeg, ["left_knee"] = HumanBodyBones.LeftUpperLeg,
        };

        Animator BodyAnimator => player != null && player.Animation != null ? player.Animation.Animator : null;

        /// <summary>A body part of the Hunter by name ('right_hand', 'head'...), or null.</summary>
        Transform Bone(string name)
        {
            if (string.IsNullOrEmpty(name) || !BoneNames.TryGetValue(name, out var bone)) return null;
            var anim = BodyAnimator;
            if (anim == null || !anim.isHuman) return null;
            var t = anim.GetBoneTransform(bone);
            if (t == null && bone == HumanBodyBones.Chest) t = anim.GetBoneTransform(HumanBodyBones.Spine);
            return t;
        }

        /// <summary>A hand's knuckles, for holding a weapon in the fist: index, little and middle proximal bones.</summary>
        bool TryFist(string hand, out Transform index, out Transform little, out Transform middle)
        {
            index = little = middle = null;
            var anim = BodyAnimator;
            if (anim == null || !anim.isHuman) return false;
            bool right = hand == "right_hand";
            if (!right && hand != "left_hand") return false;
            index = anim.GetBoneTransform(right ? HumanBodyBones.RightIndexProximal : HumanBodyBones.LeftIndexProximal);
            little = anim.GetBoneTransform(right ? HumanBodyBones.RightLittleProximal : HumanBodyBones.LeftLittleProximal);
            middle = anim.GetBoneTransform(right ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
            return index != null && little != null;
        }

        Transform AimFrom(string name)
        {
            name = (name ?? "").Trim().ToLowerInvariant();
            var anim = BodyAnimator;
            return anim != null && anim.isHuman && AimBones.TryGetValue(name, out var b) ? anim.GetBoneTransform(b) : null;
        }

        /// <summary>True for one of the Hunter's own bones (not the Hunter as a whole, a foe or an object).</summary>
        bool IsBone(Transform t) => t != null && t != transform && t.IsChildOf(transform);

        // ------------------------------------------------------------------ The flow API

        void AddFlowApi(Script s, Table nen)
        {
            void Fn(string name, Func<CallbackArguments, DynValue> f) => nen[name] = DynValue.NewCallback((c, a) => f(a));

            Fn("wait", a =>
            {
                if (running == null)
                    throw new ScriptRuntimeException("nen.wait works inside an ability, a passive or a callback, not while the script loads.");
                float seconds = Mathf.Clamp(Num(a, 0, 0f), 0f, MaxWait);
                if (clock + seconds - running.started > MaxSequenceSeconds)
                    throw new ScriptRuntimeException($"A Hatsu sequence can last {MaxSequenceSeconds:0} s at most: for something that never ends, use hatsu.on_tick or nen.every.");
                pendingWait = seconds;
                return DynValue.NewYieldReq(Array.Empty<DynValue>());
            });
            Fn("morph", a =>
            {
                var c = ResolveObject(Arg(a, 0));
                if (c == null) return DynValue.False;
                var opts = Arg(a, 1);
                var color = OptValue(opts, "color");
                var partsColor = OptValue(opts, "parts_color");
                c.SetColor(color.IsNil() ? (Color?)null : ParseColor(color), partsColor.IsNil() ? (Color?)null : ParseColor(partsColor));
                if (OptValue(opts, "size").Type == DataType.Number) c.Resize(Opt(opts, "size", 1f), Mathf.Clamp(Opt(opts, "over", 0f), 0f, 10f));
                if (OptValue(opts, "glow").Type == DataType.Number) c.SetGlow(Opt(opts, "glow", 1.5f));
                if (OptValue(opts, "spin").Type == DataType.Number) c.Spin(Opt(opts, "spin", 0f));
                if (OptValue(opts, "pulse").Type == DataType.Number) c.Pulse(Opt(opts, "pulse", 0.15f), Opt(opts, "pulse_rate", 1.5f));
                if (OptValue(opts, "seconds").Type == DataType.Number) c.SetLifeLeft(Opt(opts, "seconds", 3f));
                return DynValue.True;
            });
            Fn("objects", a =>
            {
                var live = new List<HatsuConstruct>();
                foreach (var c in constructs.Values)
                    if (c != null && c.Alive && c != shieldVisual) live.Add(c);
                live.Sort((x, y) => x.Id.CompareTo(y.Id));
                var t = new Table(s);
                for (int i = 0; i < live.Count; i++) t[i + 1] = ObjectHandle(s, live[i]);
                return DynValue.NewTable(t);
            });
            Fn("cooldown", a =>
            {
                var ability = Slot((int)Num(a, 0, 0f));
                return ability != null ? DynValue.NewNumber(ability.CooldownRemaining) : DynValue.Nil;
            });
            Fn("angle_to", a =>
            {
                var p = PointOf(Arg(a, 0));
                if (!p.HasValue) return DynValue.Nil;
                var d = Flat(p.Value - transform.position);
                return d.sqrMagnitude < 1e-4f ? DynValue.NewNumber(0) : DynValue.NewNumber(Vector3.SignedAngle(Flat(transform.forward), d, Vector3.up));
            });
        }

        // ------------------------------------------------------------------ Catching misspelled names

        /// <summary>Every name the nen table has. A test keeps it in step with what BuildApi registers.</summary>
        static readonly string[] ApiNames =
        {
            // sense
            "enemies", "enemies_near", "ahead", "nearest", "target", "refresh", "me", "stat", "power_left", "mastery", "time",
            "distance", "angle_to", "cooldown",
            // hit and bind
            "strike", "burst", "beam", "projectile", "dot", "stagger", "push", "pull", "slow", "root", "expose", "weaken",
            "mark", "marked", "unmark",
            // conjure
            "conjure", "zone", "tether", "move", "launch", "remove", "where", "morph", "objects",
            // self
            "heal", "buff", "shield", "dash", "blink", "face", "spend", "cancel",
            // time and memory
            "after", "every", "wait", "store", "recall",
            // your fists and your screen
            "imbue", "hud",
            // show, sound, move, effects
            "say", "callout", "flash", "shake", "slowmo", "sound", "melody", "sounds", "animate", "pose", "effect", "title",
            "tint", "zoom", "freeze", "aura",
        };

        static HashSet<string> apiSet;
        static HashSet<string> ApiSet => apiSet ??= new HashSet<string>(ApiNames);

        /// <summary>The names the nen API documents (for the reference and tests).</summary>
        public static IReadOnlyList<string> KnownApiNames => ApiNames;

        /// <summary>The names a live nen table really has (tests compare it with <see cref="KnownApiNames"/>).</summary>
        public static List<string> RegisteredApiNames()
        {
            var go = new GameObject("Hatsu API probe") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var host = go.AddComponent<HatsuRuntime>();
                var table = host.BuildApi(new Script(CoreModules.Preset_SoftSandbox));
                var names = new List<string>();
                foreach (var pair in table.Pairs)
                    if (pair.Key.Type == DataType.String) names.Add(pair.Key.String);
                names.Sort(StringComparer.Ordinal);
                return names;
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        /// <summary>Words people (and AIs) reach for, and the nen function that does it.</summary>
        static readonly Dictionary<string, string> ApiHints = new Dictionary<string, string>
        {
            ["damage"] = "strike", ["hit"] = "strike", ["attack"] = "strike", ["punch"] = "strike", ["explode"] = "burst",
            ["explosion"] = "burst", ["aoe"] = "burst", ["laser"] = "beam", ["shoot"] = "projectile", ["fire"] = "projectile",
            ["bullet"] = "projectile", ["poison"] = "dot", ["burn"] = "dot", ["bleed"] = "dot", ["stun"] = "stagger",
            ["freeze_enemy"] = "root", ["bind"] = "root", ["knockback"] = "push", ["spawn"] = "conjure", ["create"] = "conjure",
            ["summon"] = "conjure", ["destroy"] = "remove", ["delete"] = "remove", ["teleport"] = "blink", ["warp"] = "blink",
            ["delay"] = "after", ["timer"] = "after", ["repeat"] = "every", ["interval"] = "every", ["sleep"] = "wait",
            ["yield"] = "wait", ["pause"] = "wait", ["save"] = "store", ["load"] = "recall", ["get"] = "recall",
            ["print"] = "say", ["log"] = "say", ["message"] = "say", ["text"] = "callout", ["play_sound"] = "sound",
            ["sfx"] = "sound", ["music"] = "melody", ["song"] = "melody", ["play"] = "sound", ["anim"] = "animate",
            ["animation"] = "animate", ["gesture"] = "pose", ["particles"] = "effect", ["vfx"] = "effect", ["fx"] = "effect",
            ["camera_shake"] = "shake", ["hitstop"] = "freeze", ["slow_motion"] = "slowmo", ["player"] = "me", ["self"] = "me",
            ["enemy"] = "nearest", ["closest"] = "nearest", ["find"] = "enemies", ["all_enemies"] = "enemies",
            ["recolor"] = "morph", ["resize"] = "morph", ["grow"] = "morph", ["scale"] = "morph", ["armor"] = "shield",
            ["barrier"] = "shield", ["regen"] = "heal", ["boost"] = "buff", ["empower"] = "buff", ["refund"] = "cancel",
        };

        /// <summary>The nen function a misspelled or invented name most likely meant, or null.</summary>
        public static string ClosestApiName(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            string lower = name.ToLowerInvariant();
            if (ApiSet.Contains(lower)) return lower;
            if (ApiHints.TryGetValue(lower, out var hinted)) return hinted;
            string best = null;
            int bestScore = int.MaxValue;
            foreach (var candidate in ApiNames)
            {
                int d = EditDistance(lower, candidate);
                if (d < bestScore) { bestScore = d; best = candidate; }
            }
            return bestScore <= Mathf.Max(2, lower.Length / 3) ? best : null;
        }

        static int EditDistance(string a, string b)
        {
            var prev = new int[b.Length + 1];
            var cur = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++) prev[j] = j;
            for (int i = 1; i <= a.Length; i++)
            {
                cur[0] = i;
                for (int j = 1; j <= b.Length; j++)
                    cur[j] = Mathf.Min(Mathf.Min(prev[j] + 1, cur[j - 1] + 1), prev[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
                (prev, cur) = (cur, prev);
            }
            return prev[b.Length];
        }

        static string UnknownApi(string name)
        {
            string best = ClosestApiName(name);
            return best != null
                ? $"nen.{name} isn't part of the nen API. Did you mean nen.{best}?"
                : $"nen.{name} isn't part of the nen API (see the reference on the Hatsu page).";
        }

        // Comments and string literals (short and long) are blanked before looking for nen.* names.
        static readonly Regex CommentsAndStrings = new Regex(
            @"--\[(=*)\[[\s\S]*?\]\1\]|--[^\n]*|\[(=*)\[[\s\S]*?\]\2\]|""(?:\\.|[^""\\\n])*""|'(?:\\.|[^'\\\n])*'",
            RegexOptions.Compiled);
        static readonly Regex NenField = new Regex(@"\bnen\s*\.\s*([A-Za-z_]\w*)", RegexOptions.Compiled);
        static readonly Regex NenAssign = new Regex(@"\bnen\s*\.\s*([A-Za-z_]\w*)\s*=(?!=)", RegexOptions.Compiled);

        /// <summary>
        /// Finds a nen.something the API doesn't have, so a typo shows up when the script is imported instead of in the
        /// middle of a fight. Names the script assigns itself (nen.helper = ...) are allowed.
        /// </summary>
        static string CheckApiNames(string source)
        {
            if (string.IsNullOrEmpty(source)) return null;
            string code = CommentsAndStrings.Replace(source, m =>
            {
                var chars = m.Value.ToCharArray();
                for (int i = 0; i < chars.Length; i++) if (chars[i] != '\n') chars[i] = ' ';
                return new string(chars);
            });
            HashSet<string> own = null;
            foreach (Match m in NenAssign.Matches(code)) (own ??= new HashSet<string>()).Add(m.Groups[1].Value);
            foreach (Match m in NenField.Matches(code))
            {
                string name = m.Groups[1].Value;
                if (ApiSet.Contains(name) || (own != null && own.Contains(name))) continue;
                int line = 1;
                for (int i = 0; i < m.Index; i++) if (code[i] == '\n') line++;
                return $"line {line}: {UnknownApi(name)}";
            }
            return null;
        }

        /// <summary>Reading a name the nen table doesn't have stops with a helpful error instead of "attempt to call a nil value".</summary>
        static void GuardUnknownNames(Script s, Table nen)
        {
            var meta = new Table(s);
            meta["__index"] = DynValue.NewCallback((c, a) =>
            {
                string key = a.Count > 1 ? a[1].CastToString() : null;
                throw new ScriptRuntimeException(UnknownApi(key ?? "?"));
            });
            nen.MetaTable = meta;
        }
    }
}
