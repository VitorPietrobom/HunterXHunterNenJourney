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
            BuildPier(m, new Vector3(4f, 0f, -16f), 0f, 0.2f, 22f, new[] { new Ferry.Route { area = Areas.Hometown, fare = 0 } });

            BuildRestBench(m);
            var respawn = Empty("RespawnPoint", null, new Vector3(0f, 1f, 4.5f), 180f);
            Empty("Spawn (start)", null, new Vector3(0f, 0f, 0f), 0f).AddComponent<AreaSpawn>().SetId(AreaSpawn.Start);
            BuildWorld(m, d.sparring, d.gyo, respawn.transform);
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
        /// </summary>
        static void BuildExamSite(Data d)
        {
            var m = new Materials();
            NewAreaScene(d, m);
            SceneLook.ApplyLighting(fogStart: 12f, fogEnd: 150f);
            SceneLook.Apply(m.Ground, m.ArenaFloor, m.Wall, null, scenery: false, lighting: false);
            RenderSettings.fogColor = new Color(0.55f, 0.6f, 0.56f);
            RenderSettings.ambientSkyColor = new Color(0.45f, 0.5f, 0.5f);

            var stone = Mat("ExamStone", new Color(0.5f, 0.48f, 0.45f));
            var darkStone = Mat("ExamStoneDark", new Color(0.28f, 0.27f, 0.26f));
            var mud = Mat("SwampMud", new Color(0.24f, 0.22f, 0.16f));
            var bog = Mat("SwampWater", new Color(0.12f, 0.16f, 0.12f));
            bog.SetFloat("_Smoothness", 0.85f);
            var deadWood = Mat("DeadWood", new Color(0.3f, 0.27f, 0.22f));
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
            for (float z = TunnelStart + 10f; z < TunnelStart + TunnelLength + StairsLength; z += 34f)
                SceneLook.Part(tunnel.transform, "Hill", sphere, hill, new Vector3(0f, TunnelHeight - 6f + (z - TunnelStart) * 0.04f, z), new Vector3(80f, 34f, 48f), Quaternion.identity, shadows: false);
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
                Prim(PrimitiveType.Cylinder, "Pool", swamp.transform, at, new Vector3(R(6f, 16f), 0.02f, R(5f, 12f)), bog, false).transform.rotation = Quaternion.Euler(0f, R(0f, 180f), 0f);
            }
            for (int i = 0; i < 90; i++)
            {
                var at = new Vector3(R(-100f, 100f), SwampY, R(swampStart + 8f, swampStart + 215f));
                if (Mathf.Abs(at.x) < 7f || (at - TowerCenter).magnitude < TowerRadius + 12f || (at - BeastClearing(swampStart)).magnitude < 16f) continue;
                DeadTree(swamp.transform, at, R(0.8f, 1.6f), deadWood, rng);
            }
            for (int i = 0; i < 24; i++)
            {
                var at = new Vector3(R(-80f, 80f), SwampY + 0.3f, R(swampStart + 10f, swampStart + 200f));
                if (Mathf.Abs(at.x) < 7f) continue;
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
            Prim(PrimitiveType.Cylinder, "Tower Body", tower.transform, TowerCenter + Vector3.up * (TowerHeight / 2f), new Vector3(TowerRadius * 2f, TowerHeight / 2f, TowerRadius * 2f), darkStone);
            var topY = TowerCenter.y + TowerHeight;
            Prim(PrimitiveType.Cylinder, "Duel Floor", tower.transform, new Vector3(TowerCenter.x, topY + 0.1f, TowerCenter.z), new Vector3(TowerRadius * 2.4f, 0.1f, TowerRadius * 2.4f), stone);
            const int posts = 20;
            for (int i = 0; i < posts; i++)
            {
                float a = i / (float)posts * Mathf.PI * 2f;
                var at = new Vector3(TowerCenter.x + Mathf.Cos(a) * TowerRadius * 1.15f, topY + 0.8f, TowerCenter.z + Mathf.Sin(a) * TowerRadius * 1.15f);
                Prim(PrimitiveType.Cube, "Parapet", tower.transform, at, new Vector3(1.2f, 1.4f, 1.2f), darkStone).transform.rotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
            }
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
            SaveAreaScene(Areas.Exam);
        }

        static Vector3 BeastClearing(float swampStart) => new Vector3(0f, SwampY, swampStart + 110f);

        /// <summary>A leafless swamp tree: a leaning trunk and a few crooked branches.</summary>
        static void DeadTree(Transform parent, Vector3 at, float size, Material wood, System.Random rng)
        {
            float R(float min, float max) => min + (float)rng.NextDouble() * (max - min);
            var tree = Empty("Dead Tree", parent, at, R(0f, 360f));
            var lean = Quaternion.Euler(R(-8f, 8f), 0f, R(-8f, 8f));
            var trunk = Prim(PrimitiveType.Cylinder, "Trunk", tree.transform, Vector3.zero, new Vector3(0.45f, 3.5f, 0.45f) * size, wood);
            trunk.transform.localPosition = lean * Vector3.up * 3.5f * size;
            trunk.transform.localRotation = lean;
            for (int k = 0; k < 4; k++)
            {
                float h = R(3.2f, 6.2f) * size;
                var branch = Prim(PrimitiveType.Cylinder, "Branch", tree.transform, Vector3.zero, new Vector3(0.16f, 1.2f, 0.16f) * size, wood, false);
                branch.transform.localRotation = Quaternion.Euler(R(35f, 70f), k * 90f + R(-30f, 30f), 0f);
                branch.transform.localPosition = lean * Vector3.up * h + branch.transform.localRotation * Vector3.up * 1.1f * size;
            }
        }
    }
}
