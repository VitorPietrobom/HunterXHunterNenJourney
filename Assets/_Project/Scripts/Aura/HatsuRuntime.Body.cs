using System;
using System.Collections.Generic;
using MoonSharp.Interpreter;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// The Hatsu in your own fists and on your own screen: nen.imbue empowers your normal punches for a while (an
    /// Enhancer's Ko-like fists, a Transmuter's crackling strikes), paid up front from the use's power; nen.hud puts
    /// the script's own gauges (charges, stacks, a countdown, a Specialist's condition) on the HUD.
    /// </summary>
    public partial class HatsuRuntime
    {
        // ------------------------------------------------------------------ Empowered punches (nen.imbue)

        class Imbue
        {
            public float damage = 1f, stagger, knockback, until;
            public int hits;
            public Color color;
            public DynValue onLand;
            public Use use;
            public readonly List<HatsuConstruct> glow = new List<HatsuConstruct>();
        }

        Imbue imbue;

        /// <summary>Punches still empowered by nen.imbue (0 when none).</summary>
        public int ImbuedHits => imbue != null && Time.time < imbue.until ? imbue.hits : 0;

        /// <summary>What one empowered punch costs in power: the extra damage (1 power = a heavy punch) plus a little for impact.</summary>
        static float ImbueCostPerHit(float damage, float stagger, float knockback) =>
            Mathf.Max(0f, damage - 1f) + stagger * 0.3f + knockback * 0.05f;

        DynValue ImbueFists(DynValue opts)
        {
            EndImbue();
            float damage = Mathf.Clamp(Opt(opts, "damage", 1.3f), 1f, 2f);
            float stagger = Mathf.Clamp(Opt(opts, "stagger", 0f), 0f, 1.5f);
            float knockback = Mathf.Clamp(Opt(opts, "knockback", 0f), 0f, 8f);
            int hits = Mathf.Clamp((int)Opt(opts, "hits", 3f), 1, 20);
            float seconds = Mathf.Clamp(Opt(opts, "seconds", 6f), 0.5f, 20f);

            // Paid now, for every punch it promises; what the use can't afford, it doesn't get.
            float perHit = ImbueCostPerHit(damage, stagger, knockback);
            if (perHit > 0f)
            {
                float paid = Draw(perHit * hits);
                int granted = Mathf.FloorToInt(paid / perHit + 1e-4f);
                current.power += paid - granted * perHit; // the change goes back
                hits = granted;
            }
            if (hits <= 0) return DynValue.NewNumber(0);

            imbue = new Imbue
            {
                damage = damage, stagger = stagger, knockback = knockback, hits = hits, until = Time.time + seconds,
                color = ParseColor(OptValue(opts, "color")), onLand = OptValue(opts, "on_land"), use = current,
            };
            var show = OptValue(opts, "show");
            if (!(show.Type == DataType.Boolean && !show.Boolean))
                foreach (var hand in new[] { "right_hand", "left_hand" })
                {
                    var bone = Bone(hand);
                    if (bone == null || LiveConstructs() >= MaxConstructs) continue;
                    var g = Register(HatsuConstruct.Create(HatsuConstruct.Shape.Sphere, bone.position, Vector3.one * 0.2f, imbue.color, seconds));
                    g.Attach(bone, AimFrom(hand), transform, 0.06f, Vector3.zero);
                    g.SetGlow(2.4f);
                    g.Pulse(0.2f, 3f);
                    g.AddTrail(imbue.color, 0.16f, 0.18f); // the swing leaves a streak
                    imbue.glow.Add(g);
                }
            return DynValue.NewNumber(hits);
        }

        void EndImbue()
        {
            if (imbue == null) return;
            foreach (var g in imbue.glow)
                if (g != null) g.End();
            imbue = null;
        }

        /// <summary>
        /// PlayerCombat asks this just before one of your punches lands on <paramref name="hit"/>'s target: an empowered
        /// punch hits harder. Returns true when it was empowered (then call <see cref="PunchLanded"/> after the hit).
        /// </summary>
        public bool BoostPunch(ref HitInfo hit)
        {
            if (imbue == null) return false;
            if (Time.time >= imbue.until || imbue.hits <= 0 || script == null)
            {
                EndImbue();
                return false;
            }
            hit.damage *= imbue.damage;
            hit.renStagger = Mathf.Max(hit.renStagger, 0f) + imbue.stagger;
            hit.knockback += imbue.knockback;
            return true;
        }

        /// <summary>An empowered punch connected: spend one, flash its colour, and run the script's on_land.</summary>
        public void PunchLanded(EnemyController target, HitResult result, float dealt, bool heavy)
        {
            var spent = imbue;
            if (spent == null) return;
            spent.hits--;
            if (target != null)
                HatsuFx.Play(new HatsuFx.Spec
                {
                    kind = HatsuFx.Kind.Burst, at = target.transform.position + Vector3.up * 1.1f, color = spent.color,
                    color2 = Color.white, size = 0.7f, seconds = -1f, speed = -1f, spread = -1f, glow = -1f, count = 28,
                    particle = "spark",
                });
            if (spent.hits <= 0 && imbue == spent) EndImbue();
            if (target == null || script == null || spent.onLand.Type != DataType.Function) return;
            var info = new Table(script);
            info["damage"] = dealt;
            info["heavy"] = heavy;
            info["guarded"] = result == HitResult.Guarded;
            info["guard_broken"] = result == HitResult.GuardBroken;
            info["hits_left"] = Mathf.Max(0, spent.hits);
            Call(spent.use, spent.onLand, DynValue.NewTable(Handle(script, target)), DynValue.NewTable(info));
        }

        // ------------------------------------------------------------------ The script's own gauges (nen.hud)

        const int MaxGauges = 4;

        /// <summary>One gauge a Hatsu shows on the HUD.</summary>
        public class Gauge
        {
            public string name, label, text;
            public float value, max;
            public Color color;
            /// <summary>"bar" (value of max), "pips" (one mark per point, up to 10) or "count" (just the number or text).</summary>
            public string style;
            public float until = float.PositiveInfinity;
        }

        readonly List<Gauge> gauges = new List<Gauge>();

        /// <summary>The gauges to draw now (the HUD reads this).</summary>
        public IReadOnlyList<Gauge> Gauges
        {
            get
            {
                gauges.RemoveAll(g => Time.time >= g.until);
                return gauges;
            }
        }

        DynValue SetGauge(CallbackArguments a)
        {
            string name = Arg(a, 0).CastToString();
            if (string.IsNullOrWhiteSpace(name)) return DynValue.False;
            int index = gauges.FindIndex(g => g.name == name);
            var value = Arg(a, 1);
            if (value.IsNil())
            {
                if (index >= 0) gauges.RemoveAt(index);
                return DynValue.True;
            }
            // nen.hud(name, value [, max] [, opts]): opts may come third when there's no max.
            var third = Arg(a, 2);
            var opts = third.Type == DataType.Table ? third : Arg(a, 3);
            float max = third.Type == DataType.Number ? (float)third.Number : Opt(opts, "max", 0f);

            Gauge g;
            if (index >= 0) g = gauges[index];
            else
            {
                if (gauges.Count >= MaxGauges) return DynValue.False;
                g = new Gauge { name = name };
                gauges.Add(g);
            }
            g.label = OptValue(opts, "label").CastToString() ?? (index >= 0 ? g.label : name);
            if (g.label.Length > 24) g.label = g.label.Substring(0, 24);
            g.text = value.Type == DataType.Number ? null : value.CastToString();
            if (g.text != null && g.text.Length > 40) g.text = g.text.Substring(0, 40);
            g.value = value.Type == DataType.Number ? (float)value.Number : 0f;
            g.max = Mathf.Max(0f, max);
            if (!OptValue(opts, "color").IsNil() || index < 0) g.color = ParseColor(OptValue(opts, "color"));
            string style = (OptValue(opts, "style").CastToString() ?? "").Trim().ToLowerInvariant();
            if (style == "pips" || style == "count" || style == "bar") g.style = style;
            else if (g.text != null || g.max <= 0f) g.style = "count";
            else if (g.style == null || g.style == "count")
                g.style = g.max <= 10f && Mathf.Approximately(g.max, Mathf.Round(g.max)) ? "pips" : "bar";
            g.until = OptValue(opts, "seconds").Type == DataType.Number
                ? Time.time + Mathf.Clamp(Opt(opts, "seconds", 3f), 0.2f, 600f) : float.PositiveInfinity;
            return DynValue.True;
        }

        void AddBodyApi(Script s, Table nen)
        {
            void Fn(string name, Func<CallbackArguments, DynValue> f) => nen[name] = DynValue.NewCallback((c, a) => f(a));
            Fn("imbue", a => ImbueFists(Arg(a, 0)));
            Fn("hud", SetGauge);
        }
    }
}
