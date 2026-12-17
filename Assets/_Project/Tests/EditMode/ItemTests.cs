using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace HunterAwakening.Tests
{
    public class ItemTests
    {
        [Test]
        public void EveryItemAndGearPieceHasAPicture()
        {
            var ids = new List<string>();
            foreach (var d in Items.All) ids.Add(d.id);
            ids.AddRange(new[] { Gear.Shoes, Gear.Wraps, Gear.Pads });
            foreach (var id in ids)
            {
                string icon = InventoryPage.IconOf(id);
                Assert.IsNotNull(icon, $"{id} has no picture");
                var shapes = HatsuIcon.Lua(icon);
                Assert.IsNotNull(shapes, $"{id}'s picture doesn't parse");
                // The drawer caps numbers at -50..150: anything outside would be silently bent.
                foreach (var s in shapes)
                    foreach (var v in s.v) Assert.That(v, Is.InRange(-50f, 150f), id);
            }
        }

        [Test]
        public void CameraSeesAFoeStandingBetweenItAndThePlayer()
        {
            var eye = new Vector3(0f, 2f, -5f);
            var pivot = new Vector3(0f, 1.5f, 0f);
            // Straight in the way, a little to the right: blocks, on the right.
            Assert.AreEqual(1, ThirdPersonCamera.BlockingSide(pivot, eye, Vector3.right, new Vector3(0.3f, 1.7f, -2.5f)));
            Assert.AreEqual(-1, ThirdPersonCamera.BlockingSide(pivot, eye, Vector3.right, new Vector3(-0.3f, 1.7f, -2.5f)));
            // Well off to the side, behind the camera, or beside the player: not in the way.
            Assert.AreEqual(0, ThirdPersonCamera.BlockingSide(pivot, eye, Vector3.right, new Vector3(2f, 1.7f, -2.5f)));
            Assert.AreEqual(0, ThirdPersonCamera.BlockingSide(pivot, eye, Vector3.right, new Vector3(0f, 1.7f, -7f)));
            Assert.AreEqual(0, ThirdPersonCamera.BlockingSide(pivot, eye, Vector3.right, new Vector3(0.3f, 1.5f, 0.2f)));
        }

        [Test]
        public void EveryItemHasAUniqueIdAndASellValue()
        {
            var seen = new HashSet<string>();
            foreach (var d in Items.All)
            {
                Assert.IsTrue(seen.Add(d.id), $"duplicate id {d.id}");
                Assert.Greater(d.sellValue, 0, d.id);
                if (d.price > 0) Assert.Less(d.sellValue, d.price, $"{d.id} must sell for less than it costs");
                if (d.kind == ItemKind.Consumable) Assert.AreNotEqual(ItemEffect.None, d.effect, d.id);
            }
        }

        [Test]
        public void Add_StacksAndStopsAtTheCap()
        {
            var s = PlayerState.CreateNew();
            Assert.AreEqual(3, Inventory.Add(s, Items.Salve, 3));
            Assert.AreEqual(Items.MaxConsumables - 3, Inventory.Add(s, Items.Salve, 50));
            Assert.AreEqual(Items.MaxConsumables, Inventory.Count(s, Items.Salve));
            Assert.AreEqual(0, Inventory.Add(s, Items.Salve));
            Assert.AreEqual(1, s.inventory.Count, "one pile per item");
            Assert.AreEqual(0, Inventory.Add(s, "no_such_item"));
        }

        [Test]
        public void Remove_OnlyWhenThereAreEnough_AndEmptyPilesGo()
        {
            var s = PlayerState.CreateNew();
            Inventory.Add(s, Items.Pelt, 2);
            Assert.IsFalse(Inventory.Remove(s, Items.Pelt, 3));
            Assert.AreEqual(2, Inventory.Count(s, Items.Pelt));
            Assert.IsTrue(Inventory.Remove(s, Items.Pelt, 2));
            Assert.AreEqual(0, s.inventory.Count);
        }

        [Test]
        public void Buy_PaysAndFills_Sell_Pays()
        {
            var s = PlayerState.CreateNew();
            var salve = Items.Get(Items.Salve);
            s.jenny = salve.price - 1;
            Assert.IsFalse(Inventory.Buy(s, Items.Salve));
            Assert.AreEqual(salve.price - 1, s.jenny);
            s.jenny = salve.price;
            Assert.IsTrue(Inventory.Buy(s, Items.Salve));
            Assert.AreEqual(0, s.jenny);
            Assert.AreEqual(1, Inventory.Count(s, Items.Salve));
            Assert.IsFalse(Inventory.Buy(s, Items.Pelt), "materials aren't for sale");

            Inventory.Add(s, Items.Pelt, 3);
            Inventory.Add(s, Items.Fang, 2);
            long expected = 3 * Items.Get(Items.Pelt).sellValue + 2 * Items.Get(Items.Fang).sellValue;
            Assert.AreEqual(expected, Inventory.SellAllMaterials(s));
            Assert.AreEqual(expected, s.jenny);
            Assert.AreEqual(1, Inventory.Count(s, Items.Salve), "selling materials keeps consumables");
        }

        [Test]
        public void Sanitize_RepairsTheBag()
        {
            var s = PlayerState.CreateNew();
            s.inventory = new List<ItemStack>
            {
                null,
                new ItemStack { id = "unknown", count = 4 },
                new ItemStack { id = Items.Salve, count = -2 },
                new ItemStack { id = Items.Pelt, count = 3 },
                new ItemStack { id = Items.Pelt, count = 2 },
                new ItemStack { id = Items.Bottle, count = 400 },
            };
            s.jenny = -5;
            s.Sanitize();
            Assert.AreEqual(2, s.inventory.Count);
            Assert.AreEqual(5, Inventory.Count(s, Items.Pelt));
            Assert.AreEqual(Items.MaxConsumables, Inventory.Count(s, Items.Bottle));
            Assert.AreEqual(0, s.jenny);
        }

        [Test]
        public void OldSaveWithoutABag_LoadsWithAnEmptyOne()
        {
            var s = JsonUtility.FromJson<PlayerState>("{\"schemaVersion\":1,\"jenny\":250}");
            s.Sanitize();
            Assert.IsNotNull(s.inventory);
            Assert.AreEqual(0, s.inventory.Count);
            Assert.AreEqual(250, s.jenny);
        }

        [Test]
        public void BagSurvivesASaveRoundTrip()
        {
            var s = PlayerState.CreateNew();
            Inventory.Add(s, Items.Tea, 2);
            Inventory.Add(s, Items.Carapace, 7);
            var back = JsonUtility.FromJson<PlayerState>(JsonUtility.ToJson(s));
            back.Sanitize();
            Assert.AreEqual(2, Inventory.Count(back, Items.Tea));
            Assert.AreEqual(7, Inventory.Count(back, Items.Carapace));
        }

        [Test]
        public void Loot_KingAlwaysDropsAScale_SparringPartnersDropNothing()
        {
            var rng = new System.Random(1);
            for (int i = 0; i < 20; i++)
            {
                var king = LootTables.Roll("king", rng);
                Assert.GreaterOrEqual(Count(king, Items.RoyalScale), 1);
                Assert.IsTrue(LootTables.Roll("rookie", rng).IsEmpty);
                Assert.IsTrue(LootTables.Roll("elite", rng).IsEmpty);
                Assert.IsTrue(LootTables.Roll("", rng).IsEmpty);
                Assert.IsTrue(LootTables.Roll(null, rng).IsEmpty);
            }
        }

        [Test]
        public void Loot_WolvesDropPeltsAndFangsAtRoughlyTheirRates()
        {
            var rng = new System.Random(42);
            int pelts = 0, empty = 0;
            const int n = 2000;
            for (int i = 0; i < n; i++)
            {
                var loot = LootTables.Roll("wolf", rng);
                pelts += Count(loot, Items.Pelt);
                if (loot.IsEmpty) empty++;
                foreach (var st in loot.items) Assert.IsTrue(st.id == Items.Pelt || st.id == Items.Fang);
            }
            Assert.AreEqual(0.6, pelts / (double)n, 0.05);
            Assert.AreEqual(0.4 * 0.55, empty / (double)n, 0.05);
        }

        static int Count(Loot loot, string id)
        {
            foreach (var st in loot.items)
                if (st.id == id) return st.count;
            return 0;
        }
    }
}
