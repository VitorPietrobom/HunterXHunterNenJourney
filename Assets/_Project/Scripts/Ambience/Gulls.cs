using UnityEngine;

namespace HunterAwakening
{
    /// <summary>Gulls wheeling over a spot: built at runtime from a few triangles, flapping then gliding.</summary>
    public class Gulls : MonoBehaviour
    {
        [SerializeField] int count = 7;
        [SerializeField] float radius = 28f, height = 22f;
        [SerializeField] Material material;

        struct Gull { public Transform body, wingL, wingR; public float angle, speed, r, h, flapSeed; public bool clockwise; }
        Gull[] gulls;

#if UNITY_EDITOR
        public void Configure(int count, float radius, float height, Material material)
        {
            this.count = count; this.radius = radius; this.height = height; this.material = material;
        }
#endif

        static Mesh Tri(Vector3 a, Vector3 b, Vector3 c)
        {
            var m = new Mesh { vertices = new[] { a, b, c, a, c, b }, triangles = new[] { 0, 1, 2, 3, 4, 5 } };
            m.RecalculateNormals();
            return m;
        }

        void Start()
        {
            var wing = Tri(Vector3.zero, new Vector3(0.75f, 0f, 0.12f), new Vector3(0.6f, 0f, -0.18f));
            var body = Tri(new Vector3(0f, 0f, 0.35f), new Vector3(0.07f, 0.02f, -0.3f), new Vector3(-0.07f, 0.02f, -0.3f));
            gulls = new Gull[count];
            var rng = new System.Random(gameObject.GetHashCode());
            for (int i = 0; i < count; i++)
            {
                var g = new Gull
                {
                    angle = (float)rng.NextDouble() * 360f, speed = 6f + (float)rng.NextDouble() * 4f,
                    r = radius * (0.5f + (float)rng.NextDouble() * 0.7f), h = height + (float)rng.NextDouble() * 10f,
                    flapSeed = (float)rng.NextDouble() * 10f, clockwise = rng.NextDouble() < 0.5,
                };
                g.body = Part("Gull", transform, body);
                g.wingL = Part("WingL", g.body, wing);
                g.wingR = Part("WingR", g.body, wing);
                g.wingR.localScale = new Vector3(-1f, 1f, 1f);
                gulls[i] = g;
            }
        }

        Transform Part(string name, Transform parent, Mesh mesh)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        void Update()
        {
            if (gulls == null) return;
            float t = Time.time;
            for (int i = 0; i < gulls.Length; i++)
            {
                ref var g = ref gulls[i];
                float dir = g.clockwise ? -1f : 1f;
                g.angle += dir * g.speed / g.r * Mathf.Rad2Deg * Time.deltaTime;
                float a = g.angle * Mathf.Deg2Rad;
                var pos = transform.position + new Vector3(Mathf.Cos(a) * g.r, g.h + Mathf.Sin(t * 0.4f + g.flapSeed) * 2f, Mathf.Sin(a) * g.r);
                var tangent = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * dir;
                g.body.SetPositionAndRotation(pos, Quaternion.LookRotation(tangent) * Quaternion.Euler(0f, 0f, 18f * dir));
                // Flap for a while, then glide with the wings held up a touch.
                bool flapping = Mathf.Sin(t * 0.5f + g.flapSeed) > 0.2f;
                float wingAngle = flapping ? Mathf.Sin(t * 9f + g.flapSeed) * 35f : 8f;
                g.wingL.localRotation = Quaternion.Euler(0f, 0f, wingAngle);
                g.wingR.localRotation = Quaternion.Euler(0f, 0f, -wingAngle);
            }
        }
    }
}
