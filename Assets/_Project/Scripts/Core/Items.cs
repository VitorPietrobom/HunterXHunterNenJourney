using System;
using System.Collections.Generic;

namespace HunterAwakening
{
    /// <summary>What an item is for: used from the bag, sold to the trader, or kept for later uses (none yet).</summary>
    public enum ItemKind { Consumable, Material }

    /// <summary>What a consumable does when it's used (see <see cref="ItemUse"/>).</summary>
    public enum ItemEffect { None, Heal, Stamina, Aura, Ration }

    /// <summary>One kind of item: its name, what it does and what it's worth.</summary>
    public readonly struct ItemDef
    {
        public readonly string id, name, blurb;
        public readonly ItemKind kind;
        public readonly ItemEffect effect;
        /// <summary>How strong the effect is (a fraction of the pool it fills, for Heal / Stamina / Aura).</summary>
        public readonly float amount;
        /// <summary>The trader's price (0 = not sold, only found).</summary>
        public readonly long price;
        /// <summary>What the trader pays for one.</summary>
        public readonly long sellValue;

        public ItemDef(string id, string name, ItemKind kind, long price, long sellValue, string blurb,
            ItemEffect effect = ItemEffect.None, float amount = 0f)
        {
            this.id = id;
            this.name = name;
            this.kind = kind;
            this.price = price;
            this.sellValue = sellValue;
            this.blurb = blurb;
            this.effect = effect;
            this.amount = amount;
        }

        public bool IsValid => !string.IsNullOrEmpty(id);
    }

    /// <summary>A pile of one item in the bag.</summary>
    [Serializable]
    public class ItemStack
    {
        public string id;
        public int count;
    }

    /// <summary>
    /// Every item in the game (Roadmap Phase 3). Consumables are bought from the trader or dropped by street fighters;
    /// materials come off the creatures you beat and are sold for Jenny.
    /// </summary>
    public static class Items
    {
        // Consumables
        public const string Salve = "salve", Bottle = "bottle", Tea = "moon_tea", Ration = "ration";
        // Materials
        public const string Pelt = "wolf_pelt", Fang = "wolf_fang", Carapace = "ant_carapace", Mandible = "ant_mandible",
            Hide = "beast_hide", RoyalScale = "royal_scale";

        /// <summary>The most of one item the bag holds (consumables stay a limited supply, materials pile up).</summary>
        public const int MaxConsumables = 9, MaxMaterials = 99;

        // GUESS: prices and sell values are first numbers, to be tuned against quest rewards (300–5000 J) and the
        // ferry (500 J). A night of wolves (~6 kills) should pay about one ferry trip.
        public static readonly ItemDef[] All =
        {
            new ItemDef(Salve, "Healing Salve", ItemKind.Consumable, 120, 30,
                "A tin of herb paste for cuts and bruises. Heals 40% of your health.", ItemEffect.Heal, 0.4f),
            new ItemDef(Bottle, "Barley Water Bottle", ItemKind.Consumable, 80, 20,
                "A corked bottle to drink on the go. Stamina back to full.", ItemEffect.Stamina, 1f),
            new ItemDef(Ration, "Field Ration", ItemKind.Consumable, 260, 60,
                "Rice balls and dried fish wrapped in a leaf. Heals 70% and eases the tiredness of training.", ItemEffect.Ration, 0.7f),
            // GUESS: kept weak and pricey so the aura stays a daily budget (rest at the bench, Zetsu in the field).
            new ItemDef(Tea, "Moon-Herb Tea", ItemKind.Consumable, 900, 150,
                "Brewed from the woods' glowing herb. A quarter of your aura back. Only works once your aura has awakened.", ItemEffect.Aura, 0.25f),

            new ItemDef(Pelt, "Wolf Pelt", ItemKind.Material, 0, 70, "Thick grey fur. The trader buys it for coats."),
            new ItemDef(Fang, "Wolf Fang", ItemKind.Material, 0, 45, "A long curved tooth. Charms and knife handles."),
            new ItemDef(Hide, "Swamp Beast Hide", ItemKind.Material, 0, 180, "Scaled, stinking and very tough. Worth a lot to a tanner."),
            new ItemDef(Carapace, "Ant Carapace", ItemKind.Material, 0, 220, "A plate of chimera ant shell, harder than steel."),
            new ItemDef(Mandible, "Ant Mandible", ItemKind.Material, 0, 160, "A serrated jaw. Collectors pay well, and ask no questions."),
            new ItemDef(RoyalScale, "Royal Scale", ItemKind.Material, 0, 6000, "A scale from the King's tail. Nobody else has one."),
        };

