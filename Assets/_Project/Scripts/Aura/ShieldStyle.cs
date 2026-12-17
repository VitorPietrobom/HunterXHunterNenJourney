using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace HunterAwakening
{
    /// <summary>
    /// The look of a Hatsu's shield in its code: reads and writes the style table of its nen.shield(amount, seconds,
    /// { look, size, color, glow, opacity }) calls, keeping anything else the table holds (its own profile, outline or
    /// parts, a pulse, a spin) as it was.
    /// </summary>
    public static class ShieldStyle
    {
        public sealed class Style
        {
            public string look = "bubble";
            public float size = 1f, glow = 0.6f;
            /// <summary>Below zero: the look's own default.</summary>
            public float opacity = -1f;
            /// <summary>"#rrggbb", or null for the aura's colour.</summary>
            public string color;

            public Style Copy() => (Style)MemberwiseClone();
        }

        static readonly string[] Keys = { "look", "size", "color", "glow", "opacity" };
        const string Call = "nen.shield";

        /// <summary>Each nen.shield( ... ) call: the index of its '(' and of its ')'.</summary>
        public static List<(int open, int close)> Calls(string s)
        {
            var found = new List<(int, int)>();
            if (string.IsNullOrEmpty(s)) return found;
            for (int i = 0; i < s.Length; i++)
            {
                int skip = WeaponSketch.SkipQuoted(s, i);
                if (skip >= 0) { i = skip - 1; continue; }
                if (string.CompareOrdinal(s, i, Call, 0, Call.Length) != 0) continue;
                if (i > 0 && (char.IsLetterOrDigit(s[i - 1]) || s[i - 1] == '_' || s[i - 1] == '.')) continue;
                int j = i + Call.Length;
                while (j < s.Length && (s[j] == ' ' || s[j] == '\t')) j++;
                if (j >= s.Length || s[j] != '(') continue;
                int close = Close(s, j);
                if (close < 0) continue;
                found.Add((j, close));
                i = close;
            }
            return found;
        }

        /// <summary>The index of the bracket that closes the one at open, or -1.</summary>
        static int Close(string s, int open)
        {
            int depth = 0;
            for (int i = open; i < s.Length; i++)
            {
                int skip = WeaponSketch.SkipQuoted(s, i);
                if (skip >= 0) { i = skip - 1; continue; }
                char c = s[i];
                if (c == '(' || c == '{' || c == '[') depth++;
                else if ((c == ')' || c == '}' || c == ']') && --depth == 0) return i;
            }
            return -1;
        }

        /// <summary>The top-level comma-separated pieces between from and to (trimmed spans).</summary>
        static List<(int start, int end)> Split(string s, int from, int to)
        {
            var parts = new List<(int, int)>();
            int depth = 0, start = from;
            for (int i = from; i < to; i++)
            {
                int skip = WeaponSketch.SkipQuoted(s, i);
                if (skip >= 0) { i = skip - 1; continue; }
                char c = s[i];
                if (c == '(' || c == '{' || c == '[') depth++;
                else if (c == ')' || c == '}' || c == ']') depth--;
                else if ((c == ',' || c == ';') && depth == 0) { parts.Add(Trim(s, start, i)); start = i + 1; }
            }
            var last = Trim(s, start, to);
            if (last.Item2 > last.Item1 || parts.Count > 0) parts.Add(last);
            return parts;
        }

        static (int, int) Trim(string s, int a, int b)
        {
            while (a < b && char.IsWhiteSpace(s[a])) a++;
            while (b > a && char.IsWhiteSpace(s[b - 1])) b--;
            return (a, b);
        }

        /// <summary>A table field's key, if it is `key = value` (not [key] or a list item).</summary>
        static string KeyOf(string field, out string value)
        {
            value = null;
            int eq = field.IndexOf('=');
            if (eq <= 0 || (eq + 1 < field.Length && field[eq + 1] == '=')) return null;
            string key = field.Substring(0, eq).Trim();
            foreach (char c in key) if (!char.IsLetterOrDigit(c) && c != '_') return null;
            value = field.Substring(eq + 1).Trim();
            return key;
        }

        static string Unquote(string v) => v.Length >= 2 && (v[0] == '\'' || v[0] == '"') ? v.Substring(1, v.Length - 2) : v;

        /// <summary>The style the first shield in the script has (the defaults where it says nothing).</summary>
        public static Style Read(string source)
        {
            var style = new Style();
            var calls = Calls(source);
            if (calls.Count == 0) return style;
            var args = Split(source, calls[0].open + 1, calls[0].close);
            if (args.Count < 3 || source[args[2].start] != '{') return style;
            var table = args[2];
            foreach (var f in Split(source, table.start + 1, table.end - 1))
            {
                string key = KeyOf(source.Substring(f.start, f.end - f.start), out string value);
                switch (key)
                {
                    case "look": style.look = Unquote(value).Trim().ToLowerInvariant(); break;
                    case "color": style.color = value.StartsWith("{") ? null : Unquote(value).Trim(); break;
                    case "size": style.size = Number(value, style.size); break;
                    case "glow": style.glow = Number(value, style.glow); break;
                    case "opacity": style.opacity = Number(value, style.opacity); break;
                }
            }
            if (System.Array.IndexOf(HatsuRuntime.ShieldLooks, style.look) < 0) style.look = "bubble";
            return style;
        }

        static float Number(string v, float fallback) =>
            float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) ? f : fallback;

        static string Num(float f) => f.ToString("0.##", CultureInfo.InvariantCulture);

        /// <summary>The style's own fields, as Lua.</summary>
        public static string Fields(Style st)
        {
            var sb = new StringBuilder();
            sb.Append("look = '").Append(st.look).Append('\'');
            if (System.Math.Abs(st.size - 1f) > 0.001f) sb.Append(", size = ").Append(Num(st.size));
            if (!string.IsNullOrEmpty(st.color)) sb.Append(", color = '").Append(st.color.Replace("'", "")).Append('\'');
            sb.Append(", glow = ").Append(Num(st.glow));
            if (st.opacity >= 0f) sb.Append(", opacity = ").Append(Num(st.opacity));
            return sb.ToString();
        }

        /// <summary>Every shield in the script gets this style; anything else in its table stays.</summary>
        public static string Apply(string source, Style st)
        {
            var calls = Calls(source);
            var sb = new StringBuilder(source);
            // Back to front, so earlier positions stay put.
            for (int c = calls.Count - 1; c >= 0; c--)
            {
                var (open, close) = calls[c];
                var args = Split(source, open + 1, close);
                string fields = Fields(st);
                if (args.Count >= 3 && source[args[2].start] == '{')
                {
                    var table = args[2];
                    var kept = new List<string>();
                    foreach (var f in Split(source, table.start + 1, table.end - 1))
                    {
                        string field = source.Substring(f.start, f.end - f.start);
                        if (field.Length == 0) continue;
                        string key = KeyOf(field, out _);
                        if (key == null || System.Array.IndexOf(Keys, key) < 0) kept.Add(field);
                    }
                    string inner = fields + (kept.Count > 0 ? ", " + string.Join(", ", kept) : "");
                    sb.Remove(table.start, table.end - table.start).Insert(table.start, "{ " + inner + " }");
                }
                else if (args.Count >= 3)
                {
                    // A style held in a variable: leave it to the code.
                    continue;
                }
                else
                {
                    string before = args.Count == 0 || args[0].end == args[0].start ? "30, 6"
                        : args.Count == 1 ? source.Substring(args[0].start, args[0].end - args[0].start) + ", 6"
                        : source.Substring(args[0].start, args[1].end - args[0].start);
                    sb.Remove(open + 1, close - open - 1).Insert(open + 1, before + ", { " + fields + " }");
                }
            }
            return sb.ToString();
        }
    }
}
