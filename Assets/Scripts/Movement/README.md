# Player: Movement, Camera, Climbing, Carry

In [the contact experiment](../Merging/README.md), F8 controls whether the carrier and inventory accept input.
The merge controller supplies a separate gravity multiplier for both ascent and descent. A merged parachute
replaces the equivalent worn fall modifier while Buoyancy is active. Other scenes start with gravity scale 1
and normal pickup. See the experiment guide for ownership, release behavior and verification.
In the experiment, `MergeMotion` can replace steering for ice, external pulls or wall travel.
Surface Gravity takes over automatic hand climbing and uses Space to jump away from a wall or ceiling.
Expansion scales the player, support ray and crouch/slide heights together. The view stays upright.

Everything the player does with their body. All scripts sit on the **Player** object (the one with the
Rigidbody), except `InteractionPromptHUD` (in `Scripts/UI`), which can live anywhere once per scene.

For the exact hierarchy and reference wiring, see [QUICK_SETUP.md](QUICK_SETUP.md).

## Components

| Script | Job |
| --- | --- |
| `SmoothFirstPersonController` | Walk, sprint, jump, crouch, slide, mouse look. Owns the camera. |
| `AdvancedFirstPersonTraversal` | Optional wall run, simple wall climb, ledge grab. |
| `HandClimber` | Hand-over-hand climbing on any steep surface, including pull-up over the top. |
| `FirstPersonBody` | Procedural arms, hands and legs (primitives + two-bone IK). |
| `CameraWallGuard` | Keeps the camera out of walls and ceilings. |
| `PlayerCreatureCarrier` | Picks up and carries a `Creature`. |
| `PlayerCreatureInteractor` | Left-click interaction with a `Creature`. Raises the static `Interacted` event when a click reaches something (used by control hints). |
| `BodyMounts` | Four-slot hotbar: the selected slot is the hand; mouse wheel cycles, 1–4 select directly (5 for the optional tool). The others hang on the body. Dots drawn by `UI/CreatureHotbarHUD`. |
| `UI/InteractionPromptHUD` | Mouse icon under the crosshair (left/right button lit when usable); text hints optional. |

## How they connect

```text
SmoothFirstPersonController  <- state flags set by ->  AdvancedFirstPersonTraversal, HandClimber
        |                                              (SetClimbing / SetRestricted / SetFreeze)
        v
FirstPersonBody  reads controller (walk), carrier (held creature), HandClimber (hand/foot grips)
        |
        v
Audio/Footsteps  reads FirstPersonBody.WalkPhase

InteractionPromptHUD  reads carrier, interactor, traversal, HandClimber to pick one hint
```

- Most references are found automatically (`FindFirstObjectByType`) when left empty.
- `MeditationController` pauses all of these while the player meditates.

## SmoothFirstPersonController

A port of the FullMovement asset (PlayerMovementAdvanced + PlayerCam + MoveCamera + Sliding) to the new
Input System.

- **Feature toggles:** Allow Crouch, Allow Double Jump, Allow Ungrounded Jump, Allow Sliding,
  Enable Camera Fov And Tilt.
- **Speed:** `walkSpeed` 7, `sprintSpeed` 10, `moveSpeedScale` 0.75 scales walk/sprint/crouch/air together.
- **Ground check:** the FullMovement tutorial's single ray: from the middle of the body straight down,
  `playerHeight * 0.5 + 0.2` long, against `whatIsGround` (plus, with Ground On Any Layer, any other solid layer
  flat enough to stand on). Keep the Player layer out of it. Starting in the middle of the body means it never starts
  inside the floor, so slopes up to `maxSlopeAngle`, crouching and sliding all count as grounded. The same ray finds
  ride surfaces and the slope normal (`OnSlope`). It replaced a thin BoxCast from the feet (2026-11), which started
  under the floor while crouched or sliding (no jumping out of a slide) and misread ramps. Skate shoes and the
  chainsaw keep their own sphere probes.
