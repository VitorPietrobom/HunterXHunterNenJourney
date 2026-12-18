# Hunter: Awakening — Roadmap

*Updated 18 December 2026. The execution checklist is in [TASKS.md](TASKS.md). The previous roadmap and full per-system history are kept in
[Docs/ROADMAP-archive-2026-12.md](Docs/ROADMAP-archive-2026-12.md).*

## Direction

**Make the game we have playable and fun before making it bigger.**

- Improve what exists: fix, polish, tune and make it feel good.
- Build new content only from existing pieces: the three areas and area builder, arena fighters and rival tiers,
  existing encounters, the quest/step system, villagers, items and shops, loot tables, wildlife, and the Lua Hatsu API.
- **No new systems for now.** No new combat system, UI framework, routine builder, co-op, Ryu system, or replacement quest/economy framework.
- Every task must name what changes, where it changes, which existing building block it uses, and how we know it is done.
- Work top-down. Do not start lower-priority content while a higher-priority validation task is still open, unless a concrete blocker requires it.

## Existing building blocks

| Block | Use it for |
|---|---|
| Whale Cove, the Woods, Exam site, area builder and ferry | Locations, routes, landmarks and exploration |
| Training drills, attributes, fatigue, strain, readiness and reports | Physical progression and training goals |
| Arena, rival tiers, move sets, combat telegraphs and group encounters | Fighters, fights and combat tuning |
| Quest/step system and progress-aware villagers | Main and side quests, introductions and story beats |
| Wildlife, encounter squads and boss phases | Enemy groups and boss encounters |
| Items, loot pouches, Trader, outfitter and Jenny | Rewards, costs and economy tuning |
| Nen progression, Kite's interview and Lua Hatsu API | Nen story beats and player abilities |
| Existing HUD, dashboard, Guide, Bag, Hatsu and quest log | Readability and presentation improvements |
| Day/night, ambience, music and recorded sound slots | World atmosphere and audio polish |
| Existing save slots, migration and automated tests | Backward compatibility and regression coverage |

---

## Now — ① Validate the game that exists

**This is the immediate priority. No more content additions until this pass has been played.**

- [ ] **Complete a new-save playthrough in a spare slot**, starting at the Whale Cove pier and continuing through the first Nen encounter. Continue far enough to verify that the post-Nen quest path still progresses. Record observations in this section or in a dated playtest note.
  - Building blocks: existing save slots, opening quests, arena ladder, Nen quest and existing areas.
  - Done when: the whole route is completed without a progression blocker, and every confusing interaction, bug, grind or dead end is recorded with its location and reproduction steps.
- [ ] **Measure early-game pacing during that playthrough.**
  - Record elapsed time to first training drill, first arena fight, first meaningful reward, first trip to the Woods, first Nen encounter and first use of Nen.
  - Record every stretch where the player has no clear next action, repeats drills only to satisfy a gate, or cannot afford an obvious progression cost.
  - Targets to evaluate, not blindly enforce: first fight within about 5 minutes; first Nen moment around 25–40 minutes; a meaningful new activity every few minutes.
  - Done when: timings and friction points are written down and each problem has a proposed change or an explicit decision to keep it.
- [ ] **Verify the six December 18 changes in Play Mode.**
  - Confirm the opening main quest is "A Nobody from Whale Cove", the arena ladder is the main thread, and the Hunter Exam is an optional side quest unlocked after Street Scrapper.
  - Confirm Pier Boxer and Harbour Champion appear in the correct ladder positions, their move sets create distinct fights, and an old save already past Sparring Rival is not sent backwards.
  - Confirm "Across the Water" appears after Dock Brawler, the captain points to the hermit, and the 500 Jenny ferry trip reaches the intended Woods location.
  - Confirm the harder Exam's second Wilds wave, Swamp Alpha and Final Duel opponent are challenging but fair.
  - Confirm the HUD hides Nen controls before discovery, fatigue until tired, strain until it builds, and XP until XP exists.
  - Done when: each behavior has been observed in Play Mode on a new save; save migration is also checked on a backed-up old save.
- [ ] **Verify the earlier visual/audio fixes in Play Mode.**
  - Check inventory pictures, camera sliding past an intervening opponent, opponent label height, recorded sound slots, and volume balance.
  - Done when: each item is checked in context and any failure is recorded with reproduction steps.
- [x] **Audit that the Hunter License is never a progression gate.** *Done 18 Dec 2026 by code audit and an EditMode
  regression test (69/69 passing): no gate found. The new-save playthrough (TASKS.md P0.8) confirms it in play.*
  - Inspect quests, villager dialogue, ferry access, shops, and the Nen/ants story path.
  - Building blocks: existing quest prerequisites, dialogue conditions and area access.
  - Done when: every required story path works without the License; License rewards remain bonuses only.
