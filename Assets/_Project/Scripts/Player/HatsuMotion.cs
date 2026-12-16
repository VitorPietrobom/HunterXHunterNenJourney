using System;
using System.Collections.Generic;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// A Hatsu's own body animation (nen.animate): keyframes of named body parts — "right_arm = { raise = 0.8 }",
    /// "spine = { bend = 0.4 }" — eased between and laid over whatever the character is doing. It works in Unity's
    /// humanoid muscle space, so the same script moves any humanoid model the same way. Parts a key doesn't name keep
    /// their own animation (a running Hunter can still swing their arms into a Hatsu pose).
    /// </summary>
    [DefaultExecutionOrder(250)] // after the Animator and every other pose tweak
    public class HatsuMotion : MonoBehaviour
    {
        public enum Ease { InOut, Linear, In, Out, Snap, Back }

        /// <summary>One channel's value at one time.</summary>
        public struct Key
        {
            public float time, value;
            public Ease ease;
        }

        /// <summary>A whole animation: a track of keys per muscle, plus body lift / spin / lean in metres and degrees.</summary>
        public class Clip
        {
            public readonly Dictionary<int, List<Key>> muscles = new Dictionary<int, List<Key>>();
            public readonly List<Key> lift = new List<Key>(), spin = new List<Key>(), lean = new List<Key>();
            public float length, blend = 0.12f, hold = 0.3f, speed = 1f;
            public int loops = 1;
            public bool mirror;
            public float Duration => (length * loops) / Mathf.Max(0.1f, speed) + hold;
        }

        // ------------------------------------------------------------------ Body parts → muscles

        /// <summary>
        /// The friendly names: part → axis → (muscle, sign). Signs were measured on the rig so every positive value
        /// reads the natural way: raise up, forward forward, bend bent (spine: forward), lean / tilt / turn / twist to
        /// the Hunter's right, point toes down, out away from the body. Values run -1..1 (the muscle's full range).
        /// </summary>
        static Dictionary<string, Dictionary<string, (string muscle, float sign)>> parts;
        static Dictionary<string, int> muscleIndex;

        static void BuildTables()
        {
            if (parts != null) return;
            muscleIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < HumanTrait.MuscleCount; i++) muscleIndex[HumanTrait.MuscleName[i]] = i;

            parts = new Dictionary<string, Dictionary<string, (string, float)>>(StringComparer.OrdinalIgnoreCase);
            void Part(string name, string defaultAxis, params (string axis, string muscle, float sign)[] axes)
            {
                var d = new Dictionary<string, (string, float)>(StringComparer.OrdinalIgnoreCase);
                foreach (var a in axes) d[a.axis] = (a.muscle, a.sign);
                d[""] = d[defaultAxis]; // a bare number drives the main axis
                parts[name] = d;
            }
            Part("spine", "bend", ("bend", "Spine Front-Back", -1f), ("lean", "Spine Left-Right", 1f), ("twist", "Spine Twist Left-Right", 1f));
            Part("chest", "bend", ("bend", "Chest Front-Back", -1f), ("lean", "Chest Left-Right", 1f), ("twist", "Chest Twist Left-Right", 1f));
            Part("neck", "nod", ("nod", "Neck Nod Down-Up", -1f), ("tilt", "Neck Tilt Left-Right", 1f), ("turn", "Neck Turn Left-Right", 1f));
            Part("head", "nod", ("nod", "Head Nod Down-Up", -1f), ("tilt", "Head Tilt Left-Right", 1f), ("turn", "Head Turn Left-Right", 1f));
            Part("jaw", "open", ("open", "Jaw Close", -1f));
            foreach (var side in new[] { "Left", "Right" })
            {
                string s = side.ToLowerInvariant() + "_";
                Part(s + "shoulder", "raise", ("raise", $"{side} Shoulder Down-Up", 1f), ("forward", $"{side} Shoulder Front-Back", -1f));
                Part(s + "arm", "raise", ("raise", $"{side} Arm Down-Up", 1f), ("forward", $"{side} Arm Front-Back", -1f), ("twist", $"{side} Arm Twist In-Out", 1f));
                Part(s + "elbow", "bend", ("bend", $"{side} Forearm Stretch", -1f), ("twist", $"{side} Forearm Twist In-Out", 1f));
                Part(s + "hand", "bend", ("bend", $"{side} Hand Down-Up", -1f), ("side", $"{side} Hand In-Out", 1f));
                Part(s + "leg", "forward", ("forward", $"{side} Upper Leg Front-Back", -1f), ("out", $"{side} Upper Leg In-Out", 1f), ("twist", $"{side} Upper Leg Twist In-Out", 1f));
                Part(s + "knee", "bend", ("bend", $"{side} Lower Leg Stretch", -1f), ("twist", $"{side} Lower Leg Twist In-Out", 1f));
                Part(s + "foot", "point", ("point", $"{side} Foot Up-Down", 1f), ("twist", $"{side} Foot Twist In-Out", 1f), ("toes", $"{side} Toes Up-Down", -1f));
            }
        }

        /// <summary>The part names a key can use (for the docs and error messages).</summary>
        public static IEnumerable<string> PartNames
        {
            get { BuildTables(); return parts.Keys; }
        }

        /// <summary>Adds a key for "part.axis" (or a raw muscle name) to the clip. False if the name isn't known.</summary>
        public static bool AddKey(Clip clip, string part, string axis, float value, float time, Ease ease)
        {
            BuildTables();
            value = Mathf.Clamp(value, -1.5f, 1.5f);
            part = part.Trim();
            // Hands: "right_hand = { fist = 1 }" curls every finger; "spread" fans them.
            if (part.EndsWith("_hand", StringComparison.OrdinalIgnoreCase) && (axis.Equals("fist", StringComparison.OrdinalIgnoreCase) || axis.Equals("spread", StringComparison.OrdinalIgnoreCase)))
            {
                string side = part.StartsWith("left", StringComparison.OrdinalIgnoreCase) ? "Left" : "Right";
                bool fist = axis.Equals("fist", StringComparison.OrdinalIgnoreCase);
                foreach (var finger in new[] { "Thumb", "Index", "Middle", "Ring", "Little" })
                {
                    if (fist)
                        for (int j = 1; j <= 3; j++)
                            Add(clip, $"{side} {finger} {j} Stretched", -value * (finger == "Thumb" ? 0.6f : 1f), time, ease);
                    else Add(clip, $"{side} {finger} Spread", value, time, ease);
                }
                return true;
            }
            if (parts.TryGetValue(part, out var axes))
            {
                if (!axes.TryGetValue(axis ?? "", out var m)) return false;
                Add(clip, m.muscle, value * m.sign, time, ease);
                return true;
            }
            // A raw Unity muscle name ("Left Arm Down-Up") for anyone who wants every last one.
            if (muscleIndex.ContainsKey(part) && string.IsNullOrEmpty(axis))
            {
                Add(clip, part, value, time, ease);
                return true;
            }
            return false;
        }

        static void Add(Clip clip, string muscle, float value, float time, Ease ease)
        {
            if (!muscleIndex.TryGetValue(muscle, out int index)) return;
            if (!clip.muscles.TryGetValue(index, out var track)) clip.muscles[index] = track = new List<Key>();
            track.Add(new Key { time = time, value = value, ease = ease });
        }

        /// <summary>Sorts every track and works out the clip's length. Call once all keys are in.</summary>
        public static void Finish(Clip clip)
        {
            float end = 0f;
            void Sort(List<Key> t)
            {
                t.Sort((a, b) => a.time.CompareTo(b.time));
                if (t.Count > 0) end = Mathf.Max(end, t[t.Count - 1].time);
            }
            foreach (var t in clip.muscles.Values) Sort(t);
            Sort(clip.lift);
            Sort(clip.spin);
            Sort(clip.lean);
            clip.length = Mathf.Max(end, 0.05f);
        }

        // ------------------------------------------------------------------ Playing

        Animator animator;
        HumanPoseHandler handler;
        HumanPose pose;
        Clip clip;
        float time, weight;
        Vector3 baseLocalPosition;
        Quaternion baseLocalRotation;
        bool offsetApplied;
        float stopFade = -1f;

        public bool Playing => clip != null;

        /// <summary>The motion player on a humanoid character (added on first use). Null for a non-humanoid.</summary>
        public static HatsuMotion For(Animator animator)
        {
            if (animator == null || !animator.isHuman || animator.avatar == null) return null;
            var m = animator.GetComponent<HatsuMotion>();
            if (m == null) m = animator.gameObject.AddComponent<HatsuMotion>();
            m.animator = animator;
            return m;
        }

        public void Play(Clip c)
        {
            if (c == null) return;
            if (handler == null) handler = new HumanPoseHandler(animator.avatar, animator.transform);
            if (!offsetApplied)
            {
                baseLocalPosition = animator.transform.localPosition;
                baseLocalRotation = animator.transform.localRotation;
            }
            clip = c;
            time = 0f;
            stopFade = -1f;
        }

        /// <summary>Fades the current motion out quickly (a hit, a dodge, a new pose).</summary>
        public void Stop(float fade = 0.1f)
        {
            if (clip == null) return;
            stopFade = Mathf.Max(0.01f, fade);
        }

        void OnDisable() => Clear();

        void OnDestroy()
        {
            Clear();
            handler?.Dispose();
        }

        void Clear()
        {
            if (offsetApplied && animator != null)
            {
                animator.transform.localPosition = baseLocalPosition;
                animator.transform.localRotation = baseLocalRotation;
            }
            offsetApplied = false;
            clip = null;
            weight = 0f;
        }

        void LateUpdate()
        {
            if (clip == null || animator == null || !animator.enabled) return;
            float dt = Time.deltaTime;
            time += dt * clip.speed;
            float duration = clip.length * clip.loops;
            float total = duration + clip.hold * clip.speed;

            // The envelope: blend in, hold, blend out (or a quick fade when stopped early).
            float target = time < total ? 1f : 0f;
            if (stopFade > 0f) weight = Mathf.MoveTowards(weight, 0f, dt / stopFade);
            else weight = Mathf.MoveTowards(weight, target, dt / Mathf.Max(0.02f, clip.blend));
            if ((time >= total || stopFade > 0f) && weight <= 0f)
            {
                Clear();
                return;
            }

            float local = clip.loops > 1 && time < duration ? time % clip.length : Mathf.Min(time, clip.length);
            Apply(local);
        }

        /// <summary>For tools: shows <paramref name="c"/> at <paramref name="t"/> seconds at full weight, once.</summary>
        public void Preview(Clip c, float t)
        {
            Play(c);
            weight = 1f;
            Apply(Mathf.Min(t, c.length));
        }

        void Apply(float local)
        {
            handler.GetHumanPose(ref pose);
            foreach (var pair in clip.muscles)
            {
                int index = pair.Key;
                float v = Evaluate(pair.Value, local);
                if (clip.mirror)
                {
                    int other = Mirror(index);
                    if (other == index && flip[index]) v = -v; // a twist or lean of the trunk turns the other way
                    index = other;
                }
                if (index < 0 || index >= pose.muscles.Length) continue;
                pose.muscles[index] = Mathf.Lerp(pose.muscles[index], v, weight);
            }
            // SetHumanPose also places the body (root and hips): pin both where the animation put them, so only the
            // joints change.
            var root = animator.transform;
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Vector3 rootPos = root.position, hipsPos = hips != null ? hips.position : Vector3.zero;
            Quaternion rootRot = root.rotation, hipsRot = hips != null ? hips.rotation : Quaternion.identity;
            handler.SetHumanPose(ref pose);
            root.SetPositionAndRotation(rootPos, rootRot);
            if (hips != null) hips.SetPositionAndRotation(hipsPos, hipsRot);

            // Whole-body moves: lift off the ground, spin round, lean.
            if (clip.lift.Count > 0 || clip.spin.Count > 0 || clip.lean.Count > 0)
            {
                float lift = clip.lift.Count > 0 ? Evaluate(clip.lift, local) : 0f;
                float spin = clip.spin.Count > 0 ? Evaluate(clip.spin, local) : 0f;
                float lean = clip.lean.Count > 0 ? Evaluate(clip.lean, local) : 0f;
                if (clip.mirror) { spin = -spin; }
                animator.transform.localPosition = baseLocalPosition + Vector3.up * (lift * weight);
                animator.transform.localRotation = baseLocalRotation * Quaternion.Euler(lean * weight, spin * weight, 0f);
                offsetApplied = true;
            }
        }

        static float Evaluate(List<Key> track, float t)
        {
            if (track.Count == 0) return 0f;
            if (t <= track[0].time) return track[0].value;
            for (int i = 1; i < track.Count; i++)
            {
                var b = track[i];
                if (t > b.time) continue;
                var a = track[i - 1];
                float k = Mathf.Clamp01((t - a.time) / Mathf.Max(0.0001f, b.time - a.time));
                return Mathf.LerpUnclamped(a.value, b.value, Shape(k, b.ease));
            }
            return track[track.Count - 1].value;
        }

        static float Shape(float k, Ease ease)
        {
            switch (ease)
            {
                case Ease.Linear: return k;
                case Ease.In: return k * k * k;
                case Ease.Out: return 1f - (1f - k) * (1f - k) * (1f - k);
                case Ease.Snap: return k < 1f ? 0f : 1f;
                case Ease.Back:
                    // Overshoots a little and settles: snappy anime hits.
                    const float c = 1.70158f;
                    float x = k - 1f;
                    return 1f + (c + 1f) * x * x * x + c * x * x;
                default: return k * k * (3f - 2f * k);
            }
        }

        static int[] mirror;
        static bool[] flip;

        /// <summary>The same muscle on the other side of the body (for mirror = true).</summary>
        static int Mirror(int index)
        {
            if (mirror == null)
            {
                BuildTables();
                mirror = new int[HumanTrait.MuscleCount];
                flip = new bool[HumanTrait.MuscleCount];
                for (int i = 0; i < mirror.Length; i++)
                {
                    string name = HumanTrait.MuscleName[i];
                    string other = name.StartsWith("Left ") ? "Right " + name.Substring(5)
                                 : name.StartsWith("Right ") ? "Left " + name.Substring(6) : name;
                    mirror[i] = muscleIndex.TryGetValue(other, out int j) ? j : i;
                    flip[i] = other == name && name.Contains("Left-Right");
                }
            }
            return index >= 0 && index < mirror.Length ? mirror[index] : index;
        }

        public static Ease ParseEase(string text)
        {
            switch ((text ?? "").Trim().ToLowerInvariant())
            {
                case "linear": return Ease.Linear;
                case "in": return Ease.In;
                case "out": return Ease.Out;
                case "snap": case "step": return Ease.Snap;
                case "back": case "overshoot": return Ease.Back;
                default: return Ease.InOut;
            }
        }
    }
}
