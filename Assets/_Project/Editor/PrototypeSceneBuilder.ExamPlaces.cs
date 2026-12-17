using UnityEngine;

namespace HunterAwakening.EditorTools
{
    /// <summary>
    /// Landmarks along the exam course, one per stage: the arrival lift and badge desk on the plaza; a cavern halfway
    /// down the tunnel, crossed by an underground stream; and in the swamp a sunken ruin round the beast clearing, a
    /// stilt-hut ruin and a giant fallen tree to steer by, and a black lake crossed by a lantern-lit causeway to the
    /// tower. The course itself (checkpoints, beasts, duel) is unchanged.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        // The cavern replaces the tunnel's 20 m sections between these two marks.
        const float CavernStart = 96f, CavernEnd = 136f, CavernWidth = 36f, CavernHeight = 14f;
        /// <summary>The causeway starts this far before the tower's centre; the boardwalk stops there.</summary>
        const float CausewayFromTower = 50f;
        const float RuinRadius = 16f;
        // A long band of black water across the swamp, between the ruin and the ground at the tower's foot where the
        // candidates gather to watch the duel.
        static readonly Vector3 LakeCenterOffset = new Vector3(0f, 0f, -39f); // from the tower
        static readonly Vector2 LakeSize = new Vector2(90f, 16f);
        static readonly Vector3 StiltRuinOffset = new Vector3(-55f, 0f, 74f);  // from the swamp's start
        static readonly Vector3 FallenTreeOffset = new Vector3(48f, 0f, 139f);

        static bool InCavern(float z) => z >= CavernStart && z < CavernEnd;

        /// <summary>True near a swamp landmark (the ruin, the lake, the stilt huts, the fallen tree): scatter keeps off.</summary>
        static bool NearSwampLandmark(Vector3 at, float swampStart, float margin)
        {
            var flat = new Vector2(at.x, at.z);
            var ruin = BeastClearing(swampStart);
            if (Vector2.Distance(flat, new Vector2(ruin.x, ruin.z)) < RuinRadius + 4f + margin) return true;
            var lake = TowerCenter + LakeCenterOffset;
            var d = new Vector2((at.x - lake.x) / (LakeSize.x * 0.5f + margin), (at.z - lake.z) / (LakeSize.y * 0.5f + margin));
            if (d.sqrMagnitude < 1f) return true;
            if (Vector2.Distance(flat, new Vector2(StiltRuinOffset.x, swampStart + StiltRuinOffset.z)) < 16f + margin) return true;
            if (Vector2.Distance(flat, new Vector2(FallenTreeOffset.x, swampStart + FallenTreeOffset.z)) < 22f + margin) return true;
            return false;
        }

        // ------------------------------------------------------------------ The plaza: arrival

