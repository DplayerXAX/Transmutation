# Landmarks

Large built places in the generated world that reward exploring with **seeds** and **inscriptions**
(glyphs). Landmarks are architecture, not creatures. There is one so far: the **Hanging Spire**.

## Setup

**Tools > Capstone > Landmarks > Add Hanging Spire To Open Scene** (`Editor/LandmarkSetup.cs`) creates the
materials in `Assets/Materials/Landmarks/`, adds a `HangingSpire` linked to the `ProceduralWorld`, and adds
`SteleInscriptions` to the Meditation object (if there is one) so learned glyphs show on the steles.

**Tools > Capstone > Landmarks > Reset Landmark Progress (Seeds And Glyphs)** clears the saved progress.

## Editing landmarks in the Scene view

The landmarks are still built by code, but they also show while editing (`Editor/LandmarkScenePreview.cs`,
toggle **Tools > Capstone > Landmarks > Show Landmarks In Scene View**, on by default). The `HangingSpire` and
`BoneKiln` objects in the scene are handles: each is copied onto an unsaved preview object named
`[Preview] ... (not saved)` and built there with the same code as in Play mode, without the creatures and the
kiln's children (they roam anyway). Clicking the preview selects the handle. Previews are removed before Play mode
and never saved.

- **Placement > Place At This Object**: the landmark uses the sinkhole nearest to its object (the kiln skips the
  spire's) instead of `preferredDistance`. Move the object and the preview follows; it is rebuilt when the mouse
  is let go. **Tools > Capstone > Terrain > Make Scene Editable** turns this on and puts both handles where the
  landmarks stand now, so nothing moves until you move it.
- **Move Its Sinkhole Under This Object** (inspector button, saved terrain only): moves that sinkhole in the
  saved layout to the handle, rebuilds the world and the landmark. Sculpt edits are kept. Ctrl+Z does not undo it.
- Inspector changes (height, seed, ledges...) rebuild the preview too. Only move the handles; turning them does
  nothing (the door still faces the spawn).
- `BuildPreview()` on both components builds in edit mode; `LandmarkShapes.Discard` destroys safely in both modes.

## Hanging Spire

`HangingSpire` waits until `ProceduralWorld.LayoutReady`, picks a sinkhole and builds around it:

- **Outside:** a huge hollow spire with a door, slit windows, a jagged crown and ledges spiralling up. The
  whole wall is steep enough for `HandClimber`.
- **Top:** a beam spans the crown with a **seed** above its middle.
- **Inside:** the hollow core is the sinkhole shaft. A `ShaftDraft` trigger slows the fall with an updraft.
- **Below:** an upside-down twin hangs from the inner world's ceiling under the same hole. The player drops
  out of its mouth onto an **inscription**. The same glyph stands over the door.

Settings:

- Placement: `preferredDistance` (picks the sinkhole whose distance from spawn is closest, default 85 m)
  or `sinkholeOverride`.
- Shape: `seed`, `height` (72), `ledgeCount`, `windows`, `hangingLength` (share of the inner world's
  height), `halo`.
- Rewards: `seedId`, `glyphId`.
- Materials: spire, inner spire, glyph, seed (shader `Assets/Shaders/Landmarks/SpireStone`).

## Scripts

| Script | Job |
| --- | --- |
| `HangingSpire` | Builds the landmark from the world's sinkhole and column heights. |
| `LandmarkShapes` | Mesh builders: hollow spire (`SpireShape` radius functions), ledges, beams, halos, glyph strokes, seed pods. |
| `LandmarkPickup` | A seed or inscription taken by touching it. Hovers, turns, and does not come back once taken. |
| `LandmarkProgress` | Static save of collected seed and glyph ids (`Reflection/landmarks.json`). Raises `Changed`. |
| `LandmarkGlyphs` (in `LandmarkProgress.cs`) | Stroke data for each glyph id; makes up a simple glyph for unknown ids. |
| `LandmarkToast` | Short fading text low on screen ("A seed.", "The sign settles somewhere in your mind."). |
| `ShaftDraft` | Trigger with a gentle updraft so the player falls slowly. |
| `SteleInscriptions` | On the Meditation object: carves each learned glyph high on a reflection-space stele. |

## Links to other systems

- **World:** needs a `ProceduralWorld` with at least one sinkhole (`SinkholeCentre`, `ColumnHeights`).
- **Climbing:** designed to be climbed with `HandClimber`.
- **Meditation:** learned glyphs appear on the steles.
- **Audio:** the audio setup menu adds a `MusicChannel` (`BGM_landmark`, 15–70 m) to the spire.

## Bone mother wedged in a crack (Scene_World)

In Scene_World she does not lie on the ground round her sinkhole: `WorldMapTerrain.MotherPose` (or `BoneKiln.crackPose`
when filled in) gives her spine as world points, skull end first. At build each point is moved to the middle between the
rock walls at its height and leaned a little on one wall, then the other; ribs brace along both halves of the body, the
neck and tail go down the canyon floor fissure. `BoneKiln.UseCrackPose = false` restores the sinkhole dive. Check:
`-executeMethod MotherCrackProbe.Run -motherOut name` in an isolated copy (gaps, buried bones, pictures in
ArtCaptures/MotherCrack). Ribs are shortened to the room they have (or left out) and no bone scraps are scattered. Known limits: a few rib pieces sway into rock; the awakening launch from the crack is not tested.
Bone children skip their Update while more than 110 m from the camera, unless flying (2026-12-06, frame cost).

## Bone mother's ground scar (BoneScar)

Tools > Capstone > Landmarks > Bone Mother > Carve Ground Scar carves a long torn trench through her hole into the
saved terrain (Editor/BoneScarSetup.cs). The shape and a backup of the changed terrain live on the Bone Scar component
of the Bone Kiln object; Remove Ground Scar puts the terrain back. In Play mode the scar glows along its floor, grows
inner-world decor on its walls and down the shaft, and fire bubbles rise from vents deep in it (her nests on the open
ground switch off). Toggles: `dress`, `bubblesFromCrack`, counts of vents and growths.


### Bone mother heat-color update cost

`BoneKiln.StepHeat` still updates fuel, warmth and heat-source queries on the original schedule. Surface colors are applied on the first update, when warmth changes, or when the bone renderer count changes; an unchanged state reuses its existing property blocks. This avoids traversing and rewriting every cold bone's material colors each frame. Cold initialization, unchanged-state skipping, warming and cooling color restoration are checked in `ArtCaptures/OysterForest/HeatColorCacheValidation.txt`. The change does not throttle rib movement, heat consumption, awakening or carry/capture logic.
