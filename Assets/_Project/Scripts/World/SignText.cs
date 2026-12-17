using UnityEngine;

namespace HunterAwakening
{
    /// <summary>3D sign lettering (TextMesh) kept inside its board.</summary>
    public static class SignText
    {
        static Shader shader;
        static readonly System.Collections.Generic.Dictionary<Texture, Material> materials = new System.Collections.Generic.Dictionary<Texture, Material>();

        /// <summary>
        /// Every sign's lettering in the loaded scenes gets the sign shader: the built-in font material drew it over
        /// everything and from both sides, so signs read backwards through their own boards and through walls.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
            FixAll();
        }

        static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode) => FixAll();

        public static void FixAll()
        {
            foreach (var text in Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include)) Solid(text);
        }

        /// <summary>Gives one TextMesh the depth-tested, front-only sign material.</summary>
        public static void Solid(TextMesh text)
        {
            var r = text != null ? text.GetComponent<MeshRenderer>() : null;
            if (r == null) return;
            if (shader == null) shader = Shader.Find("HunterAwakening/SignText");
            var font = text.font != null ? text.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var tex = font != null && font.material != null ? font.material.mainTexture : null;
            if (shader == null || tex == null) return;
            if (!materials.TryGetValue(tex, out var m) || m == null)
                materials[tex] = m = new Material(shader) { mainTexture = tex, name = "Sign Text" };
            r.sharedMaterial = m;
        }

        /// <summary>Shrinks the letters until the text is no wider than <paramref name="maxWidth"/> metres.</summary>
        public static void Fit(TextMesh text, float maxWidth)
        {
            var r = text != null ? text.GetComponent<Renderer>() : null;
            if (r == null || maxWidth <= 0f) return;
            Vector3 right = text.transform.right, e = r.bounds.extents;
            float width = 2f * (Mathf.Abs(right.x) * e.x + Mathf.Abs(right.y) * e.y + Mathf.Abs(right.z) * e.z);
            if (width > maxWidth) text.characterSize *= maxWidth / width;
        }
    }
}
