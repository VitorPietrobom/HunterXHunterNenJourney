# Hunter: Awakening — Roadmap

*Rewritten 17 December 2026. The previous roadmap, with the full history and per-system notes, is kept in
[Docs/ROADMAP-archive-2026-12.md](Docs/ROADMAP-archive-2026-12.md).*

## Direction

**Make the game we have playable and fun before making it bigger.**

- Improve what exists. Fix it, polish it, tune it, and make it feel good.
- Grow the game only by **building on the blocks we already have**. New areas, enemies, quests, fighters,
  bounties and Hatsu abilities are welcome when they're made from existing systems: the area builder, rival
  tiers and move sets, the quest/step system, encounters, loot tables, shops, villagers, the Hatsu API.
- **No new systems for now.** No new combat system, no new UI framework, no routine builder. Anything like that
  goes to the *Later* list at the bottom and waits.
- Every change should make the game more playable for someone picking it up fresh.

## The building blocks we have

| Block | What it gives us |
|---|---|
| **Three areas** (Whale Cove, the Woods, the Exam site), area builder, ferry travel | New places and routes from the same builder |
| **Training**: gym drills, fatigue, readiness, before/after reports | The physical progression loop |
| **Combat**: light/heavy/dodge/parry/guard, Rock/Ko, lock-on, rival tiers with move sets, group turn-taking, ragdolls | Any number of new fighters from data |
| **Encounters, squads, the King's three phases** | New fights and bosses from data |
| **Nen**: discovery quest, Ten/Ren/Zetsu/Gyo/Ken, Water Divination, Kite's interview, aura looks | The heart of the game |
| **Hatsu**: Lua abilities, icons, conjured weapons and shields, sounds, HUD gauges | Unique powers per player |
| **Quests and steps, villagers with progress-aware lines, side quests, job board** | New goals without new code |
| **Items, loot pouches, the Trader, the outfitter, Jenny** | Rewards for anything we add |
| **Wildlife, day/night, ambience, music by mood, recorded sound slots** | A living world |
| **Save slots, dashboard (Progression, Guide, Hatsu, Quests, Bag), cheat menu** | Testing and readability |

## Now: ① Playable from a new save

Before anything else, the game has to work start to finish for someone who has never seen it.

- [ ] **Full new-save playthrough** (in a spare slot) from the pier to the first Nen fight and beyond. Note every
      confusing moment, stall and bug here. Repeat after each phase below.
- [ ] Keep up the bug-and-polish sweep: text that doesn't fit, labels, camera, sounds. (Ongoing since the fix wave.)
- [x] **The HUD shows only what matters right now.** Nen (aura gauge, technique chips, Ko/Hatsu keys) is hidden until
      it's discovered, fatigue until you're tired, strain until it builds, and the XP bar until there's some XP.
- [ ] Verify in play the fixes made "on paper": inventory pictures, camera sliding past a foe, foe label height,
      the recorded sound slots and their volumes.
- [ ] A **Windows build** that runs outside the editor, so others can play it. Check performance there
      (Gon's hair mesh is about 100k vertices).

## Next: ② An early game worth playing

The first hours are about growing up in Whale Cove and discovering Nen. The Hunter Exam is a goal for later,
not the first thing the game asks of you.

**Restructure the main path, using quests we already have:**
- [x] **The first main quest is no longer the exam.** "A Hunter's Dream" becomes a side quest the player can pick
      up when they're curious (the registration booth, villagers' talk). *Done: the opening is now "A Nobody from
      Whale Cove" (reach the grounds, train, beat the Rookie); "The Hunter Exam" appears after you beat the Street
      Scrapper; old saves are moved over once (`Quests.Migrate`). Not yet played from a new save.*
- [x] **The new early main thread: the street-fight ladder → your first Nen user → Kite.** Climbing the arena tiers
      (Rookie → Dock Brawler → Street Scrapper → Harbour Lookout → Sparring Rival → Veteran) *is* the early story,
      and a Nen user on the way up starts "A Power You Don't Understand".
