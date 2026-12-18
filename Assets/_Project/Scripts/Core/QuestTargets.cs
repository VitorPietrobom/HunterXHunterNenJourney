using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Where a quest step happens, for the HUD compass and the "(85 m NW)" hint: the arena post for a fight, the pier
    /// for fishing, the nearest unpicked moon-herb, the next uncleared ant camp. Null when the step has no one place
    /// (training anywhere), when the place is a secret (the hidden glade), or outside the area it's in.
    /// </summary>
    public static class QuestTargets
    {
        /// <summary>The tracked quest's current target and the words for it, or false.</summary>
        public static bool Tracked(ProgressionService p, out Vector3 at, out string label)
        {
            at = default;
            label = null;
            var q = QuestTracker.Tracked(p, out var entry);
            if (q == null || entry == null) return false;
            label = q.Value.title;
            return Where(p, q.Value.id, entry.step, out at);
        }

        public static bool Where(ProgressionService p, string quest, int step, out Vector3 at)
        {
            at = default;
            if (Areas.Current != Areas.Hometown) return false;
            Component target = quest switch
            {
                "start" => step switch
                {
                    0 => Opening.Yard,
                    1 or 2 => Opening.LiftRack,
                    _ => Find<ArenaController>(),
                },
                "hunter" => step == 0 ? Find<ArenaController>() : (Component)Opening.Booth,
                "street" or "tomo" when !(quest == "tomo" && step == 1) => Find<ArenaController>(),
                "tomo" => Person(HunterAwakening.Villager.Role.Kid),
                "oddjobs" => Find<JobBoard>(),
                "crossing" => Find<Ferry>(),
                "fishing" => Find<FishingSpot>(),
                "hermit" => step == 0 ? NextHerb(p) : Person(HunterAwakening.Villager.Role.Hermit),
                "quietfeet" => NearestDeer(),
                "errand" => Person(HunterAwakening.Villager.Role.Fisherman),
                "armwrestle" => step == 0 ? Opening.LiftRack : Person(HunterAwakening.Villager.Role.Dockworker),
                "nen" => step == 0 ? Find<Mentor>() : (Component)Opening.NenGrounds,
                "type" => Find<WaterDivination>(),
                "principles" => Opening.NenGrounds,
                "ants" => step switch
                {
                    0 => Find<Mentor>(),
                    1 => NextCamp(boss: false),
                    _ => NextCamp(boss: true),
                },
                _ => null,
            };
            if (target == null) return false;
            at = target.transform.position;
            return true;
        }

        static T Find<T>() where T : Object => Object.FindAnyObjectByType<T>();

        static Component Person(Villager.Role role)
        {
            foreach (var v in Object.FindObjectsByType<Villager>(FindObjectsSortMode.None))
                if (v.Kind == role) return v;
            return null;
        }

        static Component NextHerb(ProgressionService p) =>
            Nearest(Object.FindObjectsByType<MoonHerb>(FindObjectsSortMode.None), h => !p.HasHeardStory(h.MarkId));

        static Component NearestDeer() =>
            Nearest(Object.FindObjectsByType<Critter>(FindObjectsSortMode.None), c => c.IsDeer);

        static Component NextCamp(bool boss) => Nearest(Encounter.All.ToArray(), e => e.IsBoss == boss && !e.Cleared);

        static Component Nearest<T>(T[] all, System.Func<T, bool> wanted) where T : Component
        {
            var player = GameSession.Instance != null ? GameSession.Instance.Player : null;
            Vector3 from = player != null ? player.transform.position : Vector3.zero;
            T best = null;
            float bestD = float.MaxValue;
            foreach (var c in all)
            {
                if (c == null || !wanted(c)) continue;
                float d = (c.transform.position - from).sqrMagnitude;
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }
    }
}
