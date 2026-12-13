# World Look: Decorations, Harvest, Terrain Shading, Sky

How the generated world looks: the lit line shading on the ground, procedural decorations, pickable cave
fruit and flowers, and the skybox. The terrain shape itself is in `Scripts/MarchingCubes`.

## F8 world debug menu

In `Scene_World` Play mode and development builds, **F8** opens the debug panel and shows Asura territory
coverage. The **Territory** button toggles coverage for both the Basilt battlefield and the tower ruins.
**F8** or **Esc** closes the panel. Gameplay input is blocked while using the panel, and the world keeps running.

| Button | Destination |
| --- | --- |
| Tutorial Start | The first underground chamber, facing east along the tutorial |
| Forest | The surface clearing just past the tutorial exit |
| Sky Island | The central crystal mining island |
| Asura | The central shelf of the full-scale Basilt battlefield |
| Mushroom | The floor of the Mushroom Basin |
| Bubble | The bubble-lily flower field |
| Structures | The street outside the Gate tower in the northwest ruins city |

Choose a destination during normal first-person movement. The menu checks for clear ground near each landing
point and closes after a successful jump. Teleporting moves the player in the current run and preserves tutorial
progress, carried creatures and world state. To verify, open the panel in Play, toggle coverage, then try each
destination and check that the cursor and controls return. No scene setup is needed.

## Basilt west of World

`Scene_World` includes a full-scale copy of `Scene Basilt` beyond the west ridge. Follow the ravine west from around
`(-185, 7, 130)` to the opening in the basalt wall at `(-315, 15, 145)`. The ravine cuts the existing ridge,
and its outer banks and floor use World's ground material. A gap in the western edge collider follows the route.
Generated landforms and loose rocks stay outside the walking lane.

The imported hierarchy sits under `Basilt — complete outdoor region` at `(-540, -0.7, 145)`. Its terrain,
weapons, and Asura ground graph are at the original scale. The standalone Basilt scene retains the perimeter
as well. World runs its own player, lighting, audio, and respawn.

## Underground Tutorial and forest exit

`Scene_World` starts in the underground rooms copied from `Scene_Tutorial`. The room layout, platforms, decor,
creatures, hints and lights sit under `Underground Tutorial — Forest exit` in the hierarchy. The group is turned
about 25 degrees at its original scale. After the rest room, the Tutorial ramp climbs straight to the forest
surface around `(−134, 3.5, −97)` and faces toward Sky Island. The old Forest Cave mushroom tutorial and its
Rewind Coil are inactive. World uses its existing player rig.

The Hollow's exit beacon uses the original shattered reflection glyph at a letter height of 0.38 m so the
droplets can fill its strokes. Summoned signs can finish forming beyond the
creature sleep radius. The rest-room creature settles on the copied cave floor collider at startup so it stays
above the backing rock and can be sat on.

- `Assets/Terrain/Layers/Scene_World/Tutorial Underground Meshes.asset` holds the copied interior triangles and
  normals. Their scene objects have Ground colliders. `Tutorial Enclosure.asset` clears the rooms, backs their
  walls with rock, closes the old cave, and connects the end of the exit ramp to the surface. Keep the group
  and the layer together when editing this region.
- `Assets/Generated/WorldMap/TerrainChunks.bytes` includes the enclosure. Bake World chunk meshes again when the
  enclosure changes. Edits in `Scene_Tutorial` need a separate transfer into World.
- To verify, start `Scene_World`, check that the player settles in the Tutorial, and follow the Hollow route
  through the rest room. Check that the final ramp walks out onto the forest surface and that the walls and
  ceiling enclose the route up to the exit. Once `World Scale Decor (runtime)` has built its ridges, compare
  tutorial mesh and prop transforms with Edit mode. The ridge placement pass keeps the full tutorial hierarchy fixed.

## One-click setup

**Tools > Capstone > Apply World Look And Camera Guard To Open Scene** (`Editor/WorldLookSetup.cs`):

1. Puts `MAT_World_Surface` / `MAT_World_Inner` on the `ProceduralWorld`.
2. Adds `WorldDecorator` with the four decor materials and resets its kinds to the defaults.
3. Adds `CaveHarvest` with the fruit / flower / stalk materials.
4. Sets the skybox to `MAT_Sky_FractalCalm`.
5. Adds `CameraWallGuard` to the player.

All materials are in `Assets/Materials/World/`. Save the scene afterwards.

## WorldDecorator

Listens to `ProceduralWorld.ChunkCreated` and grows decorations on each chunk as it is built. All pieces of
one chunk are merged into one mesh per material and parented to the chunk.

- **Kinds** (`kinds` list): each kind has a shape, a material group, clusters per 1000 m虏, members per
  cluster, scale range, the ground normal range it grows on (1 = floor, -1 = ceiling), how much it aligns to
  the normal, and patch size / coverage so the land has bare and crowded areas.
  - Surface stone: shards, arches, cairns, cages, totems, halos, pebbles, obelisks.
  - Surface organic: polyps, bladders, creepers, needles, ribbons, mushrooms, fronds.
  - Inner world: shell tentacle colonies and carpets, needle beards, hanging veils, glowing crystals and sacs.
- **Groups / materials:** Stone, Organic, Inner, InnerGlow.
- **Placement:** `seed`, `variantsPerShape` (meshes are made once per variant and reused),
  `spawnClearRadius`.
- **Physics:** `stoneColliders` on, `innerColliders` off (many small colliders slow loading),
  `decorLayer` 7 (Ground, so the player can stand on stones).
- The setup menu calls `ResetKinds()` to restore the default kinds list.

**DecorShapes** builds the raw meshes: bent tubes and lumpy blobs with random harmonics.
Mesh convention: stands on y = 0, grows along +y, `uv.x` = 0 at the base to 1 at the tip.

## Hand-placed decor and creatures

Decor and creatures can also be placed by hand instead of (or as well as) by the runtime spawners.

- **Tools > Capstone > Terrain > Make Decor Prefabs (From World Decorator)** saves every decorator kind as
  one prefab per shape variant (`variantsPerShape`, 8) in `Assets/Prefabs/WorldDecor/` (meshes in `Meshes/`), with the same shapes, materials, layer
  and colliders as the procedural pieces. Running it again overwrites them in place (scenes keep their links).
- **Sculpt And Place Window > Place**: build a palette (buttons add all decor or all creature prefabs),
  click in the Scene view to place, Shift + click to remove. Options: several per click with a scatter radius,
  scale range, random turn, align to slope (1 = along the ground normal, e.g. for ceilings), sink.
  Placed objects go under the root object `Placed World Objects`. Prefabs with a Rigidbody get
  `SettleWhenGroundReady`, so at runtime they wait for their chunk instead of falling through.
- **Drop Selected Objects To The Ground** snaps any selection onto the terrain below it.
- With **Keep Placed Objects On Ground** on, sculpting moves placed objects up or down with the ground.
- **Spawners tab**: switches the runtime spawners on or off (disables the component): `WorldDecorator`,
  `CaveHarvest`, `RealmFlora`, `RealmDressing`, `SpireOvergrowth`, `TowerGroves`, `SpireCreatures`, `BasinLevel`.
  All stay on unless you switch them off.

Hand placing needs the terrain visible in the Scene view: the window builds it (Show Terrain In Scene) and, with
**Auto Show Terrain** on, rebuilds it after opening the scene, leaving Play Mode or reloading scripts.

## Baked decor (the decorator's pieces as editable prefabs)

**Tools > Capstone > Terrain > Bake Decor Into Scene As Prefabs** (`Editor/SceneEditableSetup.cs`) asks the
`WorldDecorator` where it would put every piece (`PlanPieces`, the same placement as at runtime, including the
tower districts and the clearing round the kiln) and puts one prefab instance per piece under
`Placed World Objects`, named `Decor_<Kind>_<variant> (baked)`. Then it switches the decorator off, so nothing is
placed twice. The pieces are ordinary scene objects: move, copy or delete them, or Shift + click them away in the
Place tab. Baking again replaces only the `(baked)` ones; hand-placed objects stay. **Remove Baked Decor** deletes
them and switches the decorator back on. Bake again after moving a landmark or a sinkhole if decor is in the way.

Landmarks show in the Scene view too (see `Landmarks/README.md`). Spawned flora and creatures still appear only in
Play Mode.

## RegionTitles (region names in the planet's script)

`RegionTitles` (needs `PlanetGlyphSource` on the same object) watches the player. Regions are upright cylinders
(centre, radius, height range); after `settleTime` (1.2 s) inside a new region, its title appears like an area
title fixed to the screen, upper middle (`DropletChoir.SummonTitle`): the choir is a child of the camera,
`distanceAhead` 4 m ahead and `raise` 0.95 m up in camera space, glyphs `glyphHeight` 0.75 m tall, so it stays
put on screen however the view turns, yet is made of real 3D creatures. Written in ~2.5 s, held `holdTime` 6 s,
gone after ~16 s. Each region at most once per `cooldown` (90 s). Things between the eyes and the title are
not avoided.
**Scene_World is not edited:** on loading a scene named `Scene_World`, RegionTitles makes a
"Region Titles (runtime)" object with `WorldMapRegions()` (from `WorldMapTerrain`: Flower Field r 50, Cave = the
Goo graft at heights -64..-6 only so the forest above does not count, Mushroom Basin r 72, Tower = spire ruins
r 55 at heights 8..170), unless the scene already has a RegionTitles, so there is never a second copy. The
material is loaded from `Resources/GlyphCreatures/MAT_GlyphGold` when none is assigned. Any other scene can use
it by adding the component and filling in its regions. Check: `Editor/WorldRegionTitlesSetup.PlayAndTest` with
`-regionTitleTest` (opens Scene_World without saving, teleports the player into each region).

## Flower meadow (FloraPatch, MeadowMotes)

Scene_World's flower field is overlaid with a wildflower meadow: `FloraPatch` tiles (32 m squares under
"Flower meadow (instanced wildflower tiles)") draw daisies with GPU instancing, no GameObjects or colliders.
Drifts, colour bands and the ragged meadow rim come from world-space noise, so tiles join without seams; colours
shift towards ice near the bone mother. Flowers grow round the `LilyField` lilies (real, pickable bubble flowers).

**Lily groves** (2026-12-01, Daniel: the field decor should match the flowers, not the glitch-shader WorldDecor pieces): group "05e Lily groves 鈥?flower field vignettes" (26 vignettes, ~230 plants) replaces "09 Region decor / Flower field" (switched off, not deleted). Themes: lily giants (2.4-4.6 m stalks with two-tier cups, teal strap leaves), bud thickets (closed pointed buds), bubble gardens (bubble spheres in sepal cups), bell walks (arching stems with hanging bells), all with low arching blade fans. Materials are the lily's own (`BubbleLily_*`, `HB_Bubble`), petal tones from the nearest LilyField lilies (purple / violet / ice). One baked mesh per vignette (`Assets/Generated/WorldMap/LilyGroves`), no colliders, no shadows. Placed in 1-2 off-centre clumps per vignette with open space, ground from the lily points, rejecting overlaps with each other and with any scene collider. Rebuild / undo: write `flora` / `flora-restore` (then `save`) to `Temp/StreamFlora.request` with Scene_World open (`Editor/StreamFloraPass`). The floating stones above the field still carry WorldDecor pieces. 2026-12-02 (Daniel: bone-like decor that does not fit the field): 16 pale WorldDecor stone pieces (shards, obelisks, totems, cairns) standing among the flowers (Flame Canyon "Plateau Scatter" / "Rim 鈥?stone teeth", "Crack lips") are switched off and renamed with " [off: bone-like in flower field]"; `teeth` lists, `teeth-off` / `teeth-restore`. Silk trees of the forest at the meadow rim (porous white crowns) are untouched; `trees` / `trees-off` / `trees-restore` exist for them.
Tiles grow one per frame when the terrain is ready (about 0.5 s for all 34), heights come from ray casts against
the terrain chunk colliders. Far tiles draw a half, then a quarter, of their flowers. Meshes are in `FloraShapes`
(petals are two-sided sheets so their tops are lit). Materials: `Assets/Generated/WorldMap/Flora`.
`MeadowMotes` is the ambient pollen and light-mote particle system that follows the camera inside the meadow.
`Editor/FloraSampleApply` is a request-file helper (Temp/Flora.request: `apply` lays the tiles, `capture` renders
review shots to ArtCaptures/Flora).

## Distance wake-up for far decoration (`WorldStreaming`, `Editor/WorldStreamingScenePrep`)

Scene_World's decoration groups (region decor, placeholder forest and ruins, Cistern decor) are switched off just before Play copies the open scene (and back on when Play ends), and in built scenes, so they cost nothing while it loads. The scene file is unchanged, though the open scene shows as modified after Play. `WorldStreaming` wakes each object when the player comes within its group's radius (150 to 220 m), nearest first, inside a per-frame time budget; `LoadingVeil` waits for the objects around the start. Add only groups that gameplay code does not look up: an object still asleep has not run Awake and is not found by Find calls. To check it, write `run` to `Temp/StreamCheck.request` with Scene_World open (`Editor/WorldStreamingCheck`): it visits surface spots in Play, reports near objects still off in `Temp/StreamCheck.status`, and saves shots to `ArtCaptures/Streaming`.

CreatureSleep is added at runtime in Scene_World and in scenes with an Asura territory manager. All configured sleep and wake distances are halved at runtime, including authored settings in Fishing and LeafMap. With the defaults, tentacles sleep beyond 37.5 m and wake inside 30 m. Other eligible creatures, including Asura fighters, sleep beyond 42.5 m and wake inside 35 m. Birds and Glow Bees still use their existing flight behavior. Measured
2026-12-01 in the Editor: with it, the 120 m MarchingCubes pause and Time's maximum step at 0.1 s, the median frame was
33 ms; with those three off at the same spot, 92 ms.

Water follows the player too: `FluidNearPlayer` runs the water only within the fluid system's visual distance (+10 m) of its springs, stops springs and rain and clears droplets while the player is in the caves (below y -30, back on above -22), and pauses water for 30 s if frames stay above 120 ms while it flows.

## Graphics quality presets (`GraphicsQuality`, `Editor/GraphicsQualityBench`)

Low / Medium / High presets to cut stutter. Added by itself in every scene (DontDestroyOnLoad). **F5** cycles High -> Medium -> Low; the choice is kept in PlayerPrefs (default High = the normal look). A build can start with `-quality low`. Three small bars in the bottom-right corner show the level for a moment.

| Setting | High | Medium | Low |
| --- | --- | --- | --- |
| URP render scale | 1 | 0.85 | 0.7 |
| Shadow distance / map / cascades | 50 m / 2048 / 4 | 35 m / 2048 / 2 | 22 m / 1024 / 1 |
| Soft shadows | on | on | hard |
| Point and spot light shadows | on | off | off |
| SSAO renderer feature | on | off | off |
| Gravity water: cheap shading beyond / hidden beyond | 45 m / 320 m | 25 m / 220 m | everywhere / 150 m |
| Bubble lilies (`LilyField.DistanceScale`, `HideBeyond`) | 1 / none | 0.8 / 180 m | 0.55 / 110 m |
| Meadow flowers (`FloraPatch.DistanceScale`) | 1 | 0.85 | 0.65 |
| Decor in the `WorldStreaming` groups: small / bigger pieces stop drawing beyond (pieces over 12 m always draw) | never | 110 / 260 m | 70 / 160 m |
| LOD bias | 2 | 1.5 | 1 |

MSAA is already off in `PC_RPAsset`, so there is no MSAA to trade for FXAA. The URP asset, the SSAO feature and the LOD bias are shared assets: they are changed at run time and put back when Play ends. Decor is hidden with `Renderer.forceRenderingOff`.

SSAO runs after opaque rendering on High, using normals reconstructed from the existing depth buffer. See the forest performance notes below for the measured comparison. Per-shader costs: `Editor/ShaderCostBench` (`-executeMethod ShaderCostBench.Batch -shaderBench`, Unity closed, report `Logs/ShaderCostBench.txt`): hides one group of renderers per row (by shader, water, SSAO, half render scale) and times the render.

Bench: `Unity.exe -batchmode -projectPath P -executeMethod GraphicsQualityBench.Batch -graphicsBench` (Unity closed). It plays Scene_World and, at four views (spawn, meadow, crack rim facing the water, inside the High Lake), times one 1920x1080 render of the player camera for High, for each setting turned down alone, and for Medium and Low; report `Logs/GraphicsQualityBench.txt`, shots `ArtCaptures/GraphicsQuality`. It sets async shader compilation off: set `m_AsyncShaderCompilation` back to 1 in `ProjectSettings/EditorSettings.asset` after. Results 2026-11-29 (render ms, CPU + GPU, batch mode): Medium saves 8 to 24 ms (about 20 %), Low 19 to 65 ms (about 55 %). Biggest single settings: render scale 0.7 (10 to 15 ms), SSAO off (5 to 19 ms), decor culling (up to 10 ms where much decor is in view), cheap water (3 ms at the crack rim); point light shadows and LOD bias were within noise.

## Dark caves under the crack (`DarkTunnels`, `MarchingCubes/DarkTunnelShape`, `StrangeWater`)

Underground content of Scene_World (moved 2026-11-16 from behind the spawn chamber to under the crack, Daniel's choice).
The world's inner layer (open from about -33 to -65 under the whole map) is the open cavern. Round the west part of the
crack `DarkTunnelShape` adds, in the world's own density (`Carve`, called at the end of `WorldMapTerrain.ShapeDensity`):

- **Stair tower** at (-140, 115): a hollow rock column from the cavern floor to its ceiling with a spiral tunnel
  inside, 3.6 turns; it starts as a pit in the ground south of the crack rim (`Mouth`) and opens north onto the cavern floor.
- **Pillars**: six rock columns in the open cavern round the hub (-110, 160).
- **Tunnels** dug into the cavern floor (a loop east of the hub, a branch to a grotto, dead ends, the descent to the
  skeleton chamber at (-72, -75, 180)), the Tone Crate's cross-shaped trench at (-92, 132), and two tunnels in the
  ceiling (only Glims and water reach them).

**Layers (2026-11-18):** deep galleries under the floor; the cavern floor; eight rock shelves round the pillars and walls at
different heights (climb their sides, drop through shafts in them); two massifs with tunnels and rooms inside (north one:
walk in at its foot, up through a room to its flat top, then a steep climb through its neck into the ceiling galleries;
west one: a chimney from the grotto to its top). Nothing bridges the gaps. Ten Tone Mesas: on the floor, on shelves
(slide one off and it falls and stays as a step), some heavy.

**Note Seeds** (`NoteSeed`, what the player gathers here): twelve shut pods, three per note, in the hard places. Playing a
pod's note within 14 m opens it; walking up takes the seed, which stays as a coloured bead on the baton's shaft (no menu
or text). Heavy mesas move only for a note holding enough seeds. Kept for the play session only for now.

**After changing the layout, bake the chunk meshes again** (`TerrainChunks.bytes`): write `bake` to
`Temp/CaveBaton.request` with Scene_World open (`Editor/CaveBatonCheck`), otherwise the old saved meshes are used and the
caves are missing (DarkTunnels then logs a warning and places nothing).

`DarkTunnels` adds itself when Scene_World loads (like `SceneAudioBoot`). It puts the conductor baton in the player's hand
at the start (`startWithBaton`, on), and when the terrain is built places 8 Bell Snails, 7 Glim Lanterns, 1 Lure Maw,
three Tone Mesas over the holes into the floor tunnels (notes E, B, G), the strange water and the skeleton (with the baton in its fist when `startWithBaton` is off).
Testing: `spawnUnderground` (off since 2026-11-19; Play starts in the tutorial cave) moves the player to the cavern floor by the stair tower's door as soon as the caves are
built (the dark snaps in at once). Turn it off on the runtime Dark Tunnels object (or in code) for the normal spawn.

Revealed ground is a dim light in the dark (`CaveReveal.SoftEdge`, reach `SoftReach` 2): strong only near the source, a long continuous tail, and rock turned away from the light sinks into black. Off = the clean stencil edge below. The baton adds no light while held. Glow creatures' point lights skip the terrain layer, because `LineWorldLight` steps light into flat levels and would draw a hard ring.
Light round the glow creatures: `CaveGlowCreature.LightStyle` = `Reveal` (default), like a stencil: within a light's
radius (3x the old halo width, Glim about 7 m, snail 8 m) the terrain is drawn with its own normal look, cut cleanly out
of the black fog, so a light far away shows the shape of the ground round it while everything else stays black. No extra
brightness or pattern, a colour filter of the light's colour (`CaveReveal.TintAmount`, 0.55). `World/CaveReveal.cs`
sends the nearest 16 lights each frame to `Shaders/World/CaveReveal.hlsl`, which `TerrainLinesLit` uses at its fog step
(no lights = no change). Only terrain is revealed, not other objects. The baton tip reveals 2.5 m round it.
`CaveGlowCreature.RevealShafts` (off) adds faint light shafts in the air.
`Volume` draws `Capstone/Cave/LightVolume`: a
sphere of light (twice the old halo width) whose air glows in hard banded shells clipped by the scene depth (volume), and
whose surfaces inside are lit in hard bands with a thin rim where the light ends (mask). Close to the camera (a carried
Glim) the volume fades and only the mask stays, so it never fogs the view. `LegacyHalo` brings back the old soft
billboard (`Capstone/Cave/GlowHalo`).

Darkness: below about -30 (the whole inner cavern) and down the spiral the fog turns black and close (`sight` 1.9 m,
`deepSight` 1.2 m below the cavern floor, + `lanternSight` 2.5 m while carrying a Glim), ambient and reflections down to
8%, the sun off. Everything goes back on the way out. Glows and the water's caustics are drawn without fog.

**Mirror pools** (`MirrorPool`, shader `Capstone/Cave/MirrorPool`, Daniel's reference: a cave lake so still the lit
rock above hangs upside down in it), replacing the hanging lenses (`StrangeWater.HangingLenses` brings those back):
a lake lapping at a pillar's foot (-124, 164), a pool by the stair tower (-151, 140) and one in the grotto under
stalactites; stalagmites round each (terrain material, colliders), and a reveal light of the pool's own colour (3x its
radius) so the rock round it and its mirror image show. A planar reflection camera renders the mirrored view at half
resolution for the nearest pool in view within 45 m only (one extra render a frame); the others show a dark tint.

