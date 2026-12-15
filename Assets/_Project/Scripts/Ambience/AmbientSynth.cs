using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Ambient sound made on the fly (no audio files): surf on the island, wind in the woods and on the exam plaza,
    /// dripping echoes in the exam tunnel, frogs in the swamp; birdsong by day and crickets by night on the island
    /// and in the woods. The mix follows where the camera is and the time of day.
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
        volatile float surf, wind, cave, swamp, birds, crickets;
        float surfT, windT, caveT, swampT, birdsT, cricketsT;

        /// <summary>Overall level: background sound, roughly -30 dB.</summary>
        const float MasterGain = 0.22f;

        int rate;
        double time;
        uint seed = 22222u;
        float brown, brownSlow, windLow, windBand, dripEnv, dripPhase, dripFreq, croakEnv, croakPhase, croakPitch;
        double nextDrip = 1.0, nextCroak = 2.0;
        // Birds: phrases of 2–6 chirps, each a quick pitch sweep. Crickets: a high tone pulsed in trills.
        float chirpEnv, chirpPhase, chirpFreq, chirpGlide, chirpPan, cricketPhase, cricketPhase2;
        int chirpsLeft;
        double nextChirp = 1.5, nextPhrase = 2.0;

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
            float s = 0f, w = 0f, c = 0f, f = 0f, b = 0f, k2 = 0f;
            float day = DayNight.Active ? DayNight.Daylight : 1f;
            switch (profile)
            {
                case Profile.Island:
                    // Louder near the shore and the harbour, quieter up in the hills.
                    float fromCentre = new Vector2(p.x, p.z).magnitude;
                    s = Mathf.Lerp(0.35f, 1f, Mathf.InverseLerp(120f, 215f, fromCentre)) * Mathf.Lerp(1f, 0.5f, Mathf.InverseLerp(10f, 50f, p.y));
                    w = Mathf.Lerp(0.2f, 0.6f, Mathf.InverseLerp(10f, 60f, p.y));
                    // Birds in the hills and the village, fewer right on the shore.
                    b = Mathf.Lerp(0.8f, 0.35f, Mathf.InverseLerp(150f, 215f, fromCentre)) * Mathf.SmoothStep(0f, 1f, day);
                    k2 = 0.8f * Mathf.SmoothStep(0f, 1f, 1f - day * 1.6f);
                    break;
                case Profile.Woods:
                    w = 0.55f;
                    f = 0.12f;
                    b = 1f * Mathf.SmoothStep(0f, 1f, day);
                    k2 = 1f * Mathf.SmoothStep(0f, 1f, 1f - day * 1.6f);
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
            birdsT = Mathf.Lerp(birdsT, b, k);
            cricketsT = Mathf.Lerp(cricketsT, k2, k);
            birds = birdsT * volume;
            crickets = cricketsT * volume;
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
            float sSurf = surf, sWind = wind, sCave = cave, sSwamp = swamp, sBirds = birds, sCrickets = crickets;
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

                // Birds: a phrase every few seconds; each chirp glides up or down quickly and dies away.
                if (time >= nextPhrase && chirpsLeft == 0)
                {
                    chirpsLeft = 2 + (int)((Noise() + 1f) * 2.2f);
                    chirpFreq = 2600f + (Noise() + 1f) * 1100f;
                    chirpGlide = Noise() * 9000f;
                    chirpPan = 0.5f + 0.5f * Mathf.Abs(Noise());
                    nextChirp = time;
                    nextPhrase = time + 2.0 + (Noise() + 1f) * 2.5;
                }
                if (chirpsLeft > 0 && time >= nextChirp)
                {
                    chirpsLeft--;
                    chirpEnv = 1f;
                    chirpPhase = 0f;
                    nextChirp = time + 0.09 + (Noise() + 1f) * 0.05;
                }
                chirpEnv *= 1f - 38f * dt;
                float f0 = Mathf.Clamp(chirpFreq + chirpGlide * (1f - chirpEnv) * 0.08f, 1500f, 6500f);
                chirpPhase += f0 * dt;
                float birdS = Mathf.Sin(chirpPhase * 2f * Mathf.PI) * chirpEnv * chirpEnv * 0.22f * chirpPan;

                // Crickets: ~4.4 kHz pulsed ~32 times a second, in trills that come and go; a second one further off.
                cricketPhase += 4400f * dt;
                cricketPhase2 += 3900f * dt;
                float pulse = Mathf.Max(0f, Mathf.Sin(tt * 2f * Mathf.PI * 32f));
                float trill = Mathf.Sin(tt * 2f * Mathf.PI * 0.45f) > -0.2f ? 1f : 0f;
                float trill2 = Mathf.Sin(tt * 2f * Mathf.PI * 0.31f + 1.7f) > 0.1f ? 1f : 0f;
                float cricketS = (Mathf.Sin(cricketPhase * 2f * Mathf.PI) * pulse * pulse * trill * 0.07f
                                  + Mathf.Sin(cricketPhase2 * 2f * Mathf.PI) * Mathf.Max(0f, Mathf.Sin(tt * 2f * Mathf.PI * 27f)) * trill2 * 0.035f);

                float sample = surfS * sSurf + windS * sWind + caveS * sCave + swampS * sSwamp + birdS * sBirds + cricketS * sCrickets;
                // Ambience sits well under the game's other sounds; a soft knee instead of a hard clip.
                sample *= MasterGain;
                sample = sample / (1f + Mathf.Abs(sample));
                for (int ch = 0; ch < channels; ch++) data[i + ch] = sample;
                time += dt;
            }
        }
    }
}
