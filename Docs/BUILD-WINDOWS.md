# Building the Windows version

*Written for TASKS.md P2.1 on 18 December 2026, from the project's own build configuration (Unity 6000.6.0f1). No
build has been made from it yet; that is P2.2.*

## What the project is set up for

| Setting | Value | Where |
|---|---|---|
| Platform | Windows (StandaloneWindows64), the active build target | `EditorUserBuildSettings` |
| Build profile | `Windows`, active; uses the global scene list | `Assets/Settings/Build Profiles/Windows.asset` (not in git) |
| Scenes, in order | `Hometown`, `TheWoods`, `ExamSite` | `ProjectSettings/EditorBuildSettings.asset` (local copy, see issue 1) |
| Scripting backend | Mono | Player settings. Keep it: the Hatsu scripts run on MoonSharp, which relies on reflection that IL2CPP stripping can break. |
| Windows build support | Installed | `Editor/Data/PlaybackEngines/windowsstandalonesupport` |
| Product / company | `HunterXHunterNenJourney` / `DefaultCompany`, version 0.1.0 | Player settings |
| Window | Fullscreen window, 1024×768 default | Player settings |
| Editor-only code | Kept out of the game: `HunterAwakening.Editor` and the tests are Editor-only assemblies, and no game script uses `UnityEditor` | `.asmdef` files |
| Shaders | Custom shaders load from `Resources/Shaders` (always included). URP Lit, Unlit and Particles/Unlit, found by name at runtime, are each used by project materials, so they're included | |
| Files on disk | Saves, Hatsu scripts and Hatsu sounds live under `Application.persistentDataPath`, which works the same in a build | `SaveService`, `HatsuLibrary`, `HatsuSound` |

## Steps (in the Unity editor)

1. Back up the three save files first (see issue 3): copy
   `%USERPROFILE%\AppData\LocalLow\DefaultCompany\HunterXHunterNenJourney\hunter_awakening_save*.json` somewhere safe.
2. **File → Build Profiles**. Check that **Windows** is the active profile and that the scene list shows
   `Hometown`, `TheWoods`, `ExamSite`, all ticked, `Hometown` first.
3. Leave **Development Build** off for a normal build. Turn it on only to read logs or profile.
4. Click **Build** and choose an empty folder **outside** the project, for example `M:\UnityGames\Builds\HunterAwakening`.
5. Run `HunterXHunterNenJourney.exe` from that folder.
6. If something goes wrong, the build's log is `%USERPROFILE%\AppData\LocalLow\DefaultCompany\HunterXHunterNenJourney\Player.log`.

## Issues found

1. **The committed scene list is out of date.** `ProjectSettings/EditorBuildSettings.asset` in git still lists
   `TrainingSandbox` and `Assets/Scenes/SampleScene`. The working copy on this machine has the right three scenes, but
   it has never been committed. A fresh clone would build the wrong scenes, and travel would fail because the game
   loads `Hometown`, `TheWoods` and `ExamSite` by name. **Fix:** commit the local file (it's one of the files left
   uncommitted until now, so this needs the developer's OK).
2. **The Windows build profile isn't in git either** (`Assets/Settings/Build Profiles/`). It's harmless locally;
   commit it together with issue 1 so a fresh clone builds the same way.
3. **The build and the editor share saves.** Both use `LocalLow\DefaultCompany\HunterXHunterNenJourney`, so playing
   the build changes the same three slots as Play Mode. Back them up before testing. Don't change the company or
   product name to fix this: it would move the folder and existing saves would no longer be found.
4. **The soundtrack goes into this machine's build.** `Resources/Music` (55 MB of the copyrighted OST) is
   git-ignored but present here, and everything under `Resources` is included. That's fine for a private build;
   a build shared with anyone would need it removed or replaced.
5. **The cheat menu ships in the build** (`,` + `.`). That's useful for testers, but it's a decision to make before
   sharing a build.
6. **Effects built at runtime are the main visual risk.** Hatsu constructs, enemy move effects and signs create
   materials from code. If URP strips a shader variant they use, they can render wrong (for example pink) in the
   build while looking fine in the editor. Check them during P2.2.

## First build (18 December 2026)

- The first attempt failed: `UI/HudGui.cs` used `GUIStyleState.scaledBackgrounds`, which only exists in the editor.
  It's now inside `#if UNITY_EDITOR`.
- The second attempt succeeded: 0 errors, 299 MB, about 11 minutes, in `M:\UnityGames\Builds\HunterAwakening\`.
  The build includes the Unity AI inference package (Sentis, DirectML). The game doesn't seem to use it, so removing
  it could make builds smaller; check before removing.
- It launches to the title screen, and the log has no errors. Closing it saves the active slot, which is normal
  save-on-quit.

## What P2.2 should check in the build

- It launches from a folder outside the project, and the title screen shows.
- A new save in a spare slot: the opening, a training drill, an arena fight.
- Travel by ferry to the Woods and back (scene loading by name).
- Save (F5), quit, relaunch and load.
- Sound effects and music; aura and Hatsu effects (issue 6); frame rate, especially around Gon's hair mesh.
