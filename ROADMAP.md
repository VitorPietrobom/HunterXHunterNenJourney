# Hunter: Awakening — Roadmap

Source of truth for design: `Hunter_Awakening_Unity_GDD.md` (v0.2).
This file tracks what exists, what is missing, and what to do next.

**Legend:** 🔥 next up · ⭐ high priority · ◻️ later · ✅ done · ⚠️ done but needs verification

---

## Where we are

**Direction now:** the open-world career below. Phases 1 (quests, the "nobody" start, discovering Nen, Nen at the first divination, the ants as a rumour), 2 (the Hunter Exam) and a first version of 3 (items and money) are done; **next is playtesting Phase 3's numbers, then Phase 4, the Hunter Portal.** Everything else in this file is the systems those phases build on.

The first playable vertical slice exists: three area scenes (built by **Hunter Awakening → Build All Areas**; the old single-map `TrainingSandbox` is retired) with a living village, wildlife and side quests; the physical gym and, once Nen is discovered, the Nen grounds; the Hunter Exam; the full Nen kit up to Ko and Jajanken; the ant campaign and Meruem; fatigue, save slots and a progression dashboard. Gon is the player model (Mixamo clips), and created Hunters default to an **original anime-style body built from code** with colour customization.

**Latest (December 2026):** enemies fight with real move sets (lunges, sweeps, leap slams, grabs, Nen blasts, Ren flares, Ken) and groups take turns; **Meruem fights in three phases** with a boss bar; **conjured weapons** that are built from parts, swing as themselves, forge and shatter, and can be designed, drawn or traced from a photo; **styled shields**; Kite's interview now reads the whole person and gives them **an aura of their own**; a much larger Hatsu API (look, sound, sequences, imbued fists, HUD gauges); ragdolls when fighters go down; huge auras that tower instead of swelling.

*Earlier in December:* aura output on the mouse wheel and aura size that grows with Nen power; the aura redrawn as one soft shape around the silhouette; the original Hunter body (hands, trims, colours, anime face lighting); a modelled swamp beast for the exam.

### GDD §13 — MVP definition of done

| # | Criterion | Status |
|---|-----------|--------|
| 1 | Player trains and sees a measurable improvement | ✅ Dashboard shows before → after and the practical effect |
| 2 | Improvement changes movement or combat | ✅ Speed, stamina, jump, damage, HP all derive from attributes |
| 3 | Training too hard has a visible cost | ✅ Immediate + accumulated fatigue lower readiness, performance and gains |
| 4 | Technique execution matters independently of stats | ⚠️ Form/spacing/timing scored; needs playtesting to confirm it *feels* that way |
| 5 | Opponent reveals a weakness the player can train | ✅ Combat report names the weakness and the drill that fixes it |
| 6 | Returning after training produces a different encounter | ⚠️ Mechanically true; not yet playtested end-to-end |
| 7 | Feedback explains what happened and why | ✅ Causal notes (too easy, sloppy form, fatigue, diminishing returns) |
| 8 | Save/load preserves progression | ✅ Versioned JSON, validation, autosave |
| 9 | Closing the game grants no progress | ✅ All recovery/progress ticks only in `Update` |
| 10 | Ordinary enemies don't scale with the player | ✅ Rival stats are fixed serialized values |

**Remaining for MVP sign-off:** a full playtest of the loop *train → fight → read weakness → train → fight again* (criteria 4 and 6), then a balance pass on the numbers it exposes.

---

## 🎮 Playtest feedback (Dec 2026)

- [x] ⚠️ **Core loop playtest (train → fight → read weakness → train)**, first fixes. *Not yet checked in Unity.*
  - Matches start inside the ring, facing the opponent. Before, the post stood outside the wall and one dodge back forfeited.
  - Leaving the ring calls the match off: no defeat, no report, no training.
  - The report leads with the weakness that cost the fight most, then one runner-up; the rest fold behind "Show N more".
  - Past ~Strength 40, lifting adds under 3% damage per couple of sessions, so "Low damage" now points at combos, counters, Ren and Ko instead of the Lift Rack.
  - Coordination's dodge bonus doubled (0.08 × gain, cap 0.15 s): about +55 ms at 20 instead of +28 ms.
  - Ten left on for 20 s outside a fight or drill gets a one-time reminder that it drains the non-regenerating pool.
  - Still open: the attribute effects flatten after ~40, so late-game training barely changes the next fight; the Elite tier's 48-damage, 3-hit chains leave little room to learn.
