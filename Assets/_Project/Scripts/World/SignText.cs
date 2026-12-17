using UnityEngine;

namespace HunterAwakening
{
    /// <summary>3D sign lettering (TextMesh) kept inside its board.</summary>
    public static class SignText
    {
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
