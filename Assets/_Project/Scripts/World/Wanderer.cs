using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// A townsperson's idle life: stands a while, then strolls to another spot near home, steering clear of walls.
    /// Works with <see cref="FigureAnimator"/>, which turns the movement into a walk.
    /// </summary>
    public class Wanderer : MonoBehaviour
    {
        [SerializeField] float radius = 8f, speed = 1.3f;
        [SerializeField] Vector2 pause = new Vector2(3f, 9f);
        [SerializeField, Range(0f, 1f)] float stayChance = 0f;

        Vector3 home, target;
        float wait;
        bool walking;
        System.Random rng;

        static readonly RaycastHit[] hits = new RaycastHit[8];

#if UNITY_EDITOR
        public void Configure(float radius, float speed, Vector2 pause, float stayChance)
        {
            this.radius = radius; this.speed = speed; this.pause = pause; this.stayChance = stayChance;
        }
#endif

        void Start()
        {
            home = transform.position;
            rng = new System.Random(name.GetHashCode() ^ transform.position.GetHashCode());
            wait = R(0.5f, pause.y);
        }

        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        void Update()
        {
            float dt = Time.deltaTime;
            if (!walking)
            {
                wait -= dt;
                if (wait > 0f) return;
                if (rng.NextDouble() < stayChance || !PickTarget()) { wait = R(pause.x, pause.y); return; }
                walking = true;
            }
            Vector3 pos = transform.position;
            Vector3 to = target - pos;
            to.y = 0f;
            if (to.magnitude < 0.2f)
            {
                walking = false;
                wait = R(pause.x, pause.y);
                return;
            }
            Vector3 step = Vector3.ClampMagnitude(to, speed * dt);
            Vector3 next = pos + step;
            next.y = Ground(next, pos.y);
            transform.position = next;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 1f - Mathf.Exp(-6f * dt));
        }

        bool PickTarget()
        {
            for (int attempt = 0; attempt < 6; attempt++)
            {
                float a = R(0f, Mathf.PI * 2f), d = R(radius * 0.25f, radius);
                var candidate = home + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * d;
                if (Blocked(transform.position, candidate)) continue;
                target = candidate;
                return true;
            }
            return false;
        }

        static bool Blocked(Vector3 from, Vector3 to)
        {
            Vector3 a = from + Vector3.up * 1.1f, d = to - from;
            d.y = 0f;
            int n = Physics.SphereCastNonAlloc(a, 0.4f, d.normalized, hits, d.magnitude + 0.5f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (!(hits[i].collider is CharacterController) && !(hits[i].collider is TerrainCollider)) return true;
            return false;
        }

        static float Ground(Vector3 at, float fallback)
        {
            int n = Physics.RaycastNonAlloc(at + Vector3.up * 1.5f, Vector3.down, hits, 4f, ~0, QueryTriggerInteraction.Ignore);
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