        /// <summary>The lift the candidates came down in, set into the south cliff; the badge desk; benches.</summary>
        static void BuildExamArrival(Transform plaza)
        {
            var carved = TexturedMat("GateStone", new Color(0.72f, 0.68f, 0.6f), "StoneBlocks", new Vector2(1f, 3f));
            var iron = Mat("BrazierIron", new Color(0.16f, 0.15f, 0.14f));
            var shaft = Mat("LiftShaft", new Color(0.06f, 0.06f, 0.07f));
            var wood = Mat("PierWood", new Color(0.42f, 0.32f, 0.22f));
            var lampGlow = Mat("TunnelLamp", new Color(1f, 0.8f, 0.5f));

            // The lift: a dark shaft in the cliff behind an iron cage, a carved frame, a lamp over it.
            var lift = Empty("Arrival Lift", plaza, new Vector3(0f, 0f, -15.9f), 0f, true).transform;
            Prim(PrimitiveType.Cube, "Shaft", lift, new Vector3(0f, 2.4f, -0.05f), new Vector3(4.4f, 4.8f, 0.1f), shaft, false);
            foreach (float x in new[] { -1f, 1f })
                Prim(PrimitiveType.Cube, "Frame", lift, new Vector3(x * 2.6f, 2.7f, 0.2f), new Vector3(0.8f, 5.4f, 0.6f), carved);
            Prim(PrimitiveType.Cube, "Lintel", lift, new Vector3(0f, 5.7f, 0.2f), new Vector3(6f, 0.8f, 0.7f), carved);
            for (int i = 0; i < 9; i++)
                Prim(PrimitiveType.Cube, "Bar", lift, new Vector3(-2f + i * 0.5f, 2.4f, 0.35f), new Vector3(0.06f, 4.8f, 0.06f), iron, false);
            foreach (float y in new[] { 0.1f, 2.4f, 4.7f })
                Prim(PrimitiveType.Cube, "Rail", lift, new Vector3(0f, y, 0.35f), new Vector3(4.2f, 0.1f, 0.08f), iron, false);
            var lamp = Prim(PrimitiveType.Cube, "Lamp", lift, new Vector3(0f, 6.4f, 0.5f), new Vector3(0.5f, 0.4f, 0.3f), lampGlow, false);
            var light = new GameObject("Lift Light").AddComponent<Light>();
            light.transform.SetParent(lamp.transform, false);
            light.transform.localPosition = new Vector3(0f, -1f, 2f);
            light.type = LightType.Point;
            light.range = 12f;
            light.intensity = 2f;
            light.color = new Color(1f, 0.78f, 0.5f);
            light.shadows = LightShadows.None;
            WorldSignBoard(plaza, "ARRIVALS", new Vector3(5.5f, 0f, -13.5f), 160f);

            // The badge desk in the south-west corner, a clerk behind it handing out numbers.
            var desk = Empty("Badge Desk", plaza, new Vector3(-12f, 0f, -10f), 30f, true).transform;
            Prim(PrimitiveType.Cube, "Desk", desk, new Vector3(0f, 0.5f, 0f), new Vector3(3.2f, 1f, 0.9f), wood);
            Prim(PrimitiveType.Cube, "Top", desk, new Vector3(0f, 1.03f, 0f), new Vector3(3.4f, 0.06f, 1.1f), carved, false);
            var badge = Mat("BadgePlate", new Color(0.86f, 0.84f, 0.8f));
            for (int i = 0; i < 6; i++)
                Prim(PrimitiveType.Cylinder, "Badge", desk, new Vector3(-1.2f + i * 0.35f, 1.08f, 0.15f), new Vector3(0.22f, 0.01f, 0.22f), badge, false);
            var clerk = Person("SM_CandidateSlim", "Badge Clerk", desk, desk.TransformPoint(new Vector3(0f, 0f, -0.9f)), desk.eulerAngles.y, 21, false);
            if (clerk != null) Talker(clerk, Villager.Role.Generic, "Badge Clerk", 47);
            WorldSignBoard(desk, "BADGES", new Vector3(0f, 0f, -1.9f), 0f);

            // Benches in front of the boulders along the east cliff, for those waiting.
            foreach (float z in new[] { -10f, -4f, 2f })
                StationProps.Bench(Empty("Bench", plaza, new Vector3(15.6f, 0f, z), 90f, true));
        }

        // ------------------------------------------------------------------ The tunnel: the cavern

