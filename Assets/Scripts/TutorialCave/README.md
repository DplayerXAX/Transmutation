# Tutorial Cave (`Scene_Tutorial`)

One huge block of ground with an underground cave carved out of it, built from the owner's hand-drawn sketch
(top-down + side view). The block and the cave are one Marching Cubes mesh made by `TutorialCaveBlock`.

`Scene_Tutorial` is the standalone authoring scene. `Scene_World` has a snapshot of its underground meshes and
authored contents, with the Tutorial ramp opening onto the forest surface. See the
[World setup and verification](../World/README.md#underground-tutorial-and-forest-exit).

Music: both scenes get five tutorial stems at run time, which come in area by area. On the exit ramp the
accompaniment and game sounds fade down around the choir (stem 5). In `Scene_Tutorial` this setup also adds the
game's audio (Wwise init, `AudioManager`, footsteps).
Nothing is saved in either scene. See [Audio/README.md](../Audio/README.md) ("Tutorial music").

The music route starts `TutorialExitSequence` about 13 m before the tunnel mouth. It takes the controls, walks the
player up the last stretch of the exit tunnel and times the white fade from the next bar. The choir continues
through the white fade's bar, where `intro_end` takes over and plays whole (2026-12-13). When the last piece lands,
the world mix comes up during the return to play. In the standalone tutorial, the audio handoff starts as control returns during the white fade.
Its path is the last three points of `exit_tunnel` in `TutorialHollow.layer.json` plus a point 8 m past the mouth,
in tutorial metres (`path`): change it when the tunnel moves. Compiled only; not played yet.

Meteor (2026-12-10, `TutorialMeteor.cs`, Scene_World only): as the white clears a meteor comes down the sky, breaks
up, and one piece falls on each region of `RegionTitles.WorldMapRegions()` (Flower Field, Cave, Mining Island, Mushroom
Basin, Tower), each in its own colour; a thin column of light stands on every landing place for `beaconSeconds` (40).
It is a hint to go and look in those places; nothing is placed where a piece lands yet.
- The exit sequence starts it when the white begins to clear and keeps the controls (state `meteor`), the player
  standing still, until it is over. `meteor` off on `TutorialExitSequence` = the older ending.
- Shown as a short film (`meteorShots`, on; about 8.5 s): black bars and a camera of its own, made the way
  `BoneAwakeningCutscene` makes one (a copy of the player's camera, tagged MainCamera, the player's camera and the
  crosshair off meanwhile). Four shots: the camera flying beside the meteor as it comes down (2.8 s), the break-up from 60 m with a
  shake (0.9 s), the whole map from high above while four pieces land one after another, and the nearest piece
  landing seen from 24 m. The exit sequence hides the cut back under a 0.2 s white (`EndShots`); the meteor cuts
  back by itself 1.5 s later if nothing does. Far regions' decoration is asleep then (`WorldStreaming` follows
  the player, 150 to 220 m), which is why the far landings are shown from high up and only the nearest close.
  `meteorShots` off: seen from where the player stands, the view turned to it until `watchAfterSplit` (1.1 s)
  after the break-up.
- Look (redone 2026-12-10; the first version's glowing balls and fat trails did not fit the world): the meteor and
  its pieces are faceted crystals in the stylised decor look (`StylizedLook.MaterialFor`: meteor Light, Flower Field
  Heat, Cave Time, Mining Island Light, Mushroom Basin Life, Tower Stone). Everything else is thin additive lines
  (`Capstone/Cave/GlowLine`, not fogged) kept at an even width in pixels from wherever they are seen: braided
  streaks behind each crystal, three rings and nine rays at the break-up and (flat on the ground) at every landing,
  small pale splinters, and a thin column with rings rising up it. A piece stays planted where it fell until its
  column fades. Built at run time, nothing in a scene. Landing places
  are the ground found under each region's centre (the top of whatever is there, so the tower's piece lands on the
  tower). To send the pieces elsewhere, change the list in `TutorialMeteor.Plan`.
