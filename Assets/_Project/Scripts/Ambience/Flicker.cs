using UnityEngine;

namespace HunterAwakening
{
    /// <summary>A fire's light: intensity wavers with layered noise, never in step with its neighbours.</summary>
    public class Flicker : MonoBehaviour
    {
        [SerializeField] Light target;
        [SerializeField] float baseIntensity = 2f;
        [SerializeField] float amount = 0.25f;
        float seed;

        public void Configure(Light light, float intensity, float flicker = 0.25f)
        {
            target = light;
            baseIntensity = intensity;
            amount = flicker;
        }

        void Awake() => seed = Random.value * 100f;

        void Update()
        {
            if (target == null) return;
            float t = Time.time + seed;
            float n = Mathf.PerlinNoise(t * 3.1f, seed) * 0.7f + Mathf.PerlinNoise(t * 9.3f, seed + 7f) * 0.3f;
            target.intensity = baseIntensity * (1f + (n - 0.5f) * 2f * amount);
        }
    }
}
