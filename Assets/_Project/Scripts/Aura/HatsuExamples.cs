namespace HunterAwakening
{
    /// <summary>
    /// Ready-made Hatsu scripts to load on the Hatsu page (and to learn the nen API from): each shows a different way
    /// to build an ability. All of them are checked by the tests.
    /// </summary>
    public static class HatsuExamples
    {
        public readonly struct Example
        {
            public readonly string title, blurb, source;

            public Example(string title, string blurb, string source)
            {
                this.title = title;
                this.blurb = blurb;
                this.source = source;
            }
        }

        public static readonly Example[] All =
        {
            new Example("Lantern Moths (Conjurer)", "Orbiting moths, a slowing zone, marks that flare up, and a lifetime kill count.",
                HatsuLibrary.AdvancedExample),

            new Example("Tidebell (Emitter)", "Its own look and sound: a bell-shaped construct, synthesized tolls, a melody, a keyframed strike, shockwaves and a title card.",
                HatsuLibrary.ExpressiveExample),

            new Example("Ember Knuckles (Enhancer)", "Fists set alight for six punches, heat banked on a HUD gauge, a vow the code enforces, and a blast that spends it all.",
@"-- Ember Knuckles (Enhancer): fists that bank heat with every blow.
hatsu = {
  name = 'Ember Knuckles', type = 'Enhancer',
  vow = 'The fists only ignite once you have taken a hit in this fight.',
  description = 'Sets your fists alight for six punches; each one that lands banks heat, and Flashover spends it in one blast.',
  cost = 35, cooldown = 6,
}

local MAX_HEAT = 6
local heat, kindled = 0, false

local function show_heat()
  nen.hud('heat', heat, MAX_HEAT, { label = 'Heat', color = '#ff7a2f' })
end

-- The vow: the embers need a spark, and the spark is getting hurt.
function hatsu.on_hurt(amount, foe)
  if not kindled then
    kindled = true
    nen.callout('Kindled!')
    nen.hud('spark', 'ready', { label = 'Ember Knuckles', color = '#ffd26a' })
  end
end

-- Out of the fight, the embers cool.
function hatsu.on_tick(dt)
  if (kindled or heat > 0) and not nen.me().in_fight then
    kindled, heat = false, 0
    nen.hud('heat', nil)
    nen.hud('spark', nil)
  end
end

-- V: ignite both fists for six punches.
function hatsu.activate(power)
  if not kindled then nen.say('The embers need a spark: take a hit first.'); nen.cancel(); return end
  nen.pose('focus')
  nen.sound({ wave = 'noise', pitch = 300, to = 1400, length = 0.5, attack = 0.2, volume = 0.6 })
  nen.aura({ color = '#ff7a2f', size = 1.3, seconds = 2, flare = true })
  nen.wait(0.25)
  local punches = nen.imbue({ damage = 1.5, stagger = 0.3, hits = 6, seconds = 10, color = '#ff7a2f',
    on_land = function(foe, info)
      if info.guarded then return end
      heat = math.min(MAX_HEAT, heat + 1)
      show_heat()
      nen.effect('smoke', { at = foe, size = 0.6, color = '#5a3a2a' })
    end })
  nen.callout('Ember Knuckles x' .. punches)
  nen.hud('spark', nil)
  show_heat()
end

hatsu.techniques = {
  -- 1: Flashover spends all the heat in one blast around you.
  { name = 'Flashover', cost = 15, cooldown = 4, activate = function(power)
      if heat == 0 then nen.cancel(); return end
      local me = nen.me()
      nen.pose('slam')
      nen.wait(0.2)
      nen.effect('ring', { at = 'me', size = 1 + heat * 0.25, color = '#ff7a2f', color2 = '#ffd26a' })
      nen.burst(me.x, me.z, 2 + heat * 0.3, 0.25 * heat * power, { stagger = 0.5, knockback = 5 })
      nen.shake(0.2 + heat * 0.05)
      heat = 0
      show_heat()
    end },
}
"),

            new Example("Thunder Step (Transmuter)", "Charged lightning that chains between foes, a blink behind your target, and static that builds with every hit.",
@"-- Thunder Step (Transmuter): aura turned to lightning.
hatsu = {
  name = 'Thunder Step', type = 'Transmuter',
  description = 'Lightning leaps from foe to foe; you step through the air behind your target; every hit builds static.',
  cost = 40, cooldown = 5, charge = 0.8,
}

static = 0 -- builds with every hit you land, spent by the main ability

-- V (hold to charge): lightning jumps between foes; stored static adds jumps.
function hatsu.activate(power)
  local current = nen.nearest(10)
  if not current then nen.cancel(); return end
  local jumps = 2 + math.floor(power * 3) + math.floor(static / 4)
  static = 0
  local hit = {}
  for i = 1, jumps do
    if not current then break end
    hit[current.id] = true
    nen.strike(current, 0.9, { stagger = 0.6 })
    nen.slow(current, 0.7, 1)
    nen.flash(current)
    local nextFoe
    for _, foe in ipairs(nen.enemies_near(current, 6)) do
      if not hit[foe.id] then nextFoe = foe; break end
    end
    if nextFoe then nen.tether(current, nextFoe, { seconds = 0.3, width = 0.06, color = '#9fd8ff' }) end
    current = nextFoe
  end
  nen.callout('Thunder Step!')
end

hatsu.techniques = {
  -- 1: vanish and reappear behind your target, then a quick shock.
  { name = 'Step', cost = 15, cooldown = 3, activate = function(power)
      local foe = nen.target() or nen.nearest(10)
      if not foe then nen.cancel(); return end
      nen.blink(foe, 1.4)
      nen.face(foe)
      nen.strike(foe, 0.5, { stagger = 0.4 })
    end },
}

-- Passive: every blow you land builds static (shown at 4, 8, 12...).
function hatsu.on_hit(foe, info)
  if info.guarded then return end
  static = static + 1
  if static % 4 == 0 then nen.callout('static ' .. static) end
end
"),

            new Example("Watchtower (Emitter)", "A turret of aura that fires at whoever comes near, and a shield that answers pain.",
@"-- Watchtower (Emitter): aura sent away from the body, and left there to fight.
hatsu = {
  name = 'Watchtower', type = 'Emitter',
  description = 'Plants a pillar of aura that shoots at foes for 10 seconds; getting hurt hardens a shield around you.',
  cost = 45, cooldown = 12,
}

-- V: plant the tower 2 m in front of you. It fires every 0.8 s at the nearest foe within 12 m of it.
function hatsu.activate(power)
  local tower = nen.conjure({ shape = 'pillar', width = 0.6, height = 2.4, ahead = 2, seconds = 10, color = '#8fd3ff' })
  if not tower then nen.cancel(); return end
  nen.every(0.8, 12, function()
    if not nen.where(tower) then return end
    local foes = nen.enemies_near(tower, 12)
    local foe = foes[1]
    if foe then
      nen.tether(tower, foe, { seconds = 0.15, width = 0.12, color = '#8fd3ff' })
      nen.strike(foe, 0.35, { stagger = 0.15, knockback = 1 })
    end
  end)
  nen.callout('Watchtower')
end

hatsu.techniques = {
  -- 1: a wide blast straight ahead.
  { name = 'Flare Shot', cost = 25, cooldown = 4, activate = function(power)
      for i = -1, 1 do
        nen.projectile({ angle = i * 12, power = 0.9, speed = 26, size = 0.5, color = '#8fd3ff' })
      end
    end },
}

-- Passive: taking a heavy hit (10+) raises a brief shield.
function hatsu.on_hurt(amount, foe)
  if amount >= 10 then nen.shield(20, 3) end
end
"),

            new Example("Ledger of Debts (Specialist)", "Every wound you take is written down; the main ability pays it all back at once. Grows across sessions.",
@"-- Ledger of Debts (Specialist): what was taken from you is owed back.
hatsu = {
  name = 'Ledger of Debts', type = 'Specialist',
  description = 'Every wound you take is recorded; collecting turns the debt into one crushing blow. Your lifetime ledger grows stronger.',
  vow = 'Only collects from someone who has hurt you this fight.',
  cost = 30, cooldown = 6,
}

debt = 0                                   -- damage taken since the last collection
debtors = {}                               -- who hurt you (by id)
collected = nen.recall('collected', 0)     -- lifetime total, saved with the game

function hatsu.on_hurt(amount, foe)
  debt = debt + amount
  if foe then debtors[foe.id] = true end
end

-- V: collect from the nearest debtor: power grows with the debt (and a little with the lifetime ledger).
function hatsu.activate(power)
  local foe
  for _, f in ipairs(nen.enemies(6)) do
    if debtors[f.id] then foe = f; break end
  end
  if not foe then
    nen.say('The ledger shows no debt from them.')
    nen.cancel()
    return
  end
  local bonus = math.min(collected / 2000, 0.5)
  local p = math.min(debt / 25, 4) * (1 + bonus)
  if p < 0.3 then nen.say('Not enough owed yet.'); nen.cancel(); return end
  nen.callout('Collected!', foe)
  nen.strike(foe, p, { stagger = 0.5 + p * 0.3, knockback = 2 + p })
  collected = collected + debt
  nen.store('collected', collected)
  debt = 0
  debtors[foe.id] = nil
end

hatsu.techniques = {
  -- 1: read the ledger.
  { name = 'Read the Ledger', cost = 5, cooldown = 1, activate = function(power)
      nen.say(string.format('Owed: %d. Collected over a lifetime: %d.', math.floor(debt), math.floor(collected)))
      nen.cancel()
    end },
}
"),
        };
    }
}
