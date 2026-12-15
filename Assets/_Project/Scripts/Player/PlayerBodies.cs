using System;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// The bodies a created Hunter can wear (Gon, Killua, Kurapika, Kite — all rigged Humanoids sharing the player's
    /// controller and clips). Shows the one in the profile at its height and moves the animation and aura onto it.
    /// </summary>
    public class PlayerBodies : MonoBehaviour
    {
        [Serializable]
        public struct Entry
        {
            public string name;
            public Animator model;
        }

        [SerializeField] Entry[] bodies = Array.Empty<Entry>();

        Vector3[] baseScales;

        public string[] Names
        {
            get
            {
                var names = new string[bodies.Length];
                for (int i = 0; i < bodies.Length; i++) names[i] = bodies[i].name;
                return names;
            }
        }

        public void Configure(Entry[] entries) => bodies = entries ?? Array.Empty<Entry>();

        void Awake()
        {
            baseScales = new Vector3[bodies.Length];
            for (int i = 0; i < bodies.Length; i++)
                if (bodies[i].model != null) baseScales[i] = bodies[i].model.transform.localScale;
        }

        void Start()
        {
            var session = GameSession.Instance;
            if (session != null) Show(session.Progression.Hunter.body, session.Progression.Hunter.height, session.Progression.Hunter);
        }

        /// <summary>Shows a body (by name) at a height multiplier; unknown names fall back to the first body.</summary>
        /// <summary>Shows a body and paints its customization slots with the profile's colours.</summary>
        public void Show(string name, float height, HunterProfile colors)
        {
            Show(name, height);
            Tint(colors);
        }

        int shown;
        readonly System.Collections.Generic.Dictionary<Material, Color> defaults = new System.Collections.Generic.Dictionary<Material, Color>();
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        /// <summary>Whether the body on show has customization slots (the game's own bodies do; the canon ones don't).</summary>
        public bool Tintable
        {
            get
            {
                if (shown >= bodies.Length || bodies[shown].model == null) return false;
                foreach (var r in bodies[shown].model.GetComponentsInChildren<Renderer>(true))
                    foreach (var m in r.sharedMaterials)
                        if (m != null && Array.IndexOf(HunterProfile.ColorSlots, SlotOf(m)) >= 0) return true;
                return false;
            }
        }

        static string SlotOf(Material m) => m.name.Replace(" (Instance)", "");

        /// <summary>
        /// Paints the shown body's slot materials (Skin, Hair, Top, Bottom, Shoes) with the profile's colours; a clear
        /// colour restores the model's own. Uses per-renderer material copies, since hit flashes own the property block.
        /// </summary>
        public void Tint(HunterProfile colors)
        {
            if (colors == null || shown >= bodies.Length || bodies[shown].model == null) return;
            foreach (var r in bodies[shown].model.GetComponentsInChildren<Renderer>(true))
            {
                bool has = false;
                foreach (var m in r.sharedMaterials)
                    if (m != null && Array.IndexOf(HunterProfile.ColorSlots, SlotOf(m)) >= 0) has = true;
                if (!has) continue;
                foreach (var m in r.materials)
                {
                    if (m == null || !m.HasProperty(BaseColorId)) continue;
                    string slot = SlotOf(m);
                    if (Array.IndexOf(HunterProfile.ColorSlots, slot) < 0) continue;
                    if (!defaults.TryGetValue(m, out var original)) defaults[m] = original = m.GetColor(BaseColorId);
                    var c = colors.GetSlotColor(slot);
                    m.SetColor(BaseColorId, c.a > 0f ? new Color(c.r, c.g, c.b, 1f) : original);
                }
            }
        }

        /// <summary>The model's own colour for a slot on the body on show (what a clear profile colour means).</summary>
        public Color DefaultColor(string slot)
        {
            if (shown >= bodies.Length || bodies[shown].model == null) return Color.gray;
            foreach (var r in bodies[shown].model.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                    if (m != null && SlotOf(m) == slot)
                        return defaults.TryGetValue(m, out var c) ? c : m.GetColor(BaseColorId);
            return Color.gray;
        }

        public void Show(string name, float height)
        {
            if (bodies.Length == 0) return;
            int chosen = 0;
            for (int i = 0; i < bodies.Length; i++)
                if (bodies[i].name == name) chosen = i;
            for (int i = 0; i < bodies.Length; i++)
            {
                if (bodies[i].model == null) continue;
                bodies[i].model.gameObject.SetActive(i == chosen);
                // Taller bodies grow from the feet: the model's origin is on the ground.
                bodies[i].model.transform.localScale = baseScales[i] * Mathf.Clamp(height, 0.85f, 1.2f);
            }
            shown = chosen;
            var model = bodies[chosen].model;
            if (TryGetComponent(out PlayerAnimator animation)) animation.UseModel(model);
            if (TryGetComponent(out AuraVisual aura)) aura.Rebind(model);
        }
    }
}
