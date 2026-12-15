using UnityEditor;
using UnityEngine;

namespace HunterAwakening.EditorTools
{
    /// <summary>
    /// Life in the Woods: deer and rabbits about the meadows, glowing moon-herbs to forage, a hermit by the lake with
    /// errands, a hidden glade walled in by pines to the west, and wolf dens that wake at night.
    /// (Animals are built from primitives at runtime by Quadruped; the scene holds just their hosts.)
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        static readonly Vector3 HermitHut = new Vector3(36f, 0f, -36f);
        static readonly Vector3 GladeCenter = new Vector3(-80f, 0f, 22f);

        static void BuildWoodsLife(Transform respawn)
        {
            var root = new GameObject("Woods Life").transform;

            // Wildlife: deer in pairs at the meadow edges, rabbits scattered about.
            var deer = new[] { new Vector3(30f, 0f, 22f), new Vector3(-32f, 0f, 14f), new Vector3(-24f, 0f, -48f) };
            int n = 0;
            foreach (var at in deer)
                for (int i = 0; i < 2; i++)
                    Animal(root, Quadruped.Kind.Deer, at + new Vector3(i * 2.5f, 0f, i * 1.6f), 12f, n++);
            var rabbits = new[] { new Vector3(18f, 0f, 10f), new Vector3(-12f, 0f, 24f), new Vector3(-36f, 0f, -16f), new Vector3(26f, 0f, -14f),
                                  new Vector3(0f, 0f, 36f), new Vector3(46f, 0f, -24f), new Vector3(-50f, 0f, 30f) };
            foreach (var at in rabbits) Animal(root, Quadruped.Kind.Rabbit, at, 6f, n++);

            // Moon-herbs: five marked ones for the hermit, and a few more to snack on.
            var herbs = new (string id, Vector3 at)[]
            {
                ("a", new Vector3(41f, 0f, 3f)), ("b", new Vector3(-47f, 0f, -11f)), ("c", new Vector3(9f, 0f, 43f)),
                ("d", new Vector3(-19f, 0f, -61f)), ("e", new Vector3(58f, 0f, -40f)),
                (null, new Vector3(-62f, 0f, 40f)), (null, new Vector3(24f, 0f, 56f)), (null, GladeCenter + new Vector3(-3f, 0f, 4f)),
            };
            foreach (var (id, at) in herbs) Herb(root, id, at);

            BuildHermit(root);
            BuildGlade(root);
            WolfDen(root, new Vector3(46f, 0f, 46f), respawn, 0);
            WolfDen(root, new Vector3(-42f, 0f, -68f), respawn, 1);
        }

        static void Animal(Transform parent, Quadruped.Kind kind, Vector3 at, float range, int seed)
        {
            var go = Empty(kind.ToString(), parent, at, (seed * 73f) % 360f);
            go.AddComponent<Quadruped>().Configure(kind, seed);
            go.AddComponent<Critter>().Configure(kind, range);
        }

