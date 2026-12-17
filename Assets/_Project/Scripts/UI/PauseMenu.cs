using UnityEngine;

namespace HunterAwakening
{
    /// <summary>Esc menu: stops time and edits GameSettings. Drawn by the HUD; input toggling lives in GameSession.</summary>
    public class PauseMenu
    {
        const float LabelWidth = 380f;

        float sensitivity, sfxVolume, musicVolume;
        bool invertY, vsync, showFps, shake, hitStop;
        int fpsIndex;
        bool loaded;
        bool confirmReset;

        public void Open()
        {
            sensitivity = GameSettings.MouseSensitivity;
            invertY = GameSettings.InvertY;
            vsync = GameSettings.VSync;
            showFps = GameSettings.ShowFps;
            shake = GameSettings.CameraShake;
            hitStop = GameSettings.HitStop;
            sfxVolume = GameSettings.SfxVolume;
            musicVolume = GameSettings.MusicVolume;
            fpsIndex = System.Array.IndexOf(GameSettings.FrameRateOptions, GameSettings.FrameRateCap);
            if (fpsIndex < 0) fpsIndex = System.Array.IndexOf(GameSettings.FrameRateOptions, FrameRateSettings.TargetFrameRate);
            loaded = true;
            confirmReset = false;
        }

        public void Draw(GameSession session)
        {
            if (!loaded) Open();
            HudGui.Use();
            // The world stays visible behind a dark veil; the menu is a stone sidebar under the crest, settings beside it.
            HudGui.Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(HudGui.Night.r, HudGui.Night.g, HudGui.Night.b, 0.72f));
            float sideW = Mathf.Min(360f, Screen.width * 0.32f);
            HudGui.Fill(new Rect(0, 0, sideW, Screen.height), new Color(HudGui.Night.r, HudGui.Night.g, HudGui.Night.b, 0.94f));
            HudGui.Fill(new Rect(sideW - 1f, 0, 1f, Screen.height), HudGui.Granite);
            HudGui.Crest(new Rect(40f, 0f, 72f, 170f));

            float x = 40f, bw = sideW - 80f;
            float y = Mathf.Max(196f, Screen.height * 0.27f);
            GUI.Label(new Rect(x, y, bw, 56f), HudGui.Track("Paused"), new GUIStyle(HudGui.Title) { fontSize = 44, alignment = TextAnchor.MiddleLeft });
            y += 58f;
            var p = session.Progression;
            string where = DayNight.Active ? $"{DayNight.Clock} · " : "";
            GUI.Label(new Rect(x, y, bw, 22f), $"{where}{p.Hunter.name} · played {System.TimeSpan.FromSeconds(p.State.activePlaySeconds):h\\hmm\\m}", HudGui.Small);
            y += 42f;

            const float bh = 48f, gap = 8f;
            if (HudGui.Button(new Rect(x, y, bw, bh), HudGui.Track("Resume"), HudGui.PrimaryButton)) session.SetPaused(false);
            y += bh + gap;
            if (HudGui.Button(new Rect(x, y, bw, bh), HudGui.Track("Save game")) && session.Save()) session.PushNotice("Game saved.");
            y += bh + gap;
            if (HudGui.Button(new Rect(x, y, bw, bh), HudGui.Track("Title screen"))) session.ReturnToTitle();
            y += bh + gap;
            if (HudGui.Button(new Rect(x, y, bw, bh), HudGui.Track("Quit")))
            {
                session.Save();
                Application.Quit();
            }
            if (Application.isEditor)
                GUI.Label(new Rect(x, y + bh + 8f, bw, 44f), "In the Editor, Quit just saves. Stop Play mode to exit.", HudGui.Small);

            // Starting over takes two clicks: the second, explicit one deletes the save.
            float by = Screen.height - 40f - 44f;
            if (confirmReset)
            {
                var box = new Rect(x - 8f, by - 104f, bw + 16f, 148f);
                HudGui.Panel(box, HudGui.Banner);
                GUI.Label(new Rect(box.x + 16f, box.y + 14f, box.width - 32f, 26f), HudGui.Track("Start over?"), HudGui.Header);
                GUI.Label(new Rect(box.x + 16f, box.y + 46f, box.width - 32f, 40f), "Your save is deleted. Settings are kept.", HudGui.Wrap);
                float half = (box.width - 40f) / 2f;
                if (HudGui.Button(new Rect(box.x + 16f, box.yMax - 54f, half, 40f), "Cancel")) confirmReset = false;
                if (HudGui.Button(new Rect(box.x + 24f + half, box.yMax - 54f, half, 40f), "Yes, start over", HudGui.DangerButton)) session.DeleteSaveAndRestart();
            }
            else if (HudGui.Button(new Rect(x, by, bw, 44f), HudGui.Track("Reset progress…"), new GUIStyle(HudGui.DangerButton) { alignment = TextAnchor.MiddleLeft, padding = new RectOffset(20, 14, 6, 7) }))
                confirmReset = true;

