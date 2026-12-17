using System.Collections.Generic;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// The journal's Hatsu page, for a created Hunter. First, the ability explained: its name, what it is, its vow, your
    /// aura, your mastery and each move (key, cost, cooldown, charge, what it does). Under Advanced: its Lua source in an
    /// editor and the nen API reference. "Check" validates without running; "Save & use" stores it in the save and reloads the
    /// runtime; "Restore" brings back what the interview wrote.
    /// </summary>
    public class HatsuPage
    {
        static GUIStyle mono, monoArea;

        /// <summary>A monospaced style for code: JetBrains Mono, the identity's face for numbers and keys.</summary>
        public static GUIStyle Mono
        {
            get
            {
                if (mono != null) return mono;
                mono = new GUIStyle(HudGui.Wrap) { fontSize = 13, richText = false, wordWrap = true };
                var font = HudGui.MonoFont != null ? HudGui.MonoFont
                    : Font.CreateDynamicFontFromOSFont(new[] { "Consolas", "Courier New", "Menlo", "DejaVu Sans Mono" }, 13);
                if (font != null) mono.font = font;
                mono.normal.textColor = HudGui.Bone;
                return mono;
            }
        }

        /// <summary>The code editor's text area style.</summary>
        public static GUIStyle MonoArea
        {
            get
            {
                if (monoArea != null) return monoArea;
                monoArea = new GUIStyle(GUI.skin.textArea) { fontSize = 13, wordWrap = false, richText = false };
                monoArea.font = Mono.font;
                monoArea.normal.textColor = monoArea.focused.textColor = HudGui.Bone;
                monoArea.padding = new RectOffset(12, 12, 10, 10);
                return monoArea;
            }
        }

        static GUIStyle gutter;
        string numbersFor;
        string numbers;

        /// <summary>The line-number gutter: the code font and padding, dim, right-aligned, no box.</summary>
        static GUIStyle Gutter
        {
            get
            {
                if (gutter != null) return gutter;
                gutter = new GUIStyle(MonoArea) { alignment = TextAnchor.UpperRight };
                gutter.normal.background = gutter.focused.background = gutter.hover.background = null;
                gutter.normal.textColor = HudGui.Edge;
                return gutter;
            }
        }

        string LineNumbers(string text)
        {
            if (text == numbersFor) return numbers;
            int lines = 1;
            foreach (char c in text) if (c == '\n') lines++;
            var sb = new System.Text.StringBuilder();
            for (int i = 1; i <= lines; i++) sb.Append(i).Append('\n');
            numbersFor = text;
            return numbers = sb.ToString().TrimEnd();
        }

        /// <summary>
        /// MoonSharp reports positions like "hatsu:(12,4-10): ..."; quote that line of the draft so the problem is visible
        /// without counting lines.
        /// </summary>
        public static string WithLine(string error, string source)
        {
            if (string.IsNullOrEmpty(error) || string.IsNullOrEmpty(source)) return error;
            var m = System.Text.RegularExpressions.Regex.Match(error, @"\((\d+),");
            if (!m.Success || !int.TryParse(m.Groups[1].Value, out int line)) return error;
            var lines = source.Replace("\r\n", "\n").Split('\n');
            if (line < 1 || line > lines.Length) return error;
            return $"{error}\n<color=#b9b3a6>line {line}:</color> {lines[line - 1].Trim()}";
        }

        string draft;
        string status;
        readonly ShieldStylePanel shieldPanel = new ShieldStylePanel();
        string shieldsFor;
        bool hasShield;

        /// <summary>Whether the draft raises a shield (worked out once per change).</summary>
        bool DraftHasShield()
        {
            if (!ReferenceEquals(shieldsFor, draft))
            {
                shieldsFor = draft;
                hasShield = ShieldStyle.Calls(draft).Count > 0;
            }
            return hasShield;
        }
        Vector2 codeScroll, refScroll;

        // ------------------------------------------------------------------ the overview: what it does, move by move

        bool advanced;
        Vector2 movesScroll;
        string explainedFor;
        bool explainedOk;
        HatsuRuntime.Meta explained;
        List<HatsuExplain.Move> moves = new List<HatsuExplain.Move>();

        void DrawOverview(Rect area, GameSession session, HatsuRuntime runtime)
        {
            var p = session.Progression;
            var hunter = p.Hunter;
            if (!ReferenceEquals(explainedFor, hunter.hatsuSource))
            {
                explainedFor = hunter.hatsuSource;
                explainedOk = HatsuRuntime.Validate(hunter.hatsuSource, out explained, out _);
                moves = explainedOk ? HatsuExplain.Moves(explained, hunter.hatsuSource) : new List<HatsuExplain.Move>();
            }
            float mastery = p.GetMastery(TechniqueId.Jajanken);
            bool learned = session.Player != null && session.Player.Aura.JajankenUnlocked;

            GUILayout.BeginArea(area);
            GUILayout.BeginHorizontal();

            // Left: the ability itself, its vow, your aura and how far you've mastered it.
            float leftW = Mathf.Min(460f, area.width * 0.34f);
            GUILayout.BeginVertical(HudGui.CardBox, GUILayout.Width(leftW), GUILayout.ExpandHeight(true));
            GUILayout.Label(HudGui.Track($"YOUR HATSU · {hunter.nenType.ToString().ToUpperInvariant()}"), HudGui.Section);
            var titleStyle = new GUIStyle(HudGui.Header) { fontSize = 30, wordWrap = false };
            GUILayout.Label(HudGui.TrackWrapped(hunter.hatsuName, titleStyle, leftW - HudGui.CardBox.padding.horizontal - 8f), titleStyle);
            GUILayout.Label($"{hunter.name}'s own ability", HudGui.Small);
            GUILayout.Space(8);
            string about = explainedOk && !string.IsNullOrEmpty(explained.description) ? explained.description : hunter.hatsuDescription;
            GUILayout.Label(about, new GUIStyle(HudGui.Italic) { fontSize = 17, normal = { textColor = HudGui.Bone } });
            GUILayout.Space(10);

            // The aura it gave you: a swatch and two words.
            var swatchRow = GUILayoutUtility.GetRect(1f, 24f, GUILayout.ExpandWidth(true));
            HudGui.Fill(new Rect(swatchRow.x, swatchRow.y + 3f, 18f, 18f), hunter.auraColor);
            string temper = hunter.auraTemper < 0.3f ? "calm and steady" : hunter.auraTemper < 0.65f ? "lively" : "wild and leaping";
            string size = hunter.auraSize < 0.95f ? "close to the skin" : hunter.auraSize < 1.1f ? "a steady glow" : "it fills the room";
            GUI.Label(new Rect(swatchRow.x + 28f, swatchRow.y, swatchRow.width - 28f, 24f), $"Your aura: {temper}, {size}", HudGui.Label);

            HudGui.SectionHeader("Vow");
            string vow = explainedOk ? explained.vow : hunter.hatsuVow;
            GUILayout.Label(string.IsNullOrEmpty(vow) ? "No vow: nothing given up, nothing extra gained." : vow,
                new GUIStyle(HudGui.Wrap) { fontSize = 16 });
            GUILayout.Label("A vow is a promise your Hatsu keeps. Kept, the ability is stronger; when it can't be kept, the move fails.", HudGui.Small);

            HudGui.SectionHeader("Mastery");
            if (learned)
            {
                var bar = GUILayoutUtility.GetRect(1f, 6f, GUILayout.ExpandWidth(true));
                HudGui.Bar(bar, Mathf.Min(mastery, 100f) / 100f, HudGui.Aura, null);
                GUILayout.Label($"<b>{mastery:0} / 100</b> — every use makes it stronger: power ×{HatsuRuntime.MasteryFactor(mastery):0.00} now.", HudGui.Wrap);
            }
            else
                GUILayout.Label("<color=#d9a45b><b>Not learned yet.</b></color> Master Ko, then raise Ren mastery to 50. Until then you can try it in practice.", HudGui.Wrap);
            GUILayout.Space(8);
            if (runtime != null && runtime.Loaded && session.Player != null
                && GUILayout.Button(HatsuPractice.Current != null ? "Practice again (new dummies)" : $"Practice it now ({HatsuPractice.Duration:0} s, on dummies)",
                    HudGui.PrimaryButton, GUILayout.Height(34)))
            {
                session.DashboardOpen = false;
                HatsuPractice.Begin(session.Player);
            }
            if (!explainedOk || (runtime != null && !runtime.Loaded))
                GUILayout.Label("<color=#ff8a80><b>Your Hatsu isn't working right now.</b></color> Advanced shows what's wrong.", HudGui.Wrap);

            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Advanced: its code, and your own AI", HudGui.GhostButton, GUILayout.Height(30)))
            {
                advanced = true;
                draft = hunter.hatsuSource;
            }
            GUILayout.EndVertical();

            GUILayout.Space(12);

            // Right: every move, what it costs and what it does.
            GUILayout.BeginVertical(HudGui.CardBox, GUILayout.ExpandHeight(true));
            HudGui.CardTitle("Moves", moves.Count == 1 ? "1 move" : $"{moves.Count} moves");
            GUILayout.Label("<b>V</b> uses the main move and <b>1 2 3</b> the techniques; passives work on their own. Hold a key to charge a move that has a charge.", HudGui.Small);
            GUILayout.Space(8);
            movesScroll = GUILayout.BeginScrollView(movesScroll);
            foreach (var m in moves) DrawMove(m, mastery, hunter.auraColor);
            GUILayout.EndScrollView();
            GUILayout.EndVertical();

            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        static void DrawMove(HatsuExplain.Move m, float mastery, Color aura)
        {
            GUILayout.BeginHorizontal();
            // Its icon on a dark stone, with the key in the corner (a passive has no key).
            var badge = GUILayoutUtility.GetRect(72f, 72f, GUILayout.Width(72f), GUILayout.Height(72f));
            HudGui.Fill(badge, HudGui.Night);
            HudGui.Outline(badge, m.kind == HatsuExplain.Kind.Passive ? HudGui.Edge : HudGui.Bronze);
            var art = m.icon != null ? HatsuIcon.Render(m.icon, aura) : null;
            if (art != null) GUI.DrawTexture(new Rect(badge.x + 12f, badge.y + 12f, 48f, 48f), art, ScaleMode.ScaleToFit, true);
            else if (m.kind == HatsuExplain.Kind.Passive)
                HudGui.Diamond(new Rect(badge.x + 24f, badge.y + 24f, 24f, 24f), HudGui.Aura, filled: false);
            else
                GUI.Label(badge, m.name.Substring(0, 1), new GUIStyle(HudGui.Header) { fontSize = 30, alignment = TextAnchor.MiddleCenter, normal = { textColor = HudGui.Aura } });
            if (m.key.Length > 0)
            {
                var key = new Rect(badge.x - 6f, badge.y - 6f, 22f, 22f);
                HudGui.Fill(key, HudGui.Bronze);
                GUI.Label(key, m.key, new GUIStyle(HudGui.MonoCenter) { fontSize = 12, font = HudGui.MonoBoldFont, normal = { textColor = HudGui.Night } });
            }
            GUILayout.Space(16);

            GUILayout.BeginVertical();
            string kind = m.kind == HatsuExplain.Kind.Main ? "MAIN MOVE" : m.kind == HatsuExplain.Kind.Technique ? "TECHNIQUE"
                : m.name != m.when ? $"PASSIVE · {m.when.ToUpperInvariant()}" : "PASSIVE";
            GUILayout.Label(HudGui.Track(kind), HudGui.Section);
            GUILayout.Label(m.name, new GUIStyle(HudGui.Header) { fontSize = 22, wordWrap = true });
            if (m.kind != HatsuExplain.Kind.Passive)
            {
                string charge = m.charge > 0.05f ? $"hold {m.key} {m.charge:0.#} s for full power" : "instant";
                GUILayout.Label($"<color={HudGui.AuraHex}>{m.cost:0} aura</color>  ·  ready again after {m.cooldown:0.#} s  ·  {charge}",
                    new GUIStyle(HudGui.Mono) { fontSize = 13, richText = true, normal = { textColor = HudGui.Mist } });
            }
            else
                GUILayout.Label("works on its own, no key", new GUIStyle(HudGui.Mono) { fontSize = 13, normal = { textColor = HudGui.Mist } });
            GUILayout.Space(4);
            GUILayout.Label(m.how, new GUIStyle(HudGui.Wrap) { fontSize = 16 });
            if (m.kind == HatsuExplain.Kind.Technique && mastery < m.unlockMastery)
                GUILayout.Label($"<color=#d9a45b>Opens at Hatsu mastery {m.unlockMastery:0} — you're at {mastery:0}.</color> You can already try it in practice.", HudGui.Small);
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            GUILayout.Space(10);
            HudGui.Hairline();
            GUILayout.Space(10);
        }

        public void Draw(Rect area, GameSession session)
        {
            var p = session.Progression;
            var hunter = p.Hunter;
            var runtime = session.Player != null ? session.Player.GetComponent<HatsuRuntime>() : null;
            draft ??= hunter.hatsuSource;
            if (shieldPanel.Open)
            {
                shieldPanel.Draw(area);
                return;
            }
            // The player sees their ability explained, not its code: the code is one click away, under Advanced.
            if (!advanced)
            {
                DrawOverview(area, session, runtime);
                return;
            }

            GUILayout.BeginArea(area);
            GUILayout.BeginHorizontal();

            // Left: about the ability and the reference.
            float advW = Mathf.Min(380f, area.width * 0.36f);
            GUILayout.BeginVertical(HudGui.CardBox, GUILayout.Width(advW), GUILayout.ExpandHeight(true));
            GUILayout.Label(HudGui.Track($"YOUR HATSU · {hunter.nenType.ToString().ToUpperInvariant()}"), HudGui.Section);
            var advTitle = new GUIStyle(HudGui.Header) { fontSize = 26, wordWrap = false };
            GUILayout.Label(HudGui.TrackWrapped(hunter.hatsuName, advTitle, advW - HudGui.CardBox.padding.horizontal - 8f), advTitle);
            GUILayout.Label(hunter.name, HudGui.Small);
            GUILayout.Space(4);
            GUILayout.Label(hunter.hatsuDescription, new GUIStyle(HudGui.Italic) { fontSize = 15 });
            GUILayout.Space(6);
            bool learned = session.Player != null && session.Player.Aura.JajankenUnlocked;
            GUILayout.Label(learned
                ? "<color=#9fd49f><b>Learned</b></color> — <b>V</b> for the main ability, <b>1 2 3</b> for techniques; passives work on their own." +
                  $" Mastery <b>{p.GetMastery(TechniqueId.Jajanken):0}</b>: power ×{HatsuRuntime.MasteryFactor(p.GetMastery(TechniqueId.Jajanken)):0.00} per use."
                : "<color=#d9a45b><b>Not learned yet</b></color> — master Ko, then raise Ren mastery to 50. You can shape it already.", HudGui.Wrap);
            if (runtime != null && runtime.Loaded && session.Player != null
                && GUILayout.Button(HatsuPractice.Current != null ? "Practice again (new dummies)" : $"Practice it now ({HatsuPractice.Duration:0} s, dummies)",
                    HudGui.PrimaryButton, GUILayout.Height(30)))
            {
                session.DashboardOpen = false;
                HatsuPractice.Begin(session.Player);
            }
            if (runtime != null)
            {
                string state = runtime.Loaded
                    ? $"<color=#9fd49f>Running:</color> {runtime.Info.name} — {runtime.Info.Summary()}"
                    : $"<color=#ff8a80>Not running:</color> {runtime.LastError ?? "no script."}";
                GUILayout.Label($"<size=12>{state}</size>", HudGui.Wrap);
            }
            HudGui.SectionHeader("The nen API");
            refScroll = GUILayout.BeginScrollView(refScroll);
            GUILayout.Label(HatsuLibrary.Reference, Mono);
            GUILayout.EndScrollView();
            GUILayout.EndVertical();

            GUILayout.Space(10);

            // Right: the code.
            GUILayout.BeginVertical(HudGui.CardBox, GUILayout.ExpandHeight(true));
            GUILayout.Label($"{HudGui.Track("ITS CODE")}  <color={HudGui.AshHex}><size=12>Lua · it's yours: change the numbers, the targets, the whole idea.</size></color>", HudGui.Section);
            codeScroll = GUILayout.BeginScrollView(codeScroll, GUILayout.ExpandHeight(true));
            GUILayout.BeginHorizontal();
            // Line numbers in a gutter with the editor's own font and padding, so they line up with the code.
            GUILayout.Label(LineNumbers(draft ?? ""), Gutter, GUILayout.Width(34), GUILayout.ExpandHeight(true));
            draft = GUILayout.TextArea(draft ?? "", MonoArea, GUILayout.ExpandHeight(true), GUILayout.ExpandWidth(true));
            if (draft.IndexOf('\r') >= 0) draft = HatsuLibrary.Newlines(draft); // a Windows paste brings \r\r\n
            GUILayout.EndHorizontal();
            GUILayout.EndScrollView();
            if (!string.IsNullOrEmpty(status)) GUILayout.Label($"<size=12>{status}</size>", HudGui.Wrap);
            if (HatsuRuntime.Output.Count > 0)
            {
                GUILayout.Label("<size=11><color=#b9b3a6>Output (print and errors):</color></size>", HudGui.Small);
                int from = Mathf.Max(0, HatsuRuntime.Output.Count - 5);
                GUILayout.Label(string.Join("\n", HatsuRuntime.Output.GetRange(from, HatsuRuntime.Output.Count - from)), Mono, GUILayout.MaxHeight(90));
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Copy output for my AI", HudGui.Fit("Copy output for my AI", 180), GUILayout.Height(22)))
                    GUIUtility.systemCopyBuffer = "My Hatsu script printed this in the game (newest last). Please fix any errors and send the whole script again in one ```lua block:\n\n"
                                                  + string.Join("\n", HatsuRuntime.Output);
                if (GUILayout.Button("Clear", HudGui.Fit("Clear", 70), GUILayout.Height(22))) HatsuRuntime.Output.Clear();
                GUILayout.EndHorizontal();
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("← Your Hatsu", HudGui.Fit("← Your Hatsu", 120), GUILayout.Height(30)))
            {
                advanced = false;
                GUIUtility.keyboardControl = 0;
            }
            if (GUILayout.Button("Check", HudGui.Fit("Check", 110), GUILayout.Height(30)))
                status = HatsuRuntime.Validate(draft, out var meta, out var error)
                    ? $"<color=#9fd49f>Looks good:</color> {meta.name} — {meta.Summary()}"
                    : $"<color=#ff8a80>Problem:</color> {WithLine(error, draft)}";
            if (GUILayout.Button("Save & use", HudGui.PrimaryButton, HudGui.Fit("Save & use", 130, HudGui.PrimaryButton), GUILayout.Height(30)))
            {
                if (HatsuRuntime.Validate(draft, out var meta, out var error))
                {
                    hunter.hatsuSource = draft;
                    hunter.hatsuName = meta.name;
                    // A script can redefine who you are: its declared type and description replace the old ones.
                    if (meta.type.HasValue) hunter.nenType = meta.type.Value;
                    if (!string.IsNullOrEmpty(meta.description))
                        hunter.hatsuDescription = meta.description + (string.IsNullOrEmpty(meta.vow) ? "" : $" Vow: {meta.vow}");
                    hunter.hatsuVow = meta.vow ?? "";
                    HatsuLibrary.ApplyAura(hunter, meta); // hatsu.aura: your aura's own colour, temper and size
                    runtime?.Reload();
                    session.Save();
                    status = $"<color=#9fd49f>Saved.</color> {meta.name} is ready.";
                }
                else status = $"<color=#ff8a80>Not saved — fix this first:</color> {WithLine(error, draft)}";
            }
            if (DraftHasShield() && GUILayout.Button("Style its shield", HudGui.Fit("Style its shield", 140), GUILayout.Height(30)))
            {
                GUIUtility.keyboardControl = 0;
                shieldPanel.Begin(draft, hunter.auraColor, (script, line) =>
                {
                    if (script == null) return;
                    draft = script;
                    status = line;
                });
            }
            if (GUILayout.Button("Discard changes", HudGui.Fit("Discard changes", 140), GUILayout.Height(30)))
            {
                draft = hunter.hatsuSource;
                status = "Back to the saved version.";
            }
            if (GUILayout.Button("Restore the interview's version", HudGui.Fit("Restore the interview's version", 190), GUILayout.Height(30)))
            {
                draft = hunter.generatedSource;
                status = "The interview's version is in the editor — Save & use to keep it.";
            }
            GUILayout.EndHorizontal();

            // Redo it with your own AI: the prompt out, the script back in.
            GUILayout.BeginHorizontal();
            GUILayout.Label("<size=12>With your own AI:</size>", HudGui.Small, GUILayout.Width(120));
            if (GUILayout.Button("Copy the interview prompt", GUILayout.Height(26)))
            {
                GUIUtility.systemCopyBuffer = HatsuLibrary.AiPrompt(hunter);
                status = "Prompt copied — paste it into your AI, then bring the script back here.";
            }
            if (GUILayout.Button("Paste a script", GUILayout.Height(26)))
            {
                draft = HatsuLibrary.CleanPasted(GUIUtility.systemCopyBuffer ?? "");
                GUIUtility.keyboardControl = 0;
                status = "Pasted into the editor — Check it, then Save & use.";
            }
            var files = HatsuLibrary.HatsuFiles();
            if (files.Length > 0 && GUILayout.Button($"Load {System.IO.Path.GetFileName(files[0])}", GUILayout.Height(26)))
            {
                draft = HatsuLibrary.CleanPasted(System.IO.File.ReadAllText(files[0]));
                GUIUtility.keyboardControl = 0;
                status = "Loaded the newest file from the Hatsu folder — Check it, then Save & use.";
            }
            if (GUILayout.Button("Open the Hatsu folder", GUILayout.Height(26)))
                Application.OpenURL("file:///" + HatsuLibrary.HatsuFolder.Replace('\\', '/'));
            GUILayout.EndHorizontal();

            // Examples to load, learn from or remix.
            GUILayout.BeginHorizontal();
            GUILayout.Label("<size=12>Examples:</size>", HudGui.Small, GUILayout.Width(120));
            foreach (var example in HatsuExamples.All)
                if (GUILayout.Button(new GUIContent(example.title.Split('(')[0].Trim(), example.blurb), GUILayout.Height(24)))
                {
                    draft = example.source;
                    GUIUtility.keyboardControl = 0;
                    status = $"Loaded the example <b>{example.title}</b> — {example.blurb} Check it, then Save & use (your own script is still saved until you do).";
                }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();

            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }
    }
}
