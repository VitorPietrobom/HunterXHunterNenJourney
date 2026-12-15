namespace HunterAwakening
{
    /// <summary>
    /// What the village shops sell. Gear is bought once and kept (a story mark on the save, so no save-format change);
    /// food is eaten at the counter and works at once.
    /// </summary>
    public static class Gear
    {
        public enum Kind { Gear, Food }

        public readonly struct Item
        {
            public readonly string id, name, blurb;
            public readonly long price;
            public readonly Kind kind;

            public Item(string id, string name, long price, Kind kind, string blurb)
            {
                this.id = id;
                this.name = name;
                this.price = price;
                this.kind = kind;
                this.blurb = blurb;
            }
        }

        public const string Shoes = "gear_shoes", Wraps = "gear_wraps", Pads = "gear_pads";
        public const string FishSet = "food_fish", Tonic = "food_tonic", Drink = "food_drink";

        public static readonly Item[] Outfitter =
        {
            new Item(Shoes, "Trail Runners", 1500, Kind.Gear, "Light shoes with a grippy sole. +6% running and sprinting speed."),
            new Item(Wraps, "Hand Wraps", 1200, Kind.Gear, "Cotton wraps that keep your wrists straight. +8% damage with your fists."),
            new Item(Pads, "Guard Pads", 2400, Kind.Gear, "Padded forearm guards. You take 8% less damage."),
        };

        public static readonly Item[] Kitchen =
        {
            new Item(Drink, "Barley Water", 60, Kind.Food, "Cold and sweet. Stamina back to full."),
            new Item(FishSet, "Grilled Fish Set", 150, Kind.Food, "Today's catch, rice and soup. Full health and stamina, and the tiredness of the last session eases."),
            new Item(Tonic, "Herbal Tonic", 450, Kind.Food, "Bitter, but the old folks swear by it. Clears a good part of the deep fatigue that builds up over days."),
        };

        public static bool Owns(ProgressionService p, string id) => p != null && p.HasHeardStory(id);

        public static float SpeedMultiplier(ProgressionService p) => Owns(p, Shoes) ? 1.06f : 1f;
        public static float DamageMultiplier(ProgressionService p) => Owns(p, Wraps) ? 1.08f : 1f;
        public static float DamageTakenMultiplier(ProgressionService p) => Owns(p, Pads) ? 0.92f : 1f;
    }
}
