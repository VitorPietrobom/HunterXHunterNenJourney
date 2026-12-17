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
            // The lift (modelled): carved frame, iron cage, a lamp over it; its face sits on the cliff face.
            var lift = Prop("SM_ArrivalLift", plaza, new Vector3(0f, 0f, -16f), 0f, 1f, PropCollider.Box, local: true);
            if (lift != null)
            {
                lift.name = "Arrival Lift";
                var light = new GameObject("Lift Light").AddComponent<Light>();
                light.transform.SetParent(lift.transform, false);
                light.transform.localPosition = new Vector3(0f, 5.2f, 2.2f);
                light.type = LightType.Point;
                light.range = 12f;
                light.intensity = 2f;
                light.color = new Color(1f, 0.78f, 0.5f);
                light.shadows = LightShadows.None;
            }
            WorldSignBoard(plaza, "ARRIVALS", new Vector3(5.5f, 0f, -13.5f), 160f);

            // The badge desk (modelled) in the south-west corner, a clerk behind it handing out numbers.
            var desk = Empty("Badge Desk", plaza, new Vector3(-12f, 0f, -10f), 30f, true).transform;
            Prop("SM_BadgeDesk", desk, Vector3.zero, 0f, 1f, PropCollider.Box, local: true);
            var clerk = Person("SM_CandidateSlim", "Badge Clerk", desk, desk.TransformPoint(new Vector3(0f, 0f, -0.9f)), desk.eulerAngles.y, 21, false);
            if (clerk != null) Talker(clerk, Villager.Role.Generic, "Badge Clerk", 47);
            WorldSignBoard(desk, "BADGES", new Vector3(-1.9f, 0f, -1.2f), 0f);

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

            // The stream: across the floor from wall to wall, under a low arched stone bridge (modelled).
            var water = Mat("CavernWater", new Color(0.08f, 0.14f, 0.16f));
            water.SetFloat("_Smoothness", 0.95f);
            Prim(PrimitiveType.Cube, "Stream", root, new Vector3(0f, 0.02f, mid), new Vector3(CavernWidth, 0.04f, 4.5f), water, false);
            Prop("SM_StoneBridge", root, new Vector3(0f, 0f, mid), 0f, 1f, PropCollider.Mesh, local: true);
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

            // Blue crystal clusters (modelled, glowing) by the walls, each with a cold light: the cave's only lamps
            // but for a warm one at the bridge.
            foreach (var at in new[] { new Vector3(-half + 1.2f, 0f, CavernStart + 8f), new Vector3(half - 1.2f, 0f, CavernStart + 15f), new Vector3(-half + 1.5f, 0f, CavernEnd - 12f), new Vector3(half - 1.2f, 0f, CavernEnd - 6f) })
            {
                var cluster = Prop("SM_Crystals", root, at, R(0f, 360f), R(0.9f, 1.3f), PropCollider.Box, local: true);
                if (cluster == null) continue;
                var glow = new GameObject("Crystal Light").AddComponent<Light>();
                glow.transform.SetParent(cluster.transform, false);
                glow.transform.localPosition = new Vector3(0f, 1.6f, 0f);
                glow.type = LightType.Point;
                glow.range = 18f;
                glow.intensity = 2.4f;
                glow.color = new Color(0.45f, 0.75f, 1f);
                glow.shadows = LightShadows.None;
            }
            var lantern = Prop("SM_StoneLantern", root, new Vector3(-TunnelWidth / 2f + 0.9f, 0f, mid + 6f), 0f, 1f, PropCollider.Trunk, local: true);
            if (lantern != null)
            {
                var warm = new GameObject("Lantern Light").AddComponent<Light>();
                warm.transform.SetParent(lantern.transform, false);
                warm.transform.localPosition = new Vector3(0f, 1.3f, 0f);
                warm.type = LightType.Point;
                warm.range = 12f;
                warm.intensity = 1.8f;
                warm.color = new Color(1f, 0.7f, 0.4f);
                warm.shadows = LightShadows.None;
            }
        }

        // ------------------------------------------------------------------ The swamp: landmarks

        static void BuildSwampLandmarks(Transform swamp, float swampStart, Material stone, Material darkStone, Material moss, Material bog)
        {
            var rng = new System.Random(2718);
            BuildSunkenRuin(swamp, BeastClearing(swampStart), rng);
            BuildBlackLake(swamp, darkStone, bog);
            BuildStiltRuin(swamp, new Vector3(StiltRuinOffset.x, SwampY, swampStart + StiltRuinOffset.z));
            var tree = Prop("SM_FallenTree", swamp, new Vector3(FallenTreeOffset.x, SwampY, swampStart + FallenTreeOffset.z), 35f, 1f, PropCollider.Mesh);
            if (tree != null) tree.name = "Fallen Giant";
        }

        /// <summary>
        /// The beast clearing ringed by modelled columns (whole, broken, stumps) on a cracked paved floor, two
        /// toppled ones, and arches where the boardwalk enters (whole) and leaves (broken).
        /// </summary>
        static void BuildSunkenRuin(Transform swamp, Vector3 center, System.Random rng)
        {
            float R(float min, float max) => min + (float)rng.NextDouble() * (max - min);
            var root = Empty("Sunken Ruin", swamp, center, 0f).transform;
            var flags = TexturedMat("RuinFlags", new Color(0.46f, 0.45f, 0.4f), "StoneBlocks", new Vector2(6f, 6f));
            Prim(PrimitiveType.Cylinder, "Ruin Floor", root, new Vector3(0f, 0.03f, 0f), new Vector3(RuinRadius * 2f + 2f, 0.03f, RuinRadius * 2f + 2f), flags, false);
            const int columns = 12;
            string[] kinds = { "SM_RuinColumn", "SM_RuinColumnBroken", "SM_RuinColumnStump", "SM_RuinColumnBroken" };
            for (int i = 0; i < columns; i++)
            {
                float a = (i + 0.5f) / columns * Mathf.PI * 2f;
                var at = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * RuinRadius;
                if (Mathf.Abs(at.x) < 4f) continue; // the boardwalk's way in and out
                Prop(kinds[i % kinds.Length], root, at, R(0f, 360f), R(0.95f, 1.1f), PropCollider.Box, local: true);
            }
            // Two toppled columns lying between the ring and the beasts' spawn points.
            Prop("SM_RuinColumnFallen", root, new Vector3(-13.5f, 0f, -1f), 95f, 1f, PropCollider.Box, local: true);
            Prop("SM_RuinColumnFallen", root, new Vector3(13.5f, 0f, 2f), -80f, 1f, PropCollider.Box, local: true);
            Prop("SM_RuinArch", root, new Vector3(0f, 0f, -RuinRadius), 0f, 1f, PropCollider.Mesh, local: true);
            Prop("SM_RuinArchBroken", root, new Vector3(0f, 0f, RuinRadius), 180f, 1f, PropCollider.Mesh, local: true);
        }

        /// <summary>A black lake before the tower, crossed by a low stone causeway lit by stone lanterns.</summary>
        static void BuildBlackLake(Transform swamp, Material darkStone, Material bog)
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
            int lanterns = 0;
            for (float z = 4f; z < length - 2f; z += 9f, lanterns++)
            {
                float x = lanterns % 2 == 0 ? -1.95f : 1.95f;
                var lantern = Prop("SM_StoneLantern", causeway, new Vector3(x, 0.2f, z), 0f, 0.9f, PropCollider.Trunk, local: true);
                if (lantern == null) continue;
                var light = new GameObject("Lantern Light").AddComponent<Light>();
                light.transform.SetParent(lantern.transform, false);
                light.transform.localPosition = new Vector3(0f, 1.3f, 0f);
                light.type = LightType.Point;
                light.range = 9f;
                light.intensity = 1.6f;
                light.color = new Color(1f, 0.62f, 0.3f);
                light.shadows = LightShadows.None;
                lantern.AddComponent<Flicker>().Configure(light, 1.6f, 0.25f);
            }
        }

        /// <summary>Three huts on stilts (modelled), one fallen to ruin: someone lived here once.</summary>
        static void BuildStiltRuin(Transform swamp, Vector3 center)
        {
            var root = Empty("Stilt Huts", swamp, center, 25f).transform;
            Prop("SM_StiltHut", root, new Vector3(0f, 0f, 0f), 10f, 1f, PropCollider.Mesh, local: true);
            Prop("SM_StiltHutRuined", root, new Vector3(9f, 0f, 4f), -15f, 1f, PropCollider.Mesh, local: true);
            Prop("SM_StiltHut", root, new Vector3(3f, 0f, 11f), 160f, 0.9f, PropCollider.Mesh, local: true);
        }
    }
}
