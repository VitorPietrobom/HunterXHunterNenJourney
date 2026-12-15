using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Ambient sound made on the fly (no audio files): surf on the island, wind in the woods and on the exam plaza,
    /// dripping echoes in the exam tunnel, frogs in the swamp. The mix follows where the camera is.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class AmbientSynth : MonoBehaviour
    {
        public enum Profile { Island, Woods, ExamSite }

        [SerializeField] Profile profile = Profile.Island;
        [SerializeField, Range(0f, 1f)] float volume = 0.5f;
        /// <summary>For the exam site: the tunnel runs along z between these, the swamp starts after.</summary>
        [SerializeField] float tunnelStart = 16f, tunnelEnd = 216f, swampStart = 256f;

        // Mix levels, written on the main thread and read on the audio thread.
        volatile float surf, wind, cave, swamp;
        float surfT, windT, caveT, swampT;

        /// <summary>Overall level: background sound, roughly -30 dB.</summary>
        const float MasterGain = 0.22f;

        int rate;
        double time;
        uint seed = 22222u;
        float brown, brownSlow, windLow, windBand, dripEnv, dripPhase, dripFreq, croakEnv, croakPhase, croakPitch;
        double nextDrip = 1.0, nextCroak = 2.0;

#if UNITY_EDITOR
        public void Configure(Profile profile, float volume) { this.profile = profile; this.volume = volume; }
#endif

        void Awake()
        {
            rate = AudioSettings.outputSampleRate;
            var source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = 1f;
            // A streamed clip whose samples are written on demand: the sound never repeats.
            source.clip = AudioClip.Create("Ambience", rate, 1, rate, true, Generate);
        }

        void Start() => GetComponent<AudioSource>().Play();

        void Update()
        {
            var cam = Camera.main;
            Vector3 p = cam != null ? cam.transform.position : Vector3.zero;
            float s = 0f, w = 0f, c = 0f, f = 0f;
            switch (profile)
            {
                case Profile.Island:
                    // Louder near the shore and the harbour, quieter up in the hills.
                    float fromCentre = new Vector2(p.x, p.z).magnitude;
                    s = Mathf.Lerp(0.35f, 1f, Mathf.InverseLerp(120f, 215f, fromCentre)) * Mathf.Lerp(1f, 0.5f, Mathf.InverseLerp(10f, 50f, p.y));
                    w = Mathf.Lerp(0.2f, 0.6f, Mathf.InverseLerp(10f, 60f, p.y));
                    break;
                case Profile.Woods:
                    w = 0.55f;
                    f = 0.12f;
                    break;
                case Profile.ExamSite:
                    bool tunnel = p.z > tunnelStart + 4f && p.z < tunnelEnd + 10f && p.y < 9f;
                    bool marsh = p.z > swampStart - 5f;
                    c = tunnel ? 1f : 0f;
                    f = marsh ? 1f : 0f;
                    w = !tunnel && !marsh ? 0.6f : (marsh ? 0.25f : 0f);
                    break;
            }
            float k = 1f - Mathf.Exp(-1.5f * Time.deltaTime);
            surfT = Mathf.Lerp(surfT, s, k);
            windT = Mathf.Lerp(windT, w, k);
            caveT = Mathf.Lerp(caveT, c, k);
            swampT = Mathf.Lerp(swampT, f, k);
            surf = surfT * volume;
            wind = windT * volume;
            cave = caveT * volume;
            swamp = swampT * volume;
        }

        float Noise()
        {
            seed ^= seed << 13;
            seed ^= seed >> 17;
            seed ^= seed << 5;
            return (seed / (float)uint.MaxValue) * 2f - 1f;
        }

        void Generate(float[] data)
        {
            const int channels = 1;
            if (rate <= 0) return;
            float dt = 1f / rate;
            float sSurf = surf, sWind = wind, sCave = cave, sSwamp = swamp;
            for (int i = 0; i < data.Length; i += channels)
            {
                float white = Noise();
                brown = (brown + 0.02f * white) / 1.02f;
                brownSlow = (brownSlow + 0.006f * white) / 1.006f;
                float tt = (float)time;

                // Surf: brown noise swelling and breaking every ~8 s, two overlapping wave trains.
                float swell = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(tt * 0.79f), 3f) + 0.6f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(tt * 0.53f + 2f), 4f);
                float surfS = brown * 2.2f * (0.15f + swell);

                // Wind: band-limited noise with slow gusts.
                float gust = 0.45f + 0.35f * Mathf.Sin(tt * 0.31f) * Mathf.Sin(tt * 0.11f + 1f) + 0.2f * Mathf.Sin(tt * 1.7f);
                windLow += (white - windLow) * (0.01f + 0.03f * gust);
                windBand += (windLow - windBand) * 0.2f;
                float windS = (windLow - windBand * 0.6f) * 2.2f * gust;

                // Cave: a low rumble and drips that ring and fall in pitch.
                if (time >= nextDrip)
                {
                    dripEnv = 1f;
                    dripFreq = 1400f + (Noise() + 1f) * 500f;
                    nextDrip = time + 0.5 + (Noise() + 1f) * 1.2;
                }
                dripEnv *= 1f - 45f * dt;
                dripFreq *= 1f - 0.9f * dt;
                dripPhase += dripFreq * dt;
                float caveS = brownSlow * 2.5f + Mathf.Sin(dripPhase * 2f * Mathf.PI) * dripEnv * 0.35f;

                // Swamp: murky noise and frogs croaking in short pulse trains.
                if (time >= nextCroak)
                {
                    croakEnv = 1f;
                    croakPitch = 95f + (Noise() + 1f) * 40f;
                    nextCroak = time + 1.2 + (Noise() + 1f) * 1.8;
                }
                croakEnv *= 1f - 5f * dt;
                croakPhase += croakPitch * dt;
                float gate = Mathf.Sin(tt * 2f * Mathf.PI * 22f) > 0.2f ? 1f : 0f;
                float croakS = Mathf.Sin(croakPhase * 2f * Mathf.PI) * gate * croakEnv * 0.3f;
                float swampS = brown * 0.9f + croakS;

                float sample = surfS * sSurf + windS * sWind + caveS * sCave + swampS * sSwamp;
                // Ambience sits well under the game's other sounds; a soft knee instead of a hard clip.
                sample *= MasterGain;
                sample = sample / (1f + Mathf.Abs(sample));
                for (int ch = 0; ch < channels; ch++) data[i + ch] = sample;
                time += dt;
            }
        }
    }
}
