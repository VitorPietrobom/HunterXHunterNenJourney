using System.Collections.Generic;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Small helpers for reading Hatsu scripts and checking a weapon's own-design outline. A weapon's look is set by
    /// the interview (Kite's, or the player's own AI from a description or a drawing) and lives in the script: there is
    /// no in-game blade editor.
    /// </summary>
    public static class WeaponSketch
    {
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
    }
}