        /// <summary>
        /// A wide cave halfway down the Marathon: rock walls and roof, a stream across the floor under a stone bridge,
        /// stalactites, and blue crystals that light it.
        /// </summary>
        static void BuildCavern(Transform tunnel, Material stone, Material darkStone)
        {
            var root = Empty("Cavern", tunnel, Vector3.zero, 0f, true).transform;
            float length = CavernEnd - CavernStart, mid = (CavernStart + CavernEnd) / 2f, half = CavernWidth / 2f;
            var rockWall = TexturedMat("CavernRock", new Color(0.42f, 0.4f, 0.38f), "Rock", new Vector2(4f, 2f));
            var floor = TexturedMat("CavernFloor", new Color(0.5f, 0.47f, 0.43f), "Rock", new Vector2(6f, 6f));

            Prim(PrimitiveType.Cube, "Cavern Floor", root, new Vector3(0f, -0.5f, mid), new Vector3(CavernWidth + 2f, 1f, length), floor);
            Prim(PrimitiveType.Cube, "Cavern Roof", root, new Vector3(0f, CavernHeight + 0.5f, mid), new Vector3(CavernWidth + 2f, 1f, length), rockWall);
            foreach (float x in new[] { -1f, 1f })
                Prim(PrimitiveType.Cube, "Cavern Wall", root, new Vector3(x * (half + 0.5f), CavernHeight / 2f, mid), new Vector3(1f, CavernHeight, length), rockWall);
            // End walls with the tunnel's mouth left open in each.
            float side = (CavernWidth - TunnelWidth) / 2f;
            foreach (float z in new[] { CavernStart, CavernEnd })
            {
                foreach (float x in new[] { -1f, 1f })
                    Prim(PrimitiveType.Cube, "Cavern End", root, new Vector3(x * (TunnelWidth / 2f + side / 2f), CavernHeight / 2f, z), new Vector3(side, CavernHeight, 1f), rockWall);
                Prim(PrimitiveType.Cube, "Cavern Lintel", root, new Vector3(0f, (TunnelHeight + CavernHeight) / 2f, z), new Vector3(TunnelWidth, CavernHeight - TunnelHeight, 1f), rockWall);
            }

            var rng = new System.Random(1360);
            float R(float min, float max) => min + (float)rng.NextDouble() * (max - min);
            var rock = SceneLook.Mat("Rock", new Color(0.44f, 0.45f, 0.44f), 0.15f);
            var rockMesh = SceneLook.RockMesh();
            var cone = SceneLook.ConeMesh();

            // The stream: across the floor from wall to wall, under a low stone bridge.
            var water = Mat("CavernWater", new Color(0.08f, 0.14f, 0.16f));
            water.SetFloat("_Smoothness", 0.95f);
            Prim(PrimitiveType.Cube, "Stream", root, new Vector3(0f, 0.02f, mid), new Vector3(CavernWidth, 0.04f, 4.5f), water, false);
            var bridge = Empty("Bridge", root, new Vector3(0f, 0f, mid), 0f, true).transform;
            Prim(PrimitiveType.Cube, "Deck", bridge, new Vector3(0f, 0.35f, 0f), new Vector3(TunnelWidth - 2f, 0.3f, 6.5f), stone);
            foreach (float z in new[] { -4.53f, 4.53f })
            {
                // Ramps on and off (0.5 m over 2.6 m), so nobody stubs a toe on the deck's edge.
                var ramp = Prim(PrimitiveType.Cube, "Ramp", bridge, new Vector3(0f, 0.15f, z), new Vector3(TunnelWidth - 2f, 0.2f, 2.6f), stone);
                ramp.transform.localRotation = Quaternion.Euler(z > 0f ? 11f : -11f, 0f, 0f);
            }
            foreach (float x in new[] { -1f, 1f })
                Prim(PrimitiveType.Cube, "Parapet", bridge, new Vector3(x * ((TunnelWidth - 2f) / 2f - 0.15f), 0.8f, 0f), new Vector3(0.3f, 0.6f, 6.5f), darkStone);
            for (int i = 0; i < 14; i++)
            {
                float x = R(-half + 1f, half - 1f);
                if (Mathf.Abs(x) < TunnelWidth / 2f + 1f) continue;
                SceneLook.Part(root, "Stream Rock", rockMesh, rock, new Vector3(x, R(-0.1f, 0.1f), mid + R(-3f, 3f)), new Vector3(R(0.5f, 1.4f), R(0.3f, 0.7f), R(0.5f, 1.4f)), Quaternion.Euler(0f, R(0f, 360f), 0f));
            }

            // Stalactites from the roof, boulders heaped along the walls.
            for (int i = 0; i < 40; i++)
            {
                var at = new Vector3(R(-half + 1f, half - 1f), CavernHeight - 0.1f, R(CavernStart + 2f, CavernEnd - 2f));
                float len = Mathf.Abs(at.x) < TunnelWidth ? R(0.8f, 2.2f) : R(1.5f, 5f); // short over the running line
                SceneLook.Part(root, "Stalactite", cone, rock, at + Vector3.down * len / 2f, new Vector3(R(0.5f, 1.2f), len, R(0.5f, 1.2f)), Quaternion.Euler(180f, R(0f, 360f), 0f), shadows: false);
            }
            for (int i = 0; i < 26; i++)
            {
                float x = (i % 2 == 0 ? -1f : 1f) * R(half - 3f, half - 0.5f);
                var b = SceneLook.Part(root, "Boulder", rockMesh, rock, new Vector3(x, 0f, R(CavernStart + 1.5f, CavernEnd - 1.5f)),
                    new Vector3(R(1.5f, 3.5f), R(1f, 3f), R(1.5f, 3.5f)), Quaternion.Euler(R(-8f, 8f), R(0f, 360f), R(-8f, 8f)));
                b.AddComponent<MeshCollider>().sharedMesh = rockMesh;
            }

            // Blue crystal clusters on the walls, each with a cold light: the cave's only lamps.
            var crystal = Mat("CavernCrystal", new Color(0.45f, 0.8f, 1f));
            crystal.EnableKeyword("_EMISSION");
            crystal.SetColor("_EmissionColor", new Color(0.35f, 0.75f, 1f) * 3f);
            foreach (var at in new[] { new Vector3(-half + 1f, 0f, CavernStart + 8f), new Vector3(half - 1f, 0f, CavernStart + 15f), new Vector3(-half + 1.5f, 0f, CavernEnd - 12f), new Vector3(half - 1.2f, 0f, CavernEnd - 6f) })
            {
                var cluster = Empty("Crystals", root, at, R(0f, 360f), true).transform;
                for (int k = 0; k < 6; k++)
                {
                    float h = R(0.8f, 2.4f);
                    var shard = Prim(PrimitiveType.Cube, "Crystal", cluster, new Vector3(R(-0.6f, 0.6f), h / 2f, R(-0.6f, 0.6f)), new Vector3(0.3f, h, 0.3f), crystal, false);
                    shard.transform.localRotation = Quaternion.Euler(R(-20f, 20f), R(0f, 90f), R(-20f, 20f));
                }
                var glow = new GameObject("Crystal Light").AddComponent<Light>();
                glow.transform.SetParent(cluster, false);
                glow.transform.localPosition = new Vector3(0f, 1.6f, 0f);
                glow.type = LightType.Point;
                glow.range = 18f;
                glow.intensity = 2.4f;
                glow.color = new Color(0.45f, 0.75f, 1f);
                glow.shadows = LightShadows.None;
            }
            // A warm lamp on the bridge, so the way on is never lost.
            var lamp = Mat("TunnelLamp", new Color(1f, 0.8f, 0.5f));
            var post = Prim(PrimitiveType.Cube, "Bridge Lamp", root, new Vector3(-TunnelWidth / 2f + 1.3f, 1.6f, mid + 3f), new Vector3(0.2f, 0.4f, 0.2f), lamp, false);
            var warm = new GameObject("Lamp Light").AddComponent<Light>();
            warm.transform.SetParent(post.transform, false);
            warm.type = LightType.Point;
            warm.range = 12f;
            warm.intensity = 1.8f;
            warm.color = new Color(1f, 0.78f, 0.5f);
            warm.shadows = LightShadows.None;
            Prim(PrimitiveType.Cube, "Lamp Post", root, new Vector3(-TunnelWidth / 2f + 1.3f, 0.7f, mid + 3f), new Vector3(0.12f, 1.4f, 0.12f), darkStone, false);
        }