- Console: `[Tutorial] Meteor: breaks up at ...` with each piece's distance, `broke up`, `N pieces down`.
- Stills of the four shots without walking the tutorial: `Editor/TutorialMeteorPreview` (write anything to
  `Temp/MeteorPreview.request` with Scene_World open, or run its `Batch`); they go to `ArtCaptures/TutorialMeteor`.
- Checked 2026-12-10 with those stills (four shots, 1600x900, without the black bars): the look and all four
  camera places. The meteor breaks up 45% of the way to the middle of the landing places; further on (it was 80%)
  it is inside the mining island. The first shot flies beside the meteor. Seen in the stills: the rings where a
  piece lands are level, so on a slope part of them hangs in the air. The film runs on game time, so slow frames
  stretch it.
- The meteor has no dedicated impact sound. The tutorial choir bridges the shots; the last landing cues the
  return to the world mix.

## Layout (local metres: x east, z north, spawn X at the origin)

| Sketch mark | In the scene |
| --- | --- |
| X | Spawn, west end of chamber 1, floor y ≈ -0.7. Player faces east. |
| Chamber 1 | Lumpy room about 47 m long. Its east half (x ≈ 8–38, z ≈ -17…+20) was enlarged beyond the sketch at the owner's request. The floor dips to a basin around y -5 in the middle; the ceiling waves from 7 to 15 m, with a narrow hanging dip just before B. |
| A | Square niche cut into the south wall at x ≈ 12, z ≈ -18, its floor about 1 m below the cave floor nearby. |
| B | Narrow neck (about 5 m) at x ≈ 39 where the floor steps up an 8 m, ~80° cliff, steep enough for `HandClimber` (needs > 55°). |
| Chamber 2 | Raised room (floor ≈ 6) that hooks south and back west round a rock tongue. |
| "...." | A tunnel from chamber 2's south edge. Since 2026-12-06 it no longer reaches the surface: it branches west at z ≈ -44 to area D, the Tutorial Hollow (below). The rest of the old tunnel is filled. |

The block runs x -50…100, z -125…50, y -30…30. Point lights under `Sketch Marks` light each mark.

## Contents by area (owner's plan, 2026-12-01)

The owner's later plan names areas differently from the first sketch: **A** = the west half of chamber 1 (spawn,
x < 10), **B** = its enlarged east half up to the cliff (x 10–37.5, including the niche), **C** = chamber 2.
Everything is ordinary game behaviour; nothing is scripted as a sequence.

| Area | Contents (under `Tutorial Contents`) |
| --- | --- |
| A | Control hint signs (`ControlHintZone` prefab instances, trigger once; see [ControlHints/README.md](../ControlHints/README.md)) at x 6, read facing east: `wasd`, then with a gap `plus key:SHIFT` (sprint), then `bar:SPACE` (jump). They go when the player leaves A. Two Fuzz, which join the player's chain on their own. |
| B | (2026-12-07: this zone had been moved into chamber 2 with its signs under the floor; it is switched off and the Hollow teaches pick up and use.) Right mouse "PICK UP / THROW" (gone for good after a pick-up), left mouse "INTERACT" (gone after the first interaction), and an inventory hint: four numbered circles (1–4) beside a highlighted mouse wheel with scroll arrows, without a caption. All leave when the player leaves B; the inventory sign triggers once. The saved scene has hand-positioned signs; the setup tool defaults them to x 17. Four Cave Parachutes (a school, north side), three Bounce Shrooms, one static Mushroom Tree (2.5 m bouncy cap you can jump onto; see [Mushrooms](../Creatures/MushroomREADME.md)). |
| C | The **TAB** sign (`Rest Site Hint (Tab)`, a single rectangular TAB key written when approached). Its resting creature was removed on 2026-12-08 (owner): the player cannot use creatures yet here, so resting and the reflection space are taught in the Hollow's rest room instead (area D, below). |

