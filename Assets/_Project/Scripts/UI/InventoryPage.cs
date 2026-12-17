using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// The dashboard's Bag page: Jenny, consumables (use or throw away) and materials (what the trader pays for them).
    /// </summary>
    public class InventoryPage
    {
        Vector2 scroll;
        string note = "";

        public void Draw(Rect area, GameSession session)
        {
            var p = session.Progression;
            var s = p.State;
            // A stone card like the other pages (the title used to be squeezed to a sliver beside the hint line).
            var card = new Rect(area.x, area.y + 22f, area.width, area.height - 22f);
            HudGui.LintelCard(card);
            GUILayout.BeginArea(new Rect(card.x + 28f, card.y + 22f, card.width - 56f, card.height - 40f));
            HudGui.CardTitle("Inventory");
            string cd = ItemUse.CooldownLeft > 0f ? $"Next item in {ItemUse.CooldownLeft:0.0} s · " : "";
            GUILayout.Label($"{cd}H uses a healing item. Enemies drop materials: sell them at the Trader in Whale Cove's plaza.", HudGui.Small);
            GUILayout.Space(6);
            if (note.Length > 0) GUILayout.Label($"<i>{note}</i>", HudGui.Wrap);
            scroll = GUILayout.BeginScrollView(scroll);

            HudGui.SectionHeader("Consumables");
            bool any = false;
            foreach (var d in Items.All)
            {
                if (d.kind != ItemKind.Consumable) continue;
                int n = Inventory.Count(s, d.id);
                if (n <= 0) continue;
                any = true;
                GUILayout.BeginHorizontal(HudGui.RowBox);
                GUILayout.BeginVertical();
                GUILayout.Label($"{d.name}  <color=#b9b3a6><size=13>×{n} (max {Items.MaxConsumables})</size></color>", HudGui.Strong);
                GUILayout.Label(d.blurb, HudGui.Small);
                GUILayout.EndVertical();
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Use", HudGui.PrimaryButton, HudGui.Fit("Use", 100, HudGui.PrimaryButton), GUILayout.Height(40)))
                    ItemUse.TryUse(d.id, session.Player, out note);
                if (GUILayout.Button("Drop 1", HudGui.Fit("Drop 1", 100), GUILayout.Height(40)))
                {
                    Inventory.Remove(s, d.id);
                    note = $"You leave a {d.name} behind.";
                    p.NotifyChanged();
                }
                GUILayout.EndHorizontal();
                GUILayout.Space(4);
            }
            if (!any) GUILayout.Label("<color=#b9b3a6>None. The Trader sells salves, bottles, rations and moon-herb tea.</color>", HudGui.Wrap);

            HudGui.SectionHeader("Materials");
            any = false;
            long worth = 0;
            foreach (var d in Items.All)
            {
                if (d.kind != ItemKind.Material) continue;
                int n = Inventory.Count(s, d.id);
                if (n <= 0) continue;
                any = true;
                worth += d.sellValue * n;
                GUILayout.BeginVertical(HudGui.RowBox);
                GUILayout.Label($"{d.name}  <color=#b9b3a6><size=13>×{n} · the trader pays {d.sellValue:N0} J each</size></color>", HudGui.Strong);
                GUILayout.Label(d.blurb, HudGui.Small);
                GUILayout.EndVertical();
                GUILayout.Space(4);
            }
            if (!any) GUILayout.Label("<color=#b9b3a6>None yet. Wolves, chimera ants and exam beasts leave something behind when they fall.</color>", HudGui.Wrap);
            else GUILayout.Label($"<color=#b9b3a6>Worth {worth:N0} J at the Trader.</color>", HudGui.Small);

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
    }
}
