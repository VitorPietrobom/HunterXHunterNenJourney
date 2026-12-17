using System.Collections.Generic;
using UnityEngine;

namespace HunterAwakening.EditorTools
{
    /// <summary>The Woods (the ants' camps and castle) and the Hunter Exam site.</summary>
    public static partial class PrototypeSceneBuilder
    {
        // ------------------------------------------------------------------ The Woods

        /// <summary>
        /// The old single map minus the training yard: the meadow where the yard stood is now the landing — a lake
        /// with a pier where the ferry from the island puts in, and a rest bench — ringed by the woods, the ant camps
        /// and the castle to the north.
        /// </summary>
        static void BuildWoods(Data d)
        {
            var m = new Materials();
            NewAreaScene(d, m);
            var ground = Prim(PrimitiveType.Plane, "Ground", null, Vector3.zero, new Vector3(10f, 1f, 10f), m.Ground);
            ground.isStatic = true;
            SceneLook.Apply(m.Ground, m.ArenaFloor, m.Wall, ground);

            var lake = Prim(PrimitiveType.Cylinder, "Lake", null, new Vector3(4f, 0.02f, -30f), new Vector3(34f, 0.02f, 22f), WaterMat(), false);
            lake.isStatic = true;
            lake.GetComponent<Renderer>().sharedMaterial = RipplingSea();
            lake.AddComponent<TextureScroll>().Configure(new Vector2(0.02f, 0.012f), new Vector2(-0.015f, 0.025f), 0f);
            Ambience(AmbientSynth.Profile.Woods, 0.45f);
            BuildPier(m, new Vector3(4f, 0f, -16f), 0f, 0.2f, 22f, new[] { new Ferry.Route { area = Areas.Hometown, fare = 0 } }, waterY: 0.04f);

            BuildRestBench(m);
            BuildBed(new Vector3(3.2f, 0f, 7.4f), 90f);
            var respawn = Empty("RespawnPoint", null, new Vector3(0f, 1f, 4.5f), 180f);
            Empty("Spawn (start)", null, new Vector3(0f, 0f, 0f), 0f).AddComponent<AreaSpawn>().SetId(AreaSpawn.Start);
            BuildWorld(m, d.sparring, d.gyo, respawn.transform);
            BuildWoodsLife(respawn.transform);
            new GameObject("Day Night").AddComponent<DayNight>();
            SaveAreaScene(Areas.Woods);
        }

        // ------------------------------------------------------------------ The Hunter Exam site

        const float TunnelStart = 16f, TunnelLength = 200f, TunnelWidth = 8f, TunnelHeight = 6f;
        const float SwampY = 12f, StairsLength = 40f;
        static readonly Vector3 TowerCenter = new Vector3(0f, SwampY, 430f);
        const float TowerRadius = 9f, TowerHeight = 38f;