## Setup

Area C keeps only its TAB hint zone, at the spot where its resting creature used to be.

- **Tools > Capstone > Tutorial Cave > Create Scene_Tutorial**: makes `Assets/Scenes/Scene_Tutorial.unity`
  with the block, the marks and `PlayerObjects` (a scene root) at X, with `BodyMounts` (the four-slot hotbar, so a
  Cave Parachute can be worn) on its Player. It refuses to run if the scene already exists.
- **Tools > Capstone > Tutorial Cave > Add Tutorial Contents (Open Scene)**: rebuilds `Tutorial Contents` (hint
  zones, creatures, rest site) from `TutorialCaveSetup.AddContents`; floors come from raycasts on the cave colliders. Save afterwards.
- **Tools > Capstone > Tutorial Cave > Regenerate Cave Mesh (Open Scene)**: after changing the
  inspector values on `Tutorial Cave Block`, rebuilds the meshes. Save the scene afterwards.
- Meshes are saved to `Assets/Generated/TutorialCave/TutorialCaveMeshes.asset` (`TutorialCaveMeshes`), so the scene
  references them and does not embed them. Chunks are on layer 7 (Ground) and have MeshColliders.
- Materials: `MAT_World_Inner` (cave and sides), `MAT_World_Surface` (block top).
- Separate hand-placed cubes/platforms can use `Assets/Materials/World/MAT_World_Cube.mat`:
  the cave ground's palette and lighting with world-space contours on all faces, independent of the cave mesh.
  See [World shader setup and tuning](../World/README.md#shaders-assetsshadersworld).

## Area D: the Tutorial Hollow

Added 2026-12-06. A large open cavern (about 75 x 66 x 34 m) after chamber 2. The player drops 20 m from an overlook
to its floor, then has to get back up past a mesa and a floating island to an exit ledge. Areas A–C can be finished
with the keyboard only; the Hollow's exit needs creatures. It teaches LMB use, RMB pick-up and throw, carrying several
creatures (slot switching) and the worn Cave Parachute, using droplet signs. The layout, routes, measured numbers and the
reasoning behind each choice are in [Docs/LevelDesign/TutorialHollow.md](../../../Docs/LevelDesign/TutorialHollow.md).

- **Terrain:** the `Tutorial AI Layout` layer, written from
  `Assets/Terrain/Layers/Scene_Tutorial/TutorialHollow.layer.json` (58 stamps since round 5: cavern carve, floor hills, wall alcoves and buttresses, stalactites and stalagmites, a pillar stair up toward D0, boulders, an arch, old-tunnel fill, branch
  tunnel, overlook, parachute nook, gecko pocket, glide island G, mesa, islands, stepping stones, D7 column/shelf and
  grove island with its gourd lobe and steps, exit tunnel). Edit the JSON and re-import; hand
  work goes in `Tutorial Human Detail`.
- **Contents:** the scene root `Tutorial Hollow Contents`, made by `Editor/TutorialHollowSetup.cs`. It holds:
  - creatures: Bounce Shrooms (Age Rate 0, launch 24 m/s), Cave Parachutes, 3 static Mushroom Trees (cap 2 m,
    launch 14), a Ceiling BatBug habitat with 5 adults on the D7 column, 4 Light Moths, a Skate Gecko in the
    floor pocket under the overlook, and a Thief Swift on D5 (it steals one carried creature; see
    [ThiefSwiftREADME.md](../Creatures/ThiefSwiftREADME.md));
  - the approach tunnel from chamber 2 (round 5): a lone Cave Parachute with the PICK UP sign, a shroom with the
    switch sign, and a shroom on D0's west lip (see "Round 5" in the design doc);
  - the approach tunnel's pickup and switch signs and D0's worn and use signs scatter when the player leaves their
    individual zones and only appear once per run. The landing floor and D4 signs stay available nearby once written;
  - the shattered-ring beacon above D6 appears on entering the Hollow at D0 and scatters when the player lands on
    D6. The exit platform and tunnel mouth have brighter point lights;
  - the **rest room** (2026-12-08, owner): a soft cave room (three overlapping ellipsoid carves, `rest_room`,
    `rest_room_nw`, `rest_room_se`; about 350 m² of floor, a gentle bowl at +8…+10.5, world x -58…-38, z -97…-66)
    just after the exit tunnel's first bend. The way out leaves its north-west lobe and turns west, north and back
    east before the surface, so no sky shows from inside. It holds a resting creature (left click sits, again enters
    the reflection space) and a kept left-mouse sign by the north wall, read coming in from the bend. A warm
    point light. Made by `TutorialHollowSetup.AddRestRoom`. To make room, the rock was extended west past the old
    block edge (stamp `west_rock`, world x -82…-49, top +29.8) and the Level World's grid widened to x -83…133
    (`worldSize` 202.5 x 180).
  - glowing crystals, including the Sky Island crystal clusters, mark the route and exit.
- **Menus** (Tools > Capstone > Tutorial Cave > Hollow (Area D)):
  - *Import Hollow Terrain Layer* replaces only that layer's stamps and rebuilds the preview.
  - *Add Hollow Contents (Open Scene)* replaces `Tutorial Hollow Contents`. It needs the terrain's colliders, so run
    the import first after a script reload.
  - Then bake the chunk meshes (Level Editor) and save the scene.
- **Verify (Play mode):** `TutorialHollowTestDriver.Run()` (Dev) drives the player with simulated W + Shift and real
  pads. Its report goes to `Temp/TutorialHollowValidation/report.txt`.
  - Last run (2026-12-06), all passed:
    - jump 2.52 m; pad apex 10.4–10.7 m;
    - floor → D4 and D4 → D5 with one pad each;
    - D5 → D6 without a parachute falls short, including with the pad at the very lip (1.3 m short);
    - a worn glide and a held dash at the apex both land on D6;
    - the air dash is ready again after a pad landing;
    - a put-away Cave Parachute rides on the Head, and its canopy opens fully while gliding;
    - the glide island G (top -5.5, 17 m out from the overlook) is reached by a worn glide from D0, but not by a jump
      plus a held dash;
    - from G, a jump plus a held dash lands on D4.
  - `TutorialHollowTestDriver.RunRound5()` checks the round 5 additions: D4 -> grove steps -> gourd -> grove by plain
    jumps, the grove SE stone, and the worn canopy's band at the top of the view (needs an open Game view, or the
    simulated keys do not reach the player).
  - `Run()` switches the D5 Thief Swift off while it runs. `TutorialHollowTestDriver.RunThief()` checks the thief, the
    shroom hard hit, the throw origin fix, ledge-shy jellies and the worn gecko's standing grip.
  - After playtest 2 (2026-12-07): route 15 of 15 and thief 12 of 12 passed. D5 is now 1.5 m higher (top +2.5), and
    the worn glide to D6 has 2.9 m to spare.
  - Round 2 added "Route Glow Creatures" (jellies over G and D4, a moth on D4). See
    [TutorialHollow.md](../../../Docs/LevelDesign/TutorialHollow.md) "Round 2".
  - The driver moves the Hollow's creatures, so exit Play afterwards without saving.
  - To check the signs, leave each of the three approach zones and backtrack. At D0, look toward D6 for the
    shattered ring. Land on D6 to clear it, then enter the rest room and check for the left-click sign.