        // ------------------------------------------------------------------ The swamp: landmarks

        static void BuildSwampLandmarks(Transform swamp, float swampStart, Material stone, Material darkStone, Material moss, Material bog)
        {
            var rng = new System.Random(2718);
            BuildSunkenRuin(swamp, BeastClearing(swampStart), stone, darkStone, moss, rng);
            BuildBlackLake(swamp, stone, darkStone, bog);
            BuildStiltRuin(swamp, new Vector3(StiltRuinOffset.x, SwampY, swampStart + StiltRuinOffset.z), rng);
            BuildFallenTree(swamp, new Vector3(FallenTreeOffset.x, SwampY, swampStart + FallenTreeOffset.z), moss);
        }

        /// <summary>The beast clearing ringed by broken columns on a cracked floor; an arch where the boardwalk enters and leaves.</summary>
        static void BuildSunkenRuin(Transform swamp, Vector3 center, Material stone, Material darkStone, Material moss, System.Random rng)
        {
            float R(float min, float max) => min + (float)rng.NextDouble() * (max - min);
            var root = Empty("Sunken Ruin", swamp, center, 0f).transform;
            var flags = TexturedMat("RuinFlags", new Color(0.46f, 0.45f, 0.4f), "StoneBlocks", new Vector2(6f, 6f));
            Prim(PrimitiveType.Cylinder, "Ruin Floor", root, new Vector3(0f, 0.03f, 0f), new Vector3(RuinRadius * 2f + 2f, 0.03f, RuinRadius * 2f + 2f), flags, false);
            const int columns = 12;
            for (int i = 0; i < columns; i++)
            {
                float a = (i + 0.5f) / columns * Mathf.PI * 2f;
                var at = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * RuinRadius;
                if (Mathf.Abs(at.x) < 4f) continue; // the boardwalk's way in and out
                float h = i % 4 == 0 ? R(5f, 6.5f) : R(1.2f, 4f);
                Prim(PrimitiveType.Cylinder, "Column", root, at + Vector3.up * h / 2f, new Vector3(1.2f, h / 2f, 1.2f), stone);
                Prim(PrimitiveType.Cube, "Column Base", root, at + Vector3.up * 0.25f, new Vector3(1.7f, 0.5f, 1.7f), darkStone);
                if (rng.NextDouble() < 0.5)
                    Prim(PrimitiveType.Cylinder, "Moss", root, at + Vector3.up * (h - 0.05f), new Vector3(1.25f, 0.06f, 1.25f), moss, false);
            }
            // Two fallen drums lying in the clearing's edge.
            foreach (var (x, z, yaw) in new[] { (-13.5f, -1f, 90f), (13.5f, 2f, 80f) }) // clear of the beasts' spawn points
            {
                var drum = Prim(PrimitiveType.Cylinder, "Fallen Column", root, new Vector3(x, 0.6f, z), new Vector3(1.2f, 2f, 1.2f), stone);
                drum.transform.localRotation = Quaternion.Euler(0f, yaw, 90f);
            }
            // Arches over the boardwalk at the ruin's south and north.
            foreach (float z in new[] { -RuinRadius, RuinRadius })
            {
                foreach (float x in new[] { -2.6f, 2.6f })
                    Prim(PrimitiveType.Cube, "Arch Pier", root, new Vector3(x, 2.6f, z), new Vector3(1f, 5.2f, 1.2f), stone);
                Prim(PrimitiveType.Cube, "Arch Top", root, new Vector3(0f, 5.6f, z), new Vector3(6.6f, 0.9f, 1.3f), stone);
            }
            // The north arch's top has dropped half off.
            var broken = root.GetChild(root.childCount - 1);
            broken.localRotation = Quaternion.Euler(0f, 0f, -14f);
            broken.localPosition += new Vector3(0.6f, -0.5f, 0f);
        }

