using UnityEngine;
using UnityEngine.SceneManagement;

namespace HunterAwakening
{
    /// <summary>
    /// The world is split into areas, one Unity scene each, joined by paid travel (the ferry): the hometown island,
    /// the Woods (the ants' camps and castle) and the Hunter Exam site. The save remembers which area you're in;
    /// the exam site is never saved as your area (leaving mid-exam puts you back home).
    /// </summary>
    public static class Areas
    {
        public const string Hometown = "hometown", Woods = "woods", Exam = "exam";

        public static string SceneFor(string area) => area switch
        {
            Woods => "TheWoods",
            Exam => "ExamSite",
            _ => "Hometown",
        };

        public static string DisplayName(string area) => area switch
        {
            Woods => "the Woods",
            Exam => "the Hunter Exam site",
            _ => "Whale Cove",
        };

        /// <summary>The area the save says you're in (old saves from the single-map days count as the hometown).</summary>
        public static string Of(PlayerState state) => string.IsNullOrEmpty(state.area) ? Hometown : state.area;

        /// <summary>The area whose scene is loaded (null outside any area scene, e.g. an old test scene).</summary>
        public static string Current
        {
            get
            {
                string scene = SceneManager.GetActiveScene().name;
                foreach (var area in new[] { Hometown, Woods, Exam })
                    if (SceneFor(area) == scene) return area;
                return null;
            }
        }

        public static bool SceneAvailable(string area) => Application.CanStreamedLevelBeLoaded(SceneFor(area));

        /// <summary>Where to put the player when the next area scene loads (an <see cref="AreaSpawn"/> id).</summary>
        public static string PendingSpawn { get; private set; }
        /// <summary>The next load of the exam site starts the exam.</summary>
        public static bool PendingExam { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            PendingSpawn = null;
            PendingExam = false;
        }

        public static string TakePendingSpawn()
        {
            var spawn = PendingSpawn;
            PendingSpawn = null;
            return spawn;
        }

        public static bool TakePendingExam()
        {
            bool exam = PendingExam;
            PendingExam = false;
            return exam;
        }

        /// <summary>Saves, then loads another area and arrives at the named spawn point.</summary>
        public static void Travel(string area, string spawn)
        {
            var session = GameSession.Instance;
            if (session == null) return;
            if (!SceneAvailable(area))
            {
                session.PushNotice($"{DisplayName(area)} isn't built yet (Hunter Awakening → Build All Areas).", 5f);
                return;
            }
            PendingSpawn = spawn;
            PendingExam = area == Exam;
            session.TravelTo(area);
        }
    }
}
