using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Footfalls that match the stride (longer at a sprint), sounding like what's underfoot, and a thump with dust
    /// when you land from a fall (the camera feels the hard ones).
    /// </summary>
    [RequireComponent(typeof(PlayerMotor))]
    public class Footsteps : MonoBehaviour
    {
        [SerializeField] float walkStride = 1.15f, sprintStride = 2.3f;
        [Tooltip("Falls slower than this (m/s) land quietly; this fast or more lands as hard as it gets.")]
        [SerializeField] float softLanding = 5f, hardLanding = 16f;

        PlayerMotor motor;
        float travelled;

        void Awake() => motor = GetComponent<PlayerMotor>();
        void OnEnable() { if (motor != null) motor.Landed += OnLanded; }
        void OnDisable() { if (motor != null) motor.Landed -= OnLanded; }

        void Update()
        {
            if (!motor.IsGrounded || motor.IsDodging) { travelled = 0f; return; }
            float speed = motor.PlanarVelocity.magnitude;
            if (speed < 0.5f) { travelled = Mathf.Min(travelled, 0.3f); return; }
            float pace = Mathf.InverseLerp(3f, 15f, speed);
            travelled += speed * Time.deltaTime;
            float stride = Mathf.Lerp(walkStride, sprintStride, pace);
            if (travelled < stride) return;
            travelled -= stride;
            ImpactEffects.Footstep(SurfaceBelow(), pace);
        }

        void OnLanded(float impact)
        {
            float strength = Mathf.InverseLerp(softLanding, hardLanding, impact);
            ImpactEffects.Land(motor.FeetPosition, Mathf.Max(0.15f, strength), SurfaceBelow());
            if (strength > 0.3f) ThirdPersonCamera.AddShake(0.25f * strength);
            travelled = 0f;
        }

        ImpactEffects.Surface SurfaceBelow()
        {
            if (!Physics.Raycast(motor.FeetPosition + Vector3.up * 0.2f, Vector3.down, out var hit, 0.8f, ~0, QueryTriggerInteraction.Ignore))
                return ImpactEffects.Surface.Soft;
            if (hit.collider is TerrainCollider) return ImpactEffects.Surface.Soft;
            var r = hit.collider.GetComponent<Renderer>();
            string name = (r != null && r.sharedMaterial != null ? r.sharedMaterial.name : "") + " " + hit.collider.name;
            if (Has(name, "Wood", "Timber", "Plank", "Pier", "Deck", "Dock", "Rubber", "Bench")) return ImpactEffects.Surface.Wood;
            if (Has(name, "Stone", "Wall", "Rock", "Cliff", "Arena", "Tower", "Floor", "Tunnel", "Castle", "Pad")) return ImpactEffects.Surface.Stone;
            return ImpactEffects.Surface.Soft;
        }

        static bool Has(string s, params string[] words)
        {
            foreach (var w in words)
                if (s.IndexOf(w, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }
    }
}
