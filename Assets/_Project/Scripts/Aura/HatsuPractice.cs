using System.Collections.Generic;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Hatsu practice (dashboard → Hatsu → Practice): three straw dummies appear in front of the Hunter and, for 90 s, the
    /// Hatsu can be used even before it's learned in the story — so a freshly written (or AI-written) script can be
    /// tried at once. Dummies never fight back and stand up again 2 s after falling. Practice gives no mastery or XP.
    /// </summary>
    public class HatsuPractice : MonoBehaviour
    {
        public const float Duration = 90f;
        const float DummyHealth = 400f;

        static Material straw;
        readonly List<EnemyController> dummies = new List<EnemyController>();
        readonly Dictionary<EnemyController, float> downSince = new Dictionary<EnemyController, float>();
        float until;

        public static HatsuPractice Current { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Current = null;
        public float Remaining => Mathf.Max(0f, until - Time.time);

        /// <summary>Starts (or restarts) practice in front of the player.</summary>
        public static void Begin(PlayerContext player)
        {
            if (Current != null) Current.End(false);
            var practice = player.gameObject.AddComponent<HatsuPractice>();
            practice.until = Time.time + Duration;
            practice.Spawn(player);
            Current = practice;
            GameSession.Instance.PushNotice($"Practice for {Duration:0} s: V and 1 2 3 try your Hatsu on the dummies. (No mastery or XP.)", 4f);
        }

        void Spawn(PlayerContext player)
        {
            var t = player.transform;
            for (int i = -1; i <= 1; i++)
            {
                Vector3 at = t.position + Quaternion.Euler(0f, i * 28f, 0f) * t.forward * (6f + Mathf.Abs(i) * 1.5f);
                if (Physics.Raycast(at + Vector3.up * 10f, Vector3.down, out var ground, 30f, ~0, QueryTriggerInteraction.Ignore))
                    at = ground.point;
                dummies.Add(Dummy(at, t.position, player.Combat, i + 2));
            }
        }

        static EnemyController Dummy(Vector3 at, Vector3 lookAt, PlayerCombat player, int n)
        {
            var host = new GameObject($"Practice Dummy {n}");
            host.transform.position = at + Vector3.up * 0.05f;
            var look = lookAt - at;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f) host.transform.rotation = Quaternion.LookRotation(look);
            var cc = host.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = Vector3.up * 0.92f;
            host.AddComponent<Health>();

            if (straw == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                straw = new Material(shader) { color = new Color(0.82f, 0.68f, 0.38f) };
            }
            Part(PrimitiveType.Capsule, host.transform, new Vector3(0f, 0.9f, 0f), new Vector3(0.6f, 0.65f, 0.6f));
            Part(PrimitiveType.Sphere, host.transform, new Vector3(0f, 1.72f, 0f), Vector3.one * 0.38f);
            Part(PrimitiveType.Cube, host.transform, new Vector3(0f, 1.25f, 0f), new Vector3(1.3f, 0.12f, 0.12f));
            Part(PrimitiveType.Cylinder, host.transform, new Vector3(0f, 0.25f, 0f), new Vector3(0.08f, 0.25f, 0.08f));

            var enemy = host.AddComponent<EnemyController>();
            enemy.MakeDummy("Practice Dummy", DummyHealth);
            enemy.Engage(player);
            return enemy;
        }

        static void Part(PrimitiveType type, Transform parent, Vector3 local, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = straw;
        }

        void Update()
        {
            if (Time.time >= until)
            {
                End(true);
                return;
            }
            var player = GetComponent<PlayerCombat>();
            foreach (var d in dummies)
            {
                if (d == null) continue;
                if (!d.IsDefeated)
                {
                    downSince.Remove(d);
                    continue;
                }
                if (!downSince.TryGetValue(d, out float since)) downSince[d] = since = Time.time;
                if (Time.time - since < 2f) continue;
                d.ResetToIdle(); // back on its feet at full health
                d.Engage(player);
                downSince.Remove(d);
            }
        }

        public void End(bool announce)
        {
            foreach (var d in dummies)
                if (d != null) Destroy(d.gameObject);
            dummies.Clear();
            if (Current == this) Current = null;
            if (announce) GameSession.Instance.PushNotice("Practice over — the dummies crumble to straw.", 2.5f);
            Destroy(this);
        }

        void OnDestroy()
        {
            foreach (var d in dummies)
                if (d != null) Destroy(d.gameObject);
            if (Current == this) Current = null;
        }
    }
}
