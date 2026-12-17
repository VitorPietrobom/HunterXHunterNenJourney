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
            float pulse = 0.7f + 0.3f * Mathf.Sin(Time.unscaledTime * 18f);
            var style = new GUIStyle(HudGui.Header) { alignment = TextAnchor.MiddleCenter, fontSize = 22 };
            var old = GUI.color;
            GUI.color = new Color(0.75f, 0.95f, 1f, pulse);
            GUI.Label(new Rect(Screen.width / 2f - 200f, Screen.height * 0.62f, 400f, 34f), "<b>COUNTER — STRIKE NOW</b>", style);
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

            DrawHurtVignette();
            DrawCounterPrompt();
            DrawWorldLabels();
            DrawBossBar();
            DrawVitals(session);
            DrawObjective(session);
            DrawChant();
            DrawHatsu();
            if (!DialogueBox.IsOpen)
            {
                DrawPrompt();
                DrawNotices(session);
            }
            if (session.ShowHelp) DrawHelp(session.Progression);
            if (GameSettings.ShowFps) DrawFrameRate();

            if (session.Paused)
            {
                if (!pauseMenuOpen) pauseMenu.Open(); // re-read settings each time the menu opens
                pauseMenuOpen = true;
                pauseMenu.Draw(session);
            }
            else pauseMenuOpen = false;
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
                goal = $"Clear the chimera ant camps  <color=#ffc552>{total - left}/{total}</color>";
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
                    : $"<color=#66dd77>The King has fallen</color>{(wins > 1 ? $"  <color=#9aa4b2>×{wins}</color>" : "")}";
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
                detail += $"  <color=#9aa4b2>({to.magnitude:0} m {names[(int)(bearing / 45f) % 8]})</color>";
            }
            const float x = 16f, w = 300f;
            float y = panelsBottom + 4f;
            float h = HudGui.Wrap.CalcHeight(new GUIContent(detail), w) + 34f;
            var r = new Rect(x - 8, y, w + 16, h);
            HudGui.Panel(r);
            HudGui.Fill(new Rect(r.x + 1f, r.y + 7f, 3f, r.height - 14f), HudGui.Gold);
            GUI.Label(new Rect(x + 2, y + 4, w, 22), $"<b>{goal}</b>", HudGui.Label);
            GUI.Label(new Rect(x + 2, y + 26, w, h - 28), $"<size=12>{detail}</size>", HudGui.Wrap);
        }

        void DrawFrameRate()
        {
            float target = GameSettings.VSync || GameSettings.FrameRateCap < 0
                ? Mathf.Max(60f, (float)Screen.currentResolution.refreshRateRatio.value)
                : GameSettings.FrameRateCap;
            string color = fps >= target * 0.95f ? "#66dd77" : fps >= target * 0.6f ? "#eebb44" : "#ff5544";
            var r = new Rect(16f, Screen.height - 40f, 240f, 24f);
            HudGui.Panel(r);
            GUI.Label(new Rect(r.x + 8, r.y + 3, r.width - 16, r.height),
                $"<color={color}><b>{fps:0} FPS</b></color> / {target:0} · worst {worstFrameMs:0.0} ms", HudGui.Label);
        }

        void DrawVitals(GameSession session)
        {
            var p = session.Progression;
            var f = p.Fatigue;
            var a = player.Aura;
            const float x = 16f, w = 300f;
            float y = 16f;
            float height = (p.IsAuraAwakened ? 168f : 140f) + 18f;
            HudGui.Panel(new Rect(x - 8, y - 8, w + 16, height));

            // Name, and chips for whatever the aura is doing right now.
            string who = p.Hunter.name.ToUpperInvariant();
            GUI.Label(new Rect(x, y - 2, 200, 24), $"<b>{who}</b>  <size=11><color=#9aa4b2>{(p.IsCustomHunter && p.KnowsInsight(WaterDivination.EnhancerInsight) ? p.Hunter.nenType.ToString() : "Hunter")}</color></size>", HudGui.Label);
            float chipX = x + w;
            void Chip(string text, Color color)
            {
                var size = HudGui.Small.CalcSize(new GUIContent(text));
                chipX -= size.x + 18f;
                HudGui.Chip(new Vector2(chipX, y), text, color);
            }
            if (p.IsAuraAwakened)
            {
                if (a.GyoActive) Chip("GYO", new Color(0.6f, 0.8f, 1f));
                if (a.ZetsuActive) Chip("ZETSU", new Color(0.6f, 0.62f, 0.66f));
                else if (a.RenBroken) Chip("REN BROKEN", HudGui.Bad);
                else if (a.KenActive) Chip("KEN", new Color(0.82f, 0.55f, 1f));
                else if (a.RenActive) Chip("REN", new Color(1f, 0.6f, 0.2f));
                else if (a.TenActive) Chip("TEN", HudGui.AuraCyan);
            }
            y += 26f;

            HudGui.Bar(new Rect(x, y, w, 22), player.Health.Fraction, HudGui.Bad, $"<b>{player.Health.Current:0}</b> / {player.Health.Max:0}");
            y += 26f;
            HudGui.Bar(new Rect(x, y, w, 16), player.Vitals.Fraction, player.Vitals.IsExhausted ? HudGui.Warn : HudGui.Good,
                player.Vitals.IsExhausted ? "<size=11><b>EXHAUSTED</b></size>" : $"<size=11><b>Stamina {player.Vitals.Stamina:0}</b></size>");
            y += 20f;
            if (p.IsAuraAwakened)
            {
                // No passive regeneration: say how it comes back when it's low or returning.
                float auraFill = a.Current / Mathf.Max(1f, a.Capacity);
                string auraNote = a.ZetsuRecovering ? " · recovering in Zetsu"
                    : auraFill < 0.25f ? " · rest at the bench to refill" : "";
                // The output (mouse wheel): bright for a moment after a change, then a quiet tag.
                bool justChanged = Time.unscaledTime - a.OutputChangedAt < 1.5f;
                auraNote += justChanged ? $"  <color=#ffd27a>OUTPUT {a.Output * 100f:0}%</color>"
                          : $"  <color=#9fb8c8>Output {a.Output * 100f:0}%</color>";
                HudGui.Bar(new Rect(x, y, w, 16), auraFill, auraFill < 0.25f ? new Color(0.35f, 0.55f, 0.75f) : HudGui.AuraCyan,
                    $"<size=11><b>Aura {a.Current:0} / {a.Capacity:0}</b>{auraNote}</size>");
                y += 20f;
            }
            // Hunter Level: experience from beaten opponents.
            var (into, needed) = StatEffects.LevelProgress(p.HunterXp);
            HudGui.Bar(new Rect(x, y, w, 14), (float)(into / needed), HudGui.Gold,
                $"<size=11><b>Hunter Lv {p.HunterLevel}</b>  {into:0} / {needed:0} XP</size>");
            y += 18f;

            // Condition: two slim meters side by side.
            float half = (w - 8f) / 2f;
            GUI.Label(new Rect(x, y, half, 16), $"<size=11>Fatigue {f.Immediate:0} · ready {HudGui.Pct(f.Readiness)}</size>", HudGui.Small);
            GUI.Label(new Rect(x + half + 8f, y, half, 16), $"<size=11>Load {f.Accumulated:0} · adapt {HudGui.Pct(f.AdaptationEfficiency)}</size>", HudGui.Small);
            y += 16f;
            HudGui.Bar(new Rect(x, y, half, 8), f.Immediate / 100f, new Color(0.95f, 0.58f, 0.22f), null);
            HudGui.Bar(new Rect(x + half + 8f, y, half, 8), f.Accumulated / 100f, new Color(0.65f, 0.4f, 0.85f), null);
            y += 14f;

            string keys = "";
            if (a.CanKo || a.KoUnlocked) keys += "<color=#ffc552><b>F</b></color> Ko   ";
            if (a.JajankenUnlocked) keys += $"<color=#ffc552><b>V</b></color> {(p.IsCustomHunter ? p.Hunter.hatsuName : "Rock")}   ";
            if (a.JajankenUnlocked && hatsu != null && hatsu.Loaded && hatsu.Info.techniques != null && hatsu.Info.techniques.Length > 0)
                keys += $"<color=#ffc552><b>1{(hatsu.Info.techniques.Length > 1 ? "-" + hatsu.Info.techniques.Length : "")}</b></color> techniques   ";
            string strain = p.GetStrain(BodyArea.Upper) > 0.5f || p.GetStrain(BodyArea.Lower) > 0.5f
                ? $"<color=#ff8866>strain {p.GetStrain(BodyArea.Upper):0}/{p.GetStrain(BodyArea.Lower):0}</color>   " : "";
            GUI.Label(new Rect(x, y, w, 18), $"<size=11>{keys}{strain}<color=#9aa4b2>{(DayNight.Active ? DayNight.Clock + " · " : "")}{p.State.jenny:N0} J{HealChip(p)} · <b>J</b> quests · <b>Tab</b> dashboard · <b>F1</b> controls</color></size>", HudGui.Small);

            // The tracked quest's current step, so a player always knows what to aim for.
            float goalY = 16f + height;
            var tracked = QuestTracker.Tracked(p, out var entry);
            string goal = tracked != null ? $"<b>{tracked.Value.title}</b>\n{tracked.Value.steps[entry.step].text(p)}" : NextGoal(p);
            float goalH = HudGui.Wrap.CalcHeight(new GUIContent(goal), w - 20f) + 30f;
            var goalRect = new Rect(x - 8, goalY, w + 16, goalH);
            HudGui.Panel(goalRect);
            HudGui.Fill(new Rect(goalRect.x + 1f, goalRect.y + 8f, 3f, goalRect.height - 16f), HudGui.Gold);
            GUI.Label(new Rect(x + 4, goalY + 6, w, 16), tracked != null ? (tracked.Value.main ? "MAIN QUEST" : "QUEST") : "NEXT GOAL", HudGui.Section);
            GUI.Label(new Rect(x + 4, goalY + 22, w - 8, goalH - 24), goal, HudGui.Wrap);
            panelsBottom = goalRect.yMax;
        }

        float panelsBottom;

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
                HudGui.Panel(new Rect(r.x - 6f, r.y - 6f, w + 12f, h + 12f));
                HudGui.Bar(r, hatsu.Charge, color, $"{a.name} — release to unleash");
                return;
            }

            // The ability chips, centred above the hotbar line.
            const float chipW = 150f, chipH = 22f, gap = 6f;
            int count = 0;
            for (int i = 0; i < 4; i++) if (hatsu.Slot(i) != null) count++;
            float x = (Screen.width - (count * chipW + (count - 1) * gap)) / 2f, y = Screen.height - 64f;
            string hex = ColorUtility.ToHtmlStringRGB(color);
            for (int i = 0; i < 4; i++)
            {
                var a = hatsu.Slot(i);
                if (a == null) continue;
                var chip = new Rect(x, y, chipW, chipH);
                HudGui.Panel(chip);
                string key = i == 0 ? "V" : i.ToString();
                float cd = a.CooldownRemaining;
                bool affordable = player.Aura.Current >= hatsu.CostOf(a);
                string state = !hatsu.SlotUnlocked(i) ? $"<color=#9aa4b2>mastery {HatsuRuntime.RequiredMastery(i):0}</color>"
                    : cd > 0f ? $"<color=#9aa4b2>{cd:0.0}s</color>" : affordable ? $"<color=#{hex}>ready</color>" : "<color=#ff7766>aura</color>";
                GUI.Label(chip, $"<size=11><b><color=#ffc552>{key}</color></b> {Short(a.name)} · {state}</size>", HudGui.Center);
                x += chipW + gap;
            }
            if (HatsuPractice.Current != null)
                HudGui.ShadowLabel(new Rect((Screen.width - 260f) / 2f, y + chipH + 2f, 260f, 18f),
                    $"<size=11><color=#9aa4b2>Practice · {HatsuPractice.Current.Remaining:0}s left</color></size>", HudGui.Center);
            if (hatsu.Shield > 0f)
                HudGui.ShadowLabel(new Rect((Screen.width - 200f) / 2f, y - 24f, 200f, 20f), $"<size=12><color=#{hex}>Shield {hatsu.Shield:0}</color></size>", HudGui.Center);
            DrawGauges(y - (hatsu.Shield > 0f ? 48f : 28f));
        }

        static GUIStyle gaugeLabel;
        static GUIStyle GaugeLabel => gaugeLabel ??= new GUIStyle(HudGui.Label) { alignment = TextAnchor.MiddleLeft, richText = true };

        /// <summary>The Hatsu's own gauges (nen.hud), stacked upward from <paramref name="bottom"/>, centred.</summary>
        void DrawGauges(float bottom)
        {
            var list = hatsu.Gauges;
            const float w = 240f, h = 18f, gap = 4f;
            float x = (Screen.width - w) / 2f, y = bottom - h;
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
                    GUI.Label(new Rect(r.x + 6f, r.y, 110f, h), $"<size=11><color=#{hex}>{g.label}</color></size>", GaugeLabel);
                    float pw = Mathf.Min(14f, (w - 124f - (pips - 1) * 3f) / pips);
                    for (int k = 0; k < pips; k++)
                    {
                        var pip = new Rect(r.x + 118f + k * (pw + 3f), r.y + 4f, pw, h - 8f);
                        HudGui.Fill(pip, k < Mathf.RoundToInt(g.value) ? g.color : new Color(1f, 1f, 1f, 0.12f));
                    }
                    continue;
                }
                HudGui.Panel(r);
                string shown = g.text ?? $"{g.value:0.#}";
                GUI.Label(r, $"<size=11><color=#{hex}>{g.label}</color>  <b>{shown}</b></size>", HudGui.Center);
            }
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
            HudGui.Panel(new Rect(r.x - 6f, r.y - 6f, w + 12f, h + 12f));
            HudGui.Bar(r, charge, charge >= 1f ? new Color(1f, 0.85f, 0.3f) : new Color(1f, 0.55f, 0.15f), $"Jajanken — {stage}");
            string hands = "<color=#ffc552><b>Release V</b></color> Rock";
            if (c.PaperUnlocked) hands += "   <color=#ffc552><b>RMB</b></color> Paper";
            if (c.ScissorsUnlocked) hands += "   <color=#ffc552><b>LMB</b></color> Scissors";
            HudGui.ShadowLabel(new Rect(r.x - 60f, r.yMax + 8f, w + 120f, 20f), $"<size=12>{hands}</size>", HudGui.Center);
        }

        /// <summary>A boss in the fight: its name, a wide health bar with its phase marks, and what phase it's in.</summary>
        void DrawBossBar()
        {
            EnemyController boss = null;
            foreach (var e in EnemyController.All)
                if (e.IsBoss && e.IsActive) { boss = e; break; }
            if (boss == null) return;
            float w = Mathf.Min(640f, Screen.width - 80f), h = 18f;
            var r = new Rect((Screen.width - w) / 2f, 46f, w, h);
            HudGui.Panel(new Rect(r.x - 10f, r.y - 30f, w + 20f, h + 42f));
            string phase = boss.Phase >= 3 ? "<color=#ff6655>ALL OUT</color>" : boss.Phase == 2 ? "<color=#c49bff>AURA ERUPTED</color>" : "";
            HudGui.ShadowLabel(new Rect(r.x, r.y - 26f, w, 22f), $"<b>{boss.DisplayName.ToUpperInvariant()}</b>   {phase}", HudGui.Center);
            var color = boss.Phase >= 3 ? new Color(1f, 0.3f, 0.25f) : boss.Phase == 2 ? new Color(0.7f, 0.4f, 1f) : new Color(0.85f, 0.25f, 0.3f);
            HudGui.Bar(r, boss.Health.Fraction, color, "");
            // Where the phases turn.
            foreach (float mark in new[] { 0.6f, 0.25f })
                HudGui.Fill(new Rect(r.x + 2f + (w - 4f) * mark - 1f, r.y - 2f, 2f, h + 4f), new Color(1f, 1f, 1f, 0.7f));
        }

        void DrawWorldLabels()
        {
            if (worldCamera == null) return;
            foreach (var i in Interactable.All)
                if ((i.Position - player.transform.position).sqrMagnitude <= i.LabelRange * i.LabelRange)
                    DrawLabel(i.Position + Vector3.up * 2.6f, i.DisplayName, null);

            bool gyo = player.Aura.GyoActive;
            foreach (var e in EnemyController.All)
            {
                if (e.IsDefeated) continue;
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
                if (player.Combat.LockTarget == e) state = state == null ? "<color=#ffc552><b>◆ LOCKED ◆</b></color>" : "<color=#ffc552><b>◆</b></color> " + state;
                DrawLabel(e.transform.position + Vector3.up * 1.6f, e.DisplayName, e.IsActive ? e.Health : null, state,
                    e.IsTelegraphing && !e.IsGathering ? e.TimeToImpact : -1f);
            }
            if (player.Aura.ZetsuActive)
                DrawLabel(player.transform.position + Vector3.up * 1.4f, "", null, "<color=#999999>ZETSU — next strike is an ambush</color>");
        }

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
            float w = Mathf.Min(720f, Screen.width - 40f);
            float h = prompt.Contains("\n") ? 50f : 32f;
            var r = new Rect((Screen.width - w) * 0.5f, Screen.height - 72f - h, w, h);
            HudGui.Panel(r);
            GUI.Label(r, HudGui.Keys(prompt), HudGui.Center);
        }

        void DrawNotices(GameSession session)
        {
            const float w = 460f;
            float y = Screen.height - 140f;
            var old = GUI.color;
            for (int i = session.Notices.Count - 1; i >= 0; i--)
            {
                var notice = session.Notices[i];
                // Toasts fade out over their last half second.
                GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01((notice.expires - Time.unscaledTime) / 0.5f));
                float h = Mathf.Max(30f, HudGui.Wrap.CalcHeight(new GUIContent(notice.text), w - 28f) + 12f);
                var r = new Rect(Screen.width - w - 16f, y - h + 30f, w, h);
                HudGui.Panel(r);
                HudGui.Fill(new Rect(r.x + 1f, r.y + 7f, 3f, r.height - 14f), HudGui.Gold);
                GUI.Label(new Rect(r.x + 14, r.y + 6, r.width - 24, r.height - 8), notice.text, HudGui.Wrap);
                y -= h + 6f;
            }
            GUI.color = old;
        }

        /// <summary>The quick-heal item H would use and how many are left, next to the Jenny.</summary>
        static string HealChip(ProgressionService p)
        {
            string id = ItemUse.QuickHealItem(p.State);
            if (id == null) return "";
            string cd = ItemUse.CooldownLeft > 0f ? $" ({ItemUse.CooldownLeft:0}s)" : "";
            return $" · <b>H</b> {Items.Get(id).name} ×{Inventory.Count(p.State, id)}{cd}";
        }

        void DrawHelp(ProgressionService p)
        {
            string text =
                "<b>Controls</b>\n" +
                "WASD move · Mouse look · Shift sprint · Alt walk · Space jump · Ctrl dodge\n" +
                "LMB light · RMB heavy · Q block (tap just before a hit to parry)\n" +
                "E interact · [ / ] drill intensity · Space/LMB drill action · H quick heal from the bag\n" +
                (p != null && p.IsAuraAwakened
                    ? "T Ten · hold R Ren · Z Zetsu · hold G Gyo · Ten+Ren Ken\n" +
                      "F Ko · hold V Jajanken (release Rock · RMB Paper · LMB Scissors)\n"
                    : "") +
                "Middle mouse / X lock on (again to switch) · up to 4-hit combos · parry or perfect dodge, then strike to COUNTER\n" +
                "Tab dashboard and Hunter's Guide · Esc pause/settings · F5 save · F9 reload · , + . cheats · F1 hide";
            const float w = 460f;
            // Sized to the text, so a new line of controls never spills out of the panel.
            float h = HudGui.Wrap.CalcHeight(new GUIContent(text), w - 20f) + 12f;
            var r = new Rect(Screen.width - w - 16f, 16f, w, h);
            HudGui.Panel(r);
            GUI.Label(new Rect(r.x + 10, r.y + 6, r.width - 20, r.height - 12), text, HudGui.Wrap);
        }
    }
}
