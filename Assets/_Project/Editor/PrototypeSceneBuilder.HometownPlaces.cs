using System.Collections.Generic;
using UnityEngine;

namespace HunterAwakening.EditorTools
{
    /// <summary>
    /// Whale Cove beyond the village and the gym: places to walk to, each joined to the village by a dirt path with
    /// signposts at the forks. Harbour Row (fish market, net racks, boathouse, a second jetty) east of the pier; a
    /// hillside farm with a windmill off the gym road; Lighthouse Point on the south-east headland; Shipwreck Cove on
    /// the west shore (a beached wreck and an old jetty to fish from); and a switchback trail from the gym up the
    /// mountain to a lookout and shrine on the summit. All scenery for now: no quests or shops hang on them yet.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        /// <summary>A flat place carved into the island (like the plaza and the yard).</summary>
        struct Place
        {
            public string name;
            public Vector2 at;
            public float radius, blend, y;
        }

        static readonly Vector2 HarbourRowCenter = new Vector2(44f, -163f);
        static readonly Vector2 FarmCenter = new Vector2(62f, -100f);
        static readonly Vector2 SummitCenter = new Vector2(25f, 125f);
        /// <summary>Compass bearings (degrees, 0 = east, 90 = north) of the two coastal places; their distance from
        /// the island's centre is found from the coastline, which is noise.</summary>
        const float LighthouseBearing = -28f, WreckBearing = 200f;

        // Worked out once from the island's shape (before carving), then shared by the terrain and the builders.
        static Place[] islandPlaces;
        static Vector2[][] islandPaths;
        /// <summary>Each path sampled every <see cref="PathStep"/> m, with the height its surface follows there.</summary>
        static Vector2[][] pathSamples;
        static float[][] pathHeights;
        static Rect[] pathBounds;
        const float PathStep = 2f;
        static Vector2 lighthouseAt, wreckAt, wreckShore;
        static float wreckYaw;

