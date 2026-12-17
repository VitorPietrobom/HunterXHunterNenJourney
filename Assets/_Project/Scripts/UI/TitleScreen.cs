using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// The launch screen: the title over the training grounds while the camera slowly circles Gon. Continue (or begin),
    /// start a new game, or quit. Shown once per launch; gameplay input is blocked until it is dismissed.
    /// </summary>
    public class TitleScreen : MonoBehaviour
    {
        static bool shownThisLaunch;
        /// <summary>A new game was chosen: after the reload, go straight to the character choice.</summary>
        static bool creatorPending;
        static Texture2D shade;

        GameSession session;
        bool confirmNewGame;
        bool showSlots;
        int confirmDeleteSlot;
        /// <summary>The other slots' saves, read once when the panel opens (not on every GUI pass).</summary>
        readonly PlayerState[] peeks = new PlayerState[SaveService.Slots + 1];

        void PeekSlots()
        {
            for (int i = 1; i <= SaveService.Slots; i++) peeks[i] = i == SaveService.ActiveSlot ? null : SaveService.Peek(i);
        }
        float openedAt;

        void Awake()
        {
            session = GetComponent<GameSession>();
            if ((shownThisLaunch && !creatorPending) || session == null)
            {
                enabled = false;
                return;
            }
            session.TitleOpen = true;
            openedAt = Time.unscaledTime;
            creator = GetComponent<CharacterCreator>();
            if (creator == null) creator = gameObject.AddComponent<CharacterCreator>();
            if (creatorPending)
            {
                creatorPending = false;
                BeginNewHunter();
            }
        }

        CharacterCreator creator;

        /// <summary>A fresh save: choose Gon or create a Hunter, then play.</summary>
        void BeginNewHunter() => creator.Open(() =>
        {
            Dismiss();
            Opening.Play(session);
        });

        bool FreshSave => session.Progression.TrainingSessions == 0 && !session.Progression.IsAuraAwakened
                          && !session.Progression.HasHeardStory("chosen");

        // The editor skips reloading scripts between Plays (Enter Play Mode Options), so statics survive from the last
        // run: reset them, or the title would only ever show once per editor session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            shownThisLaunch = false;
            creatorPending = false;
        }

        /// <summary>
        /// Starting over (from the title, the pause menu or the dashboard): the reloaded scene opens on "Who are you?"
        /// instead of dropping straight into the game.
        /// </summary>
        public static void RequestNewGame()
        {
            shownThisLaunch = true;
            creatorPending = true;
        }

        /// <summary>Switching save slots: a slot with a save goes straight into play; an empty one opens the creator.</summary>
        public static void RequestSlot(bool hasSave)
        {
            if (hasSave)
            {
                shownThisLaunch = true;
                creatorPending = false;
            }
            else RequestNewGame();
        }

        /// <summary>The pause menu's "Title": show the title again after the reload.</summary>
        public static void RequestTitle()
        {
            shownThisLaunch = false;
            creatorPending = false;
        }

        /// <summary>Skips the title (tests, or anything that starts play programmatically).</summary>
        public static void SkipThisLaunch() => shownThisLaunch = true;

        public void Dismiss()
        {
            shownThisLaunch = true;
            session.TitleOpen = false;
            enabled = false;
        }

        /// <summary>Night stone on the left, fading out to the right so the scenery shows behind the title.</summary>
        static Texture2D Shade()
        {
            var tex = new Texture2D(64, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            var night = HudGui.Night;
            for (int x = 0; x < 64; x++)
            {
                float t = x / 63f;
                tex.SetPixel(x, 0, new Color(night.r, night.g, night.b, Mathf.Lerp(0.94f, 0.12f, Mathf.SmoothStep(0.25f, 1f, t))));
            }
            tex.Apply();
            return tex;
        }

        void OnGUI()
        {
            HudGui.Use();
            if (creator != null && creator.IsOpen)
            {
                if (shade == null) shade = Shade();
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), shade, ScaleMode.StretchToFill);
                return;
            }
            var e = Event.current;
            if (e.type == EventType.KeyDown && !confirmNewGame && FreshSave
                && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter || e.keyCode == KeyCode.Space))
            {
                BeginNewHunter();
                e.Use();
                return;
            }
            if (e.type == EventType.KeyDown && !confirmNewGame
                && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter || e.keyCode == KeyCode.Space))
            {
                Dismiss();
                e.Use();
                return;
            }

            // Darken towards the bottom so the title and buttons read over the scenery.
            if (shade == null) shade = Shade();
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), shade, ScaleMode.StretchToFill);

            float fade = Mathf.Clamp01((Time.unscaledTime - openedAt) / 0.8f);
            var oldColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, fade);

            // The crest hangs from the top edge; the title block sits on the left, scaled with the screen height.
            float k = Mathf.Clamp(Screen.height / 1080f, 0.7f, 1.6f);
            float x = Mathf.Round(Screen.width * 0.07f);
            HudGui.Crest(new Rect(x, 0f, 120f * k, 300f * k));
            float top = Screen.height * 0.45f;
            var big = new GUIStyle(HudGui.Title) { fontSize = Mathf.RoundToInt(92 * k), alignment = TextAnchor.MiddleLeft };
            HudGui.ShadowLabel(new Rect(x - 4f, top, 1200, 110 * k), HudGui.Track("Nen Journey"), big);
            float lineY = top + 122 * k;
            HudGui.Fill(new Rect(x, lineY + 11f, 64f, 1f), HudGui.Bronze);
            GUI.Label(new Rect(x + 78f, lineY - 4f, 600, 32), "Earn every inch of your strength.", new GUIStyle(HudGui.Italic) { fontSize = 19, wordWrap = false, clipping = TextClipping.Overflow });

            float y = lineY + 58f * k;
            bool hasSave = session.Progression.TrainingSessions > 0 || session.Progression.IsAuraAwakened;
            if (showSlots)
            {
                DrawSlots(x + 280f, y);
            }
            else if (!confirmNewGame)
            {
                // One row of buttons: the primary first, then the secondaries, then a quiet Quit.
                const float bh = 50f;
                float bx = x;
                bool Button(string label, GUIStyle style)
                {
                    var content = new GUIContent(HudGui.Track(label));
                    float bw = Mathf.Max(150f, style.CalcSize(content).x + 24f);
                    bool hit = HudGui.Button(new Rect(bx, y, bw, bh), content, style);
                    bx += bw + 10f;
                    return hit;
                }
                var primary = new GUIStyle(HudGui.PrimaryButton) { fontSize = 18 };
                var secondary = new GUIStyle(GUI.skin.button) { fontSize = 18 };
                if (Button(hasSave ? "Continue" : "Begin your training", primary))
                {
                    if (FreshSave) BeginNewHunter();
                    else Dismiss();
                }
                if (hasSave && Button("New game", secondary)) confirmNewGame = true;
                if (Button("Switch hunter", secondary))
                {
                    showSlots = true;
                    PeekSlots();
                }
                if (Button("Quit", new GUIStyle(HudGui.GhostButton) { fontSize = 18 })) Application.Quit();
                y += bh + 22f;
                float hx = x;
                hx += HudGui.KeyHint(new Vector2(hx, y), "ENTER", "Start") + 24f;
                HudGui.KeyHint(new Vector2(hx, y), "F1", "Controls");
            }
            else
            {
                var box = new Rect(x, y, 440, 160);
                HudGui.Panel(box, HudGui.Banner);
                GUI.Label(new Rect(box.x + 20, box.y + 16, box.width - 40, 28), HudGui.Track("Start over?"), HudGui.Header);
                GUI.Label(new Rect(box.x + 20, box.y + 50, box.width - 40, 44),
                    $"Your Hunter's progress ({session.Progression.TrainingSessions} sessions) will be deleted.", HudGui.Wrap);
                if (HudGui.Button(new Rect(box.x + 20, box.yMax - 56, 150, 40), "Cancel")) confirmNewGame = false;
                if (HudGui.Button(new Rect(box.x + 180, box.yMax - 56, 240, 40), "Yes, start over", HudGui.DangerButton))
                {
                    session.DeleteSaveAndRestart(); // reopens on "Who are you?"
                }
            }

            // The current Hunter, bottom right: a stone card with a bronze lintel.
            if (hasSave && !showSlots) DrawHunterCard();

            GUI.Label(new Rect(x, Screen.height - 44f, 600f, 22f), "Prototype · a Hunter x Hunter fan project", new GUIStyle(HudGui.Small) { wordWrap = false, normal = { textColor = HudGui.Edge } });
            GUI.color = oldColor;
        }

        void DrawHunterCard()
        {
            var p = session.Progression;
            var player = session.Player;
            const float w = 330f, h = 128f;
            var r = new Rect(Screen.width - Screen.width * 0.07f - w, Screen.height - 64f - h - 10f, w, h);
            HudGui.Panel(r, HudGui.Bronze);
            float x = r.x + 20f, inner = w - 40f;
            GUI.Label(new Rect(x, r.y + 16f, inner, 26f), HudGui.Track(p.Hunter.name), HudGui.Header);
            string type = p.IsCustomHunter && p.Hunter.NenRevealed ? p.Hunter.nenType.ToString() : "Hunter";
            GUI.Label(new Rect(x, r.y + 19f, inner, 22f), $"{type} · Lv {p.HunterLevel}", new GUIStyle(HudGui.Small) { wordWrap = false, alignment = TextAnchor.UpperRight });
            float y = r.y + 54f;
            if (player != null)
            {
                HudGui.Meter(new Rect(x, y, inner, 22f), "HEALTH", $"{player.Health.Current:0} / {player.Health.Max:0}", player.Health.Fraction, HudGui.Blood);
                y += 32f;
                if (p.IsAuraAwakened)
                    HudGui.Meter(new Rect(x, y, inner, 22f), "AURA", $"{player.Aura.Current:0} / {player.Aura.Capacity:0}",
                        player.Aura.Current / Mathf.Max(1f, player.Aura.Capacity), HudGui.Aura, HudGui.Aura);
                else GUI.Label(new Rect(x, y, inner, 22f), $"{p.TrainingSessions} training sessions", HudGui.Small);
            }
        }

        /// <summary>The three save slots: who is in each, and buttons to play, create or delete.</summary>
        void DrawSlots(float cx, float y)
        {
            const float w = 560f, rowH = 58f;
            var box = new Rect(cx - w / 2, y - 20f, w, 40f + SaveService.Slots * (rowH + 6f) + 48f);
            HudGui.Panel(box, HudGui.Bronze);
            GUI.Label(new Rect(box.x + 16, box.y + 10, w - 32, 24), "<b>Hunters</b>  <size=13><color=#b9b3a6>each slot is its own save</color></size>", HudGui.Label);
            float ry = box.y + 40f;
            for (int slot = 1; slot <= SaveService.Slots; slot++)
            {
                var row = new Rect(box.x + 12, ry, w - 24, rowH);
                HudGui.Card(row, slot == SaveService.ActiveSlot ? HudGui.Gold : (Color?)null);
                bool active = slot == SaveService.ActiveSlot;
                var state = active ? session.Progression.State : peeks[slot];
                bool empty = !SaveService.Started(state);
                string who = empty ? "<color=#b9b3a6>Empty</color>" : Describe(state);
                GUI.Label(new Rect(row.x + 14, row.y + 8, row.width - 230, rowH - 12), $"<b>Slot {slot}</b>   {who}", HudGui.Wrap);

                var b1 = new Rect(row.xMax - 210, row.y + 14, 110, 30);
                var b2 = new Rect(row.xMax - 94, row.y + 14, 84, 30);
                if (slot == SaveService.ActiveSlot)
                    GUI.Label(b1, "PLAYING", new GUIStyle(HudGui.MonoCenter) { normal = { textColor = HudGui.Aura } });
                else if (confirmDeleteSlot == slot)
                {
                    if (HudGui.Button(b1, "Delete it", HudGui.DangerButton))
                    {
                        SaveService.ForSlot(slot).Delete();
                        confirmDeleteSlot = 0;
                        PeekSlots();
                    }
                    if (HudGui.Button(b2, "Keep")) confirmDeleteSlot = 0;
                }
                else
                {
                    if (HudGui.Button(b1, empty ? "Create" : "Play", HudGui.PrimaryButton)) session.SwitchSlot(slot);
                    if (!empty && HudGui.Button(b2, "Delete")) confirmDeleteSlot = slot;
                }
                ry += rowH + 6f;
            }
            if (HudGui.Button(new Rect(cx - 70, ry + 4, 140, 32), "Back"))
            {
                showSlots = false;
                confirmDeleteSlot = 0;
            }
        }

        static string Describe(PlayerState s)
        {
            var h = s.hunter;
                        // The Nen type is only shown once it's been revealed in play.
            string name = h != null && h.custom
                ? (h.NenRevealed ? $"{h.name} <color=#b9b3a6>({h.nenType})</color>" : h.name)
                : s.aura != null && s.aura.awakened ? "Gon <color=#b9b3a6>(Enhancer)</color>" : "Gon";
            string when = System.DateTime.TryParse(s.lastSavedUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out var t)
                ? t.ToLocalTime().ToString("d MMM, HH:mm") : "—";
            return $"{name}\n<size=12><color=#b9b3a6>Hunter Level {StatEffects.HunterLevel(s.hunterXp)} · {s.trainingSessions} sessions · {s.clearedEncounters.Count} camps cleared · saved {when}</color></size>";
        }
    }
}
