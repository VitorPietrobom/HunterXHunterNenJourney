using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// The dashboard's Quests page (Tab, or J): running quests with their steps (done, current, still hidden), then the
    /// finished ones. Main quests are marked in gold.
    /// </summary>
    public class QuestLogPage
    {
        Vector2 scroll;

        public void Draw(Rect area, ProgressionService p)
        {
            GUILayout.BeginArea(area);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"<color=#9aa4b2>Jenny</color> <b>{p.State.jenny:N0}</b>", HudGui.Label);
            GUILayout.FlexibleSpace();
            GUILayout.Label("<color=#9aa4b2>New quests appear as things happen to you. The HUD follows the newest main quest.</color>", HudGui.Small);
            GUILayout.EndHorizontal();
            scroll = GUILayout.BeginScrollView(scroll);

            int running = 0;
            foreach (var q in Quests.All)
            {
                var e = Quests.Entry(p, q.id);
                if (e == null || e.done) continue;
                running++;
                DrawQuest(q, e, p, false);
            }
            if (running == 0) GUILayout.Label("<color=#9aa4b2>No quests right now. Train, explore, talk to people.</color>", HudGui.Wrap);

            bool header = false;
            foreach (var q in Quests.All)
            {
                var e = Quests.Entry(p, q.id);
                if (e == null || !e.done) continue;
                if (!header)
                {
                    HudGui.SectionHeader("Completed");
                    header = true;
                }
                DrawQuest(q, e, p, true);
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        static void DrawQuest(Quests.Quest q, QuestEntry e, ProgressionService p, bool done)
        {
            GUILayout.BeginVertical(HudGui.CardBox);
            string kind = q.main ? "<color=#ffc552>MAIN</color>" : "<color=#9aa4b2>SIDE</color>";
            string title = done ? $"<color=#9aa4b2>{q.title}</color>" : $"<b>{q.title}</b>";
            GUILayout.Label($"<size=11>{kind}</size>  {title}", HudGui.Label);
            if (!done)
            {
                GUILayout.Label($"<i>{q.summary}</i>", HudGui.Wrap);
                for (int i = 0; i < q.steps.Length; i++)
                {
                    if (i < e.step) GUILayout.Label($"<color=#66dd77>✓</color> <color=#9aa4b2>{q.steps[i].text(p)}</color>", HudGui.Wrap);
                    else if (i == e.step) GUILayout.Label($"<color=#ffc552>▸</color> {q.steps[i].text(p)}", HudGui.Wrap);
                    else
                    {
                        GUILayout.Label("<color=#5d6570>▸ …</color>", HudGui.Wrap);
                        break; // what lies further ahead stays hidden
                    }
                }
                string reward = (q.jenny > 0 ? $"{q.jenny:N0} Jenny  " : "") + (q.xp > 0f ? $"{q.xp:0} XP" : "");
                if (reward.Length > 0) GUILayout.Label($"<size=11><color=#9aa4b2>Reward: {reward}</color></size>", HudGui.Small);
            }
            GUILayout.EndVertical();
            GUILayout.Space(6);
        }
    }
}
