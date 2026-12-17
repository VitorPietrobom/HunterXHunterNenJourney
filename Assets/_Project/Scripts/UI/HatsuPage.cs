using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// The dashboard's Hatsu page, for a created Hunter: the ability's name, type and vow, its Lua source in an editor,
    /// and the nen API reference. "Check" validates without running; "Save & use" stores it in the save and reloads the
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
        readonly WeaponSketchPad sketchPad = new WeaponSketchPad();
        readonly ShieldStylePanel shieldPanel = new ShieldStylePanel();
        string weaponsFor;
        bool hasWeapon, hasShield;

        /// <summary>Whether the draft conjures a weapon (worked out once per change).</summary>
        bool DraftHasWeapon()
        {
            if (!ReferenceEquals(weaponsFor, draft))
            {
                weaponsFor = draft;
                hasWeapon = WeaponSketch.FindWeapons(draft).Count > 0;
                hasShield = ShieldStyle.Calls(draft).Count > 0;
            }
            return hasWeapon;
        }
        Vector2 codeScroll, refScroll;

        public void Draw(Rect area, GameSession session)
        {
            var p = session.Progression;
            var hunter = p.Hunter;
            var runtime = session.Player != null ? session.Player.GetComponent<HatsuRuntime>() : null;
            draft ??= hunter.hatsuSource;
            if (sketchPad.Open)
            {
                sketchPad.Draw(area);
                return;
            }
            if (shieldPanel.Open)
            {
                shieldPanel.Draw(area);
                return;
            }

            GUILayout.BeginArea(area);
            GUILayout.BeginHorizontal();

            // Left: about the ability and the reference.
            GUILayout.BeginVertical(HudGui.CardBox, GUILayout.Width(Mathf.Min(380f, area.width * 0.36f)), GUILayout.ExpandHeight(true));
            GUILayout.Label(HudGui.Track($"YOUR HATSU · {hunter.nenType.ToString().ToUpperInvariant()}"), HudGui.Section);
            GUILayout.Label(HudGui.Track(hunter.hatsuName), new GUIStyle(HudGui.Header) { fontSize = 30 });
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
            if (DraftHasWeapon() && GUILayout.Button("Draw its weapon", HudGui.Fit("Draw its weapon", 140), GUILayout.Height(30)))
            {
                GUIUtility.keyboardControl = 0;
                sketchPad.Begin(draft, (script, line) =>
                {
                    if (script == null) return;
                    draft = script;
                    status = line;
                });
            }
            DraftHasWeapon(); // also works out whether it has a shield
            if (hasShield && GUILayout.Button("Style its shield", HudGui.Fit("Style its shield", 140), GUILayout.Height(30)))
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
