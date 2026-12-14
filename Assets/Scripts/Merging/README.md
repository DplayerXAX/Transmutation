# Contact merging

**Experimental, enabled only in [S_MergeExpriment](../../Scenes/S_MergeExpriment.unity).** The spelling matches the scene asset.
Open that scene, enter Play, and press **F8** in the Game view. The menu is available in the Editor and development
builds. F8 or Escape resumes play. Changes live only for this run. No setup command, scene rebuild or prefab editing is needed.

The question for a playtest is whether a player can predict what their body will do next and find a use for it.
A touch copies a property. It leaves the source alive and does not take ownership of it. There is no activation button.
Try landing on a crystal while bouncing, then compare the time between pulses with a parachute and with dark stone.

## Compare the interaction rules

| F8 mode | Merge on contact | Pickup and inventory | What to try |
| --- | --- | --- | --- |
| Contact only (default) | On | Off | Walk into a creature. Nearby LMB interactions, climbing and movement still work. |
| Hybrid | On | On | Grab a creature from a distance. Compare the same route with a free hand. |
| Legacy handling | Off | On | Pick up, stow, use and throw as in the original tutorial. |
| Neither | Off | Off | Check unassisted movement and nearby interactions. |

Turning off merging clears the queue. Turning off pickup cancels pending grabs, releases the hand and restores
stowed creatures to the world. It also hides the hotbar and pickup signs. **Switching back on does not refill the slots.**
A ride-locked tentacle must be dismounted before disabling pickup. A successful pickup counts as touch in hybrid mode,
even at reach distance. Changing slots, wearing, dropping or throwing is not itself a merge. A fresh physical encounter
after release can still merge. An active merged parachute takes priority over its worn fall modifier. Once evicted,
a still-worn parachute works again.

F8 pauses simulation and exposes the rules, camera replay, individual grants/removals, clear, reset, feedback toggles
and tuning. Grant a property to test it without finding the source. Resume for physics and the camera to advance.
Restore defaults also clears the queue. Use Replay to see the shot again. Granting the first property even through
the menu counts as the first encounter.

### Finding the ten additional creatures

F8 has three pages. **Original** has the first five properties. **Cave + home** and **Body + air**
each have five more. **Grant** changes the queue immediately. **Spawn** creates a live prefab on the
floor about three metres ahead. Aim over open ground. Resume play and make contact. The last page also
offers a heat source. Spawned creatures live independently and remain when you clear the queue.
Restart the scene for a clean population. Repeated spawns can make an area crowded.

The Hollow already has the Skate Gecko in the floor pocket, Ceiling BatBugs by D7, Light Moths by D5
and the exit, and a Thief Swift on D5. At runtime the first chamber also gets a squirrel, three birds,
a tentacle, a Fire Flower, a heat source, a Scavcrow and a Bellows. They move or react to one another
immediately. Their starting locations are in [MergeSources](MergeSources.cs). Turning off merging
changes the interaction rules and leaves the extra population in place.

| Source | What happens | Try this |
| --- | --- | --- |
| Skate Gecko · Frictionless | Steering adds momentum with little braking. Slopes accelerate you downhill. | Stop pressing forward on a slope, then try turning across it. |
| Ceiling BatBug · Surface Gravity | Ground-layer walls and ceilings pull you toward them. The camera stays upright. Push into a wall to go up, back away to descend, or press Space to jump along its normal. | Reach a ceiling. Add Elasticity to bounce away from each new contact. Clear to restore world gravity. |
| Light Moth · Phototaxis | Visible point lights, bright crystals and luminous creatures within 18 m pull simultaneously. Bright overhead sources can lift you. | Walk away from a light. Compare Frictionless and Weight. The pull never turns the camera. |
| Thief Swift · Theft | Draws free, movable, carryable creatures within 8 m toward you. A collision can grant their property. | Spawn a moth. Watch the queue change without a pickup. |
| Squirrel · Homing | Every six seconds you feel a 1.6 s pull back to the location where you gained the property. | Walk away. Refreshing its queue position keeps the original home. |
| Cube Bird · Flocking | Nearby moving creatures steer you toward their group and heading within 15 m. | Spawn several birds, then add Buoyancy. |
| Tentacle · Anchoring | A visible spring tether reaches for terrain ahead or overhead, then below. It stretches for 2.3 s and releases for 0.65 s. | Jump across a gap near a wall and feel the sideways pull. |
| Fire Flower · Expansion | Nearby creature Heat grows the physical player up to 1.65×. The effect cools away from heat. Growth checks ground-layer clearance. | Spawn a heat source and watch Size in F8. Clear to shrink immediately. |
| Scavcrow · Return | After 4 m of sideways travel in the air, acceleration curves back toward takeoff. | Add Buoyancy and jump across open space. |
| Bellows · Respiration | Each four-second cycle draws loose bodies inward for 2.8 s, then blows forward for 0.45 s and pushes you back. | Look down during the exhale with Buoyancy active. |

