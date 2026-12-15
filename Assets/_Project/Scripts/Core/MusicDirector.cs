using System.Collections.Generic;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// The soundtrack follows the moment: the main theme on the title screen, calm music while exploring and training,
    /// a dread-filled palace theme inside the King's castle, fight music once anything turns on the player (arena
    /// matches included), and the King's own themes when he rises. Each mood keeps its own player, so
    /// leaving a fight crossfades back into the calm track where it left off. Tracks come from Resources/Music/&lt;Mood&gt;/
    /// (made locally by Audio/split_soundtrack.py.txt); a mood with no tracks stays silent.
    /// After dark the calm music turns to the gentler tracks (Music/Night, or the quiet ones picked out of Calm);
    /// it dips under conversations, and a short sting marks the end of a fight.
    /// </summary>
    public class MusicDirector : MonoBehaviour
    {
        public enum Mood { Title, Calm, Night, Castle, Fight, Boss }

        // The quiet calm tracks that suit the night, if there's no Music/Night folder.
        static readonly string[] NightTracks = { "Lullaby", "Concentration", "Auras", "Hiiro no Hitomi", "Koukai", "Latent Power" };

        // How close to the castle's heart its own music takes over (the walls are 17 m from the centre).
        const float CastleRadius = 26f;

        const float FadeIn = 1.2f;
        const float FadeOutOfFight = 3f;
        // Seconds without a fight before the music calms down (so a short gap between pulls doesn't flip-flop).
        const float CalmDelay = 5f;
        const float BaseVolume = 0.55f;

        class Channel
        {
            public AudioSource source;
            public List<AudioClip> playlist = new List<AudioClip>();
            public int next;
            public float level;
        }

        readonly Dictionary<Mood, Channel> channels = new Dictionary<Mood, Channel>();
        Mood current = Mood.Title;
        float lastFight = float.NegativeInfinity;

        public Mood Current => current;

        void Awake()
        {
            foreach (Mood mood in System.Enum.GetValues(typeof(Mood)))
            {
                var source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 0f;
                source.ignoreListenerPause = true;
                source.volume = 0f;
                var channel = new Channel { source = source };
                channel.playlist.AddRange(Resources.LoadAll<AudioClip>("Music/" + mood));
                channels[mood] = channel;
            }
            var night = channels[Mood.Night].playlist;
            if (night.Count == 0)
            {
                var calm = channels[Mood.Calm].playlist;
                foreach (var clip in calm.ToArray())
                    foreach (var name in NightTracks)
                        if (clip.name.Contains(name)) { night.Add(clip); calm.Remove(clip); break; }
                if (calm.Count == 0) calm.AddRange(night); // never leave the day silent
            }
            foreach (var ch in channels.Values) Shuffle(ch.playlist);
            EnemyController.AnyDefeated += OnAnyDefeated;
        }

        void OnDestroy() => EnemyController.AnyDefeated -= OnAnyDefeated;

        /// <summary>The last opponent down: a short sting, and the fight music lets go sooner.</summary>
        void OnAnyDefeated(EnemyController fallen)
        {
            if (fallen == null || fallen.IsDummy) return;
            foreach (var e in EnemyController.All)
                if (e != fallen && e.IsActive) return;
            ImpactEffects.Victory(fallen.transform.position + Vector3.up * 1.2f);
            lastFight = Time.unscaledTime - CalmDelay + 1.5f;
        }

        static void Shuffle(List<AudioClip> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        void Update()
        {
            var target = Wanted();
            if (channels[target].playlist.Count == 0) target = target == Mood.Boss ? Mood.Fight : Mood.Calm;
            bool fighting = target == Mood.Fight || target == Mood.Boss;
            if (fighting) lastFight = Time.unscaledTime;
            // Fights take over at once; the quieter moods return only after a breather.
            if (target != current && (fighting || Time.unscaledTime - lastFight >= CalmDelay))
                current = target;

            var session = GameSession.Instance;
            // Quieter under menus, so the music doesn't fight with reading.
            float duck = session != null && (session.Paused || session.DashboardOpen) ? 0.45f
                       : DialogueBox.IsOpen || Shop.Current != null ? 0.6f : 1f; // and under conversations
            float dt = Time.unscaledDeltaTime;
            foreach (var pair in channels)
            {
                var ch = pair.Value;
                if (ch.playlist.Count == 0) continue;
                bool active = pair.Key == current;
                float rate = active ? 1f / FadeIn : 1f / FadeOutOfFight;
                ch.level = Mathf.MoveTowards(ch.level, active ? 1f : 0f, rate * dt);
                ch.source.volume = ch.level * BaseVolume * GameSettings.MusicVolume * duck;

                if (active && !ch.source.isPlaying && (ch.source.clip == null || ch.source.time <= 0f || ch.source.time >= ch.source.clip.length - 0.05f))
                    PlayNext(ch);
                else if (active && !ch.source.isPlaying) ch.source.UnPause();
                else if (!active && ch.level <= 0f && ch.source.isPlaying) ch.source.Pause(); // resumes where it left off
            }
        }

        void PlayNext(Channel ch)
        {
            ch.source.clip = ch.playlist[ch.next];
            ch.next = (ch.next + 1) % ch.playlist.Count;
            ch.source.time = 0f;
            ch.source.Play();
        }

        static Mood Wanted()
        {
            var session = GameSession.Instance;
            if (session == null || session.TitleOpen) return Mood.Title;
            Encounter castle = null;
            foreach (var e in Encounter.All)
            {
                if (!e.IsBoss) continue;
                if (e.Engaged) return Mood.Boss;
                castle = e;
            }
            foreach (var e in EnemyController.All)
                if (e.IsActive) return Mood.Fight;
            if (castle != null && !castle.Cleared && session.Player != null)
            {
                Vector3 d = session.Player.transform.position - castle.transform.position;
                d.y = 0f;
                if (d.magnitude < CastleRadius) return Mood.Castle;
            }
            return DayNight.Active && DayNight.Daylight < 0.2f ? Mood.Night : Mood.Calm;
        }
    }
}
