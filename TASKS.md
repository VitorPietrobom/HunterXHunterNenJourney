# Hunter: Awakening — Task Board

*Execution checklist for Claude Code and the developer. The canonical priorities and scope live in [ROADMAP.md](ROADMAP.md). This file breaks the next work into small, verifiable tasks.*

## Working rules

1. Work from top to bottom. Do not start a lower-priority task while a higher-priority task is open, unless it is explicitly marked as a blocker.
2. **Do not invent a fix before reproducing the problem.** For playtest findings, record the exact location, steps, expected result and actual result first.
3. Improve existing features. New content must use existing areas, fighter/rival data, encounters, quest steps, villagers, items/shops, loot, wildlife or the Lua Hatsu API.
4. No new systems. If a task needs a new framework, subsystem or architecture, stop and move it to the Parked section in ROADMAP.md.
5. Keep saves compatible. Back up all three save slots before migration or progression testing. Never overwrite newer progress.
6. For every code task: inspect the existing implementation first, make the smallest change that solves the issue, add/update regression tests where practical, run relevant tests, and report exactly what was and was not verified.
7. Update this file when a task changes state. Do not mark something Done merely because code compiles or tests pass if the acceptance criteria require Play Mode verification.

## Status legend

- [ ] Todo
- [x] Done and verified to the level stated
- [!] Blocked; explain why in the task
- [~] In progress

---

## P0 — Play the current game before adding content

These tasks require a human in Unity Play Mode. Claude Code can prepare checklists, inspect code and fix reproducible issues, but must not claim that an unplayed flow has been validated.

### P0.1 — Prepare a safe test session
- **Owner:** Developer
- **Where:** Unity Editor, save-slot selection
- **Uses:** Existing three save slots and save files
- **Steps:**
  - [ ] Back up all three save files.
  - [ ] Choose a spare slot and start a genuinely new Hunter.
  - [ ] Record Unity version, build/Editor context and character choice.
- **Done when:** A new save is available for testing and all existing progress is backed up.

### P0.2 — Play the opening and record pacing
- **Owner:** Developer
- **Where:** Whale Cove, training grounds, arena
- **Uses:** Opening quest, gym drills, arena ladder, existing rewards
- **Steps:**
  - [ ] Start at the pier and follow the game without external instructions.
  - [ ] Record elapsed time to first drill, first arena fight and first meaningful reward.
  - [ ] Record any point where the next action is unclear.
  - [ ] Record any stretch of drills-only repetition or a stat gate that feels like grinding.
- **Done when:** Timings and friction points are written down with the quest, NPC, location or UI involved.

### P0.3 — Verify the new early quest order
- **Owner:** Developer
- **Where:** Whale Cove, arena
- **Uses:** Existing quest/step system and villager dialogue
- **Steps:**
  - [ ] Confirm "A Nobody from Whale Cove" is the opening main quest.
  - [ ] Confirm "Climbing the Ladder" is the main progression thread.
  - [ ] Confirm the Hunter Exam is optional and appears after Street Scrapper.
  - [ ] Confirm the Nen story begins from the Veteran Hunter encounter, not from passing the Exam.
- **Done when:** All four behaviors work in a new save without a progression blocker.

### P0.4 — Verify the two new arena fighters and old-save behavior
- **Owner:** Developer
- **Where:** Whale Cove arena
- **Uses:** Existing rival tier data, move sets, quest steps and save migration
- **Steps:**
  - [ ] Fight the Pier Boxer between Harbour Lookout and Sparring Rival.
  - [ ] Check that guarding, flurry and recovery windows communicate the intended counterplay.
  - [ ] Fight the Harbour Champion between Sparring Rival and Veteran Hunter.
  - [ ] Check that guard-crushing power strikes are readable and fair.
  - [ ] On a backed-up old save already past Sparring Rival, confirm neither fighter resets ladder progress.
- **Done when:** Both fights appear in the intended order, feel tactically distinct, and the old save retains its progression.