**Hanging lakes** (`HangingLake`, shader `Capstone/Cave/HangingLake`): sheets of water draped under shelves and the ceiling,
following the rock to an irregular rim. Ripple bands flow in to pendants where the water sags; a drop swells, necks,
falls and leaves a ring on the rock. They replace the floating balls (`StrangeWater.FloatingBlobs` brings those back).

`StrangeWater` (shader `Capstone/Cave/StrangeWater`, after Daniel's toon water in ShaderLab_1 week 8: refracted background,
banded depth colour, hard-edged caustics, banded light shafts marched through the volume, two-tone surface, fresnel
opacity, hard highlight). Gravity is a property, so: **hanging pools** are water lenses stuck to the cavern ceiling with
gravity reversed (surface underneath, shafts rising into the rock), dripping down to the floor; **floating blobs** wobble
in the air, each with its own "down" (some drip sideways or upwards); drops leave a widening glowing ring where they hit
rock. The caustics glow by themselves (the caves have no sun). Needs URP Opaque Texture (on in PC_RPAsset).

Test: write `test` to `Temp/CaveBaton.request` (or run `CaveBatonCheck.Batch` with `-caveTest`, add `-caveBake` to bake
first, in a batch copy): walks the spiral pit, tower door, hub and skeleton chamber, shoots the water, plays the Tone
Crate and a Glim, and saves `Logs/CaveBatonTest.txt` and screenshots in `ArtCaptures/DarkTunnels/`.

## CaveHarvest

Also listens to `ChunkCreated`, Play Mode only. In the inner world it hangs fruit bunches on thin stalks
from ceilings and stands flowers on floors and walls.

- Each fruit / flower is a `CaveHarvestItem` (a `Creature`, so normal pickup, prompt and carry work).
  Once picked it becomes a normal falling object. Stalks stay and are merged per chunk.
- Settings: clusters per 1000 m虏 for fruit and flowers, items per cluster, `stalkLength`,
  `clusterRadius`, `seed`, `variants`.

## Shaders (`Assets/Shaders/World`)

| Shader | Used by | Notes |
| --- | --- | --- |
| `Capstone/World/TerrainLinesLit` | `MAT_World_Surface`, `MAT_World_Inner` | Polar ray / ring line pattern, lit in a few flat steps with shadows, SSAO and hatching in dark areas. The inner material uses no sun, a fake fill light (`_FakeLightDir`), line sheen and distance haze. |
| `Capstone/World/CubeLinesLit` | `Materials/World/MAT_World_Cube` | Terrain-style rock for separate cubes/platforms: the inner ground's violet base, cyan/violet sheen, stepped light, hatching, haze and cave reveal, with continuous 3D world-space contours on every face. No UVs or terrain-centre/floor-height setup. |
| `Capstone/World/Decor` | decor and harvest materials | Same line lighting. Organic pieces sway and breathe in the vertex stage; stone stays still. |
| `LineWorldLighting.hlsl` | the world shaders above | Shared stepped light + hatching. |

Key TerrainLinesLit properties: base / shadow / line colours, `_ShadeLevels`, Hatching group,
`_SheenAmount`, `_HazeColor` (alpha = strength) with `_HazeStart` / `_HazeEnd`.

For hand-built blocks, assign `Assets/Materials/World/MAT_World_Cube.mat` to the MeshRenderer.
It supports scaled/rotated cubes and other opaque meshes. Tune **Contour Lines Per Metre**, **Contour Width
(pixels)**, **Contour Warp**, and **Contour Direction**; **Contour Travel** defaults to zero. The pattern is
anchored in world space, so touching blocks share a continuous field and scaling does not stretch it; moving
blocks move through that field. This is a similar look, not an exact match to the terrain's polar lines.
The supplied material copies the cave's lighting (sun off); for outdoor blocks, enable **Sun Amount** and
reduce the haze strength. Verify top/side faces, stretched and rotated blocks, received/cast shadows, and
the cave reveal/fog at distance. Shadow, depth and depth-normal passes are included for URP and SSAO.

## Sky

The sky is just a skybox material (`RenderSettings.skybox`).

| Material | Shader | Look |
| --- | --- | --- |
| `Materials/World/MAT_Sky_FractalCalm` | `Capstone/Skybox/Morphing Fractal` | Calm copy of the white morphing fractal (current default). |
| `Shaders/FractalSky.mat` | `Capstone/Skybox/Morphing Fractal` | Original, busier version. Tune scale, speed, warp, twist, contours, contrast. |
| `Materials/World/MAT_Sky_QuietLines` | `Capstone/Skybox/Quiet Lines` | Dark gradient with a few thin drifting contour lines that fade near the horizon. |

Menus: **Tools > Capstone > Apply Fractal Sky to Current Scene** sets `FractalSky.mat`.
Meditation erases the sky together with the world (see `Scripts/Meditation/README.md`).

## Older terrain look

`Shaders/Terrain/FBMRisingTerrain` is for Unity Terrain scenes (e.g. `Scene_Lam`).
**Tools > Capstone > Apply Rising FBM to Scene Terrain** assigns it.

## AerialPerspective (haze)

On the Procedural World object. There is no haze near the player, then a long gentle linear ramp (Unity fog mode Linear) to fully hidden. Settings: **Clear Distance** (no haze nearer than this, default 300 m) and **Haze Depth** (from there to fully hidden, default 420 m),
**Scale Height** (the air thins as the eye climbs, so the far land clears from up the spire), a sun tint (brighter
and warmer looking into the sun, cooler away; Mie-style phase), and a separate violet haze in the inner world.
Line detail fades at given haze strengths. While chunks load, the haze is thickened to hide the unloaded edge.

## Distance haze in Scene_World (`DistanceHaze`, `WorldDistanceHaze`)

Added 2026-12-05 so the world reads deeper. Scene_World has no `AerialPerspective`; its own scene fog (linear 180-470 m, blue-grey) stays as it is. `WorldDistanceHaze` boots itself when Scene_World loads (scene file unchanged) and drives `DistanceHaze`, a full-screen pass added from script (`RenderPipelineManager.beginCameraRendering` + `EnqueuePass`, no renderer asset change) before transparents, for the main camera only. Haze = strength x (1 - exp(-optical depth)), from 15 m out, in the fog colour, thinning with height (scale height 70 m), skipping the sky. Transparent things (glowing caps, fire, water) are drawn after it and keep their colour. It fades out with `DarkTunnels.Darkness` underground.

- OFF by default since 2026-12-05 round 3 (Daniel found it murky; `DistanceHaze.On` starts false). Shift+F5 in Play turns it on and off (plain F5 is still the graphics preset). `WorldDistanceHaze.Use = false` removes the driver.
- Settings on the runtime object: strength 0.65, reach 180 m, near clear 8 m, scale height 70 m (about a quarter at 100 m, 40% at 200 m; round 1 was 0.5 / 350 m / 15 m and Daniel saw little difference; 0.75 / 150 m washed out views from height). Shader `Hidden/Capstone/DistanceHaze` (in `Shaders/World/Resources`).
- Check: `Editor/WorldScaleCapture.Run` (batch, isolated copy) enters Play and shoots four fixed viewpoints plus three standing beside the busiest scale-decor clumps, three ways and without haze: `_a_before` (field of view 72, no scale decor), `_b_view` (62), `_c_all` (62, scale decor), to `ArtCaptures/WorldScale`. Notes in `Logs/WorldScaleCapture.txt`.
- Player view: eye 1.75 m, vertical field of view 62 since 2026-12-05 (about 95 degrees across at 16:9; was 72, about 104), set on PlayerObjects' `SmoothFirstPersonController`, so every scene using that prefab changes. Not yet checked: how held creatures sit in the narrower view.

## Scale decor in Scene_World (`WorldScaleDecor`)

Added 2026-12-05 so the world reads bigger. Boots itself when Scene_World loads (scene file unchanged), waits for the world, then places three layers on ground that `Editor/WorldDecorSurvey.Run` found bare (batch map `ArtCaptures/WorldScale/decor_map.png`, counts in `Logs/DecorSurvey.txt`):

