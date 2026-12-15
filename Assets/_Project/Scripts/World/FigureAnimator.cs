using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Animates a modelled figure (an SM_Candidate-style prop: Body, LegL/R and ArmL/R parts) from how fast it moves:
    /// a gait with leg and arm swing, a bob and a forward lean when running, a gentle idle sway when standing.
    /// </summary>
    public class FigureAnimator : MonoBehaviour
    {
        Transform legL, legR, armL, armR, body;
        Quaternion legLBase, legRBase, armLBase, armRBase, bodyBase;
        Vector3 bodyPos, last;
        float speed, phase, seed, talk, nextTalk, talkArm;

        void Awake()
        {
            foreach (var t in GetComponentsInChildren<Transform>())
            {
                if (t.name.EndsWith("_LegL")) legL = t;
                else if (t.name.EndsWith("_LegR")) legR = t;
                else if (t.name.EndsWith("_ArmL")) armL = t;
                else if (t.name.EndsWith("_ArmR")) armR = t;
                else if (t.name.EndsWith("_Body")) body = t;
            }
            if (legL) legLBase = legL.localRotation;
            if (legR) legRBase = legR.localRotation;
            if (armL) armLBase = armL.localRotation;
            if (armR) armRBase = armR.localRotation;
            if (body) { bodyBase = body.localRotation; bodyPos = body.localPosition; }
            last = transform.position;
            seed = Random.value * 10f;
            nextTalk = Random.Range(1f, 6f);
        }

        void LateUpdate()
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            Vector3 delta = transform.position - last;
            delta.y = 0f;
            last = transform.position;
            float target = Mathf.Min(delta.magnitude / dt, 12f);
            speed = Mathf.Lerp(speed, target, 1f - Mathf.Exp(-8f * dt));

            float stride = Mathf.Clamp01(speed / 6f);
            phase += dt * (speed > 0.15f ? 4f + speed * 1.3f : 0f);
            float swing = Mathf.Sin(phase) * (12f + 48f * stride) * Mathf.Clamp01(speed * 2f);
            float still = 1f - stride;
            float idle = Mathf.Sin(Time.time * 1.3f + seed) * 5f * still;
            // Standing people talk with their hands now and then.
            nextTalk -= dt;
            if (nextTalk <= 0f)
            {
                nextTalk = Random.Range(2.5f, 8f);
                talk = Random.Range(1.2f, 2.6f);
                talkArm = Random.value < 0.5f ? -1f : 1f;
            }
            talk = Mathf.Max(0f, talk - dt);
            float gesture = Mathf.Sin(Mathf.Clamp01(talk / 0.6f) * Mathf.PI * 0.5f) * (35f + 12f * Mathf.Sin(Time.time * 7f + seed)) * still;
            float gestureL = talkArm < 0f ? gesture : 0f, gestureR = talkArm > 0f ? gesture : 0f;
            float breathe = Mathf.Sin(Time.time * 1.9f + seed) * 0.012f * still;
            float look = Mathf.Sin(Time.time * 0.37f + seed * 2f) * 10f * still;

            if (legL) legL.localRotation = legLBase * Quaternion.Euler(swing, 0f, 0f);
            if (legR) legR.localRotation = legRBase * Quaternion.Euler(-swing, 0f, 0f);
            if (armL) armL.localRotation = armLBase * Quaternion.Euler(-swing * 0.85f + idle - gestureL, 0f, -4f - 10f * stride - gestureL * 0.3f);
            if (armR) armR.localRotation = armRBase * Quaternion.Euler(swing * 0.85f - idle - gestureR, 0f, 4f + 10f * stride + gestureR * 0.3f);
            if (body)
            {
                body.localRotation = bodyBase * Quaternion.Euler(-9f * stride, look, idle * 0.4f);
                body.localPosition = bodyPos + Vector3.up * (Mathf.Abs(Mathf.Sin(phase)) * 0.07f * stride + breathe);
            }
        }
    }
}