- **Checked in Play by observation:** nook parachutes stay in the nook for 60 s, BatBugs stay on the column below +5
  and lay eggs, and the moths stay at the exit and on D5.
- **Not verified:**
  - riding a BatBug onto the D7 shelf (the grip needs a held mouse button);
  - letting a moth go;
  - the hint signs' readability;
  - a full playthrough from area C.
- **Known gaps:**
  - throwing is optional: a thrown shroom did not knock the D7 shrooms down;
  - the worn effect has no on-screen feedback (by design: the canopy over the head is the feedback).

## Level layers (since 2026-12-02)

Scene_Tutorial is the first scene on the [Level Editor](../MarchingCubes/Layers/README.md) layers
(**Tools > Capstone > Tutorial Cave > Convert To Level Layers**):

- `Level World (Tutorial)` is a `ProceduralWorld` with an `Empty` base, cell 0.75 m, and the block's materials
  (upward faces above the block top use the top material). It has three layers, in
  `Assets/Terrain/Layers/Scene_Tutorial/`:
  1. **Tutorial Cave (from block)** holds one Volume stamp: an exact copy of `TutorialCaveBlock`'s shape on the
     same sample grid. Floors and ceilings matched the old meshes at 435 checked points (largest difference 0.000 m).
  2. **Tutorial AI Layout** holds area D, the Tutorial Hollow (from `TutorialHollow.layer.json`, see above).
  3. **Tutorial Human Detail** is empty, for hand sculpting, stamps and placed objects.
