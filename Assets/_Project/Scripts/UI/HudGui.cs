using System.Collections.Generic;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// The game's IMGUI theme and drawing helpers, shared by the HUD, menus, dashboard and drill overlays.
    /// Visual identity v2, "Stone &amp; Banner": weathered stone panels with square corners and a bronze lintel, a crimson
    /// banner for the Hunter's crest, and aura as the only thing that glows. Spectral SC for titles, Spectral for body
    /// text, JetBrains Mono for numbers and keys (Resources/Fonts). Every texture is generated at runtime.
    /// </summary>
    public static class HudGui
    {
        // ------------------------------------------------------------------ Palette (identity v2)

        // Stone
        public static readonly Color Night = Hex(0x12161A);
        public static readonly Color Slate = Hex(0x20262C);
        public static readonly Color Granite = Hex(0x3A4652);
        public static readonly Color Edge = Hex(0x5E6A75);
        public static readonly Color Mist = Hex(0x9FB4C2);
        public static readonly Color Bone = Hex(0xE6E1D6);
        // Banner & aura
        public static readonly Color Bronze = Hex(0xD9A45B);
        public static readonly Color Aura = Hex(0xE8B86A);
        public static readonly Color Banner = Hex(0x8E1F2A);
        public static readonly Color Blood = Hex(0xC24848);
        public static readonly Color Pine = Hex(0x2E5A3F);
        public static readonly Color Ember = Hex(0xE07A3A);
        // Supporting tones
        public static readonly Color BronzeLight = Hex(0xF2C88A);
        public static readonly Color Ash = Hex(0xB9B3A6);
        public static readonly Color Raised = Hex(0x2A3138);
        public static readonly Color Deep = Hex(0x181D22);
        public static readonly Color PineLight = Hex(0x9FD49F);
        public static readonly Color BloodLight = Hex(0xFF8A80);
        public static readonly Color DarkInk = Hex(0x1A140C);

        // The older names, kept so every screen picks up the new palette.
        public static readonly Color Ink = new Color(Deep.r, Deep.g, Deep.b, 0.92f);
        public static readonly Color InkLight = Slate;
        public static readonly Color Gold = Bronze;
        public static readonly Color Text = Bone;
        public static readonly Color Muted = Ash;

        public static Color Good => PineLight;
        public static Color Warn => Aura;
        public static Color Bad => Blood;

        /// <summary>Rich-text hex codes for the palette, for strings built with &lt;color=...&gt;.</summary>
        public const string BronzeHex = "#d9a45b", AuraHex = "#e8b86a", AshHex = "#b9b3a6", MistHex = "#9fb4c2",
            GoodHex = "#9fd49f", BadHex = "#ff8a80", EmberHex = "#e07a3a", BoneHex = "#e6e1d6", EdgeHex = "#5e6a75";

        static Color Hex(int rgb, float a = 1f) =>
            new Color(((rgb >> 16) & 0xff) / 255f, ((rgb >> 8) & 0xff) / 255f, (rgb & 0xff) / 255f, a);

        // ------------------------------------------------------------------ Fonts

        static Font serif, serifSemi, serifItalic, caps, capsBold, mono, monoBold;
        static bool fontsLoaded;

        static void LoadFonts()
        {
            if (fontsLoaded) return;
            fontsLoaded = true;
            serif = Resources.Load<Font>("Fonts/Spectral-Regular");
            serifSemi = Resources.Load<Font>("Fonts/Spectral-SemiBold");
            serifItalic = Resources.Load<Font>("Fonts/Spectral-Italic");
            caps = Resources.Load<Font>("Fonts/SpectralSC-SemiBold");
            capsBold = Resources.Load<Font>("Fonts/SpectralSC-Bold");
            mono = Resources.Load<Font>("Fonts/JetBrainsMono-Medium");
            monoBold = Resources.Load<Font>("Fonts/JetBrainsMono-Bold");
        }

        /// <summary>Spectral: body text.</summary>
        public static Font Serif { get { LoadFonts(); return serif; } }
        public static Font SerifSemi { get { LoadFonts(); return serifSemi; } }
        public static Font SerifItalic { get { LoadFonts(); return serifItalic; } }
        /// <summary>Spectral SC: titles, buttons, section names.</summary>
        public static Font Caps { get { LoadFonts(); return caps; } }
        public static Font CapsBold { get { LoadFonts(); return capsBold; } }
        /// <summary>JetBrains Mono: numbers and keys.</summary>
        public static Font MonoFont { get { LoadFonts(); return mono; } }
        public static Font MonoBoldFont { get { LoadFonts(); return monoBold; } }

        // ------------------------------------------------------------------ Text styles

        static GUIStyle label, center, header, small, wrap, title, section, eyebrow, monoStyle, monoRight, monoCenter,
            italic, display, barText, keyText, strong;

        public static GUIStyle Label => Ensure(ref label, () => Style(15));
        public static GUIStyle Center => Ensure(ref center, () => Style(14, TextAnchor.MiddleCenter));
        /// <summary>A panel title: Spectral SC, bone.</summary>
        public static GUIStyle Header => Ensure(ref header, () => Style(19, font: CapsBold));
        /// <summary>A screen title: large Spectral SC, centred.</summary>
        public static GUIStyle Title => Ensure(ref title, () => Style(32, TextAnchor.MiddleCenter, font: CapsBold));
        public static GUIStyle Small => Ensure(ref small, () => Style(13, wrap: true, color: Ash));
        public static GUIStyle Wrap => Ensure(ref wrap, () => Style(14, wrap: true));
        /// <summary>Bronze small capitals above a section ("CAMERA", "WHY YOU LOST").</summary>
        public static GUIStyle Section => Ensure(ref section, () => Style(13, font: Caps, color: Bronze));
        /// <summary>Bronze small capitals above a title ("A NEW OATH").</summary>
        public static GUIStyle Eyebrow => Ensure(ref eyebrow, () => Style(13, TextAnchor.MiddleCenter, font: Caps, color: Bronze));
        /// <summary>Mono numbers and tags, mist.</summary>
        public static GUIStyle Mono => Ensure(ref monoStyle, () => Style(11, font: MonoFont, color: Mist));
        public static GUIStyle MonoRight => Ensure(ref monoRight, () => Style(11, TextAnchor.UpperRight, font: MonoFont, color: Mist));
        public static GUIStyle MonoCenter => Ensure(ref monoCenter, () => Style(11, TextAnchor.MiddleCenter, font: MonoFont, color: Mist));
        /// <summary>Quiet italic flavour text.</summary>
        public static GUIStyle Italic => Ensure(ref italic, () => Style(14, wrap: true, font: SerifItalic, color: Ash));
        /// <summary>Spectral SemiBold for names and list rows.</summary>
        public static GUIStyle Strong => Ensure(ref strong, () => Style(15, font: SerifSemi));
        /// <summary>Huge Spectral SC for a moment ("PARRY", "YOU FELL").</summary>
        public static GUIStyle Display => Ensure(ref display, () => Style(48, TextAnchor.MiddleCenter, font: CapsBold));
        static GUIStyle BarText => Ensure(ref barText, () => Style(11, TextAnchor.MiddleCenter, font: MonoBoldFont));
        static GUIStyle KeyText => Ensure(ref keyText, () => Style(11, TextAnchor.MiddleCenter, font: MonoBoldFont, color: Bronze));

        static GUIStyle Style(int size, TextAnchor anchor = TextAnchor.UpperLeft, bool wrap = false, Color? color = null, Font font = null)
        {
            var s = new GUIStyle(GUI.skin.label) { fontSize = size, alignment = anchor, richText = true, wordWrap = wrap };
            s.font = font != null ? font : Serif;
            s.fontStyle = FontStyle.Normal;
            s.normal.textColor = color ?? Bone;
            return s;
        }

        static GUIStyle Ensure(ref GUIStyle style, System.Func<GUIStyle> create) => style ??= create();

        /// <summary>
        /// Letter-spacing for capitals: a thin space between visible characters, rich-text tags left whole.
        /// The identity tracks its small capitals at about 0.12em.
        /// </summary>
        /// <summary>
        /// Tracked text broken into lines between words only, to fit <paramref name="width"/>: the thin spaces Track
        /// puts between letters are break points to IMGUI, so a wrapped tracked title split words ("EVIDE / NCE").
        /// Draw the result with wordWrap off.
        /// </summary>
        public static string TrackWrapped(string text, GUIStyle style, float width)
        {
            if (string.IsNullOrEmpty(text)) return text;
            var plain = new GUIStyle(style) { wordWrap = false };
            var sb = new System.Text.StringBuilder();
            string line = "";
            foreach (var word in text.Split(' '))
            {
                if (word.Length == 0) continue;
                string tracked = Track(word);
                string candidate = line.Length == 0 ? tracked : line + "  " + tracked;
                if (line.Length > 0 && plain.CalcSize(new GUIContent(candidate)).x > width)
                {
                    sb.Append(line).Append('\n');
                    line = tracked;
                }
                else line = candidate;
            }
            return sb.Append(line).ToString();
        }

        public static string Track(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            var sb = new System.Text.StringBuilder(text.Length * 2);
            bool inTag = false, pending = false;
            foreach (char c in text)
            {
                if (c == '<') inTag = true;
                if (inTag)
                {
                    sb.Append(c);
                    if (c == '>') inTag = false;
                    continue;
                }
                if (pending && c != '\n') sb.Append('\u2009');
                sb.Append(c);
                pending = c != '\n';
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------ Skin (themed controls)

        static GUISkin skin;
        static Texture2D panelTex, cardTex, lintelTex, insetTex, buttonTex, buttonHoverTex, buttonDownTex, buttonOnTex,
            primaryTex, primaryHoverTex, dangerTex, dangerHoverTex, toggleOffTex, toggleOnTex, toggleOffHoverTex, toggleOnHoverTex,
            sliderTrackTex, thumbTex, thumbHoverTex, scrollThumbTex, fieldTex, fieldFocusTex, keyTex, keyFilledTex, bannerTex,
            crestTex, glowTex, diamondTex, diamondOutlineTex, diamondLargeTex, diamondLargeOutlineTex, tabTex, tabOnTex;
        static GUIStyle panelStyle, cardStyle, lintelStyle, insetStyle, cardBox, insetBox, rowBox, primaryButton, dangerButton, chipStyle,
            tabButton, ghostButton, glowStyle;

        /// <summary>Call at the top of an OnGUI that draws standard controls (buttons, toggles, sliders, scroll views).</summary>
        public static void Use()
        {
            if (skin == null) BuildSkin();
            GUI.skin = skin;
        }

        public static GUIStyle PrimaryButton { get { Use(); return primaryButton; } }
        public static GUIStyle DangerButton { get { Use(); return dangerButton; } }
        /// <summary>A text-only button (the title screen's "Quit", "Discard changes").</summary>
        public static GUIStyle GhostButton { get { Use(); return ghostButton; } }
        /// <summary>A tab in a tab bar: bone small capitals, bronze underline when on.</summary>
        public static GUIStyle TabButton { get { Use(); return tabButton; } }
        /// <summary>A padded stone card with a bronze lintel, for GUILayout.BeginVertical (dashboard columns).</summary>
        public static GUIStyle CardBox { get { Use(); return cardBox; } }
        /// <summary>A padded slate row with a granite edge (list rows: wares, bag items).</summary>
        public static GUIStyle RowBox { get { Use(); return rowBox; } }
        /// <summary>A darker padded inset inside a card ("If equipped", "In practice").</summary>
        public static GUIStyle InsetBox { get { Use(); return insetBox; } }

        static void BuildSkin()
        {
            panelTex = Box(Ink, Granite);
            cardTex = Box(Slate, Granite);
            lintelTex = Box(Slate, Granite, Bronze, 3);
            insetTex = Box(new Color(Night.r, Night.g, Night.b, 0.85f), Color.clear);
            buttonTex = Box(Slate, Edge);
            buttonHoverTex = Box(Raised, Bronze);
            buttonDownTex = Box(Night, BronzeLight);
            buttonOnTex = Box(Raised, Bronze);
            primaryTex = Box(Bronze, Bronze);
            primaryHoverTex = Box(BronzeLight, BronzeLight);
            dangerTex = Box(Hex(0x2A1215), Hex(0x5C2B2E));
            dangerHoverTex = Box(Hex(0x3A161A), Blood);
            toggleOffTex = Switch(false, Edge);
            toggleOffHoverTex = Switch(false, Bronze);
            toggleOnTex = Switch(true, Bronze);
            toggleOnHoverTex = Switch(true, BronzeLight);
            sliderTrackTex = Box(Granite, Granite);
            thumbTex = Diamond(16, Bronze, DarkInk, filled: true);
            thumbHoverTex = Diamond(16, BronzeLight, DarkInk, filled: true);
            diamondTex = Diamond(16, Color.white, Color.white, filled: true);
            diamondOutlineTex = Diamond(16, Color.white, Color.white, filled: false);
            // A big diamond (the V badge) drawn from a 16 px texture came out as a blurry, blocky square.
            diamondLargeTex = Diamond(128, Color.white, Color.white, filled: true);
            diamondLargeOutlineTex = Diamond(128, Color.white, Color.white, filled: false, stroke: 6f);
            scrollThumbTex = Box(Granite, Granite);
            fieldTex = Box(Night, Granite);
            fieldFocusTex = Box(Night, Bronze);
            keyTex = Box(Night, Bronze);
            keyFilledTex = Box(Aura, Aura);
            tabTex = Box(Color.clear, Color.clear);
            tabOnTex = Underline(Bronze, 3);
            bannerTex = BannerShape(64, 160, 26);
            crestTex = CrestEmblem(64);
            glowTex = Glow(48, 18);

            skin = Object.Instantiate(GUI.skin);
            skin.hideFlags = HideFlags.HideAndDontSave;
            if (Serif != null) skin.font = Serif;

            skin.label.font = Serif;
            skin.label.normal.textColor = Bone;
            skin.label.fontSize = 15;

            var button = skin.button;
            button.font = Caps;
            button.normal.background = buttonTex;
            button.hover.background = buttonHoverTex;
            button.active.background = buttonDownTex;
            button.focused.background = buttonTex;
            button.onNormal.background = button.onHover.background = button.onActive.background = button.onFocused.background = buttonOnTex;
            button.normal.textColor = button.focused.textColor = Bone;
            button.hover.textColor = button.active.textColor = BronzeLight;
            button.onNormal.textColor = button.onHover.textColor = button.onActive.textColor = button.onFocused.textColor = BronzeLight;
            button.border = new RectOffset(2, 2, 2, 2);
            button.padding = new RectOffset(14, 14, 6, 7);
            button.fontSize = 15;
            button.fontStyle = FontStyle.Normal;
            button.richText = true;

            primaryButton = new GUIStyle(button) { font = CapsBold };
            primaryButton.normal.background = primaryButton.focused.background = primaryTex;
            primaryButton.hover.background = primaryHoverTex;
            primaryButton.active.background = primaryTex;
            primaryButton.onNormal.background = primaryButton.onHover.background = primaryButton.onActive.background = primaryTex;
            primaryButton.normal.textColor = primaryButton.hover.textColor = primaryButton.active.textColor = primaryButton.focused.textColor = DarkInk;
            primaryButton.onNormal.textColor = primaryButton.onHover.textColor = primaryButton.onActive.textColor = DarkInk;

            dangerButton = new GUIStyle(button);
            dangerButton.normal.background = dangerButton.focused.background = dangerTex;
            dangerButton.hover.background = dangerHoverTex;
            dangerButton.active.background = dangerHoverTex;
            dangerButton.normal.textColor = dangerButton.focused.textColor = BloodLight;
            dangerButton.hover.textColor = dangerButton.active.textColor = Hex(0xFFC2BC);

            ghostButton = new GUIStyle(button);
            // A transparent texture, not null: a null background falls back to Unity's own grey button art.
            ghostButton.normal.background = ghostButton.hover.background = ghostButton.active.background = ghostButton.focused.background = tabTex;
            ghostButton.onNormal.background = ghostButton.onHover.background = ghostButton.onActive.background = ghostButton.onFocused.background = tabTex;
            ghostButton.normal.textColor = ghostButton.focused.textColor = Ash;
            ghostButton.hover.textColor = ghostButton.active.textColor = BronzeLight;

            tabButton = new GUIStyle(button) { fontSize = 16, padding = new RectOffset(16, 16, 10, 12), alignment = TextAnchor.MiddleCenter };
            tabButton.normal.background = tabButton.hover.background = tabButton.active.background = tabButton.focused.background = tabTex;
            tabButton.onNormal.background = tabButton.onHover.background = tabButton.onActive.background = tabButton.onFocused.background = tabOnTex;
            tabButton.normal.textColor = tabButton.focused.textColor = Ash;
            tabButton.hover.textColor = tabButton.active.textColor = BronzeLight;
            tabButton.onNormal.textColor = tabButton.onHover.textColor = tabButton.onActive.textColor = Bone;
            tabButton.border = new RectOffset(1, 1, 1, 4);

            var toggle = skin.toggle;
            toggle.font = Serif;
            toggle.normal.background = toggleOffTex;
            toggle.hover.background = toggleOffHoverTex;
            toggle.active.background = toggleOffHoverTex;
            toggle.onNormal.background = toggleOnTex;
            toggle.onHover.background = toggleOnHoverTex;
            toggle.onActive.background = toggleOnHoverTex;
            toggle.focused.background = toggleOffTex;
            toggle.onFocused.background = toggleOnTex;
            toggle.normal.textColor = toggle.onNormal.textColor = Bone;
            toggle.hover.textColor = toggle.onHover.textColor = BronzeLight;
            // The switch is the left 40 px; the transparent last column stretches under the label.
            toggle.border = new RectOffset(44, 3, 0, 0);
            toggle.overflow = new RectOffset(0, 0, 0, 0);
            toggle.padding = new RectOffset(52, 0, 1, 0);
            toggle.fixedHeight = 22f;
            toggle.fontSize = 15;

            var slider = skin.horizontalSlider;
            slider.normal.background = sliderTrackTex;
            slider.border = new RectOffset(1, 1, 1, 1);
            slider.fixedHeight = 3f;
            slider.margin = new RectOffset(8, 8, 12, 12);
            var thumb = skin.horizontalSliderThumb;
            thumb.normal.background = thumb.focused.background = thumbTex;
            thumb.hover.background = thumb.active.background = thumbHoverTex;
            // The thumb sits on the 3 px track; the overflow grows it to a 16 px diamond.
            thumb.fixedWidth = 16f;
            thumb.fixedHeight = 3f;
            thumb.overflow = new RectOffset(0, 0, 7, 6);

            var scroll = skin.verticalScrollbar;
            scroll.normal.background = null;
            scroll.fixedWidth = 6f;
            var scrollThumb = skin.verticalScrollbarThumb;
            scrollThumb.normal.background = scrollThumbTex;
            scrollThumb.border = new RectOffset(1, 1, 1, 1);
            scrollThumb.fixedWidth = 6f;
            skin.verticalScrollbarUpButton.fixedHeight = skin.verticalScrollbarDownButton.fixedHeight = 0f;
            skin.scrollView.normal.background = null;

            foreach (var field in new[] { skin.textField, skin.textArea })
            {
                field.font = Serif;
                field.fontSize = 16;
                field.normal.background = field.hover.background = fieldTex;
                field.focused.background = field.active.background = fieldFocusTex;
                field.onNormal.background = field.onFocused.background = fieldFocusTex;
                field.normal.textColor = field.hover.textColor = field.focused.textColor = field.active.textColor = Bone;
                field.border = new RectOffset(2, 2, 2, 2);
                field.padding = new RectOffset(12, 12, 8, 8);
            }
            skin.settings.cursorColor = Bronze;
            skin.settings.selectionColor = new Color(Bronze.r, Bronze.g, Bronze.b, 0.35f);

            skin.box.normal.background = cardTex;
            skin.box.border = new RectOffset(2, 2, 2, 2);
            skin.box.normal.textColor = Bone;
            skin.box.font = Serif;

            panelStyle = new GUIStyle { normal = { background = panelTex }, border = new RectOffset(2, 2, 2, 2) };
            cardStyle = new GUIStyle { normal = { background = cardTex }, border = new RectOffset(2, 2, 2, 2) };
            lintelStyle = new GUIStyle { normal = { background = lintelTex }, border = new RectOffset(2, 2, 4, 2) };
            insetStyle = new GUIStyle { normal = { background = insetTex }, border = new RectOffset(1, 1, 1, 1) };
            cardBox = new GUIStyle(lintelStyle) { padding = new RectOffset(22, 18, 18, 16), margin = new RectOffset(6, 6, 4, 4) };
            rowBox = new GUIStyle(cardStyle) { padding = new RectOffset(18, 16, 12, 12), margin = new RectOffset(0, 0, 3, 3) };
            insetBox = new GUIStyle(insetStyle) { padding = new RectOffset(14, 14, 10, 12), margin = new RectOffset(0, 0, 4, 4) };
            chipStyle = new GUIStyle(Style(10, TextAnchor.MiddleCenter, font: MonoBoldFont))
            {
                normal = { background = Texture2D.whiteTexture },
                padding = new RectOffset(8, 8, 3, 3)
            };
            glowStyle = new GUIStyle { normal = { background = glowTex }, border = new RectOffset(20, 20, 20, 20) };

            // The built-in skin carries high-DPI copies of its grey art; with them left in, a style whose background
            // we cleared (ghost buttons, tabs, the scrollbar track) still drew Unity's grey button.
            foreach (var s in new[] { button, primaryButton, dangerButton, ghostButton, tabButton, toggle, slider, thumb, scroll, scrollThumb,
                         skin.horizontalScrollbar, skin.horizontalScrollbarThumb, skin.textField, skin.textArea, skin.box, skin.label, skin.window })
                NoScaledArt(s);
        }

        static void NoScaledArt(GUIStyle s)
        {
#if UNITY_EDITOR
            // GUIStyleState.scaledBackgrounds only exists in the editor (a build doesn't compile with it), and only the
            // editor's skin carries the high-DPI copies, so there's nothing to clear in a build.
            if (s == null) return;
            foreach (var st in new[] { s.normal, s.hover, s.active, s.focused, s.onNormal, s.onHover, s.onActive, s.onFocused })
                st.scaledBackgrounds = System.Array.Empty<Texture2D>();
#endif
        }

        /// <summary>
        /// GUI.Button for a fixed rect: when the label (spaced capitals) is wider than the button, the font steps down
        /// until it fits, instead of the text being cut off at both ends.
        /// </summary>
        public static bool Button(Rect r, string text, GUIStyle style = null) => Button(r, new GUIContent(text), style);

        public static bool Button(Rect r, GUIContent content, GUIStyle style = null)
        {
            Use();
            style ??= GUI.skin.button;
            float room = r.width - 2f;
            if (style.CalcSize(content).x > room)
            {
                var fitted = new GUIStyle(style);
                int size = style.fontSize > 0 ? style.fontSize : 15;
                while (size > 10)
                {
                    fitted.fontSize = --size;
                    if (fitted.CalcSize(content).x <= room) break;
                }
                // Still too long: let the padding go before cutting letters.
                if (fitted.CalcSize(content).x > room) fitted.padding = new RectOffset(4, 4, fitted.padding.top, fitted.padding.bottom);
                style = fitted;
            }
            bool pressed = GUI.Button(r, content, style);
            if (pressed) ImpactEffects.UiClick();
            return pressed;
        }

        /// <summary>
        /// A width for a fixed-size button that never cuts its label: at least <paramref name="min"/>, wider when the
        /// spaced capitals need it.
        /// </summary>
        public static GUILayoutOption Fit(string text, float min, GUIStyle style = null)
        {
            Use();
            float w = (style ?? GUI.skin.button).CalcSize(new GUIContent(text)).x + 2f;
            return GUILayout.Width(Mathf.Max(min, w));
        }

        // ------------------------------------------------------------------ Generated textures

        /// <summary>
        /// A square-cornered box for 9-slicing: fill, a 1 px border, and an optional lintel (a coloured band along the
        /// top). Point-filtered so the hairlines stay crisp at any size.
        /// </summary>
        static Texture2D Box(Color fill, Color border, Color? lintel = null, int lintelHeight = 0)
        {
            const int size = 8;
            var tex = NewTexture(size, size);
            tex.filterMode = FilterMode.Point;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                bool edge = x == 0 || y == 0 || x == size - 1 || y == size - 1;
                Color c = edge && border.a > 0f ? border : fill;
                if (lintel is Color l && y >= size - lintelHeight) c = l; // texture row 0 is the bottom
                pixels[y * size + x] = c;
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        /// <summary>A transparent box with a coloured band along its bottom (the active tab).</summary>
        static Texture2D Underline(Color color, int height)
        {
            const int size = 8;
            var tex = NewTexture(size, size);
            tex.filterMode = FilterMode.Point;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                tex.SetPixel(x, y, y < height ? color : Color.clear);
            tex.Apply();
            return tex;
        }

        /// <summary>
        /// A toggle background: a 40×22 square switch (a knob left when off, right when on) plus a transparent margin.
        /// Only a column well inside the margin is stretched under the label.
        /// </summary>
        static Texture2D Switch(bool on, Color border)
        {
            const int width = 48, w = 40, h = 22;
            var tex = NewTexture(width, h);
            tex.filterMode = FilterMode.Point;
            var fill = on ? Bronze : Night;
            var knob = on ? DarkInk : Edge;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < width; x++)
            {
                Color c = Color.clear;
                if (x < w)
                {
                    bool edge = x == 0 || y == 0 || x == w - 1 || y == h - 1;
                    c = edge ? (on ? Bronze : border) : fill;
                    int kx = on ? w - 4 - 14 : 4;
                    if (x >= kx && x < kx + 14 && y >= 4 && y < h - 4) c = knob;
                }
                tex.SetPixel(x, y, c);
            }
            tex.Apply();
            return tex;
        }

        /// <summary>A diamond (a square on its point), filled with a rim, or as an outline.</summary>
        static Texture2D Diamond(int size, Color fill, Color rim, bool filled, float stroke = 1.5f)
        {
            var tex = NewTexture(size, size);
            float c = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Abs(x + 0.5f - c) + Mathf.Abs(y + 0.5f - c) - (c - 0.5f); // < 0 inside
                float coverage = Mathf.Clamp01(0.5f - d);
                Color col;
                if (filled) col = d > -1.6f ? rim : fill;
                else
                {
                    col = fill;
                    coverage *= Mathf.Clamp01(d + stroke + 0.7f); // a thin stroke
                }
                col.a *= coverage;
                tex.SetPixel(x, y, col);
            }
            tex.Apply();
            return tex;
        }

        /// <summary>The banner: a vertical crimson pennant whose bottom is cut in a V notch.</summary>
        static Texture2D BannerShape(int w, int h, int notch)
        {
            var tex = NewTexture(w, h);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                // y = 0 is the bottom row. The notch rises from both bottom corners to a point in the middle.
                float rise = notch * (1f - Mathf.Abs(x + 0.5f - w * 0.5f) / (w * 0.5f));
                float coverage = Mathf.Clamp01((y + 0.5f) - rise + 0.5f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, coverage));
            }
            tex.Apply();
            return tex;
        }

        /// <summary>The crest: an outlined aura drop with a cross inside, drawn white and tinted at draw time.</summary>
        static Texture2D CrestEmblem(int size)
        {
            var segments = new List<(Vector2, Vector2)>();
            // The drop: a circle at the bottom whose sides run up to a point.
            float cx = size * 0.5f, cy = size * 0.36f, r = size * 0.24f, tipY = size * 0.94f;
            float tangent = Mathf.Asin(r / (tipY - cy)); // where the straight sides meet the circle
            var points = new List<Vector2> { new Vector2(cx, tipY) };
            const int steps = 40;
            float start = Mathf.PI * 0.5f + tangent, end = Mathf.PI * 2.5f - tangent;
            for (int i = 0; i <= steps; i++)
            {
                float t = Mathf.Lerp(start, end, i / (float)steps);
                points.Add(new Vector2(cx + Mathf.Cos(t) * r, cy + Mathf.Sin(t) * r));
            }
            points.Add(new Vector2(cx, tipY));
            for (int i = 0; i + 1 < points.Count; i++) segments.Add((points[i], points[i + 1]));
            // The cross.
            segments.Add((new Vector2(cx, cy - r * 0.62f), new Vector2(cx, cy + r * 0.62f)));
            segments.Add((new Vector2(cx - r * 0.62f, cy), new Vector2(cx + r * 0.62f, cy)));

            var tex = NewTexture(size, size);
            float stroke = size / 40f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float d = float.MaxValue;
                foreach (var (a, b) in segments) d = Mathf.Min(d, SegmentDistance(p, a, b));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(stroke + 0.5f - d)));
            }
            tex.Apply();
            return tex;
        }

        /// <summary>A soft glow for 9-slicing: solid in the middle, fading out over <paramref name="falloff"/> px.</summary>
        static Texture2D Glow(int size, int falloff)
        {
            var tex = NewTexture(size, size);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(0f, falloff - Mathf.Min(x + 0.5f, size - x - 0.5f));
                float dy = Mathf.Max(0f, falloff - Mathf.Min(y + 0.5f, size - y - 0.5f));
                float d = Mathf.Sqrt(dx * dx + dy * dy) / falloff;
                float a = Mathf.Clamp01(1f - d);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
            tex.Apply();
            return tex;
        }

        static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return (a + ab * t - p).magnitude;
        }

        static Texture2D NewTexture(int w, int h) => new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            hideFlags = HideFlags.HideAndDontSave,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        // ------------------------------------------------------------------ Drawing helpers

        public static void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        /// <summary>A 1 px outline.</summary>
        public static void Outline(Rect r, Color c)
        {
            Fill(new Rect(r.x, r.y, r.width, 1f), c);
            Fill(new Rect(r.x, r.yMax - 1f, r.width, 1f), c);
            Fill(new Rect(r.x, r.y, 1f, r.height), c);
            Fill(new Rect(r.xMax - 1f, r.y, 1f, r.height), c);
        }

        /// <summary>A HUD panel: translucent stone with a granite edge.</summary>
        /// <summary>Every panel drawn this repaint, so floating world names can keep out from under them.</summary>
        public static readonly List<Rect> PanelsDrawn = new List<Rect>();

        public static void Panel(Rect r)
        {
            if (Event.current.type != EventType.Repaint) return;
            PanelsDrawn.Add(r);
            Use();
            panelStyle.Draw(r, false, false, false, false);
        }

        /// <summary>A panel with a lintel: stone with a coloured band along the top (bronze, or crimson for danger).</summary>
        public static void Panel(Rect r, Color lintel, float lintelHeight = 3f)
        {
            if (Event.current.type != EventType.Repaint) return;
            PanelsDrawn.Add(r);
            Use();
            panelStyle.Draw(r, false, false, false, false);
            Fill(new Rect(r.x, r.y, r.width, lintelHeight), lintel);
        }

        /// <summary>A solid slate card with a bronze lintel (the main panels of the menus).</summary>
        public static void LintelCard(Rect r, Color? lintel = null)
        {
            if (Event.current.type != EventType.Repaint) return;
            Use();
            cardStyle.Draw(r, false, false, false, false);
            Fill(new Rect(r.x, r.y, r.width, 3f), lintel ?? Bronze);
        }

        /// <summary>A slate card, with an optional coloured stripe down its left edge (toasts, list rows).</summary>
        public static void Card(Rect r, Color? stripe = null)
        {
            if (Event.current.type != EventType.Repaint) return;
            Use();
            cardStyle.Draw(r, false, false, false, false);
            if (stripe is Color s) Fill(new Rect(r.x, r.y, 3f, r.height), s);
        }

        /// <summary>A darker inset inside a card.</summary>
        public static void Inset(Rect r, Color? stripe = null)
        {
            if (Event.current.type != EventType.Repaint) return;
            Use();
            insetStyle.Draw(r, false, false, false, false);
            if (stripe is Color s) Fill(new Rect(r.x, r.y, 3f, r.height), s);
        }

        /// <summary>A soft glow around a rect: aura is the one thing in the UI that glows.</summary>
        public static void GlowAround(Rect r, Color color, float spread = 10f)
        {
            if (Event.current.type != EventType.Repaint) return;
            Use();
            var outer = new Rect(r.x - spread, r.y - spread, r.width + spread * 2f, r.height + spread * 2f);
            if (outer.width >= 44f && outer.height >= 44f)
            {
                var old = GUI.color;
                GUI.color = color;
                glowStyle.Draw(outer, false, false, false, false);
                GUI.color = old;
                return;
            }
            // Thin shapes (meters): concentric rects fading out. The 9-sliced texture smeared below them there.
            const int layers = 5;
            for (int i = layers; i >= 1; i--)
            {
                float g = spread * i / layers;
                float a = color.a * (1f - (i - 0.5f) / layers) * 0.55f;
                Fill(new Rect(r.x - g, r.y - g * 0.6f, r.width + g * 2f, r.height + g * 1.2f), new Color(color.r, color.g, color.b, a));
            }
        }

        /// <summary>
        /// A flat meter: a night track, a flat fill, and an optional label drawn in mono over it. Aura-coloured fills glow.
        /// </summary>
        public static void Bar(Rect r, float fill, Color color, string text)
        {
            if (Event.current.type == EventType.Repaint)
            {
                Use();
                float f = ProgressionMath.Clean01(fill);
                Fill(r, new Color(Night.r, Night.g, Night.b, 0.92f));
                var filled = new Rect(r.x, r.y, r.width * f, r.height);
                if (filled.width > 0.5f)
                {
                    if (IsAura(color)) GlowAround(filled, new Color(color.r, color.g, color.b, 0.3f), Mathf.Min(5f, r.height));
                    Fill(filled, color);
                }
                Outline(r, new Color(Granite.r, Granite.g, Granite.b, 0.8f));
            }
            if (!string.IsNullOrEmpty(text) && r.height >= 12f) ShadowLabel(r, text, BarText);
        }

        static bool IsAura(Color c) => Mathf.Abs(c.r - Aura.r) + Mathf.Abs(c.g - Aura.g) + Mathf.Abs(c.b - Aura.b) < 0.08f;

        /// <summary>
        /// A labelled meter, as in the identity: a mono caption on the left, the value on the right, and a 6 px bar under
        /// them. Returns the height used (22 px).
        /// </summary>
        public static float Meter(Rect r, string caption, string value, float fill, Color color, Color? captionColor = null, float mark = -1f)
        {
            var cap = new GUIStyle(Mono) { padding = new RectOffset(), clipping = TextClipping.Overflow, normal = { textColor = captionColor ?? Ash } };
            GUI.Label(new Rect(r.x, r.y - 2f, r.width, 15f), caption, cap);
            if (!string.IsNullOrEmpty(value))
                GUI.Label(new Rect(r.x, r.y - 2f, r.width, 15f), value, new GUIStyle(MonoRight) { padding = new RectOffset(), clipping = TextClipping.Overflow, normal = { textColor = captionColor ?? Ash } });
            var bar = new Rect(r.x, r.y + 17f, r.width, 5f);
            Bar(bar, fill, color, null);
            if (mark >= 0f) Fill(new Rect(Mathf.Clamp(bar.x + bar.width * Mathf.Clamp01(mark) - 1f, bar.x, bar.xMax - 2f), bar.y - 3f, 2f, bar.height + 6f), Bone);
            return 22f;
        }

        /// <summary>Text with a soft drop shadow (labels drawn over the world or over bars).</summary>
        public static void ShadowLabel(Rect r, string text, GUIStyle style)
        {
            var color = style.normal.textColor;
            style.normal.textColor = new Color(0f, 0f, 0f, 0.75f);
            GUI.Label(new Rect(r.x + 1f, r.y + 1f, r.width, r.height), StripColor(text), style);
            style.normal.textColor = color;
            GUI.Label(r, text, style);
        }

        static string StripColor(string text)
        {
            // Rich-text colour tags would tint the shadow too; drop them for the shadow pass.
            return System.Text.RegularExpressions.Regex.Replace(text, "</?color[^>]*>", "");
        }

        /// <summary>A small square tag ("REN · ON", "OWNED") filled with a colour. Returns its width.</summary>
        public static float Chip(Vector2 at, string text, Color color)
        {
            Use();
            var size = chipStyle.CalcSize(new GUIContent(text));
            var r = new Rect(at.x, at.y, size.x, 20f);
            Fill(r, color);
            var style = new GUIStyle(chipStyle) { normal = { background = null, textColor = Luminance(color) > 0.45f ? DarkInk : Bone } };
            GUI.Label(r, text, style);
            return r.width;
        }

        /// <summary>An outlined square tag ("ZETSU", "GYO · TEN 15"). Returns its width.</summary>
        public static float ChipOutline(Vector2 at, string text, Color color)
        {
            Use();
            var size = chipStyle.CalcSize(new GUIContent(text));
            var r = new Rect(at.x, at.y, size.x, 20f);
            Fill(r, new Color(Night.r, Night.g, Night.b, 0.6f));
            Outline(r, color);
            var style = new GUIStyle(chipStyle) { normal = { background = null, textColor = color } };
            GUI.Label(r, text, style);
            return r.width;
        }

        static float Luminance(Color c) => 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;

        /// <summary>
        /// A key cap: a bronze outline around the key in mono ("E", "TAB"). Filled with aura while a Nen key is held.
        /// Returns its width.
        /// </summary>
        public static float KeyCap(Vector2 at, string key, bool filled = false, float height = 24f, Color? outline = null)
        {
            Use();
            var size = KeyText.CalcSize(new GUIContent(key));
            float w = Mathf.Max(height, size.x + 12f);
            var r = new Rect(at.x, at.y, w, height);
            if (filled) Fill(r, Aura);
            else
            {
                Fill(r, new Color(Night.r, Night.g, Night.b, 0.7f));
                Outline(r, outline ?? Bronze);
            }
            var style = filled ? new GUIStyle(KeyText) { normal = { textColor = DarkInk } }
                : outline is Color o ? new GUIStyle(KeyText) { normal = { textColor = o } } : KeyText;
            GUI.Label(r, key, style);
            return w;
        }

        /// <summary>A key cap followed by what it does ("[E] Interact"). Returns the total width.</summary>
        public static float KeyHint(Vector2 at, string key, string action, bool filled = false, float height = 24f)
        {
            float w = KeyCap(at, key, filled, height);
            var size = Label.CalcSize(new GUIContent(action));
            GUI.Label(new Rect(at.x + w + 10f, at.y + (height - size.y) * 0.5f, size.x + 4f, size.y), action, Label);
            return w + 10f + size.x;
        }

        public static float KeyHintWidth(string key, string action, float height = 24f)
        {
            var size = KeyText.CalcSize(new GUIContent(key));
            return Mathf.Max(height, size.x + 12f) + 10f + Label.CalcSize(new GUIContent(action)).x;
        }

        /// <summary>A diamond marker: filled bronze for the main quest, outlined mist for a side quest.</summary>
        public static void Diamond(Rect r, Color color, bool filled = true)
        {
            if (Event.current.type != EventType.Repaint) return;
            Use();
            var old = GUI.color;
            GUI.color = color;
            bool large = Mathf.Max(r.width, r.height) > 28f;
            GUI.DrawTexture(r, filled ? (large ? diamondLargeTex : diamondTex) : (large ? diamondLargeOutlineTex : diamondOutlineTex), ScaleMode.StretchToFill, true);
            GUI.color = old;
        }

        /// <summary>
        /// The Hunter's crest: a crimson banner hanging from the top edge with the aura drop on it, and an optional line
        /// of mono text under the emblem (the Hunter Level on the HUD).
        /// </summary>
        public static void Crest(Rect r, string text = null)
        {
            Use();
            if (Event.current.type == EventType.Repaint)
            {
                var old = GUI.color;
                GUI.color = Banner;
                GUI.DrawTexture(r, bannerTex, ScaleMode.StretchToFill, true);
                GUI.color = Aura;
                float e = Mathf.Min(r.width * 0.62f, 44f);
                GUI.DrawTexture(new Rect(r.center.x - e * 0.5f, r.y + Mathf.Min(16f, r.width * 0.25f), e, e), crestTex, ScaleMode.ScaleToFit, true);
                GUI.color = old;
            }
            if (!string.IsNullOrEmpty(text))
            {
                float e = Mathf.Min(r.width * 0.62f, 44f);
                // The Hunter Level, captioned so it doesn't read as a stray number.
                float ty = r.y + Mathf.Min(16f, r.width * 0.25f) + e;
                var caption = new GUIStyle(BarText) { fontSize = 9, normal = { textColor = new Color(Aura.r, Aura.g, Aura.b, 0.75f) } };
                GUI.Label(new Rect(r.x, ty, r.width, 12f), "LV", caption);
                var style = new GUIStyle(BarText) { fontSize = 18, normal = { textColor = Aura } };
                GUI.Label(new Rect(r.x, ty + 10f, r.width, 26f), text, style);
            }
        }

        /// <summary>A title between two short bronze rules ("—— CAMP BRUTE ——").</summary>
        public static void RuledTitle(Rect r, string text, GUIStyle style, float rule = 36f)
        {
            var size = style.CalcSize(new GUIContent(text));
            float cy = r.center.y;
            ShadowLabel(r, text, style);
            Fill(new Rect(r.center.x - size.x * 0.5f - rule - 12f, cy, rule, 1f), Bronze);
            Fill(new Rect(r.center.x + size.x * 0.5f + 12f, cy, rule, 1f), Bronze);
        }

        /// <summary>A bronze small-caps section heading (for GUILayout sections).</summary>
        public static void SectionHeader(string text)
        {
            GUILayout.Space(8);
            GUILayout.Label(Track(text.ToUpperInvariant()), Section);
            GUILayout.Space(2);
        }

        /// <summary>A card's title in Spectral SC ("BODY", "SETTINGS"), with an optional mono note on the right.</summary>
        public static void CardTitle(string text, string meta = null)
        {
            var r = GUILayoutUtility.GetRect(1f, 34f, GUILayout.ExpandWidth(true));
            GUI.Label(r, Track(text), new GUIStyle(Header) { fontSize = 22, alignment = TextAnchor.MiddleLeft });
            if (!string.IsNullOrEmpty(meta))
                GUI.Label(r, meta.ToUpperInvariant(), new GUIStyle(MonoRight) { alignment = TextAnchor.MiddleRight, normal = { textColor = Ash } });
            GUILayout.Space(6);
        }

        /// <summary>A hairline between rows (settings, lists).</summary>
        public static void Hairline()
        {
            var line = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
            Fill(line, new Color(Granite.r, Granite.g, Granite.b, 0.7f));
        }

        /// <summary>A slider whose track fills bronze up to the diamond thumb.</summary>
        public static float Slider(float value, float min, float max, params GUILayoutOption[] options)
        {
            Use();
            var r = GUILayoutUtility.GetRect(60f, 3f, skin.horizontalSlider, options);
            return Slider(r, value, min, max);
        }

        public static float Slider(Rect r, float value, float min, float max)
        {
            Use();
            float v = GUI.HorizontalSlider(r, value, min, max);
            if (Event.current.type == EventType.Repaint)
            {
                // Bronze up to the thumb's centre, drawn over the granite track but under where the thumb sits.
                float t = Mathf.InverseLerp(min, max, v);
                float x = r.x + 8f + (r.width - 16f) * t;
                Fill(new Rect(r.x, r.y, Mathf.Max(0f, x - r.x - 6f), r.height), Bronze);
            }
            return v;
        }

        /// <summary>Turns "[E]" style key hints into bronze key labels for inline text.</summary>
        public static string Keys(string text) =>
            System.Text.RegularExpressions.Regex.Replace(text, @"\[([^\]]{1,9})\]", "<color=#d9a45b><b>[$1]</b></color>");

        /// <summary>
        /// Splits a prompt like "[E] Talk to Old Maren" into its key and the rest, so it can be drawn as a key cap.
        /// Returns false when the text doesn't start with a key.
        /// </summary>
        public static bool SplitKey(string text, out string key, out string rest)
        {
            key = rest = null;
            if (string.IsNullOrEmpty(text) || text[0] != '[') return false;
            int close = text.IndexOf(']');
            if (close < 2 || close > 10) return false;
            key = text.Substring(1, close - 1);
            rest = text.Substring(close + 1).TrimStart();
            return true;
        }

        /// <summary>Standard top-centre panel used by every running drill. Returns the rect left for a custom meter.</summary>
        public static Rect DrillPanel(string heading, string body, float meterHeight = 0f)
        {
            float width = Mathf.Min(560f, Screen.width - 40f);
            float bodyHeight = Mathf.Max(40f, Wrap.CalcHeight(new GUIContent(Keys(body)), width - 40f));
            float height = 58f + bodyHeight + 10f + meterHeight;
            var r = new Rect((Screen.width - width) * 0.5f, 24f, width, height);
            Panel(r, Bronze);
            GUI.Label(new Rect(r.x + 20, r.y + 14, r.width - 40, 30), heading, new GUIStyle(Header) { fontSize = 22 });
            GUI.Label(new Rect(r.x + 20, r.y + 50, r.width - 40, bodyHeight), Keys(body), Wrap);
            return new Rect(r.x + 20, r.y + 58 + bodyHeight, r.width - 40, meterHeight);
        }

        public static string Pct(float v) => $"{v * 100f:0}%";
    }
}
