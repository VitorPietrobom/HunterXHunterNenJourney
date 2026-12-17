using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HunterAwakening.EditorTools
{
    /// <summary>
    /// Modelled props (Assets/_Project/Art/Props, made by the Blender script in the repo's Blender folder). Each FBX
    /// keeps its material slots by name; here they are swapped for URP materials from one palette, optionally
    /// overridden per instance (a house's plaster and roof colours).
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        const string PropDir = "Assets/_Project/Art/Props";

        public enum PropCollider { None, Box, Mesh, Trunk }

        static readonly Dictionary<string, Color> PropPalette = new Dictionary<string, Color>
        {
            { "Hull", new Color(0.2f, 0.35f, 0.55f) }, { "HullWhite", new Color(0.88f, 0.88f, 0.84f) },
            { "Bottom", new Color(0.55f, 0.16f, 0.12f) }, { "Trim", new Color(0.92f, 0.86f, 0.7f) },
            { "Wood", new Color(0.45f, 0.32f, 0.21f) }, { "DarkWood", new Color(0.27f, 0.18f, 0.12f) },
            { "Plaster", new Color(0.88f, 0.85f, 0.78f) }, { "Timber", new Color(0.3f, 0.2f, 0.13f) },
            { "Roof", new Color(0.62f, 0.22f, 0.16f) }, { "Stone", new Color(0.55f, 0.53f, 0.5f) },
            { "DarkStone", new Color(0.33f, 0.32f, 0.31f) }, { "Glass", new Color(0.12f, 0.16f, 0.2f) },
            { "Metal", new Color(0.22f, 0.22f, 0.24f) }, { "Accent", new Color(0.88f, 0.38f, 0.1f) },
            { "Lamp", new Color(1f, 0.82f, 0.5f) }, { "Bark", new Color(0.3f, 0.27f, 0.22f) },
            { "Flowers", new Color(0.88f, 0.32f, 0.48f) }, { "Leaves", new Color(0.25f, 0.45f, 0.18f) },
            { "Canvas", new Color(0.62f, 0.52f, 0.36f) }, { "Rubber", new Color(0.13f, 0.13f, 0.14f) },
            { "Straw", new Color(0.78f, 0.66f, 0.38f) }, { "Rope", new Color(0.55f, 0.45f, 0.3f) },
            { "Sign", new Color(0.82f, 0.74f, 0.55f) }, { "Iron", new Color(0.15f, 0.15f, 0.16f) },
            { "Paint", new Color(0.75f, 0.22f, 0.16f) },
            // The exam's swamp beast.
            { "Hide", new Color(0.27f, 0.22f, 0.16f) }, { "HideDark", new Color(0.13f, 0.11f, 0.09f) },
            { "Belly", new Color(0.42f, 0.35f, 0.25f) }, { "Bone", new Color(0.86f, 0.8f, 0.66f) },
            { "BeastEye", new Color(1f, 0.55f, 0.15f) }, { "Moss", new Color(0.24f, 0.34f, 0.15f) },
            { "Claw", new Color(0.1f, 0.09f, 0.08f) }, { "Mouth", new Color(0.36f, 0.08f, 0.07f) },
            // The places round Whale Cove and along the exam course (Blender/build_places.py).
            { "Fish", new Color(0.62f, 0.68f, 0.72f) }, { "FishDark", new Color(0.3f, 0.4f, 0.5f) },
            { "Ice", new Color(0.85f, 0.92f, 0.95f) }, { "Net", new Color(0.3f, 0.28f, 0.22f) },
            { "Soil", new Color(0.33f, 0.24f, 0.16f) }, { "Crop", new Color(0.3f, 0.52f, 0.2f) },
            { "Wheat", new Color(0.86f, 0.72f, 0.36f) }, { "Thatch", new Color(0.42f, 0.36f, 0.22f) },
            { "Crystal", new Color(0.45f, 0.8f, 1f) }, { "Driftwood", new Color(0.6f, 0.55f, 0.46f) },
            { "Badge", new Color(0.95f, 0.95f, 0.92f) },
        };

        static Material PropMaterial(string slot)
        {
            var color = PropPalette.TryGetValue(slot, out var c) ? c : Color.gray;
            var mat = Mat("Prop" + slot, color);
            if (slot == "Glass") mat.SetFloat("_Smoothness", 0.9f);
            if (slot == "Lamp" || slot == "BeastEye" || slot == "Crystal")
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * 2.5f);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// Places a prop (its front faces local +Z). Returns null, with an error, if the model is missing.
        /// </summary>
        static GameObject Prop(string model, Transform parent, Vector3 position, float yaw, float scale = 1f,
            PropCollider collider = PropCollider.Box, Dictionary<string, Material> overrides = null, bool local = false)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{PropDir}/{model}.fbx");
            if (asset == null)
            {
                Debug.LogError($"[Hunter Awakening] Missing prop {model}.fbx — run the Blender props script.");
                return null;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            go.name = model.Replace("SM_", "");
            go.transform.SetParent(parent, false);
            if (local) go.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            else go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = Vector3.one * scale;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string slot = mats[i] != null ? mats[i].name : "";
                    mats[i] = overrides != null && overrides.TryGetValue(slot, out var o) ? o : PropMaterial(slot);
                }
                r.sharedMaterials = mats;
            }
            foreach (var t in go.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;

            var mf = go.GetComponentInChildren<MeshFilter>();
            switch (collider)
            {
                case PropCollider.Box:
                    var b = mf.sharedMesh.bounds;
                    var box = mf.gameObject.AddComponent<BoxCollider>();
                    box.center = b.center;
                    box.size = b.size;
                    break;
                case PropCollider.Mesh:
                    mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                    break;
                case PropCollider.Trunk:
                    var cap = mf.gameObject.AddComponent<CapsuleCollider>();
                    cap.radius = 0.35f;
                    cap.height = 4f;
                    cap.center = new Vector3(0f, 2f, 0f);
                    break;
            }
            return go;
        }
    }
}
