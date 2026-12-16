using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Time of day for open-air areas: the sun (the scene's directional light) arcs over, the sky, ambient light and
    /// fog follow, and at night a cool moonlight takes over and the lamps (NightLight) come on. The clock is shared
    /// across areas and runs about one game hour per real minute; nights go twice as fast so they don't drag.
    /// </summary>
    public class DayNight : MonoBehaviour
    {
        [SerializeField] float minutesPerHour = 1f;
        [SerializeField] float azimuth = 150f;
        [SerializeField] Color dawnColor = new Color(1f, 0.58f, 0.34f);
        [SerializeField] Color moonColor = new Color(0.55f, 0.65f, 0.95f);
        [SerializeField] float moonIntensity = 0.45f;
        [SerializeField] Color nightFog = new Color(0.07f, 0.09f, 0.15f);

        /// <summary>Hours since midnight, 0..24 (survives area changes; a new launch starts in the morning).</summary>
        public static float Hours { get; set; } = 8f;
        public static bool Active { get; private set; }
        /// <summary>0 at night, 1 in full daylight.</summary>
        public static float Daylight { get; private set; } = 1f;
        /// <summary>Skips the clock forward to the given hour (sleeping in a bed).</summary>
        public static void SkipTo(float hour) => Hours = ((hour % 24f) + 24f) % 24f;
        public static bool IsNight => Hours < 5.5f || Hours > 19.5f;
        public static string Clock => $"{(int)Hours:00}:{(int)(Hours % 1f * 60f) / 10 * 10:00}";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Hours = 8f;
            Active = false;
            Daylight = 1f;
        }

        Light sun;
        float sunIntensity, ambientIntensity, skyExposure = -1f;
        Color sunColor, fogColor, ambientSky, ambientEquator, ambientGround;
        Material sky;
        float giTimer;

        void Start()
        {
            sun = RenderSettings.sun;
            if (sun == null)
                foreach (var l in FindObjectsByType<Light>())
                    if (l.type == LightType.Directional) { sun = l; break; }
            if (sun == null) { enabled = false; return; }
            sunIntensity = sun.intensity;
            sunColor = sun.color;
            fogColor = RenderSettings.fogColor;
            ambientIntensity = RenderSettings.ambientIntensity;
            ambientSky = RenderSettings.ambientSkyColor;
            ambientEquator = RenderSettings.ambientEquatorColor;
            ambientGround = RenderSettings.ambientGroundColor;
            if (RenderSettings.skybox != null)
            {
                // Our own copy: the shared skybox asset must not change (in the editor that would stick).
                sky = new Material(RenderSettings.skybox);
                RenderSettings.skybox = sky;
                if (sky.HasProperty("_Exposure")) skyExposure = sky.GetFloat("_Exposure");
            }
            Active = true;
            Apply();
        }

        void OnDestroy()
        {
            Active = false;
            if (sky != null) Destroy(sky);
        }

        void Update()
        {
            var session = GameSession.Instance;
            if (session != null && session.TitleOpen) return;
            float night = Hours < 5.5f || Hours > 19.5f ? 2f : 1f;
            Hours = (Hours + Time.deltaTime / 60f / Mathf.Max(0.05f, minutesPerHour) * night) % 24f;
            Apply();
        }

        void Apply()
        {
            // Sun: rises at 6, highest at 12, sets at 18. The moon takes the other half of the day.
            float sunArc = (Hours - 6f) / 12f;               // 0..1 while the sun is up
            bool day = sunArc > 0f && sunArc < 1f;
            float arc = day ? sunArc : ((Hours + 6f) % 24f) / 12f - 1f; // 0..1 across the night
            float elevation = Mathf.Sin(Mathf.Clamp01(arc) * Mathf.PI);   // 0 at the horizon, 1 overhead
            sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(4f, 70f, elevation), azimuth + (arc - 0.5f) * 140f, 0f);

            // Fade at the horizon so swapping sun for moon happens in the dark.
            float horizon = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.25f, elevation));
            Daylight = day ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.35f, elevation)) : 0f;
            if (day)
            {
                sun.color = Color.Lerp(dawnColor, sunColor, Mathf.InverseLerp(0.1f, 0.6f, elevation));
                sun.intensity = sunIntensity * Mathf.Lerp(0.15f, 1f, horizon);
            }
            else
            {
                sun.color = moonColor;
                // A bright moon: nights read as blue, not black, and even moonrise keeps some light.
                sun.intensity = moonIntensity * 1.8f * Mathf.Lerp(0.45f, 1f, horizon);
            }

            float lightLevel = Mathf.Lerp(0.72f, 1f, Daylight);
            RenderSettings.ambientIntensity = ambientIntensity * lightLevel;
            RenderSettings.ambientSkyColor = Color.Lerp(ambientSky * 0.6f + new Color(0.08f, 0.11f, 0.22f), ambientSky, Daylight);
            RenderSettings.ambientEquatorColor = ambientEquator * lightLevel;
            RenderSettings.ambientGroundColor = ambientGround * lightLevel;
            RenderSettings.fogColor = Color.Lerp(nightFog, fogColor, Mathf.Lerp(Daylight, 1f, 0.15f));
            if (sky != null && skyExposure >= 0f) sky.SetFloat("_Exposure", skyExposure * Mathf.Lerp(0.25f, 1f, Daylight));

            // Skybox ambient is captured into probes: refresh now and then, not every frame.
            giTimer -= Time.unscaledDeltaTime;
            if (giTimer <= 0f)
            {
                giTimer = 2f;
                DynamicGI.UpdateEnvironment();
            }
        }
    }
}
