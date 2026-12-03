# World Generation (Marching Cubes)

Two separate uses of Marching Cubes live here:

1. **ProceduralWorld** builds the whole level: surface, caves and an upside-down inner world.
2. **MarchingCubesVolume** is a small live density field that shapes can push into (used by the Fire Flower).

`MarchingCubesTables` holds the standard lookup tables both use.

## ProceduralWorld

Replaces the painted Unity Terrain. The world is a density field (positive = rock) meshed in chunks, so it
can have overhangs, tunnels and a second world underneath.

```text
Surface         y = h                          walked on from above
Crust underside y = -crust - h * mirror        the surface hanging upside down (inner ceiling)
Inner world     y = -crust - gap - h * invert  hills above become pits below
```

Sinkholes and worm tunnels connect the two. Gravity is normal everywhere.

- **Generation:** chunks are computed on worker threads; meshes and MeshColliders are made on the main
  thread, `meshesPerFrame` at a time. Chunks within `blockingRadius` of spawn finish before the first frame.
- **Spawn:** the player is stood on the surface under this transform. Ground is flat within
  `spawnFlatRadius`. With `respawnFallingPlayer` on, falling out of the world teleports back to spawn.
- **Main settings:**
  - Size: `worldSize` (288 x 288 m), `cellSize`, `chunkCells`, `seed`.
  - Surface: `surfaceAmplitude`, `surfaceFrequency`, `ridges`, `overhangAmplitude`, `rimHeight` (edge cliffs).
  - Basin: `basin` turns the square edge cliffs into an irregular ring of mountains `rimHeight` tall;
    `basinFloor` / `basinSlope` (shares of the half size) set where the slopes start and how wide they are.
  - Inner World: `crustThickness`, `innerGap`, `ceilingMirror`, `innerInvert`.
  - Caves: `caveWidth` (0 = no worm caves), `caveDepth`, `sinkholeCount`, `sinkholeRadius`,
    `firstSinkholeDistance` (a guaranteed sinkhole ahead of spawn).
  - Rendering: `surfaceMaterial`, `innerMaterial`, `chunkLayer` (7 = Ground, so the player can jump and
    creatures and hands can grip).

**Used by other systems**

| API | Used by |
| --- | --- |
| `ChunkCreated` event (chunk object + mesh) | `WorldDecorator`, `CaveHarvest` |
| `LayoutReady`, `SinkholeCount`, `SinkholeCentre()` | `HangingSpire` |
| `ColumnHeights()` (surface, ceiling, inner ground) | `HangingSpire`, `CaveMusicChannel` |
| `Erode()` (budgeted rock removal) | erosive water (`Fluid/`) |
| `Deposit()` (new rock, the counterpart of `Erode`) and `Bore()` (removal without the erosion budget) | `World/ReverseWaterfall` (ledges it regrows, the shaft it bores at load) |

Materials and decorations are set up by **Tools > Capstone > Apply World Look And Camera Guard To Open Scene**
(see `Scripts/World/README.md`).

## Level layers (the Level Editor)

New level work goes into **level layers**: `TerrainLayer` assets stacked on top of the base. They hold movable
stamps, sculpt stored in the layer's own space, and the placed objects. They survive rebaking, can be moved or used
in other scenes, and can be written by AI tools as JSON. **Tools > Capstone > Terrain > Level Editor.**
See [Layers/README.md](Layers/README.md). Worlds without layers build exactly as before; the `Empty` recipe
(`TerrainRecipeKind.Empty`) is a base of air for levels made only from layers (Scene_Tutorial).

## Sculpted terrain (saved, hand edited)

The procedural world can be frozen into an asset and then sculpted by hand in the editor. The current layout is
the starting point; nothing changes until you sculpt. This saved asset is now the **base** of the layer stack; its
brush edits are the *legacy sculpt*. Prefer sculpting into a layer (pick an Active Layer in the Level Editor).

**Steps**

1. Open the scene, run **Tools > Capstone > Terrain > Bake Open Scene World To Sculpted Terrain**.
   This makes `Assets/Terrain/Sculpted/<Scene>_Terrain.asset` (`TerrainSculptData`), puts it in the
   ProceduralWorld's `sculptData` slot and builds the world in the Scene view. Save the scene.
2. Open **Tools > Capstone > Terrain > Sculpt And Place Window** and use the **Sculpt** tab with the left mouse
   in the Scene view (Alt still orbits). Holding still keeps sculpting.

| Brush | Does |
| --- | --- |
| Raise / Lower | Moves the ground up or down inside a vertical cylinder |
| Smooth | Evens out bumps and sharp edges |
| Flatten | Pulls the ground to the height where the stroke started (or a fixed height) |
| Add / Carve | Adds or removes rock in a ball: overhangs, arches, tunnels, caves |
| Noise / Terrace / Erase | Rocky roughness; flat steps; wipes the target's own sculpt (shows the layers below) |

Every stroke is one undo step. The asset is saved with the scene (Ctrl+S) or the window's **Save** button.

**How it works**

- `TerrainSculptData` holds the frozen layout (all generation settings, noise offset and sinkholes as JSON)
  and the brush edits: a density change per grid sample, packed (gzip + base64) when Unity saves it.
