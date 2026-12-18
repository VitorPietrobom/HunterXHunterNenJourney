using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// The first minutes of a new game: you step off the ferry onto Whale Cove's pier, the captain sends you up the
    /// road to the old training grounds, and "A Hunter's Dream" walks you through your first workout from there.
    /// Plays once per save (story mark <see cref="Seen"/>); nothing about Nen.
    /// </summary>
    public static class Opening
    {
        public const string Seen = "opening_seen";
        /// <summary>Marked by the quest tracker when you first reach the training grounds.</summary>
        public const string ReachedYard = "reached_yard";

        static readonly string[] CaptainLines =
        {
            "End of the line: Whale Cove. Mind your step on the gangplank, the boards are slick.",
            "Come to make something of yourself, have you? Whale Cove's a fine place to start. Nobody here knows your name yet.",
            "Take the road up past the village to the old training grounds. Lift, run, jump. Build a body worth something.",
            "There's a fighting post up there too. Locals test themselves against all comers, and the good ones get paid for it.",
            "Some say the best fighters who pass through here can do things no ordinary body should. Keep your eyes open, kid.",
        };

        public static void Play(GameSession session)
        {
            if (session == null || session.Progression == null || session.Progression.HasHeardStory(Seen)) return;
            session.Progression.MarkStory(Seen);
            var spawn = AreaSpawn.Find(AreaSpawn.Dock);
            if (spawn != null && session.Player != null)
                session.Player.Motor.Teleport(spawn.transform.position + Vector3.up * 1.05f, spawn.transform.eulerAngles.y);
            DialogueBox.Play("Ferry Captain", CaptainLines, () =>
                session.PushNotice("Follow the road up through the village to the training grounds.", 6f));
        }

        /// <summary>The training grounds' start point, for "how far is it" hints (null outside the hometown).</summary>
        public static AreaSpawn Yard => Areas.Current != Areas.Hometown ? null : cachedYard != null ? cachedYard : cachedYard = AreaSpawn.Find(AreaSpawn.Start);
        static AreaSpawn cachedYard;

        /// <summary>The Lift Rack, for the first-workout hint (null outside the hometown).</summary>
        public static LiftDrill LiftRack => Areas.Current != Areas.Hometown ? null
            : cachedLift != null ? cachedLift : cachedLift = Object.FindAnyObjectByType<LiftDrill>();
        static LiftDrill cachedLift;

        /// <summary>The Hunter Exam registration booth in the plaza, for directions (null outside the hometown).</summary>
        public static ExamBooth Booth => Areas.Current != Areas.Hometown ? null
            : cachedBooth != null ? cachedBooth : cachedBooth = Object.FindAnyObjectByType<ExamBooth>();
        static ExamBooth cachedBooth;

        /// <summary>The Meditation Stone at the Nen grounds, for directions (null outside the hometown).</summary>
        public static AwakeningStone NenGrounds => Areas.Current != Areas.Hometown ? null
            : cachedStone != null ? cachedStone : cachedStone = Object.FindAnyObjectByType<AwakeningStone>(FindObjectsInactive.Include);
        static AwakeningStone cachedStone;

        /// <summary>" (85 m W)" to the Nen grounds, or "".</summary>
        public static string NenGroundsBearing => NenGrounds != null ? Bearing(NenGrounds.transform.position, 12f) : "";

        /// <summary>"  (120 m N)" from the player to a point, or "" when there's no player or it's close.</summary>
        public static string Bearing(Vector3 target, float hideWithin = 6f)
        {
            var player = GameSession.Instance != null ? GameSession.Instance.Player : null;
            if (player == null) return "";
            Vector3 to = target - player.transform.position;
            to.y = 0f;
            if (to.magnitude < hideWithin) return "";
            string[] names = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
            float bearing = (Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg + 360f + 22.5f) % 360f;
            return $"  <color=#b9b3a6>({to.magnitude:0} m {names[(int)(bearing / 45f) % 8]})</color>";
        }
    }
}