**Prototype limits.** Surface Gravity changes the force and steering frame. The physical capsule stays
upright, and surface contact replaces automatic hand climbing while active. Expansion approximates heat
absorption from nearby sources without consuming their heat. The skin and camera height respond to growth,
but the procedural limbs retain their normal proportions. Anchoring uses one spring line. The pull and
breath use physics forces, so kinematic creatures and scripted motors can resist them. Original mounted
movement takes priority. Decorative lights are sampled at acquisition, with living lights queried during play.

## Queue and feedback

Read swatches **left to right, newest to oldest**. Three distinct properties fit initially. A fourth slides in
at the left and displaces the rightmost. Reducing capacity (1–5) drops the oldest first. At default settings
Shroom → Parachute → Fuzz → Shroom → Crystal leaves **Resonance, Adhesion, Buoyancy**.
With “Move repeated property to newest” on, the same sequence leaves **Resonance, Elasticity, Adhesion**.
An uninterrupted overlap counts once even when a source has multiple colliders. Leave and return to touch again.

| Swatch / source | Rule at default tuning | Useful comparison |
| --- | --- | --- |
| Orange spots · Bounce Shroom or Mushroom Tree | Elasticity launches at 24 m/s immediately if grounded, then on each landing. No extra launch from the spring platform. | Try a flat floor and the sloped exit lip. |
| Mint membrane · Cave Parachute | Buoyancy halves downward acceleration during descent and caps descent at 4 m/s. | Acquire mid-fall to feel the existing eased braking. |
| Pink fibers · Fuzz | Adhesion catches steep walls while airborne, slipping for 1.2 s before release. Leave the wall or land to rearm. | Let go of movement against the cliff. Manual climbing takes priority. |
| Dark bands · cave pebble clusters | Weight multiplies gravity by 1.8 on the way up and down. | A bounce peaks lower. Buoyancy caps at 7.2 m/s and grip lasts about 0.67 s. |
| Cyan veins · glowing or sky crystals | Resonance sends a glass impact and expanding light wave across terrain on landing. Up to 18 m over 1.2 s. | Compare a fast impact with a drifting one. The sound, wave radius and brightness scale with descent speed. |

The first merge attempts a five-second camera arc. Bubbles swell along a rising band of new skin, then the
camera holds on the result before returning. The shot hides the Player root's debug mesh and restores its
previous visibility on exit. Its physical capsule stays active. A blocked shot returns to first person. Skin patterns, screen
edges and swatches have independent switches. The patterns represent the source materials procedurally. The
camera uses a temporary head with the existing first-person anatomy. The glass transient is generated locally.
The latest impact replaces the previous terrain wave. Only surfaces using `TerrainLinesLit` receive that wave.

## Ownership and extension points

- [PlayerMergeController](PlayerMergeController.cs) installs on scene load. `MergeSettings` holds the initial
  values. `Order` is newest first. Use `Grant`, `Remove`, `Clear`, `SetCapacity`, `SetMerging` and `SetPickup`
  to change state. The controller owns contact debouncing, the queue and movement effects. It keeps no inventory
  reference to the source creature. Granting a property must never call carry, capture or destruction code.
- [MergeDecor](MergeDecor.cs) gives the Hollow's Exit Sky Crystals and Exit Glow Decor meshes nonblocking
  local bounds triggers. The three floor probes at (x,z) = (9,−3), (26,2), (−33,−98) place dark clusters at runtime.
  `Resources/MergePebbles.prefab` is a copy of `Decor_CavePebbles_0` referencing its original mesh and
  `MAT_Decor_InnerShell`. Recheck these probes if terrain changes. The boxes approximate irregular surfaces.
- [MergeMotion](MergeMotion.cs) owns the extra steering, gravity frame, environmental queries, tether and
  size. `Acquired` starts per-property state only on a new grant. `Lost` must undo durable changes on every
  eviction or clear. `Suspend` releases surface and tether motion while another system owns the player.
  Check `Steer` before changing controller braking. It runs inside the existing movement pass.
- `Resources/MergeSources.asset` references the ten creature prefabs in enum order starting at Frictionless,
  plus a separate heater. Keep it aligned with the F8 spawn labels. The first four already live in the
  Hollow. This catalog and its spawn positions are specific to this test scene.
