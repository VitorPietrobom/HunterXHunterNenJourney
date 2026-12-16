using System.Collections.Generic;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Melee weapons a Hatsu can conjure (nen.conjure { weapon = 'sword' }), built from basic shapes with a little
    /// detail: a sword is a cylinder grip, a pommel, a crossguard bar and a diamond-section blade that tapers to a point.
    ///
    /// Every weapon is laid out the same way, so it can be held, thrown or orbited: the grip is at the origin, the
    /// business end points along +Z, the blade's edges run along ±Y (its flat faces look along ±X).
    /// </summary>
    public static class HatsuWeapons
    {
        /// <summary>What the script can ask for, and how each looks.</summary>
        public static readonly Dictionary<string, string> Kinds = new Dictionary<string, string>
        {
            ["sword"] = "a cross-hilted longsword", ["greatsword"] = "a two-handed blade", ["dagger"] = "a short knife",
            ["katana"] = "a curved single blade with a round guard", ["spear"] = "a long shaft and a leaf head",
            ["axe"] = "a bearded axe head on a haft", ["hammer"] = "a heavy block head", ["scythe"] = "a long curved blade on a pole",
            ["staff"] = "a pole capped at both ends", ["rapier"] = "a thin straight blade with a ring guard",
        };

        // ------------------------------------------------------------------ How each weapon is held and swung

        public enum MoveKind { Slash, Thrust }

        /// <summary>
        /// One attack with a weapon. Directions are in the Hunter's body space for a right-handed hold (x right, y up,
        /// z forward; mirrored for the left hand): the blade sweeps from <see cref="from"/> to <see cref="to"/>
        /// (a thrust drives along <see cref="from"/>). It strikes whoever the blade passes through: everyone within
        /// <see cref="arc"/> degrees either side of straight ahead, out to the arm plus the weapon's reach.
        /// </summary>
        public class Move
        {
            public string name;
            public MoveKind kind;
            public Vector3 from, to;
            public float arc;
        }

        /// <summary>How a weapon is held, stands guard, and moves.</summary>
        public class Profile
        {
            public string kind;
            public bool twoHanded;
            /// <summary>Where along the weapon (metres from its origin, at size 1) the main hand, and the other, hold it.</summary>
            public float mainHold, offHold;
            /// <summary>Attack speed and damage against a bare punch, and extra stagger on a landed hit.</summary>
            public float speed = 1f, damage = 1f, stagger;
            /// <summary>-1 when the business side of the head is on -Y (the scythe's blade trails its edge).</summary>
            public float edgeSign = 1f;
            /// <summary>The guard: the blade's direction, and the main hand's offset from the shoulder (body space).</summary>
            public Vector3 guardDir, guardHand;
            public Move[] lights;
            public Move heavy;
        }

        static readonly Move DiagonalDown = new Move
            { name = "diagonal cut", kind = MoveKind.Slash, from = new Vector3(0.75f, 0.8f, -0.1f), to = new Vector3(-0.7f, -0.45f, 0.55f), arc = 70f };
        static readonly Move DiagonalUp = new Move
            { name = "rising cut", kind = MoveKind.Slash, from = new Vector3(-0.85f, -0.4f, 0.3f), to = new Vector3(0.7f, 0.65f, 0.3f), arc = 70f };
        static readonly Move Overhead = new Move
            { name = "overhead", kind = MoveKind.Slash, from = new Vector3(0.12f, 0.85f, -0.5f), to = new Vector3(0.05f, -0.55f, 0.85f), arc = 35f };
        static readonly Move Sweep = new Move
            { name = "sweep", kind = MoveKind.Slash, from = new Vector3(0.95f, 0.08f, -0.3f), to = new Vector3(-0.9f, 0f, 0.45f), arc = 105f };
        static readonly Move SweepBack = new Move
            { name = "back sweep", kind = MoveKind.Slash, from = new Vector3(-0.9f, 0.05f, -0.2f), to = new Vector3(0.9f, 0f, 0.45f), arc = 105f };
        static readonly Move Thrust = new Move
            { name = "thrust", kind = MoveKind.Thrust, from = new Vector3(0.03f, 0.08f, 1f), to = new Vector3(0f, 0.04f, 1f), arc = 20f };

        static readonly Vector3 HighGuard = new Vector3(0.05f, 0.6f, 0.8f), OneHandGuard = new Vector3(-0.05f, -0.32f, 0.28f),
            TwoHandGuard = new Vector3(-0.12f, -0.34f, 0.3f);

        public static readonly Dictionary<string, Profile> Profiles = new Dictionary<string, Profile>
        {
            ["sword"] = new Profile { mainHold = 0.03f, speed = 1f, damage = 1.15f, guardDir = HighGuard, guardHand = OneHandGuard,
                lights = new[] { DiagonalDown, DiagonalUp }, heavy = Overhead },
            ["greatsword"] = new Profile { twoHanded = true, mainHold = 0.09f, offHold = -0.11f, speed = 0.8f, damage = 1.35f, stagger = 0.25f,
                guardDir = HighGuard, guardHand = TwoHandGuard, lights = new[] { DiagonalDown, DiagonalUp }, heavy = Overhead },
            ["dagger"] = new Profile { mainHold = 0f, speed = 1.3f, damage = 1f, guardDir = new Vector3(0f, 0.2f, 1f), guardHand = OneHandGuard,
                lights = new[] { Thrust, DiagonalDown }, heavy = Thrust },
            ["katana"] = new Profile { twoHanded = true, mainHold = 0.08f, offHold = -0.09f, speed = 1.1f, damage = 1.2f,
                guardDir = HighGuard, guardHand = TwoHandGuard, lights = new[] { DiagonalDown, DiagonalUp }, heavy = Overhead },
            ["rapier"] = new Profile { mainHold = 0f, speed = 1.2f, damage = 1.1f, guardDir = new Vector3(0f, 0.25f, 1f), guardHand = OneHandGuard,
                lights = new[] { Thrust }, heavy = Thrust },
            ["spear"] = new Profile { twoHanded = true, mainHold = 0.2f, offHold = -0.25f, speed = 0.95f, damage = 1.2f,
                guardDir = new Vector3(0f, 0.12f, 1f), guardHand = new Vector3(-0.1f, -0.4f, 0.2f), lights = new[] { Thrust }, heavy = Sweep },
            ["axe"] = new Profile { mainHold = -0.06f, speed = 0.85f, damage = 1.3f, stagger = 0.2f, guardDir = HighGuard, guardHand = OneHandGuard,
                lights = new[] { DiagonalDown, DiagonalUp }, heavy = Overhead },
            ["hammer"] = new Profile { twoHanded = true, mainHold = 0.04f, offHold = -0.11f, speed = 0.7f, damage = 1.35f, stagger = 0.45f,
                guardDir = HighGuard, guardHand = TwoHandGuard, lights = new[] { DiagonalDown, DiagonalUp }, heavy = Overhead },
            ["scythe"] = new Profile { twoHanded = true, mainHold = 0.35f, offHold = -0.12f, speed = 0.85f, damage = 1.25f, edgeSign = -1f,
                guardDir = new Vector3(-0.15f, 0.75f, 0.6f), guardHand = TwoHandGuard, lights = new[] { Sweep, SweepBack }, heavy = Sweep },
            ["staff"] = new Profile { twoHanded = true, mainHold = 0.22f, offHold = -0.22f, speed = 1.1f, damage = 1f, stagger = 0.2f,
                guardDir = new Vector3(-0.35f, 0.35f, 0.85f), guardHand = TwoHandGuard, lights = new[] { Sweep, SweepBack, Thrust }, heavy = Overhead },
        };

        static HatsuWeapons()
        {
            foreach (var kv in Profiles) kv.Value.kind = kv.Key;
        }

        /// <summary>
        /// A hand closed round a grip, in the hand bone's own space: which way the thumb side points (where a held
        /// weapon comes out), which way the fingers run, and where the grip sits. Read from the avatar's T-pose,
        /// where every humanoid faces +Z with its palms down and thumbs forward, so it works without finger bones.
        /// </summary>
        public struct Fist
        {
            public Vector3 thumb, fingers, center;
        }

        static readonly Dictionary<(Avatar, bool), Fist?> fists = new Dictionary<(Avatar, bool), Fist?>();

        public static bool TryFist(Animator anim, bool right, out Fist fist)
        {
            fist = default;
            if (anim == null || !anim.isHuman || anim.avatar == null) return false;
            var key = (anim.avatar, right);
            if (!fists.TryGetValue(key, out var cached))
            {
                cached = ReadFist(anim, right);
                fists[key] = cached;
            }
            if (cached == null) return false;
            fist = cached.Value;
            return true;
        }

        static Fist? ReadFist(Animator anim, bool right)
        {
            var hand = anim.GetBoneTransform(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            var lower = anim.GetBoneTransform(right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
            if (hand == null || lower == null) return null;
            var rest = new Dictionary<string, Quaternion>();
            foreach (var b in anim.avatar.humanDescription.skeleton)
                if (!string.IsNullOrEmpty(b.name)) rest[b.name] = b.rotation;
            // The hand's rotation in T-pose, relative to the model's root.
            var rot = Quaternion.identity;
            for (var t = hand; t != null && t != anim.transform; t = t.parent)
                rot = (rest.TryGetValue(t.name, out var r) ? r : t.localRotation) * rot;
            var inv = Quaternion.Inverse(rot);
            Vector3 thumb = (inv * Vector3.forward).normalized;
            Vector3 fingers = Vector3.ProjectOnPlane(inv * (right ? Vector3.right : Vector3.left), thumb).normalized;
            Vector3 palm = Vector3.ProjectOnPlane(inv * Vector3.down, thumb).normalized;
            // In hand space, scaled to the bone's own units: the grip sits a third of a forearm out, a little palm-side.
            float forearm = (hand.position - lower.position).magnitude;
            Vector3 lossy = hand.lossyScale;
            float unit = Mathf.Max(1e-4f, (Mathf.Abs(lossy.x) + Mathf.Abs(lossy.y) + Mathf.Abs(lossy.z)) / 3f);
            return new Fist { thumb = thumb, fingers = fingers, center = (fingers * 0.32f + palm * 0.12f) * forearm / unit };
        }

        public static Profile ProfileFor(string kind) => kind != null && Profiles.TryGetValue(kind, out var p) ? p : null;

        /// <summary>The move for an attack: lights cycle through the weapon's chain, a heavy is its big swing.</summary>
        public static Move MoveFor(Profile p, bool heavy, int comboStep) =>
            p == null ? null : heavy ? p.heavy : p.lights[Mathf.Abs(comboStep) % p.lights.Length];

        /// <summary>Shapes the script may tune: multipliers on the blade (or head) length and width, and a bend.</summary>
        public struct Tuning
        {
            public float length, width, curve;
            public static Tuning Default => new Tuning { length = 1f, width = 1f, curve = 0f };
        }

        /// <summary>
        /// What it's made of: aura (glowing Nen, the default), steel (forged metal with a glowing edge), crystal (clear,
        /// with a sharp bright outline) or dark (black metal with a burning edge).
        /// </summary>
        public enum Finish { Aura, Steel, Crystal, Dark }

        public static readonly Dictionary<string, Finish> Finishes = new Dictionary<string, Finish>
        {
            ["aura"] = Finish.Aura, ["steel"] = Finish.Steel, ["metal"] = Finish.Steel, ["crystal"] = Finish.Crystal,
            ["glass"] = Finish.Crystal, ["dark"] = Finish.Dark, ["shadow"] = Finish.Dark,
        };

        /// <summary>The finish, and the glowing line along the cutting edges (on unless turned off).</summary>
        public struct Look
        {
            public Finish finish;
            public bool noEdge;
            public Color? edgeColor;
        }

        /// <summary>
        /// Builds <paramref name="kind"/> onto a construct (made with no body of its own) at <paramref name="scale"/>.
        /// Returns how far it reaches from the grip, in metres, or a negative number for an unknown kind.
        /// </summary>
        public static float Build(HatsuConstruct c, string kind, float scale, Tuning t, Color blade, Color handle, Color guard) =>
            Build(c, kind, scale, t, blade, handle, guard, default);

        public static float Build(HatsuConstruct c, string kind, float scale, Tuning t, Color blade, Color handle, Color guard, Look look)
        {
            var b = new Builder(c, scale, blade, handle, guard, look);
            float L = t.length, W = t.width;
            switch (kind)
            {
                case "sword":
                    b.Cylinder(-0.1f, 0.1f, 0.034f, b.handle);
                    b.Ring(-0.045f, 0.04f);
                    b.Ring(0.045f, 0.04f);
                    b.Ball(-0.125f, 0.062f, b.guard);
                    b.Box(new Vector3(0f, 0f, 0.115f), new Vector3(0.04f, 0.27f, 0.035f), b.guard);
                    b.Ball(new Vector3(0f, 0.135f, 0.115f), 0.045f, b.guard); // the guard's finials
                    b.Ball(new Vector3(0f, -0.135f, 0.115f), 0.045f, b.guard);
                    b.Fuller(0.13f, 0.8f * L * 0.7f, 0.018f, t.curve);
                    return b.Blade(0.13f, 0.8f * L, 0.075f * W, 0.018f, 0.15f, 0.8f, t.curve);
                case "greatsword":
                    b.Cylinder(-0.18f, 0.18f, 0.042f, b.handle);
                    b.Ring(-0.06f, 0.05f);
                    b.Ring(0.06f, 0.05f);
                    b.Ball(-0.21f, 0.08f, b.guard);
                    b.Box(new Vector3(0f, 0f, 0.2f), new Vector3(0.055f, 0.42f, 0.05f), b.guard);
                    b.Box(new Vector3(0f, 0f, 0.27f), new Vector3(0.035f, 0.15f, 0.09f), b.guard); // the ricasso collar
                    b.Fuller(0.3f, 1.25f * L * 0.65f, 0.026f, t.curve);
                    return b.Blade(0.22f, 1.25f * L, 0.12f * W, 0.026f, 0.22f, 0.85f, t.curve);
                case "dagger":
                    b.Cylinder(-0.06f, 0.06f, 0.03f, b.handle);
                    b.Ball(-0.075f, 0.045f, b.guard);
                    b.Box(new Vector3(0f, 0f, 0.07f), new Vector3(0.03f, 0.13f, 0.03f), b.guard);
                    return b.Blade(0.085f, 0.3f * L, 0.05f * W, 0.014f, 0.1f, 0.75f, t.curve);
                case "katana":
                    b.Cylinder(-0.15f, 0.15f, 0.034f, b.handle);
                    for (int i = 0; i < 5; i++) b.Ring(-0.12f + i * 0.06f, 0.038f); // the wrapped grip
                    b.Cylinder(-0.165f, -0.15f, 0.04f, b.guard);
                    b.Disc(0.16f, 0.1f, b.guard);
                    b.Cylinder(0.165f, 0.2f, 0.03f, b.guard); // the collar
                    return b.Blade(0.2f, 0.95f * L, 0.036f * W, 0.012f, 0.09f, 0.9f, t.curve != 0f ? t.curve : -0.07f);
                case "rapier":
                    b.Cylinder(-0.09f, 0.09f, 0.028f, b.handle);
                    b.Ball(-0.11f, 0.05f, b.guard);
                    b.Box(new Vector3(0f, 0f, 0.1f), new Vector3(0.025f, 0.22f, 0.025f), b.guard);
                    b.Torus(0.035f, 0.13f, b.guard); // the knuckle loop round the hand
                    return b.Blade(0.11f, 0.95f * L, 0.022f * W, 0.012f, 0.12f, 0.6f, t.curve);
                case "spear":
                    b.Cylinder(-0.55f, 1.05f * L, 0.034f, b.handle);
                    b.Ball(-0.56f, 0.05f, b.guard);
                    b.Cylinder(1.02f * L, 1.09f * L, 0.05f, b.guard);
                    return b.Blade(1.08f * L, 0.32f, 0.09f * W, 0.024f, 0.17f, 0.9f, t.curve);
                case "axe":
                {
                    b.Cylinder(-0.14f, 0.62f * L, 0.04f, b.handle);
                    b.Ball(-0.15f, 0.05f, b.guard);
                    float z = 0.5f * L;
                    b.Box(new Vector3(0f, 0f, z), new Vector3(0.06f, 0.08f, 0.14f), b.guard); // the eye round the haft
                    b.Outline(new[]
                    {
                        new Vector2(z - 0.06f, 0.03f), new Vector2(z + 0.06f, 0.03f), new Vector2(z + 0.18f, 0.2f * W),
                        new Vector2(z + 0.1f, 0.27f * W), new Vector2(z, 0.29f * W), new Vector2(z - 0.12f, 0.26f * W),
                        new Vector2(z - 0.17f, 0.19f * W),
                    }, 0.025f, b.blade);
                    b.Box(new Vector3(0f, -0.07f, z), new Vector3(0.04f, 0.07f, 0.07f), b.guard); // the back spike
                    b.Edge(new[]
                    {
                        new Vector2(z + 0.18f, 0.2f * W), new Vector2(z + 0.1f, 0.27f * W), new Vector2(z, 0.29f * W),
                        new Vector2(z - 0.12f, 0.26f * W), new Vector2(z - 0.17f, 0.19f * W),
                    }, 0.016f);
                    return z + 0.2f;
                }
                case "hammer":
                {
                    b.Cylinder(-0.15f, 0.55f * L, 0.04f, b.handle);
                    b.Ball(-0.16f, 0.05f, b.guard);
                    float z = 0.58f * L;
                    b.Box(new Vector3(0f, 0f, z), new Vector3(0.13f, 0.3f * W, 0.13f), b.blade);
                    b.DiscAcross(new Vector3(0f, 0.155f * W, z), 0.16f, b.guard);
                    b.DiscAcross(new Vector3(0f, -0.155f * W, z), 0.16f, b.guard);
                    b.Box(new Vector3(0f, 0f, z), new Vector3(0.14f, 0.06f, 0.14f), b.guard); // the band
                    return z + 0.1f;
                }
                case "scythe":
                {
                    float top = 1f * L;
                    b.Cylinder(-0.4f, top, 0.034f, b.handle);
                    b.Cylinder(top - 0.06f, top + 0.02f, 0.05f, b.guard);
                    b.Outline(new[]
                    {
                        new Vector2(top + 0.02f, 0.02f), new Vector2(top, -0.2f * W), new Vector2(top - 0.07f, -0.42f * W),
                        new Vector2(top - 0.2f, -0.62f * W), new Vector2(top - 0.38f, -0.78f * W),
                        new Vector2(top - 0.28f, -0.6f * W), new Vector2(top - 0.16f, -0.42f * W),
                        new Vector2(top - 0.1f, -0.22f * W), new Vector2(top - 0.08f, -0.02f),
                    }, 0.02f, b.blade);
                    b.Edge(new[]
                    {
                        new Vector2(top - 0.38f, -0.78f * W), new Vector2(top - 0.28f, -0.6f * W), new Vector2(top - 0.16f, -0.42f * W),
                        new Vector2(top - 0.1f, -0.22f * W), new Vector2(top - 0.08f, -0.02f),
                    }, 0.013f);
                    return top + 0.1f;
                }
                case "staff":
                    b.Cylinder(-0.75f * L, 0.75f * L, 0.04f, b.handle);
                    b.Ball(-0.78f * L, 0.08f * W, b.blade);
                    b.Ball(0.78f * L, 0.08f * W, b.blade);
                    b.Cylinder(-0.72f * L, -0.66f * L, 0.056f, b.guard);
                    b.Cylinder(0.66f * L, 0.72f * L, 0.056f, b.guard);
                    return 0.85f * L;
                default:
                    return -1f;
            }
        }

        /// <summary>A colour and how it's drawn: one for each role a part plays (blade, handle, guard, edge).</summary>
        struct Paint
        {
            public Color color;
            public HatsuConstruct.PartLook look;

            public Paint(Color color, HatsuConstruct.PartLook look)
            {
                this.color = color;
                this.look = look;
            }
        }

        /// <summary>Places the parts at one scale, painted for the chosen finish.</summary>
        class Builder
        {
            readonly HatsuConstruct c;
            readonly float s;
            public readonly Paint blade, handle, guard, fuller, edge;
            readonly bool edges;

            public Builder(HatsuConstruct c, float scale, Color blade, Color handle, Color guard, Look look)
            {
                this.c = c;
                s = scale;
                edges = !look.noEdge;
                const HatsuConstruct.PartLook Glow = HatsuConstruct.PartLook.Glow, Metal = HatsuConstruct.PartLook.Metal,
                    Matte = HatsuConstruct.PartLook.Matte, Crystal = HatsuConstruct.PartLook.Crystal;
                var steel = new Color(0.72f, 0.74f, 0.78f);
                Color edgeColor = look.edgeColor ?? Color.Lerp(blade, Color.white, 0.55f);
                switch (look.finish)
                {
                    case Finish.Steel:
                        this.blade = new Paint(Color.Lerp(steel, blade, 0.15f), Metal);
                        this.guard = new Paint(Color.Lerp(steel, guard, 0.45f) * 0.85f, Metal);
                        this.handle = new Paint(Color.Lerp(new Color(0.16f, 0.11f, 0.08f), handle, 0.3f), Matte);
                        fuller = new Paint(Color.Lerp(steel, blade, 0.15f) * 0.75f, Metal);
                        edgeColor = look.edgeColor ?? blade; // the aura runs along the edge of the steel
                        break;
                    case Finish.Dark:
                        this.blade = new Paint(Color.Lerp(new Color(0.05f, 0.05f, 0.07f), blade, 0.08f), Metal);
                        this.guard = new Paint(Color.Lerp(new Color(0.1f, 0.1f, 0.12f), guard, 0.2f), Metal);
                        this.handle = new Paint(new Color(0.04f, 0.035f, 0.04f), Matte);
                        fuller = new Paint(Color.Lerp(blade, Color.black, 0.6f), Glow); // a faint vein of aura down the middle
                        edgeColor = look.edgeColor ?? blade;
                        break;
                    case Finish.Crystal:
                        this.blade = new Paint(Color.Lerp(blade, Color.white, 0.15f), Crystal);
                        this.guard = new Paint(guard, Crystal);
                        this.handle = new Paint(handle, Glow);
                        fuller = new Paint(Color.Lerp(blade, Color.white, 0.3f), Crystal);
                        break;
                    default:
                        this.blade = new Paint(blade, Glow);
                        this.guard = new Paint(guard, Glow);
                        this.handle = new Paint(handle, Glow);
                        fuller = this.guard;
                        break;
                }
                edge = new Paint(edgeColor, HatsuConstruct.PartLook.Edge);
            }

            void Add(string shape, Mesh mesh, Vector3 at, Vector3 size, Vector3 euler, Paint paint) =>
                c.AddPart(shape, mesh, at, size, euler, paint.color, paint.look);

            /// <summary>A rod along Z from <paramref name="z0"/> to <paramref name="z1"/>.</summary>
            public void Cylinder(float z0, float z1, float diameter, Paint paint) =>
                Add("cylinder", null, new Vector3(0f, 0f, (z0 + z1) * 0.5f) * s, new Vector3(diameter, z1 - z0, diameter) * s,
                    new Vector3(90f, 0f, 0f), paint);

            /// <summary>A thin band round the grip (the wrapping).</summary>
            public void Ring(float z, float diameter) => Cylinder(z - 0.006f, z + 0.006f, diameter, guard);

            public void Ball(float z, float diameter, Paint paint) => Ball(new Vector3(0f, 0f, z), diameter, paint);

            public void Ball(Vector3 at, float diameter, Paint paint) => Add("sphere", null, at * s, Vector3.one * diameter * s, Vector3.zero, paint);

            public void Box(Vector3 at, Vector3 size, Paint paint) => Add("cube", null, at * s, size * s, Vector3.zero, paint);

            /// <summary>A round guard facing along the blade (a tsuba).</summary>
            public void Disc(float z, float diameter, Paint paint) =>
                Add("disc", null, new Vector3(0f, 0f, z) * s, new Vector3(diameter, 1f, diameter) * s, new Vector3(90f, 0f, 0f), paint);

            /// <summary>A round face looking along ±Y (a hammer's striking face).</summary>
            public void DiscAcross(Vector3 at, float diameter, Paint paint) =>
                Add("disc", null, at * s, new Vector3(diameter, 1f, diameter) * s, Vector3.zero, paint);

            /// <summary>A loop in the plane of the edges, round the hand (a rapier's knuckle guard).</summary>
            public void Torus(float z, float diameter, Paint paint) =>
                Add("ring", null, new Vector3(0f, 0f, z) * s, new Vector3(diameter * 0.5f, 1f, diameter * 0.5f) * s,
                    new Vector3(0f, 0f, 90f), paint);

            /// <summary>A flat shape drawn with x along the weapon (Z) and y across it (Y), thickened along X.</summary>
            public void Outline(Vector2[] points, float depth, Paint paint)
            {
                var mesh = HatsuConstruct.Extrude(points, depth);
                if (mesh != null) Add(null, mesh, Vector3.zero, Vector3.one * s, new Vector3(0f, -90f, 0f), paint);
            }

            /// <summary>A glowing line along a cutting edge drawn like an outline (x along the weapon, y across it).</summary>
            public void Edge(Vector2[] points, float radius)
            {
                if (!edges) return;
                var line = new List<Vector3>();
                foreach (var p in points) line.Add(new Vector3(0f, p.y, p.x));
                EdgeAlong(line, radius, Vector3.zero);
            }

            void EdgeAlong(List<Vector3> line, float radius, Vector3 at)
            {
                var mesh = TubeMesh(line, radius);
                if (mesh != null) Add(null, mesh, at * s, Vector3.one * s, Vector3.zero, edge);
            }

            /// <summary>The groove down the middle of a straight blade, so its ridge reads from any side.</summary>
            public void Fuller(float z, float length, float thickness, float curve)
            {
                if (Mathf.Abs(curve) > 0.001f) return; // a bent blade would leave a straight groove behind
                Box(new Vector3(0f, 0f, z + length * 0.5f), new Vector3(thickness * 1.1f, 0.01f, length), fuller);
            }

            /// <summary>A blade from <paramref name="z"/>: returns where its point ends.</summary>
            public float Blade(float z, float length, float width, float thickness, float tip, float taper, float curve)
            {
                tip = Mathf.Min(tip, length * 0.5f);
                var mesh = BladeMesh(length, width, thickness, tip, taper, curve);
                Add(null, mesh, new Vector3(0f, 0f, z) * s, Vector3.one * s, Vector3.zero, blade);
                if (edges)
                {
                    // Both edges as one line: up one side to the point and back down the other.
                    var line = BladeEdge(length, width, tip, taper, curve, -1f);
                    var upper = BladeEdge(length, width, tip, taper, curve, 1f);
                    upper.RemoveAt(upper.Count - 1); // the point is already there
                    upper.Reverse();
                    line.AddRange(upper);
                    EdgeAlong(line, Mathf.Clamp(width * 0.06f, 0.0025f, 0.008f), new Vector3(0f, 0f, z));
                }
                return z + length;
            }
        }

        /// <summary>Points along one edge of a <see cref="BladeMesh"/> (side +1 or -1), from its base to its point.</summary>
        static List<Vector3> BladeEdge(float length, float width, float tip, float taper, float curve, float side)
        {
            int segments = Mathf.Abs(curve) > 0.001f ? 8 : 2;
            float body = length - tip;
            var pts = new List<Vector3>();
            for (int i = 0; i <= segments; i++)
            {
                float z = body * i / segments;
                float w = Mathf.Lerp(1f, taper, (float)i / segments) * width * 0.5f;
                pts.Add(new Vector3(0f, curve * length * (z / length) * (z / length) + w * side, z));
            }
            pts.Add(new Vector3(0f, curve * length, length));
            return pts;
        }

        /// <summary>A thin four-sided tube along a line (a glowing edge), its ends closed.</summary>
        public static Mesh TubeMesh(List<Vector3> line, float radius)
        {
            if (line == null || line.Count < 2) return null;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i < line.Count; i++)
            {
                Vector3 a = line[Mathf.Max(0, i - 1)], b = line[Mathf.Min(line.Count - 1, i + 1)];
                Vector3 along = (b - a).sqrMagnitude > 1e-10f ? (b - a).normalized : Vector3.forward;
                Vector3 side = Vector3.Cross(along, Vector3.right);
                if (side.sqrMagnitude < 1e-6f) side = Vector3.Cross(along, Vector3.up);
                side.Normalize();
                Vector3 across = Vector3.Cross(side, along).normalized;
                verts.Add(line[i] + side * radius);
                verts.Add(line[i] + across * radius);
                verts.Add(line[i] - side * radius);
                verts.Add(line[i] - across * radius);
            }
            for (int i = 0; i < line.Count - 1; i++)
                for (int k = 0; k < 4; k++)
                {
                    int a = i * 4 + k, b = i * 4 + (k + 1) % 4, c = a + 4, d = b + 4;
                    tris.AddRange(new[] { a, c, b, b, c, d });
                }
            int last = (line.Count - 1) * 4;
            tris.AddRange(new[] { 0, 1, 2, 0, 2, 3, last, last + 2, last + 1, last, last + 3, last + 2 });
            var mesh = new Mesh { name = "Hatsu edge" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static readonly Dictionary<string, Mesh> bladeCache = new Dictionary<string, Mesh>();

        /// <summary>
        /// A blade along +Z from z = 0: a diamond cross-section (edges at ±Y, the spine ridge at ±X) that narrows by
        /// <paramref name="taper"/> toward the tip, then closes to a point over <paramref name="tip"/>. A curve bends it
        /// toward +Y (negative toward -Y), more and more along its length. Flat-shaded, so every facet catches light.
        /// </summary>
        public static Mesh BladeMesh(float length, float width, float thickness, float tip, float taper, float curve)
        {
            string key = $"{length:0.###}|{width:0.###}|{thickness:0.###}|{tip:0.###}|{taper:0.##}|{curve:0.###}";
            if (bladeCache.TryGetValue(key, out var cached) && cached != null) return cached;

            int segments = Mathf.Abs(curve) > 0.001f ? 8 : 2;
            float body = length - tip;
            Vector3 Bend(float z) => new Vector3(0f, curve * length * (z / length) * (z / length), z);

            // Cross-section rings along the body: right ridge, top edge, left ridge, bottom edge.
            var rings = new List<Vector3[]>();
            for (int i = 0; i <= segments; i++)
            {
                float z = body * i / segments;
                float w = Mathf.Lerp(1f, taper, (float)i / segments) * width * 0.5f;
                float t = Mathf.Lerp(1f, 0.8f, (float)i / segments) * thickness * 0.5f;
                Vector3 c = Bend(z);
                rings.Add(new[] { c + new Vector3(t, 0f, 0f), c + new Vector3(0f, w, 0f), c + new Vector3(-t, 0f, 0f), c + new Vector3(0f, -w, 0f) });
            }
            Vector3 point = Bend(length);

            var verts = new List<Vector3>();
            var tris = new List<int>();
            // Both windings, like the extruded outlines: it reads right from every side whatever the shader culls.
            void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                int n = verts.Count;
                verts.Add(a);
                verts.Add(b);
                verts.Add(c);
                verts.Add(a);
                verts.Add(c);
                verts.Add(b);
                for (int i = 0; i < 6; i++) tris.Add(n + i);
            }
            for (int i = 0; i < segments; i++)
                for (int k = 0; k < 4; k++)
                {
                    int k2 = (k + 1) % 4;
                    Vector3 a = rings[i][k], b = rings[i][k2], c = rings[i + 1][k2], d = rings[i + 1][k];
                    Tri(a, c, b);
                    Tri(a, d, c);
                }
            var last = rings[segments];
            for (int k = 0; k < 4; k++) Tri(last[k], point, last[(k + 1) % 4]);
            var first = rings[0];
            Tri(first[0], first[1], first[2]);
            Tri(first[0], first[2], first[3]);

            var mesh = new Mesh { name = "Hatsu blade" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            bladeCache[key] = mesh;
            return mesh;
        }
    }
}
