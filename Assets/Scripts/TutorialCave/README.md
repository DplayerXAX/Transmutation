# Tutorial Cave (`Scene_Tutorial`)

One huge block of ground with an underground cave carved out of it, built from the owner's hand-drawn sketch
(top-down + side view). The block and the cave are one Marching Cubes mesh made by `TutorialCaveBlock`.

## Layout (local metres: x east, z north, spawn X at the origin)

| Sketch mark | In the scene |
| --- | --- |
| X | Spawn, west end of chamber 1, floor y ≈ -0.7. Player faces east. |
| Chamber 1 | Lumpy room about 47 m long. Its east half (x ≈ 8–38, z ≈ -17…+20) was enlarged beyond the sketch at the owner's request. The floor dips to a basin around y -5 in the middle; the ceiling waves from 7 to 15 m, with a narrow hanging dip just before B. |
| A | Square niche cut into the south wall at x ≈ 12, z ≈ -18, its floor about 1 m below the cave floor nearby. |
| B | Narrow neck (about 5 m) at x ≈ 39 where the floor steps up an 8 m, ~80° cliff, steep enough for `HandClimber` (needs > 55°). |
| Chamber 2 | Raised room (floor ≈ 6) that hooks south and back west round a rock tongue. |
| "...." | Assumed continuation: a tunnel from chamber 2's south edge ramps up (about 24°) and opens on the block top (y 30) near (52, -90). |

The block runs x -50…100, z -125…50, y -30…30. Point lights under `Sketch Marks` light each mark.

## Contents by area (owner's plan, 2026-12-01)

The owner's later plan names areas differently from the first sketch: **A** = the west half of chamber 1 (spawn,
x < 10), **B** = its enlarged east half up to the cliff (x 10–37.5, including the niche), **C** = chamber 2.
Everything is ordinary game behaviour; nothing is scripted as a sequence.

| Area | Contents (under `Tutorial Contents`) |
| --- | --- |
| A | Control hint signs (`ControlHintZone` prefab instances, trigger once; see [ControlHints/README.md](../ControlHints/README.md)) at x 6, read facing east: `wasd`, then with a gap `plus key:SHIFT` (sprint), then `bar:SPACE` (jump). They go when the player leaves A. Two Fuzz, which join the player's chain on their own. |
| B | Right mouse "PICK UP / THROW" (gone for good after a pick-up), left mouse "INTERACT" (gone after the first interaction), and an inventory hint: four numbered circles (1–4) beside a highlighted mouse wheel with scroll arrows, without a caption. All leave when the player leaves B; the inventory sign triggers once. The saved scene has hand-positioned signs; the setup tool defaults them to x 17. Four Cave Parachutes (a school, north side), three Bounce Shrooms, one static Mushroom Tree (2.5 m bouncy cap you can jump onto; see [Mushrooms](../Creatures/MushroomREADME.md)). |
| C | One resting creature (`RestingCreature` prefab instance; see [Meditation](../Meditation/README.md#resting-creature)): left-click to sit, again to enter the reflection space. The saved scene still holds the legacy `WorldMapRestSite` marker until it is converted with Tools > Creatures > Resting Creature > Replace Rest Site Markers In Open Scene. |

## Setup

A separate hint zone beside the Area C resting creature shows a single rectangular **TAB** key when approached.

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

## Level layers (since 2026-12-02)

Scene_Tutorial is the first scene on the [Level Editor](../MarchingCubes/Layers/README.md) layers
(**Tools > Capstone > Tutorial Cave > Convert To Level Layers**):

- `Level World (Tutorial)` is a `ProceduralWorld` with an `Empty` base, cell 0.75 m, and the block's materials
  (upward faces above the block top use the top material). It has three layers, in
  `Assets/Terrain/Layers/Scene_Tutorial/`:
  1. **Tutorial Cave (from block)** holds one Volume stamp: an exact copy of `TutorialCaveBlock`'s shape on the
     same sample grid. Floors and ceilings matched the old meshes at 435 checked points (largest difference 0.000 m).
  2. **Tutorial AI Layout** is empty, for AI JSON passes.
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
- The exit tunnel and the flat block top are assumptions; the sketch only shows that the cave continues.
- Plain `MonoBehaviour` generation on the main thread (about a few seconds); it does not use `ProceduralWorld`, so
  the sculpt brushes and erosion do not apply to this block.
