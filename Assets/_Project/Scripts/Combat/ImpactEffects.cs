using System;
using System.Collections.Generic;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Impact particles and synthesised combat sounds (generated at startup, so no audio assets are needed).
    /// Static entry points are safe to call when no instance exists. Purely cosmetic.
    /// </summary>
    public class ImpactEffects : MonoBehaviour
    {
        const int SampleRate = 44100;

        [Tooltip("Particle material (URP Particles/Unlit). Assigned by the scene builder; falls back to finding the shader.")]
        [SerializeField] Material particleMaterial;
        [SerializeField] int voices = 8;

        static ImpactEffects instance;
        ParticleSystem sparks;
        AudioSource[] sources;
        int nextSource;
        AudioClip[] smacks, efforts, pains;
        AudioClip groan, growl, snarl, yelp;
        AudioClip thud, crack, clang, block, whoosh, hurt, boom, surge, drum, chime, dull, buzz, fanfare, tell, stepSoft, stepWood, stepStone, land, blip, warn, counter, howl;

        static readonly Color HitColor = new Color(1f, 0.9f, 0.6f);
        static readonly Color RenColor = new Color(1f, 0.55f, 0.15f);
        static readonly Color GuardColor = new Color(0.45f, 0.65f, 1f);
        static readonly Color ParryColor = new Color(0.8f, 0.95f, 1f);
        static readonly Color HurtColor = new Color(0.9f, 0.2f, 0.2f);
        static readonly Color KoColor = new Color(1f, 0.35f, 0.1f);

        void Awake()
        {
            instance = this;
            sparks = CreateSparks();
            sources = new AudioSource[Mathf.Max(1, voices)];
            for (int i = 0; i < sources.Length; i++)
            {
                sources[i] = gameObject.AddComponent<AudioSource>();
                sources[i].playOnAwake = false;
                sources[i].spatialBlend = 0f;
            }
            var rng = new System.Random(1234);
            thud = Synth("Thud", 0.22f, t => Sweep(t, 150f, 55f, 0.22f) * Mathf.Exp(-t * 16f) + Noise(rng) * 0.35f * Mathf.Exp(-t * 70f));
            hurt = Synth("Hurt", 0.25f, t => Sweep(t, 110f, 40f, 0.25f) * Mathf.Exp(-t * 12f) + Noise(rng) * 0.25f * Mathf.Exp(-t * 50f));
            crack = Synth("Crack", 0.45f, t => Noise(rng) * 0.7f * Mathf.Exp(-t * 28f) + Mathf.Sin(2f * Mathf.PI * 60f * t) * 0.8f * Mathf.Exp(-t * 7f));
            block = Synth("Block", 0.15f, t => Mathf.Sin(2f * Mathf.PI * 230f * t) * 0.6f * Mathf.Exp(-t * 30f) + Noise(rng) * 0.3f * Mathf.Exp(-t * 90f));
            clang = Synth("Clang", 0.8f, t => (Mathf.Sin(2f * Mathf.PI * 880f * t) + 0.6f * Mathf.Sin(2f * Mathf.PI * 1331f * t)
                                              + 0.4f * Mathf.Sin(2f * Mathf.PI * 2417f * t)) * 0.3f * Mathf.Exp(-t * 6f));
            boom = Synth("Boom", 0.9f, t => Sweep(t, 90f, 30f, 0.9f) * Mathf.Exp(-t * 4f) + Noise(rng) * 0.6f * Mathf.Exp(-t * 18f));
            // Ren rising: a hum that climbs and swells, with breathy noise underneath.
            float surgeLow = 0f;
            surge = Synth("Surge", 0.7f, t =>
            {
                surgeLow += (Noise(rng) - surgeLow) * 0.05f;
                float swell = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.7f)) * Mathf.Clamp01(t / 0.08f);
                return (Sweep(t, 70f, 150f, 0.7f) * 0.6f + 0.35f * Sweep(t, 140f, 300f, 0.7f) + surgeLow * 2.5f) * swell * 0.7f;
            });
            // Jajanken chant beat: a taiko-like drum.
            drum = Synth("Drum", 0.4f, t => Sweep(t, 150f, 58f, 0.4f) * Mathf.Exp(-t * 9f) + Noise(rng) * 0.4f * Mathf.Exp(-t * 120f));
            // Training: a small bell for a clean rep or a reached target, a dull knock for poor form, a low buzz for a
            // miss, and a rising four-note arpeggio when a session is done.
            chime = Synth("Chime", 0.6f, t => (Mathf.Sin(2f * Mathf.PI * 1046f * t) + 0.45f * Mathf.Sin(2f * Mathf.PI * 2887f * t) * Mathf.Exp(-t * 10f))
                                              * 0.45f * Mathf.Exp(-t * 6f) * Mathf.Clamp01(t / 0.004f));
            // An enemy's wind-up: a short bright metallic "ting" that cuts through the fight.
            tell = Synth("Tell", 0.35f, t => (Mathf.Sin(2f * Mathf.PI * 1760f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 2640f * t))
                                            * 0.3f * Mathf.Exp(-t * 14f) * Mathf.Clamp01(t / 0.002f) + Noise(rng) * 0.2f * Mathf.Exp(-t * 200f));
            dull = Synth("Dull", 0.2f, t => Sweep(t, 240f, 120f, 0.2f) * 0.7f * Mathf.Exp(-t * 22f) + Noise(rng) * 0.15f * Mathf.Exp(-t * 80f));
            buzz = Synth("Buzz", 0.32f, t => Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 98f * t)) * 0.16f * Mathf.Clamp01(t / 0.01f) * Mathf.Clamp01((0.32f - t) / 0.08f)
                                             + Mathf.Sin(2f * Mathf.PI * 196f * t) * 0.12f);
            fanfare = Synth("Fanfare", 1.3f, t =>
            {
                float v = 0f;
                float[] notes = { 523f, 659f, 784f, 1046f };
                for (int n = 0; n < notes.Length; n++)
                {
                    float u = t - n * 0.1f;
                    if (u < 0f) continue;
                    float decay = Mathf.Exp(-u * (n == notes.Length - 1 ? 2.6f : 7f));
                    v += (Mathf.Sin(2f * Mathf.PI * notes[n] * u) + 0.3f * Mathf.Sin(4f * Mathf.PI * notes[n] * u)) * decay * Mathf.Clamp01(u / 0.005f);
                }
                return v * 0.28f;
            });
            // Footsteps: a muffled scuff on earth and grass, a hollow knock on boards, a short click on stone.
            float soft = 0f;
            stepSoft = Synth("StepSoft", 0.12f, t =>
            {
                soft += (Noise(rng) - soft) * 0.18f;
                return soft * 2.4f * Mathf.Exp(-t * 38f) + Sweep(t, 95f, 60f, 0.12f) * 0.35f * Mathf.Exp(-t * 45f);
            });
            stepWood = Synth("StepWood", 0.14f, t => Sweep(t, 240f, 175f, 0.14f) * 0.55f * Mathf.Exp(-t * 32f) + Noise(rng) * 0.18f * Mathf.Exp(-t * 140f));
            float grit = 0f;
            stepStone = Synth("StepStone", 0.09f, t =>
            {
                grit += (Noise(rng) - grit) * 0.6f;
                return grit * 0.55f * Mathf.Exp(-t * 70f) + Mathf.Sin(2f * Mathf.PI * 520f * t) * 0.08f * Mathf.Exp(-t * 60f);
            });
            float dust = 0f;
            land = Synth("Land", 0.35f, t =>
            {
                dust += (Noise(rng) - dust) * 0.1f;
                return Sweep(t, 85f, 42f, 0.35f) * 0.8f * Mathf.Exp(-t * 13f) + dust * 2.2f * Mathf.Exp(-t * 16f);
            });
            // A short vowel-ish blip: the "voice" of someone talking (pitched per speaker).
            blip = Synth("Blip", 0.07f, t => (Mathf.Sin(2f * Mathf.PI * 420f * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * 840f * t) * 0.25f
                                               + Mathf.Sin(2f * Mathf.PI * 1260f * t) * 0.12f) * Mathf.Clamp01(t / 0.008f) * Mathf.Exp(-t * 28f));
            // A low, rising horn: the wind-up you can't block.
            warn = Synth("Warn", 0.55f, t => (Mathf.Sign(Mathf.Sin(2f * Mathf.PI * (70f * t + 40f * t * t))) * 0.25f + Sweep(t, 140f, 200f, 0.55f) * 0.5f)
                                             * Mathf.Clamp01(t / 0.05f) * Mathf.Clamp01((0.55f - t) / 0.15f));
            // Counter: a bright crack with a ringing top.
            counter = Synth("Counter", 0.6f, t => Noise(rng) * 0.6f * Mathf.Exp(-t * 35f) + Sweep(t, 180f, 70f, 0.6f) * 0.7f * Mathf.Exp(-t * 9f)
                                                   + Mathf.Sin(2f * Mathf.PI * 1568f * t) * 0.3f * Mathf.Exp(-t * 6f));
            // A wolf's howl: a breathy tone rising, holding with a waver, and falling away.
            float howlPhase = 0f;
            howl = Synth("Howl", 2.4f, t =>
            {
                float f = t < 0.5f ? Mathf.Lerp(380f, 640f, t / 0.5f) : t < 1.7f ? 640f + 25f * Mathf.Sin(t * 30f) : Mathf.Lerp(640f, 420f, (t - 1.7f) / 0.7f);
                howlPhase += f / SampleRate;
                float env = Mathf.Clamp01(t / 0.25f) * Mathf.Clamp01((2.4f - t) / 0.6f);
                return (Mathf.Sin(2f * Mathf.PI * howlPhase) * 0.5f + Mathf.Sin(4f * Mathf.PI * howlPhase) * 0.12f + Noise(rng) * 0.05f) * env;
            });
            BuildVoices(rng);
            float low = 0f;
            whoosh = Synth("Whoosh", 0.3f, t =>
            {
                low += (Noise(rng) - low) * 0.08f; // one-pole low-pass: breathy rather than hissy
                return low * 2.2f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.3f));
            });
        }

        static bool mutedNoticeShown;

        /// <summary>A volume slider dragged to zero is easy to miss: say so once per run instead of staying silent.</summary>
        void Start()
        {
            if (mutedNoticeShown || GameSettings.SfxVolume > 0.02f || GameSession.Instance == null) return;
            mutedNoticeShown = true;
            GameSession.Instance.PushNotice("Sound effects are muted. Raise them with Esc → Sound effects.", 6f);
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        // ------------------------------------------------------------------ Public API

        public static void Hit(Vector3 at, bool heavy, bool ren)
        {
            Burst(at, ren ? RenColor : HitColor, heavy ? 22 : 12, heavy ? 1.3f : 1f);
            Play("Hit", i => i.thud, heavy ? 1f : 0.7f, heavy ? 0.85f : 1.05f);
            Play("Slap", i => Pick(i.smacks), heavy ? 0.75f : 0.55f, heavy ? 0.85f : 1f, 0.1f); // the slap of the contact on top of the body thud
        }

        public static void GuardBreak(Vector3 at)
        {
            Burst(at, GuardColor, 26, 1.4f);
            Play("GuardBreak", i => i.crack, 0.9f, 1.1f);
        }

        public static void Blocked(Vector3 at)
        {
            Burst(at, GuardColor, 8, 0.7f);
            Play("Block", i => i.block, 0.6f, 1f);
        }

        public static void Parry(Vector3 at)
        {
            Burst(at, ParryColor, 30, 1.5f);
            Play("Parry", i => i.clang, 0.8f, 1f);
        }

        public static void PerfectDodge(Vector3 at)
        {
            Burst(at, ParryColor, 14, 0.8f);
            Play("Whoosh", i => i.whoosh, 0.7f, 1.3f);
        }

        public static void PlayerHurt(Vector3 at)
        {
            Burst(at, HurtColor, 10, 0.9f);
            Play("Hurt", i => i.hurt, 0.8f, 1f);
            Play("Slap", i => Pick(i.smacks), 0.5f, 0.9f, 0.1f);
            if (UnityEngine.Random.value < 0.6f) Play("Pain", i => Pick(i.pains), 0.32f, 1.12f, 0.05f);
        }

        public static void Ko(Vector3 at)
        {
            Burst(at, KoColor, 60, 2.2f);
            Play("KO", i => i.boom, 1f, 1f);
            Play("GuardBreak", i => i.crack, 0.8f, 0.8f);
        }

        /// <summary>Raising Ren: heavier and lower the more presence it has.</summary>
        public static void RenRaise(float presence) =>
            Play("AuraSurge", i => i.surge, Mathf.Clamp(0.35f + 0.15f * presence, 0.35f, 0.85f), Mathf.Clamp(1.15f - 0.1f * presence, 0.8f, 1.1f));

        /// <summary>A rival's aura flares as it winds up: a lower, quieter surge that doubles as an audio cue.</summary>
        public static void RivalFlare(float presence) => Play("AuraSurge", i => i.surge, 0.3f + 0.08f * presence, 0.75f);

        /// <summary>One beat per word of the Jajanken chant, climbing in pitch toward the release.</summary>
        public static void ChantBeat(int stage) => Play("ChantDrum", i => i.drum, 0.55f + 0.15f * stage, 0.9f + 0.12f * stage);

        /// <summary>Rock leaves the fist.</summary>
        public static void RockThrow(float charge)
        {
            Play("Whoosh", i => i.whoosh, 0.6f + 0.4f * charge, 0.7f);
            Play("AuraSurge", i => i.surge, 0.5f * charge, 1.4f);
        }

        static readonly Color TellColor = new Color(1f, 0.3f, 0.15f);

        /// <summary>An opponent starts a wind-up: a glint at the striking hand and a ting (lower for heavy hitters).</summary>
        public static void Tell(Vector3 at, bool heavy)
        {
            Burst(at, TellColor, heavy ? 14 : 8, heavy ? 0.6f : 0.4f);
            Play("Tell", i => i.tell, heavy ? 0.5f : 0.38f, heavy ? 0.75f : 1f, 0.03f);
        }

        public static void Swing(bool heavy) => Play("Whoosh", i => i.whoosh, heavy ? 0.35f : 0.2f, heavy ? 0.8f : 1.2f);

        /// <summary>A weapon's swing: heft 0 (a dagger's quick hiss) .. 1 (a hammer's deep rush of air).</summary>
        public static void Swing(bool heavy, float heft) =>
            Play("Whoosh", i => i.whoosh, (heavy ? 0.35f : 0.2f) * Mathf.Lerp(0.85f, 1.5f, heft), (heavy ? 0.8f : 1.2f) * Mathf.Lerp(1.3f, 0.65f, heft));
        public static void Dodge() => Play("Whoosh", i => i.whoosh, 0.45f, 1f);

        // ------------------------------------------------------------------ Voices

        /// <summary>
        /// A fighter's voice: <paramref name="pitch"/> sets the voice (about 0.8 deep .. 1.25 high); beasts snarl,
        /// yelp and growl instead of shouting.
        /// </summary>
        public static void Effort(float pitch, bool beast)
        {
            if (beast) Play("Snarl", i => i.snarl, 0.5f, pitch, 0.08f);
            else Play("Effort", i => Pick(i.efforts), 0.42f, pitch, 0.05f);
        }

        public static void Pain(float pitch, bool beast)
        {
            if (beast) Play("Yelp", i => i.yelp, 0.42f, pitch, 0.1f);
            else Play("Pain", i => Pick(i.pains), 0.45f, pitch, 0.05f);
        }

        public static void Down(float pitch, bool beast)
        {
            if (beast) Play("Yelp", i => i.yelp, 0.55f, pitch * 0.8f, 0.05f);
            else Play("Down", i => i.groan, 0.5f, pitch, 0.04f);
        }

        /// <summary>A beast's warning rumble as it squares up.</summary>
        public static void Growl(float pitch) => Play("Growl", i => i.growl, 0.45f, pitch, 0.1f);

        /// <summary>The player's own shout on a heavy swing.</summary>
        public static void PlayerEffort() => Play("Effort", i => Pick(i.efforts), 0.24f, 1.15f, 0.05f);

        // ------------------------------------------------------------------ Movement

        public enum Surface { Soft, Wood, Stone }

        /// <summary>One footfall; <paramref name="pace"/> 0 (walk) .. 1 (flat-out sprint).</summary>
        public static void Footstep(Surface surface, float pace)
        {
            float volume = Mathf.Lerp(0.07f, 0.17f, pace);
            switch (surface)
            {
                case Surface.Wood: Play("Step_Wood", i => i.stepWood, volume * 1.2f, 1f, 0.12f); break;
                case Surface.Stone: Play("Step_Stone", i => i.stepStone, volume, 1f, 0.15f); break;
                default: Play("Step_Grass", i => i.stepSoft, volume * 1.3f, 1f, 0.15f); break;
            }
        }

        /// <summary>Touching down after a fall: a thump and a puff of dust, bigger the harder you land.</summary>
        public static void Land(Vector3 feet, float strength, Surface surface)
        {
            strength = Mathf.Clamp01(strength);
            Burst(feet + Vector3.up * 0.1f, DustColor, 4 + (int)(16f * strength), 0.3f + 0.4f * strength);
            Play("Land", i => i.land, 0.18f + 0.5f * strength, 1.1f - 0.25f * strength);
            Footstep(surface, 1f);
        }

        // ------------------------------------------------------------------ Training

        static readonly Color GoldColor = new Color(1f, 0.8f, 0.3f);
        static readonly Color DustColor = new Color(0.6f, 0.52f, 0.42f);

        /// <summary>A rep, pad or target done well: a bell (brighter the better) and a puff of gold.</summary>
        public static void TrainingHit(Vector3 at, float quality)
        {
            Burst(at, Color.Lerp(DustColor, GoldColor, quality), 6 + (int)(14f * quality), 0.55f);
            Play("TrainingGood", i => i.chime, 0.3f + 0.25f * quality, 0.85f + 0.3f * quality, 0.01f);
        }

        /// <summary>Done, but done badly: a dull knock.</summary>
        public static void TrainingPoor(Vector3 at)
        {
            Burst(at, DustColor, 5, 0.45f);
            Play("TrainingPoor", i => i.dull, 0.55f, 1f);
        }

        /// <summary>A target missed or a rep failed.</summary>
        public static void TrainingMiss() => Play("TrainingMiss", i => i.buzz, 0.45f, 1f, 0f);

        /// <summary>The next note of a run (sprint checkpoints climb a scale; <paramref name="step"/> 0..7).</summary>
        public static void TrainingStep(Vector3 at, int step)
        {
            int[] scale = { 0, 2, 4, 5, 7, 9, 11, 12 };
            Burst(at, GoldColor, 10, 0.6f);
            Play("TrainingGood", i => i.chime, 0.4f, 0.75f * Mathf.Pow(2f, scale[Mathf.Clamp(step, 0, 7) % 8] / 12f), 0f);
        }

        /// <summary>A session finished in full: a fanfare and a big gold burst.</summary>
        public static void TrainingComplete(Vector3 at, float quality)
        {
            Burst(at, GoldColor, 30 + (int)(30f * quality), 1.3f);
            Play("Fanfare", i => i.fanfare, 0.6f, 1f, 0f);
        }

        /// <summary>One syllable of someone talking; <paramref name="pitch"/> sets the voice.</summary>
        public static void Voice(float pitch) => Play("Voice", i => i.blip, 0.22f, pitch, 0.12f);

        /// <summary>The wind-up of an attack that can't be blocked: a red flare and a low horn.</summary>
        public static void PowerTell(Vector3 at)
        {
            Burst(at, HurtColor, 18, 1.1f);
            Play("Warning", i => i.warn, 0.55f, 1f, 0.03f);
        }

        /// <summary>A counter-attack landing out of a parry or a perfect dodge.</summary>
        public static void Counter(Vector3 at)
        {
            Burst(at, ParryColor, 30, 1.5f);
            Play("Counter", i => i.counter, 0.9f, 1f, 0.04f);
        }

        /// <summary>A thrown stone leaving the hand.</summary>
        public static void Throw() => Play("Whoosh", i => i.whoosh, 0.5f, 1.5f);

        /// <summary>A wolf howling somewhere out in the dark.</summary>
        public static void Howl() => Play("Howl", i => i.howl, 0.35f, 1f, 0.08f);

        /// <summary>The last opponent of a fight goes down.</summary>
        public static void Victory(Vector3 at)
        {
            Burst(at, GoldColor, 36, 1.2f);
            Play("Fanfare", i => i.fanfare, 0.45f, 1.12f, 0f);
        }

        // ------------------------------------------------------------------ Menus and trade (recorded only)

        /// <summary>A button pressed.</summary>
        public static void UiClick() => Play("UI_Click", i => i.blip, 0.35f, 1f, 0.04f);
        /// <summary>A screen opening (the journal).</summary>
        public static void UiOpen() => Play("UI_Open", i => null, 0.4f, 1f, 0.03f);
        /// <summary>A screen closing.</summary>
        public static void UiClose() => Play("UI_Close", i => null, 0.4f, 1f, 0.03f);
        /// <summary>Something done (bought, used, accepted).</summary>
        public static void UiConfirm() => Play("UI_Confirm", i => i.chime, 0.4f, 1f, 0.02f);
        /// <summary>Not allowed (not enough Jenny, bag full).</summary>
        public static void UiError() => Play("UI_Error", i => i.buzz, 0.4f, 1f, 0f);
        /// <summary>Jenny changing hands.</summary>
        public static void Coins() => Play("Coins", i => i.chime, 0.5f, 1f, 0.05f);

        // ------------------------------------------------------------------ Internals

        static void Burst(Vector3 at, Color color, int count, float scale)
        {
            if (instance == null || instance.sparks == null) return;
            var main = instance.sparks.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f * scale, 7f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f * scale, 0.13f * scale);
            var p = new ParticleSystem.EmitParams { position = at, startColor = color, applyShapeToPosition = true };
            instance.sparks.Emit(p, count);
        }

        /// <summary>
        /// Recorded sounds win over the synthesised ones: any audio files in Resources/Sfx/&lt;slot&gt;/ replace that
        /// sound (one picked at random each time, never the same file twice in a row). A slot with no files keeps the
        /// sound made in code. Assets/_Project/Audio/SOUNDS.md lists the slots.
        /// </summary>
        static readonly Dictionary<string, AudioClip[]> recorded = new Dictionary<string, AudioClip[]>();
        static readonly Dictionary<string, int> lastPicked = new Dictionary<string, int>();
        static readonly Dictionary<string, float> emptyCheckedAt = new Dictionary<string, float>();

        /// <summary>
        /// Forget what was found on every Play: the editor here keeps static fields between Play sessions (domain
        /// reload off), so a folder that was empty once stayed "empty" after new recordings were dropped in.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ForgetRecorded()
        {
            recorded.Clear();
            lastPicked.Clear();
            emptyCheckedAt.Clear();
        }

        public static AudioClip Recorded(string slot)
        {
            // An empty slot is looked at again every couple of seconds, so a sound dropped in mid-play is picked up.
            if (recorded.TryGetValue(slot, out var clips) && clips.Length == 0
                && emptyCheckedAt.TryGetValue(slot, out float at) && Time.realtimeSinceStartup - at > 2f)
                recorded.Remove(slot);
            if (!recorded.TryGetValue(slot, out clips))
            {
                recorded[slot] = clips = Resources.LoadAll<AudioClip>("Sfx/" + slot);
                if (clips.Length == 0) emptyCheckedAt[slot] = Time.realtimeSinceStartup;
            }
            if (clips == null || clips.Length == 0) return null;
            if (clips.Length == 1) return clips[0];
            if (!lastPicked.TryGetValue(slot, out int last)) last = -1;
            int k = UnityEngine.Random.Range(0, last < 0 ? clips.Length : clips.Length - 1);
            if (last >= 0 && k >= last) k++;
            lastPicked[slot] = k;
            return clips[k];
        }

        static void Play(string slot, Func<ImpactEffects, AudioClip> pick, float volume, float pitch, float jitter = 0.07f)
        {
            if (instance == null || GameSettings.SfxVolume <= 0f) return;
            var clip = Recorded(slot) ?? pick(instance);
            if (clip == null) return;
            var source = instance.sources[instance.nextSource];
            instance.nextSource = (instance.nextSource + 1) % instance.sources.Length;
            source.pitch = pitch * UnityEngine.Random.Range(1f - jitter, 1f + jitter);
            source.PlayOneShot(clip, volume * GameSettings.SfxVolume);
        }

        ParticleSystem CreateSparks()
        {
            var go = new GameObject("ImpactSparks");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
            main.gravityModifier = 0.8f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.useUnscaledTime = true; // sparks keep flying through hit-stop
            main.maxParticles = 400;

            var emission = ps.emission;
            emission.enabled = false;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.08f;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            if (particleMaterial == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (shader != null) particleMaterial = new Material(shader);
            }
            if (particleMaterial != null) renderer.sharedMaterial = particleMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        static AudioClip Synth(string name, float seconds, Func<float, float> sample)
        {
            int count = Mathf.CeilToInt(seconds * SampleRate);
            var data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float fadeOut = Mathf.Clamp01((count - i) / (SampleRate * 0.01f)); // avoid an end click
                data[i] = Mathf.Clamp(sample(t), -1f, 1f) * fadeOut;
            }
            var clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Sine whose frequency glides from <paramref name="from"/> to <paramref name="to"/> over the clip.</summary>
        static float Sweep(float t, float from, float to, float length)
        {
            float k = (to - from) / length;
            return Mathf.Sin(2f * Mathf.PI * (from * t + 0.5f * k * t * t));
        }

        static AudioClip Pick(AudioClip[] clips) => clips == null || clips.Length == 0 ? null : clips[UnityEngine.Random.Range(0, clips.Length)];

        /// <summary>
        /// A two-pole resonator: the vocal tract's formant at <paramref name="freq"/>. Running a buzzing glottal source
        /// through two or three of these turns a sawtooth into a vowel.
        /// </summary>
        sealed class Formant
        {
            readonly float a1, a2, gain;
            float y1, y2;
            public Formant(float freq, float bandwidth)
            {
                float r = Mathf.Exp(-Mathf.PI * bandwidth / SampleRate);
                a1 = 2f * r * Mathf.Cos(2f * Mathf.PI * freq / SampleRate);
                a2 = -r * r;
                gain = 1f - r;
            }
            public float Step(float x)
            {
                float y = gain * x + a1 * y1 + a2 * y2;
                y2 = y1; y1 = y;
                return y;
            }
        }

        /// <summary>
        /// One shout: a glottal buzz gliding from <paramref name="f0From"/> to <paramref name="f0To"/> Hz through vowel
        /// formants, with breath noise and a shaped envelope (fast attack, held, falling away).
        /// </summary>
        static AudioClip Vocal(string name, float seconds, float f0From, float f0To, float[] formants, float breath, float attack,
                               System.Random rng, float rough = 0f)
        {
            var bank = new Formant[formants.Length];
            for (int i = 0; i < formants.Length; i++) bank[i] = new Formant(formants[i], 80f + formants[i] * 0.08f);
            float phase = 0f, peak = 0f;
            var data = new float[Mathf.CeilToInt(seconds * SampleRate)];
            for (int n = 0; n < data.Length; n++)
            {
                float t = (float)n / SampleRate, u = t / seconds;
                float f0 = Mathf.Lerp(f0From, f0To, u * u * (3f - 2f * u)) * (1f + 0.012f * Mathf.Sin(2f * Mathf.PI * 5.5f * t));
                if (rough > 0f) f0 *= 1f + rough * Noise(rng) * 0.25f;
                phase += f0 / SampleRate;
                phase -= Mathf.Floor(phase);
                float source = (1f - 2f * phase) * 0.6f + Noise(rng) * breath;
                float env = Mathf.Clamp01(t / attack) * Mathf.Pow(1f - u, 1.6f);
                if (rough > 0f) env *= 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 28f * t);
                float y = 0f;
                for (int i = 0; i < bank.Length; i++) y += bank[i].Step(source) * (i == 0 ? 1f : 0.55f / i);
                data[n] = y * env;
                peak = Mathf.Max(peak, Mathf.Abs(data[n]));
            }
            if (peak > 0f) for (int n = 0; n < data.Length; n++) data[n] *= 0.8f / peak;
            var clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        void BuildVoices(System.Random rng)
        {
            float[] ah = { 730f, 1090f, 2440f }, uh = { 520f, 1190f, 2390f }, eh = { 530f, 1840f, 2480f }, oh = { 570f, 840f, 2410f };
            efforts = new[]
            {
                Vocal("Effort Hah", 0.26f, 165f, 125f, ah, 0.35f, 0.012f, rng),
                Vocal("Effort Hyah", 0.34f, 150f, 190f, eh, 0.3f, 0.02f, rng),
                Vocal("Effort Hup", 0.2f, 140f, 120f, uh, 0.45f, 0.008f, rng),
            };
            pains = new[]
            {
                Vocal("Pain Ugh", 0.3f, 150f, 95f, uh, 0.4f, 0.01f, rng),
                Vocal("Pain Agh", 0.26f, 185f, 120f, ah, 0.35f, 0.01f, rng),
                Vocal("Pain Oof", 0.22f, 135f, 100f, oh, 0.55f, 0.006f, rng),
            };
            groan = Vocal("Groan", 0.95f, 130f, 72f, oh, 0.3f, 0.04f, rng);
            snarl = Vocal("Snarl", 0.38f, 210f, 150f, new[] { 800f, 1500f }, 0.9f, 0.015f, rng, 0.5f);
            yelp = Vocal("Yelp", 0.26f, 720f, 380f, new[] { 900f, 1700f }, 0.25f, 0.005f, rng);
            growl = Vocal("Growl", 1.1f, 62f, 55f, new[] { 380f, 900f }, 1.1f, 0.12f, rng, 0.9f);

            // Contact slaps: a short band of noise around 1–2 kHz (the "smack") with a low knock under it.
            smacks = new AudioClip[3];
            for (int v = 0; v < smacks.Length; v++)
            {
                var band = new Formant(1300f + 450f * v, 900f);
                float knock = 190f + 50f * v;
                smacks[v] = Synth("Smack " + v, 0.1f, t => band.Step(Noise(rng)) * 1.0f * Mathf.Exp(-t * 75f)
                                                           + Mathf.Sin(2f * Mathf.PI * knock * t) * 0.45f * Mathf.Exp(-t * 45f));
            }
        }

        static float Noise(System.Random rng) => (float)(rng.NextDouble() * 2.0 - 1.0);
    }
}