### P0.5 — Verify the first Woods trip
- **Owner:** Developer
- **Where:** Whale Cove pier, ferry, Woods lake/hermit
- **Uses:** Existing ferry, quest steps, villager dialogue and Woods area
- **Steps:**
  - [ ] Confirm "Across the Water" becomes available after Dock Brawler.
  - [ ] Talk to the ferry captain and confirm the hermit is mentioned.
  - [ ] Pay the 500 Jenny fare and travel to the Woods.
  - [ ] Find the hermit and confirm the quest advances.
- **Done when:** The player understands the reason for the trip, can reach the hermit and the quest completes correctly.

### P0.6 — Verify the Hunter Exam
- **Owner:** Developer
- **Where:** Exam registration, tunnel, swamp, tower
- **Uses:** Existing Exam sequence, checkpoints, beast encounters and rival move sets
- **Steps:**
  - [ ] Confirm application requires Strength 36, Speed 36, Endurance 36 and a win over Sparring Rival.
  - [ ] Complete the Marathon and check that the route and timer are understandable.
  - [ ] Complete the Wilds first wave and second wave led by the Swamp Alpha.
  - [ ] Fight the Seasoned Examinee in the Final Duel.
  - [ ] Test failure and retry behavior if practical.
- **Done when:** The full Exam can be completed; the harder waves are demanding but fair; failure and retry do not break progression.

### P0.7 — Verify conditional HUD and presentation fixes
- **Owner:** Developer
- **Where:** HUD during opening, combat and post-Nen play; Bag and arena camera
- **Uses:** Existing HUD, inventory icons, camera and audio slots
- **Steps:**
  - [ ] Confirm Nen controls are hidden before Nen discovery.
  - [ ] Confirm fatigue is hidden until tired, strain until it builds, and XP until XP exists.
  - [ ] Check inventory item pictures.
  - [ ] Check camera behavior when an opponent blocks the view.
  - [ ] Check opponent name-label height.
  - [ ] Listen to recorded sound slots and check relative volume.
- **Done when:** Each item is observed in context and any failure is recorded with reproduction steps.

### P0.8 — Verify the first Nen moment and continue beyond it
- **Owner:** Developer
- **Where:** Arena, Nen grounds and Kite's story interactions
- **Uses:** Existing Nen discovery quest, Kite dialogue, aura drills and Hatsu flow
- **Steps:**
  - [ ] Record elapsed time to the first Nen encounter.
  - [ ] Confirm the player understands why Nen has appeared.
  - [ ] Confirm Kite's explanation and the next objective are clear.
  - [ ] Continue far enough to verify the next main quest starts and can progress.
- **Done when:** The Nen reveal is understandable, the player knows what to do next, and no quest transition is blocked.

### P0.9 — Turn playtest observations into actionable issues
- **Owner:** Developer + Claude Code
- **Where:** This task board and ROADMAP.md
- **Uses:** Existing gameplay and code
- **Steps:**
  - [ ] For each issue, record: location, reproduction steps, expected behavior, actual behavior and severity.
  - [ ] Separate bugs from balance/pacing concerns and subjective preferences.
  - [ ] Promote only confirmed, actionable issues into P1 tasks.
  - [ ] Leave unconfirmed ideas as proposals, not commitments.
- **Done when:** Every playtest finding has a clear disposition and P1 contains only actionable work.

---

## P1 — Fix confirmed issues from the playthrough

**Do not pre-fill this section with speculative code changes.** Create one task per confirmed issue after P0.9.

Task template:

### P1.x — [Short, observable outcome]
- **Status:** Todo
- **Owner:** Claude Code / Developer / Both
- **Location:** [Scene, NPC, quest, screen or encounter]
- **Existing building block:** [Current system/data used]
- **Reproduction:** [Exact steps]
- **Expected:** [What should happen]
- **Actual:** [What happens now]
- **Implementation notes:** [Relevant files/classes after inspection; no guessed paths]
- **Acceptance criteria:**
  - [ ] [Observable result]
  - [ ] [Relevant regression test updated/added, where practical]
  - [ ] [Existing saves remain valid, if progression is affected]
  - [ ] [Play Mode verification completed, if behavior is visual/gameplay-facing]

