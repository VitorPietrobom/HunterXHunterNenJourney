using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// A low-poly four-legged animal put together from primitives when the game starts (deer, rabbit or wolf), and
    /// its procedural motion: legs swing with speed, the head dips to graze, a rabbit hops, a tail wags. On a wolf
    /// that is an <see cref="EnemyController"/>, it also crouches through the wind-up and lunges on the strike.
    /// </summary>
    public class Quadruped : MonoBehaviour
    {
        public enum Kind { Deer, Rabbit, Wolf }

        [SerializeField] Kind kind;
        [SerializeField] int seed;

        Transform body, head, tail;
        Transform[] legs;
        Vector3 bodyRest, headRest;
        float legLength, stride, phase, lunge;
        Vector3 lastPosition;
        float speed;
        EnemyController enemy;
        static Material fur, furDark, furLight, antler, eye, nose;

        /// <summary>Grazing: the head goes down (set by <see cref="Critter"/>).</summary>
        public bool Grazing { get; set; }
        /// <summary>Alert: head up, ears pricked (set by <see cref="Critter"/>).</summary>
        public bool Alert { get; set; }

        public void Configure(Kind k, int s)
        {
            kind = k;
            seed = s;
        }

        void Awake()
        {
            enemy = GetComponent<EnemyController>();
            if (enemy != null) enemy.AttackLaunched += () => lunge = 1f;
            Build();
            lastPosition = transform.position;
            phase = seed * 1.37f;
        }

        // ------------------------------------------------------------------ Construction

        static Material Lit(string name, Color c)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(shader) { name = name, color = c };
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.12f);
            return m;
        }

        static void EnsureMaterials()
        {
            if (fur != null) return;
            fur = Lit("Fur", new Color(0.55f, 0.36f, 0.2f));
            furDark = Lit("FurDark", new Color(0.33f, 0.33f, 0.36f));
            furLight = Lit("FurLight", new Color(0.85f, 0.8f, 0.72f));
            antler = Lit("Antler", new Color(0.78f, 0.7f, 0.56f));
            eye = Lit("Eye", new Color(0.05f, 0.04f, 0.04f));
            nose = Lit("Nose", new Color(0.12f, 0.09f, 0.08f));
        }

        static Transform Part(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }

        static Transform Pivot(string name, Transform parent, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        void Build()
        {
            EnsureMaterials();
            var root = Pivot("Model", transform, Vector3.zero);
            switch (kind)
            {
                case Kind.Deer: BuildDeer(root); break;
                case Kind.Rabbit: BuildRabbit(root); break;
                default: BuildWolf(root); break;
            }
            bodyRest = body.localPosition;
            if (head != null) headRest = head.localEulerAngles;
        }

        void Legs(Transform parent, float hipY, float halfWidth, float front, float back, float length, float thickness, Material mat)
        {
            legLength = length;
            legs = new Transform[4];
            Vector3[] hips = { new Vector3(-halfWidth, hipY, front), new Vector3(halfWidth, hipY, front), new Vector3(-halfWidth, hipY, back), new Vector3(halfWidth, hipY, back) };
            for (int i = 0; i < 4; i++)
            {
                legs[i] = Pivot("Leg", parent, hips[i]);
                Part(PrimitiveType.Cylinder, "Shin", legs[i], new Vector3(0f, -length * 0.5f, 0f), new Vector3(thickness, length * 0.5f, thickness), mat);
            }
        }

        void BuildDeer(Transform root)
        {
            body = Pivot("Body", root, new Vector3(0f, 1.0f, 0f));
            Part(PrimitiveType.Capsule, "Torso", body, Vector3.zero, new Vector3(0.42f, 0.62f, 0.45f), fur, new Vector3(90f, 0f, 0f));
            Part(PrimitiveType.Sphere, "Belly", body, new Vector3(0f, -0.1f, 0f), new Vector3(0.34f, 0.3f, 0.9f), furLight);
            // A neck that leans forward out of the shoulders, and a long, tapering head.
            var neck = Pivot("Neck", body, new Vector3(0f, 0.1f, 0.48f));
            Part(PrimitiveType.Capsule, "NeckMesh", neck, new Vector3(0f, 0.2f, 0.1f), new Vector3(0.2f, 0.27f, 0.22f), fur, new Vector3(28f, 0f, 0f));
            head = Pivot("Head", neck, new Vector3(0f, 0.44f, 0.24f));
            Part(PrimitiveType.Sphere, "Skull", head, Vector3.zero, new Vector3(0.19f, 0.19f, 0.26f), fur);
            Part(PrimitiveType.Capsule, "Muzzle", head, new Vector3(0f, -0.05f, 0.17f), new Vector3(0.11f, 0.12f, 0.1f), fur, new Vector3(100f, 0f, 0f));
            Part(PrimitiveType.Sphere, "Chin", head, new Vector3(0f, -0.08f, 0.17f), new Vector3(0.09f, 0.05f, 0.16f), furLight);
            Part(PrimitiveType.Sphere, "Nose", head, new Vector3(0f, -0.04f, 0.28f), Vector3.one * 0.055f, nose);
            Part(PrimitiveType.Sphere, "EyeL", head, new Vector3(-0.085f, 0.03f, 0.04f), Vector3.one * 0.045f, eye);
            Part(PrimitiveType.Sphere, "EyeR", head, new Vector3(0.085f, 0.03f, 0.04f), Vector3.one * 0.045f, eye);
            // Big, pointed ears held out to the sides.
            Part(PrimitiveType.Capsule, "EarL", head, new Vector3(-0.15f, 0.1f, -0.06f), new Vector3(0.06f, 0.11f, 0.035f), fur, new Vector3(0f, 10f, 62f));
            Part(PrimitiveType.Capsule, "EarR", head, new Vector3(0.15f, 0.1f, -0.06f), new Vector3(0.06f, 0.11f, 0.035f), fur, new Vector3(0f, -10f, -62f));
            if (seed % 2 == 0)
                for (int side = -1; side <= 1; side += 2)
                {
                    var a = Part(PrimitiveType.Cylinder, "Antler", head, new Vector3(0.06f * side, 0.24f, -0.04f), new Vector3(0.025f, 0.14f, 0.025f), antler, new Vector3(-15f, 0f, -20f * side));
                    Part(PrimitiveType.Cylinder, "Tine", a, new Vector3(0f, 0.5f, 0.6f), new Vector3(0.8f, 0.6f, 0.8f), antler, new Vector3(50f, 0f, 0f));
                    Part(PrimitiveType.Cylinder, "Tine", a, new Vector3(0f, 0.9f, -0.2f), new Vector3(0.8f, 0.5f, 0.8f), antler, new Vector3(-30f, 0f, 0f));
                }
            tail = Pivot("Tail", body, new Vector3(0f, 0.12f, -0.6f));
            Part(PrimitiveType.Sphere, "TailMesh", tail, new Vector3(0f, 0.02f, -0.05f), new Vector3(0.1f, 0.14f, 0.08f), furLight);
            Legs(root, 0.9f, 0.14f, 0.4f, -0.42f, 0.9f, 0.065f, fur);
            foreach (var leg in legs) Part(PrimitiveType.Sphere, "Hoof", leg, new Vector3(0f, -0.88f, 0.01f), new Vector3(0.08f, 0.05f, 0.1f), nose);
            stride = 0.6f;
        }

        void BuildRabbit(Transform root)
        {
            var coat = seed % 3 == 0 ? furLight : seed % 3 == 1 ? fur : furDark;
            body = Pivot("Body", root, new Vector3(0f, 0.2f, 0f));
            Part(PrimitiveType.Sphere, "Torso", body, Vector3.zero, new Vector3(0.26f, 0.24f, 0.36f), coat);
            head = Pivot("Head", body, new Vector3(0f, 0.12f, 0.17f));
            Part(PrimitiveType.Sphere, "Skull", head, Vector3.zero, new Vector3(0.16f, 0.15f, 0.17f), coat);
            Part(PrimitiveType.Sphere, "EyeL", head, new Vector3(-0.065f, 0.02f, 0.05f), Vector3.one * 0.03f, eye);
            Part(PrimitiveType.Sphere, "EyeR", head, new Vector3(0.065f, 0.02f, 0.05f), Vector3.one * 0.03f, eye);
            Part(PrimitiveType.Sphere, "Nose", head, new Vector3(0f, -0.01f, 0.085f), Vector3.one * 0.025f, nose);
            Part(PrimitiveType.Capsule, "EarL", head, new Vector3(-0.035f, 0.14f, -0.02f), new Vector3(0.045f, 0.1f, 0.025f), coat, new Vector3(-15f, 0f, 8f));
            Part(PrimitiveType.Capsule, "EarR", head, new Vector3(0.035f, 0.14f, -0.02f), new Vector3(0.045f, 0.1f, 0.025f), coat, new Vector3(-15f, 0f, -8f));
            tail = Pivot("Tail", body, new Vector3(0f, 0.04f, -0.18f));
            Part(PrimitiveType.Sphere, "Puff", tail, Vector3.zero, Vector3.one * 0.08f, furLight);
            Legs(root, 0.12f, 0.08f, 0.1f, -0.1f, 0.12f, 0.04f, coat);
            stride = 0.35f;
        }

        void BuildWolf(Transform root)
        {
            body = Pivot("Body", root, new Vector3(0f, 0.78f, 0f));
            Part(PrimitiveType.Capsule, "Torso", body, Vector3.zero, new Vector3(0.4f, 0.55f, 0.42f), furDark, new Vector3(90f, 0f, 0f));
            Part(PrimitiveType.Sphere, "Ruff", body, new Vector3(0f, 0.04f, 0.35f), new Vector3(0.46f, 0.46f, 0.4f), furDark);
            Part(PrimitiveType.Sphere, "Chest", body, new Vector3(0f, -0.1f, 0.3f), new Vector3(0.3f, 0.3f, 0.35f), furLight);
            head = Pivot("Head", body, new Vector3(0f, 0.18f, 0.6f));
            Part(PrimitiveType.Sphere, "Skull", head, Vector3.zero, new Vector3(0.26f, 0.24f, 0.28f), furDark);
            Part(PrimitiveType.Cube, "Snout", head, new Vector3(0f, -0.05f, 0.2f), new Vector3(0.12f, 0.1f, 0.24f), furDark, new Vector3(8f, 0f, 0f));
            Part(PrimitiveType.Sphere, "Nose", head, new Vector3(0f, -0.02f, 0.32f), Vector3.one * 0.06f, nose);
            // Eyes that catch the light at night.
            var glow = Lit("WolfEye", new Color(1f, 0.75f, 0.2f));
            glow.EnableKeyword("_EMISSION");
            glow.SetColor("_EmissionColor", new Color(1.6f, 0.9f, 0.2f));
            Part(PrimitiveType.Sphere, "EyeL", head, new Vector3(-0.08f, 0.05f, 0.11f), Vector3.one * 0.045f, glow);
            Part(PrimitiveType.Sphere, "EyeR", head, new Vector3(0.08f, 0.05f, 0.11f), Vector3.one * 0.045f, glow);
            Part(PrimitiveType.Cube, "EarL", head, new Vector3(-0.08f, 0.15f, -0.04f), new Vector3(0.07f, 0.14f, 0.04f), furDark, new Vector3(0f, 0f, 12f));
            Part(PrimitiveType.Cube, "EarR", head, new Vector3(0.08f, 0.15f, -0.04f), new Vector3(0.07f, 0.14f, 0.04f), furDark, new Vector3(0f, 0f, -12f));
            tail = Pivot("Tail", body, new Vector3(0f, 0.08f, -0.55f));
            Part(PrimitiveType.Capsule, "TailMesh", tail, new Vector3(0f, -0.1f, -0.18f), new Vector3(0.12f, 0.25f, 0.12f), furDark, new Vector3(-50f, 0f, 0f));
            Legs(root, 0.66f, 0.13f, 0.36f, -0.36f, 0.66f, 0.08f, furDark);
            stride = 0.75f;
        }

        // ------------------------------------------------------------------ Motion

        void LateUpdate()
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            Vector3 delta = transform.position - lastPosition;
            delta.y = 0f;
            lastPosition = transform.position;
            speed = Mathf.Lerp(speed, delta.magnitude / dt, 1f - Mathf.Exp(-10f * dt));
            if (enemy != null && enemy.IsDefeated) return;

            float t = Time.time;
            phase += speed / Mathf.Max(0.1f, stride) * dt * Mathf.PI;
            float moving = Mathf.Clamp01(speed / 1.5f);

            if (kind == Kind.Rabbit)
            {
                // Hop: the whole body arcs on each bound, ears flat when fast.
                float hop = moving > 0.05f ? Mathf.Abs(Mathf.Sin(phase)) * 0.22f * Mathf.Clamp01(speed / 2f + 0.3f) : 0f;
                body.localPosition = bodyRest + Vector3.up * hop;
                for (int i = 0; i < 4; i++) legs[i].localRotation = Quaternion.Euler(Mathf.Sin(phase * 2f) * 40f * moving * (i < 2 ? 1f : -1f), 0f, 0f);
            }
            else
            {
                // A trot: diagonal pairs together; a gallop at speed.
                float swing = Mathf.Lerp(0f, 32f, moving);
                for (int i = 0; i < 4; i++)
                {
                    bool pairA = i == 0 || i == 3;
                    float p = phase + (pairA ? 0f : Mathf.PI) + (speed > 5f && i >= 2 ? 0.6f : 0f);
                    legs[i].localRotation = Quaternion.Euler(Mathf.Sin(p) * swing, 0f, 0f);
                }
                float bob = Mathf.Abs(Mathf.Sin(phase)) * 0.04f * moving;
                body.localPosition = bodyRest + Vector3.up * bob;
            }

            // Head: grazing dips low, alert lifts it, otherwise it looks about now and then.
            if (head != null)
            {
                float pitch = Grazing ? 55f : Alert ? -14f : Mathf.Sin(t * 0.4f + seed) * 6f;
                float yaw = Alert || Grazing ? 0f : Mathf.Sin(t * 0.27f + seed * 2f) * 22f * (1f - moving);
                if (Grazing) pitch += Mathf.Sin(t * 5f + seed) * 4f; // nibbling
                var target = Quaternion.Euler(headRest.x + pitch, headRest.y + yaw, headRest.z);
                head.localRotation = Quaternion.Slerp(head.localRotation, target, 1f - Mathf.Exp(-5f * dt));
            }
            if (tail != null)
            {
                float wag = kind == Kind.Wolf ? Mathf.Sin(t * 3f) * 12f : Mathf.Sin(t * 9f + seed) * 18f * (Alert ? 1f : 0.2f);
                tail.localRotation = Quaternion.Euler(0f, wag, 0f);
            }

            if (enemy != null) WolfPose(dt);
        }

        /// <summary>A wolf crouches back as it winds up, springs forward on the bite, and flinches when staggered.</summary>
        void WolfPose(float dt)
        {
            lunge = Mathf.MoveTowards(lunge, 0f, dt * 3.5f);
            float crouch = enemy.IsTelegraphing ? Mathf.SmoothStep(0f, 1f, enemy.TelegraphProgress) : 0f;
            Vector3 offset = new Vector3(0f, -0.18f * crouch, -0.2f * crouch + 0.45f * Mathf.Sin(lunge * Mathf.PI));
            if (enemy.IsStaggered) offset += new Vector3(Mathf.Sin(Time.time * 40f) * 0.04f, 0f, -0.1f);
            body.localPosition += offset;
            if (head != null && crouch > 0f) head.localRotation *= Quaternion.Euler(-12f * crouch, 0f, 0f);
        }
    }
}