- **Slopes:** `maxSlopeAngle` 40. Steeper ground is not walkable (and becomes climbable, see below).
- **Camera:** raw mouse delta, `sensitivity` 0.12. Look limits: down 60, up 85, down 25 while climbing.
- **References (required):** Orientation, CameraPos, CameraHolder, Player Camera.
- **Public API used by others:** `Grounded`, `Climbing`, `SetClimbing`, `SetRestricted`, `SetFreeze`,
  `Orientation`.
- **External gravity hook:** `ExternalMotion` (a `Func<Rigidbody, bool>`). While set, the controller calls it each
  physics step instead of walking, its extra fall gravity and the walking speed limit (return false to walk that
  step). Not called while climbing, restricted (Rewind Coil) or kinematic. Used by `World/GravityWell` for swimming in
  the gravity water over the crack, by `FishShoal`, and by the Cave Parachute's carried dash. The hook has one owner
  at a time: claim it with `TryClaimExternalMotion(step)` (false if something else holds it), and give it back with
  `ReleaseExternalMotion(step)`, which only clears it if that owner still holds it. New users should go through these
  two methods instead of assigning the property directly.

Controls: **WASD** move, **Shift** sprint, **Space** jump, **Ctrl** crouch / slide (if enabled).

## AdvancedFirstPersonTraversal (optional)

FullMovement's WallRunningAdvanced + Climbing + LedgeGrabbing merged into one component.
Each part has its own toggle: Allow Wall Running, Allow Wall Climbing, Allow Ledge Grabbing.

- `minWallSteepness` tells walls from floors when both share one layer (the generated terrain does).
- Wall run: hold **W** beside a wall in the air, **Shift/Ctrl** run up/down, **Space** wall jump.
- Ledge: **Space** jumps off, **WASD** lets go.

## HandClimber

Physical-feeling climbing. Each hand grabs a real point on the surface; the body is pulled to hang below
the hands, feet step on real footholds. Blocked hands reach around bumps and overhangs. At the top both
hands plant on the edge and the player is pulled over.

- **Starts** when facing a surface steeper than `minWallSteepness` (55) on `climbLayers` (Ground + layer 8)
  and pressing **W**. From the ground it only starts on walls taller than a step.
