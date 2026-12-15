using System.Collections.Generic;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Draws the aura the way Hunter x Hunter does: pale, translucent and smoke-like, with crisp flowing edges — not
    /// fire. A thin shroud on a copy of the character's skinned meshes (Ten's outline); an envelope of soft puffs
    /// emitted from the body's real animated surface (a Shuriken system per skinned mesh, so it follows every pose);
    /// and, for Ren, tendrils — ribbon trails that sweep up and out from the body. Ten is a thin layer close to the
    /// skin; Ren a big spiky envelope with tendrils that grows with Max Output and Ren mastery
    /// (<see cref="AuraController.RenPresence"/>); Ken a big, even, wavy envelope; Gyo shows at the eyes; Zetsu shows
    /// nothing; a broken Ren sputters in red. The aura's colour only tints it (a green aura reads pale mint); bright,
    /// saturated energy is kept for what's concentrated — Ko and Jajanken at the fist.
    /// </summary>
    public class AuraVisual : MonoBehaviour
    {
        struct Look
        {
            // Shell
            public float alpha, intensity, thickness, flameHeight, rise, turbulence;
            // Flames streaming off the body
            public float rate, speed, size, life, streakRate;
            // The envelope from the skinned surface, embers, and the world's reaction
            public float surfaceRate, surfaceSize, surfaceOut, moteRate, light, ground;
            // How opaque the envelope's smoke is, and Ren's tendrils
            public float smokeAlpha, tendrilRate, tendrilSpeed, tendrilLife, tendrilWidth;
            // The aura's body: the big flame-shaped mass behind the hunter (metres, and how wild its tongues are)
            public float bodyAlpha, bodyHeight, bodyWidth, bodyWild;

            public static Look Lerp(Look a, Look b, float t) => new Look
            {
                alpha = Mathf.Lerp(a.alpha, b.alpha, t),
                intensity = Mathf.Lerp(a.intensity, b.intensity, t),
                thickness = Mathf.Lerp(a.thickness, b.thickness, t),
                flameHeight = Mathf.Lerp(a.flameHeight, b.flameHeight, t),
                rise = Mathf.Lerp(a.rise, b.rise, t),
                turbulence = Mathf.Lerp(a.turbulence, b.turbulence, t),
                rate = Mathf.Lerp(a.rate, b.rate, t),
                speed = Mathf.Lerp(a.speed, b.speed, t),
                size = Mathf.Lerp(a.size, b.size, t),
                life = Mathf.Lerp(a.life, b.life, t),
                streakRate = Mathf.Lerp(a.streakRate, b.streakRate, t),
                surfaceRate = Mathf.Lerp(a.surfaceRate, b.surfaceRate, t),
                surfaceSize = Mathf.Lerp(a.surfaceSize, b.surfaceSize, t),
                surfaceOut = Mathf.Lerp(a.surfaceOut, b.surfaceOut, t),
                moteRate = Mathf.Lerp(a.moteRate, b.moteRate, t),
                light = Mathf.Lerp(a.light, b.light, t),
                ground = Mathf.Lerp(a.ground, b.ground, t),
                smokeAlpha = Mathf.Lerp(a.smokeAlpha, b.smokeAlpha, t),
                tendrilRate = Mathf.Lerp(a.tendrilRate, b.tendrilRate, t),
                tendrilSpeed = Mathf.Lerp(a.tendrilSpeed, b.tendrilSpeed, t),
                tendrilLife = Mathf.Lerp(a.tendrilLife, b.tendrilLife, t),
                tendrilWidth = Mathf.Lerp(a.tendrilWidth, b.tendrilWidth, t),
                bodyAlpha = Mathf.Lerp(a.bodyAlpha, b.bodyAlpha, t),
                bodyHeight = Mathf.Lerp(a.bodyHeight, b.bodyHeight, t),
                bodyWidth = Mathf.Lerp(a.bodyWidth, b.bodyWidth, t),
                bodyWild = Mathf.Lerp(a.bodyWild, b.bodyWild, t),
            };
        }

        // Pale and translucent (see the class summary): the shroud under the bloom threshold, the smoke see-through.
        static readonly Look Ten = new Look { alpha = 0.6f, intensity = 0.85f, thickness = 0.012f, flameHeight = 0.008f, rise = 0.4f, turbulence = 0.2f,
            surfaceRate = 55f, surfaceSize = 0.14f, surfaceOut = 0.04f, smokeAlpha = 0.22f, life = 0.6f, light = 0.25f, ground = 0.15f };
        static readonly Look Ren = new Look { alpha = 0.45f, intensity = 0.85f, thickness = 0.02f, flameHeight = 0.05f, rise = 1.4f, turbulence = 0.7f,
            surfaceRate = 200f, surfaceSize = 0.3f, surfaceOut = 0.4f, smokeAlpha = 0.15f, life = 0.75f,
            tendrilRate = 5f, tendrilSpeed = 1.3f, tendrilLife = 0.8f, tendrilWidth = 0.22f, light = 0.8f, ground = 0.5f };
        static readonly Look Ken = new Look { alpha = 0.7f, intensity = 0.9f, thickness = 0.035f, flameHeight = 0.02f, rise = 0.6f, turbulence = 0.35f,
            surfaceRate = 260f, surfaceSize = 0.4f, surfaceOut = 0.28f, smokeAlpha = 0.16f, life = 0.8f, light = 0.7f, ground = 0.5f };
        static readonly Look Broken = new Look { alpha = 0.9f, intensity = 1.1f, thickness = 0.02f, flameHeight = 0.08f, rise = 3f, turbulence = 1f,
            surfaceRate = 60f, surfaceSize = 0.2f, surfaceOut = 0.8f, smokeAlpha = 0.35f, life = 0.35f,
            tendrilRate = 6f, tendrilSpeed = 2.5f, tendrilLife = 0.4f, tendrilWidth = 0.08f, moteRate = 20f, light = 0.5f, ground = 0.2f };

        /// <summary>A stretch of the body that emits aura: from bone a to bone b (or a fixed tip above a), this thick.</summary>
        struct Segment
        {
            public Transform a, b;
            public Vector3 tip;
            public float radius;
            public float weight;
        }

        [SerializeField] float blendIn = 10f;
        [SerializeField] float blendOut = 5f;
        [Tooltip("Smaller skinned meshes (eyes, lashes, brows) get no aura shell: overlapping shells add up and blow out.")]
        [SerializeField] float minShellSize = 0.3f;
        [Tooltip("Denser meshes (inner hair layers) get no shell: skinning them twice costs too much for what shows.")]
        [SerializeField] int maxShellVertices = 60000;

        IAuraSource aura;
        PlayerCombat combat;
        Transform hand;
        float fistDebt;
        readonly List<SkinnedMeshRenderer> shells = new List<SkinnedMeshRenderer>();
        readonly List<Segment> segments = new List<Segment>();
        float totalWeight;
        Transform head;
        Material shellMaterial;
        ParticleSystem flames, streaks, motes, tendrils;
        float tendrilDebt;
        Material puffMaterial, ribbonMaterial;
        /// <summary>The flame envelope: one system per skinned mesh, emitting from the mesh's animated surface.</summary>
        readonly List<(ParticleSystem system, float weight)> surfaces = new List<(ParticleSystem, float)>();
        float surfaceWeight, surfaceDebt, moteDebt;
        Material surfaceMaterial;
        Transform groundGlow;
        Mesh groundMesh;
        Transform auraBody;
        MeshRenderer auraBodyRenderer;
        Material auraBodyMaterial;
        Look current;
        AuraLook lastLook;
        bool lastRenActive;
        float flameDebt, streakDebt, eyeDebt, flash;
        bool ready;

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int ThicknessId = Shader.PropertyToID("_Thickness");
        static readonly int FlameHeightId = Shader.PropertyToID("_FlameHeight");
        static readonly int ScrollSpeedId = Shader.PropertyToID("_ScrollSpeed");
        static readonly int TurbulenceId = Shader.PropertyToID("_Turbulence");
        static readonly int FlashId = Shader.PropertyToID("_Flash");

        void Awake()
        {
            aura = GetComponent<IAuraSource>();
            combat = GetComponent<PlayerCombat>();
            if (combat != null)
            {
                combat.RockReleased += OnRockReleased;
                combat.BladeSwept += OnBladeSwept;
            }
        }

        void OnDestroy()
        {
            if (combat != null)
            {
                combat.RockReleased -= OnRockReleased;
                combat.BladeSwept -= OnBladeSwept;
            }
        }

        void Start()
        {
            var shellShader = Resources.Load<Shader>("Shaders/AuraShell");
            var particleShader = Resources.Load<Shader>("Shaders/AuraParticle");
            if (shellShader == null || particleShader == null)
            {
                Debug.LogWarning("AuraVisual: aura shaders not found in Resources/Shaders; the aura is shown by its light only.", this);
                enabled = false;
                return;
            }
            shellMaterial = new Material(shellShader);
            var particleMaterial = new Material(particleShader);
            // The body's aura: translucent smoke and ribbons (AuraWisp); the additive glow is kept for concentrated energy.
            var wisp = Resources.Load<Shader>("Shaders/AuraWisp");
            puffMaterial = new Material(wisp != null ? wisp : particleShader);
            ribbonMaterial = new Material(wisp != null ? wisp : particleShader);
            ribbonMaterial.SetFloat("_Mode", 1f);
            // Puffs merge into one soft envelope: no crisp edge or rim on each (that would read as bubbles).
            puffMaterial.SetFloat("_Edge", 0.6f);
            puffMaterial.SetFloat("_Rim", 0f);
            surfaceMaterial = puffMaterial;

            Bind(CurrentAnimator());

            flames = CreateSystem("AuraFlames", particleMaterial, false);
            streaks = CreateSystem("AuraStreaks", particleMaterial, true);
            motes = CreateMotes(particleMaterial);
            tendrils = CreateTendrils();
            CreateGlow(particleShader);
            CreateBody();
            ready = true;
        }

        /// <summary>The model whose body the aura flows from: the player's, or the rival model currently shown.</summary>
        Animator CurrentAnimator()
        {
            if (GetComponent<PlayerAnimator>() is PlayerAnimator pa) return pa.Animator;
            if (GetComponent<RivalModels>() is RivalModels rm && rm.Current != null) return rm.Current;
            return GetComponentInChildren<Animator>();
        }

        /// <summary>Moves the aura onto another model (a rival tier swapped its fighter).</summary>
        public void Rebind(Animator animator)
        {
            if (!ready) return; // Start binds whichever model is current
            foreach (var shell in shells)
                if (shell != null) Destroy(shell.gameObject);
            shells.Clear();
            foreach (var (system, _) in surfaces)
                if (system != null) Destroy(system.gameObject);
            surfaces.Clear();
            surfaceWeight = 0f;
            segments.Clear();
            totalWeight = 0f;
            head = hand = null;
            Bind(animator);
        }

        void Bind(Animator animator)
        {
            if (animator != null && animator.isHuman) BuildFromModel(animator);
            else AddSegment(transform, null, transform.position + Vector3.up * 1.6f, 0.3f); // capsule fallback
        }

        void BuildFromModel(Animator animator)
        {
            foreach (var source in animator.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (source.sharedMesh == null || source.sharedMesh.vertexCount > maxShellVertices
                    || source.localBounds.size.magnitude < minShellSize) continue;
                // Our own shrouds from the previous model are destroyed only at the end of the frame: skip them.
                if (source.sharedMaterial == shellMaterial || source.name.EndsWith(" (Aura)")) continue;
                var go = new GameObject(source.name + " (Aura)");
                go.transform.SetParent(source.transform.parent, false);
                go.transform.SetLocalPositionAndRotation(source.transform.localPosition, source.transform.localRotation);
                go.transform.localScale = source.transform.localScale;
                var shell = go.AddComponent<SkinnedMeshRenderer>();
                shell.sharedMesh = source.sharedMesh;
                shell.bones = source.bones;
                shell.rootBone = source.rootBone;
                var bounds = source.localBounds;
                bounds.Expand(1f); // flame tongues reach past the body
                shell.localBounds = bounds;
                var materials = new Material[source.sharedMesh.subMeshCount];
                for (int i = 0; i < materials.Length; i++) materials[i] = shellMaterial;
                shell.sharedMaterials = materials;
                shell.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                shell.receiveShadows = false;
                shell.enabled = false;
                shells.Add(shell);

                // The envelope: particles born on this mesh's real, animated surface.
                var surface = CreateSurfaceSystem(source);
                float weight = source.localBounds.size.sqrMagnitude; // bigger meshes (body, clothes) emit more
                // Hair is layered: emitting from every layer stacks flames over the head into a white blob.
                if (source.name.ToLowerInvariant().Contains("hair")) weight *= 0.35f;
                surfaces.Add((surface, weight));
                surfaceWeight += weight;
            }

            Transform B(HumanBodyBones bone) => animator.GetBoneTransform(bone);
            head = B(HumanBodyBones.Head);
            hand = B(HumanBodyBones.RightHand);
            Transform chest = B(HumanBodyBones.UpperChest) ?? B(HumanBodyBones.Chest);
            AddSegment(B(HumanBodyBones.Hips), B(HumanBodyBones.Spine), Vector3.zero, 0.13f);
            AddSegment(B(HumanBodyBones.Spine), chest, Vector3.zero, 0.14f);
            AddSegment(chest, B(HumanBodyBones.Neck), Vector3.zero, 0.15f);
            AddSegment(head, null, Vector3.up * 0.22f, 0.11f);
            foreach (var (upper, lower, end, radius) in new[]
                     {
                         (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, 0.05f),
                         (HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, 0.05f),
                         (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, 0.07f),
                         (HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, 0.07f),
                     })
            {
                AddSegment(B(upper), B(lower), Vector3.zero, radius);
                AddSegment(B(lower), B(end), Vector3.zero, radius * 0.85f);
            }
        }

        /// <param name="tip">Used when <paramref name="b"/> is null: an offset from a (world axes).</param>
        void AddSegment(Transform a, Transform b, Vector3 tip, float radius)
        {
            if (a == null) return;
            Vector3 end = b != null ? b.position : a.position + tip;
            float weight = (Vector3.Distance(a.position, end) + radius) * radius;
            segments.Add(new Segment { a = a, b = b, tip = tip, radius = radius, weight = weight });
            totalWeight += weight;
        }

        /// <summary>A flame system shaped by a skinned mesh: Unity samples the mesh's current pose for each emission.</summary>
        ParticleSystem CreateSurfaceSystem(SkinnedMeshRenderer source)
        {
            var go = new GameObject(source.name + " (Aura flames)");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World; // a moving body leaves its flames behind: they lean away
            main.maxParticles = 1500;
            main.startSpeed = 0.2f; // along the surface normal: out from the body (set per frame)
            main.gravityModifier = -0.35f; // heat rises (set per frame)
            var emission = ps.emission;
            emission.enabled = false; // emitted by script, at the look's rate
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.SkinnedMeshRenderer;
            shape.skinnedMeshRenderer = source;
            shape.meshShapeType = ParticleSystemMeshShapeType.Triangle; // even over the surface, not clumped at dense vertices
            shape.normalOffset = 0.015f;

            // Smoke puffs: born at the skin, swell as they drift out and up, and thin away — together a soft envelope.
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.45f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.85f)));
            var color = ps.colorOverLifetime;
            color.enabled = true;
            var ramp = new Gradient();
            ramp.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.75f, 0.55f), new GradientAlphaKey(0f, 1f) });
            color.color = ramp;
            // A calm, slow flow: the aura wavers, it doesn't crackle.
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.3f;
            noise.frequency = 0.7f;
            noise.scrollSpeed = 0.4f;
            noise.damping = true;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = surfaceMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.maxParticleSize = 1f;
            renderer.renderMode = ParticleSystemRenderMode.Billboard; // overlapping round puffs merge into one envelope
            ps.Play();
            return ps;
        }

        /// <summary>
        /// Ren's tendrils: a few particles leave the body and sweep up and out on a slow, curling flow; each draws a
        /// ribbon trail behind it (the particle itself is invisible), tapering at both ends.
        /// </summary>
        ParticleSystem CreateTendrils()
        {
            var go = new GameObject("AuraTendrils");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 300;
            main.startSpeed = 0f;
            main.startSize = 0.001f;
            main.gravityModifier = -0.15f;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 1.4f;   // big, slow, curling sweeps
            noise.frequency = 0.6f;
            noise.scrollSpeed = 0.35f;
            noise.damping = true;
            noise.quality = ParticleSystemNoiseQuality.High;
            var trails = ps.trails;
            trails.enabled = true;
            trails.mode = ParticleSystemTrailMode.PerParticle;
            trails.ratio = 1f;
            trails.lifetime = 0.55f;
            trails.minVertexDistance = 0.04f;
            trails.worldSpace = true;
            trails.dieWithParticles = true;
            trails.inheritParticleColor = true;
            trails.sizeAffectsWidth = false;
            trails.textureMode = ParticleSystemTrailTextureMode.Stretch;
            trails.widthOverTrail = new ParticleSystem.MinMaxCurve(0.16f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.35f)));
            var color = ps.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            color.color = fade;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = puffMaterial;
            renderer.trailMaterial = ribbonMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ps.Play();
            return ps;
        }

        /// <summary>Embers: small bright motes that drift up off the body and twinkle out.</summary>
        ParticleSystem CreateMotes(Material material)
        {
            var ps = CreateSystem("AuraMotes", material, false);
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            var main = ps.main;
            main.gravityModifier = -0.12f;
            var noise = ps.noise;
            noise.strength = 0.9f;
            noise.frequency = 0.8f;
            var color = ps.colorOverLifetime;
            var twinkle = new Gradient();
            twinkle.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0.4f, 0.35f), new GradientAlphaKey(0.9f, 0.55f),
                        new GradientAlphaKey(0.3f, 0.8f), new GradientAlphaKey(0f, 1f) });
            color.color = twinkle;
            return ps;
        }

        /// <summary>The aura's body: a quad (feet at its bottom edge) drawn with the AuraBody flame shader.</summary>
        void CreateBody()
        {
            var shader = Resources.Load<Shader>("Shaders/AuraBody");
            if (shader == null) return;
            var go = new GameObject("Aura Body");
            go.transform.SetParent(transform, false);
            var mesh = new Mesh { name = "Aura body" };
            mesh.vertices = new[] { new Vector3(-0.5f, 0, 0), new Vector3(0.5f, 0, 0), new Vector3(-0.5f, 1, 0), new Vector3(0.5f, 1, 0) };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            auraBodyRenderer = go.AddComponent<MeshRenderer>();
            auraBodyMaterial = new Material(shader);
            auraBodyMaterial.SetFloat("_Seed", Random.value * 50f);
            auraBodyRenderer.sharedMaterial = auraBodyMaterial;
            auraBodyRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            auraBodyRenderer.receiveShadows = false;
            auraBodyRenderer.enabled = false;
            auraBody = go.transform;
        }

        /// <summary>Stands the aura's body behind the hunter, facing the camera, at the look's size.</summary>
        void UpdateBody(Color color, AuraLook look)
        {
            if (auraBody == null) return;
            var cam = Camera.main;
            bool show = cam != null && current.bodyAlpha > 0.01f && current.bodyHeight > 0.2f;
            auraBodyRenderer.enabled = show;
            if (!show) return;
            Vector3 feet = transform.position;
            Vector3 away = feet - cam.transform.position;
            away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) away = transform.forward;
            away.Normalize();
            // Just behind the body (the hunter stands in front of it), sunk a little so it rises out of the ground.
            auraBody.SetPositionAndRotation(feet + away * (0.35f + 0.08f * current.bodyWidth) + Vector3.down * 0.25f, Quaternion.LookRotation(away, Vector3.up));
            auraBody.localScale = new Vector3(current.bodyWidth, current.bodyHeight, 1f);
            auraBodyMaterial.SetColor(ColorId, color);
            auraBodyMaterial.SetFloat(AlphaId, current.bodyAlpha + flash * 0.2f);
            auraBodyMaterial.SetFloat("_Rise", 0.6f + 0.5f * current.rise);
            auraBodyMaterial.SetFloat("_Wild", current.bodyWild);
            auraBodyMaterial.SetFloat("_Flicker", look == AuraLook.Broken ? 0.7f : 0f);
        }

        /// <summary>The world reacts: a soft pale pool on the ground under the feet (the light is AuraController's).</summary>
        void CreateGlow(Shader particleShader)
        {
            var ground = new GameObject("Aura Ground Glow");
            ground.transform.SetParent(transform, false);
            ground.transform.localPosition = Vector3.up * 0.03f;
            groundMesh = new Mesh { name = "Aura ground glow" };
            groundMesh.vertices = new[] { new Vector3(-1, 0, -1), new Vector3(1, 0, -1), new Vector3(-1, 0, 1), new Vector3(1, 0, 1) };
            groundMesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            groundMesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            groundMesh.colors = new[] { Color.clear, Color.clear, Color.clear, Color.clear };
            groundMesh.RecalculateBounds();
            ground.AddComponent<MeshFilter>().sharedMesh = groundMesh;
            var r = ground.AddComponent<MeshRenderer>();
            var m = new Material(particleShader);
            m.SetFloat("_CoreHeat", 0f);
            m.SetFloat("_Intensity", 1f);
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            groundGlow = ground.transform;
        }

        ParticleSystem CreateSystem(string systemName, Material material, bool stretched)
        {
            var go = new GameObject(systemName);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World; // flames trail behind a moving body
            main.maxParticles = 2000;
            main.startSpeed = 0f;
            main.gravityModifier = stretched ? -0.3f : -0.25f; // aura rises
            var emission = ps.emission;
            emission.enabled = false; // emitted from the body by script
            var shape = ps.shape;
            shape.enabled = false;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.5f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0f)));
            var color = ps.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
            color.color = fade;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = stretched ? 0.4f : 0.7f;
            noise.frequency = 1.4f;
            noise.scrollSpeed = 0.8f;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.maxParticleSize = 1f;
            // Stretched along their motion, rising particles read as tongues of flame rather than glowing orbs.
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = stretched ? 0.15f : 0.12f;
            renderer.lengthScale = stretched ? 1.6f : 1.3f;
            ps.Play();
            return ps;
        }

        void LateUpdate() => Tick(Time.deltaTime);

        /// <summary>One frame of the aura (LateUpdate; tools can step it by hand while frames are frozen).</summary>
        public void Tick(float dt)
        {
            if (!ready) return;
            AuraLook look = aura.Look;
            float presence = aura.RenPresence;

            // Raising Ren erupts; a broken Ren bursts apart.
            if (aura.RenActive && !lastRenActive) Erupt(presence);
            if (look == AuraLook.Broken && lastLook != AuraLook.Broken) Shatter();
            lastRenActive = aura.RenActive;
            lastLook = look;

            Look target = TargetLook(look, presence, aura.LookStrength);
            float blend = 1f - Mathf.Exp(-(target.alpha > current.alpha ? blendIn : blendOut) * dt);
            current = Look.Lerp(current, target, blend);
            flash = Mathf.MoveTowards(flash, 0f, dt * 3f);

            Color color = aura.LookColor;
            bool visible = current.alpha > 0.01f || flash > 0f;
            foreach (var shell in shells) shell.enabled = visible;
            if (!visible && auraBodyRenderer != null) auraBodyRenderer.enabled = false;
            if (visible)
            {
                // A broken Ren sputters: the shell flickers as it dies.
                float sputter = look == AuraLook.Broken ? (Random.value < 0.5f ? 0.3f : 1f) : 1f;
                shellMaterial.SetColor(ColorId, Color.Lerp(Color.white, color, look == AuraLook.Broken ? 0.75f : 0.4f));
                shellMaterial.SetFloat(AlphaId, Mathf.Clamp01(current.alpha * sputter + flash * 0.6f));
                shellMaterial.SetFloat(IntensityId, current.intensity);
                shellMaterial.SetFloat(ThicknessId, current.thickness + flash * 0.03f);
                shellMaterial.SetFloat(FlameHeightId, current.flameHeight);
                shellMaterial.SetFloat(ScrollSpeedId, current.rise);
                shellMaterial.SetFloat(TurbulenceId, current.turbulence);
                shellMaterial.SetFloat(FlashId, flash);
            }

            Color hot = Color.Lerp(color, Color.white, 0.2f);
            hot.a = 0.55f;
            // The body's aura is pale: its colour only tints it. A broken Ren keeps more of its red.
            Color pale = Color.Lerp(Color.white, color, look == AuraLook.Broken ? 0.75f : 0.35f);
            EmitSurface(dt, pale);
            EmitTendrils(dt, pale);
            // The crown: fewer, thicker tongues rising off the shoulders and head.
            EmitOverTime(flames, ref flameDebt, current.rate, dt, current.speed, current.size, current.life, hot, 0.25f);
            EmitOverTime(streaks, ref streakDebt, current.streakRate, dt, current.speed * 1.6f, current.size * 0.6f, current.life * 0.8f, hot, 0.1f);
            EmitMotes(dt, color);
            UpdateGlow(pale, look);
            // The body takes the aura's real colour, saturated (a broken Ren keeps its red).
            UpdateBody(color, look);
            if (look == AuraLook.Gyo) EmitEyes(dt, color);
            if (combat != null && combat.IsChargingRock) EmitFist(dt, combat.RockCharge, color);
        }

        void EmitSurface(float dt, Color color)
        {
            if (surfaces.Count == 0 || surfaceWeight <= 0f) return;
            surfaceDebt += current.surfaceRate * dt;
            int total = (int)surfaceDebt;
            surfaceDebt -= total;
            if (total <= 0) return;
            // The aura's own colour, a touch brighter: saturated, not washed toward white.
            var p = new ParticleSystem.EmitParams
            {
                startColor = new Color(color.r, color.g, color.b, current.smokeAlpha), // see-through: overlapping puffs build the envelope
                applyShapeToPosition = true, // keep the mesh's surface as the birthplace
            };
            foreach (var (system, weight) in surfaces)
            {
                if (system == null) continue;
                int count = Mathf.RoundToInt(total * weight / surfaceWeight + Random.value - 0.5f);
                if (count <= 0) continue;
                var main = system.main;
                main.startSpeed = new ParticleSystem.MinMaxCurve(current.surfaceOut * 0.5f, current.surfaceOut * 1.5f);
                main.gravityModifier = -0.1f * current.rise - 0.05f; // a calm Ten barely lifts; Ren pours upward
                for (int i = 0; i < count; i++)
                {
                    p.startSize = current.surfaceSize * Random.Range(0.6f, 1.4f);
                    p.startLifetime = current.life * Random.Range(0.6f, 1.25f);
                    system.Emit(p, 1);
                }
            }
        }

        void EmitTendrils(float dt, Color color)
        {
            tendrilDebt += current.tendrilRate * dt;
            int count = (int)tendrilDebt;
            tendrilDebt -= count;
            var trails = tendrils.trails;
            trails.lifetime = Mathf.Max(0.2f, current.tendrilLife * 0.6f);
            trails.widthOverTrailMultiplier = Mathf.Max(0.01f, current.tendrilWidth);
            if (count <= 0 || segments.Count == 0) return;
            var p = new ParticleSystem.EmitParams { startColor = new Color(color.r, color.g, color.b, 0.55f), startSize = 0.001f };
            for (int i = 0; i < count; i++)
            {
                SamplePoint(out Vector3 position, out Vector3 normal);
                normal.y = Mathf.Abs(normal.y) * 0.5f; // out to the sides and up, never down into the ground
                p.position = position;
                // Out to the sides more than up: tendrils sweep away from the body and curl, as in the anime.
                p.velocity = (normal.normalized * 1.4f + Vector3.up * Random.Range(0.5f, 0.9f)) * current.tendrilSpeed;
                p.startLifetime = current.tendrilLife * Random.Range(0.75f, 1.2f);
                tendrils.Emit(p, 1);
            }
        }

        void EmitMotes(float dt, Color color)
        {
            moteDebt += current.moteRate * dt;
            int count = (int)moteDebt;
            moteDebt -= count;
            if (count <= 0 || segments.Count == 0) return;
            var p = new ParticleSystem.EmitParams { startColor = Color.Lerp(color, Color.white, 0.55f) };
            for (int i = 0; i < count; i++)
            {
                SamplePoint(out Vector3 position, out Vector3 normal);
                p.position = position + normal * 0.06f;
                p.velocity = Vector3.up * Random.Range(0.4f, 1.1f) + normal * Random.Range(0.1f, 0.5f);
                p.startSize = Random.Range(0.025f, 0.06f); // at least ~4 px from the gameplay camera
                p.startLifetime = Random.Range(0.6f, 1.3f);
                motes.Emit(p, 1);
            }
        }

        void UpdateGlow(Color color, AuraLook look)
        {
            if (groundGlow == null) return;
            float g = Mathf.Clamp01(current.ground * current.alpha + flash * 0.8f);
            float radius = 0.9f + 0.6f * current.ground + 0.6f * flash;
            groundGlow.localScale = new Vector3(radius, 1f, radius);
            var c = color * (0.45f * g);
            c.a = 1f;
            var colors = groundMesh.colors;
            if (colors[0] != c)
            {
                colors[0] = colors[1] = colors[2] = colors[3] = c;
                groundMesh.colors = colors;
            }
            // Pin the pool to the ground under the feet, flat, whatever the body does.
            groundGlow.rotation = Quaternion.identity;
            groundGlow.position = new Vector3(transform.position.x, transform.position.y + 0.03f, transform.position.z);
        }

        static Look TargetLook(AuraLook look, float presence, float strength)
        {
            Look l;
            switch (look)
            {
                case AuraLook.Ten:
                    // Ten stays close to the skin, but a strong hunter's shroud is visibly deeper and denser.
                    l = Ten;
                    l.thickness *= Mathf.Min(0.75f + 0.25f * presence, 2.2f);
                    l.surfaceSize *= Mathf.Min(0.8f + 0.2f * presence, 1.6f);
                    l.surfaceOut *= Mathf.Min(0.7f + 0.3f * presence, 1.8f);
                    l.surfaceRate *= Mathf.Min(0.8f + 0.2f * presence, 2.2f);
                    // A calm glow standing close around the body.
                    l.bodyAlpha = 0.3f;
                    l.bodyHeight = 2.05f + 0.12f * presence;
                    l.bodyWidth = 0.95f + 0.15f * presence;
                    l.bodyWild = 0.1f;
                    l.light *= 0.7f + 0.3f * presence;
                    l.ground *= 0.7f + 0.3f * presence;
                    break;
                case AuraLook.Broken:
                    l = Broken;
                    l.bodyAlpha = 0.55f;
                    l.bodyHeight = 2.4f;
                    l.bodyWidth = 1.3f;
                    l.bodyWild = 1f;
                    break;
                case AuraLook.Ken:
                    // Ken: wider and denser with power, but always even — no tendrils.
                    l = Ken;
                    l.thickness *= Mathf.Min(0.7f + 0.3f * presence, 2.5f);
                    l.surfaceSize *= Mathf.Min(0.7f + 0.25f * presence, 1.8f);
                    l.surfaceOut *= Mathf.Min(0.6f + 0.3f * presence, 2f);
                    l.surfaceRate *= Mathf.Min(0.7f + 0.3f * presence, 2.5f);
                    l.light *= 0.7f + 0.3f * presence;
                    l.ground *= 0.7f + 0.3f * presence;
                    // A broad, dense, even mass: Ken's tongues barely move.
                    l.bodyAlpha = 0.7f;
                    l.bodyHeight = 2.1f + 0.4f * presence;
                    l.bodyWidth = 1.2f + 0.55f * presence;
                    l.bodyWild = 0.3f;
                    break;
                case AuraLook.Ren:
                    // Ren: the envelope grows almost in step with presence (power × output): a beginner's is a
                    // hand's width, a master's at full output towers over them; the tendrils multiply and reach.
                    l = Ren;
                    l.thickness *= Mathf.Min(0.7f + 0.3f * presence, 2.5f);
                    l.flameHeight *= presence;
                    l.surfaceSize *= Mathf.Min(0.7f + 0.25f * presence, 1.8f);
                    l.surfaceOut *= Mathf.Min(0.6f + 0.3f * presence, 2f);
                    l.surfaceRate *= Mathf.Min(0.7f + 0.3f * presence, 2.5f);
                    l.tendrilRate *= Mathf.Min(0.6f + 0.3f * presence, 2.5f);
                    l.tendrilSpeed *= Mathf.Min(0.8f + 0.2f * presence, 1.8f);
                    l.tendrilWidth *= Mathf.Min(0.7f + 0.3f * presence, 1.8f);
                    // The aura itself: a towering flame mass, roughly in step with presence (power x output).
                    l.bodyAlpha = 0.8f;
                    l.bodyHeight = 2.2f + 0.5f * presence;
                    l.bodyWidth = 1.1f + 0.48f * presence;
                    l.bodyWild = Mathf.Clamp01(0.65f + 0.05f * presence);
                    l.light *= 0.7f + 0.3f * presence;
                    l.ground *= 0.7f + 0.3f * presence;
                    break;
                default: return default; // None (Zetsu) and Gyo: no body aura
            }
            // A big aura spreads its smoke thinner, so the hunter stays readable inside it.
            if (presence > 1f) l.smokeAlpha /= 0.55f + 0.45f * Mathf.Sqrt(presence);
            l.alpha *= strength;
            l.bodyAlpha *= strength;
            l.surfaceRate *= strength;
            l.tendrilRate *= strength;
            l.moteRate *= strength;
            return l;
        }

        void EmitOverTime(ParticleSystem ps, ref float debt, float rate, float dt, float speed, float size, float life, Color color, float outward)
        {
            debt += rate * dt;
            int count = (int)debt;
            debt -= count;
            if (count > 0) EmitFromBody(ps, count, speed, size, life, color, outward);
        }

        void EmitFromBody(ParticleSystem ps, int count, float speed, float size, float life, Color color, float outward)
        {
            if (segments.Count == 0) return;
            var p = new ParticleSystem.EmitParams { startColor = color };
            for (int i = 0; i < count; i++)
            {
                SamplePoint(out Vector3 position, out Vector3 normal);
                p.position = position;
                p.velocity = Vector3.up * (speed * Random.Range(0.6f, 1.2f)) + normal * (outward * Random.Range(0.5f, 1f));
                p.startSize = size * Random.Range(0.7f, 1.3f);
                p.startLifetime = life * Random.Range(0.7f, 1.2f);
                ps.Emit(p, 1);
            }
        }

        void SamplePoint(out Vector3 position, out Vector3 normal)
        {
            float pick = Random.value * totalWeight;
            var s = segments[segments.Count - 1];
            foreach (var candidate in segments)
            {
                if (pick < candidate.weight) { s = candidate; break; }
                pick -= candidate.weight;
            }
            Vector3 end = s.b != null ? s.b.position : s.a.position + s.tip;
            normal = Random.onUnitSphere;
            position = Vector3.Lerp(s.a.position, end, Random.value) + normal * s.radius;
        }

        /// <summary>Raising Ren: the aura bursts outward from the body and rolls out along the ground.</summary>
        void Erupt(float presence)
        {
            flash = 1f;
            Color hot = Color.Lerp(aura.LookColor, Color.white, 0.35f);
            EmitFromBody(flames, Mathf.RoundToInt(35 * presence), 0.8f, 0.14f * (0.6f + 0.4f * presence), 0.4f, hot, 3f * presence);
            var p = new ParticleSystem.EmitParams { startColor = hot };
            int ring = Mathf.RoundToInt(28 * presence);
            for (int i = 0; i < ring; i++)
            {
                float angle = i * Mathf.PI * 2f / ring;
                var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                p.position = transform.position + dir * 0.3f + Vector3.up * 0.05f;
                p.velocity = dir * (4f * presence);
                p.startSize = 0.25f;
                p.startLifetime = 0.4f;
                streaks.Emit(p, 1);
            }
            if (combat != null) HitFeedback.Shake(0.08f * Mathf.Min(presence, 4.5f)); // only the player's own Ren shakes the camera
        }

        /// <summary>A broken Ren: red aura scatters off the body.</summary>
        void Shatter() => EmitFromBody(streaks, 40, 0.5f, 0.1f, 0.35f, aura.LookColor, 3.5f);

        Vector3 FistPosition => hand != null ? hand.position : transform.position + transform.forward * 0.5f + Vector3.up * 1.1f;

        /// <summary>Jajanken: aura pours into the fist, a swelling, white-hot knot as the chant nears its end.</summary>
        void EmitFist(float dt, float charge, Color color)
        {
            fistDebt += (40f + 260f * charge) * dt;
            int count = (int)fistDebt;
            fistDebt -= count;
            var p = new ParticleSystem.EmitParams { startColor = Color.Lerp(color, Color.white, 0.25f + 0.5f * charge) };
            Vector3 fist = FistPosition;
            for (int i = 0; i < count; i++)
            {
                // Spawn around the fist and drift inward and up, so the aura reads as being drawn in.
                Vector3 offset = Random.onUnitSphere * (0.12f + 0.25f * charge);
                p.position = fist + offset;
                p.velocity = -offset * 2.5f + Vector3.up * 0.3f;
                p.startSize = 0.05f + 0.18f * charge;
                p.startLifetime = 0.3f;
                flames.Emit(p, 1);
            }
        }

        /// <summary>Rock is thrown: the gathered aura bursts from the fist.</summary>
        void OnRockReleased(float charge)
        {
            if (!ready) return;
            flash = Mathf.Max(flash, charge);
            var p = new ParticleSystem.EmitParams { startColor = Color.Lerp(aura.LookColor, Color.white, 0.4f) };
            Vector3 fist = FistPosition;
            int count = Mathf.RoundToInt(30 + 70 * charge);
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = (transform.forward + Random.insideUnitSphere * 0.8f).normalized;
                p.position = fist;
                p.velocity = dir * (2f + 5f * charge);
                p.startSize = 0.08f + 0.2f * charge;
                p.startLifetime = 0.35f;
                streaks.Emit(p, 1);
            }
        }

        /// <summary>Scissors: a crescent of aura sweeps across the front, the blade's reach made visible.</summary>
        void OnBladeSwept(float charge)
        {
            if (!ready) return;
            var p = new ParticleSystem.EmitParams { startColor = Color.Lerp(aura.LookColor, Color.white, 0.5f) };
            Vector3 center = transform.position + Vector3.up * 1.0f;
            const int count = 70;
            for (int i = 0; i < count; i++)
            {
                float t = i / (count - 1f);
                float angle = Mathf.Lerp(-80f, 80f, t) * Mathf.Deg2Rad;
                Vector3 dir = transform.rotation * new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                Vector3 tangent = transform.rotation * new Vector3(Mathf.Cos(angle), 0f, -Mathf.Sin(angle));
                float reach = Random.Range(1.2f, 3.6f);
                p.position = center + dir * reach + Vector3.up * Random.Range(-0.2f, 0.25f);
                p.velocity = tangent * (6f + 4f * charge) + dir * 1.5f;
                p.startSize = 0.07f + 0.08f * charge;
                p.startLifetime = Random.Range(0.18f, 0.3f);
                streaks.Emit(p, 1);
            }
        }

        /// <summary>Gyo: aura gathers in the eyes.</summary>
        void EmitEyes(float dt, Color color)
        {
            if (head == null) return;
            eyeDebt += 30f * dt;
            int count = (int)eyeDebt;
            eyeDebt -= count;
            var p = new ParticleSystem.EmitParams { startColor = Color.Lerp(color, Color.white, 0.4f) };
            for (int i = 0; i < count; i++)
            {
                float side = Random.value < 0.5f ? -1f : 1f;
                p.position = head.position + transform.forward * 0.09f + Vector3.up * 0.06f + transform.right * (0.035f * side);
                p.velocity = Vector3.up * 0.15f + transform.forward * 0.05f;
                p.startSize = 0.05f;
                p.startLifetime = 0.35f;
                flames.Emit(p, 1);
            }
        }
    }
}