        /// <summary>A black lake before the tower, crossed by a low stone causeway with lanterns.</summary>
        static void BuildBlackLake(Transform swamp, Material stone, Material darkStone, Material bog)
        {
            var lakeAt = TowerCenter + LakeCenterOffset;
            var root = Empty("Black Lake", swamp, lakeAt, 0f).transform;
            Prim(PrimitiveType.Cylinder, "Lake", root, new Vector3(0f, 0.04f, 0f), new Vector3(LakeSize.x, 0.02f, LakeSize.y), bog, false);
            float start = TowerCenter.z - CausewayFromTower, end = TowerCenter.z - TowerRadius + 1f;
            float length = end - start;
            var causeway = Empty("Causeway", swamp, new Vector3(0f, SwampY, start), 0f).transform;
            var paving = TexturedMat("CausewayStone", new Color(0.55f, 0.53f, 0.49f), "StoneBlocks", new Vector2(1.5f, length / 3f));
            // Raised 0.2 m: low enough to step onto anywhere.
            Prim(PrimitiveType.Cube, "Causeway Deck", causeway, new Vector3(0f, 0.1f, length / 2f), new Vector3(3.4f, 0.2f, length), paving);
            Prim(PrimitiveType.Cube, "Causeway Footing", causeway, new Vector3(0f, 0.03f, length / 2f), new Vector3(4.2f, 0.06f, length), darkStone, false);
            var flame = Mat("BrazierFlame", new Color(1f, 0.55f, 0.15f));
            int lanterns = 0;
            for (float z = 4f; z < length - 2f; z += 9f, lanterns++)
            {
                float x = lanterns % 2 == 0 ? -1.95f : 1.95f;
                var lantern = Empty("Causeway Lantern", causeway, new Vector3(x, 0.2f, z), 0f, true).transform;
                Prim(PrimitiveType.Cube, "Foot", lantern, new Vector3(0f, 0.45f, 0f), new Vector3(0.35f, 0.9f, 0.35f), darkStone);
                Prim(PrimitiveType.Cube, "Box", lantern, new Vector3(0f, 1.1f, 0f), new Vector3(0.55f, 0.45f, 0.55f), darkStone, false);
                Prim(PrimitiveType.Cube, "Fire", lantern, new Vector3(0f, 1.1f, 0f), new Vector3(0.58f, 0.25f, 0.3f), flame, false);
                Prim(PrimitiveType.Cube, "Cap", lantern, new Vector3(0f, 1.42f, 0f), new Vector3(0.75f, 0.12f, 0.75f), darkStone, false);
                var light = new GameObject("Lantern Light").AddComponent<Light>();
                light.transform.SetParent(lantern, false);
                light.transform.localPosition = new Vector3(0f, 1.3f, 0f);
                light.type = LightType.Point;
                light.range = 9f;
                light.intensity = 1.6f;
                light.color = new Color(1f, 0.62f, 0.3f);
                light.shadows = LightShadows.None;
                lantern.gameObject.AddComponent<Flicker>().Configure(light, 1.6f, 0.25f);
            }
        }