- **Ends** on a ledge flatter than `maxStandSlope` (36, keep it below the controller's Max Slope Angle),
  when the hands lose the wall, or on **Space** (push off).
- Tuning groups: Detection, Body (`wallOffset`, `pullSpeed`), Reaching (`reachLength`, `reachTime`,
  `climbSpeed`), Over The Top (`pullUpTime`), Feel (camera lag, tilt, look-at-hands).
- `lastEvent` (read-only) shows why the climb last changed. `drawDebug` draws the stand-spot search.
- Exposes hand/foot grips and a climb frame (`GetHand`, `GetFoot`, `GetClimbFrame`) for `FirstPersonBody`.
- Grips on anything under a `MovingGripSurface` (the Ore Colossus) are kept in the collider's own space and
  move with it. Standing on an `IRideSurface` (a compost back, `PoseRideSurface` on the colossus body) carries
  the player along.

Controls while climbing: **W/S** up/down, **A/D** sideways, **Shift** faster, **Space** push off.

`Dev/ClimbTestDriver` can climb cliffs and the Hanging Spire automatically (editor started with `-climbTest`).

## FirstPersonBody

Builds arms (with fingers) and legs from primitives at runtime and poses them with analytic two-bone IK.

- Arms hang from the camera; while climbing they switch to the body frame from `HandClimber`.
- Hands: idle sway, right hand holds a carried creature, quick reach on interact, finger-by-finger grips.
- Legs hang from the body and walk with a stride cycle. `WalkPhase` is public; footsteps read it.
- Settings: limb/joint materials, thicknesses, `showLegs`, arm and leg lengths, `handFollow`.

## CameraWallGuard

Each frame, sphere-casts from a safe point inside the capsule to the camera and pulls the camera in front
of any hit, then eases back out (`releaseSpeed`). Also sets a short near clip (0.05).
Creatures, carried things and loose bodies are ignored. Added by
**Tools > Capstone > Apply World Look And Camera Guard To Open Scene**.

## Creature controls: left and right mouse only

Every creature action is on the two mouse buttons. There are no written hints: a small mouse icon under the
crosshair lights its left or right button when that button does something right now (and brightens while held).
`InteractionPromptHUD` still works out the old hints and reads which buttons they mention; tick **Show Text**
on it to see the words again (for debugging).

| Situation | Left button | Right button |
|---|---|---|
| Looking at a creature | use it / hold to pet (drag a tentacle creature) | pick it up |
| Holding a creature | its own use (bubble flower shoots, squirrel...) | tap: put down, hold and release: throw (`chargedThrow`) |
| Tentacle creature on the back | click: shoot an arm (hold to see the aim); with an arm stuck, hold longer than 0.35 s: reel in on the newest arm | put down (it hangs or waits on its stuck arms) |
| Tentacle, both buttons together | | every stuck arm lets go |
| Next to a bone child / the mother | climb on | |
| Pulling onto a bone creature | | cancel |
| Riding | aim / release to transfer (with a tentacle) | get off |
| By a rest spot, hands empty | | sit down / stand up (C also works) |

The mouse wheel switches the hand between four slots; **1–4** select a specific slot and **5** selects the optional tool (see `BodyMounts` below).

Movement keys (WASD, Space, Shift, Ctrl) are unchanged, including steering a ridden bone creature and the
tentacle climb assist (Space / Ctrl). The tentacle's R key is gone (reeling is a long left press, `TentacleTether.reelHoldTime`), C and R no
longer cancel boarding. Not creature controls, so unchanged: M meditate, E in the reflection space, F6/F7 rest
spot recording. A tentacle shot that cannot stick flashes the crosshair red (its text is off: `showProblemText`).

### Grip points (`HoldGrip`, `HoldGripTable`)

Everything held in the hand has a grip point (where the hand closes on it) and a rotation in the hand:

- **One thing:** add a `HoldGrip` to it (prefab or scene object): `gripPoint` (its local space) or a child
  `gripTransform`, `heldEuler` (rotation relative to the view; 0,0,0 = upright, facing forward), `followPitch` (on for
  tools: tilts with the view; off for creatures: stays upright), `handNudge` (moves the hand point, view space).
- **A whole type:** `Assets/Resources/HoldGrips.asset` lists every carryable creature type with `gripInBounds` (-1..1 in its
  visible box: 0,0,0 = middle, 0,-1,0 = bottom, 0,1,0 = top), `heldEuler`, `followPitch`, `handNudge`. Subclasses use their
  base class's entry. Defaults: flowers by the stem bottom, low in the right corner; small things (eggs, seeds, droplets,
  honey, fire) on the palm; Glims hang below the hand from the top of the bulb; animals by the middle, upright.
- **Neither:** the old automatic hold (by the visual middle, pushed out by size); tentacle creatures always go on the back.
  What counts as the creature's shape for this is `Creature.TryGetHoldBounds` (default: everything it draws). The Cave
  Parachute, which has no entry in the table, overrides it to its bell so its long arms do not move the hold.

The carrier puts the grip point on the hand (`handRest` + `handNudge`, pushed out a little for big things), turns the thing
to its hand rotation (eased in while it is brought to the hand) and still pulls it back from walls.
The component wins over the table, so a value can be tried live on one object in Play and then copied into the table.

The right hand reaches for that grip point (`PlayerCreatureCarrier.HeldHandPoint`; the visible middle without a grip), not
for the creature's pivot, as far as the arm goes (0.67 m from the shoulder). Anything wider than about 0.8 m is pushed
further out than that so it does not cover the crosshair, so the hand stops short of it: by 0.6 to 1.5 m for the Asura,
weapons, Chameleon, Fire Snail, Squirrel, Mushroom Tree and others (measured 2026-12-12).

