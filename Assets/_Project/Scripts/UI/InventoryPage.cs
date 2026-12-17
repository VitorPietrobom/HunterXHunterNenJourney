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
            GUILayout.BeginArea(area);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"<color=#9aa4b2>Jenny</color> <b><color=#ffc552>{s.jenny:N0} J</color></b>", HudGui.Label);
            GUILayout.FlexibleSpace();
            string cd = ItemUse.CooldownLeft > 0f ? $"Next item in {ItemUse.CooldownLeft:0.0} s · " : "";
            GUILayout.Label($"<color=#9aa4b2>{cd}H uses a healing item. Enemies drop materials: sell them at the Trader in Whale Cove's plaza.</color>", HudGui.Small);
            GUILayout.EndHorizontal();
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
                GUILayout.BeginHorizontal(HudGui.CardBox);
                GUILayout.BeginVertical();
                GUILayout.Label($"<b>{d.name}</b>  <color=#9aa4b2>×{n} (max {Items.MaxConsumables})</color>", HudGui.Label);
                GUILayout.Label(d.blurb, HudGui.Small);
                GUILayout.EndVertical();
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Use", HudGui.PrimaryButton, GUILayout.Width(90), GUILayout.Height(30)))
                    ItemUse.TryUse(d.id, session.Player, out note);
                if (GUILayout.Button("Drop 1", GUILayout.Width(70), GUILayout.Height(30)))
                {
                    Inventory.Remove(s, d.id);
                    note = $"You leave a {d.name} behind.";
                    p.NotifyChanged();
                }
                GUILayout.EndHorizontal();
                GUILayout.Space(4);
            }
            if (!any) GUILayout.Label("<color=#9aa4b2>None. The Trader sells salves, bottles, rations and moon-herb tea.</color>", HudGui.Wrap);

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
                GUILayout.BeginVertical(HudGui.CardBox);
                GUILayout.Label($"<b>{d.name}</b>  <color=#9aa4b2>×{n} · the trader pays {d.sellValue:N0} J each</color>", HudGui.Label);
                GUILayout.Label(d.blurb, HudGui.Small);
                GUILayout.EndVertical();
                GUILayout.Space(4);
            }
            if (!any) GUILayout.Label("<color=#9aa4b2>None yet. Wolves, chimera ants and exam beasts leave something behind when they fall.</color>", HudGui.Wrap);
            else GUILayout.Label($"<color=#9aa4b2>Worth {worth:N0} J at the Trader.</color>", HudGui.Small);

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
    }
}