### P1.1 — Fix the highest-severity progression blocker
- **Status:** Blocked until P0.9
- **Owner:** Claude Code + Developer
- **Location:** To be identified by playtest
- **Existing building block:** Existing quest steps, dialogue, rewards or area access
- **Done when:** The reproduced blocker is fixed, the intended route works in a new save, and relevant old-save behavior remains valid.

### P1.2 — Tune the biggest early-game pacing problem
- **Status:** Blocked until P0.9
- **Owner:** Claude Code + Developer
- **Location:** To be identified by playtest
- **Existing building block:** Existing training gains, fatigue, quest gates, arena rewards, Jenny and shops
- **Done when:** The specific observed grind or dead stretch is removed without bypassing the physical training progression.

### P1.3 — Audit Hunter License dependencies
- **Status:** [x] Done, verified by code audit and an EditMode test (18 Dec 2026). Not yet verified in a playthrough; that is P0.8.
- **Owner:** Claude Code
- **Location:** Quest prerequisites, villager dialogue conditions, ferry, shops and Nen/ants story path
- **Existing building block:** Existing quest conditions and dialogue/access checks
- **Steps:**
  - [x] Search code for License ownership checks and identify each use.
        Searched `Assets/_Project/Scripts` and `Editor` for `Quests.Licensed`, the unqualified `Licensed` inside
        `Quests.cs`, `licensed` and `LicenseXpBonus`. Also followed the story marks the Nen and ants path depends on
        (`SawNen`, `KiteTaught`, `AntsArc`) to where they are set.
  - [x] Classify each as optional reward/content or required progression.

        | Use | What it does | Class |
        |---|---|---|
        | `Combat/Encounter.cs:344` | +10% Hunter XP from fights (`HunterExam.LicenseXpBonus`) | Bonus |
        | `Core/Quests.cs` "hunter" quest (trigger and steps) | The optional exam side quest itself | Optional content |
        | `Core/Quests.cs` "nen" trigger: `SawNen \|\| Licensed \|\| IsAuraAwakened` | Licensed is an extra way in; `SawNen` comes from fighting the Veteran | Bonus (early entry) |
        | `Core/Quests.cs` "ants" trigger: `Licensed \|\| (aura && Veteran beaten) \|\| camp cleared` | Licensed is an extra way in | Bonus (early entry) |
        | `Core/Quests.cs` `KitePresent`: `SawNen \|\| KiteTaught \|\| Licensed \|\| aura` | Licensed is an extra way in | Bonus (early entry) |
        | `World/Villager.cs` (fisherman, captain, elder, generic pool) | Different lines for licensed Hunters | Flavour only |
        | `World/ExamBooth.cs`, `World/HunterExam.cs` | The booth prompt; no re-taking the exam once licensed | Optional content |
        | `UI/CheatMenu.cs` | Grant or remove the License for testing | Test tool |

        Indirect gates checked, none found:
        - The Hometown scene's Veteran Hunter has presence 25, above `QuestTracker.NenPresence` (20), so fighting him
          marks `SawNen`.
        - Kite's "nen_intro" beat needs `KitePresent`.
        - The Meditation Stone needs `KiteTaught`, which Kite sets.
        - Kite's "hunt" beat needs the ants quest active, and it sets `AntsArc`, which makes the camps appear.
        - The ferry routes (`Editor/PrototypeSceneBuilder.*.cs`) only charge a fare.
        - `Shop.cs` checks only Jenny.
  - [x] Fix any required story path that incorrectly depends on the License.
        Nothing to fix: no required path depends on it. Corrected the outdated class comment in
        `World/HunterExam.cs` that said passing the exam opens Nen and the ants.
  - [x] Add regression tests for the required path without a License.
        Added `License_IsNeverNeededForNenOrTheAnts` to `Tests/EditMode/ProgressionTests.cs`. It walks Veteran
        presence ≥ threshold → SawNen → Nen quest, Kite present, Kite's intro → aura awakened → the type quest → the
        ants rumour (only after the Veteran is beaten) → Kite's "hunt" beat → the camps awake, with no License at any
        point.
        To make Kite's beats and the threshold reachable from tests, added `Mentor.BeatReady(id, p)` and made
        `QuestTracker.NenPresence` public. Neither changes behaviour.
        **Evidence:** Unity Test Runner, EditMode, 18 Dec 2026 19:42: 69 passed, 0 failed, including
        `License_IsNeverNeededForNenOrTheAnts`.
