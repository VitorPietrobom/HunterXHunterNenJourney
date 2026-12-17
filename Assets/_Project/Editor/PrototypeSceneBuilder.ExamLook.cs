using UnityEditor;
using UnityEngine;

namespace HunterAwakening.EditorTools
{
    /// <summary>
    /// Dresses the exam site: paved stone underfoot and hewn rock walls instead of flat colour, a carved gate with
    /// braziers and banners at the tunnel mouth, stone ribs down the tunnel, and in the swamp reeds, lily pads and a
    /// plank boardwalk leading the way to the tower.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        static Material TexturedMat(string name, Color tint, string texture, Vector2 tiling, float smoothness = 0.1f)
        {
            var mat = Mat(name, tint);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/_Project/Art/Environment/{texture}.png");
            if (tex != null)
            {
                mat.SetTexture("_BaseMap", tex);
                mat.SetTextureScale("_BaseMap", tiling);
            }
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void Retexture(string objectName, Transform under, Material mat)
        {
            foreach (var r in under.GetComponentsInChildren<MeshRenderer>())
                if (r.name == objectName) r.sharedMaterial = mat;
        }

        static void DressExamSite(Transform plaza, Transform tunnel, Transform swamp, float swampStart)
        {
            // Surfaces: paving on the plaza and tunnel floor, block-laid tunnel walls, raw rock on the cliffs.
            Retexture("Plaza Floor", plaza, TexturedMat("ExamPaving", new Color(0.78f, 0.75f, 0.7f), "StoneBlocks", new Vector2(10f, 8.5f)));
            Retexture("Floor", tunnel, TexturedMat("TunnelPaving", new Color(0.62f, 0.6f, 0.56f), "StoneBlocks", new Vector2(2.5f, 5f)));
            var tunnelWall = TexturedMat("TunnelBlocks", new Color(0.5f, 0.48f, 0.45f), "StoneBlocks", new Vector2(6f, 2f));
            Retexture("Wall W", tunnel, tunnelWall);
            Retexture("Wall E", tunnel, tunnelWall);
            Retexture("Roof", tunnel, TexturedMat("TunnelRoof", new Color(0.32f, 0.31f, 0.3f), "Rock", new Vector2(3f, 6f)));
            var cliffRock = TexturedMat("CliffRock", new Color(0.55f, 0.53f, 0.5f), "Rock", new Vector2(6f, 3f));
            Retexture("Cliff", plaza, cliffRock);

            var rng = new System.Random(4242);
            float R(float min, float max) => min + (float)rng.NextDouble() * (max - min);
            var rock = SceneLook.Mat("Rock", new Color(0.44f, 0.45f, 0.44f), 0.15f);
            var rockMesh = SceneLook.RockMesh();

            // Boulders along the cliff feet and tops, so the walls don't meet floor and sky in ruler-straight lines.
            var boulders = Empty("Cliff Boulders", plaza, Vector3.zero, 0f, true).transform;
            void Boulder(Vector3 at, float size, bool collide)
            {
                var b = SceneLook.Part(boulders, "Boulder", rockMesh, rock, at, new Vector3(size * R(0.9f, 1.4f), size * R(0.6f, 1f), size * R(0.9f, 1.3f)),
                    Quaternion.Euler(R(-8f, 8f), R(0f, 360f), R(-8f, 8f)));
                if (collide) b.AddComponent<MeshCollider>().sharedMesh = rockMesh;
            }
            for (float z = -14f; z <= 13f; z += R(2.5f, 4f))
            {
                Boulder(new Vector3(-18.6f, 0f, z), R(1.6f, 2.6f), true);
                Boulder(new Vector3(18.6f, 0f, z), R(1.6f, 2.6f), true);
                Boulder(new Vector3(-20f, 13f, z), R(3f, 5f), false);
                Boulder(new Vector3(20f, 13f, z), R(3f, 5f), false);
            }
            for (float x = -19f; x <= 19f; x += R(2.8f, 4.5f))
            {
                if (Mathf.Abs(x) > 4.5f) Boulder(new Vector3(x, 0f, -15.6f), R(1.6f, 2.6f), true); // clear of the arrival lift
                Boulder(new Vector3(x, 13f, -18f), R(3f, 5f), false);
                if (Mathf.Abs(x) > 7f) Boulder(new Vector3(x, 13f, 17f), R(3f, 5f), false);
            }

            BuildExamGate(plaza);

            // Tunnel ribs: hewn posts and beams every 10 m, the old works holding the hill up.
            var ribStone = Mat("ExamStoneDark", new Color(0.28f, 0.27f, 0.26f));
            for (float z = TunnelStart + 5f; z < TunnelStart + TunnelLength; z += 10f)
            {
                if (InCavern(z)) continue;
                var rib = Empty("Rib", tunnel, new Vector3(0f, 0f, z), 0f).transform;
                Prim(PrimitiveType.Cube, "Post", rib, new Vector3(-TunnelWidth / 2f + 0.25f, TunnelHeight / 2f, 0f), new Vector3(0.5f, TunnelHeight, 0.7f), ribStone, false);
                Prim(PrimitiveType.Cube, "Post", rib, new Vector3(TunnelWidth / 2f - 0.25f, TunnelHeight / 2f, 0f), new Vector3(0.5f, TunnelHeight, 0.7f), ribStone, false);
                Prim(PrimitiveType.Cube, "Beam", rib, new Vector3(0f, TunnelHeight - 0.3f, 0f), new Vector3(TunnelWidth, 0.6f, 0.75f), ribStone, false);
            }

            DressSwamp(swamp, swampStart, rng);
        }

        /// <summary>A carved stone gate over the tunnel mouth: pillars, a lintel bearing the exam's name, braziers, banners.</summary>
        static void BuildExamGate(Transform plaza)
        {
            var carved = TexturedMat("GateStone", new Color(0.72f, 0.68f, 0.6f), "StoneBlocks", new Vector2(1f, 3f));
            var gate = Empty("Exam Gate", plaza, new Vector3(0f, 0f, TunnelStart - 1.1f), 0f, true).transform;
            foreach (float x in new[] { -1f, 1f })
            {
                Prim(PrimitiveType.Cube, "Pillar", gate, new Vector3(x * 5.1f, 4.5f, 0f), new Vector3(1.6f, 9f, 1.8f), carved);
                Prim(PrimitiveType.Cube, "Plinth", gate, new Vector3(x * 5.1f, 0.4f, 0f), new Vector3(2.1f, 0.8f, 2.3f), carved);
                Prim(PrimitiveType.Cube, "Capital", gate, new Vector3(x * 5.1f, 9.2f, 0f), new Vector3(2f, 0.5f, 2.1f), carved);
            }
            Prim(PrimitiveType.Cube, "Lintel", gate, new Vector3(0f, 10.1f, 0f), new Vector3(13.4f, 1.6f, 2.1f), carved);
            Prim(PrimitiveType.Cube, "Cornice", gate, new Vector3(0f, 11.1f, 0f), new Vector3(14.2f, 0.4f, 2.4f), carved);
            Prim(PrimitiveType.Cube, "Keystone", gate, new Vector3(0f, 11.9f, 0f), new Vector3(2.4f, 1.4f, 1.6f), carved);

            // The name carved into the lintel (the old floating sign moves here).
            var sign = plaza.Find("Sign Text");
            if (sign != null)
            {
                sign.position = new Vector3(0f, 10.1f, TunnelStart - 2.22f);
                var text = sign.GetComponent<TextMesh>();
                text.characterSize = 0.16f;
                text.color = new Color(0.98f, 0.82f, 0.42f);
            }

            // Braziers either side of the mouth, on stands, burning.
            var iron = Mat("BrazierIron", new Color(0.16f, 0.15f, 0.14f));
            var flame = Mat("BrazierFlame", new Color(1f, 0.55f, 0.15f));
            flame.EnableKeyword("_EMISSION");
            flame.SetColor("_EmissionColor", new Color(1f, 0.5f, 0.12f) * 4f);
            foreach (float x in new[] { -1f, 1f })
            {
                var stand = Empty("Brazier", plaza, new Vector3(x * 7.4f, 0f, TunnelStart - 4f), 0f, true).transform;
                Prim(PrimitiveType.Cylinder, "Stand", stand, new Vector3(0f, 0.75f, 0f), new Vector3(0.18f, 0.75f, 0.18f), iron);
                Prim(PrimitiveType.Cylinder, "Foot", stand, new Vector3(0f, 0.05f, 0f), new Vector3(0.8f, 0.05f, 0.8f), iron, false);
                Prim(PrimitiveType.Cylinder, "Bowl", stand, new Vector3(0f, 1.6f, 0f), new Vector3(1.1f, 0.15f, 1.1f), iron, false);
                var fire = Prim(PrimitiveType.Sphere, "Coals", stand, new Vector3(0f, 1.75f, 0f), new Vector3(0.85f, 0.35f, 0.85f), flame, false);
                for (int i = 0; i < 3; i++)
                {
                    var tongue = Prim(PrimitiveType.Sphere, "Flame", stand, new Vector3((i - 1) * 0.18f, 2.05f + (i % 2) * 0.12f, (i % 2) * 0.12f),
                        new Vector3(0.28f, 0.6f - (i % 2) * 0.15f, 0.28f), flame, false);
                    tongue.transform.localRotation = Quaternion.Euler(0f, 0f, (i - 1) * 12f);
                }
                var light = new GameObject("Brazier Light").AddComponent<Light>();
                light.transform.SetParent(stand, false);
                light.transform.localPosition = new Vector3(0f, 2.4f, 0f);
                light.type = LightType.Point;
                light.range = 13f;
                light.intensity = 3f;
                light.color = new Color(1f, 0.62f, 0.3f);
                light.shadows = LightShadows.None;
                stand.gameObject.AddComponent<Flicker>().Configure(light, 3f, 0.3f);
            }

            // Banners down the cliff face either side of the gate: deep red cloth, a gold band, the Hunter cross.
            var cloth = Mat("BannerCloth", new Color(0.5f, 0.1f, 0.1f));
            var gold = Mat("BannerGold", new Color(0.85f, 0.66f, 0.25f));
            foreach (float x in new[] { -13f, -8.6f, 8.6f, 13f })
            {
                var banner = Empty("Banner", plaza, new Vector3(x, 0f, TunnelStart - 1.04f), 0f, true).transform;
                Prim(PrimitiveType.Cube, "Pole", banner, new Vector3(0f, 12.6f, -0.2f), new Vector3(2.6f, 0.12f, 0.12f), iron, false);
                Prim(PrimitiveType.Cube, "Cloth", banner, new Vector3(0f, 9.4f, -0.1f), new Vector3(2.2f, 6.3f, 0.05f), cloth, false);
                Prim(PrimitiveType.Cube, "Band", banner, new Vector3(0f, 11.9f, -0.13f), new Vector3(2.2f, 0.25f, 0.02f), gold, false);
                Prim(PrimitiveType.Cube, "Cross V", banner, new Vector3(0f, 9.6f, -0.13f), new Vector3(0.22f, 2.4f, 0.02f), gold, false);
                Prim(PrimitiveType.Cube, "Cross H", banner, new Vector3(0f, 10.1f, -0.13f), new Vector3(1.3f, 0.22f, 0.02f), gold, false);
                var tail = Prim(PrimitiveType.Cube, "Tail", banner, new Vector3(0f, 6.05f, -0.1f), new Vector3(1.55f, 1.55f, 0.05f), cloth, false);
                tail.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            }
        }

        /// <summary>Reeds round the pools, lily pads on them, and a plank boardwalk along the route to the tower.</summary>
        static void DressSwamp(Transform swamp, float swampStart, System.Random rng)
        {
            float R(float min, float max) => min + (float)rng.NextDouble() * (max - min);
            var reed = Mat("Reed", new Color(0.36f, 0.4f, 0.2f));
            var reedTip = Mat("ReedTip", new Color(0.32f, 0.22f, 0.12f));
            var pad = Mat("LilyPad", new Color(0.22f, 0.4f, 0.18f));
            var flower = Mat("LilyFlower", new Color(0.95f, 0.85f, 0.9f));
            var pools = new System.Collections.Generic.List<Transform>();
            foreach (Transform child in swamp) if (child.name == "Pool") pools.Add(child);
            var life = Empty("Swamp Plants", swamp, Vector3.zero, 0f, true).transform;
            foreach (var pool in pools)
            {
                var c = pool.position;
                float rx = pool.lossyScale.x * 0.5f, rz = pool.lossyScale.z * 0.5f;
                // Reed clumps round the rim.
                int clumps = rng.Next(3, 7);
                for (int k = 0; k < clumps; k++)
                {
                    float a = R(0f, Mathf.PI * 2f);
                    var local = new Vector3(Mathf.Cos(a) * rx, 0f, Mathf.Sin(a) * rz);
                    var at = c + pool.rotation * local;
                    if (Mathf.Abs(at.x) < 4f) continue; // keep the route clear
                    var clump = Empty("Reeds", life, new Vector3(at.x, SwampY, at.z), R(0f, 360f)).transform;
                    int stems = rng.Next(5, 10);
                    for (int s = 0; s < stems; s++)
                    {
                        float h = R(0.9f, 1.8f);
                        var stem = Prim(PrimitiveType.Cylinder, "Reed", clump, new Vector3(R(-0.5f, 0.5f), h / 2f, R(-0.5f, 0.5f)), new Vector3(0.04f, h / 2f, 0.04f), reed, false);
                        stem.transform.localRotation = Quaternion.Euler(R(-12f, 12f), 0f, R(-12f, 12f));
                        if (s % 3 == 0)
                            Prim(PrimitiveType.Capsule, "Head", stem.transform, new Vector3(0f, 0.85f, 0f), new Vector3(1.6f, 0.14f, 1.6f), reedTip, false);
                    }
                }
                // Lily pads afloat.
                int pads = rng.Next(3, 8);
                for (int k = 0; k < pads; k++)
                {
                    var local = new Vector3(R(-0.6f, 0.6f) * rx, 0f, R(-0.6f, 0.6f) * rz);
                    var at = c + pool.rotation * local + Vector3.up * 0.03f;
                    float size = R(0.5f, 1.1f);
                    Prim(PrimitiveType.Cylinder, "Lily Pad", life, at, new Vector3(size, 0.01f, size), pad, false);
                    if (rng.NextDouble() < 0.25)
                        Prim(PrimitiveType.Sphere, "Lily", life, at + Vector3.up * 0.08f, new Vector3(0.2f, 0.12f, 0.2f), flower, false);
                }
            }

            // The boardwalk: planks on short posts, from the stairs' top to the foot of the tower.
            var plank = TexturedMat("BoardwalkPlank", new Color(0.4f, 0.3f, 0.2f), "Dirt", new Vector2(0.5f, 2f));
            var post = Mat("BoardwalkPost", new Color(0.25f, 0.18f, 0.12f));
            var walk = Empty("Boardwalk", swamp, Vector3.zero, 0f, true).transform;
            float end = TowerCenter.z - TowerRadius - 3f;
            for (float z = swampStart + 3f; z < end; z += 0.62f)
            {
                if (Mathf.Abs(z - BeastClearing(swampStart).z) < 13f) continue; // the clearing is open ground
                if (z > TowerCenter.z - CausewayFromTower) break; // the causeway takes over across the lake
                var p = Prim(PrimitiveType.Cube, "Plank", walk, new Vector3(R(-0.04f, 0.04f), SwampY + 0.06f, z), new Vector3(2.4f, 0.08f, 0.5f), plank, false);
                p.transform.localRotation = Quaternion.Euler(0f, R(-2.5f, 2.5f), 0f);
                if (Mathf.Repeat(z - swampStart, 6.2f) < 0.62f)
                    foreach (float x in new[] { -1.3f, 1.3f })
                        Prim(PrimitiveType.Cylinder, "Post", walk, new Vector3(x, SwampY + 0.25f, z), new Vector3(0.14f, 0.3f, 0.14f), post, false);
            }
        }
    }
}
