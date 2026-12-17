using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// "Style its shield" on the Hatsu page: pick how the Hatsu's shield looks (a bubble, an aura hugging you, a dome,
    /// a wall in front, a buckler on your arm), its size, colour, glow and how see-through it is. The choice is written
    /// into the script's nen.shield calls; a shape of your own (profile / outline / parts) stays in the code.
    /// </summary>
    public class ShieldStylePanel
    {
        public bool Open { get; private set; }

        string source;
        ShieldStyle.Style style;
        Color aura;
        System.Action<string, string> done;

        static readonly (string name, string hex)[] Colors =
        {
            ("Aura", null), ("White", "#f2f6ff"), ("Gold", "#ffd24a"), ("Red", "#ff4a4a"), ("Orange", "#ff9a3a"), ("Green", "#5ce07a"),
            ("Cyan", "#5ee6ff"), ("Blue", "#4a7dff"), ("Violet", "#a067ff"), ("Pink", "#ff7ad9"), ("Shadow", "#3a3550"),
        };

        static readonly (string look, string label, string blurb, float opacity)[] Looks =
        {
            ("bubble", "Bubble", "A bubble round you.", 0.35f),
            ("aura", "Aura skin", "Aura hardened onto your body.", 0.3f),
            ("dome", "Dome", "A dome over you on the ground.", 0.4f),
            ("wall", "Wall", "A wall in front that turns with you.", 0.55f),
            ("buckler", "Buckler", "A round shield on your left forearm.", 0.8f),
        };

        public void Begin(string script, Color auraColor, System.Action<string, string> onDone)
        {
            source = script;
            aura = auraColor;
            done = onDone;
            style = ShieldStyle.Read(script);
            Open = ShieldStyle.Calls(script).Count > 0;
        }

        float DefaultOpacity()
        {
            foreach (var l in Looks) if (l.look == style.look) return l.opacity;
            return 0.4f;
        }

        Color Tint()
        {
            var c = aura;
            if (!string.IsNullOrEmpty(style.color)) ColorUtility.TryParseHtmlString(style.color, out c);
            return c;
        }

        public void Draw(Rect area)
        {
            HudGui.Fill(area, new Color(0.04f, 0.05f, 0.07f, 0.97f));
            GUI.Label(new Rect(area.x + 24f, area.y + 12f, area.width - 48f, 24f), "STYLE ITS SHIELD", HudGui.Header);
            float h = area.height - 70f;
            var preview = new Rect(area.x + 24f, area.y + 46f, Mathf.Min(h * 0.75f, area.width * 0.4f), h);
            DrawPreview(preview);
            DrawControls(new Rect(preview.xMax + 28f, area.y + 46f, area.xMax - preview.xMax - 52f, h));
        }

        // ------------------------------------------------------------------ the preview (seen from the front)

        void DrawPreview(Rect r)
        {
            HudGui.Fill(r, new Color(0.09f, 0.1f, 0.13f));
            float unit = r.height / 2.6f;                 // pixels per metre
            float ground = r.yMax - r.height * 0.1f;
            float cx = r.center.x;
            const float tall = 1.8f;
            float mid = ground - tall * 0.5f * unit;
            HudGui.Fill(new Rect(r.x, ground, r.width, 1f), new Color(1f, 1f, 1f, 0.2f));

            var tint = Tint();
            float a = style.opacity >= 0f ? style.opacity : DefaultOpacity();
            var fill = new Color(tint.r, tint.g, tint.b, Mathf.Clamp01(a * (0.55f + 0.3f * Mathf.Clamp01(style.glow / 2f))));
            var rim = new Color(Mathf.Min(1f, tint.r * 1.2f), Mathf.Min(1f, tint.g * 1.2f), Mathf.Min(1f, tint.b * 1.2f), Mathf.Clamp01(a + 0.35f));
            float s = style.size;

            // Behind the body: bubble, aura, dome. In front of it: wall, buckler.
            switch (style.look)
            {
                case "aura": Ellipse(cx, mid, tall * 0.21f * s * unit, tall * 0.52f * s * unit, fill, rim, false); break;
                case "dome": Ellipse(cx, ground, tall * 0.6f * s * unit, tall * 1.15f * s * unit, fill, rim, true); break;
                case "wall": case "buckler": break;
                default: Ellipse(cx, mid, tall * 0.36f * s * unit, tall * 0.56f * s * unit, fill, rim, false); break;
            }
            Body(cx, ground, unit);
            if (style.look == "wall")
            {
                float w = tall * 0.75f * s * unit, hh = tall * 1.05f * s * unit;
                var wall = new Rect(cx - w / 2f, mid - hh / 2f, w, hh);
                HudGui.Fill(wall, fill);
                Frame(wall, rim);
            }
            else if (style.look == "buckler")
                Ellipse(cx + 0.33f * unit, ground - 0.95f * unit, 0.27f * s * unit, 0.27f * s * unit, new Color(fill.r, fill.g, fill.b, Mathf.Max(fill.a, 0.5f)), rim, false);

            GUI.Label(new Rect(r.x + 8f, r.y + 6f, r.width - 16f, 20f), "<size=11><color=#b9b3a6>from the front · you are 1.8 m tall</color></size>", HudGui.Small);
        }

        static void Body(float cx, float ground, float unit)
        {
            var skin = new Color(0.78f, 0.7f, 0.64f);
            var cloth = new Color(0.22f, 0.24f, 0.3f);
            HudGui.Fill(new Rect(cx - 0.12f * unit, ground - 0.9f * unit, 0.09f * unit, 0.9f * unit), cloth);   // legs
            HudGui.Fill(new Rect(cx + 0.03f * unit, ground - 0.9f * unit, 0.09f * unit, 0.9f * unit), cloth);
            HudGui.Fill(new Rect(cx - 0.18f * unit, ground - 1.5f * unit, 0.36f * unit, 0.62f * unit), cloth);   // torso
            HudGui.Fill(new Rect(cx - 0.27f * unit, ground - 1.48f * unit, 0.08f * unit, 0.6f * unit), skin);   // arms
            HudGui.Fill(new Rect(cx + 0.19f * unit, ground - 1.48f * unit, 0.08f * unit, 0.6f * unit), skin);
            Ellipse(cx, ground - 1.64f * unit, 0.11f * unit, 0.13f * unit, skin, skin, false);                 // head
        }

        static void Ellipse(float cx, float cy, float rx, float ry, Color fill, Color rim, bool topHalf)
        {
            float bottom = topHalf ? cy : cy + ry;
            for (float y = cy - ry; y < bottom; y += 2f)
            {
                float t = (y + 1f - cy) / ry;
                float half = rx * Mathf.Sqrt(Mathf.Max(0f, 1f - t * t));
                if (half < 0.5f) continue;
                HudGui.Fill(new Rect(cx - half, y, half * 2f, 2f), fill);
                HudGui.Fill(new Rect(cx - half - 1.5f, y, 2f, 2f), rim);
                HudGui.Fill(new Rect(cx + half - 0.5f, y, 2f, 2f), rim);
            }
        }

        static void Frame(Rect r, Color c)
        {
            HudGui.Fill(new Rect(r.x, r.y, r.width, 2f), c);
            HudGui.Fill(new Rect(r.x, r.yMax - 2f, r.width, 2f), c);
            HudGui.Fill(new Rect(r.x, r.y, 2f, r.height), c);
            HudGui.Fill(new Rect(r.xMax - 2f, r.y, 2f, r.height), c);
        }

        // ------------------------------------------------------------------ the choices

        void DrawControls(Rect r)
        {
            GUILayout.BeginArea(r);
            GUILayout.Label("SHAPE", HudGui.Section);
            GUILayout.BeginHorizontal();
            foreach (var l in Looks)
                if (GUILayout.Toggle(style.look == l.look, l.label, GUI.skin.button, GUILayout.Height(28)) && style.look != l.look)
                {
                    style.look = l.look;
                    style.opacity = -1f;
                }
            GUILayout.EndHorizontal();
            foreach (var l in Looks) if (l.look == style.look) GUILayout.Label($"<size=12><color=#b9b3a6>{l.blurb}</color></size>", HudGui.Wrap);

            GUILayout.Space(8);
            GUILayout.Label($"SIZE  ×{style.size:0.00}", HudGui.Section);
            style.size = Mathf.Round(GUILayout.HorizontalSlider(style.size, 0.5f, 1.8f) * 20f) / 20f;

            GUILayout.Space(8);
            GUILayout.Label("COLOUR", HudGui.Section);
            for (int row = 0; row < Colors.Length; row += 6)
            {
                GUILayout.BeginHorizontal();
                for (int i = row; i < Mathf.Min(row + 6, Colors.Length); i++)
                {
                    var (name, hex) = Colors[i];
                    bool on = hex == null ? string.IsNullOrEmpty(style.color) : string.Equals(style.color, hex, System.StringComparison.OrdinalIgnoreCase);
                    var swatch = aura;
                    if (hex != null) ColorUtility.TryParseHtmlString(hex, out swatch);
                    string label = $"<color=#{ColorUtility.ToHtmlStringRGB(swatch)}>■</color> {name}";
                    if (GUILayout.Toggle(on, label, GUI.skin.button, GUILayout.Height(26)) && !on) style.color = hex;
                }
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(8);
            GUILayout.Label($"GLOW  {style.glow:0.0}", HudGui.Section);
            style.glow = Mathf.Round(GUILayout.HorizontalSlider(style.glow, 0.2f, 2.5f) * 10f) / 10f;
            float shown = style.opacity >= 0f ? style.opacity : DefaultOpacity();
            GUILayout.Label($"SOLID  {Mathf.RoundToInt(shown * 100f)}%", HudGui.Section);
            float o = GUILayout.HorizontalSlider(shown, 0.1f, 1f);
            if (Mathf.Abs(o - shown) > 0.004f) style.opacity = Mathf.Round(o * 20f) / 20f;

            GUILayout.Space(8);
            GUILayout.Label("<size=12><color=#b9b3a6>This only changes how the shield looks — how much it soaks and for how long stay as the code says. " +
                            "For a shape of your own (a drawn crest, a turtle shell), give it a profile, outline or parts in the code " +
                            "(nen.shield's third argument takes them like nen.conjure), or ask your own AI.</color></size>", HudGui.Wrap);
            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Cancel", HudGui.Fit("Cancel", 110), GUILayout.Height(32)))
            {
                Open = false;
                done?.Invoke(null, null);
            }
            if (GUILayout.Button("Use this shield", HudGui.PrimaryButton, GUILayout.Height(32)))
            {
                Open = false;
                done?.Invoke(ShieldStyle.Apply(source, style), "Your shield's look is in the code — Save & use, then Practice to see it.");
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }
    }
}