- **Done when:** Main Nen and ants progression can be completed without passing the Hunter Exam; optional License benefits still work.
  The code says yes; P0.8 is where a playthrough confirms it.

### P1.4 — Tune early Jenny economy if playtest confirms a problem
- **Status:** Blocked until P0.9
- **Owner:** Claude Code + Developer
- **Location:** Arena rewards, job board, fishing, Trader, outfitter and ferry
- **Existing building block:** Existing rewards, loot tables, shops and Jenny
- **Done when:** Required early travel and useful purchases are affordable through normal play, without making money meaningless.

---

## P2 — Build and verify a standalone Windows version

### P2.1 — Inspect current build configuration
- **Status:** [x] Done by inspection (18 Dec 2026), started with the developer's OK while P0 was open. Two
  configuration issues need the developer's go-ahead to commit (see below). No build has been made; that is P2.2.
- **Owner:** Claude Code
- **Location:** Existing Unity project/build settings
- **Uses:** Existing Unity build configuration
- **Steps:**
  - [x] Inspect scenes included in the build and current platform settings.
        Checked in the editor: active target StandaloneWindows64, active build profile `Windows` (it uses the global
        scene list), backend Mono, scenes Hometown → TheWoods → ExamSite all enabled, Windows build support installed.
  - [x] Identify missing configuration or assets; do not introduce a new deployment framework.
        No new framework. Found:
        (1) The committed `ProjectSettings/EditorBuildSettings.asset` lists the old `TrainingSandbox` and `SampleScene`;
            only the uncommitted local copy has the right scenes.
        (2) `Assets/Settings/Build Profiles/` is untracked.
        (3) The build and the editor share the same save folder.
        (4) The git-ignored soundtrack (55 MB) is included in local builds.
        (5) The cheat menu ships in builds.
        (6) Runtime-created materials could be hit by shader-variant stripping.
        Checked and fine: no `UnityEditor` use in game scripts, editor and test assemblies are Editor-only, custom
        shaders load from `Resources`, the URP shaders found by name are used by materials, and file paths use
        `persistentDataPath`.
  - [x] Document the exact Editor steps needed to produce a Windows build.
        See [Docs/BUILD-WINDOWS.md](Docs/BUILD-WINDOWS.md).
  - [ ] **Developer decision:** commit `ProjectSettings/EditorBuildSettings.asset` and `Assets/Settings/Build Profiles/`
        (issues 1–2), so a fresh clone builds the right scenes. Until now these were deliberately left uncommitted.
        **Done 18 Dec** with the developer's go-ahead ("do what you can"): commit `5161b05`. Its message wrongly repeats
        the P2.1 description, but the content is the scene list and the build profile.
- **Done when:** A reproducible build procedure is documented and any code/configuration blockers are identified.

### P2.2 — Produce and test the Windows build
- **Status:** [~] In progress. Claude Code built it and checked it launches on the dev machine (18 Dec 2026). The
  rest needs the developer.