**Checking every hold:** `HeldCreatureCapture` (Editor, no menu). With the Editor open and no unsaved scene, write
`Temp/HeldCapture.request` (any text, or `only: BounceShroom, Squirrel` to take just those prefabs); it builds an unsaved
test scene (floor, light, the player prefab), enters Play, picks up every creature prefab under `Assets/Prefabs` in turn and
writes one picture each, contact sheets and `report.txt` to `ArtCaptures/HeldCreatures` (hand-to-grip distance, why a pickup
was refused), then reopens the scene that was open. `Temp/HeldCapture.abort` stops a run. The Game view must keep focus
(the carrier lets go without it; the run waits), and no script may change while it runs. Last run: 46 of 60 prefabs held,
no errors; 14 cannot be carried as they spawn (10 never, 3 too big, the Trapping Bubble pops).

### Conductor baton (`ConductorBaton` + `BatonItem`, dark caves)

Off by default now: `CreatureSong` (World README) replaced it. Set `DarkTunnels.UseBaton` to bring it back. While the player is facing a creature to play to it, `CreatureSong.ConsumesMouse` keeps the carrier and interactor off the mouse.

A hand-held thing: `BatonItem` is a non-living `Creature` (like `CaveHarvestItem`), so the baton is carried in the hand,
put down / thrown with RMB, picked up with RMB and put away on a body slot with the mouse wheel like any creature.
It lives in an extra **tool slot** of the hotbar (`BodyMounts.SetTool`): a diamond a little apart to the right of the four
dots, reached with the mouse wheel like the others. Selecting it puts the hand's creature away on its body part and brings
the baton out; leaving it hides the baton. It can never be put down or thrown (RMB never drops a tool). If anything takes it out of the hand while its slot is selected, `BodyMounts` puts it straight back. It is self-lit and unfogged so it stays visible in the dark.
For now the player has it from the start, tool slot selected (`DarkTunnels.startWithBaton`); with that off it is found in
the fist of the skeleton in the deepest chamber, which opens only while a Glim is within 3.6 m (walk up to the open hand).
It is held by its handle through a `HoldGrip` set in `ConductorBaton.Build` (`heldEuler` 74, 10, 0; `handNudge`).
While it is the thing in the hand (glow creatures within 45 m hear it):

| Input | Does |
| --- | --- |
| RMB | next note (E, G, B, D); the tip takes the note's colour (E violet, G gold, B teal, D rose) and the creatures of that note glow a little brighter; the baton is never put down |
| hold LMB | play the note (it sounds on every beat, Wwise `Play_Crate_<note>`): every creature of that note moves towards the rock under the crosshair, each its own way; every other creature clashes with it and is muted while it sounds (silent, dim, still, unheard); release to stop |

