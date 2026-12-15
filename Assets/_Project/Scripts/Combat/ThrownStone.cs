using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// A stone thrown by a ranged opponent: it flies in a shallow arc at where you stood when it left the hand, so
    /// stepping aside or dodging beats it; a guard (facing the thrower) catches it like any blow.
    /// </summary>
    public class ThrownStone : MonoBehaviour
    {
        const float Speed = 17f;
        const float HitRadius = 0.75f;
        const float Lifetime = 2f;

        EnemyController owner;
        PlayerCombat target;
        float damage;
        Vector3 velocity;
        float age;
        static Material material;

        public static void Throw(EnemyController owner, PlayerCombat target, Vector3 from, float damage)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Thrown Stone";
            Destroy(go.GetComponent<Collider>());
            go.transform.position = from;
            go.transform.localScale = new Vector3(0.2f, 0.17f, 0.19f);
            if (material == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                material = new Material(shader) { color = new Color(0.45f, 0.43f, 0.4f) };
            }
            go.GetComponent<Renderer>().sharedMaterial = material;
            var stone = go.AddComponent<ThrownStone>();
            stone.owner = owner;
            stone.target = target;
            stone.damage = damage;
            // Aim at the chest; lob a little so it reads as a throw, not a bullet.
            Vector3 aim = target.transform.position + Vector3.up * 1.1f;
            Vector3 flat = aim - from;
            float time = flat.magnitude / Speed;
            stone.velocity = flat / Mathf.Max(0.05f, time) + Vector3.up * (0.5f * Gravity * time);
        }

        const float Gravity = 9f;

        void Update()
        {
            float dt = Time.deltaTime;
            age += dt;
            Vector3 from = transform.position;
            velocity += Vector3.down * Gravity * dt;
            Vector3 to = from + velocity * dt;
            transform.position = to;
            transform.Rotate(720f * dt, 360f * dt, 0f, Space.Self);

            if (target != null && owner != null && !target.IsDefeated)
            {
                Vector3 chest = target.transform.position + Vector3.up * 1.1f;
                if (DistanceToSegment(chest, from, to) < HitRadius)
                {
                    target.ReceiveHit(damage, owner);
                    Destroy(gameObject);
                    return;
                }
            }
            // Hit the world (walls, ground, props): a puff of dust.
            if (Physics.Linecast(from, to, out var hit, ~0, QueryTriggerInteraction.Ignore)
                && (target == null || !hit.collider.transform.IsChildOf(target.transform)) && (owner == null || !hit.collider.transform.IsChildOf(owner.transform)))
            {
                ImpactEffects.Land(hit.point, 0.3f, ImpactEffects.Surface.Stone);
                Destroy(gameObject);
                return;
            }
            if (age > Lifetime) Destroy(gameObject);
        }

        static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector3.Distance(p, a + ab * t);
        }
    }
}
