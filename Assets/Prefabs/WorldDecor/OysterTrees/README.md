# Oyster tree prefabs

Drag these from `Assets/Prefabs/WorldDecor/OysterTrees/` into a scene:

| Prefab | Stalk height / layers |
| --- | --- |
| OysterTree_01_ShortRound | 3.4m / 1 |
| OysterTree_02_MediumOval | 7.6m / 2 |
| OysterTree_03_MediumRound | 10.3m / 3 |
| OysterTree_04_TallLayered | 16m / 4 |

Each has two visual LODs, a static stalk collider and `OysterTreePlatforms`, which builds individual solid cap layers at Play start. Standalone trees are decorative world platforms, without creature carry/capture behavior. They do not participate in the main grove's automatic spacing selection; leave clearance when placing them manually. Mesh libraries in `Assets/Generated/OysterTreePrefabs/` must be retained with the prefabs.

Materials are in `Assets/Materials/World/OysterTrees/`: `OysterTree_Caps`, `OysterTree_Stalk`, `OysterTree_Outline`. Inspector edits to these originals synchronize bidirectionally with the main grove's three material assets. Duplicate a material and replace the Renderer references in both LODs for an independent appearance. Geometry rebuilds preserve material edits.

Caps use `Capstone/World/Midnight Bubble Oyster`. Cap Center, Cap Pale Edge and Cap Solid Rim set their colors; Cap Center Opacity, Cap Edge Opacity and Underside Opacity control transparency. Glass Reflection Strength and Bubble Highlight Strength control the glass look. Gill Lines and Underside Deep Blue control the bottom. The opaque stalk uses `Capstone/World/Oyster Opaque Stalk`, with Stalk Deep Blue defaulting to grey cyan #78A7B0. There is no stalk outline. The cap outline material controls only the rolled lip. Transparent cap overlap retains Unity sorting limitations.

Menus under `Tools > Capstone > World Map`:

- Create Or Rebuild Standalone Oyster Tree Prefabs: rebuild all four forms and preserve saved mesh GUIDs and material edits; resets prefab structure, without saving scenes.
- Validate Standalone Oyster Tree Prefabs: checks saved meshes, shaders, LODs, stalk collision and platform setup. Report: `ArtCaptures/OysterForest/PrefabValidation.txt`.
- Apply Midnight Bubble Look To Oyster Materials: explicitly restores the full default material palette and settings.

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