- [ ] Nothing important is locked behind the License. The Nen path and the ants arc already open without it.
      Audit that this holds everywhere (quests, villagers' lines, the ferry, shops).

**More to do early, all from existing blocks:**
- [ ] More **side quests in Whale Cove** with the quest/step system and villagers: deliveries, races
      (Sprint Course timings), fishing challenges, arm-wrestling rematches, helping at the harbour.
- [ ] More **arena fighters** as rival tiers with their own move sets and names, between the existing ones, so
      the ladder has a steady rhythm of new opponents. *Started: the Pier Boxer (guards everything; punish his
      recovery, vary your attacks) and the Harbour Champion (the last fighter without Nen before the Veteran).
      They still use the default body.*
- [ ] **Odd jobs and the job board** paying enough Jenny to make the Trader, outfitter and ferry matter early.
- [ ] **The Woods earlier and richer** (wildlife, the hermit, the glade, wolves at night) as the first trip away
      from home, before the ants rumour starts. *Started: "Across the Water" sends you to the hermit once you've
      beaten the Dock Brawler, and the ferry captain mentions him.*
- [ ] Small **rewards for exploring**: hidden pouches, viewpoints, a villager who comments on what you've done.

**Pacing targets** (to check in the playthrough):
- First fight within about 5 minutes.
- First Nen moment around 25 to 40 minutes, after a few arena wins.
- Something new to do every few minutes; no stretch of drills-only grinding.

## Then: ③ A Hunter Exam that's an achievement

The exam is optional and hard: something you choose to take on when you feel ready. It gives a real advantage
but nothing you can't progress without.

- [x] **Raise the bar to apply**: Strength, Speed and Endurance 36 (was 28; about 15 perfect sessions each) and a win
      over the Sparring Rival (was the Street Scrapper).
- [x] **Harder phases, built from what's there** *(first pass, not yet played)*:
  - The Marathon: a tighter clock, the tunnel and swamp as obstacles, candidates who drop out around you.
    *The clock follows the entry bar's running speed, so the higher bar already tightened it.*
  - The Wilds: more beasts and tougher groups (existing beast and wolf encounters), maybe at night.
    *Done: a second wave behind a Swamp Alpha (bigger, power strikes), +75 s on the clock.*
  - The Final Duel: a real rival with a full move set (feints, guard breaks, Ren).
    *Done: the examinee strings three-hit combos and throws guard-crushing power strikes.*
  - Optionally a fourth trial from existing pieces, such as a survival round in the tower, or a duel against
    another candidate's Nen.
- [ ] **What the License gives** stays a bonus, not a gate: more XP from fights, better pay from jobs, villagers'
      respect, access to harder fights and bounties (see ⑤).

## Then: ④ How it feels

The things you do most should feel the best.

- [ ] **Combat feel**: stronger hit feedback (pause on impact, knockback, camera), better attack and hit-reaction
      timing, clearer telegraphs. Fix the clumsy-looking animations (feet in the sprint, the fighting stance).
- [ ] **Rival personalities from move sets and AI settings**, not a new AI: Killua fast and hit-and-run, a
      patient counter-puncher, an unpredictable brawler.
- [ ] **Training feel**: drills that read clearly, satisfying feedback, and less repetition (rotate which drills
      give bonus gains, short daily challenges).
- [ ] **Sound**: balance the recorded slots, add your own recordings over time (see
      [SOUNDS.md](Assets/_Project/Audio/SOUNDS.md)), give world sounds a position and distance, add echo in
      the tunnel and the castle.
- [ ] **UI**: keep it readable at a glance. One style everywhere, nothing cut off, nothing hidden that you need.

## Later: ⑤ More of the world, on the same blocks

Once ① to ④ are in good shape:

- [ ] **New areas** made with the area builder (a city, a mountain, Heavens Arena–style towers) reached by
      ferry or airship.
- [ ] **New enemies and bosses** from rival tiers, move sets, encounters and Lua-scripted abilities.
- [ ] **Bounties**: quests generated from existing enemies and places, offered on the job board (and a Hunter
      Portal for licensed Hunters once it's worth it).
- [ ] More arcs that start as a rumour, using the same quest pattern as the ants.
- [ ] Friendly NPCs with lines (Killua, Kurapika) who start quests.

## Parked (new systems: not now)

These are good ideas that would add new systems. They wait until the game above is playable and fun.

- Routine training (order, sets and rest set up in advance) and its builder UI.
- Ryu, and a dedicated Zetsu drill.
- A data-driven Hatsu builder (effect + condition + cost + vow).
- Porting the UI to UI Toolkit; key rebinding.
- Capability-gated routes and the GDD's Hunter's Haven hub regions.

## Keep in mind

- **IP**: names, characters, Killua's model and the soundtrack belong to Hunter x Hunter. That's fine for a
  personal game that isn't sold. Anything public would need original replacements.
- **Saves**: you play between work sessions. Back up all three slots before any test, and never overwrite
  newer progress.

## MVP definition of done (GDD §13)

| # | Criterion | Status |
|---|-----------|--------|
| 1 | Player trains and sees a measurable improvement | ✅ |
| 2 | Improvement changes movement or combat | ✅ |
| 3 | Training too hard has a visible cost | ✅ |
| 4 | Technique execution matters independently of stats | ⚠️ Needs the playthrough to confirm it feels that way |
| 5 | Opponent reveals a weakness the player can train | ✅ |
| 6 | Returning after training produces a different encounter | ⚠️ Mechanically true; not yet played end to end |
| 7 | Feedback explains what happened and why | ✅ |
| 8 | Save/load preserves progression | ✅ |
| 9 | Closing the game grants no progress | ✅ |
| 10 | Ordinary enemies don't scale with the player | ✅ |
