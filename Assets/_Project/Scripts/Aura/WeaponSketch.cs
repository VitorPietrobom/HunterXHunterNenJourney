using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// The code side of drawing your own weapon: finds the weapons a Hatsu script conjures (weapon = ... in its Lua),
    /// reads a drawn blade outline back out, turns a mouse stroke into a clean outline, and writes a new outline and
    /// handle into the script, keeping everything else in the weapon (its parts, thickness, size) as it was.
    /// Outline points are { along, across } in metres: along = out from the guard, across + = the cutting edge.
    /// </summary>
    public static class WeaponSketch
    {
        /// <summary>The handles a drawn blade can sit on.</summary>
        public static readonly string[] Handles = { "sword", "katana", "dagger", "greatsword", "rapier", "spear", "axe", "hammer", "staff" };

        /// <summary>Where a weapon's value sits in the script (a table, a kind's name, or a variable holding the table).</summary>
        public readonly struct Span
        {
            public readonly int start, end;
            public Span(int start, int end) { this.start = start; this.end = end; }
            public int Length => end - start;
        }

        // ------------------------------------------------------------------ a little Lua lexing

        /// <summary>If a string or comment starts at i, the index just past it; otherwise -1.</summary>
        internal static int SkipQuoted(string s, int i)
        {
            char c = s[i];
            if (c == '-' && i + 1 < s.Length && s[i + 1] == '-')
            {
                if (i + 3 < s.Length && s[i + 2] == '[' && s[i + 3] == '[')
                {
                    int close = s.IndexOf("]]", i + 4, System.StringComparison.Ordinal);
                    return close < 0 ? s.Length : close + 2;
                }
                int nl = s.IndexOf('\n', i);
                return nl < 0 ? s.Length : nl;
            }
            if (c == '[' && i + 1 < s.Length && s[i + 1] == '[')
            {
                int close = s.IndexOf("]]", i + 2, System.StringComparison.Ordinal);
                return close < 0 ? s.Length : close + 2;
            }
            if (c == '"' || c == '\'')
            {
                for (int j = i + 1; j < s.Length; j++)
                {
                    if (s[j] == '\\') { j++; continue; }
                    if (s[j] == c || s[j] == '\n') return j + 1;
                }
                return s.Length;
            }
            return -1;
        }

        /// <summary>The index just past the brace that closes the one at open.</summary>
        static int MatchBrace(string s, int open)
        {
            int depth = 0;
            for (int i = open; i < s.Length; i++)
            {
                int skip = SkipQuoted(s, i);
                if (skip >= 0) { i = skip - 1; continue; }
                if (s[i] == '{') depth++;
                else if (s[i] == '}' && --depth == 0) return i + 1;
            }
            return s.Length;
        }

        static bool IsWord(char c) => char.IsLetterOrDigit(c) || c == '_';

        /// <summary>The end of a value starting at i: a table, a string, or a name / number.</summary>
        static int ValueEnd(string s, int i)
        {
            if (i >= s.Length) return i;
            if (s[i] == '{') return MatchBrace(s, i);
            int skip = SkipQuoted(s, i);
            if (skip >= 0) return skip;
            int j = i;
            while (j < s.Length && (IsWord(s[j]) || s[j] == '.' || s[j] == '-')) j++;
            return j;
        }

        /// <summary>Each `key = value` assignment of the given key outside strings and comments: the value's span.</summary>
        static List<Span> Assignments(string s, string key, int from = 0, int to = -1)
        {
            if (to < 0) to = s.Length;
            var found = new List<Span>();
            for (int i = from; i < to; i++)
            {
                int skip = SkipQuoted(s, i);
                if (skip >= 0) { i = skip - 1; continue; }
                if (string.CompareOrdinal(s, i, key, 0, key.Length) != 0) continue;
                if (i > 0 && (IsWord(s[i - 1]) || s[i - 1] == '.')) continue;
                int j = i + key.Length;
                if (j < s.Length && IsWord(s[j])) continue;
                while (j < s.Length && (s[j] == ' ' || s[j] == '\t')) j++;
                if (j >= s.Length || s[j] != '=' || (j + 1 < s.Length && s[j + 1] == '=')) continue;
                j++;
                while (j < s.Length && char.IsWhiteSpace(s[j])) j++;
                found.Add(new Span(j, ValueEnd(s, j)));
                i = j - 1;
            }
            return found;
        }

        /// <summary>If the value is a bare name, the table it was given (local name = { ... }); otherwise the value itself.</summary>
        static Span Resolve(string s, Span value)
        {
            string text = s.Substring(value.start, value.Length);
            if (!Regex.IsMatch(text, @"^[A-Za-z_]\w*$")) return value;
            foreach (var def in Assignments(s, text))
                if (def.start < s.Length && s[def.start] == '{') return def;
            return value;
        }

        /// <summary>The weapons this script conjures, in order (the tables themselves where a variable holds one).</summary>
        public static List<Span> FindWeapons(string source)
        {
            var spans = new List<Span>();
            if (string.IsNullOrEmpty(source)) return spans;
            foreach (var v in Assignments(source, "weapon"))
            {
                if (v.Length == 0) continue;
                spans.Add(Resolve(source, v));
            }
            return spans;
        }

        /// <summary>A table's fields at its top level: (key or null for a list entry, the value's text).</summary>
        static List<(string key, string value)> Fields(string table)
        {
            var fields = new List<(string, string)>();
            if (table.Length < 2 || table[0] != '{') return fields;
            int depth = 0, start = 1;
            for (int i = 1; i < table.Length - 1; i++)
            {
                int skip = SkipQuoted(table, i);
                if (skip >= 0) { i = skip - 1; continue; }
                char c = table[i];
                if (c == '{' || c == '(' || c == '[') depth++;
                else if (c == '}' || c == ')' || c == ']') depth--;
                else if ((c == ',' || c == ';') && depth == 0)
                {
                    Add(table.Substring(start, i - start));
                    start = i + 1;
                }
            }
            Add(table.Substring(start, table.Length - 1 - start));
            return fields;

            void Add(string entry)
            {
                string trimmed = entry.Trim();
                if (trimmed.Length == 0) return;
                var m = Regex.Match(trimmed, @"^([A-Za-z_]\w*)\s*=(?!=)\s*(.*)$", RegexOptions.Singleline);
                fields.Add(m.Success ? (m.Groups[1].Value, m.Groups[2].Value.Trim()) : (null, trimmed));
            }
        }

        static string Unquote(string v)
        {
            v = v.Trim();
            return v.Length >= 2 && (v[0] == '\'' || v[0] == '"') && v[v.Length - 1] == v[0] ? v.Substring(1, v.Length - 2) : null;
        }

        /// <summary>The handle the weapon is held by: its handle, or the kind it's built as ('sword' if it names none).</summary>
        public static string ReadHandle(string source, Span weapon)
        {
            string text = source.Substring(weapon.start, weapon.Length);
            string kind = Unquote(text);
            if (kind != null) return kind.Trim().ToLowerInvariant();
            string handle = null, named = null;
            foreach (var (key, value) in Fields(text))
            {
                if (key == "handle") handle = Unquote(value);
                else if (key == "kind") named = Unquote(value);
            }
            return (handle ?? named ?? "sword").Trim().ToLowerInvariant();
        }

        /// <summary>The weapon's own outline, if it has one written as numbers (directly or in a variable).</summary>
        public static List<Vector2> ReadOutline(string source, Span weapon)
        {
            string text = source.Substring(weapon.start, weapon.Length);
            if (!text.StartsWith("{")) return null;
            foreach (var (key, value) in Fields(text))
            {
                if (key != "outline") continue;
                string pts = value;
                if (Regex.IsMatch(value, @"^[A-Za-z_]\w*$"))
                    foreach (var def in Assignments(source, value))
                        if (def.start < source.Length && source[def.start] == '{') { pts = source.Substring(def.start, def.Length); break; }
                if (!pts.StartsWith("{")) return null;
                var list = new List<Vector2>();
                foreach (Match m in Regex.Matches(pts, @"\{\s*(-?\d*\.?\d+)\s*,\s*(-?\d*\.?\d+)\s*\}"))
                    list.Add(new Vector2(float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture),
                        float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)));
                return list.Count >= 3 ? list : null;
            }
            return null;
        }

        /// <summary>An outline as Lua: { {along, across}, ... }, six points to a line.</summary>
        public static string OutlineLua(IList<Vector2> outline, string indent)
        {
            var sb = new StringBuilder("{");
            for (int i = 0; i < outline.Count; i++)
            {
                if (i % 6 == 0) sb.Append('\n').Append(indent).Append("  ");
                else sb.Append(' ');
                sb.Append('{').Append(outline[i].x.ToString("0.###", CultureInfo.InvariantCulture)).Append(", ")
                  .Append(outline[i].y.ToString("0.###", CultureInfo.InvariantCulture)).Append('}');
                if (i < outline.Count - 1) sb.Append(',');
            }
            return sb.Append('\n').Append(indent).Append('}').ToString();
        }

        static string IndentAt(string s, int at)
        {
            int line = s.LastIndexOf('\n', Mathf.Max(0, at - 1)) + 1;
            int j = line;
            while (j < s.Length && (s[j] == ' ' || s[j] == '\t')) j++;
            return s.Substring(line, j - line);
        }

        /// <summary>
        /// The script with this weapon re-drawn: its blade is the outline, held by the handle. Its other fields (parts,
        /// thickness, length...) stay; a 'kind' or 'blade' it named is replaced by the drawing.
        /// </summary>
        public static string Apply(string source, Span weapon, string handle, IList<Vector2> outline)
        {
            string text = source.Substring(weapon.start, weapon.Length);
            string indent = IndentAt(source, weapon.start);
            string inner = indent + "  ";
            var kept = new List<string>();
            if (text.StartsWith("{"))
            {
                foreach (var (key, value) in Fields(text))
                {
                    if (key == "handle" || key == "kind" || key == "blade" || key == "head" || key == "outline") continue;
                    kept.Add(key == null ? value : $"{key} = {value}");
                }
            }
            var sb = new StringBuilder("{\n");
            sb.Append(inner).Append("handle = '").Append(handle).Append("',\n");
            sb.Append(inner).Append("outline = ").Append(OutlineLua(outline, inner)).Append(",\n");
            foreach (var field in kept) sb.Append(inner).Append(field).Append(",\n");
            sb.Append(indent).Append('}');
            return source.Substring(0, weapon.start) + sb + source.Substring(weapon.end);
        }

        // ------------------------------------------------------------------ from a stroke to an outline

        /// <summary>
        /// A drawn stroke as a blade outline. Mirrored: the stroke is one edge, drawn out from the guard, and the other
        /// side is its mirror (a symmetric blade). Otherwise the stroke goes round the whole shape and is closed.
        /// Null (with the reason) if it is too small or crosses itself.
        /// </summary>
        public static List<Vector2> ToOutline(IList<Vector2> stroke, bool mirrored, out string problem)
        {
            problem = null;
            if (stroke == null || stroke.Count < 3) { problem = "Draw a bigger shape."; return null; }
            var pts = new List<Vector2>(stroke);
            List<Vector2> outline;
            if (mirrored)
            {
                for (int i = 0; i < pts.Count; i++) pts[i] = new Vector2(Mathf.Max(0f, pts[i].x), Mathf.Abs(pts[i].y));
                if (pts[0].x > pts[pts.Count - 1].x) pts.Reverse();
                // From the guard: a stroke that starts a little above it is pulled down to meet it.
                if (pts[0].x > 0.005f) pts.Insert(0, new Vector2(0f, pts[0].y));
                var half = Simplify(pts, 30, false);
                outline = new List<Vector2>(half);
                for (int i = half.Count - 1; i >= 0; i--)
                {
                    var p = new Vector2(half[i].x, -half[i].y);
                    // A point on the centre line is shared, not doubled.
                    if (half[i].y < 0.004f && (i == half.Count - 1 || i == 0)) continue;
                    outline.Add(p);
                }
            }
            else outline = Simplify(pts, 64, true);

            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            foreach (var p in outline)
            {
                minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
            }
            if (outline.Count < 3 || maxX - minX < 0.05f || maxY - minY < 0.01f) { problem = "Draw a bigger shape."; return null; }
            if (CrossesItself(outline) || HatsuConstruct.Triangulate(outline) == null)
            {
                problem = mirrored
                    ? "That edge crosses itself or the middle line: draw it again, out from the guard to the tip, without looping back."
                    : "That shape crosses itself: draw it again, going round the outline once.";
                return null;
            }
            return outline;
        }

        /// <summary>Whether any two edges of the closed outline that don't share a corner cross.</summary>
        public static bool CrossesItself(IList<Vector2> pts)
        {
            int n = pts.Count;
            for (int i = 0; i < n; i++)
                for (int j = i + 2; j < n; j++)
                {
                    if (i == 0 && j == n - 1) continue; // neighbours through the closing edge
                    if (Cross(pts[i], pts[(i + 1) % n], pts[j], pts[(j + 1) % n])) return true;
                }
            return false;
        }

        static bool Cross(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            float Side(Vector2 p, Vector2 q, Vector2 r) => (q.x - p.x) * (r.y - p.y) - (q.y - p.y) * (r.x - p.x);
            float d1 = Side(c, d, a), d2 = Side(c, d, b), d3 = Side(a, b, c), d4 = Side(a, b, d);
            return ((d1 > 0f && d2 < 0f) || (d1 < 0f && d2 > 0f)) && ((d3 > 0f && d4 < 0f) || (d3 < 0f && d4 > 0f));
        }

        /// <summary>Ramer–Douglas–Peucker: as few points as keep the shape, at most max (loosening until it fits).</summary>
        public static List<Vector2> Simplify(IList<Vector2> pts, int max, bool closed)
        {
            var clean = new List<Vector2>();
            foreach (var p in pts)
                if (clean.Count == 0 || (p - clean[clean.Count - 1]).sqrMagnitude > 1e-6f) clean.Add(p);
            if (closed && clean.Count > 2 && (clean[0] - clean[clean.Count - 1]).sqrMagnitude < 0.0004f) clean.RemoveAt(clean.Count - 1);
            for (float eps = 0.004f; ; eps *= 1.4f)
            {
                var keep = new bool[clean.Count];
                keep[0] = keep[clean.Count - 1] = true;
                Reduce(clean, 0, clean.Count - 1, eps, keep);
                var result = new List<Vector2>();
                for (int i = 0; i < clean.Count; i++) if (keep[i]) result.Add(clean[i]);
                if (result.Count <= max || eps > 1f) return result;
            }
        }

        static void Reduce(List<Vector2> pts, int a, int b, float eps, bool[] keep)
        {
            if (b <= a + 1) return;
            float worst = 0f;
            int at = -1;
            Vector2 d = pts[b] - pts[a];
            float len = d.magnitude;
            for (int i = a + 1; i < b; i++)
            {
                float dist = len < 1e-5f ? (pts[i] - pts[a]).magnitude
                    : Mathf.Abs(d.x * (pts[a].y - pts[i].y) - d.y * (pts[a].x - pts[i].x)) / len;
                if (dist > worst) { worst = dist; at = i; }
            }
            if (worst <= eps) return;
            keep[at] = true;
            Reduce(pts, a, at, eps, keep);
            Reduce(pts, at, b, eps, keep);
        }
    }
}