- **Owner:** Developer (Unity build) + Claude Code (fixes)
- **Location:** Windows standalone player
- **Uses:** Existing scenes, save/load and audio systems
- **Steps:**
  - [x] Build outside the Editor.
        Built 18 Dec 20:29 to `M:\UnityGames\Builds\HunterAwakening\` with `BuildPipeline.BuildPlayer`
        (StandaloneWindows64, the three scenes): **succeeded**, 0 errors, 299 MB, 10 min 54 s.
        The first attempt failed to compile: `UI/HudGui.cs` used the editor-only `GUIStyleState.scaledBackgrounds`. It is
        now under `#if UNITY_EDITOR`; that skin art only exists in the editor anyway.
        The 512 warnings are package shader noise (Sentis/AI inference), obsolete `FindObjectsSortMode` calls
        (`QuestTargets.cs`, `Ragdoll.cs`), and notes about Read/Write and collision pre-baking. None are errors.
  - [~] Launch on a clean test environment.
        Launched on the **dev machine only**, windowed at 1280×720. The title screen rendered correctly (scene, toon
        shading, menu, the active slot's card). The process kept responding, and Player.log has no errors or exceptions.
        **Not done:** a clean machine.
        Closing the build saved slot 1 (only the timestamp and +0.02 s play time). That's the normal save-on-quit, and
        the slot was restored from `M:\UnityGames\SaveBackups\2026-12-18\`.
  - [ ] Start a new save, travel between areas, save and reload.
  - [ ] Check audio and performance, especially the player model/hair.
- **Done when:** The standalone build launches and completes the tested loop without relying on the Unity Editor.

---

## P3 — Optional content proposals (not approved work)

Only promote an item here after P0/P1 shows a real need.

- [ ] **Night fishing contest against Kenji**
  - Location: Whale Cove pier, at night.
  - Availability: after the first arena fight.
  - Existing pieces: fishing interaction, villager dialogue, day/night state, quest steps and Jenny.
  - Reward: 400 J, paid once on a win.
  - Constraint: reuse the current fishing interaction; no new minigame or quest framework.
  - Promote only if the playtest shows the early activity/money loop needs it.

---

## Parked

- Any task requiring a new system or framework.
- Routine training builder, Ryu, dedicated Zetsu drill, Hatsu builder, co-op, new combat/AI architecture, new UI framework, procedural bounty generation or replacement economy framework.

## Session handoff notes

At the end of each Claude Code session, update:
- Tasks completed and the evidence (tests, build output or Play Mode observation).
- Files/classes changed.
- Tests run and tests not run.
- Any save migration or compatibility risk.
- The next single task to pick up.

Never claim a Play Mode or standalone-build check was performed unless a human actually ran it and recorded the result here.

### 18 Dec 2026 — Claude Code
- **Picked:** P1.3. All P0 tasks need a human in Play Mode, and P1.1, P1.2 and P1.4 are blocked until P0.9.
- **Done:** the License audit (see P1.3). No progression gate was found; one outdated comment was corrected.
- **Changed:** `Core/QuestTracker.cs` (`NenPresence` is now public), `World/Mentor.cs` (added `BeatReady`),
  `World/HunterExam.cs` (comment only), `Tests/EditMode/ProgressionTests.cs` (one new test).
- **Tests:** compiled with `dotnet build`; later, once the editor was back, the Unity EditMode run passed 69/69 (19:42).
- **Save risk:** none; no save data or quest steps changed.
- **Also done:** the build itself (P2.2, first two steps): fixed the editor-only `scaledBackgrounds` call in
  `UI/HudGui.cs` that stopped any build compiling. The build succeeded and launches to the title screen. Saves were
  backed up to `M:\UnityGames\SaveBackups\2026-12-18\`, and slot 1 was restored after the launch check.
- **Also done:** P2.1 (build configuration inspected, procedure in `Docs/BUILD-WINDOWS.md`), with the developer's OK
  while P0 was open. Committing the scene list and build profile awaits the developer's decision.
- **Next:** P1.3 is closed. Every open task Claude Code could do alone
  sits below the open P0 tasks (P2.1, inspecting the build configuration, is the first). Working rule 1 says to wait,
  so P2.1 only starts with the developer's OK. Otherwise the next step is the developer's P0.1–P0.2 playthrough.
