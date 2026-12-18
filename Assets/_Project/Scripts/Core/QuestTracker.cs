using System;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Runs the quests (Quests): twice a second it starts any quest whose trigger has happened, advances steps that are
    /// done, and pays out. It also notices world events quests care about — the first time a Nen user fights you.
    /// A save from before quests existed catches up silently (no notices or pay-outs for what was already done).
    /// </summary>
    public class QuestTracker : MonoBehaviour
    {
        const float Interval = 0.5f;
        /// <summary>An opponent whose aura is this strong is plainly using Nen: fighting one starts the Nen story.</summary>
        public const float NenPresence = 20f;

        GameSession session;
        float timer;
        bool caughtUp;

        /// <summary>A quest started or finished (for the HUD and the log).</summary>
        public static event Action<string> QuestChanged;

        void Awake() => session = GetComponent<GameSession>();

        void Update()
        {
            if (session == null || session.Progression == null || session.TitleOpen) return;
            timer -= Time.unscaledDeltaTime;
            if (timer > 0f) return;
            timer = Interval;

            var p = session.Progression;
            if (!caughtUp)
            {
                caughtUp = true;
                // Pre-quest saves: bring the log up to date without a flood of notices or double rewards.
                bool legacy = p.State.quests.Count == 0 && (p.TrainingSessions > 0 || p.IsAuraAwakened);
                if (legacy)
                {
                    for (int i = 0; i < 10; i++) Evaluate(p, silent: true);
                    Quests.MarkCurrent(p);
                    return;
                }
                Quests.Migrate(p);
            }
            WatchForNen(p);
            WatchForYard(p);
            Evaluate(p, silent: false);
        }

        /// <summary>The opening's first goal: reaching the training grounds.</summary>
        void WatchForYard(ProgressionService p)
        {
            if (p.HasHeardStory(Opening.ReachedYard) || session.Player == null) return;
            var yard = Opening.Yard;
            if (yard == null) return;
            Vector3 to = yard.transform.position - session.Player.transform.position;
            to.y = 0f;
            if (to.magnitude > 30f) return;
            p.MarkStory(Opening.ReachedYard);
            session.PushNotice("The old training grounds: a gym shed, a running track, jumping pads and a fighting ring. Time to work.", 6f);
        }

        /// <summary>The first time someone who uses Nen fights you, you notice — and a quest begins.</summary>
        void WatchForNen(ProgressionService p)
        {
            if (p.HasHeardStory(Quests.SawNen) || p.IsAuraAwakened || session.Player == null) return;
            foreach (var e in EnemyController.All)
            {
                if (e == null || !e.IsActive || e.IsDummy || e.Presence < NenPresence) continue;
                if (Vector3.Distance(e.transform.position, session.Player.transform.position) > 15f) continue;
                p.MarkStory(Quests.SawNen);
                session.PushNotice($"The {e.DisplayName} is wrapped in something you can almost see. Every blow hits harder than it should…", 5f);
                return;
            }
        }

        void Evaluate(ProgressionService p, bool silent)
        {
            foreach (var q in Quests.All)
            {
                var entry = Quests.Entry(p, q.id);
                if (entry == null)
                {
                    if (!q.trigger(p)) continue;
                    entry = new QuestEntry { id = q.id };
                    p.State.quests.Add(entry);
                    if (!silent)
                    {
                        session.PushNotice($"New quest — {q.title}: {q.steps[0].text(p)}", 6f);
                        ImpactEffects.ChantBeat(1);
                    }
                    QuestChanged?.Invoke(q.id);
                }
                if (entry.done) continue;

                // Several steps can complete at once (an old save, or a big leap): walk them all.
                while (entry.step < q.steps.Length && q.steps[entry.step].done(p))
                {
                    var step = q.steps[entry.step];
                    entry.step++;
                    if (!silent) Pay(p, step.jenny, step.xp);
                    if (entry.step < q.steps.Length && !silent)
                        session.PushNotice($"{q.title}: {q.steps[entry.step].text(p)}", 5f);
                    QuestChanged?.Invoke(q.id);
                }
                if (entry.step >= q.steps.Length)
                {
                    entry.done = true;
                    if (!silent)
                    {
                        Pay(p, q.jenny, q.xp);
                        session.PushNotice($"Quest complete — {q.title}{Reward(q.jenny, q.xp)}", 6f);
                        HitFeedback.SlowMotion(0.6f, 0.4f);
                    }
                    QuestChanged?.Invoke(q.id);
                }
            }
        }

        static string Reward(long jenny, float xp)
        {
            if (jenny <= 0 && xp <= 0f) return ".";
            string parts = jenny > 0 ? $"{jenny:N0} Jenny" : "";
            if (xp > 0f) parts += (parts.Length > 0 ? ", " : "") + $"{xp:0} XP";
            return $"  (+{parts})";
        }

        void Pay(ProgressionService p, long jenny, float xp)
        {
            if (jenny > 0)
            {
                p.State.jenny += jenny;
                p.NotifyChanged();
                if (session.Player != null)
                    DamageNumbers.Callout(session.Player.transform.position + Vector3.up * 2.8f, $"+{jenny:N0} J");
            }
            if (xp > 0f && session.Player != null) Encounter.GrantXp(xp, session.Player.transform.position);
        }

        /// <summary>
        /// The quest the HUD follows: the latest running main quest (the story's newest thread — the ants over Nen over
        /// the exam), else the first running side quest.
        /// </summary>
        public static Quests.Quest? Tracked(ProgressionService p, out QuestEntry entry)
        {
            entry = null;
            // The player's own choice, while that quest is still open.
            string chosen = p.State.trackedQuest;
            if (!string.IsNullOrEmpty(chosen))
                foreach (var q in Quests.All)
                {
                    if (q.id != chosen) continue;
                    var e = Quests.Entry(p, q.id);
                    if (e != null && !e.done && e.step < q.steps.Length)
                    {
                        entry = e;
                        return q;
                    }
                }
            // Otherwise the newest main quest, then the oldest side quest.
            foreach (bool main in new[] { true, false })
                for (int i = 0; i < Quests.All.Length; i++)
                {
                    var q = Quests.All[main ? Quests.All.Length - 1 - i : i];
                    if (q.main != main) continue;
                    var e = Quests.Entry(p, q.id);
                    if (e == null || e.done || e.step >= q.steps.Length) continue;
                    entry = e;
                    return q;
                }
            return null;
        }
    }
}
