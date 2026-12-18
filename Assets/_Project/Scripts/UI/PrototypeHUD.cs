using System.Collections.Generic;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Placeholder IMGUI HUD: vitals, fatigue, world labels, interaction prompt, notices and controls.
    /// Read-only: it never mutates progression.
    /// </summary>
    public class PrototypeHUD : MonoBehaviour
    {
        [SerializeField] PlayerContext player;
        [SerializeField] Camera worldCamera;
        [SerializeField] float labelRange = 60f;

        readonly ProgressionDashboard dashboard = new ProgressionDashboard();
        HatsuRuntime hatsu;
        readonly PauseMenu pauseMenu = new PauseMenu();
        bool pauseMenuOpen;
        float fpsTimer;
        int fpsFrames;
        float fps;
        float worstFrameMs;
        float worstInWindow;

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            fpsFrames++;
            fpsTimer += dt;
            worstInWindow = Mathf.Max(worstInWindow, dt * 1000f);
            if (fpsTimer < 0.5f) return;
            fps = fpsFrames / fpsTimer;
            worstFrameMs = worstInWindow;
            fpsFrames = 0;
            fpsTimer = 0f;
            worstInWindow = 0f;
        }

        // ------------------------------------------------------------------ Hurt vignette

        Texture2D vignette;
        float hurtFlash, lastHealth = -1f;

        /// <summary>Red closing in from the screen edges when you're hit (stronger for bigger hits), and a slow pulse
        /// while you're badly hurt.</summary>
        void DrawHurtVignette()
        {
            if (Event.current.type != EventType.Repaint) return;
            float hp = player.Health.Current;
            if (lastHealth >= 0f && hp < lastHealth - 0.01f)
                hurtFlash = Mathf.Clamp01(hurtFlash + 0.45f + (lastHealth - hp) / Mathf.Max(1f, player.Health.Max) * 3f);
            lastHealth = hp;
            hurtFlash = Mathf.Max(0f, hurtFlash - Time.unscaledDeltaTime * 2.2f);
            float low = player.Health.Fraction < 0.3f && !player.Combat.IsDefeated
                ? (0.3f - player.Health.Fraction) / 0.3f * (0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 5f)) * 0.6f : 0f;
            float a = Mathf.Max(hurtFlash * 0.75f, low);
            if (a <= 0.01f) return;
            if (vignette == null) vignette = MakeVignette();
            var old = GUI.color;
            GUI.color = new Color(0.85f, 0.05f, 0.03f, a);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), vignette, ScaleMode.StretchToFill);
            GUI.color = old;
        }

        /// <summary>Right after a parry or a perfect dodge: strike now.</summary>
        void DrawCounterPrompt()
        {
            if (!player.Combat.CounterReady || player.Combat.IsAttacking) return;
            // The identity's big moment word: aura-gold Spectral SC with a glow, and the key under it.
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 18f);
            var style = new GUIStyle(HudGui.Display) { fontSize = 46, normal = { textColor = HudGui.Aura } };
            var r = new Rect(Screen.width / 2f - 220f, Screen.height * 0.40f, 440f, 60f);
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, pulse);
            HudGui.GlowAround(new Rect(r.center.x - 90f, r.center.y - 10f, 180f, 20f), new Color(HudGui.Aura.r, HudGui.Aura.g, HudGui.Aura.b, 0.18f), 26f);
            HudGui.ShadowLabel(r, HudGui.Track("Counter"), style);
            HudGui.ShadowLabel(new Rect(r.x, r.yMax + 2f, r.width, 18f), "STRIKE NOW · LMB", new GUIStyle(HudGui.MonoCenter) { normal = { textColor = HudGui.Bone } });
            GUI.color = old;
        }

        static Texture2D MakeVignette()
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.414f;
                    float alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, d));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            tex.Apply();
            return tex;
        }

        void OnGUI()
        {
            var session = GameSession.Instance;
            if (session == null || player == null || session.TitleOpen) return;
            if (worldCamera == null) worldCamera = Camera.main;
            if (hatsu == null) hatsu = player.GetComponent<HatsuRuntime>();
            HudGui.Use();

            if (session.DashboardOpen)
            {
                dashboard.Draw(session);
                return;
            }

            // Paused: only the menu. The HUD under the veil showed through and its corners collided with the menu's.
            if (session.Paused)
            {
                if (!pauseMenuOpen) pauseMenu.Open(); // re-read settings each time the menu opens
                pauseMenuOpen = true;
                pauseMenu.Draw(session);
                return;
            }
            pauseMenuOpen = false;

            // World names are drawn first, under the panels: they skip the panels' places from the last repaint.
            if (Event.current.type == EventType.Repaint)
            {
                panelsLastFrame.Clear();
                panelsLastFrame.AddRange(HudGui.PanelsDrawn);
                HudGui.PanelsDrawn.Clear();
            }
            DrawHurtVignette();
            DrawCounterPrompt();
            DrawWorldLabels();
            DrawBossBar();
            DrawCompass(session);
            DrawVitals(session);
            DrawObjective(session);
            DrawChant();
            DrawHatsu();
            if (!DialogueBox.IsOpen)
            {
                if (Shop.Current == null) DrawPrompt(); // the open stall already says who you're talking to
                DrawNotices(session);
            }
            if (session.ShowHelp) DrawHelp(session.Progression);
            if (GameSettings.ShowFps) DrawFrameRate();
        }

        /// <summary>The goal under the vitals: clear the ant camps, then take the castle, with the way to the next one.</summary>
        void DrawObjective(GameSession session)
        {
            if (Encounter.All.Count == 0 || !Quests.AntsAwake(session.Progression)) return; // the woods are quiet until the rumour
            Encounter boss = null, nearest = null;
            float nearestDistance = float.MaxValue;
            foreach (var e in Encounter.All)
            {
                if (e.IsBoss) boss = e;
                else if (!e.Cleared)
                {
                    float d = Vector3.Distance(player.transform.position, e.transform.position);
                    if (d < nearestDistance)
                    {
                        nearestDistance = d;
                        nearest = e;
                    }
                }
            }
            int total = Encounter.SquadCount(), left = Encounter.SquadsLeft();
            string goal, detail;
            Encounter target;
            if (left > 0)
            {
                goal = $"Clear the chimera ant camps  <color=#d9a45b>{total - left}/{total}</color>";
                detail = !Quests.NenKnown(session.Progression)
                    ? "They lurk in the woods — too strong for an untrained body. Keep training."
                    : !session.Progression.IsAuraAwakened
                    ? "They lurk in the woods — too strong for an untrained body. Train and awaken your aura first."
                    : left == total ? "They lurk in the woods. Pull them one at a time; Zetsu lets you sneak up for an ambush."
                    : "They lurk in the woods. Each camp is tougher than the last — train between hunts.";
                target = nearest;
            }
            else if (boss != null && !boss.Cleared)
            {
                goal = "Storm the castle and defeat <color=#b98cff>Meruem</color>";
                detail = "The seal is broken. The castle lies to the north.";
                target = boss;
            }
            else
            {
                int wins = session.Progression.State.kingDefeats;
                goal = boss != null && boss.RematchLevel > 0
                    ? $"Defeat the returned King  <color=#b98cff>★{boss.RematchLevel}</color>"
                    : $"<color=#9fd49f>The King has fallen</color>{(wins > 1 ? $"  <color=#b9b3a6>×{wins}</color>" : "")}";
                detail = boss != null && boss.RematchLevel > 0
                    ? "He waits on his throne, stronger than before."
                    : "Keep training — Killua (Godspeed) waits at the arena, and the King can be called back at the castle gate, stronger each time.";
                target = boss != null && boss.RematchLevel > 0 ? boss : null;
            }
            if (target != null && !target.Engaged)
            {
                Vector3 to = target.transform.position - player.transform.position;
                to.y = 0f;
                string[] names = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
                float bearing = (Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg + 360f + 22.5f) % 360f;
                detail += $"  <color=#b9b3a6>({to.magnitude:0} m {names[(int)(bearing / 45f) % 8]})</color>";
            }
            RightPanel("The hunt", goal, detail, false);
        }

        // ------------------------------------------------------------------ Right column (status, tracked quest, hunt)

        const float RightWidth = 290f, EdgeMargin = 24f;
        float rightY;

        /// <summary>
        /// A stone panel with a bronze lintel in the right column: a small-caps eyebrow, a semibold title and a quiet
        /// line under it. Stacks downward from the last one.
        /// </summary>
        void RightPanel(string eyebrow, string title, string detail, bool diamond)
        {
            float x = Screen.width - EdgeMargin - RightWidth, w = RightWidth - 32f;
            var titleStyle = new GUIStyle(HudGui.Strong) { wordWrap = true, fontSize = 16 };
            var detailStyle = new GUIStyle(HudGui.Wrap) { normal = { textColor = HudGui.Ash } };
            float titleH = titleStyle.CalcHeight(new GUIContent(title), w);
            float detailH = string.IsNullOrEmpty(detail) ? 0f : detailStyle.CalcHeight(new GUIContent(detail), w);
            float h = 16f + 18f + 6f + titleH + (detailH > 0f ? 4f + detailH : 0f) + 14f;
            var r = new Rect(x, rightY, RightWidth, h);
            HudGui.Panel(r, HudGui.Bronze);
            float tx = r.x + 16f;
            if (diamond)
            {
                HudGui.Diamond(new Rect(tx, r.y + 19f, 12f, 12f), HudGui.Bronze);
                tx += 18f;
            }
            GUI.Label(new Rect(tx, r.y + 15f, w, 18f), HudGui.Track(eyebrow.ToUpperInvariant()), HudGui.Section);
            GUI.Label(new Rect(r.x + 16f, r.y + 40f, w, titleH), title, titleStyle);
            if (detailH > 0f) GUI.Label(new Rect(r.x + 16f, r.y + 44f + titleH, w, detailH), detail, detailStyle);
            rightY = r.yMax + 10f;
        }

        /// <summary>The strip at the top right: where you are, the time of day and your Jenny.</summary>
        void DrawStatusStrip(ProgressionService p)
        {
            string place = PlaceName(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            var placeStyle = new GUIStyle(HudGui.Header) { fontSize = 16, alignment = TextAnchor.MiddleLeft };
            var mono = new GUIStyle(HudGui.Mono) { fontSize = 13, alignment = TextAnchor.MiddleLeft, normal = { textColor = HudGui.Bone } };
            var jenny = new GUIStyle(mono) { font = HudGui.MonoBoldFont, normal = { textColor = HudGui.Aura } };
            string clock = DayNight.Active ? DayNight.Clock : null;
            string money = $"{p.State.jenny:N0} J";
            float placeW = placeStyle.CalcSize(new GUIContent(HudGui.Track(place))).x;
            float clockW = clock != null ? mono.CalcSize(new GUIContent(clock)).x + 22f : 0f;
            float moneyW = jenny.CalcSize(new GUIContent(money)).x;
            float w = 16f + placeW + 16f + 1f + 16f + clockW + moneyW + 16f;
            var r = new Rect(Screen.width - EdgeMargin - w, rightY, w, 40f);
            HudGui.Panel(r);
            float x = r.x + 16f;
            GUI.Label(new Rect(x, r.y, placeW + 4f, r.height), HudGui.Track(place), placeStyle);
            x += placeW + 16f;
            HudGui.Fill(new Rect(x, r.y + 10f, 1f, r.height - 20f), HudGui.Granite);
            x += 17f;
            if (clock != null)
            {
                HudGui.Diamond(new Rect(x, r.y + 15f, 10f, 10f), HudGui.Aura, filled: false);
                GUI.Label(new Rect(x + 16f, r.y, clockW, r.height), clock, mono);
                x += clockW;
            }
            GUI.Label(new Rect(x, r.y, moneyW + 4f, r.height), money, jenny);
            rightY = r.yMax + 10f;
        }

        static string PlaceName(string scene) => scene switch
        {
            "Hometown" => "Whale Cove",
            "TheWoods" => "The Woods",
            "ExamSite" => "Hunter Exam",
            _ => System.Text.RegularExpressions.Regex.Replace(scene ?? "", "(?<=[a-z])(?=[A-Z])", " ")
        };

        void DrawFrameRate()
        {
            float target = GameSettings.VSync || GameSettings.FrameRateCap < 0
                ? Mathf.Max(60f, (float)Screen.currentResolution.refreshRateRatio.value)
                : GameSettings.FrameRateCap;
            string color = fps >= target * 0.95f ? HudGui.GoodHex : fps >= target * 0.6f ? HudGui.AuraHex : HudGui.BadHex;
            var r = new Rect(EdgeMargin, Screen.height - 36f, 250f, 24f);
            HudGui.Panel(r);
            GUI.Label(new Rect(r.x + 10, r.y, r.width - 20, r.height),
                $"<color={color}>{fps:0} FPS</color> / {target:0} · worst {worstFrameMs:0.0} ms", new GUIStyle(HudGui.Mono) { alignment = TextAnchor.MiddleLeft });
        }

        /// <summary>
        /// Top left: the Hunter's crest (a crimson banner with the Hunter Level) and the Hunter panel beside it — health,
        /// stamina and aura as labelled meters, the Nen chips, Hunter XP and the body's condition. Top right: where you
        /// are, the clock and Jenny, and the tracked quest.
        /// </summary>
        void DrawVitals(GameSession session)
        {
            var p = session.Progression;
            var f = p.Fatigue;
            var a = player.Aura;

            // The crest hangs from the top edge.
            const float crestW = 58f;
            HudGui.Crest(new Rect(EdgeMargin, 0f, crestW, 150f), p.HunterLevel.ToString());

            const float w = 300f, pad = 18f;
            float x0 = EdgeMargin + crestW, y0 = 20f, inner = w - pad * 2f;
            bool awakened = p.IsAuraAwakened;
            string keys = "";
            if (a.CanKo || a.KoUnlocked) keys += $"<color={HudGui.BronzeHex}>F</color> Ko  ";
            if (a.JajankenUnlocked) keys += $"<color={HudGui.BronzeHex}>V</color> {(p.IsCustomHunter ? p.Hunter.hatsuName : "Rock")}  ";
            string strain = p.GetStrain(BodyArea.Upper) > 0.5f || p.GetStrain(BodyArea.Lower) > 0.5f
                ? $"<color={HudGui.EmberHex}>STRAIN {p.GetStrain(BodyArea.Upper):0}/{p.GetStrain(BodyArea.Lower):0}</color>  " : "";
            string hints = $"{keys}{strain}<color={HudGui.BronzeHex}>J</color> Quests  <color={HudGui.BronzeHex}>TAB</color> Journal  <color={HudGui.BronzeHex}>F1</color> Keys{HealChip(p)}";
            hints = hints.Replace("</color> ", "</color>\u00A0"); // a key and its word never part across lines
            var hintStyle = new GUIStyle(HudGui.Mono) { fontSize = 12, wordWrap = true, normal = { textColor = HudGui.Ash } };
            float hintH = hintStyle.CalcHeight(new GUIContent(hints), w - pad * 2f);
            // The fatigue meters only take room once there's some fatigue to show.
            bool tired = f.Overall >= 1f;
            // No Hunter XP bar until there is some to show (the first quest step or fight).
            bool fought = p.HunterXp > 0f;
            float height = 14f + 38f + 30f + 30f + (awakened ? 32f + 28f : 0f) + (fought ? 30f : 0f) + (tired ? 30f : 0f) + hintH + 14f;
            var panel = new Rect(x0, y0, w, height);
            HudGui.Panel(panel);
            float x = x0 + pad, y = y0 + 14f;

            // Name, and the Nen type once it's known.
            string type = p.IsCustomHunter && p.KnowsInsight(WaterDivination.EnhancerInsight) ? p.Hunter.nenType.ToString() : "Hunter";
            // The name keeps clear of the type on the right (a long name ran under it).
            var typeStyle = new GUIStyle(HudGui.Small) { alignment = TextAnchor.UpperRight, wordWrap = false };
            float typeW = typeStyle.CalcSize(new GUIContent(type)).x;
            FitLabel(new Rect(x, y, inner - typeW - 10f, 26f), p.Hunter.name, HudGui.Header, track: true);
            GUI.Label(new Rect(x, y + 3f, inner, 22f), type, typeStyle);
            y += 38f;

            HudGui.Meter(new Rect(x, y, inner, 22f), "HEALTH", $"{player.Health.Current:0} / {player.Health.Max:0}", player.Health.Fraction, HudGui.Blood);
            y += 30f;
            bool exhausted = player.Vitals.IsExhausted;
            HudGui.Meter(new Rect(x, y, inner, 22f), exhausted ? "STAMINA · EXHAUSTED" : "STAMINA", HudGui.Pct(player.Vitals.Fraction),
                player.Vitals.Fraction, exhausted ? HudGui.Ember : HudGui.Mist, exhausted ? HudGui.Ember : (Color?)null);
            y += 30f;
            if (awakened)
            {
                // No passive regeneration: say how it comes back when it's low or returning.
                float auraFill = a.Current / Mathf.Max(1f, a.Capacity);
                string note = a.ZetsuRecovering ? " · RECOVERING" : auraFill < 0.25f ? " · REST TO REFILL" : "";
                // The output (mouse wheel) is the bone mark on the bar.
                HudGui.Meter(new Rect(x, y, inner, 22f), $"AURA · OUTPUT {a.Output * 100f:0}%{(note.Length > 0 ? note : " (WHEEL)")}", $"{a.Current:0} / {a.Capacity:0}",
                    auraFill, HudGui.Aura, HudGui.Aura, a.Output);
                y += 32f;

                // A chip per technique with the key that toggles it: filled while it's up, outlined while it's down.
                float cx = x;
                void Chip(string name, bool known, bool on)
                {
                    if (!known) return;
                    cx += (on ? HudGui.Chip(new Vector2(cx, y), name, HudGui.Aura) : HudGui.ChipOutline(new Vector2(cx, y), name, HudGui.Edge)) + 4f;
                }
                Chip("T TEN", true, a.TenActive);
                Chip(a.RenBroken ? "R REN BROKEN" : "R REN", true, a.RenActive);
                Chip("Z ZETSU", a.ZetsuUnlocked, a.ZetsuActive);
                Chip("G GYO", a.GyoUnlocked, a.GyoActive);
                Chip("KEN", a.KenUnlocked, a.KenActive); // Ten and Ren together
                y += 28f;
            }

            // Hunter Level: experience from beaten opponents.
            if (fought)
            {
                var (into, needed) = StatEffects.LevelProgress(p.HunterXp);
                HudGui.Meter(new Rect(x, y, inner, 22f), $"HUNTER XP · LV {p.HunterLevel}", $"{into:0} / {needed:0}", (float)(into / needed), HudGui.Bronze);
                y += 30f;
            }

            // Fatigue, once you've tired yourself: one meter (a bench clears most of it, sleep the rest).
            if (tired)
            {
                HudGui.Meter(new Rect(x, y, inner, 22f), f.Overall >= 60f ? "FATIGUE · REST ON A BENCH" : "FATIGUE", $"{f.Overall:0}", f.Overall / 100f, HudGui.Ember);
                y += 30f;
            }

            GUI.Label(new Rect(x, y, inner, hintH), hints, hintStyle);

            // Right column: status strip, then the tracked quest (or the next goal), so a player always knows what to aim for.
            rightY = EdgeMargin;
            DrawStatusStrip(p);
            var tracked = QuestTracker.Tracked(p, out var entry);
            if (tracked != null)
                RightPanel(tracked.Value.main ? "Tracked · Main" : "Tracked", tracked.Value.title, tracked.Value.steps[entry.step].text(p), true);
            else
                RightPanel("Next goal", NextGoal(p), null, false);
        }


        public static string NextGoal(ProgressionService p)
        {
            if (!Quests.NenKnown(p))
                return p.TrainingSessions < 3
                    ? $"Condition your body: complete training sessions ({p.TrainingSessions}/3) at the Lift Rack, Sprint Course or Precision Pads."
                    : "Keep training your body, and test yourself at the arena post.";
            if (!p.IsAuraAwakened)
                return p.TrainingSessions < 3
                    ? $"Condition your body: complete training sessions ({p.TrainingSessions}/3) at the Lift Rack, Sprint Course or Precision Pads."
                    : "Meditate at the Meditation Stone in the Nen grounds, west of the gym, to awaken your aura." + Opening.NenGroundsBearing;
            if (!p.KnowsInsight(WaterDivination.EnhancerInsight))
                return "Learn your Nen type: Water Divination, the glass beside the Meditation Stone in the Nen grounds. Press E, then hold Ren (R)." + Opening.NenGroundsBearing;
            if (p.BestSparringTime("rival") <= 0f)
                return "Beat the Sparring Rival: dodge or parry the red wind-up, then punish the yellow opening.";
            bool ken = p.KnowsInsight(AuraController.KenInsight);
            if (!ken)
                return $"Fight with Ten (T) and Ren (R) up — Ken unlocks at 25 mastery each (Ten {p.GetMastery(TechniqueId.Ten):0}, Ren {p.GetMastery(TechniqueId.Ren):0}).";
            if (p.BestSparringTime("veteran") <= 0f)
                return "Beat the Veteran Hunter — choose it at the arena post with ] .";
            if (!p.KnowsInsight(AuraController.KoInsight))
                return $"Learn Ko: Ren mastery 40 and Max Output 18 from the Ren Circle (Ren {p.GetMastery(TechniqueId.Ren):0}, Max Output {p.GetAttribute(AttributeId.MaxOutput):0.0}).";
            if (!p.KnowsInsight(AuraController.JajankenInsight))
                return $"Learn {(p.IsCustomHunter ? "your Hatsu, " + p.Hunter.hatsuName : "Jajanken")}: Ren mastery 50 (Ren {p.GetMastery(TechniqueId.Ren):0}) — keep fighting with Ren up and training at the Ren Circle."
                       + (p.IsCustomHunter ? " (Try it already: Tab → Hatsu → Practice.)" : "");
            if (p.BestSparringTime("elite") <= 0f)
                return "Beat Killua (Godspeed), the arena's strongest sparring partner.";
            int left = 0;
            foreach (var b in Breakthroughs.All)
                if (!p.HasBreakthrough(b.id)) left++;
            return left > 0
                ? $"Hunt the remaining breakthroughs (Tab → Breakthroughs): {left} left."
                : "You've conquered the sandbox. Keep pushing — no attribute has a cap.";
        }

        /// <summary>A created Hunter's Hatsu: a chip per ability (V, 1, 2, 3) with its cooldown, the charge bar, the shield.</summary>
        void DrawHatsu()
        {
            if (hatsu == null || !hatsu.Usable) return;
            var color = GameSession.Instance.Progression.Hunter.auraColor;
            const float w = 320f, h = 24f;
            var r = new Rect((Screen.width - w) / 2f, Screen.height * 0.72f, w, h);
            if (hatsu.IsCharging)
            {
                var a = hatsu.ChargingAbility;
                HudGui.Panel(new Rect(r.x - 8f, r.y - 8f, w + 16f, h + 16f));
                HudGui.Bar(r, hatsu.Charge, color, $"{a.name.ToUpperInvariant()} · RELEASE TO UNLEASH");
                return;
            }

            // The ability slots, bottom right: V is the large diamond, 1-3 square stones beside it, each with its
            // icon (drawn by the Hatsu's script) and its name underneath.
            const float slot = 58f, gap = 22f, diamond = 70f;
            int count = 0;
            for (int i = 1; i < 4; i++) if (hatsu.Slot(i) != null) count++;
            float right = Screen.width - EdgeMargin;
            float y = Screen.height - EdgeMargin - 20f - slot;
            string hex = ColorUtility.ToHtmlStringRGB(color);
            var caption = new GUIStyle(HudGui.MonoCenter) { normal = { textColor = HudGui.Ash } };
            float x = right - count * (slot + gap);
            for (int i = 1; i < 4; i++)
            {
                var a = hatsu.Slot(i);
                if (a == null) continue;
                var sr = new Rect(x, y, slot, slot);
                bool unlocked = hatsu.SlotUnlocked(i);
                float cd = a.CooldownRemaining;
                bool affordable = player.Aura.Current >= hatsu.CostOf(a);
                bool ready = unlocked && cd <= 0f && affordable;
                HudGui.Panel(sr);
                HudGui.Outline(sr, ready ? HudGui.Bronze : !unlocked ? HudGui.Granite : !affordable ? HudGui.Ember : HudGui.Edge);
                var art = Icon(a, color);
                var ink = ready ? Color.white : new Color(0.45f, 0.45f, 0.45f, unlocked ? 0.9f : 0.45f);
                if (art != null) DrawTinted(new Rect(sr.x + 10f, sr.y + 8f, slot - 20f, slot - 20f), art, ink);
                else GUI.Label(sr, Initial(a.name), new GUIStyle(HudGui.Display) { fontSize = 24, normal = { textColor = ready ? HudGui.Bone : HudGui.Edge } });
                // Recharging: the stone darkens from the top, with the seconds left.
                if (cd > 0f && unlocked)
                {
                    HudGui.Fill(new Rect(sr.x + 1f, sr.y + 1f, slot - 2f, (slot - 2f) * Mathf.Clamp01(cd / Mathf.Max(0.1f, a.cooldown))), new Color(0f, 0f, 0f, 0.55f));
                    HudGui.ShadowLabel(sr, $"{cd:0.0}", new GUIStyle(HudGui.MonoCenter) { fontSize = 15, font = HudGui.MonoBoldFont, normal = { textColor = HudGui.Bone } });
                }
                // The key, top left; the cost (or what's missing), bottom right.
                GUI.Label(new Rect(sr.x + 4f, sr.y + 2f, 16f, 14f), i.ToString(), new GUIStyle(HudGui.Mono) { fontSize = 11, font = HudGui.MonoBoldFont, normal = { textColor = HudGui.Aura } });
                string state = !unlocked ? $"M{HatsuRuntime.RequiredMastery(i):0}" : $"{hatsu.CostOf(a):0}";
                GUI.Label(new Rect(sr.x, sr.yMax - 15f, slot - 4f, 14f), state,
                    new GUIStyle(HudGui.Mono) { fontSize = 10, alignment = TextAnchor.LowerRight, normal = { textColor = !affordable && unlocked ? HudGui.Ember : HudGui.Ash } });
                FitLabel(new Rect(sr.x - gap * 0.5f + 1f, sr.yMax + 4f, slot + gap - 2f, 16f), a.name.ToUpperInvariant(), caption);
                x += slot + gap;
            }
            // V: the Hatsu itself, a bronze diamond that glows when it can fire.
            var v = hatsu.Slot(0);
            if (v != null)
            {
                float cd = v.CooldownRemaining;
                bool ready = cd <= 0f && player.Aura.Current >= hatsu.CostOf(v);
                var c = new Rect(right - count * (slot + gap) - gap - diamond, y + slot * 0.5f - diamond * 0.5f, diamond, diamond);
                if (ready) HudGui.GlowAround(new Rect(c.x + 14f, c.y + 14f, c.width - 28f, c.height - 28f), new Color(HudGui.Aura.r, HudGui.Aura.g, HudGui.Aura.b, 0.35f), 16f);
                HudGui.Diamond(c, ready ? HudGui.Bronze : HudGui.Edge);
                HudGui.Diamond(new Rect(c.x + 2.5f, c.y + 2.5f, c.width - 5f, c.height - 5f), HudGui.Deep);
                var art = Icon(v, color);
                if (art != null) DrawTinted(new Rect(c.center.x - 19f, c.center.y - 19f, 38f, 38f), art, ready ? Color.white : new Color(0.45f, 0.45f, 0.45f, 0.9f));
                if (cd > 0f || art == null)
                    HudGui.ShadowLabel(c, cd > 0f ? $"{cd:0}s" : "V", new GUIStyle(HudGui.Display) { fontSize = 20, normal = { textColor = ready ? HudGui.Aura : HudGui.Bone } });
                // Under the diamond, no wider than its own column (a long name ran into the techniques' names);
                // with no techniques beside it, it may run further left.
                var vStyle = new GUIStyle(HudGui.MonoCenter) { font = HudGui.MonoBoldFont, normal = { textColor = HudGui.Bone } };
                float vw = count > 0 ? diamond + gap - 2f : 200f;
                var vr = new Rect(count > 0 ? c.center.x - vw * 0.5f : Mathf.Min(c.center.x - vw * 0.5f, Screen.width - EdgeMargin * 0.5f - vw), y + slot + 4f, vw, 16f);
                if (count == 0) vStyle.alignment = TextAnchor.MiddleRight;
                FitLabel(vr, $"V · {v.name.ToUpperInvariant()}", vStyle);
            }
            float cx = Screen.width * 0.5f;
            if (HatsuPractice.Current != null)
                HudGui.ShadowLabel(new Rect(cx - 130f, Screen.height - 46f, 260f, 18f), $"PRACTICE · {HatsuPractice.Current.Remaining:0}S LEFT", HudGui.MonoCenter);
            if (hatsu.Shield > 0f)
                HudGui.ShadowLabel(new Rect(right - 260f, y - 30f, 260f, 20f), $"<color=#{hex}>SHIELD {hatsu.Shield:0}</color>", new GUIStyle(HudGui.MonoRight) { fontSize = 12 });
            DrawGauges(y - (hatsu.Shield > 0f ? 40f : 16f));
        }

        static GUIStyle gaugeLabel;
        static GUIStyle GaugeLabel => gaugeLabel ??= new GUIStyle(HudGui.Mono) { alignment = TextAnchor.MiddleLeft, richText = true };

        /// <summary>The Hatsu's own gauges (nen.hud), stacked upward from <paramref name="bottom"/>, centred.</summary>
        void DrawGauges(float bottom)
        {
            var list = hatsu.Gauges;
            const float w = 260f, h = 20f, gap = 6f;
            float x = Screen.width - EdgeMargin - w, y = bottom - h;
            for (int i = list.Count - 1; i >= 0; i--, y -= h + gap)
            {
                var g = list[i];
                var r = new Rect(x, y, w, h);
                string hex = ColorUtility.ToHtmlStringRGB(g.color);
                if (g.style == "bar" && g.max > 0f)
                {
                    HudGui.Bar(r, Mathf.Clamp01(g.value / g.max), g.color, $"{g.label}  {g.value:0.#} / {g.max:0.#}");
                    continue;
                }
                if (g.style == "pips" && g.max > 0f)
                {
                    int pips = Mathf.Clamp(Mathf.RoundToInt(g.max), 1, 10);
                    HudGui.Panel(r);
                    GUI.Label(new Rect(r.x + 8f, r.y, 110f, h), $"<color=#{hex}>{g.label.ToUpperInvariant()}</color>", GaugeLabel);
                    float pw = Mathf.Min(14f, (w - 124f - (pips - 1) * 3f) / pips);
                    for (int k = 0; k < pips; k++)
                    {
                        var pip = new Rect(r.x + 118f + k * (pw + 3f), r.y + 4f, pw, h - 8f);
                        HudGui.Fill(pip, k < Mathf.RoundToInt(g.value) ? g.color : HudGui.Granite);
                    }
                    continue;
                }
                HudGui.Panel(r);
                string shown = g.text ?? $"{g.value:0.#}";
                GUI.Label(r, $"<color=#{hex}>{g.label.ToUpperInvariant()}</color>  {shown}", HudGui.MonoCenter);
            }
        }

        /// <summary>An ability's icon in the Hunter's aura colour (null when it has none).</summary>
        static Texture2D Icon(HatsuRuntime.Ability a, Color aura) => a?.icon == null ? null : HatsuIcon.Render(a.icon, aura);

        static void DrawTinted(Rect r, Texture tex, Color tint)
        {
            var old = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit, true);
            GUI.color = old;
        }

        static string Initial(string name) => string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1).ToUpperInvariant();

        /// <summary>A label shortened with "…" until it fits its rect (names under the ability slots).</summary>
        static void FitLabel(Rect r, string text, GUIStyle style, bool track = false)
        {
            var content = new GUIContent(track ? HudGui.Track(text) : text);
            while (text.Length > 3 && style.CalcSize(content).x > r.width)
            {
                text = text.Substring(0, text.Length - 2).TrimEnd() + "…";
                content.text = track ? HudGui.Track(text) : text;
            }
            GUI.Label(r, content, style);
        }

        static string Short(string name) => name.Length > 14 ? name.Substring(0, 13) + "…" : name;

        /// <summary>Jajanken: the chant's progress, centred low on screen while it builds.</summary>
        void DrawChant()
        {
            var c = player.Combat;
            if (!c.IsChargingRock) return;
            const float w = 320f, h = 24f;
            var r = new Rect((Screen.width - w) / 2f, Screen.height * 0.72f, w, h);
            float charge = c.RockCharge;
            string stage = charge >= 1f ? "GUU — release!" : charge >= 2f / 3f ? "Ken…" : charge >= StatEffects.JajankenMinCharge ? "Jan…" : "Saisho wa guu!";
            HudGui.Panel(new Rect(r.x - 8f, r.y - 8f, w + 16f, h + 16f));
            HudGui.Bar(r, charge, charge >= 1f ? HudGui.Aura : HudGui.Ember, $"JAJANKEN · {stage.ToUpperInvariant()}");
            string hands = $"<color={HudGui.BronzeHex}>RELEASE V</color> ROCK";
            if (c.PaperUnlocked) hands += $"   <color={HudGui.BronzeHex}>RMB</color> PAPER";
            if (c.ScissorsUnlocked) hands += $"   <color={HudGui.BronzeHex}>LMB</color> SCISSORS";
            HudGui.ShadowLabel(new Rect(r.x - 60f, r.yMax + 10f, w + 120f, 20f), hands, new GUIStyle(HudGui.MonoCenter) { normal = { textColor = HudGui.Bone } });
        }

        /// <summary>A boss in the fight: its name, a wide health bar with its phase marks, and what phase it's in.</summary>
        // ------------------------------------------------------------------ compass

        float compassCheck;
        bool compassHasTarget;
        Vector3 compassTarget;

        /// <summary>
        /// A strip at the top of the screen: the headings ahead of the camera (N, NE, E...) and a diamond where the
        /// tracked quest's next step is, with its distance. Gives way to a boss's health bar.
        /// </summary>
        void DrawCompass(GameSession session)
        {
            if (worldCamera == null || session.Player == null) return;
            foreach (var e in EnemyController.All)
                if (e.IsBoss && e.IsActive) return;
            if (Time.unscaledTime >= compassCheck)
            {
                compassCheck = Time.unscaledTime + 0.5f;
                compassHasTarget = QuestTargets.Tracked(session.Progression, out compassTarget, out _);
            }

            const float w = 520f, h = 30f, span = 180f; // degrees shown across the strip
            var r = new Rect((Screen.width - w) / 2f, 14f, w, h);
            HudGui.Fill(r, new Color(HudGui.Night.r, HudGui.Night.g, HudGui.Night.b, 0.72f));
            HudGui.Fill(new Rect(r.x, r.yMax - 1f, w, 1f), new Color(HudGui.Edge.r, HudGui.Edge.g, HudGui.Edge.b, 0.8f));
            float yaw = worldCamera.transform.eulerAngles.y;
            float X(float heading) => r.center.x + Mathf.DeltaAngle(yaw, heading) / span * w;

            var major = new GUIStyle(HudGui.MonoCenter) { fontSize = 14, font = HudGui.MonoBoldFont, normal = { textColor = HudGui.Bone } };
            var minor = new GUIStyle(HudGui.MonoCenter) { fontSize = 11, normal = { textColor = HudGui.Ash } };
            string[] names = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
            for (int i = 0; i < 24; i++)
            {
                float heading = i * 15f;
                float dx = Mathf.DeltaAngle(yaw, heading);
                if (Mathf.Abs(dx) > span / 2f - 6f) continue;
                float x = X(heading);
                if (i % 3 == 0)
                {
                    bool cardinal = i % 6 == 0;
                    GUI.Label(new Rect(x - 20f, r.y, 40f, h), names[i / 3], cardinal ? major : minor);
                }
                else
                    HudGui.Fill(new Rect(x - 0.5f, r.yMax - 7f, 1f, 5f), HudGui.Edge);
            }
            // Where the camera looks.
            HudGui.Fill(new Rect(r.center.x - 0.5f, r.y - 3f, 1f, 5f), HudGui.Bronze);

            if (!compassHasTarget) return;
            Vector3 to = compassTarget - session.Player.transform.position;
            to.y = 0f;
            float distance = to.magnitude;
            float bearing = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            float off = Mathf.DeltaAngle(yaw, bearing);
            // Off the strip: pinned to its edge, pointing the way to turn.
            float mx = Mathf.Clamp(X(bearing), r.x + 10f, r.xMax - 10f);
            bool pinned = Mathf.Abs(off) > span / 2f - 6f;
            HudGui.Diamond(new Rect(mx - 7f, r.y + h / 2f - 7f, 14f, 14f), HudGui.Aura, filled: !pinned);
            string dist = distance < 6f ? "here" : $"{distance:0} m";
            if (pinned) dist = off < 0f ? "◂ " + dist : dist + " ▸";
            var distStyle = new GUIStyle(HudGui.MonoCenter) { fontSize = 12, font = HudGui.MonoBoldFont, normal = { textColor = HudGui.Aura } };
            HudGui.ShadowLabel(new Rect(mx - 50f, r.yMax + 2f, 100f, 18f), dist, distStyle);
        }

        void DrawBossBar()
        {
            EnemyController boss = null;
            foreach (var e in EnemyController.All)
                if (e.IsBoss && e.IsActive) { boss = e; break; }
            if (boss == null) return;
            // The name between bronze rules, a thin blood bar, and the phase in mono under it.
            float w = Mathf.Min(480f, Screen.width - 80f), h = 10f;
            var r = new Rect((Screen.width - w) / 2f, 64f, w, h);
            var nameStyle = new GUIStyle(HudGui.Header) { fontSize = 24, alignment = TextAnchor.MiddleCenter };
            HudGui.RuledTitle(new Rect(r.x, 22f, w, 36f), HudGui.Track(boss.DisplayName), nameStyle);
            var color = boss.Phase >= 3 ? HudGui.Ember : boss.Phase == 2 ? new Color(0.62f, 0.4f, 0.85f) : HudGui.Blood;
            HudGui.Bar(r, boss.Health.Fraction, color, null);
            // Where the phases turn.
            foreach (float mark in new[] { 0.6f, 0.25f })
                HudGui.Fill(new Rect(r.x + w * mark - 1f, r.y - 3f, 2f, h + 6f), HudGui.Bone);
            string phase = boss.Phase >= 3 ? "ALL OUT" : boss.Phase == 2 ? "AURA ERUPTED" : $"{Mathf.CeilToInt(boss.Health.Fraction * 100f)}%";
            HudGui.ShadowLabel(new Rect(r.x, r.yMax + 6f, w, 18f), phase, new GUIStyle(HudGui.MonoCenter) { normal = { textColor = HudGui.Aura } });
        }

        readonly List<Rect> panelsLastFrame = new List<Rect>();

        /// <summary>A place name there would be cut by the screen's edge or hidden under a HUD panel.</summary>
        bool LabelBlocked(Vector3 screenPoint, string text)
        {
            float w = Mathf.Min(220f, HudGui.Center.CalcSize(new GUIContent($"<b>{text}</b>")).x + 8f);
            var r = new Rect(screenPoint.x - w * 0.5f, Screen.height - screenPoint.y - 24f, w, 22f);
            if (r.xMin < 4f || r.xMax > Screen.width - 4f || r.yMin < 4f || r.yMax > Screen.height - 4f) return true;
            foreach (var p in panelsLastFrame)
                if (p.Overlaps(r)) return true;
            return false;
        }

        void DrawWorldLabels()
        {
            if (worldCamera == null) return;
            // Place names, nearest first; one that would land on top of a nearer name is skipped, so a cluster of
            // stations across the field doesn't print as one unreadable line.
            labelSpots.Clear();
            nearbyLabels.Clear();
            foreach (var i in Interactable.All)
                if ((i.Position - player.transform.position).sqrMagnitude <= i.LabelRange * i.LabelRange)
                    nearbyLabels.Add(i);
            nearbyLabels.Sort((a, b) => (a.Position - player.transform.position).sqrMagnitude.CompareTo((b.Position - player.transform.position).sqrMagnitude));
            foreach (var i in nearbyLabels)
            {
                Vector3 at = i.Position + Vector3.up * i.LabelHeight;
                Vector3 sp = worldCamera.WorldToScreenPoint(at);
                if (sp.z <= 0f) continue;
                bool crowded = false;
                foreach (var o in labelSpots)
                    if (Mathf.Abs(o.x - sp.x) < 150f && Mathf.Abs(o.y - sp.y) < 22f) { crowded = true; break; }
                if (crowded || LabelBlocked(sp, i.DisplayName)) continue;
                labelSpots.Add(sp);
                DrawLabel(at, i.DisplayName, null);
            }

            bool gyo = player.Aura.GyoActive;
            foreach (var e in EnemyController.All)
            {
                if (e.IsDefeated) continue;
                // A foe not fighting you yet is just a name: hidden when cut by the screen's edge or under a panel.
                if (!e.IsActive)
                {
                    Vector3 esp = worldCamera.WorldToScreenPoint(e.transform.position + Vector3.up * e.LabelHeight);
                    if (esp.z <= 0f || LabelBlocked(esp, e.DisplayName)) continue;
                }
                string state = e.IsGathering ? $"<color=#66ddff><b>{e.MoveLabel}</b></color>"
                    : e.IsTelegraphing ? $"<color=#ff4433><b>!! {e.MoveLabel} !!</b></color>"
                    : e.IsGuarding ? "<color=#66aaff>GUARD</color>"
                    : e.KenUp ? "<color=#66ddff>KEN — Ren heavy breaks it</color>"
                    : e.IsVulnerable ? "<color=#ffdd55>OPEN</color>"
                    : e.IsActive && e.LostTrack ? "<color=#aaaaaa><b>?</b> lost track of you</color>"
                    : e.IsActive && e.Intimidated ? "<color=#ff9944>HESITATES</color>" : null;
                // Gyo reveals timing: exact impact during a wind-up, otherwise when the next attack can start.
                if (gyo && e.IsActive)
                {
                    string read = e.IsTelegraphing ? $"<color=#ccddff>impact in {e.TimeToImpact:0.00}s</color>"
                        : $"<color=#ccddff>next attack ≥ {e.AttackCooldownRemaining:0.0}s</color>";
                    state = state == null ? read : state + "  " + read;
                }
                if (player.Combat.LockTarget == e) state = state == null ? "<color=#d9a45b><b>◆ LOCKED ◆</b></color>" : "<color=#d9a45b><b>◆</b></color> " + state;
                DrawLabel(e.transform.position + Vector3.up * e.LabelHeight, e.DisplayName, e.IsActive ? e.Health : null, state,
                    e.IsTelegraphing && !e.IsGathering ? e.TimeToImpact : -1f);
            }
            if (player.Aura.ZetsuActive)
                DrawLabel(player.transform.position + Vector3.up * 1.4f, "", null, "<color=#999999>ZETSU — next strike is an ambush</color>");
        }

        readonly List<Interactable> nearbyLabels = new List<Interactable>();
        readonly List<Vector3> labelSpots = new List<Vector3>();

        void DrawLabel(Vector3 world, string text, Health health, string extra = null, float impactIn = -1f)
        {
            Vector3 toTarget = world - worldCamera.transform.position;
            if (toTarget.magnitude > labelRange || Vector3.Dot(toTarget, worldCamera.transform.forward) <= 0f) return;
            Vector3 s = worldCamera.WorldToScreenPoint(world);
            var r = new Rect(s.x - 110, Screen.height - s.y - 24, 220, 22);
            if (text.Length > 0) HudGui.ShadowLabel(r, $"<b>{text}</b>", HudGui.Center);
            if (health != null)
                HudGui.Bar(new Rect(s.x - 60, r.yMax, 120, 9), health.Fraction, HudGui.Bad, null);
            if (impactIn >= 0f)
            {
                // The wind-up as a fuse burning down to the hit: dodge or parry as it runs out.
                bool now = impactIn < 0.22f;
                float fuse = Mathf.Clamp01(impactIn / 0.9f);
                HudGui.Bar(new Rect(s.x - 60, r.yMax + 12f, 120, 8), fuse, now ? Color.white : new Color(1f, 0.3f, 0.2f), null);
                if (now) HudGui.ShadowLabel(new Rect(s.x - 60, r.yMax + 20f, 120, 20), "<color=#ffffff><b>DODGE!</b></color>", HudGui.Center);
            }
            if (extra != null)
                HudGui.ShadowLabel(new Rect(s.x - 110, r.y - 20, 220, 22), extra, HudGui.Center);
        }

        void DrawPrompt()
        {
            var focus = player.Interactor.Focus;
            if (focus == null) return;
            string prompt = focus.GetPrompt();
            // "[E] Talk to Old Maren": a key cap and the action, in a bronze-edged stone, with a diamond marker above.
            var text = new GUIStyle(HudGui.Label) { wordWrap = false, alignment = TextAnchor.MiddleLeft };
            if (!HudGui.SplitKey(prompt, out var key, out var rest)) { key = null; rest = prompt; }
            rest = HudGui.Keys(rest);
            float maxW = Mathf.Min(720f, Screen.width - 40f);
            bool multi = rest.Contains("\n");
            if (multi) text.wordWrap = true;
            float keyW = key != null ? HudGui.KeyHintWidth(key, "") - 10f + 12f : 0f;
            float textW = Mathf.Min(maxW - keyW - 28f, text.CalcSize(new GUIContent(rest)).x + 4f);
            float h = Mathf.Max(42f, (multi ? text.CalcHeight(new GUIContent(rest), textW) : 24f) + 18f);
            float w = 14f + keyW + textW + 14f;
            var r = new Rect((Screen.width - w) * 0.5f, Screen.height - 96f - h, w, h);
            HudGui.Panel(r);
            HudGui.Outline(r, HudGui.Bronze);
            HudGui.Diamond(new Rect(r.center.x - 8f, r.y - 26f, 16f, 16f), HudGui.Bronze, filled: false);
            if (key != null) HudGui.KeyCap(new Vector2(r.x + 14f, r.center.y - 13f), key, height: 26f);
            GUI.Label(new Rect(r.x + 14f + keyW, r.y, textW, r.height), rest, text);
        }

        void DrawNotices(GameSession session)
        {
            const float w = 330f;
            float y = Screen.height - (GameSettings.ShowFps ? 52f : 24f);
            var old = GUI.color;
            for (int i = session.Notices.Count - 1; i >= 0; i--)
            {
                var notice = session.Notices[i];
                // Toasts fade out over their last half second; the newest is bright, older ones quieter.
                GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01((notice.expires - Time.unscaledTime) / 0.5f));
                bool newest = i == session.Notices.Count - 1;
                var style = new GUIStyle(HudGui.Wrap) { fontSize = 15, normal = { textColor = newest ? HudGui.Bone : HudGui.Ash } };
                float h = Mathf.Max(42f, style.CalcHeight(new GUIContent(notice.text), w - 34f) + 20f);
                var r = new Rect(EdgeMargin, y - h, w, h);
                HudGui.Card(r, newest ? HudGui.Bronze : HudGui.Edge);
                GUI.Label(new Rect(r.x + 17, r.y + 10, r.width - 30, r.height - 14), notice.text, style);
                y -= h + 8f;
            }
            GUI.color = old;
        }

        /// <summary>The quick-heal item H would use and how many are left, next to the Jenny.</summary>
        static string HealChip(ProgressionService p)
        {
            string id = ItemUse.QuickHealItem(p.State);
            if (id == null) return "";
            string cd = ItemUse.CooldownLeft > 0f ? $" ({ItemUse.CooldownLeft:0}s)" : "";
            return $"  <color={HudGui.BronzeHex}>H</color> {Items.Get(id).name} ×{Inventory.Count(p.State, id)}{cd}";
        }

        void DrawHelp(ProgressionService p)
        {
            string text =
                $"<color={HudGui.BronzeHex}>CONTROLS</color>\n" +
                "WASD move · Mouse look · Shift sprint · Alt walk · Space jump · Ctrl dodge\n" +
                "LMB light · RMB heavy · Q block (tap just before a hit to parry)\n" +
                "E interact · [ / ] drill intensity · Space/LMB drill action · H quick heal from the bag\n" +
                (p != null && p.IsAuraAwakened
                    ? "T Ten · hold R Ren · Z Zetsu · hold G Gyo · Ten+Ren Ken\n" +
                      (p.IsCustomHunter
                          ? $"F Ko · V {p.Hunter.hatsuName} (hold to charge) · 1 2 3 its techniques\n"
                          : "F Ko · hold V Jajanken (release Rock · RMB Paper · LMB Scissors)\n")
                    : "") +
                "Middle mouse / X lock on (again to switch) · up to 4-hit combos · parry or perfect dodge, then strike to COUNTER\n" +
                "Tab journal and Hunter's Guide · J quests · Esc pause/settings · F5 save · F9 reload · F1 hide" +
                (Application.isEditor ? "  (editor: , + . cheats)" : "");
            const float w = 460f;
            // Sized to the text, so a new line of controls never spills out of the panel.
            var style = new GUIStyle(HudGui.Wrap) { fontSize = 13 };
            float h = style.CalcHeight(new GUIContent(text), w - 32f) + 28f;
            var r = new Rect(Screen.width - EdgeMargin - w, rightY, w, h);
            HudGui.Panel(r, HudGui.Bronze);
            GUI.Label(new Rect(r.x + 16, r.y + 14, r.width - 32, r.height - 20), text, style);
        }
    }
}
