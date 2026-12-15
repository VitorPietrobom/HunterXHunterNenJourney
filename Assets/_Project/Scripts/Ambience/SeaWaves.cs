using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Rolling waves near the camera: a grid of water that follows the camera and is lifted by a few long swells,
    /// lying over the flat far sea. Floating things ask <see cref="HeightAt"/> so they ride the same waves.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class SeaWaves : MonoBehaviour
    {
        [SerializeField] Renderer farSea;
        [SerializeField] float size = 640f, uvWorld = 1400f;
        [SerializeField] int resolution = 112;
        [SerializeField] float farDepth = -0.45f;

        // Direction (degrees), wavelength (m), amplitude (m): long swells from the open sea plus shorter chop.
        static readonly Vector3[] Waves =
        {
            new Vector3(35f, 58f, 0.16f), new Vector3(10f, 34f, 0.13f), new Vector3(-25f, 21f, 0.07f),
            new Vector3(70f, 13f, 0.04f), new Vector3(140f, 9f, 0.025f),
        };

        static Vector2[] dirs;
        static float[] k, omega, amp;
        public static bool Active { get; private set; }

        Mesh mesh;
        Vector3[] verts;
        Vector3[] normals;
        Vector2[] uvs;
        float spacing;

#if UNITY_EDITOR
        public void Configure(Renderer farSea, float uvWorld) { this.farSea = farSea; this.uvWorld = uvWorld; }
#endif

        static void Setup()
        {
            if (dirs != null) return;
            int n = Waves.Length;
            dirs = new Vector2[n]; k = new float[n]; omega = new float[n]; amp = new float[n];
            for (int i = 0; i < n; i++)
            {
                float a = Waves[i].x * Mathf.Deg2Rad;
                dirs[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                k[i] = 2f * Mathf.PI / Waves[i].y;
                omega[i] = Mathf.Sqrt(9.81f * k[i]); // deep-water waves: longer ones travel faster
                amp[i] = Waves[i].z;
            }
        }

        /// <summary>The water's height at a world position (0 when there is no sea in the scene).</summary>
        public static float HeightAt(float x, float z) => Active ? Sample(x, z, Time.time, out _, out _) : 0f;

        /// <summary>The water's height and its slope along x and z.</summary>
        public static float HeightAt(float x, float z, out float dx, out float dz)
        {
            if (!Active) { dx = dz = 0f; return 0f; }
            return Sample(x, z, Time.time, out dx, out dz);
        }

        static float Sample(float x, float z, float t, out float dx, out float dz)
        {
            Setup();
            float h = 0f;
            dx = dz = 0f;
            for (int i = 0; i < amp.Length; i++)
            {
                float phase = k[i] * (dirs[i].x * x + dirs[i].y * z) - omega[i] * t;
                h += amp[i] * Mathf.Sin(phase);
                float c = amp[i] * k[i] * Mathf.Cos(phase);
                dx += c * dirs[i].x;
                dz += c * dirs[i].y;
            }
            return h;
        }

        void Awake()
        {
            Setup();
            Active = true;
            int n = resolution + 1;
            spacing = size / resolution;
            verts = new Vector3[n * n];
            normals = new Vector3[n * n];
            uvs = new Vector2[n * n];
            var tris = new int[resolution * resolution * 6];
            for (int z = 0, t = 0; z < resolution; z++)
                for (int x = 0; x < resolution; x++)
                {
                    int i = z * n + x;
                    tris[t++] = i; tris[t++] = i + n; tris[t++] = i + 1;
                    tris[t++] = i + 1; tris[t++] = i + n; tris[t++] = i + n + 1;
                }
            mesh = new Mesh { name = "Sea Waves", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.MarkDynamic();
            Rebuild(Vector3.zero);
            mesh.triangles = tris;
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(size, 4f, size));
            GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (farSea != null) r.sharedMaterial = farSea.sharedMaterial;
        }

        void OnDestroy()
        {
            Active = false;
            if (mesh != null) Destroy(mesh);
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            Vector3 c = cam != null ? cam.transform.position : Vector3.zero;
            // Snap to the grid so the vertices never slide across the waves (no shimmering).
            var centre = new Vector3(Mathf.Round(c.x / spacing) * spacing, 0f, Mathf.Round(c.z / spacing) * spacing);
            transform.SetPositionAndRotation(centre, Quaternion.identity);
            transform.localScale = Vector3.one;
            Rebuild(centre);
            // TextureScroll swaps in its own copy of the far sea's material: share it, so the ripples match.
            if (farSea != null && GetComponent<MeshRenderer>().sharedMaterial != farSea.sharedMaterial)
                GetComponent<MeshRenderer>().sharedMaterial = farSea.sharedMaterial;
        }

        void Rebuild(Vector3 centre)
        {
            int n = resolution + 1;
            float half = size * 0.5f, t = Time.time;
            for (int z = 0; z < n; z++)
                for (int x = 0; x < n; x++)
                {
                    int i = z * n + x;
                    float lx = x * spacing - half, lz = z * spacing - half;
                    float wx = centre.x + lx, wz = centre.z + lz;
                    // Fade into the flat far sea over the outer fifth of the grid.
                    float edge = Mathf.Max(Mathf.Abs(lx), Mathf.Abs(lz)) / half;
                    float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 1f, edge));
                    float h = Sample(wx, wz, t, out float dx, out float dz);
                    verts[i] = new Vector3(lx, Mathf.Lerp(farDepth - 0.02f, h, fade), lz);
                    normals[i] = new Vector3(-dx * fade, 1f, -dz * fade).normalized;
                    uvs[i] = new Vector2(0.5f + wx / uvWorld, 0.5f + wz / uvWorld);
                }
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.uv = uvs;
        }
    }
}
