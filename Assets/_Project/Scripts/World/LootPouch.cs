using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>A small glowing pouch on the ground: collected when the player walks over it.</summary>
    public class LootPouch : MonoBehaviour
    {
        // GUESS: 90 s to pick it up, collected within 1.8 m.
        const float Lifetime = 90f, PickupRadius = 1.8f;
        static readonly Color Glow = new Color(1f, 0.78f, 0.3f);
        static Material material;

        Loot loot;
        float born;
        Vector3 basePosition;
        Transform body;

        public static LootPouch Spawn(Vector3 at, Loot loot)
        {
            // Find the ground under the fallen opponent, so the pouch doesn't hang in the air or sink.
            var start = at + Vector3.up * 1.5f;
            if (Physics.Raycast(start, Vector3.down, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore)) at = hit.point;
            var root = new GameObject("Loot Pouch");
            root.transform.position = at + Vector3.up * 0.35f;
            var pouch = root.AddComponent<LootPouch>();
            pouch.loot = loot;
            pouch.born = Time.time;
            pouch.basePosition = root.transform.position;

            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(root.transform, false);
            go.transform.localScale = new Vector3(0.3f, 0.26f, 0.3f);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.55f, 0.38f, 0.2f) };
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", Glow * 1.6f);
            }
            go.GetComponent<Renderer>().sharedMaterial = material;
            pouch.body = go.transform;

            var light = new GameObject("Glow").AddComponent<Light>();
            light.transform.SetParent(root.transform, false);
            light.type = LightType.Point;
            light.range = 3f;
            light.intensity = 1.6f;
            light.color = Glow;
            light.shadows = LightShadows.None;
            return pouch;
        }

        void Update()
        {
            float age = Time.time - born;
            if (age > Lifetime)
            {
                Destroy(gameObject);
                return;
            }
            transform.position = basePosition + Vector3.up * (0.08f * Mathf.Sin(age * 2.6f));
            if (body != null) body.Rotate(0f, 70f * Time.deltaTime, 0f, Space.World);
            // Blink in the last ten seconds.
            if (body != null && age > Lifetime - 10f) body.gameObject.SetActive(Mathf.Repeat(age * 4f, 1f) > 0.3f);

            var session = GameSession.Instance;
            var player = session != null ? session.Player : null;
            if (player == null || player.Health.IsDead) return;
            var d = player.transform.position - transform.position;
            d.y = 0f;
            if (d.magnitude <= PickupRadius) Collect(session, player);
        }

        void Collect(GameSession session, PlayerContext player)
        {
            var p = session.Progression;
            var got = new List<string>();
            var left = new List<string>();
            foreach (var st in loot.items)
            {
                var def = Items.Get(st.id);
                int added = Inventory.Add(p.State, st.id, st.count);
                if (added > 0) got.Add(added > 1 ? $"{added}× {def.name}" : def.name);
                if (added < st.count) left.Add(def.name);
            }
            if (loot.jenny > 0)
            {
                p.State.jenny += loot.jenny;
                got.Add($"{loot.jenny:N0} J");
            }
            p.NotifyChanged();
            var text = new StringBuilder();
            if (got.Count > 0) text.Append("Picked up ").Append(string.Join(", ", got)).Append('.');
            if (left.Count > 0) text.Append(text.Length > 0 ? " " : "").Append("Bag full: left ").Append(string.Join(", ", left)).Append('.');
            if (text.Length > 0) session.PushNotice(text.ToString(), 3.5f);
            if (got.Count > 0) DamageNumbers.Callout(player.transform.position + Vector3.up * 2.4f, "+" + got[0] + (got.Count > 1 ? " …" : ""));
            ImpactEffects.TrainingStep(transform.position, 2);
            Destroy(gameObject);
        }
    }
}
