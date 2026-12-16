using System.Collections.Generic;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Swings a conjured weapon held in the fist. At rest the Hunter stands guard with it; light and heavy attacks
    /// become the weapon's cuts and thrusts (HatsuWeapons.Move), driven by two-bone IK on the arm over whatever the
    /// body animation is doing. Two-handed weapons bring the other hand onto the grip. A streak of light follows the
    /// blade through each swing.
    /// </summary>
    [DefaultExecutionOrder(275)] // after the Animator and HatsuMotion (250), before held constructs place themselves (300)
    public class WeaponSwing : MonoBehaviour
    {
        PlayerContext player;
        HatsuRuntime hatsu;
        HatsuConstruct lastWeapon;
        float weight;

        /// <summary>Where the main fist is, where the blade points and which way its edge faces, in body space.</summary>
        struct Pose
        {
            public Vector3 fist, dir, edge;

            public static Pose Blend(Pose a, Pose b, float t) => new Pose
            {
                fist = Vector3.Lerp(a.fist, b.fist, t),
                dir = Vector3.Slerp(a.dir, b.dir, t).normalized,
                edge = Vector3.Slerp(a.edge, b.edge, t).normalized,
            };
        }

        void Awake()
        {
            player = GetComponent<PlayerContext>();
            hatsu = GetComponent<HatsuRuntime>();
        }

        void OnDestroy()
        {
            if (streakObject != null) Destroy(streakObject);
        }

        void LateUpdate()
        {
            var weapon = hatsu != null ? hatsu.HeldWeapon : null;
            if (lastWeapon != null && lastWeapon != weapon && lastWeapon.Alive) lastWeapon.SwingEdge = null;
            lastWeapon = weapon;
            Drive(weapon);
            DrawStreak();
        }

        void Drive(HatsuConstruct weapon)
        {
            var anim = player != null && player.Animation != null ? player.Animation.Animator : null;
            var profile = weapon != null ? HatsuWeapons.ProfileFor(weapon.WeaponKind) : null;
            if (profile == null || anim == null || !anim.isHuman || !anim.enabled || profile.fist)
            {
                weight = 0f; // claws ride the fist: the punches stay the body's own
                if (weapon != null && weapon.Alive) weapon.SwingEdge = null;
                return;
            }
            var combat = player.Combat;
            bool right = weapon.HeldBone == anim.GetBoneTransform(HumanBodyBones.RightHand);
            float side = right ? 1f : -1f;
            var upper = anim.GetBoneTransform(right ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm);
            var lower = anim.GetBoneTransform(right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
            var hand = weapon.HeldBone;
            if (upper == null || lower == null) return;

            // A Hatsu pose, the chant, a knock-down, or a punch (Ko) with the weapon in hand: let the body animation lead.
            var motion = anim.GetComponent<HatsuMotion>();
            bool punching = combat != null && combat.IsAttacking && (combat.CurrentWeapon != weapon || combat.CurrentWeaponMove == null);
            bool free = combat != null && !combat.IsDefeated && !combat.IsChargingRock && !punching && (motion == null || !motion.Playing);
            weight = Mathf.MoveTowards(weight, free ? 1f : 0f, Time.deltaTime / 0.15f);
            if (weight <= 0f)
            {
                weapon.SwingEdge = null;
                return;
            }

            var root = transform;
            Vector3 shoulder = root.InverseTransformPoint(upper.position);
            float arm = (lower.position - upper.position).magnitude + (hand.position - lower.position).magnitude;
            float k = arm / 0.5f; // offsets were tuned on a 0.5 m arm
            Vector3 Mirror(Vector3 v) => new Vector3(v.x * side, v.y, v.z);

            // Guard: in front of the chest the way the chest actually faces (fighting stances turn the body side-on), so the
            // weapon never ends up across the body. Cuts and thrusts below still go where the player faces.
            var otherUpper = anim.GetBoneTransform(right ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            var chest = Quaternion.identity;
            if (otherUpper != null)
            {
                Vector3 across = root.InverseTransformDirection(upper.position - otherUpper.position) * side; // toward the weapon side
                across.y = 0f;
                if (across.sqrMagnitude > 1e-6f) chest = Quaternion.FromToRotation(Vector3.right, across.normalized);
            }
            var guard = new Pose { fist = shoulder + chest * Mirror(profile.guardHand) * k, dir = (chest * Mirror(profile.guardDir)).normalized };
            guard.edge = Edge(guard.dir, Vector3.down);

            Pose pose = guard;
            bool sweeping = false;
            var move = combat != null && combat.IsAttacking && combat.CurrentWeapon == weapon ? combat.CurrentWeaponMove : null;
            if (move != null)
            {
                float e = combat.AttackElapsed, s = combat.StartupDuration;
                // The blade crosses the front of the body (the middle of its arc) right as the hit lands.
                float half = Mathf.Max(0.05f, Mathf.Min(s * 0.45f, 0.09f));
                float windEnd = s - half;
                float sweepEnd = s + half;
                // Heavy weapons hang in the follow-through before they're hauled back up.
                float holdEnd = sweepEnd + combat.RecoveryDuration * (0.25f + 0.4f * profile.heft);
                float end = s + combat.ActiveDuration + combat.RecoveryDuration;
                Vector3 pivot = profile.twoHanded ? new Vector3(0f, shoulder.y - 0.05f * k, shoulder.z + 0.05f * k) : shoulder;
                float reachOut = arm * (profile.twoHanded ? 0.62f : 0.8f);
                Pose At(float t) => MovePose(move, Mirror, pivot, reachOut, arm, t, profile.edgeSign);
                // The wind-up draws back past the start of the cut, further the heavier it is, and settles into it.
                float draw = -0.18f * profile.heft;
                if (e < windEnd)
                {
                    float w = e / Mathf.Max(0.01f, windEnd);
                    pose = w < 0.75f ? Pose.Blend(guard, At(draw), Smooth(w / 0.75f)) : Pose.Blend(At(draw), At(0f), Smooth((w - 0.75f) / 0.25f));
                }
                else if (e < sweepEnd)
                {
                    float u = (e - windEnd) / Mathf.Max(0.01f, sweepEnd - windEnd);
                    pose = At(u * u * (3f - 2f * u));
                    sweeping = true;
                }
                else if (e < holdEnd) pose = At(1f);
                else pose = Pose.Blend(At(1f), guard, Smooth((e - holdEnd) / Mathf.Max(0.01f, end - holdEnd)));
            }

            Vector3 fist = root.TransformPoint(pose.fist);
            Vector3 dir = root.TransformDirection(pose.dir);
            Vector3 edge = root.TransformDirection(pose.edge);
            Vector3 pole = upper.position + root.TransformDirection(Mirror(new Vector3(0.6f, -0.5f, -0.25f)));
            Place(weapon, upper, lower, hand, right, fist, dir, pole, out Vector3 placedFist, out Vector3 placedDir);
            Vector3 forearm = (hand.position - lower.position).normalized;
            weapon.SwingEdge = Vector3.Slerp(forearm, edge, weight);

            float unit = weapon.WeaponUnit;
            if (profile.twoHanded)
            {
                // The other hand further down the grip (or the shaft), thumb toward the tip as well.
                var oUpper = anim.GetBoneTransform(right ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                var oLower = anim.GetBoneTransform(right ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                var oHand = anim.GetBoneTransform(right ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                if (oUpper != null && oLower != null && oHand != null)
                {
                    Vector3 offFist = placedFist + placedDir * (weapon.GripOffset + profile.offHold * unit);
                    Vector3 oPole = oUpper.position + root.TransformDirection(Mirror(new Vector3(-0.6f, -0.5f, -0.25f)));
                    Place(null, oUpper, oLower, oHand, !right, offFist, placedDir, oPole, out _, out _);
                }
            }

            if (sweeping && (streak.Count == 0 || Time.time - streak[streak.Count - 1].time >= 0.004f))
            {
                Vector3 origin = placedFist + placedDir * weapon.GripOffset;
                float reach = weapon.WeaponReach * unit;
                // A heavy blow leaves a wider, brighter streak.
                bool heavy = move == profile.heavy;
                streak.Add(new Sample { a = origin + placedDir * reach * (heavy ? 0.12f : 0.3f), b = origin + placedDir * reach * (heavy ? 1.08f : 1f),
                    time = Time.time, heavy = heavy });
                streakColor = weapon.Tint;
            }
        }

        /// <summary>The cut or thrust at <paramref name="t"/> (0 wound up .. 1 followed through), in body space.</summary>
        static Pose MovePose(HatsuWeapons.Move move, System.Func<Vector3, Vector3> mirror, Vector3 pivot, float reachOut, float arm, float t, float edgeSign)
        {
            Vector3 from = mirror(move.from).normalized, to = mirror(move.to).normalized;
            if (move.kind == HatsuWeapons.MoveKind.Thrust)
            {
                Vector3 d = Vector3.Slerp(from, to, t).normalized;
                // (t below 0 is a deeper draw-back before the thrust.)
                return new Pose { fist = pivot + Vector3.forward * Mathf.Max(0.02f, Mathf.LerpUnclamped(0.15f, 0.85f, t)) * arm + Vector3.down * 0.08f * arm, dir = d, edge = Edge(d, Vector3.up) };
            }
            // t can run a little past 0 (a deeper wind-up) along the same arc.
            Vector3 now = Vector3.SlerpUnclamped(from, to, t).normalized;
            Vector3 ahead = Vector3.SlerpUnclamped(from, to, Mathf.Min(1f, t + 0.03f)) - Vector3.SlerpUnclamped(from, to, Mathf.Min(1f, t) - 0.03f);
            return new Pose { fist = pivot + now * reachOut, dir = now, edge = Edge(now, ahead * edgeSign) };
        }

        /// <summary><paramref name="want"/> made square to the blade (a fallback if it runs along it).</summary>
        static Vector3 Edge(Vector3 dir, Vector3 want)
        {
            var e = Vector3.ProjectOnPlane(want, dir);
            if (e.sqrMagnitude < 1e-6f) e = Vector3.ProjectOnPlane(Vector3.forward, dir);
            if (e.sqrMagnitude < 1e-6f) e = Vector3.ProjectOnPlane(Vector3.up, dir);
            return e.normalized;
        }

        static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// Moves one arm so its fist closes at <paramref name="fist"/> with the thumb side (the way a held weapon
        /// points) along <paramref name="dir"/>, blended over the animated pose by the current weight.
        /// </summary>
        void Place(HatsuConstruct weapon, Transform upper, Transform lower, Transform hand, bool right, Vector3 fist, Vector3 dir, Vector3 pole,
            out Vector3 placedFist, out Vector3 placedDir)
        {
            placedFist = fist;
            placedDir = dir;
            if (!HatsuWeapons.TryFist(player.Animation.Animator, right, out var frame)) return;

            Vector3 animK = hand.TransformDirection(frame.thumb);
            Vector3 animFist = hand.TransformPoint(frame.center);
            Vector3 targetFist = Vector3.Lerp(animFist, fist, weight);
            Vector3 targetK = Vector3.Slerp(animK, dir, weight).normalized;

            // The hand turns so the thumb side runs along the blade, the fingers in line with the arm.
            Vector3 along = Vector3.ProjectOnPlane(targetFist - upper.position, targetK);
            if (along.sqrMagnitude < 1e-6f) along = hand.TransformDirection(frame.fingers);
            var turned = Quaternion.LookRotation(targetK, along) * Quaternion.Inverse(Quaternion.LookRotation(frame.thumb, frame.fingers));
            Vector3 handTarget = targetFist - turned * Vector3.Scale(frame.center, hand.lossyScale);

            SolveTwoBone(upper, lower, hand, handTarget, pole);
            hand.rotation = turned;
            placedFist = hand.TransformPoint(frame.center);
            placedDir = hand.TransformDirection(frame.thumb);
        }

        /// <summary>Bends a shoulder-elbow-wrist chain so the wrist reaches <paramref name="target"/>, the elbow toward <paramref name="pole"/>.</summary>
        static void SolveTwoBone(Transform a, Transform b, Transform c, Vector3 target, Vector3 pole)
        {
            Vector3 A = a.position;
            float la = (b.position - A).magnitude, lb = (c.position - b.position).magnitude;
            Vector3 toTarget = target - A;
            if (la < 1e-4f || lb < 1e-4f || toTarget.sqrMagnitude < 1e-8f) return;
            float d = Mathf.Clamp(toTarget.magnitude, Mathf.Abs(la - lb) + 1e-3f, (la + lb) * 0.999f);
            Vector3 dirT = toTarget.normalized;
            float cos = Mathf.Clamp((la * la + d * d - lb * lb) / (2f * la * d), -1f, 1f);
            Vector3 bend = Vector3.ProjectOnPlane(pole - A, dirT);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(Vector3.down, dirT);
            bend.Normalize();
            Vector3 elbow = A + dirT * (la * cos) + bend * (la * Mathf.Sqrt(1f - cos * cos));
            a.rotation = Quaternion.FromToRotation(b.position - A, elbow - A) * a.rotation;
            b.rotation = Quaternion.FromToRotation(c.position - b.position, A + dirT * d - b.position) * b.rotation;
        }

        // ------------------------------------------------------------------ The streak behind the blade

        struct Sample
        {
            public Vector3 a, b;
            public float time;
            public bool heavy;
        }

        const float StreakLife = 0.16f;
        const int MaxSamples = 48;
        readonly List<Sample> streak = new List<Sample>();
        Color streakColor = Color.white;
        GameObject streakObject;
        Mesh streakMesh;
        MeshRenderer streakRenderer;
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        readonly List<int> tris = new List<int>();

        void DrawStreak()
        {
            streak.RemoveAll(s => Time.time - s.time > (s.heavy ? StreakLife * 1.6f : StreakLife));
            while (streak.Count > MaxSamples) streak.RemoveAt(0);
            if (streak.Count < 2)
            {
                if (streakRenderer != null) streakRenderer.enabled = false;
                return;
            }
            if (streakObject == null)
            {
                streakObject = new GameObject("Weapon streak");
                streakMesh = new Mesh { name = "Weapon streak" };
                streakMesh.MarkDynamic();
                streakObject.AddComponent<MeshFilter>().sharedMesh = streakMesh;
                streakRenderer = streakObject.AddComponent<MeshRenderer>();
                streakRenderer.sharedMaterial = HatsuFx.LineMaterial();
                streakRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                streakRenderer.receiveShadows = false;
            }
            streakRenderer.enabled = true;
            verts.Clear();
            colors.Clear();
            tris.Clear();
            for (int i = 0; i < streak.Count; i++)
            {
                var sample = streak[i];
                float life = sample.heavy ? StreakLife * 1.6f : StreakLife;
                float fade = Mathf.Clamp01(1f - (Time.time - sample.time) / life);
                float hot = sample.heavy ? 0.5f : 0.4f;
                verts.Add(sample.a);
                verts.Add(sample.b);
                colors.Add(new Color(streakColor.r, streakColor.g, streakColor.b, (sample.heavy ? 0.25f : 0.1f) * fade));
                colors.Add(new Color(Mathf.Lerp(streakColor.r, 1f, hot), Mathf.Lerp(streakColor.g, 1f, hot), Mathf.Lerp(streakColor.b, 1f, hot),
                    (sample.heavy ? 1f : 0.85f) * fade * fade));
                if (i == 0) continue;
                int n = i * 2;
                tris.AddRange(new[] { n - 2, n - 1, n, n - 1, n + 1, n });
            }
            streakMesh.Clear();
            streakMesh.SetVertices(verts);
            streakMesh.SetColors(colors);
            streakMesh.SetTriangles(tris, 0);
            streakMesh.RecalculateBounds();
        }
    }
}
