using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace HunterAwakening
{
    /// <summary>
    /// The sound of a Hatsu: a small synthesizer (waves, glides, envelopes, vibrato, noise, echo, chords, layers), a
    /// melody player ("C5 E5 G5:2"), and the player's own audio files (wav / ogg / mp3 dropped in the Hatsu/Sounds
    /// folder). Clips are generated once and cached by their recipe; everything plays through a small pool of sources,
    /// in 3D when given a position.
    /// </summary>
    public class HatsuSound : MonoBehaviour
    {
        const int Rate = 44100;
        const int MaxCached = 128;
        const float MaxSeconds = 6f;
        const long MaxFileBytes = 8L * 1024 * 1024;
        const int MaxFiles = 48;

        public enum Wave { Sine, Square, Saw, Triangle, Noise, Pulse }

        /// <summary>One synthesized voice. Frequencies in Hz.</summary>
        public struct Voice
        {
            public Wave wave;
            public float pitch, to, length, attack, release, volume;
            public float vibrato, vibratoRate, tremolo, noise, echo, echoTime, crush, harmonics, delay;
            public float[] chord;

            public static Voice Default => new Voice
            {
                wave = Wave.Sine, pitch = 440f, to = -1f, length = 0.4f, attack = 0.01f, release = 0.25f, volume = 0.8f,
                vibratoRate = 6f, echoTime = 0.18f,
            };

            public string Key()
            {
                var sb = new StringBuilder();
                sb.Append((int)wave).Append('|').Append(pitch.ToString("0.##", CultureInfo.InvariantCulture)).Append('|')
                  .Append(to.ToString("0.##", CultureInfo.InvariantCulture)).Append('|').Append(length.ToString("0.###", CultureInfo.InvariantCulture))
                  .Append('|').Append(attack.ToString("0.###", CultureInfo.InvariantCulture)).Append('|').Append(release.ToString("0.###", CultureInfo.InvariantCulture))
                  .Append('|').Append(volume.ToString("0.##", CultureInfo.InvariantCulture)).Append('|').Append(vibrato.ToString("0.##", CultureInfo.InvariantCulture))
                  .Append('|').Append(vibratoRate.ToString("0.#", CultureInfo.InvariantCulture)).Append('|').Append(tremolo.ToString("0.##", CultureInfo.InvariantCulture))
                  .Append('|').Append(noise.ToString("0.##", CultureInfo.InvariantCulture)).Append('|').Append(echo.ToString("0.##", CultureInfo.InvariantCulture))
                  .Append('|').Append(echoTime.ToString("0.##", CultureInfo.InvariantCulture)).Append('|').Append(crush.ToString("0.##", CultureInfo.InvariantCulture))
                  .Append('|').Append(harmonics.ToString("0.##", CultureInfo.InvariantCulture)).Append('|').Append(delay.ToString("0.###", CultureInfo.InvariantCulture));
                if (chord != null) foreach (var c in chord) sb.Append('c').Append(c.ToString("0.#", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        static HatsuSound instance;
        readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, AudioClip> files = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);
        readonly List<string> fileErrors = new List<string>();
        AudioSource[] sources;
        int next;
        bool filesLoading;

        static HatsuSound Instance
        {
            get
            {
                if (instance != null) return instance;
                var go = new GameObject("Hatsu Sound");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<HatsuSound>();
                instance.sources = new AudioSource[10];
                for (int i = 0; i < instance.sources.Length; i++)
                {
                    var child = new GameObject("Voice " + i);
                    child.transform.SetParent(go.transform, false);
                    var s = child.AddComponent<AudioSource>();
                    s.playOnAwake = false;
                    s.rolloffMode = AudioRolloffMode.Linear;
                    s.minDistance = 4f;
                    s.maxDistance = 45f;
                    s.dopplerLevel = 0f;
                    instance.sources[i] = s;
                }
                return instance;
            }
        }

        // ------------------------------------------------------------------ Playing

        /// <summary>Plays a clip: in 3D at <paramref name="at"/> when given, flat otherwise.</summary>
        public static void Play(AudioClip clip, float volume = 1f, float pitch = 1f, Vector3? at = null)
        {
            if (clip == null || GameSettings.SfxVolume <= 0f || !Application.isPlaying) return;
            var self = Instance;
            var source = self.sources[self.next];
            self.next = (self.next + 1) % self.sources.Length;
            source.Stop();
            source.clip = clip;
            source.pitch = Mathf.Clamp(pitch, 0.25f, 3f);
            source.volume = Mathf.Clamp01(volume) * GameSettings.SfxVolume;
            source.spatialBlend = at.HasValue ? 0.85f : 0f;
            if (at.HasValue) source.transform.position = at.Value;
            source.Play();
        }

        // ------------------------------------------------------------------ Synthesis

        /// <summary>Renders one or more voices mixed into one clip (cached by recipe).</summary>
        public static AudioClip Synth(IList<Voice> layers)
        {
            if (layers == null || layers.Count == 0) return null;
            var key = new StringBuilder("syn");
            foreach (var v in layers) key.Append('#').Append(v.Key());
            var self = Instance;
            if (self.cache.TryGetValue(key.ToString(), out var cached) && cached != null) return cached;

            float total = 0f;
            foreach (var v in layers) total = Mathf.Max(total, Tail(v));
            int count = Mathf.Clamp(Mathf.CeilToInt(total * Rate), 64, (int)(MaxSeconds * Rate));
            var data = new float[count];
            foreach (var v in layers) Render(v, data);
            Normalize(data);
            return self.Store(key.ToString(), data);
        }

        static float Tail(Voice v) => Mathf.Min(MaxSeconds, v.delay + v.length + (v.echo > 0f ? v.echoTime * 4f : 0f));

        static void Render(Voice v, float[] data)
        {
            var rng = new System.Random(v.Key().GetHashCode());
            float length = Mathf.Max(0.02f, v.length);
            int start = Mathf.Clamp((int)(v.delay * Rate), 0, data.Length);
            int n = Mathf.Min(data.Length - start, Mathf.CeilToInt(length * Rate));
            float[] offsets = v.chord != null && v.chord.Length > 0 ? v.chord : new[] { 0f };
            float to = v.to > 0f ? v.to : v.pitch;
            float bits = v.crush > 0f ? Mathf.Lerp(16f, 3f, Mathf.Clamp01(v.crush)) : 0f;
            var voice = new float[n];
            foreach (var semis in offsets)
            {
                float ratio = Mathf.Pow(2f, semis / 12f);
                double phase = 0;
                float hold = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = (float)i / Rate;
                    float k = t / length;
                    // Glide exponentially: a pitch sweep sounds even to the ear.
                    float f = v.pitch * Mathf.Pow(to / Mathf.Max(1f, v.pitch), k) * ratio;
                    if (v.vibrato > 0f) f *= Mathf.Pow(2f, v.vibrato / 12f * Mathf.Sin(2f * Mathf.PI * v.vibratoRate * t));
                    phase += f / Rate;
                    float p = (float)(phase - Math.Floor(phase));
                    float s = Osc(v.wave, p, rng, ref hold, f);
                    if (v.harmonics > 0f)
                        s += v.harmonics * (0.5f * Osc(Wave.Sine, (p * 2f) % 1f, rng, ref hold, f) + 0.25f * Osc(Wave.Sine, (p * 3f) % 1f, rng, ref hold, f));
                    if (v.noise > 0f) s = Mathf.Lerp(s, (float)(rng.NextDouble() * 2 - 1), Mathf.Clamp01(v.noise));
                    voice[i] += s / offsets.Length;
                }
            }
            float attack = Mathf.Clamp(v.attack, 0.001f, length);
            float release = Mathf.Clamp(v.release, 0.005f, length);
            var outBuf = new float[data.Length - start];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float env = Mathf.Min(1f, t / attack) * Mathf.Clamp01((length - t) / release);
                env *= env < 1f ? env : 1f; // a curved fade, not a straight ramp
                if (v.tremolo > 0f) env *= 1f - Mathf.Clamp01(v.tremolo) * 0.5f * (1f + Mathf.Sin(2f * Mathf.PI * 7f * t));
                float s = voice[i] * env * Mathf.Clamp01(v.volume);
                if (bits > 0f)
                {
                    float steps = Mathf.Pow(2f, bits);
                    s = Mathf.Round(s * steps) / steps;
                }
                outBuf[i] = s;
            }
            if (v.echo > 0f)
            {
                int gap = Mathf.Max(1, (int)(Mathf.Clamp(v.echoTime, 0.03f, 1f) * Rate));
                float fb = Mathf.Clamp(v.echo, 0f, 0.85f);
                for (int i = gap; i < outBuf.Length; i++) outBuf[i] += outBuf[i - gap] * fb;
            }
            for (int i = 0; i < outBuf.Length; i++) data[start + i] += outBuf[i];
        }

        static float Osc(Wave w, float p, System.Random rng, ref float hold, float f)
        {
            switch (w)
            {
                case Wave.Square: return p < 0.5f ? 0.6f : -0.6f;
                case Wave.Pulse: return p < 0.2f ? 0.6f : -0.6f;
                case Wave.Saw: return (2f * p - 1f) * 0.7f;
                case Wave.Triangle: return 1f - 4f * Mathf.Abs(p - 0.5f);
                case Wave.Noise:
                    // Pitched noise: a new random value each cycle-fraction, so "pitch" colours it (rumble .. hiss).
                    if (rng.NextDouble() < Mathf.Clamp01(f / 4000f)) hold = (float)(rng.NextDouble() * 2 - 1);
                    return hold;
                default: return Mathf.Sin(2f * Mathf.PI * p);
            }
        }

        static void Normalize(float[] data)
        {
            float peak = 0f;
            foreach (var s in data) peak = Mathf.Max(peak, Mathf.Abs(s));
            float gain = peak > 0.9f ? 0.9f / peak : 1f;
            int fade = Mathf.Min(data.Length, Rate / 100);
            for (int i = 0; i < data.Length; i++)
            {
                float edge = Mathf.Min(1f, (data.Length - i) / (float)fade);
                data[i] = Mathf.Clamp(data[i] * gain * edge, -1f, 1f);
            }
        }

        AudioClip Store(string key, float[] data)
        {
            if (cache.Count >= MaxCached)
            {
                foreach (var c in cache.Values) if (c != null) Destroy(c);
                cache.Clear();
            }
            var clip = AudioClip.Create("Hatsu " + cache.Count, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            cache[key] = clip;
            return clip;
        }

        // ------------------------------------------------------------------ Notes and melodies

        static readonly Dictionary<char, int> NoteIndex = new Dictionary<char, int>
        {
            ['c'] = 0, ['d'] = 2, ['e'] = 4, ['f'] = 5, ['g'] = 7, ['a'] = 9, ['b'] = 11,
        };

        /// <summary>A pitch from Hz ("440"), or a note name with octave ("C4", "F#5", "Bb3"). Returns false if neither.</summary>
        public static bool TryPitch(string text, out float hz)
        {
            hz = 0f;
            if (string.IsNullOrWhiteSpace(text)) return false;
            text = text.Trim();
            if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out hz)) return hz > 0f;
            char c = char.ToLowerInvariant(text[0]);
            if (!NoteIndex.TryGetValue(c, out int semis)) return false;
            int i = 1;
            if (i < text.Length && (text[i] == '#' || text[i] == 's')) { semis++; i++; }
            else if (i < text.Length && text[i] == 'b') { semis--; i++; }
            int octave = 4;
            if (i < text.Length && !int.TryParse(text.Substring(i), NumberStyles.Integer, CultureInfo.InvariantCulture, out octave)) return false;
            int midi = (octave + 1) * 12 + semis;
            hz = 440f * Mathf.Pow(2f, (midi - 69) / 12f);
            return true;
        }

        /// <summary>
        /// A melody: notes separated by spaces, each a pitch with an optional length in beats after ':' ("C5 E5 G5:2"),
        /// "r" or "-" for a rest, and "[C4 E4 G4]" for a chord. Played with <paramref name="voice"/>'s sound.
        /// </summary>
        public static AudioClip Melody(string notes, float bpm, Voice voice, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(notes)) { error = "the melody is empty"; return null; }
            float beat = 60f / Mathf.Clamp(bpm, 30f, 960f);
            var layers = new List<Voice>();
            float time = 0f;
            var tokens = Tokenize(notes);
            foreach (var raw in tokens)
            {
                string token = raw;
                float beats = 1f;
                int colon = token.LastIndexOf(':');
                if (colon > 0)
                {
                    float.TryParse(token.Substring(colon + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out beats);
                    beats = Mathf.Clamp(beats, 0.125f, 16f);
                    token = token.Substring(0, colon);
                }
                float length = beats * beat;
                if (token != "r" && token != "-" && token != "R")
                {
                    var chord = token.Trim('[', ']').Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
                    foreach (var name in chord)
                    {
                        if (!TryPitch(name, out float hz)) { error = $"\"{name}\" isn't a note (try C4, F#5, Bb3 or a number in Hz)"; return null; }
                        var v = voice;
                        v.pitch = hz;
                        v.to = voice.to > 0f && voice.pitch > 0f ? hz * voice.to / voice.pitch : -1f;
                        v.length = Mathf.Max(0.03f, length * 0.95f);
                        v.release = Mathf.Min(voice.release, v.length * 0.8f);
                        v.delay = time;
                        v.echo = 0f; // one echo over the whole tune, below
                        v.chord = null;
                        v.volume = voice.volume / Mathf.Sqrt(chord.Length);
                        layers.Add(v);
                    }
                }
                time += length;
                if (time > MaxSeconds) break;
                if (layers.Count > 96) { error = "the melody has too many notes (96 at most)"; return null; }
            }
            if (layers.Count == 0) { error = "the melody has no notes"; return null; }
            var clip = Synth(layers);
            if (voice.echo > 0f && clip != null)
            {
                // Echo on the mix, so the whole tune rings out together.
                var data = new float[clip.samples];
                clip.GetData(data, 0);
                int gap = Mathf.Max(1, (int)(Mathf.Clamp(voice.echoTime, 0.03f, 1f) * Rate));
                float fb = Mathf.Clamp(voice.echo, 0f, 0.85f);
                var longer = new float[Mathf.Min((int)(MaxSeconds * Rate), data.Length + gap * 4)];
                Array.Copy(data, longer, Mathf.Min(data.Length, longer.Length));
                for (int i = gap; i < longer.Length; i++) longer[i] += longer[i - gap] * fb;
                Normalize(longer);
                return Instance.Store("mel-echo#" + notes + voice.Key() + bpm, longer);
            }
            return clip;
        }

        static List<string> Tokenize(string notes)
        {
            var list = new List<string>();
            var sb = new StringBuilder();
            bool chord = false;
            foreach (char ch in notes)
            {
                if (ch == '[') chord = true;
                if (ch == ']') chord = false;
                if (!chord && (char.IsWhiteSpace(ch) || ch == ','))
                {
                    if (sb.Length > 0) list.Add(sb.ToString());
                    sb.Clear();
                }
                else sb.Append(ch);
            }
            if (sb.Length > 0) list.Add(sb.ToString());
            return list;
        }

        // ------------------------------------------------------------------ Presets

        /// <summary>Built-in sounds by name, as synth recipes (the old fixed set plays the game's own effects).</summary>
        public static bool TryPreset(string name, out Voice[] layers)
        {
            Voice V(Wave w, float pitch, float to, float length, float attack, float release, float volume = 0.8f) =>
                new Voice { wave = w, pitch = pitch, to = to, length = length, attack = attack, release = release, volume = volume, vibratoRate = 6f, echoTime = 0.18f };
            switch (name)
            {
                case "bell":
                {
                    var a = V(Wave.Sine, 880f, -1f, 2.2f, 0.002f, 2f); a.harmonics = 0.6f; a.chord = new[] { 0f, 12.1f, 19.2f };
                    layers = new[] { a }; return true;
                }
                case "gong":
                {
                    var a = V(Wave.Sine, 110f, 104f, 3.5f, 0.01f, 3.2f); a.harmonics = 0.8f; a.chord = new[] { 0f, 7.3f, 13.9f }; a.tremolo = 0.25f;
                    layers = new[] { a }; return true;
                }
                case "zap":
                {
                    var a = V(Wave.Saw, 1800f, 120f, 0.25f, 0.002f, 0.15f); a.crush = 0.5f;
                    layers = new[] { a }; return true;
                }
                case "thunder":
                {
                    var a = V(Wave.Noise, 300f, 60f, 2.5f, 0.01f, 2.2f, 1f); var b = V(Wave.Noise, 3000f, 400f, 0.3f, 0.001f, 0.25f, 0.7f);
                    layers = new[] { a, b }; return true;
                }
                case "wind":
                {
                    var a = V(Wave.Noise, 900f, 1600f, 2f, 0.6f, 0.9f, 0.6f); a.tremolo = 0.5f;
                    layers = new[] { a }; return true;
                }
                case "heartbeat":
                {
                    var a = V(Wave.Sine, 60f, 40f, 0.16f, 0.005f, 0.12f, 1f); var b = a; b.delay = 0.24f; b.volume = 0.7f;
                    layers = new[] { a, b }; return true;
                }
                case "glass":
                {
                    var a = V(Wave.Noise, 7000f, 5000f, 0.35f, 0.001f, 0.3f, 0.7f); var b = V(Wave.Sine, 2600f, 2500f, 0.9f, 0.001f, 0.85f, 0.5f); b.chord = new[] { 0f, 5.7f, 9.1f };
                    layers = new[] { a, b }; return true;
                }
                case "roar":
                {
                    var a = V(Wave.Saw, 90f, 70f, 1.4f, 0.15f, 0.6f, 1f); a.noise = 0.45f; a.vibrato = 0.6f; a.vibratoRate = 11f;
                    layers = new[] { a }; return true;
                }
                case "hum":
                {
                    var a = V(Wave.Triangle, 140f, -1f, 2f, 0.3f, 0.6f, 0.6f); a.vibrato = 0.15f; a.chord = new[] { 0f, 7f };
                    layers = new[] { a }; return true;
                }
                case "rise":
                {
                    var a = V(Wave.Saw, 120f, 900f, 1.2f, 0.3f, 0.15f, 0.6f); a.vibrato = 0.2f;
                    layers = new[] { a }; return true;
                }
                case "fall":
                {
                    var a = V(Wave.Sine, 900f, 90f, 0.9f, 0.01f, 0.4f); a.harmonics = 0.4f;
                    layers = new[] { a }; return true;
                }
                case "sparkle":
                {
                    var list = new List<Voice>();
                    float[] notes = { 1568f, 2093f, 2637f, 3136f, 2349f };
                    for (int i = 0; i < notes.Length; i++)
                    {
                        var v = V(Wave.Sine, notes[i], -1f, 0.35f, 0.002f, 0.3f, 0.5f); v.delay = i * 0.07f; list.Add(v);
                    }
                    layers = list.ToArray(); return true;
                }
                case "pop":
                {
                    var a = V(Wave.Sine, 500f, 1400f, 0.08f, 0.001f, 0.06f, 0.9f);
                    layers = new[] { a }; return true;
                }
                case "slash":
                {
                    var a = V(Wave.Noise, 5000f, 1500f, 0.22f, 0.02f, 0.15f, 0.8f);
                    layers = new[] { a }; return true;
                }
                case "charge":
                {
                    var a = V(Wave.Square, 80f, 640f, 1.5f, 0.4f, 0.1f, 0.35f); a.tremolo = 0.6f; a.crush = 0.3f;
                    layers = new[] { a }; return true;
                }
                case "click":
                {
                    var a = V(Wave.Noise, 8000f, 8000f, 0.02f, 0.0005f, 0.015f, 0.7f);
                    layers = new[] { a }; return true;
                }
            }
            layers = null;
            return false;
        }

        public static readonly string[] PresetNames =
        {
            "bell", "gong", "zap", "thunder", "wind", "heartbeat", "glass", "roar", "hum", "rise", "fall", "sparkle", "pop",
            "slash", "charge", "click",
        };

        // ------------------------------------------------------------------ The player's own files

        /// <summary>Where players drop their own sounds (wav, ogg or mp3; created on demand).</summary>
        public static string SoundsFolder
        {
            get
            {
                string folder = Path.Combine(HatsuLibrary.HatsuFolder, "Sounds");
                Directory.CreateDirectory(folder);
                return folder;
            }
        }

        /// <summary>A loaded sound file by name (without extension), or null if there is none (or it is still loading).</summary>
        public static AudioClip File(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || instance == null) return null;
            return instance.files.TryGetValue(Path.GetFileNameWithoutExtension(name.Trim()), out var clip) ? clip : null;
        }

        /// <summary>The names of the loaded sound files.</summary>
        public static IEnumerable<string> FileNames => instance != null ? instance.files.Keys : (IEnumerable<string>)Array.Empty<string>();

        public static IReadOnlyList<string> FileErrors => instance != null ? instance.fileErrors : (IReadOnlyList<string>)Array.Empty<string>();

        /// <summary>(Re)loads every sound file in the Sounds folder, in the background.</summary>
        public static void LoadFiles()
        {
            if (!Application.isPlaying) return;
            var self = Instance;
            if (self.filesLoading) return;
            self.StartCoroutine(self.LoadAll());
        }

        IEnumerator LoadAll()
        {
            filesLoading = true;
            fileErrors.Clear();
            string[] paths;
            try { paths = Directory.GetFiles(SoundsFolder); }
            catch (Exception e) { fileErrors.Add(e.Message); filesLoading = false; yield break; }
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int loaded = 0;
            foreach (var path in paths)
            {
                string ext = Path.GetExtension(path).ToLowerInvariant();
                AudioType type = ext == ".wav" ? AudioType.WAV : ext == ".ogg" ? AudioType.OGGVORBIS : ext == ".mp3" ? AudioType.MPEG : AudioType.UNKNOWN;
                if (type == AudioType.UNKNOWN) continue;
                string name = Path.GetFileNameWithoutExtension(path);
                seen.Add(name);
                if (files.ContainsKey(name)) continue;
                if (loaded >= MaxFiles) { fileErrors.Add($"{name}: only {MaxFiles} sound files are loaded"); continue; }
                if (new FileInfo(path).Length > MaxFileBytes) { fileErrors.Add($"{name}: too big (8 MB at most)"); continue; }
                using (var request = UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri, type))
                {
                    yield return request.SendWebRequest();
                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        fileErrors.Add($"{name}: {request.error}");
                        continue;
                    }
                    var clip = DownloadHandlerAudioClip.GetContent(request);
                    if (clip == null || clip.length <= 0f) { fileErrors.Add($"{name}: couldn't be read"); continue; }
                    if (clip.length > 20f) { fileErrors.Add($"{name}: too long (20 s at most)"); Destroy(clip); continue; }
                    clip.name = name;
                    files[name] = clip;
                    loaded++;
                }
            }
            // Files deleted since the last load.
            var gone = new List<string>();
            foreach (var name in files.Keys) if (!seen.Contains(name)) gone.Add(name);
            foreach (var name in gone) { Destroy(files[name]); files.Remove(name); }
            filesLoading = false;
        }
    }
}
