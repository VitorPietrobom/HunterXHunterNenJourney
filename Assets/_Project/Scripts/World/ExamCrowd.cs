using System.Collections.Generic;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// The other candidates and the examiner at the exam site. They wait on the plaza; when the Marathon's clock
    /// starts the examiner runs the route at a pace that finishes in time (follow him and you pass), the candidates
    /// around him, some faster, some slower, some giving up along the way. During the Wilds the examiner watches
    /// from the clearing's edge; for the Duel he stands on the tower top.
    /// </summary>
    public class ExamCrowd : MonoBehaviour
    {
        [SerializeField] Transform[] candidates = new Transform[0];
        [SerializeField] Transform examiner;
        [SerializeField] Transform gather;
        [SerializeField] Transform examinerWilds;
        [SerializeField] Transform examinerDuel;

        class Runner
        {
            public Transform t;
            public Vector3 home;
            public float pace, quitAt, lateral, delay, travelled, homeLength;
            public bool stopped, arrived;
            public Vector3 gatherAt;
        }

        readonly List<Runner> runners = new List<Runner>();
        Runner lead;
        readonly List<Vector3> path = new List<Vector3>();
        readonly List<float> along = new List<float>();
        float routeLength, clock;
        bool started;
        HunterExam.Stage lastStage = HunterExam.Stage.None;

#if UNITY_EDITOR
        public void Configure(Transform[] candidates, Transform examiner, Transform gather, Transform examinerWilds, Transform examinerDuel)
        {
            this.candidates = candidates;
            this.examiner = examiner;
            this.gather = gather;
            this.examinerWilds = examinerWilds;
            this.examinerDuel = examinerDuel;
        }
#endif

        void Update() => Step(Time.deltaTime);

        /// <summary>Advances the crowd by <paramref name="dt"/> seconds (Update's body, callable from tests).</summary>
        public void Step(float dt)
        {
            var exam = HunterExam.Instance;
            if (exam == null) return;
            if (!started && exam.Current == HunterExam.Stage.Marathon && exam.Timing) Begin(exam);
            if (exam.Current != lastStage)
            {
                lastStage = exam.Current;
                if (lastStage == HunterExam.Stage.Duel && examiner != null && examinerDuel != null)
                {
                    lead.stopped = true;
                    examiner.SetPositionAndRotation(examinerDuel.position, examinerDuel.rotation);
                }
            }
            if (!started) return;
            clock += dt;
            foreach (var r in runners) Advance(r, dt, r == lead);
        }

        void Begin(HunterExam exam)
        {
            started = true;
            // The milling about stops: everyone lines up and runs.
            foreach (var w in FindObjectsByType<Wanderer>()) w.enabled = false;
            var course = FindAnyObjectByType<ExamCourse>();
            if (course == null || examiner == null) return;
            path.Clear();
            along.Clear();
            path.Add(examiner.position);
            foreach (var c in course.Checkpoints) path.Add(c.position);
            along.Add(0f);
            for (int i = 1; i < path.Count; i++) along.Add(along[i - 1] + Vector3.Distance(path[i - 1], path[i]));
            routeLength = along[along.Count - 1];
            // The examiner keeps a pace that finishes with a tenth of the time to spare.
            float pace = routeLength / Mathf.Max(1f, exam.TimeLeft * 0.9f);

            var rng = new System.Random(405);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            lead = new Runner { t = examiner, home = examiner.position, pace = pace, quitAt = float.MaxValue, delay = 0f };
            runners.Add(lead);
            for (int i = 0; i < candidates.Length; i++)
            {
                if (candidates[i] == null) continue;
                bool quits = rng.NextDouble() < 0.3;
                var r = new Runner
                {
                    t = candidates[i], home = candidates[i].position, pace = pace * R(0.88f, 1.22f), lateral = R(-2.8f, 2.8f),
                    delay = R(0.2f, 1.8f), quitAt = quits ? R(0.25f, 0.75f) * routeLength : float.MaxValue,
                };
                float a = i * 2.39996f;
                r.gatherAt = (gather != null ? gather.position : path[path.Count - 1]) + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (3f + (i % 5) * 1.3f);
                r.homeLength = Vector3.Distance(r.home, path[0] + Side(0) * r.lateral);
                r.travelled = -r.homeLength;
                runners.Add(r);
            }
        }

        Vector3 Side(float s)
        {
            int i = Segment(s);
            Vector3 d = path[i + 1] - path[i];
            d.y = 0f;
            return Vector3.Cross(Vector3.up, d.normalized);
        }

        int Segment(float s)
        {
            int i = 0;
            while (i < along.Count - 2 && along[i + 1] < s) i++;
            return i;
        }

        Vector3 PointAt(float s)
        {
            int i = Segment(s);
            float t = Mathf.InverseLerp(along[i], along[i + 1], s);
            return Vector3.Lerp(path[i], path[i + 1], t);
        }

        void Advance(Runner r, float dt, bool isLead)
        {
            if (r.stopped || r.t == null) return;
            if (clock < r.delay) return;
            Vector3 from = r.t.position, to;
            if (r.travelled < 0f)
            {
                // Jog from the spot on the plaza to the start line.
                r.travelled = Mathf.Min(0f, r.travelled + r.pace * dt);
                float k = 1f - (-r.travelled / Mathf.Max(0.01f, r.homeLength));
                to = Vector3.Lerp(r.home, path[0] + Side(0) * r.lateral, k);
            }
            else if (r.travelled < routeLength && r.travelled < r.quitAt)
            {
                r.travelled += r.pace * dt;
                float s = Mathf.Min(r.travelled, routeLength);
                to = PointAt(s) + Side(s) * r.lateral * Mathf.Clamp01(s / 6f + 0.3f);
            }
            else if (r.travelled >= r.quitAt)
            {
                r.stopped = true; // gave up: stands there, done
                return;
            }
            else
            {
                Vector3 goal = isLead ? (examinerWilds != null ? examinerWilds.position : from) : r.gatherAt;
                Vector3 step = goal - from;
                step.y = 0f;
                if (step.magnitude < 0.3f)
                {
                    r.arrived = true;
                    r.stopped = true;
                    if (isLead && examinerWilds != null) r.t.rotation = examinerWilds.rotation;
                    return;
                }
                to = from + Vector3.ClampMagnitude(step, r.pace * 0.6f * dt);
            }
            to.y = Ground(to, from.y);
            Vector3 heading = to - from;
            heading.y = 0f;
            r.t.position = to;
            if (heading.sqrMagnitude > 1e-5f)
                r.t.rotation = Quaternion.Slerp(r.t.rotation, Quaternion.LookRotation(heading), 1f - Mathf.Exp(-10f * dt));
        }

        static readonly RaycastHit[] hits = new RaycastHit[8];

        static float Ground(Vector3 at, float fallback)
        {
            int n = Physics.RaycastNonAlloc(at + Vector3.up * 2.5f, Vector3.down, hits, 8f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                if (hits[i].collider is CharacterController) continue;
                if (hits[i].point.y > best) best = hits[i].point.y;
            }
            return best > float.MinValue ? best : fallback;
        }
    }
}