- [ ] **Verify save compatibility and the three save slots.**
  - Back up all three slots before testing. Check a pre-migration save, a save already past Sparring Rival, and a new save.
  - Done when: old progress is preserved, no quest rewards are paid twice, and the player is not pushed backwards in the arena ladder.
- [ ] **Keep the bug-and-polish sweep active.** Fix only concrete issues discovered during the playthrough: clipped text, broken prompts, camera obstruction, misplaced labels, missing sounds and progression blockers.
  - Done when: every reported issue has a reproduction case and a regression test where practical.
- [ ] **Produce a Windows standalone build.**
  - Use the existing Unity project/build configuration; do not introduce a new deployment system.
  - Test launch, save/load, scene transitions, audio and performance outside the Editor. Pay particular attention to Gon's roughly 100k-vertex hair mesh.
  - Done when: a clean machine can launch the build, start a new save, travel between areas, save and reload without the Unity Editor.

## Next — ② Fix the early-game problems found in the playthrough

**Only schedule tasks that the playthrough demonstrates are needed.** Do not add content just to fill the roadmap.

- [ ] **Fix the single biggest early progression stall first.**
  - Location: whichever step in Whale Cove, the arena ladder, ferry/Woods trip or Nen introduction the playthrough identifies.
  - Building block: existing quest steps, villager lines, arena rewards, items and Jenny.
  - Done when: a new player can identify the next action without external instructions, and can afford required costs through the intended activities without repetitive grinding.
- [ ] **Tune the opening training requirement if it causes dead time.**
  - Location: Lift Rack, Sprint Course, Precision Pads and "A Nobody from Whale Cove".
  - Building block: current drill difficulty, stat gains, fatigue/readiness and quest steps.
  - Done when: the player learns each relevant drill, sees a measurable improvement, and reaches the Rookie fight without a drills-only grind.
- [ ] **Tune the arena ladder's rewards and fight spacing.**
  - Location: arena post and the Rookie → Veteran Hunter progression, including Pier Boxer and Harbour Champion.
  - Building block: rival tier data, move sets, existing reward and quest-step systems.
  - Done when: each opponent teaches or tests a distinguishable behavior, the player has a sensible reason to fight the next opponent, and reward/cost balance supports progression.
- [ ] **Tune the first Woods trip if the playtest shows friction.**
  - Location: pier, ferry, hermit by the lake and "Across the Water".
  - Building block: existing ferry, quest steps, villager dialogue and Woods landmarks.
  - Done when: the player understands why they are going, where to find the hermit, what the trip costs and what to do next.
- [ ] **Tune early Jenny flow.**
  - Location: arena rewards, deliveries/job board, fishing, Trader, outfitter and ferry.
  - Building block: existing quest rewards, loot tables, shops and currency.
  - Done when: ordinary early activities provide enough Jenny for intended purchases and travel, without making money irrelevant.
- [ ] **Add one concrete Whale Cove side quest only if the playthrough exposes a real gap.**
  - Candidate: a night fishing contest against Kenji at the pier, paying 400 J on a win.
  - Location: pier/fishing spot; start from Kenji's existing villager interaction after the player has completed the first arena fight.
  - Building block: existing fishing interaction, quest/step system, day/night state, villager dialogue and Jenny reward.
  - Done when: the contest can be started and completed using the current fishing and quest interactions, pays 400 J exactly once, and does not require a new minigame or quest framework.
  - Status: proposed, not committed; implement only if playtesting identifies a need for a stronger early money/activity loop.

## Then — ③ Make the Hunter Exam a fair achievement

The Exam is optional and hard. Its difficulty must come from the current movement, encounter and fighter systems, not arbitrary damage spikes.

- [x] Raise the entry bar to Strength, Speed and Endurance 36 and require a win over the Sparring Rival.
- [x] Make the Wilds trial a second wave behind a Swamp Alpha, adding 75 seconds to the clock.
- [x] Make the Final Duel examinee use three-hit combos and guard-crushing power strikes.
- [ ] **Playtest the entire Exam from application to License award.**
  - Location: registration booth, tunnel Marathon, swamp Wilds and tower Final Duel.
  - Building block: existing Exam sequence, checkpoints, beast/wolf encounters and rival move sets.
  - Done when: all three trials can be completed, failure/retry works, the player understands why they failed, and the difficulty is demanding without relying on unavoidable damage or unclear rules.
- [ ] **Audit the License reward.**
  - Location: post-Exam rewards, arena, job board and villager dialogue.
  - Building block: existing reward modifiers, quest conditions, jobs and dialogue.
  - Done when: License benefits are useful bonuses, but no required Nen or ants progression depends on passing the Exam.

## Then — ④ Improve the feel of the things players do most

- [ ] **Fix the most visible animation problems.**
  - Location: player and arena-fighter locomotion, especially sprint foot placement and fighting stance.
  - Building block: existing Animator controllers, animation clips and procedural animation layer.
  - Done when: feet do not visibly slide or float during ordinary movement and the fighting stance reads clearly at gameplay camera distance.
