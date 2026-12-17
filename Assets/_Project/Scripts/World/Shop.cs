using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// A market stall in the village plaza: a counter, an awning and a keeper's list (Gear). Buying gear keeps it for
    /// good; food is eaten on the spot. The Trader sells consumables for the bag and buys materials (see Items).
    /// </summary>
    public class Shop : Interactable
    {
        public enum Stock { Outfitter, Kitchen, Trader }

        [SerializeField] Stock stock;
        [SerializeField] string keeper = "Shopkeeper";
        [SerializeField] string greeting = "Take a look.";

        bool open;
        string note = "";
        Vector2 scroll;

        Gear.Item[] Wares => stock == Stock.Outfitter ? Gear.Outfitter : Gear.Kitchen;
        public static Shop Current { get; private set; }

        public override string GetPrompt() => $"[E] {displayName} — talk to {keeper}";

        public override void Interact(PlayerContext player)
        {
            if (open) return;
            open = true;
            Current = this;
            note = greeting;
        }

        void Close()
        {
            open = false;
            if (Current == this) Current = null;
        }

        protected override void OnDisable()
        {
            Close();
            base.OnDisable();
        }

        void Update()
        {
            if (!open) return;
            var player = Session != null ? Session.Player : null;
            // Walked away (or something else took over the screen): close.
            if (player == null || Vector3.Distance(player.transform.position, transform.position) > interactRadius + 3f) Close();
        }

        void Buy(Gear.Item item)
        {
            var p = Progression;
            var player = Session.Player;
            if (item.kind == Gear.Kind.Gear && Gear.Owns(p, item.id)) return;
            if (p.State.jenny < item.price)
            {
                note = $"That's {item.price:N0} Jenny. Come back when you've earned it. The arena post pays, and so do odd jobs around the village.";
                ImpactEffects.TrainingMiss();
                return;
            }
            p.State.jenny -= item.price;
            switch (item.id)
            {
                case Gear.Drink:
                    player.Vitals.RestoreFull();
                    break;
                case Gear.FishSet:
                    player.Vitals.RestoreFull();
                    player.Health.RestoreFull();
                    p.Fatigue.Ease(30f, 0f);
                    break;
                case Gear.Tonic:
                    p.Fatigue.Ease(10f, 25f);
                    break;
                default:
                    p.MarkStory(item.id);
                    break;
            }
            p.NotifyChanged();
            Session.Save();
            ImpactEffects.TrainingHit(player.transform.position + Vector3.up * 1.4f, 1f);
            DamageNumbers.Callout(player.transform.position + Vector3.up * 2.4f, $"−{item.price:N0} J");
            note = item.kind == Gear.Kind.Food ? $"{item.name}. Enjoy it!" : $"{item.name}: yours. Look after them.";
        }

        void OnGUI()
        {
            if (!open || Session == null) return;
            if (Session.Paused || Session.DashboardOpen || Session.TitleOpen) return;
            HudGui.Use();
            GUI.depth = -3;
            if (stock == Stock.Trader)
            {
                DrawTrader();
                return;
            }
            var p = Progression;
            float w = Mathf.Min(560f, Screen.width - 40f);
            float h = 132f + Wares.Length * 70f;
            var box = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
            HudGui.Panel(box);
            GUI.Label(new Rect(box.x + 16, box.y + 10, w - 32, 26), $"<b>{displayName}</b>", HudGui.Header);
            GUI.Label(new Rect(box.x + 16, box.y + 10, w - 32, 26), $"<color=#ffc552>{p.State.jenny:N0} J</color>",
                new GUIStyle(HudGui.Label) { alignment = TextAnchor.UpperRight });
            GUI.Label(new Rect(box.x + 16, box.y + 38, w - 32, 40), $"<i>{keeper}: “{note}”</i>", HudGui.Wrap);

            float y = box.y + 84f;
            foreach (var item in Wares)
            {
                var row = new Rect(box.x + 12, y, w - 24, 62);
                GUI.Box(row, GUIContent.none, HudGui.CardBox);
                bool owned = item.kind == Gear.Kind.Gear && Gear.Owns(p, item.id);
                bool affordable = p.State.jenny >= item.price;
                GUI.Label(new Rect(row.x + 10, row.y + 6, row.width - 150, 20), $"<b>{item.name}</b>", HudGui.Label);
                GUI.Label(new Rect(row.x + 10, row.y + 26, row.width - 150, 34), $"<size=12>{item.blurb}</size>", HudGui.Small);
                var button = new Rect(row.xMax - 128, row.y + 14, 118, 34);
                if (owned) GUI.Label(button, "<color=#66dd77><b>OWNED</b></color>", HudGui.Center);
                else
                {
                    string label = $"Buy  {item.price:N0} J";
                    var old = GUI.color;
                    if (!affordable) GUI.color = new Color(1f, 1f, 1f, 0.55f);
                    if (GUI.Button(button, label, affordable ? HudGui.PrimaryButton : GUI.skin.button)) Buy(item);
                    GUI.color = old;
                }
                y += 70f;
            }
            if (GUI.Button(new Rect(box.xMax - 112, box.yMax - 42, 100, 32), "Leave") ||
                (Event.current.type == EventType.KeyDown && (Event.current.keyCode == KeyCode.Escape || Event.current.keyCode == KeyCode.E)))
            {
                Close();
                Event.current.Use();
            }
        }

        // ------------------------------------------------------------------ The Trader (Items)

        void BuyItem(ItemDef item)
        {
            var p = Progression;
            var s = p.State;
            if (Inventory.Room(s, item.id) <= 0)
            {
                note = $"You can't carry more than {Items.MaxStack(item.id)} of those.";
                ImpactEffects.TrainingMiss();
                return;
            }
            if (!Inventory.Buy(s, item.id))
            {
                note = $"That's {item.price:N0} Jenny. Bring me something to sell and we'll talk.";
                ImpactEffects.TrainingMiss();
                return;
            }
            p.NotifyChanged();
            Session.Save();
            var player = Session.Player;
            if (player != null) DamageNumbers.Callout(player.transform.position + Vector3.up * 2.4f, $"−{item.price:N0} J");
            note = $"One {item.name}, in your bag. You've got {Inventory.Count(s, item.id)}.";
        }

        void SellItem(ItemDef item, int count)
        {
            var p = Progression;
            long earned = Inventory.Sell(p.State, item.id, count);
            if (earned <= 0) return;
            AfterSale(earned, count > 1 ? $"{count} {item.name}s" : $"the {item.name}");
        }

        void AfterSale(long earned, string what)
        {
            var p = Progression;
            p.NotifyChanged();
            Session.Save();
            var player = Session.Player;
            if (player != null)
            {
                ImpactEffects.TrainingHit(player.transform.position + Vector3.up * 1.4f, 1f);
                DamageNumbers.Callout(player.transform.position + Vector3.up * 2.4f, $"+{earned:N0} J");
            }
            note = $"{earned:N0} Jenny for {what}. Pleasure doing business.";
        }

        void DrawTrader()
        {
            var p = Progression;
            var s = p.State;
            float w = Mathf.Min(620f, Screen.width - 40f);
            float h = Mathf.Min(620f, Screen.height - 40f);
            var box = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
            HudGui.Panel(box);
            GUI.Label(new Rect(box.x + 16, box.y + 10, w - 32, 26), $"<b>{displayName}</b>", HudGui.Header);
            GUI.Label(new Rect(box.x + 16, box.y + 10, w - 32, 26), $"<color=#ffc552>{s.jenny:N0} J</color>",
                new GUIStyle(HudGui.Label) { alignment = TextAnchor.UpperRight });
            GUI.Label(new Rect(box.x + 16, box.y + 38, w - 32, 40), $"<i>{keeper}: “{note}”</i>", HudGui.Wrap);

            GUILayout.BeginArea(new Rect(box.x + 12, box.y + 84, w - 24, h - 84 - 52));
            scroll = GUILayout.BeginScrollView(scroll);
            HudGui.SectionHeader("Buy");
            foreach (var item in Items.ForSale())
            {
                GUILayout.BeginHorizontal(HudGui.CardBox);
                GUILayout.BeginVertical();
                GUILayout.Label($"<b>{item.name}</b>  <color=#9aa4b2>you have {Inventory.Count(s, item.id)}</color>", HudGui.Label);
                GUILayout.Label($"<size=12>{item.blurb}</size>", HudGui.Small);
                GUILayout.EndVertical();
                GUILayout.FlexibleSpace();
                bool can = s.jenny >= item.price && Inventory.Room(s, item.id) > 0;
                var old = GUI.color;
                if (!can) GUI.color = new Color(1f, 1f, 1f, 0.55f);
                if (GUILayout.Button($"Buy  {item.price:N0} J", can ? HudGui.PrimaryButton : GUI.skin.button, GUILayout.Width(118), GUILayout.Height(32)))
                    BuyItem(item);
                GUI.color = old;
                GUILayout.EndHorizontal();
                GUILayout.Space(4);
            }

            HudGui.SectionHeader("Sell");
            bool any = false;
            long total = 0;
            foreach (var item in Items.All)
            {
                int n = Inventory.Count(s, item.id);
                if (n <= 0 || item.sellValue <= 0) continue;
                any = true;
                if (item.kind == ItemKind.Material) total += item.sellValue * n;
                GUILayout.BeginHorizontal(HudGui.CardBox);
                GUILayout.Label($"<b>{item.name}</b> ×{n}  <color=#9aa4b2>{item.sellValue:N0} J each</color>", HudGui.Label);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Sell 1", GUILayout.Width(70), GUILayout.Height(28))) SellItem(item, 1);
                if (n > 1 && GUILayout.Button($"Sell {n}", GUILayout.Width(80), GUILayout.Height(28))) SellItem(item, n);
                GUILayout.EndHorizontal();
                GUILayout.Space(2);
            }
            if (!any) GUILayout.Label("<color=#9aa4b2>Nothing to sell. Pelts, fangs, shell and hide: I buy whatever the wilds leave behind.</color>", HudGui.Wrap);
            GUILayout.EndScrollView();
            GUILayout.EndArea();

            if (total > 0 && GUI.Button(new Rect(box.x + 12, box.yMax - 42, 230, 32), $"Sell all materials  +{total:N0} J", HudGui.PrimaryButton))
            {
                long earned = Inventory.SellAllMaterials(s);
                if (earned > 0) AfterSale(earned, "the lot");
            }
            if (GUI.Button(new Rect(box.xMax - 112, box.yMax - 42, 100, 32), "Leave") ||
                (Event.current.type == EventType.KeyDown && (Event.current.keyCode == KeyCode.Escape || Event.current.keyCode == KeyCode.E)))
            {
                Close();
                Event.current.Use();
            }
        }

        // ------------------------------------------------------------------ Building (scene builder)

        /// <summary>A stall facing <paramref name="yaw"/> (customers stand on its local +Z side).</summary>
        public static Shop Build(string name, Stock stock, string keeper, string greeting, Color awning, Vector3 at, float yaw, Transform parent)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            var wood = Mat(new Color(0.45f, 0.3f, 0.18f));
            var cloth = Mat(awning);
            var sign = Mat(new Color(0.95f, 0.88f, 0.65f));
            var goods = Mat(stock == Stock.Kitchen ? new Color(0.85f, 0.55f, 0.25f) : stock == Stock.Trader ? new Color(0.55f, 0.42f, 0.3f) : new Color(0.3f, 0.45f, 0.6f));
            Block(root.transform, "Counter", new Vector3(0f, 0.55f, 0f), new Vector3(2.6f, 1.1f, 0.8f), wood, true);
            foreach (float x in new[] { -1.2f, 1.2f })
            {
                Block(root.transform, "Post", new Vector3(x, 1.4f, -0.35f), new Vector3(0.12f, 2.8f, 0.12f), wood, false);
                Block(root.transform, "Post", new Vector3(x, 1.25f, 0.55f), new Vector3(0.1f, 2.5f, 0.1f), wood, false);
            }
            var roof = Block(root.transform, "Awning", new Vector3(0f, 2.7f, 0.1f), new Vector3(2.9f, 0.07f, 1.7f), cloth, false);
            roof.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
            // Wares on the counter.
            for (int i = 0; i < 5; i++)
                Block(root.transform, "Goods", new Vector3(-0.9f + i * 0.45f, 1.18f, -0.05f),
                    new Vector3(0.28f, 0.16f + 0.06f * (i % 3), 0.28f), i % 2 == 0 ? goods : wood, false);
            Block(root.transform, "Sign", new Vector3(0f, 2.25f, 0.6f), new Vector3(2f, 0.42f, 0.05f), sign, false);
            var label = new GameObject("Sign Text").AddComponent<TextMesh>();
            label.transform.SetParent(root.transform, false);
            label.transform.localPosition = new Vector3(0f, 2.25f, 0.64f);
            label.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            label.text = name.ToUpperInvariant();
            label.anchor = TextAnchor.MiddleCenter;
            label.characterSize = 0.06f;
            label.fontSize = 48;
            label.color = new Color(0.15f, 0.1f, 0.06f);
            var shop = root.AddComponent<Shop>();
            shop.displayName = name;
            shop.interactRadius = 3f;
            shop.stock = stock;
            shop.keeper = keeper;
            shop.greeting = greeting;
            return shop;
        }

        static Material Mat(Color color) => new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };

        static GameObject Block(Transform parent, string name, Vector3 local, Vector3 scale, Material material, bool solid)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            if (!solid) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }
    }
}
