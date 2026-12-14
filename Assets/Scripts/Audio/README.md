# Audio: Adaptive Music and Footsteps

Music is **vertical layering**: one base loop always plays, and extra layers fade in when the listener is
near something that owns that layer (a creature type, a place, or the underground). Game code only uses
event names, so it doesn't care whether Wwise or Unity audio is playing.

## Setup

**Tools > Capstone > Audio > Set Up Adaptive Music In Open Scene** (`Editor/AudioSetup.cs`):

- creates or loads the event bank `Assets/Audio/Resources/AudioEvents.asset` (in Resources so runtime setup can load it),
- adds an `AudioManager` object and links the bank,
- adds a `BGM_landmark` `MusicChannel` to the Hanging Spire, a `CaveMusicChannel` (`BGM_cave`) to the
  `ProceduralWorld`, and `Footsteps` to the player body.

Other menu items:

- **Add Music Zone At Scene View** — an empty object with a box collider and a `MusicChannel`.
- **Relink Clips By File Name** — fills Unity clips in the bank from files in `Assets/Audio`.

## Scripts

| Script | Job |
| --- | --- |
| `AudioManager` | Singleton. Posts events, keeps layers in sync, computes each layer's weight every frame. |
| `AudioEventBank` | ScriptableObject: every event by name, plus creature type → layer mapping. |
| `MusicChannel` | Makes a layer audible near this object (or inside its `zone` collider). |
| `CaveMusicChannel` | `MusicChannel` that fades in by depth: on below the surface, fully on under the inner ceiling. |
| `RegionMusicChannel` | `MusicChannel` for a map region: a cylinder between two heights, fading out over `fadeDistance`. |
| `SceneAudioBoot` | When Scene_World loads, adds what Scene_Daniel has (see below). |
| `Footsteps` | Posts a left / right footstep each time a leg in `FirstPersonBody` plants. |
| `PlaceholderSynth` | Generates simple in-sync loops and blips so the system is audible without real assets. |

## Event bank

Each `AudioEventDef` has a `name`, a `kind`, clips, volume, pitch range, 3D settings, fade in / out times
and a placeholder synth voice.

- `MusicBase` — the main loop. Starting it starts every layer silently and in sync.
- `MusicLayer` — a loop in sync with the base; its volume follows nearby channels.
- `Sound` — a one-shot or looping effect, 2D or on an emitter.

`creatureChannels` map a Creature class name (e.g. `FuzzCreature`) to a layer with inner / outer radius.
The manager rescans for creatures every `creatureScanInterval`, so creatures need no audio code.

Current layers: `BGM_fuzzy` (FuzzCreature), `BGM_fluid` (FireEater), `BGM_cave` (underground),
`BGM_landmark` (Hanging Spire).

## Region music (replaces the base)

A layer with `replacesBase` on is region music: as it fades in, the base track fades out (Wwise Game
Parameter `BGM_basic` on the `basic_test` track, 100 = full). The other layers keep playing on top.
In Wwise the region tracks sit in the same 60 s segment as `basic_test` (120 BPM, E minor), so the
crossfade stays on the beat.

| Layer | Wwise track | Region |
| --- | --- | --- |
| `BGM_flowers` | `flowers_bubbles` (among flowers and bubbles) | Flower field |
| `BGM_hungrycave` | `hungry_cave` (hungry cave) | Cave under the forest |
| `BGM_island` | `mining_island` (mining island) | Crystal sky mining island |

The island track plays 6 dB quieter since 2026-12-07 (Daniel): its Volume in Wwise went from -3 to -9 dB
(`Default Work Unit.wwu`, MusicTrack `mining_island`). Wwise is not installed on the machine that made the change,
so the two generated banks (`GeneratedSoundBanks/Windows` and `Mac`, `Transmutation.bnk`) were not regenerated: the
track's volume value in them was changed in place (four bytes each, the float -3 to -9 in the track's record, id
605322820). Generating the banks from Wwise gives the same result and replaces that edit. Not checked by ear or by
loading the bank in Play yet; if Wwise sounds stop loading, restore the two `.bnk` files from git and regenerate.

