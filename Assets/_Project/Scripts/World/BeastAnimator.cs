using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Animates the modelled swamp beast (SM_SwampBeast: Body, Head with Jaw, Tail and LegFL/FR/BL/BR parts) from how
    /// it moves and what its <see cref="EnemyController"/> is doing: a diagonal trot, a breathing idle with a swishing
    /// tail, the head rearing back with the jaw gaping during a wind-up, a flinch when staggered, and a collapse onto
    /// its side when beaten.
    /// </summary>
    public class BeastAnimator : MonoBehaviour
    {
        [SerializeField] Transform model;

        Transform body, head, jaw, tail, legFL, legFR, legBL, legBR;
        Quaternion bodyBase, headBase, jawBase, tailBase, flBase, frBase, blBase, brBase, modelBase;
        Vector3 bodyPos, modelPos, last;
        EnemyController enemy;
        float speed, phase, seed, rear, gape, flinch, fall;

        /// <summary>Points the animator at the model (AddComponent runs Awake before this, so the parts are found again).</summary>
        public void SetModel(Transform m)
        {
            model = m;
            Setup();
        }

        void Awake() => Setup();

        void Setup()
        {
            enemy = GetComponent<EnemyController>();
            if (model == null) model = transform;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                if (n.EndsWith("_Body")) body = t;
                else if (n.EndsWith("_Head")) head = t;
                else if (n.EndsWith("_Jaw")) jaw = t;
                else if (n.EndsWith("_Tail")) tail = t;
                else if (n.EndsWith("_LegFL")) legFL = t;
                else if (n.EndsWith("_LegFR")) legFR = t;
                else if (n.EndsWith("_LegBL")) legBL = t;
                else if (n.EndsWith("_LegBR")) legBR = t;
            }
            // The parts arrive side by side under the model: hang the head and tail off the body and the jaw off the
            // head, so they follow its bob and rear.
            if (body && head) head.SetParent(body, true);
            if (head && jaw) jaw.SetParent(head, true);
            if (body && tail) tail.SetParent(body, true);
            if (body) { bodyBase = body.localRotation; bodyPos = body.localPosition; }
            if (head) headBase = head.localRotation;
            if (jaw) jawBase = jaw.localRotation;
            if (tail) tailBase = tail.localRotation;
            if (legFL) flBase = legFL.localRotation;
            if (legFR) frBase = legFR.localRotation;
            if (legBL) blBase = legBL.localRotation;
            if (legBR) brBase = legBR.localRotation;
            modelBase = model.localRotation;
            modelPos = model.localPosition;
            last = transform.position;
            seed = Random.value * 10f;
        }

        void LateUpdate()
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            Vector3 delta = transform.position - last;
            delta.y = 0f;
            last = transform.position;
            speed = Mathf.Lerp(speed, Mathf.Min(delta.magnitude / dt, 10f), 1f - Mathf.Exp(-8f * dt));

            bool defeated = enemy != null && enemy.IsDefeated;
            bool windup = enemy != null && enemy.IsTelegraphing;
            bool staggered = enemy != null && enemy.IsStaggered;
            float k = 1f - Mathf.Exp(-12f * dt);
            rear = Mathf.Lerp(rear, windup ? 1f : 0f, k);
            gape = Mathf.Lerp(gape, windup ? 1f : enemy != null && enemy.IsRecovering ? 0.35f : 0f, k);
            flinch = Mathf.Lerp(flinch, staggered ? 1f : 0f, k);
            fall = Mathf.MoveTowards(fall, defeated ? 1f : 0f, dt * 2.2f);

            float stride = Mathf.Clamp01(speed / 5f);
            phase += dt * (speed > 0.15f ? 5f + speed * 1.6f : 0f);
            float swing = Mathf.Sin(phase) * (10f + 34f * stride) * Mathf.Clamp01(speed * 2f) * (1f - fall);
            float still = 1f - stride;
            float breathe = Mathf.Sin(Time.time * 2.1f + seed) * 0.015f * still;
            float sniff = Mathf.Sin(Time.time * 0.8f + seed) * 6f * still;

            // A trot: diagonal pairs move together.
            if (legFL) legFL.localRotation = flBase * Quaternion.Euler(swing, 0f, 0f);
            if (legBR) legBR.localRotation = brBase * Quaternion.Euler(swing * 0.9f, 0f, 0f);
            if (legFR) legFR.localRotation = frBase * Quaternion.Euler(-swing, 0f, 0f);
            if (legBL) legBL.localRotation = blBase * Quaternion.Euler(-swing * 0.9f, 0f, 0f);

            if (body)
            {
                float bob = Mathf.Abs(Mathf.Cos(phase)) * 0.06f * stride;
                body.localRotation = bodyBase * Quaternion.Euler(-4f * stride - 8f * rear + 6f * flinch, 0f, Mathf.Sin(Time.time * 30f) * 4f * flinch);
                body.localPosition = bodyPos + Vector3.up * (bob + breathe - 0.04f * rear);
            }
            if (head) head.localRotation = headBase * Quaternion.Euler(-28f * rear + 14f * flinch + 4f * stride, sniff, 0f);
            if (jaw) jaw.localRotation = jawBase * Quaternion.Euler(38f * gape + 3f * Mathf.Max(0f, Mathf.Sin(Time.time * 1.3f + seed)) * still, 0f, 0f);
            if (tail) tail.localRotation = tailBase * Quaternion.Euler(-10f * rear, Mathf.Sin(Time.time * (2f + 4f * stride) + seed) * (14f + 10f * stride), 0f);

            // Beaten: it keels over onto its side (lifted by its half-width, so it lies on the ground, not in it).
            float f = Mathf.SmoothStep(0f, 1f, fall);
            model.localRotation = modelBase * Quaternion.Euler(0f, 0f, 84f * f);
            model.localPosition = modelPos + Vector3.up * 0.32f * f;
        }
    }
}
