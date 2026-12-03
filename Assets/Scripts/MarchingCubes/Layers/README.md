# Level Editor: terrain layers, stamps and the structure kit

Non-destructive level editing for `ProceduralWorld`. A world is built as a **stack**:

```text
base        the world's recipe or saved layout (TerrainSculptData), plus its old "legacy" sculpt edits
layer 0     TerrainLayer asset: stamps (movable shapes), sculpt (brush edits), saved placements
layer 1     ...
layer N     applied last
erosion     runtime only (Fluid)
```

Each layer is its own asset in `Assets/Terrain/Layers/<Scene>/`. People and AI tools work in **different layers**,
so neither overwrites the other: an AI writes a rough layout into an `AI` layer from JSON. You sculpt detail into a
`Human` layer above it, and re-importing the AI JSON replaces only the AI layer.

## Why (what was wrong before)

The old saved terrain (`TerrainSculptData`) stored brush edits by **grid index** on top of one frozen base. So:

- **Rebaking dropped every edit.** `Freeze` clears them, because they only made sense on that exact grid.
- **Edits could not be moved, copied or merged into another scene.** Grafting needed custom code (`WorldMapBuild.Graft`).
- **Big authored shapes lived in C# formulas** (recipes, `TutorialCaveBlock`), so tweaks re-generated everything.

Layers fix this:

- **Sculpt is stored in layer space.** Rebaking the base, moving a layer or using it in another world keeps it.
- **Stamps are data**, not code: they can be moved, reordered, switched off or written by an AI.
- **Any finished terrain can be captured into a Volume stamp and pasted anywhere.**

## Opening it

**Tools > Capstone > Terrain > Level Editor** (also the old *Sculpt And Place Window* entry and the
ProceduralWorld inspector button). Pick the **Active Layer** at the top; Stamps, Sculpt and Place work on it.

