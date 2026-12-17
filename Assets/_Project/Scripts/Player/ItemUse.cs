using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Using consumables from the bag: from the dashboard's Bag page, or H for a quick heal (a Healing Salve, else a
    /// Field Ration). Items share a short cooldown so a fight can't be won by drinking.
    /// </summary>
    public class ItemUse : MonoBehaviour
    {
        // GUESS: 8 s between items, in or out of a fight.
        public const float Cooldown = 8f;
        static readonly string[] QuickHeal = { Items.Salve, Items.Ration };

        static float readyAt;
        PlayerContext player;

        public static float CooldownLeft => Mathf.Max(0f, readyAt - Time.time);

        void Awake() => player = GetComponent<PlayerContext>();

        void Update()
        {
            var session = GameSession.Instance;
            if (session == null || player == null || player.Input == null || session.InputBlocked) return;
            if (GUIUtility.keyboardControl != 0 || !player.Input.UseItemPressed) return;
            var s = session.Progression.State;
            foreach (var id in QuickHeal)
            {
                if (Inventory.Count(s, id) <= 0) continue;
                TryUse(id, player, out string message);
                session.PushNotice(message, 2.5f);
                return;
            }
            session.PushNotice("No healing items. The trader in the village plaza sells salves.", 2.5f);
        }

        /// <summary>The quick-heal item H would use now (null when the bag has none).</summary>
        public static string QuickHealItem(PlayerState s)
        {
            foreach (var id in QuickHeal)
                if (Inventory.Count(s, id) > 0) return id;
            return null;
        }

        /// <summary>Uses one of the item, if it would do something. The message says what happened (or why not).</summary>
        public static bool TryUse(string id, PlayerContext player, out string message)
        {
            var session = GameSession.Instance;
            var def = Items.Get(id);
            message = "";
            if (session == null || player == null || !def.IsValid) return false;
            var p = session.Progression;
            if (def.kind != ItemKind.Consumable) { message = $"{def.name} can't be used. The trader buys it."; return false; }
            if (Inventory.Count(p.State, id) <= 0) { message = $"No {def.name} left."; return false; }
            if (player.Health.IsDead) return false;
            if (CooldownLeft > 0f) { message = $"Wait {CooldownLeft:0.0} s before using another item."; return false; }

            switch (def.effect)
            {
                case ItemEffect.Heal:
                    if (player.Health.Fraction >= 0.999f) { message = "You're not hurt."; return false; }
                    player.Health.Heal(player.Health.Max * def.amount);
                    message = $"{def.name}: health restored.";
                    break;
                case ItemEffect.Stamina:
                    if (player.Vitals.Fraction >= 0.999f) { message = "You're not out of breath."; return false; }
                    player.Vitals.RestoreFull();
                    message = $"{def.name}: stamina back.";
                    break;
                case ItemEffect.Ration:
                    if (player.Health.Fraction >= 0.999f && p.Fatigue.Immediate <= 0.5f) { message = "You're not hungry."; return false; }
                    player.Health.Heal(player.Health.Max * def.amount);
                    p.Fatigue.Ease(25f, 5f);
                    message = $"{def.name}: health restored, and you feel less tired.";
                    break;
                case ItemEffect.Aura:
                    if (!p.IsAuraAwakened) { message = "Nothing happens. Your aura hasn't awakened."; return false; }
                    var aura = player.Aura;
                    if (aura.Current >= aura.Capacity - 0.5f) { message = "Your aura is already full."; return false; }
                    p.SetAuraCurrent(aura.Current + aura.Capacity * def.amount, aura.Capacity);
                    message = $"{def.name}: your aura settles and fills a little.";
                    break;
                default:
                    message = $"{def.name} does nothing.";
                    return false;
            }

            Inventory.Remove(p.State, id);
            readyAt = Time.time + Cooldown;
            p.NotifyChanged();
            ImpactEffects.TrainingHit(player.transform.position + Vector3.up * 1.4f, 0.6f);
            return true;
        }
    }
}
