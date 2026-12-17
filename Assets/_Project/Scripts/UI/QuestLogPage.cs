using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// The dashboard's Quests page (Tab, or J). A list on the left (main, side, done; a bronze diamond marks a main quest,
    /// an outlined one a side quest) and the chosen quest on the right: its summary, its steps as a checklist (done,
    /// current, the next one still hidden) and its reward.
    /// </summary>
    public class QuestLogPage
    {
        Vector2 listScroll, detailScroll;
        string selected;

        public void Draw(Rect area, ProgressionService p)
        {
            float listW = Mathf.Min(400f, area.width * 0.34f);
            var list = new Rect(area.x, area.y, listW, area.height);
            var detail = new Rect(area.x + listW + 24f, area.y, area.width - listW - 24f, area.height);

            // Running quests first (main, then side), then the finished ones.
            Quests.Quest? first = null, chosen = null;
            foreach (var q in Quests.All)
            {
                var e = Quests.Entry(p, q.id);
                if (e == null) continue;
                if (first == null && !e.done) first = q;
                if (q.id == selected) chosen = q;
            }
            if (chosen == null) chosen = first;
            if (chosen == null)
                foreach (var q in Quests.All)
                    if (Quests.Entry(p, q.id) != null) { chosen = q; break; }

            GUILayout.BeginArea(list);
            listScroll = GUILayout.BeginScrollView(listScroll);
            bool any = false;
            any |= Section(p, "Main", q => q.main, false, chosen);
            any |= Section(p, "Side", q => !q.main, false, chosen);
            Section(p, "Done", q => true, true, chosen);
            if (!any) GUILayout.Label("No quests right now. Train, explore, talk to people.", HudGui.Small);
            GUILayout.EndScrollView();
            GUILayout.EndArea();

            HudGui.LintelCard(detail);
            if (chosen is Quests.Quest c) DrawDetail(new Rect(detail.x + 30f, detail.y + 28f, detail.width - 60f, detail.height - 46f), c, p);
            else GUI.Label(new Rect(detail.x + 30f, detail.y + 30f, detail.width - 60f, 40f), "New quests appear as things happen to you.", HudGui.Italic);
        }

        /// <summary>One list section; returns whether it had any quests.</summary>
        bool Section(ProgressionService p, string title, System.Func<Quests.Quest, bool> filter, bool done, Quests.Quest? chosen)
        {
            bool header = false;
            foreach (var q in Quests.All)
            {
                var e = Quests.Entry(p, q.id);
                if (e == null || e.done != done || !filter(q)) continue;
                if (!header)
                {
                    HudGui.SectionHeader(title);
                    header = true;
                }
                var row = GUILayoutUtility.GetRect(1f, 56f, GUILayout.ExpandWidth(true));
                bool on = chosen is Quests.Quest c && c.id == q.id;
                if (on) { HudGui.Fill(row, HudGui.Raised); HudGui.Outline(row, HudGui.Edge); HudGui.Fill(new Rect(row.x, row.y, 3f, row.height), HudGui.Bronze); }
                else HudGui.Card(row);
                HudGui.Diamond(new Rect(row.x + 16f, row.y + 20f, 16f, 16f), done ? HudGui.Edge : q.main ? HudGui.Bronze : HudGui.Mist, filled: q.main && !done);
                var titleStyle = new GUIStyle(HudGui.Strong) { fontSize = 16, wordWrap = false, normal = { textColor = done ? HudGui.Ash : HudGui.Bone } };
                GUI.Label(new Rect(row.x + 44f, row.y + 8f, row.width - 150f, 24f), q.title, titleStyle);
                string sub = done ? "Done" : $"Step {Mathf.Min(e.step + 1, q.steps.Length)} of {q.steps.Length}";
                GUI.Label(new Rect(row.x + 44f, row.y + 30f, row.width - 120f, 20f), q.main ? "Main quest" : "Side quest", new GUIStyle(HudGui.Small) { wordWrap = false });
                GUI.Label(new Rect(row.xMax - 104f, row.y, 90f, row.height), sub, new GUIStyle(HudGui.MonoRight) { alignment = TextAnchor.MiddleRight, clipping = TextClipping.Overflow });
                if (HudGui.Button(row, GUIContent.none, GUIStyle.none)) selected = q.id;
                GUILayout.Space(8);
            }
            return header;
        }

        void DrawDetail(Rect r, Quests.Quest q, ProgressionService p)
        {
            var e = Quests.Entry(p, q.id);
            bool done = e == null || e.done;
            var tracked = QuestTracker.Tracked(p, out _);
            bool isTracked = !done && tracked != null && tracked.Value.id == q.id;

            GUILayout.BeginArea(r);
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical();
            GUILayout.Label(HudGui.Track((q.main ? "Main quest" : "Side quest").ToUpperInvariant()), HudGui.Section);
            var titleStyle = new GUIStyle(HudGui.Header) { fontSize = 32, wordWrap = false };
            GUILayout.Label(HudGui.TrackWrapped(q.title, titleStyle, r.width - 160f), titleStyle);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            if (isTracked)
            {
                var chip = GUILayoutUtility.GetRect(110f, 40f, GUILayout.Width(126f));
                HudGui.Outline(chip, HudGui.Bronze);
                GUI.Label(chip, HudGui.Track("Tracking"), new GUIStyle(HudGui.Section) { alignment = TextAnchor.MiddleCenter, fontSize = 15 });
            }
            else if (done)
            {
                var chip = GUILayoutUtility.GetRect(80f, 24f, GUILayout.Width(80f));
                HudGui.Chip(new Vector2(chip.x, chip.y + 8f), "DONE", HudGui.Pine);
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(4);
            GUILayout.Label(q.summary, new GUIStyle(HudGui.Italic) { fontSize = 16 });
            GUILayout.Space(14);

            detailScroll = GUILayout.BeginScrollView(detailScroll);
            int step = e?.step ?? q.steps.Length;
            for (int i = 0; i < q.steps.Length; i++)
            {
                bool stepDone = done || i < step, current = !done && i == step;
                if (!stepDone && !current)
                {
                    // What lies further ahead stays hidden.
                    Step(HudGui.Granite, false, "…", HudGui.Edge);
                    break;
                }
                string where = current && QuestTargets.Where(p, q.id, i, out var at) ? Opening.Bearing(at, 4f) : "";
                Step(stepDone ? HudGui.Pine : HudGui.Bronze, stepDone, q.steps[i].text(p) + where, stepDone ? HudGui.Ash : HudGui.Bone);
            }
            GUILayout.EndScrollView();

            GUILayout.FlexibleSpace();
            HudGui.Hairline();
            GUILayout.Space(12);
            GUILayout.BeginHorizontal();
            string reward = (q.jenny > 0 ? $"{q.jenny:N0} J" : "") + (q.jenny > 0 && q.xp > 0f ? " · " : "") + (q.xp > 0f ? $"{q.xp:0} HUNTER XP" : "");
            if (reward.Length > 0)
            {
                GUILayout.BeginVertical(GUILayout.Width(260f));
                GUILayout.Label("Reward", HudGui.Small);
                GUILayout.Label(reward, new GUIStyle(HudGui.Mono) { fontSize = 14, font = HudGui.MonoBoldFont, normal = { textColor = HudGui.Aura } });
                GUILayout.EndVertical();
            }
            GUILayout.BeginVertical();
            GUILayout.Label("Progress", HudGui.Small);
            GUILayout.Label(done ? "Complete" : $"Step {Mathf.Min(step + 1, q.steps.Length)} of {q.steps.Length}", HudGui.Label);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            // Choose what the HUD panel and the compass follow.
            if (!done && !isTracked && GUILayout.Button("Track this quest", HudGui.PrimaryButton, GUILayout.Width(200f), GUILayout.Height(36f)))
                p.State.trackedQuest = q.id;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        /// <summary>A checklist line: a square box (filled pine when done, a bronze outline for the current step).</summary>
        static void Step(Color box, bool filled, string text, Color textColor)
        {
            var style = new GUIStyle(HudGui.Wrap) { fontSize = 16, normal = { textColor = textColor } };
            GUILayout.BeginHorizontal();
            var b = GUILayoutUtility.GetRect(20f, 20f, GUILayout.Width(20f), GUILayout.Height(24f));
            var sq = new Rect(b.x, b.y + 7f, 18f, 18f); // level with the first line of text (the label sits below its margin)
            if (filled) HudGui.Fill(sq, box);
            else HudGui.Outline(sq, box);
            GUILayout.Space(12);
            GUILayout.Label(text, style);
            GUILayout.EndHorizontal();
            GUILayout.Space(8);
        }
    }
}