- Giant: bone-pale stalks 110-170 m tall on the mountain ring, at least 95 m apart, leaning in 4-12 degrees, crowned with a lens cap, drooping filaments or a spoked halo (ice or rose). Mesh colliders. Asks for 12; 8 currently find room.
- Large: 30 pieces 10-24 m, half young stalks, half `DecorShapes` (Arch, Obelisk, Needles, Fronds, ShellTentacle, Halo; two thirds in the bright tints), footprint capped at 0.45 x height. Colliders.
- Medium and small (round 3, "denser, brighter"): about 170 clumps (asks 340; bare ground runs out) of 5-11 pieces 1.8-5.5 m, taller in the middle, plus a skirt of up to 9 pieces 0.5-1.5 m; each member checks it touches nothing but terrain. Each clump takes one bright tint (organic: coral, teal, amber, lilac, rose; stone: ice, jade, sand rose; shaded side and lines in the same hue). Merged per 64 m cell and tint (about 270 meshes, 760k vertices), no colliders or shadows, hidden beyond 220 m. Frame cost not yet measured.
- Kept out of: spawn (30 m), cave mouth, canyon edge, mushroom basin, flower field, the north ruins band (z > 140, |x| < 200), walked routes (8 m), and the Goo exterior for tall pieces. Each piece needs terrain under all of its footprint (no floating), a clear capsule and sky above it, and room from existing decor (8 m busy cells).
- Materials are copies of `MAT_Decor_Organic` / `MAT_Decor_Stone` with finer line patterns. `WorldScaleDecor.Use = false` is the old look; seed 1205 on the runtime object.
- Landforms and tall flora (round 4, `WorldScaleDecor.Landforms.cs`; Daniel: "no mid-height terrain, plants or structures"). Built before the large layer so they get the best ground. Five zones on the flat floor beside the mountain foot, each with its own recipe: Rib Spurs (west, (-188, 45)): spurs off the west wall, an arch, a flat-topped butte planted on top, a dense grove; Hoodoo Field (south-west, (-110, -192)): banded spires in clusters round a tall one, a small arch; Lantern Grove (south-east, (130, -205)): tall flora; Arch Gate (east, (192, -72)): tries for the biggest arch (30-42 m span) and a butte, spires, a grove; North-east pocket ((190, 115)): tries for an arch and a butte, spires, a grove. Lantern Grove also tries for an arch. Between zones a thin scatter of tall flora (fading with distance) and talus boulders where flat ground meets a slope, all round the world.
  - Rock forms (spurs, arches, spires, buttes, boulders) use the terrain shader (`BlackFlowContours`, world-space contour lines; boulders keep the terrain's own colours) and mesh colliders on the terrain layer, so they read and walk as terrain. Legs and feet are buried 3-5 m; every footprint checks terrain under it, a clear column and no existing decor. Crests get bright crystals, feet get polyps and creepers in the round 3 tints.
  - Tall flora: 7-26 m (tallest at a grove's heart) Colossus stalks (0-2 crowns) and Candelabras, bark in plum, slate or bone, capsule colliders on the trunk; merged per 64 m cell and never hidden by distance (they set the scale).
  - Sightlines kept open (nothing over 10 m within 22 m): spawn to the sky island, spawn to the mushroom basin, spawn exit to the flower field. Tall pieces stay out of the Goo exterior.
  - Not everything fits: the log line `landforms: ...` lists counts, each arch/butte placed, and why the rest had no room (`decor cell`, `steep`, `uneven`, a collider's name). Last run: 1 arch, 2 buttes, 7 spurs, 25 spires, 109 tall flora, 205 boulders; the east zone's big arch has never fitted (existing scene decor and bumpy ground). Rock forms wear copies of the terrain shader in zone strata colours (rose west, teal east and north-east, amber south), arches and buttes only on the open floor (ground under 20 m). Giants are built before landforms (the other way round left only 4 giants). `WorldScaleDecor.UseLandforms = false` gives the round 3 look. `WorldScaleDecor.Heroes` lists the arches and buttes placed.
- Region seams (round 5, `WorldScaleDecor.Seams.cs`; Daniel: "the turn from one region to the next, mushroom basin to flower field above all, is too abrupt; not enough decor lines; shape the terrain more"). Works only in the bands between regions (up to 50 m outside the nearer one), never inside them. Regions: flower field (oval 0.45, its labyrinth core stays clear), mushroom basin (112 m, out to its colonies), spawn forest, south-east forest, Goo plain and the five landform zones, each with a kit (shapes, tints, tallest piece: basin 7 m, forest 5, flower 3). Three elements:
  - Swells: low lobed mounds (up to about 4 m) in the terrain shader with mesh colliders, stretched along the line between the two regions so the ground leads across. Rim buried, top follows the slope under it; only on bare ground (no decor cell or collider under the inner 60%).
  - Mixed clumps: 3-7 pieces from either region's kit, the nearer region winning more often and its pieces bigger; strays far from home are small.
  - Drift lines: winding ribbons (1.8 m steps, toward the next region and downhill, Perlin meander) of knee-to-head-high pieces, colour shifting from the first region's kit to the second's; committed only with 16+ pieces.
  - The flower field / mushroom basin seam gets its own passes first (x -30..30, z -25..105). `UseSeams = false` gives the round 4 look; the log line `seams: ...` gives counts per region pair and why swells missed. `SeamSpots` records where clumps and lines landed; `ProbeSeams` explains why a band takes nothing.
  - Two fixes came with it: `MarkExistingDecor` ignores hidden renderers and decor floating 20 m over the generated ground (the sky island's decor used to mark the ground under it busy), and `Ground` aims under the sky island (the column's top is the island's top there; it raycasts from the generated height instead).
- Build cost (2026-12-06 stutter fix): the whole build runs in every Play. `Ground` used to call `world.ColumnHeights`, which marches the density field three times per call in Scene_World (a volume recipe), so the build took 20+ s of 20-40 ms frames (single frames up to 1 s) after the loading veil lifted. It now reads the column's top from the baked chunk colliders (`TopSurface`: one downward `RaycastNonAlloc` on the terrain layer) and the build takes about 8 s. The coroutines yield on a time slice instead of a try count (`Slice()`: 45 ms per frame while `LoadingVeil.Showing`, 3 ms after), and the loading veil waits for `WorldScaleDecor.BuildProgress`, so the build finishes behind it (veil about 13.5 s instead of 8.6 s). The log line now starts `built in N s (M s of build work)`. Do not put density-field queries (`ColumnHeights`, `TryFindSurface*`) back into bulk placement loops.
- Ridge walls with high and low paths (round 6, `WorldScaleDecor.Ridges.cs`; Daniel: "outside the caves and the flower field you see a whole region at a glance"; "add high and low paths, like Big Walk"). Built right after the giants. Designed lines (`Walls`), not random: a west wall (spawn forest and Hoodoo Field | Goo plain, x about -60..-77), an east wall (Goo plain | Lantern Grove and the south-east forest, x about 72..106) and a north-west wall off the west mountain (Rib Spurs | spawn forest, z about -38..-12). Steep, 20-31 m, terrain material and mesh colliders on the terrain layer, so they read and walk as foothills.
  - High path: a broad saddle (10 m, cosine hump about 26 degrees at most, cairns across it) in each wall: west z -172..-158, east z -153..-139, north-west x -211..-197. From the top you see the next valley.
  - Low path: a gap in each long wall (west z about -212, east z about -199) with a short screen wall on each side, so the way bends and nothing lines up through it.
  - The walked route from spawn keeps passing north of the west wall's end. The sky island stays visible over every wall.
  - Ridges sample the combined map's terrain colliders and use its configured surface material. `West wall` is the ridge between the spawn forest and Goo plain.
  - Nearby scenery that sticks out of a flank can move onto the wall's surface (`Reseat`, `WorldScaleDecor.Reseated`). The tutorial, terrain, and deeply buried objects stay in place. The log line `ridges: ...` lists lengths, colliders inside the walls and lift counts.
  - Measured with `Editor/WorldSightStudy` (rays from 10 standpoints to every 4 m cell; `-sightOnly`, maps in `ArtCaptures/WorldSight`): from the Goo plain, Hoodoo Field 62% -> 9% in view, south-east forest 54% -> 10%, Arch Gate 46% -> 0%, spawn forest 46% -> 11%; from spawn, Lantern Grove 37% -> 0%, Rib Spurs 34% -> 10%. Plants without colliders do not count as cover. `UseRidges = false` is the round 5 look.
- Baked into the scene (round 6; Daniel: "these should all be placed in advance, not loaded when the time comes"): `Editor/WorldScaleBake.Run` (batch, isolated copy) plays Scene_World until the decor is built, saves every mesh (one `<group> meshes.asset` per group) and material in `Assets/Generated/WorldMap/ScaleDecor`, saves the object as `World Scale Decor.prefab` with `baked` on, puts it into Scene_World as "World Scale Decor (baked)", repeats the wall lifts on the scene's objects and saves the scene. A baked copy builds nothing in Play (only the medium clumps' 220 m distance hiding runs), and no runtime copy is made while it is in the scene. To change the decor: change the builder, remove the baked object from Scene_World, run the bake again. About 1.2 M vertices, 113 MB of mesh assets (Git LFS rule in `.gitattributes`).
- Check: `Editor/WorldScaleCapture.Run` in the isolated copy (it turns `EchoBat.AutoPlace` off, which broke the batch world). Each view saves `_a_before` (original, view 72), `_b_round5` (ridge walls hidden) and `_c_all`; it adds a view of every hero landform (`h_arch_0`, ...), in round 6 the views on the walls (`r1`-`r9`), the sight study and `south_map_before/after.png` (orthographic, walls off/on); round 5's seam views live in `AddSeamViews`. `-probeOnly` stops after the seam probe. Frame cost of landforms and seams not yet measured.

## Creature song (`CreatureSong`, `ChordDoor`)

Replaces the conductor baton in Scene_World, for every living creature. `DarkTunnels.UseBaton = true` brings the baton back; its code is all still here.

- `Resources/CreatureNotes.asset` gives each species a `role` (melody, accompaniment, drums; each has a planet glyph in `SongGlyphs`) and a `motion`: Walk, Fly, Rooted, or Silent. Silent is for objects, food, eggs, shots and flowers (Flash Bloom, Bubble Flower and the lilies, Recycle Flower, Fire Flower, since 2026-11-30; the Recycle colony that eats corpses, CompostCreature, since 2026-12-01), and is the default for a species not in the table. Silent species show no phrase, never follow, and the baton neither marks nor mutes them.
- Every species has a fixed phrase of 3-4 inputs (each Tone Mesa its own). Drums use WASD, jump and Shift, accompaniment uses the two mouse buttons, melody uses all of them.
- Face a creature within 16 m with clear sight and its phrase appears above it, drawn over rock, in its role's colour. Press the inputs in order, with no timing. A wrong input starts the phrase again. Only presses made while facing a creature count.
- With the song on, each control always plays its own note of E natural minor, in place of the old click, pick-up, drop and footstep sounds (a footstep sounds the held movement key's note, on the music grid) (`inputNotes` in the same asset; Wwise events `Play_Song_*`): S low E, A F#, D G, W A, Shift B, jump C, LMB D, RMB high E. The sounds are Daniel's E2 to E3 samples (the events keep their first names, `Play_Song_E3` to `Play_Song_E4`).
- Fuzz, Fire Eater, Time Spider, Bird, Tentacle, Glim, Bell Snail and Lure Maw play a four-note motif from their own music (`phrase` in the asset). Glim, snail and Maw come from their MIDI; the others were transcribed from audio, so check them by ear.
- The mouse keeps its normal work within 6 m and while carrying, so pick up, pet and throw still work. Mouse notes are played from further off, or to finish a phrase already begun.
- A finished phrase makes the creature follow for good, one for each kind of note: playing to another creature of the same kind (melody, accompaniment or drums) makes it take the place of the last one. melody leads ahead, accompaniment circles, drums come behind. Its own music layer plays while it follows (the event bank's layer for the species, `AudioManager.LayerFor`; the tentacle's is `BGM_tentacle`). Species without one use their role's cave layer: Glim, Bell Snail or Maw.
- Cave glow creatures use their own routing, fuzz uses its chain (with the song on it joins only when played to), Tone Mesas slide. Everything else is moved by `CreatureSongDrive` after its own logic: physics bodies by velocity, others by position with terrain checks. Walkers stop at ledges and cliffs. Rooted species stay and send up notes, and count while the player is within 20 m.
- Nothing is shown while no creature follows. The glyph of each kind that has a follower appears at the bottom left of the view, with collected seeds as dots under it.
- All three roles following is the full chord. `ChordDoor` in the deep descent to the skeleton sinks open when you bring it within 18 m, and stays open.
- A Note Seed pod opens when a following creature of its role comes within 9 m. Heavy mesas need that many drum seeds.

## Cave light on objects (`CaveObjectLight`)

Underground, the reveal lights and the player's own sight also show things that are not terrain. `CaveObjectLight` (made by itself) draws the opaque objects in view once more with `Capstone/Cave/ObjectLight` for any pass tagged `UniversalForward`. Materials that light themselves in the dark use the tag `UniversalForwardOnly` (terrain, cave glow, `BoneMarble`). `BoneMarble`, `BoneComb`, `StickyFur` and `Flora` call `CaveObjectReveal` in their own shader, because they move vertices, are transparent or have their own pattern. Not covered: other transparent or vertex-moved materials, and unlit (`SRPDefaultUnlit`) ones. `EyeReach` sets how far the player's sight shows objects; `On = false` is the old look. Check: `CaveObjectLightCheck.Batch -objectLightTest`. Old shaders: `Backups/cave-object-light-2026-12-02`.

## Hanging water

The cave water is one kind: clear lakes lying on the rock (`HangingLake`, shader `Capstone/Cave/HangingWater`). The rock shows through sharply, thin webs of light move inside, and the water fades out towards its rim and near rock, so it has no visible edge. The nearest lake within 45 m also mirrors the floor below (`MirrorPool.Attach`, one extra half-size render). Drops come from `WaterDrips` and send rings across the surface. `StrangeWater.CeilingMirrors` off brings back the floor pools, `HangingLake.ToonRipples` the older ripple bands. Earlier versions are in `Backups/ceiling-water-2026-11-18`.

## Water terrain over the west crack (`WaterTerrain`, `ReverseWaterfall`, `GravityWell`, `WaterDrops`)

Added 2026-11-23 (design approved by Daniel). Boots itself when Scene_World loads (like `DarkTunnels`; the scene file is not changed) and builds once the terrain is complete. All coordinates are at the top of `WaterTerrain.cs`.

- **Reverse waterfall** (`ReverseWaterfall`): a thin column of time water (cyan) rising from a pool on the cave floor under the crack's west chamber (about (-102, -64, 166)), up a shaft it bores through the 10 m crack floor at load (`ProceduralWorld.Bore`, no rebake needed), out of the chamber and about 55 m up into the air, winding a little. Tube mesh + shader `Capstone/World/RisingWater` (ray against the local round column for thickness, refraction of the opaque picture, banded depth, streaks running up), plus climbing drops.
  - Creatures touching it get younger: their remaining lifespan fills back towards what it was when the level started (opposite of erosive water's contact ageing). A Rewind Coil's beads fill at once (`RewindCoil.RefillBeads`).
  - Bubbles (with whoever is inside) and loose creatures are carried up to the top. The player is carried up too (`FallLift`, since 2026-12-05; before that the flow knocked the player out sideways).
  - It regrows rock: 5 small irregular ledges on the chamber walls (`ProceduralWorld.Deposit`, the counterpart of `Erode`), 65% grown at load, the rest one small step every 3 s.
  - Cost (2026-12-06): the creatures inside are re-listed every 0.1 s from those near its bounds (dormant ones skipped); ledge growth checks at most 4 density samples per tick and, once every ledge point is solid, checks only every 30 s. Markers `Fall.Ledges`, `Fall.Scan`, `Fall.Touch`.
- **Gravity water** (`GravityWell`): 6 floating blobs, each a few soft spheres blended into one shape, each with its own "down". One hangs low over the south rim (jump in from the ground), one is the head of the fall, four wander north-east over the crack towards the tower side; the last throws you onto the ruin plateau.
  - Inside, the player swims: the blob's gravity (78% cancelled by buoyancy) and drag replace walking. W/S/A/D swim along the view, Space swims against the blob's gravity. No new keys; the camera does not turn. Uses the player controller's `ExternalMotion` hook.
  - Leaving through the blob's down side throws the player to the next blob (a ballistic launch, so upward throws work); leaving elsewhere keeps the swimming speed.
  - Creatures drift along the blob's gravity; bubbles pop in it. Fire bubbles touching a blob boil it smaller (`fill`), and it refills slowly from the fall. A Cistern Snail inside drinks from it; a snail spraying within 4 m makes it grow (up to 1.45).
  - The pool under the fall is a `GravityWell` with ordinary gravity and no launch.
- **Look**: shader `Capstone/World/GravityWater` ray-marches a signed distance field of each blob's spheres (metaball blend + ripple). Every blob's spheres go to the GPU in one structured buffer (`_WaterLobes`). It also refracts the opaque texture, steps the colour darker in bands with thickness, marches light shafts down through the blob from its "top" (against its own gravity), gives a hard rim and highlight, fades softly against rock (scene depth), and has an underwater look from inside. Drops (`WaterDrops`) are a CPU list uploaded to a structured buffer and drawn as camera-facing quads in one draw call (`Capstone/World/WaterDrops`). Nothing is fogged.
- **Ways across** (no ready bridge): a bubble from the copied Bubble Flower at the fall's foot (or the one by the cave pool) rides up the fall into the head blob, then blob to blob; or tentacle up the regrown ledges to the south rim and the low blob; or the bone child's flight.
- **Test**: `Editor/WaterTerrainCheck` (batch: `-executeMethod WaterTerrainCheck.Batch -waterTest`, or `-waterProbe` for the rock round the crack) writes `Logs/WaterTerrainTest.txt` and screenshots to `ArtCaptures/WaterTerrain`. Backups of the edited shared files are in `Backups/water-terrain-2026-11-23`.
- **Regional water area** (2026-11-24, Daniel: "more water blocks, the feeling of a regional water area"). `WaterTerrain.UseRegionalLayout` (static, default on; off = the six blobs alone, as on 2026-11-23). On top of the six-blob route (unchanged, still one path through it) `BuildRegion` adds:
  - four lakes you can swim around in: **West Lake** (-123, 38, 183), **High Lake** (-94, 55, 211, the biggest), **North Lake** (-113, 31, 221), and the **Crack Lake** hanging inside the crack between its walls (-81, -5, 186.5). Lakes have less drag and refill faster;
  - two more paths: **west** (West Rim Blob on the ground at the west rim -> West Lake -> West Step -> High Lake -> North Step -> landing on the north plateau) and **crack** (South Rim Blob -> Rim Drop -> down into the Crack Lake -> East Rise -> East High -> landing on the south side, east);
  - five loose mid blobs that drain into the nearest lake, and swarms of small satellites (seeded random, kept off rock, off the fall and off each other) round the lakes and a few blobs. A satellite's "down" points at its parent, so its drips and you fall back into it: directions differ everywhere but always lead somewhere;
  - flowing water columns (`WaterStream`, since 2026-11-29; before that dotted drop lines, `WaterDrops.AddPath`, which looked like dark dots): a thin tube along a bent line from blob to blob, bowed along the source blob's gravity, width wavering and narrowing into both blobs, drawn with the waterfall's clear shader (`RisingWater`, streaks run from source to target, `_Coverage` 0.45 so a blob behind still shows), a little spray where it pours in. Three are fed by the top of the fall (to West, Crack and High Lake, they top up its fill), seven run between blobs. On Low (`_WaterSimple`) the waterfall and columns skip ripples, spray and sparkle. Drops now mostly add light (they used to cover blobs behind them with the rock-only picture and showed as dark dots). Backups: `Backups/water-streams-2026-11-29`.
  - **Water ribbons** (2026-12-01, Daniel's reference: a free-floating, twisting band of glassy water): all `WaterStream`s (crack columns, WaterBody Column / Fall) now draw with `Capstone/World/WaterRibbon` instead of the round `RisingWater` tube. The vertex shader flattens each ring into an ellipse whose wide side twists along the stream and drifts over time (`_Twist`, `_TwistSpeed`), sways the centre line in slow travelling S-waves anchored at both ends (`_Sway` x radius, `_SwayLength`), runs wrinkles with the flow and raises little lips on the thin edges (`_Wrinkle`, `_Lips`); `_Widen` / `_Flatten` set the cross-section. Ends taper to 15% and break into tongues. Look: toon by default (`_Style` 1: teal, cyan rim, one hard highlight) plus strong refraction and bright specular streaks on the wrinkles; `_Style` 0 = clear. No CPU cost (all in the shader; mesh 16 sides, uv2.y = 0..1 along, uv3 = ring frame + seed). The swimmable/physics line is unchanged, so the drawn ribbon can sway up to ~0.8 radius off it. Low preset (`_WaterSimple`) keeps the motion, drops wrinkle normals, lips and glints. Test shots: `ArtCaptures/StreamFlora/water_ribbon_*.png` (editor request `capture-water`, `Editor/StreamFloraPass`). Backup of the old stream script: `Backups/stream-flora-2026-12-01`. 2026-12-02 (Daniel: the streams did not blend with the blobs): toon shading now matches `GravityWater` exactly (same teal body over the refracted frame, colours, two-tone bands, cyan rim `step(0.55)`, one clean round highlight on the smooth normal, faint flow streaks); glints and white lips only in the clear style; refraction 0.04, wrinkles 0.12, coverage 1. Also fixed: the tube mesh is wound inwards, so the pass culls front faces (with Cull Back the far side drew with normals facing away, which lit the whole ribbon as rim). First version: `Backups/stream-flora-2026-12-01/WaterRibbon_v1.shader`. `capture-water` now adds a test blob beside the ribbons.
  - Performance: each blob still marches only its own lobes (at most 12; steps through the water grow with its size, `GravityWell.MaxLobesPerBlob`, shared buffer 512). Blobs further than `GravityWell.CullDistance` (320 m) are not drawn; beyond `LodDistance` (45 m from their nearest side) they use cheap shading (24 + 6 steps, no light shafts, normal from the core). Only blobs within 140 m shed drops; streams only run near the camera. `WaterDrops.Max` is 2048. Measured 2026-11-24 in batch on this PC (1920x1080, renders with vs without the water): crack rim 13 ms (old six blobs 8 ms), swimming inside the High Lake 15 ms (that lake alone 11 ms; a full-screen ray march), from above 2-3 ms. Next step if that is too much: draw the water at half resolution.
  - **Half-resolution water** (`World/Water/WaterHalfRes`, 2026-12-05, approved by Daniel): the blobs (`GravityWater`'s `WaterHalfRes` pass) are drawn into a half-size picture before the other transparent things, then laid over the frame (`Hidden/Capstone/WaterHalfResComposite`, bilinear); the material's full-size `UniversalForward` pass is switched off for the game and scene view cameras while `WaterHalfRes.On` (default on, all presets; `Scale` 0.5). Measured (`Editor/ShaderCostBench`, batch, 1080p, High): crack rim 53 -> 33 ms, inside the High Lake 98 -> 59 ms; spawn and meadow unchanged. Looks: thin rims a touch softer; streams and bubbles (other transparents) now always draw over the blobs instead of being sorted with them. Shots `ArtCaptures/ShaderBench/*_water_half.png` / `*_water_full.png`. Toon `_Style` 1 also skips the clear-only work in `GravityWater`, `RisingWater`, `WaterSurface`. Backups `Backups/shader-opt-2026-12-05`.
  - Test: `-executeMethod WaterTerrainCheck.Batch -waterRegion` (`Editor/WaterRegionTest`) logs the layout and timings to `Logs/WaterRegionTest.txt`, screenshots to `ArtCaptures/WaterTerrain/Regional`. Backups of the files before this change: `Backups/water-terrain-regional-2026-11-24` (.cs/.shader saved as .txt).
- **Clear water look** (2026-11-29, Daniel: the water looked dirty; reference: a very clear shallow stream). Shared pieces in `Shaders/World/Resources/ClearWater.hlsl` (golden caustic net from two moving cell layers, min-blended, with warm colour fringes; small ripple normals; crisp sun sparkle; light teal-green absorption that only grows with depth).
  - `GravityWater`: clear refraction of the opaque picture, absorption instead of colour bands, faint sky Fresnel, white sparkles, a thin white foam line where the surface meets rock; golden caustics on rock inside the water and on rock up to 20 m below each blob along its own down (world position rebuilt from the scene depth; the blob's box is stretched that far, `GravityWell.ProjectCaustics` / `ProjectDepth`); from inside: clear with a mild teal haze, soft light shafts, caustics on everything submerged. Cheap (far) blobs: no caustics, ripples or shafts. The Low graphics preset turns the projected caustics off.
  - `RisingWater` (the reverse waterfall): a clear glassy column with thin white streaks, fine white spray on fast crests and a sparkle. `WaterDrops`: clear beads with a white highlight. Cave `HangingWater`: teal-green depth, golden light webs, crisp sparkle.
  - Test in the open editor (runner switched off since 2026-11-29; re-enable in `WaterTerrainCheck` first): write `clearlook <label>` to `Temp/WaterCheck.request` (Scene_World open, not playing): `Editor/WaterClearLookTest` maximises the game view, plays, shoots every view twice (old shaders from `Editor/WaterBefore`, then new) to `ArtCaptures/WaterTerrain/ClearLook`, times them, tests the F10 jump and stops. `Editor/WaterBefore/*.shader` are only these test copies (safe to delete). Backups: `Backups/water-look-2026-11-29`.
- **Cleaner water** (2026-11-30, Daniel: the inside still looked dirty). What made it dirty: the water fully replaced the frame behind it with the opaque picture (which has no other water, drops or creatures, so dark holes and grey showed), a scattered fill colour that went grey-green with thickness, a stepped thickness from the coarse walk through the water (bands), the soft "light shafts" haze inside, and fixed gold caustics even in the dark caves. Now (`ClearWater.hlsl` `CwClearBody`): most of the frame behind shows straight through, the rest is the refracted picture tinted only with depth; caustics, sparkle, sky glint and foam are added light; the exit through the water is refined by halving (smooth thickness); no shafts or haze. Tuning fields on the materials (`GravityWater`, `RisingWater`): **Clarity** (0..1, how much shows straight through; 0.8 blobs, 0.75 fall), **Tint Colour** (light teal-green), **Tint Depth** (metres for the tint to build up; 14 blobs, 6 fall, 4 columns), **Caustic Strength** (blobs, 1.2). Runtime materials: change the shader defaults, or the material in the Inspector during Play to try values.
  - Dark caves: `CaveReveal` also sets `_CaveDarkness`; the water then takes caustic light and highlights from the reveal lights (glow creatures, the baton) instead of the sun: soft cyan-gold, only near them, dim sky glint and foam. Cave water now: the hanging lakes under the rock (`HangingLake`, shader `Capstone/Cave/HangingWater`, no dark fill any more, webs and highlight lit by nearby glows; the nearest one mirrors the floor, `MirrorPool`), their drops (`WaterDrips`, same shader), the pool under the reverse fall (a `GravityWell` pool, `GravityWater`) and the lower fall (`RisingWater`). The older `StrangeWater` lenses / floating blobs and floor mirror pools are switched off (`StrangeWater.HangingLenses`, `FloatingBlobs`, `CeilingMirrors`). Backups: `Backups/water-clean-2026-11-30`.

## Water as an environment element (`World/Water`: `WaterBody`, `WaterSystem`, `WaterRegion`, `WaterLake`)

Added 2026-11-30 (approved by Daniel). Water can be placed in any scene; the crack region still builds itself in code.

- **`WaterBody`** (add to any object). Shape: **Blob** (soft spheres "lobes", ray-marched, a `GravityWell` is built from it), **Lake** (a flat rippled surface at the object's height over Lake Depth metres; rock above the level hides it, so it fills a hollow; shader `Capstone/World/WaterSurface`), **Column** and **Fall** (a flowing tube through the points, `WaterStream`; Flow Speed's sign picks the direction). Forces: gravity Down / Direction / Toward Centre / None, gravity strength, buoyancy, drag, flow, **time direction** (-1 younger, +1 older, Time Rate per second), heat (warm water does not cool fire), Next / Landing for blob launches. Look: **Clarity, Tint Colour, Tint Depth, Caustic Strength**. Scene-view handles (`Editor/WaterBodyEditor`): drag lobes and their radius rings, column/fall points, the lake radius; buttons add/remove lobes and points; saved with the scene. Forces and look can be changed in the Inspector during Play.
- **`WaterSystem`** (made by itself when water exists): keeps every water volume (`IWaterVolume`: blobs, lakes, columns, the reverse waterfall) and answers **`WaterSystem.Sample(position)`** -> inside, depth, gravity, flow, time direction, heat, body. Runs the blobs every frame (shared lobe buffer, distance culling and cheap far shading follow the camera and the GraphicsQuality preset; it took this over from `WaterTerrain`) and their physics step, owns the one `WaterDrops` (`WaterSystem.Drops`). Blob contact (swimming and launches, creature drift, bubbles popping, fire boiling it, snails drinking/spraying) stays in `GravityWell` but finds the blob through Sample; the reverse waterfall keeps its own contact (rejuvenating, Rewind Coil refill, carrying bubbles, shoving the player). Lakes and authored columns/falls get the generic contact here: creatures float/drift with gravity, buoyancy, drag and flow, are aged or made younger, fire bubbles are cooled, Rewind Coils refilled in time water, bubbles carried by a flow; the player swims in lakes. The crack region's own columns have no contact (as before). Other code (e.g. the erosive fluid droplets) can call Sample; `ErosiveFluidSystem` itself is unchanged.
  - Cost (2026-12-06): volumes sit in a 40 m grid (rebuilt on register/unregister or every 0.25 s), so `Sample` and the near-water scan only test the volumes in the point's cell; distance-dormant creatures are skipped. Profiler markers `Water.NearScan`, `Water.Rides`, `Water.Wells`, `Water.Generic`.
- **`WaterRegion`**: a box (Size), number of blobs, how many big ones, radius ranges, share joined by columns, seed. Scatters loose irregular groups (small ones gather round bigger ones), off rock (colliders present at that time) and off each other; small ones' gravity points at a bigger neighbour (Next), some are joined by a column. Builds itself at Start when it has no child WaterBodies; Inspector button **Bake to child WaterBodies** makes them in the editor (undo works), then each can be edited.
- **Crack region**: the blobs and columns built by `WaterTerrain` now sit under a **"Crack Water Region"** group, and each blob (and the fall pool) carries a `WaterBody` (Wrapped: shows and tunes forces/look, does not rebuild). Same look and behaviour as before. The earlier code is in `Backups/water-generic-2026-11-30` (and older layouts behind `WaterTerrain.UseRegionalLayout`).
- **Player controls in water**: blobs (and the cave fall pool) - W/S/A/D swim along the view, **Space** swims against the blob's own gravity, **Left Ctrl** dives along it (new), no jump; leaving through the blob's "down" side throws you to the next blob. Lakes - the same keys (Space up, Left Ctrl down); Space at the surface lifts you out. Reverse waterfalls carry the player up (`FallLift`, see below); thin columns can be ridden (`WaterRide`). Hanging lakes in the caves are scenery.
- **Performance**: the water grid narrows the volumes that Sample checks. Lakes with a single surface pass do not ray march. Generic contact is skipped when there is no lake or authored column. WaterHalfRes applies to the ray-marched blobs across all graphics presets.

## Region water (`World/Water/RegionWater`)

Added 2026-11-30 (Daniel: "water terrain in the regions, a reverse waterfall up to the sky island, obstacles and decor, layered like Big Walk"). Boots itself when Scene_World loads (scene file unchanged) and builds once the terrain is complete, from rays against the finished ground, under the group **"Region Water"**. `RegionWater.Enabled = false` leaves it out. Coordinates at the top of `RegionWater.cs`.

- **Sky Fall** ("Sky Fall" group): a reverse waterfall (WaterBody Fall, radius 1.3 m, flowing up, time water: creatures in it grow younger) from the flower field's east side (foot near x -64, z 52, outside the island's shadow) winding up the island's west flank (pushed off its rock) and curling over the edge into a **lip pool** (blob) with a shallow **lake** on the island top behind it. Four **blobs** peel off on thin columns at 28/47/64/80 % of the height.
  - Since 2026-12-05 the fall starts from the Spring stone of the sky climb, not the field (see "Sky climb"). Since 2026-12-07 it carries the player only as far as Rest 4 of the climb (`FallSetDownStone`); bubbles and creatures still reach the lip pool.
  - Ways up: walk into a bubble from the two Bubble Flowers at the foot; the flow catches it (`WaterSystem` generic contact: bubbles held, no time limit) and carries it up into the lip pool, where it bursts and you swim out onto the island. Or climb the rocks at the foot to the lowest blob and hop: each blob throws you to the next, the last into the lip pool. The floating-stones route is untouched.
- **Basin Lake**: a small lake in the lowest hollow of the mushroom basin (the level grows to the largest ring still enclosed by ground), with rocks and crystal clusters on its shore (no bones: the ribcage and the vertebra arc over the basin were removed 2026-12-05).
- **Slope Cluster**: a `WaterRegion` (10 blobs, 1 big, 40 % joined by columns) about 13 m over the flower slope's west side (x -112, z 18).
- **Decor, three layers** (reusing DecorShapes, BoneComb, ArtDirection/Crystal, Landmarks/Flora, the terrain's own material for rocks): near - crystal shard and blue-teal flower clusters in loose vignettes at the water's edge; mid - icy bone ribcages the water rises through (fall foot, basin lake), crystal arches over the ways in, rock heaps to climb (colliders); far - giant vertebra arcs (34 m over the fall foot, 24 m over the basin) and tall crystal spires (island edge, slope). Spots are found by rays, kept off water, steep ground and each other. Each site's decor is merged into one mesh per material; only rocks and ribcages get a (merged) mesh collider.
- Not done: blue light shafts and floating ribbons; the decor was not seen in Play yet. Backups: `Backups/water-regions-2026-11-30`.


## Water style: Toon (default) and Clear, Tyndall shafts (2026-11-30)

Daniel: the specular dots looked like floating light orbs; bring back the ray-marched volume with light shafts, and the earlier toon look ("this picture looks good" = the 2026-11-24 water, shader in `Backups/water-look-2026-11-29/GravityWater.shader.txt`, same as `Backups/water-terrain-regional-2026-11-24`).
- **Style** slider on `GravityWater`, `RisingWater` (fall, columns) and `WaterSurface` (lakes): **1 = Toon** (default): flat saturated teal, two-tone depth bands (Toon Shallow / Deep Colour, Depth Range, Bands), crisp cyan rim, one clean round highlight per blob, more wavy refraction; it covers ~75 % instead of fully, so water behind never shows as a black hole. **0 = Clear**: the clean clear look (Clarity / Tint Colour / Tint Depth).
- On top in both styles (`ClearWater.hlsl`): **Tyndall shafts** (`CwShafts`): soft beams marched through the water volume (blobs: light coming in against their own gravity; lakes: from the sun, straight down in the caves), banded into three clean steps in Toon, smooth and jittered per pixel in Clear; **caustics with soft rainbow fringes** and faint **rainbow light patches** on rock under the blobs and on lake beds; **soft broad foam** where water meets rock and on the fall's fast crests. The tight sparkle dots are gone: Clear uses a broad soft highlight with faint glints along the ripples (`CwSoftHighlight`, Highlight Softness); the cave hanging lakes too.
- New fields: Style, Shaft Strength, Shaft Density, Highlight Softness, Foam Amount (plus the Toon colours). Drops are cyan beads again (still mostly added light).
- Performance: shaft steps come from `GraphicsQuality` (`_WaterShaftSteps`): 10 on High, 5 on Medium, 0 on Low (off, and cheap far blobs never march them). Backups: `Backups/water-tyndall-2026-11-30`.

## Stylized look (StylizedRim)

On since 2026-11-30 for decorations across the whole map, applied at Play start. Scenes and prefabs keep their old
materials (that is the backup); set `StylizedLook.UseByDefault = false` to start with the old look again.

- Shader `Shaders/World/StylizedRim.shader` (`Capstone/World/StylizedRim`): two flat saturated tones with a hard
  light/dark cut, facet rim, optional rainbow facets (`_BodyIridescence`), one clean highlight dot from a fixed
  camera-relative key light, and a bright silhouette line of even pixel width (inverted hull pushed in clip space).
- Palette `Resources/StylizedPalette.asset` (`World/StylizedPalette.cs`): one theme per element: Time (cyan/deep
  blue), Life (lime/deep green), Light (rainbow facets, white line), Heat (red), Stone (cream/indigo, white line).
  Edit colours there; outline width is in pixels.
- `World/StylizedLook.cs`: swaps renderers using shader `Capstone/World/Decor` (not under a `Creature`) to the theme
  picked from the piece's name (only `Decor_*` pieces: NeedleBeards/HangingVeils/Shell = Time, mushrooms/polyps/
  fronds... = Life, arches/obelisks/cairns... = Stone). Kept old (Daniel 2026-11-30): crystals and shards, the flower
  meadows ("Flower field", "...meadow" groups) and the crystal sky island (group name or position). Passes at scene load and after 5, 20, 60 s catch pieces made
  later. Dev builds/editor: **F12** = old look / stylised look. Organic pieces do not sway with the new shader.
- Batch before/after captures: `Editor/StylizedRimPreview.Batch` with `-stylizedPreview` (run in a project copy)
  -> `ArtCaptures/StylizedRim/*.png` (left old, right new), log `Logs/StylizedRimPreview.txt`.

## Black Flow Contours density

`Shaders/World/BlackFlowContours.shader` exposes **Contour Density** (`_LineDensity`) over **0.1-40**. Lower values space the contour lines farther apart; try 0.5-2 for sparse lines. The shader's internal minimum is also 0.1, so values below 1 remain effective. Existing material values and the default of 18 are preserved. **Pattern Scale** independently controls the world-space size of the flow pattern.

Density also decreases with world-space elevation. **Low Area Top (World Y)** (`_LowAreaTop`, default 8) sets the upper boundary of the full-density low area; raising it expands that area. **High Area Starts (World Y)** (`_HighAreaStart`, default 24) is where the smooth transition finishes. **High Area Density Multiplier** (`_HighDensityRatio`, default 0.25) scales the base density at and above that elevation. Set it to 1 for uniform density. Both height fields accept negative coordinates and should be ordered low < high; the shader guards a collapsed/reversed interval with a minimum 0.01 m transition. The absolute density minimum remains 0.1. These settings belong to each material, so different objects can use different height bands.

## Main forest oyster trees

Four standalone drag-and-drop versions are saved in `Assets/Prefabs/WorldDecor/OysterTrees/`: 3.4 m / 1 layer, 7.6 m / 2 layers, 10.3 m / 3 layers, and 16 m / 4 layers. See the [prefab guide](../../Prefabs/WorldDecor/OysterTrees/README.md) for placement, independent materials, LODs, static stalk collision, rebuild/validation menus and limits. These baked Prefabs do not need the main forest generator and do not change scenes. Their independent `Assets/Materials/World/OysterTrees/` materials preserve user shader edits when rebuilt.

`Editor/WorldForestOysterTrees.cs` and `World/OysterForestGeometry.cs` reshape only Scene_World's `02 Placeholder forest` into closed round-to-oval oyster caps with rounded fleshy lips, a narrow rear joined into the stalk, and decurrent underside gills. Every cap has a complete perimeter, upper skin, underside and curved edge wall. Both LODs keep the oval silhouette and rolled edge; the near LOD has finer gills. Adjacent cap bearings differ by 123-147 degrees. `Shaders/World/OysterForest.shader` fades from pale mint nearby to deep green over 8-70 m from the rendering camera.

Open Scene_World outside Play mode and run **Tools > Capstone > World Map > Reshape Main Forest As Oyster Mushrooms (Assets Only)** to rebuild. The command updates existing `WorldForestUnified`/`WorldForestFinish` mesh sub-assets, two plant materials and the thin green outline material in place, retaining GUIDs, file IDs and existing references. It does not save scenes or rebuild the world. It rejects destination meshes/materials shared by loaded objects outside the main forest. Other scenes referencing these same generated assets also see the revised geometry.

`OysterForestVisuals` bootstraps only this main forest, including inactive streamed trees. Original height ordering is redistributed from one fifth of the original maximum through that maximum (currently 3.198-15.988 m): 15% occupy the short band (20-40% of maximum), 75% the medium band (40-72%), and 10% the upper band (72-100%). World heights below 5.5/9/12.5 m have 1/2/3 layers; taller trees have 4. Each upper cap is larger than the preceding one (bottom-to-top radius factor 0.35-1). The upper skin is a low, full convex dome (profile coefficient 0.36, previously 0.65), with no flat plateau; the underside follows that same dome with a fleshy thickness, and its gill ridges follow the curved underside exactly. The base crown radius is 21% of tree height (previously 17%), with a deterministic per-layer minor/major axis ratio of 0.64-1, mixing elongated ovals and near-circles in both LODs. The rolled lip retains volume.

Every tree generates its stalk and both crown LODs from the same height, bearing and curvature, avoiding mismatched shared-mesh junctions. Crown width also follows the actual world height rather than stretching only Y. Before generating, the pass reserves conservative canopy volumes, tallest first: it rotates the whole layer arrangement to avoid neighbouring stems and crowns, then reduces crown width if needed. Internal cap bearings remain 123-147 degrees apart. Reservations include fleshy lip/curvature margins; `ClearanceFailures` and the final `ClearanceConflicts` report unresolved neighbouring-tree envelopes. This clearance does not test unrelated rocks, terrain or creatures.

The tree root and ecological anchors stay fixed; the trunk collider height, centre and radius follow the new body. Outlines and both LOD bounds use the matching generated geometry. Runtime meshes are released when the forest unloads. Edit mode shows the shared asset defaults; Play mode resolves individual heights, sizes and clearance.

Verification: compile and rebuild; inspect top/side views and the dense grove; in Play mode check all 795 trees' layer counts, approximately 3.2-16 m heights, and zero final canopy/stem reservation conflicts. Captures/results are in `ArtCaptures/OysterForest/`. Caps now have runtime solid platforms and load-driven bending; see settings below. Rerun this pass after older forest art tools. The body shader is `Capstone/World/Midnight Bubble Oyster` (`OysterForest.shader`): transparent blue glass caps with pale edges, Fresnel reflection, bubble highlights, a solid bright rolled lip, deep-blue underside and white gill lines. Stalks are opaque deep blue without Fresnel or extruded outlines. Vertex alpha remains the surface contract: stalk 0, top .25, underside .65, ridge .78, lip 1. Angular coordinates interpolate directions to avoid a false UV-seam stripe.

`OysterGlowOutline.shader` draws only the rolled lip, without depth writes, so it cannot fill the transparent cap with an opaque inverted hull. Cap Center Opacity, Cap Edge Opacity, Underside Opacity and Glass Reflection Strength control clarity. Color controls remain in the material Inspector. Caps use premultiplied transparency with no depth writes; stalk materials use geometry queue and depth writes. Overlapping transparent caps retain Unity renderer-sorting limitations. No scene lighting or Bloom settings are changed.

`OysterTreeMaterialSync` mirrors Shader and material settings bidirectionally between the three original standalone materials (`Assets/Materials/World/OysterTrees/`) and their main-grove equivalents (`ForestCrown_OrganicInk`, `ForestVines_OrganicInk`, `TreeDarkBrownOutline`). It polls Inspector edits, supports Undo and saves material assets after edits settle; it never saves scenes. Duplicate materials are excluded for independent styling. Geometry rebuilds preserve authored materials. The explicit Apply Midnight Bubble Look menu resets colors and glass defaults.

The main forest retains its three materials under `Assets/Generated/WorldForestFinish/`; standalone prefabs retain independent materials under `Assets/Materials/World/OysterTrees/`. **Tools > Capstone > World Map > Apply Midnight Bubble Look To Oyster Materials** (`Editor/OysterTreeMaterialSetup.cs`) explicitly restores the authored default shaders/colors on all six materials. It does not touch scenes or meshes. Main-forest geometry rebuild also restores defaults on its three materials; standalone Prefab rebuild preserves the user-edited standalone materials. Inspect `CapTop.png`, `CapDetail.png`, `Forest.png` and `Prefabs.png` under `ArtCaptures/OysterForest/` for current appearance.


## Sky island underside (SkyIslandUnderside)

Baked into Scene_World (2026-12-01) by `Editor/SkyIslandUndersideBake.Batch` (batch, no menu; run it in a project
copy and copy the scene back): the "Giant ore gem" (group "08b Giant ore gem", built by
`Editor/WorldMapIslandCrystals`) keeps its shape but uses `MAT_World_Inner` (underground material); its loose shards
and coloured glow lights are switched off; "Quartz clusters" (mesh `Assets/Generated/WorldMap/SkyIslandQuartz.asset`,
material `Resources/SkyIslandQuartz.mat`, refracting `Capstone/ArtDirection/Crystal`) holds about 160 clusters of
clear hexagonal prisms on the gem's side and bottom faces. Cluster maths and `SizeScale` (0.55) are in
`World/SkyIslandUnderside.cs`; nothing runs at Play. Rerunning WorldMapIslandCrystals rebuilds the old gem.

`SettleWhenGroundReady` now sets an object down on the ground-layer surface nearest to where it was placed, not the
first one hit from 20 m above (field bubble flowers were landing on silk tree crowns and floating).

## Sky island core (SkyCoreCrack, 2026-12-02)

Replaces the look above: the gem shell is hollow and cracked open all round (five large gashes with branches), with
one orange-red core crystal in the middle, visible from every side; small pale/black quartz grows only along the gashes.
Drawn with the underground lines (`SkyCoreUnderLines.hlsl`: rings and a few rays round the core) gathered round the
gashes and dissolving into quiet dark faces; one orange-ember-plum-violet ramp led by the core, dark violet quartz.
Built by `Editor/SkyCoreCrack` into "08b Giant ore gem.../Sky core" (meshes `Assets/Generated/WorldMap/SkyCore`,
shaders `Capstone/World/SkyCoreCrystal`, `SkyCoreWall` (inside), `SkyCoreRock` (outside: replaces MAT_World_Inner on
this shell only, so no jagged terrain lines)). Gash outlines, core and quartz sizes are in the script, colours are the
shader defaults (a build resets the materials). The core's light drifts in the shader; no runtime script. The shell and
core have mesh colliders (the hollow can be entered); the quartz has none. Request file `Temp/SkyCore.request`: state,
build, check (how much of the core shows from 72 directions), capture, save, restore (`restore` = old shell and the 160
old clusters, kept switched off as "Quartz clusters"). Earlier versions: `Backups/sky-core-v1-2026-12-02` (one-sided),
`Backups/sky-core-v2-2026-12-02` (same shapes, orange-lit rock),
`Backups/sky-core-v3-2026-12-03` (black/white contour lines),
`Backups/sky-core-v4-2026-12-03` (full cyan/purple grid).

## Mushroom basin level (2026-12-05)

"Plant your way out": the basin floor (about -35) sits under a 12-20 m wall all round, and the slope above the -9 band is
too steep to walk in the north and east (player slope limit 40 degrees). Baked into Scene_World by
`Editor/WorldBasinLevel(.Build).cs`, group "06e Basin level (2026-12-05)" under "06 Mushroom basin". Request file
`Temp/BasinLevel.request` (result `Temp/BasinLevel.status`) or batch `-executeMethod WorldBasinLevel.Batch -basinLevel
"build check save capture"` (result `Logs/BasinLevel.status`). Commands: state, probe, build, check, capture
(`ArtCaptures/BasinLevel`), save, restore. `build` replaces the group (hand edits inside it are lost).

- **North climb to the rim lookout**: plum shelf-fungus brackets grown out of the wall (solid, convex colliders, the
  alien cap material). Gate 1: the terrace is 12.6 m above the walkable wall foot: a young Mushroom Tree carried
  there and planted (12 m bounce cap after 120 s), or goo hands. Gate 2: Step 1, Step 2, Balcony, Step 3, Step 4,
  each 5.2-5.8 m above the last (edge gaps 0-2.5 m): a jump boosted by Mushroom Essence (about 6.9 m with the lip
  pull, 20 s) or a carried BounceShroom (about 9.2 m); a plain jump reaches about 3.9 m. Small solid trees on the
  terrace and the balcony make the essence (and, left alone, a shroom). From Step 4 the slope to the rim is
  walkable; a rock spur on the outer side looks north over Flame Canyon to the tower ruins.
- **Lake shore**: a Recycle colony (CompostCreature prefab) at (88, -36, 21): corpses -> flowers -> goo.
- **East stair**: marcus's shelf fungi 5-12 are switched off; one bracket 8.2 m above the foot (a carried shroom
  reaches it, essence does not), then 5.7 m to shelf 4 (essence or the shroom again).
- **Switched off, not deleted**: those shelves and marcus's floating "Chimney Top (exit)" ledge with its relic. The
  west exit is unchanged (marcus's West Nest, a carried shroom from the west nursery cap).
- **Back**: `restore` (names in `Backups/basin-level-2026-12-05/restore.txt`) or the scene copy in that folder.
- **Fallback exit, west wall** (2026-12-08, `Editor/WorldBasinLevel.Fallback.cs`, group "06f Basin fallback exit
  (2026-12-08)" beside the level group, so `build` keeps it; meshes in `Assets/Generated/WorldMap/BasinFallback`): the
  probe found no way out without creature tools (the floor walk tops out about -28, the outside walk comes down to the
  -10 band). Eight plum shelf brackets wind up the west wall from a162 to a193 (towards the flower field), 2.3 m apart
  in height with 0-0.7 m edge gaps, so a plain jump climbs them; glow sacs on every other step mark the way. The top
  step meets the -10 band, which is walkable out of the basin. The creature routes stay the quick ways out.
  Commands: `fallbackprobe` (read-only: per angle the floor walk's top and the outside walk's bottom, map in
  `Logs/BasinFallbackMap.txt`), `fallback` (rebuild), `fallbackcheck` (walk plus plain jumps up to 2.6 m, or
  `fallbackcheck:<m>`: reports whether the floor now meets the outside, and each step's rise, gap and headroom),
  `fallbackrestore` (removes it). After the build: way out at (55, 27).
- **Maze ridges and colonies** (command `maze`, child group "Maze ridges and colonies"): three wobbling rings of rock
  ridges round the crown (terrain material and layer, 4.5-6.5 m high: over a plain jump, under an essence jump),
  broken by planned gaps and wherever marcus's gameplay pieces, the creatures, the lake or the climb feet are, plus
  short spurs that end in nooks. About a third of the ridge ends ramp down at about 30 degrees, so ridge tops are a
  second, higher path. Dense mushroom colonies line both feet and the tops of every ridge (medium caps are their own
  objects so the cap pattern keeps its scale; small caps, stems and glow beads are merged per ridge, no colliders),
  plus clumps on the open floor. `paths` flood-fills the standable 1 m grid from the floor and lists which key
  places a walking player still reaches (map in `Logs/BasinLevelPaths.txt`).
- **Outskirts and colour** (2026-12-05): colonies run at twice the first density, and an outskirts pass
  ("Outskirts 鈥?colonies over the rim") carries clumps and some 4.5-9 m colony mushrooms up the walls and over
  the rim (r 57-108 m, out to 132 m in the west towards the flower field), thinning with distance and keeping off
  other colliders. `recolour` turns the white decor mushrooms (MAT_Decor_Organic) round the basin to Alien_Stalk and
  the lake Recycle's green moss to plum copies (`Basin_MAT_Compost_*`); Alien_CapPale and Alien_Net were re-tinted
  plum (old values in `Backups/basin-level-2026-12-05`). `colours` lists the materials in the basin and flags white
  or green ones. Captures 11-12 show the outskirts.
- **Giant canopy** (2026-12-05): 50 mushrooms of 14-30 m (22 on the floor, the rest over the rim), solid stalks
  with capsule colliders on the terrain layer, caps without colliders and above every jump or launch, so they shade
  the routes without opening a shortcut. Ridge-top and outskirts tall mushrooms were raised to 5-9 m and 7-14 m.
  Later the same day (Daniel: caps looked like they floated, the player fell through them): stems are thicker
  (capR x0.22), every medium and giant cap has a convex MeshCollider (landable), stems over 3.5 m a capsule.
- **Stems fix (2026-12-06)**: the merged meshes (stems, small caps, beads, giant stalks) are built in world space
  but were parented with local identity under "06 Mushroom basin" at (125, -36, 40), so they drew 125 m east and
  36 m underground and the separate caps looked stemless. `Merge` now zeroes the world pose, and merged mesh assets
  carry a build stamp (`Maze_<MMddHHmm>_...`) so an older saved scene never draws a newer build's meshes.
  `stemcheck` lists caps with no drawn stem under them (`Logs/BasinStemless.txt`); `stemfix` adds stems to them.
  After the fix: 28 left, all wall brackets, shelf fungi and the grove's hanging lamps (no stem by design).
- **Floating decor check**: `floaters` (read-only) lists placed decor (Decor_* and prefab roots, hanging and flying
  things skipped by name) whose ground is more than 0.7 m below it, in `Logs/BasinFloaters.txt`; `ground` moves
  the ones with a gap up to 15 m down onto it (larger gaps are buried items or holes, left alone). `ray:x,z;...`
  lists every collider straight down.
- **Known limits**: reach numbers are from the controller's jump speed, gravity and launch speed, not play-tested
  (the fallback stair too: its check is a grid walk, not a Play run);
  a planted tree alone also clears the east stair (the long way: carry it and wait two minutes).

## Alien mushroom basin (2026-12-02, replaces the amber look)

Baked into Scene_World by `Editor/WorldBasinRestyle.Alien.cs` (commands `alien`, `alien-restore` in `Temp/Basin.request`;
`ground` reports whether the terrain preview exists). Group "06d Alien fungal grove"; "06c Amber fungal forest" is switched
off, not deleted. `alien` rebuilds the group and wipes hand edits in it. Do not run `stones`/`stones-restore`: the climb is now
"07b Sky climb level".

- **Look**: ink-plum bodies with the world's ring/ray lines (`Shaders/World/BasinBloom`), warm light only under and
  inside, pale nets. Five forms: terrace discs, veiled hoods, cages round a glowing core, crowns of arms, hanging lamps.
  Nine spaced heroes, smaller growths round each, mycelium on the ground with slow light pulses linking them.
- **Colour rule**: coral red = bouncy (pads, bounce caps, carryable nursery shrooms); plum = solid. `MushroomTree` paints its
  own cap, so its material fields on the basin instances are set too.
- **Colliders**: capsules on stems, convex caps, a sphere per cage; nets, arms, lamps' threads and mycelium have none.
  Bounce routes and ledges are kept clear by bounds. Not play-tested.
- **Back**: `alien-restore` (uses `Backups/basin-alien-2026-12-02/restore.txt`) or that folder's scene copy.
- Builds and captures generate the editor terrain preview first; without it an empty layout can still report ready.

## Amber mushroom basin and the moved sky-stone climb (2026-12-01)

Baked into Scene_World by `Editor/WorldBasinRestyle` (request file, no menu: write commands to `Temp/Basin.request`
with Scene_World open, result in `Temp/Basin.status`; `basin`, `stones`, `capture` 鈫?`ArtCaptures/WorldBasin`, `save`,
`basin-restore`, `stones-restore`, `dump`, `overlap`). Nothing runs at Play.

- **Basin look** (group "06c Amber fungal forest" under "06 Mushroom basin"): honey/cream tree mushrooms on pale curved
  stems in five cap kinds (flat, wavy/ruffled, shallow funnel, tall bent bell, lumpy dome), some giants with shelf caps
  down the stem, mid mushrooms in leaning fans, small clusters, dark green moss mounds on the floor only, pale strands
  under the caps, orange frills on cap tops. Colliders: capsules along each stem, convex caps (smooth lid, no lip to
  wedge on; funnels are concave but shallow); stacked caps keep at least 7 m headroom. Everything stays clear of every
  bounce route, ledge and pad. The light shafts were removed (2026-12-02); `Shaders/World/LightShaft.shader` is unused. marcus's gameplay pieces keep their places; their
  materials are swapped to `Amber_*` copies in `Assets/Generated/WorldMap/AmberGrove` (originals untouched), cap glow
  lights are warm. Old look: `basin-restore` (uses `Backups/basin-amber-2026-12-01/restore.txt`) or the scene copy
  `Backups/basin-amber-2026-12-01/Scene_World.before.unity`.
- **Sky stones** ("07 Floating stones"): the climb now starts on the ground between the flower field and the basin
  (47, 5, -3), spirals up beside the basin, runs west along the island's south side, spirals again west of the field and
  ends at the unchanged altar on the island's west edge. Outlying decoy stones cut from 75 to 22. Broad stones and short hops low down; smaller stones, wider
  gaps and bigger rises higher up, 9 bubble-flower crossings in the upper half. Hanging tentacles, bubble flowers and
  their guide lanes moved with it; ground decor under the first stones was nudged aside. Old route: `stones-restore`.
- **Rim** (2026-12-02): the WorldDecor group "Mushroom basin rim" (pale polyps/bladders/sacs that read as bones) is
  switched off; "Rim moss" and "Rim mushroom clusters" carry the basin look out to about 30 m past the edge (not into
  the flower field or under low sky stones). `basin-restore` switches the old group back on.
- **No more cave darkness in the open basin**: `DarkTunnels` darkened everything below y -30 and `AerialPerspective`
  switched to the inner-world fog below the crust middle, both by height alone; the basin floor is at -35..-43. Both now
  also require rock overhead within 45 m (`ProceduralWorld.TryFindSurfaceAbove`, checked every 0.2 s).
- Known limits: the basin terrain itself is still the world's black ink (moss covers much of the floor); no haze layer
  beyond the shafts and warm spores; generated meshes are about 35 MB of text assets.

### Water joins and regional colour

- A `WaterStream` end inside a `GravityWell` joins it: the blob's drawn surface flares out along the stream (`FindNeck`, at most 4 necks per blob, visual only, not in `Distance`) and the ribbon, round and still there, fades in over the neck. Authored columns look for a blob at their ends 1 s after they appear. Streams ending in lakes or in the reverse fall only fade out.
- `Water/WaterRegionTint` gives Scene_World five soft region tints (field, basin, island, canyon, caves), read by blobs, streams, lakes and falls through `CwRegion` in `ClearWater.hlsl`. Shallow water over ground shows wet ground through a wandering shore instead of a cyan line. Not covered: `ErosiveWater` pools and the cave hanging/mirror water.
- Check in edit mode: `capture-water` in `Temp/StreamFlora.request` draws two joined test blobs and two test shores.
- Streams move themselves off rock and off blobs they do not belong to about 1 s after they appear (`AvoidPass`), and sway less where walls are close. The reverse waterfall is drawn by a visual-only ribbon (its physics stay on its own curve), without climbing drops. Golden caustics were removed from blobs and lakes; cave water's light webs are cyan. `ErosiveWater` uses the toon rim and highlight (look only).

### Riding streams (`Water/WaterRide`)

- A thin stream is a one-way road between blobs; chevrons on it show it can be ridden and which way. Get on by touching it in the air, or by swimming out through its mouth from the blob it leaves. W faster, S slower, A/D lean, Space jumps off along the view, Left Ctrl lets go; at the end it sets the player into the blob. Creatures and bubbles are carried by every thin stream too.
- Feel (2026-12-07, Daniel: getting in did not always carry you off naturally, and leaving shot you out with a strange burst of speed; not play-tested since): the stream takes hold from 1.1 m outside its surface (was 0.8), starts at 3 m/s or more along the flow, and for the first half second the pull onto its line and the change of speed are soft and firm up (`EaseIn`). Leaving never adds speed: the end of a stream and the Space jump used `SmoothFirstPersonController.Fling`, and while flung the walking keys push without a limit (`MovePlayer`'s force branch, `SpeedControl` skipped), so holding W at the end added up to 28 m/s in 0.4 s. They now use `WaterRide.Release` (the velocity is set once, then the controller's impulse motion: speed kept until landing, keys steer but never add speed above walking). Other callers of `Fling` (tentacle cords, springs) still have that push.
- The reverse waterfalls are not ridden this way: they carry the player up themselves (`FallLift`, see "Carried up the reverse waterfalls").
- Blobs: swimming goes where it points; with no input the body stops instead of drifting out. The launch to the next blob only happens when swimming or looking towards it.

## Sky climb (Scene_World, layout 2, 2026-12-07)

**State on 2026-12-08: the design below is in the code, in `Scene_SkyClimbTest` and in Scene_World.** On 2026-12-07
Daniel asked to change the light test scene first and bring Scene_World along when things were settled; on
2026-12-08 he asked for it, and the climb was rebuilt in Scene_World (`Temp/SkyClimb.request` `state build check
save`): the same `check` lines as the test scene, no "!!". Compared with the commit before, only the expected
objects changed (new: `Spire step c`, `Spire ledge 6`, the sink stream, "Ground waterway (opens at the Sink bowl)",
two spire bubble flowers, two bounce caps, the nursery tree; gone: `Sink water 1/2`, "Landing in the bowl", "Spring
waterway (opens at the Spring)", the flower on Rest 2). Not played in Scene_World (weak machine). The test scene
was not copied again from Scene_World: it holds the same layout from its own build (its stone meshes stay in
`SkyClimbTest/Stones`). The rule stays: try layout changes in the test scene first, then repeat the build in
Scene_World when asked. In Scene_World `check` also lists things standing near the stones ("near:" lines: colony
caps by Start and Fork, one of them on top of the Fork at (24, 15, -17), a giant cap by Rest 1, island pebbles by Rim g); they are not made by this build and were not looked into.

Group "07b Sky climb level": 45 route stones and 4 outlying ones saved in the scene (meshes in
`Assets/Generated/WorldMap/SkyClimb`); `SkyIslands` only makes the altar island. The start and the altar did not move.
Layout 2 (Daniel: the route ran too straight, with no left/right or up/down, and too many stones that looked untidy
from the ground) keeps everything up to Rest 2 and replaces the rest (it had 66 route stones and 18 scattered ones).

- Shape language: flat rough tops can be pulled up onto by hand; bare domes have no lip (goo or another way round).
- The route, each part ending at a rest (quartz horns, one more per rest, Rewind Coil):
  1. **Threshold** (unchanged): no creature needed; the tower ledge by ledge or the outer line, to Rest 1.
  2. **Dome wall** (unchanged): the bare dome, to Rest 2.
  3. **The sink**: the only descent, and the first water of the climb. A stream to ride
     (`Sink stream (Rest 2 to the Sink bowl)`, `WaterRide`: touch it and be carried, about 4 s at 7 m/s, W faster,
     S slower) pours off Rest 2's top and bows down 8 m into the `Sink bowl`. Arriving in the bowl opens the ground
     waterway (below). A miss lands on `Sink catch`, whose bubble flower lifts back to the bowl. (Daniel, 2026-12-07:
     the first water met did not carry the player along, as two floating blobs, and opened nothing.)
  4. **The spire** (re-laid 2026-12-07; Daniel: Rest 2 to Rest 3 was a bit hard and did not grow harder as it went):
     three steps zigzag off the bowl, then six ledges wind anticlockwise round the tower `Rest 3` from its bowl side
     to its south side. Each hop is a little more than the one before. Measured by `check` ("hop" lines): rise 1.8,
     2.0, 2.2, 2.4, 2.5, 2.6, 2.7, 2.8, 2.9 m with gaps 1.2, 1.4, 1.7, 1.8, 2.0, 2.1, 2.1, 2.3, 2.5 m, tops from r 3.0
     down to r 2.0; the last hop onto the rest is easy again (2.1 up, 0.9 across). Before, all eight hops were about
     3 m up and 3 m across onto tops of r 1.7-2.4. Stone shapes are not round, so after moving a spire stone run
     `check` and read the gaps. Goo in the bowl for those who climb the face instead.
     **Upper part with bubble flowers** (later on 2026-12-07; Daniel: one or two bubble-flower hops in the later
     part): the three steps and ledges 1 to 3 keep that ladder (rise 1.8 to 2.6 m). Then ledge 3 to ledge 4 (4.8 m
     up, 4.0 m across) and ledge 5 to ledge 6 (4.4 m up, 3.4 m across) are too high to jump: a bubble flower on the
     near ledge sends its bubbles out beside the tower (`Beside` in the builder keeps their hanging point 4.5 m
     off the tower wall), step into one near the flower and press Space near the far ledge (a bubble's Space throws
     4 m up). One plain hop between them (ledge 4 to 5, 2.8 m up). Ledge 6 stands 1.5 m above Rest 3: the last move
     is a jump down onto the rest. Ledges 4, 5, 6 are at 216, 256 and 308 degrees round the tower; Rest 3's horns
     moved to 25 degrees to stay clear of the arrival.
  5. **The water stretch**: a thin stream to ride (`Water slide (Rest 3 to the Spring)`) from Rest 3's
     top, sagging over `Slide catch`, to the south rim of the `Spring` stone; then the Sky Fall out of the Spring's
     pool, which carries the player up one stretch and tosses them onto `Rest 4` (see below). `Slide hook` overhead
     holds a tentacle for the other way across.
  6. **The rim arc**: seven stones round the island's west side to the altar, with one gate (Rim c to Rim d, 16 m: the
     sky spider on Rim c spins the bridge, or the tentacle under `Rim hook`); `Rim catch` hangs under it.
     **Mushrooms** (2026-12-07; Daniel: some mushroom design in the later part, to make it less plain), all the
     `MushroomTree` prefab, placed by `Mushrooms` in the builder: a **bounce cap** (small static tree, coral cap
     1.2 m high, r 1.3) on `Rim a` and on `Rim e`, on the side of the next stone, which is now too high to jump
     (Rim b 5.0 m up, 2.7 m across; Rim f 4.4 m up, 2.4 m across; Rim e lies 1.3 m below Rim d, a jump down).
     Stepping on a cap throws about 8 m high (22 m/s, gravity 30); hold towards the next stone. A **nursery tree**
     on `Rest 4` (small, grown, solid plum cap, not static, at 40 degrees): it makes essence and in time drops
     Bounce Shrooms, to carry along the rim (the same piece as the mushroom basin's gate trees). The spider moved
     from Rim b to Rim c, because the bounce from Rim a comes down on Rim b.
- Three gates are wider than a jump: Rest 2 to the bowl (water), Rest 3 to the Spring (water), Rim c to Rim d. No
  return stones any more: each catch shelf has a bubble flower that lifts back up.
- **The Sky Fall carries the player only from the Spring to Rest 4** (`RegionWater.FallSetDownStone`, `WaterBody.setDown`,
  `FallLift`): at the point of the flow nearest to Rest 4 the player is tossed onto the stone. Bubbles and creatures
  still go on to the lip pool, so a bubble from the Spring's flower remains a ride to the top. Empty
  `FallSetDownStone` = the player is carried to the top as before 2026-12-07.
- **Ground waterway** (`World/Water/SpringWaterway`; the class keeps the name of its first place. Daniel 2026-12-07:
  reaching the middle water opens a water road between there and the ground, both ways). A component on
  "Ground waterway (opens at the Sink bowl)" in the group's Water child holds only settings (`foot`, `setDown`,
  `mouth`, radii). The first time the player comes within 7 m of the middle of the Sink bowl's top, it opens for good
  (`LandmarkProgress` unlock `spring-waterway`, in `Reflection/landmarks.json`; `LandmarkProgress.ResetAll` closes it
  again):
  - down: a thin falling strand (33 m) from the bowl's east rim to the ground outside the petal labyrinth (foot at
    x -18, z 18): walk into its mouth, ride it (`WaterRide`, 5 s), it sets you down 6 m beside the foot pool;
  - up: a thick rising strand from the foot pool to the bowl: walk into the pool, be carried up (`FallLift`), tossed
    onto the bowl.
  The first opening shows itself: the falling strand pours at once, the pool and the rising strand follow when it has
  reached the ground (about 5 s). The water is built at run time from the ground under `foot`. Move the ground end
  with `foot` in the Inspector (keep it outside the labyrinth's rings, about 38 m round the clearing under the Spring).
- On the Sink bowl, going round from +x: the waterway's mouth at 24 degrees and its set-down at 75, the goo at 170
  and 215, the step to the spire at 275, the sink stream arriving at 318. On the Spring stone everything is kept
  apart on purpose (the Sky Fall takes whoever is in the pool): pool at 39 degrees, flower 60, coil 100, horns
  146-194, slide end 255.
- 9 of the bubble flowers are used (named after their stone; none on Rest 2 any more; two on the upper spire), the
  others switched off.
  5 hanging tentacles (`WorldMapHangingTentacle.Stone`: Outer b, Dome launch, Dome perch, Slide hook, Rim hook),
  8 goo (do not regrow), 1 spider (Rim c), 6 coils (the sixth on the Spring), 3 mushroom trees (two bounce caps,
  one nursery).
- `Temp/SkyClimb.request` (open editor, with Scene_World **or** Scene_SkyClimbTest open): `state`, `reload` (opens the
  scene again from its file; use after a pull), `build`, `check` (hop rises, measured gaps, the water's places),
  `capture` (12 views in `ArtCaptures/SkyClimb`, three from the ground), `closeup`, `save`, `restore` (the first
  generated stones). `build` replaces the group: hand edits inside it are lost. In the test scene the stones' meshes
  go to `Assets/Generated/WorldMap/SkyClimbTest/Stones`, so Scene_World's are left alone.
  Backups: `Backups/sky-climb-2026-12-02`.
- Checked by the test scene's automatic run (2026-12-07, below; the player is put at each water piece, not walked
  there): the waterway is closed at the start; the sink stream carries the player 4.1 s (up to 7 m/s) and sets them
  down on the Sink bowl 2.9 m from its middle, which opens the waterway; the falling strand (33 m, 5.2 s) lands on the
  ground 6 m from the foot pool; the rising strand tosses back onto the bowl without taking the falling strand's
  mouth; the slide sets down on the Spring stone (6 s ride); the Sky Fall passes 11.4 m from Rest 4 and its toss lands
  2.2 m from the middle of Rest 4. No errors logged.
- Dome launch (the small stone beside Rest 1, 2026-12-07, owner request "the footing on top a little bigger"):
  r 2.2 -> 2.8 and half a metre nearer Rest 1 (21.3, 28.4, -29), so the hop from Rest 1 is about 3 m onto a 5.6 m
  top instead of 4 m onto 4.4 m. The gate to the Dome keeps its gap (15.8 m measured). The same run also checks the
  coil on Start: its thread has no longest length (see the Creatures README), 32 m of thread did not rewind by itself
  and the player's own rewind came home.
- After that run the spire was re-laid (the later stones, from Rest 3 on, changed shape with it: the generator's
  random sequence shifted; Rest 3 to the Spring now measures 36.0 m, Rim c to Rim d 15.7 m). Only `check` ran on that
  version (no "!!" lines); the play run was not repeated, at Daniel's wish (he tests it himself). The rig's run has
  two new steps that have therefore never run: a carried coil put down loses its mark, and the Alt+1..5 places.
- Later the same evening (2026-12-07): the two bubble crossings on the upper spire, the mushrooms on the rim arc and
  Rest 4, and the stream feel (see "Riding streams" and "Carried up the reverse waterfalls": eased entry, no burst
  of speed on leaving, the toss as a plain arc). Only compiled, built in the test scene and `check`ed (no "!!"
  lines; gates measured: ledge 3 > 4 rise 4.8 gap 4.0, ledge 5 > 6 rise 4.4 gap 3.4, Rim a > b rise 5.0 gap 2.7,
  Rim e > f rise 4.4 gap 2.4, Rim c > d gap 15.8). **Not played at all**: whether the bubbles are easy to take from
  ledges 3 and 5, whether the bounce caps reach Rim b and Rim f comfortably, how the streams now feel, where the
  tosses land without Fling. `closeup` also shoots Rim a, Rim e and the upper spire now.
- Not play-tested by hand (layout 2): walking into the sink stream from Rest 2, the wider Dome launch, every jump
  after the bowl, walking into the slide from Rest 3, the bubble lanes, the hanging tentacle swings, the spider gate,
  and all of it in Scene_World itself.

### Light test scene (`Scene_SkyClimbTest`, `Editor/SkyClimbTestScene`, `Dev/SkyClimbTestRig`)

- `Assets/Scenes/Scene_SkyClimbTest.unity` holds only the climb: copies of the climb group, `SkyIslands`, the player,
  the six coils, the five hanging tentacles, the sun, Wwise and the prompt HUD, plus two baked meshes that stand in
  for the terrain (`Assets/Generated/WorldMap/SkyClimbTest`: the ground x -140..125, z -95..195 on a 2.5 m grid, the
  crystal island on a 2 m grid). No `ProceduralWorld`, decorator, ecosystem or other regions, so it opens and plays
  on a weak machine. It is generated: do not edit it by hand. Two ways to bring a layout change into it:
  **(a) test scene first** (what Daniel asked for on 2026-12-07): with the test scene open, `Temp/SkyClimb.request`
  `state build check save` rebuilds the climb inside it and leaves Scene_World alone; **(b) from Scene_World**: after a
  `SkyClimb.request` build there, `Temp/SkyClimbTest.request` `build` copies it over again (and drops (a)'s stones).
- `Temp/SkyClimbTest.request` (open editor; several commands in one line run in order): `world` (opens Scene_World),
  `build` (needs Scene_World open and saved; builds the terrain preview if the editor has not, bakes, copies, saves
  the test scene and leaves it open), `open` (opens the test scene), `play` (test scene only: enters Play, runs the
  rig's check, writes its report to `Temp/SkyClimbTest.status`, leaves Play; shots `test_*.png` in
  `ArtCaptures/SkyClimb`).
- **Alt+1..5** (`Dev/SkyClimbHotkeys`, editor only, Play, in any scene with the climb's stones, so in Scene_World
  too): Alt+1 Rest 1, Alt+2 Rest 2, Alt+3 Rest 3, Alt+4 Rest 4, Alt+5 the last stone before the altar (Rim g). Alt
  because plain 1..5 choose the body slots (`BodyMounts`), which the digit still does. Nothing is saved in a scene.
- Rig keys in Play (test scene only): F1 Start, F2 Rest 1, F3 Rest 2, F4 Sink bowl, F5 Rest 3, F6 Spring, F7 Rest 4, F8 Rim c,
  F9 the waterway's ground end, F12 hides the key list. Falling below y -25 puts the player back where the last key put them.
- What differs from Scene_World: `RegionWater` builds only the Sky Fall there (`RegionWater.SkyFallOnlyScene`), the
  waterway's unlock is not saved (`SpringWaterway.Persist = false`, set by the rig), and the island is a height mesh
  read from the real terrain (overhangs are lost, its underside is rough), so the Sky Fall's curve is close to, not
  certain to equal, the real one. The first run logged one Wwise "Unknown/Dead game object ID ... SetPosition" error,
  the second (same day) none; not looked into.

- Cave ceiling water (2026-12-02): plain toon (two depth steps, a thin rim line, one ring per drop); no light webs, highlight patches or mirror (`MirrorPool.MirrorCeilings` brings the mirror render back, but the lake branch does not draw it).

## Creature communities (`WorldEcosystem`, 2026-12-06)

Daniel: "a few steps into Scene_World I barely see creatures; make it richer, like an ecosystem". `WorldEcosystem`
boots itself in Scene_World (scene file unchanged) and plants 10 small vignettes of existing species, each a visible
chain (producer, consumer, player use). Members gather round 2-3 loose knots inside the vignette (never rows).

| Vignette | Centre | Chain |
| --- | --- | --- |
| Spawn hearth | (-136, -84) | fire source, fire flower, fire eater, fuzz, bellows, bubble flowers |
| Lantern glade | (-96, -104) | afterglow pods, moths, flash blooms, a tentacle |
| Web and compost | (-40, -86) | bubble flowers, sky spider (spins its own web), corrupt seeds, compost, goo |
| Ridge outpost | (58, -74) | fire source, flower, fire eaters, fuzz, rewind coil, echo bat |
| Basin grazers | (108, 22) | tentacles, bounce shrooms, compost, goo, flash bloom, moths |
| Basin bellows | (146, 58) | fire source, flower, two bellows, bubble flowers, fire eater |
| Seed flats | (150, -150) | birds, corrupt seeds, compost, sky spider, bubble flowers |
| Field edge glow | (-112, 18) | afterglow pods, moths, tentacles |
| West rim hearth | (-214, 40) | fire source, flower, fire eater, fuzz, goo |
| Crack-side bellows | (36, 112) | fire source, flower, two bellows, sky spider, tentacles |

- Prefabs come from `Resources/EcosystemPrefabs.asset` (`EcosystemPrefabs`), which `Editor/EcosystemPrefabsSync` fills
  from `Assets/Prefabs/Creatures` after each compile. Fire eaters are cloned from one in the scene (there is no
  prefab); bellows, rewind coils and echo bats are built in code like elsewhere.
- When: every vignette is planted once behind the loading veil, after the world and `WorldScaleDecor` are built
  (Daniel 2026-12-06: pre-placed, not appearing as you walk up; before that each was built on approach within 110 m).
  Time-sliced (30 ms per frame under the veil, 3 ms after); the veil waits for it (`WorldEcosystem.Planting`,
  `BuildProgress`). Measured: all 10 in 2.3 s. Never removed; creatures fall under `CreatureSleep` distance dormancy
  like the rest of the map.
- Cost: 94 creatures, 6 of them fire flowers (`MarchingCubesVolume`, the largest cost: about 4 ms per frame while several
  heat near the player). Walk replay `route_s3` (75 s): 68 ms average profile with the vignettes, 53 ms without
  (editor, noisy).
- Placement: raycast from 22 m above `WorldMapTerrain.Height`; ground must be the terrain or a broad floor (over 25 m,
  such as the basin mesh or a seam swell), not a cap or bracket top; within 4.5 m of the vignette centre's height;
  dry; gentle (round bodies that roll need normal y 0.94); and clear of other colliders. Built after `WorldScaleDecor`.
- `WorldEcosystem.Use = false` turns it off. `Vignettes` holds the plan and, once built, the placed counts.
- Check in the open editor: write anything to `Temp/EcoShots.request` (`Editor/EcoShots`): Play, visit each vignette,
  shot to `ArtCaptures/Ecosystem`, report `Logs/EcoShots.txt` (placed counts, anything that fell, species within
  16 m). `Temp/EcoCensus.request` (seconds) writes `Logs/EcoCensus.txt`: every creature by type, region and 40 m cell.
- Last check: all 10 placed in full; chains seen running (fire bubbles at the hearths, trapping bubbles, a recycle
  flower grown by the compost). Corrupt seeds can still roll a little downhill.

## Added creatures, fishing island and Asura ruins (Scene_World, 2026-12-03, `Editor/WorldPopulate`)

Root groups 12 (creatures by habitat), 13 (yoyo's flying sea angel island) and 14 (Asura). `Temp/Populate.request`
(open editor): `build` (12 and 13), `asura` (14), `remove` (all three), `save`. Rebuilding loses hand edits inside.

- Asura stands beside the tower ruins, scaled down from `Scene Basilt` (source untouched): light home under the fossil
  rib vault (-102, 11, 216), dark home (114, 14, 228), 4 outposts each, 14 basalt columns on level ground, five weapons
  at z 219 between x -3 and 17. Population starts at 10 a side, cap 22. Territory numbers are reduced to fit.
- Walkable ground: `Assets/Generated/AsuraTerritory/RuinsSurfaces.asset` (baked by `asura`). It leaves out the towers
  and the lip of the crack. Bake again after changing the ruin terrain.
- A home far from the player sleeps: it neither spawns nor links nodes.
- Not play-tested by hand. Batch Play (standing at the east side): 0 errors; one fighter still fell into the crack.

## Ruins city: north-west trial district (Scene_World, 2026-12-05, `Editor/RuinsCity`)

Daniel asked for tall ancient-civilisation buildings in the tower ruins / Asura region, starting with traversal.
Group "15 Ruins city — NW trial district (2026-12-05)" (scene root, beside group 14): six eroded, leaning towers at
the foot of the north-west mountain, between the light Asura home and the slope (x -140..-48, z 242..272), with street
walls, balconies and the creatures the gates need. No terrain change (Daniel: do not push out the plateau for now).

- **Shape**: towers are stacks of uneven drums (each with its own inset, belly or neck and flared rim, pushed off the
  one below), on a leaning, slightly bowed axis, with a broken crown edge. Every drum seam is a ledge about 1 m wide.
  Smooth dark drums low down (`SlipperySurface`, `MAT_RuinGlaze`) have no ledges. **Collars**: wide rings with a flat
  underside; hands cannot hold a ceiling, so nobody climbs past one from below, and their tops are landings.
  Pale stone `MAT_RuinStone` (SpireStone shader, no script, no glitch, no glow). Meshes and materials in
  `Assets/Generated/WorldMap/RuinsCity`; colliders on layer 7.
- **Climbing costs goo** (`PlayerGooCoating`: 20 s a blob, 30 s at most), so height is paid for in goo and gaps need
  something else. Route (each step has two ways, and no single creature does the whole climb):
  1. Gate tower (38 m, no collar): goo on a block at its foot, climb seam by seam; more goo on its balcony.
  2. Into the hearth tower (hollow, door at the foot, window at 28 m, collar just above the gate balcony):
     **fire** from the walled pocket behind it (FireSource on a block at about (-78, 273)) set on the hearth inside
     the door warms it (`RuinHearth`, heat 25 = full) and the shaft draft lifts you to the window; **or** a bubble
     from the flower on the gate balcony, guided over the gap to the collar, then goo up the wall.
  3. Window to crown (28 m of wall): goo (a blob waits on the window sill).
  4. Hearth crown to the leaning pair's perch (15.8 m open, 1 m drop): the **tentacle** hanging under the crooked
     lintel on the crown (cord or reel), **or** a bubble from the crown's flower (guided lane to the gap's middle).
  5. Perch to the summit: goo (blob on the perch), then the two crowns almost touch (2.5 m).
- `Temp/RuinsCity.request` (open editor): `state`, `survey` (ground heights and everything standing in the district),
  `build` (replaces the group; hand edits inside are lost), `check` (feet, crowns, gaps, what the pieces run into),
  `capture` (ArtCaptures/RuinsCity), `remove` (also switches the region decor back on), `save`.
- Region decor pieces ("09 Region decor / Ruins") standing inside the new towers are switched off and renamed
  " [off: ruins city]". Three old placeholder ruin colliders (low stubs at (-73, 249/250) and (-73, 264)) still touch
  the hearth and gate tower feet (batched with other placeholders, so left).
- Backup of the scene before the first build: `Backups/ruins-city-2026-12-05/Scene_World_before_build.unity`.
- Not play-tested: the draft ride, bubble lanes, the tentacle reach across step 4, how far one goo coat really climbs.
  Asura may wander into the district (their walkable map was baked before it).

## Showcase water look and light beads (2026-12-03, `World/Water/WaterLights`)

Toon water in the blobs, ribbons, falls, lakes and cave ceiling lakes now follows the class shader showcase (`Assets/ShaderShowcase`, not used or changed): a two-tone body lit from inside by travelling light beads, glow cut into rings (`Shaders/World/Resources/WaterLight.hlsl`), stepped rim, one hard highlight; no shafts or foam in toon. Style 0 (Clear) is unchanged. This replaces the older toon notes above.

- `WaterLights` (added by `WaterSystem`): 1-2 beads in each blob, one along each stream, 2-3 going round under each ceiling lake (along the water, fall, a wave of light on landing, up again). The nearest 16 / 10 / 5 (High / Medium / Low) are shown. Light only: physics, swimming and stream rides are untouched.
- Underground the beads also uncover rock through `CaveReveal` (now 24 lights); the terrain shader is unchanged.
- Ceiling lakes mirror the floor again (`MirrorPool.MirrorCeilings`, off on Low): one extra render for the nearest lake within 40 m (full size on High, half on Medium). They are nothing but the mirror image: no tint, rim or glow of their own, only gentle ripples; black water without an image (backups `Backups/water-mirror-clean-2026-12-03`, `water-mirror-pure-2026-12-03`). Other water is left out of the mirror.
- Limits: lakes (`WaterLake`) have the look but no bead of their own; `ErosiveWater` is not included. Backup: `Backups/water-showcase-look-2026-12-03`.

??????? `Capstone/World/Oyster Opaque Stalk` Shader?`OysterStalk.shader`?????????????????????????????????? `Stalk Deep Blue` ????????????????

## Flower field life (`FlowerFieldLife`, 2026-12-05)

The flower field's own small ecosystem: two loops woven together. Boots itself when Scene_World loads (the scene file is not changed) and starts once the terrain is complete. `FlowerFieldLife.Enabled = false` leaves it out.

- **A. Seed bubbles.** Instanced lilies within 38 m of the player release bubbles (one per 0.7 s, at most 22 of the field's own alive, and never above `BubbleFlower.AmbientBubbleCap`). Wherever any bubble pops over the field (timed out, against rock, popped by the player, shot from a carried lily), a seed drops to the ground below and a new lily grows there in 8 s. The lily count stays the same: the slot comes from the clearing, or from an old lily behind the player or over 45 m away, which withers first. So the field moves to where bubbles go, and the player can plant lilies by shooting bubbles at the ground.
- **Wild bellows.** Three `BellowsCreature`s 26 m round the clearing face downhill and sigh every 9 to 13 s, blowing bubbles (and so seeds) down the field. The field keeps them at heat 22, so they never float off. They can be carried and used as usual.
- **B. Bloom tide.** The clearing (radius 8 m, lilies removed) lies under the Spring stone (`FlowerFieldLife.SpringPoint`, the same point as `RegionWater.FallSpring`). Three heart flowers (big lilies) stand 15 m round it. Every 120 s while the player is within 110 m, or at once when a bubble is shot into a heart's cup (30 s cooldown), a wave of bloom sweeps from that heart through the clearing at 9 m/s. Lilies swell as it passes and release up to 16 bubbles, which seed, so paths that tides often take grow denser.
- **Bubble stair.** When the tide reaches the clearing, lilies round it send a spiral stair of bubbles up round the clearing, steps 3 m apart. Each bubble is pulled to its step until ridden. With `StairToSpring` (default) the stair ends just below the Spring stone's top, found by rays round the spring; without the stone, or with `StairToSpring = false`, it stops 14 m up. Hop up it from bubble to bubble (Space bursts out upwards). A step that was ridden is refilled by the next tide.
- **Labyrinth** (`PetalLabyrinth`, `UseLabyrinth`): three broken rings of tall petal walls round the clearing (radius about 20, 28 and 36 m; gaps at 200/20, 120/330 and 230/40 degrees from +x), radial walls at 250 and 75 degrees (inner corridor) and 90 and 300 degrees (outer corridor) that make dead ends, and up to 9 free-standing petal arcs 50 to 76 m out that make pockets in the open field. From either outer gap there is one way in. Walls follow the ground (terrain layer only, never on a floating stone), keep 2.8 m from creatures, hearts and bellows, and run 2.6 to 6 m high, so low stretches can be crossed from a bubble. They are merged meshes, one per colour (violet, periwinkle-ice, orchid, rare coral; shader `Capstone/World/PetalWall`), with one collision mesh. In Play (2026-12-05): 36 walls, 830 blades, about 600 m of wall. The bellows now stand in the corridors and blow along them.
- **Old decor removed** (Daniel 2026-12-05: did not fit and looked interactive): the lily grove vignettes (group 05e, switched off at Play start, `HiddenDecor`), and in `RegionWater` the ribcage, arch, rock heaps, crystals, teal flora and vertebra arc at the old Sky Fall foot and everything under the slope cluster's hanging blobs. The real field emitters (group 05c) stay.
- Check: `Editor/FieldPlayCheck` (write anything to `Temp/FieldPlay.request` with Scene_World open): enters Play, triggers a tide, saves shots to `ArtCaptures/FlowerField`, writes `Temp/FieldPlay.status`, leaves Play.
- `LilyField` gained growth (scale per lily), `Relocate` and `LiliesNear`; `TrappingBubble.Popped` (static event) reports every pop; `BubbleFlower.BubblePrefab` exposes the bubble.
- Checked in Play only by the shots above (editor frame about 60 ms with everything on). Not checked: hopping the stair, how fast the field visibly shifts. Backup of the three changed creature/field scripts: `Backups/flower-life-2026-12-05`.

## Carried up the reverse waterfalls (`World/Water/FallLift`)

2026-12-05 (Daniel: in the caves the rising water pushed him away; he expected it to take him up). The old rule "the player alone is knocked out of the fall" is gone (`ReverseWaterfall.ShovePlayer` removed; `LastShove` stays -1 for old tests).
- Works for every fall that rises: the time-water fall under the crack (`ReverseWaterfall`, cave pool -> crack -> head blob) and any `WaterBody` Fall whose end is above its start (the Sky Fall in `RegionWater`, flower field -> lip pool on the sky island). Thin columns keep their own ride (`WaterRide`).
- In: touch the column on foot, in the air or swimming in the pool it rises from. The current speed is kept and eased into the flow (no snap).
- Up: carried along the curve, speeding up smoothly (5 m/s虏) to 8 m/s; W 10, S 5. A/D drift across the column; held long enough, you swim out of its side. Space jumps off where you look, Left Ctrl lets go. The camera is not turned.
- Top: it eases off and sets you down in the blob it pours into (the crack's head blob, the Sky Fall's lip pool) and you swim from there; with no blob there, a short glide onward. A `WaterBody` Fall with a **Set Down** place (`setDown`) carries the player only as far as the point of its line nearest to that place and tosses them onto it in an arc (the Sky Fall at Rest 4, the Spring waterway at the Spring stone; 2026-12-07).
- Not while climbing, rewinding or inside a bubble (the bubble is carried, as before). Creatures, bubbles, rejuvenation and Rewind Coil refills are unchanged.
- 2026-12-07 (with the stream feel above; not play-tested since): takes hold from 0.8 m outside the column (was 0.5), starts at 3 m/s or more (was 1.5) and speeds up at 7 m/s per second (was 5). The toss onto a set-down place is a plain arc under gravity that ignores the keys until it lands or its time is up (`FallLift.Toss`, an `ExternalMotion`), and the Space jump and the glide off the top use `WaterRide.Release`; all three used `Fling` before, with the same unlimited push from held keys.
- Tunables: `FallLift.CruiseSpeed`, `FastSpeed`, `SlowSpeed`, `Acceleration`, `JumpSpeed`. Backups: `Backups/water-lift-2026-12-05`.



???????????????????????? 35?45? ???????????????????????????????? LOD ???????????????????????????????????????? Prefab ?????????????????????

## Oyster forest variation and climbable layers

Edit `Assets/Resources/OysterForestSettings.asset` in the Inspector. This shared asset controls the main grove and standalone platform behavior without saving scenes.

| Inspector field | Default / meaning |
| --- | --- |
| Horizontal Tree Fraction | 0.40: all layers on these trees start horizontal |
| Ordinary Max Tilt | 18 degrees for ordinary top layers; positive and negative pitch, biased towards small angles |
| Middle Max Tilt | 15 degrees by default; every non-top layer has a hard 20 degree initial pitch limit |
| Steep Tree Fraction / Rare Max Tilt | 0.025 / 45 degrees: only the top layer on a rare selected tree exceeds 35 degrees |
| Smallest Fraction | 0.15: original smallest band, 20-40% of maximum height |
| Shorter Fraction | 0.35: more moderately short trees, 40-54% of maximum height |
| Tall Fraction | 0.10: tall band; tallest tree height stays unchanged |
| Thick Stalk Count / Multiplier | 6 target / 6x stalk radius: only tall, spacious interior trees can become giants; fewer are placed if the full silhouette cannot fit |
| Thick Interior Fraction / Max Distance | Closest 50% of trees to the dense grove core, capped at a 45m radius; both conditions must pass |
| Thick Interior Probe Radius / Required Sectors | 30m / 6 of 8 surrounding directions occupied; reject exposed edge trees |
| Thick Tree Separation | 12m minimum separation between thick trees; insufficient space can reduce the count |
| Narrow Crown Count / Multiplier | 9 / 0.60: densest neighbourhoods, excluding thick trees |
| Neighbourhood Radius | 10m density search radius |
| Solid Caps / Allow Collapse | Enable collision platforms / permanent bending under sustained weight |
| Maximum Tilt | 70 degrees maximum total tilt relative to world up |
| Minimum Flexible Radius / Layer Scale | 0.8m / 0.5: smaller layers remain rigid and standable |
| Yield Torque | 0.6 N m: no permanent bending below this torque |
| Bend Compliance / Maximum Bend Speed | 0.35 degrees/(N m s) / 7 degrees/s |
| Contact Friction | 0.65 |

Restart Play after changing shape distributions, selection, collision geometry or friction. Collapse enable, torque threshold, bending speed and angle limit are read live. Runtime selected trees are exposed by `OysterForestVisuals.ThickStalkTrees` and `NarrowCrownTrees`. Rebuild menus update static asset previews without saving scenes.

Each layer has a low-resolution convex hull and a kinematic Rigidbody pivoted at its stalk attachment. Its near/far meshes and rolled rim follow the same transform. Contacting dynamic bodies supply weight; torque is the cross product of contact lever arm and mass times current gravity. The platform yields gradually above the threshold and does not spring back after unloading. Restarting Play resets deformation. Small layers remain rigid. `IRideSurface` and the Ground layer connect the moving support to the existing player controller. Slopes beyond the player's walkable limit become slippery rather than remaining standable all the way to 70 degrees.

Limits: this is a weight-driven plastic hinge approximation, not full soft-body simulation. Convex collision does not include individual gill grooves. Initial clearance does not reserve the entire future bending sweep. Platforms follow forest chunk activation, and owned meshes/shared friction are cleaned up when their owners are destroyed.

Verify in Play with `Tools > Capstone > World Map > Validate Oyster Forest Physics (Play Mode)`. Report: `ArtCaptures/OysterForest/PhysicsValidation.txt`. Checks include distribution, selection counts, initial clearance, per-layer hulls, player ground masks, lever-arm response, rigid small layers, the 70 degree limit, and a dynamic body landing on a real cooked oyster hull and bending it under sustained weight.

Initial non-top pitch limits apply before load deformation. Weight-driven yielding can still bend flexible layers up to the separate 70 degree physics limit. Thick tree candidates never fall back to outside the interior boundary when space is insufficient.


Giant proportions: `Thick Minimum Source Height Fraction` (0.70) excludes short and medium source trees. Selected giants become 1.20-1.26 times the ordinary maximum height (`Thick Height Multiplier`), retaining four layers. `Thick Stalk Multiplier` is now 6, with a smooth upper neck taper that follows the top cap's plane. `Thick Crown Multiplier` is 1.6, applied on top of the increased height; avoidance never reduces a giant below 75% of that enlarged width. A giant is accepted only after its complete silhouette fits, including earlier giants; otherwise another tall candidate is tried. The default scene currently fits five giants, approximately 19.4-20.0m versus the ordinary maximum of 16m.

Side layers start at the bark with a short embedded tail rather than intersecting the full trunk; the top stalk narrows beneath the cap tail. The underside root thickness scales with the cap, not the full enlarged stalk. Collision uses the generated tapered stalk mesh for giants, disabling the old oversized capsule; cap hulls and visual meshes share the same adjusted attachments. Search reach grows with canopy size to include giant crowns beyond the previous fixed 16m neighbourhood. Captures: `GiantDetail.png` (isolated generated geometry) and `GiantTrees.png` (actual scene camera).


To find the runtime giants, use `Tools > Capstone > World Map > Visit Giant Oyster Trees`. This enters Play if needed, moves the player near the tallest generated giant, aims Game/Scene views, selects the tree and leaves Play running. Visiting does not save a scene or change the saved player spawn. Baked giants remain visible after exiting Play. Nearby forest streaming wakes after the visit.


### Permanent giants in Edit mode

The five accepted giants are now saved into `Assets/Scenes/Scene_World.unity`, with ordinary serialized mesh references under `Assets/Generated/WorldForestGiants/` (near/far canopy and stalk per giant). `OysterBakedGiant` marks those original trees and stores the inspected shape. They remain visible without Play, after exiting Play and after reopening the scene. Runtime regeneration replaces those same renderers temporarily and preserves platform bending; it does not add a second visible tree. Original source capsules are retained for stable runtime height distribution and selection. The older main forest reshaping tool skips baked giant trees so it cannot turn their saved meshes back into ordinary trees.

To update saved geometry after changing giant settings: enter Play, use `Tools > Capstone > World Map > Capture Runtime Giant Shapes For Baking`, exit Play, then `Bake Inspected Giant Trees Into Scene`. This explicit bake creates/updates persistent mesh assets, assigns both LODs and saves Scene_World. It backs up the previous on-disk scene under `ArtCaptures/OysterForest/Backups/` before changing references. Ordinary Play/Visit does not save scenes. Other scene-editing tools must not overwrite these baked references.


Giant tops no longer have the extra neck taper: the normal fleshy stalk profile continues to the top. The top cap attachment is broader (ellipse offset 0.45 rather than 0.85), keeping the full-width stalk covered. Top vertex red values below 0.7 encode this offset for the bubble shader; legacy normal caps retain the 0.85 interpretation. Both saved edit-time meshes and runtime geometry use this shape.


Giant layer layout now uses stalk-height fractions 0.16 / 0.39 / 0.62 / 1.00, and radius fractions 0.22 / 0.37 / 0.52 / 1.00. This gives a larger clear interval beneath the dominant top cap and keeps middle caps about half its diameter. The last 14% of the stalk has a small smooth outward collar, sampled more densely in both LODs, to blend into the cap without restoring a pointed neck. Existing baked giant trees remain the candidate set during runtime rebuilding, so the authored giant locations do not move when proportions change.


Saved giant scene objects are named `Giant Oyster Tree 01` through `05` for Hierarchy search. The baker updates existing meshes through the mesh vertex/index setters and uploads the buffers explicitly, preserving GUIDs while refreshing both visible LODs.

### Authored grove layout (2026-12-06)

The annotated Scene view layout is saved directly in Scene_World. Five named giants occupy the five yellow ground markers. Ordinary trees were relocated as whole LOD groups, preserving meshes, materials, collider ownership and source object IDs: the orange ground-foot region was reduced from 99 to 51 ordinary trees; the blue region received 26 ordinary trees; the three purple regions received 8, 8 and 11 sparse trees. Total source tree count stays 795. LayoutPlan.tsv in ArtCaptures/OysterForest records original and final world feet and GlobalObjectIds for review. The pre-layout scene is backed up in that folder's Backups directory.

Baked giants are authoritative scene landmarks at runtime: their saved height, stem radius, layer count, shape variant, width and bearing are restored directly, bypassing automatic interior candidate selection. Automatically chosen giants in scenes without baked markers still use the settings-based interior and clearance rules. Ordinary crowns continue avoiding the authored giant volumes. Verify the saved feet in Edit mode, then check five giants, zero initial clearance conflicts and four platform layers per giant in Play. Exit Play afterwards; procedural terrain's Preview In Editor command restores its transient editor ground preview if needed.

### Second grove giants and slender trees

The grove visible from Scene camera position (-14.66,54.09,-191.12) now has three additional persistent giants (`Giant Oyster Tree 06` through `08`) and ten slender trees (`Slender Oyster Tree 01` through `10`). These replace the shapes of selected original trees, preserving their ground feet, source capsules, hierarchy, materials and the total 795 source trees. Tall source trees were selected with sufficient room for full giant crowns, with at least 18m separation from other giants. The first grove's five giants remain in place. The scene now contains eight authored giants; `Thick Stalk Count` limits automatic selection only when no baked giants exist.

Slender trees have `OysterSlenderTree` Inspector controls: `Stalk Multiplier` defaults to 0.55 and `Crown Multiplier` to 0.60. Runtime regeneration retains these multipliers and may reduce/rotate crowns further for clearance. After changing the multipliers, restart Play; to refresh the saved Edit-mode shape, select the tree (or its parent LOD group), run `Tools > Capstone > World Map > Rebake Selected Slender Trees (No Scene Save)`, then save the scene. This explicit asset tool updates both saved LODs and the rim references; it never saves a scene on its own. The general forest reshaper skips these authored slender trees.

Meshes: giants in `Assets/Generated/WorldForestGiants/Giant_06` through `Giant_08`; slender shapes in `Assets/Generated/WorldForestVariations/Slender_01` through `Slender_10` (four meshes per tree). All use the existing shared forest materials. `ArtCaptures/OysterForest/SecondGroveVariations.tsv` records source IDs and baked shape parameters. The pre-change scene is backed up in `ArtCaptures/OysterForest/Backups/`. Verification: C# compilation; eight authored giants, four platforms per giant, zero initial clearance failures/conflicts; existing oyster physics validation; ten slender trees retaining their expected stalk radii and narrow crown limits in Play. Final preview: `SecondGroveVariations.png`.

### Yellow markers and blue grove additions

The blue-region giant previously named `Giant Oyster Tree 06` (owning `Silk tree 290` LOD group, world foot approximately -167.85,6.64,-38.51) was explicitly deleted with its complete LOD hierarchy. Its generated mesh assets remain available. Seven original baked giants remain. The second annotated view's yellow marker received a standalone giant at (-149.43,4.88,-17.50); the blue region received 22 ordinary prefab trees with at least 3.8m ground-foot spacing and a 10m exclusion around the new giant. These additions live under the scene root `Oyster additions - yellow and blue markers` and are visible without Play. The plan is recorded in `ArtCaptures/OysterForest/CurrentYellowBluePlan.tsv`; `YellowBlueUpdated.png` captures this view. A pre-change scene backup is in the captures Backups directory.

`Assets/Prefabs/WorldDecor/OysterTrees/OysterTree_05_Giant.prefab` is a new reusable standalone giant (20m shape height, 2m stalk radius, 1.6 crown width multiplier, four layers and both saved LODs). It uses existing shared oyster materials and a solid stalk on the Ground layer. `OysterTreePlatforms.Start` now forwards the serialized `giant` flag so standalone giant platform geometry matches its saved preview. Blue ordinary instances also put their stalk collision on Ground. Verification in Play: seven original baked giants, zero original-grove clearance failures/conflicts; one new giant with four correctly positioned giant-shaped collision platforms; 22 ordinary additions; old giant 06 absent. Further yellow markers in the first annotated camera view still require position mapping before placement.

### Latest yellow-circle / yellow-cross layout

The latest annotated view supersedes the previously pending first-image yellow markers. Three standalone giants are now saved at world feet (-99.82,5.07,-131.14), (-141.97,3.43,-102.50) and (-179.53,6.89,-46.37), named `Marked Giant 01` through `03` under `Oyster layout - latest marked regions`. The yellow-cross tree was the previously added `Yellow Marker Giant 01`; its whole prefab instance was replaced at the same foot by the 10.3m `OysterTree_03_MediumRound`, named `Cross Replacement Oyster`.

Both orange regions were thinned: ordinary ground-foot counts changed from 13 and 62 to 7 and 33. Forty-six ordinary trees were relocated as whole LOD groups into the blue polygon, including trees moved away from new giant footprints; the blue count increased from 11 to 57. Existing hierarchy/mesh/material ownership was retained for moved trees. New blue foot spacing is at least 3.7m and new placements stay 10m from marked giant feet. Other giants remain unchanged. Shape/material assets are shared with the standalone prefabs.

`ArtCaptures/OysterForest/LatestMarkedLayout.tsv` stores source GlobalObjectIds, original feet and final feet. A pre-change scene backup is under captures/Backups. Final preview: `LatestLayoutAfter.png`. Verification in Play: all three new giants have four convex cap platforms with giant attachment positions, the cross replacement is ordinary, original forest clearance failures/conflicts are zero, and the full oyster physics validation passes. Additional direct penetration checks across 124 nearby new-giant hull pairs found zero penetrations above 4cm. Exit Play and restore the procedural terrain editor preview after validation; the layout is saved and visible in Edit mode.

The additional yellow circle supplied with the slime-squirrel/manta-bird references now contains `Yellow Circle Giant - creature redesign` at (-58.21,4.95,-85.95). It is a persistent instance of the standalone giant prefab; its four cap platforms were verified in Play. The nearest existing original-tree foot was over 12m away, so no extra forest trees were relocated for this addition. The pre-change scene is backed up under `ArtCaptures/OysterForest/Backups/Scene_World.before-soft-creatures-*`.


### Reference density, cap fill and luminous vines

The latest green/blue/yellow annotation is saved in Scene_World. A camera reconstructed from three persistent giant landmarks maps the marked ground regions. Ordinary trees were relocated into the green regions; surplus blue/corridor trees are disabled as whole LOD groups rather than destroyed, preserving source IDs and height ranks. The two green ground-foot counts are 9 and 5; the blue target is approximately 77 trees including standalone additions; the yellow corridor contains zero tree feet. The purple reference has five ground feet across about 1046 square metres. Green-left keeps a slightly higher count to satisfy the requested increase. `DensityAndCorridorPlan.tsv` records relocations and initial thinning; `ExtraBlueThinning.tsv` records additional standalone-inclusive thinning. Backups are under ArtCaptures/OysterForest/Backups.

OysterForest material `Top Surface Fill Opacity` is 1: the cap is filled when viewed from above, retaining glass-like underside shading. `OysterForestSettings.Top Layer Bend Multiplier` defaults to 1.8, speeding up top-layer yielding without changing the 70-degree maximum. A direct equal-load check measured 7 degrees on a middle layer and 12.6 degrees on a top layer after one second.

`OysterVineGrowth` owns saved pale-lilac emissive vine geometry on selected forest trees. Main wraps vary in thickness, with small tapering branches, occasional twined strands and sagging links between neighbouring trees. Inspector controls include Thickness, Branches, Twined, Connection and the shared LilacVines material color/glow. Vines share their tree's LOD/streaming lifetime, have no gameplay collider, and rebuild once at Play startup to follow runtime tree proportions. There is no per-frame vine mesh rebuild. Disabled trees retain their saved vines for restoration; active vines do not link to disabled trees.

Explicit authoring command: `Tools > Capstone > World Map > Bake Luminous Forest Vines Into Scene`. It updates owned meshes under `Assets/Generated/OysterForestVines`, includes their renderers in tree LODs and saves Scene_World; do not run it when a scene save is unintended. Runtime meshes are cleaned up with their owner. Existing material colors are retained. Standalone prefab trees placed later need this explicit bake to gain vines. Vines are decorative: they neither climb nor react physically to players.


### Top-cap junction and braided vines (latest revision)

The four new blue polygons received 8 / 4 / 10 / 11 ordinary trees (33 total), restoring and relocating disabled original LOD groups rather than changing source IDs. Ground spacing is at least 4.8m and giant feet have an 11m exclusion. Placement checked nearby colliders before applying. `ArtCaptures/OysterForest/NewBlueAdditions.tsv` records these moves; the scene is saved. This annotation supersedes older density instructions where they overlap.

All top caps now use the broad 0.45 ellipse offset. `StalkSurfacePoint` matches the last section of the stalk to the actual curved underside, embedding its upper ring inside the cap. Normal trunk capsules end below the cap instead of extending through its centre. The upper skin uses Top Surface Fill Opacity at every viewing angle, backface culling and depth writing; the separate underside retains its glass opacity and gills. Saved normal forest preview heights/variants now match the runtime quantile distribution; persistent near/far meshes and standalone prefab mesh assets have been refreshed in place, preserving GUIDs. Geometry checks covered 408 top ring vertices across 24 normal/giant/width cases.

Vines use the same stalk surface calculation, bend around the back of side-cap attachments and stop at the upper neck. Their forks curl sideways/down along the same surface, without free-air branch tips. Thickness is 8.5-12% of the authored stalk radius, so giants gain proportionally thicker vines. Twined selects bundles of two or three strands; Strands selects the count. Color Variant selects the starting lilac, pink or blue palette, with successive strands using neighbouring palette colors. Shared `LilacVines.mat` exposes Lilac Glow Color, Pink Glow Color, Blue Glow Color and Whole Vine Glow.

Tree bridges attach in the upper 9% of each stalk, facing the other tree, with sag and braided strands. Authoring rejects bridges that cross analytic cap skins or scene colliders. Bridges are separately rendered in Play so streaming out either endpoint hides the connection while retaining trunk wraps. Visibility updates at 5Hz; runtime meshes rebuild once on activation/start, not every frame. Initial baked connections are static: this is decorative growth, not a simulated rope, and cap collapse does not pull vines. Global bake deterministically configures growth settings; editing a component's parameters affects its next Play startup. Material colors update directly.

Verification reports: `TopJunctionGeometry.txt`, `TopCentreCollision.txt`, `PhysicsValidation.txt`, and the vine validation report in ArtCaptures/OysterForest. `NewBlueAlignment.png` and `NewVineDetail.png` capture the updated saved geometry.

`OysterStalkJunction` keeps the final 20% of the runtime stalk smoothly attached to its top platform as it collapses. The upper ring follows the cap rotation exactly, while the lower stalk stays anchored. It owns runtime mesh clones and updates only when the cap angle changes; giant/standalone mesh collision follows the deformed skin. Shared saved meshes remain unchanged. Decorative vines retain their authored growth rather than simulating rope tension.

Latest verification: full oyster physics passes; 414 loaded top-cap centre probes pass; a 65-degree giant tilt retains all 27 upper-ring vertices across both LODs while leaving the lower stalk anchored; endpoint deactivate/reactivate hides and restores the runtime bridge. Saved bundles: 164 double, 142 triple; 208 authored bridges and all three palettes. See `FlexibleNeckValidation.txt`, `VineStreamingValidation.txt`, `BraidedVineSummary.txt` and `FourBlueRegionValidation.txt`.


### Individually aligned trees and continuous loose vines

Root cause of remaining Edit-mode shape mismatches: 111 near-part mesh assets were shared across 717 tree-part references whose local target heights and shape variants differed. Updating these meshes in place let one instance overwrite another's geometry. `OysterForestAlignedBake.Bake` now saves four owned meshes per source tree under `Assets/Generated/WorldForestAlignedOysters`, keyed by its stable scene object ID. It assigns both LODs and matching outline references explicitly and saves Scene_World. Original capsules, IDs, positions, materials and old assets/GUIDs are preserved; old asset files are retained. Explicit menu: `Tools > Capstone > World Map > Bake Individually Aligned Oyster Trees Into Scene`. This is a scene-saving authoring tool. Ordinary main-forest asset reshaping also accepts this WorldForest-owned folder.

All side-cap tails now use the actual fluted stalk surface, embedded by 18% of the nominal stem radius; the same Attachment calculation drives saved meshes, runtime platforms, collision and clearance. Normal trees and giants share this rule. Near/far embedding validation covers 24 sample shapes, and the saved scene has per-tree mesh uniqueness/alignment checks.

Vine tubes use parallel-transport frames, shared side seam indices, a closed base and one tapered tip vertex. Bundle offsets use the same transported frame, eliminating flips at vertical tangents. Branches start on an actual main-strand sample and blend back onto the bark, so their junctions cannot float at an empty bundle centre. Only unconnected upper trunk ends taper; branches, bases and connected bridge ends retain full-width closed end rings.

`OysterVineGrowth.Braid Looseness` controls separation; `Braid Turns` controls the low-frequency crossings. Their global-bake defaults vary per tree (0.6-1 looseness, 0.8-2.1 bridge turns). Separation varies along each span, alternating close and open sections; bridge spread can reach roughly 5% of the span without pinching at anchors. Authoring collision clearance uses the varying bundle envelope, rather than the old tightly braided radius. Colors and prior Inspector controls are unchanged. Mesh topology validation checks that each triangle edge has exactly two adjacent faces, including tube seams and pointed tips.

Reports: `IndividualTreeBake.txt`, `SavedTreeAlignmentValidation.txt`, `SideCapAlignmentValidation.txt`, `ContinuousVineValidation.txt` in ArtCaptures/OysterForest. These supersede older statements about shared per-template normal preview meshes and the earlier 12-turn bridge braid.

Final checks for the loose-vine revision: reopened Scene_World has 794 trees with 3176 distinct persistent part meshes; 154 actual saved near/far side-junction probes pass; 24 saved vine meshes (129226 vertices) have closed tube topology; 32 live vine meshes pass the same closure/streaming checks; full oyster physics passes. Preview: `LooseContinuousVines.png`. Editor D3D12 device/fence crashes interrupted verification; the project was reopened with the session-only `-force-d3d11` argument, backups preserved under Assets/_Recovery, and baking/verification completed without changing project graphics API settings.


### Spring-shaped luminous vines

Main trunk vines are continuous helices with a strictly advancing angle. They no longer bend locally toward side caps. Their phase and pitch are chosen to pass behind the evenly spaced side attachments; a small sinusoidal pitch variation keeps the shape organic without reversing direction. Clockwise and counterclockwise growth remain deterministic per tree. Only free upper trunk ends taper; connected source/receiving ends, bridges, bases and little branches retain closed full-width end rings.

`OysterVineGrowth` controls: `Thickness` sets the main strand radius, `Strand Thickness Variation` makes the second/third strands progressively thinner, `Strands` selects 2 or 3 on twined trees, `Braid Looseness` and `Braid Turns` control the loose crossings, and `Branches` controls side branches (each also has a small fork). Branches start on actual strand positions and return to the bark. `Color Variant` selects one of five vertex palettes. Shared material `Assets/Generated/OysterForestVines/LilacVines.mat` exposes independent HDR Lilac, Pink, Blue, Pale Yellow and Pale Green colors plus Whole Vine Glow.

Explicit authoring menu: `Tools > Capstone > World Map > Bake Luminous Forest Vines Into Scene`. It changes owned meshes/components and saves Scene_World. Ordinary connections use nearby trees; giants search a wider 65-unit neighborhood without the ordinary seed-order/chance restriction. All candidate bridges still pass the analytic cap and physics clearance checks. The current scene has 500 vine trees, 216 bridges and 8 connected giants; palette tree counts are 111 lilac, 90 pink, 110 blue, 104 yellow and 85 green.

Near/far wraps and bridges are separate persistent meshes and renderers registered with each tree's existing LODGroup. Near geometry uses six-sided tubes and 112/128 wrap/bridge segments; far geometry uses four sides and 36/48 segments, with simplified branch sampling. Entering Play reuses these baked meshes instead of regenerating all vines. Bridges independently hide when a target streams out and restore when it streams back. The legacy runtime generation path remains for unbaked vines. Duplicate prefab object seeds receive a stable instance suffix in their saved asset paths so different giant routes cannot overwrite each other; existing unique asset GUIDs and old assets are retained.

Validation: all 500 helix angles advance monotonically; per-instance near wrap assets are unique; 62 sampled near/far meshes are finite and closed. Runtime checks verify persistent mesh reuse and bridge target streaming. Reports: `SpringVineValidation.txt` and `SpringVineRuntimeValidation.txt`. Full-detail vine geometry is 2,499,996 triangles (previously 5,886,954), distant geometry is 622,376 triangles. Both levels include the added little forks.

### Scene performance investigation

Read `ArtCaptures/OysterForest/PerformanceInvestigation.txt` for measured conditions and limits. An accidentally retained `Continuous vine preview camera` was rendering alongside Main Camera; it was explicitly removed from Scene_World. A runtime comparison reduced draw calls from about 34,344 to 24,210 when that camera alone was disabled, and mean main-thread time from about 95.7 to 84.8 ms. This is an Editor measurement, not a standalone-build FPS claim.

Vines previously had no simplified distant geometry and rebuilt meshes on entering Play. Baked LOD reuse now removes that vine-specific startup work and reduces geometry by roughly 58% near / 89% far. Temporarily hiding vines or even the complete oyster rendering produced only a small steady-frame time difference at the sampled player view; forest density alone is not a demonstrated main bottleneck there. The broader scene still has a high rendering submission count and nontrivial Update/FixedUpdate costs. Raw camera, renderer, script and short profiler captures are retained with the investigation; hiding renderers during measurements was temporary and restored.


### Giant secondary vines and continued performance work

All giant trees now enforce at least two strands (`giant || twined`), even if the ordinary-tree random twining choice is false. `Giant Secondary Scale` defaults to 0.24 and controls the second strand relative to the single full-width primary; a third strand is 60% of that secondary (0.144 of the primary). Ordinary-tree `Strand Thickness Variation` remains independent. Rebuilding preserves the tunable secondary scale. Bridges keep full-radius separated strands at both anchors, with their wider loose loops opening over the middle of the clear span. This allows multi-strand giant connections without tapering connection ends into points. Current scene: 11 giants, all multi-strand, 8 connected giants / 216 bridges total. Conservative transformed cap bounds now reject irrelevant bridge/cap pairs before the existing detailed test; validation covers every cap vertex in 38 sampled normal/giant shapes.

`WorldMeadowStaticBatching` is installed only on the three forest `Imported spaced hyacinths and pale meadow` roots. After startup it calls Unity native static batching once for compatible, active, opaque URP/Lit meshes. Renderer objects, their enabled flags, per-renderer culling, transforms, nectar components, colliders and material references remain under Unity's native ownership. Rigidbody, Creature, LOD, Animator/Animation, property-block, unreadable mesh and custom-shader paths are excluded. There is no per-frame scan or new distance/dormancy behavior. The meadow geometry is fixed after authoring; do not attach this component to moving/deforming scenery. `Batch On Start` can be disabled before Play for comparison; an already built native batch lasts until exiting Play. Source asset meshes are not rewritten; Editor source meshes are restored on exiting Play. In the sampled player view, 4,941 compatible renderers were batched; draw calls fell from about 24,352 to 19,727, while total Editor frame time did not show a clear gain in that isolated comparison.

PC renderer SSAO remains enabled at the same resolution/intensity but now uses depth-reconstructed normals and runs After Opaque, reusing the existing depth instead of requiring the earlier depth/normal redraw. Medium/Low presets still disable SSAO as before. Before/after pictures were inspected. A warmed A/B/A comparison (old/new/old) measured CPU frame means of 39.13 / 36.28 / 39.33 ms and draw calls 19,657 / 11,582 / 19,583. These are Editor measurements at one player view, with moving creatures; they do not establish standalone FPS or all-view GPU behavior. Raw data: `MeadowBatchPerformance.csv`, `AOPerformanceABA.csv`, `AO_Before.png`, `AO_After.png`. The PC renderer change is saved to `Assets/Settings/PC_Renderer.asset` through the Editor.

Bone mother heat simulation remains continuous, but unchanged warmth and renderer membership no longer trigger repeated color property-block writes; see the Landmarks guide. Validation reports are in ArtCaptures/OysterForest: `HeatColorCacheValidation.txt`, `MeadowAndGiantRuntimeValidation.txt`, `BridgeBroadPhaseValidation.txt`, and `SpringVineValidation.txt`. This follow-up does not change creature ownership, capture, lifetime, world population or forest density.

### Frame cost before and after the 2026-12-09 trees (2026-12-11, Daniel)

`Editor/ForestCostBench` (`-executeMethod ForestCostBench.Batch -forestBench`, Unity closed, report `Logs/ForestCostBench.txt`; add `-forestQuick` for the game loop only). At four views it times one camera render with the added trees, all vines, or the whole oyster forest hidden, times the game loop, and lists where a frame's time goes by script.

Measured on one laptop (i7-10750H, RTX 2060), batch mode, Low preset, same run on main before (`fde62a5f`) and after (`1744838d`) the forest and decor commits:

- Game loop 162-179 ms a frame before, 188-198 ms after. It was already slow: a 20 ms fixed step costs 17-19 ms (scripts 12-14, physics 5-6), so every frame runs the 5 steps `maximumDeltaTime` allows. Largest per frame: `BirdFlockManager.FixedUpdate` 11-14 ms, `Creature.Update` 13-26 ms, `ErosiveFluidSystem.FixedUpdate` 9 ms, `GlowBee.FixedUpdate` 6-8 ms, `MarchingCubesVolume.Update` 7 ms, `OysterCapPlatform.FixedUpdate` 4 ms before and 6 ms after.
- Active rigidbodies 3433 -> 4912 and colliders 9240 -> 11178; physics 23-24 ms -> 28 ms a frame.
- `World Scale Decor` finished 41 s after Play before and 132-142 s after (it finds the world map again, so it builds everything); the loading veil gives up at 30 s both times, and the game loop is about 230 ms a frame while it builds.
- One render from the forest exit towards the trees: about 40 ms, of which the whole oyster forest is 5.5-6.7 ms and the trees added 12-09 are 4.4 ms. Half render scale saves under 3 ms, so the view is not pixel-bound. The other 5,000 renderers in that view were not broken down.

Not measured: the editor's Play mode with the Game view, any other machine, a build.

Script changes made from that list on 2026-12-12, measured the same day with `ForestCostBench -forestQuick` (batch mode, preset Low; runs taken one after another on the same machine state):

| game loop, ms a frame | main `d801acd3` | + the four script changes | + paused bodies brought to rest |
|---|---|---|---|
| where the game starts, decor built | 95.3 | 85.9 to 91.7 | 66.4 |
| forest exit | 77.4 | 69.3 to 72.7 | 56.9 |
| flower field | 67.2 | 60.6 to 69.1 | 52.0 |

The figures of 2026-12-11 above (about 190 ms) were taken on another day with other programs possibly running; do not compare them with this table.

- `CreatureSleep` now brings a paused creature's body to rest (`Settle Bodies`, on by default): velocity zeroed and the body put to sleep when the creature is paused, woken when it wakes, and put back to rest on the next visit if something bumped it. Before, a paused creature kept the velocity it was paused with: 157 of 163 far Melee Asura were paused yet sliding at 2 m/s on the ground, and physics simulated them every step (437 awake bodies in the scene, 278 of them Asura fighters beyond 60 m; 103 after the change). A falling creature is never paused, and a body on a moving frame is left to the frame. Making every far creature body kinematic on top of this gained nothing more. Not checked in play: fighters waking as the player walks up.
- Still awake far away: 35 birds (never paused), 17 Spears and 17 Boomerangs (paused, speed 0, something keeps writing to their bodies).

- `BirdFlockManager`: birds more than 60 m from the player (`Steer Every Fourth Beyond`, 0 = off) steer on every fourth physics step with four times the step, and keep their velocity in between. Without a player (validation scenes, edit mode) every bird steers every step.
- `ThoughtJournal.Update`: the player is searched for only while there is none (once a second) and the showcase check runs when a player is found and every 10 s; it was three scene-wide searches a second. A scene-wide search costs about 5 ms in Scene_World.
- `CanyonSteam.FixedUpdate`: reads the fire bubbles from `CreatureRegistry.All` instead of a scene-wide search every 0.4 s.
- `CaveParachute.LateUpdate`: skipped while the jellyfish is paused by distance and not carried.
- `ForestCostBench` also lists the `Creature tick: <kind>` markers, so the next run shows which kinds of creature make up `Creature.Update`.

Shader survey of Scene_World, 2026-12-12 (read from the files, nothing timed, nothing changed). Candidates, largest first:

- `Generated/WorldForestFinish/TreeDarkBrownOutline.mat` (`OysterGlowOutline`, 3,176 references in the scene) has `_Width` 0 and `_Glow` 0: the outline pass is still drawn for every tree part. Measured 2026-12-12 (`ForestCostBench -forestOutline`): with the pass off a render at the forest exit takes 25.71 ms instead of 27.13 (1,950 renderers in view carry it), 0.5 ms less elsewhere; of 2,073,600 pixels 13 differ (one 4x3 light blue speck), none in the two other views. Not changed: the material is the forest author's.
- `OysterStalk`, `OysterForest`, `BasiltCrystal`, `BasiltVine`, `BlackFlowContours` take their depth and shadow passes from URP Lit with `UsePass`. The survey guessed this keeps them out of the SRP Batcher; asked after rendering, Unity reports all of them (and `WorldDecor`, `TerrainLinesLit`, `LuminousLilacVine`, `BasinBloom`, `OysterGlowOutline`) as taken by the batcher, so there is nothing to fix. (`ShaderBatcherCheck` on its own, without rendering first, only answers "not initialized".)
- `WorldDecor` and `TerrainLinesLit` work out patterns that are then multiplied by zero (glitch, dots and grid at 0; line detail faded out by distance; floor warp where there is no floor). Skipping them behind the same conditions gives the same picture.
- `BoneMarble` is the heaviest per pixel (24 noise samples); fewer octaves far away, or a baked texture since `_Flow` is 0.
- The scene has almost no static flags and the GPU Resident Drawer is off, so about 9,000 renderers in view are submitted one by one.

### Authored stalk variation and reduced decorative meadow

`OysterForestDensitySetup.Apply()` is an explicit Scene_World authoring operation. It stores each ordinary stalk's original radius in `OysterStalkVariation`, then assigns deterministic multipliers spanning 0.8–3.0 across original forest trees and placed standalone oyster instances. Specialized `OysterSlenderTree` proportions are excluded. Giants use 1.25 times their stored original radius. Repeated authoring reuses the baseline rather than multiplying the previous result. The ordinary marker's `Multiplier` can be changed in the Inspector; rerun the aligned-tree/vine bakes to publish mesh changes. Standalone instances require the density authoring operation to rebuild their independent near/far meshes and stalk collision; it does not overwrite the four shared prefab assets.

Runtime forest planning, aligned mesh baking, legacy forest asset reshaping and vine authoring resolve the same radius. Crowns retain their existing dimensions; their tails and upper neck junctions are rebuilt against the new stalk surface. Vine wrapping, strand widths and bridge clearance are regenerated after trunk changes.

`OysterMeadowDecorationDensity` records the originally active low/dense wildflower decorations under each of the three meadow roots. Its `Visible Fraction` defaults to 0.5; reauthoring selects a deterministic spatial subset of that baseline. Already inactive decorations remain inactive. Nectar hyacinths, bee colonies and other gameplay anchors are excluded. The component does no runtime work. Density authoring saves the scene explicitly; verify in Edit mode and Play, including saved mesh references, vine radius agreement, slender exclusions and the original nectar count.

Authored ordinary-tree markers also keep the saved crown width and bearing when entering Play, so clearance replanning does not detach persistent vines from a different runtime neck shape. Bridge routing now tests cached conservative stalk envelopes as well as caps and existing colliders; it therefore sees the increased authored thickness before Play replaces the source placeholder capsules.

Saved density revision verification: 800 ordinary trees span 0.8–3.0, 11 giants use 1.25, and 10 special slender trees remain excluded. Decorative low flowers are 3,464 of the original 6,930; all 516 nectar plants remain. Edit checks compare 84 saved stalk/crown meshes with shared geometry and test 812,501 bark-level vine vertices without penetration. Play checks pass 811 platform radius matches, 777 original ordinary trunk collider matches and 494 varied vine/platform parameter matches. Routing with the thicker stalk envelopes retains 112 clear bridges, including two giant-source connections. Old occupied paths are rejected rather than forced through widened trunks. Upper-neck/other-scene geometry is not covered by the bark-level vertex sampling; bridge routes also use conservative stalk/cap collision checks. See `StalkDensityValidation.txt` and `StalkDensityResult.png` under ArtCaptures/OysterForest.

### Low-canopy grove infill

Scene_World now includes `Oyster low groves - infill`, containing 90 persistent ordinary oyster prefab instances, approximately 4.75–6.84 metres tall. They fill spaces between nearby existing short trees, using round and oval crowns; giant and slender trees are unchanged. Planting required at least three nearby existing trees, a low average neighboring canopy, terrain with a suitable slope, at least 4.3 metres between tree feet, and a six-metre buffer from disabled trees in the previously thinned/cleared layout. Conservative near-mesh crown/stalk bounds were checked against existing trees and prior accepted additions. The decorative meadow reduction is retained.

New instances inherit the authored 0.8–3.0 stalk variation system, individual persistent near/far meshes, stalk collision, playable cap setup and baked vine LODs. Standalone vine authoring now uses the prefab's actual layer count instead of deriving it from its scaled world height, keeping wraps and top connections aligned on scaled tree instances. Planting plan and progress are recorded in `ArtCaptures/OysterForest/LowGroveInfillPlan.tsv` and `LowGroveInfillProgress.txt`; scene backup is under the existing Backups folder.

### Seven yellow annotated density regions

The two 2026-12-09 yellow annotations are saved as persistent trees under `Oyster marked density - seven yellow regions`. Image 1 receives 120 ordinary trees; Image 2's six regions receive 16, 7, 8, 38, 28 and 5 respectively (222 total). Trees are 5.6–9.5 metres tall, with mixed round/oval prefab crowns and the existing 0.8–3.0 authored stalk variation. Each instance owns saved near/far meshes, stalk collision, playable cap setup and the normal baked vine selection. The previous 90-tree low-grove infill and reduced flower decoration remain.

The second screenshot matches the captured Scene camera directly. The first camera is reconstructed from the top-cap centres of giants 05, 02, 01 and 03, with about 0.62 pixels RMS landmark error. `MarkedDensityCameraOneFit.json`, `MarkedDensityCameraTwo.json` and `MarkedDensityPlan.tsv` record the mapping and accepted ground-foot coordinates. Candidate feet come from terrain raycasts inside the seven image polygons, with minimum 4.6-metre spacing and conservative crown/crown and crown/stalk bounds checks. This new annotation authorizes additions in its marked areas even where an older annotation had requested thinning; existing trees are not re-enabled, moved or removed. Backup and progress reports are under ArtCaptures/OysterForest.

Marked-region Edit verification passes: 222 prefab instances, 888 distinct persistent tree-part mesh assets, 57 new baked vine trees, minimum measured foot spacing 4.607 metres, and all placements matching the accepted annotation/terrain plan. Active ordinary/giant tree units increase from 794 to 1016; the prior 90-tree infill and 3464 decorative wildflowers are preserved. See `MarkedDensityValidation.txt` for runtime/final save results.

### Smooth vine junctions and variable helix pitch (2026-12-09)

Cross-tree links now use cubic endpoints aligned to each trunk helix tangent, with sag that has zero endpoint derivative. Bundles gather at the upper neck and open over the span; bridge strand radii ease toward the receiving tree dimensions, and secondary bridge strands taper into the shared main junction. This removes mismatched braid offsets and abrupt full-width end collars. Helix pitch varies smoothly between cap attachment heights, returning to the safe angular phase at each cap rather than making angular detours. Existing one-to-three small bark-following branches remain sparse; branch/fork tips now taper and share the parent palette for a coherent join. The scene bake updates existing near/far meshes and LODs without changing tree placements or connection targets. Vines remain decorative and have no per-frame mesh rebuild.

Verification report: `ArtCaptures/OysterForest/VineJunctionValidation.txt`. The explicit edit updates Scene_World with a pre-bake scene backup under Backups.

### Direction-aware upper vine anchors

Bridge anchors now search 41 positions along the upper helix (normalized wrap 0.82�C1.0) and select the surface point whose helix tangent faces the other tree most closely. The bridge branches out at that point instead of reversing from a fixed terminal anchor. Both ends use their selected local tangents. Braids gather before the anchor search band so their main strand and bridge share the same surface position. Anchor searches are cached during geometry builds and invalidated when parameters refresh/build starts; no per-frame routing was added. Existing connection targets remain unchanged.

### Continuous source wrap into bridge (owner correction)

The outgoing vine now continues its own upper spiral around the stalk until its forward tangent faces the span, then proceeds into the bridge. It no longer branches from an earlier point while leaving the source tip disconnected. Lower wrap geometry is retained; the additional turn is eased into the upper section, with a slight height rise. Source anchor search advances beyond the original terminal parameter; incoming attachments remain on the receiver existing upper wrap. This supersedes the previous source-mid-helix anchor behavior. Near/far curve sampling is increased to resolve the additional upper arc.

Receiver-side correction: BakeVisuals now records incomingConnections for every vine tree. Both source and receiver search forward beyond the old upper tip; each main spiral continues through the furthest required incoming/outgoing anchor. This fixes the previously unchanged receiver-side pink wrap when a differently colored bridge arrives. The incoming references are serialized so runtime unbaked geometry uses the same continuation contract. Prior validation of source endpoints alone did not cover this visual defect.

### Tall canopy trees (2026-12-12, Daniel: "taller and denser, more like a forest")

`Editor/ForestCanopyGiants` lays out 110 tall oyster trees round the grove's heart (the tree with the most neighbours
within 45 m) and round the tutorial exit, each within 120 m of one of them, 4 to 11 m from the nearest existing tree
and 9 m from each other, and bakes them as `Assets/Resources/ForestCanopyGiants.prefab`: scaled instances of
`OysterTree_04_TallLayered` (1.7 to 2.8 times) and `OysterTree_05_Giant` (1.3 to 1.8 times), tops 25 to 41 m above
their ground. `ForestCanopyBoot` adds the prefab when Scene_World loads; `ForestCanopyBoot.Use = false` is the forest
as authored. The existing trees, their vines and the scene are not changed. Not visible in Edit mode.

- Canopy only: `OysterTreePlatforms` is removed from every instance, so their caps are not solid, nothing is cooked at
  Play start and no rigidbodies are added. The stalks keep their static colliders.
- Ground height is the distance-weighted height of the neighbouring trees' feet (the terrain has no colliders in Edit
  mode), and each tree is sunk 1.2 m times its scale; places whose neighbours differ by more than 7 m are skipped.
- Not tested: whether a trunk crosses one of the vine bridges between existing trees, and the trunks' footing on
  slopes. Stills (before / after, four views, no terrain in them): `ArtCaptures/ForestGiants`.
- Rebake as for the cave decoration (`ForestCanopyGiants.BatchBoth`), or **Tools > Capstone > World Map > Bake Tall
  Canopy Trees** with Scene_World open.

### What is still computed at Play and could be baked (survey 2026-12-12, nothing changed)

- `WorldScaleDecor` was built at every Play (28 to 36 s): this repository had no `Assets/Generated/WorldMap/ScaleDecor` and no
  baked object in Scene_World. Baked 2026-12-12 with `Editor/WorldScaleBake.Run` (Unity closed, about 2 minutes): 631 meshes,
  975k vertices, 27 materials, 40 MB (draw-only meshes are stored with Medium mesh compression); `World Scale Decor (baked)`
  is in Scene_World and 471 scene objects were lifted onto the ridge walls in the saved scene (64 others are made at run
  time and are no longer lifted, the tall canopy trees among them). Bench after the bake: the decor is ready when the
  world map is (8 s after Play), with no errors; the game loop did not get faster (77.7 ms where the game starts, 68.4 at
  the forest exit, 52.2 in the flower field, against 71.3, 60.3 and 50.9 just before; the first 30 s were 143 ms a frame,
  124 before), so the slow first half minute is not the decor build. Not looked at in Play by a person.
- No occlusion data and almost no static flags: about 60,000 renderers and 370 million triangles in the scene.
- `MarchingCubesVolume.Update` 5.3 ms a frame, `LightMoth` 2.75 ms and `AfterglowPod` 1.26 ms (both scan for light
  sources on a timer), `BoneMarble` (24 noise samples a pixel with `_Flow` 0: could be a texture).

### Underground tutorial: surface asleep (2026-12-13)

`CreatureSleep` pauses creatures outside the cave, and `FluidNearPlayer` stops the water, while `TutorialSurfaceCull` reports the tutorial sealed; `WorldStreaming.ObjectWoke` tells it what was just switched on. `ErosiveFluidSystem` no longer its actor list (a scene-wide search every second, 25 to 40 ms) while no water flows, and `RealmPopulation` reads
`CreatureRegistry` instead of three scene-wide searches. See [TutorialCave/README.md](../TutorialCave/README.md).