- [x] ✅ **Nen shows up before discovery**: rival auras stay hidden until `Quests.NenKnown`.
- [x] ✅ **Water divination is wrong**: the glass was right; the bias came from the AI interview, which pushed Manipulator. Fixed with the interview below. An existing save can change its type on the dashboard's Hatsu page.
- [x] ✅ **The Hatsu interview is biased**: it now asks about personality only. The AI is told never to ask about fighting or abilities, and must explain which answers point to the type.
  - Second pass (Dec 16): **twelve questions across a whole life** (social life, loves and dislikes, friends, temper, losing, plans, what you'd never do, fears, keepsakes, dreams). The kind is the leaning that comes up most, crowd vs. close circle decides whether it reaches many foes, and the vow is what you said you'd never do. Kite says what he saw. Types come out evenly for random answers; Specialists stay rare.
- [x] ✅ **The Pro Hunter licence is hard**:
  - The bar is 28 in Strength, Speed and Endurance, plus a win over the Street Scrapper.
  - The marathon is tighter, the Wilds are shorter and meaner, and the Seasoned Examinee is much tougher.
  - Failing locks the booth for 4 training sessions.
- [x] ✅ **More to do early**:
  - Pier fishing: strike on the bite, then a reel-in game. Five fish, including a night-only Moon Eel.
  - An odd-jobs delivery board in the plaza, timed to your speed, with tips.
  - Two side quests for them.
  - A delivery shows a gold marker over the villager with the distance, and an edge-of-screen arrow when they're off screen.
- [x] ✅ **Each Nen ability is locked behind something**:
  - Zetsu needs Ten mastery 8. Gyo needs Ten 15 and Ren 12.
  - The Hatsu's techniques open at mastery 15, 35 and 60.
- [x] ✅ **Aura grows with power**: a thin layer at low output, a towering aura only at high power × output.
- [x] ✅ **Night is too dark**: a brighter moon and ambient light.
  - The bench is a short rest (60% health, 40% aura).
  - The new bed sleeps to 07:00 and fully restores you.
- [x] ✅ **Nen abilities look samey**, first pass:
  - New construct shapes: spear, spikes, dome, star, fist.
  - `nen.pose(...)` plays a body gesture: thrust, jab, slam, brace, focus, leap, evade, kneel.
  - More `nen.sound` cues.
  - The AI prompt now asks every ability to use a pose.
  - Second pass: scripts shape their own constructs, synthesise their own sounds, keyframe the body (`nen.animate`) and add effects, title cards, tints and camera zoom; conjured weapons forge and shatter (see *Aura / Nen*).
  - Still to do: dedicated cast/throw/channel clips from Mixamo, and per-category VFX (Transmuter crackle, Emitter trails).
- [x] ✅ **Sound**, first pass:
  - Hits layer a contact smack over the thud.
  - Opponents shout on wind-ups, grunt when hit and groan when they go down. Each has its own voice pitch.
  - Beasts snarl and yelp.
  - The Hunter shouts on some heavy swings.
  - All synthesised, no assets.
  - Still to do: recorded or ElevenLabs voice lines. This needs an ElevenLabs account and API key; lines could be generated once and saved as assets.
- [ ] ◻️ **Character looks clumsy**: see *Player model & animation*.

---

## 🔥 Open world: from a nobody to a Hunter

**The vision.** The game is a career, not one field. You start as a nobody in your hometown with only a weights gym and an agility gym. The world opens up as you earn it, and story arcs start as **events**: something you witness, a rumour, a letter. Each event becomes a **quest** that leads you to the next person or place. Nothing (Nen, the ants, the exam) is just there from minute one. Gon and created Hunters follow the **same path**.

**Design decisions (agreed)**
- **World layout:** big **areas** (hometown, the exam site, a city, the woods…) connected by **paid travel**: boats, planes, airships. You buy the ticket with Jenny; you don't just walk there.
- **The Hunter Exam** opens once you're strong enough. You can **fail** it, and you can **retake it as soon as you want**: no cooldown, your strength is the only gate.
- **Nen is discovered, not given.** The first time someone uses Nen against you, a quest starts ("a power you don't understand") and points you to someone who can teach it. You can learn Nen **before** the exam, or pass the exam on raw strength and learn it **after** (it becomes a post-exam quest).
- **Your Nen type and Hatsu are defined at your first Water Divination.** Kite interviews you at the glass (his questions or your own AI), then the water answers. Creating a Hunter is appearance only.
- **The license matters:** a pro Hunter license gives perks (bonuses, access to restricted areas) and opens the **Hunter Portal**.
- **Enemies drop items**, there is money (**Jenny**), and the portal sells things.
- **Arcs start as rumours.** The ants begin as "Hunters have gone missing in the woods", a talk with Kite, then the camps, then the castle.

### Phases

1. ✅ ⚠️ **Quests and events**
   - `Quests` / `QuestTracker`: quests start when something happens, advance as you play, and pay XP and Jenny.
   - Quest log on Tab → Quests or **J**; the HUD follows the newest main quest.
   - **New start:** only the gyms and the street-fight arena. *A Hunter's Dream* asks you to get strong enough to apply for the exam (Strength, Speed, Endurance 20).
   - **Nen discovery:** the first time a Nen user fights you, *A Power You Don't Understand* starts. Kite appears and explains Nen when you walk up, and only then does the Meditation Stone work.
   - **Nen defined at the glass:** creation is appearance only; Kite interviews you at your first Water Divination.
   - **The ants as a rumour:** camps and castle stay dormant until *Rumours from the Woods* and Kite's talk.
   - Old saves catch up silently.
   - *Verified in play by stepping components by hand; needs a real playthrough from a new save.*
2. ✅ **The Hunter Exam**
   - **Registration booth** in town (next to the Guide board): shows the bar (Strength, Speed, Endurance 20) and takes applications.
   - Three phases on the exam grounds (south-east): **the Marathon** (two laps of checkpoints against a clock set by the bar's running speed), **the Wilds** (four beasts in 150 s), **the Final Duel** (a seasoned examinee).
   - Knocked out or out of time = fail, flown home; apply again at once, attempts are counted. The exam isn't saved midway.
   - Passing grants the **Hunter License** (quest step, Netero's word, +10% XP from fights). The post-exam Nen path already opens from the license.
   - *Verified in play by driving each phase from a harness (pass, knockout, timeout, retake); needs a real run with your hands.*
   - Later: a real "airship" transition and its own area (Phase 5), more varied trials, more License perks (Phase 4's Portal).
3. ✅ ⚠️ **Items and money** (first version)
   - **The bag** (`Items`, `Inventory`; `PlayerState.inventory`): items and counts saved with the game; old saves load with an empty bag. Consumables stack to 9, materials to 99. Dashboard → **Bag** lists them, uses or drops consumables, and shows what the materials are worth.
   - **Drops** (`LootTables`, `LootDrops`, `LootPouch`): a fallen opponent leaves a glowing pouch, collected by walking over it, that fades after 90 s. Wolves → pelts and fangs; ant grunts and soldiers → mandibles and carapace; exam beasts → hide; the Seasoned Examinee → a ration and Jenny; the King → a Royal Scale (always) and carapace. Street fighters sometimes drop a salve, a bottle or a few coins. Arena sparring partners and practice dummies drop nothing, so the arena isn't a farm.
   - **Consumables** (`ItemUse`): Healing Salve (40% health), Barley Water Bottle (full stamina), Field Ration (70% health and eases fatigue), Moon-Herb Tea (25% aura, pricey, so the aura stays a daily budget). They share an 8 s cooldown. **H** quick-uses a salve, else a ration; the HUD shows what H will use.
   - **The Trader** (Old Bram, a third stall on the west side of Whale Cove's plaza; `Shop.Stock.Trader`): sells the consumables and buys materials (one, a stack, or all at once). Rebuild the areas to place it.
   - Cheat menu: +3 of each consumable, +5 of each material.
   - *Not verified in Unity yet: logic is unit-tested (`ItemTests`), the rest is unplayed. Tune prices and drop rates in play; a night of wolves should pay about one ferry trip.*
   - Later: training gear that speeds up specific drills, crafting with materials, a trader in the Woods, the Portal's shop (Phase 4).
4. ◻️ **The Hunter Portal** (licensed Hunters)
   - **Shop:** items, gear, travel tickets.
   - **Bounties and hunts:** targets at locations, with rewards.
   - **Information:** reveals places, rumours and dangerous creatures.
5. 🔥 **Areas and travel** (started early, at your request)
   - ✅ Three area scenes, built by **Hunter Awakening → Build All Areas**: **Whale Cove** (the hometown island: fishing village, harbour, training yard, forest, mountain), **the Woods** (the ant camps and castle), **the Hunter Exam site** (plaza → tunnel → swamp → tower).
   - ✅ The save remembers your area; the **ferry** at each pier travels between them (500 J to the Woods, home is free). The exam site is reached only through the exam.
   - ✅ Hero props modelled in Blender from code (`Blender/build_props.py`, `build_gym.py`): boats and the ferry, houses, lamp posts, the exam tower, dead swamp trees, the gym shed, fence and dummies.
   - ✅ **Whale Cove lives**: rolling sea and bobbing boats, named villagers with progress-aware lines, market stalls (food buffs, gear), three side quests, a day/night cycle with lamp posts. A new game opens on the pier with the ferry captain.
   - ✅ **The Woods live**: deer and rabbits, moon-herbs, Hermit Jin and three side quests, a hidden glade, wolf packs at night.
   - ✅ **The exam site**: paved plaza, carved gate, tunnel, swamp boardwalk; 26 candidates who run the Marathon with you; the Wilds' beasts are a modelled swamp predator (`Blender/build_beast.py`, animated by `BeastAnimator`).
   - ✅ **The gym is physical only**: the Nen stations live in the **Nen grounds**, a clearing west of the gym, hidden until Nen is known (`Quests.NenKnown`); nothing in the UI mentions Nen before that.
   - Next: a city, more destinations and travel by airship.
   - Arcs triggered by rumours in each area.
6. ⚠️ **Custom enemies and bosses** (started)
   - ✅ **Move sets per tier** and a **three-phase Meruem** with his tail sweep (see *Combat*).
   - Enemies placed at locations, defined as data, or even **scripted in Lua like a Hatsu**, and offered as bounties on the portal.
   - **Bosses with personalities** beyond move sets (feints, counters, armour): Killua fast and hit-and-run, Kurapika patient and counter-punching, Hisoka unpredictable.

### Also to think about
- More arcs with the same rumour → quest pattern (Heavens Arena floors, Yorknew, the ants' Royal Guards before Meruem).
- Friendly NPCs with lines (Killua, Kurapika) who start quests.
- The King's escalating rematch already gives an endgame; bounties would add more.

## Ren overhaul

- [x] ⚠️ **Ren Circle drill**: flare output above a rising target through pressure waves without crossing the control ceiling. Trains **Max Output**, **Sustained Output**, Aura Capacity and Ren mastery. *Needs playtesting for difficulty and aura cost.*
- [x] ⚠️ **Ren is also defence**: cuts incoming damage more than Ten (doesn't stack with Ten — that's Ken).
- [x] ⚠️ **Output vs. control**: leakage and the chance a hit breaks Ren grow when Max Output outpaces Control Precision; a break locks Ren for 1.5 s and opens a 1 s window of +30% damage taken. Combat report flags Ren breaks.
- [x] ⚠️ **Ren hits feel heavier**: even light Ren hits break guard; Ren hits stagger (a Ren heavy cuts through the rival's wind-up armour) and knock back.
- [ ] 🔥 **Playtest and tune** the numbers above (break chance, lockout, knockback, drill aura cost).
- [x] ⚠️ **Ren body enhancement**: +15–35% move speed, +10–25% attack speed and a longer dodge while held; moving with Ren drains extra aura (Sustained Output reduces it). Ren is suppressed in physical drills.
- [x] ⚠️ **Intimidation**: when your Ren output exceeds an opponent's *presence*, it hesitates (slower to attack) and guards more. At starting stats only the Rookie is intimidated.
- [x] ⚠️ **Ken** (Ten + Ren together, unlocks at Ten and Ren mastery 25): rooted stance, damage taken ~0.45×, Ren half as likely to break, combined drain.
- [x] ⚠️ **Ko** (F with Ren up, unlocks at Ren mastery 40 + Max Output 18): 2.5–4× damage, guaranteed guard break and launch, costs 35% of the reserve, ×1.8 damage taken while thrown.
- [ ] ◻️ **Ryu** (shifting aura between offence and defence).

---

## ⭐ Progression gaps

- [x] ⚠️ **Every attribute needs a training source.** *Playtest the new recovery sources.* Today:
  - ~~Max Output — none~~ → Ren Circle
  - ~~Perception — none~~ → Gyo Reading (reading wind-ups with Gyo in sparring); gameplay effect: wider parry/dodge windows under Gyo
  - ~~Durability — only a Lift Rack side effect~~ → Sparring (every match now counts as training)
  - ~~Efficiency, Recovery Rate — Efficiency only weakly via the Aura Mat; Recovery Rate none~~ → **Deliberate Rest** (a bench rest that begins tired — immediate fatigue 40+ — and lasts until recovered: Recovery Rate, some Endurance) and **Zetsu Breathing** (15–40 s of still Zetsu recovery in one go, at most once a minute: Efficiency, some Recovery Rate). Neither costs fatigue; both need awakened aura.
- [ ] ⭐ **Routine training** (GDD §5.1 hybrid model): configure exercise order, intensity, sets and rest, then perform them in sequence.
- [x] ⚠️ **Breakthroughs** (GDD §5.5): six challenges proven in play, each with a permanent reward — Perfect Form, Iron Body, Ten in Motion, Unbroken Ren, Read and Answer, Shadow Strike, and **Signature Move** (300+ Hatsu/Jajanken damage within a second on real foes → the Hatsu costs 15% less aura). Live progress in the dashboard. *Ten in Motion needs ~Endurance 20 (sprint stamina must last 8 s).*
- [ ] ◻️ More breakthroughs that unlock new exercises/techniques (e.g. Ken from Ten + Ren), and multi-stage Attempt → Master → Integrate.
- [x] ⚠️ **Injury / strain** (GDD §9.3): failed reps under overload (≤45 per failure) and training an area while exhausted strain the upper body or legs. Strain cuts gains and strength/speed; at 60+ the area's drills are blocked; rest heals it. No randomness.
- [ ] ◻️ **Knowledge / insight** beyond aura awakening: exercise variants, enemy counters, technique conditions.
- [ ] ◻️ Exercise variants that unlock at higher levels so late game isn't "same drill, longer" (GDD §6.3).

## ⭐ Aura / Nen

- [x] ⚠️ **Aura is a daily budget**: a large pool (500, growing with Aura Capacity) with **no passive regeneration**. Resting on the bench refills it (full in ~20 s, faster with Recovery Rate; a short sit is a partial refill); out in the field, standing still in **Zetsu** brings back ~3/s while you're hidden but defenceless. Holding Ten / Ren / Gyo / the aura drills costs a fifth of what it did (Ren ~2.4/s at the start), the big strikes stay expensive (Ko 40, 30 with mastery; a full Jajanken chant 50). The aura bar dims and says "rest at the bench" below 25%. *Playtest: does one pool really carry a camp, and is walking back to rest fun or a chore?*

- [x] ⚠️ **Zetsu** (Z): aura sealed — hidden from opponents beyond detection range, fast aura/fatigue recovery, ambush strike from hiding; takes ×1.5 damage. Mastery from ambushes and hiding near an active opponent.
- [x] ⚠️ **Gyo** (hold G): reads attack timing (impact countdown, next-attack timer), wider parry/dodge windows scaled by Perception; body slightly less protected. Trains Perception via Gyo Reading.
- [x] ⚠️ **Gyo Stones** drill: find the stone whose aura mark is visible only through Gyo (Perception, Gyo mastery).
- [x] ⚠️ **Aura visuals**: the aura is one soft, flowing shape around the body's silhouette (screen-space, `AuraSilhouette` with custom URP shaders in `Resources/Shaders`), tinted by aura colour. Ten is a calm close shroud, Ren roars and erupts when raised, Ken is dense, Gyo glows at the eyes, a broken Ren sputters out. Each aura on screen gets its own mask, blur and composite (up to six), so your output no longer thickens everyone else's glow. Huge auras stand at most 0.75 m off the body and grow **upward** instead of melting into a blob. `AuraPreview` renders an aura at a chosen size from editor tools. *Tune the look in play; check the fps cost with several auras.*
- [x] ⚠️ **Aura output and size**: the mouse wheel sets output 10–100% (remembered); Ten, Ren and Ken cost, protect, strengthen, speed up, stagger, knock back and intimidate in proportion, and held back, Ren breaks less. Aura power grows with Max Output, Aura Capacity and Ren mastery (cap 8×), and the aura's size follows power × output on a power curve (visual only: about 9 at Max Output 2,000, 12.5 at 5,000, capped at 16), so 5,000 reads clearly bigger than 2,000. The HUD's aura bar shows the output. *Playtest whether low output is worth using.*
- [ ] ◻️ Dedicated Zetsu drill (today Zetsu trains only in sparring).
- [x] ⚠️ **Water Divination** (affinity discovery, GDD §7.1): a glass with a leaf by the Meditation Stone. Press E, hold Ren for 6 s and the water rises and spills over — Gon is an **Enhancer**: aura-powered strikes (Ren, Ko, Jajanken) +10% and natural healing +50%. The next-goal panel points to it right after awakening. *Other types (and a Hatsu builder) only if the player stops being Gon.*
- [x] ⚠️ **Jajanken — Rock** (Gon's first Hatsu): hold V to chant "Saisho wa guu… Jan… Ken…" (rooted, aura drains, ×1.35 damage taken, a hit scatters the charge, rivals press harder), release for a punch up to ~5× a heavy that breaks guard, staggers and launches; finishing the chant adds a ×1.25 vow bonus. Unlocks with Ko + Ren mastery 50; mastery shortens the chant (2.4 s → 1.3 s) and at 30 a hit only halves the charge. *Playtest the numbers.*
- [x] ⚠️ **Jajanken — Paper and Scissors**: the chant's last word picks the hand — release V for Rock, RMB throws **Paper** (an aura ball, 22 m, ×0.6; Jajanken mastery 25), LMB swings **Scissors** (a 4 m, 80° aura blade, ×0.75; mastery 50). Nen strikes (Ko, Jajanken) now lean on aura more than muscle (`NenStrikeStrengthFactor`: half the strength bonus), so a strong Gon no longer one-shots the upper tiers. *Verified in play with simulated input; playtest the feel.*
- [x] ⚠️ **Create your own Hunter**: a new game asks *Play as Gon* or *Create your Hunter*. The creator has a customization page (name, body — the original Hunter by default, or Killua / Kurapika / Kite — height, and colour swatches for skin, hair, top, bottom and shoes on the Hunter body, previewed live; the aura comes from the interview), then, at the first Water Divination, **Kite's 12-question interview** (about the player's life, not their powers) picks the **Nen type** and writes an **original Hatsu as a Lua script**: one of ten styles (Enhancer blow / flurry, Transmuter tether / chain lightning, Emitter volley, Conjurer chain / blades, Manipulator strings, Specialist borrowed time), a generated name, and a vow from the answers (only when wounded, long charge, never against a crowd) that the script enforces. The script runs in **MoonSharp** (`Assets/Plugins/MoonSharp`) inside a sandbox (no files, OS, network or code loading; a step budget stops endless loops) through the `nen` API (`HatsuLibrary.Reference`); each use's damage scales with your stats and is capped by its aura cost. **Dashboard → Hatsu** is a code editor: read it, change it, Check, Save & use, or restore the interview's version. Water Divination, Kite's lines, the guide, the HUD and the ending all follow the created Hunter. **Interview with your own AI**: the creator (and the dashboard's Hatsu page) gives a copy-ready prompt; pasted into any AI assistant it becomes Kite, interviews the player with open questions, decides the type and writes the Hatsu script (with `type` and `description` in the `hatsu` table). The player pastes the reply back (the Lua block is picked out) or drops a `.lua` file into the Hatsu folder; the game checks it and, on an error, copies a ready-made "please fix this" message for the AI. *Next: a direct Claude API option; more hair styles and outfits for the Hunter body.*
- [x] ⚠️ **Hatsu tooling**: Practice (90 s on straw dummies, even before it's learned), a print/error output log with "copy for my AI", line numbers and the broken line quoted under errors, four example scripts (Lantern Moths, Thunder Step, Watchtower, Ledger of Debts), and growth with mastery (up to ×1.5 power; `nen.mastery()` for milestone tricks). The offline interview's Hatsu also gets a technique (key 1) and a passive per type.
- [x] ⚠️ **Save slots**: three, picked from the title screen (Hunters); Title in the pause menu goes back there.
- [x] ⚠️ **Hatsu API v2 — much more freedom for scripts**: a Hatsu can now be a whole fighting style — a main ability (V), up to **three techniques on 1 / 2 / 3** (each with its own cost, cooldown and charge), and **passives** (`on_hit`, `on_hurt`, `on_kill`, `on_parry`, `on_dodge`, `on_tick`) paid from a small self-refilling reserve. New verbs: **conjured things** that live on after the use (`nen.conjure` — orbs, walls, blades, pillars, discs — that follow, orbit, fly or glide and report what they touch; `nen.zone` rings that tick on whoever's inside; `nen.tether` lines), **binds** (`root`, `slow`, `expose`, `weaken` — real effects on the enemy AI), **marks**, **damage over time**, **beams**, **shields**, **blinks**, plus `nen.store` / `nen.recall` memory saved with the game. Every lasting effect is paid from the use's power, so freedom doesn't break balance. The AI prompt carries the new reference and a richer example (*Lantern Moths*); the HUD shows a chip per ability. *Verified in play (by calling updates by hand): moths, zone slows, on_hit / on_hurt / on_kill, memory, beam, shield, binds, wall, tether, blink, DoT.*
- [x] ⚠️ **A personal aura from the interview**: each person gets a shade leaning toward their second type, paler for a crowd-lover and deeper for a loner, a temper from calm (flows smooth) to wild (flickers and leaps) and a size from close to the skin to filling the room. Written into the script as `hatsu.aura` (editable; Save & use applies it), shown on the result page, asked of an AI interview. An empty `hatsu.aura` colour is an error that says why.
- [x] ⚠️ **Hatsu API v3 — its own look, sound and rhythm**: custom constructs (lathe profiles, extruded outlines, assembled parts, trails, pulsing), synthesised sounds and melodies or the player's audio files, body keyframes (`nen.animate`, named poses), effects, title cards, tints, camera zoom, hitstop and an aura override. `nen.wait` lets a move read top to bottom; body parts (`'right_hand'`, `'head'`…) work wherever a foe does (hold a weapon, chain a hand to a foe, fire from a hand); `nen.morph` reshapes a live object; `hatsu.on_attack` / `on_charge` passives. **`nen.imbue`** empowers your next punches (glowing fists) and **`nen.hud`** shows up to four script gauges. A misspelt `nen.` name is refused at import with the closest real one. Scripts can read a foe's move, Ken and flaring. Examples: *Tidebell*, *Ember Knuckles*. *Play-tested in Hometown practice.*
- [x] ⚠️ **Conjured weapons** (`nen.conjure { weapon = 'sword' }`): fourteen kinds built from real parts (sword, greatsword, dagger, katana, rapier, spear, axe, hammer, scythe, staff, twinblade, trident, mace, claws), with colours per part and mix-and-match heads and hilts. Held in the middle of the fist, they **fight as that weapon**: their own cuts, thrusts and sweeps through arm IK, a guard stance, two-handed grips, reach from the weapon's length, hits that follow the blade and cut everyone it passes, and heft (deeper wind-up, harder hitstop, lower whoosh). They **forge** in the hand with sparks and **shatter** when they end; finishes `aura`, `steel`, `crystal`, `dark`, with a glowing edge. *Playtest how each kind feels.*
- [x] ⚠️ **Design your own weapon**: a script can draw the blade's outline and dress it with parts (teeth, spikes, gems, fins, hooks), mirrored, on any hilt. The Hatsu page's **Draw its weapon** pad (10 cm grid over a real hilt) writes the outline into the script, can **trace a photo of a drawing on paper** (click the guard and tip), and copies a prompt so your own AI can redesign the weapon from a description or photo. The interview prompt has Kite ask how you picture your weapon (look only, never the ability). Self-crossing outlines are refused.
- [x] ⚠️ **Styled shields**: `nen.shield` sits centred on and sized to the body, see-through, in a chosen look (bubble, aura, dome, wall in front, buckler on the forearm, or a shape of its own) with size, colour, glow and opacity. The Hatsu page's **Style its shield** picks it without code.
- [ ] ◻️ **Hatsu builder**: data-driven core effect + activation condition + cost + counterplay + enforceable vow (GDD §7.4). Start with one tested ability (e.g. *Binding Current*).

## ⭐ Combat

- [x] ⚠️ **Animate the rival**: Killua model and clips (run, heavy punch timed to the telegraph, block, hit reaction, knockdown), coloured cue light, and a crimson "shadow" colour scheme so it reads as a different fighter. *Check fps with two 100k-vertex hair meshes.*
- [x] ⚠️ **Gon is the player** (`PlayerCharacter` in the scene builder; the original Killua model remains as a fallback and the hidden default rival).
- [x] ⚠️ **A fighter per tier**: Rookie = Killua, Sparring Rival = Kurapika, Veteran Hunter = Hisoka, Elite = Killua (Godspeed), a friendly sparring partner with an electric-blue aura (`RivalModels` swaps the model with the tier). Rigged in Blender by an auto-rigger (Mixamo bone names, heat weights, T-pose bind) — *weights are automatic: check deformation in motion (Hisoka's hair, Kurapika's tabard, Meruem's armpits).* Re-run with the Blender scripts in `Art/Characters/Rivals/` (`prepare_characters.py.txt` cleans and scales the downloads, `autorig.py.txt` rigs them).
- [x] ⚠️ **Chimera ants**: Bloster (soldier) and the Koala ant (grunt), decimated from ~500k to 24k/16k faces by `Art/Characters/Ants/prepare_ants.py.txt` and animated procedurally (`CreatureAnimator`: stalking bob, rearing wind-up, lunge, shudder, topple-and-sink) since the sculpts are posed and unrigged. *A real rig would let them walk properly.*
- [x] ⚠️ **Opponent tiers** at the arena post ([ / ]): Rookie, Sparring Rival, Veteran Hunter, Elite Nen User — fixed stats, best time recorded per tier.
- [x] ⚠️ **Sparring is training**: each match submits a Sparring exercise (Durability, Coordination, Endurance; quality from offense/defense; fights under ~12 s give nothing) and, if Gyo was used, Gyo Reading (Perception).
- [ ] ⭐ Playtest and tune: attack timings, telegraph length, guard adaptation, rival HP/damage.
- [x] ⚠️ **Lock-on** (middle mouse / X): the camera tracks the nearest opponent within 18 m and Gon strafes facing them; attacks aim at the lock target.
- [x] ⚠️ **Counters and patterns**: attack right after a parry or perfect dodge for a fast, hard COUNTER; combos chain up to four hits and a heavy finisher throws the foe back; enemies throw quick flurries and red UNBLOCKABLE power strikes; a wind-up glint and a DODGE! fuse bar under each tell. Street opponents before Nen (Dock Brawler, Street Scrapper, Harbour Lookout, who keeps his distance and throws stones).
- [x] ⚠️ **Combos**: a light that connects can chain into a second light and then a light or heavy finisher (follow-ups ×1.15 / ×1.3, heavy finisher ×1.35 with extra stagger, chained startups 25% faster). Presses during the swing are buffered for 0.3 s, so mashing chains. "N HIT" callouts.
- [x] ⚠️ **Enemy move sets**: each tier has its own moves, chosen by distance, each with a warning painted on the ground and its own answer — **Lunge** down a marked lane (step out or parry), **Sweep** in a wide arc (back off, dodge or jump), **Leap slam** onto where you stood (leave the circle; unblockable), **Grab** up close that throws you (dodge only), **Nen blast** from range (side-step or guard), **Ren flare** (harder, faster blows for a while) and **Ken** (blows barely land until a Ren heavy breaks it). Nen moves stay hidden until Nen is known. *Playtest which tier gets which move and how readable the warnings are.*
- [x] ⚠️ **A three-phase King**: at 60% Meruem roars (immune, with a shock wave), his aura erupts for good and he gains his tail sweep and blasts; at 25% he goes all out with longer flurries and a bigger opening after each. A boss bar with his phases shows at the top of the screen. *Needs a real fight to tune the thresholds.*
- [x] ⚠️ **Group turn-taking**: only the two nearest foes press in; the rest circle out of reach and spread round your sides and back, and a squad falters when its leader falls.
- [x] ⚠️ **Ragdolls on defeat**: rigged fighters (street rivals, examinees, the King, the Hunter) fall as ragdolls with knee and elbow hinges, thrown by the finishing blow; the body freezes where it rests and animation returns on a rematch, respawn or revival. Wolves, dummies and capsule foes topple as one rigid body; swamp beasts and ants keep their hand-made falls.
- [ ] ⭐ **Rival personalities** (next step after move sets): each fighter fights differently, not just with a different move list — Killua fast with feints and hit-and-run, Kurapika patient (guards, counter-punches), Hisoka unpredictable (delayed wind-ups, toying), Meruem's armour against weak hits.
- [ ] ◻️ More archetypes (GDD §8.4): bruiser, speed specialist, ranged aura user, technical rival.
- [x] ⚠️ **Hit feedback**: hit-stop, camera shake, slow motion on parries/perfect dodges/ambushes/knockouts (toggleable).
- [x] ⚠️ **Floating damage numbers** (white plain, orange Ren/guard break, gold Rock/Ko, grey blocked, red taken; PARRY/DODGE callouts) and a **white impact flash** on struck fighters.
- [x] ⚠️ **Rival auras**: each opponent has its own colour (Killua white-blue, Kurapika blue, Hisoka pink, Meruem violet) sized by presence — a calm shroud in fights that flares into Ren on every wind-up (with a sound), a second attack cue.
- [x] ⚠️ **Soundtrack** (`MusicDirector`): The World of Adventurers on the title screen; calm tracks while exploring/training (Koukai, Kujiratou Yori, Latent Power…); In The Palace (Lamentoso) / Dirge from Dark Side inside the castle; fight tracks the moment anything turns on you (Kingdom Of Predators, New Mutation, Riot…, 5 s before calming down); the King's themes when he rises (Elegy Of The Dynast, The Last Mission…). Each mood shuffles its own playlist and resumes where it left off; ducked under menus; Music slider in the pause menu. Tracks are cut from the HxH 2011 OST compilation by `Audio/split_soundtrack.py.txt` (its tracklist picks the mood). **Copyrighted: `Resources/Music` is git-ignored**, so each machine runs the script on its own copy; builds include it.
- [x] ⚠️ **Sounds** for raising Ren, the Jajanken chant beats, Rock's release and rival wind-up flares (synthesised).
- [x] ⚠️ **Impact VFX and sounds**: spark bursts and code-synthesised sounds (thud, crack, clang, block, whoosh, Ko boom); volume in the pause menu. *Placeholder quality — replace with real assets later.*

## Player model & animation

- [x] ⚠️ **An original Hunter body** (`Blender/build_hunter.py`, built headless from code): an anime-proportioned teen with a rounded skull, small nose, painted anime face (eyes, brows, a small smiling mouth), flowing hair clumps, real hands with fingers, and clothes as material zones plus trims fitted by ray casts (collar, cuffs, belt and buckle, wristbands, boot rims, soles). Rigged as a Humanoid with Mixamo bone names (heat weights; trims take their weights from the cloth under them), so it shares every animation. ~48k triangles. *Verified on Idle, Run and PunchHeavy; check the rest of the clips.*
- [x] ⚠️ **Colour customization**: `HunterProfile` saves a colour per slot (Skin, Hair, Top, Bottom, Shoes; clear = the model's own); `PlayerBodies` paints per-renderer material copies on load and preview. *The creator's swatch panel compiles but hasn't been clicked through on screen.*
- [x] ⚠️ **Anime face lighting**: the face's normals bend forward so cel shading switches the whole face at once; the toon shader samples shadows slightly off the surface (no self-shadow acne, for every character); the Hunter's hair casts no shadow on the face.
- [ ] ⭐ **More Hunter looks**: a few hair styles and outfits to choose from, eye colour (the iris is painted into the face texture today), colours for the trims (Accent, Sole).
- [ ] ◻️ Small waist crease line at the shirt hem; check the face lighting under the woods' night light and point lights.

- [ ] ⭐ **Textures are missing.** The `.blend` links to `..\killua Project\*.png` on the original author's machine. Need: `Killua_Skin.png`, `KilluaNM.png`, `killuaShirt.png`, `killuaShirtNM.png`, `KilluaPants.png`, `killuaPantsNM.png`, `Eye.png`.
- [ ] ◻️ Add a **Meditating** clip (Meditation Stone and Aura Mat currently reuse *Sitting Idle*).
- [x] ✅ **Twisted feet when running**: Run, Sprint and six other clips took a foot rolled half a turn about its own length as their "T-pose". Unity measured the whole clip against it, so every body ran with the planted foot turned in and pointing down. `ClipTPose` (menu *Hunter Awakening → Fix Animation T-Poses*) rolls those feet and toes back in line with the shin (Run's foot twist 23° → 13° on average, Sprint 19° → 8°).
- [ ] ◻️ **Characters look clumsy** (playtest): Sprint's right foot still lands a little toe-first, the Idle fighting stance turns both feet sideways, and the stock Mixamo clips are generic. Better or custom clips (a run with more lean and arm drive, a lighter idle) would help most.
- [ ] ◻️ Sitting may sink slightly into the floor.
- [ ] ◻️ Tune the dodge roll's playback speed and the attack clip timing once combat is playtested.
- [ ] ◻️ Performance: hair mesh is ~100k vertices. Decimate if the 144 fps target isn't held in a build.

## Story

- [x] ⚠️ **Kite, the mentor** (`Mentor`): Ging's student, standing by the spawn. He greets a new player as soon as the game starts, then tells the story in beats that unlock with progress — awakening, Water Divination (Enhancer), the first real fight, the first ant camp, Jajanken, the castle opening, the King's fall — marked with "(!)" over his head; otherwise he points at the next goal. Model: a VRoid VRChat avatar, prepared by `Rivals/prepare_kite.py.txt` (VRoid bones renamed to Mixamo, split weight groups merged, eye overlays dropped, hat bound to the head). Toon shader gained an alpha cutout for VRoid's face decals.
- [x] ⚠️ **Dialogue box** (`DialogueBox`): name plate, typed-out lines, E / Space / click to continue; blocks gameplay input.
- [x] ⚠️ **Ending** (`EndingScreen`): the first time the King falls, the screen fades into a short epilogue, the journey's numbers and credits; "Keep training" returns to free play.
- [ ] ◻️ More voices: Killua and Kurapika as friendly NPCs with a few lines each; a short opening shot (camera pan) before Kite speaks.

## UI

- [x] ⚠️ **Hunter's Guide**: a second page of the dashboard (Tab) and a notice board by the rest bench (E). Chapters: The Path (goal, stations, fatigue, Hunter Level), Nen Basics, Advanced Nen, Water Divination (and the six types), Jajanken, Combat, The Hunt. Entries unlock as you learn them; locked ones say how to get them.

- [x] ⚠️ **UI theme** (`HudGui`): rounded ink panels with a gold edge, Hunter-gold accent, shadowed text, rounded bars, themed buttons/checkboxes/sliders/scrollbars — all generated at runtime. Restyled pause menu (sections, aligned rows, gold Resume, danger Reset), HUD (vitals card with aura chips and key hints, next-goal card, fading toasts, gold key prompts) and dashboard (card columns, mastery bars, Jajanken locked state).
- [x] ⚠️ **Title screen** on launch: the camera circles Gon behind the HUNTER / AWAKENING logo; Continue / Begin, New game (confirm) and Quit; Enter starts. Shown once per launch (so once per Play in the Editor).
- [ ] ◻️ Port the IMGUI UI to UI Toolkit if it needs animation, controller navigation or localisation.
- [ ] ◻️ Routine-builder UI (with routine training).
- [x] ⚠️ **Reset progress** in the pause menu (two-step confirm): deletes the save and restarts fresh, settings kept — for testers of a built game.
- [x] ⚠️ **Pause/settings menu** (Esc): sensitivity, invert Y, fps cap, VSync, FPS counter, camera shake and hit-stop toggles (saved in PlayerPrefs).
- [ ] ◻️ Key rebinding.
- [x] **Playability pass**: dashboard pauses the game; out-of-combat health regen; drill prompts explain what each drill trains; station labels visible from 60 m; arena remembers the chosen opponent; HUD "Next goal" guide from first workout to Elite.
- [x] **Bug fixes**: pause menu no longer writes settings to disk every frame; Zetsu blocked during physical drills (its fatigue recovery inflated them); Gyo Stones no longer fails the round right after a correct touch; lift strain capped per failure.

## Look

- [x] ⚠️ **Scene look** (`SceneLook`, generated by the scene builder): late-afternoon sun with soft shadows, procedural sky, three-colour ambient, distance fog; post-processing (ACES tonemapping, grading, bloom for aura, vignette, SMAA); generated grass (with a large-scale variation map against tiling), sand and stone textures; ~170 low-poly trees, boulders and horizon hills around a 400 m field. *Check fps in a build; the stations are still placeholder primitives.*
- [x] ⚠️ **Anime shading** (`Art/Shaders/Toon.shader`, applied by `ToonMaterials`): cel ramp with coloured shadows that respect cast shadows, rim light, glint, and screen-constant ink outlines on every fighter. *Tune outline width and shadow tint per character in play.*
- [x] ⚠️ **Station props** (`StationProps`): wooden bench, squat rack with chrome bar, stacked plates and a plate tree, stone plinths under the pads, signposts, sprint pennants, a boulder for the Meditation Stone, glowing seals on the Aura Mat / Ren Circle / Gyo Stones, arena pillars and banners. Gameplay colliders are unchanged.
- [ ] ◻️ Grass and flower clumps near the stations; a dirt path linking them.

## World (only after the core loop is proven — GDD §15)

- [x] ⚠️ **A goal: the Chimera Ant campaign.** Four ant squads (a soldier and two grunts) camp in clearings in the woods, each tougher than the last (×1, 1.25, 1.5, 1.8). They wait until you come within 12 m — Zetsu shrinks that, and a strike on an unaware ant opens with an ambush — then they attack together, the two nearest pressing in while the third circles. Run 34 m away and they regroup; fall and you wake at the rest bench. Cleared squads are saved. Clearing all four breaks the King's seal on the **castle to the north**, where **Meruem** (1300 HP) waits on his throne and fights in three phases. A HUD objective shows progress and the way to the next fight. *Fresh-save pass: camps now ×0.75 / 1 / 1.25 / 1.5 and Meruem 1000 HP / 44 dmg (was ×1–1.8, 1300 / 52), sized for ~20–50 training sessions; the objective tells an unawakened player to train first. Still needs a real playthrough on a new save.*
- [x] ⚠️ **Hunting**: each ant notices you on its own (8 m, posted 7 m apart), so you can pull one or two at a time; one chased 30 m from its post gives up and goes home healed. Beaten ants respawn after 90 s once you're away (the King doesn't), so camps can be farmed. **Hunter XP and levels**: kills (grunt 12, soldier 30, ×camp strength; King 600) and arena wins (10–70) give XP; each level is +3% max health and +2% damage, and a level-up refills health and stamina.
- [x] ⚠️ **Area hits**: Scissors cuts everyone in its 80° sweep at full damage; Rock's shockwave (3 m) and Paper's burst (2.5 m) hit others near the target for half.

- [x] ⚠️ **The King returns**: after his first defeat, the castle gate offers a rematch — each one brings him back with ×(1 + 0.4n) health, ×(1 + 0.2n) damage and ×(1 + 0.5n) XP, where n counts your wins over him (saved). The HUD objective tracks the rematch. *Verified in play: ★1 1400 HP, a win gives +900 XP, ★2 1800 HP.*
- [ ] ◻️ Hunter's Haven hub, then The Frontier, Combat District, Forbidden Zone (GDD §10).
- [ ] ◻️ Capability-gated routes (e.g. mountain path needs Mobility).

## Tech & quality

- [ ] ⭐ Playtest pass against the MVP definition of done; log findings here.
- [ ] ◻️ Tests for combat scoring, fatigue/readiness and the anti-farming rules (idle, spam, sloppy repetition).
- [x] **Render cost measured** (1080p, both auras flaring in the arena vs Meruem): 3.8 ms/frame — post-processing 0.9 ms, Meruem 0.8 ms (454k skinned verts after face splits), aura shells 0.35 ms. Comfortably inside 144 fps (6.9 ms). *Still worth profiling a standalone build on the target PC.*
- [ ] ◻️ Re-export Meruem (and Hisoka) with smooth shared normals to cut their vertex count ~3×.
- [ ] ◻️ **IP:** names, characters and Killua's model are Hunter x Hunter IP. Fine for a personal prototype; a commercial release needs original content (GDD §1). The created Hunter's body, the props and the swamp beast are already original.

---

## Done ✅

- Progression service: uncapped attributes with diminishing returns, mastery with milestones, central and validated
- Fatigue: immediate + accumulated, readiness, in-game rest only
- Drills: Lift Rack (Strength), Sprint Course (Speed/Endurance), Precision Pads (Coordination/Mobility), Aura Mat (Ten control)
- Aura awakening (gated by completed sessions), Ten toggle, Ren hold
- Combat: light/heavy with startup/active/recovery, block + parry, dodge with i-frames, mastery from quality, anti-spam
- Sparring rival with telegraphs, guard adaptation, punish windows; combat weakness report
- Save/load (versioned, sanitized, autosave), dashboard, HUD, FPS counter, 144 fps cap
- Killua as a Humanoid (Rigify → game rig export, Mixamo-matched reference pose, Foot IK) with 12 animations driven by gameplay
- EditMode tests for progression math, service and save round-trip
