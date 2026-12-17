using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// A moon-herb growing wild in the woods: a pale plant whose leaves glow faintly by day and brightly after dark.
    /// Picking one restores a little health and stamina; it grows back after a while. The first pick of each of the
    /// five marked herbs counts for the hermit's errand.
    /// </summary>
    public class MoonHerb : Interactable
    {
        public const int Needed = 5;
        const float Regrow = 150f;

        [SerializeField] string herbId;
        [SerializeField] Renderer[] leaves;

        float pickedAt = float.NegativeInfinity;
        MaterialPropertyBlock block;
        static readonly int Emission = Shader.PropertyToID("_EmissionColor");
        static readonly Color Glow = new Color(0.45f, 0.85f, 1f);

        public void Configure(string id, Renderer[] glowing)
        {
            herbId = id;
            leaves = glowing;
            displayName = "Moon-Herb";
            interactRadius = 2f;
        }

        bool Grown => Time.time - pickedAt > Regrow;
        public override float LabelRange => Grown ? 10f : 0f;

        public static string Mark(string id) => "herb_" + id;

        /// <summary>The story mark this herb sets when first picked (for quest directions).</summary>
        public string MarkId => Mark(herbId);

        /// <summary>How many of the marked herbs have ever been picked.</summary>
        public static int Picked(ProgressionService p)
        {
            int n = 0;
            foreach (var id in new[] { "a", "b", "c", "d", "e" })
                if (p.HasHeardStory(Mark(id))) n++;
            return n;
        }

        public override string GetPrompt() => Grown ? "[E] Pick the moon-herb" : "Picked — it will grow back.";

        public override void Interact(PlayerContext player)
        {
            if (!Grown) return;
            pickedAt = Time.time;
            var p = Progression;
            player.Health.RestoreFraction(Mathf.Min(1f, player.Health.Fraction + 0.15f));
            player.Vitals.RestoreFull();
            bool counted = !string.IsNullOrEmpty(herbId) && !p.HasHeardStory(Mark(herbId));
            if (counted) p.MarkStory(Mark(herbId));
            p.NotifyChanged();
            ImpactEffects.TrainingStep(transform.position + Vector3.up * 0.4f, Mathf.Clamp(Picked(p) - 1, 0, 7));
            Session.PushNotice(counted && p.HasHeardStory(Villager.HermitMet)
                ? $"Moon-herb picked ({Picked(p)}/{Needed} for the hermit). You feel refreshed."
                : "You chew a moon-herb leaf. Bitter, but you feel refreshed.", 2.5f);
            SetVisible(false);
        }

        void SetVisible(bool on)
        {
            if (leaves == null) return;
            foreach (var r in leaves)
                if (r != null) r.enabled = on;
        }

        void Update()
        {
            if (!Grown) return;
            if (leaves != null && leaves.Length > 0 && !leaves[0].enabled) SetVisible(true);
            // A soft pulse, much brighter at night so you can hunt for them by their glow.
            float night = DayNight.Active ? 1f - DayNight.Daylight : 0f;
            float level = (0.25f + 2.2f * night) * (0.8f + 0.2f * Mathf.Sin(Time.time * 1.6f + transform.position.x));
            block ??= new MaterialPropertyBlock();
            if (leaves == null) return;
            foreach (var r in leaves)
            {
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetColor(Emission, Glow * level);
                r.SetPropertyBlock(block);
            }
        }
    }
}
