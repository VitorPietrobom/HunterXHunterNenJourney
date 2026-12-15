using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Drifts a renderer's texture offsets (the sea's ripples, the shore's foam) and can pulse its alpha, on a runtime
    /// copy of the material so the asset never changes.
    /// </summary>
    public class TextureScroll : MonoBehaviour
    {
        [SerializeField] Vector2 baseSpeed = new Vector2(0.01f, 0.006f);
        [SerializeField] Vector2 detailSpeed = new Vector2(-0.008f, 0.012f);
        [SerializeField] float alphaPulse = 0f, pulseRate = 0.8f;

        Material mat;
        Color baseColor;

#if UNITY_EDITOR
        public void Configure(Vector2 baseSpeed, Vector2 detailSpeed, float alphaPulse)
        {
            this.baseSpeed = baseSpeed; this.detailSpeed = detailSpeed; this.alphaPulse = alphaPulse;
        }
#endif

        void Start()
        {
            mat = GetComponent<Renderer>().material;
            if (mat.HasProperty("_BaseColor")) baseColor = mat.GetColor("_BaseColor");
        }

        void Update()
        {
            if (mat == null) return;
            float t = Time.time;
            mat.SetTextureOffset("_BaseMap", baseSpeed * t);
            if (mat.HasProperty("_DetailAlbedoMap")) mat.SetTextureOffset("_DetailAlbedoMap", detailSpeed * t);
            if (alphaPulse > 0f && mat.HasProperty("_BaseColor"))
            {
                var c = baseColor;
                c.a = Mathf.Clamp01(baseColor.a + alphaPulse * Mathf.Sin(t * pulseRate));
                mat.SetColor("_BaseColor", c);
            }
        }

        void OnDestroy()
        {
            if (mat != null) Destroy(mat);
        }
    }
}
