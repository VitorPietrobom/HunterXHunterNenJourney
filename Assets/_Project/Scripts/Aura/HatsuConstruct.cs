using System;
using System.Collections.Generic;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Something a Hatsu conjures (nen.conjure / nen.zone / nen.tether): a glowing shape in the Hunter's aura colour that
    /// lives for a while, can follow, orbit, fly or glide to a point, and reports opponents it touches. It has no
    /// collider; the runtime decides what touching does (and pays for it from the use's power).
    /// </summary>
    public class HatsuConstruct : MonoBehaviour
    {
        public enum Shape { Sphere, Cube, Ring, Pillar, Blade, Disc, Line }

        static Material baseMaterial;
        static Mesh ringMesh;

        public int Id { get; set; }
        public Shape Kind { get; private set; }
        /// <summary>Touch radius on the ground (half the size for most shapes; the radius for a ring).</summary>
        public float Reach { get; set; }

        Transform follow;
        Vector3 offset;
        float orbitRadius, orbitSpeed, orbitAngle;
        Vector3 velocity;
        float spin;
        Vector3 glideFrom, glideTo;
        float glideTime, glideDuration;
        float born, lifetime;
        float height;
        Material material;
        Color color;
        Transform lineA, lineB;
        LineRenderer line;
        Light glow;
        readonly Dictionary<EnemyController, float> lastTouch = new Dictionary<EnemyController, float>();

        /// <summary>Called with each opponent that comes within reach (at most twice a second per opponent).</summary>
        public Action<EnemyController> Touched;
        /// <summary>Called every <see cref="TickInterval"/> seconds with the opponents within reach.</summary>
        public Action<List<EnemyController>> Ticked;
        public float TickInterval { get; set; }
        float nextTick;
        /// <summary>Called once when it fades or is removed.</summary>
        public Action Ended;

        public bool Alive => this != null && !ending;
        bool ending;

        public static HatsuConstruct Create(Shape shape, Vector3 position, Vector3 size, Color color, float seconds)
        {
            var go = new GameObject($"Hatsu construct ({shape})");
            var c = go.AddComponent<HatsuConstruct>();
            c.Kind = shape;
            c.color = color;
            c.lifetime = seconds;
            c.born = Time.time;
            c.height = position.y;
            go.transform.position = position;
            c.Build(size);
            return c;
        }

        public static HatsuConstruct CreateLine(Transform a, Transform b, Color color, float width, float seconds)
        {
            var go = new GameObject("Hatsu tether");
            var c = go.AddComponent<HatsuConstruct>();
            c.Kind = Shape.Line;
            c.color = color;
            c.lifetime = seconds;
            c.born = Time.time;
            c.lineA = a;
            c.lineB = b;
            c.line = go.AddComponent<LineRenderer>();
            c.line.positionCount = 2;
            c.line.widthMultiplier = Mathf.Clamp(width, 0.02f, 1.5f);
            c.line.useWorldSpace = true;
            c.line.sharedMaterial = c.material = NewMaterial(color);
            c.line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            c.LateUpdate();
            return c;
        }

        /// <summary>A beam's flash: a straight line that fades out quickly.</summary>
        public static HatsuConstruct CreateFlashLine(Vector3 from, Vector3 to, Color color, float width)
        {
            var c = CreateLine(null, null, color, width, 0.35f);
            c.line.SetPosition(0, from);
            c.line.SetPosition(1, to);
            return c;
        }

        static Material NewMaterial(Color color)
        {
            if (baseMaterial == null)
            {
                var shader = Resources.Load<Shader>("Shaders/NenGlow");
                baseMaterial = new Material(shader != null ? shader : Shader.Find("Universal Render Pipeline/Unlit"));
            }
            var m = new Material(baseMaterial);
            m.SetColor("_Color", color);
            return m;
        }

        void Build(Vector3 size)
        {
            material = NewMaterial(color);
            GameObject body;
            switch (Kind)
            {
                case Shape.Ring:
                    body = new GameObject("Ring");
                    body.AddComponent<MeshFilter>().sharedMesh = RingMesh();
                    body.AddComponent<MeshRenderer>();
                    body.transform.localScale = new Vector3(size.x, 1f, size.x);
                    Reach = size.x;
                    break;
                case Shape.Pillar:
                    body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    body.transform.localScale = new Vector3(size.x, size.y * 0.5f, size.x);
                    body.transform.localPosition = Vector3.up * size.y * 0.5f;
                    Reach = size.x * 0.5f;
                    break;
                case Shape.Disc:
                    body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    body.transform.localScale = new Vector3(size.x, 0.03f, size.x);
                    Reach = size.x * 0.5f;
                    break;
                case Shape.Blade:
                    body = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    body.transform.localScale = new Vector3(size.x * 0.12f, size.y * 0.25f, size.x);
                    Reach = size.x * 0.5f;
                    break;
                case Shape.Cube:
                    body = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    body.transform.localScale = size;
                    Reach = Mathf.Max(size.x, size.z) * 0.5f;
                    break;
                default:
                    body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    body.transform.localScale = size;
                    Reach = Mathf.Max(size.x, size.z) * 0.5f;
                    break;
            }
            var col = body.GetComponent<Collider>();
            if (col != null) Destroy(col);
            body.transform.SetParent(transform, false);
            var r = body.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;

            glow = gameObject.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = color;
            glow.range = Mathf.Clamp(Reach * 3f, 2f, 10f);
            glow.intensity = 1.5f;
        }

        /// <summary>A flat ring (annulus) on the ground, radius 1, for zones.</summary>
        static Mesh RingMesh()
        {
            if (ringMesh != null) return ringMesh;
            const int segments = 64;
            const float inner = 0.9f;
            var verts = new Vector3[segments * 2];
            var normals = new Vector3[segments * 2];
            var tris = new int[segments * 6];
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                verts[i * 2] = dir * inner + Vector3.up * 0.05f;
                verts[i * 2 + 1] = dir + Vector3.up * 0.05f;
                // Tilted outward so the fresnel glow brightens the rim.
                normals[i * 2] = normals[i * 2 + 1] = (Vector3.up + dir * 2f).normalized;
                int n = (i + 1) % segments;
                tris[i * 6] = i * 2; tris[i * 6 + 1] = n * 2; tris[i * 6 + 2] = i * 2 + 1;
                tris[i * 6 + 3] = i * 2 + 1; tris[i * 6 + 4] = n * 2; tris[i * 6 + 5] = n * 2 + 1;
            }
            ringMesh = new Mesh { name = "Hatsu ring", vertices = verts, normals = normals, triangles = tris };
            return ringMesh;
        }

        // ------------------------------------------------------------------ Motion

        /// <summary>Stays with <paramref name="target"/> (offset in its local frame), keeping its current height above it.</summary>
        public void Follow(Transform target, Vector3 localOffset)
        {
            height = transform.position.y - target.position.y;
            follow = target;
            offset = localOffset;
            velocity = Vector3.zero;
            glideDuration = 0f;
        }

        public void Orbit(Transform center, float radius, float degreesPerSecond, float startAngle)
        {
            height = transform.position.y - center.position.y;
            follow = center;
            orbitRadius = Mathf.Clamp(radius, 0.3f, 8f);
            orbitSpeed = Mathf.Clamp(degreesPerSecond, -1080f, 1080f);
            orbitAngle = startAngle;
            offset = Vector3.zero;
        }

        public void Fly(Vector3 v)
        {
            v.y = 0f;
            velocity = Vector3.ClampMagnitude(v, 40f);
            follow = null;
            glideDuration = 0f;
        }

        /// <summary>How bright the glow is (the shader's intensity; 1.5 by default).</summary>
        public void SetGlow(float intensity)
        {
            if (material != null) material.SetFloat("_Intensity", Mathf.Clamp(intensity, 0.1f, 4f));
        }

        public void Spin(float degreesPerSecond) => spin = Mathf.Clamp(degreesPerSecond, -1440f, 1440f);

        public void GlideTo(Vector3 to, float seconds)
        {
            follow = null;
            velocity = Vector3.zero;
            glideFrom = transform.position;
            glideTo = new Vector3(to.x, transform.position.y, to.z);
            glideTime = 0f;
            glideDuration = Mathf.Max(0.01f, seconds);
        }

        public void Face(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(direction);
        }

        public void End()
        {
            if (ending) return;
            ending = true;
            var ended = Ended;
            Ended = null;
            Touched = null;
            Ticked = null;
            ended?.Invoke();
            Destroy(gameObject, 0.25f);
        }

        void Update()
        {
            if (ending)
            {
                Fade(0f);
                return;
            }
            float age = Time.time - born;
            if (age >= lifetime)
            {
                End();
                return;
            }
            // Fade in over 0.15 s and out over the last 0.3 s; a short pulse keeps it alive-looking.
            float alpha = Mathf.Clamp01(age / 0.15f) * Mathf.Clamp01((lifetime - age) / 0.3f) * (0.85f + 0.15f * Mathf.Sin(age * 9f));
            Fade(alpha);

            if (Kind == Shape.Line) return;
            float dt = Time.deltaTime;
            if (follow != null)
            {
                if (orbitRadius > 0f)
                {
                    orbitAngle += orbitSpeed * dt;
                    var dir = Quaternion.Euler(0f, orbitAngle, 0f) * Vector3.forward;
                    transform.position = follow.position + dir * orbitRadius + Vector3.up * height;
                }
                else transform.position = follow.position + follow.rotation * offset + Vector3.up * height;
            }
            else if (glideDuration > 0f)
            {
                glideTime += dt;
                transform.position = Vector3.Lerp(glideFrom, glideTo, Mathf.SmoothStep(0f, 1f, glideTime / glideDuration));
            }
            else if (velocity != Vector3.zero)
            {
                transform.position += velocity * dt;
                Face(velocity);
            }
            if (spin != 0f) transform.Rotate(0f, spin * dt, 0f, Space.World);

            if (Touched != null)
                foreach (var e in EnemiesWithin())
                {
                    if (lastTouch.TryGetValue(e, out float t) && Time.time - t < 0.5f) continue;
                    lastTouch[e] = Time.time;
                    Touched?.Invoke(e);
                    if (ending) return;
                }
            if (Ticked != null && TickInterval > 0f && Time.time >= nextTick)
            {
                nextTick = Time.time + TickInterval;
                Ticked(EnemiesWithin());
            }
        }

        void LateUpdate()
        {
            if (line == null) return;
            if (lineA != null && lineB != null)
            {
                line.SetPosition(0, lineA.position + Vector3.up * 1.1f);
                line.SetPosition(1, lineB.position + Vector3.up * 1.1f);
            }
            else if (lifetime > 0.35f) End(); // a tether whose end is gone
        }

        void Fade(float alpha)
        {
            if (material == null) return;
            var c = color;
            c.a = alpha;
            material.SetColor("_Color", c);
            if (glow != null) glow.intensity = 1.5f * alpha;
            if (ending && alpha <= 0f && line != null) line.enabled = false;
        }

        public List<EnemyController> EnemiesWithin()
        {
            var list = new List<EnemyController>();
            foreach (var e in EnemyController.All)
            {
                if (!e.IsTargetable) continue;
                Vector3 d = e.transform.position - transform.position;
                d.y = 0f;
                if (d.magnitude <= Reach + e.Radius) list.Add(e);
            }
            return list;
        }

        void OnDestroy()
        {
            if (material != null) Destroy(material);
        }
    }
}