            // Settings: a stone card with a bronze lintel.
            float cardX = sideW + 60f, cardW = Mathf.Min(800f, Screen.width - cardX - 60f);
            float cardH = Mathf.Min(640f, Screen.height - 100f);
            var card = new Rect(cardX, Mathf.Max(40f, (Screen.height - cardH) * 0.5f), cardW, cardH);
            HudGui.LintelCard(card);
            GUILayout.BeginArea(new Rect(card.x + 32f, card.y + 26f, card.width - 64f, card.height - 46f));
            GUILayout.BeginHorizontal();
            GUILayout.Label(HudGui.Track("Settings"), new GUIStyle(HudGui.Header) { fontSize = 28 });
            GUILayout.FlexibleSpace();
            GUILayout.Label("Saved as you change them", new GUIStyle(HudGui.Small) { wordWrap = false, alignment = TextAnchor.MiddleRight }, GUILayout.Height(36));
            GUILayout.EndHorizontal();
            scroll = GUILayout.BeginScrollView(scroll);

            HudGui.SectionHeader("Camera");
            Row("Mouse sensitivity", () =>
            {
                sensitivity = HudGui.Slider(sensitivity, 0.2f, 3f, GUILayout.Width(240));
                GUILayout.Label($"×{sensitivity:0.00}", ValueStyle, GUILayout.Width(60));
            });
            Switch("Invert camera Y", ref invertY);
            Switch("Camera shake", ref shake);
            Switch("Hit-stop and slow motion", ref hitStop);

            HudGui.SectionHeader("Display");
            Row("Frame cap", () =>
            {
                GUI.enabled = !vsync;
                if (GUILayout.Button("◂", GUILayout.Width(32), GUILayout.Height(32))) fpsIndex = Mathf.Max(0, fpsIndex - 1);
                GUILayout.Label(GameSettings.FrameRateLabel(GameSettings.FrameRateOptions[fpsIndex]), new GUIStyle(ValueStyle) { alignment = TextAnchor.MiddleCenter, normal = { textColor = HudGui.Bone } },
                    GUILayout.Width(96), GUILayout.Height(32));
                if (GUILayout.Button("▸", GUILayout.Width(32), GUILayout.Height(32))) fpsIndex = Mathf.Min(GameSettings.FrameRateOptions.Length - 1, fpsIndex + 1);
                GUI.enabled = true;
            });
            Switch("VSync", ref vsync, "matches your monitor, ignores the cap");
            Switch("Show FPS counter", ref showFps);

            HudGui.SectionHeader("Audio");
            Row("Sound effects", () =>
            {
                sfxVolume = HudGui.Slider(sfxVolume, 0f, 1f, GUILayout.Width(240));
                GUILayout.Label(HudGui.Pct(sfxVolume), ValueStyle, GUILayout.Width(60));
            });
            Row("Music", () =>
            {
                musicVolume = HudGui.Slider(musicVolume, 0f, 1f, GUILayout.Width(240));
                GUILayout.Label(HudGui.Pct(musicVolume), ValueStyle, GUILayout.Width(60));
            });
            GUILayout.EndScrollView();
            GUILayout.EndArea();

            // OnGUI runs several times a frame: only persist when something actually changed.
            int fpsCap = GameSettings.FrameRateOptions[fpsIndex];
            bool changed = !Mathf.Approximately(sensitivity, GameSettings.MouseSensitivity) || invertY != GameSettings.InvertY
                           || fpsCap != GameSettings.FrameRateCap || vsync != GameSettings.VSync || showFps != GameSettings.ShowFps
                           || shake != GameSettings.CameraShake || hitStop != GameSettings.HitStop
                           || !Mathf.Approximately(sfxVolume, GameSettings.SfxVolume)
                           || !Mathf.Approximately(musicVolume, GameSettings.MusicVolume);
            if (changed) GameSettings.Set(sensitivity, invertY, fpsCap, vsync, showFps, shake, hitStop, sfxVolume, musicVolume);

            // ESC Resume, bottom right.
            float hintW = HudGui.KeyHintWidth("ESC", "Resume");
            HudGui.KeyHint(new Vector2(Screen.width - 40f - hintW, Screen.height - 52f), "ESC", "Resume", height: 26f);
        }

        Vector2 scroll;

        static GUIStyle valueStyle;
        static GUIStyle ValueStyle => valueStyle ??= new GUIStyle(HudGui.MonoRight) { fontSize = 13, alignment = TextAnchor.MiddleRight, normal = { textColor = HudGui.Aura } };

        /// <summary>A settings row: the label on the left, its control on the right, a hairline under it.</summary>
        static void Row(string label, System.Action control)
        {
            GUILayout.BeginHorizontal(GUILayout.Height(48));
            GUILayout.Label(label, new GUIStyle(HudGui.Label) { fontSize = 16, alignment = TextAnchor.MiddleLeft }, GUILayout.Height(48), GUILayout.Width(LabelWidth));
            GUILayout.FlexibleSpace();
            // The column must be as tall as the row, or the flexible spaces collapse and the control rides high.
            GUILayout.BeginVertical(GUILayout.Height(48));
            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            control();
            GUILayout.EndHorizontal();
            GUILayout.FlexibleSpace();
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            HudGui.Hairline();
        }

        /// <summary>A settings row with a square switch on the right.</summary>
        static void Switch(string label, ref bool value, string note = null)
        {
            bool v = value;
            string text = note == null ? label : $"{label} <size=13><color={HudGui.AshHex}>· {note}</color></size>";
            Row(text, () => v = GUILayout.Toggle(v, GUIContent.none, GUILayout.Width(44)));
            value = v;
        }
    }
}