- Play loads `Scene_Tutorial_ChunkMeshes.bytes` (149 chunks in about 40 ms). Bake again from the Level Editor
  after edits, or the world is generated at Play start.
- Nothing old was deleted. `Tutorial Cave Block` and its inspector values stay; only its `Chunks` child (the old
  meshes) is switched off. `Tutorial Contents` is unchanged and still placed from the block.
- To change the cave: sculpt or stamp in the layers above it, or re-tune the block and run **Recapture Cave Into
  Layer** (the old *Regenerate Cave Mesh* now offers this instead). Recapturing replaces only the bottom layer, so
  work in the other layers is kept.

## Tuning

The shape lives in inspector data on `TutorialCaveBlock`:
- `chamberOne` / `chamberTwo` circles: the top-down outline.
- `neckStart` / `neckEnd` / `neckRadius`: the B neck.
- `floorOne` / `ceilingOne` curves (along x): the side profile.
- `floorTwo`, `ceilingTwo`, `cliffBlend` (smaller = steeper B cliff), `nicheCentre` / `nicheHalfSize` (A),
  `exitPath`, `wallNoise`.

## Verification

Layer conversion (2026-12-02, Editor): floors and ceilings match the old meshes. A Play run loaded the saved chunk
meshes, the player stood at X and the console had no errors. Not re-tested after the conversion: walking the whole
route and the contents' behaviour.

Contents checked in Play mode (2026-12-01): signs in A and B write, scatter on leaving, and B's dismiss on pick-up and
interact; Fuzz join the player; the resting creature seats the player (entering the reflection space was not run).
Checked in the Editor on creation: floor and ceiling raycasts at X, the basin, A and chamber 2, the B cliff profile,
the exit opening, and cut-away plan and side renders compared with the sketch. Not yet play-tested: walking the
route, climbing B with `HandClimber`, and getting up the exit ramp.

## Known limits

- The interior lighting is temporary point lights only; there is no audio or tutorial prompts yet.
- The way to the surface (now through area D) and the flat block top are assumptions; the sketch only shows that the cave continues.
- Plain `MonoBehaviour` generation on the main thread (about a few seconds); it does not use `ProceduralWorld`, so
  the sculpt brushes and erosion do not apply to this block.

## Cave decoration (2026-12-12, Scene_World only)

The cave's meshes are a static copy, so the world's `WorldDecorator` never grew anything on them. `Editor/TutorialCaveDecor`
runs the same decorator (`PlanPieces`, the inner-world shapes, `MAT_Decor_InnerShell` / `MAT_Decor_InnerGlow`) over the
69 `Tutorial World Chunk` meshes under `Original underground terrain` and bakes the result: merged meshes per 20 m cell
in `Assets/Generated/TutorialDecor` (17 MB) and `Assets/Resources/TutorialCaveDecor.prefab`. `TutorialCaveDecorBoot` puts
the prefab under the tutorial group when the scene loads. Nothing is planned at run time and the scene is not changed;
`TutorialCaveDecorBoot.Use = false` is the bare cave. Not visible in Edit mode.

