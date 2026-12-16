using System.Collections.Generic;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// The visual effects a Hatsu can paint with (nen.effect, nen.title, nen.tint): particle effects of many kinds,
    /// shockwave rings, lightning, flashes of light and trails in the world, and on screen an ability title card and
    /// a full-screen colour wash. Every effect cleans itself up; there's a cap on how many run at once.
    /// </summary>
    public class HatsuFx : MonoBehaviour
    {
        public const int MaxLive = 32;

        public enum Kind { Burst, Fountain, Spiral, Pillar, Rain, Vortex, Smoke, Sparkle, Ring, Lightning, Light, Trail, Line, Wave }

        public static readonly Dictionary<string, Kind> Kinds = new Dictionary<string, Kind>
        {
            ["burst"] = Kind.Burst, ["explosion"] = Kind.Burst, ["fountain"] = Kind.Fountain, ["spiral"] = Kind.Spiral,
            ["pillar"] = Kind.Pillar, ["rain"] = Kind.Rain, ["vortex"] = Kind.Vortex, ["swirl"] = Kind.Vortex,
            ["smoke"] = Kind.Smoke, ["sparkle"] = Kind.Sparkle, ["ring"] = Kind.Ring, ["shockwave"] = Kind.Ring,
            ["lightning"] = Kind.Lightning, ["light"] = Kind.Light, ["trail"] = Kind.Trail, ["line"] = Kind.Line,
            ["wave"] = Kind.Wave,
        };

        /// <summary>Everything an effect can be told. Unset numbers keep each kind's own defaults (negative = unset).</summary>
        public struct Spec
        {
            public Kind kind;
            public Vector3 at, to;
            public bool hasTo;
            public Transform follow;
            public Color color, color2;
            public float size, seconds, speed, gravity, spread, glow;
            public int count;
            /// <summary>"dot" (soft round), "spark" (stretched along its flight), "square", "streak" (long thin).</summary>
            public string particle;
        }

        static HatsuFx instance;
        static Material particleMaterial, lineMaterial;
        static Texture2D white;
        int live;

        static HatsuFx Instance
        {
            get
            {
                if (instance != null) return instance;
                var go = new GameObject("Hatsu Fx");
                instance = go.AddComponent<HatsuFx>();
                return instance;
            }
        }

        public static bool Busy => instance != null && instance.live >= MaxLive;

        // ------------------------------------------------------------------ World effects

        public static bool Play(Spec s)
        {
            if (!Application.isPlaying) return false;
            var self = Instance;
            if (self.live >= MaxLive) return false;
            s.size = s.size > 0f ? Mathf.Clamp(s.size, 0.05f, 15f) : 1f;
            s.seconds = Mathf.Clamp(s.seconds > 0f ? s.seconds : DefaultSeconds(s.kind), 0.05f, 12f);
            s.count = Mathf.Clamp(s.count > 0 ? s.count : DefaultCount(s.kind), 1, 400);
            if (s.color2.a <= 0f) s.color2 = s.color;
            switch (s.kind)
            {
                case Kind.Ring: self.Ring(s); break;
                case Kind.Lightning: self.Lightning(s); break;
                case Kind.Light: self.Flash(s); break;
                case Kind.Trail: self.Trail(s); break;
                case Kind.Line: self.Line(s); break;
                default: self.Particles(s); break;
            }
            return true;
        }

        static float DefaultSeconds(Kind k) => k switch
        {
            Kind.Burst => 0.6f, Kind.Fountain => 1.2f, Kind.Spiral => 1.5f, Kind.Pillar => 1.4f, Kind.Rain => 2f,
            Kind.Vortex => 1.6f, Kind.Smoke => 2.5f, Kind.Sparkle => 1.5f, Kind.Ring => 0.6f, Kind.Lightning => 0.35f,
            Kind.Light => 0.5f, Kind.Trail => 2f, Kind.Line => 0.4f, Kind.Wave => 0.8f, _ => 1f,
        };

        static int DefaultCount(Kind k) => k switch
        {
            Kind.Burst => 40, Kind.Fountain => 60, Kind.Spiral => 80, Kind.Pillar => 90, Kind.Rain => 120, Kind.Vortex => 90,
            Kind.Smoke => 18, Kind.Sparkle => 30, Kind.Wave => 70, _ => 30,
        };

        void Particles(Spec s)
        {
            var go = new GameObject("Hatsu effect " + s.kind);
            go.transform.position = s.at;
            if (s.follow != null) go.transform.SetParent(s.follow, true);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 600;
            main.duration = s.seconds;
            main.startColor = new ParticleSystem.MinMaxGradient(s.color, s.color2);
            float speed = s.speed > 0f ? s.speed : 1f;
            float size = s.size;
            var emission = ps.emission;
            var shape = ps.shape;
            shape.enabled = true;
            var velocity = ps.velocityOverLifetime;
            float life = 0.8f;
            bool overTime = true;

            switch (s.kind)
            {
                case Kind.Burst:
                    overTime = false;
                    shape.shapeType = ParticleSystemShapeType.Sphere;
                    shape.radius = 0.1f * size;
                    main.startSpeed = new ParticleSystem.MinMaxCurve(3f * speed * size, 8f * speed * size);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.06f * size, 0.18f * size);
                    life = 0.5f;
                    break;
                case Kind.Fountain:
                    shape.shapeType = ParticleSystemShapeType.Cone;
                    shape.angle = s.spread > 0f ? Mathf.Clamp(s.spread, 0f, 89f) : 18f;
                    shape.radius = 0.15f * size;
                    main.startSpeed = new ParticleSystem.MinMaxCurve(4f * speed * size, 7f * speed * size);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.06f * size, 0.15f * size);
                    main.gravityModifier = s.gravity != 0f ? s.gravity : 1f;
                    go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
                    life = 1.1f;
                    break;
                case Kind.Spiral:
                    shape.shapeType = ParticleSystemShapeType.Circle;
                    shape.radius = 0.8f * size;
                    shape.radiusThickness = 0f;
                    shape.arcMode = ParticleSystemShapeMultiModeValue.Loop;
                    shape.arcSpeed = 1.5f * speed;
                    go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
                    main.startSpeed = 0f;
                    main.startSize = new ParticleSystem.MinMaxCurve(0.08f * size, 0.16f * size);
                    velocity.enabled = true;
                    velocity.space = ParticleSystemSimulationSpace.Local;
                    velocity.orbitalZ = new ParticleSystem.MinMaxCurve(3f * speed);
                    velocity.z = new ParticleSystem.MinMaxCurve(2.2f * speed * size);
                    life = 1.2f;
                    break;
                case Kind.Pillar:
                    shape.shapeType = ParticleSystemShapeType.Circle;
                    shape.radius = 0.6f * size;
                    go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(4f * speed * size, 9f * speed * size);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.1f * size, 0.3f * size);
                    shape.randomDirectionAmount = 0f;
                    life = 0.7f;
                    break;
                case Kind.Rain:
                    shape.shapeType = ParticleSystemShapeType.Circle;
                    shape.radius = 2.5f * size;
                    go.transform.position = s.at + Vector3.up * 7f;
                    go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(9f * speed, 13f * speed);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.05f * size, 0.12f * size);
                    life = 0.75f / Mathf.Max(0.3f, speed);
                    if (string.IsNullOrEmpty(s.particle)) s.particle = "streak";
                    break;
                case Kind.Vortex:
                    shape.shapeType = ParticleSystemShapeType.Circle;
                    shape.radius = 2.5f * size;
                    shape.radiusThickness = 0.2f;
                    go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
                    main.startSpeed = 0f;
                    main.startSize = new ParticleSystem.MinMaxCurve(0.08f * size, 0.18f * size);
                    velocity.enabled = true;
                    velocity.space = ParticleSystemSimulationSpace.Local;
                    velocity.orbitalZ = new ParticleSystem.MinMaxCurve(4f * speed);
                    velocity.radial = new ParticleSystem.MinMaxCurve(-2.2f * speed * size);
                    velocity.z = new ParticleSystem.MinMaxCurve(0.6f * speed);
                    life = 1.1f;
                    break;
                case Kind.Smoke:
                    shape.shapeType = ParticleSystemShapeType.Sphere;
                    shape.radius = 0.5f * size;
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f * speed, 1f * speed);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.8f * size, 1.6f * size);
                    main.gravityModifier = s.gravity != 0f ? s.gravity : -0.05f;
                    main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                    life = 2f;
                    break;
                case Kind.Sparkle:
                    shape.shapeType = ParticleSystemShapeType.Sphere;
                    shape.radius = 1.2f * size;
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.3f * speed);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.04f * size, 0.12f * size);
                    life = 0.6f;
                    break;
                case Kind.Wave:
                    // A wall of particles sweeping forward from the point toward "to" (or ahead).
                    overTime = false;
                    shape.shapeType = ParticleSystemShapeType.SingleSidedEdge;
                    shape.radius = 1.5f * size;
                    Vector3 dir = s.hasTo ? s.to - s.at : Vector3.forward;
                    dir.y = 0f;
                    if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
                    go.transform.rotation = Quaternion.LookRotation(dir.normalized) * Quaternion.Euler(0f, 0f, 0f);
                    main.startSpeed = 0f;
                    velocity.enabled = true;
                    velocity.space = ParticleSystemSimulationSpace.Local;
                    velocity.z = new ParticleSystem.MinMaxCurve(9f * speed, 11f * speed);
                    velocity.y = new ParticleSystem.MinMaxCurve(0f, 2.5f * speed);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.12f * size, 0.3f * size);
                    life = Mathf.Clamp(s.seconds, 0.3f, 2f);
                    break;
            }
            if (s.gravity != 0f && s.kind != Kind.Fountain && s.kind != Kind.Smoke) main.gravityModifier = s.gravity;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life * 1.2f);

            if (overTime)
            {
                emission.rateOverTime = s.count / Mathf.Max(0.1f, s.seconds);
                emission.enabled = true;
            }
            else
            {
                emission.enabled = true;
                emission.rateOverTime = 0f;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)s.count) });
            }

            // Fade and shrink over life; colour runs from color to color2.
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            if (s.color2 != s.color)
            {
                var c2 = new Gradient();
                c2.SetKeys(new[] { new GradientColorKey(s.color, 0f), new GradientColorKey(s.color2, 1f) },
                           new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
                col.color = c2;
                main.startColor = Color.white;
            }
            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, s.kind == Kind.Smoke
                ? AnimationCurve.Linear(0f, 0.6f, 1f, 1.4f)
                : new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.1f)));
            if (s.kind == Kind.Sparkle || s.kind == Kind.Spiral || s.kind == Kind.Vortex)
            {
                var noise = ps.noise;
                noise.enabled = true;
                noise.strength = 0.4f;
                noise.frequency = 1.5f;
            }

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = ParticleMaterial(s.glow);
            switch ((s.particle ?? "").ToLowerInvariant())
            {
                case "spark":
                    renderer.renderMode = ParticleSystemRenderMode.Stretch;
                    renderer.velocityScale = 0.06f;
                    renderer.lengthScale = 1.5f;
                    break;
                case "streak":
                    renderer.renderMode = ParticleSystemRenderMode.Stretch;
                    renderer.velocityScale = 0.12f;
                    renderer.lengthScale = 3f;
                    break;
                default:
                    renderer.renderMode = ParticleSystemRenderMode.Billboard;
                    break;
            }
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ps.Play();
            Track(go, s.seconds + life * 1.3f + 0.1f);
        }

        void Ring(Spec s)
        {
            var go = new GameObject("Hatsu ring");
            go.transform.position = s.at + Vector3.up * 0.08f;
            var lr = NewLine(go, s.color, 0.25f * Mathf.Sqrt(s.size));
            lr.loop = true;
            lr.positionCount = 48;
            var ring = go.AddComponent<RingGrow>();
            ring.line = lr;
            ring.radius = 4f * s.size;
            ring.seconds = s.seconds;
            ring.color = s.color;
            ring.color2 = s.color2;
            ring.width = lr.widthMultiplier;
            Track(go, s.seconds + 0.05f);
        }

        void Lightning(Spec s)
        {
            Vector3 from = s.hasTo ? s.at : s.at + Vector3.up * 9f + Random.insideUnitSphere * 1.5f;
            Vector3 to = s.hasTo ? s.to : s.at;
            var go = new GameObject("Hatsu lightning");
            var bolt = go.AddComponent<Bolt>();
            bolt.from = from;
            bolt.to = to;
            bolt.seconds = s.seconds;
            bolt.color = s.color;
            bolt.width = 0.12f * Mathf.Sqrt(s.size);
            bolt.branches = Mathf.Clamp(s.count > 0 && s.count < 30 ? s.count : 3, 0, 8);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = s.color;
            light.range = 10f;
            light.intensity = 4f;
            go.transform.position = Vector3.Lerp(from, to, 0.7f);
            bolt.light = light;
            Track(go, s.seconds + 0.05f);
        }

        void Flash(Spec s)
        {
            var go = new GameObject("Hatsu light");
            go.transform.position = s.at + Vector3.up * 1f;
            if (s.follow != null) go.transform.SetParent(s.follow, true);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = s.color;
            light.range = 6f * s.size;
            var f = go.AddComponent<LightFade>();
            f.light = light;
            f.seconds = s.seconds;
            f.peak = s.glow > 0f ? Mathf.Clamp(s.glow, 0.1f, 8f) * 2f : 4f;
            Track(go, s.seconds + 0.05f);
        }

        void Trail(Spec s)
        {
            if (s.follow == null) return;
            var go = new GameObject("Hatsu trail");
            go.transform.SetParent(s.follow, false);
            go.transform.localPosition = Vector3.up * 1f;
            var tr = go.AddComponent<TrailRenderer>();
            tr.time = Mathf.Clamp(0.25f * s.size, 0.1f, 2f);
            tr.widthMultiplier = 0.35f * s.size;
            tr.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            tr.sharedMaterial = LineMaterial();
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(s.color, 0f), new GradientColorKey(s.color2, 1f) },
                      new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            tr.colorGradient = g;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Track(go, s.seconds + tr.time);
            var stop = go.AddComponent<TrailStop>();
            stop.trail = tr;
            stop.seconds = s.seconds;
        }

        void Line(Spec s)
        {
            if (!s.hasTo) return;
            var go = new GameObject("Hatsu line");
            var lr = NewLine(go, s.color, 0.15f * s.size);
            lr.positionCount = 2;
            lr.SetPosition(0, s.at + Vector3.up);
            lr.SetPosition(1, s.to + Vector3.up);
            var fade = go.AddComponent<LineFade>();
            fade.line = lr;
            fade.seconds = s.seconds;
            fade.color = s.color;
            Track(go, s.seconds + 0.05f);
        }

        static LineRenderer NewLine(GameObject go, Color color, float width)
        {
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.widthMultiplier = width;
            lr.sharedMaterial = LineMaterial();
            lr.startColor = lr.endColor = color;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.numCapVertices = 4;
            return lr;
        }

        void Track(GameObject go, float seconds)
        {
            live++;
            var t = go.AddComponent<FxLife>();
            t.owner = this;
            Destroy(go, Mathf.Max(0.1f, seconds));
        }

        internal void Released() => live = Mathf.Max(0, live - 1);

        static Material ParticleMaterial(float glow)
        {
            if (particleMaterial == null)
            {
                var shader = Resources.Load<Shader>("Shaders/AuraParticle");
                particleMaterial = new Material(shader != null ? shader : Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                particleMaterial.SetFloat("_CoreHeat", 0.35f);
                particleMaterial.SetFloat("_Intensity", 1.6f);
            }
            if (glow <= 0f) return particleMaterial;
            var m = new Material(particleMaterial);
            m.SetFloat("_Intensity", Mathf.Clamp(glow, 0.1f, 4f));
            return m;
        }

        internal static Material LineMaterial()
        {
            if (lineMaterial == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                lineMaterial = new Material(shader);
                // Additive and vertex-coloured: the line's colour is its gradient.
                lineMaterial.SetFloat("_Surface", 1f);
                lineMaterial.SetFloat("_Blend", 2f);
                lineMaterial.SetOverrideTag("RenderType", "Transparent");
                lineMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                lineMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                lineMaterial.SetInt("_ZWrite", 0);
                lineMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                lineMaterial.renderQueue = 3100;
            }
            return lineMaterial;
        }

        // ------------------------------------------------------------------ Screen: title card and colour wash

        string title, subtitle;
        Color titleColor;
        float titleStart, titleSeconds;
        Color tint;
        float tintStart, tintSeconds, tintStrength;
        GUIStyle titleStyle, subStyle;

        /// <summary>A big ability name across the screen, anime style: it slams in, holds, then fades.</summary>
        public static void Title(string text, string sub, Color color, float seconds)
        {
            if (!Application.isPlaying) return;
            var self = Instance;
            self.title = string.IsNullOrEmpty(text) ? null : text.Length > 48 ? text.Substring(0, 48) : text;
            self.subtitle = string.IsNullOrEmpty(sub) ? null : sub.Length > 80 ? sub.Substring(0, 80) : sub;
            self.titleColor = color;
            self.titleStart = Time.unscaledTime;
            self.titleSeconds = Mathf.Clamp(seconds, 0.5f, 6f);
        }

        /// <summary>Washes the whole screen with a colour that rises and fades over <paramref name="seconds"/>.</summary>
        public static void Tint(Color color, float seconds, float strength)
        {
            if (!Application.isPlaying) return;
            var self = Instance;
            self.tint = color;
            self.tintStart = Time.unscaledTime;
            self.tintSeconds = Mathf.Clamp(seconds, 0.1f, 8f);
            self.tintStrength = Mathf.Clamp(strength, 0.05f, 0.7f);
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (white == null)
            {
                white = new Texture2D(1, 1);
                white.SetPixel(0, 0, Color.white);
                white.Apply();
            }
            float now = Time.unscaledTime;
            if (tintSeconds > 0f)
            {
                float k = (now - tintStart) / tintSeconds;
                if (k >= 1f) tintSeconds = 0f;
                else
                {
                    float a = tintStrength * Mathf.Min(1f, k / 0.15f) * Mathf.Clamp01((1f - k) / 0.5f);
                    GUI.color = new Color(tint.r, tint.g, tint.b, a);
                    GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), white);
                    GUI.color = Color.white;
                }
            }
            if (title != null)
            {
                float t = now - titleStart;
                if (t > titleSeconds) { title = null; return; }
                titleStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.BoldAndItalic, wordWrap = false };
                subStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Italic };
                float scale = Screen.height / 1080f;
                // Slams in from large, settles, then fades over the last third.
                float slam = t < 0.12f ? Mathf.Lerp(1.6f, 1f, t / 0.12f) : 1f;
                float alpha = Mathf.Clamp01(t / 0.06f) * Mathf.Clamp01((titleSeconds - t) / (titleSeconds * 0.33f));
                titleStyle.fontSize = Mathf.RoundToInt(78f * scale * slam);
                subStyle.fontSize = Mathf.RoundToInt(28f * scale);
                float y = Screen.height * 0.24f;
                var r = new Rect(0, y - 60f * scale, Screen.width, 120f * scale);
                // A dark band behind it, like a cut-in.
                GUI.color = new Color(0f, 0f, 0f, 0.45f * alpha);
                GUI.DrawTexture(new Rect(0, y - 52f * scale, Screen.width, 104f * scale + (subtitle != null ? 40f * scale : 0f)), white);
                for (int dx = -2; dx <= 2; dx += 2)
                    for (int dy = -2; dy <= 2; dy += 2)
                    {
                        GUI.color = new Color(0f, 0f, 0f, 0.8f * alpha);
                        GUI.Label(new Rect(r.x + dx * scale * 1.5f, r.y + dy * scale * 1.5f, r.width, r.height), title, titleStyle);
                    }
                GUI.color = new Color(Mathf.Lerp(titleColor.r, 1f, 0.35f), Mathf.Lerp(titleColor.g, 1f, 0.35f), Mathf.Lerp(titleColor.b, 1f, 0.35f), alpha);
                GUI.Label(r, title, titleStyle);
                if (subtitle != null)
                {
                    GUI.color = new Color(1f, 1f, 1f, 0.85f * alpha);
                    GUI.Label(new Rect(0, y + 44f * scale, Screen.width, 40f * scale), subtitle, subStyle);
                }
                GUI.color = Color.white;
            }
        }

        // ------------------------------------------------------------------ Little behaviours

        class FxLife : MonoBehaviour
        {
            public HatsuFx owner;
            void OnDestroy() { if (owner != null) owner.Released(); }
        }

        class RingGrow : MonoBehaviour
        {
            public LineRenderer line;
            public float radius, seconds, width;
            public Color color, color2;
            float t;

            void Update()
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / seconds);
                float eased = 1f - (1f - k) * (1f - k) * (1f - k);
                float r = Mathf.Lerp(0.2f, radius, eased);
                for (int i = 0; i < line.positionCount; i++)
                {
                    float a = i * Mathf.PI * 2f / line.positionCount;
                    line.SetPosition(i, transform.position + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
                }
                var c = Color.Lerp(color, color2, k);
                c.a = 1f - k;
                line.startColor = line.endColor = c;
                line.widthMultiplier = width * (1f - 0.6f * k);
            }
        }

        class Bolt : MonoBehaviour
        {
            public Vector3 from, to;
            public float seconds, width;
            public Color color;
            public int branches;
            public Light light;
            readonly List<LineRenderer> lines = new List<LineRenderer>();
            float t, next;

            void Start()
            {
                for (int i = 0; i <= branches; i++)
                {
                    var child = new GameObject("Bolt " + i);
                    child.transform.SetParent(transform, false);
                    lines.Add(NewLine(child, color, i == 0 ? width : width * 0.5f));
                }
                Rebuild();
            }

            void Update()
            {
                t += Time.deltaTime;
                // Re-jag a few times a second: lightning crawls.
                if (t >= next) Rebuild();
                float a = Mathf.Clamp01(1f - t / seconds) * (Random.value < 0.25f ? 0.4f : 1f);
                var c = color;
                c.a = a;
                var core = Color.Lerp(color, Color.white, 0.6f);
                core.a = a;
                foreach (var l in lines) { l.startColor = core; l.endColor = c; }
                if (light != null) light.intensity = 5f * a;
            }

            void Rebuild()
            {
                next = t + 0.06f;
                Jag(lines[0], from, to, 14, 0.18f);
                for (int i = 1; i < lines.Count; i++)
                {
                    float k = Random.Range(0.25f, 0.75f);
                    Vector3 start = Vector3.Lerp(from, to, k) + Random.insideUnitSphere * 0.3f;
                    Vector3 end = start + (to - from).normalized * Random.Range(1f, 2.5f) + Random.insideUnitSphere * 1.5f;
                    Jag(lines[i], start, end, 6, 0.25f);
                }
            }

            static void Jag(LineRenderer l, Vector3 a, Vector3 b, int segments, float roughness)
            {
                l.positionCount = segments + 1;
                float length = Vector3.Distance(a, b);
                for (int i = 0; i <= segments; i++)
                {
                    float k = (float)i / segments;
                    Vector3 p = Vector3.Lerp(a, b, k);
                    if (i > 0 && i < segments) p += Random.insideUnitSphere * roughness * length * 0.25f * Mathf.Sin(k * Mathf.PI);
                    l.SetPosition(i, p);
                }
            }
        }

        class LightFade : MonoBehaviour
        {
            public Light light;
            public float seconds, peak;
            float t;

            void Update()
            {
                t += Time.deltaTime;
                float k = t / seconds;
                light.intensity = peak * (k < 0.1f ? k / 0.1f : Mathf.Clamp01((1f - k) / 0.9f));
            }
        }

        class LineFade : MonoBehaviour
        {
            public LineRenderer line;
            public float seconds;
            public Color color;
            float t;

            void Update()
            {
                t += Time.deltaTime;
                var c = color;
                c.a = Mathf.Clamp01(1f - t / seconds);
                line.startColor = line.endColor = c;
            }
        }

        class TrailStop : MonoBehaviour
        {
            public TrailRenderer trail;
            public float seconds;
            float t;

            void Update()
            {
                t += Time.deltaTime;
                if (t >= seconds && trail != null) trail.emitting = false;
            }
        }
    }
}