## Scene_World

Scene_World has no audio objects of its own; `SceneAudioBoot` adds them when it loads, so rebuilding the
scene does not lose them: an `AkInitializer` (if missing), an `AudioManager` with the bank, an
`AkAudioListener` on the main camera (if missing), `ClimbMusicChannel` on the spire, `ClimbReachSound`
on the `HandClimber`, `Footsteps` on the body (if missing), and one `RegionMusicChannel` per region above.
The flower field and cave use the same shapes as the region titles (`RegionTitles.WorldMapRegions`);
the island is `WorldMapTerrain.IslandOffset` / `IslandRadius`, from 30 m below it upward.
Since 2026-12-09 it also adds the tutorial music for the underground tutorial the scene starts in, and holds
`PlayBGM` back until the player leaves it (see "Tutorial music" below).

## Tunnel creature layers and the conductor baton

`BGM_glim`, `BGM_maw`, `BGM_bell` are mapped to `GlimLantern`, `LureMaw`, `BellSnail`. In Wwise they are the tracks
`tunnel_glim` / `tunnel_maw` / `tunnel_bell` in `basic_test` (Volume RTPC on the Game Parameters of the same names, -6 dB),
with placeholder stems generated in code (60 s, 120 BPM, E minor pentatonic: high glass bells, a low throbbing E pedal,
soft kalimba plucks; `Originals/SFX/SFX/tunnel_*.wav`). Replace the wavs with real music and regenerate the bank. The same parts as MIDI (120 BPM, E minor, 30 bars): `Assets/Audio/MIDI/tunnel_glim.mid`, `tunnel_maw.mid`, `tunnel_bell.mid` (the Maw's continuous drone is written as held notes).

Tone Crate notes: Sound SFX `Crate_E/G/B/D/Thump` (Containers > SFX, 3D, Near_30m attenuation; generated placeholder
knock-and-bell tones E3 G3 B3 D4 and a low thump) with events `Play_Crate_*`, posted on the grid.

The baton uses two calls: `AudioManager.SoloLayer(name)` plays one layer alone (it goes to 1, every other layer and the
base duck to 0.12; null ends it) and `AudioManager.SetCreatureMuted(creature, true)` takes one creature out of the mix
(others of its type still count).

## Code API (`AudioManager`, all static)

```csharp
AudioManager.PostEvent("Play_Something", gameObject);         // play, 3D if an emitter is given
AudioManager.StopEvent("Play_Something", gameObject, 0.3f);    // stop with fade
AudioManager.PostEventOnGrid("Play_Something", gameObject, 2); // snap to the music grid (1 beat, 2 eighths, 4 sixteenths)
AudioManager.SetLayerWeight("BGM_cave", 1f);                   // override a layer; negative = back to automatic
AudioManager.GetLayerWeight("BGM_cave");
```

`PostEventOnGrid` drops extra calls in a slot that is already taken, and plays at once if no music runs.
Use it for musical sounds so they land on the beat.

## Backends

Set on the `AudioManager` (`backend`). Wwise is the default; if Wwise is not initialized (no `AkInitializer`
in the scene) it falls back to Unity with a warning.

**Wwise**

- Project: `CapstoneTeams_WwiseProject/`. SoundBank `Transmutation` is loaded on Start (`wwiseBanks`).
- `startEvent` `PlayBGM` is posted on Start and plays the base music.
- Each layer is a **Game Parameter (0–100) with the layer's name**. Inside the base music each layer has a
  music track whose volume follows that parameter. The manager sets the parameter to `weight × 100`.
- Beat callbacks from the music give the grid for `PostEventOnGrid`.
- Footsteps: `Play_Footstep_Left` / `Play_Footstep_Right`, random containers on the SFX bus.
- After changing the Wwise project, regenerate the `Transmutation` SoundBank.

**Unity**

The base and layers are synced looping AudioSources (`masterVolume`, `musicVolume`, `soundVolume`, optional
mixer groups in the bank). Events without clips use `PlaceholderSynth` voices (clock: `bpm`,
`beatsPerBar`, `bars` in the bank).

## Sound effects (`Assets/Audio/SFX`)

The clips are imported into Wwise (Containers > SFX, SFX Audio Bus) with events of the same names, so with the Wwise
backend they play through Wwise. **Tools > Capstone > Audio > Add Sound Effects (Assets/Audio/SFX)** also puts the
clips on the bank entries; those are only used by the Unity backend.

| Event | Clip(s) | Played by |
| --- | --- | --- |
| `Play_ShootTentacle` | `shootTenacles_D2`, `shootTenacles_F2` (one at random) | `TentacleTether.FireAt` when an arm sticks |
| `Play_TentacleNear` | `tenacles` (loop, 3D) | `creatureSounds`: on each `TentacleCreature` while the listener is within 14 m |
| `Play_LMB` | `LMB` | `PlayerCreatureInteractor`, a left click that interacts / uses |
| `Play_PickUp` | `pickUp_RMB` | `PlayerCreatureCarrier.BeginCarry` |
| `Play_Drop` | `drop_RMB` | `PlayerCreatureCarrier.Drop` and throws |
| `Play_BubblePop` | `bubble_pop` (3D) | `TrappingBubble.Pop` |

`BGM_tentacle` (track `tentacle` in `basic_test`) is the same music as a synced layer. It plays while a tentacle follows
the player's song, and `Play_TentacleNear` is silent meanwhile (`layerEvent` of the `creatureSounds` entry).

`creatureSounds` in the bank maps a Creature class name to a looping sound that plays on the creature while the
listener is near (fades in, fades out past 1.15 × radius); like music channels, creatures need no audio code.

### Tutorial music (`TutorialMusic`)

Wwise only. `Play_Tutorial` plays the `Tutorial` playlist: segment `Tutorial_Stems` (tracks intro_1..5, 14.375 s,
looping: each loop plays the files to their end and starts again at once) and then segment `Tutorial_Outro` (`intro_end.wav`, 5.625 s,
played whole). New stems and `intro_end` from Daniel on 2026-12-13; the outro's track and clip keep their old name `intro_loop`.

Put a `TutorialMusic` on any object (or turn on `playOnStart`). `Begin()` stops `PlayBGM` and starts the stems, all
silent; `Unlock(n)` / `UnlockNext()` fades stems 1..n in through Game Parameters `Tutorial_1`..`Tutorial_5` (they
stack); `Finish()` waits for the end of the running loop, then stops the stems and posts `Play_Tutorial_Outro`, and
`PlayBGM` starts again when the outro is done; `End()` stops at once. Code: `TutorialMusic.Instance.UnlockNext();`

The outro has its own event since 2026-12-09. The playlist would go on to the outro by itself, but the stems loop
without end and the Wwise Break action does not end a music playlist's loop (Daniel played it: the outro never came).
`Play_Tutorial_Outro` plays the segment `Tutorial_Outro` alone. `Finish()` follows the loop's position
(`GetPlayingSegmentInfo`) and makes the switch when less than about one frame of the loop is left, so the outro comes
in up to one frame early (the stems go quiet in 0.06 s, `handOverSeconds`; the outro is the full mix and carries on
from them). If the position cannot be read, the switch happens after about 30 frames wherever the loop is.

Stem 4 (`intro_4`) is 7 dB quieter (4 dB since 2026-12-09, 3 dB more on 2026-12-13, Daniel): the top of its `Tutorial_4` volume curve is -7 dB
instead of 0. The outro is the full mix file and is not changed by this.

Both changes are in the Wwise project. Since 2026-12-13 the banks are generated by Wwise 2025.1.6 (`WwiseConsole
generate-soundbank ... --platform Windows Mac`) instead of edited by hand, and `Play_Tutorial_Outro` is in the`nTransmutation` bank's inclusion list (`SoundBanks/Default Work Unit.wwu`); without it Wwise put the event in a bank of
its own that the game does not load.

The outro is posted on a child object, `Tutorial outro (runtime)` (2026-12-13). `Tutorial_Outro` sits inside the
`Tutorial` playlist, so stopping `Play_Tutorial` on the same object stopped the outro with it: the console showed
"outro ended 0.05 s after it was posted". This is the likely reason the ending was never heard before.

**Along the underground tutorial** (`TutorialMusicRoute`): five stems come in as the player progresses. The exit
isolates the choir, then plays `intro_end` before world audio returns. Nothing to
place: `SceneAudioBoot` adds "Tutorial music (runtime)" in Scene_World (at the place and turn of the group
"Underground Tutorial — Forest exit") and in the standalone `Scene_Tutorial` (at the origin; that scene also gets the
Wwise init, `AudioManager`, listener and footsteps this way, so the music can be tried without loading the world).

- The game music is held back (`AudioManager.HoldStartMusic`): `PlayBGM` does not start while the tutorial runs.
- Stems by where the player has got to, in the tutorial's own metres (boxes in the component, drawn as gizmos when
  it is selected in Play). They only go up; walking back takes nothing away.

  | Stem | Comes in |
  | --- | --- |
  | 1 | at the start (spawn, west half of chamber 1) |
  | 2 | the east half of chamber 1 (x over 12), up to the foot of the cliff |
  | 3 | chamber 2: the top of the cliff (x over 34, above +4.5) |
  | 4 | the Hollow: the last stretch of the approach tunnel (z under -46), the overlook and the cavern |
  | 5 (choir) | the exit ledge D6 (x under -29.5, above +2), the exit tunnel and the rest room |

