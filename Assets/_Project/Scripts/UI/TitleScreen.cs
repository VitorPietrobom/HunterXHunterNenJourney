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

        static Texture2D Shade()
        {
            var tex = new Texture2D(1, 64, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++)
            {
                float towardBottom = 1f - y / 63f; // texture row 0 is the bottom of the screen
                tex.SetPixel(0, y, new Color(0.01f, 0.02f, 0.04f, Mathf.Lerp(0.2f, 0.82f, towardBottom * towardBottom)));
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

            // The title block scales as one unit with the screen height.
            float k = Screen.height / 1080f;
            float cx = Screen.width * 0.5f;
            float top = Screen.height * 0.18f;
            var big = new GUIStyle(HudGui.Title) { fontSize = Mathf.RoundToInt(72 * k) };
            var bigGold = new GUIStyle(big);
            bigGold.normal.textColor = HudGui.Gold;
            HudGui.ShadowLabel(new Rect(cx - 500, top, 1000, 90 * k), "<b>HUNTER</b>", big);
            HudGui.ShadowLabel(new Rect(cx - 500, top + 82 * k, 1000, 90 * k), "<b>AWAKENING</b>", bigGold);
            float lineY = top + 186 * k;
            HudGui.Fill(new Rect(cx - 60, lineY, 120, 2), HudGui.Gold);
            HudGui.ShadowLabel(new Rect(cx - 300, lineY + 12, 600, 24), "Train your body. Pass the Hunter Exam. Earn your strength.", HudGui.Center);

            const float w = 300f;
            float y = Screen.height * 0.58f;
            bool hasSave = session.Progression.TrainingSessions > 0 || session.Progression.IsAuraAwakened;
            if (showSlots)
            {
                DrawSlots(cx, y);
            }
            else if (!confirmNewGame)
            {
                if (GUI.Button(new Rect(cx - w / 2, y, w, 46), hasSave ? "Continue" : "Begin your training", HudGui.PrimaryButton))
                {
                    if (FreshSave) BeginNewHunter();
                    else Dismiss();
                }
                y += 54f;
                if (hasSave && GUI.Button(new Rect(cx - w / 2, y, w, 40), "New game")) confirmNewGame = true;
                if (hasSave) y += 48f;
                if (GUI.Button(new Rect(cx - w / 2, y, w, 40), $"Hunters (save slot {SaveService.ActiveSlot} of {SaveService.Slots})"))
                {
                    showSlots = true;
                    PeekSlots();
                }
                y += 48f;
                if (GUI.Button(new Rect(cx - w / 2, y, w, 40), "Quit")) Application.Quit();
                y += 56f;
                GUI.Label(new Rect(cx - w / 2, y, w, 20), "<color=#9aa4b2>Press Enter to start · F1 shows the controls</color>", HudGui.Center);
            }
            else
            {
                var box = new Rect(cx - 190, y, 380, 104);
                HudGui.Panel(box);
                GUI.Label(new Rect(box.x + 16, box.y + 12, box.width - 32, 40),
                    $"Start over? Your Hunter's progress ({session.Progression.TrainingSessions} sessions) will be deleted.", HudGui.Wrap);
                if (GUI.Button(new Rect(box.x + 16, box.y + 58, 200, 32), "Yes, start over", HudGui.DangerButton))
                {
                    session.DeleteSaveAndRestart(); // reopens on "Who are you?"
                }
                if (GUI.Button(new Rect(box.x + 228, box.y + 58, 136, 32), "Cancel")) confirmNewGame = false;
            }
            GUI.Label(new Rect(16, Screen.height - 28, 400, 20), "<size=11><color=#9aa4b2>Prototype · a Hunter x Hunter fan project</color></size>", HudGui.Small);
            GUI.color = oldColor;
        }

        /// <summary>The three save slots: who is in each, and buttons to play, create or delete.</summary>
        void DrawSlots(float cx, float y)
        {
            const float w = 560f, rowH = 58f;
            var box = new Rect(cx - w / 2, y - 20f, w, 40f + SaveService.Slots * (rowH + 6f) + 48f);
            HudGui.Panel(box);
            GUI.Label(new Rect(box.x + 16, box.y + 10, w - 32, 24), "<b>Hunters</b>  <size=12><color=#9aa4b2>each slot is its own save</color></size>", HudGui.Label);
            float ry = box.y + 40f;
            for (int slot = 1; slot <= SaveService.Slots; slot++)
            {
                var row = new Rect(box.x + 12, ry, w - 24, rowH);
                HudGui.Card(row, slot == SaveService.ActiveSlot ? HudGui.Gold : (Color?)null);
                bool active = slot == SaveService.ActiveSlot;
                var state = active ? session.Progression.State : peeks[slot];
                bool empty = !SaveService.Started(state);
                string who = empty ? "<color=#9aa4b2>Empty</color>" : Describe(state);
                GUI.Label(new Rect(row.x + 14, row.y + 8, row.width - 230, rowH - 12), $"<b>Slot {slot}</b>   {who}", HudGui.Wrap);

                var b1 = new Rect(row.xMax - 210, row.y + 14, 110, 30);
                var b2 = new Rect(row.xMax - 94, row.y + 14, 84, 30);
                if (slot == SaveService.ActiveSlot)
                    GUI.Label(b1, "<color=#ffc552>playing</color>", HudGui.Center);
                else if (confirmDeleteSlot == slot)
                {
                    if (GUI.Button(b1, "Delete it", HudGui.DangerButton))
                    {
                        SaveService.ForSlot(slot).Delete();
                        confirmDeleteSlot = 0;
                        PeekSlots();
                    }
                    if (GUI.Button(b2, "Keep")) confirmDeleteSlot = 0;
                }
                else
                {
                    if (GUI.Button(b1, empty ? "Create" : "Play", HudGui.PrimaryButton)) session.SwitchSlot(slot);
                    if (!empty && GUI.Button(b2, "Delete")) confirmDeleteSlot = slot;
                }
                ry += rowH + 6f;
            }
            if (GUI.Button(new Rect(cx - 70, ry + 4, 140, 32), "Back"))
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
                ? (h.NenRevealed ? $"{h.name} <color=#9aa4b2>({h.nenType})</color>" : h.name)
                : s.aura != null && s.aura.awakened ? "Gon <color=#9aa4b2>(Enhancer)</color>" : "Gon";
            string when = System.DateTime.TryParse(s.lastSavedUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out var t)
                ? t.ToLocalTime().ToString("d MMM, HH:mm") : "—";
            return $"{name}\n<size=12><color=#9aa4b2>Hunter Level {StatEffects.HunterLevel(s.hunterXp)} · {s.trainingSessions} sessions · {s.clearedEncounters.Count} camps cleared · saved {when}</color></size>";
        }
    }
}