        /// <summary>Three rotted huts on stilts, joined by sagging planks: someone lived here once.</summary>
        static void BuildStiltRuin(Transform swamp, Vector3 center, System.Random rng)
        {
            float R(float min, float max) => min + (float)rng.NextDouble() * (max - min);
            var root = Empty("Stilt Huts", swamp, center, 25f).transform;
            var wood = Mat("RottedWood", new Color(0.3f, 0.25f, 0.19f));
            var thatch = Mat("RottedThatch", new Color(0.36f, 0.32f, 0.2f));
            var huts = new[] { new Vector3(0f, 0f, 0f), new Vector3(9f, 0f, 4f), new Vector3(3f, 0f, 10f) };
            foreach (var at in huts)
            {
                var hut = Empty("Hut", root, at, R(-20f, 20f), true).transform;
                foreach (float x in new[] { -1.7f, 1.7f })
                    foreach (float z in new[] { -1.7f, 1.7f })
                        Prim(PrimitiveType.Cylinder, "Stilt", hut, new Vector3(x, 0.9f, z), new Vector3(0.22f, 0.9f, 0.22f), wood);
                Prim(PrimitiveType.Cube, "Floor", hut, new Vector3(0f, 1.85f, 0f), new Vector3(4f, 0.15f, 4f), wood);
                Prim(PrimitiveType.Cube, "Wall", hut, new Vector3(0f, 2.9f, 1.9f), new Vector3(3.8f, 2f, 0.12f), wood);
                Prim(PrimitiveType.Cube, "Wall", hut, new Vector3(-1.9f, 2.6f, 0.3f), new Vector3(0.12f, 1.4f, 3f), wood);
                var roof = Prim(PrimitiveType.Cube, "Roof", hut, new Vector3(0.2f, 4.1f, 0f), new Vector3(4.6f, 0.15f, 4.4f), thatch, false);
                roof.transform.localRotation = Quaternion.Euler(R(8f, 18f), 0f, R(-12f, 12f));
                var ladder = Prim(PrimitiveType.Cube, "Ladder", hut, new Vector3(0f, 0.95f, -2.4f), new Vector3(0.7f, 2.2f, 0.08f), wood, false);
                ladder.transform.localRotation = Quaternion.Euler(-25f, 0f, 0f);
            }
            // Planks between the huts, one fallen in.
            for (int i = 0; i < 2; i++)
            {
                Vector3 a = huts[i], b = huts[i + 1], mid = (a + b) / 2f;
                var plank = Prim(PrimitiveType.Cube, "Walkway", root, mid + Vector3.up * (i == 0 ? 1.85f : 0.4f), new Vector3(0.9f, 0.1f, Vector3.Distance(a, b) - 3.5f), wood, false);
                plank.transform.localRotation = Quaternion.LookRotation(b - a) * Quaternion.Euler(i == 0 ? 0f : 18f, 0f, i == 0 ? 0f : 10f);
            }
        }

