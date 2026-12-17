using System.Collections.Generic;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// What an opponent can do on its turn. Each move has its own wind-up and its own answer:
    /// <list type="bullet">
    /// <item>Strike: the plain blow (block, parry or dodge it).</item>
    /// <item>Lunge: a dash down a marked lane from mid range (step out of the lane, or parry it).</item>
    /// <item>Sweep: a wide arc around the body (back out of it, dodge, or jump over it).</item>
    /// <item>Slam: a leap onto the spot you stood, marked by a circle (leave the circle; it can't be blocked).</item>
    /// <item>Grab: a quick, close seize (dodge only: a guard is useless).</item>
    /// <item>Blast: a shot of Nen from afar (side-step it or guard it).</item>
    /// <item>Flare: the aura erupts in Ren: harder, faster blows for a while.</item>
    /// <item>Ken: the aura hardens around the body: blows barely land until a Ren heavy breaks it.</item>
    /// <item>Roar: a boss's turn to its next phase: a shock wave throws you back.</item>
    /// </list>
    /// </summary>
    public enum EnemyMove { Strike, Lunge, Sweep, Slam, Grab, Blast, Flare, Ken, Roar }

    public static class EnemyMoves
    {
        /// <summary>The moves an opponent knows, by its tier (beyond the plain strike everyone has).</summary>
        public static EnemyMove[] For(string tierId) => tierId switch
        {
            "brawler" => new[] { EnemyMove.Strike, EnemyMove.Slam, EnemyMove.Sweep },
            "scrapper" => new[] { EnemyMove.Strike, EnemyMove.Lunge },
            "rival" => new[] { EnemyMove.Strike, EnemyMove.Lunge, EnemyMove.Sweep, EnemyMove.Blast },
            "veteran" => new[] { EnemyMove.Strike, EnemyMove.Lunge, EnemyMove.Sweep, EnemyMove.Grab, EnemyMove.Blast, EnemyMove.Ken },
            "elite" => new[] { EnemyMove.Strike, EnemyMove.Lunge, EnemyMove.Blast, EnemyMove.Flare },
            "examinee" => new[] { EnemyMove.Strike, EnemyMove.Lunge, EnemyMove.Sweep, EnemyMove.Grab },
            "exam_beast" => new[] { EnemyMove.Strike, EnemyMove.Lunge, EnemyMove.Slam },
            "wolf" => new[] { EnemyMove.Strike, EnemyMove.Lunge },
            "ant_soldier" => new[] { EnemyMove.Strike, EnemyMove.Sweep, EnemyMove.Grab },
            "ant_grunt" => new[] { EnemyMove.Strike, EnemyMove.Lunge },
            "king" => new[] { EnemyMove.Strike, EnemyMove.Lunge, EnemyMove.Grab, EnemyMove.Ken },
            _ => new[] { EnemyMove.Strike },
        };

        /// <summary>What the King adds in each phase: his tail and his aura at 2, the leap at 3.</summary>
        public static EnemyMove[] KingPhase(int phase) => phase switch
        {
            >= 3 => new[] { EnemyMove.Strike, EnemyMove.Lunge, EnemyMove.Grab, EnemyMove.Sweep, EnemyMove.Blast, EnemyMove.Slam },
            2 => new[] { EnemyMove.Strike, EnemyMove.Lunge, EnemyMove.Grab, EnemyMove.Sweep, EnemyMove.Blast, EnemyMove.Ken },
            _ => For("king"),
        };

        /// <summary>Moves made of aura: nobody uses them before the player has learned Nen exists.</summary>
        public static bool IsNen(EnemyMove m) => m == EnemyMove.Blast || m == EnemyMove.Flare || m == EnemyMove.Ken || m == EnemyMove.Roar;

        /// <summary>Moves that hurt at a distance and need no turn at the player's side.</summary>
        public static bool IsRanged(EnemyMove m) => m == EnemyMove.Blast;

        /// <summary>The word over the opponent's head while it winds the move up.</summary>
        public static string Label(EnemyMove m, bool power) => m switch
        {
            EnemyMove.Lunge => "LUNGE",
            EnemyMove.Sweep => "SWEEP — back off or jump",
            EnemyMove.Slam => "LEAP — leave the circle",
            EnemyMove.Grab => "GRAB — dodge!",
            EnemyMove.Blast => "NEN BLAST",
            EnemyMove.Flare => "REN",
            EnemyMove.Ken => "KEN",
            EnemyMove.Roar => "ROAR",
            _ => power ? "UNBLOCKABLE" : "ATTACK",
        };

        /// <summary>The wind-up length relative to the opponent's normal one.</summary>
        public static float WindUp(EnemyMove m) => m switch
        {
            EnemyMove.Lunge => 1.1f,
            EnemyMove.Sweep => 1.25f,
            EnemyMove.Slam => 1.6f,
            EnemyMove.Grab => 1f,
            EnemyMove.Blast => 1.2f,
            EnemyMove.Flare => 0.9f,
            EnemyMove.Ken => 0.6f,
            EnemyMove.Roar => 1.6f,
            _ => 1f,
        };

        /// <summary>Seconds before the same special move comes again (variety; the plain strike has none).</summary>
        public static float Cooldown(EnemyMove m) => m switch
        {
            EnemyMove.Strike => 0f,
            EnemyMove.Lunge => 4f,
            EnemyMove.Sweep => 5f,
            EnemyMove.Slam => 7f,
            EnemyMove.Grab => 6f,
            EnemyMove.Blast => 4.5f,
            EnemyMove.Flare => 18f,
            EnemyMove.Ken => 14f,
            _ => 0f,
        };
    }

    /// <summary>
    /// A warning painted on the ground while an opponent winds up: the whole area faintly, and a brighter fill that
    /// grows until the move lands. A circle, a wedge (an arc around the body) or a lane.
    /// </summary>
    public class DangerZone : MonoBehaviour
    {
        enum Shape { Circle, Wedge, Lane }

        static Material baseMaterial;
        Material outlineMat, fillMat;
        Transform fill;
        Shape shape;
        float progress;
        float life = -1f;
        Color color;

        public static DangerZone Circle(Vector3 center, float radius, Color color) =>
            Make(center, Quaternion.identity, Shape.Circle, radius, 360f, 0f, color);

        public static DangerZone Wedge(Vector3 center, Vector3 forward, float radius, float degrees, Color color) =>
            Make(center, Quaternion.LookRotation(Flat(forward)), Shape.Wedge, radius, degrees, 0f, color);

        public static DangerZone Lane(Vector3 from, Vector3 forward, float length, float width, Color color) =>
            Make(from, Quaternion.LookRotation(Flat(forward)), Shape.Lane, length, 0f, width, color);

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward;
        }

        static DangerZone Make(Vector3 at, Quaternion facing, Shape shape, float size, float degrees, float width, Color color)
        {
            var go = new GameObject("Danger Zone");
            go.transform.SetPositionAndRotation(Ground(at), facing);
            var zone = go.AddComponent<DangerZone>();
            zone.shape = shape;
            zone.color = color;
            var mesh = shape == Shape.Lane ? LaneMesh(size, width) : SectorMesh(size, shape == Shape.Circle ? 360f : degrees);
            zone.outlineMat = NewMaterial(new Color(color.r, color.g, color.b, 0.16f));
            zone.fillMat = NewMaterial(new Color(color.r, color.g, color.b, 0.38f));
            Layer(go.transform, "Area", mesh, zone.outlineMat, 0f);
            zone.fill = Layer(go.transform, "Fill", mesh, zone.fillMat, 0.01f);
            zone.Fill(0f);
            return zone;
        }

        static Transform Layer(Transform parent, string name, Mesh mesh, Material mat, float lift)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.up * lift;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        /// <summary>The ground under a point: the first surface below that isn't a fighter.</summary>
        public static Vector3 Ground(Vector3 at)
        {
            var hits = Physics.RaycastAll(at + Vector3.up * 2f, Vector3.down, 8f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Vector3 ground = at;
            foreach (var h in hits)
            {
                if (h.collider is CharacterController || h.collider.attachedRigidbody != null) continue;
                if (h.distance < best) { best = h.distance; ground = h.point; }
            }
            return ground + Vector3.up * 0.05f;
        }

        /// <summary>How close the move is to landing (0..1): the bright fill grows outward with it.</summary>
        public void Fill(float t)
        {
            progress = Mathf.Clamp01(t);
            float s = Mathf.Lerp(0.08f, 1f, progress);
            fill.localScale = shape == Shape.Lane ? new Vector3(1f, 1f, s) : new Vector3(s, 1f, s);
            float pulse = 0.3f + 0.25f * progress + 0.08f * Mathf.Sin(Time.time * 20f);
            fillMat.SetColor("_BaseColor", new Color(color.r, color.g, color.b, pulse));
        }

        /// <summary>Re-aims the zone (a lane or wedge that still tracks the player).</summary>
        public void Aim(Vector3 from, Vector3 forward)
        {
            transform.SetPositionAndRotation(Ground(from), Quaternion.LookRotation(Flat(forward)));
        }

        /// <summary>The move landed: a bright flash, then the mark fades.</summary>
        public void Release()
        {
            Fill(1f);
            life = 0.25f;
            fillMat.SetColor("_BaseColor", new Color(1f, 0.95f, 0.8f, 0.7f));
        }

        void Update()
        {
            if (life < 0f) return;
            life -= Time.deltaTime;
            float a = Mathf.Clamp01(life / 0.25f);
            fillMat.SetColor("_BaseColor", new Color(1f, 0.95f, 0.8f, 0.7f * a));
            outlineMat.SetColor("_BaseColor", new Color(color.r, color.g, color.b, 0.16f * a));
            if (life <= 0f) Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (outlineMat != null) Destroy(outlineMat);
            if (fillMat != null) Destroy(fillMat);
        }

        static Material NewMaterial(Color c)
        {
            if (baseMaterial == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                baseMaterial = new Material(shader);
                baseMaterial.SetFloat("_Surface", 1f);
                baseMaterial.SetFloat("_Blend", 0f);
                baseMaterial.SetOverrideTag("RenderType", "Transparent");
                baseMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                baseMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                baseMaterial.SetInt("_ZWrite", 0);
                baseMaterial.SetFloat("_Cull", 0f);
                baseMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                baseMaterial.renderQueue = 3050;
            }
            var m = new Material(baseMaterial);
            m.SetColor("_BaseColor", c);
            return m;
        }

        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();

        /// <summary>A flat disc slice around +Z, centred on the origin.</summary>
        static Mesh SectorMesh(float radius, float degrees)
        {
            string key = $"s{radius:0.00}/{degrees:0}";
            if (meshes.TryGetValue(key, out var cached) && cached != null) return cached;
            int steps = Mathf.Max(6, Mathf.CeilToInt(degrees / 8f));
            var verts = new List<Vector3> { Vector3.zero };
            var tris = new List<int>();
            for (int i = 0; i <= steps; i++)
            {
                float a = Mathf.Deg2Rad * (-degrees / 2f + degrees * i / steps);
                verts.Add(new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * radius);
                if (i > 0) { tris.Add(0); tris.Add(i); tris.Add(i + 1); }
            }
            var mesh = new Mesh { name = "DangerSector" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return meshes[key] = mesh;
        }

        /// <summary>A flat strip from the origin along +Z.</summary>
        static Mesh LaneMesh(float length, float width)
        {
            string key = $"l{length:0.00}/{width:0.00}";
            if (meshes.TryGetValue(key, out var cached) && cached != null) return cached;
            float w = width / 2f;
            var mesh = new Mesh { name = "DangerLane" };
            mesh.SetVertices(new List<Vector3> { new Vector3(-w, 0, 0), new Vector3(w, 0, 0), new Vector3(-w, 0, length), new Vector3(w, 0, length) });
            mesh.SetTriangles(new List<int> { 0, 2, 1, 1, 2, 3 }, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return meshes[key] = mesh;
        }
    }

    /// <summary>
    /// A ball of Nen fired by an opponent: it flies straight at where you stood when it left the hand (so a side-step
    /// beats it), glows in the shooter's aura colour, and lands like a blow (a guard facing it catches it).
    /// </summary>
    public class NenBlast : MonoBehaviour
    {
        const float Speed = 19f;
        const float HitRadius = 0.7f;
        const float Lifetime = 1.6f;

        EnemyController owner;
        PlayerCombat target;
        float damage;
        Vector3 velocity;
        float age;
        Light glow;

        public static void Fire(EnemyController owner, PlayerCombat target, Vector3 from, float damage, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Nen Blast";
            Destroy(go.GetComponent<Collider>());
            go.transform.position = from;
            go.transform.localScale = Vector3.one * 0.42f;
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            var mat = new Material(shader);
            mat.SetColor("_BaseColor", Color.Lerp(color, Color.white, 0.45f));
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var blast = go.AddComponent<NenBlast>();
            blast.owner = owner;
            blast.target = target;
            blast.damage = damage;
            Vector3 aim = target.transform.position + Vector3.up * 0.2f;
            blast.velocity = (aim - from).normalized * Speed;
            blast.glow = go.AddComponent<Light>();
            blast.glow.type = LightType.Point;
            blast.glow.color = color;
            blast.glow.range = 4f;
            blast.glow.intensity = 4f;
            var trail = go.AddComponent<TrailRenderer>();
            trail.time = 0.18f;
            trail.startWidth = 0.38f;
            trail.endWidth = 0f;
            trail.material = HatsuFx.LineMaterial();
            trail.startColor = new Color(color.r, color.g, color.b, 0.9f);
            trail.endColor = new Color(color.r, color.g, color.b, 0f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            age += dt;
            Vector3 from = transform.position, to = from + velocity * dt;
            transform.position = to;
            transform.localScale = Vector3.one * (0.42f + 0.05f * Mathf.Sin(age * 40f));
            if (target != null && owner != null && !target.IsDefeated)
            {
                Vector3 chest = target.transform.position + Vector3.up * 0.2f;
                Vector3 ab = to - from;
                float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(chest - from, ab) / ab.sqrMagnitude) : 0f;
                if (Vector3.Distance(chest, from + ab * t) < HitRadius)
                {
                    target.ReceiveHit(damage, owner);
                    ImpactEffects.Hit(to, true, true);
                    Destroy(gameObject);
                    return;
                }
            }
            if (Physics.Linecast(from, to, out var hit, ~0, QueryTriggerInteraction.Ignore)
                && !(hit.collider is CharacterController))
            {
                ImpactEffects.Hit(hit.point, true, true);
                Destroy(gameObject);
                return;
            }
            if (age > Lifetime) Destroy(gameObject);
        }

        void OnDestroy()
        {
            var r = GetComponent<Renderer>();
            if (r != null && r.sharedMaterial != null) Destroy(r.sharedMaterial);
        }
    }
}
