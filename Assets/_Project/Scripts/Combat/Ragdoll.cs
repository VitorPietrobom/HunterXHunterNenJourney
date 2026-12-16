using System;
using System.Collections.Generic;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Real physics when a fighter goes down. A humanoid model becomes a ragdoll: eleven rigid bodies on its bones,
    /// joined at the hips, knees, shoulders, elbows, spine and neck, thrown by the blow that finished it. Anything
    /// without a humanoid rig topples as one rigid body instead. Once the body comes to rest the physics is removed and
    /// the pose stays where it fell; when the fighter gets back up (a rematch, a respawn, the player recovering) every
    /// bone is put back and the animation takes over again.
    /// The ragdoll is built when the fighter falls, so it costs nothing while they are standing.
    /// </summary>
    public class Ragdoll : MonoBehaviour
    {
        /// <summary>True while the fighter is down.</summary>
        Func<bool> isDown;
        /// <summary>The animated humanoid model, if there is one (it can change between fights).</summary>
        Func<Animator> model;
        /// <summary>The direction and speed (m/s) to throw the body when it falls.</summary>
        Func<Vector3> launch;
        /// <summary>Components that drive the model and must stop while physics has it.</summary>
        Behaviour[] drivers;
        /// <summary>The fighter's own capsule: switched off while it lies there (so nobody bumps into an empty spot).</summary>
        CharacterController ownCapsule;
        bool disableCapsule;

        bool down;
        float downFor, restingFor;
        bool settled;

        // Humanoid ragdoll state.
        Animator rigged;
        Transform[] bones;
        Vector3[] bonePositions;
        Quaternion[] boneRotations;
        readonly List<Rigidbody> bodies = new List<Rigidbody>();
        readonly List<Collider> colliders = new List<Collider>();
        readonly List<CharacterJoint> joints = new List<CharacterJoint>();
        readonly List<Behaviour> pausedOnModel = new List<Behaviour>();
        readonly List<SkinnedMeshRenderer> skins = new List<SkinnedMeshRenderer>();
        bool driversWereEnabled;

        // Topple state (no humanoid rig).
        bool toppled;
        Rigidbody toppleBody;
        BoxCollider toppleBox;
        readonly List<Collider> toppleHidden = new List<Collider>();

        /// <summary>Most a body may be thrown, m/s.</summary>
        const float MaxLaunch = 9f;
        /// <summary>After this long the body is frozen where it lies even if it is still twitching.</summary>
        const float MaxSimulation = 7f;

        public static Ragdoll Attach(GameObject host, Func<bool> isDown, Func<Animator> model, Func<Vector3> launch,
                                     bool disableCapsule, params Behaviour[] drivers)
        {
            var r = host.GetComponent<Ragdoll>() ?? host.AddComponent<Ragdoll>();
            r.isDown = isDown;
            r.model = model;
            r.launch = launch;
            r.drivers = drivers;
            r.disableCapsule = disableCapsule;
            r.ownCapsule = host.GetComponent<CharacterController>();
            return r;
        }

        /// <summary>Whether the fighter is lying under physics (or frozen where physics left it).</summary>
        public bool IsDown => down;

        void LateUpdate()
        {
            if (isDown == null) return;
            bool now = isDown();
            if (now && !down) Fall();
            else if (!now && down) Rise();
            if (!down || settled) return;

            downFor += Time.deltaTime;
            bool resting = true;
            foreach (var b in bodies) if (b != null && !b.IsSleeping() && b.linearVelocity.sqrMagnitude > 0.05f) { resting = false; break; }
            if (toppleBody != null && !toppleBody.IsSleeping() && toppleBody.linearVelocity.sqrMagnitude > 0.05f) resting = false;
            restingFor = resting ? restingFor + Time.deltaTime : 0f;
            if ((restingFor > 0.6f && downFor > 1.2f) || downFor > MaxSimulation) Freeze();
        }

        void OnDisable()
        {
            // Turned off while lying down (an encounter hiding its beaten members): stand back up cleanly when it returns.
            if (down) Rise();
        }

        // ------------------------------------------------------------------ Falling

        void Fall()
        {
            down = true;
            settled = false;
            downFor = restingFor = 0f;
            Vector3 throwVelocity = Vector3.ClampMagnitude(launch != null ? launch() : Vector3.zero, MaxLaunch);
            var animator = model != null ? model() : null;
            if (animator != null && animator.isHuman && animator.avatar != null && BuildRagdoll(animator))
            {
                foreach (var b in bodies)
                {
                    b.linearVelocity = throwVelocity;
                    // A little spin from the upper body taking the blow harder than the legs.
                    b.angularVelocity = Vector3.zero;
                }
                if (bodies.Count > 1) bodies[1].AddForce(throwVelocity * 0.6f, ForceMode.VelocityChange); // chest
            }
            else Topple(throwVelocity);
            if (disableCapsule && ownCapsule != null) ownCapsule.enabled = false;
        }

        void Rise()
        {
            down = false;
            ClearPhysics();
            if (rigged != null)
            {
                for (int i = 0; i < bones.Length; i++)
                {
                    if (bones[i] == null) continue;
                    bones[i].localPosition = bonePositions[i];
                    bones[i].localRotation = boneRotations[i];
                }
                foreach (var s in skins) if (s != null) s.updateWhenOffscreen = false;
                skins.Clear();
                rigged.enabled = true;
                foreach (var b in pausedOnModel) if (b != null) b.enabled = true;
                pausedOnModel.Clear();
                if (driversWereEnabled && drivers != null) foreach (var d in drivers) if (d != null) d.enabled = true;
                rigged = null;
            }
            if (toppled)
            {
                toppled = false;
                foreach (var c in toppleHidden) if (c != null) c.enabled = true;
                toppleHidden.Clear();
                // Stand upright again, facing the way it lay.
                transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            }
            if (disableCapsule && ownCapsule != null) ownCapsule.enabled = true;
        }

        /// <summary>The body has come to rest: drop the physics and leave the pose where it is.</summary>
        void Freeze()
        {
            settled = true;
            ClearPhysics();
        }

        void ClearPhysics()
        {
            foreach (var j in joints) if (j != null) Destroy(j);
            foreach (var b in bodies) if (b != null) Destroy(b);
            foreach (var c in colliders) if (c != null) Destroy(c);
            joints.Clear();
            bodies.Clear();
            colliders.Clear();
            if (toppleBody != null) Destroy(toppleBody);
            if (toppleBox != null) Destroy(toppleBox);
            toppleBody = null;
            toppleBox = null;
        }

        // ------------------------------------------------------------------ Topple (no humanoid rig)

        void Topple(Vector3 throwVelocity)
        {
            var renderers = GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            Bounds world = default;
            bool any = false;
            foreach (var r in renderers)
            {
                if (r is ParticleSystemRenderer || r is LineRenderer || !r.enabled) continue;
                if (!any) { world = r.bounds; any = true; }
                else world.Encapsulate(r.bounds);
            }
            if (!any) return;
            foreach (var c in GetComponentsInChildren<Collider>())
                if (c.enabled && !c.isTrigger && !(c is CharacterController)) { c.enabled = false; toppleHidden.Add(c); }
            if (ownCapsule != null) ownCapsule.enabled = false;

            toppled = true;
            toppleBox = gameObject.AddComponent<BoxCollider>();
            Vector3 size = transform.InverseTransformVector(world.size);
            toppleBox.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)) * 0.9f;
            toppleBox.center = transform.InverseTransformPoint(world.center);
            toppleBody = gameObject.AddComponent<Rigidbody>();
            toppleBody.mass = 40f;
            toppleBody.interpolation = RigidbodyInterpolation.Interpolate;
            toppleBody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            IgnoreFighters(toppleBox);
            // Thrown, and tipped over away from the blow (a gentle sideways tip when nothing hit it).
            Vector3 flat = new Vector3(throwVelocity.x, 0f, throwVelocity.z);
            Vector3 tipAxis = flat.sqrMagnitude > 0.01f ? Vector3.Cross(Vector3.up, flat.normalized) : transform.forward;
            toppleBody.linearVelocity = throwVelocity;
            toppleBody.angularVelocity = tipAxis * (2.5f + flat.magnitude * 0.6f);
        }

        // ------------------------------------------------------------------ Humanoid ragdoll

        bool BuildRagdoll(Animator animator)
        {
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Transform chest = animator.GetBoneTransform(HumanBodyBones.Chest) ?? animator.GetBoneTransform(HumanBodyBones.Spine);
            Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
            Transform neck = animator.GetBoneTransform(HumanBodyBones.Neck) ?? head;
            Transform lThigh = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg), lShin = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg), lFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform rThigh = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg), rShin = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg), rFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            Transform lArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm), lFore = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm), lHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            Transform rArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm), rFore = animator.GetBoneTransform(HumanBodyBones.RightLowerArm), rHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (hips == null || chest == null || head == null || lThigh == null || lShin == null || lFoot == null || rThigh == null
                || rShin == null || rFoot == null || lArm == null || lFore == null || lHand == null || rArm == null || rFore == null || rHand == null)
                return false;

            // Remember every bone's pose to put it back on rising.
            rigged = animator;
            bones = animator.GetComponentsInChildren<Transform>(true);
            bonePositions = new Vector3[bones.Length];
            boneRotations = new Quaternion[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                bonePositions[i] = bones[i].localPosition;
                boneRotations[i] = bones[i].localRotation;
            }

            // Physics owns the bones now: stop the animation and anything else that poses them.
            animator.enabled = false;
            driversWereEnabled = false;
            if (drivers != null)
                foreach (var d in drivers)
                    if (d != null && d.enabled) { d.enabled = false; driversWereEnabled = true; }
            foreach (var b in animator.GetComponents<MonoBehaviour>())
                if (b.enabled) { b.enabled = false; pausedOnModel.Add(b); }
            foreach (var s in animator.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                // The body can roll away from where its bounds were computed: never cull it by mistake.
                if (!s.updateWhenOffscreen) { s.updateWhenOffscreen = true; skins.Add(s); }
            }

            Vector3 up = (neck.position - hips.position).normalized;
            Vector3 right = (rThigh.position - lThigh.position).normalized;
            Vector3 forward = Vector3.Cross(right, up).normalized;
            float torso = Vector3.Distance(hips.position, neck.position);
            float hipWidth = Vector3.Distance(lThigh.position, rThigh.position);
            float shoulders = Vector3.Distance(lArm.position, rArm.position);

            // Bodies: index 0 hips, 1 chest (the launch adds to it), 2 head, then limbs.
            var pelvis = AddBody(hips, 12f);
            Box(hips, Vector3.Lerp(hips.position, chest.position, 0.45f), up, Vector3.Distance(hips.position, chest.position) * 1.1f + hipWidth * 0.3f,
                right, hipWidth * 1.7f, forward, hipWidth * 1.15f);
            var ribs = AddBody(chest, 14f);
            Box(chest, Vector3.Lerp(chest.position, neck.position, 0.5f), up, Vector3.Distance(chest.position, neck.position) * 1.15f,
                right, shoulders * 0.85f, forward, shoulders * 0.5f);
            Join(chest, ribs, pelvis, up, right, -15f, 20f, 15f, 12f);
            var skull = AddBody(head, 5f);
            var sphere = head.gameObject.AddComponent<SphereCollider>();
            float headRadius = torso * 0.17f;
            sphere.radius = LocalLength(head, headRadius);
            sphere.center = head.InverseTransformPoint(head.position + up * headRadius * 0.8f);
            colliders.Add(sphere);
            Join(head, skull, ribs, up, right, -40f, 30f, 30f, 25f);

            Limb(lThigh, lShin, 8f, 0.18f, pelvis, 30f, 70f, 40f, out var lThighBody);
            Limb(rThigh, rShin, 8f, 0.18f, pelvis, 30f, 70f, 40f, out var rThighBody);
            Hinge(lShin, lFoot, 5f, 0.13f, lThighBody, lThigh, -forward);
            Hinge(rShin, rFoot, 5f, 0.13f, rThighBody, rThigh, -forward);
            Limb(lArm, lFore, 3f, 0.17f, ribs, 40f, 80f, 60f, out var lArmBody);
            Limb(rArm, rFore, 3f, 0.17f, ribs, 40f, 80f, 60f, out var rArmBody);
            Hinge(lFore, lHand, 2f, 0.14f, lArmBody, lArm, forward);
            Hinge(rFore, rHand, 2f, 0.14f, rArmBody, rArm, forward);

            // Parts of one body don't collide with each other (overlaps at the start would make it explode), and the
            // body never snags the fighters still standing.
            for (int i = 0; i < colliders.Count; i++)
                for (int j = i + 1; j < colliders.Count; j++)
                    Physics.IgnoreCollision(colliders[i], colliders[j]);
            foreach (var c in colliders) IgnoreFighters(c);
            return true;
        }

        Rigidbody AddBody(Transform bone, float mass)
        {
            var b = bone.gameObject.AddComponent<Rigidbody>();
            b.mass = mass;
            b.linearDamping = 0.05f;
            b.angularDamping = 0.6f;
            b.interpolation = RigidbodyInterpolation.Interpolate;
            b.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            b.solverIterations = 12;
            b.solverVelocityIterations = 4;
            bodies.Add(b);
            return b;
        }

        /// <summary>A box on a bone, sized in world units along three world directions.</summary>
        void Box(Transform bone, Vector3 centre, Vector3 a, float lenA, Vector3 b, float lenB, Vector3 c, float lenC)
        {
            var box = bone.gameObject.AddComponent<BoxCollider>();
            var size = Vector3.zero;
            Accumulate(bone, a, lenA, ref size);
            Accumulate(bone, b, lenB, ref size);
            Accumulate(bone, c, lenC, ref size);
            box.size = size;
            box.center = bone.InverseTransformPoint(centre);
            colliders.Add(box);
        }

        /// <summary>Puts a world length along a world direction onto the bone's nearest local axis.</summary>
        static void Accumulate(Transform bone, Vector3 dir, float length, ref Vector3 size)
        {
            Vector3 local = bone.InverseTransformVector(dir.normalized * length);
            int axis = MajorAxis(local);
            size[axis] = Mathf.Max(size[axis], local.magnitude);
        }

        static int MajorAxis(Vector3 v)
        {
            float x = Mathf.Abs(v.x), y = Mathf.Abs(v.y), z = Mathf.Abs(v.z);
            return x >= y && x >= z ? 0 : y >= z ? 1 : 2;
        }

        static float LocalLength(Transform bone, float worldLength) => bone.InverseTransformVector(Vector3.right * worldLength).magnitude;

        CapsuleCollider Capsule(Transform bone, Transform end, float radiusFactor)
        {
            var cap = bone.gameObject.AddComponent<CapsuleCollider>();
            Vector3 local = bone.InverseTransformPoint(end.position);
            int axis = MajorAxis(local);
            cap.direction = axis;
            float length = local.magnitude;
            cap.radius = length * radiusFactor;
            cap.height = length + cap.radius;
            cap.center = local * 0.5f;
            colliders.Add(cap);
            return cap;
        }

        /// <summary>A ball-jointed limb (thigh or upper arm): twists a little, swings in a cone.</summary>
        void Limb(Transform bone, Transform end, float mass, float radius, Rigidbody parent, float twist, float swing1, float swing2, out Rigidbody body)
        {
            body = AddBody(bone, mass);
            Capsule(bone, end, radius);
            Vector3 along = (end.position - bone.position).normalized;
            Vector3 side = Vector3.Cross(along, Mathf.Abs(Vector3.Dot(along, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up).normalized;
            Join(bone, body, parent, along, side, -twist, twist, swing1, swing2);
        }

        /// <summary>
        /// A hinge (knee or elbow): it bends one way only, from straight to fully bent, whatever bend it fell with.
        /// <paramref name="bendToward"/> is where the end of a straight limb goes when it starts to bend.
        /// </summary>
        void Hinge(Transform bone, Transform end, float mass, float radius, Rigidbody parent, Transform parentBone, Vector3 bendToward)
        {
            var body = AddBody(bone, mass);
            Capsule(bone, end, radius);
            Vector3 upper = (bone.position - parentBone.position).normalized;
            Vector3 lower = (end.position - bone.position).normalized;
            float bend = Vector3.Angle(upper, lower);
            Vector3 hinge = bend > 10f ? Vector3.Cross(upper, lower).normalized : Vector3.Cross(upper, bendToward).normalized;
            if (hinge.sqrMagnitude < 0.5f) hinge = Vector3.Cross(upper, Vector3.up).normalized;
            // Make positive rotation about the hinge bend the limb further (checked, not assumed: handedness differs).
            Vector3 trial = Quaternion.AngleAxis(10f, hinge) * lower;
            bool further = bend > 10f ? Vector3.Angle(upper, trial) > bend : Vector3.Dot(trial - lower, bendToward) > 0f;
            if (!further) hinge = -hinge;
            // Limits are measured from the pose it fell in: straighten back to 0, bend on to about 140 degrees.
            Join(bone, body, parent, hinge, Vector3.Cross(hinge, lower).normalized, -bend, Mathf.Max(5f, 140f - bend), 4f, 4f);
        }

        void Join(Transform bone, Rigidbody body, Rigidbody parent, Vector3 twistAxisWorld, Vector3 swingAxisWorld,
                  float lowTwist, float highTwist, float swing1, float swing2)
        {
            var j = bone.gameObject.AddComponent<CharacterJoint>();
            j.connectedBody = parent;
            j.anchor = Vector3.zero;
            j.axis = bone.InverseTransformDirection(twistAxisWorld).normalized;
            j.swingAxis = bone.InverseTransformDirection(swingAxisWorld).normalized;
            j.lowTwistLimit = new SoftJointLimit { limit = Mathf.Clamp(lowTwist, -177f, 0f) };
            j.highTwistLimit = new SoftJointLimit { limit = Mathf.Clamp(highTwist, 0f, 177f) };
            j.swing1Limit = new SoftJointLimit { limit = Mathf.Clamp(swing1, 0f, 177f) };
            j.swing2Limit = new SoftJointLimit { limit = Mathf.Clamp(swing2, 0f, 177f) };
            j.enableProjection = true;
            j.enablePreprocessing = false;
            joints.Add(j);
        }

        void IgnoreFighters(Collider c)
        {
            foreach (var cc in FindObjectsByType<CharacterController>(FindObjectsSortMode.None))
                Physics.IgnoreCollision(c, cc);
        }
    }
}
