using System.Collections.Generic;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// The Hunter Exam (the open-world plan's Phase 2). Apply at the registration booth in the hometown once your body
    /// passes the entry bar (Quests.ReadyForExam); you're taken to the exam site (its own scene, laid out by an
    /// <see cref="ExamCourse"/>), where three phases test you:
    /// <list type="number">
    /// <item><b>The Marathon</b>: run the examiner's route — checkpoints down the long tunnel and up the stairs — before
    /// time runs out. The limit comes from the running speed the entry bar implies, so a candidate at the bar has to keep moving.</item>
    /// <item><b>The Wilds</b>: beasts of the swamp attack; defeat them all in time. When the first wave falls, a second
    /// comes in behind its alpha, and the clock gets a little more time.</item>
    /// <item><b>The Final Duel</b>: one on one against a seasoned examinee on top of the tower, who strings attacks
    /// together and throws power strikes that crush a guard.</item>
    /// </list>
    /// Run out of time or get knocked out and you fail: you're sent home and can apply again whenever you like — only
    /// your strength decides. Passing grants the Hunter License (story mark <see cref="Quests.Licensed"/>): the quest
    /// pays out and licensed Hunters earn 10% more XP. The License is a bonus, never a gate: Nen and the ants' rumour
    /// also open without it (the Veteran Hunter at the arena post), and it only opens them early for a Hunter who
    /// took the exam first.
    /// The exam is not saved midway: leaving the game during it counts as withdrawing (the save stays in the hometown).
    /// </summary>
    public class HunterExam : MonoBehaviour
    {
        public enum Stage { None, Marathon, Wilds, Duel }

        const float WildsSeconds = 120f;
        /// <summary>Seconds added to the clock when the second wave arrives.</summary>
        const float SecondWaveSeconds = 75f;
        int wildsWave;
        public const float LicenseXpBonus = 1.1f;

        public static HunterExam Instance { get; private set; }
        public Stage Current { get; private set; }
        public bool Running => Current != Stage.None;
        /// <summary>True while the current trial's clock is running (after its briefing).</summary>
        public bool Timing => timerRunning;
        public float TimeLeft => timeLeft;

        GameSession session;
        PlayerContext player;
        readonly List<Vector3> route = new List<Vector3>();
        int nextCheckpoint;
        float timeLeft;
        bool timerRunning;
        readonly List<EnemyController> foes = new List<EnemyController>();
        readonly List<HatsuConstruct> markers = new List<HatsuConstruct>();
        ExamCourse course;
        static readonly Color ExamGold = new Color(1f, 0.82f, 0.35f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        void Awake()
        {
            Instance = this;
            session = GetComponent<GameSession>();
        }

        /// <summary>Arriving at the exam site for the exam starts it.</summary>
        void Start()
        {
            if (Areas.Current != Areas.Exam || !Areas.TakePendingExam()) return;
            player = session.Player;
            course = FindAnyObjectByType<ExamCourse>();
            if (player == null || course == null || course.Checkpoints.Length < 2)
            {
                Debug.LogWarning("[Hunter Awakening] The exam site has no course; sending the candidate home.");
                Areas.Travel(Areas.Hometown, AreaSpawn.ExamReturn);
                return;
            }
            player.Health.Died += OnKnockedOut;
            player.Health.RestoreFull();
            player.Vitals.RestoreFull();
            StartMarathon();
        }

        /// <summary>The ground under a point (characters ignored): the highest surface below <paramref name="ceiling"/>
        /// (default: just above the point, so a tunnel roof or the tower's top doesn't count from below).</summary>
        static Vector3 Ground(Vector3 at, float? ceiling = null)
        {
            float top = (ceiling ?? at.y) + 2.5f;
            var hits = Physics.RaycastAll(new Vector3(at.x, top, at.z), Vector3.down, 200f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MinValue;
            foreach (var h in hits)
                if (!(h.collider is CharacterController) && h.point.y > best) best = h.point.y;
            return new Vector3(at.x, best > float.MinValue ? best : at.y, at.z);
        }

        /// <summary>The time the Marathon allows: the route at the entry bar's running speed (with a little slack).</summary>
        public static float MarathonLimit(float routeLength) => routeLength / (StatEffects.RunSpeed(Quests.ExamSpeed) * 0.97f) + 3f;

        static float Length(List<Vector3> points)
        {
            float length = 0f;
            for (int i = 1; i < points.Count; i++) length += Vector3.Distance(points[i - 1], points[i]);
            return length;
        }

        // ------------------------------------------------------------------ Applying

        public bool CanApply(out string why)
        {
            var p = session.Progression;
            if (p.HasHeardStory(Quests.Licensed)) { why = "You already hold a Hunter License."; return false; }
            if (Running) { why = "The exam is under way."; return false; }
            if (!Quests.ReadyForExam(p))
            {
                why = $"Applicants need Strength, Speed and Endurance {Quests.ExamStrength:0} " +
                      $"(you: {p.GetAttribute(AttributeId.Strength):0.0} / {p.GetAttribute(AttributeId.Speed):0.0} / {p.GetAttribute(AttributeId.Endurance):0.0})" +
                      (p.BestSparringTime(Quests.ExamFightTier) > 0f ? "." : $", and a win over the {Quests.ExamFightName} at the arena post.");
                return false;
            }
            int wait = p.State.examRetryAfterSessions - p.TrainingSessions;
            if (wait > 0)
            {
                why = $"You failed last time. The examiners want to see more training first ({wait} more session{(wait == 1 ? "" : "s")}).";
                return false;
            }
            why = null;
            return true;
        }

        public void Apply(PlayerContext applicant)
        {
            if (!CanApply(out var why))
            {
                session.PushNotice(why, 3f);
                return;
            }
            var p = session.Progression;
            p.State.examAttempts++;
            DialogueBox.Play("Exam registration", new[]
            {
                p.State.examAttempts > 1
                    ? $"Back again? Good. Attempt number {p.State.examAttempts} — the exam doesn't care how many times you've tried, only whether you pass."
                    : "Application accepted. An airship leaves for the exam grounds right now.",
                "Three trials. Fail any of them and you go home. Pass all three and you leave as a Hunter.",
            }, () => Areas.Travel(Areas.Exam, AreaSpawn.ExamStart));
        }

        // ------------------------------------------------------------------ Phases

        void StartMarathon()
        {
            Current = Stage.Marathon;
            route.Clear();
            route.Add(player.transform.position);
            foreach (var point in course.Checkpoints) route.Add(point.position);
            nextCheckpoint = 1;
            timeLeft = MarathonLimit(Length(route));
            timerRunning = false;
            ShowMarkers();
            DialogueBox.Play("Examiner", new[]
            {
                "First trial: the Marathon. Follow my route — the glowing rings — down the tunnel and out the other side.",
                $"You have {timeLeft:0} seconds. Fall behind and you're out. Go!",
            }, () => timerRunning = true);
        }

        void StartWilds()
        {
            Current = Stage.Wilds;
            wildsWave = 1;
            ClearMarkers();
            timeLeft = WildsSeconds;
            timerRunning = false;
            DialogueBox.Play("Examiner", new[]
            {
                "Second trial: the Wilds. This swamp is their home, and its beasts don't like visitors.",
                $"Take down every one of them within {WildsSeconds:0} seconds.",
            }, () =>
            {
                timerRunning = true;
                foreach (var point in course.BeastSpawns)
                    foes.Add(Spawn("Exam Beast", Ground(point.position), ExamBeast(), Beast));
            });
        }

        static RivalTier ExamBeast() => new RivalTier
        {
            id = "exam_beast", displayName = "Exam Beast", maxHealth = 210f, moveSpeed = 4.2f, attackDamage = 16f,
            telegraphTime = 0.68f, recoveryTime = 0.9f, attackCooldown = 1.3f, baseGuardChance = 0.08f,
            damageReduction = 0f, presence = 8f, attackRange = 2.2f, xp = 15f,
        };

        /// <summary>The second wave: the pack comes back behind a bigger beast that hits harder and lunges with power strikes.</summary>
        void SecondWave()
        {
            wildsWave = 2;
            timeLeft += SecondWaveSeconds;
            session.PushNotice($"A howl from deeper in the swamp. More of them, and something bigger. (+{SecondWaveSeconds:0}s)", 4f);
            var spawns = course.BeastSpawns;
            for (int i = 0; i < spawns.Length; i++)
            {
                if (i == 0)
                {
                    var alpha = Spawn("Swamp Alpha", Ground(spawns[i].position), new RivalTier
                    {
                        id = "exam_alpha", displayName = "Swamp Alpha", maxHealth = 460f, moveSpeed = 4f, attackDamage = 26f,
                        telegraphTime = 0.75f, recoveryTime = 1f, attackCooldown = 1.2f, baseGuardChance = 0.1f,
                        damageReduction = 0.15f, presence = 14f, attackRange = 2.6f, xp = 45f, chain = 2, powerChance = 0.3f,
                    }, Beast);
                    alpha.transform.localScale = Vector3.one * 1.3f;
                    Physics.SyncTransforms();
                    foes.Add(alpha);
                }
                else if (i < 3) foes.Add(Spawn("Exam Beast", Ground(spawns[i].position), ExamBeast(), Beast));
            }
        }

        void StartDuel()
        {
            Current = Stage.Duel;
            timerRunning = false;
            DialogueBox.Play("Examiner", new[]
            {
                "Final trial, on top of the tower. One opponent, one on one: an examinee who's passed this far before.",
                "No time limit. The one still standing passes.",
            }, () =>
            {
                if (course.DuelSpot != null)
                    player.Motor.Teleport(course.DuelSpot.position + Vector3.up * 1.05f, course.DuelSpot.eulerAngles.y);
                Vector3 at = course.ExamineeSpot != null ? course.ExamineeSpot.position : player.transform.position + player.transform.forward * 8f;
                foes.Add(Spawn("Examinee", Ground(at, player.transform.position.y), new RivalTier
                {
                    id = "examinee", displayName = "Seasoned Examinee", maxHealth = 560f, moveSpeed = 4.5f, attackDamage = 28f,
                    telegraphTime = 0.56f, recoveryTime = 0.72f, attackCooldown = 0.85f, baseGuardChance = 0.4f,
                    damageReduction = 0.2f, presence = 18f, attackRange = 2.1f, xp = 80f, chain = 3, powerChance = 0.2f,
                }, null));
            });
        }

        /// <summary>
        /// An opponent engaged with the player at once. With no body builder it's a copy of the sparring rival (a real
        /// animated fighter); a builder makes a figure from primitives instead.
        /// </summary>
        EnemyController Spawn(string name, Vector3 at, RivalTier tier, System.Func<GameObject> body)
        {
            Vector3 look = player.transform.position - at;
            look.y = 0f;
            var facing = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look) : Quaternion.identity;
            GameObject host = null;
            if (body == null && course != null && course.Examinee != null)
            {
                // The site keeps an animated fighter (the rival's model) switched off until the duel.
                host = course.Examinee.gameObject;
                host.transform.SetPositionAndRotation(at + Vector3.up * 1.05f, facing);
                host.SetActive(true);
            }
            if (host == null)
            {
                host = (body ?? Beast)();
                host.transform.SetPositionAndRotation(at + Vector3.up * 0.05f, facing);
            }
            host.name = name;
            // A CharacterController keeps its own physics position (transforms don't auto-sync): without this a beast
            // built at the origin snaps back there on its first move — 360 m from the swamp, where no one sees it.
            Physics.SyncTransforms();
            var enemy = host.GetComponent<EnemyController>() ?? host.AddComponent<EnemyController>();
            enemy.ApplyTier(tier);
            enemy.Defeated += () => OnFoeDefeated(enemy, tier.xp);
            enemy.Engage(player.Combat);
            return enemy;
        }

        /// <summary>
        /// A swamp beast: a copy of the site's modelled beast (SM_SwampBeast, animated by <see cref="BeastAnimator"/>),
        /// or, if the model is missing, a figure built from primitives.
        /// </summary>
        GameObject Beast()
        {
            var host = new GameObject("Exam Beast");
            var cc = host.AddComponent<CharacterController>();
            cc.height = 1.5f;
            cc.radius = 0.65f;
            cc.center = Vector3.up * (0.75f + cc.skinWidth);
            host.AddComponent<Health>();
            if (course != null && course.BeastModel != null)
            {
                var model = Instantiate(course.BeastModel, host.transform, false);
                model.name = "Model";
                model.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                model.SetActive(true);
                host.AddComponent<BeastAnimator>().SetModel(model.transform);
                return host;
            }
            var hide = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.32f, 0.22f, 0.15f) };
            var dark = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.12f, 0.09f, 0.07f) };
            var bone = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.85f, 0.8f, 0.68f) };
            var eyes = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(1f, 0.55f, 0.15f) };
            var t = host.transform;
            Part(PrimitiveType.Capsule, t, new Vector3(0f, 0.85f, -0.05f), new Vector3(0.8f, 0.75f, 0.8f), hide, Quaternion.Euler(80f, 0f, 0f));
            Part(PrimitiveType.Sphere, t, new Vector3(0f, 1.15f, 0.25f), new Vector3(0.85f, 0.6f, 0.7f), dark); // shoulder hump
            Part(PrimitiveType.Sphere, t, new Vector3(0f, 0.95f, 0.82f), new Vector3(0.48f, 0.42f, 0.55f), hide); // head
            Part(PrimitiveType.Cube, t, new Vector3(0f, 0.85f, 1.1f), new Vector3(0.3f, 0.2f, 0.3f), dark); // snout
            Part(PrimitiveType.Capsule, t, new Vector3(-0.2f, 1.22f, 0.9f), new Vector3(0.07f, 0.22f, 0.07f), bone, Quaternion.Euler(-35f, 0f, -20f));
            Part(PrimitiveType.Capsule, t, new Vector3(0.2f, 1.22f, 0.9f), new Vector3(0.07f, 0.22f, 0.07f), bone, Quaternion.Euler(-35f, 0f, 20f));
            Part(PrimitiveType.Sphere, t, new Vector3(-0.13f, 1.0f, 1.07f), Vector3.one * 0.07f, eyes);
            Part(PrimitiveType.Sphere, t, new Vector3(0.13f, 1.0f, 1.07f), Vector3.one * 0.07f, eyes);
            foreach (var (x, z) in new[] { (-0.28f, 0.45f), (0.28f, 0.45f), (-0.28f, -0.5f), (0.28f, -0.5f) })
                Part(PrimitiveType.Capsule, t, new Vector3(x, 0.32f, z), new Vector3(0.18f, 0.34f, 0.18f), dark);
            return host;
        }

        static void Part(PrimitiveType type, Transform parent, Vector3 local, Vector3 scale, Material material, Quaternion? rotation = null)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localScale = scale;
            if (rotation.HasValue) go.transform.localRotation = rotation.Value;
            go.GetComponent<Renderer>().sharedMaterial = material;
        }

        void OnFoeDefeated(EnemyController foe, float xp)
        {
            Encounter.GrantXp(xp, foe.transform.position);
            if (!Running) return;
            foreach (var f in foes)
                if (f != null && !f.IsDefeated) return;
            if (Current == Stage.Wilds && wildsWave < 2 && course.BeastSpawns.Length > 0)
            {
                ClearFoes(3f); // the first wave's bodies, after a moment
                SecondWave();
                return;
            }
            ClearFoes(0.8f);
            if (Current == Stage.Wilds) StartDuel();
            else if (Current == Stage.Duel) Pass();
        }

        void Update()
        {
            if (!Running || player == null) return;
            if (timerRunning && !DialogueBox.IsOpen && !session.Paused)
            {
                timeLeft -= Time.deltaTime;
                if (timeLeft <= 0f)
                {
                    Fail(Current == Stage.Marathon ? "You fell behind the examiner." : "Time ran out before the beasts went down.");
                    return;
                }
            }
            if (Current == Stage.Marathon && timerRunning) TickMarathon();
        }

        void TickMarathon()
        {
            Vector3 d = route[nextCheckpoint] - player.transform.position;
            d.y = 0f;
            if (d.magnitude > 3.2f) return;
            nextCheckpoint++;
            ImpactEffects.ChantBeat(0);
            if (nextCheckpoint >= route.Count)
            {
                session.PushNotice($"Marathon complete with {timeLeft:0} seconds to spare.", 3f);
                StartWilds();
                return;
            }
            ShowMarkers();
        }

        /// <summary>The next checkpoint glows bright, the one after dimly; the rest aren't shown.</summary>
        void ShowMarkers()
        {
            ClearMarkers();
            for (int i = 0; i < 2 && nextCheckpoint + i < route.Count; i++)
            {
                var ring = HatsuConstruct.Create(HatsuConstruct.Shape.Ring, route[nextCheckpoint + i], new Vector3(2.6f, 1f, 2.6f),
                    i == 0 ? ExamGold : ExamGold * 0.5f, 9999f);
                ring.SetGlow(i == 0 ? 2f : 0.8f);
                markers.Add(ring);
                if (i == 0)
                {
                    var beacon = HatsuConstruct.Create(HatsuConstruct.Shape.Pillar, route[nextCheckpoint], new Vector3(0.5f, 6f, 0.5f), ExamGold, 9999f);
                    beacon.SetGlow(0.6f);
                    markers.Add(beacon);
                }
            }
        }

        void ClearMarkers()
        {
            foreach (var m in markers)
                if (m != null) m.End();
            markers.Clear();
        }

        void ClearFoes(float delay)
        {
            foreach (var f in foes)
                if (f != null)
                {
                    if (course != null && f == course.Examinee) f.gameObject.SetActive(false);
                    else Destroy(f.gameObject, delay);
                }
            foes.Clear();
        }

        // ------------------------------------------------------------------ Results

        void OnKnockedOut() => Fail("You were knocked out.");

        void Fail(string why)
        {
            if (!Running) return;
            End();
            player.Health.RestoreFraction(0.6f);
            var p = session.Progression;
            p.State.examRetryAfterSessions = p.TrainingSessions + Quests.ExamRetrySessions;
            DialogueBox.Play("Examiner", new[]
            {
                $"{why} You fail this year's exam.",
                $"Most do. Train — at least {Quests.ExamRetrySessions} more sessions — and the booth will take you again.",
            }, () => Areas.Travel(Areas.Hometown, AreaSpawn.ExamReturn));
        }

        void Pass()
        {
            var p = session.Progression;
            End();
            p.MarkStory(Quests.Licensed);
            p.NotifyChanged();
            session.Save();
            HitFeedback.SlowMotion(0.5f, 0.8f);
            DialogueBox.Play("Chairman Netero", new[]
            {
                $"Congratulations. You pass. From today you are a Hunter, {p.Hunter.name}.",
                "This card opens doors most people never see. Licensed Hunters learn faster from every fight they win (+10% XP).",
                "And there's more to being a Hunter than strength. Keep your eyes open — you'll find out what I mean.",
            }, () => Areas.Travel(Areas.Hometown, AreaSpawn.ExamReturn));
        }

        void End()
        {
            Current = Stage.None;
            timerRunning = false;
            ClearMarkers();
            ClearFoes(0f);
            if (player != null) player.Health.Died -= OnKnockedOut;
        }

        void OnDestroy()
        {
            if (player != null) player.Health.Died -= OnKnockedOut;
            if (Instance == this) Instance = null;
        }

        // ------------------------------------------------------------------ HUD

        void OnGUI()
        {
            if (!Running || session.InputBlocked) return;
            HudGui.Use();
            const float w = 420f, h = 64f;
            var r = new Rect((Screen.width - w) / 2f, 14f, w, h);
            HudGui.Panel(r);
            string title = Current switch
            {
                Stage.Marathon => "HUNTER EXAM · 1/3 · THE MARATHON",
                Stage.Wilds => "HUNTER EXAM · 2/3 · THE WILDS",
                _ => "HUNTER EXAM · 3/3 · THE FINAL DUEL",
            };
            string goal = Current switch
            {
                Stage.Marathon => $"Checkpoint {Mathf.Min(nextCheckpoint, route.Count - 1)}/{route.Count - 1}",
                Stage.Wilds => $"Beasts left: {foes.FindAll(f => f != null && !f.IsDefeated).Count}",
                _ => "Defeat the examinee",
            };
            string timer = Current == Stage.Duel || !timerRunning ? "" : $"   <color={(timeLeft < 15f ? "#ff8a80" : "#d9a45b")}>{timeLeft:0}s</color>";
            GUI.Label(new Rect(r.x, r.y + 8, w, 20), title, HudGui.Center);
            GUI.Label(new Rect(r.x, r.y + 32, w, 24), $"<b>{goal}</b>{timer}", HudGui.Center);
        }
    }
}
