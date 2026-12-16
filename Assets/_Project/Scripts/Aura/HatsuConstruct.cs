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
    [DefaultExecutionOrder(300)] // after HatsuMotion (250), so a held thing sits on the final pose
    public class HatsuConstruct : MonoBehaviour
    {
        public enum Shape { Sphere, Cube, Ring, Pillar, Blade, Disc, Line, Spear, Spikes, Dome, Star, Fist, Custom }

        static Material baseMaterial;
        static Mesh ringMesh, coneMesh, starMesh, domeMesh;

        public int Id { get; set; }
        public Shape Kind { get; private set; }
        /// <summary>Touch radius on the ground (half the size for most shapes; the radius for a ring).</summary>
        public float Reach { get; set; }

        Transform follow;
        Vector3 offset;
        float orbitRadius, orbitSpeed, orbitAngle;
        Vector3 velocity;
        float spin;
        float pulse, pulseRate;
        Vector3 baseScale = Vector3.one;
        readonly List<(Material material, Color color)> partMaterials = new List<(Material, Color)>();
        Vector3 glideFrom, glideTo;
        float glideTime, glideDuration;
        float born, lifetime;
        float height;
        Material material;
        Color color;
        Transform lineA, lineB;
        float liftA = 1.1f, liftB = 1.1f;
        LineRenderer line;
        // Held on a bone (nen.conjure with follow = 'right_hand'): pointing along the limb, turned by the script.
        Transform attachBone, attachAim, attachRoot;
        // Gripped in a fist: the hand's thumb side gives the weapon's direction, the fist's centre its hold.
        HatsuWeapons.Fist? fist;
        float attachGrip, attachSpin;
        Quaternion attachTurn = Quaternion.identity;
        // nen.morph: size as a multiple of how it was conjured, eased over a while.
        float sizeFactor = 1f, sizeFrom = 1f, sizeTo = 1f, sizeTime, sizeDuration, baseReach = -1f;
        Light glow;
        readonly Dictionary<EnemyController, float> lastTouch = new Dictionary<EnemyController, float>();

        /// <summary>Called with each opponent that comes within reach (at most twice a second per opponent).</summary>
        public Action<EnemyController> Touched;
        /// <summary>When set, touching only counts while this says so (a held weapon touches only during a swing).</summary>
        public Func<bool> TouchGate;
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

        public static HatsuConstruct CreateLine(Transform a, Transform b, Color color, float width, float seconds,
            float liftA = 1.1f, float liftB = 1.1f)
        {
            var go = new GameObject("Hatsu tether");
            var c = go.AddComponent<HatsuConstruct>();
            c.Kind = Shape.Line;
            c.color = color;
            c.lifetime = seconds;
            c.born = Time.time;
            c.lineA = a;
            c.lineB = b;
            c.liftA = liftA;
            c.liftB = liftB;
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
                case Shape.Spear:
                    // A long cone pointing forward (+Z), the way it flies.
                    body = MeshBody("Spear", ConeMesh());
                    body.transform.localScale = new Vector3(size.x * 0.22f, size.x * 0.22f, Mathf.Max(size.z, size.x) * 1.4f);
                    body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    Reach = Mathf.Max(size.z, size.x) * 0.5f;
                    break;
                case Shape.Spikes:
                {
                    // A cluster of cones bursting up out of the ground, tallest in the middle.
                    body = new GameObject("Spikes");
                    var rng = new System.Random(Id * 7919 + (int)(Time.time * 1000f));
                    int count = 7;
                    for (int i = 0; i < count; i++)
                    {
                        float a = i * Mathf.PI * 2f / (count - 1) + (float)rng.NextDouble() * 0.5f;
                        float rad = i == 0 ? 0f : size.x * (0.25f + 0.25f * (float)rng.NextDouble());
                        float h = size.y * (i == 0 ? 1.2f : 0.55f + 0.4f * (float)rng.NextDouble());
                        var spike = MeshBody("Spike", ConeMesh());
                        spike.transform.SetParent(body.transform, false);
                        spike.transform.localPosition = new Vector3(Mathf.Cos(a) * rad, 0f, Mathf.Sin(a) * rad);
                        spike.transform.localScale = new Vector3(size.x * 0.22f, h, size.x * 0.22f);
                        spike.transform.localRotation = Quaternion.Euler(Mathf.Cos(a) * 14f * (rad > 0 ? 1 : 0), 0f, -Mathf.Sin(a) * 14f * (rad > 0 ? 1 : 0));
                        spike.GetComponent<MeshRenderer>().sharedMaterial = material;
                    }
                    body.AddComponent<MeshRenderer>(); // keeps the shared setup below uniform (no mesh: draws nothing)
                    Reach = size.x * 0.6f;
                    break;
                }
                case Shape.Dome:
                    body = MeshBody("Dome", DomeMesh());
                    body.transform.localScale = new Vector3(size.x, size.y * 0.5f, size.x);
                    Reach = size.x * 0.5f;
                    break;
                case Shape.Star:
                    body = MeshBody("Star", StarMesh());
                    body.transform.localScale = new Vector3(size.x, 1f, size.x);
                    Reach = size.x * 0.5f;
                    break;
                case Shape.Fist:
                {
                    // A palm and four knuckles: reads as a giant aura fist from any angle.
                    body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    body.name = "Fist";
                    body.transform.localScale = new Vector3(size.x * 0.8f, size.x * 0.7f, size.x * 0.75f);
                    for (int i = 0; i < 4; i++)
                    {
                        var k = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        Destroy(k.GetComponent<Collider>());
                        k.transform.SetParent(body.transform, false);
                        k.transform.localPosition = new Vector3(-0.36f + i * 0.24f, 0.18f - Mathf.Abs(i - 1.5f) * 0.05f, 0.42f);
                        k.transform.localScale = Vector3.one * 0.34f;
                        k.GetComponent<MeshRenderer>().sharedMaterial = material;
                    }
                    var thumb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Destroy(thumb.GetComponent<Collider>());
                    thumb.transform.SetParent(body.transform, false);
                    thumb.transform.localPosition = new Vector3(-0.46f, -0.15f, 0.25f);
                    thumb.transform.localScale = new Vector3(0.28f, 0.28f, 0.42f);
                    thumb.GetComponent<MeshRenderer>().sharedMaterial = material;
                    Reach = size.x * 0.5f;
                    break;
                }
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

        static GameObject MeshBody(string name, Mesh mesh)
        {
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>();
            return go;
        }

        /// <summary>A cone: base radius 0.5 at y = 0, tip at y = 1.</summary>
        static Mesh ConeMesh()
        {
            if (coneMesh != null) return coneMesh;
            const int segments = 20;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2f / segments, a1 = (i + 1) * Mathf.PI * 2f / segments;
                var p0 = new Vector3(Mathf.Cos(a0) * 0.5f, 0f, Mathf.Sin(a0) * 0.5f);
                var p1 = new Vector3(Mathf.Cos(a1) * 0.5f, 0f, Mathf.Sin(a1) * 0.5f);
                int b = verts.Count;
                verts.Add(p0); verts.Add(Vector3.up); verts.Add(p1);
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                b = verts.Count;
                verts.Add(p0); verts.Add(p1); verts.Add(Vector3.zero);
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
            }
            coneMesh = new Mesh { name = "Nen cone" };
            coneMesh.SetVertices(verts);
            coneMesh.SetTriangles(tris, 0);
            coneMesh.RecalculateNormals();
            coneMesh.RecalculateBounds();
            return coneMesh;
        }

        /// <summary>A flat four-point star, radius 0.5, lying in the XZ plane (both faces).</summary>
        static Mesh StarMesh()
        {
            if (starMesh != null) return starMesh;
            const int points = 4;
            var verts = new List<Vector3> { Vector3.zero };
            for (int i = 0; i < points * 2; i++)
            {
                float a = i * Mathf.PI / points;
                float r = i % 2 == 0 ? 0.5f : 0.14f;
                verts.Add(new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
            }
            var tris = new List<int>();
            for (int i = 0; i < points * 2; i++)
            {
                int a = 1 + i, b = 1 + (i + 1) % (points * 2);
                tris.Add(0); tris.Add(b); tris.Add(a);
                tris.Add(0); tris.Add(a); tris.Add(b);
            }
            starMesh = new Mesh { name = "Nen star" };
            starMesh.SetVertices(verts);
            starMesh.SetTriangles(tris, 0);
            starMesh.RecalculateNormals();
            starMesh.RecalculateBounds();
            return starMesh;
        }

        /// <summary>A half-sphere of radius 0.5 sitting on y = 0 (height 0.5 before scaling; scaled y by 2 reads as radius).</summary>
        static Mesh DomeMesh()
        {
            if (domeMesh != null) return domeMesh;
            const int rings = 10, segments = 28;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int r = 0; r <= rings; r++)
            {
                float phi = r * Mathf.PI * 0.5f / rings;
                for (int s = 0; s <= segments; s++)
                {
                    float th = s * Mathf.PI * 2f / segments;
                    verts.Add(new Vector3(Mathf.Cos(phi) * Mathf.Cos(th), Mathf.Sin(phi) * 2f, Mathf.Cos(phi) * Mathf.Sin(th)) * 0.5f);
                }
            }
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < segments; s++)
                {
                    int a = r * (segments + 1) + s, b = a + segments + 1;
                    tris.Add(a); tris.Add(b); tris.Add(a + 1);
                    tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
                }
            domeMesh = new Mesh { name = "Nen dome" };
            domeMesh.SetVertices(verts);
            domeMesh.SetTriangles(tris, 0);
            domeMesh.RecalculateNormals();
            domeMesh.RecalculateBounds();
            return domeMesh;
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

        /// <summary>
        /// Holds it on a bone (a hand, the head...): it sits at the bone, pointing from <paramref name="aimFrom"/> through
        /// the bone (along the forearm for a hand) or the way the body faces, pushed out <paramref name="grip"/> metres
        /// and turned by <paramref name="euler"/> (pitch, yaw, roll).
        /// </summary>
        public void Attach(Transform bone, Transform aimFrom, Transform root, float grip, Vector3 euler)
            => Attach(bone, aimFrom, root, grip, euler, null);

        /// <summary>
        /// Gripped like a weapon: it sits in the closed fist and points out of the thumb side, its edge the way the
        /// fingers run (in line with the forearm).
        /// </summary>
        public void Attach(Transform bone, Transform aimFrom, Transform root, float grip, Vector3 euler, HatsuWeapons.Fist? inFist)
        {
            fist = inFist;
            follow = null;
            orbitRadius = 0f;
            velocity = Vector3.zero;
            glideDuration = 0f;
            attachBone = bone;
            attachAim = aimFrom;
            attachRoot = root;
            attachGrip = Mathf.Clamp(grip, -3f, 6f);
            attachTurn = Quaternion.Euler(euler);
            PlaceOnBone();
        }

        public bool Attached => attachBone != null;

        // ------------------------------------------------------------------ Held weapons (nen.conjure { weapon = ... })

        /// <summary>The weapon it is ('sword'...), or null for anything else.</summary>
        public string WeaponKind { get; set; }
        /// <summary>The size it was built at, and how far it reaches from its origin (both at that size).</summary>
        public float WeaponScale { get; set; } = 1f;
        public float WeaponReach { get; set; }
        /// <summary>Gripped in a fist (a weapon held in a hand).</summary>
        public bool InFist => attachBone != null && fist.HasValue;
        /// <summary>The bone it's held on.</summary>
        public Transform HeldBone => attachBone;
        /// <summary>Metres per unit along the weapon right now: its build size times any nen.morph.</summary>
        public float WeaponUnit => WeaponScale * sizeFactor;
        /// <summary>The colour it glows.</summary>
        public Color Tint => color;
        /// <summary>
        /// While a swing drives the hand, the way the blade's edge should face (world space). Null: it follows the
        /// forearm, as at rest.
        /// </summary>
        public Vector3? SwingEdge { get; set; }

        /// <summary>Where along the fist the weapon's origin sits before any grip offset (the hold point).</summary>
        public Vector3 FistPoint => fist.HasValue ? attachBone.TransformPoint(fist.Value.center) : attachBone.position;
        /// <summary>How far the weapon's origin is pushed along it from the fist (negative: the hand holds it further up).</summary>
        public float GripOffset => attachGrip * sizeFactor;

        void PlaceOnBone()
        {
            if (attachBone == null) return;
            Vector3 forearm = attachAim != null ? attachBone.position - attachAim.position : Vector3.zero;
            if (forearm.sqrMagnitude < 1e-6f) forearm = attachRoot != null ? attachRoot.forward : attachBone.forward;
            forearm.Normalize();
            Vector3 dir, up, at = attachBone.position;
            if (fist.HasValue)
            {
                dir = attachBone.TransformDirection(fist.Value.thumb).normalized;
                up = SwingEdge ?? attachBone.TransformDirection(fist.Value.fingers);
                at = FistPoint;
            }
            else
            {
                dir = forearm;
                up = Mathf.Abs(Vector3.Dot(dir, Vector3.up)) > 0.95f && attachRoot != null ? attachRoot.forward : Vector3.up;
            }
            var rot = Quaternion.LookRotation(dir, up) * attachTurn * Quaternion.Euler(0f, 0f, attachSpin);
            // The grip grows with the thing (nen.morph), so a sword made bigger still starts at the hand.
            transform.SetPositionAndRotation(at + rot * Vector3.forward * (attachGrip * sizeFactor), rot);
        }

        /// <summary>Seconds it has left before it fades.</summary>
        public float LifeLeft => Mathf.Max(0f, lifetime - (Time.time - born));

        /// <summary>Lives <paramref name="seconds"/> more from now (0.05-20).</summary>
        public void SetLifeLeft(float seconds) => lifetime = Time.time - born + Mathf.Clamp(seconds, 0.05f, 20f);

        /// <summary>Its size as a multiple of how it was conjured.</summary>
        public float Size => sizeFactor;

        /// <summary>Grows or shrinks to <paramref name="factor"/> x its conjured size (0.1-6) over <paramref name="seconds"/>.</summary>
        public void Resize(float factor, float seconds)
        {
            if (Kind == Shape.Line) return;
            if (baseReach < 0f) baseReach = Reach;
            sizeFrom = sizeFactor;
            sizeTo = Mathf.Clamp(factor, 0.1f, 6f);
            sizeTime = 0f;
            sizeDuration = Mathf.Max(0f, seconds);
            if (sizeDuration <= 0f) ApplySize(sizeTo);
        }

        void ApplySize(float f)
        {
            sizeFactor = f;
            baseScale = Vector3.one * f;
            Reach = baseReach * f;
            if (pulse <= 0f) transform.localScale = baseScale;
            if (glow != null) glow.range = Mathf.Clamp(Reach * 3f, 2f, 10f);
        }

        /// <summary>A new colour for the body and its light, and/or for every part and trail.</summary>
        public void SetColor(Color? body, Color? parts)
        {
            if (body.HasValue)
            {
                color = new Color(body.Value.r, body.Value.g, body.Value.b, 1f);
                if (glow != null) glow.color = color;
            }
            if (!parts.HasValue) return;
            for (int i = 0; i < partMaterials.Count; i++)
                partMaterials[i] = (partMaterials[i].material, parts.Value);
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
            if (sizeDuration > 0f)
            {
                sizeTime += dt;
                float k = Mathf.Clamp01(sizeTime / sizeDuration);
                ApplySize(Mathf.Lerp(sizeFrom, sizeTo, k * k * (3f - 2f * k)));
                if (k >= 1f) sizeDuration = 0f;
            }
            if (attachBone != null) attachSpin += spin * dt; // placed in LateUpdate, after the pose
            else if (follow != null)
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
            if (spin != 0f && attachBone == null) transform.Rotate(0f, spin * dt, 0f, Space.World);
            if (pulse > 0f) transform.localScale = baseScale * (1f + pulse * Mathf.Sin(age * pulseRate * Mathf.PI * 2f));

            if (Touched != null && (TouchGate == null || TouchGate()))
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
            if (attachBone != null && !ending) PlaceOnBone();
            else if (attachRoot != null && attachBone == null && !ending) End(); // the hand it was held in is gone
            if (line == null) return;
            if (lineA != null && lineB != null)
            {
                line.SetPosition(0, lineA.position + Vector3.up * liftA);
                line.SetPosition(1, lineB.position + Vector3.up * liftB);
            }
            else if (lifetime > 0.35f) End(); // a tether whose end is gone
        }

        void Fade(float alpha)
        {
            if (material == null) return;
            var c = color;
            c.a = alpha;
            material.SetColor("_Color", c);
            foreach (var (m, pc) in partMaterials)
            {
                if (m == null) continue;
                m.SetColor("_Color", new Color(pc.r, pc.g, pc.b, alpha));
            }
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
            foreach (var (m, _) in partMaterials) if (m != null) Destroy(m);
        }

        // ------------------------------------------------------------------ Custom shapes (nen.conjure with profile / outline / parts)

        /// <summary>A construct whose body is a mesh the script designed (a lathe profile or an extruded outline).</summary>
        public static HatsuConstruct CreateCustom(Mesh mesh, Vector3 position, Vector3 scale, Color color, float seconds)
        {
            var go = new GameObject("Hatsu construct (custom)");
            var c = go.AddComponent<HatsuConstruct>();
            c.Kind = Shape.Custom;
            c.color = color;
            c.lifetime = seconds;
            c.born = Time.time;
            c.height = position.y;
            go.transform.position = position;
            c.material = NewMaterial(color);
            if (mesh != null)
            {
                var body = MeshBody("Body", mesh);
                body.transform.SetParent(go.transform, false);
                body.transform.localScale = scale;
                var r = body.GetComponent<MeshRenderer>();
                r.sharedMaterial = c.material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var b = mesh.bounds;
                c.Reach = Mathf.Max(b.extents.x * scale.x, b.extents.z * scale.z, 0.2f);
            }
            else c.Reach = 0.3f;
            c.glow = go.AddComponent<Light>();
            c.glow.type = LightType.Point;
            c.glow.color = color;
            c.glow.range = Mathf.Clamp(c.Reach * 3f, 2f, 10f);
            c.glow.intensity = 1.5f;
            return c;
        }

        /// <summary>
        /// Adds one piece to the construct: a primitive by name (sphere, cube, cylinder, cone, ring, disc, star, dome)
        /// or a mesh, placed, sized and turned in the construct's own frame, in its own colour.
        /// </summary>
        public void AddPart(string shape, Mesh mesh, Vector3 localPosition, Vector3 size, Vector3 euler, Color partColor)
        {
            GameObject body;
            if (mesh != null) body = MeshBody("Part", mesh);
            else
            {
                switch ((shape ?? "sphere").ToLowerInvariant())
                {
                    case "cube": case "box": body = GameObject.CreatePrimitive(PrimitiveType.Cube); break;
                    case "cylinder": case "pillar":
                        body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        size.y *= 0.5f;
                        break;
                    case "capsule": body = GameObject.CreatePrimitive(PrimitiveType.Capsule); size.y *= 0.5f; break;
                    case "cone": case "spike": body = MeshBody("Cone", ConeMesh()); break;
                    case "ring": body = MeshBody("Ring", RingMesh()); size = new Vector3(size.x, 1f, size.x); break;
                    case "disc":
                        body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        size.y = 0.03f;
                        break;
                    case "star": body = MeshBody("Star", StarMesh()); size = new Vector3(size.x, 1f, size.x); break;
                    case "dome": body = MeshBody("Dome", DomeMesh()); size.y *= 0.5f; break;
                    default: body = GameObject.CreatePrimitive(PrimitiveType.Sphere); break;
                }
            }
            var col = body.GetComponent<Collider>();
            if (col != null) { if (Application.isPlaying) Destroy(col); else DestroyImmediate(col); }
            body.transform.SetParent(transform, false);
            body.transform.localPosition = localPosition;
            body.transform.localRotation = Quaternion.Euler(euler);
            body.transform.localScale = size;
            var m = NewMaterial(partColor);
            partMaterials.Add((m, partColor));
            var r = body.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            float reach = new Vector2(localPosition.x, localPosition.z).magnitude + Mathf.Max(size.x, size.z) * 0.5f;
            Reach = Mathf.Max(Reach, reach);
        }

        /// <summary>A glowing trail behind it as it moves.</summary>
        public void AddTrail(Color trailColor, float width, float seconds)
        {
            var tr = gameObject.AddComponent<TrailRenderer>();
            tr.time = Mathf.Clamp(seconds, 0.05f, 3f);
            tr.widthMultiplier = Mathf.Clamp(width, 0.02f, 3f);
            tr.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            var m = NewMaterial(trailColor);
            partMaterials.Add((m, trailColor));
            tr.sharedMaterial = m;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Breathes in and out: grows by up to <paramref name="amount"/> (0.05-0.6) <paramref name="rate"/> times a second.</summary>
        public void Pulse(float amount, float rate)
        {
            baseScale = transform.localScale;
            pulse = Mathf.Clamp(amount, 0f, 0.6f);
            pulseRate = Mathf.Clamp(rate, 0.1f, 8f);
        }

        /// <summary>
        /// A solid of revolution: the profile is a list of (radius, height) points from bottom to top, spun around the
        /// vertical axis (a vase, a bell, a horn, a spinning top, a lantern...).
        /// </summary>
        public static Mesh Lathe(IList<Vector2> profile, int segments = 28)
        {
            int n = profile.Count;
            if (n < 2) return null;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i < n; i++)
                for (int j = 0; j <= segments; j++)
                {
                    float a = j * Mathf.PI * 2f / segments;
                    var p = profile[i];
                    verts.Add(new Vector3(Mathf.Cos(a) * p.x, p.y, Mathf.Sin(a) * p.x));
                }
            int row = segments + 1;
            for (int i = 0; i < n - 1; i++)
                for (int j = 0; j < segments; j++)
                {
                    int a = i * row + j, b = a + 1, c = a + row, d = c + 1;
                    // Both windings: the glow shader shows the inside of open shapes too.
                    tris.AddRange(new[] { a, c, b, b, c, d, a, b, c, b, d, c });
                }
            var mesh = new Mesh { name = "Hatsu lathe" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// A flat shape cut from an outline of (x, y) points (any simple polygon, in order) and given
        /// <paramref name="depth"/>: an emblem, a blade, a key, a symbol. It stands upright, facing forward.
        /// </summary>
        public static Mesh Extrude(IList<Vector2> outline, float depth)
        {
            int n = outline.Count;
            if (n < 3) return null;
            var tri = Triangulate(outline);
            if (tri == null) return null;
            float h = Mathf.Max(0.005f, depth) * 0.5f;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i < n; i++) verts.Add(new Vector3(outline[i].x, outline[i].y, -h));
            for (int i = 0; i < n; i++) verts.Add(new Vector3(outline[i].x, outline[i].y, h));
            for (int i = 0; i < tri.Count; i += 3)
            {
                tris.AddRange(new[] { tri[i], tri[i + 1], tri[i + 2] });
                tris.AddRange(new[] { n + tri[i], n + tri[i + 2], n + tri[i + 1] });
            }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                tris.AddRange(new[] { i, j, n + i, j, n + j, n + i, i, n + i, j, j, n + i, n + j });
            }
            for (int i = 0; i < tri.Count; i += 3) tris.AddRange(new[] { tri[i], tri[i + 2], tri[i + 1], n + tri[i], n + tri[i + 1], n + tri[i + 2] });
            var mesh = new Mesh { name = "Hatsu outline" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Ear-clipping triangulation of a simple polygon (either winding). Null if it can't be cut.</summary>
        static List<int> Triangulate(IList<Vector2> pts)
        {
            int n = pts.Count;
            var idx = new List<int>();
            float area = 0f;
            for (int i = 0; i < n; i++)
            {
                var a = pts[i];
                var b = pts[(i + 1) % n];
                area += a.x * b.y - b.x * a.y;
            }
            for (int i = 0; i < n; i++) idx.Add(area > 0f ? i : n - 1 - i);
            var result = new List<int>();
            int guard = n * n;
            while (idx.Count > 3 && guard-- > 0)
            {
                bool clipped = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int i0 = idx[(i + idx.Count - 1) % idx.Count], i1 = idx[i], i2 = idx[(i + 1) % idx.Count];
                    Vector2 a = pts[i0], b = pts[i1], c = pts[i2];
                    if ((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x) <= 0f) continue; // reflex
                    bool inside = false;
                    foreach (int k in idx)
                    {
                        if (k == i0 || k == i1 || k == i2) continue;
                        if (InTriangle(pts[k], a, b, c)) { inside = true; break; }
                    }
                    if (inside) continue;
                    result.AddRange(new[] { i0, i1, i2 });
                    idx.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (!clipped) return null;
            }
            if (idx.Count == 3) result.AddRange(new[] { idx[0], idx[1], idx[2] });
            return result;
        }

        static bool InTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
            float d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y);
            float d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }
    }
}
