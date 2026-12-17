using System.Collections.Generic;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// The journal's Inventory page, in three columns: what you wear (the outfitter's gear, always on once bought, and
    /// what it adds up to), the bag as a grid of tiles with filters, and the chosen item in detail with what it does
    /// and its actions (use, drop, what the trader pays).
    /// </summary>
    public class InventoryPage
    {
        enum Filter { All, Consumables, Materials, Gear }

        /// <summary>One tile: an item in the bag, or a piece of gear you own.</summary>
        struct Entry
        {
            public string id, name, blurb, kindLabel;
            public int count;
            public bool gear, consumable;
            public long sellValue;
            public Color tint;
        }

        int Columns = 6;
        const int MinRows = 4;
        Filter filter;
        string selected;
        string note = "";
        Vector2 gridScroll;
        readonly List<Entry> entries = new List<Entry>();

        static readonly Color ConsumableTint = new Color(0.62f, 0.71f, 0.76f); // mist
        static readonly Color MaterialTint = new Color(0.45f, 0.62f, 0.47f);   // pine
        static readonly Color GearTint = new Color(0.85f, 0.64f, 0.36f);       // bronze

        public void Draw(Rect area, GameSession session)
        {
            var p = session.Progression;
            Collect(p);

            const float gap = 16f;
            float leftW = Mathf.Clamp(area.width * 0.22f, 260f, 320f), rightW = Mathf.Clamp(area.width * 0.25f, 300f, 360f);
            var top = area.y + 12f;
            var h = area.height - 12f;
            var left = new Rect(area.x, top, leftW, h);
            var right = new Rect(area.xMax - rightW, top, rightW, h);
            var mid = new Rect(left.xMax + gap, top, right.x - left.xMax - gap * 2f, h);

            DrawEquipped(left, p);
            DrawGrid(mid, p);
            DrawDetail(right, session);
        }

        void Collect(ProgressionService p)
        {
            entries.Clear();
            var s = p.State;
            if (filter == Filter.All || filter == Filter.Gear)
                foreach (var g in Gear.Outfitter)
                    if (Gear.Owns(p, g.id))
                        entries.Add(new Entry { id = g.id, name = g.name, blurb = g.blurb, kindLabel = $"{Slot(g.id)} · gear", count = 1, gear = true, tint = GearTint });
            foreach (var d in Items.All)
            {
                bool consumable = d.kind == ItemKind.Consumable;
                if (filter == Filter.Gear || (filter == Filter.Consumables && !consumable) || (filter == Filter.Materials && consumable)) continue;
                int n = Inventory.Count(s, d.id);
                if (n <= 0) continue;
                entries.Add(new Entry
                {
                    id = d.id, name = d.name, blurb = d.blurb, count = n, consumable = consumable, sellValue = d.sellValue,
                    kindLabel = consumable ? "consumable" : "material", tint = consumable ? ConsumableTint : MaterialTint,
                });
            }
            if (selected == null || !entries.Exists(e => e.id == selected))
                selected = entries.Count > 0 ? entries[0].id : null;
        }

        // ------------------------------------------------------------------ left: what you wear

        static string Slot(string gearId) => gearId == Gear.Shoes ? "feet" : gearId == Gear.Wraps ? "hands" : "arms";

        void DrawEquipped(Rect r, ProgressionService p)
        {
            HudGui.LintelCard(r);
            var inner = new Rect(r.x + 22f, r.y + 20f, r.width - 44f, r.height - 40f);
            int owned = 0;
            foreach (var g in Gear.Outfitter) if (Gear.Owns(p, g.id)) owned++;
            GUI.Label(new Rect(inner.x, inner.y, inner.width, 30f), HudGui.Track("Equipped"), new GUIStyle(HudGui.Header) { fontSize = 22 });
            GUI.Label(new Rect(inner.x, inner.y + 4f, inner.width, 24f), $"{owned} / {Gear.Outfitter.Length}",
                new GUIStyle(HudGui.Mono) { fontSize = 12, alignment = TextAnchor.MiddleRight, normal = { textColor = HudGui.Ash } });
            GUI.Label(new Rect(inner.x, inner.y + 34f, inner.width, 40f), "Gear is worn as soon as you buy it, at the outfitter in the plaza.", HudGui.Small);

            // A figure in outline, with its three slots: arms, hands, feet.
            float cx = inner.center.x, fy = inner.y + 92f;
            var line = new Color(HudGui.Edge.r, HudGui.Edge.g, HudGui.Edge.b, 0.9f);
            HudGui.Outline(new Rect(cx - 18f, fy, 36f, 36f), line);                 // head
            HudGui.Outline(new Rect(cx - 34f, fy + 46f, 68f, 96f), line);           // body
            HudGui.Fill(new Rect(cx - 52f, fy + 50f, 1f, 80f), line);               // arms
            HudGui.Fill(new Rect(cx + 51f, fy + 50f, 1f, 80f), line);
            HudGui.Fill(new Rect(cx - 18f, fy + 142f, 1f, 70f), line);              // legs
            HudGui.Fill(new Rect(cx + 17f, fy + 142f, 1f, 70f), line);

            const float s = 60f;
            SlotTile(new Rect(inner.xMax - s, fy + 54f, s, s), "Arms", Gear.Pads, p);
            SlotTile(new Rect(inner.x, fy + 120f, s, s), "Hands", Gear.Wraps, p);
            SlotTile(new Rect(cx - s / 2f, fy + 196f, s, s), "Feet", Gear.Shoes, p);

            // What it all adds up to.
            float by = inner.yMax - 56f, bw = (inner.width - 12f) / 3f;
            Bonus(new Rect(inner.x, by, bw, 56f), Pct(Gear.DamageMultiplier(p) - 1f), "Fist damage");
            Bonus(new Rect(inner.x + bw + 6f, by, bw, 56f), Pct(Gear.SpeedMultiplier(p) - 1f), "Run speed");
            Bonus(new Rect(inner.x + (bw + 6f) * 2f, by, bw, 56f), Pct(Gear.DamageTakenMultiplier(p) - 1f), "Damage taken", lowerIsBetter: true);
        }

        static string Pct(float f) => Mathf.Abs(f) < 0.001f ? "0%" : $"{(f > 0 ? "+" : "−")}{Mathf.Abs(f) * 100f:0}%";

        static void Bonus(Rect r, string value, string label, bool lowerIsBetter = false)
        {
            HudGui.Inset(r);
            bool none = value == "0%";
            bool good = !none && (value.StartsWith("+") != lowerIsBetter);
            GUI.Label(new Rect(r.x + 8f, r.y + 6f, r.width - 12f, 22f), value,
                new GUIStyle(HudGui.Mono) { fontSize = 15, font = HudGui.MonoBoldFont, normal = { textColor = none ? HudGui.Ash : good ? new Color(0.55f, 0.85f, 0.55f) : HudGui.Ember } });
            GUI.Label(new Rect(r.x + 8f, r.y + 30f, r.width - 10f, 20f), label, new GUIStyle(HudGui.Small) { fontSize = 12, wordWrap = false, clipping = TextClipping.Clip });
        }

        void SlotTile(Rect r, string label, string gearId, ProgressionService p)
        {
            bool has = Gear.Owns(p, gearId);
            HudGui.Fill(r, HudGui.Night);
            if (has)
            {
                HudGui.Outline(r, selected == gearId ? HudGui.Aura : HudGui.Bronze);
                Glyph(r, gearId, GearTint);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) { selected = gearId; filter = filter == Filter.Consumables || filter == Filter.Materials ? Filter.All : filter; }
            }
            else
                Dashed(r, HudGui.Edge);
            GUI.Label(new Rect(r.x - 30f, r.yMax + 2f, r.width + 60f, 18f), label,
                new GUIStyle(HudGui.Small) { alignment = TextAnchor.UpperCenter, wordWrap = false });
        }

        // ------------------------------------------------------------------ middle: the bag

        void DrawGrid(Rect r, ProgressionService p)
        {
            // Filters, as a row of tabs, and how much is in the bag.
            float x = r.x;
            foreach (Filter f in System.Enum.GetValues(typeof(Filter)))
            {
                string label = f.ToString();
                float w = HudGui.TabButton.CalcSize(new GUIContent(label)).x + 30f;
                var b = new Rect(x, r.y, w, 34f);
                bool on = filter == f;
                HudGui.Fill(b, on ? HudGui.Bronze : HudGui.Slate);
                if (!on) HudGui.Outline(b, HudGui.Edge);
                GUI.Label(b, HudGui.Track(label), new GUIStyle(HudGui.Section) { alignment = TextAnchor.MiddleCenter, fontSize = 14, normal = { textColor = on ? HudGui.Night : HudGui.Bone } });
                if (GUI.Button(b, GUIContent.none, GUIStyle.none)) { filter = f; gridScroll = Vector2.zero; }
                x += w + 6f;
            }
            int kinds = 0, pieces = 0;
            foreach (var e in entries) { kinds++; pieces += e.count; }
            GUI.Label(new Rect(r.xMax - 160f, r.y, 160f, 34f), entries.Count == 1 ? "1 kind" : $"{kinds} kinds · {pieces} items",
                new GUIStyle(HudGui.Mono) { fontSize = 12, alignment = TextAnchor.MiddleRight, normal = { textColor = HudGui.Ash } });

            // The grid: square tiles, filled first, then empty slots so it reads as a bag.
            var gridArea = new Rect(r.x, r.y + 50f, r.width, r.height - 50f - 44f);
            Columns = Mathf.Max(4, Mathf.FloorToInt((gridArea.width - 16f + 10f) / 122f));
            float gap = 10f;
            float tile = Mathf.Min(112f, Mathf.Floor((gridArea.width - gap * (Columns - 1) - 16f) / Columns));
            int rows = Mathf.Max(MinRows, Mathf.CeilToInt(entries.Count / (float)Columns));
            var content = new Rect(0f, 0f, gridArea.width - 16f, rows * (tile + gap));
            gridScroll = GUI.BeginScrollView(gridArea, gridScroll, content);
            for (int i = 0; i < rows * Columns; i++)
            {
                var t = new Rect((i % Columns) * (tile + gap), (i / Columns) * (tile + gap), tile, tile);
                if (i >= entries.Count)
                {
                    HudGui.Fill(t, new Color(HudGui.Night.r, HudGui.Night.g, HudGui.Night.b, 0.6f));
                    Dashed(t, new Color(HudGui.Edge.r, HudGui.Edge.g, HudGui.Edge.b, 0.7f));
                    continue;
                }
                var e = entries[i];
                bool sel = e.id == selected;
                HudGui.Fill(t, sel ? HudGui.Granite : HudGui.Slate);
                HudGui.Outline(t, sel ? HudGui.Aura : e.gear ? HudGui.Bronze : HudGui.Edge);
                if (sel) HudGui.Outline(new Rect(t.x + 1f, t.y + 1f, t.width - 2f, t.height - 2f), HudGui.Aura);
                HudGui.Diamond(new Rect(t.x + 6f, t.y + 6f, 9f, 9f), e.tint);
                Glyph(t, e.id, e.gear ? GearTint : HudGui.Bone);
                if (e.count > 1 || e.consumable)
                    GUI.Label(new Rect(t.x, t.yMax - 22f, t.width - 7f, 20f), e.count.ToString(),
                        new GUIStyle(HudGui.Mono) { fontSize = 13, font = HudGui.MonoBoldFont, alignment = TextAnchor.LowerRight, normal = { textColor = HudGui.Bone } });
                if (GUI.Button(t, new GUIContent("", e.name), GUIStyle.none)) { selected = e.id; note = ""; }
            }
            GUI.EndScrollView();

            if (entries.Count == 0)
                GUI.Label(new Rect(gridArea.x, gridArea.y + tile * 0.5f, gridArea.width, 60f), EmptyText(),
                    new GUIStyle(HudGui.Italic) { fontSize = 16, alignment = TextAnchor.MiddleCenter });

            // What the keys do, along the bottom.
            string quick = ItemUse.QuickHealItem(p.State);
            string cd = ItemUse.CooldownLeft > 0f ? $"   ·   next item in {ItemUse.CooldownLeft:0.0} s" : "";
            var keys = new Rect(r.x, r.yMax - 32f, r.width, 28f);
            float kx = KeyHint(keys.x, keys.y, "H", quick != null ? $"quick heal: {Items.Get(quick).name}" : "quick heal (nothing to heal with)");
            GUI.Label(new Rect(kx + 8f, keys.y, keys.width - (kx - keys.x), 28f), cd, new GUIStyle(HudGui.Small) { alignment = TextAnchor.MiddleLeft, wordWrap = false });
        }

        string EmptyText() => filter switch
        {
            Filter.Gear => "No gear yet. The outfitter in the plaza sells shoes, wraps and guard pads.",
            Filter.Materials => "No materials yet. Wolves, chimera ants and exam beasts leave something behind when they fall.",
            Filter.Consumables => "No consumables. The trader in the plaza sells salves, bottles, rations and moon-herb tea.",
            _ => "Your bag is empty. The trader and outfitter in the plaza sell what you need; beasts drop materials.",
        };

        static float KeyHint(float x, float y, string key, string label)
        {
            var cap = new Rect(x, y + 2f, 26f, 24f);
            HudGui.Outline(cap, HudGui.Bronze);
            GUI.Label(cap, key, new GUIStyle(HudGui.MonoCenter) { fontSize = 12, font = HudGui.MonoBoldFont, normal = { textColor = HudGui.Bone } });
            var style = new GUIStyle(HudGui.Small) { alignment = TextAnchor.MiddleLeft, wordWrap = false };
            float w = style.CalcSize(new GUIContent(label)).x;
            GUI.Label(new Rect(cap.xMax + 8f, y, w + 4f, 28f), label, style);
            return cap.xMax + 8f + w;
        }

        // ------------------------------------------------------------------ right: the chosen item

        void DrawDetail(Rect r, GameSession session)
        {
            var p = session.Progression;
            HudGui.LintelCard(r);
            var inner = new Rect(r.x + 22f, r.y + 22f, r.width - 44f, r.height - 44f);
            int at = entries.FindIndex(e => e.id == selected);
            if (at < 0)
            {
                GUI.Label(new Rect(inner.x, inner.y, inner.width, 80f), "Pick an item to see what it does.", new GUIStyle(HudGui.Italic) { fontSize = 16 });
                return;
            }
            var e = entries[at];

            // The item, large.
            var hero = new Rect(inner.x, inner.y, inner.width, 150f);
            HudGui.Fill(hero, HudGui.Night);
            HudGui.Outline(hero, HudGui.Edge);
            Glyph(hero, e.id, e.gear ? GearTint : HudGui.Bone, big: true);

            float y = hero.yMax + 16f;
            var nameStyle = new GUIStyle(HudGui.Header) { fontSize = 22, wordWrap = false };
            string nameText = HudGui.TrackWrapped(e.name, nameStyle, inner.width);
            float nameH = nameStyle.CalcSize(new GUIContent(nameText)).y;
            GUI.Label(new Rect(inner.x, y, inner.width, nameH), nameText, nameStyle);
            y += nameH + 2f;
            GUI.Label(new Rect(inner.x, y, inner.width, 18f), e.kindLabel.ToUpperInvariant() + (e.count > 1 ? $"  ·  ×{e.count}" : ""),
                new GUIStyle(HudGui.Mono) { fontSize = 11, normal = { textColor = HudGui.Ash } });
            y += 26f;
            var blurb = new GUIStyle(HudGui.Wrap) { fontSize = 15 };
            float bh = blurb.CalcHeight(new GUIContent(e.blurb), inner.width);
            GUI.Label(new Rect(inner.x, y, inner.width, bh), e.blurb, blurb);
            y += bh + 14f;

            // The plain facts, in an inset.
            var facts = Facts(e, p);
            if (facts.Count > 0)
            {
                float fh = 34f + facts.Count * 24f;
                var box = new Rect(inner.x, y, inner.width, fh);
                HudGui.Inset(box);
                GUI.Label(new Rect(box.x + 12f, box.y + 8f, box.width - 24f, 20f), HudGui.Track(e.gear ? "While worn" : e.consumable ? "When used" : "Worth"), HudGui.Section);
                for (int i = 0; i < facts.Count; i++)
                {
                    var row = new Rect(box.x + 12f, box.y + 32f + i * 24f, box.width - 24f, 22f);
                    GUI.Label(row, facts[i].Item1, new GUIStyle(HudGui.Label) { fontSize = 14 });
                    GUI.Label(row, facts[i].Item2, new GUIStyle(HudGui.Mono) { fontSize = 13, font = HudGui.MonoBoldFont, alignment = TextAnchor.MiddleRight, normal = { textColor = HudGui.Aura } });
                }
                y += fh + 12f;
            }
            if (note.Length > 0)
                GUI.Label(new Rect(inner.x, y, inner.width, 48f), note, new GUIStyle(HudGui.Italic) { fontSize = 14 });

            // Actions along the bottom.
            if (!e.consumable) return;
            float bw = (inner.width - 10f) / 2f, by = inner.yMax - 40f;
            if (HudGui.Button(new Rect(inner.x, by, bw, 40f), "Use", HudGui.PrimaryButton))
                ItemUse.TryUse(e.id, session.Player, out note);
            if (HudGui.Button(new Rect(inner.x + bw + 10f, by, bw, 40f), "Drop one", GUI.skin.button))
            {
                Inventory.Remove(p.State, e.id);
                note = $"You leave a {e.name} behind.";
                p.NotifyChanged();
            }
        }

        static List<(string, string)> Facts(Entry e, ProgressionService p)
        {
            var list = new List<(string, string)>();
            if (e.gear)
            {
                if (e.id == Gear.Shoes) list.Add(("Running and sprinting", "+6%"));
                if (e.id == Gear.Wraps) list.Add(("Damage with your fists", "+8%"));
                if (e.id == Gear.Pads) list.Add(("Damage you take", "−8%"));
                list.Add(("Slot", Slot(e.id)));
                return list;
            }
            var d = Items.Get(e.id);
            if (e.consumable)
            {
                switch (d.effect)
                {
                    case ItemEffect.Heal: list.Add(("Health back", $"{d.amount * 100f:0}%")); break;
                    case ItemEffect.Stamina: list.Add(("Stamina", "back to full")); break;
                    case ItemEffect.Ration: list.Add(("Health back", $"{d.amount * 100f:0}%")); list.Add(("Fatigue", "eases")); break;
                    case ItemEffect.Aura: list.Add(("Aura back", $"{d.amount * 100f:0}%")); break;
                }
                list.Add(("You carry", $"{e.count} / {Items.MaxConsumables}"));
            }
            list.Add(("The trader pays", $"{d.sellValue:N0} J each"));
            if (e.count > 1) list.Add(("All of them", $"{d.sellValue * e.count:N0} J"));
            return list;
        }

        // ------------------------------------------------------------------ drawing

        /// <summary>The item's mark: a short monogram in small caps (the game has no item art yet).</summary>
        static void Glyph(Rect r, string id, Color color, bool big = false)
        {
            string mark = id switch
            {
                Items.Salve => "Sv", Items.Bottle => "Bw", Items.Ration => "Fr", Items.Tea => "Mt",
                Items.Pelt => "Pe", Items.Fang => "Fa", Items.Hide => "Hi", Items.Carapace => "Ca", Items.Mandible => "Md",
                Items.RoyalScale => "Rs", Gear.Shoes => "Tr", Gear.Wraps => "Hw", Gear.Pads => "Gp", _ => "?",
            };
            var style = new GUIStyle(HudGui.Header)
            {
                font = HudGui.CapsBold, fontSize = big ? 56 : Mathf.RoundToInt(r.height * 0.34f), alignment = TextAnchor.MiddleCenter,
                normal = { textColor = color },
            };
            GUI.Label(r, mark, style);
        }

        /// <summary>A dashed 1 px outline, for an empty slot.</summary>
        static void Dashed(Rect r, Color c)
        {
            const float dash = 4f, gapLen = 4f;
            for (float x = r.x; x < r.xMax; x += dash + gapLen)
            {
                float w = Mathf.Min(dash, r.xMax - x);
                HudGui.Fill(new Rect(x, r.y, w, 1f), c);
                HudGui.Fill(new Rect(x, r.yMax - 1f, w, 1f), c);
            }
            for (float y = r.y; y < r.yMax; y += dash + gapLen)
            {
                float h = Mathf.Min(dash, r.yMax - y);
                HudGui.Fill(new Rect(r.x, y, 1f, h), c);
                HudGui.Fill(new Rect(r.xMax - 1f, y, 1f, h), c);
            }
        }
    }
}