- Near the top of the exit ramp (x under -30 and above +25.5, about 13 m before the tunnel mouth),
  `TutorialExitSequence` starts.
  - the game takes the controls (the controller's `ExternalMotion` hook; the view is turned along the tunnel and the
    mouse does nothing) and walks the player up the tunnel's centre line at 4 m/s;
  - over `choirIsolationSeconds` (2.2 s), stems 1–4 and Wwise sounds posted by `AudioManager` fade down. Stem 5
    (`intro_5.wav`, controlled by `exitChoirParameter`) stays on the running loop. On the next bar the stems stop and
    `intro_end` plays whole (since 2026-12-13, Daniel: leaving the cave plays intro_end); the same bar cues the white
    fade. If the bar cue does not arrive within 3.2 s, the outro and the white fade start anyway.
  - At the final meteor landing, `PlayBGM` starts and the world mix rises over `worldCrossfadeSeconds` (3 s);
    `intro_end` is not cut and rings out on its own. When there is no meteor, this happens as control returns.
  - An exit without a controller still calls `Finish()` and plays the full outro after the running loop. If the
    outro exceeds `finishTimeout` (20 s), the tutorial music fades and `PlayBGM` starts.
- To verify the mix, walk up the exit ramp in `Scene_World`, listen for the footsteps and accompaniment fading
  around the choir, then listen as the last meteor fragment lands and the camera cuts back to the player.
