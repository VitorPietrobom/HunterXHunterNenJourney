using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace HunterAwakening
{
    /// <summary>
    /// The Hatsu page explains an ability without showing code: each move (V, the techniques on 1 2 3, the passives)
    /// with its keys, cost and a plain description. The script's own words come first (hatsu.how, a technique's how,
    /// hatsu.how_passive); a script written before those existed is read instead: the comment right above the move,
    /// else what its function calls (strikes, shields, conjures...) put into a sentence.
    /// </summary>
    public static class HatsuExplain
    {
        public enum Kind { Main, Technique, Passive }

        public class Move
        {
            public Kind kind;
            /// <summary>"V", "1".."3", or "" for a passive.</summary>
            public string key;
            public string name;
            /// <summary>For a passive: when it happens ("When you land a hit").</summary>
            public string when;
            public string how;
            public float cost, cooldown, charge;
            /// <summary>Techniques open up with Hatsu mastery: the mastery this one needs.</summary>
            public float unlockMastery;
            /// <summary>Its icon's shapes, if it has one.</summary>
            public List<HatsuIcon.Shape> icon;
        }

        static readonly Dictionary<string, string> PassiveWhen = new Dictionary<string, string>
        {
            ["on_hit"] = "When you land a hit",
            ["on_hurt"] = "When you're hurt",
            ["on_kill"] = "When you defeat a foe",
            ["on_parry"] = "On a perfect parry",
            ["on_dodge"] = "On a perfect dodge",
            ["on_tick"] = "All the time",
            ["on_attack"] = "When you throw a punch",
            ["on_charge"] = "While you charge it",
        };

        public static List<Move> Moves(HatsuRuntime.Meta meta, string source)
        {
            var moves = new List<Move>();
            source = source ?? "";
            if (meta.hasActivate)
                moves.Add(new Move
                {
                    kind = Kind.Main, key = "V", name = meta.name, cost = meta.cost, cooldown = meta.cooldown, charge = meta.charge,
                    icon = meta.icon ?? (meta.type.HasValue ? HatsuIcon.ForType(meta.type.Value) : null),
                    how = Clean(meta.how) ?? Read(source, MainDefinition(source), out _) ?? Clean(meta.description),
                });
            if (meta.techniques != null)
                for (int i = 0; i < meta.techniques.Length; i++)
                {
                    var t = meta.techniques[i];
                    int at = TechniqueDefinition(source, t.name);
                    string how = Clean(t.how) ?? Read(source, at, out _);
                    if (how == null && i == 0) how = Sentence(CommentAbove(source, source.IndexOf("hatsu.techniques", System.StringComparison.Ordinal)));
                    moves.Add(new Move
                    {
                        kind = Kind.Technique, key = (i + 1).ToString(), name = t.name, cost = t.cost, cooldown = t.cooldown, charge = t.charge,
                        how = how, unlockMastery = HatsuRuntime.RequiredMastery(i + 1), icon = t.icon,
                    });
                }
            if (meta.passives != null)
                foreach (var hook in meta.passives)
                {
                    string how = null;
                    if (meta.passiveHow != null && meta.passiveHow.TryGetValue(hook, out var said)) how = Clean(said);
                    string read = Read(source, PassiveDefinition(source, hook), out string title);
                    how ??= read;
                    string when = PassiveWhen.TryGetValue(hook, out var w) ? w : hook;
                    moves.Add(new Move { kind = Kind.Passive, key = "", name = title ?? when, when = when, how = how });
                }
            foreach (var m in moves) m.how ??= "It works on its own terms: try it on the practice dummies to see.";
            return moves;
        }

        // ------------------------------------------------------------------ finding a move in the script

        static int MainDefinition(string s)
        {
            var m = Regex.Match(s, @"function\s+hatsu\.activate\b|hatsu\.activate\s*=\s*function\b");
            return m.Success ? m.Index : -1;
        }

        static int PassiveDefinition(string s, string hook)
        {
            var m = Regex.Match(s, $@"function\s+hatsu\.{hook}\b|hatsu\.{hook}\s*=\s*function\b|\b{hook}\s*=\s*function\b");
            return m.Success ? m.Index : -1;
        }

        static int TechniqueDefinition(string s, string name)
        {
            if (string.IsNullOrEmpty(name)) return -1;
            var m = Regex.Match(s, @"name\s*=\s*(['""])" + Regex.Escape(name) + @"\1");
            if (!m.Success) return -1;
            // The technique's own entry, up to the brace that closes it: its activate is either written inline or
            // names a function defined elsewhere ("activate = safe_haven"). Taking the first "function" after the
            // name used to read whatever came next in the script instead (often hatsu.on_charge's looks).
            int close = EntryEnd(s, m.Index);
            string entry = s.Substring(m.Index, close - m.Index);
            var named = Regex.Match(entry, @"\bactivate\s*=\s*([A-Za-z_][\w.]*)\s*(?:[,;\n]|$)");
            if (named.Success && named.Groups[1].Value != "function")
            {
                int at = FunctionNamed(s, named.Groups[1].Value);
                if (at >= 0) return at;
            }
            int inline = entry.IndexOf("function", System.StringComparison.Ordinal);
            return inline < 0 ? -1 : m.Index; // from the name, so the comment above the entry is found too
        }

        /// <summary>Where the table entry holding <paramref name="from"/> closes (its unmatched '}'), strings skipped.</summary>
        static int EntryEnd(string s, int from)
        {
            int depth = 0;
            for (int i = from; i < s.Length; i++)
            {
                int skip = WeaponSketch.SkipQuoted(s, i);
                if (skip >= 0) { i = skip - 1; continue; }
                if (s[i] == '{') depth++;
                else if (s[i] == '}' && depth-- == 0) return i;
            }
            return s.Length;
        }

        /// <summary>Where a function of that name is defined ("local function x", "function x", "x = function"), or -1.</summary>
        static int FunctionNamed(string s, string fn)
        {
            var m = Regex.Match(s, $@"(?:local\s+)?function\s+{Regex.Escape(fn)}\s*\(|(?:local\s+)?\b{Regex.Escape(fn)}\s*=\s*function\b");
            return m.Success ? m.Index : -1;
        }

        /// <summary>
        /// The comment just above the move, else a sentence from what its function does. A short banner comment
        /// ("PASSIVE: TEMPORAL EDGE") is the move's name, not its description: it comes back as <paramref name="title"/>.
        /// </summary>
        static string Read(string s, int at, out string title)
        {
            title = null;
            if (at < 0) return null;
            string comment = CommentAbove(s, at);
            if (comment != null && IsTitle(comment)) { title = TitleCase(comment.TrimEnd('.')); comment = null; }
            if (comment != null) return Sentence(comment);
            int fn = s.IndexOf("function", at, System.StringComparison.Ordinal);
            if (fn < 0) return null;
            string own = Body(s, fn);
            return FromCalls(WithHelpers(s, own), own);
        }

        static bool IsTitle(string text) => text.Split(' ').Length <= 4 && text.IndexOfAny(new[] { '.', ',', ':' }) < 0;

        static string TitleCase(string text) =>
            System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(text.ToLowerInvariant());

        static string Sentence(string text) => text == null ? null : Clean(text);

        /// <summary>The "-- ..." lines right above the line holding <paramref name="at"/>, joined ("Key 1:" and the like dropped).</summary>
        static string CommentAbove(string s, int at)
        {
            if (at < 0) return null;
            int lineStart = s.LastIndexOf('\n', System.Math.Max(0, at - 1)) + 1;
            var lines = new List<string>();
            int end = lineStart - 1, blanks = 0;
            while (end > 0)
            {
                int start = s.LastIndexOf('\n', end - 1) + 1;
                string line = s.Substring(start, end - start).Trim();
                end = start - 1;
                if (line.Length == 0)
                {
                    // One blank line between a banner and the function is fine; more means the comment isn't about it.
                    if (lines.Count > 0 || ++blanks > 1) break;
                    continue;
                }
                if (!line.StartsWith("--") || line.StartsWith("--[[")) break;
                string text = line.TrimStart('-').Trim();
                if (text.Trim('=', '-', '#', '*', '~', ' ').Length == 0) continue; // a ===== rule
                lines.Insert(0, text);
            }
            if (lines.Count == 0) return null;
            string joined = Regex.Replace(string.Join(" ", lines), @"^(Key \d+|Passive|Technique \d*|Main|V)\s*:\s*", "", RegexOptions.IgnoreCase).Trim();
            return joined.Length == 0 ? null : joined;
        }

        /// <summary>A function's body: from the function keyword to its matching end, strings and comments skipped.</summary>
        static string Body(string s, int fn)
        {
            int depth = 0;
            for (int i = fn; i < s.Length; i++)
            {
                int skip = WeaponSketch.SkipQuoted(s, i);
                if (skip >= 0) { i = skip - 1; continue; }
                if (!char.IsLetter(s[i]) || (i > 0 && (char.IsLetterOrDigit(s[i - 1]) || s[i - 1] == '_' || s[i - 1] == '.'))) continue;
                int j = i;
                while (j < s.Length && (char.IsLetterOrDigit(s[j]) || s[j] == '_')) j++;
                string word = s.Substring(i, j - i);
                if (word == "function" || word == "if" || word == "do" || word == "repeat") depth++;
                else if (word == "end" || word == "until")
                {
                    depth--;
                    if (depth == 0) return s.Substring(fn, j - fn);
                }
                i = j - 1;
            }
            return s.Substring(fn);
        }

        static readonly (string call, string phrase)[] Effects =
        {
            ("dash", "dashes you in"), ("blink", "blinks you a short way"), ("strike", "strikes a foe"),
            ("burst", "hits everyone in an area"), ("beam", "fires a beam of aura"), ("projectile", "fires aura shots"),
            ("launch", "throws foes into the air"), ("imbue", "charges your own punches with aura for a while"),
            ("shield", "raises a shield that soaks up damage"), ("buff", "powers you up for a few seconds"), ("heal", "heals you"),
            ("stagger", "staggers foes"), ("root", "holds foes in place"), ("freeze", "freezes foes in place"), ("slow", "slows foes"),
            ("pull", "drags foes"), ("push", "moves foes"), ("tether", "ties your aura to a foe"), ("weaken", "makes foes hit softer"),
            ("expose", "leaves foes open to your blows"), ("mark", "marks a foe"), ("dot", "hurts a foe over time"),
            ("zone", "leaves a field of aura on the ground"), ("unmark", "clears a foe's mark"),
        };

        /// <summary>
        /// The body plus the bodies of the script's own functions it calls (one level): a move written as
        /// "add_evidence(foe, 1)" does what add_evidence does.
        /// </summary>
        static string WithHelpers(string s, string body)
        {
            var sb = new StringBuilder(body);
            var seen = new HashSet<string>();
            foreach (Match call in Regex.Matches(body, @"(?<![\w.:])([A-Za-z_]\w*)\s*\("))
            {
                string fn = call.Groups[1].Value;
                if (fn == "function" || !seen.Add(fn)) continue;
                int at = FunctionNamed(s, fn);
                if (at < 0) continue;
                int start = s.IndexOf("function", at, System.StringComparison.Ordinal);
                if (start >= 0) sb.Append('\n').Append(Body(s, start));
            }
            return sb.ToString();
        }

        /// <param name="body">The move with its helpers, for what it does.</param>
        /// <param name="own">The move's own code, for its reach (a helper's range is often the HUD's, not the move's).</param>
        static string FromCalls(string body, string own)
        {
            var found = new List<string>();
            bool weapon = Regex.IsMatch(body, @"nen\.conjure\s*\(\s*\{[^}]*\bweapon\s*=");
            var shape = Regex.Match(body, @"nen\.conjure\s*\(\s*\{[^}]*\bshape\s*=\s*['""](\w+)['""]");
            if (Regex.IsMatch(body, @"nen\.conjure\b"))
                found.Add(weapon ? "conjures a weapon in your hand"
                    : shape.Success && shape.Groups[1].Value == "dome" ? "raises a dome of aura around you"
                    : shape.Success && shape.Groups[1].Value == "wall" ? "conjures a wall of aura"
                    : "conjures something solid out of aura");
            foreach (var (call, phrase) in Effects)
                if (Regex.IsMatch(body, $@"nen\.{call}\s*\(") && !found.Contains(phrase)) found.Add(phrase);
            // Only looks: say so plainly rather than inventing a fight effect.
            if (found.Count == 0 && Regex.IsMatch(body, @"nen\.hud\s*\("))
                found.Add("keeps its gauges on screen up to date");
            if (found.Count == 0 && Regex.IsMatch(body, @"nen\.(effect|flash|tint|sound|melody|callout|shake)\s*\("))
                found.Add("shows a flash of aura");
            if (found.Count == 0) return null;
            string on = Regex.IsMatch(body, @"nen\.marked\s*\(") ? " on foes you've marked" : "";
            if (found.Count > 5) found.RemoveRange(5, found.Count - 5);
            var near = Regex.Match(own, @"nen\.(?:nearest|enemies|ahead)\s*\(\s*(\d+(?:\.\d+)?)");
            var sb = new StringBuilder("It ");
            for (int i = 0; i < found.Count; i++)
            {
                if (i > 0) sb.Append(i == found.Count - 1 ? " and " : ", ");
                sb.Append(found[i]);
            }
            sb.Append(on);
            if (near.Success) sb.Append($", reaching foes within {near.Groups[1].Value} m");
            sb.Append('.');
            return sb.ToString();
        }

        static string Clean(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            text = text.Trim();
            if (text.Length > 0 && char.IsLower(text[0])) text = char.ToUpperInvariant(text[0]) + text.Substring(1);
            if (!text.EndsWith(".") && !text.EndsWith("!") && !text.EndsWith("?")) text += ".";
            return text;
        }
    }
}