        /// <summary>A giant dead tree fallen across the swamp, its root plate reared up: a landmark seen through the fog.</summary>
        static void BuildFallenTree(Transform swamp, Vector3 at, Material moss)
        {
            var root = Empty("Fallen Giant", swamp, at, 35f).transform;
            var bark = Mat("DeadBark", new Color(0.26f, 0.23f, 0.19f));
            var trunk = Prim(PrimitiveType.Capsule, "Trunk", root, new Vector3(0f, 1.6f, 0f), new Vector3(3.4f, 13f, 3.4f), bark);
            trunk.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var plate = Prim(PrimitiveType.Sphere, "Root Plate", root, new Vector3(0f, 3.2f, -13.5f), new Vector3(9f, 8f, 1.6f), bark);
            plate.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
            Prim(PrimitiveType.Cylinder, "Moss", root, new Vector3(0f, 3.25f, 2f), new Vector3(2.4f, 0.05f, 9f), moss, false);
            foreach (var (pos, rot, len) in new[]
            {
                (new Vector3(1.8f, 3.4f, 6f), new Vector3(0f, 0f, -55f), 4f), (new Vector3(-1.6f, 3f, 1f), new Vector3(20f, 0f, 60f), 5f),
                (new Vector3(0.5f, 4.2f, 9f), new Vector3(-30f, 0f, -10f), 3.5f),
            })
            {
                var branch = Prim(PrimitiveType.Capsule, "Branch", root, pos, new Vector3(0.6f, len / 2f, 0.6f), bark, false);
                branch.transform.localRotation = Quaternion.Euler(rot);
            }
        }
    }
}
