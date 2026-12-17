using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HunterAwakening.EditorTools
{
    /// <summary>
    /// Life and atmosphere for the areas: a rippling sea with foam on the shore, grass and flowers on the island,
    /// gulls, villagers, swamp mist and fireflies, and procedural ambient sound.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        const string EnvDir = "Assets/_Project/Art/Environment";

        delegate Color RgbaPixel(float u, float v);

        /// <summary>Writes an RGBA texture asset (with alpha), imported for transparency.</summary>
        static Texture2D AlphaTexture(string name, int size, RgbaPixel pixel, bool repeat = false)
        {
            string path = $"{EnvDir}/{name}.png";
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    pixels[y * size + x] = pixel((x + 0.5f) / size, (y + 0.5f) / size);
            tex.SetPixels(pixels);
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.alphaIsTransparency = true;
            importer.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>A tiling tangent-space normal map from a height function (the sea's ripples).</summary>
        static Texture2D NormalMap(string name, int size, System.Func<float, float, float> height, float strength)
        {
            string path = $"{EnvDir}/{name}.png";
            var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            var pixels = new Color[size * size];
            float e = 1f / size;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float dx = (height((u + e) % 1f, v) - height((u - e + 1f) % 1f, v)) * strength;
                    float dy = (height(u, (v + e) % 1f) - height(u, (v - e + 1f) % 1f)) * strength;
                    var n = new Vector3(-dx, -dy, 1f).normalized;
                    pixels[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f);
                }
            tex.SetPixels(pixels);
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.NormalMap;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>A URP transparent material (Lit, Unlit or Particles/Unlit), alpha-blended or additive.</summary>
        static Material TransparentMat(string name, string shader, Color color, Texture2D texture, bool additive = false)
        {
            string path = $"{MaterialDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = Shader.Find(shader);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", additive ? 2f : 0f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            mat.SetFloat("_SrcBlendAlpha", 1f);
            mat.SetFloat("_DstBlendAlpha", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            mat.SetColor("_BaseColor", color);
            if (texture != null) mat.SetTexture("_BaseMap", texture);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ------------------------------------------------------------------ Sea and shore

        /// <summary>The sea: deep blue-green, glossy, with two layers of ripples that drift (TextureScroll).</summary>
        static Material RipplingSea()
        {
            var ripples = NormalMap("SeaRipples", 512, (u, v) => SceneLook.Fbm(u, v, 6, 4, 911) + 0.5f * SceneLook.Fbm(u, v, 16, 2, 977), 9f);
            var sea = Mat("Sea", new Color(0.1f, 0.33f, 0.43f));
            sea.SetFloat("_Smoothness", 0.9f);
            sea.SetFloat("_Metallic", 0.05f);
            sea.SetTexture("_BumpMap", ripples);
            sea.SetFloat("_BumpScale", 0.55f);
            sea.EnableKeyword("_NORMALMAP");
            sea.SetTextureScale("_BaseMap", new Vector2(110f, 110f));
            sea.SetTexture("_DetailNormalMap", ripples);
            sea.SetFloat("_DetailNormalMapScale", 0.35f);
            sea.SetTexture("_DetailMask", Texture2D.whiteTexture);
            sea.SetTextureScale("_DetailAlbedoMap", new Vector2(260f, 260f));
            sea.EnableKeyword("_DETAIL_MULX2");
            EditorUtility.SetDirty(sea);
            return sea;
        }

        static void AnimateSea(GameObject sea)
        {
            sea.GetComponent<Renderer>().sharedMaterial = RipplingSea();
            sea.AddComponent<TextureScroll>().Configure(new Vector2(0.03f, 0.018f), new Vector2(-0.022f, 0.035f), 0f);
        }

        /// <summary>
        /// A ribbon of foam along the island's waterline, found by marching out from the centre along each bearing
        /// until the ground drops below the sea. Its alpha breathes like waves running up the sand.
        /// </summary>
        static void ShoreFoam(System.Func<float, float, float> height, float maxRadius, System.Func<Vector3, bool> skip)
        {
            var foamTex = AlphaTexture("Foam", 256, (u, v) =>
            {
                float n = SceneLook.Fbm(u, v * 0.25f, 8, 3, 1201);
                float band = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.35f, v)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 0.55f, v));
                return new Color(1f, 1f, 1f, Mathf.Clamp01((n - 0.35f) * 2.6f) * band);
            }, repeat: true);
            var mat = TransparentMat("ShoreFoam", "Universal Render Pipeline/Unlit", new Color(1f, 1f, 1f, 0.75f), foamTex);
            mat.SetTextureScale("_BaseMap", new Vector2(60f, 1f));

            const int bearings = 360;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            int runStart = -1;
            for (int i = 0; i <= bearings; i++)
            {
                float a = i % bearings / (float)bearings * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float r = 60f;
                while (r < maxRadius && height(dir.x * r, dir.z * r) > 0.05f) r += 0.5f;
                bool ok = r < maxRadius && !skip(dir * r);
                if (!ok) { runStart = -1; continue; }
                int v0 = verts.Count;
                verts.Add(dir * (r - 2.2f) + Vector3.up * 0.06f);
                verts.Add(dir * (r + 2.8f) + Vector3.up * 0.06f);
                float u = i / (float)bearings;
                uvs.Add(new Vector2(u, 0f));
                uvs.Add(new Vector2(u, 1f));
                if (runStart >= 0)
                {
                    tris.AddRange(new[] { v0 - 2, v0, v0 - 1, v0 - 1, v0, v0 + 1 });
                }
                runStart = v0;
            }
            var mesh = new Mesh { name = "ShoreFoam" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            string path = $"{EnvDir}/ShoreFoam.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);

            var go = new GameObject("Shore Foam");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<TextureScroll>().Configure(new Vector2(0.004f, 0.05f), Vector2.zero, 0.25f);
        }

        // ------------------------------------------------------------------ Grass and flowers

        static Texture2D GrassTexture(string name, Color tip, bool flowers)
        {
            var rng = new System.Random(flowers ? 61 : 59);
            var blades = new List<(float x, float lean, float h, float w)>();
            for (int i = 0; i < (flowers ? 7 : 16); i++)
                blades.Add(((float)rng.NextDouble() * 0.8f + 0.1f, ((float)rng.NextDouble() - 0.5f) * 0.25f, 0.55f + (float)rng.NextDouble() * 0.42f, 0.035f + (float)rng.NextDouble() * 0.03f));
            var petals = flowers ? new[] { new Color(0.95f, 0.85f, 0.25f), new Color(0.92f, 0.4f, 0.55f), new Color(0.95f, 0.95f, 0.95f), new Color(0.6f, 0.45f, 0.9f) } : null;
            return AlphaTexture(name, 256, (u, v) =>
            {
                Color c = Color.clear;
                for (int i = 0; i < blades.Count; i++)
                {
                    var b = blades[i];
                    if (v > b.h) continue;
                    float t = v / b.h;
                    float cx = b.x + b.lean * t * t;
                    float half = b.w * (1f - t * 0.9f);
                    if (Mathf.Abs(u - cx) < half)
                        c = Color.Lerp(new Color(0.16f, 0.3f, 0.1f), tip, t);
                    if (flowers && Vector2.Distance(new Vector2(u, v), new Vector2(b.x + b.lean, b.h)) < 0.06f)
                        c = petals[i % petals.Length];
                }
                return c;
            });
        }

        /// <summary>Grass tufts and wildflowers over the island's meadows (not the roads, plaza, yard or shore).</summary>
        static void IslandGrass(Terrain terrain)
        {
            var grassTex = GrassTexture("GrassTuft", new Color(0.5f, 0.68f, 0.28f), false);
            var flowerTex = GrassTexture("Wildflowers", new Color(0.45f, 0.62f, 0.25f), true);
            var data = IslandData(terrain);
            var grass = new DetailPrototype
            {
                prototypeTexture = grassTex,
                renderMode = DetailRenderMode.Grass, usePrototypeMesh = false,
                minWidth = 0.7f, maxWidth = 1.3f, minHeight = 0.45f, maxHeight = 0.9f, noiseSpread = 0.4f,
                healthyColor = new Color(0.75f, 0.9f, 0.55f), dryColor = new Color(0.85f, 0.8f, 0.5f),
            };
            var flowers = new DetailPrototype
            {
                prototypeTexture = flowerTex,
                renderMode = DetailRenderMode.Grass, usePrototypeMesh = false,
                minWidth = 0.6f, maxWidth = 0.9f, minHeight = 0.4f, maxHeight = 0.65f, noiseSpread = 0.6f,
                healthyColor = Color.white, dryColor = new Color(0.95f, 0.9f, 0.8f),
            };
            data.detailPrototypes = new[] { grass, flowers };
            const int res = 768;
            data.SetDetailResolution(res, 32);
            var g = new int[res, res];
            var f = new int[res, res];
            for (int iz = 0; iz < res; iz++)
                for (int ix = 0; ix < res; ix++)
                {
                    float x = -IslandSize / 2f + (ix + 0.5f) / res * IslandSize;
                    float z = -IslandSize / 2f + (iz + 0.5f) / res * IslandSize;
                    float y = IslandHeightAt(x, z);
                    if (y < 2.6f || y > 44f) continue;
                    if (IslandNormal(x, z).y < 0.88f) continue;
                    if (DistanceToRoad(x, z) < 4.5f || DistanceToPaths(x, z) < 2.6f || OnPlaceOrPath(x, z, -2f)) continue;
                    if (new Vector2(x - VillageCenter.x, z - VillageCenter.z).magnitude < 17f) continue;
                    if (new Vector2(x - YardCenter.x, z - YardCenter.z).magnitude < YardRadius - 6f) continue;
                    float patch = Mathf.PerlinNoise(x / 18f + 31f, z / 18f + 7f);
                    g[iz, ix] = Mathf.RoundToInt(Mathf.Lerp(0f, 6f, Mathf.InverseLerp(0.25f, 0.8f, patch)));
                    float bloom = Mathf.PerlinNoise(x / 11f + 3f, z / 11f + 51f);
                    f[iz, ix] = bloom > 0.68f ? 2 : 0;
                }
            data.SetDetailLayer(0, 0, 0, g);
            data.SetDetailLayer(0, 0, 1, f);
            terrain.detailObjectDistance = 85f;
            terrain.detailObjectDensity = 1f;
            data.wavingGrassStrength = 0.25f;
            data.wavingGrassAmount = 0.3f;
            data.wavingGrassSpeed = 0.4f;
            data.wavingGrassTint = new Color(0.8f, 0.85f, 0.7f);
            EditorUtility.SetDirty(data);
        }

        // ------------------------------------------------------------------ Life

        static void GullFlock(string name, Vector3 at, int count, float radius, float height)
        {
            var go = new GameObject(name);
            go.transform.position = at;
            go.AddComponent<Gulls>().Configure(count, radius, height, Mat("Gull", new Color(0.95f, 0.95f, 0.93f)));
        }

        static readonly Color[] ClothesColours =
        {
            new Color(0.75f, 0.3f, 0.25f), new Color(0.3f, 0.5f, 0.7f), new Color(0.85f, 0.7f, 0.35f), new Color(0.35f, 0.55f, 0.35f),
            new Color(0.55f, 0.4f, 0.65f), new Color(0.9f, 0.9f, 0.85f), new Color(0.25f, 0.3f, 0.35f), new Color(0.8f, 0.5f, 0.2f),
        };
        static readonly Color[] HairColours = { new Color(0.12f, 0.09f, 0.07f), new Color(0.45f, 0.3f, 0.15f), new Color(0.8f, 0.7f, 0.45f), new Color(0.5f, 0.5f, 0.52f), new Color(0.6f, 0.2f, 0.1f) };
        static readonly Color[] SkinColours = { new Color(0.9f, 0.72f, 0.58f), new Color(0.78f, 0.58f, 0.42f), new Color(0.55f, 0.38f, 0.26f), new Color(0.95f, 0.8f, 0.68f) };

        /// <summary>A modelled person with its own clothes, hair and skin, animated by FigureAnimator.</summary>
        static GameObject Person(string model, string name, Transform parent, Vector3 at, float yaw, int look, bool badge)
        {
            var colours = new Dictionary<string, Material>
            {
                { "Clothes", Mat($"Clothes{look % ClothesColours.Length}", ClothesColours[look % ClothesColours.Length]) },
                { "Pants", Mat($"Pants{look % 3}", new[] { new Color(0.22f, 0.22f, 0.28f), new Color(0.35f, 0.3f, 0.22f), new Color(0.18f, 0.25f, 0.35f) }[look % 3]) },
                { "Hair", Mat($"Hair{look % HairColours.Length}", HairColours[(look * 7) % HairColours.Length]) },
                { "Skin", Mat($"Skin{look % SkinColours.Length}", SkinColours[(look * 3) % SkinColours.Length]) },
            };
            if (!badge) colours["Badge"] = colours["Clothes"];
            var go = Prop(model, parent, at, yaw, 1f, PropCollider.None, colours);
            if (go == null) return null;
            go.name = name;
            foreach (var t in go.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = false;
            go.AddComponent<FigureAnimator>();
            return go;
        }

        /// <summary>Villagers about the plaza in twos and threes, and a fisherman on the pier.</summary>
        static void Villagers()
        {
            var root = new GameObject("Villagers");
            string[] models = { "SM_Candidate", "SM_CandidateSlim", "SM_CandidateBig" };
            var groups = new[] { (new Vector3(-8f, 0f, -6f), 2), (new Vector3(9f, 0f, 2f), 3), (new Vector3(4f, 0f, -16f), 2), (new Vector3(-12f, 0f, 8f), 1) };
            int n = 0;
            foreach (var (offset, size) in groups)
            {
                var centre = VillageCenter + offset;
                for (int i = 0; i < size; i++)
                {
                    float a = i / (float)size * Mathf.PI * 2f + offset.x;
                    var at = centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (size == 1 ? 0f : 0.9f);
                    float yaw = size == 1 ? 160f : Mathf.Atan2(centre.x - at.x, centre.z - at.z) * Mathf.Rad2Deg;
                    var person = Person(models[n % models.Length], $"Villager {n + 1}", root.transform, at, yaw, n + 2, false);
                    // People chatting mostly stay put; someone on their own strolls about the plaza.
                    if (person != null)
                    {
                        person.AddComponent<Wanderer>().Configure(size == 1 ? 14f : 9f, 1.3f, new Vector2(4f, 12f), size == 1 ? 0.15f : 0.7f);
                        // The first of them is Hana the baker; the rest are just townsfolk.
                        if (n == 0) Talker(person, Villager.Role.Baker, "Hana the Baker", n);
                        else Talker(person, Villager.Role.Generic, "Villager", n);
                    }
                    n++;
                }
            }
            // A few more out for a walk.
            foreach (var offset in new[] { new Vector3(14f, 0f, -10f), new Vector3(-3f, 0f, 14f), new Vector3(-16f, 0f, -12f) })
            {
                var person = Person(models[n % models.Length], $"Villager {n + 1}", root.transform, VillageCenter + offset, offset.x * 10f, n + 2, false);
                if (person != null)
                {
                    person.AddComponent<Wanderer>().Configure(16f, 1.4f, new Vector2(2f, 7f), 0f);
                    Talker(person, Villager.Role.Generic, "Villager", n);
                }
                n++;
            }

            // Tomo: a small kid who never stops running about the plaza.
            var tomo = Person("SM_CandidateSlim", "Tomo", root.transform, VillageCenter + new Vector3(5f, 0f, -6f), 200f, 11, false);
            if (tomo != null)
            {
                tomo.transform.localScale = Vector3.one * 0.68f;
                tomo.AddComponent<Wanderer>().Configure(13f, 2.4f, new Vector2(0.5f, 3f), 0f);
                Talker(tomo, Villager.Role.Kid, "Tomo", 40);
            }
            // Gus, hands on hips by the harbour crates.
            var gus = Person("SM_CandidateBig", "Gus", root.transform, VillageCenter + new Vector3(6f, 0f, -21f), 10f, 9, false);
            if (gus != null)
            {
                gus.transform.localScale = Vector3.one * 1.08f;
                Talker(gus, Villager.Role.Dockworker, "Gus the Dockworker", 41);
            }
            // The elder, pottering about by the well.
            var elder = Person("SM_CandidateSlim", "Elder", root.transform, VillageCenter + new Vector3(-3.5f, 0f, 3f), 140f, 4, false);
            if (elder != null)
            {
                elder.transform.localScale = Vector3.one * 0.93f;
                elder.AddComponent<Wanderer>().Configure(4f, 0.6f, new Vector2(6f, 14f), 0.4f);
                Talker(elder, Villager.Role.Elder, "Elder Sato", 42);
            }
            var pierEnd = PierStart + new Vector3(-1.1f, 1.22f, -PierLength + 6f);
            var fisher = Person("SM_CandidateBig", "Fisherman", root.transform, pierEnd, -90f, 7, false);
            if (fisher != null) Talker(fisher, Villager.Role.Fisherman, "Kenji the Fisherman", 43);
            // The ferry captain, waiting by the ferry post where new arrivals step off.
            var captain = Person("SM_Candidate", "Ferry Captain", root.transform, PierStart + new Vector3(1.5f, 1.22f, -PierLength + 3f), -90f, 3, false);
            if (captain != null) Talker(captain, Villager.Role.Captain, "Ferry Captain", 44);
        }

        static void Talker(GameObject person, Villager.Role role, string name, int seed)
        {
            person.AddComponent<Villager>().Configure(role, name, seed);
        }

        /// <summary>A boat that rides the waves: it has to move, so it can't be static.</summary>
        static void Afloat(GameObject boat, float response, float tilt)
        {
            if (boat == null) return;
            foreach (var t in boat.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = false;
            boat.AddComponent<Floating>().Configure(response, tilt);
        }

        // ------------------------------------------------------------------ Mist and fireflies

        static Texture2D SoftPuff() => AlphaTexture("SoftPuff", 128, (u, v) =>
        {
            float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
            float n = SceneLook.Fbm(u, v, 4, 3, 1307);
            return new Color(1f, 1f, 1f, Mathf.Clamp01((1f - d) * (1f - d) * (0.6f + 0.6f * n)));
        });

        static ParticleSystem Particles(string name, Vector3 at, Vector3 box, Material mat)
        {
            var go = new GameObject(name);
            go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = box;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        /// <summary>Low banks of mist drifting over the swamp, and fireflies winking among the dead trees.</summary>
        static void SwampAir(Vector3 centre, Vector2 size)
        {
            var mist = Particles("Swamp Mist", centre + Vector3.up * 1.2f, new Vector3(size.x, 1.5f, size.y),
                TransparentMat("SwampMist", "Universal Render Pipeline/Particles/Unlit", new Color(0.72f, 0.78f, 0.72f, 0.16f), SoftPuff()));
            var main = mist.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(18f, 28f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(9f, 16f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = 260;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = mist.emission;
            emission.rateOverTime = 10f;
            var col = mist.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var rot = mist.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
            mist.Play();

            var flies = Particles("Fireflies", centre + Vector3.up * 1.8f, new Vector3(size.x, 2.5f, size.y),
                TransparentMat("Firefly", "Universal Render Pipeline/Particles/Unlit", new Color(1f, 0.9f, 0.4f, 1f), SoftPuff(), additive: true));
            var fm = flies.main;
            fm.loop = true;
            fm.prewarm = true;
            fm.startLifetime = new ParticleSystem.MinMaxCurve(4f, 8f);
            fm.startSpeed = 0f;
            fm.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.22f);
            fm.maxParticles = 220;
            fm.simulationSpace = ParticleSystemSimulationSpace.World;
            var fe = flies.emission;
            fe.rateOverTime = 30f;
            var noise = flies.noise;
            noise.enabled = true;
            noise.strength = 0.6f;
            noise.frequency = 0.3f;
            var fc = flies.colorOverLifetime;
            fc.enabled = true;
            var fg = new Gradient();
            fg.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.2f, 0.4f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            fc.color = fg;
            flies.Play();
        }

        // ------------------------------------------------------------------ Sound

        static void Ambience(AmbientSynth.Profile profile, float volume)
        {
            var go = new GameObject("Ambience");
            go.AddComponent<AudioSource>();
            go.AddComponent<AmbientSynth>().Configure(profile, volume);
        }
    }
}