- [Movement](../Movement/README.md) owns the Rigidbody and ordinary traversal. `PlayerInfluences` combines
  modifiers each physics step. `Gravity` affects both directions, `FallSpeed` only descent, and `LimitFall`
  applies the lowest cap. Bounce uses `AddMovementImpulse`. Resolve the impact before relaunch. Slopes can
  stop the player just above contact, so the controller also checks support when gravity is disabled.
  Respect climbing, capture, restricted movement and external motion ownership.
- `PlayerCreatureCarrier` reports successful world grabs. `BodyMounts` explicitly marks slot retrieval and
  releases worn creatures through its normal restoration path. The carrier gate also drives prompts and hints.
  Keep inventory slots independent of the queue, including when adding new pickup paths.
- [MergeView](MergeView.cs) owns the temporary camera, skin replacement/restoration, audio and shader globals.
  [MergeOverlay](MergeOverlay.cs) draws swatches and peripheral textures. [MergeDebugMenu](MergeDebugMenu.cs)
  uses the F8 input and cursor ownership of `WorldDebugMenu`. The menu is optional for normal play.

**Adding a source:** Map its creature type in `Source`, or attach a decor sensor to the intended mesh at
runtime. Reuse a property for sources that should occupy the same slot. The creature path uses physical colliders,
excluding worn, carried and captured creatures. Do not treat perception triggers as touch.

**Adding a property:** Append to `MergeProperty`, extend the debug pages and prefab catalog, then add a palette,
swatch texture, edge effect and skin layer. Implement passive modifiers in `AddInfluence` and discrete reactions
in the appropriate contact or landing path. Define how the property interacts with a worn equivalent. Test removal
in midair as well as acquisition. There are fifteen properties and at most five simultaneous slots.
The tint array in the skin shader and F8 capacity control both assume five simultaneous slots.

## Verification checklist

1. Start fresh. Check F8 pause, cursor recovery and empty swatches. Touch a creature, watch the camera return,
   and verify the same source survives. Repeat in a cramped tunnel and check that hands return to normal on Clear.
2. Run both queue sequences above. Hold contact, reduce capacity, grant a fourth while airborne, then remove
   Elasticity. Verify the current trajectory continues and the next landing stays grounded.
3. Try each property alone, all pairs, then Elasticity + Buoyancy + Resonance. Listen for one impact per landing.
   Compare a plain bounce with a weighted one. Check wall release, climbing and the descent cap shown in F8.
4. In the [Hollow](../TutorialCave/README.md), launch west from D5 around (−13, 3.73, −97) toward D6 with
   Elasticity and Buoyancy. A 6 m/s horizontal launch crosses the gap, collects Resonance near the lip and
   bounces again. Test ordinary steering too. The old pickup puzzles may have different solutions.
5. In hybrid mode fill four inventory slots, switch slots and drop. Verify the queue stays independent.
   Disable pickup with the inventory full, confirm all creatures are free and check nearby interactions.
   Turn off merging and confirm a normal mushroom still launches the player.
6. Exit Play and run `Scene_Tutorial` or `Scene_World`. Check ordinary pickup, default gravity and absence of
   the experiment HUD. Check the console for exceptions and shader errors.

**Play checks on 2026-12-14.** All ten additional species granted the mapped property by physical contact.
All 105 distinct pairs were granted and checked for queue order and valid gravity. This is a state check,
not a traversal test for each pair. Separate runtime probes covered wall and ceiling support, heat growth,
return flight, pulling a moth into contact, flock movement, recoil, clearing a live tether and the D5 crossing.
Manual testing is still needed for comfort, readability and the difficulty of controlling combinations.

## If merging becomes the default

Keep the experiment switch until the hybrid comparison is settled. The current bootstrap assumes a single local
player present at scene load. Before broadening it:

1. Move the mode and tuning into shared game configuration. Choose which scenes and spawn paths opt in, including
   respawns and additive loads. Keep F8 debug-only. Decouple its scene gate from gameplay activation.
2. Replace the Hollow group names and fixed probes with explicit source metadata on authored decorations or
   generated instances. Register and release sensors with streaming. Confirm that dense decoration leaves enough
   space to avoid unwanted merges. Avoid enabling every object sharing a shader.
3. Decide whether the queue persists through rest, death, travel and save/load. Today it belongs to the live
   player. If persisted, store stable property identifiers in newest-first order and restore without triggering
   the first-contact camera or pickup effects.
4. Review creatures that rely on being carried, the Thief Swift, worn effects, journal discovery, inventory hints,
   rest and scripted camera sequences. Check the full route with both control schemes before retiring any legacy
   path. Update the [design guide](../../../Docs/DESIGN_GUIDE.md) once the interaction rules are confirmed.
5. Validate visual readability, repeated bounce comfort, lighting and impact loudness in a player build. The
   prototype uses a single global terrain pulse and one local camera. Multiple players would need separate
   ownership of those effects.

