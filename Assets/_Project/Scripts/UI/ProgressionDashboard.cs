using System;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Progression dashboard (GDD §12.4): attributes with their practical effects, mastery and next milestone,
    /// fatigue, the last session's before/after with causal notes, combat analysis and recent history.
    /// </summary>
    public class ProgressionDashboard
    {
        Vector2 leftScroll, middleScroll, rightScroll;
        readonly HuntersGuide guide = new HuntersGuide();
        readonly HatsuPage hatsuPage = new HatsuPage();
        readonly QuestLogPage questLog = new QuestLogPage();
        readonly InventoryPage bag = new InventoryPage();
        // (Deleting a save lives in the pause menu: Reset progress.)

        public void Draw(GameSession session)
        {
            var p = session.Progression;
            HudGui.Use();
            // A full stone backdrop under a header bar: the crimson banner line along the top, the wordmark, the tabs.
            HudGui.Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(HudGui.Deep.r, HudGui.Deep.g, HudGui.Deep.b, 0.97f));
            const float headerH = 76f, side = 32f;
            HudGui.Fill(new Rect(0, 0, Screen.width, headerH), HudGui.Night);
            HudGui.Fill(new Rect(0, 0, Screen.width, 5f), HudGui.Banner);
            HudGui.Fill(new Rect(0, headerH - 1f, Screen.width, 1f), HudGui.Granite);

            var page = session.Page;
            bool hasHatsu = p.IsCustomHunter && p.Hunter.NenRevealed; // a created Hunter's Hatsu exists after their first divination
            if (page == GameSession.DashboardPage.Hatsu && !hasHatsu) page = session.Page = GameSession.DashboardPage.Progression;

            var wordmark = new GUIStyle(HudGui.Header) { fontSize = 24, alignment = TextAnchor.MiddleLeft };
            string mark = HudGui.Track("Nen Journey");
            float markW = wordmark.CalcSize(new GUIContent(mark)).x;
            GUI.Label(new Rect(side, 5f, markW + 4f, headerH - 6f), mark, wordmark);

            float tx = side + markW + 36f;
            void Tab(string label, GameSession.DashboardPage target)
            {
                var content = new GUIContent(HudGui.Track(label));
                float tw = HudGui.TabButton.CalcSize(content).x;
                bool on = page == target;
                if (GUI.Toggle(new Rect(tx, 5f, tw, headerH - 6f), on, content, HudGui.TabButton) && !on)
                {
                    session.Page = target;
                    GUIUtility.keyboardControl = 0;
                }
                tx += tw + 4f;
            }
            Tab("Progression", GameSession.DashboardPage.Progression);
            Tab("Inventory", GameSession.DashboardPage.Bag);
            if (hasHatsu) Tab("Hatsu", GameSession.DashboardPage.Hatsu);
            Tab("Quests", GameSession.DashboardPage.Quests);
            Tab("Guide", GameSession.DashboardPage.Guide);

            // Right: Jenny, then the key that closes the journal.
            float rx = Screen.width - side;
            var close = new GUIContent("Close");
            float closeW = HudGui.GhostButton.CalcSize(close).x;
            rx -= closeW;
            if (HudGui.Button(new Rect(rx, 22f, closeW, 32f), close, new GUIStyle(HudGui.GhostButton) { font = HudGui.Serif, padding = new RectOffset(4, 0, 6, 6) }))
                session.DashboardOpen = false;
            string closeKey = page == GameSession.DashboardPage.Quests ? "J" : "TAB";
            rx -= HudGui.KeyHintWidth(closeKey, "") - 10f + 6f;
            HudGui.KeyCap(new Vector2(rx, 25f), closeKey, height: 26f, outline: HudGui.Bone);
            var money = new GUIStyle(HudGui.Mono) { fontSize = 15, font = HudGui.MonoBoldFont, alignment = TextAnchor.MiddleRight, normal = { textColor = HudGui.Aura } };
            GUI.Label(new Rect(rx - 220f, 5f, 200f, headerH - 6f), $"{p.State.jenny:N0} J", money);

            var area = new Rect(side, headerH + 22f, Screen.width - side * 2f, Screen.height - headerH - 22f - 24f);
            const float footer = 44f;
            if (page != GameSession.DashboardPage.Progression)
            {
                var pageArea = new Rect(area.x, area.y, area.width, area.height - footer);
                if (page == GameSession.DashboardPage.Guide) guide.Draw(pageArea, p);
                else if (page == GameSession.DashboardPage.Quests) questLog.Draw(pageArea, p);
                else if (page == GameSession.DashboardPage.Bag) bag.Draw(pageArea, session);
                else hatsuPage.Draw(pageArea, session);
                GUILayout.BeginArea(new Rect(area.x, area.yMax - footer + 8f, area.width, footer - 8f));
                DrawFooter(session);
                GUILayout.EndArea();
                return;
            }

            GUILayout.BeginArea(area);
            float columnWidth = (area.width - 36f) / 3f;
            float columnHeight = area.height - footer - 30f;
            GUILayout.Label($"PLAYED {TimeSpan.FromSeconds(p.State.activePlaySeconds):h\\:mm\\:ss}  ·  {p.TrainingSessions} TRAINING SESSIONS",
                new GUIStyle(HudGui.Mono) { normal = { textColor = HudGui.Ash } });
            GUILayout.Space(8);
            GUILayout.BeginHorizontal();

            GUILayout.BeginVertical(HudGui.CardBox, GUILayout.Width(columnWidth), GUILayout.Height(columnHeight));
            leftScroll = GUILayout.BeginScrollView(leftScroll);
            DrawAttributes(p);
            GUILayout.EndScrollView();
            GUILayout.EndVertical();

            GUILayout.BeginVertical(HudGui.CardBox, GUILayout.Width(columnWidth), GUILayout.Height(columnHeight));
            middleScroll = GUILayout.BeginScrollView(middleScroll);
            DrawFatigue(p);
            DrawMastery(p);
            DrawBreakthroughs(session, p);
            GUILayout.EndScrollView();
            GUILayout.EndVertical();

            GUILayout.BeginVertical(HudGui.CardBox, GUILayout.Width(columnWidth), GUILayout.Height(columnHeight));
            rightScroll = GUILayout.BeginScrollView(rightScroll);
            DrawLastSession(session.LastTrainingReport);
            DrawCombat(session.LastCombatReport);
            DrawHistory(p);
            GUILayout.EndScrollView();
            GUILayout.EndVertical();

            GUILayout.EndHorizontal();
            GUILayout.FlexibleSpace();
            DrawFooter(session);
            GUILayout.EndArea();
        }

        static void DrawAttributes(ProgressionService p)
        {
            HudGui.CardTitle("Body", $"Hunter Lv {p.HunterLevel}");
            foreach (var id in AttributeInfo.Physical) AttributeRow(p, id);
            if (!Quests.NenKnown(p)) return; // nothing about aura before Nen has been seen
            HudGui.SectionHeader("Aura");
            if (!p.IsAuraAwakened)
            {
                GUILayout.Label("Dormant. Complete 3 training sessions, then meditate at the Meditation Stone.", HudGui.Wrap);
                return;
            }
            foreach (var id in AttributeInfo.Aura) AttributeRow(p, id);
        }

        /// <summary>
        /// A stat as a person reads it: early on training moves it by hundredths, so those show; past a thousand
        /// they're noise ("6040.52" read like a debug readout), so it's a whole number with a thousands separator.
        /// </summary>
        static string StatValue(double v) =>
            v >= 1000 ? v.ToString("#,0") : v >= 100 ? v.ToString("0.0") : v.ToString("0.00");

        static void AttributeRow(ProgressionService p, AttributeId id)
        {
            double v = p.GetAttribute(id);
            // Name and value share one line (they used to sit at different heights, leaving a gap under the name).
            GUILayout.BeginHorizontal(GUILayout.Height(28));
            GUILayout.Label(AttributeInfo.Label(id), new GUIStyle(HudGui.Strong) { alignment = TextAnchor.LowerLeft }, GUILayout.Height(28));
            GUILayout.FlexibleSpace();
            GUILayout.Label(StatValue(v), new GUIStyle(HudGui.Header) { fontSize = 22, alignment = TextAnchor.LowerRight }, GUILayout.Height(28));
            GUILayout.EndHorizontal();
            // What the number means, said the way a person would, then the exact effects.
            string like = StatComparisons.Describe(id, v, out string next);
            if (like != null)
                GUILayout.Label($"{like}{(next != null ? $"  <color={HudGui.AshHex}><size=12>· next: {next}</size></color>" : "")}",
                    new GUIStyle(HudGui.Italic) { fontSize = 15, wordWrap = true, richText = true, margin = new RectOffset(4, 4, 0, 0) });
            GUILayout.Label(StatEffects.Describe(id, v), new GUIStyle(HudGui.Small) { margin = new RectOffset(4, 4, 0, 2) });
            GUILayout.Space(6);
            HudGui.Hairline();
            GUILayout.Space(2);
        }

        static void DrawFatigue(ProgressionService p)
        {
            var f = p.Fatigue;
            HudGui.CardTitle("Condition");
            // One fatigue, as on the HUD: how it holds you back, and what clears it.
            GUILayout.Label($"<b>Fatigue {f.Overall:0}</b> — you perform at {HudGui.Pct(f.PerformanceMultiplier)} and training teaches you {HudGui.Pct(f.AdaptationEfficiency)} of what it could.", HudGui.Wrap);
            GUILayout.Label("Sitting on a bench clears most of it quickly. After hard days some lingers: long rests and a night's sleep in a bed (after 18:00) clear the rest.", HudGui.Small);
            string advice = f.Readiness < 0.6f ? "You're tired: you train badly and learn less. Sit on a bench (E)."
                : f.AdaptationEfficiency < 0.8f ? "Lingering fatigue is eating your gains. Rest longer, or sleep in a bed after 18:00."
                : "Fresh enough to train hard.";
            GUILayout.Label(advice, HudGui.Small);
            foreach (var area in new[] { BodyArea.Upper, BodyArea.Lower })
            {
                float s = p.GetStrain(area);
                if (s < 0.5f) continue;
                string blocked = s >= ProgressionService.StrainBlockThreshold ? " — <color=#ff8a80>too strained to train</color>" : "";
                GUILayout.Label($"Strain ({ProgressionService.AreaName(area)}) <b>{s:0}</b>: {(area == BodyArea.Upper ? "strength" : "speed")} ×{p.StrainPenalty(area):0.00}, training gains ×{1f - s / 150f:0.00}{blocked}. Rest at the bench to heal.", HudGui.Wrap);
            }
        }

        static void DrawBreakthroughs(GameSession session, ProgressionService p)
        {
            HudGui.SectionHeader("Breakthroughs");
            var tracker = session.Player != null ? session.Player.GetComponent<BreakthroughTracker>() : null;
            foreach (var b in Breakthroughs.All)
            {
                if (b.requiresAura && !p.IsAuraAwakened) continue;
                if (p.HasBreakthrough(b.id))
                {
                    GUILayout.Label($"<color=#9fd49f>✔ <b>{b.title}</b></color> — {b.reward}", HudGui.Wrap);
                    continue;
                }
                string progress = tracker != null ? tracker.Progress(b.id) : "";
                GUILayout.Label($"<b>{b.title}</b>{(progress.Length > 0 ? $"  <size=11>({progress})</size>" : "")}", HudGui.Label);
                GUILayout.Label($"{b.challenge} Reward: {b.reward}", HudGui.Small);
            }
            if (!p.IsAuraAwakened && Quests.NenKnown(p)) GUILayout.Label("More breakthroughs appear once your aura is awakened.", HudGui.Small);
        }

        static void DrawMastery(ProgressionService p)
        {
            HudGui.SectionHeader("Technique mastery");
            foreach (TechniqueId id in Enum.GetValues(typeof(TechniqueId)))
            {
                bool auraTechnique = id >= TechniqueId.Ten; // Ten, Ren, Zetsu, Gyo, Ken, Ko
                if (auraTechnique && !p.IsAuraAwakened) continue;
                if (id == TechniqueId.Ken && !p.KnowsInsight(AuraController.KenInsight))
                {
                    GUILayout.Label($"<b>Ken</b> <size=11>(locked: Ten and Ren mastery {MasteryMilestones.KenUnlockTenMastery:0}+)</size>", HudGui.Label);
                    continue;
                }
                if (id == TechniqueId.Ko && !p.KnowsInsight(AuraController.KoInsight))
                {
                    GUILayout.Label($"<b>Ko</b> <size=11>(locked: Ren mastery {MasteryMilestones.KoUnlockRenMastery:0}+ and Max Output {MasteryMilestones.KoUnlockMaxOutput:0}+)</size>", HudGui.Label);
                    continue;
                }
                if (id == TechniqueId.Jajanken && !p.KnowsInsight(AuraController.JajankenInsight))
                {
                    GUILayout.Label($"<b>Jajanken</b> <size=11>(locked: know Ko, Ren mastery {MasteryMilestones.JajankenUnlockRenMastery:0}+)</size>", HudGui.Label);
                    continue;
                }
                float m = p.GetMastery(id);
                GUILayout.BeginHorizontal();
                GUILayout.Label(AttributeInfo.Label(id).ToUpperInvariant(), new GUIStyle(HudGui.Mono) { fontSize = 12, font = HudGui.MonoBoldFont, normal = { textColor = HudGui.Bone } });
                GUILayout.FlexibleSpace();
                GUILayout.Label($"<color={HudGui.AshHex}>{MasteryMilestones.Tier(m).ToUpperInvariant()}</color>  {m:0} / 100", new GUIStyle(HudGui.MonoRight) { fontSize = 12, normal = { textColor = HudGui.Bone } });
                GUILayout.EndHorizontal();
                var bar = GUILayoutUtility.GetRect(1f, 6f, GUILayout.ExpandWidth(true));
                HudGui.Bar(bar, Mathf.Min(m, 100f) / 100f, m >= 100f ? HudGui.Gold : HudGui.Aura, null);
                // Only when the next step unlocks something: "Next at 100: Mastered" under every row was noise.
                if (MasteryMilestones.HasUnlockAhead(id, m)) GUILayout.Label(MasteryMilestones.Next(id, m), HudGui.Small);
                GUILayout.Space(6);
            }
        }

        static void DrawLastSession(TrainingReport r)
        {
            HudGui.CardTitle("Last session");
            if (r == null)
            {
                GUILayout.Label("No training since you opened the game. Walk up to a training station and press E.", HudGui.Small);
                return;
            }
            var o = r.outcome;
            GUILayout.Label($"<b>{r.exerciseName}</b>", HudGui.Label);
            GUILayout.Label($"Completion {HudGui.Pct(o.completion)} · quality {HudGui.Pct(o.quality)} · intensity {HudGui.Pct(o.intensity)} · readiness {HudGui.Pct(o.readiness)}", HudGui.Small);
            foreach (var m in o.metrics) GUILayout.Label("• " + m, HudGui.Small);

            foreach (var c in r.changes)
            {
                GUILayout.Label($"{AttributeInfo.Label(c.attribute)}: {StatValue(c.before)} → <b>{StatValue(c.after)}</b> (+{c.Delta:0.0##})", HudGui.Label);
                GUILayout.Label($"   {StatEffects.Describe(c.attribute, c.before)}  →  {StatEffects.Describe(c.attribute, c.after)}", HudGui.Small);
            }
            if (r.hasMastery)
                GUILayout.Label($"{AttributeInfo.Label(r.masteryTechnique)} mastery {r.masteryBefore:0.0} → {r.masteryAfter:0.0}", HudGui.Label);
            GUILayout.Label($"Fatigue +{r.fatigueAdded:0.0}", HudGui.Small);

            foreach (var note in r.notes) GUILayout.Label("▸ " + note, HudGui.Wrap);
        }

        static void DrawCombat(CombatReport r)
        {
            HudGui.SectionHeader("Last sparring match");
            if (r == null)
            {
                GUILayout.Label("No match since you opened the game. The arena post starts one.", HudGui.Small);
                return;
            }
            GUILayout.Label($"<b>{r.headline}</b>", HudGui.Label);
            foreach (var s in r.stats) GUILayout.Label("• " + s, HudGui.Small);
            DrawWeaknesses(r);
        }

        static bool showAllWeaknesses;
        static CombatReport weaknessesFor;

        /// <summary>The report's weaknesses come sorted by cost: lead with the main one, keep one runner-up, fold the rest.</summary>
        static void DrawWeaknesses(CombatReport r)
        {
            if (weaknessesFor != r) { weaknessesFor = r; showAllWeaknesses = false; }
            var w = r.weaknesses;
            if (w.Count == 0) return;
            bool cleanWin = r.won && w.Count == 1 && w[0].StartsWith("A clean win");
            string lead = cleanWin ? "" : r.won ? "<b>Next to sharpen:</b> " : "<b>Main weakness:</b> ";
            GUILayout.Label(lead + w[0], HudGui.Wrap);
            if (w.Count > 1) GUILayout.Label("<b>Also:</b> " + w[1], HudGui.Wrap);
            if (w.Count <= 2) return;
            if (!showAllWeaknesses)
            {
                if (GUILayout.Button($"Show {w.Count - 2} more", HudGui.Fit($"Show {w.Count - 2} more", 140f))) showAllWeaknesses = true;
                return;
            }
            for (int i = 2; i < w.Count; i++) GUILayout.Label("▸ " + w[i], HudGui.Small);
        }

        static void DrawHistory(ProgressionService p)
        {
            HudGui.SectionHeader("Recent history");
            var history = p.State.history;
            for (int i = history.Count - 1; i >= Mathf.Max(0, history.Count - 10); i--)
            {
                var h = history[i];
                GUILayout.Label($"<b>{h.title}</b>  <size=10><color={HudGui.AshHex}>{TimeSpan.FromSeconds(h.activeTime):h\\:mm\\:ss} played</color></size>", HudGui.Label);
                // Older saves hold the old wording for a session that taught nothing.
                GUILayout.Label(h.summary.Replace("no adaptation — see dashboard (Tab).", "no gains this time."), HudGui.Small);
            }
        }

        void DrawFooter(GameSession session)
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Save (F5)", HudGui.Fit("Save (F5)", 120), GUILayout.Height(28)) && session.Save()) session.PushNotice("Game saved.");
            if (GUILayout.Button("Reload save (F9)", HudGui.Fit("Reload save (F9)", 150), GUILayout.Height(28))) session.ReloadFromDisk();
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }
    }
}