- A player who leaves the tutorial block some other way (a teleport) gets `End()`: no outro, the game music at once.
  A player who does not start inside the block, or a game not on Wwise, gets `PlayBGM` at once as before.
- Played once by Daniel (2026-12-09) with the first version: the stems came in, the outro did not (Break, see above).
- Played again by Daniel (2026-12-10) with the outro event: he still did not hear the ending. That session's
  Editor.log has no `[Audio]` warning (no failed post, no time-out), so either the exit was not reached as the route
  sees it or the outro was posted and not heard. Not settled: the console lines above are there to tell next time.
- 2026-12-13, in the Editor without a listener: walking onto the exit ramp posts the outro and it plays (segment
  position read back, 5.625 s long) instead of ending at once. Not heard yet. In those runs the Editor was not focused,
  and Wwise renders no audio while it is unfocused (`RenderDuringFocusLoss` off), so the outro ran slow and the
  20 s time-out fired; that does not happen with the Game view focused.

## Adding sound

- New layer: add a `MusicLayer` to the bank and a Game Parameter + track of the same name in Wwise, then
  either map a creature type in `creatureChannels` or put a `MusicChannel` in the scene.
- New sound effect: create a Wwise event, add a `Sound` entry of the same name, call `PostEvent` /
  `PostEventOnGrid`.
- The music is in E minor; keep musical effects in key and on the grid.
