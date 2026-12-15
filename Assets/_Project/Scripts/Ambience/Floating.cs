using UnityEngine;

namespace HunterAwakening
{
    /// <summary>Rides the sea's waves: rises, falls and rocks with the water under it (boats, the ferry).</summary>
    public class Floating : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] float response = 0.8f;
        [SerializeField] float tilt = 1f;

        Vector3 restPosition;
        Quaternion restRotation;

#if UNITY_EDITOR
        public void Configure(float response, float tilt) { this.response = response; this.tilt = tilt; }
#endif

        void Start()
        {
            restPosition = transform.position;
            restRotation = transform.rotation;
        }

        void Update()
        {
            float h = SeaWaves.HeightAt(restPosition.x, restPosition.z, out float dx, out float dz);
            if (!SeaWaves.Active)
            {
                // No wave mesh (a lake): a gentle bob of its own.
                float t = Time.time + restPosition.x * 0.37f;
                h = Mathf.Sin(t * 1.1f) * 0.05f;
                dx = Mathf.Sin(t * 0.8f) * 0.02f;
                dz = Mathf.Cos(t * 0.9f) * 0.02f;
            }
            transform.position = restPosition + Vector3.up * h * response;
            // Lean with the slope of the water under the hull.
            var normal = new Vector3(-dx * tilt * response, 1f, -dz * tilt * response).normalized;
            transform.rotation = Quaternion.FromToRotation(Vector3.up, normal) * restRotation;
        }
    }
}