Changing note pops a small glowing note off the tip (`BatonNotePop`, as many heads as the note's mesa crystals). The hand and arm take part, a little behind the baton (`PlayerCreatureCarrier.HeldViewOffset`): lifted while playing, bobbing on the beat, following the aim, a flick on a note change.
A thin vibrating thread runs from the tip to the crosshair point while playing. In the hand the baton is drawn in the visible right hand (`FirstPersonBody.HandAnchor`) right after the arm is posed (`FirstPersonBody.LimbsPosed`), so looking up or down never separates them.

### Mouse lock after leaving the window (`UI/CursorRelock`)

Boots itself in every scene. While the first-person player is walking (its controller enabled), the game wants the
mouse locked: on regaining window focus, and on any click into the game while the mouse is loose (alt-tab, Escape in
the editor), it locks and hides it again (letting go first, so the editor really takes it back). The reflection space
turns the walking controller off and the main menu has no player, so their free mouse is left alone; showcase scenes
with their own mouse menus are skipped. It looks the player and showcases up only after a scene loads or while the player is
missing (at most once a second), since each lookup searches the whole scene.

## Carry and interaction

**PlayerCreatureCarrier**

- Click **RMB** to pick up. Tap **RMB** while carrying to put down; hold and release to throw (`chargedThrow`,
  on by default; a tentacle creature is never thrown, right click only puts it down).
- `throwHoldThreshold` (0.2 s) distinguishes a tap from a throw. `fullThrowHoldTime` (1.2 s total)
  reaches maximum strength; longer holds stay capped. The pickup click never arms a throw.
- Finds a `Creature` by a ray from the camera within `pickupRange` (5 m). Creatures larger than
  `maxCarrySize` (2.2 m) can't be picked up.
- The creature keeps simulating while held, with its body locked to the carry point. Big creatures are kept below and right of the
  crosshair so they don't block the view.
- Exposes `PlayerBody` and `PlayerController` so a held creature can move the player
  (the `TentacleCreature` climb assist uses this).
- `Creature.TryHandleCarriedRightMouse` can consume RMB for a species-specific ability; the tentacle
  uses this while riding. `Creature.PrepareForThrow` clears species-specific attachments before flight.

**BodyMounts** (four-slot hotbar, no text)

Four slots; the selected slot is the hand.
- **Right click** picks up as before: the creature goes into the selected slot. Putting down or throwing empties it.
- **Mouse wheel** selects another slot (one notch, `wheelThreshold` with `stepPause` between steps; down moves right, `downMovesRight`). What the hand
  holds is put away on that slot's body part (left hip, chest, back, right hip, `mounts`), and the creature of the
  new slot comes into the hand. Ignored while left click is held (dragging uses the wheel). A tentacle creature on
  the back is never put away, so the selection stays while it is held.
- **`UI/CreatureHotbarHUD`** (added by BodyMounts) draws four dots along the bottom of the screen: a hollow white
  ring = empty, a solid black dot with a white rim = holding. A small arrow above slides to the selected one.
- **1–4** (top row or numpad) select a creature slot directly; **5** selects the optional tool slot and does nothing
  when there is no tool. These defaults live in `BodyMounts`, so every scene using this inventory gets them.
  Number keys use the same carry/stow and tentacle restrictions as scrolling, ignore wheel cooldown, and do not
  switch while left click is held, during blocked interactions/cutscenes/meditation, or while typing in the journal.
- **Special body parts** (`specialMounts`). There are two defaults:
  - **Feet**: under the soles, measured from the bottom of the player's body with `fromFeet`, always facing forward
    with `faceForward`.
  - **Head** (since 2026-12-07): a fixed spot 0.62 m above and 0.18 m in front of the eye, fitted to 0.16 m. It turns
    with the body's yaw only, not the view. Looking ahead it is out of view; the player looks up (about 60 degrees) to
    see it. It is never hidden for blocking the view (`alwaysVisible`).
    - The first Head (2026-12-06) was `viewLocked` at the top edge of the view. The owner found it too close and moving
      with the view. A Head saved with those old values gets the new default at Awake.
    - `viewLocked` (placed in the view's frame, pitch included) still exists, but no default part uses it.

  A saved list that lacks a default part (saved before that part existed) gets it at Awake, by name. A creature whose `Creature.SpecialMount`
  names one goes there when put away instead of its slot's usual part; it keeps its slot and dot. Only one creature
  per special part: another copy goes to its slot's usual part and moves over when the special part is free.
  `MountNameOf(slot)` reports which part a slot's creature is on. Used by the Skate Gecko (worn on the feet = skating) and the Cave Parachute (worn on the head, where its
  canopy is seen).

  `TakeAway(slot)` (2026-12-06) removes a creature slot's creature from the player. Taken from the hand, it is dropped.
  Taken from the body, it comes back to full size with its carry ended. It never touches the tool slot. Used by the
  Thief Swift.

Number shortcuts checked in Play mode (2026-12-03): 28 assertions covered top-row/numpad 1–4, ignoring 5 without a
tool, equipping/retrieving the optional tool with 5, and putting it away by selecting a creature slot. Compilation passed.

Creatures put away (`StowedCreature`) keep living on their body part: they stay in their simulation, owned by the
carrier like a held creature (so their own movement stops), solid colliders off, triggers (a fire's heat range) on.
Heat flows between neighbouring parts (`neighbourDistance`, `heatShare`, at most `maxHeatFlow` per second;
`HeatFlow.Share`). They ride the body with a delayed swing and a little inertia and tuck back while climbing.
Something that dies or is taken by something else falls off. The fishing pole sleeps while put away; tentacle
creatures are never put away. In Scene_Daniel and Scene_World BodyMounts is on the Player.
The earlier Tab view of the player's own body is kept in `Backups/Inventory_v2_TabView/` (outside Assets).

### Worn creatures and influence

Words: a creature on a body part is **worn**. What it does to the player is its **influence**. A creature in the
hand is held, not worn, and has no influence. The hand is how you use it, and the body is how you feel it.

- **Worn** means it is in a `BodyMounts` body slot, alive, still the player's, and has finished its flight onto the
  part (`StowedCreature.Arrived`, about 0.4 s). The hand, the tool slot (baton) and the pack beast's fur are not
  worn. `BodyMounts` keeps `Creature.IsWorn` / `WornBy` up to date and calls `OnWornStarted` / `OnWornEnded`.
  Taking it into the hand, throwing it, losing it to a predator or its death ends it.
- **Influence** (`Movement/PlayerInfluence.cs`) is a `PlayerInfluence` struct of multipliers (1 = no change):
  `MoveSpeed` (walk, sprint, crouch, air), `FallSpeed` (pull while falling) and `Jump`. One field is a limit
  rather than a multiplier: `MaxFallSpeed` (m/s, default infinity). Sources lower it with `LimitFall(speed)`, and the
  lowest limit wins.
  - Normal falls have no top speed: air drag is 0, so a fall keeps speeding up until landing. Only an influence
    (a worn Cave Parachute) sets a top speed. A faster fall is slowed to it at `fallBrake` (60 m/s per second), like a
    canopy opening, and then held there exactly.
  - Each physics step `PlayerInfluences` builds it from scratch: it asks every worn creature
    (`Creature.AddWornInfluence`), then every `IPlayerInfluenceSource` component on the player (timed effects such
    as `JumpBoostEffect` from Mushroom Essence). Nothing registers or unregisters, so no effect can get stuck.
  - The controller reads `Influence` in three places only: `StateHandler` (move speed), `ExtraGravity` (fall) and
    `Jump`. Nothing else writes speed or jump values to the controller.
  - `JumpMultiplier` is now read-only and reports the current jump influence.
- **One effect per kind.** Sources with the same kind apply once: by default a creature's kind is its species, so two
  worn Cave Parachutes still halve the fall once. A creature that should stack returns `this` from
  `WornInfluenceKind`. Different kinds multiply. Totals are clamped (`FallSpeed` 0.05–4, others 0–5).
- **Adding one:** override `AddWornInfluence` and scale a field. For a stat that does not exist yet, add a field to
  `PlayerInfluence` (default 1 in `None`) and read it once in the controller.
- **Current influences:** Cave Parachute worn: the fall speeds up half as fast (`FallSpeed` ×0.5) and tops out at
  6 m/s (`MaxFallSpeed`). Mushroom
  Essence eaten makes jumps stronger (`Jump`) for a while.
- **Worn effects that are not influence:** a Skate Gecko worn (on the Feet) turns on `PlayerSkateShoes` from
  `OnWornStarted` / `OnWornEnded` (`WearGecko` / `TakeOffGecko`), because skating is a whole movement mode, not a
  multiplier. Skating stays on while any gecko is worn. See [SkateGeckoREADME.md](../Creatures/SkateGeckoREADME.md).
- Scenes without `BodyMounts` (Scene_Yoyo) have no worn creatures. The collector looks for one about once a second.
- Checked by **Tools > Creatures > Cave Parachute > Validate (Play Mode)**. It checks held vs worn fall, that two
  worn count once, taking one back into the hand, and a worn one destroyed. In Scene_Yoyo it adds a temporary BodyMounts.

**CreatureThrower**

RMB charge scales launch speed from `minimumThrowSpeed` (4 m/s) to `throwSpeed` (13 m/s).
`Throw(float charge01)` accepts clamped normalized charge; `Throw()` remains a maximum-strength launch.
Usable creatures retain LMB abilities. Throwing the tentacle retracts anchors; tapping still places its bridge.
`debugShowThrowTrajectory` is off by default and skips preview creation and calculation until enabled.
A flight step whose sweep starts already touching something hits where the step starts (2026-12-06). Before, Unity's
zero-distance hit point (0,0,0) landed such throws at the world origin (seen in Tutorial Hollow playtest 2).
The HUD shows charge percentage through `IsChargingThrow` and `ThrowCharge01` on the carrier.

**PlayerCreatureInteractor**

Left click raycasts from screen centre (`interactionRange` 5 m) and calls `Creature.ReceiveInteraction`.
**What you point at beats what you hold:** with something in the hand, a left press on another creature in reach goes
to that creature, not to the held item's own use. `PlayerCreatureInteractor.LeftClickGoesToAimed` is true for that
whole press; held items that read the left button themselves (Bellows, Boomerang, Geothermal Vent, Conductor Baton)
ignore it, petting still reaches the creature, and the prompt shows the pointed-at creature first. With nothing
pointed at, the held item's use works as before.

**InteractionPromptHUD** (`Scripts/UI`)

Builds its own overlay canvas. Shows one prompt, in this priority order: carried creature (plus its
`CarriedPrompt`), hand climbing, ledge / wall run / climb jump, creature in view (carry and/or its
`InteractionPrompt`), then "can climb" / "can wall run". All hint text is editable in the inspector.

## Continuous jump for testing (F10, `Dev/DevContinuousJump`)

Editor and development builds only (nothing in release builds). F10 turns it on or off: the player can jump again in mid-air any number of times, to fly round the map while testing. A small gold dot in the top-left corner shows it is on. It sets `SmoothFirstPersonController.DevContinuousJump` (one extra condition in the jump check). F7 (rest spot view) and F5 (graphics presets) were already taken. Added 2026-11-29.

## Fast walk for testing (F11, `Dev/DevSpeedBoost`)

Editor and development builds only (nothing in release builds). F11 turns it on or off: walking, sprinting, crouching and air speed are three times normal (`DevSpeedBoost.Boost`), to cross the map quickly. A small blue dot next to the F10 dot shows it is on. It sets `SmoothFirstPersonController.DevSpeed`, which multiplies `moveSpeedScale` in `StateHandler`. F5, F7 and F10 were already taken. Added 2026-11-30.

## Swimming (World/Water)

In gravity water blobs and lakes the controller's walking is replaced through `ExternalMotion`: W/S/A/D swim along the view, Space swims "up" (against the water's gravity), Left Ctrl dives (added 2026-11-30). See World/README, "Water as an environment element".


**Creatures that measure their own body:** a creature whose renderers measure bigger than what is seen overrides
`Creature.TryGetHoldBounds` and sets `HoldBoundsAreOwn`; the grip point, the push away from the hand and the carry
size limit then use that box. `FuzzCreature` (fur mesh bounds padded to four times its radius) and `FlashBloom`
(measured 2.2 m across for a 0.8 m body) do this; before, both hung 0.8 to 1.4 m beyond the hand. Captured
2026-12-12 in the test scene: the hand is under both, 0.42 m (Fuzz) and 0.30 m (Flash Bloom) from the grip point.

**Capture in batch mode** (Editor closed, Unity Hub running): put the request in `Logs/HeldCapture.request` (Unity
empties `Temp` at start) and run `-batchmode -executeMethod HeldCreatureCapture.Batch`. A request line
`grip: FuzzCreature; 0 -0.7 0; 0.12 -0.1 0.12; 0 0 0` first sets that type's entry in `HoldGrips.asset`
(grip in bounds; hand nudge; held rotation). A partial run names its pictures from 000.