- With the asset assigned, `Generate` builds from the frozen layout, so the **inspector's Size / Surface /
  Inner World / Caves settings are ignored** (the inspector says so). Baking again freezes new settings and keeps
  every level layer; it first offers to convert the legacy sculpt into a layer (with a backup of the asset),
  otherwise the legacy sculpt is dropped as before. `headroom` on the asset adds empty space above the hills so tall sculpts are not cut off.
- Edits are added in the same place as erosion (`CopyModifications`), so only chunks that contain edits do any
  extra work; all other chunks build exactly as before, at the same speed.
- `ColumnHeights()` (used to stand things on the ground: spire, kiln, flora, creatures, cave music) walks
  down the real density in sculpted columns, so things snap to the sculpted ground. Unsculpted columns are unchanged.
- The asset stores a few check densities. If the generator code (`ProceduralWorld.cs` noise / density) is
  changed later, a warning says the unsculpted parts may look different. Avoid editing the density code once a
  level is sculpted; the sculpt edits themselves still apply.
- In the editor, brushes rebuild only the touched chunks, and cache their generated density so later dabs are
  fast. Decorations on those chunks are redone once, when the stroke ends.

| API | Used by |
| --- | --- |
| `Sculpt(tool, point, radius, amount, flattenHeight)`, `BeginSculptStroke()` / `EndSculptStroke()` | Sculpt window |
| `CaptureLayout()`, `SyncSculptFromData()` (after undo / clear), `UsingSculptedTerrain`, `CanSculpt` | Setup menu, window, undo hook |
| `MoveSinkhole(index, worldPoint)` | Landmark inspectors: moves a sinkhole of the saved layout (edits kept), rebuilds the world |

`Editor/TerrainSculptValidation.Run` is a batch-mode check of the brushes, saving and clearing.

## MarchingCubesVolume

A small grid of densities that starts at 0. Every `simulationInterval`:
decay toward 0 → registered overlays inject density → dirty chunks rebuild.

- Grid: `numPointsPerAxis`, `spacing`, `chunkSizeCubes`. Mesh: `chunkMaterial`, `generateChunkColliders`.
- Simulation: `decaySpeed`, `densityEpsilon`, `forceBoundaryEmpty` (keeps the surface off the grid edge).
- `MarchingCubesChunk` owns one chunk's mesh and collider; density stays on the volume.
- Distance: beyond 35 m / 70 m from the camera it ticks 2.5x / 6x less often; beyond `pauseBeyond` (default 120 m from
  the grid's edge, 0 = never) it stops, keeping its mesh and colliders. Brush edits still apply while paused. Meshing
  reuses its buffers, so a rebuild allocates nothing per cube (it was about 4.6 MB of garbage per frame in Scene_World).

**DensityShapeOverlay** — a Sphere, Capsule or Cylinder that injects density into a volume with a smooth
falloff (`injectRate`, `maxDensity`, or `stampDensity`). Sizes are world units; transform scale is ignored.
`FireFlower` moves and resizes these to grow and bloom. Custom inspectors are in `Editor/`.

**MarchingCubesBrush** — test tool: left mouse digs, right mouse grows, at the point under the mouse.

## CaveFormation

Older, standalone: a rocky hill with a walk-through tunnel and chamber, meshed separately to sit on a Unity
Terrain (which can't have overhangs). Call `Generate()`. Not needed with ProceduralWorld.

# ProceduralWorld recipes

All worlds use `ProceduralWorld` for chunk generation, collision, saved sculpting, runtime erosion and terrain events. A recipe supplies only the base density (positive rock, negative air). There is no Mountain-specific mesher or editing tool.

`Original` (enum value zero) retains the original formulas, grid bounds, material split and height queries. Saved layouts with no recipe field use this behavior. Do not change those formulas when adding a new recipe. `TerrainRecipeValidation.CaptureLegacy()` / `VerifyLegacy()` compare saved layouts before and after an engine change; the baseline is kept in `Temp`.

`AmplifiedMountains`, version 1, combines warped ridges, blended 3D noise, cavern/tunnel subtraction and seeded skyland volumes. Its settings and version are frozen into the existing `TerrainSculptData.Layout` alongside the world seed. `MountainDensity` is the pure, thread-safe recipe evaluator, not a scene component. Its coarse base lattice is shared by meshes, sculpt brushes, erosion and sampling; edits still use the finer world grid. Bounds and spacing are part of the saved layout and should stay fixed once sculpting starts.

For a new world, select its generation recipe and parameters, then use the existing **Tools > Capstone > Terrain > Bake Open Scene World To Sculpted Terrain** and **Sculpt And Place Window**. Saved worlds use their frozen settings rather than live inspector settings. Rebaking is an intentional replacement and clears sculpt edits, as before.

`ColumnHeights` preserves the original behavior for Original worlds. For a volume recipe it reports the highest surface plus the ceiling/floor around the supplied elevation. `TryFindSurfaceBelow` and `TryFindSurfaceAbove` query the actual edited density to distinguish stacked surfaces. Missing surfaces return false; they are not an invented ground plane.

Shape changes must enter the density recipe so collision and editing see them. Rendering uses the existing world materials. A visually displaced shader alone does not create editable or collidable terrain. Supporting a new recipe version must retain the evaluator for previous saved versions or explicitly migrate their data.

`TerrainRecipeValidation.RunMountainTools()` checks islands, cavities, chunk seams, sculpting, serialization and collider agreement in a temporary scene, without modifying Mountain's sculpt asset. Runtime erosion is verified separately in Play mode.