        static void PlanIsland()
        {
            if (islandPlaces != null) return;

            Vector2 Dir(float deg) => new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));
            // Where the land meets the water along a bearing (the first point out from the middle below the sea).
            float CoastAt(float deg)
            {
                var d = Dir(deg);
                for (float r = 80f; r < 300f; r += 1f)
                    if (IslandShape(d.x * r, d.y * r) < -0.1f) return r;
                return 220f;
            }
            float Shape(Vector2 p) => IslandShape(p.x, p.y);

            float lighthouseCoast = CoastAt(LighthouseBearing);
            lighthouseAt = Dir(LighthouseBearing) * (lighthouseCoast - 15f);
            float wreckCoast = CoastAt(WreckBearing);
            wreckShore = Dir(WreckBearing) * (wreckCoast - 2f);
            wreckAt = Dir(WreckBearing + 4f) * (wreckCoast + 9f);
            wreckYaw = 90f - WreckBearing + 70f; // lying roughly along the shore

            islandPlaces = new[]
            {
                new Place { name = "Harbour Row", at = HarbourRowCenter, radius = 11f, blend = 14f, y = 2.5f },
                new Place { name = "Farm", at = FarmCenter, radius = 24f, blend = 20f, y = Mathf.Clamp(Shape(FarmCenter), 3.5f, 20f) },
                // The headland is raised a few metres so the lighthouse stands above the surf.
                new Place { name = "Lighthouse Point", at = lighthouseAt, radius = 9f, blend = 16f, y = Mathf.Max(Shape(lighthouseAt), 3f) + 4f },
                new Place { name = "Summit", at = SummitCenter, radius = 7f, blend = 12f, y = Shape(SummitCenter) },
            };

            // A path that follows the coast from one point to another, kept a margin inland.
            Vector2[] CoastPath(Vector2 from, Vector2 to, float inset, int steps)
            {
                var points = new List<Vector2> { from };
                float a0 = Mathf.Atan2(from.y, from.x) * Mathf.Rad2Deg, a1 = Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg;
                float turn = Mathf.DeltaAngle(a0, a1);
                for (int i = 1; i < steps; i++)
                {
                    float t = i / (float)steps, a = a0 + turn * t;
                    float r = Mathf.Min(Mathf.Lerp(from.magnitude, to.magnitude, t), CoastAt(a) - inset);
                    points.Add(Dir(a) * r);
                }
                points.Add(to);
                return points.ToArray();
            }

            // Every path starts and ends inside a flat place (or on the road), so it joins it level.
            var row = new Vector2(50f, -160f);
            islandPaths = new[]
            {
                // Village (east gap in the houses) to Harbour Row.
                new[] { new Vector2(14f, -148f), new Vector2(28f, -149f), new Vector2(38f, -155f), new Vector2(44f, -159f), row },
                // Harbour Row along the south-east shore to the lighthouse.
                CoastPath(row, lighthouseAt - lighthouseAt.normalized * 4f, 26f, 7),
                // Off the gym road to the farm.
                new[] { new Vector2(5f, -94f), new Vector2(22f, -97f), new Vector2(40f, -99f), new Vector2(48f, -100f) },
                // Village (west gap in the houses) round the south-west shore to the wreck.
                Prepend(new Vector2(-10f, -150f), CoastPath(new Vector2(-30f, -147f), wreckShore - wreckShore.normalized * 6f, 28f, 9)),
                // The summit trail: wide switchbacks up from the gym's north side (the slope behind it is steep).
                new[]
                {
                    new Vector2(10f, 15f), new Vector2(10f, 22f), new Vector2(44f, 30f), new Vector2(-4f, 42f), new Vector2(42f, 54f),
                    new Vector2(4f, 66f), new Vector2(36f, 80f), new Vector2(8f, 94f), new Vector2(32f, 108f), new Vector2(25f, 121f),
                },
            };
            ProfilePaths();
        }

        /// <summary>
        /// Gives each path a smooth climb: the ground height sampled along it, blurred, then limited to a walkable
        /// grade. Samples inside a flat place keep the place's height, so paths meet them level.
        /// </summary>
        static void ProfilePaths()
        {
            const float maxGrade = 0.5f; // ~27°, well under the character controller's slope limit
            int n = islandPaths.Length;
            pathSamples = new Vector2[n][];
            pathHeights = new float[n][];
            pathBounds = new Rect[n];
            for (int p = 0; p < n; p++)
            {
                var path = islandPaths[p];
                var points = new List<Vector2> { path[0] };
                for (int i = 1; i < path.Length; i++)
                {
                    int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(path[i - 1], path[i]) / PathStep));
                    for (int k = 1; k <= steps; k++) points.Add(Vector2.Lerp(path[i - 1], path[i], k / (float)steps));
                }
                int count = points.Count;
                var ground = new float[count];
                var pinned = new bool[count];
                var min = points[0];
                var max = points[0];
                for (int i = 0; i < count; i++)
                {
                    ground[i] = IslandHeightBeforePaths(points[i].x, points[i].y);
                    pinned[i] = i == 0 || i == count - 1 || InFlatPlace(points[i].x, points[i].y);
                    min = Vector2.Min(min, points[i]);
                    max = Vector2.Max(max, points[i]);
                }
                var h = (float[])ground.Clone();
                var next = new float[count];
                for (int pass = 0; pass < 40; pass++)
                {
                    for (int i = 0; i < count; i++)
                    {
                        if (pinned[i]) { next[i] = ground[i]; continue; }
                        float sum = 0f;
                        int lo = Mathf.Max(0, i - 4), hi = Mathf.Min(count - 1, i + 4);
                        for (int k = lo; k <= hi; k++) sum += h[k];
                        next[i] = sum / (hi - lo + 1);
                    }
                    (h, next) = (next, h);
                }
                float g = PathStep * maxGrade;
                for (int pass = 0; pass < 50; pass++)
                {
                    for (int i = 1; i < count; i++)
                        if (!pinned[i]) h[i] = Mathf.Clamp(h[i], h[i - 1] - g, h[i - 1] + g);
                    for (int i = count - 2; i >= 0; i--)
                        if (!pinned[i]) h[i] = Mathf.Clamp(h[i], h[i + 1] - g, h[i + 1] + g);
                }
                pathSamples[p] = points.ToArray();
                pathHeights[p] = h;
                pathBounds[p] = Rect.MinMaxRect(min.x - 10f, min.y - 10f, max.x + 10f, max.y + 10f);
            }
        }

        /// <summary>Inside the flat floor of the plaza, the yard, the Nen grounds or one of the new places.</summary>
        static bool InFlatPlace(float x, float z)
        {
            bool Inside(Vector3 c, float r) => new Vector2(x - c.x, z - c.z).sqrMagnitude < r * r;
            if (Inside(VillageCenter, VillageRadius) || Inside(YardCenter, YardRadius) || Inside(NenGroundsCenter, NenGroundsRadius)) return true;
            foreach (var place in islandPlaces)
                if (new Vector2(x - place.at.x, z - place.at.y).sqrMagnitude < place.radius * place.radius) return true;
            return false;
        }

        static Vector2[] Prepend(Vector2 first, Vector2[] rest)
        {
            var all = new Vector2[rest.Length + 1];
            all[0] = first;
            rest.CopyTo(all, 1);
            return all;
        }

        /// <summary>
        /// Distance to the nearest of the new paths (up to 10 m; further reads as far), and the height of the path's
        /// surface at the nearest point.
        /// </summary>
        static float DistanceToPaths(float x, float z, out float pathHeight)
        {
            PlanIsland();
            var p = new Vector2(x, z);
            float best = float.MaxValue;
            pathHeight = 0f;
            for (int n = 0; n < pathSamples.Length; n++)
            {
                if (!pathBounds[n].Contains(p)) continue;
                var s = pathSamples[n];
                var h = pathHeights[n];
                for (int i = 1; i < s.Length; i++)
                {
                    Vector2 a = s[i - 1], ab = s[i] - a;
                    if (Mathf.Abs(x - a.x) > 12f || Mathf.Abs(z - a.y) > 12f) continue;
                    float len = ab.sqrMagnitude;
                    float t = len > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / len) : 0f;
                    float d = Vector2.Distance(p, a + ab * t);
                    if (d < best)
                    {
                        best = d;
                        pathHeight = Mathf.Lerp(h[i - 1], h[i], t);
                    }
                }
            }
            return best;
        }

        static float DistanceToPaths(float x, float z) => DistanceToPaths(x, z, out _);

        /// <summary>The island's new flat places, carved like the plaza.</summary>
        static float CarvePlaces(float y, float x, float z)
        {
            PlanIsland();
            foreach (var place in islandPlaces)
                y = Carve(y, x, z, new Vector3(place.at.x, place.y, place.at.y), place.radius, place.blend);
            return y;
        }

        /// <summary>True if a point is on (or within <paramref name="margin"/> of) a new place or path.</summary>
        static bool OnPlaceOrPath(float x, float z, float margin)
        {
            PlanIsland();
            foreach (var place in islandPlaces)
                if (new Vector2(x - place.at.x, z - place.at.y).magnitude < place.radius + margin) return true;
            return DistanceToPaths(x, z) < 3f + margin;
        }

        /// <summary>
        /// Paths are cut and filled to their smoothed climb (see <see cref="ProfilePaths"/>), easing back into the
        /// slope either side. The flat places are left as they are.
        /// </summary>
        static float LevelPaths(float y, float x, float z)
        {
            if (InFlatPlace(x, z)) return y;
            float d = DistanceToPaths(x, z, out float surface);
            if (d >= 8f) return y;
            return Mathf.Lerp(y, surface, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(8f, 2.5f, d)));
        }

        static Vector3 Ground(Vector2 p) => new Vector3(p.x, IslandHeightAt(p.x, p.y), p.y);
        static Vector3 Ground(float x, float z) => new Vector3(x, IslandHeightAt(x, z), z);

        // ------------------------------------------------------------------ Building them

        static void BuildIslandPlaces()
        {
            PlanIsland();
            var root = new GameObject("Island Places").transform;
            BuildHarbourRow(root);
            BuildFarm(root);
            BuildLighthouse(root);
            BuildWreckCove(root);
            BuildSummit(root);
            BuildSignposts(root);
        }

        static void BuildHarbourRow(Transform parent)
        {
            var root = new GameObject("Harbour Row").transform;
            root.SetParent(parent, false);
            var wood = Mat("PierWood", new Color(0.42f, 0.32f, 0.22f));
            var roof = Mat("RoofSlate", new Color(0.25f, 0.27f, 0.32f));
            var ice = Mat("FishIce", new Color(0.86f, 0.92f, 0.95f));
            var fishA = Mat("FishSilver", new Color(0.7f, 0.74f, 0.78f));
            var fishB = Mat("FishBlue", new Color(0.3f, 0.42f, 0.55f));
            var net = Mat("FishingNet", new Color(0.3f, 0.28f, 0.22f));
            var floatMat = Mat("NetFloat", new Color(0.9f, 0.45f, 0.15f));
            var rng = new System.Random(515);

            // The fish market: an open shed facing the path (north), a counter of fish on ice.
            var market = Empty("Fish Market", root, Ground(40f, -165f), 0f).transform;
            foreach (float x in new[] { -3f, 3f })
                foreach (float z in new[] { -1.9f, 1.9f })
                    Prim(PrimitiveType.Cube, "Post", market, new Vector3(x, 1.3f, z), new Vector3(0.2f, 2.6f, 0.2f), wood);
            Prim(PrimitiveType.Cube, "Roof N", market, new Vector3(0f, 3f, 1.05f), new Vector3(6.8f, 0.12f, 2.4f), roof, false).transform.localRotation = Quaternion.Euler(20f, 0f, 0f);
            Prim(PrimitiveType.Cube, "Roof S", market, new Vector3(0f, 3f, -1.05f), new Vector3(6.8f, 0.12f, 2.4f), roof, false).transform.localRotation = Quaternion.Euler(-20f, 0f, 0f);
            Prim(PrimitiveType.Cube, "Back Wall", market, new Vector3(0f, 1.2f, -1.9f), new Vector3(6f, 2.4f, 0.1f), wood);
            Prim(PrimitiveType.Cube, "Counter", market, new Vector3(0f, 0.45f, 1.3f), new Vector3(5.6f, 0.9f, 0.7f), wood);
            Prim(PrimitiveType.Cube, "Ice", market, new Vector3(0f, 0.95f, 1.3f), new Vector3(5.2f, 0.1f, 0.6f), ice, false);
            for (int i = 0; i < 14; i++)
            {
                var fish = Prim(PrimitiveType.Capsule, "Fish", market, new Vector3(-2.4f + i * 0.36f, 1.04f, 1.3f + (i % 2 == 0 ? -0.12f : 0.12f)),
                    new Vector3(0.12f, 0.22f, 0.12f), i % 3 == 0 ? fishB : fishA, false);
                fish.transform.localRotation = Quaternion.Euler(0f, 90f + (float)rng.NextDouble() * 30f - 15f, 90f);
            }
            Prim(PrimitiveType.Cube, "Sign Board", market, new Vector3(0f, 2.75f, 2.05f), new Vector3(2.6f, 0.5f, 0.08f), wood, false);
            var sign = new GameObject("Sign Text").AddComponent<TextMesh>();
            sign.transform.SetParent(market, false);
            sign.transform.SetLocalPositionAndRotation(new Vector3(0f, 2.75f, 2.1f), Quaternion.Euler(0f, 180f, 0f));
            sign.text = "FISH MARKET";
            sign.anchor = TextAnchor.MiddleCenter;
            sign.characterSize = 0.06f;
            sign.fontSize = 48;
            sign.fontStyle = FontStyle.Bold;
            sign.color = new Color(0.95f, 0.88f, 0.7f);
            foreach (var (x, z) in new[] { (-3.8f, 0.6f), (3.7f, 1.2f), (3.9f, -0.4f) })
                Prop(rng.NextDouble() < 0.5 ? "SM_Crate" : "SM_Barrel", market, new Vector3(x, 0f, z), (float)rng.NextDouble() * 360f, 1f, PropCollider.Box, local: true);
            var monger = Person("SM_CandidateBig", "Fishmonger", market, market.position + market.forward * 0.6f, 0f, 14, false);
            if (monger != null) Talker(monger, Villager.Role.Generic, "Fishmonger", 45);

            // Net racks: posts, a crossbar, a hanging net with floats along the top.
            for (int i = 0; i < 3; i++)
            {
                var rack = Empty("Net Rack", root, Ground(46.5f + i * 3.4f, -168.5f + i * 0.4f), 6f * i).transform;
                foreach (float x in new[] { -1.3f, 1.3f })
                    Prim(PrimitiveType.Cube, "Post", rack, new Vector3(x, 1.1f, 0f), new Vector3(0.12f, 2.2f, 0.12f), wood);
                Prim(PrimitiveType.Cube, "Bar", rack, new Vector3(0f, 2.15f, 0f), new Vector3(2.8f, 0.1f, 0.1f), wood, false);
                Prim(PrimitiveType.Cube, "Net", rack, new Vector3(0f, 1.35f, 0f), new Vector3(2.5f, 1.5f, 0.03f), net, false);
                for (int k = 0; k < 5; k++)
                    Prim(PrimitiveType.Sphere, "Float", rack, new Vector3(-1f + k * 0.5f, 2.02f, 0f), Vector3.one * 0.14f, floatMat, false);
            }

            // The boathouse: weathered planks, a slate roof, its doors on the water; a rowboat drawn up in front.
            var planks = Mat("BoathousePlanks", new Color(0.52f, 0.45f, 0.36f));
            var boathouse = Prop("SM_HouseB", root, Ground(30f, -171f), 180f, 1.1f, PropCollider.Box,
                new Dictionary<string, Material> { { "Plaster", planks }, { "Roof", roof } });
            if (boathouse != null) boathouse.name = "Boathouse";
            var beached = Prop("SM_Rowboat", root, Ground(29f, -178f), 170f, 1f, PropCollider.Box);
            if (beached != null) beached.transform.rotation = Quaternion.Euler(-4f, 170f, 8f);

            // A second, smaller jetty with a rowboat tied up.
            var jetty = Empty("Small Jetty", root, new Vector3(50f, 0f, -182f), 0f).transform;
            Prim(PrimitiveType.Cube, "Deck", jetty, new Vector3(0f, 1.1f, -9f), new Vector3(2.4f, 0.22f, 18f), wood);
            for (float z = 0f; z <= 18f; z += 4.5f)
                foreach (float x in new[] { -1.1f, 1.1f })
                    Prim(PrimitiveType.Cylinder, "Pile", jetty, new Vector3(x, -0.6f, -z), new Vector3(0.26f, 2.2f, 0.26f), wood, false);
            Prop("SM_LampPost", jetty, new Vector3(-1f, 1.21f, -16f), 90f, 0.9f, PropCollider.None, local: true);
            Afloat(Prop("SM_Rowboat", jetty, new Vector3(2.5f, 0.25f, -13f), 5f, 1f, PropCollider.Box, local: true), 1f, 1.3f);
            Afloat(Prop("SM_FishingBoat", jetty, new Vector3(-4.8f, 0.45f, -14f), 180f, 0.9f, PropCollider.Box, local: true), 0.9f, 1f);
        }

        static void BuildFarm(Transform parent)
        {
            var center = Ground(FarmCenter);
            var root = Empty("Farm", parent, center, 0f).transform;
            var soil = Mat("FieldSoil", new Color(0.33f, 0.24f, 0.16f));
            var crop = Mat("FieldCrop", new Color(0.3f, 0.52f, 0.2f));
            var wheat = Mat("FieldWheat", new Color(0.86f, 0.72f, 0.36f));
            var wood = Mat("VillageWood", new Color(0.36f, 0.25f, 0.16f));
            var straw = Mat("Haystack", new Color(0.8f, 0.68f, 0.38f));
            var stone = Mat("WindmillStone", new Color(0.82f, 0.79f, 0.72f));
            var cap = Mat("WindmillCap", new Color(0.4f, 0.22f, 0.16f));
            var sail = Mat("WindmillSail", new Color(0.9f, 0.86f, 0.76f));

            // Three fields in rows: two of greens, one of wheat. Laid flat on the carved ground.
            foreach (var (offset, isWheat) in new[] { (new Vector3(-8f, 0f, -9f), false), (new Vector3(7f, 0f, -11f), true), (new Vector3(-9f, 0f, 8f), false) })
            {
                var field = Empty(isWheat ? "Wheat Field" : "Vegetable Field", root, offset, 0f, true).transform;
                Prim(PrimitiveType.Cube, "Soil", field, new Vector3(0f, 0.04f, 0f), new Vector3(12f, 0.12f, 8f), soil, false);
                for (int i = 0; i < 6; i++)
                    Prim(PrimitiveType.Cube, "Row", field, new Vector3(0f, isWheat ? 0.45f : 0.22f, -3f + i * 1.2f),
                        new Vector3(11.4f, isWheat ? 0.8f : 0.36f, 0.55f), isWheat ? wheat : crop, false);
                // A rail fence along two sides.
                for (int side = 0; side < 2; side++)
                {
                    float z = side == 0 ? -4.4f : 4.4f;
                    for (float x = -6f; x <= 6f; x += 2f)
                        Prim(PrimitiveType.Cube, "Fence Post", field, new Vector3(x, 0.5f, z), new Vector3(0.12f, 1f, 0.12f), wood);
                    Prim(PrimitiveType.Cube, "Fence Rail", field, new Vector3(0f, 0.75f, z), new Vector3(12f, 0.08f, 0.06f), wood, false);
                    Prim(PrimitiveType.Cube, "Fence Rail", field, new Vector3(0f, 0.4f, z), new Vector3(12f, 0.08f, 0.06f), wood, false);
                }
            }

            // The barn: a big house, barn-red, facing the path in from the west.
            var barnRed = Mat("BarnRed", new Color(0.56f, 0.18f, 0.13f));
            var barnRoof = Mat("RoofSlate", new Color(0.25f, 0.27f, 0.32f));
            var barn = Prop("SM_HouseA", root, new Vector3(13f, 0f, 9f), -90f, 1.35f, PropCollider.Box,
                new Dictionary<string, Material> { { "Plaster", barnRed }, { "Roof", barnRoof } }, local: true);
            if (barn != null) barn.name = "Barn";
            foreach (var at in new[] { new Vector3(7f, 0.55f, 14f), new Vector3(9.5f, 0.5f, 16f), new Vector3(5f, 0.45f, 17f) })
                Prim(PrimitiveType.Sphere, "Haystack", root, at, new Vector3(2.2f, 1.4f, 2.2f), straw);

            // The windmill: a white stone tower, a dark cap, four sails that turn.
            var mill = Empty("Windmill", root, new Vector3(4f, 0f, 17f), -110f, true).transform;
            Prim(PrimitiveType.Cylinder, "Tower", mill, new Vector3(0f, 4f, 0f), new Vector3(4f, 4f, 4f), stone);
            Prim(PrimitiveType.Cylinder, "Tower Top", mill, new Vector3(0f, 8.4f, 0f), new Vector3(3.4f, 0.4f, 3.4f), stone, false);
            SceneLook.Part(mill, "Cap", SceneLook.ConeMesh(), cap, mill.TransformPoint(new Vector3(0f, 10f, 0f)), new Vector3(4f, 2.8f, 4f), mill.rotation);
            Prim(PrimitiveType.Cube, "Door", mill, new Vector3(0f, 1.1f, 1.98f), new Vector3(1.1f, 2.2f, 0.1f), wood, false);
            var hub = Empty("Sails", mill, new Vector3(0f, 7.6f, 2.3f), 0f, true).transform;
            Prim(PrimitiveType.Cylinder, "Hub", hub, Vector3.zero, new Vector3(0.5f, 0.3f, 0.5f), wood, false).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            for (int i = 0; i < 4; i++)
            {
                var arm = Empty("Arm", hub, Vector3.zero, 0f, true).transform;
                arm.localRotation = Quaternion.Euler(0f, 0f, 90f * i + 20f);
                Prim(PrimitiveType.Cube, "Spar", arm, new Vector3(0f, 2.9f, 0f), new Vector3(0.14f, 5.8f, 0.14f), wood, false);
                Prim(PrimitiveType.Cube, "Sail", arm, new Vector3(0.5f, 3.3f, 0.05f), new Vector3(0.85f, 4.6f, 0.05f), sail, false);
            }
            hub.gameObject.AddComponent<Spin>().Configure(Vector3.forward, 24f);

            // A scarecrow in the wheat, and the farmer about the yard.
            var scarecrow = Empty("Scarecrow", root, new Vector3(7f, 0f, -11f), 20f, true).transform;
            Prim(PrimitiveType.Cube, "Pole", scarecrow, new Vector3(0f, 1f, 0f), new Vector3(0.1f, 2f, 0.1f), wood, false);
            Prim(PrimitiveType.Cube, "Arms", scarecrow, new Vector3(0f, 1.5f, 0f), new Vector3(1.6f, 0.1f, 0.1f), wood, false);
            Prim(PrimitiveType.Cube, "Coat", scarecrow, new Vector3(0f, 1.3f, 0f), new Vector3(0.6f, 0.7f, 0.25f), Mat("ScarecrowCoat", new Color(0.35f, 0.4f, 0.55f)), false);
            Prim(PrimitiveType.Sphere, "Head", scarecrow, new Vector3(0f, 2.05f, 0f), Vector3.one * 0.4f, straw, false);
            Prim(PrimitiveType.Cylinder, "Hat", scarecrow, new Vector3(0f, 2.28f, 0f), new Vector3(0.7f, 0.03f, 0.7f), straw, false);
            var farmer = Person("SM_Candidate", "Farmer", root, center + new Vector3(2f, 0f, 2f), 250f, 16, false);
            if (farmer != null)
            {
                farmer.AddComponent<Wanderer>().Configure(12f, 1.1f, new Vector2(5f, 12f), 0.5f);
                Talker(farmer, Villager.Role.Generic, "Farmer", 46);
            }
        }

        static void BuildLighthouse(Transform parent)
        {
            var center = Ground(lighthouseAt);
            // The door looks back inland, towards the path.
            float yaw = Mathf.Atan2(-lighthouseAt.x, -lighthouseAt.y) * Mathf.Rad2Deg;
            var root = Empty("Lighthouse Point", parent, center, yaw).transform;
            var white = Mat("LighthouseWhite", new Color(0.92f, 0.91f, 0.88f));
            var red = Mat("LighthouseRed", new Color(0.7f, 0.15f, 0.12f));
            var iron = Mat("BrazierIron", new Color(0.16f, 0.15f, 0.14f));
            var glass = Mat("LighthouseGlass", new Color(1f, 0.92f, 0.7f));
            glass.EnableKeyword("_EMISSION");
            glass.SetColor("_EmissionColor", new Color(1f, 0.85f, 0.55f) * 0.4f);

            Prim(PrimitiveType.Cylinder, "Base", root, new Vector3(0f, 0.3f, 0f), new Vector3(5f, 0.3f, 5f), Mat("ExamStone", new Color(0.5f, 0.48f, 0.45f)));
            Prim(PrimitiveType.Cylinder, "Tower Low", root, new Vector3(0f, 3.6f, 0f), new Vector3(3.6f, 3f, 3.6f), white);
            Prim(PrimitiveType.Cylinder, "Tower Band", root, new Vector3(0f, 9.6f, 0f), new Vector3(3.2f, 3f, 3.2f), red);
            Prim(PrimitiveType.Cylinder, "Tower High", root, new Vector3(0f, 15.1f, 0f), new Vector3(2.8f, 2.5f, 2.8f), white);
            Prim(PrimitiveType.Cylinder, "Gallery", root, new Vector3(0f, 17.7f, 0f), new Vector3(4.2f, 0.12f, 4.2f), iron, false);
            for (int i = 0; i < 14; i++)
            {
                float a = i / 14f * Mathf.PI * 2f;
                Prim(PrimitiveType.Cube, "Rail Post", root, new Vector3(Mathf.Cos(a) * 2f, 18.25f, Mathf.Sin(a) * 2f), new Vector3(0.06f, 1f, 0.06f), iron, false);
            }
            var lantern = Prim(PrimitiveType.Cylinder, "Lantern", root, new Vector3(0f, 18.9f, 0f), new Vector3(1.9f, 1.1f, 1.9f), glass, false);
            SceneLook.Part(root, "Cap", SceneLook.ConeMesh(), red, root.TransformPoint(new Vector3(0f, 21f, 0f)), new Vector3(2.5f, 1.6f, 2.5f), root.rotation);
            Prim(PrimitiveType.Cube, "Door", root, new Vector3(0f, 1.6f, 1.8f), new Vector3(1f, 2f, 0.1f), Mat("VillageWood", new Color(0.36f, 0.25f, 0.16f)), false);

            // Two beams sweeping round after dark.
            var pivot = Empty("Beam Pivot", root, new Vector3(0f, 18.9f, 0f), 0f, true).transform;
            pivot.gameObject.AddComponent<Spin>().Configure(Vector3.up, 36f);
            for (int i = 0; i < 2; i++)
            {
                var beam = new GameObject($"Beam {i + 1}").AddComponent<Light>();
                beam.transform.SetParent(pivot, false);
                beam.transform.localRotation = Quaternion.Euler(6f, 180f * i, 0f);
                beam.type = LightType.Spot;
                beam.range = 150f;
                beam.spotAngle = 16f;
                beam.color = new Color(1f, 0.93f, 0.75f);
                beam.shadows = LightShadows.None;
                beam.enabled = false;
                beam.gameObject.AddComponent<NightLight>().Configure(beam, i == 0 ? lantern.GetComponent<Renderer>() : null, i == 0 ? 0 : -1);
            }

            // The keeper's cottage beside it, a bench looking out to sea.
            var cottage = Prop("SM_HouseC", root, new Vector3(-6.5f, 0f, 2.5f), 30f, 0.9f, PropCollider.Box,
                new Dictionary<string, Material> { { "Plaster", white }, { "Roof", red } }, local: true);
            if (cottage != null) cottage.name = "Keeper's Cottage";
            var bench = Empty("Bench", root, new Vector3(3.5f, 0f, -4f), 0f, true); // facing out to sea
            StationProps.Bench(bench);
        }

        static void BuildWreckCove(Transform parent)
        {
            var root = new GameObject("Shipwreck Cove").transform;
            root.SetParent(parent, false);
            var rng = new System.Random(808);
            float R(float min, float max) => min + (float)rng.NextDouble() * (max - min);

            // The wreck: the old fishing boat on its side in the shallows, mast snapped.
            var wreck = Prop("SM_FishingBoat", root, new Vector3(wreckAt.x, -1.1f, wreckAt.y), wreckYaw, 1.25f, PropCollider.Box,
                new Dictionary<string, Material>
                {
                    { "Hull", Mat("WreckHull", new Color(0.24f, 0.27f, 0.28f)) }, { "HullWhite", Mat("WreckPaint", new Color(0.55f, 0.53f, 0.48f)) },
                    { "Bottom", Mat("WreckBottom", new Color(0.3f, 0.16f, 0.12f)) },
                });
            if (wreck != null)
            {
                wreck.name = "Wreck";
                wreck.transform.rotation = Quaternion.Euler(-7f, wreckYaw, 26f);
            }
            var driftwood = Mat("Driftwood", new Color(0.6f, 0.55f, 0.46f));
            var mast = Prim(PrimitiveType.Cylinder, "Broken Mast", root, new Vector3(wreckAt.x, 0.4f, wreckAt.y) + (Vector3)(Quaternion.Euler(0f, wreckYaw, 0f) * new Vector3(2.5f, 0f, -3f)),
                new Vector3(0.22f, 2.6f, 0.22f), driftwood, false);
            mast.transform.rotation = Quaternion.Euler(70f, wreckYaw + 40f, 0f);

            // Driftwood, rocks and the odd washed-up barrel along the beach.
            var rock = SceneLook.Mat("Rock", new Color(0.44f, 0.45f, 0.44f), 0.15f);
            var rockMesh = SceneLook.RockMesh();
            var along = new Vector2(-wreckShore.y, wreckShore.x).normalized;
            var outward = wreckShore.normalized;
            for (int i = 0; i < 10; i++)
            {
                var p = wreckShore + along * R(-22f, 22f) + outward * R(-6f, 2f);
                var log = Prim(PrimitiveType.Capsule, "Driftwood", root, Ground(p) + Vector3.up * 0.15f, new Vector3(0.35f, R(1f, 2.2f), 0.35f), driftwood, false);
                log.transform.rotation = Quaternion.Euler(90f, R(0f, 180f), 0f);
            }
            for (int i = 0; i < 9; i++)
            {
                var p = wreckShore + along * R(-28f, 28f) + outward * R(-2f, 10f);
                var at = Ground(p) + Vector3.up * R(-0.4f, 0f);
                var go = SceneLook.Part(root, "Rock", rockMesh, rock, at, new Vector3(R(1.2f, 3.5f), R(0.8f, 2.4f), R(1.2f, 3.5f)), Quaternion.Euler(R(-10f, 10f), R(0f, 360f), R(-10f, 10f)));
                go.AddComponent<MeshCollider>().sharedMesh = rockMesh;
            }
            Prop("SM_Barrel", root, Ground(wreckShore + along * 5f - outward * 3f), 40f, 1f, PropCollider.Box).transform.rotation = Quaternion.Euler(90f, 40f, 0f);
            Prop("SM_Crate", root, Ground(wreckShore - along * 4f - outward * 4f), 15f);

            // An old jetty out from the beach to fish from.
            float yaw = Mathf.Atan2(outward.x, outward.y) * Mathf.Rad2Deg;
            var jetty = Empty("Old Jetty", root, new Vector3(wreckShore.x, 0f, wreckShore.y) - (Vector3)(new Vector3(along.x, 0f, along.y) * 8f), yaw).transform;
            var plank = Mat("PierWood", new Color(0.42f, 0.32f, 0.22f));
            Prim(PrimitiveType.Cube, "Deck", jetty, new Vector3(0f, 0.75f, 5f), new Vector3(1.8f, 0.18f, 12f), plank);
            for (float z = 0f; z <= 10f; z += 3.3f)
                foreach (float x in new[] { -0.8f, 0.8f })
                    Prim(PrimitiveType.Cylinder, "Pile", jetty, new Vector3(x, -0.6f, z + 0.5f), new Vector3(0.22f, 1.8f, 0.22f), plank, false);
            var fishing = Empty("Fishing Spot (cove)", jetty, new Vector3(0f, 0.85f, 10.4f), 0f, true);
            var spot = fishing.AddComponent<FishingSpot>();
            SetString(spot, "displayName", "Fishing Spot");
            SetFloat(spot, "interactRadius", 2.2f);
            SetFloat(spot, "waterY", -0.45f);
        }

        static void BuildSummit(Transform parent)
        {
            var center = Ground(SummitCenter);
            var root = Empty("Summit Lookout", parent, center, 200f).transform;
            var stone = Mat("ExamStone", new Color(0.5f, 0.48f, 0.45f));
            var wood = Mat("ShrineWood", new Color(0.62f, 0.18f, 0.12f));
            var roof = Mat("RoofSlate", new Color(0.25f, 0.27f, 0.32f));

            Prim(PrimitiveType.Cylinder, "Platform", root, new Vector3(0f, 0.15f, 0f), new Vector3(11f, 0.15f, 11f), stone);
            // A low wall round the seaward half.
            for (int i = 0; i < 9; i++)
            {
                float a = Mathf.PI * (0.05f + i / 8f * 0.9f);
                var at = new Vector3(Mathf.Cos(a) * 5.3f, 0.6f, Mathf.Sin(a) * 5.3f);
                var block = Prim(PrimitiveType.Cube, "Wall", root, at, new Vector3(2f, 0.9f, 0.5f), stone);
                block.transform.localRotation = Quaternion.Euler(0f, 90f - a * Mathf.Rad2Deg, 0f);
            }
            // The shrine: a gate of two posts and two beams, and a little roofed altar behind it.
            var shrine = Empty("Shrine", root, new Vector3(0f, 0.3f, -2.5f), 0f, true).transform;
            foreach (float x in new[] { -1.4f, 1.4f })
                Prim(PrimitiveType.Cylinder, "Gate Post", shrine, new Vector3(x, 1.6f, 2.2f), new Vector3(0.3f, 1.6f, 0.3f), wood);
            Prim(PrimitiveType.Cube, "Gate Beam", shrine, new Vector3(0f, 3.3f, 2.2f), new Vector3(4f, 0.25f, 0.35f), wood, false);
            Prim(PrimitiveType.Cube, "Gate Tie", shrine, new Vector3(0f, 2.75f, 2.2f), new Vector3(3.2f, 0.18f, 0.2f), wood, false);
            Prim(PrimitiveType.Cube, "Altar", shrine, new Vector3(0f, 0.5f, 0f), new Vector3(1.2f, 1f, 0.9f), stone);
            Prim(PrimitiveType.Cube, "Altar Roof L", shrine, new Vector3(-0.45f, 1.45f, 0f), new Vector3(1.1f, 0.08f, 1.3f), roof, false).transform.localRotation = Quaternion.Euler(0f, 0f, 28f);
            Prim(PrimitiveType.Cube, "Altar Roof R", shrine, new Vector3(0.45f, 1.45f, 0f), new Vector3(1.1f, 0.08f, 1.3f), roof, false).transform.localRotation = Quaternion.Euler(0f, 0f, -28f);
            foreach (float x in new[] { -2.6f, 2.6f })
            {
                Prim(PrimitiveType.Cube, "Lantern Foot", shrine, new Vector3(x, 0.5f, 1.2f), new Vector3(0.35f, 1f, 0.35f), stone);
                Prim(PrimitiveType.Cube, "Lantern Box", shrine, new Vector3(x, 1.2f, 1.2f), new Vector3(0.6f, 0.45f, 0.6f), stone, false);
                Prim(PrimitiveType.Cube, "Lantern Top", shrine, new Vector3(x, 1.5f, 1.2f), new Vector3(0.8f, 0.12f, 0.8f), stone, false);
            }
            var bench = Empty("Bench", root, new Vector3(0f, 0.3f, 3.2f), 180f, true);
            StationProps.Bench(bench);
            WorldSignBoard(root, "WHALE COVE SUMMIT", new Vector3(3.6f, 0.3f, -1.5f), 140f);
        }

        /// <summary>A standing board with painted lettering on both faces.</summary>
        static void WorldSignBoard(Transform parent, string text, Vector3 localPosition, float yaw)
        {
            var wood = Mat("PierWood", new Color(0.42f, 0.32f, 0.22f));
            var board = Empty("Sign", parent, localPosition, yaw, true).transform;
            foreach (float x in new[] { -0.8f, 0.8f })
                Prim(PrimitiveType.Cube, "Post", board, new Vector3(x, 0.7f, 0f), new Vector3(0.1f, 1.4f, 0.1f), wood);
            Prim(PrimitiveType.Cube, "Board", board, new Vector3(0f, 1.2f, 0f), new Vector3(1.9f, 0.45f, 0.06f), Mat("SignPaint", new Color(0.82f, 0.74f, 0.55f)), false);
            WorldSign(board, text, new Vector3(0f, 1.2f, -0.04f), 0.035f, 0f);
            WorldSign(board, text, new Vector3(0f, 1.2f, 0.04f), 0.035f, 180f);
        }

        /// <summary>Fingerposts where the paths fork: one arm per destination, pointing down its path.</summary>
        static void BuildSignposts(Transform parent)
        {
            var root = new GameObject("Signposts").transform;
            root.SetParent(parent, false);
            var p = islandPaths;
            Vector2 Toward(Vector2[] path, int from) => path[from + 1] - path[from];
            Fingerpost(root, new Vector2(12f, -151f), ("HARBOUR ROW", Toward(p[0], 1)), ("VILLAGE", new Vector2(-1f, 0f)));
            Fingerpost(root, p[1][0] + new Vector2(1.5f, 2f), ("LIGHTHOUSE", Toward(p[1], 0)), ("VILLAGE", new Vector2(-1f, 0.3f)));
            Fingerpost(root, new Vector2(8f, -97f), ("FARM", new Vector2(1f, 0f)), ("TRAINING GYM", new Vector2(0.2f, 1f)), ("VILLAGE", new Vector2(-0.2f, -1f)));
            Fingerpost(root, new Vector2(-12f, -150f), ("SHIPWRECK COVE", Toward(p[3], 1)), ("VILLAGE", new Vector2(1f, 0f)));
            Fingerpost(root, new Vector2(7.5f, 23f), ("SUMMIT", Toward(p[4], 1)), ("TRAINING GYM", new Vector2(0f, -1f)));
        }

        static void Fingerpost(Transform parent, Vector2 at, params (string text, Vector2 direction)[] arms)
        {
            var wood = Mat("PierWood", new Color(0.42f, 0.32f, 0.22f));
            var paint = Mat("SignPaint", new Color(0.82f, 0.74f, 0.55f));
            var post = Empty("Fingerpost", parent, Ground(at), 0f).transform;
            Prim(PrimitiveType.Cube, "Post", post, new Vector3(0f, 1.3f, 0f), new Vector3(0.14f, 2.6f, 0.14f), wood);
            for (int i = 0; i < arms.Length; i++)
            {
                var d = arms[i].direction.normalized;
                // An arm's local +X points down its path.
                var arm = Empty("Arm", post, new Vector3(0f, 2.3f - i * 0.38f, 0f), Mathf.Atan2(-d.y, d.x) * Mathf.Rad2Deg, true).transform;
                Prim(PrimitiveType.Cube, "Board", arm, new Vector3(0.85f, 0f, 0f), new Vector3(1.5f, 0.3f, 0.05f), paint, false);
                Prim(PrimitiveType.Cube, "Tip", arm, new Vector3(1.62f, 0f, 0f), new Vector3(0.21f, 0.21f, 0.05f), paint, false).transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                float size = arms[i].text.Length > 11 ? 0.022f : 0.028f;
                WorldSign(arm, arms[i].text, new Vector3(0.85f, 0f, -0.03f), size, 0f);
                WorldSign(arm, arms[i].text, new Vector3(0.85f, 0f, 0.03f), size, 180f);
            }
        }
    }
}
