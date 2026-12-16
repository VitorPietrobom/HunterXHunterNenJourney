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
            ["twinblade"] = "a blade off each end of a short pole", ["trident"] = "three prongs on a long shaft",
            ["mace"] = "a spiked ball on a haft", ["claws"] = "three blades out past the knuckles",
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
            /// <summary>
            /// How heavy it feels, 0 (a dagger) .. 1 (a hammer): a deeper wind-up, a longer follow-through, a harder
            /// impact and a lower whoosh.
            /// </summary>
            public float heft;
            /// <summary>Worn on the fist (claws): punches stay punches, the weapon only lengthens and sharpens them.</summary>
            public bool fist;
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

        // Ready stances, relative to the shoulder in the chest's own frame (x out to the weapon side, y up, z the way the
        // chest faces; tuned on a 0.5 m arm). One hand: the fist in front of the hip on its own side, the blade up, forward
        // and a little out, clear of the body. Two hands: both fists in front of the middle, the blade up and off to the weapon side (clear of the face).
        static readonly Vector3 HighGuard = new Vector3(0.3f, 0.5f, 0.8f), OneHandGuard = new Vector3(0.06f, -0.3f, 0.26f),
            TwoHandHigh = new Vector3(0.4f, 0.7f, 0.6f), TwoHandGuard = new Vector3(-0.12f, -0.32f, 0.3f);

        public static readonly Dictionary<string, Profile> Profiles = new Dictionary<string, Profile>
        {
            ["sword"] = new Profile { heft = 0.4f, mainHold = 0.03f, speed = 1f, damage = 1.15f, guardDir = HighGuard, guardHand = OneHandGuard,
                lights = new[] { DiagonalDown, DiagonalUp }, heavy = Overhead },
            ["greatsword"] = new Profile { heft = 0.85f, twoHanded = true, mainHold = 0.09f, offHold = -0.11f, speed = 0.8f, damage = 1.35f, stagger = 0.25f,
                guardDir = TwoHandHigh, guardHand = TwoHandGuard, lights = new[] { DiagonalDown, DiagonalUp }, heavy = Overhead },
            ["dagger"] = new Profile { heft = 0f, mainHold = 0f, speed = 1.3f, damage = 1f, guardDir = new Vector3(0f, 0.2f, 1f), guardHand = OneHandGuard,
                lights = new[] { Thrust, DiagonalDown }, heavy = Thrust },
            ["katana"] = new Profile { heft = 0.35f, twoHanded = true, mainHold = 0.08f, offHold = -0.09f, speed = 1.1f, damage = 1.2f,
                guardDir = TwoHandHigh, guardHand = TwoHandGuard, lights = new[] { DiagonalDown, DiagonalUp }, heavy = Overhead },
            ["rapier"] = new Profile { heft = 0.1f, mainHold = 0f, speed = 1.2f, damage = 1.1f, guardDir = new Vector3(0f, 0.25f, 1f), guardHand = OneHandGuard,
                lights = new[] { Thrust }, heavy = Thrust },
            ["spear"] = new Profile { heft = 0.45f, twoHanded = true, mainHold = 0.2f, offHold = -0.25f, speed = 0.95f, damage = 1.2f,
                guardDir = new Vector3(0f, 0.12f, 1f), guardHand = new Vector3(-0.1f, -0.4f, 0.2f), lights = new[] { Thrust }, heavy = Sweep },
            ["axe"] = new Profile { heft = 0.6f, mainHold = -0.06f, speed = 0.85f, damage = 1.3f, stagger = 0.2f, guardDir = HighGuard, guardHand = OneHandGuard,
                lights = new[] { DiagonalDown, DiagonalUp }, heavy = Overhead },
            ["hammer"] = new Profile { heft = 1f, twoHanded = true, mainHold = 0.04f, offHold = -0.11f, speed = 0.7f, damage = 1.35f, stagger = 0.45f,
                guardDir = new Vector3(0.5f, 0.45f, 0.75f), guardHand = TwoHandGuard, lights = new[] { DiagonalDown, DiagonalUp }, heavy = Overhead },
            ["scythe"] = new Profile { heft = 0.65f, twoHanded = true, mainHold = 0.35f, offHold = -0.12f, speed = 0.85f, damage = 1.25f, edgeSign = -1f,
                guardDir = new Vector3(0.5f, 0.75f, 0.4f), guardHand = TwoHandGuard, lights = new[] { Sweep, SweepBack }, heavy = Sweep },
            ["staff"] = new Profile { heft = 0.3f, twoHanded = true, mainHold = 0.22f, offHold = -0.22f, speed = 1.1f, damage = 1f, stagger = 0.2f,
                guardDir = new Vector3(-0.35f, 0.35f, 0.85f), guardHand = TwoHandGuard, lights = new[] { Sweep, SweepBack, Thrust }, heavy = Overhead },
            ["twinblade"] = new Profile { heft = 0.45f, twoHanded = true, mainHold = 0.09f, offHold = -0.18f, speed = 1.05f, damage = 1.2f,
                guardDir = new Vector3(-0.3f, 0.45f, 0.85f), guardHand = TwoHandGuard, lights = new[] { Sweep, DiagonalUp, SweepBack }, heavy = Sweep },
            ["trident"] = new Profile { heft = 0.55f, twoHanded = true, mainHold = 0.2f, offHold = -0.25f, speed = 0.9f, damage = 1.25f, stagger = 0.15f,
                guardDir = new Vector3(0f, 0.12f, 1f), guardHand = new Vector3(-0.1f, -0.4f, 0.2f), lights = new[] { Thrust }, heavy = Overhead },
            ["mace"] = new Profile { heft = 0.75f, mainHold = -0.04f, speed = 0.85f, damage = 1.3f, stagger = 0.35f, guardDir = HighGuard,
                guardHand = OneHandGuard, lights = new[] { DiagonalDown, DiagonalUp }, heavy = Overhead },
            ["claws"] = new Profile { heft = 0.15f, fist = true, speed = 1.15f, damage = 1.25f, guardDir = HighGuard, guardHand = OneHandGuard,
                lights = new[] { Thrust }, heavy = Thrust },
        };

        static readonly Dictionary<string, Profile> mixed = new Dictionary<string, Profile>();

        /// <summary>
        /// A head on another weapon's hilt is held like the hilt (one hand or two, how far up the shaft) and swung like
        /// the head (a blade cuts, a point thrusts); its weight and bite fall between the two.
        /// </summary>
        static Profile Mixed(string kind, string head, string hilt)
        {
            if (mixed.TryGetValue(kind, out var known)) return known;
            var h = Profiles[hilt];
            var b = Profiles[head];
            bool pole = !ShortGrips.Contains(hilt);
            var p = new Profile
            {
                kind = kind, twoHanded = h.twoHanded, mainHold = h.mainHold, offHold = h.offHold, guardDir = h.guardDir, guardHand = h.guardHand,
                edgeSign = b.edgeSign, speed = (h.speed + b.speed) * 0.5f, damage = Mathf.Max(h.damage, b.damage),
                stagger = Mathf.Max(h.stagger, b.stagger), heft = Mathf.Clamp01((h.heft + b.heft) * 0.5f + (pole ? 0.1f : 0f)),
                // A blade on a pole sweeps (a naginata, a glaive); a point anywhere still thrusts.
                lights = pole && b.lights[0].kind == MoveKind.Slash ? new[] { Sweep, DiagonalDown, SweepBack } : b.lights,
                heavy = b.heavy,
            };
            mixed[kind] = p;
            return p;
        }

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
            // In hand space, scaled to the bone's own units. Best: the middle of the hand's own mesh (a modelled fist
            // closes round that point), a touch palm-side. Failing that, from the hand's end bone; failing that, a third
            // of a forearm out.
            if (MeshCenter(anim, hand, out var middle, out float thickness))
                return new Fist { thumb = thumb, fingers = fingers, center = middle + palm * thickness * 0.12f };
            // Next best: the bone at the end of the hand (the knuckles); a fist closes half-way along it.
            float reach = 0f;
            foreach (Transform child in hand) reach = Mathf.Max(reach, Vector3.Dot(child.localPosition, fingers));
            if (reach > 1e-3f)
                return new Fist { thumb = thumb, fingers = fingers, center = fingers * reach * 0.5f + palm * reach * 0.11f };
            float forearm = (hand.position - lower.position).magnitude;
            Vector3 lossy = hand.lossyScale;
            float unit = Mathf.Max(1e-4f, (Mathf.Abs(lossy.x) + Mathf.Abs(lossy.y) + Mathf.Abs(lossy.z)) / 3f);
            return new Fist { thumb = thumb, fingers = fingers, center = (fingers * 0.32f + palm * 0.12f) * forearm / unit };
        }

        /// <summary>
        /// The middle of everything skinned (mostly) to <paramref name="hand"/>, in the bone's own space, and how thick
        /// it is: where a weapon's grip goes through a modelled fist.
        /// </summary>
        static bool MeshCenter(Animator anim, Transform hand, out Vector3 middle, out float thickness)
        {
            middle = Vector3.zero;
            thickness = 0f;
            Vector3 sum = Vector3.zero, min = Vector3.one * float.MaxValue, max = Vector3.one * float.MinValue;
            int count = 0;
            foreach (var skin in anim.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = skin.sharedMesh;
                int bone = skin.bones != null ? System.Array.IndexOf(skin.bones, hand) : -1;
                if (mesh == null || bone < 0 || !mesh.isReadable || bone >= mesh.bindposes.Length) continue;
                var weights = mesh.boneWeights;
                if (weights.Length == 0) continue;
                var verts = mesh.vertices;
                var bind = mesh.bindposes[bone];
                for (int i = 0; i < weights.Length; i++)
                {
                    var w = weights[i];
                    float on = (w.boneIndex0 == bone ? w.weight0 : 0f) + (w.boneIndex1 == bone ? w.weight1 : 0f)
                               + (w.boneIndex2 == bone ? w.weight2 : 0f) + (w.boneIndex3 == bone ? w.weight3 : 0f);
                    if (on < 0.6f) continue;
                    Vector3 p = bind.MultiplyPoint3x4(verts[i]);
                    sum += p;
                    min = Vector3.Min(min, p);
                    max = Vector3.Max(max, p);
                    count++;
                }
            }
            if (count < 12) return false;
            middle = sum / count;
            Vector3 size = max - min;
            thickness = Mathf.Min(size.x, Mathf.Min(size.y, size.z));
            return true;
        }

        public static Profile ProfileFor(string kind)
        {
            if (kind == null) return null;
            if (Profiles.TryGetValue(kind, out var p)) return p;
            return Split(kind, out string head, out string hilt) ? Mixed(kind, head, hilt) : null;
        }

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
        /// A weapon of the script's own design, on a real hilt: its own blade drawn as a silhouette, and/or extra pieces
        /// (fins, teeth, spikes, eyes, gems) placed along it. Measured in metres from where the head sits (the top of the
        /// guard): along = out toward the point, across = toward the cutting edge (negative: the spine), side = out of the
        /// flat of the blade.
        /// </summary>
        public class Design
        {
            /// <summary>The blade's silhouette, { along, across } points; replaces the hilt's own head.</summary>
            public List<Vector2> outline;
            public float thickness = 0.02f;
            public readonly List<Piece> pieces = new List<Piece>();
        }

        public class Piece
        {
            /// <summary>cone (a tooth or spike, standing on its base), cylinder (a rod), sphere, cube, or null for an outline.</summary>
            public string shape;
            public List<Vector2> outline;
            /// <summary>Where it sits: (side, across, along).</summary>
            public Vector3 at;
            /// <summary>Which way a cone or cylinder points, in the same (side, across, along) frame.</summary>
            public Vector3 dir = Vector3.up;
            /// <summary>Its extent: along its own length (or along the weapon), across it, and through the flat.</summary>
            public float length = 0.05f, width = 0.05f, depth = 0.05f;
            /// <summary>A copy on the other face of the blade too (eyes, side fins).</summary>
            public bool mirror;
            /// <summary>Painted like the blade, guard, handle, or as a glowing edge; color overrides the colour.</summary>
            public string paint;
            public Color? color;
        }

        public static readonly string[] PieceShapes = { "cone", "cylinder", "sphere", "cube" };

        /// <summary>
        /// Builds <paramref name="kind"/> onto a construct (made with no body of its own) at <paramref name="scale"/>.
        /// Returns how far it reaches from the grip, in metres, or a negative number for an unknown kind.
        /// </summary>
        public static float Build(HatsuConstruct c, string kind, float scale, Tuning t, Color blade, Color handle, Color guard) =>
            Build(c, kind, scale, t, blade, handle, guard, default);

        public static float Build(HatsuConstruct c, string kind, float scale, Tuning t, Color blade, Color handle, Color guard, Look look) =>
            Build(c, kind, scale, t, blade, handle, guard, look, null);

        public static float Build(HatsuConstruct c, string kind, float scale, Tuning t, Color blade, Color handle, Color guard, Look look,
            Design design)
        {
            if (!Split(kind, out string head, out string hilt)) return -1f;
            var b = new Builder(c, scale, blade, handle, guard, look);
            if (design != null && design.outline != null) head = hilt; // its own blade replaces the head
            float m = Handle(b, hilt, head, t);
            if (m < -10f) return -1f;
            if (design != null && (design.outline != null || design.pieces.Count > 0))
            {
                // Its own blade (or the hilt's own head) with its pieces, at both ends of a twin blade.
                float far = 0f;
                for (int end = 0; end < (hilt == "twinblade" ? 2 : 1); end++)
                {
                    b.flip = end == 1;
                    far = design.outline != null ? b.Silhouette(design.outline, m, design.thickness) : Head(b, head, m, t);
                    foreach (var piece in design.pieces) far = Mathf.Max(far, b.Piece(piece, m));
                }
                b.flip = false;
                return far;
            }
            // A head that reaches back past where it sits (an axe's beard, a mace's ball) on a short grip gets a neck.
            if (head != hilt && ShortGrips.Contains(hilt) && Rear(head, t) > 0f)
            {
                float neck = m + Rear(head, t) + 0.03f;
                b.Cylinder(m - 0.01f, neck + 0.02f, 0.034f, b.handle);
                m = neck;
            }
            float reach = Head(b, head, m, t);
            if (hilt == "twinblade")
            {
                // The same head again off the other end, pointing the other way.
                b.flip = true;
                Head(b, head, m, t);
                b.flip = false;
            }
            return reach;
        }

        /// <summary>Hilts that end in a hand's width of grip (a head that reaches back needs a neck on these).</summary>
        static readonly HashSet<string> ShortGrips = new HashSet<string> { "sword", "greatsword", "dagger", "katana", "rapier", "claws" };

        /// <summary>
        /// A kind is a plain name ('sword') or a head on another weapon's hilt ('katana+spear', a naginata). Claws
        /// only come whole.
        /// </summary>
        public static bool Split(string kind, out string head, out string hilt)
        {
            head = hilt = null;
            if (string.IsNullOrEmpty(kind)) return false;
            int plus = kind.IndexOf('+');
            head = plus < 0 ? kind : kind.Substring(0, plus).Trim();
            hilt = plus < 0 ? kind : kind.Substring(plus + 1).Trim();
            if (!Kinds.ContainsKey(head) || !Kinds.ContainsKey(hilt)) return false;
            return head == hilt || (head != "claws" && hilt != "claws");
        }

        public static bool IsKind(string kind) => Split(kind, out _, out _);

        /// <summary>How far a head reaches back behind the point it's mounted at.</summary>
        static float Rear(string head, Tuning t) => head switch
        {
            "axe" => 0.17f, "hammer" => 0.07f, "mace" => 0.1f * t.width, "scythe" => 0.12f, _ => 0f,
        };

        /// <summary>Builds the grip, guard and shaft of <paramref name="hilt"/>; returns where its head sits.</summary>
        static float Handle(Builder b, string hilt, string head, Tuning t)
        {
            float L = t.length, W = t.width;
            switch (hilt)
            {
                case "sword":
                    b.Cylinder(-0.1f, 0.1f, 0.034f, b.handle);
                    b.Ring(-0.045f, 0.04f);
                    b.Ring(0.045f, 0.04f);
                    b.Ball(-0.125f, 0.062f, b.guard);
                    b.Box(new Vector3(0f, 0f, 0.115f), new Vector3(0.04f, 0.27f, 0.035f), b.guard);
                    b.Ball(new Vector3(0f, 0.135f, 0.115f), 0.045f, b.guard); // the guard's finials
                    b.Ball(new Vector3(0f, -0.135f, 0.115f), 0.045f, b.guard);
                    return 0.13f;
                case "greatsword":
                    b.Cylinder(-0.18f, 0.18f, 0.042f, b.handle);
                    b.Ring(-0.06f, 0.05f);
                    b.Ring(0.06f, 0.05f);
                    b.Ball(-0.21f, 0.08f, b.guard);
                    b.Box(new Vector3(0f, 0f, 0.2f), new Vector3(0.055f, 0.42f, 0.05f), b.guard);
                    return 0.22f;
                case "dagger":
                    b.Cylinder(-0.06f, 0.06f, 0.03f, b.handle);
                    b.Ball(-0.075f, 0.045f, b.guard);
                    b.Box(new Vector3(0f, 0f, 0.07f), new Vector3(0.03f, 0.13f, 0.03f), b.guard);
                    return 0.085f;
                case "katana":
                    b.Cylinder(-0.15f, 0.15f, 0.034f, b.handle);
                    for (int i = 0; i < 5; i++) b.Ring(-0.12f + i * 0.06f, 0.038f); // the wrapped grip
                    b.Cylinder(-0.165f, -0.15f, 0.04f, b.guard);
                    b.Disc(0.16f, 0.1f, b.guard);
                    b.Cylinder(0.165f, 0.2f, 0.03f, b.guard); // the collar
                    return 0.2f;
                case "rapier":
                    b.Cylinder(-0.09f, 0.09f, 0.028f, b.handle);
                    b.Ball(-0.11f, 0.05f, b.guard);
                    b.Box(new Vector3(0f, 0f, 0.1f), new Vector3(0.025f, 0.22f, 0.025f), b.guard);
                    b.Torus(0.035f, 0.13f, b.guard); // the knuckle loop round the hand
                    return 0.11f;
                case "spear":
                case "trident":
                    b.Cylinder(-0.55f, 1.05f * L, 0.034f, b.handle);
                    b.Ball(-0.56f, 0.05f, b.guard);
                    b.Cylinder(1.02f * L, 1.09f * L, 0.05f, b.guard);
                    return 1.08f * L;
                case "axe":
                case "mace":
                {
                    bool mace = hilt == "mace";
                    float m = (mace ? 0.48f : 0.5f) * L;
                    // The haft runs on through an axe's eye; under anything else it stops where the head sits.
                    b.Cylinder(-0.14f, head == "axe" || head == "hammer" ? m + 0.12f * L : m, mace ? 0.036f : 0.04f, b.handle);
                    b.Ball(-0.15f, 0.05f, b.guard);
                    if (mace) b.Ring(0.02f, 0.044f);
                    return m;
                }
                case "hammer":
                    b.Cylinder(-0.15f, 0.55f * L, 0.04f, b.handle);
                    b.Ball(-0.16f, 0.05f, b.guard);
                    return 0.58f * L;
                case "scythe":
                {
                    float top = 1f * L;
                    b.Cylinder(-0.4f, top, 0.034f, b.handle);
                    b.Cylinder(top - 0.06f, top + 0.02f, 0.05f, b.guard);
                    return top;
                }
                case "staff":
                    b.Cylinder(-0.75f * L, 0.75f * L, 0.04f, b.handle);
                    b.Ball(-0.78f * L, 0.08f * W, b.blade);
                    b.Cylinder(-0.72f * L, -0.66f * L, 0.056f, b.guard);
                    b.Cylinder(0.66f * L, 0.72f * L, 0.056f, b.guard);
                    return 0.78f * L;
                case "twinblade":
                    b.Cylinder(-0.42f * L, 0.42f * L, 0.036f, b.handle);
                    b.Ring(-0.08f, 0.042f);
                    b.Ring(0.08f, 0.042f);
                    b.Ring(0f, 0.042f);
                    b.Box(new Vector3(0f, 0f, 0.43f * L), new Vector3(0.035f, 0.16f, 0.03f), b.guard);
                    b.Box(new Vector3(0f, 0f, -0.43f * L), new Vector3(0.035f, 0.16f, 0.03f), b.guard);
                    return 0.45f * L;
                case "claws":
                    // A band across the back of the fist; the claws come out past the knuckles (along +Y).
                    b.Box(new Vector3(0f, 0.05f, 0f), new Vector3(0.05f, 0.05f, 0.11f), b.handle);
                    b.Box(new Vector3(0f, 0.08f, 0f), new Vector3(0.03f, 0.02f, 0.12f), b.guard);
                    return 0.09f;
                default:
                    return -100f;
            }
        }

        /// <summary>Builds the business end of <paramref name="head"/> from <paramref name="m"/>; returns how far it reaches.</summary>
        static float Head(Builder b, string head, float m, Tuning t)
        {
            float L = t.length, W = t.width;
            switch (head)
            {
                case "sword":
                    b.Fuller(m, 0.8f * L * 0.7f, 0.018f, t.curve);
                    return b.Blade(m, 0.8f * L, 0.075f * W, 0.018f, 0.15f, 0.8f, t.curve);
                case "greatsword":
                    b.Box(new Vector3(0f, 0f, m + 0.05f), new Vector3(0.035f, 0.15f, 0.09f), b.guard); // the ricasso collar
                    b.Fuller(m + 0.08f, 1.25f * L * 0.65f, 0.026f, t.curve);
                    return b.Blade(m, 1.25f * L, 0.12f * W, 0.026f, 0.22f, 0.85f, t.curve);
                case "dagger":
                    return b.Blade(m, 0.3f * L, 0.05f * W, 0.014f, 0.1f, 0.75f, t.curve);
                case "katana":
                    return b.Blade(m, 0.95f * L, 0.036f * W, 0.012f, 0.09f, 0.9f, t.curve != 0f ? t.curve : -0.07f);
                case "rapier":
                    return b.Blade(m, 0.95f * L, 0.022f * W, 0.012f, 0.12f, 0.6f, t.curve);
                case "spear":
                    return b.Blade(m, 0.32f, 0.09f * W, 0.024f, 0.17f, 0.9f, t.curve);
                case "trident":
                {
                    // A crossbar and three prongs; the middle one longest.
                    float spread = 0.1f * W;
                    b.Box(new Vector3(0f, 0f, m + 0.02f), new Vector3(0.03f, spread * 2f + 0.03f, 0.03f), b.guard);
                    b.Cylinder(m + 0.02f, m + 0.08f, 0.022f, b.blade, new Vector3(0f, spread, 0f));
                    b.Cylinder(m + 0.02f, m + 0.08f, 0.022f, b.blade, new Vector3(0f, -spread, 0f));
                    b.Blade(m + 0.07f, 0.24f, 0.04f * W, 0.016f, 0.08f, 0.8f, 0f, new Vector3(0f, spread, 0f));
                    b.Blade(m + 0.07f, 0.24f, 0.04f * W, 0.016f, 0.08f, 0.8f, 0f, new Vector3(0f, -spread, 0f));
                    return b.Blade(m + 0.02f, 0.34f, 0.045f * W, 0.018f, 0.09f, 0.8f, 0f);
                }
                case "axe":
                {
                    float z = m;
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
                    float z = m;
                    b.Box(new Vector3(0f, 0f, z), new Vector3(0.13f, 0.3f * W, 0.13f), b.blade);
                    b.DiscAcross(new Vector3(0f, 0.155f * W, z), 0.16f, b.guard);
                    b.DiscAcross(new Vector3(0f, -0.155f * W, z), 0.16f, b.guard);
                    b.Box(new Vector3(0f, 0f, z), new Vector3(0.14f, 0.06f, 0.14f), b.guard); // the band
                    return z + 0.1f;
                }
                case "mace":
                {
                    // A flanged ball studded with spikes all round.
                    float r = 0.085f * W, z = m + r * 0.6f;
                    b.Ball(z, r * 2f, b.blade);
                    b.Cylinder(m - 0.03f, m + 0.02f, 0.05f, b.guard); // the collar
                    var dirs = new[]
                    {
                        Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward,
                        new Vector3(1f, 1f, 0.6f), new Vector3(-1f, 1f, 0.6f), new Vector3(1f, -1f, 0.6f), new Vector3(-1f, -1f, 0.6f),
                    };
                    foreach (var d in dirs) b.Spike(new Vector3(0f, 0f, z) + d.normalized * r * 0.85f, d.normalized, 0.07f * W, 0.035f * W);
                    return z + r + 0.06f;
                }
                case "scythe":
                {
                    float top = m;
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
                    b.Ball(m, 0.08f * W, b.blade);
                    return m + 0.07f;
                case "twinblade":
                    b.Fuller(m, 0.62f * L * 0.7f, 0.018f, t.curve);
                    return b.Blade(m, 0.62f * L, 0.065f * W, 0.018f, 0.14f, 0.75f, t.curve);
                case "claws":
                {
                    // Three blades out past the knuckles, side by side along the row of knuckles (Z).
                    float reach = 0f;
                    for (int i = -1; i <= 1; i++)
                        reach = Mathf.Max(reach, b.Claw(new Vector3(0f, m, i * 0.035f), (i == 0 ? 0.3f : 0.26f) * L, 0.035f * W));
                    return reach;
                }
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

            /// <summary>When set, everything goes on turned half round (pointing down -Z): the far end of a twin blade.</summary>
            public bool flip;

            void Add(string shape, Mesh mesh, Vector3 at, Vector3 size, Vector3 euler, Paint paint)
            {
                if (flip)
                {
                    at = new Vector3(-at.x, at.y, -at.z);
                    euler = (Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(euler)).eulerAngles;
                }
                c.AddPart(shape, mesh, at, size, euler, paint.color, paint.look);
            }

            /// <summary>A rod along Z from <paramref name="z0"/> to <paramref name="z1"/>.</summary>
            public void Cylinder(float z0, float z1, float diameter, Paint paint) => Cylinder(z0, z1, diameter, paint, Vector3.zero);

            public void Cylinder(float z0, float z1, float diameter, Paint paint, Vector3 offset) =>
                Add("cylinder", null, (new Vector3(0f, 0f, (z0 + z1) * 0.5f) + offset) * s, new Vector3(diameter, z1 - z0, diameter) * s,
                    new Vector3(90f, 0f, 0f), paint);

            /// <summary>A cone standing out from <paramref name="at"/> along <paramref name="dir"/> (a mace's stud).</summary>
            public void Spike(Vector3 at, Vector3 dir, float length, float diameter) =>
                Add("cone", null, at * s, new Vector3(diameter, length, diameter) * s, // the cone stands on its base
                    Quaternion.FromToRotation(Vector3.up, dir).eulerAngles, blade);

            /// <summary>A claw from <paramref name="at"/> out along +Y, its edges facing ±X (the way a punch drives it).</summary>
            public float Claw(Vector3 at, float length, float width)
            {
                var mesh = BladeMesh(length, width, 0.012f, Mathf.Min(0.09f, length * 0.4f), 0.55f, 0.08f);
                // The blade mesh runs along +Z with edges on ±Y: turned so it runs along +Y, edges on ±Z... then a quarter
                // round its own length so the edges face the way the fist moves.
                var turn = Quaternion.Euler(-90f, 0f, 0f) * Quaternion.Euler(0f, 0f, 90f);
                Add(null, mesh, at * s, Vector3.one * s, turn.eulerAngles, blade);
                if (edges)
                {
                    var line = BladeEdge(length, width, Mathf.Min(0.09f, length * 0.4f), 0.55f, 0.08f, -1f);
                    var upper = BladeEdge(length, width, Mathf.Min(0.09f, length * 0.4f), 0.55f, 0.08f, 1f);
                    upper.RemoveAt(upper.Count - 1);
                    upper.Reverse();
                    line.AddRange(upper);
                    var tube = TubeMesh(line, Mathf.Clamp(width * 0.06f, 0.0025f, 0.006f));
                    if (tube != null) Add(null, tube, at * s, Vector3.one * s, turn.eulerAngles, edge);
                }
                return at.y + length;
            }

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

            /// <summary>
            /// The script's own blade: a flat silhouette of { along, across } points from <paramref name="m"/>, with the
            /// glowing line all round it. Returns how far it reaches.
            /// </summary>
            public float Silhouette(List<Vector2> points, float m, float thickness)
            {
                var shifted = new Vector2[points.Count];
                float reach = m;
                for (int i = 0; i < points.Count; i++)
                {
                    shifted[i] = new Vector2(points[i].x + m, points[i].y);
                    reach = Mathf.Max(reach, shifted[i].x);
                }
                Outline(shifted, thickness, blade);
                var loop = new Vector2[shifted.Length + 1];
                shifted.CopyTo(loop, 0);
                loop[shifted.Length] = shifted[0];
                Edge(loop, Mathf.Clamp(thickness * 0.3f, 0.0025f, 0.007f));
                return reach;
            }

            /// <summary>One of the script's own pieces (and its mirror image); returns how far out along the weapon it reaches.</summary>
            public float Piece(Piece p, float m)
            {
                var paint = p.paint switch { "guard" => guard, "handle" => handle, "edge" => edge, "glow" => edge, _ => blade };
                if (p.color.HasValue) paint = new Paint(p.color.Value, paint.look);
                float reach = 0f;
                for (int k = 0; k < (p.mirror ? 2 : 1); k++)
                {
                    Vector3 at = p.at + new Vector3(0f, 0f, m), dir = p.dir.sqrMagnitude > 1e-6f ? p.dir.normalized : Vector3.up;
                    if (k == 1)
                    {
                        at.x = -at.x;
                        dir.x = -dir.x;
                    }
                    var turn = Quaternion.FromToRotation(Vector3.up, dir).eulerAngles;
                    switch (p.shape)
                    {
                        case "cone":
                            Add("cone", null, at * s, new Vector3(p.width, p.length, p.width) * s, turn, paint);
                            reach = Mathf.Max(reach, at.z + Mathf.Max(0f, dir.z) * p.length);
                            break;
                        case "cylinder":
                            Add("cylinder", null, (at + dir * p.length * 0.5f) * s, new Vector3(p.width, p.length, p.width) * s, turn, paint);
                            reach = Mathf.Max(reach, at.z + Mathf.Max(0f, dir.z) * p.length);
                            break;
                        case "sphere":
                        case "cube":
                            Add(p.shape, null, at * s, new Vector3(p.depth, p.width, p.length) * s, Vector3.zero, paint);
                            reach = Mathf.Max(reach, at.z + p.length * 0.5f);
                            break;
                        default:
                        {
                            if (p.outline == null) break;
                            var pts = new Vector2[p.outline.Count];
                            for (int i = 0; i < pts.Length; i++)
                            {
                                pts[i] = new Vector2(p.outline[i].x + at.z, p.outline[i].y + at.y);
                                reach = Mathf.Max(reach, pts[i].x);
                            }
                            var mesh = SlabMesh(pts, Mathf.Max(0.005f, p.depth));
                            if (mesh != null) Add(null, mesh, new Vector3(at.x, 0f, 0f) * s, Vector3.one * s, new Vector3(0f, -90f, 0f), paint);
                            break;
                        }
                    }
                }
                return reach;
            }

            /// <summary>A flat shape drawn with x along the weapon (Z) and y across it (Y), thickened along X.</summary>
            public void Outline(Vector2[] points, float depth, Paint paint)
            {
                var mesh = SlabMesh(points, depth);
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
            public float Blade(float z, float length, float width, float thickness, float tip, float taper, float curve) =>
                Blade(z, length, width, thickness, tip, taper, curve, Vector3.zero);

            public float Blade(float z, float length, float width, float thickness, float tip, float taper, float curve, Vector3 offset)
            {
                tip = Mathf.Min(tip, length * 0.5f);
                var mesh = BladeMesh(length, width, thickness, tip, taper, curve);
                Add(null, mesh, (new Vector3(0f, 0f, z) + offset) * s, Vector3.one * s, Vector3.zero, blade);
                if (edges)
                {
                    // Both edges as one line: up one side to the point and back down the other.
                    var line = BladeEdge(length, width, tip, taper, curve, -1f);
                    var upper = BladeEdge(length, width, tip, taper, curve, 1f);
                    upper.RemoveAt(upper.Count - 1); // the point is already there
                    upper.Reverse();
                    line.AddRange(upper);
                    EdgeAlong(line, Mathf.Clamp(width * 0.06f, 0.0025f, 0.008f), new Vector3(0f, 0f, z) + offset);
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

        /// <summary>
        /// A flat shape thickened to <paramref name="depth"/> (along Z), flat-shaded: its faces and sides each get their own
        /// corners, so both faces light properly (a shared corner averages the faces' normals away and turns them black).
        /// </summary>
        public static Mesh SlabMesh(IList<Vector2> outline, float depth)
        {
            int n = outline.Count;
            if (n < 3) return null;
            var cut = HatsuConstruct.Triangulate(outline);
            if (cut == null) return null;
            float h = Mathf.Max(0.005f, depth) * 0.5f;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            // Both windings, each with its own corners: whichever side the shader culls, the outside shows lit.
            void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                int k = verts.Count;
                verts.Add(a);
                verts.Add(b);
                verts.Add(c);
                verts.Add(a);
                verts.Add(c);
                verts.Add(b);
                for (int i = 0; i < 6; i++) tris.Add(k + i);
            }
            Vector3 P(int i, float z) => new Vector3(outline[i].x, outline[i].y, z);
            for (int i = 0; i < cut.Count; i += 3)
            {
                Tri(P(cut[i], h), P(cut[i + 1], h), P(cut[i + 2], h));
                Tri(P(cut[i], -h), P(cut[i + 1], -h), P(cut[i + 2], -h));
            }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Tri(P(i, -h), P(j, -h), P(j, h));
                Tri(P(i, -h), P(j, h), P(i, h));
            }
            var mesh = new Mesh { name = "Hatsu slab" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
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
