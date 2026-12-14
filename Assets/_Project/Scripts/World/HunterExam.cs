using System.Collections.Generic;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// The Hunter Exam (the open-world plan's Phase 2). Apply at the registration booth in town once your body passes
    /// the entry bar (Quests.ReadyForExam); an airship takes you to the exam grounds, where three phases test you:
    /// <list type="number">
    /// <item><b>The Marathon</b>: follow the examiner's route — checkpoints around a long circuit — before time runs out.
    /// The limit comes from the running speed the entry bar implies, so a candidate at the bar has to keep moving.</item>
    /// <item><b>The Wilds</b>: beasts of the exam grounds attack; defeat them all in time.</item>
    /// <item><b>The Final Duel</b>: one on one against a seasoned examinee.</item>
    /// </list>
    /// Run out of time or get knocked out and you fail: you're flown home and can apply again whenever you like — only
    /// your strength decides. Passing grants the Hunter License (story mark <see cref="Quests.Licensed"/>): the quest
    /// pays out, the post-exam Nen path and the ants' rumour open, and licensed Hunters earn 10% more XP.
    /// The exam is not saved midway: leaving the game during it counts as withdrawing.
    /// </summary>
    public class HunterExam : MonoBehaviour
    {
        public enum Stage { None, Marathon, Wilds, Duel }

        /// <summary>The exam grounds: an open stretch south-east of town (trees cleared at runtime).</summary>
        static readonly Vector3 Venue = new Vector3(110f, 0f, -80f);
        const float VenueClearRadius = 42f;
        const int Checkpoints = 8, Laps = 2;
        const float RouteRadiusX = 30f, RouteRadiusZ = 22f;
        const float WildsSeconds = 150f;
        public const float LicenseXpBonus = 1.1f;

        public static HunterExam Instance { get; private set; }
        public Stage Current { get; private set; }
        public bool Running => Current != Stage.None;

        GameSession session;
        PlayerContext player;
        readonly List<Vector3> route = new List<Vector3>();
        int nextCheckpoint;
        float timeLeft;
        bool timerRunning;
        readonly List<EnemyController> foes = new List<EnemyController>();
        readonly List<HatsuConstruct> markers = new List<HatsuConstruct>();
        Vector3 homePosition;
        float homeYaw;
        public Vector3 HomePosition => homePosition;
        public float HomeYaw => homeYaw;
        ExamBooth booth;
        static readonly Color ExamGold = new Color(1f, 0.82f, 0.35f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        void Awake()
        {
            Instance = this;
            session = GetComponent<GameSession>();
        }

        void Start()
        {
            ClearVenue();
            booth = ExamBooth.Build(BoothPosition(), this);
        }

        /// <summary>Next to the Hunter's Guide board in town (or near the start, if there's no board).</summary>
        static Vector3 BoothPosition()
        {
            var board = FindAnyObjectByType<GuideBoard>();
            Vector3 at = board != null ? board.transform.position + board.transform.right * 4.5f : new Vector3(6f, 0f, 4f);
            return Ground(at);
        }

        /// <summary>The ground under a point (scenery and characters ignored).</summary>
        static Vector3 Ground(Vector3 at)
        {
            var hits = Physics.RaycastAll(new Vector3(at.x, 60f, at.z), Vector3.down, 120f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MinValue;
            foreach (var h in hits)
                if (!(h.collider is CharacterController) && h.point.y > best && h.point.y < 20f) best = h.point.y;
            return new Vector3(at.x, best > float.MinValue ? best : 0f, at.z);
        }

        static void ClearVenue()
        {
            var scenery = GameObject.Find("Scenery");
            if (scenery == null) return;
            foreach (Transform child in scenery.transform)
            {
                if (child.name == "Hill") continue;
                Vector3 d = child.position - Venue;
                d.y = 0f;
                if (d.magnitude < VenueClearRadius) child.gameObject.SetActive(false);
            }
        }

        /// <summary>The time the Marathon allows: the route at the entry bar's running speed, with a little slack.</summary>
        public static float MarathonLimit()
        {
            float lap = 0f;
            var points = RoutePoints();
            for (int i = 0; i < points.Count; i++) lap += Vector3.Distance(points[i], points[(i + 1) % points.Count]);
            return lap * Laps / (StatEffects.RunSpeed(Quests.ExamSpeed) * 0.9f) + 8f;
        }

        static List<Vector3> RoutePoints()
        {
            var points = new List<Vector3>();
            for (int i = 0; i < Checkpoints; i++)
            {
                float a = i * Mathf.PI * 2f / Checkpoints;
                points.Add(Venue + new Vector3(Mathf.Cos(a) * RouteRadiusX, 0f, Mathf.Sin(a) * RouteRadiusZ));
            }
            return points;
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
                      $"(you: {p.GetAttribute(AttributeId.Strength):0.0} / {p.GetAttribute(AttributeId.Speed):0.0} / {p.GetAttribute(AttributeId.Endurance):0.0}).";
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
            player = applicant;
            var p = session.Progression;
            p.State.examAttempts++;
            homePosition = player.transform.position;
            homeYaw = player.transform.eulerAngles.y;
            player.Health.Died += OnKnockedOut;
            player.Health.RestoreFull();
            player.Vitals.RestoreFull();
            DialogueBox.Play("Exam registration", new[]
            {
                p.State.examAttempts > 1
                    ? $"Back again? Good. Attempt number {p.State.examAttempts} — the exam doesn't care how many times you've tried, only whether you pass."
                    : "Application accepted. An airship leaves for the exam grounds right now.",
                "Three trials. Fail any of them and you go home. Pass all three and you leave as a Hunter.",
            }, () =>
            {
                var start = RoutePoints();
                Vector3 heading = start[1] - start[0];
                player.Motor.Teleport(Ground(start[0]) + Vector3.up * 1.05f, Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg);
                StartMarathon();
            });
        }

        // ------------------------------------------------------------------ Phases

        void StartMarathon()
        {
            Current = Stage.Marathon;
            route.Clear();
            for (int lap = 0; lap < Laps; lap++)
                foreach (var point in RoutePoints()) route.Add(Ground(point));
            route.Add(route[0]); // the finish: back where you started
            nextCheckpoint = 1;
            timeLeft = MarathonLimit();
            timerRunning = false;
            ShowMarkers();
            DialogueBox.Play("Examiner", new[]
            {
                "First trial: the Marathon. Follow my route — the glowing rings — around the grounds, twice.",
                $"You have {timeLeft:0} seconds. Fall behind and you're out. Go!",
            }, () => timerRunning = true);
        }

        void StartWilds()
        {
            Current = Stage.Wilds;
            ClearMarkers();
            timeLeft = WildsSeconds;
            timerRunning = false;
            DialogueBox.Play("Examiner", new[]
            {
                "Second trial: the Wilds. The beasts of these grounds don't like visitors.",
                $"Take down every one of them within {WildsSeconds:0} seconds.",
            }, () =>
            {
                timerRunning = true;
                for (int i = 0; i < 4; i++)
                {
                    float a = (i + 0.5f) * Mathf.PI * 0.5f;
                    var at = Ground(Venue + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 11f);
                    var beast = Spawn("Exam Beast", at, new RivalTier
                    {
                        id = "exam_beast", displayName = "Exam Beast", maxHealth = 150f, moveSpeed = 3.8f, attackDamage = 12f,
                        telegraphTime = 0.75f, recoveryTime = 1.0f, attackCooldown = 1.6f, baseGuardChance = 0.05f,
                        damageReduction = 0f, presence = 8f, attackRange = 2.2f, xp = 15f,
                    }, Beast);
                    foes.Add(beast);
                }
            });
        }

        void StartDuel()
        {
            Current = Stage.Duel;
            timerRunning = false;
            DialogueBox.Play("Examiner", new[]
            {
                "Final trial. One opponent, one on one: an examinee who's passed this far before.",
                "No time limit. The one still standing passes.",
            }, () =>
            {
                var at = Ground(player.transform.position + player.transform.forward * 8f);
                foes.Add(Spawn("Examinee", at, new RivalTier
                {
                    id = "examinee", displayName = "Seasoned Examinee", maxHealth = 380f, moveSpeed = 4.2f, attackDamage = 22f,
                    telegraphTime = 0.62f, recoveryTime = 0.8f, attackCooldown = 1.0f, baseGuardChance = 0.3f,
                    damageReduction = 0.15f, presence = 12f, attackRange = 2.1f, xp = 60f,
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
            if (body == null)
            {
                EnemyController template = null;
                foreach (var e in FindObjectsByType<EnemyController>(FindObjectsInactive.Exclude))
                    if (e.name == "Sparring Rival") template = e;
                if (template != null)
                {
                    host = Instantiate(template.gameObject, at + Vector3.up * 1.05f, facing);
                    host.SetActive(true);
                }
            }
            if (host == null)
            {
                host = (body ?? Beast)();
                host.transform.SetPositionAndRotation(at + Vector3.up * 0.05f, facing);
            }
            host.name = name;
            var enemy = host.GetComponent<EnemyController>() ?? host.AddComponent<EnemyController>();
            enemy.ApplyTier(tier);
            enemy.Defeated += () => OnFoeDefeated(enemy, tier.xp);
            enemy.Engage(player.Combat);
            return enemy;
        }

        /// <summary>A four-legged beast of the exam grounds: hunched body, horned head, glowing eyes.</summary>
        static GameObject Beast()
        {
            var host = new GameObject("Exam Beast");
            var cc = host.AddComponent<CharacterController>();
            cc.height = 1.4f;
            cc.radius = 0.6f;
            cc.center = Vector3.up * (0.7f + cc.skinWidth);
            host.AddComponent<Health>();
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
                if (f != null) Destroy(f.gameObject, delay);
            foes.Clear();
        }

        // ------------------------------------------------------------------ Results

        void OnKnockedOut() => Fail("You were knocked out.");

        void Fail(string why)
        {
            if (!Running) return;
            End();
            player.Health.RestoreFraction(0.6f);
            player.Motor.Teleport(homePosition + Vector3.up * 0.1f, homeYaw);
            DialogueBox.Play("Examiner", new[]
            {
                $"{why} You fail this year's exam.",
                "Train, and apply again whenever you think you're ready. The exam will be here.",
            });
        }

        void Pass()
        {
            var p = session.Progression;
            End();
            p.MarkStory(Quests.Licensed);
            p.NotifyChanged();
            player.Motor.Teleport(homePosition + Vector3.up * 0.1f, homeYaw);
            session.Save();
            HitFeedback.SlowMotion(0.5f, 0.8f);
            DialogueBox.Play("Chairman Netero", new[]
            {
                $"Congratulations. You pass. From today you are a Hunter, {p.Hunter.name}.",
                "This card opens doors most people never see. Licensed Hunters learn faster from every fight they win (+10% XP).",
                "And there's more to being a Hunter than strength. Keep your eyes open — you'll find out what I mean.",
            });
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
            string timer = Current == Stage.Duel || !timerRunning ? "" : $"   <color={(timeLeft < 15f ? "#ff7766" : "#ffc552")}>{timeLeft:0}s</color>";
            GUI.Label(new Rect(r.x, r.y + 8, w, 20), title, HudGui.Center);
            GUI.Label(new Rect(r.x, r.y + 32, w, 24), $"<b>{goal}</b>{timer}", HudGui.Center);
        }
    }
}