| Tab | Does |
| --- | --- |
| Layers | The stack, top applied last: on/off, order, **Offset** and **Yaw** per world, new Human / AI layer, add an existing layer (from any scene), duplicate, merge down, JSON export / import, copy a level description for AI, convert legacy sculpt, rebake base (layers kept), bake chunk meshes, material split |
| Stamps | Add shapes (click the terrain or at the Scene view centre), list / reorder / duplicate / delete, edit fields. Scene view: W / E / R move, turn, resize the selected stamp; yellow dots move tunnel points. Live rebuild while dragging (or on release) |
| Sculpt | Brushes into the active layer: Raise, Lower, Smooth, Flatten, Add, Carve, **Noise** (rocky), **Terrace** (steps), **Erase** (wipes this layer's own sculpt). With no active layer on a saved terrain, strokes go to the legacy base edits as before |
| Place | Prefab palette (decor, creatures, **Add Kit** structure prefabs); click to place, Shift + click to remove. With an active layer, objects go under `Level Layers / Layer · <name>` |
| Transfer | **Capture** the terrain in a box into a new layer; move the active layer to the Scene view centre; store / respawn placements; move old `Placed World Objects` into the active layer |
| Spawners | Switch runtime spawners on or off (unchanged) |

Every change is undoable. Moving a stamp rebuilds only the chunks where the terrain can differ.

## Stamps

Shapes (`TerrainStamp`, sizes in metres): Sphere, Box, Capsule, Cylinder, Cone, Torus, **FloatingIsland** (flat top at
the stamp, rock hanging below), **Arch**, **Mesa**, **Crater** (bowl and rim), **Tunnel** (path with a flat floor),
**Ramp**, **Hills** (a noisy heightfield patch, good as rough ground), **Volume** (captured terrain).
Operations: **Add** rock, **Carve** air, **Replace** (Volume: swap the terrain in the box). `blend` smooths the join;
`noise` makes it rocky. Hover the Size field help in the Stamps tab for what each axis means.

### Terrain stamp or real model?

| Use | When |
| --- | --- |
| Stamps (marching cubes) | Landforms that must join the ground, be sculpted, eroded and climbed like terrain: islands, arches, mesas, caves, tunnels, craters |
| Structure kit prefabs (real models) | Crisp platforming: slabs, beams, pillars, steps, ledges, ring platforms, gates, rock platforms. 1.25 m marching cubes cannot make clean edges |

**Tools > Capstone > Level Kit > Build Structure Kit Prefabs** builds them in `Assets/Prefabs/LevelKit/`. Meshes are
in `Assets/Models/LevelKit/`, with Strata concrete and decor stone materials. Each prefab has a baked `Model` child
(visible in Edit mode) and a MeshCollider on Ground (layer 7). Rerunning overwrites them in place and keeps GUIDs.
Pivots sit on the walking surface (slabs, beams, ledges, rings, rocks) or on the base (pillars, steps, gate).

## Moving terrain between scenes

1. **A layer is already portable.** In another scene, Layers > *Add Existing Layer*, then set its Offset / Yaw. If it
   has saved placements, the editor offers to place them too.
2. **Copy finished terrain** (including the base and other layers): Transfer > set the box (handles in the Scene view)
   > *Capture To New Layer*. That layer holds one Volume stamp; add it anywhere, with an offset.
3. **Merge**: *Merge Active Down* folds a layer into the one below it (stamps, sculpt, placements). The merged asset is kept.

Sculpting needs the layer's sculpt grid to sit on the world's grid. A layer moved by a fraction of a cell, turned,
or from a world with another cell size still renders correctly, but must be **resampled** first. The Sculpt tab
offers *Resample To This World*, which makes a copy and keeps the original.

## Rebaking and legacy sculpt

- **Rebake Base** freezes the current inspector settings as the new base. **Layers are kept.**
- Old saved terrains keep working unchanged. Their brush edits are the *legacy sculpt* of the base.
  *Convert Legacy Sculpt To A Layer* moves them into a layer. The terrain looks the same (checked by the validation).
  A copy of the original asset is kept as `<name>_BeforeLayers.asset`. Rebaking offers this conversion first.

## AI workflow (Claude / ChatGPT)

1. *Copy Level Description For AI* (Layers tab) or `LevelLayerTools.Describe(world)` gives the stack, stamps and bounds.
2. The AI writes a JSON file (format in `Editor/LevelEditing/LevelLayerJson.cs`; example in
   `Assets/Terrain/Layers/Examples/ExampleAILayout.layer.json`). Use `"author": "AI"` and its own `"layer"` name.
3. Import with Layers > *Import JSON As Layer*, or from a shell with a running Editor:
   `unity command script eval 'LevelLayerTools.ImportJsonIntoOpenScene("Assets/…/x.layer.json")'`.
   The import replaces that layer's stamps and, if the file lists `"placements"`, its placed objects. Other layers and
   all sculpt are untouched.
4. You refine by hand in a Human layer above it. To keep an AI pass for good, *Duplicate* it into a Human layer or
   *Merge Active Down*.

JSON never contains sculpt data, only its count, so an AI pass cannot wipe hand sculpting.

## Saving and loading

- Layer assets are saved with **Save Assets** in the window and on every scene save. Saving a scene also writes each
  layer root's prefab instances into its layer's `placements`.
- *Bake Chunk Meshes* saves the finished meshes to `<Scene>_ChunkMeshes.bytes`, so Play loads instantly. The meshes
  are used only while they match the terrain; after an edit the world is generated as usual until you bake again.
- With **Show In Edit Mode** on, a layered world or one with a saved (sculpted) terrain, such as Scene_World, is built in the Scene view when the scene opens, scripts reload,
  or Play Mode ends, even when the Level Editor window is closed. Preview chunks are temporary and are rebuilt
  from the saved layers; terrain assets do not need rebaking just to restore visibility.

## Code map

| File | Role |
| --- | --- |
| `TerrainStamp.cs` | Stamp data, presets, and `CompiledStamp` (thread-safe signed-distance shapes) |
| `TerrainLayer.cs` | Layer asset: stamps, sculpt lattice (gzip-packed), placements; `TerrainLayerSlot` (offset, yaw) |
| `TerrainVolumeData.cs` | Captured density grid (16-bit, gzipped) for Volume stamps |
| `TerrainLayerStack.cs` | The compiled stack read by chunk workers; difference bounds for partial rebuilds |
| `LevelLayerObjects.cs` | Scene root marker for a layer's placed objects |
| `../ProceduralWorld.Layers.cs` | Slots, refresh, layer sculpting, layered column heights |
| `Editor/LevelEditing/*` | `LevelLayerTools` (operations, CLI), JSON, hooks, kit builder, tutorial conversion, validation |
| `Editor/TerrainSculptWindow*.cs` | The Level Editor window |

Evaluation order per sample: base density → each enabled layer in order (its stamps in list order, then its sculpt)
→ legacy sculpt and runtime erosion. The empty base recipe (`TerrainRecipeKind.Empty`) is air inside
`verticalBounds`, for levels built only from layers.

## Verification

**Tools > Capstone > Terrain > Validate Level Layers** runs in a temporary scene and saves nothing. Batch:
`-executeMethod LevelLayerValidation.RunBatch`, which writes `Logs/LevelLayerValidation.txt`. It checks:

- stamps build terrain, and moving a stamp rebuilds it;
- the Raise and Erase layer brushes;
- the JSON round trip, short AI JSON, and that bad shapes are reported;
- capture and paste into a second world with an offset;
- legacy sculpt conversion is exact, and rebaking keeps layers;
- chunk mesh baking.

## Known limits

- Sculpting a turned or misaligned layer needs a resample (a copy).
- Placements are copied into the layer on scene save. If one layer is used in two scenes with different objects,
  the last scene saved wins.
- Stamp edits rebuild chunks on the main thread in Edit mode. Huge stamps or volumes over big worlds (Scene_World)
  can take a moment; turn off live rebuild for those.
- Runtime erosion is not stored in layers (same as before).
- The Volume capture stores densities clamped to ±6 m, which is enough for any surface, but far-from-surface values are
  approximate.
