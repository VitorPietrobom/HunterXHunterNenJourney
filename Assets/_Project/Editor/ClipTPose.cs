using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HunterAwakening.EditorTools
{
    /// <summary>
    /// The shared Mixamo clips build their avatar from their own first frame. In a few of them that frame has a foot
    /// rolled about its own length, so Unity measured the whole clip against a twisted foot and every body ran with the
    /// planted foot turned in and pointing down. This rolls those feet back in line with the shin and re-imports.
    /// </summary>
    public static class ClipTPose
    {
        const string ClipDir = "Assets/_Project/Art/Characters/Killua/Animations";

        [MenuItem("Hunter Awakening/Fix Animation T-Poses")]
        public static void FixAll()
        {
            int changed = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { ClipDir }))
                if (Fix(AssetDatabase.GUIDToAssetPath(guid))) changed++;
            Debug.Log($"[Hunter Awakening] Straightened the reference pose of {changed} animation clips.");
        }

        public static bool Fix(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is ModelImporter importer) || importer.animationType != ModelImporterAnimationType.Human)
                return false;
            var hd = importer.humanDescription;
            if (hd.skeleton == null || hd.skeleton.Length == 0) return false;
            var map = hd.human.ToDictionary(h => h.humanName, h => h.boneName);

            var go = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            try
            {
                var bones = go.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
                var sk = hd.skeleton;
                foreach (var s in sk)
                    if (bones.TryGetValue(s.name, out var t)) { t.localPosition = s.position; t.localRotation = s.rotation; t.localScale = s.scale; }
                Transform B(string human) => map.TryGetValue(human, out var n) && bones.TryGetValue(n, out var t) ? t : null;

                // Some clips (Run, Sprint, SitIdle) caught a foot rolled half a turn about its own length in their first
                // frame. Unity measured the whole clip against that, so the planted foot turned in and pointed down.
                // Roll each foot (and toe) back so its hinge lines up with the shin's, as every other clip has it.
                bool any = false;
                foreach (var side in new[] { "Left", "Right" })
                {
                    Transform knee = B(side + "LowerLeg"), foot = B(side + "Foot"), toe = B(side + "Toes");
                    any |= Unroll(foot, knee, toe);
                    if (toe != null && toe.childCount > 0) any |= Unroll(toe, foot, toe.GetChild(0));
                }
                if (!any) return false;

                for (int i = 0; i < sk.Length; i++)
                    if (bones.TryGetValue(sk[i].name, out var t)) sk[i].rotation = t.localRotation;
                hd.skeleton = sk;
                importer.humanDescription = hd;
                importer.SaveAndReimport();
                return true;
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>Turns a bone about its own length so its local X (the hinge) matches its parent's.</summary>
        static bool Unroll(Transform bone, Transform parent, Transform child)
        {
            if (bone == null || parent == null || child == null) return false;
            var axis = (child.position - bone.position).normalized;
            var mine = Vector3.ProjectOnPlane(bone.rotation * Vector3.right, axis);
            var want = Vector3.ProjectOnPlane(parent.rotation * Vector3.right, axis);
            float angle = Vector3.SignedAngle(mine, want, axis);
            if (Mathf.Abs(angle) < 10f) return false;
            bone.rotation = Quaternion.AngleAxis(angle, axis) * bone.rotation;
            return true;
        }
    }
}
