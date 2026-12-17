using System.Collections.Generic;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// A new game's first choice: play as Gon, or create a Hunter — name, body, height and aura colour, previewed live
    /// on the title screen's orbiting camera. A created Hunter starts with no Nen at all: their Nen type and Hatsu are
    /// defined later, at their first Water Divination, where Kite interviews them (OpenNenInterview) — his eight
    /// questions, or an open interview with the player's own AI — and writes the Hatsu as a Lua script.
    /// </summary>
    public class CharacterCreator : MonoBehaviour
    {
        enum Page { Closed, Choice, Customize, NenIntro, Interview, Result, AiPrompt, AiImport }

        static readonly Color[] Swatches =
        {
            new Color(1f, 0.55f, 0.15f), new Color(1f, 0.3f, 0.3f), new Color(1f, 0.85f, 0.35f), new Color(0.35f, 0.95f, 0.55f),
            new Color(0.35f, 0.6f, 1f), new Color(0.75f, 0.35f, 1f), new Color(0.95f, 0.95f, 1f), new Color(0.2f, 0.2f, 0.25f),
        };

        GameSession session;
        Page page;
        HunterProfile profile;
        readonly List<int> picks = new List<int>();
        int bodyIndex;
        bool autoColor = true;
        Vector2 codeScroll, promptScroll, importScroll;
        string aiPrompt, imported = "", importStatus, lastError;
        bool importOk;
        HatsuRuntime.Meta importMeta;
        System.Action onDone;
        /// <summary>Opened at the divination glass (in play), not on the title screen.</summary>
        bool nenMode;

        public bool IsOpen => page != Page.Closed;

        void Awake() => session ??= GetComponent<GameSession>();

        /// <summary>Starts the new-game choice; <paramref name="done"/> runs when the player starts playing.</summary>
        public void Open(System.Action done)
        {
            session ??= GetComponent<GameSession>(); // may be opened before its own Awake ran
            onDone = done;
            nenMode = false;
            profile = new HunterProfile { custom = true, name = "", body = DefaultBody, hatsuName = "", hatsuSource = "", generatedSource = "" };
            picks.Clear();
            var names = Bodies != null ? Bodies.Names : null;
            bodyIndex = names != null ? Mathf.Max(0, System.Array.IndexOf(names, DefaultBody)) : 0;
            if (names != null && names.Length > 0) profile.body = names[bodyIndex];
            autoColor = true;
            page = Page.Choice;
        }

        /// <summary>
        /// A created Hunter's first Water Divination: before the water answers, Kite interviews them and their Nen type
        /// and Hatsu are written. <paramref name="done"/> runs once they're defined (the pour then continues).
        /// </summary>
        public void OpenNenInterview(System.Action done)
        {
            session ??= GetComponent<GameSession>();
            onDone = done;
            nenMode = true;
            var current = session.Progression.Hunter;
            profile = JsonUtility.FromJson<HunterProfile>(JsonUtility.ToJson(current)); // edit a copy until it's settled
            autoColor = profile.auraFromType;
            picks.Clear();
            session.NenInterviewOpen = true;
            page = Page.NenIntro;
        }

        /// <summary>Where "Back" leads from the interview pages.</summary>
        Page Start => nenMode ? Page.NenIntro : Page.Customize;

        /// <summary>A created Hunter starts on the game's own original body (Art/Characters/Rivals/Hunter).</summary>
        const string DefaultBody = "Hunter";

        /// <summary>Choices per colour slot; the first is the model's own colour (stored as clear).</summary>
        static readonly (string slot, string label, string[] hex)[] Palettes =
        {
            ("Skin", "SKIN", new[] { "", "#fde3cf", "#e8b994", "#c98e64", "#a26a45", "#7a4b2f", "#553222" }),
            ("Hair", "HAIR", new[] { "", "#111014", "#5a3a24", "#8a5a2b", "#d9b26a", "#e8e4dc", "#b8322f", "#2f4f8f" }),
            ("Top", "TOP", new[] { "", "#2c3e66", "#8f2d2d", "#d8d4c8", "#e2a63b", "#4b3b6b", "#222326", "#c9662d" }),
            ("Bottom", "BOTTOM", new[] { "", "#1f1f24", "#5b4632", "#6b7d8f", "#d8d4c8", "#2c4a35", "#7a2b2b" }),
            ("Shoes", "SHOES", new[] { "", "#222326", "#d8d4c8", "#8f2d2d", "#3a4a6b", "#5b4632" }),
        };

        /// <summary>Colour swatches for each customization slot of the body on show.</summary>
        float DrawColors(float x, float y, float fw)
        {
            var bodies = Bodies;
            GUI.Label(new Rect(x, y, fw, 18), HudGui.Track("COLOURS"), HudGui.Section);
            y += 28f;
            const float size = 28f, gap = 8f, labelW = 98f;
            foreach (var (slot, label, hex) in Palettes)
            {
                GUI.Label(new Rect(x, y + 3, labelW, 24), label.Substring(0, 1) + label.Substring(1).ToLowerInvariant(), HudGui.Label);
                var current = profile.GetSlotColor(slot);
                for (int i = 0; i < hex.Length; i++)
                {
                    Color c = Color.clear;
                    if (i > 0) ColorUtility.TryParseHtmlString(hex[i], out c);
                    Color shown = i == 0 ? bodies.DefaultColor(slot) : c;
                    bool selected = i == 0 ? current.a <= 0f : current.a > 0f && Close(current, c);
                    var cell = new Rect(x + labelW + i * (size + gap), y, size, size);
                    if (selected) HudGui.Outline(new Rect(cell.x - 4, cell.y - 4, size + 8, size + 8), HudGui.Bronze);
                    HudGui.Fill(cell, new Color(shown.r, shown.g, shown.b, 1f));
                    HudGui.Outline(cell, selected ? HudGui.BronzeLight : HudGui.Granite);
                    if (HudGui.Button(cell, GUIContent.none, GUIStyle.none))
                    {
                        profile.SetSlotColor(slot, i == 0 ? Color.clear : c);
                        Preview();
                    }
                }
                y += size + 8f;
            }
            return y;
        }

        static bool Close(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.02f;

        PlayerBodies Bodies => session.Player != null ? session.Player.GetComponent<PlayerBodies>() : null;

        void Preview()
        {
            var bodies = Bodies;
            if (bodies != null) bodies.Show(profile.body, profile.height, profile);
        }

        void Finish(HunterProfile chosen)
        {
            chosen.auraFromType = autoColor;
            session.Progression.SetHunter(chosen);
            session.Progression.MarkStory("chosen");
            if (session.Player.TryGetComponent(out HatsuRuntime runtime)) runtime.Reload();
            var bodies = Bodies;
            if (bodies != null) bodies.Show(chosen.body, chosen.height, chosen);
            session.Save();
            page = Page.Closed;
            session.NenInterviewOpen = false;
            onDone?.Invoke();
        }

        void OnDisable() => ThirdPersonCamera.FrameShift = 0f;

        void OnGUI()
        {
            ThirdPersonCamera.FrameShift = page == Page.Customize ? 0.42f : 0f;
            if (page == Page.Closed) return;
            HudGui.Use();
            GUI.depth = -5;
            // In play there's no title screen behind: dim the world ourselves.
            if (nenMode) HudGui.Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0.01f, 0.02f, 0.04f, 0.6f));
            switch (page)
            {
                case Page.Choice: DrawChoice(); break;
                case Page.NenIntro: DrawNenIntro(); break;
                case Page.Customize: DrawCustomize(); break;
                case Page.Interview: DrawInterview(); break;
                case Page.Result: DrawResult(); break;
                case Page.AiPrompt: DrawAiPrompt(); break;
                case Page.AiImport: DrawAiImport(); break;
            }
        }

        static Rect Card(float w, float h, float yFrac = 0.5f)
        {
            var r = new Rect((Screen.width - w) / 2f, Mathf.Max(20f, Screen.height * yFrac - h / 2f), w, h);
            HudGui.LintelCard(r); // solid: a see-through modal let the screen behind read through the text
            return r;
        }

        void Header(Rect r, string eyebrow, string title)
        {
            GUI.Label(new Rect(r.x, r.y + 18, r.width, 18), HudGui.Track(eyebrow), HudGui.Eyebrow);
            GUI.Label(new Rect(r.x, r.y + 36, r.width, 36), HudGui.Track(title), new GUIStyle(HudGui.Title) { fontSize = 30 });
        }

        // ------------------------------------------------------------------ Choice

        void DrawChoice()
        {
            var r = Card(620f, 300f, 0.62f);
            Header(r, "A NEW HUNTER", "Who are you?");
            float w = (r.width - 60f) / 2f, y = r.y + 92f;
            var gon = new Rect(r.x + 20f, y, w, 150f);
            var mine = new Rect(gon.xMax + 20f, y, w, 150f);
            HudGui.Panel(gon);
            HudGui.Panel(mine);
            GUI.Label(new Rect(gon.x + 14, gon.y + 10, gon.width - 28, 24), "<b>Play as Gon</b>", HudGui.Header);
            GUI.Label(new Rect(gon.x + 14, gon.y + 36, gon.width - 28, 70), "Ging's son, from Whale Island. He wants to become a Hunter like his father.", HudGui.Wrap);
            GUI.Label(new Rect(mine.x + 14, mine.y + 10, mine.width - 28, 24), "<b>Create your Hunter</b>", HudGui.Header);
            GUI.Label(new Rect(mine.x + 14, mine.y + 36, mine.width - 28, 70),
                "Your name and your look. Everything else, you earn.", HudGui.Wrap);
            if (HudGui.Button(new Rect(gon.x + 14, gon.yMax - 44, gon.width - 28, 32), "Play as Gon", HudGui.PrimaryButton))
            {
                var bodies = Bodies;
                if (bodies != null) bodies.Show("Gon", 1f);
                Finish(new HunterProfile());
            }
            if (HudGui.Button(new Rect(mine.x + 14, mine.yMax - 44, mine.width - 28, 32), "Create a Hunter", HudGui.PrimaryButton))
            {
                page = Page.Customize;
                Preview();
            }
        }

        // ------------------------------------------------------------------ Customize

        void DrawCustomize()
        {
            // The form fills the right half on night stone under a crimson line; the Hunter turns in the open left half,
            // under the crest.
            bool tintable = Bodies != null && Bodies.Tintable;
            float w = Mathf.Clamp(Screen.width * 0.5f, 420f, 720f);
            var r = new Rect(Screen.width - w, 0f, w, Screen.height);
            HudGui.Fill(r, new Color(HudGui.Night.r, HudGui.Night.g, HudGui.Night.b, 0.96f));
            HudGui.Fill(new Rect(r.x, 0f, 1f, r.height), HudGui.Granite);
            HudGui.Fill(new Rect(r.x, 0f, r.width, 5f), HudGui.Banner);
            HudGui.Crest(new Rect(40f, 0f, 64f, 150f));
            GUI.Label(new Rect(0f, Screen.height - 60f, Screen.width - w, 24f), "Your Hunter · drag to turn", new GUIStyle(HudGui.Small) { alignment = TextAnchor.MiddleCenter, wordWrap = false });

            float x = r.x + 44f, fw = r.width - 88f;
            float y = Mathf.Max(36f, (Screen.height - (tintable ? 700f : 520f)) * 0.5f);
            GUI.Label(new Rect(x, y, fw, 18), HudGui.Track("A NEW OATH"), new GUIStyle(HudGui.Section) { fontSize = 12 });
            y += 18f;
            GUI.Label(new Rect(x, y, fw, 52), HudGui.Track("Create your Hunter"), new GUIStyle(HudGui.Title) { fontSize = 40, alignment = TextAnchor.MiddleLeft });
            y += 66f;

            GUI.Label(new Rect(x, y, fw, 18), HudGui.Track("NAME"), HudGui.Section);
            y += 24f;
            profile.name = GUI.TextField(new Rect(x, y, fw, 44), profile.name ?? "", 18);
            y += 60f;

            var names = Bodies != null ? Bodies.Names : new[] { "Gon" };
            GUI.Label(new Rect(x, y, fw, 18), HudGui.Track("BODY"), HudGui.Section);
            y += 24f;
            if (names.Length <= 4)
            {
                // One toggle per body, side by side; the chosen one gets the bronze edge.
                float bw = (fw - 10f * (names.Length - 1)) / names.Length;
                for (int i = 0; i < names.Length; i++)
                {
                    bool on = names[i] == profile.body;
                    if (GUI.Toggle(new Rect(x + i * (bw + 10f), y, bw, 44), on, HudGui.Track(names[i]), GUI.skin.button) && !on)
                    {
                        bodyIndex = i;
                        profile.body = names[i];
                        Preview();
                    }
                }
            }
            else
            {
                if (HudGui.Button(new Rect(x, y, 44, 44), "◂"))
                {
                    bodyIndex = (bodyIndex + names.Length - 1) % names.Length;
                    profile.body = names[bodyIndex];
                    Preview();
                }
                GUI.Label(new Rect(x + 50, y, fw - 100, 44), HudGui.Track(profile.body), new GUIStyle(HudGui.Header) { alignment = TextAnchor.MiddleCenter });
                if (HudGui.Button(new Rect(x + fw - 44, y, 44, 44), "▸"))
                {
                    bodyIndex = (bodyIndex + 1) % names.Length;
                    profile.body = names[bodyIndex];
                    Preview();
                }
            }
            y += 62f;

            GUI.Label(new Rect(x, y, fw, 18), HudGui.Track("HEIGHT"), HudGui.Section);
            GUI.Label(new Rect(x, y, fw, 18), $"×{profile.height:0.00}", new GUIStyle(HudGui.MonoRight) { fontSize = 13, normal = { textColor = HudGui.Aura } });
            y += 30f;
            float height = HudGui.Slider(new Rect(x, y, fw, 3), profile.height, 0.85f, 1.2f);
            if (!Mathf.Approximately(height, profile.height))
            {
                profile.height = height;
                Preview();
            }
            y += 30f;

            if (tintable) y = DrawColors(x, y, fw) + 6f;

            // No aura colour here: a new Hunter knows nothing of Nen. The colour follows the Nen type, found much later.
            autoColor = true;
            float bottom = Mathf.Min(Screen.height - 36f, y + 150f);
            GUI.Label(new Rect(x, bottom - 100f, fw, 44), "Your Nen type and Hatsu aren't chosen here. They're revealed later, at your first Water Divination.", HudGui.Small);

            bool named = !string.IsNullOrWhiteSpace(profile.name);
            if (HudGui.Button(new Rect(x, bottom - 50, 110, 50), HudGui.Track("Back"))) page = Page.Choice;
            GUI.enabled = named;
            if (HudGui.Button(new Rect(x + 122, bottom - 50, fw - 122, 50), HudGui.Track(named ? $"Begin as {profile.name.Trim()}" : "Choose a name"), new GUIStyle(HudGui.PrimaryButton) { fontSize = 18 }))
            {
                profile.name = profile.name.Trim();
                Finish(profile);
            }
            GUI.enabled = true;
        }

        // ------------------------------------------------------------------ Nen intro (at the divination glass)

        void DrawNenIntro()
        {
            var r = Card(640f, 330f, 0.55f);
            Header(r, "WATER DIVINATION", "Before the water answers");
            float x = r.x + 26f, w = r.width - 52f;
            GUI.Label(new Rect(x, r.y + 86f, w, 110f),
                "<b>Kite:</b> \"The water shows what kind of Nen user you are — but your aura only answers truthfully if you know " +
                "who you are. So first, a few questions. Answer honestly. What comes out of this is yours alone: your type, and " +
                "the ability you'll build from it.\"", HudGui.Wrap);
            if (HudGui.Button(new Rect(x, r.yMax - 96f, w, 36), $"Kite's interview ({HatsuLibrary.Interview.Length} questions about you)", HudGui.PrimaryButton))
            {
                picks.Clear();
                page = Page.Interview;
            }
            if (HudGui.Button(new Rect(x, r.yMax - 52f, w * 0.62f, 34), "Interview with my own AI (open questions)"))
            {
                aiPrompt = HatsuLibrary.AiPrompt(profile);
                promptScroll = Vector2.zero;
                page = Page.AiPrompt;
            }
            if (HudGui.Button(new Rect(x + w * 0.62f + 10f, r.yMax - 52f, w * 0.38f - 10f, 34), "Not now"))
            {
                page = Page.Closed;
                session.NenInterviewOpen = false;
            }
        }

        // ------------------------------------------------------------------ Interview

        void DrawInterview()
        {
            int q = picks.Count;
            var question = HatsuLibrary.Interview[q];
            var r = Card(700f, Mathf.Max(420f, 220f + question.answers.Length * 52f), 0.6f);
            GUI.Label(new Rect(r.x, r.y + 14, r.width, 18),
                $"KITE'S INTERVIEW  ·  {question.topic.ToUpperInvariant()}  ·  {q + 1} / {HatsuLibrary.Interview.Length}", HudGui.Eyebrow);
            var nameStyle = new GUIStyle(HudGui.Header);
            GUI.Label(new Rect(r.x + 28, r.y + 44, 200, 24), "Kite", nameStyle);
            var text = new GUIStyle(HudGui.Wrap) { fontSize = 17 };
            GUI.Label(new Rect(r.x + 28, r.y + 72, r.width - 56, 60), question.text, text);
            float y = r.y + 140f;
            // Answers are sentences: plain body text, left-aligned, not spaced capitals.
            var answer = new GUIStyle(GUI.skin.button) { font = HudGui.Serif, fontSize = 16, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(20, 16, 6, 7) };
            for (int i = 0; i < question.answers.Length; i++)
            {
                if (HudGui.Button(new Rect(r.x + 28, y, r.width - 56, 44), question.answers[i].text, answer))
                {
                    picks.Add(i);
                    if (picks.Count >= HatsuLibrary.Interview.Length) Conclude();
                }
                y += 52f;
            }
            if (HudGui.Button(new Rect(r.x + 28, r.yMax - 46, 110, 30), "Back"))
            {
                if (picks.Count > 0) picks.RemoveAt(picks.Count - 1);
                else page = Start;
            }
        }

        void Conclude()
        {
            var chosenColor = profile.auraColor;
            HatsuLibrary.Author(profile, picks); // reads their aura too: its colour, temper and size
            profile.interviewAnswers.Clear();
            for (int i = 0; i < picks.Count; i++) profile.interviewAnswers.Add(HatsuLibrary.Interview[i].answers[picks[i]].text);
            if (!autoColor)
            {
                // They picked the colour themselves: it wins, in the script too.
                string read = "'#" + ColorUtility.ToHtmlStringRGB(profile.auraColor) + "'", mine = "'#" + ColorUtility.ToHtmlStringRGB(chosenColor) + "'";
                profile.hatsuSource = profile.hatsuSource.Replace("color = " + read, "color = " + mine);
                profile.generatedSource = profile.hatsuSource;
                profile.auraColor = chosenColor;
            }
            codeScroll = Vector2.zero;
            page = Page.Result;
        }

        // ------------------------------------------------------------------ Your own AI

        readonly System.Collections.Generic.List<string> promptChunks = new System.Collections.Generic.List<string>();
        readonly System.Collections.Generic.List<float> promptChunkHeights = new System.Collections.Generic.List<float>();
        string promptChunksFor;
        float promptChunksWidth;

        void DrawAiPrompt()
        {
            var r = Card(Mathf.Min(980f, Screen.width - 40f), Mathf.Min(660f, Screen.height - 40f));
            Header(r, "INTERVIEW WITH YOUR OWN AI", "Let Kite meet you");
            float x = r.x + 26f, y = r.y + 84f, w = r.width - 52f;
            GUI.Label(new Rect(x, y, w, 64),
                "1. <b>Copy the prompt</b> below and paste it into your AI assistant (Claude, ChatGPT, …).\n" +
                "2. It becomes Kite and <b>interviews you with open questions</b> — answer as yourself.\n" +
                "3. At the end it decides your Nen type and writes your <b>Hatsu as a Lua script</b>. Copy it, or save it as a .lua file in the Hatsu folder, and continue.",
                HudGui.Wrap);
            y += 72f;
            var area = new Rect(x, y, w, r.yMax - 60f - y);
            HudGui.Fill(area, new Color(0f, 0f, 0f, 0.35f));
            // The prompt is tens of thousands of characters: one IMGUI label that long draws nothing at all, so it goes
            // in chunks of whole lines, and only the chunks in view are drawn.
            var mono = HatsuPage.Mono;
            if (promptChunksFor != aiPrompt || !Mathf.Approximately(promptChunksWidth, w))
            {
                promptChunksFor = aiPrompt;
                promptChunksWidth = w;
                promptChunks.Clear();
                var sb = new System.Text.StringBuilder();
                foreach (var line in (aiPrompt ?? "").Split('\n'))
                {
                    if (sb.Length > 0 && sb.Length + line.Length > 1500)
                    {
                        promptChunks.Add(sb.ToString());
                        sb.Clear();
                    }
                    if (sb.Length > 0) sb.Append('\n');
                    sb.Append(line);
                }
                if (sb.Length > 0) promptChunks.Add(sb.ToString());
                promptChunkHeights.Clear();
                foreach (var c in promptChunks) promptChunkHeights.Add(mono.CalcHeight(new GUIContent(c), w - 30f));
            }
            float textH = 0f;
            foreach (var h in promptChunkHeights) textH += h;
            promptScroll = GUI.BeginScrollView(area, promptScroll, new Rect(0, 0, w - 20f, textH + 10f));
            float cy = 4f;
            for (int i = 0; i < promptChunks.Count; i++)
            {
                float h = promptChunkHeights[i];
                if (cy + h >= promptScroll.y && cy <= promptScroll.y + area.height)
                    GUI.Label(new Rect(6, cy, w - 30f, h), promptChunks[i], mono);
                cy += h;
            }
            GUI.EndScrollView();

            if (HudGui.Button(new Rect(x, r.yMax - 50, 110, 34), "Back")) page = Start;
            if (HudGui.Button(new Rect(x + 120, r.yMax - 50, 170, 34), "Copy the prompt", HudGui.PrimaryButton))
            {
                GUIUtility.systemCopyBuffer = aiPrompt;
                session.PushNotice("Prompt copied — paste it into your AI.", 3f);
            }
            if (HudGui.Button(new Rect(x + 300, r.yMax - 50, 190, 34), "Open the Hatsu folder"))
                Application.OpenURL("file:///" + HatsuLibrary.HatsuFolder.Replace('\\', '/'));
            if (HudGui.Button(new Rect(r.xMax - 26 - 250, r.yMax - 50, 250, 34), "I have my Hatsu script →", HudGui.PrimaryButton))
            {
                importStatus = null;
                importOk = false;
                page = Page.AiImport;
            }
        }

        void CheckImport()
        {
            imported = HatsuLibrary.CleanPasted(imported);
            importOk = HatsuRuntime.Validate(imported, out importMeta, out var error);
            importStatus = importOk
                ? $"<color=#9fd49f><b>It works.</b></color> {importMeta.name}" +
                  (importMeta.type.HasValue ? $" · {importMeta.type}" : " · <color=#d9a45b>no type given (hatsu.type)</color>") +
                  $" — {importMeta.Summary()}"
                : $"<color=#ff8a80><b>Problem:</b></color> {HatsuPage.WithLine(error, imported)}";
            lastError = importOk ? null : error;
        }

        void DrawAiImport()
        {
            var r = Card(Mathf.Min(980f, Screen.width - 40f), Mathf.Min(660f, Screen.height - 40f));
            Header(r, "IMPORT YOUR HATSU", "Bring it back");
            float x = r.x + 26f, y = r.y + 84f, w = r.width - 52f;
            GUI.Label(new Rect(x, y, w, 40),
                "Paste the script (or the AI's whole reply — the Lua block is picked out), or load a .lua file from the Hatsu folder. Then check it.",
                HudGui.Wrap);
            y += 44f;

            // Files waiting in the Hatsu folder, newest first.
            var files = HatsuLibrary.HatsuFiles();
            float fx = x;
            for (int i = 0; i < files.Length && i < 4; i++)
            {
                string file = System.IO.Path.GetFileName(files[i]);
                float bw = Mathf.Min(220f, HudGui.Label.CalcSize(new GUIContent(file)).x + 40f);
                if (HudGui.Button(new Rect(fx, y, bw, 28), file))
                {
                    imported = System.IO.File.ReadAllText(files[i]);
                    CheckImport();
                }
                fx += bw + 8f;
            }
            if (files.Length == 0)
                GUI.Label(new Rect(x, y + 4, w, 22), "<size=12><color=#b9b3a6>No .lua files in the Hatsu folder yet.</color></size>", HudGui.Wrap);
            y += 36f;

            var area = new Rect(x, y, w, r.yMax - 110f - y);
            float textH = Mathf.Max(area.height - 4f, HatsuPage.MonoArea.CalcHeight(new GUIContent(imported ?? ""), w - 24f) + 20f);
            importScroll = GUI.BeginScrollView(area, importScroll, new Rect(0, 0, w - 20f, textH));
            string edited = GUI.TextArea(new Rect(0, 0, w - 20f, textH), imported ?? "", HatsuPage.MonoArea);
            GUI.EndScrollView();
            if (edited != imported)
            {
                imported = edited;
                importOk = false;
                importStatus = null;
            }
            if (!string.IsNullOrEmpty(importStatus)) GUI.Label(new Rect(x, r.yMax - 98, w, 40), $"<size=13>{importStatus}</size>", HudGui.Wrap);

            if (HudGui.Button(new Rect(x, r.yMax - 50, 110, 34), "Back")) page = Page.AiPrompt;
            if (HudGui.Button(new Rect(x + 120, r.yMax - 50, 170, 34), "Paste from clipboard"))
            {
                imported = GUIUtility.systemCopyBuffer ?? "";
                CheckImport();
            }
            if (HudGui.Button(new Rect(x + 300, r.yMax - 50, 110, 34), "Check")) CheckImport();
            if (!importOk && !string.IsNullOrEmpty(lastError) && HudGui.Button(new Rect(x + 420, r.yMax - 50, 210, 34), "Copy the error for my AI"))
            {
                GUIUtility.systemCopyBuffer = $"The game rejected the Hatsu script with this error: {lastError}\nPlease fix it and send the complete corrected script again in one ```lua block.";
                session.PushNotice("Error copied — paste it to your AI.", 3f);
            }
            GUI.enabled = importOk;
            if (HudGui.Button(new Rect(r.xMax - 26 - 220, r.yMax - 50, 220, 34), importOk ? "Pour your aura" : "Check it first", HudGui.PrimaryButton))
            {
                var chosenColor = profile.auraColor;
                HatsuLibrary.Adopt(profile, imported, importMeta); // takes the aura the AI gave them, if it did
                if (!autoColor) profile.auraColor = chosenColor;
                else if (!importMeta.auraColor.HasValue) profile.auraColor = HatsuLibrary.TypeColor(profile.nenType);
                profile.interviewAnswers.Clear();
                profile.interviewAnswers.Add("(interviewed by the player's own AI)");
                Finish(profile);
            }
            GUI.enabled = true;
        }

        // ------------------------------------------------------------------ Result

        void DrawResult()
        {
            var r = Card(Mathf.Min(980f, Screen.width - 40f), Mathf.Min(640f, Screen.height - 40f));
            Header(r, $"{profile.name.ToUpperInvariant()}'S NEN", $"{profile.nenType}");
            float x = r.x + 26f, y = r.y + 84f, half = (r.width - 70f) / 2f;

            // Left: what Kite saw in them, the reading and the Hatsu.
            string reading = picks.Count >= HatsuLibrary.Interview.Length ? HatsuLibrary.Reading(picks, profile.nenType) : "";
            if (reading.Length > 0)
            {
                GUI.Label(new Rect(x, y, half, 20), "WHAT KITE SAW", HudGui.Section);
                float readH = HudGui.Wrap.CalcHeight(new GUIContent($"<i>“{reading}”</i>"), half);
                GUI.Label(new Rect(x, y + 20, half, readH), $"<i>“{reading}”</i>", HudGui.Wrap);
                y += 30f + readH;
            }
            {
                string aura = HatsuLibrary.AuraReading(profile.auraColor, profile.auraTemper, profile.auraSize);
                string shown = $"<color=#{ColorUtility.ToHtmlStringRGB(Color.Lerp(profile.auraColor, Color.white, 0.25f))}>■</color> {aura}";
                GUI.Label(new Rect(x, y, half, 20), "YOUR AURA", HudGui.Section);
                float auraH = HudGui.Wrap.CalcHeight(new GUIContent(shown), half);
                GUI.Label(new Rect(x, y + 20, half, auraH), shown, HudGui.Wrap);
                y += 30f + auraH;
            }
            GUI.Label(new Rect(x, y, half, 20), "WATER DIVINATION", HudGui.Section);
            GUI.Label(new Rect(x, y + 20, half, 40), $"<i>{HatsuLibrary.Divination(profile.nenType)}</i>  You are a{(profile.nenType == NenType.Enhancer ? "n" : "")} <b>{profile.nenType}</b>.", HudGui.Wrap);
            y += 74f;
            GUI.Label(new Rect(x, y, half, 20), "YOUR HATSU", HudGui.Section);
            var title = new GUIStyle(HudGui.Header) { fontSize = 22 };
            title.normal.textColor = profile.auraColor;
            GUI.Label(new Rect(x, y + 20, half, 32), profile.hatsuName, title);
            float descH = HudGui.Wrap.CalcHeight(new GUIContent(profile.hatsuDescription), half);
            GUI.Label(new Rect(x, y + 56, half, descH), profile.hatsuDescription, HudGui.Wrap);
            y += 66f + descH;
            GUI.Label(new Rect(x, y, half, 80),
                "<size=12><color=#b9b3a6>You'll be able to use it once you've mastered Ko and pushed your Ren far enough — but you can " +
                "rehearse it any time (Tab → Hatsu → Practice). Its code is yours: change it whenever you like.</color></size>", HudGui.Wrap);

            // Right: the code.
            float cx = x + half + 18f;
            GUI.Label(new Rect(cx, r.y + 84f, half, 20), "ITS CODE (LUA)", HudGui.Section);
            var area = new Rect(cx, r.y + 106f, half, r.height - 180f);
            HudGui.Fill(area, new Color(0f, 0f, 0f, 0.35f));
            var mono = HatsuPage.Mono;
            float codeH = mono.CalcHeight(new GUIContent(profile.hatsuSource), half - 24f);
            codeScroll = GUI.BeginScrollView(area, codeScroll, new Rect(0, 0, half - 20f, codeH + 10f));
            GUI.Label(new Rect(6, 4, half - 26f, codeH), profile.hatsuSource, mono);
            GUI.EndScrollView();

            if (HudGui.Button(new Rect(x, r.yMax - 52, 180, 34), "Retake the interview"))
            {
                picks.Clear();
                page = Page.Interview;
            }
            if (HudGui.Button(new Rect(x + 190, r.yMax - 52, 140, 34), "Back")) page = Start;
            if (HudGui.Button(new Rect(r.xMax - 26 - 220, r.yMax - 52, 220, 34), "Pour your aura", HudGui.PrimaryButton))
                Finish(profile);
        }
    }
}