- [ ] **Improve combat impact and readability.**
  - Location: arena fights and ordinary enemy encounters.
  - Building block: existing hit pause, knockback, camera response, hit reactions, damage feedback and telegraphs.
  - Done when: light/heavy hits, blocks, parries, perfect dodges and guard breaks are distinguishable without obscuring control.
- [ ] **Give existing rivals distinct personalities through data and move sets.**
  - Examples: Killua remains fast and evasive; Pier Boxer relies on guard and recovery windows; Harbour Champion pressures with guard-crushing strikes; another existing tier can favor patient counters.
  - Building block: rival tier settings and existing combat AI.
  - Done when: a player can describe the tactical difference after fighting each rival; no new AI architecture is introduced.
- [ ] **Reduce later training repetition only where testing shows it.**
  - Location: existing gym drills and daily training loop.
  - Building block: current drill difficulty, bonus gains, fatigue and quest challenges.
  - Done when: players have meaningful choices between existing drills and recovery, without a routine builder or new training framework.
- [ ] **Balance the recorded sound slots.**
  - Location: menus, combat impacts, voices and world ambience.
  - Building block: current sound slots, recorded clips, audio sources and mood music.
  - Done when: no common sound masks dialogue or other important feedback, and positional sounds attenuate sensibly with distance.
- [ ] **Finish UI consistency checks.**
  - Location: HUD, dashboard, Guide, Quests, Bag, Hatsu, pause/settings, title, dialogue and shops.
  - Building block: current IMGUI/HudGui styling and screens.
  - Done when: text is readable, no content is clipped at supported resolutions, and required information is visible when it becomes relevant.

## Later — ⑤ Expand the world using the same building blocks

Do not start this section until the new-save route, major progression gates and core feel have been validated.

- [ ] **More Whale Cove side quests** such as races, fishing challenges, arm-wrestling rematches and harbour help.
  - Building block: quest/step system, Sprint Course timings, fishing, arm-wrestling interaction and villager dialogue.
  - Done when: each quest has a clear giver, objective, location, reward and one-time completion behavior.
- [ ] **More arena fighters** where a real pacing gap remains.
  - Building block: rival tier data, existing move sets and arena quest steps.
  - Done when: each fighter has a tactical identity, an appropriate reward and a place in the ladder without breaking old saves.
- [ ] **More Woods exploration rewards.**
  - Building block: current area builder, hidden pouches, viewpoints, loot and progress-aware villagers.
  - Done when: each reward is discoverable in-world and does not require a new tracking system.
- [ ] **New enemies or bosses.**
  - Building block: existing rival tiers, move sets, encounter squads, loot tables and Lua Hatsu abilities.
  - Done when: they can be configured through the existing encounter/fighter data and use current combat behavior.
- [ ] **Bounties on the existing job board.**
  - Building block: quest/step system, existing enemies/areas, loot and Jenny.
  - Done when: each bounty has a named target/encounter, location, reward and completion condition; no procedural quest generator is introduced.
- [ ] **More rumor-led story arcs and friendly NPC quest givers.**
  - Building block: current quest pattern and progress-aware villager lines.
  - Done when: each arc can be followed through existing quest steps and dialogue.

## Parked — new systems, not now

- Routine training with pre-arranged sets/rest and its builder UI.
- Ryu or a dedicated Zetsu drill.
- A data-driven Hatsu builder (effect + condition + cost + vow).
- Co-op or multiplayer.
- A new combat system or AI framework.
- A new UI framework, UI Toolkit port or key-rebinding system.
- Capability-gated routes and new hub-region architecture.
- Procedural quest/bounty generation or a replacement economy framework.

## Safety and project constraints

- **Saves:** back up all three slots before testing. Never overwrite newer progress. Preserve old saves and migration behavior.
- **Scope:** if a task cannot be implemented with the current building blocks, move it to Parked instead of quietly adding a system.
- **IP:** this is a private, non-commercial Hunter x Hunter fan project. Public distribution would require original replacements for protected names, characters, models and music.

## MVP definition of done

| # | Criterion | Status |
|---|---|---|
| 1 | Player trains and sees a measurable improvement | Mechanically implemented; verify in full playthrough |
| 2 | Improvement changes movement or combat | Mechanically implemented; verify it is perceptible |
| 3 | Training too hard has a visible cost | Mechanically implemented; verify in play |
| 4 | Technique execution matters independently of stats | Needs playtest |
| 5 | Opponent reveals a weakness the player can train | Implemented; verify advice is useful |
| 6 | Returning after training produces a different encounter | Mechanically implemented; verify end to end |
| 7 | Feedback explains what happened and why | Implemented; verify player comprehension |
| 8 | Save/load preserves progression | Automated coverage exists; verify old and new saves |
| 9 | Closing the game grants no progress | Implemented |
| 10 | Ordinary enemies do not scale with the player | Implemented |
