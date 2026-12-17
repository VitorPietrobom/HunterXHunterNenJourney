using System.Collections.Generic;
using MoonSharp.Interpreter;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// A move's icon, drawn by the script (and so by the player's AI during the interview) from simple shapes on a
    /// 100 x 100 canvas, y down:
    ///   { 'circle', x, y, r }            a disc
    ///   { 'ring', x, y, r, width }       a circle outline
    ///   { 'line', x1, y1, x2, y2, width } a stroke with round ends
    ///   { 'arc', x, y, r, from, to, width } part of a ring; angles in degrees, 0 = up, clockwise
    ///   { 'poly', x1, y1, x2, y2, x3, y3, ... } a filled shape
    /// Each shape may add color = '#rrggbb' (else the aura's colour). Shapes paint in order, so later ones cover
    /// earlier ones; color = 'cut' erases instead. Rendered with smooth edges at any size, and cached.
    /// </summary>
    public static class HatsuIcon
    {
        public enum Kind { Circle, Ring, Line, Arc, Poly }

        public class Shape
        {
            public Kind kind;
            public float[] v;
            public Color? color;
            public bool cut;
        }

        public const int MaxShapes = 40;

        /// <summary>Reads an icon table (nil or malformed shapes are skipped; the icon is null when nothing is left).</summary>
        public static List<Shape> Parse(DynValue icon)
        {
            if (icon == null || icon.Type != DataType.Table) return null;
            var shapes = new List<Shape>();
            for (int k = 1; k <= icon.Table.Length; k++)
            {
                var item = icon.Table.Get(k);
                if (item.Type != DataType.Table || shapes.Count >= MaxShapes) continue;
                var t = item.Table;
                string kindName = t.Get(1).CastToString()?.ToLowerInvariant();
                Kind kind;
                int need;
                switch (kindName)
                {
                    case "circle": case "disc": kind = Kind.Circle; need = 3; break;
                    case "ring": kind = Kind.Ring; need = 4; break;
                    case "line": kind = Kind.Line; need = 4; break;
                    case "arc": kind = Kind.Arc; need = 5; break;
                    case "poly": case "polygon": kind = Kind.Poly; need = 6; break;
                    default: continue;
                }
                var v = new List<float>();
                for (int i = 2; i <= t.Length; i++)
                {
                    var n = t.Get(i).CastToNumber();
                    if (n == null) break;
                    v.Add(Mathf.Clamp((float)n.Value, -50f, 150f));
                }
                if (v.Count < need) continue;
                var shape = new Shape { kind = kind, v = v.ToArray() };
                var c = t.Get("color");
                if (c.Type == DataType.String && c.String.ToLowerInvariant() == "cut") shape.cut = true;
                else if (HatsuRuntime.TryParseColor(c, out var col)) shape.color = col;
                shapes.Add(shape);
            }
            return shapes.Count > 0 ? shapes : null;
        }

        static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

        /// <summary>The icon as a texture (cached by its shapes and colour).</summary>
        public static Texture2D Render(List<Shape> shapes, Color ink, int size = 128)
        {
            if (shapes == null) return null;
            string key = Key(shapes, ink, size);
            if (cache.TryGetValue(key, out var tex) && tex != null) return tex;
            tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
            };
            var px = new Color[size * size];
            float scale = size / 100f; // canvas units to pixels
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // Canvas point at the pixel's centre; texture rows run bottom-up, the canvas top-down.
                var p = new Vector2((x + 0.5f) / scale, (size - 1 - y + 0.5f) / scale);
                Color acc = Color.clear;
                foreach (var s in shapes)
                {
                    float d = Distance(s, p) * scale; // in pixels, < 0 inside
                    float a = Mathf.Clamp01(0.5f - d);
                    if (a <= 0f) continue;
                    if (s.cut) { acc.a *= 1f - a; continue; }
                    var c = s.color ?? ink;
                    float outA = a + acc.a * (1f - a);
                    if (outA <= 0f) continue;
                    acc = new Color((c.r * a + acc.r * acc.a * (1f - a)) / outA, (c.g * a + acc.g * acc.a * (1f - a)) / outA,
                        (c.b * a + acc.b * acc.a * (1f - a)) / outA, outA);
                }
                px[y * size + x] = acc;
            }
            tex.SetPixels(px);
            tex.Apply();
            cache[key] = tex;
            return tex;
        }

        static string Key(List<Shape> shapes, Color ink, int size)
        {
            var sb = new System.Text.StringBuilder(ColorUtility.ToHtmlStringRGBA(ink)).Append(size);
            foreach (var s in shapes)
            {
                sb.Append('|').Append((int)s.kind).Append(s.cut ? "c" : s.color.HasValue ? ColorUtility.ToHtmlStringRGB(s.color.Value) : "");
                foreach (var f in s.v) sb.Append(',').Append(f.ToString("0.#"));
            }
            return sb.ToString();
        }

        static float Distance(Shape s, Vector2 p)
        {
            var v = s.v;
            switch (s.kind)
            {
                case Kind.Circle:
                    return Vector2.Distance(p, new Vector2(v[0], v[1])) - v[2];
                case Kind.Ring:
                    return Mathf.Abs(Vector2.Distance(p, new Vector2(v[0], v[1])) - v[2]) - v[3] * 0.5f;
                case Kind.Line:
                    return Segment(p, new Vector2(v[0], v[1]), new Vector2(v[2], v[3])) - (v.Length > 4 ? v[4] : 4f) * 0.5f;
                case Kind.Arc:
                {
                    var c = new Vector2(v[0], v[1]);
                    float r = v[2], from = v[3], to = v[4], w = v.Length > 5 ? v[5] : 4f;
                    var rel = p - c;
                    float ang = (Mathf.Atan2(rel.x, -rel.y) * Mathf.Rad2Deg + 360f) % 360f; // 0 = up, clockwise
                    float span = ((to - from) % 360f + 360f) % 360f;
                    if (span == 0f) span = 360f;
                    float into = ((ang - from) % 360f + 360f) % 360f;
                    if (into <= span) return Mathf.Abs(rel.magnitude - r) - w * 0.5f;
                    Vector2 End(float deg) => c + new Vector2(Mathf.Sin(deg * Mathf.Deg2Rad), -Mathf.Cos(deg * Mathf.Deg2Rad)) * r;
                    return Mathf.Min(Vector2.Distance(p, End(from)), Vector2.Distance(p, End(to))) - w * 0.5f;
                }
                default:
                {
                    int n = v.Length / 2;
                    float best = float.MaxValue;
                    bool inside = false;
                    for (int i = 0, j = n - 1; i < n; j = i++)
                    {
                        var a = new Vector2(v[i * 2], v[i * 2 + 1]);
                        var b = new Vector2(v[j * 2], v[j * 2 + 1]);
                        best = Mathf.Min(best, Segment(p, a, b));
                        if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
                    }
                    return inside ? -best : best;
                }
            }
        }

        static float Segment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = ab.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        // ------------------------------------------------------------------ a Hatsu with no icon of its own

        /// <summary>An icon for a type, for a Hatsu whose script doesn't draw one.</summary>
        public static List<Shape> ForType(NenType type) => Lua(type switch
        {
            NenType.Enhancer => FistIcon,
            NenType.Transmuter => BoltIcon,
            NenType.Emitter => BurstIcon,
            NenType.Conjurer => BladeIcon,
            NenType.Manipulator => StringsIcon,
            _ => EyeIcon,
        });

        /// <summary>Parses an icon written in Lua (for the built-in icons and tests).</summary>
        public static List<Shape> Lua(string table)
        {
            try { return Parse(new Script(CoreModules.None).DoString("return " + table)); }
            catch (InterpreterException) { return null; }
        }

        public const string FistIcon = "{ {'poly', 28,40, 72,40, 76,78, 24,78}, {'line', 36,40, 36,24, 10}, {'line', 48,40, 48,20, 10}, {'line', 60,40, 60,22, 10}, {'line', 70,44, 70,30, 9}, {'line', 30,58, 20,46, 10}, {'line', 34,52, 66,52, 2, color = 'cut'} }";
        public const string BoltIcon = "{ {'poly', 58,6, 24,54, 46,54, 38,94, 78,40, 54,40, 66,6} }";
        public const string BurstIcon = "{ {'circle', 50,50, 16}, {'ring', 50,50, 28, 5}, {'line', 50,4, 50,14, 6}, {'line', 50,86, 50,96, 6}, {'line', 4,50, 14,50, 6}, {'line', 86,50, 96,50, 6}, {'line', 18,18, 25,25, 6}, {'line', 82,82, 75,75, 6}, {'line', 82,18, 75,25, 6}, {'line', 18,82, 25,75, 6} }";
        public const string BladeIcon = "{ {'poly', 50,6, 60,20, 58,66, 42,66, 40,20}, {'line', 28,68, 72,68, 7}, {'line', 50,70, 50,88, 8}, {'circle', 50,92, 5} }";
        public const string StringsIcon = "{ {'circle', 50,22, 10}, {'line', 50,32, 20,84, 3}, {'line', 50,32, 50,88, 3}, {'line', 50,32, 80,84, 3}, {'circle', 20,86, 7}, {'circle', 50,90, 7}, {'circle', 80,86, 7} }";
        public const string EyeIcon = "{ {'poly', 6,50, 30,28, 70,28, 94,50, 70,72, 30,72}, {'circle', 50,50, 18, color = 'cut'}, {'circle', 50,50, 10} }";
    }
}
