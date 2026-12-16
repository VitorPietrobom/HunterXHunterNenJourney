using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// The interview and the offline Hatsu author. Each answer leans toward Nen types (after the personality chart in
    /// Hunter x Hunter: Enhancers simple and determined, Transmuters whimsical, Emitters quick-tempered, Conjurers
    /// high-strung and careful, Manipulators logical, Specialists individualists) and toward traits that shape the
    /// ability: one target or many, a vow, how it feels. From that it writes a real Lua script — commented, so the
    /// player can read and change it — in the format HatsuRuntime runs.
    /// </summary>
    public static class HatsuLibrary
    {
        public readonly struct Answer
        {
            public readonly string text;
            public readonly NenType type;
            public readonly int weight;
            public readonly string trait;

            public Answer(string text, NenType type, int weight = 2, string trait = null)
            {
                this.text = text;
                this.type = type;
                this.weight = weight;
                this.trait = trait;
            }
        }

        public readonly struct Question
        {
            public readonly string text;
            public readonly Answer[] answers;

            public Question(string text, params Answer[] answers)
            {
                this.text = text;
                this.answers = answers;
            }
        }

        public static readonly Question[] Interview =
        {
            new Question("Someone insults a friend of yours, right in front of you. What do you do?",
                new Answer("Hit him. Right now.", NenType.Enhancer),
                new Answer("Laugh it off — then make him regret it in a way he'll never see coming.", NenType.Manipulator),
                new Answer("Out-talk him until he's the joke.", NenType.Transmuter),
                new Answer("Lose my temper and say something I'll regret.", NenType.Emitter)),
            new Question("A friend tells you a secret that could hurt someone else. What do you do?",
                new Answer("Say so, straight out. I'm no good at hiding things.", NenType.Enhancer),
                new Answer("Keep it, and quietly steer things so nobody gets hurt.", NenType.Manipulator),
                new Answer("Depends on the secret. And on what's in it for me.", NenType.Transmuter),
                new Answer("Think it over for days before I decide anything.", NenType.Conjurer)),
            new Question("Choose something to carry with you forever.",
                new Answer("Nothing. My hands are enough.", NenType.Enhancer),
                new Answer("A notebook full of careful plans.", NenType.Conjurer),
                new Answer("A pack of gum.", NenType.Transmuter),
                new Answer("A chessboard.", NenType.Manipulator),
                new Answer("Something nobody else in the world has.", NenType.Specialist, 2)),
            new Question("Your plan just fell apart. Now what?",
                new Answer("Push harder. It'll work if I want it enough.", NenType.Enhancer),
                new Answer("Improvise — this is the fun part.", NenType.Transmuter),
                new Answer("I already had a backup plan.", NenType.Manipulator),
                new Answer("Fall back and rebuild it properly.", NenType.Conjurer)),
            new Question("How would your friends describe you?",
                new Answer("Honest and stubborn.", NenType.Enhancer),
                new Answer("Unpredictable. A bit of a liar.", NenType.Transmuter),
                new Answer("Quick to anger, quick to forgive.", NenType.Emitter),
                new Answer("Not like anyone else they know.", NenType.Specialist, 3)),
            new Question("You're at a crowded festival. Where are you?",
                new Answer("In the middle of it, the loudest one there.", NenType.Emitter, 2, "group"),
                new Answer("At the edge, watching. I notice everything.", NenType.Conjurer, 2, "single"),
                new Answer("Working the room. In an hour I know who's who.", NenType.Manipulator, 2, "group"),
                new Answer("Talking all night with the one strange person nobody else noticed.", NenType.Specialist, 1, "single")),
            new Question("What would you give up for power?",
                new Answer("Nothing. Power on my terms, or not at all.", NenType.Enhancer, 1, "vow_none"),
                new Answer("My safety — I'd only use it when I'm already hurt.", NenType.Specialist, 1, "vow_wounded"),
                new Answer("Time — I'd wait as long as it takes.", NenType.Conjurer, 1, "vow_time"),
                new Answer("Freedom — I'd only ever use it one on one.", NenType.Manipulator, 1, "vow_duel")),
            new Question("Last one. What do you want most?",
                new Answer("To get stronger. That's all.", NenType.Enhancer, 2, "blow"),
                new Answer("To be free. Nobody holding me back, ever.", NenType.Emitter, 2, "storm"),
                new Answer("To protect what's mine, whatever it costs.", NenType.Conjurer, 2, "bind"),
                new Answer("To never be bored.", NenType.Transmuter, 2, "strange")),
        };

        public static Color TypeColor(NenType type) => type switch
        {
            NenType.Enhancer => new Color(1f, 0.55f, 0.15f),
            NenType.Transmuter => new Color(0.75f, 0.35f, 1f),
            NenType.Emitter => new Color(1f, 0.3f, 0.3f),
            NenType.Conjurer => new Color(0.35f, 0.6f, 1f),
            NenType.Manipulator => new Color(0.35f, 0.95f, 0.55f),
            _ => new Color(1f, 0.85f, 0.35f),
        };

        public static string Divination(NenType type) => type switch
        {
            NenType.Enhancer => "The water rose and spilled over the rim.",
            NenType.Transmuter => "The water's taste changed — sweet, of all things.",
            NenType.Emitter => "The water changed colour.",
            NenType.Conjurer => "Tiny crystals appeared in the water.",
            NenType.Manipulator => "The leaf began to move on its own.",
            _ => "Something happened that none of the other types would cause.",
        };

        /// <summary>Picks the type from the answers (Specialists are rare: they need a clear lead).</summary>
        public static NenType ScoreType(IList<int> picks, out HashSet<string> traits)
        {
            var score = new Dictionary<NenType, int>();
            traits = new HashSet<string>();
            for (int q = 0; q < Interview.Length && q < picks.Count; q++)
            {
                var a = Interview[q].answers[Mathf.Clamp(picks[q], 0, Interview[q].answers.Length - 1)];
                score[a.type] = (score.TryGetValue(a.type, out int s) ? s : 0) + a.weight;
                if (a.trait != null) traits.Add(a.trait);
            }
            // Ties go to the type of the latest answer among them, not to whichever type was counted first.
            NenType best = NenType.Enhancer;
            int bestScore = -1;
            for (int q = Mathf.Min(Interview.Length, picks.Count) - 1; q >= 0; q--)
            {
                var type = Interview[q].answers[Mathf.Clamp(picks[q], 0, Interview[q].answers.Length - 1)].type;
                int value = type == NenType.Specialist ? score[type] - 2 : score[type];
                if (value > bestScore)
                {
                    best = type;
                    bestScore = value;
                }
            }
            return best;
        }

        static readonly Dictionary<NenType, (string[] first, string[] second)> Names = new Dictionary<NenType, (string[], string[])>
        {
            [NenType.Enhancer] = (new[] { "Iron", "Wild", "Lion's", "Crimson", "Mountain" }, new[] { "Fang", "Hammer", "Fist", "Roar", "Breaker" }),
            [NenType.Transmuter] = (new[] { "Static", "Velvet", "Thunder", "Rubber", "Mirage" }, new[] { "Thread", "Spark", "Ribbon", "Bind", "Coil" }),
            [NenType.Emitter] = (new[] { "Comet", "Scatter", "Falling", "Hail", "Burning" }, new[] { "Barrage", "Shot", "Rain", "Lance", "Volley" }),
            [NenType.Conjurer] = (new[] { "Binding", "Silver", "Phantom", "Judgement", "Iron" }, new[] { "Chain", "Cage", "Blade", "Shackle", "Lock" }),
            [NenType.Manipulator] = (new[] { "Puppet", "Marionette", "Tide", "Gravity", "Shepherd's" }, new[] { "Strings", "Pull", "Command", "Well", "Call" }),
            [NenType.Specialist] = (new[] { "Borrowed", "Fated", "Hollow", "Mirror", "Last" }, new[] { "Hour", "Dice", "Echo", "Crown", "Promise" }),
        };

        /// <summary>Writes the Hatsu: a name, a description, a vow and its Lua source.</summary>
        public static void Author(HunterProfile hunter, IList<int> picks)
        {
            var type = ScoreType(picks, out var traits);
            int seed = hunter.name.GetHashCode() ^ string.Join(",", picks).GetHashCode();
            var rng = new System.Random(seed);
            var (first, second) = Names[type];
            string name = $"{first[rng.Next(first.Length)]} {second[rng.Next(second.Length)]}";

            string vowKind = traits.Contains("vow_wounded") ? "wounded" : traits.Contains("vow_time") ? "time"
                           : traits.Contains("vow_duel") ? "duel" : "none";
            string vow = vowKind switch
            {
                "wounded" => "Only when I'm already hurt (below half health).",
                "time" => "I gather it slowly — a long charge, for a heavier blow.",
                "duel" => "Never against a crowd: with two or more foes close, it fails.",
                _ => "",
            };

            string body;
            string description;
            float cost, cooldown, charge;
            switch (type)
            {
                case NenType.Enhancer when traits.Contains("storm") || traits.Contains("group"):
                    (body, description, cost, cooldown, charge) = (EnhancerFlurry, "A flurry of reinforced blows on everyone in front of you.", 45, 5, 0.8f);
                    break;
                case NenType.Enhancer:
                    (body, description, cost, cooldown, charge) = (EnhancerBlow, "Gather everything into one fist, close the distance and strike — the shockwave hits anyone nearby.", 45, 4, 1.4f);
                    break;
                case NenType.Transmuter when traits.Contains("group") || traits.Contains("storm"):
                    (body, description, cost, cooldown, charge) = (TransmuterChain, "Your aura turns to lightning that leaps from foe to foe, stunning each one.", 40, 5, 0.6f);
                    break;
                case NenType.Transmuter:
                    (body, description, cost, cooldown, charge) = (TransmuterTether, "Aura with the properties of rubber: stick it to a foe, then yank them in for a hit, again and again.", 40, 5, 0f);
                    break;
                case NenType.Emitter:
                    (body, description, cost, cooldown, charge) = (EmitterVolley, "Release a fan of aura blasts — the longer you hold, the more you fire.", 40, 4, 1.2f);
                    break;
                case NenType.Conjurer when traits.Contains("storm") || traits.Contains("group"):
                    (body, description, cost, cooldown, charge) = (ConjurerBlades, "Conjure a ring of blades that cut everyone around you, twice.", 45, 6, 0.6f);
                    break;
                case NenType.Conjurer:
                    (body, description, cost, cooldown, charge) = (ConjurerChain, "A conjured chain shackles one foe in place while you strike it, link by link.", 45, 7, 0f);
                    break;
                case NenType.Manipulator:
                    (body, description, cost, cooldown, charge) = (ManipulatorPull, "Invisible strings drag every nearby foe to one point in front of you — then the knot bursts.", 45, 7, 0.5f);
                    break;
                default:
                    (body, description, cost, cooldown, charge) = (SpecialistHour, "Borrow a few seconds from fate: faster, harder, tougher, and healed — but only for a moment.", 50, 14, 0f);
                    break;
            }
            if (vowKind == "time") charge += 1f;

            var sb = new StringBuilder();
            sb.AppendLine($"-- {name} — {hunter.name}'s Hatsu ({type})");
            sb.AppendLine($"-- {description}");
            sb.AppendLine("-- This is real code: change anything. Everything the Hatsu can do goes through the nen table");
            sb.AppendLine("-- (see the reference on the Hatsu page). power is how much you charged it, 0.25 to 1.");
            sb.AppendLine();
            sb.AppendLine("hatsu = {");
            sb.AppendLine($"  name = \"{name}\",");
            sb.AppendLine($"  type = \"{type}\",");
            sb.AppendLine($"  description = \"{description}\",");
            // Invariant numbers: Lua needs "1.4", whatever the player's locale writes.
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            sb.AppendLine($"  cost = {cost.ToString("0", inv)},        -- aura spent each use (more aura = more power per use)");
            sb.AppendLine($"  cooldown = {cooldown.ToString("0.#", inv)},     -- seconds before you can use it again");
            sb.AppendLine($"  charge = {charge.ToString("0.0", inv)},     -- seconds of holding V for full power (0 = instant)");
            sb.AppendLine($"  vow = \"{vow}\",");
            sb.AppendLine("}");
            sb.AppendLine();
            sb.AppendLine(VowCheck(vowKind));
            sb.Append(body);
            sb.Append(Extras(type));

            hunter.nenType = type;
            hunter.hatsuName = name;
            hunter.hatsuDescription = description + (vow.Length > 0 ? $" Vow: {vow}" : "");
            hunter.hatsuVow = vow;
            hunter.hatsuSource = hunter.generatedSource = sb.ToString();
        }

        /// <summary>The second move (key 1) and the passive each Nen type's generated Hatsu gets, as Lua.</summary>
        static string Extras(NenType type) => type switch
        {
            NenType.Enhancer =>
@"
-- Key 1: harden the body for a moment.
hatsu.techniques = {
  { name = 'Iron Body', cost = 25, cooldown = 10, activate = function(power)
      nen.shield(45, 5)
      nen.buff({ defense = 0.8, seconds = 5 })
      nen.callout('Iron Body')
    end },
}

-- Passive: every fifth blow you land carries a little extra weight.
blows = 0
function hatsu.on_hit(foe, info)
  if info.guarded then return end
  blows = blows + 1
  if blows % 5 == 0 then
    nen.strike(foe, 0.5, { stagger = 0.3 })
    nen.callout('5!', foe)
  end
end
",
            NenType.Transmuter =>
@"
-- Key 1: stretch your aura onto a foe and snap it back to you.
hatsu.techniques = {
  { name = 'Snap Back', cost = 20, cooldown = 6, activate = function(power)
      local foe = nen.nearest(12)
      if not foe then nen.cancel(); return end
      nen.tether('me', foe, { seconds = 0.8, width = 0.08 })
      nen.pull(foe, 12)
      nen.slow(foe, 0.6, 1.5)
    end },
}

-- Passive: your aura clings — whatever you hit moves a little slower for a moment.
function hatsu.on_hit(foe, info)
  if not foe.slowed then nen.slow(foe, 0.85, 1) end
end
",
            NenType.Emitter =>
@"
-- Key 1: a straight beam of aura through everything in front of you.
hatsu.techniques = {
  { name = 'Aura Beam', cost = 30, cooldown = 7, charge = 0.6, activate = function(power)
      local n = nen.beam({ range = 16, width = 1.2, power = 1.5 * power, stagger = 0.4, knockback = 3 })
      if n == 0 then nen.say('The beam hits nothing.') end
    end },
}

-- Passive: each foe you drop gives some of its aura back as warmth.
function hatsu.on_kill(foe)
  nen.heal(8)
end
",
            NenType.Conjurer =>
@"
-- Key 1: conjure a wall in front of you; foes that touch it are slowed.
hatsu.techniques = {
  { name = 'Conjured Wall', cost = 20, cooldown = 9, activate = function(power)
      nen.conjure({ shape = 'wall', width = 3.5, height = 2.2, length = 0.4, ahead = 2.5, lift = 1.1, seconds = 5,
                    touch = function(foe) nen.slow(foe, 0.5, 1.5) end })
    end },
}

-- Passive: a perfect parry leaves a small conjured blade in the attacker.
function hatsu.on_parry()
  local foe = nen.nearest(3)
  if foe then nen.strike(foe, 0.6, { stagger = 0.4 }) end
end
",
            NenType.Manipulator =>
@"
-- Key 1: tie a string to the nearest foe for 12 s.
hatsu.techniques = {
  { name = 'Puppet String', cost = 15, cooldown = 4, activate = function(power)
      local foe = nen.nearest(12)
      if not foe then nen.cancel(); return end
      nen.mark(foe, 'string', 12)
      nen.tether('me', foe, { seconds = 1, width = 0.04 })
    end },
}

-- Passive: a foe on your string hits softer after you strike it.
function hatsu.on_hit(foe, info)
  if nen.marked(foe, 'string') then nen.weaken(foe, 0.75, 2) end
end
",
            _ =>
@"
-- Key 1: roll fate's dice — anywhere from a tap to a crushing blow.
hatsu.techniques = {
  { name = ""Fate's Dice"", cost = 20, cooldown = 5, activate = function(power)
      local foe = nen.nearest(8)
      if not foe then nen.cancel(); return end
      local roll = math.random(1, 6)
      nen.callout('Rolled ' .. roll, foe)
      nen.strike(foe, 0.35 * roll, { stagger = 0.1 * roll })
    end },
}

-- Passive: a perfect dodge borrows a heartbeat of speed.
function hatsu.on_dodge()
  nen.buff({ speed = 1.3, seconds = 2 })
end
",
        };

        static string VowCheck(string kind) => kind switch
        {
            "wounded" =>
@"-- The vow: only when already hurt. Keeping it makes every hit 40% stronger.
local function vow_kept()
  local me = nen.me()
  if me.hp > me.max_hp * 0.5 then
    nen.say(""The vow holds you back — you're not hurt enough yet."")
    nen.cancel()
    return false
  end
  return true
end
local VOW_POWER = 1.4
",
            "duel" =>
@"-- The vow: never against a crowd. Keeping it makes every hit 40% stronger.
local function vow_kept()
  if #nen.enemies(8) >= 2 then
    nen.say(""Too many foes — the vow forbids it."")
    nen.cancel()
    return false
  end
  return true
end
local VOW_POWER = 1.4
",
            "time" =>
@"-- The vow: a long charge. A full one hits 30% harder.
local function vow_kept() return true end
local VOW_POWER = 1.3
",
            _ =>
@"-- No vow: nothing given up, nothing extra gained.
local function vow_kept() return true end
local VOW_POWER = 1.0
",
        };

        const string EnhancerBlow =
@"function hatsu.activate(power)
  if not vow_kept() then return end
  local target = nen.nearest(6)
  if target == nil then
    nen.say(""Nothing to hit."")
    nen.cancel()
    return
  end
  -- Close the gap, then everything into one fist.
  if target.distance > 2 then nen.dash(math.min(target.distance - 1.5, 5)) end
  nen.callout(hatsu.name .. ""!"")
  nen.strike(target, (2 + 2.5 * power) * VOW_POWER, { stagger = 0.8 + power, knockback = 7 })
  -- The shockwave catches anyone standing close.
  nen.after(0.1, function()
    nen.burst(target.x, target.z, 3, 0.6 * power * VOW_POWER, { knockback = 4 })
  end)
end
";

        const string EnhancerFlurry =
@"function hatsu.activate(power)
  if not vow_kept() then return end
  nen.callout(hatsu.name .. ""!"")
  local hits = 4 + math.floor(power * 4)
  nen.every(0.12, hits, function()
    for _, foe in ipairs(nen.ahead(3.5, 70)) do
      nen.strike(foe, 0.55 * VOW_POWER, { stagger = 0.2, knockback = 1 })
    end
  end)
end
";

        const string TransmuterTether =
@"function hatsu.activate(power)
  if not vow_kept() then return end
  local target = nen.nearest(14)
  if target == nil then
    nen.say(""No one to stick to."")
    nen.cancel()
    return
  end
  nen.callout(hatsu.name .. ""!"")
  nen.strike(target, 0.5 * VOW_POWER, { stagger = 0.4 })
  -- The aura stretches, then snaps back: drag them to you and hit them, four times.
  nen.every(0.35, 4, function()
    local me = nen.me()
    nen.push(target, me.x, me.z, -9)
    nen.after(0.12, function() nen.strike(target, 0.7 * VOW_POWER, { stagger = 0.3, knockback = 0 }) end)
  end)
end
";

        const string TransmuterChain =
@"function hatsu.activate(power)
  if not vow_kept() then return end
  local first = nen.nearest(10)
  if first == nil then
    nen.say(""Nothing to strike."")
    nen.cancel()
    return
  end
  nen.callout(hatsu.name .. ""!"")
  -- Lightning jumps to the next foe within 6 m, up to 3 + power * 3 times.
  local hit, current = {}, first
  local jumps = 3 + math.floor(power * 3)
  for i = 1, jumps do
    if current == nil then break end
    hit[current.id] = true
    nen.strike(current, 1.0 * VOW_POWER, { stagger = 0.9, knockback = 1 })
    nen.flash(current.x, current.z)
    local nextFoe = nil
    for _, foe in ipairs(nen.enemies(20)) do
      local dx, dz = foe.x - current.x, foe.z - current.z
      if not hit[foe.id] and dx * dx + dz * dz < 36 then nextFoe = foe break end
    end
    current = nextFoe
  end
end
";

        const string EmitterVolley =
@"function hatsu.activate(power)
  if not vow_kept() then return end
  nen.callout(hatsu.name .. ""!"")
  -- A fan of shots: 3 at a tap, up to 7 fully charged.
  local shots = 3 + math.floor(power * 4)
  local spread = 50
  for i = 1, shots do
    local angle = -spread / 2 + spread * (i - 1) / math.max(shots - 1, 1)
    nen.projectile({ angle = angle, power = 0.9 * VOW_POWER, speed = 24, range = 22, size = 0.4, stagger = 0.3 })
  end
end
";

        const string ConjurerChain =
@"function hatsu.activate(power)
  if not vow_kept() then return end
  local target = nen.nearest(8)
  if target == nil then
    nen.say(""The chain finds no one."")
    nen.cancel()
    return
  end
  nen.callout(hatsu.name .. ""!"")
  -- Shackled: held in place, struck link by link.
  nen.stagger(target, 2.5)
  nen.every(0.5, 5, function()
    nen.stagger(target, 0.6)
    nen.strike(target, 0.75 * VOW_POWER, { stagger = 0.5, knockback = 0 })
  end)
end
";

        const string ConjurerBlades =
@"function hatsu.activate(power)
  if not vow_kept() then return end
  nen.callout(hatsu.name .. ""!"")
  local me = nen.me()
  -- Two sweeps of conjured blades around you.
  nen.burst(me.x, me.z, 3.5 + power, 1.0 * VOW_POWER, { stagger = 0.6, knockback = 3 })
  nen.after(0.6, function()
    local now = nen.me()
    nen.burst(now.x, now.z, 3.5 + power, 1.0 * VOW_POWER, { stagger = 0.6, knockback = 5 })
  end)
end
";

        const string ManipulatorPull =
@"function hatsu.activate(power)
  if not vow_kept() then return end
  local me = nen.me()
  -- The knot: a point 3 m in front of you.
  local kx, kz = me.x + me.facing_x * 3, me.z + me.facing_z * 3
  local foes = nen.enemies(9)
  if #foes == 0 then
    nen.say(""No strings to pull."")
    nen.cancel()
    return
  end
  nen.callout(hatsu.name .. ""!"")
  for _, foe in ipairs(foes) do
    nen.stagger(foe, 1.2)
    nen.push(foe, kx, kz, -12)
  end
  nen.after(0.45, function()
    nen.burst(kx, kz, 2.5, (1.2 + power) * VOW_POWER, { stagger = 1.0, knockback = 6 })
  end)
end
";

        const string SpecialistHour =
@"function hatsu.activate(power)
  if not vow_kept() then return end
  nen.callout(hatsu.name)
  local me = nen.me()
  nen.heal(me.max_hp * 0.15)
  -- Six seconds that don't quite belong to you.
  nen.buff({ damage = 1.25 * math.min(VOW_POWER, 1.2), speed = 1.3, defense = 0.75, seconds = 6 })
  nen.flash()
  nen.after(6, function() nen.say(""The borrowed time runs out."") end)
end
";

        /// <summary>
        /// The prompt a player pastes into their own AI assistant: it plays Kite, interviews them with open questions,
        /// decides their Nen type and writes their Hatsu as a script for this game (imported back on the creator or the
        /// dashboard's Hatsu page). Self-contained: the rules, the API and a worked example.
        /// </summary>
        public static string AiPrompt(HunterProfile hunter)
        {
            string name = string.IsNullOrWhiteSpace(hunter.name) ? "the player" : hunter.name;
            var example = new HunterProfile { custom = true, name = "Example" };
            Author(example, new[] { 0, 0, 0, 0, 0, 3, 0, 0 });
            return
$@"You are Kite, the Hunter from Hunter x Hunter, and you are about to interview a new Hunter named {name} for the game ""Hunter: Awakening"". Your job: find out who they are, decide their Nen type, and design an original Hatsu (Nen ability) for them — then write it as a Lua script the game will run.

THE INTERVIEW
- Stay in character as Kite: calm, direct, a little dry, genuinely curious.
- Ask open questions, ONE at a time, and wait for each answer. Ask between 6 and 10 in total.
- Adapt: build each question on their previous answers. This is a PERSONALITY interview: explore how they think, what they care about, how they treat friends and strangers, how they handle losing, boredom and anger, what they would never do, and what they would sacrifice for something they want. Use everyday situations, not battles.
- Do NOT ask how they fight, what weapon or style they prefer, or what ability, power or Nen type they want. Do not ask variations of those either. A person's Nen comes from who they are, not from what they wish for.
- Do not show a menu of options and do not mention Nen types during the questions.
- Decide the type from their personality alone, weighing ALL their answers (not just the last ones), with the Hunter x Hunter personality chart: Enhancers are simple, determined and honest; Transmuters whimsical, unpredictable, a bit deceptive; Emitters quick-tempered and impulsive but quick to forgive; Conjurers high-strung, serious and observant; Manipulators logical, argumentative and go at their own pace; Specialists individualistic and charismatic (rare).

THE RESULT
When you have enough, tell them their Nen type and, in two or three sentences, which of their answers point to it (and what Water Divination would show). Then design their Hatsu around that type and their personality: its name, what it does, and a vow (a restriction that makes it stronger) that fits who they are — the vow must be enforced by the code. Then output the complete script in ONE ```lua code block, and tell them to save it as a .lua file (or copy it) and import it in the game. Tell them they can try it at once with Tab → Hatsu → Practice, and that if the game reports an error they can paste it back to you for a fix (you then send the whole corrected script again).

THE SCRIPT FORMAT (Lua 5.2, run in a sandbox)
The script must define a global table `hatsu`. Give it any mix of: a main ability `hatsu.activate(power)` (key V), up to three more `hatsu.techniques` (keys 1, 2, 3), and passive reactions (`hatsu.on_hit`, `on_hurt`, `on_kill`, `on_parry`, `on_dodge`, `on_tick`). A real Hatsu can be a whole fighting style: a main move, a couple of follow-ups, and something that reacts on its own.
- Only these are available: the `nen` table below, plus Lua's string, table and math libraries, pairs/ipairs/tostring/tonumber/type/select/pcall/error/next. There is NO io, os.execute, require, load or dofile.
- Do not do anything at load time except define `hatsu`, local helpers and functions.
- activate(power) runs each time the ability is used. power is 0.25..1: how long the player charged it (holding the key for `charge` seconds).
- You can conjure things that last (orbs, blades, walls, zones, tethers), bind and mark foes, put damage over time on them, shield, heal, blink, and keep state: Lua globals persist between uses, and nen.store/nen.recall persist across saves (great for Specialist conditions, counters and growth).
- Balance is enforced by the game: one use can deal at most about cost/10 ""power"" in total (x1.25 if the script declares a vow, and up to x1.5 more as the player masters it), where 1 power = one heavy punch.
- A Hatsu should grow: nen.mastery() (0-100) rises as it's used, so consider unlocking an extra trick at 25/50/75 mastery. Damage also scales with the player's stats. So design something clever and characterful, not just huge numbers.
- If the use fizzles (no target, vow not kept), call nen.cancel() and return: the aura is refunded.
- Write each move as a sequence: nen.wait(seconds) pauses the ability (or passive, or callback) and carries on, so a wind-up, a strike and a finisher read top to bottom. Use nen.after / nen.every only for things that run alongside.
- For a conjured weapon use nen.conjure({{ weapon = 'sword', follow = 'right_hand', ... }}) (also greatsword, dagger, katana, rapier, spear, axe, hammer, scythe, staff, twinblade, trident, mace, claws; or mix one weapon's head onto another's handle with weapon = {{ blade = 'katana', handle = 'spear' }}): it is built from proper parts and gripped in the fist. When the person calls for a weapon nobody else would have (a shark-shaped sword, a feather blade, a bell hammer), design it: keep a real handle and draw its own blade with weapon = {{ handle = 'sword', outline = {{ {{along, across}}, ... }}, parts = {{ ... }} }} (fins, teeth, horns, eyes, gems; see OWN DESIGN in the API). Sketch it in metres and keep it weapon-sized (a sword's blade is about 0.9 long and 0.1 wide). Don't fake one with shape = 'blade'. Held in a hand, the player's own light and heavy attacks swing it (cuts, thrusts, sweeps that hit everyone in the blade's path), so a weapon Hatsu needs no extra code to fight with it. Pick a finish that fits the ability (finish = 'steel' for a forged blade, 'crystal', 'dark', or the default glowing 'aura'): use touch or on_attack (info.weapon, info.move) to add its special effect.
- Many Hatsu live in the fists: nen.imbue empowers the player's own punches for a while (with on_land to react to each one), so a fighting style doesn't have to replace punching.
- If the Hatsu tracks anything (charges, stacks, heat, a vow's condition), show it with nen.hud so the player can see it.
- The body is part of the API: anchors like 'right_hand' and 'head' work wherever a foe or object goes. A conjured weapon held with follow = 'right_hand' and a touch callback strikes whatever the player's own punches reach.
- Keep every loop bounded: a script that runs too long is stopped.

THE NEN API
{Reference}

COMMON MISTAKES TO AVOID
- A foe table is a snapshot from the moment you sensed it: after a nen.wait and inside nen.after / nen.every / touch callbacks, call nen.refresh(foe) to get its current position and hp (nil once it has fallen).
- Use only the nen functions listed: the game rejects a script that calls one that doesn't exist (it tells you the closest real one).
- Every nen function may return nil (no foe in range, too many conjured things): check before using the result.
- It is Lua 5.2: no `continue`, `!=` is `~=`, strings join with `..`, tables start at 1, `#list` is the length.
- Only call nen.cancel() inside an ability's activate (it refunds the use); passives and timers can just return.
- Don't spam effects every frame: on_tick runs every 0.5 s and passives are paid from a small reserve (3 power, refills slowly).
- Lasting effects (slow, root, expose, weaken, shields, heals) cost power too; spend the budget where it makes the ability feel like the person.
- Keep it to one script with one global `hatsu` table; helper functions and state variables can be local or global.

A SIMPLE EXAMPLE (an Enhancer's Hatsu)
```lua
{example.hatsuSource.TrimEnd()}
```

A RICHER EXAMPLE (a Conjurer's: techniques, passives, conjured things and memory)
```lua
{AdvancedExample.TrimEnd()}
```

AN EXPRESSIVE EXAMPLE (an Emitter's: its own shape, sounds, melody, pose, effects and title card)
```lua
{ExpressiveExample.TrimEnd()}
```

Write a Hatsu that is truly theirs: use their answers for its name, its look (colours, shapes, callouts and lines), its behaviour and its vow. Do not copy the examples: invent mechanics that fit this person and use the API creatively.
Make it FEEL like theirs too, not just work: design its own sounds (hatsu.sounds recipes or melodies, a motif that recurs), its own body language (hatsu.poses keyframes for the wind-up and the release of each ability), its own visual signature (nen.effect kinds and colours, custom conjured shapes from profile / outline / parts, a nen.title card for the big move, nen.tint / nen.zoom / nen.freeze for the moment of impact, nen.aura when it powers up). The look and sound are free: only the fighting effects cost power. If they'd like a real recorded sound (a voice line, an instrument), tell them they can drop a wav/ogg/mp3 into the game's Hatsu/Sounds folder and play it with nen.sound('file name').
Start the interview now with your first question.";
        }

        /// <summary>Where players drop .lua files from their AI (created on demand).</summary>
        public static string HatsuFolder
        {
            get
            {
                string folder = System.IO.Path.Combine(Application.persistentDataPath, "Hatsu");
                System.IO.Directory.CreateDirectory(folder);
                return folder;
            }
        }

        /// <summary>The .lua files in the Hatsu folder, newest first.</summary>
        public static string[] HatsuFiles()
        {
            var files = System.IO.Directory.GetFiles(HatsuFolder, "*.lua");
            System.Array.Sort(files, (a, b) => System.IO.File.GetLastWriteTimeUtc(b).CompareTo(System.IO.File.GetLastWriteTimeUtc(a)));
            return files;
        }

        /// <summary>
        /// Takes what the player pasted (often a whole AI reply) and returns just the Lua: the first ```lua (or ```)
        /// block when there is one, the text as-is otherwise.
        /// </summary>
        public static string CleanPasted(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            text = text.Replace("\r\n", "\n");
            int fence = text.IndexOf("```", System.StringComparison.Ordinal);
            if (fence < 0) return text.Trim();
            int start = text.IndexOf('\n', fence);
            if (start < 0) return text.Trim();
            int end = text.IndexOf("```", start, System.StringComparison.Ordinal);
            return (end < 0 ? text.Substring(start + 1) : text.Substring(start + 1, end - start - 1)).Trim();
        }

        /// <summary>Makes an imported (checked) script the Hunter's Hatsu, taking its name, type, description and vow.</summary>
        public static void Adopt(HunterProfile hunter, string source, HatsuRuntime.Meta meta)
        {
            hunter.hatsuSource = hunter.generatedSource = source;
            hunter.hatsuName = meta.name;
            hunter.hatsuVow = meta.vow ?? "";
            hunter.hatsuDescription = (meta.description ?? "") + (string.IsNullOrEmpty(meta.vow) ? "" : $" Vow: {meta.vow}");
            if (meta.type.HasValue) hunter.nenType = meta.type.Value;
        }

        /// <summary>The API reference shown on the Hatsu page.</summary>
        public const string Reference =
@"THE HATSU TABLE
hatsu = { name, type, description, vow, cost (10-150), cooldown (0.5-30 s), charge (0-3 s),
          sounds = { name = recipe, ... }, poses = { name = animation, ... } }   -- its own sounds and moves (optional)
  type: Enhancer | Transmuter | Emitter | Conjurer | Manipulator | Specialist
function hatsu.activate(power)        -- V; power 0.25..1 from charging (optional)
hatsu.techniques = {                  -- up to 3 more abilities, on keys 1 2 3 (optional)
  { name, cost (5-150), cooldown (0.3-30), charge (0-3), activate = function(power) ... end }, ...
}
PASSIVES (optional, paid from a small reserve: 3 power, refills 0.25/s)
  hatsu.on_hit(foe, info)   -- you hit someone: info = { damage, heavy, ren, guarded, guard_broken, ambush, technique }
  hatsu.on_hurt(amount, foe)  hatsu.on_kill(foe)  hatsu.on_parry()  hatsu.on_dodge()  hatsu.on_tick(dt) (every 0.5 s)
  hatsu.on_attack(info)  -- you throw a punch: info = { heavy, name }
  hatsu.on_charge(progress, name)  -- while you hold a charge (5 times a second): build it up with sound and light
Lua globals keep their values between uses (within a session); nen.store / nen.recall survive saving.

SEQUENCES  nen.wait(seconds) pauses the function it's in (an ability, a passive or any callback) and carries on later:
           write a move top to bottom, wind-up, wait, strike, wait, finisher. <= 10 s a wait, 60 s a sequence, 16 waiting
           at once. Foes may move or fall while you wait: nen.refresh(foe) after waiting. nen.cancel() only refunds
           before the first wait.
ANCHORS    anywhere a foe, an object or 'me' goes you can name a body part: 'right_hand' 'left_hand' 'right_elbow'
           'left_elbow' 'head' 'chest' 'hips' 'right_knee' 'left_knee' 'right_foot' 'left_foot'.

SENSE   nen.nearest(radius) -> foe or nil (your lock-on target first)   nen.target() -> lock-on target or nil
        nen.enemies(radius) / nen.ahead(range, half_angle) / nen.enemies_near(foe|object|x, z, radius) -> list, nearest first
        foe = { id, name, x, z, distance, hp, max_hp, open, attacking, time_to_impact, guarding, staggered,
                slowed, rooted, exposed, weakened, boss }        nen.refresh(foe) -> fresh foe or nil (it fell)
        nen.me() -> { x, z, facing_x, facing_z, hp, max_hp, aura, max_aura, stamina, ren, ten, in_fight, shield, imbued,
                      level, type, name }
        nen.stat('strength' | 'max_output' | 'control_precision' | ...) -> value
        nen.power_left()   nen.time() -> seconds (game time)   nen.distance(a, b) ('me', foe or object)
        nen.angle_to(foe | object | {x, z}) -> degrees from where you face (+ = right): feed it to any `angle`
        nen.cooldown(slot) -> seconds left (0 = V, 1-3 = techniques)
        nen.mastery() -> 0-100, how well you've mastered your Hatsu (it grows with use; unlock tricks at milestones)
HIT     nen.strike(foe, power, { stagger, knockback }) -> damage   (1 power = a heavy punch)
        nen.burst(x, z, radius, power, { stagger, knockback }) -> foes hit
        nen.beam({ range, width, power, angle | target, color, stagger, knockback }) -> foes hit (a line)
        nen.projectile({ angle | target, from = 'right_hand' | object, power, speed, range, size, color, stagger, knockback,
                         on_hit = function(foe, point) })      (beam takes `from` too)
        nen.dot(foe, power, seconds) -> power reserved (damage over time, +20%)
BIND    nen.stagger(foe, s)  nen.root(foe, s)  nen.slow(foe, factor 0.2-1, s)  nen.expose(foe, 1-1.6, s) (takes more)
        nen.weaken(foe, 0.4-1, s) (deals less)  nen.push(foe, x, z, force) (negative pulls)  nen.pull(foe, force)
        -> each returns the seconds it could afford: lasting effects cost power (stronger and longer = more)
        nen.mark(foe, name, seconds, { color, show })  nen.marked(foe, name) -> seconds left or false  nen.unmark(foe, name)
CONJURE nen.conjure({ shape, size | width, height, length, color, seconds (<=20), lift,
                      at = foe | object | 'me' | x, z | ahead, follow = 'me' | foe | object, side, orbit = radius, orbit_speed,
                      speed, angle | target, spin, glow (0.1-4), touch = function(foe, obj), every, on_tick = function(foes_inside, obj),
                      on_end = function(obj) }) -> obj { object, x, y, z, kind, seconds_left, size, held }
          WEAPONS: weapon = 'sword' | 'greatsword' | 'dagger' | 'katana' | 'rapier' | 'spear' | 'axe' | 'hammer' | 'scythe' | 'staff'
                | 'twinblade' | 'trident' | 'mace' | 'claws'
                (or { kind = 'sword', length = x0.4-2.5, width = x0.4-3, curve = -0.3-0.3 }) builds a real weapon from parts:
                grip, pommel, guard and a tapering, ridged blade. Mix and match: weapon = { blade = 'katana', handle = 'spear' }
                puts one weapon's head on another's hilt (a naginata; 'axe' on 'spear' is a halberd): held like the handle,
                swung like the blade. A twinblade's handle carries the head at both ends. Claws are worn on the fist: your
                punches stay punches, longer and sharper (they don't mix). blade_color / handle_color / guard_color colour its parts
                (they default to shades of color); size scales the whole thing.
                finish = 'aura' (glowing Nen, the default) | 'steel' (forged metal) | 'crystal' (clear, sharply outlined) |
                'dark' (black metal). Every cutting edge carries a thin line of hot aura (edge_color; edge = false for none).
                It forges itself in your hand piece by piece from the grip out, with sparks and a ring (instant = true
                skips that), and when it ends it shatters into pieces that burn out.
                Held in a hand it's a real weapon: the Hunter stands guard with it, and light / heavy attacks become its
                own cuts and thrusts (diagonal cuts and an overhead for swords, axes and hammers; thrusts for daggers,
                rapiers and spears; sweeps for scythes, spears and staffs) that hit everyone the blade passes through
                and reach past the fist by most of the weapon's length. Two-handed weapons (greatsword, katana, spear,
                hammer, scythe, staff) bring the other hand onto the grip; a spear or scythe is held up the shaft.
                Heavier weapons swing slower and hit harder. Its touch runs for each foe a swing cuts; hatsu.on_attack's
                info gets weapon and move ('diagonal cut', 'thrust'...).
          OWN DESIGN: a weapon nobody has seen (a shark sword, a feather blade, a key-shaped hammer) keeps a real hilt
                and draws the rest: weapon = { handle = 'sword', outline = { {along, across}, ... }, thickness = 0.02,
                parts = { ... } }. Measured in metres from the top of the guard: along runs out toward the point (up to
                about 1.2 for a sword, more on a spear's shaft), across runs toward the cutting edge (negative: the spine).
                outline (up to 64 points, going once round the shape) is the blade's silhouette and replaces the handle's
                own head; leave it out to keep the head and just add parts. The handle sets how it's held and swung.
                parts (up to 24) add pieces along it, each at along / across / side (side: out of the flat of the blade):
                  { shape = 'cone', point = 'edge' | 'spine' | 'tip' | 'back' | 'side' | {along, across, side},
                    length = how far it sticks out, width = its base } — a tooth, a spike, a horn;
                  { shape = 'cylinder', point = .., length, width } — a rod; { shape = 'sphere' | 'cube', size or
                    length / width / depth } — an eye, a gem, a block;
                  { outline = { {along, across}, ... }, depth = 0.012 } — a flat piece in the blade's plane (a fin, a
                    wing, a hook), its points relative to its along / across.
                Each part: mirror = true copies it onto the other face (eyes), paint = 'blade' | 'guard' | 'handle',
                glow = true makes it glow like the edge, color overrides its colour. Sketch the silhouette first (the
                spine from the guard to the point, then back along the edge), then dress it with parts. For example a
                shark: the body as the outline with the snout at the point, a dorsal fin outline on the spine, cone teeth
                along the edge pointing 'edge', a tail outline at along 0 for the guard, mirrored sphere eyes near the snout.
          HELD: follow = 'right_hand' (or any body part) holds it there, pointing along the limb: a lantern, a crown on
                the 'head'. A weapon held in a hand is gripped in the fist instead, pointing out past the thumb with its
                edge forward. grip = metres to slide it along; pitch / yaw / roll turn it.
                Give anything held touch = function(foe, obj): it runs for each foe it reaches while you attack (at most
                twice a second per foe; a weapon: each foe its swing cuts); idle_touch = true makes it touch whenever it's
                near, swinging or not.
          shapes: sphere, cube, ring, pillar, blade (a plain slab: use weapon = 'sword' for a sword), disc, spear (points along its travel), spikes (erupt from the ground),
                  dome (a half-sphere on the ground), star (a flat four-point star; give it spin), fist     colors: '#rrggbb' or { r, g, b }
          YOUR OWN SHAPES (instead of shape):
            profile = { {radius, height}, ... }   bottom to top, spun round: a bell, vase, horn, lantern, spinning top
            outline = { {x, y}, ... }, depth, flat   any flat shape cut out and thickened: an emblem, key, blade, rune
            parts = { { shape = sphere|cube|cylinder|capsule|cone|ring|disc|star|dome (or profile / outline),
                        x, y, z, size | width, height, length, pitch, yaw, roll, color }, ... }   up to 24 pieces
          pulse (0.05-0.6) + pulse_rate: breathes in and out   trail = true | { color, width, seconds }
        nen.zone({ radius, ... same options }) -> a ring on the ground (use every + on_tick for what's inside)
        nen.tether(a, b, { color, width, seconds })  (a chain from 'left_hand' to a foe)   nen.move(obj, x, z | foe, seconds)   nen.launch(obj, foe | angle, speed)
        nen.where(obj) -> obj or nil   nen.remove(obj)   nen.objects() -> your live objects, oldest first
        nen.morph(obj, { color, parts_color, size (x as conjured, 0.1-6), over (seconds to grow into it), glow, spin,
                         pulse, pulse_rate, seconds (left to live) })   reshape it as the fight goes: grow it, recolour it
FISTS   nen.imbue({ damage (x1-2), stagger (+0-1.5), knockback (+0-8), hits (1-20), seconds (<=20), color, show,
                    on_land = function(foe, info) }) -> punches granted
          Your next punches hit harder: paid now, (damage - 1) power a punch plus a little for stagger and knockback;
          what the use can't afford it doesn't get. The fists glow and streak (show = false hides it). A new imbue
          replaces the last. info = { damage, heavy, guarded, guard_broken, hits_left }. Call it in hatsu.on_attack
          with hits = 1 to empower just that punch (paid from the passive reserve).
SELF    nen.heal(amount) (15 hp per power)  nen.shield(amount, seconds) (15 per power)  nen.buff({ damage, speed, defense, seconds })
        nen.dash(metres)  nen.blink(foe | object [, behind] | x, z | metres) (<=10 m, 0.5 power)  nen.face(foe | object)
        nen.spend(aura) -> true/false (pay more aura for more power this use)
        nen.cancel() -> inside activate: the use fizzled, refund its aura and cooldown
TIME    nen.wait(seconds) (see SEQUENCES)   nen.after(seconds, fn)   nen.every(seconds, times, fn)
          (timers, sequences and conjured things spend the power of the use that made them)
MEMORY  nen.store(key, number | string | boolean | nil)   nen.recall(key [, default])   (saved with the game)
SHOW    nen.say(text)  nen.callout(text [, foe | object])  nen.flash([foe | x, z])  nen.shake(0-1)  nen.slowmo(scale, seconds)
        nen.title(text, { sub, color, seconds })  a big ability-name card across the screen, anime style
        nen.tint(color, seconds, strength 0.05-0.7)  wash the screen in a colour   nen.zoom(-1..1, seconds)  push the camera in (+) / out (-)
        nen.hud(name, value [, max] [, { label, color, style = 'bar' | 'pips' | 'count', seconds }])  your own gauge on the
          HUD (up to 4): charges, stacks, a countdown, a condition met. value can be text; nen.hud(name, nil) removes it
        nen.freeze(seconds <= 0.3)  hit-stop on impact   nen.aura({ color, size 0.3-3, seconds <= 30, flare = true })  reshape your aura
EFFECT  nen.effect(kind, { at = foe | object | 'me' | x, z, to = foe | object | {x, z}, follow, color, color2, size, count,
                           seconds, speed, gravity, spread, glow, lift, particle = 'dot' | 'spark' | 'streak' })
          kinds: burst, fountain, spiral (rises round the point), pillar, rain (falls on the area), vortex (sucks inward),
                 smoke, sparkle, wave (sweeps forward, toward `to`), ring (shockwave on the ground), lightning (from the sky,
                 or from `at` to `to`), light (a flash of coloured light), trail (follows `follow`), line
          color2 fades the particles from color to color2. Up to 24 effects a second; they cost no power.
SOUND   nen.sound(name [, { at = foe | object, volume, pitch }])  name: one of hatsu.sounds, a file the player put in the
          Hatsu/Sounds folder (wav, ogg, mp3, by file name), or a preset: bell gong zap thunder wind heartbeat glass roar
          hum rise fall sparkle pop slash charge click surge whoosh drum boom crack chime clang shout
        nen.sound(recipe [, opts])  synthesize one on the spot. A recipe:
          { wave = 'sine'|'square'|'saw'|'triangle'|'noise'|'pulse', pitch = 'C4' | 'F#5' | hz, to = note | hz (glide),
            length (s), attack, release, volume, vibrato (semitones), vibrato_rate, tremolo (0-1), noise (0-1 grit),
            echo (0-0.85), echo_time, crush (0-1 lo-fi), harmonics (0-2 richness), chord = {0, 4, 7} (semitones), delay }
          or { layers = { recipe, recipe, ... } } mixed together (up to 8), or { melody = '...', tempo, ...recipe }
        nen.melody('C5 E5 G5:2 r [C4 E4 G4]:4', { tempo = bpm, wave, ...recipe, at })  notes:beats, r = rest, [..] = chord
        nen.sounds() -> every sound name you can use
MOVE    nen.pose(name [, seconds])  one of hatsu.poses, or a built-in: 'thrust' | 'jab' | 'slam' (palms to the ground) |
          'brace' (guard up) | 'focus' (fist drawn back) | 'leap' | 'evade' | 'kneel'  -- give every ability a pose that sells it
        nen.animate(keys | pose name [, { speed, hold, blend, loops, mirror }]) -> seconds   nen.animate('stop')
          keys: { { t = 0, ease = 'inout'|'linear'|'in'|'out'|'snap'|'back', part = value, part = { axis = value }, ... }, ... }
          values run -1..1; anything a key doesn't name keeps playing its own animation (you can pose the arms while running).
          parts and axes (+ is the natural direction; right = the Hunter's right):
            spine / chest { bend (forward), lean (right), twist (right) }   neck / head { nod (down), tilt (right), turn (right) }
            left_ / right_shoulder { raise, forward }   left_ / right_arm { raise, forward, twist }
            left_ / right_elbow { bend, twist } (-1 = straight)   left_ / right_hand { bend, side, fist, spread }
            left_ / right_leg { forward, out, twist }   left_ / right_knee { bend, twist }   left_ / right_foot { point, twist, toes }
            jaw { open }   lift = metres (-0.8..3: lift the whole body, or lower it to crouch)   spin = degrees   lean = degrees
            muscles = { ['Left Arm Down-Up'] = 0.5 }  (any Unity humanoid muscle by name)
          A crouch = both knees bent + both legs forward + lift = -0.4. A flinch, a dodge or a new pose cuts it short.
LIMITS  each use can deal about cost/10 power in total (x1.25 with a vow, up to x1.5 more as it's mastered);
        24 conjured things at once; 64 timers; 16 waiting sequences;
        a call that runs too long is stopped; a nen.name the API doesn't have is caught when you import the script.";

        /// <summary>A Hatsu that shows off its own look and sound: a custom shape, synthesized sounds, a melody, a keyframed pose, effects and a title card.</summary>
        public const string ExpressiveExample =
@"-- Tidebell (Emitter): a bell of aura whose toll rolls out in waves.
hatsu = {
  name = 'Tidebell', type = 'Emitter',
  vow = 'The bell never tolls twice for the same foe in one use.',
  description = 'Hangs a great bell of aura over a foe; it tolls three times, each toll a shockwave, then shatters.',
  cost = 45, cooldown = 7, charge = 0.6,

  -- Its own sounds: a deep bell (two layers: the ring and the strike) and a rising shimmer.
  sounds = {
    toll = { layers = {
      { wave = 'sine', pitch = 'C3', length = 2.4, attack = 0.005, release = 2.2, harmonics = 0.7,
        chord = { 0, 12.1, 19.3 }, echo = 0.35, echo_time = 0.3 },
      { wave = 'noise', pitch = 3000, to = 800, length = 0.12, volume = 0.5 },
    } },
    shimmer = { melody = 'G5 C6 E6 G6:2', tempo = 520, wave = 'triangle', volume = 0.5, echo = 0.3 },
    undertow = { wave = 'noise', pitch = 500, to = 2200, length = 0.7, attack = 0.25, volume = 0.6, tremolo = 0.4 },
  },

  -- Its own body language: the arm swings up, winds back, and strikes down like a bell hammer.
  poses = {
    ring = {
      { t = 0,    right_arm = { raise = 1, forward = 0.3 }, right_elbow = 0.6, spine = { bend = -0.3, twist = 0.3 }, head = { nod = -0.3 } },
      { t = 0.35, right_arm = { raise = 1, forward = 0.2 }, right_elbow = 0.2, spine = { bend = -0.4, twist = 0.4 } },
      { t = 0.5,  right_arm = { raise = 0.1, forward = 1 }, right_elbow = -1, spine = { bend = 0.3, twist = -0.3 },
                  head = { nod = 0.2 }, left_arm = { forward = -0.3 }, ease = 'back' },
      hold = 0.3,
    },
  },
}

-- The bell's shape: (radius, height) from the rim at the bottom to the crown at the top, spun round.
local BELL = { {0.66, 0}, {0.72, 0.05}, {0.62, 0.2}, {0.45, 0.6}, {0.38, 0.95}, {0.3, 1.15}, {0.1, 1.25}, {0, 1.27} }

local function toll(bell, power, rung, last)
  if not nen.where(bell) then return end
  nen.sound('toll', { at = bell, pitch = last and 0.8 or 1 })
  nen.effect('ring', { at = bell, size = last and 1.8 or 1.2, color = '#9fd8ff', color2 = '#3a6cff' })
  nen.effect('sparkle', { at = bell, size = 1, color = '#e6f6ff' })
  nen.shake(last and 0.5 or 0.25)
  for _, foe in ipairs(nen.enemies_near(bell, 4.5)) do
    if not rung[foe.id] then -- the vow
      rung[foe.id] = true
      nen.strike(foe, (last and 1.4 or 0.9) * power, { stagger = 0.4, knockback = 4 })
    end
  end
  if last then
    nen.freeze(0.08)
    nen.tint('#9fd8ff', 0.6, 0.25)
    nen.zoom(0.25, 0.6)
    nen.effect('burst', { at = bell, size = 1.5, count = 80, color = '#ffffff', color2 = '#3a6cff', particle = 'spark' })
    nen.sound('glass', { at = bell })
    nen.remove(bell)
  end
end

-- V (hold to charge): the bell, then three tolls.
function hatsu.activate(power)
  local foe = nen.nearest(14)
  local bell = nen.conjure({ profile = BELL, at = foe, lift = 1.3, color = '#8fc8ff', seconds = 4.5, glow = 2,
                             pulse = 0.04, pulse_rate = 1.2 })
  if not bell then nen.cancel(); return end
  nen.pose('ring')
  nen.title('Tidebell', { sub = 'three tolls', color = '#9fd8ff' })
  nen.aura({ color = '#9fd8ff', size = 1.4, seconds = 4, flare = true })
  nen.sound('shimmer')
  local rung = {}
  nen.wait(0.5)
  for i = 1, 3 do
    toll(bell, power, rung, i == 3)
    if i < 3 then
      nen.morph(bell, { size = 1 + i * 0.15, over = 0.3 }) -- it swells with each toll
      nen.wait(1.1)
    end
  end
end

hatsu.techniques = {
  -- 1: an undertow sweeps forward and drags foes in toward you.
  { name = 'Undertow', cost = 20, cooldown = 5, activate = function(power)
      local foes = nen.ahead(9, 40)
      if #foes == 0 then nen.cancel(); return end
      nen.animate('ring', { mirror = true, speed = 1.5 })
      nen.sound('undertow')
      nen.effect('wave', { color = '#6fb4ff', color2 = '#d8f0ff', size = 1.2 })
      for _, foe in ipairs(foes) do nen.pull(foe, 6) end
    end },
}

-- While you charge V, the bell's motif rises in your hand.
function hatsu.on_charge(progress, name)
  nen.effect('sparkle', { at = 'right_hand', size = 0.3 + progress * 0.5, color = '#9fd8ff', count = 6 })
end

-- A passive grace note: a little two-note chime now and then when you land a hit.
function hatsu.on_hit(foe, info)
  if math.random() < 0.3 then nen.melody('E6 G6', { tempo = 600, wave = 'sine', volume = 0.3 }) end
end
";

        /// <summary>A hand-written Hatsu that shows off techniques, passives, conjuring and memory (used in the AI prompt).</summary>
        public const string AdvancedExample =
@"-- Lantern Moths (Conjurer): moths of light that remember every foe they've burned.
hatsu = {
  name = 'Lantern Moths', type = 'Conjurer', vow = 'The moths never touch someone who is already reeling (staggered).',
  description = 'Conjures moths of light that circle you and dive at foes; marked foes burn when struck.',
  cost = 40, cooldown = 6,
}

burned = nen.recall('burned', 0) -- a lifetime count, saved with the game

-- V: three moths circle you for 8 s and dive at whatever comes close.
function hatsu.activate(power)
  for i = 1, 3 do
    nen.conjure({ shape = 'sphere', size = 0.35, color = '#ffd76a', seconds = 8, follow = 'me', orbit = 1.6,
                  orbit_speed = 200, angle = i * 120, lift = 1.4,
                  touch = function(foe, moth)
                    if foe.staggered then return end -- the vow
                    nen.strike(foe, 0.8 * power, { stagger = 0.2 })
                    nen.mark(foe, 'ember', 6, { color = '#ff9a3c' })
                    nen.remove(moth)
                  end })
  end
  nen.callout('Lantern Moths!')
end

hatsu.techniques = {
  { name = 'Moth Lantern', cost = 25, cooldown = 8, activate = function(power)
      local foe = nen.nearest(12)
      if not foe then nen.cancel(); return end
      nen.zone({ at = foe, radius = 2.5, seconds = 4, color = '#ffd76a', every = 0.5,
                 on_tick = function(inside) for _, f in ipairs(inside) do nen.slow(f, 0.6, 0.6) end end })
    end },
  { name = 'Flare', cost = 20, cooldown = 5, activate = function(power)
      local n = 0
      for _, foe in ipairs(nen.enemies(10)) do
        if nen.marked(foe, 'ember') then nen.dot(foe, 0.8, 3); nen.unmark(foe, 'ember'); n = n + 1 end
      end
      if n == 0 then nen.cancel(); return end
      nen.say(n .. ' embers flare up.')
    end },
}

-- Passive: hitting a marked foe makes the ember burst a little.
function hatsu.on_hit(foe, info)
  if nen.marked(foe, 'ember') and not info.guarded then nen.strike(foe, 0.3, { stagger = 0 }) end
end

function hatsu.on_kill(foe)
  burned = burned + 1
  nen.store('burned', burned)
  if burned % 10 == 0 then nen.say(burned .. ' foes have fed the moths.') end
end
";
    }
}
