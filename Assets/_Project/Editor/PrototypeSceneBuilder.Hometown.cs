using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HunterAwakening.EditorTools
{
    /// <summary>
    /// Whale Cove, the hometown: an island (a sculpted Unity terrain) with a fishing village around a plaza by the
    /// harbour cove in the south, the training yard on a plateau inland, forest over the hills and a mountain in the
    /// north. The ferry leaves from the end of the pier; the Hunter Exam booth stands on the plaza. Further afield
    /// (PrototypeSceneBuilder.HometownPlaces): Harbour Row, the farm, Lighthouse Point, Shipwreck Cove and the summit.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        // Terrain extent and height range (world units).
        const float IslandSize = 640f, IslandBottom = -8f, IslandHeight = 110f;
        const int IslandRes = 513;

        // Flat places carved into the island: the village plaza by the harbour and the training yard inland.
        static readonly Vector3 VillageCenter = new Vector3(0f, 2.6f, -150f);
        const float VillageRadius = 32f;
        static readonly Vector3 YardCenter = new Vector3(10f, 7f, -30f);
        const float YardRadius = 52f;
        /// <summary>The Nen grounds: a clearing west of the gym where the Nen stations stand, apart from physical training.</summary>
        static readonly Vector3 NenGroundsCenter = new Vector3(-82f, 14f, -30f);
        const float NenGroundsRadius = 17f;
        /// <summary>The dirt road from the plaza up to the yard.</summary>
        static readonly Vector2[] Road = { new Vector2(0f, -122f), new Vector2(-5f, -105f), new Vector2(3f, -92f), new Vector2(8f, -80f) };
        /// <summary>Where the pier leaves the beach (the harbour shore is cut below the plaza).</summary>
        static readonly Vector3 PierStart = new Vector3(0f, 0f, -183f);
        const float PierLength = 34f;

        static void BuildHometown(Data d)
        {
            var m = new Materials();
            var player = NewAreaScene(d, m);
            SceneLook.ApplyLighting(fogStart: 70f, fogEnd: 420f);
            SceneLook.Apply(m.Ground, m.ArenaFloor, m.Wall, null, scenery: false, lighting: false); // the yard floors' textures

            var terrain = BuildIslandTerrain();
            BuildSea(m, 1400f);

            // The yard's layout is centred on (4, 0, -8) in its own space (the old map's play centre).
            BuildTrainingYard(d, m, player, YardCenter - new Vector3(4f, 0f, -8f), 0f);
            MoveNenStations(NenGroundsCenter);
            BuildVillage(m);
            BuildPier(m, PierStart, 0f, 1.1f, PierLength, new[] { new Ferry.Route { area = Areas.Woods, fare = 500 } });
            ScatterIsland(terrain);
            IslandGrass(terrain);
            ShoreFoam(IslandHeightAt, 262f, _ => false);
            Villagers();
            BuildIslandPlaces(); // before the market, which lights every lamp post
            BuildMarket();
            new GameObject("Day Night").AddComponent<DayNight>();
            GullFlock("Gulls (harbour)", PierStart + new Vector3(0f, 0f, -18f), 8, 30f, 16f);
            GullFlock("Gulls (cliffs)", new Vector3(25f, 0f, 150f), 5, 45f, 55f);
            Ambience(AmbientSynth.Profile.Island, 0.5f);
            IslandBounds();
            IslandData(terrain);
            SaveAreaScene(Areas.Hometown);
        }

        /// <summary>
        /// The gym is physical training only: the Nen stations (built with the yard) move out to their own clearing,
        /// the Nen grounds, still hidden until the player has seen Nen.
        /// </summary>
        static void MoveNenStations(Vector3 center)
        {
            var yard = GameObject.Find("Training Yard");
            var stations = yard != null ? yard.transform.Find("Nen Stations") : null;
            if (stations == null)
            {
                Debug.LogError("[Hunter Awakening] No Nen Stations under the Training Yard to move.");
                return;
            }
            Vector3 middle = Vector3.zero;
            int n = 0;
            foreach (Transform c in stations) { middle += c.position; n++; }
            middle /= Mathf.Max(1, n);
            var grounds = new GameObject("Nen Grounds").transform;
            grounds.position = new Vector3(center.x, center.y, center.z);
            stations.SetParent(grounds, true);
            stations.position += new Vector3(center.x - middle.x, center.y - yard.transform.position.y, center.z - middle.z);
        }

        // ------------------------------------------------------------------ Terrain

        /// <summary>Island height (world y) at a point, before the flat places are carved in.</summary>
        static float IslandShape(float x, float z)
        {
            float distance = Mathf.Sqrt(x * x + z * z);
            float angle = Mathf.Atan2(z, x);
            // A wobbly coast, pulled in on the south side for the harbour cove.
            float coast = 222f + 30f * (Mathf.PerlinNoise(Mathf.Cos(angle) * 1.7f + 11f, Mathf.Sin(angle) * 1.7f + 3f) - 0.5f) * 2f;
            float fromSouth = Mathf.DeltaAngle(angle * Mathf.Rad2Deg, -90f) / 26f;
            coast -= 22f * Mathf.Exp(-fromSouth * fromSouth);
            float land = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(coast + 10f, coast - 40f, distance));

            float hills = 3f + 16f * Mathf.PerlinNoise(x / 95f + 40f, z / 95f + 17f) + 4f * Mathf.PerlinNoise(x / 23f + 5f, z / 23f + 9f);
            float dx = x - 25f, dz = z - 125f;
            float mountain = 52f * Mathf.Exp(-(dx * dx + dz * dz) / (2f * 58f * 58f));
            float ridge = 18f * Mathf.Exp(-(dx * dx * 0.25f + (dz + 40f) * (dz + 40f)) / (2f * 45f * 45f));
            return Mathf.Lerp(-7f, hills + mountain + ridge, land);
        }

        /// <summary>Island height with the flat places and the harbour carved in, before roads and paths.</summary>
        static float IslandBaseHeight(float x, float z)
        {
            float y = IslandShape(x, z);
            y = Carve(y, x, z, VillageCenter, VillageRadius, 22f);
            y = Carve(y, x, z, YardCenter, YardRadius, 26f);
            y = Carve(y, x, z, NenGroundsCenter, NenGroundsRadius, 18f);
            y = CarvePlaces(y, x, z);
            // The harbour: below the plaza the shore drops to a beach and into the cove.
            float harbour = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(75f, 50f, Mathf.Abs(x)));
            float beach = Mathf.Lerp(2.4f, -3.5f, Mathf.InverseLerp(-178f, -200f, z));
            if (z < -170f) y = Mathf.Lerp(y, Mathf.Min(y, beach), harbour);
            return y;
        }

        static float IslandHeightAt(float x, float z) => LevelPaths(IslandHeightBeforePaths(x, z), x, z);

        /// <summary>The island with the flat places, the harbour and the gym road, before the paths are cut in.</summary>
        static float IslandHeightBeforePaths(float x, float z)
        {
            float y = IslandBaseHeight(x, z);
            // The road eases into the slope between the two.
            float road = DistanceToRoad(x, z);
            if (road < 9f)
            {
                float t = Mathf.InverseLerp(-122f, -80f, z);
                float along = Mathf.Lerp(VillageCenter.y, YardCenter.y, Mathf.SmoothStep(0f, 1f, t));
                y = Mathf.Lerp(y, along, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(9f, 4f, road)) * 0.85f);
            }
            return y;
        }

        static float Carve(float y, float x, float z, Vector3 center, float radius, float blend)
        {
            float d = new Vector2(x - center.x, z - center.z).magnitude;
            float w = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(radius + blend, radius, d));
            return Mathf.Lerp(y, center.y, w);
        }

        static float DistanceToRoad(float x, float z)
        {
            var p = new Vector2(x, z);
            float best = float.MaxValue;
            for (int i = 1; i < Road.Length; i++)
            {
                Vector2 a = Road[i - 1], b = Road[i], ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }
            return best;
        }

        const string IslandDataPath = "Assets/_Project/Art/Environment/IslandTerrain.asset";

        /// <summary>
        /// The island's TerrainData. Asset imports later in the build (textures, materials) can drop the in-memory
        /// copy the terrain holds, so fetch it back from disk and re-attach it to the terrain and its collider.
        /// </summary>
        static TerrainData IslandData(Terrain terrain)
        {
            var data = terrain.terrainData;
            if (data == null)
            {
                data = AssetDatabase.LoadAssetAtPath<TerrainData>(IslandDataPath);
                terrain.terrainData = data;
            }
            var collider = terrain.GetComponent<TerrainCollider>();
            if (collider != null && collider.terrainData != data) collider.terrainData = data;
            return data;
        }

        static Terrain BuildIslandTerrain()
        {
            const string dataPath = IslandDataPath;
            // Reuse the asset rather than delete and recreate it: replacing it leaves stale references in the open
            // editor (an invisible terrain until the project reloads).
            var data = AssetDatabase.LoadAssetAtPath<TerrainData>(dataPath);
            if (data == null)
            {
                data = new TerrainData();
                AssetDatabase.CreateAsset(data, dataPath);
            }
            data.heightmapResolution = IslandRes;
            data.alphamapResolution = 512;
            data.size = new Vector3(IslandSize, IslandHeight, IslandSize);

            var heights = new float[IslandRes, IslandRes];
            for (int iz = 0; iz < IslandRes; iz++)
                for (int ix = 0; ix < IslandRes; ix++)
                {
                    float x = -IslandSize / 2f + ix / (float)(IslandRes - 1) * IslandSize;
                    float z = -IslandSize / 2f + iz / (float)(IslandRes - 1) * IslandSize;
                    heights[iz, ix] = Mathf.Clamp01((IslandHeightAt(x, z) - IslandBottom) / IslandHeight);
                }
            data.SetHeights(0, 0, heights);

            data.terrainLayers = new[]
            {
                Layer("IslandGrass", SceneLook.Texture("Grass", 1024, SceneLook.GrassPixel), 6f),
                Layer("IslandSand", SceneLook.Texture("Sand", 512, SceneLook.SandPixel), 5f),
                Layer("IslandRock", SceneLook.Texture("Rock", 512, RockPixel), 8f),
                Layer("IslandDirt", SceneLook.Texture("Dirt", 512, DirtPixel), 4f),
            };
            PaintIsland(data);

            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
            var go = Terrain.CreateTerrainGameObject(data);
            go.name = "Island";
            go.transform.position = new Vector3(-IslandSize / 2f, IslandBottom, -IslandSize / 2f);
            go.isStatic = true;
            var terrain = go.GetComponent<Terrain>();
            terrain.heightmapPixelError = 4f;
            terrain.basemapDistance = 220f;
            terrain.drawInstanced = true;
            return terrain;
        }

        static TerrainLayer Layer(string name, Texture2D texture, float tile)
        {
            string path = $"Assets/_Project/Art/Environment/{name}.terrainlayer";
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (layer == null)
            {
                layer = new TerrainLayer();
                AssetDatabase.CreateAsset(layer, path);
            }
            layer.diffuseTexture = texture;
            layer.tileSize = new Vector2(tile, tile);
            layer.smoothness = 0.05f;
            EditorUtility.SetDirty(layer);
            return layer;
        }

        /// <summary>Sand on the shore, rock on steep slopes, dirt on the road and the plaza, grass elsewhere.</summary>
        static void PaintIsland(TerrainData data)
        {
            int res = data.alphamapResolution;
            var maps = new float[res, res, 4];
            for (int iz = 0; iz < res; iz++)
                for (int ix = 0; ix < res; ix++)
                {
                    float u = ix / (float)(res - 1), v = iz / (float)(res - 1);
                    float x = -IslandSize / 2f + u * IslandSize, z = -IslandSize / 2f + v * IslandSize;
                    float y = IslandHeightAt(x, z);
                    float slope = data.GetSteepness(u, v);
                    float sand = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.2f, 0.9f, y));
                    float rock = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(26f, 38f, slope)) + Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(40f, 55f, y)) * 0.6f;
                    float plaza = new Vector2(x - VillageCenter.x, z - VillageCenter.z).magnitude;
                    float dirt = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4.5f, 2.5f, DistanceToRoad(x, z)))
                                 + Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3.2f, 1.6f, DistanceToPaths(x, z)))
                                 + Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(16f, 12f, plaza))
                                 + Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(10f, 7f, new Vector2(x - HarbourRowCenter.x, z - HarbourRowCenter.y).magnitude));
                    rock = Mathf.Clamp01(rock);
                    dirt = Mathf.Clamp01(dirt) * (1f - rock);
                    sand = sand * (1f - dirt);
                    float grass = Mathf.Clamp01(1f - sand - rock - dirt);
                    float sum = grass + sand + rock + dirt;
                    maps[iz, ix, 0] = grass / sum;
                    maps[iz, ix, 1] = sand / sum;
                    maps[iz, ix, 2] = rock / sum;
                    maps[iz, ix, 3] = dirt / sum;
                }
            data.SetAlphamaps(0, 0, maps);
        }

        static Color RockPixel(float u, float v)
        {
            float big = SceneLook.Fbm(u, v, 4, 4, 301);
            float grain = SceneLook.Fbm(u, v, 48, 2, 313);
            float cracks = Mathf.Abs(SceneLook.Fbm(u, v, 8, 3, 331) - 0.5f) * 2f;
            var c = Color.Lerp(new Color(0.36f, 0.35f, 0.33f), new Color(0.56f, 0.54f, 0.50f), 0.6f * big + 0.4f * grain);
            return Color.Lerp(new Color(0.22f, 0.21f, 0.2f), c, Mathf.Clamp01(cracks * 6f));
        }

        static Color DirtPixel(float u, float v)
        {
            float grain = SceneLook.Fbm(u, v, 64, 2, 401);
            float patches = SceneLook.Fbm(u, v, 4, 3, 419);
            float pebbles = SceneLook.Fbm(u, v, 32, 1, 433);
            var c = Color.Lerp(new Color(0.40f, 0.31f, 0.22f), new Color(0.55f, 0.45f, 0.33f), 0.6f * grain + 0.4f * patches);
            return pebbles > 0.78f ? Color.Lerp(c, new Color(0.62f, 0.6f, 0.55f), 0.6f) : c;
        }

        /// <summary>The island surface's normal, from the same height function the terrain is built from.</summary>
        static Vector3 IslandNormal(float x, float z)
        {
            const float e = 1f;
            float dx = IslandHeightAt(x + e, z) - IslandHeightAt(x - e, z);
            float dz = IslandHeightAt(x, z + e) - IslandHeightAt(x, z - e);
            return new Vector3(-dx, 2f * e, -dz).normalized;
        }

        // ------------------------------------------------------------------ Sea and bounds

        static Material WaterMat()
        {
            var water = Mat("Sea", new Color(0.12f, 0.36f, 0.45f));
            water.SetFloat("_Smoothness", 0.92f);
            water.SetFloat("_Metallic", 0.1f);
            EditorUtility.SetDirty(water);
            return water;
        }

        static void BuildSea(Materials m, float size)
        {
            // The far sea is flat and sits just under the wave troughs; the rolling waves near the camera lie over it.
            var sea = Prim(PrimitiveType.Plane, "Sea", null, new Vector3(0f, -0.45f, 0f), new Vector3(size / 10f, 1f, size / 10f), WaterMat(), false);
            sea.isStatic = true;
            sea.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            AnimateSea(sea);
            var waves = new GameObject("Sea Waves", typeof(MeshFilter), typeof(MeshRenderer));
            waves.GetComponent<MeshRenderer>().sharedMaterial = sea.GetComponent<Renderer>().sharedMaterial;
            waves.AddComponent<SeaWaves>().Configure(sea.GetComponent<Renderer>(), size);
        }

        /// <summary>Invisible walls a little way out to sea, so nobody wades off the edge of the world.</summary>
        static void IslandBounds()
        {
            var root = new GameObject("Island Bounds");
            const int segments = 48;
            const float radius = 252f;
            for (int i = 0; i < segments; i++)
            {
                float a = (i + 0.5f) / segments * Mathf.PI * 2f;
                var wall = new GameObject("Bound");
                wall.transform.SetParent(root.transform, false);
                wall.transform.position = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                wall.transform.rotation = Quaternion.LookRotation(-wall.transform.position.normalized);
                var box = wall.AddComponent<BoxCollider>();
                box.size = new Vector3(2f * Mathf.PI * radius / segments + 2f, 60f, 2f);
            }
        }

        // ------------------------------------------------------------------ Village

        static void BuildVillage(Materials m)
        {
            var root = new GameObject("Village");
            var plaster = new[] { Mat("HouseWhite", new Color(0.88f, 0.86f, 0.80f)), Mat("HouseCream", new Color(0.86f, 0.78f, 0.62f)), Mat("HouseBlue", new Color(0.55f, 0.68f, 0.78f)) };
            var roofs = new[] { Mat("RoofRed", new Color(0.62f, 0.22f, 0.16f)), Mat("RoofTeal", new Color(0.16f, 0.42f, 0.45f)), Mat("RoofSlate", new Color(0.25f, 0.27f, 0.32f)) };
            var wood = Mat("VillageWood", new Color(0.36f, 0.25f, 0.16f));
            var rng = new System.Random(77);
            string[] models = { "SM_HouseA", "SM_HouseB", "SM_HouseC" };

            // Houses on a ring around the plaza, doors facing it, leaving the south open to the harbour and the north to the road.
            int index = 0;
            foreach (float deg in new[] { 20f, 42f, 64f, 116f, 138f, 160f, 188f, 212f, 236f, 304f, 328f, 352f })
            {
                float a = deg * Mathf.Deg2Rad;
                float r = 21f + (float)rng.NextDouble() * 8f;
                var at = VillageCenter + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                float yaw = Mathf.Atan2(-Mathf.Cos(a), -Mathf.Sin(a)) * Mathf.Rad2Deg; // face the plaza
                // The model's origin is its front step; push it plaza-wards so the body sits where the slot is.
                var front = at + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, -0.25f, 2.6f);
                var colours = new Dictionary<string, Material> { { "Plaster", plaster[rng.Next(plaster.Length)] }, { "Roof", roofs[rng.Next(roofs.Length)] } };
                var house = Prop(models[index % models.Length], root.transform, front, yaw, 1f, PropCollider.Box, colours);
                if (house != null) house.name = $"House {index + 1}";
                index++;
            }

            // Lamp posts round the plaza, facing in.
            for (int i = 0; i < 6; i++)
            {
                float a = (i + 0.5f) / 6f * Mathf.PI * 2f;
                var at = VillageCenter + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 13f;
                Prop("SM_LampPost", root.transform, at, Mathf.Atan2(-Mathf.Cos(a), -Mathf.Sin(a)) * Mathf.Rad2Deg + 180f, 1f, PropCollider.Trunk);
            }

            // The plaza: a well in the middle, the exam booth on its north side, crates and nets by the harbour.
            var well = Prim(PrimitiveType.Cylinder, "Well", root.transform, VillageCenter + new Vector3(0f, 0.45f, 0f), new Vector3(2.2f, 0.45f, 2.2f), m.Wall);
            Prim(PrimitiveType.Cylinder, "Water", well.transform, new Vector3(0f, 0.9f, 0f), new Vector3(0.85f, 0.05f, 0.85f), WaterMat(), false);
            foreach (float x in new[] { -0.9f, 0.9f })
                Prim(PrimitiveType.Cube, "Well Post", root.transform, VillageCenter + new Vector3(x, 1.7f, 0f), new Vector3(0.15f, 2.4f, 0.15f), wood, false);
            Prim(PrimitiveType.Cube, "Well Roof", root.transform, VillageCenter + new Vector3(0f, 2.95f, 0f), new Vector3(2.4f, 0.12f, 1.6f), roofs[0], false);

            var boothAt = VillageCenter + new Vector3(-7f, 0f, 9f);
            ExamBooth.Build(boothAt, 180f, root.transform);
            BuildJobBoard(VillageCenter + new Vector3(6f, 0f, 0f), 90f, root.transform); // east of the well, facing it
            var examReturn = Empty("Spawn (exam return)", root.transform, boothAt + new Vector3(0f, 0f, -3f), 180f);
            examReturn.AddComponent<AreaSpawn>().SetId(AreaSpawn.ExamReturn);

            for (int i = 0; i < 9; i++)
            {
                var at = VillageCenter + new Vector3(-12f + (float)rng.NextDouble() * 24f, 0f, -26f + (float)rng.NextDouble() * 6f);
                Prop(rng.NextDouble() < 0.5 ? "SM_Crate" : "SM_Barrel", root.transform, at, (float)rng.NextDouble() * 360f);
            }
        }

        // ------------------------------------------------------------------ Harbour

        /// <summary>A wooden pier into the cove, a moored fishing boat, and the ferry at the end.</summary>
        static void BuildPier(Materials m, Vector3 start, float yaw, float deckY, float PierLength, Ferry.Route[] routes, float waterY = -0.45f)
        {
            var root = Empty("Harbour", null, start, yaw);
            var wood = Mat("PierWood", new Color(0.42f, 0.32f, 0.22f));
            var deck = Prim(PrimitiveType.Cube, "Pier Deck", root.transform, new Vector3(0f, deckY, -PierLength / 2f), new Vector3(3.4f, 0.25f, PierLength), wood);
            deck.transform.localPosition = new Vector3(0f, deckY, -PierLength / 2f);
            for (float z = 0f; z <= PierLength; z += 4f)
                foreach (float x in new[] { -1.6f, 1.6f })
                    Prim(PrimitiveType.Cylinder, "Pile", root.transform, Vector3.zero, new Vector3(0.3f, 2.2f, 0.3f), wood, false).transform.localPosition = new Vector3(x, -0.6f, -z);

            // A fishing boat moored alongside, and the ferry boat at the end.
            // Hulls sit on their waterlines: the fishing boat's is 0.45 m below its deck edge, the ferry's 0.7 m.
            Afloat(Prop("SM_FishingBoat", root.transform, new Vector3(-4.6f, 0.45f, -12f), 180f, 1f, PropCollider.Box, local: true), 0.9f, 1f);
            Afloat(Prop("SM_Rowboat", root.transform, new Vector3(3.4f, 0.25f, -7f), 10f, 1f, PropCollider.Box, local: true), 1f, 1.3f);
            Afloat(Prop("SM_Ferry", root.transform, new Vector3(0f, 0.7f, -PierLength - 5f), 90f, 1f, PropCollider.Box, local: true), 0.55f, 0.5f);
            for (float z = 8f; z < PierLength; z += 12f)
                Prop("SM_LampPost", root.transform, new Vector3(-1.45f, deckY + 0.12f, -z), 90f, 0.9f, PropCollider.None, local: true);
            Prop("SM_Barrel", root.transform, new Vector3(1.2f, deckY + 0.12f, -PierLength + 3.5f), 0f, 1f, PropCollider.Box, local: true);
            Prop("SM_Crate", root.transform, new Vector3(1.1f, deckY + 0.12f, -5f), 20f, 1f, PropCollider.Box, local: true);

            var post = Prim(PrimitiveType.Cube, "Ferry Post", root.transform, Vector3.zero, new Vector3(0.3f, 2f, 0.3f), m.Accent);
            post.transform.localPosition = new Vector3(1.2f, deckY + 1f, -PierLength + 1.5f);
            StationProps.Signpost(post, m.Accent);
            var ferry = post.AddComponent<Ferry>();
            SetString(ferry, "displayName", "Ferry");
            SetFloat(ferry, "interactRadius", 3f);
            ferry.SetRoutes(routes);

            var dock = Empty("Spawn (dock)", root.transform, new Vector3(0f, deckY + 0.1f, -PierLength + 4f), 0f, local: true);
            dock.AddComponent<AreaSpawn>().SetId(AreaSpawn.Dock);

            // A fishing spot on the pier's side, looking out over the water.
            var fishing = Empty("Fishing Spot", root.transform, new Vector3(1.3f, deckY + 0.13f, -PierLength * 0.45f), 90f, local: true);
            var spot = fishing.AddComponent<FishingSpot>();
            SetString(spot, "displayName", "Fishing Spot");
            SetFloat(spot, "interactRadius", 2.2f);
            SetFloat(spot, "waterY", waterY);
            Prop("SM_Barrel", root.transform, new Vector3(1.35f, deckY + 0.12f, -PierLength * 0.45f - 1.2f), 0f, 0.8f, PropCollider.Box, local: true);
        }

        /// <summary>The odd-jobs board: two posts, a board with pinned notes, a sign (see <see cref="JobBoard"/>).</summary>
        static void BuildJobBoard(Vector3 at, float yaw, Transform parent)
        {
            var root = Empty("Odd Jobs Board", parent, at, yaw);
            var wood = Mat("PierWood", new Color(0.42f, 0.32f, 0.22f));
            var paper = Mat("NotePaper", new Color(0.93f, 0.9f, 0.8f));
            foreach (float x in new[] { -0.9f, 0.9f })
                Prim(PrimitiveType.Cube, "Post", root.transform, Vector3.zero, new Vector3(0.12f, 2.1f, 0.12f), wood, false).transform.localPosition = new Vector3(x, 1.05f, 0f);
            var board = Prim(PrimitiveType.Cube, "Board", root.transform, Vector3.zero, new Vector3(1.9f, 1.1f, 0.08f), wood);
            board.transform.localPosition = new Vector3(0f, 1.4f, 0f);
            var rng = new System.Random(77);
            for (int i = 0; i < 6; i++)
            {
                var note = Prim(PrimitiveType.Cube, "Note", root.transform, Vector3.zero, new Vector3(0.32f, 0.36f, 0.01f), paper, false);
                note.transform.localPosition = new Vector3(-0.6f + (i % 3) * 0.6f + (float)rng.NextDouble() * 0.08f, 1.65f - (i / 3) * 0.48f, -0.05f);
                note.transform.localRotation = Quaternion.Euler(0f, 0f, -6f + (float)rng.NextDouble() * 12f);
            }
            var label = new GameObject("Sign Text").AddComponent<TextMesh>();
            label.transform.SetParent(root.transform, false);
            label.transform.localPosition = new Vector3(0f, 2.15f, -0.05f);
            label.text = "ODD JOBS";
            label.anchor = TextAnchor.MiddleCenter;
            label.characterSize = 0.06f;
            label.fontSize = 48;
            label.fontStyle = FontStyle.Bold;
            label.color = new Color(1f, 0.85f, 0.45f);
            var job = root.AddComponent<JobBoard>();
            SetString(job, "displayName", "Odd Jobs Board");
            SetFloat(job, "interactRadius", 2.8f);
        }

        // ------------------------------------------------------------------ Trees and rocks

        static void ScatterIsland(Terrain terrain)
        {
            var root = new GameObject("Scenery");
            var rng = new System.Random(4242);
            float R(float min, float max) => min + (float)rng.NextDouble() * (max - min);
            var trunk = SceneLook.Mat("Trunk", new Color(0.32f, 0.22f, 0.14f), 0.1f);
            var leaves = new[] { SceneLook.Mat("Leaves", new Color(0.18f, 0.36f, 0.14f), 0.15f), SceneLook.Mat("LeavesLight", new Color(0.30f, 0.46f, 0.18f), 0.15f) };
            var pine = SceneLook.Mat("Pine", new Color(0.12f, 0.28f, 0.16f), 0.1f);
            var rock = SceneLook.Mat("Rock", new Color(0.44f, 0.45f, 0.44f), 0.15f);
            var cone = SceneLook.ConeMesh();
            var rockMesh = SceneLook.RockMesh();

            bool Clear(Vector3 p, float margin)
            {
                if (new Vector2(p.x - VillageCenter.x, p.z - VillageCenter.z).magnitude < VillageRadius + margin) return false;
                if (new Vector2(p.x - YardCenter.x, p.z - YardCenter.z).magnitude < YardRadius + margin) return false;
                if (new Vector2(p.x - NenGroundsCenter.x, p.z - NenGroundsCenter.z).magnitude < NenGroundsRadius + margin) return false;
                if (DistanceToRoad(p.x, p.z) < 6f + margin * 0.3f) return false;
                if (OnPlaceOrPath(p.x, p.z, margin)) return false;
                if (new Vector2(p.x - wreckAt.x, p.z - wreckAt.y).magnitude < 12f + margin) return false;
                return p.z > PierStart.z + 6f || Mathf.Abs(p.x) > 20f;
            }

            int trees = 0;
            for (int i = 0; i < 4000 && trees < 520; i++)
            {
                var p = new Vector3(R(-230f, 230f), 0f, R(-230f, 230f));
                p.y = IslandHeightAt(p.x, p.z);
                if (p.y < 2.2f || p.y > 46f || !Clear(p, 4f)) continue;
                if (IslandNormal(p.x, p.z).y < 0.86f) continue;
                // Forest is denser away from the village, patchy everywhere.
                if (Mathf.PerlinNoise(p.x / 40f + 3f, p.z / 40f + 7f) < 0.38f) continue;
                float size = R(0.8f, 1.5f);
                bool high = p.y > 18f;
                if (rng.NextDouble() < (high ? 0.8 : 0.35)) SceneLook.Pine(root.transform, p, size, trunk, pine, cone, R(0f, 360f));
                else SceneLook.RoundTree(root.transform, p, size, trunk, leaves[rng.Next(leaves.Length)], rng);
                trees++;
            }

            Debug.Log($"[Hunter Awakening] Island scenery: {trees} trees.");

            for (int i = 0, placed = 0; i < 2000 && placed < 90; i++)
            {
                var p = new Vector3(R(-235f, 235f), 0f, R(-235f, 235f));
                p.y = IslandHeightAt(p.x, p.z);
                if (p.y < -0.5f || !Clear(p, 2f)) continue;
                Vector3 n = IslandNormal(p.x, p.z);
                bool shore = p.y < 2f, steep = n.y < 0.8f;
                if (!shore && !steep && rng.NextDouble() > 0.15) continue;
                var go = SceneLook.Part(root.transform, "Rock", rockMesh, rock, p + Vector3.up * R(-0.3f, 0.1f),
                    new Vector3(R(0.8f, 3.2f), R(0.6f, 2.2f), R(0.8f, 3.2f)), Quaternion.Euler(R(-12f, 12f), R(0f, 360f), R(-12f, 12f)));
                go.AddComponent<MeshCollider>().sharedMesh = rockMesh;
                placed++;
            }
        }
    }
}