        public static ItemDef Get(string id)
        {
            foreach (var d in All)
                if (d.id == id) return d;
            return default;
        }

        public static bool Exists(string id) => Get(id).IsValid;

        public static int MaxStack(string id) => Get(id).kind == ItemKind.Consumable ? MaxConsumables : MaxMaterials;

        /// <summary>The consumables the trader sells, cheapest first.</summary>
        public static IEnumerable<ItemDef> ForSale()
        {
            foreach (var d in All)
                if (d.price > 0) yield return d;
        }
    }

    /// <summary>The bag: reads and changes <see cref="PlayerState.inventory"/>. Plain C#, so it's unit-tested.</summary>
    public static class Inventory
    {
        public static int Count(PlayerState s, string id)
        {
            if (s?.inventory == null) return 0;
            foreach (var st in s.inventory)
                if (st.id == id) return st.count;
            return 0;
        }

        /// <summary>How many more of this item fit in the bag.</summary>
        public static int Room(PlayerState s, string id) => Math.Max(0, Items.MaxStack(id) - Count(s, id));

        /// <summary>Adds up to <paramref name="count"/> (what doesn't fit is left behind). Returns how many went in.</summary>
        public static int Add(PlayerState s, string id, int count = 1)
        {
            if (s == null || count <= 0 || !Items.Exists(id)) return 0;
            s.inventory ??= new List<ItemStack>();
            int added = Math.Min(count, Room(s, id));
            if (added <= 0) return 0;
            foreach (var st in s.inventory)
            {
                if (st.id != id) continue;
                st.count += added;
                return added;
            }
            s.inventory.Add(new ItemStack { id = id, count = added });
            return added;
        }

        /// <summary>Takes <paramref name="count"/> out of the bag, only if there are that many.</summary>
        public static bool Remove(PlayerState s, string id, int count = 1)
        {
            if (s?.inventory == null || count <= 0) return false;
            for (int i = 0; i < s.inventory.Count; i++)
            {
                var st = s.inventory[i];
                if (st.id != id) continue;
                if (st.count < count) return false;
                st.count -= count;
                if (st.count <= 0) s.inventory.RemoveAt(i);
                return true;
            }
            return false;
        }

        /// <summary>Buys one from the trader: pays Jenny and puts it in the bag. Fails without a change.</summary>
        public static bool Buy(PlayerState s, string id)
        {
            var d = Items.Get(id);
            if (s == null || !d.IsValid || d.price <= 0 || s.jenny < d.price || Room(s, id) <= 0) return false;
            s.jenny -= d.price;
            Add(s, id);
            return true;
        }

        /// <summary>Sells <paramref name="count"/> to the trader. Returns the Jenny earned (0 if there weren't enough).</summary>
        public static long Sell(PlayerState s, string id, int count = 1)
        {
            var d = Items.Get(id);
            if (!d.IsValid || d.sellValue <= 0 || !Remove(s, id, count)) return 0;
            long earned = d.sellValue * count;
            s.jenny += earned;
            return earned;
        }

        /// <summary>Sells every material in the bag. Returns the Jenny earned.</summary>
        public static long SellAllMaterials(PlayerState s)
        {
            if (s?.inventory == null) return 0;
            long total = 0;
            foreach (var st in s.inventory.ToArray())
                if (Items.Get(st.id).kind == ItemKind.Material) total += Sell(s, st.id, st.count);
            return total;
        }

