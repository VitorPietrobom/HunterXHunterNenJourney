# Game sounds: what to record

Every sound the game plays has a folder in `Assets/_Project/Resources/Sfx/<Slot>/`.
Drop audio files in a slot's folder (WAV or OGG, any names) and the game uses them the next time it runs:
one picked at random each time, never the same file twice in a row. Empty the folder (or delete it)
and the game goes back to its built-in sound made in code.

The folders already hold free recordings (Kenney.nl and OpenGameArt, see the end) as placeholders.
Replace them with your own whenever you like; mixing yours and theirs in one folder works too.

## Export settings

- WAV, 44.1 or 48 kHz, 16-bit. **Mono** for anything in the world; stereo only for menus.
- No silence at the start (even 50 ms makes a hit feel late). A short fade at the end.
- Peak around -1 dB. The game sets each sound's volume itself.
- 3 to 5 takes of anything that repeats a lot (hits, steps, swings, grunts).
- The game nudges the pitch a little on every play, and some sounds are pitched further on purpose
  (heavy hits lower, fast weapons higher, deeper voices for big fighters), so record them at a natural pitch.

## Combat

| Slot | When it plays | Length | Ideas |
|---|---|---|---|
| `Hit` | Your blow lands (heavy ones play it lower) | 0.2-0.7 s | Pillow or raw meat punched, pitched down |
| `Slap` | Layered quietly on top of every hit: the contact | 0.1-0.4 s | Open hand on a leather jacket, towel snap |
| `Hurt` | You get hit | 0.2-0.6 s | Like `Hit`, duller |
| `Block` | A blow lands on a guard | 0.1-0.4 s | Forearm on a cushion, book on a padded table |
| `Parry` | A perfect parry | 0.3-0.8 s | Bright ring: spoon on a pan, knife sharpening |
| `GuardBreak` | A guard is smashed open | 0.3-0.6 s | Snapping a thick stick, celery |
| `Counter` | A counter-attack out of a parry or dodge | 0.3-0.6 s | A big hit plus a crack |
| `KO` | A fighter goes down for good | 0.8-1.3 s | Deep boom: slam a door, pitch down a lot |
| `Whoosh` | Swings, dodges, throws | 0.1-0.4 s | Stick or belt swung past the mic |
| `Tell` | A foe starts winding up an attack (a warning) | 0.2-0.4 s | Short bright ping |
| `Warning` | A foe winds up something that can't be blocked | 0.4-0.6 s | Low horn, a groan through a tube |

## Voices

| Slot | When it plays | Length | Ideas |
|---|---|---|---|
| `Effort` | Shouts on heavy attacks (you and fighters) | 0.2-0.7 s | "Hah!", "Hup!", "Ngh!" |
| `Pain` | A fighter or you get hurt | 0.3-0.8 s | Short "Ugh", "Agh" |
| `Down` | A fighter is knocked out | 0.5-1.2 s | Longer groan |
| `Growl` | A beast squares up | 0.5-1.5 s | Growl into a cup, pitched down |
| `Snarl` | A beast attacks | 0.3-1.0 s | Harsh, short growl |
| `Yelp` | A beast gets hurt or falls | 0.2-0.6 s | High yelp (pitched-up "yip") |
| `Howl` | Wolves out in the dark at night | 1.5-3 s | A howl, with lots of echo |
| `Voice` | Each syllable of dialogue (talking blips) | 0.05-0.1 s | Leave empty unless you want a different style |

## Moving

| Slot | When it plays | Length | Ideas |
|---|---|---|---|
| `Step_Grass` | Steps on grass, sand and dirt | 0.1-0.3 s | Dry leaves or a plastic bag squeezed |
| `Step_Wood` | Steps on docks, floors, bridges | 0.1-0.3 s | Heel on a wooden floor |
| `Step_Stone` | Steps on stone and tiles | 0.1-0.3 s | Shoe on a tiled floor, gravel |
| `Land` | Landing from a jump or fall | 0.2-0.5 s | Bag of rice dropped |
| `Cloth` | (spare: clothes rustling) | 0.2-0.6 s | Jacket rustle |

## Nen and training

| Slot | When it plays | Length | Ideas |
|---|---|---|---|
| `AuraSurge` | Raising Ren, a rival's aura flaring | 0.5-1.4 s | Deep "whoom" rising: synth or wind |
| `ChantDrum` | Each beat of the Jajanken chant (pitched up beat by beat) | 0.2-0.4 s | Taiko or hand drum |
| `TrainingGood` | A good rep (pitched to a scale on runs, so record one clean note) | 0.3-0.6 s | A bell or chime, one note |
| `TrainingPoor` | A sloppy rep | 0.1-0.4 s | Dull knock on wood |
| `TrainingMiss` | A missed target | 0.2-0.4 s | Low buzz |
| `Fanfare` | A session completed, a fight won | 0.8-1.5 s | A short triumphant phrase |

## Menus and trade

| Slot | When it plays | Length | Ideas |
|---|---|---|---|
| `UI_Click` | Any button pressed | 0.03-0.2 s | Tiny click (stereo fine) |
| `UI_Open` / `UI_Close` | The journal (Tab) opening / closing | 0.1-0.5 s | A book opening / closing |
| `UI_Confirm` | (spare: something accepted) | 0.2-0.8 s | Soft chime |
| `UI_Error` | Not enough Jenny, bag full | 0.2-0.6 s | Soft low "bonk" |
| `Coins` | Buying or selling | 0.3-0.8 s | A handful of coins |

## Where the placeholder recordings come from

- Kenney.nl: Impact Sounds, RPG Audio, Interface Sounds (CC0)
- OpenGameArt.org: "37 hits/punches" (CC0), "Swishes Sound Pack" (CC0), "15 vocal male strain/hurt/pain/jump
  sounds" (CC0), "Dog Snarl Grunt Grumble" (CC0), "Male Grunt/Yelling sounds" (OGA-BY/CC0),
  "11 male human pain/death sounds" by Michel Baradari (CC-BY 3.0), "2 High Quality Explosions" (CC-BY 3.0),
  "Spell Sounds Starter Pack" (CC-BY-SA 3.0)
