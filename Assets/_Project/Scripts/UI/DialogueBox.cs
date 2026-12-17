using System;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// A conversation at the bottom of the screen: the speaker's name, their line typing out, and a prompt to go on.
    /// E, Space, Enter or a click finishes the line, then moves to the next; gameplay input is blocked meanwhile.
    /// </summary>
    public class DialogueBox : MonoBehaviour
    {
        const float CharactersPerSecond = 55f;

        static DialogueBox instance;

        string speaker;
        string[] lines;
        int index;
        float shown;
        Action onDone;
        float voice;
        int voiced;

        public static bool IsOpen => instance != null && instance.lines != null;
        /// <summary>When the last conversation closed (so the key that closed it doesn't open the next one).</summary>
        public static float ClosedAt { get; private set; } = float.NegativeInfinity;

        void Awake() => instance = this;

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        /// <param name="voice">Pitch of the speaker's talking blips (0: picked from the name).</param>
        public static void Play(string speaker, string[] lines, Action onDone = null, float voice = 0f)
        {
            if (instance == null || lines == null || lines.Length == 0) return;
            instance.speaker = speaker;
            instance.lines = lines;
            instance.index = 0;
            instance.shown = 0f;
            instance.onDone = onDone;
            instance.voice = voice > 0f ? voice : 0.8f + (Mathf.Abs((speaker ?? "").GetHashCode()) % 50) / 100f;
            instance.voiced = 0;
        }

        /// <summary>Ends the conversation at once (its callback still runs), e.g. when leaving the area.</summary>
        public static void Close()
        {
            if (instance == null || instance.lines == null) return;
            instance.lines = null;
            ClosedAt = Time.unscaledTime;
            var done = instance.onDone;
            instance.onDone = null;
            done?.Invoke();
        }

        /// <summary>
        /// False (and the box closed) when the line to show doesn't exist: a conversation swapped under the box
        /// threw IndexOutOfRange every frame instead of just ending.
        /// </summary>
        bool HasLine()
        {
            if (lines == null) return false;
            if (index >= 0 && index < lines.Length && lines[index] != null) return true;
            lines = null;
            ClosedAt = Time.unscaledTime;
            var done = onDone;
            onDone = null;
            done?.Invoke();
            return false;
        }

        void Update()
        {
            if (!HasLine()) return;
            shown += Time.unscaledDeltaTime * CharactersPerSecond;
            // A blip every few letters while the line types out: the speaker "talks".
            int count = Mathf.Min(lines[index].Length, Mathf.FloorToInt(shown));
            if (count >= voiced + 3)
            {
                char c = lines[index][count - 1];
                voiced = count;
                if (char.IsLetter(c)) ImpactEffects.Voice(voice * (0.92f + 0.16f * Mathf.PerlinNoise(count * 0.37f, voice)));
            }
        }

        void Advance()
        {
            if (!HasLine()) return;
            if (shown < lines[index].Length)
            {
                shown = lines[index].Length; // first press finishes the line
                return;
            }
            index++;
            shown = 0f;
            voiced = 0;
            if (index < lines.Length) return;
            lines = null;
            ClosedAt = Time.unscaledTime;
            var done = onDone;
            onDone = null;
            done?.Invoke();
        }

        void OnGUI()
        {
            if (!HasLine()) return;
            var session = GameSession.Instance;
            if (session != null && (session.Paused || session.TitleOpen)) return;
            HudGui.Use();
            GUI.depth = -10;

            var e = Event.current;
            if ((e.type == EventType.KeyDown && (e.keyCode == KeyCode.E || e.keyCode == KeyCode.Space || e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter))
                || (e.type == EventType.MouseDown && e.button == 0))
            {
                Advance();
                e.Use();
                if (!HasLine()) return;
            }

            // A night stone under a bronze lintel, with the speaker on a crimson banner plate breaking the top edge.
            float w = Mathf.Min(860f, Screen.width - 40f), h = 170f;
            var box = new Rect((Screen.width - w) / 2f, Screen.height - h - 28f, w, h);
            if (Event.current.type == EventType.Repaint)
            {
                HudGui.Fill(box, new Color(HudGui.Night.r, HudGui.Night.g, HudGui.Night.b, 0.95f));
                HudGui.Outline(box, HudGui.Edge);
                HudGui.Fill(new Rect(box.x, box.y, box.width, 3f), HudGui.Bronze);
            }

            var nameStyle = new GUIStyle(HudGui.Header) { fontSize = 19, alignment = TextAnchor.MiddleLeft };
            string name = HudGui.Track(speaker);
            var nameSize = nameStyle.CalcSize(new GUIContent(name));
            var plate = new Rect(box.x + 26f, box.y - 18f, nameSize.x + 32f, 38f);
            HudGui.Fill(plate, HudGui.Banner);
            GUI.Label(new Rect(plate.x + 16f, plate.y, nameSize.x + 4f, plate.height), name, nameStyle);

            string line = lines[index];
            int count = Mathf.Min(line.Length, Mathf.FloorToInt(shown));
            // Don't cut a rich-text tag in half while typing.
            string visible = line.Substring(0, count);
            int open = visible.LastIndexOf('<');
            if (open >= 0 && visible.IndexOf('>', open) < 0) visible = visible.Substring(0, open);
            var text = new GUIStyle(HudGui.Wrap) { fontSize = 19 };
            GUI.Label(new Rect(box.x + 28f, box.y + 34f, box.width - 56f, box.height - 66f), visible, text);

            string more = index < lines.Length - 1 ? "Next" : "Close";
            var mono = new GUIStyle(HudGui.MonoRight) { alignment = TextAnchor.MiddleRight, normal = { textColor = HudGui.Ash } };
            float hintW = HudGui.KeyHintWidth("E", more, 22f);
            HudGui.KeyHint(new Vector2(box.xMax - 24f - hintW, box.yMax - 36f), "E", more, height: 22f);
            GUI.Label(new Rect(box.x + 28f, box.yMax - 36f, 120f, 22f), $"{index + 1} / {lines.Length}", new GUIStyle(mono) { alignment = TextAnchor.MiddleLeft });
        }
    }
}
