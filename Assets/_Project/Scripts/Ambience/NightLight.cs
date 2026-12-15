using UnityEngine;

namespace HunterAwakening
{
    /// <summary>A lamp that lights at dusk: its point light fades in and its glass glows (per-renderer, so the shared
    /// lamp material is never touched).</summary>
    public class NightLight : MonoBehaviour
    {
        [SerializeField] Light lamp;
        [SerializeField] Renderer glass;
        [SerializeField] int glassSlot = -1;
        [SerializeField] float intensity = 7f;
        [SerializeField] Color glow = new Color(1f, 0.75f, 0.4f);

        MaterialPropertyBlock block;
        float level = -1f;
        static readonly int Emission = Shader.PropertyToID("_EmissionColor");

        public void Configure(Light light, Renderer renderer, int slot)
        {
            lamp = light;
            glass = renderer;
            glassSlot = slot;
        }

        void Update()
        {
            float target = DayNight.Active ? 1f - DayNight.Daylight : 0f;
            if (Mathf.Abs(target - level) < 0.01f) return;
            level = target;
            if (lamp != null)
            {
                lamp.intensity = intensity * level;
                lamp.enabled = level > 0.02f;
            }
            if (glass != null && glassSlot >= 0)
            {
                block ??= new MaterialPropertyBlock();
                glass.GetPropertyBlock(block, glassSlot);
                block.SetColor(Emission, glow * Mathf.Lerp(0.4f, 4f, level));
                glass.SetPropertyBlock(block, glassSlot);
            }
        }
    }
}
