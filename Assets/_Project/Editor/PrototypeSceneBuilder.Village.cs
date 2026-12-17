using UnityEngine;

namespace HunterAwakening.EditorTools
{
    /// <summary>
    /// The village plaza's market (three staffed stalls: food, gear, and the trader who sells supplies and buys
    /// materials) and the lamps that light up at dusk.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        static void BuildMarket()
        {
            var root = new GameObject("Market").transform;
            Stall("Harbour Kitchen", Shop.Stock.Kitchen, "Mrs. Oda", "Hungry? Everything's fresh off the boats this morning.",
                new Color(0.85f, 0.45f, 0.15f), VillageCenter + new Vector3(7f, 0f, 9f), 180f, root, 12);
            Stall("Outfitter", Shop.Stock.Outfitter, "Mr. Ito", "Kit for anyone serious about the Exam. Quality costs, mind.",
                new Color(0.2f, 0.45f, 0.35f), VillageCenter + new Vector3(14f, 0f, -1f), -90f, root, 13);
            // GUESS: the west side of the plaza, facing the Outfitter across the well.
            Stall("Trader", Shop.Stock.Trader, "Old Bram", "Supplies for the road, and coin for whatever the wilds leave behind.",
                new Color(0.55f, 0.3f, 0.55f), VillageCenter + new Vector3(-14f, 0f, -1f), 90f, root, 14);

            // Lamp posts: a warm light and glowing glass after dark.
            foreach (var r in Object.FindObjectsByType<MeshRenderer>())
            {
                if (r.gameObject.name != "LampPost") continue;
                var mats = r.sharedMaterials;
                int slot = System.Array.FindIndex(mats, mat => mat != null && mat.name == "PropLamp");
                var light = new GameObject("Lamp Light").AddComponent<Light>();
                light.transform.SetParent(r.transform, false);
                light.transform.localPosition = new Vector3(0f, 2.8f, 0.65f);
                light.type = LightType.Point;
                light.range = 16f;
                light.color = new Color(1f, 0.75f, 0.42f);
                light.shadows = LightShadows.None;
                light.enabled = false;
                r.gameObject.AddComponent<NightLight>().Configure(light, r, slot);
            }
        }

        static void Stall(string name, Shop.Stock stock, string keeper, string greeting, Color awning, Vector3 at, float yaw, Transform parent, int look)
        {
            var shop = Shop.Build(name, stock, keeper, greeting, awning, at, yaw, parent);
            // The keeper stands behind the counter, facing the customers (the stall's +Z side).
            var person = Person("SM_Candidate", keeper, shop.transform, new Vector3(0f, 0f, -0.9f), 0f, look, false);
            if (person != null)
            {
                person.transform.SetLocalPositionAndRotation(new Vector3(0f, 0f, -0.9f), Quaternion.identity);
                person.transform.localScale = Vector3.one;
            }
        }
    }
}