        /// <summary>
        /// Where the exam is held: a stone plaza where the candidates gather; a long tunnel (the Marathon) that ends
        /// in stairs climbing to a misty swamp (the Wilds); and a tower rising from the swamp, its top the duel ring.
        /// Landmarks along the way (arrival lift, cavern, sunken ruin, black lake) are in PrototypeSceneBuilder.ExamPlaces.
        /// </summary>
        static void BuildExamSite(Data d)
        {
            var m = new Materials();
            NewAreaScene(d, m);
            SceneLook.ApplyLighting(fogStart: 12f, fogEnd: 150f);
            SceneLook.Apply(m.Ground, m.ArenaFloor, m.Wall, null, scenery: false, lighting: false);
            // Overcast: a grey-green sky, a weak cool sun and soft shadows; mist does the rest.
            const string overcastPath = "Assets/_Project/Art/Environment/SkyOvercast.mat";
            UnityEditor.AssetDatabase.DeleteAsset(overcastPath);
            var overcast = new Material(RenderSettings.skybox) { name = "SkyOvercast" };
            overcast.SetColor("_SkyTint", new Color(0.5f, 0.525f, 0.5f));
            overcast.SetColor("_GroundColor", new Color(0.3f, 0.32f, 0.28f));
            overcast.SetFloat("_AtmosphereThickness", 1.2f);
            overcast.SetFloat("_Exposure", 1.3f);
            overcast.SetFloat("_SunDisk", 0f);
            UnityEditor.AssetDatabase.CreateAsset(overcast, overcastPath);
            RenderSettings.skybox = overcast;
            foreach (var light in Object.FindObjectsByType<Light>())
                if (light.type == LightType.Directional)
                {
                    light.intensity = 0.8f;
                    light.color = new Color(0.82f, 0.87f, 0.86f);
                    light.shadowStrength = 0.45f;
                }
            RenderSettings.fogColor = new Color(0.46f, 0.5f, 0.46f);
            RenderSettings.ambientSkyColor = new Color(0.45f, 0.5f, 0.5f);

            var stone = Mat("ExamStone", new Color(0.5f, 0.48f, 0.45f));
            var darkStone = Mat("ExamStoneDark", new Color(0.28f, 0.27f, 0.26f));
            var mud = Mat("SwampMud", new Color(0.24f, 0.22f, 0.16f));
            var bog = Mat("SwampWater", new Color(0.12f, 0.16f, 0.12f));
            bog.SetFloat("_Smoothness", 0.85f);
            var moss = Mat("Moss", new Color(0.2f, 0.28f, 0.16f));
            var lamp = Mat("TunnelLamp", new Color(1f, 0.8f, 0.5f));
            lamp.EnableKeyword("_EMISSION");
            lamp.SetColor("_EmissionColor", new Color(1f, 0.75f, 0.45f) * 3f);

            var checkpoints = new List<Transform>();
            Transform Checkpoint(Vector3 at)
            {
                var t = Empty($"Checkpoint {checkpoints.Count + 1}", null, at, 0f).transform;
                checkpoints.Add(t);
                return t;
            }

            // The plaza: the candidates' gathering ground, walled by cliffs, the tunnel mouth to the north.
            var plaza = new GameObject("Exam Plaza");
            Prim(PrimitiveType.Cube, "Plaza Floor", plaza.transform, new Vector3(0f, -0.5f, 0f), new Vector3(40f, 1f, 34f), stone);
            foreach (var (pos, size) in new[]
            {
                (new Vector3(-21f, 6f, 0f), new Vector3(4f, 14f, 36f)), (new Vector3(21f, 6f, 0f), new Vector3(4f, 14f, 36f)),
                (new Vector3(0f, 6f, -18f), new Vector3(46f, 14f, 4f)),
                (new Vector3(-12.5f, 6f, 17f), new Vector3(17f, 14f, 4f)), (new Vector3(12.5f, 6f, 17f), new Vector3(17f, 14f, 4f)),
            })
                Prim(PrimitiveType.Cube, "Cliff", plaza.transform, pos, size, darkStone);
            var sign = new GameObject("Sign Text").AddComponent<TextMesh>();
            sign.transform.SetParent(plaza.transform, false);
            sign.transform.position = new Vector3(0f, 9f, 14.9f);
            sign.text = "HUNTER EXAM";
            sign.anchor = TextAnchor.MiddleCenter;
            sign.characterSize = 0.25f;
            sign.fontSize = 60;
            sign.color = new Color(0.95f, 0.85f, 0.55f);
            Empty("Spawn (exam start)", plaza.transform, new Vector3(0f, 0f, 4f), 0f).AddComponent<AreaSpawn>().SetId(AreaSpawn.ExamStart);
            Empty("Spawn (start)", plaza.transform, new Vector3(0f, 0f, 4f), 0f).AddComponent<AreaSpawn>().SetId(AreaSpawn.Start);

            // The tunnel: floor, walls and roof in 20 m sections, a warm lamp in each, buried under a long hill.
            var tunnel = new GameObject("Tunnel");
            for (float z = TunnelStart; z < TunnelStart + TunnelLength; z += 20f)
            {
                if (InCavern(z)) continue; // the cavern stands in for these sections
                var c = new Vector3(0f, 0f, z + 10f);
                Prim(PrimitiveType.Cube, "Floor", tunnel.transform, c + Vector3.down * 0.5f, new Vector3(TunnelWidth + 2f, 1f, 20f), stone);
                Prim(PrimitiveType.Cube, "Wall W", tunnel.transform, c + new Vector3(-TunnelWidth / 2f - 0.5f, TunnelHeight / 2f, 0f), new Vector3(1f, TunnelHeight, 20f), darkStone);
                Prim(PrimitiveType.Cube, "Wall E", tunnel.transform, c + new Vector3(TunnelWidth / 2f + 0.5f, TunnelHeight / 2f, 0f), new Vector3(1f, TunnelHeight, 20f), darkStone);
                Prim(PrimitiveType.Cube, "Roof", tunnel.transform, c + Vector3.up * (TunnelHeight + 0.5f), new Vector3(TunnelWidth + 2f, 1f, 20f), darkStone);
                var light = Prim(PrimitiveType.Cube, "Lamp", tunnel.transform, c + new Vector3(-TunnelWidth / 2f + 0.1f, 3.6f, 0f), new Vector3(0.2f, 0.4f, 0.6f), lamp, false);
                var point = new GameObject("Lamp Light").AddComponent<Light>();
                point.transform.SetParent(light.transform, false);
                point.transform.position = c + new Vector3(-TunnelWidth / 2f + 1f, 3.8f, 0f);
                point.type = LightType.Point;
                point.range = 16f;
                point.intensity = 2.2f;
                point.color = new Color(1f, 0.78f, 0.5f);
            }
            var hill = SceneLook.Mat("Hill", new Color(0.24f, 0.34f, 0.22f), 0.05f);
            var sphere = SceneLook.BuiltinMesh(PrimitiveType.Sphere);
            // The mounds rest on the tunnel roof (cutting into the passage, they showed as a green wall inside it).
            // The first mound sits behind the plaza's cliffs (its near face ~6 m past the tunnel mouth): further forward it
            // swallowed half the plaza and the gate. Stop short of the stairs' daylight.
            for (float z = TunnelStart + 30f; z < TunnelStart + TunnelLength - 22f; z += 34f)
            {
                // Over the cavern the hill rides higher, clear of its taller roof.
                float lift = z > CavernStart - 24f && z < CavernEnd + 24f ? CavernHeight - TunnelHeight + 1f : 0f;
                SceneLook.Part(tunnel.transform, "Hill", sphere, hill, new Vector3(0f, TunnelHeight + 9.5f + lift + (z - TunnelStart) * 0.04f, z), new Vector3(80f, 16f, 48f), Quaternion.identity, shadows: false);
            }
            BuildCavern(tunnel.transform, stone, darkStone);
            for (float z = TunnelStart + 40f; z <= TunnelStart + TunnelLength; z += 40f) Checkpoint(new Vector3(0f, 0f, z));

            // The stairs up to the swamp, inside a walled climb.
            float stairsZ = TunnelStart + TunnelLength;
            float rise = SwampY / StairsLength;
            var stairs = new GameObject("Stairs");
            int steps = 48;
            for (int i = 0; i < steps; i++)
            {
                float z = stairsZ + (i + 0.5f) * StairsLength / steps;
                float top = (i + 1) * SwampY / steps;
                Prim(PrimitiveType.Cube, "Step", stairs.transform, new Vector3(0f, top / 2f - 0.5f, z), new Vector3(TunnelWidth, top + 1f, StairsLength / steps + 0.01f), stone);
            }
            // A smooth ramp under the steps keeps the controller from catching on each edge.
            var ramp = Prim(PrimitiveType.Cube, "Stair Ramp", stairs.transform, Vector3.zero, new Vector3(TunnelWidth, 0.2f, Mathf.Sqrt(StairsLength * StairsLength + SwampY * SwampY)), stone);
            ramp.transform.position = new Vector3(0f, SwampY / 2f + 0.05f, stairsZ + StairsLength / 2f);
            ramp.transform.rotation = Quaternion.Euler(-Mathf.Atan(rise) * Mathf.Rad2Deg, 0f, 0f);
            ramp.GetComponent<Renderer>().enabled = false;
            foreach (float x in new[] { -1f, 1f })
                Prim(PrimitiveType.Cube, "Stair Wall", stairs.transform, new Vector3(x * (TunnelWidth / 2f + 0.5f), SwampY / 2f + 2f, stairsZ + StairsLength / 2f), new Vector3(1f, SwampY + 6f, StairsLength), darkStone);
            Checkpoint(new Vector3(0f, SwampY, stairsZ + StairsLength + 6f));

            // The swamp: mud, black pools, dead trees and mossy logs in the fog.
            var swamp = new GameObject("Swamp");
            float swampStart = stairsZ + StairsLength;
            var swampFloor = Prim(PrimitiveType.Cube, "Swamp Floor", swamp.transform, new Vector3(0f, SwampY - 0.5f, swampStart + 110f), new Vector3(220f, 1f, 220f), mud);
            swampFloor.isStatic = true;
            var rng = new System.Random(919);
            float R(float min, float max) => min + (float)rng.NextDouble() * (max - min);
            for (int i = 0; i < 26; i++)
            {
                var at = new Vector3(R(-90f, 90f), SwampY + 0.02f, R(swampStart + 15f, swampStart + 210f));
                if (Mathf.Abs(at.x) < 10f && at.z < TowerCenter.z - 20f) continue; // keep the path clear
                if (NearSwampLandmark(at, swampStart, 2f)) continue;
                Prim(PrimitiveType.Cylinder, "Pool", swamp.transform, at, new Vector3(R(6f, 16f), 0.02f, R(5f, 12f)), bog, false).transform.rotation = Quaternion.Euler(0f, R(0f, 180f), 0f);
            }
            for (int i = 0; i < 90; i++)
            {
                var at = new Vector3(R(-100f, 100f), SwampY, R(swampStart + 8f, swampStart + 215f));
                if (Mathf.Abs(at.x) < 7f || (at - TowerCenter).magnitude < TowerRadius + 12f || NearSwampLandmark(at, swampStart, 2f)) continue;
                Prop($"SM_DeadTree{rng.Next(1, 4)}", swamp.transform, at + Vector3.down * 0.2f, R(0f, 360f), R(0.8f, 1.5f), PropCollider.Trunk);
            }
            for (int i = 0; i < 24; i++)
            {
                var at = new Vector3(R(-80f, 80f), SwampY + 0.3f, R(swampStart + 10f, swampStart + 200f));
                if (Mathf.Abs(at.x) < 7f || NearSwampLandmark(at, swampStart, 1f)) continue;
                Prim(PrimitiveType.Capsule, "Log", swamp.transform, at, new Vector3(0.7f, R(2f, 4f), 0.7f), moss).transform.rotation = Quaternion.Euler(90f, R(0f, 180f), 0f);
            }
            Checkpoint(new Vector3(0f, SwampY, swampStart + 45f));
            var clearing = BeastClearing(swampStart);
            Checkpoint(clearing);
            var beasts = new List<Transform>();
            for (int i = 0; i < 4; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 0.5f;
                beasts.Add(Empty($"Beast Spawn {i + 1}", swamp.transform, clearing + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 11f, 0f).transform);
            }

            // The tower: a stone drum rising out of the swamp; its top is the duel ring.
            var tower = new GameObject("Tower");
            // The keep is modelled (38 m drum, crenellated crown); the duel floor fills its top inside the merlons.
            Prop("SM_ExamTower", tower.transform, TowerCenter, 0f, 1f, PropCollider.Mesh);
            var topY = TowerCenter.y + TowerHeight;
            Prim(PrimitiveType.Cylinder, "Duel Floor", tower.transform, new Vector3(TowerCenter.x, topY + 0.05f, TowerCenter.z), new Vector3(17.4f, 0.1f, 17.4f), stone);
            var duelSpot = Empty("Duel Spot", tower.transform, new Vector3(TowerCenter.x, topY + 0.2f, TowerCenter.z - 5f), 0f).transform;
            var examineeSpot = Empty("Examinee Spot", tower.transform, new Vector3(TowerCenter.x, topY + 0.2f, TowerCenter.z + 5f), 180f).transform;
            var examinee = BuildRivalFighter("Examinee", tower.transform, examineeSpot.position + Vector3.up * 1f, 180f, m);
            examinee.gameObject.SetActive(false);

            // Invisible walls round the swamp (the plaza and tunnel are walled already).
            var bounds = new GameObject("Site Bounds");
            foreach (var (pos, size) in new[]
            {
                (new Vector3(-110f, SwampY + 20f, swampStart + 110f), new Vector3(2f, 50f, 224f)),
                (new Vector3(110f, SwampY + 20f, swampStart + 110f), new Vector3(2f, 50f, 224f)),
                (new Vector3(0f, SwampY + 20f, swampStart + 221f), new Vector3(224f, 50f, 2f)),
                (new Vector3(-57f, SwampY + 20f, swampStart - 1f), new Vector3(106f, 50f, 2f)),
                (new Vector3(57f, SwampY + 20f, swampStart - 1f), new Vector3(106f, 50f, 2f)),
            })
            {
                var wall = new GameObject("Bound");
                wall.transform.SetParent(bounds.transform, false);
                wall.transform.position = pos;
                wall.AddComponent<BoxCollider>().size = size;
            }

            var course = new GameObject("Exam Course").AddComponent<ExamCourse>();
            course.Configure(checkpoints.ToArray(), beasts.ToArray(), duelSpot, examineeSpot, examinee);
            // The swamp beast's model (Blender/build_beast.py), kept switched off: the exam copies it for each beast.
            var beastModel = Prop("SM_SwampBeast", course.transform, clearing, 0f, 1f, PropCollider.None);
            if (beastModel != null)
            {
                foreach (var t in beastModel.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
                beastModel.name = "Beast Model";
                beastModel.SetActive(false);
                course.SetBeastModel(beastModel);
            }

            // The other candidates crowd the plaza facing the examiner at the tunnel mouth; they run the Marathon too.
            var crowdRoot = new GameObject("Candidates");
            var candidates = new List<Transform>();
            var crowdRng = new System.Random(287);
            string[] builds = { "SM_Candidate", "SM_CandidateSlim", "SM_CandidateBig", "SM_Candidate" };
            for (int i = 0; candidates.Count < 26 && i < 400; i++)
            {
                var at = new Vector3((float)crowdRng.NextDouble() * 30f - 15f, 0f, (float)crowdRng.NextDouble() * 22f - 13f);
                if (new Vector2(at.x, at.z - 4f).magnitude < 2.6f) continue; // the player's spot
                if (candidates.Exists(c => Vector3.Distance(c.position, at) < 1.6f)) continue;
                var person = Person(builds[candidates.Count % builds.Length], $"Candidate {candidates.Count + 1}", crowdRoot.transform, at,
                    (float)crowdRng.NextDouble() * 50f - 25f, candidates.Count, true);
                if (person == null) continue;
                person.AddComponent<Wanderer>().Configure(2.5f, 1.1f, new Vector2(3f, 10f), 0.5f); // shuffling about
                candidates.Add(person.transform);
            }
            var suit = new Dictionary<string, Material>
            {
                { "Clothes", Mat("ExaminerSuit", new Color(0.32f, 0.22f, 0.45f)) }, { "Pants", Mat("ExaminerTrousers", new Color(0.18f, 0.14f, 0.24f)) },
                { "Hair", Mat("Hair3", new Color(0.5f, 0.5f, 0.52f)) },
            };
            var examiner = Prop("SM_Examiner", null, new Vector3(0f, 0f, 12f), 180f, 1f, PropCollider.None, suit);
            examiner.name = "Examiner";
            foreach (var t in examiner.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = false;
            examiner.AddComponent<FigureAnimator>();
            var gather = Empty("Crowd Gather", tower.transform, TowerCenter + new Vector3(0f, 0f, -22f), 0f).transform;
            var watchWilds = Empty("Examiner (Wilds)", swamp.transform, clearing + new Vector3(0f, 0f, -17f), 0f).transform;
            var watchDuel = Empty("Examiner (Duel)", tower.transform, new Vector3(TowerCenter.x + 7.2f, topY + 0.1f, TowerCenter.z), -90f).transform;
            new GameObject("Exam Crowd").AddComponent<ExamCrowd>().Configure(candidates.ToArray(), examiner.transform, gather, watchWilds, watchDuel);
            foreach (var corner in new[] { new Vector3(-17f, 0f, -14f), new Vector3(17f, 0f, -14f), new Vector3(-9f, 0f, 13f), new Vector3(9f, 0f, 13f) })
                Prop("SM_LampPost", plaza.transform, corner, corner.x < 0 ? 90f : -90f, 1.1f, PropCollider.Trunk);

            DressExamSite(plaza.transform, tunnel.transform, swamp.transform, swampStart);
            BuildExamArrival(plaza.transform);
            BuildSwampLandmarks(swamp.transform, swampStart, stone, darkStone, moss, bog);
            SwampAir(new Vector3(0f, SwampY, swampStart + 110f), new Vector2(200f, 200f));
            Ambience(AmbientSynth.Profile.ExamSite, 0.5f);
            SaveAreaScene(Areas.Exam);
        }

        static Vector3 BeastClearing(float swampStart) => new Vector3(0f, SwampY, swampStart + 110f);

    }
}