        static Material GlowMat(string name, Color color)
        {
            var mat = Mat(name, color);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Color.black);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>A clump of pale leaves on thin stems, glowing (MoonHerb drives the glow per renderer).</summary>
        static void Herb(Transform parent, string id, Vector3 at)
        {
            ClearScenery(at, 1.5f);
            var stem = Mat("HerbStem", new Color(0.3f, 0.45f, 0.32f));
            var leaf = GlowMat("MoonHerbLeaf", new Color(0.75f, 0.9f, 0.95f));
            var go = Empty(id != null ? $"Moon-Herb ({id})" : "Moon-Herb", parent, at, (at.x * 37f) % 360f);
            var rng = new System.Random(id != null ? id[0] : (int)(at.x * 13f));
            var leaves = new System.Collections.Generic.List<Renderer>();
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f + (float)rng.NextDouble() * 0.5f;
                float r = 0.12f + (float)rng.NextDouble() * 0.12f;
                float h = 0.25f + (float)rng.NextDouble() * 0.3f;
                var s = Prim(PrimitiveType.Cylinder, "Stem", go.transform, new Vector3(Mathf.Cos(a) * r * 0.5f, h * 0.5f, Mathf.Sin(a) * r * 0.5f),
                    new Vector3(0.02f, h * 0.5f, 0.02f), stem, false);
                s.transform.localRotation = Quaternion.Euler(Mathf.Sin(a) * 15f, 0f, -Mathf.Cos(a) * 15f);
                var l = Prim(PrimitiveType.Sphere, "Leaf", go.transform, new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r),
                    new Vector3(0.14f, 0.03f, 0.08f), leaf, false);
                l.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 25f);
                leaves.Add(l.GetComponent<Renderer>());
            }
            go.AddComponent<MoonHerb>().Configure(id, leaves.ToArray());
        }

        /// <summary>A small cabin east of the lake, a campfire, and the hermit sitting it out by the fire.</summary>
        static void BuildHermit(Transform parent)
        {
            ClearScenery(HermitHut, 9f);
            var hut = Prop("SM_HouseC", parent, HermitHut + new Vector3(3f, 0f, 0f), -90f, 0.62f, PropCollider.Mesh);
            if (hut != null) hut.name = "Hermit's Hut";

            var fire = Empty("Campfire", parent, HermitHut + new Vector3(-3.5f, 0f, 2.5f), 0f);
            var log = Mat("FireLog", new Color(0.3f, 0.2f, 0.12f));
            var stone = Mat("FireStone", new Color(0.45f, 0.44f, 0.42f));
            for (int i = 0; i < 7; i++)
            {
                float a = i / 7f * Mathf.PI * 2f;
                Prim(PrimitiveType.Sphere, "Stone", fire.transform, new Vector3(Mathf.Cos(a) * 0.55f, 0.08f, Mathf.Sin(a) * 0.55f), new Vector3(0.28f, 0.18f, 0.24f), stone, false);
            }
            for (int i = 0; i < 3; i++)
            {
                var l = Prim(PrimitiveType.Cylinder, "Log", fire.transform, new Vector3(0f, 0.12f, 0f), new Vector3(0.1f, 0.4f, 0.1f), log, false);
                l.transform.localRotation = Quaternion.Euler(70f, i * 60f, 0f);
            }
            var ember = GlowMat("Embers", new Color(1f, 0.45f, 0.1f));
            var embers = Prim(PrimitiveType.Sphere, "Embers", fire.transform, new Vector3(0f, 0.12f, 0f), new Vector3(0.4f, 0.12f, 0.4f), ember, false);
            var light = new GameObject("Fire Light").AddComponent<Light>();
            light.transform.SetParent(fire.transform, false);
            light.transform.localPosition = Vector3.up * 0.8f;
            light.type = LightType.Point;
            light.range = 11f;
            light.color = new Color(1f, 0.6f, 0.28f);
            light.shadows = LightShadows.None;
            light.enabled = false;
            fire.AddComponent<NightLight>().Configure(light, embers.GetComponent<Renderer>(), 0);

            var hermit = Person("SM_CandidateSlim", "Hermit", parent, HermitHut + new Vector3(-2.2f, 0f, 1.2f), -110f, 6, false);
            if (hermit != null)
            {
                hermit.transform.localScale = Vector3.one * 0.95f;
                hermit.AddComponent<Villager>().Configure(Villager.Role.Hermit, "Hermit Jin", 50);
            }
        }

        /// <summary>A clearing in the far west walled in by a ring of pines, with one gap facing the meadow.</summary>
        static void BuildGlade(Transform parent)
        {
            ClearScenery(GladeCenter, 15f);
            var root = Empty("Hidden Glade", parent, GladeCenter, 0f);
            var trunk = SceneLook.Mat("Trunk", new Color(0.32f, 0.22f, 0.14f), 0.1f);
            var pine = SceneLook.Mat("Pine", new Color(0.12f, 0.28f, 0.16f), 0.1f);
            var cone = SceneLook.ConeMesh();
            var rng = new System.Random(77);
            for (int ring = 0; ring < 2; ring++)
            {
                float radius = 11f + ring * 3f;
                int count = ring == 0 ? 22 : 26;
                for (int i = 0; i < count; i++)
                {
                    float deg = i * 360f / count + ring * 7f;
                    // The gap: a narrow way in from the east (towards the meadow), staggered between the rings.
                    float fromEast = Mathf.Abs(Mathf.DeltaAngle(deg, ring == 0 ? 0f : 12f));
                    if (fromEast < 11f) continue;
                    float a = deg * Mathf.Deg2Rad;
                    var pos = GladeCenter + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (radius + (float)rng.NextDouble());
                    SceneLook.Pine(root.transform, pos, 1.2f + (float)rng.NextDouble() * 0.5f, trunk, pine, cone, (float)rng.NextDouble() * 360f);
                }
            }

            // A still pond, a ring of standing stones and a weathered shrine.
            var pond = Prim(PrimitiveType.Cylinder, "Pond", root.transform, new Vector3(2.5f, 0.03f, -2.5f), new Vector3(5f, 0.02f, 3.6f), RipplingSea(), false);
            pond.AddComponent<TextureScroll>().Configure(new Vector2(0.01f, 0.006f), new Vector2(-0.008f, 0.012f), 0f);
            var moss = Mat("MossStone", new Color(0.4f, 0.46f, 0.38f));
            for (int i = 0; i < 7; i++)
            {
                float a = (i / 7f * 360f + 25f) * Mathf.Deg2Rad;
                var s = Prim(PrimitiveType.Cube, "Standing Stone", root.transform, new Vector3(Mathf.Cos(a) * 6.5f, 0.9f, Mathf.Sin(a) * 6.5f),
                    new Vector3(0.6f, 1.8f + (i % 3) * 0.35f, 0.4f), moss);
                s.transform.localRotation = Quaternion.Euler((i % 2) * 6f, -i / 7f * 360f, (i % 3) * 4f);
            }
            var wood = Mat("ShrineWood", new Color(0.42f, 0.26f, 0.16f));
            var roof = Mat("ShrineRoof", new Color(0.3f, 0.12f, 0.1f));
            var shrine = Empty("Shrine", root.transform, new Vector3(-3.5f, 0f, 1.5f), 90f, true);
            Prim(PrimitiveType.Cube, "Base", shrine.transform, new Vector3(0f, 0.25f, 0f), new Vector3(1.6f, 0.5f, 1.2f), moss);
            Prim(PrimitiveType.Cube, "Box", shrine.transform, new Vector3(0f, 0.9f, 0f), new Vector3(1f, 0.8f, 0.8f), wood);
            var r1 = Prim(PrimitiveType.Cube, "Roof", shrine.transform, new Vector3(0f, 1.5f, 0.3f), new Vector3(1.5f, 0.08f, 0.8f), roof, false);
            r1.transform.localRotation = Quaternion.Euler(-28f, 0f, 0f);
            var r2 = Prim(PrimitiveType.Cube, "Roof", shrine.transform, new Vector3(0f, 1.5f, -0.3f), new Vector3(1.5f, 0.08f, 0.8f), roof, false);
            r2.transform.localRotation = Quaternion.Euler(28f, 0f, 0f);
            var glow = GlowMat("ShrineGlow", new Color(0.9f, 0.85f, 0.6f));
            var orb = Prim(PrimitiveType.Sphere, "Offering", shrine.transform, new Vector3(0f, 1.35f, 0.42f), Vector3.one * 0.2f, glow, false);
            var light = new GameObject("Shrine Light").AddComponent<Light>();
            light.transform.SetParent(shrine.transform, false);
            light.transform.localPosition = new Vector3(0f, 1.6f, 0.8f);
            light.type = LightType.Point;
            light.range = 9f;
            light.color = new Color(1f, 0.9f, 0.6f);
            light.shadows = LightShadows.None;
            light.enabled = false;
            shrine.AddComponent<NightLight>().Configure(light, orb.GetComponent<Renderer>(), 0);
            root.AddComponent<SecretGlade>();
        }

        /// <summary>A den of rocks and bones where a pack of three gathers at night.</summary>
        static void WolfDen(Transform parent, Vector3 at, Transform respawn, int index)
        {
            ClearScenery(at, 7f);
            var den = Empty($"Wolf Den {index + 1}", parent, at, index * 140f);
            var rock = SceneLook.Mat("Rock", new Color(0.44f, 0.45f, 0.44f), 0.15f);
            var rockMesh = SceneLook.RockMesh();
            for (int i = 0; i < 5; i++)
            {
                float a = i / 5f * Mathf.PI * 1.4f + 0.8f;
                var go = SceneLook.Part(den.transform, "Den Rock", rockMesh, rock, at + new Vector3(Mathf.Cos(a) * 4f, 0f, Mathf.Sin(a) * 4f),
                    new Vector3(2.2f, 1.4f + (i % 2) * 0.8f, 1.8f), Quaternion.Euler(0f, i * 61f, 0f));
                go.AddComponent<MeshCollider>().sharedMesh = rockMesh;
            }
            var bone = Mat("Bone", new Color(0.86f, 0.83f, 0.76f));
            for (int i = 0; i < 4; i++)
            {
                var b = Prim(PrimitiveType.Capsule, "Bone", den.transform, new Vector3(-1f + i * 0.7f, 0.05f, 0.6f * (i % 2)), new Vector3(0.08f, 0.25f, 0.08f), bone, false);
                b.transform.localRotation = Quaternion.Euler(90f, i * 47f, 0f);
            }
            var wolves = new EnemyController[3];
            for (int i = 0; i < 3; i++)
            {
                var host = Empty("Forest Wolf", den.transform, new Vector3((i - 1) * 2.2f, 0.05f, 1.5f + (i % 2) * 1.2f), 0f, true);
                var cc = host.AddComponent<CharacterController>();
                cc.height = 1.1f;
                cc.radius = 0.42f;
                cc.center = Vector3.up * (0.55f + cc.skinWidth);
                host.AddComponent<Health>();
                wolves[i] = host.AddComponent<EnemyController>();
                host.AddComponent<Quadruped>().Configure(Quadruped.Kind.Wolf, 100 + index * 3 + i);
            }
            den.AddComponent<WolfPack>().Configure(wolves, respawn);
        }
    }
}