- Floors carry only low pieces (pebbles, short shell carpets, small crystals, glow sacs, mushrooms); walls carry
  tentacle colonies, crystals, creepers and fronds; ceilings carry needle beards, veils, glowing stalks and crystals.
  No colliders and no shadows. Kept clear: 6 m round the group's origin (the spawn) and 1.2 m round every renderer of
  the tutorial's contents (signs, creatures, props).
- Last bake: 1,714 pieces (90 dropped for contents), 522,884 vertices, 74 meshes.
- Rebake: Unity closed, `-batchmode -executeMethod ForestCanopyGiants.BatchBoth` (also bakes the forest's tall trees;
  report `Logs/SceneBakes.txt`), or the menu **Tools > Capstone > Tutorial Cave > Bake Cave Decor** with Scene_World
  open. Densities and sizes are the `Kinds()` list in the tool. Before and after stills of six views:
  `ArtCaptures/TutorialDecor`.
- Checked in the Edit-mode stills only. Not checked: walking the cave in Play, and whether a piece hides a sign from
  some angle. `Scene_Tutorial` gets no decoration (the prefab is in the group's local space of Scene_World).

## Hidden surface while inside (`TutorialSurfaceCull`, 2026-12-13, Scene_World)

Daniel: the tutorial still stuttered now and then; it should run smoothly and look the same. From inside the cave the
surface cannot be seen, but it was all drawn (about 8,500 draw calls and 14 million triangles at the spawn) and its
water, creatures and scene searches kept running. `TutorialSurfaceCull` is added at run time beside the tutorial group
(nothing in the scene). While the main camera is in the tutorial block, below `ceiling` (tutorial +24 m; the highest
cave ceiling away from the exit is +23.3) and more than `sealBeyond` (52 m) from the exit tunnel's mouth:

- every renderer entirely above +24 m or entirely outside the block is hidden with `forceRenderingOff` (about 39,000).
  Objects `WorldStreaming` wakes meanwhile are hidden as they wake, and the scene is looked through again 4, 12, 30
  and 60 s after sealing for things built while the world loads. Only renderers it hid are shown again.
- the player's own body (FirstPersonBody and its visual root) is never hidden: at the first seal, while the world loads,
  its parts could still be outside the block, which hid the hands for the whole tutorial (fixed 2026-12-13). Each rescan
  also shows again anything it hid that has since come inside.
- `CreatureSleep` pauses creatures outside the cave as if far away; `FluidNearPlayer` stops the surface water as in the
  dark caves.
- Within `openWithin` (45 m) of the mouth everything comes back. The straight ramp up to the mouth starts 32 m from
  it; before that the tunnel turns, so no surface shows.

Measured in the Editor at the spawn (Play mode with the profiler on, so the times are high): draw calls 8,500 to 1,900,
triangles 14.4 to 2.4 million; frames 100 / 102 / 107 ms with it off against 91 / 90 / 63 ms on, taken in turns.
Pictures with it on and off at the spawn, chamber 1, chamber 2, the Hollow, the rest room and 46 m from the mouth
looking up the tunnel show the same scene (only moving creatures and a forming sign differ). Not checked: a whole
walk-through in a build, and whether some surface shadow reached into the cave (none was seen in those views).
`TutorialSurfaceCull.Use = false` turns it off for comparisons.

Also found while measuring, outside this folder: `ErosiveFluidSystem` searched the whole scene for creatures every second
even with no water flowing (spikes of 25 to 40 ms; now only while there is water), and `RealmPopulation` made three
scene-wide searches every two seconds (up to 24 ms; now reads `CreatureRegistry`).