        /// <summary>Repairs the bag after loading: no unknown items, no empty or negative piles, no duplicates, caps.</summary>
        public static void Sanitize(PlayerState s)
        {
            s.inventory ??= new List<ItemStack>();
            var merged = new List<ItemStack>();
            foreach (var st in s.inventory)
            {
                if (st == null || !Items.Exists(st.id) || st.count <= 0) continue;
                var existing = merged.Find(m => m.id == st.id);
                if (existing != null) existing.count += st.count;
                else merged.Add(new ItemStack { id = st.id, count = st.count });
            }
            foreach (var m in merged) m.count = Math.Min(m.count, Items.MaxStack(m.id));
            s.inventory = merged;
            if (s.jenny < 0) s.jenny = 0;
        }
    }

    /// <summary>What a fallen opponent leaves behind.</summary>
    public class Loot
    {
        public readonly List<ItemStack> items = new List<ItemStack>();
        public long jenny;
        public bool IsEmpty => items.Count == 0 && jenny <= 0;

        public void Add(string id, int count = 1)
        {
            foreach (var st in items)
                if (st.id == id) { st.count += count; return; }
            items.Add(new ItemStack { id = id, count = count });
        }
    }

    /// <summary>
    /// Drop tables by opponent tier (<see cref="RivalTier.id"/>). Rolled with a given random source so tests can pin it.
    /// </summary>
    public static class LootTables
    {
        readonly struct Entry
        {
            public readonly string item;
            public readonly float chance;
            public readonly int min, max;

            public Entry(string item, float chance, int min = 1, int max = 1)
            {
                this.item = item;
                this.chance = chance;
                this.min = min;
                this.max = max;
            }
        }

        // GUESS: arena sparring partners (rookie, rival, veteran, elite) drop nothing: they're friendly matches you can
        // repeat forever, so they'd become a farm. The street fighters sometimes leave a salve or a few coins.
        static Entry[] For(string tierId, out long jennyMin, out long jennyMax, out float jennyChance)
        {
            jennyMin = jennyMax = 0;
            jennyChance = 0f;
            switch (tierId)
            {
                case "wolf":
                    return new[] { new Entry(Items.Pelt, 0.6f), new Entry(Items.Fang, 0.45f, 1, 2) };
                case "ant_grunt":
                    return new[] { new Entry(Items.Mandible, 0.5f), new Entry(Items.Carapace, 0.25f) };
                case "ant_soldier":
                    return new[] { new Entry(Items.Carapace, 0.7f), new Entry(Items.Mandible, 0.4f), new Entry(Items.Salve, 0.15f) };
                case "king":
                    return new[] { new Entry(Items.RoyalScale, 1f), new Entry(Items.Carapace, 1f, 2, 3) };
                case "exam_beast":
                    return new[] { new Entry(Items.Hide, 0.5f) };
                case "examinee":
                    jennyMin = 300; jennyMax = 600; jennyChance = 1f;
                    return new[] { new Entry(Items.Ration, 1f) };
                case "brawler":
                case "scrapper":
                case "thrower":
                    jennyMin = 20; jennyMax = 80; jennyChance = 0.5f;
                    return new[] { new Entry(Items.Salve, 0.2f), new Entry(Items.Bottle, 0.2f) };
                default:
                    return Array.Empty<Entry>();
            }
        }

        public static bool HasTable(string tierId) => For(tierId, out _, out _, out _).Length > 0;

        /// <summary>What an opponent of this tier drops this time (may be empty).</summary>
        public static Loot Roll(string tierId, Random rng)
        {
            var loot = new Loot();
            var table = For(tierId ?? "", out long jMin, out long jMax, out float jChance);
            foreach (var e in table)
                if (rng.NextDouble() < e.chance)
                    loot.Add(e.item, rng.Next(e.min, e.max + 1));
            if (jChance > 0f && rng.NextDouble() < jChance)
                loot.jenny = jMin + (long)Math.Round(rng.NextDouble() * (jMax - jMin));
            return loot;
        }
    }
}
