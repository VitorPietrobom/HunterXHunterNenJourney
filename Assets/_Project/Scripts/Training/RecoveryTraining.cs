using System.Collections.Generic;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Training that happens while recovering — the sources for Recovery Rate and Efficiency, which no drill trained:
    /// <list type="bullet">
    /// <item><b>Deliberate Rest</b>: a rest at the bench that begins tired (immediate fatigue 40+) and lasts until the
    /// body is recovered. Recovery Rate, some Endurance. Only real tiredness counts, so it can't be farmed by sitting.</item>
    /// <item><b>Zetsu Breathing</b>: recovering aura in Zetsu, still, for 15 s or more in one go (out in the field).
    /// Efficiency, some Recovery Rate.</item>
    /// </list>
    /// Neither costs fatigue. Both need awakened aura (they train aura attributes).
    /// </summary>
    public static class RecoveryTraining
    {
        public const float RestMinFatigue = 40f, RestDoneFatigue = 5f;
        public const float ZetsuMinSeconds = 15f, ZetsuFullSeconds = 40f, ZetsuCooldown = 60f;

        static ExerciseDefinition rest, zetsu;
        static float lastZetsuSession = -999f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => lastZetsuSession = -999f;

        public static ExerciseDefinition DeliberateRest => rest != null ? rest : rest = Make("deliberate_rest", "Deliberate Rest",
            "Rest properly after hard training: sit at the bench while tired and stay until you've recovered.",
            new[] { (AttributeId.RecoveryRate, 1f), (AttributeId.Endurance, 0.2f) },
            "the rest was cut short or you weren't tired — train hard first, then rest until recovered.");

        public static ExerciseDefinition ZetsuBreathing => zetsu != null ? zetsu : zetsu = Make("zetsu_breathing", "Zetsu Breathing",
            "Seal your aura (Z) and stand still to draw it back in — slowly, without wasting any.",
            new[] { (AttributeId.Efficiency, 1f), (AttributeId.RecoveryRate, 0.4f) },
            "the breathing was too short — hold still in Zetsu for 15 s or more (40 s for the full effect).");

        static ExerciseDefinition Make(string id, string name, string description, (AttributeId, float)[] targets, string hint)
        {
            var def = ScriptableObject.CreateInstance<ExerciseDefinition>();
            def.hideFlags = HideFlags.DontSave;
            def.id = id;
            def.displayName = name;
            def.category = ExerciseCategory.Aura;
            def.description = description;
            def.targets = new List<AttributeTarget>();
            foreach (var (attribute, specificity) in targets) def.targets.Add(new AttributeTarget { attribute = attribute, specificity = specificity });
            def.fatigueCost = 0f;
            def.minCompletionForAdaptation = 0.3f;
            def.maxIntensityLevel = 1;
            def.requiresAura = true;
            def.qualityHint = hint;
            def.lowIntensityHint = "";
            def.metricLabel = "";
            return def;
        }

        /// <summary>A rest that began at <paramref name="startFatigue"/> has brought the body back. Returns whether it counted.</summary>
        public static bool CompleteRest(ProgressionService p, float startFatigue, float seconds)
        {
            if (!p.IsAuraAwakened || startFatigue < RestMinFatigue) return false;
            p.ApplyExercise(DeliberateRest, new ExerciseOutcome
            {
                completion = 1f,
                quality = Mathf.Clamp01(startFatigue / 80f),
                intensity = Mathf.Clamp(startFatigue / 60f, 0.5f, 1.2f),
                readiness = 1f,
                endReason = $"Rested {seconds:0}s after training hard.",
            });
            return true;
        }

        /// <summary>A stretch of still Zetsu recovery ended after <paramref name="seconds"/>. Returns whether it counted.</summary>
        public static bool CompleteZetsu(ProgressionService p, float seconds)
        {
            if (!p.IsAuraAwakened || seconds < ZetsuMinSeconds || Time.time - lastZetsuSession < ZetsuCooldown) return false;
            lastZetsuSession = Time.time;
            p.ApplyExercise(ZetsuBreathing, new ExerciseOutcome
            {
                completion = 1f,
                quality = Mathf.Clamp01(seconds / ZetsuFullSeconds),
                intensity = 0.9f,
                readiness = p.Fatigue.Readiness,
                endReason = $"Breathed in Zetsu for {seconds:0}s.",
            });
            return true;
        }
    }
}
