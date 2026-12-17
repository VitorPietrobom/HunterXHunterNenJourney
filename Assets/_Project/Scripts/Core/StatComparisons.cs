using System.Collections.Generic;

namespace HunterAwakening
{
    /// <summary>
    /// The body's stats said the way a person would: "As fast as an Olympic sprinter", next "a charging grizzly bear".
    /// Each ladder is measured on the stat's real effect (sprint speed in m/s, the heaviest lift in kg, jump height in m,
    /// stamina, damage shrugged off, extra dodge time), with the rungs spread over what training can actually reach, so
    /// there is always a next one in sight. Roughly true to life, never exact: it's a feel, not a fact sheet.
    /// </summary>
    public static class StatComparisons
    {
        readonly struct Rung
        {
            public readonly float at;
            public readonly string who;
            public Rung(float at, string who) { this.at = at; this.who = who; }
        }

        static readonly Dictionary<AttributeId, (string lead, Rung[] rungs)> Ladders = new Dictionary<AttributeId, (string, Rung[])>
        {
            // Sprint speed, m/s: 6.9 untrained, about 10 at the exam, 14 at stat 100.
            [AttributeId.Speed] = ("As fast as", new[]
            {
                new Rung(0f, "an ordinary person"), new Rung(8.5f, "a school sprint champion"), new Rung(10f, "a pro footballer"),
                new Rung(11.5f, "an Olympic sprinter"), new Rung(13.5f, "a charging grizzly bear"), new Rung(16f, "a greyhound"),
                new Rung(18.5f, "a racehorse"), new Rung(21f, "a cheetah"),
            }),
            // Heaviest lift, kg: 50 untrained, 112 at the exam, 188 at stat 100.
            [AttributeId.Strength] = ("As strong as", new[]
            {
                new Rung(0f, "an ordinary person"), new Rung(80f, "a gym regular"), new Rung(115f, "a trained athlete"),
                new Rung(160f, "a champion weightlifter"), new Rung(210f, "a gorilla"), new Rung(260f, "a grizzly bear"),
                new Rung(320f, "a bull"),
            }),
            // Stamina: 100 untrained, 172 at the exam, 261 at stat 100.
            [AttributeId.Endurance] = ("Stamina like", new[]
            {
                new Rung(0f, "an ordinary person"), new Rung(140f, "a weekend jogger"), new Rung(185f, "a marathon runner"),
                new Rung(235f, "a sled dog"), new Rung(290f, "a wolf on the hunt"), new Rung(360f, "a migrating caribou"),
            }),
            // Extra dodge time, ms: 0 untrained, 82 at the exam, the 150 cap at stat 100.
            [AttributeId.Coordination] = ("Reflexes like", new[]
            {
                new Rung(0f, "an ordinary person"), new Rung(40f, "a tennis player"), new Rung(80f, "a boxer"),
                new Rung(115f, "a cat"), new Rung(140f, "a mongoose"), new Rung(150f, "a housefly"),
            }),
            // Jump height, m: 1.1 untrained, 1.67 at the exam, 2.37 at stat 100.
            [AttributeId.Mobility] = ("Jumps like", new[]
            {
                new Rung(0f, "an ordinary person"), new Rung(1.4f, "a basketball player"), new Rung(1.8f, "a high-jump champion"),
                new Rung(2.2f, "a kangaroo"), new Rung(2.6f, "a red deer"), new Rung(3.1f, "a mountain lion"),
            }),
            // Damage shrugged off, %: 0 untrained, 26 at the exam, 43 at stat 100.
            [AttributeId.Durability] = ("As tough as", new[]
            {
                new Rung(0f, "an ordinary person"), new Rung(12f, "a rugby player"), new Rung(22f, "a heavyweight boxer"),
                new Rung(32f, "a bull"), new Rung(42f, "a rhino"), new Rung(50f, "a crocodile"), new Rung(56f, "a tortoise in its shell"),
            }),
        };

        static float Measure(AttributeId id, double v) => id switch
        {
            AttributeId.Speed => StatEffects.SprintSpeed(v),
            AttributeId.Strength => StatEffects.OneRepMaxKg(v),
            AttributeId.Endurance => StatEffects.MaxStamina(v),
            AttributeId.Coordination => StatEffects.DodgeWindowBonus(v) * 1000f,
            AttributeId.Mobility => StatEffects.JumpHeight(v),
            AttributeId.Durability => StatEffects.DamageReduction(v) * 100f,
            _ => 0f,
        };

        /// <summary>
        /// "As fast as an Olympic sprinter", and who's next on the ladder (null at the top), or null for a stat without one.
        /// </summary>
        public static string Describe(AttributeId id, double v, out string next)
        {
            next = null;
            if (!Ladders.TryGetValue(id, out var ladder)) return null;
            float m = Measure(id, v);
            int i = 0;
            while (i + 1 < ladder.rungs.Length && m >= ladder.rungs[i + 1].at) i++;
            if (i + 1 < ladder.rungs.Length) next = ladder.rungs[i + 1].who;
            return $"{ladder.lead} {ladder.rungs[i].who}";
        }
    }
}
