# Cave Parachute

`CaveParachute.cs` — a pale, see-through jelly: a narrow, tall mantle with two orange eyes on top, and long ragged
arms and thin filaments trailing below. It is always drawn upright; the eyes slowly turn the way it drifts.
Everything (mantle, eyes, arms, light) is built in code at Play.

## Behaviour

- **Drifting (boids).** Cave Parachutes float in loose schools: separation, alignment and cohesion with others within
  `neighbourRadius` (6 m), plus a slow wander and steering away from rock ahead. Horizontal drift is slow
  (`maxHorizontalSpeed` 0.35 m/s). Vertical movement is quicker: every 1.6–2.8 s the bell squeezes and kicks it up
  (`pulseKick` 1 m/s) when it is below its target height. Between pulses it sinks slowly (`sinkSpeed` 0.25 m/s).
  The target height wanders inside `hoverHeight` (1.6–4.5 m above the floor), and it stays clear of ceilings.
  No gravity is used while it is alive.
- **Home leash (2026-12-07, `homeRadius`, default 0 = off).** A free jelly further than this (level distance) from
  where it started steers back, gently at first and harder further out. The leash is dropped for good once the player
  has carried it.
  - The Tutorial Hollow's placed jellies use it (nook 2.5 m, floor 6 m, route 2 m, grove 2.5 m). Without it, the nook
    jellies drifted into the branch tunnel within minutes.
- **Ledge-shy (2026-12-06).** Free jellies stay over the ledge they are on.
  - Ground more than `ledgeDrop` (4 m) below the hover band's top counts as a drop.
  - With a drop 1.2 m ahead, it turns back.
  - Already over a drop, it keeps the height it had above its last ground and drifts back there, if that is within
    `ledgeReturnRadius` (8 m).
  - A jelly that never had ground below (spawned over a pit) drifts as before.
  - This keeps freed or dropped jellies on islands and ledges (for example a Thief Swift's loot).
  - Checked on D5 of the Tutorial Hollow: pushed toward the lip at 1.2 m/s, it went at most 5.2 m from the centre and
    stayed over the island for 20 s.
- **LMB on it (free) — Startle.** It shoots a short way (about 1.7 m) along the way it is already drifting, or away
  from the poke if it is still (`selfDashSpeed` 4.5 m/s, easing out over `selfDashSeconds` 0.8 s).
- **Carry.** Right mouse picks it up like other creatures. The arms trail from the hand. It is held by its bell
  (`TryGetHoldBounds`): the arms do not count towards the hold. Until 2026-12-10 they did, so the hold point was the
  middle of bell and arms and the bell floated about 1 m above and 2 m out from the hand. Not checked in Play yet.
- **LMB while carried — Parachute dash.** It dashes the player:
  - **Along the way the player is moving, not where they look.** Running forward while looking sideways dashes forward.
    It adds `dashBoost` (11 m/s) on top of the current movement, easing out over `dashSeconds` (0.42 s), so about 5 m.
  - **Standing still** (under `movingThreshold`, 1 m/s): the same dash, towards where the player looks (level).
    With no running speed to add it covers about 2.2 m; a running dash covers about 6 m.
  - **Ground check (one dash per landing).** It uses the player controller's own `Grounded`, no probe of its own.
    On the ground it dashes whenever the cooldown allows. After a dash it cannot dash in the air again until the
    player has touched the ground (also if the jelly was put away or dropped in between).
  - **Height is kept during the dash.** It never pushes the player down, and an upward jump keeps some, softened, lift.
  - **Slopes:** running into a ramp turns the dash upward and keeps most of its speed. Under a roof sloping down,
    it slides down along the roof. A wall met head on blocks it; at a glancing angle it slides along the wall.
  - After the dash, the walking speed limit stays lifted for `carryOnSeconds` (0.25 s), so the momentum bleeds off
    instead of stopping dead. Then normal gravity resumes. Cooldown is `dashCooldown` (0.6 s).
  - It can't be used while climbing, while restricted (Rewind Coil), or while held by a bubble. If something else owns
    the player's motion (swimming in a Gravity Well, a fish shoal), it gives a plain push instead.

- **Worn on the body — parachute.** Put away on a body part (mouse wheel, `BodyMounts`) and not in the hand, it
  works as a parachute (through `AddWornInfluence`):
  - the fall speeds up half as fast (`wornFallSpeed` 0.5)
  - it never goes faster than `wornMaxFallSpeed` (6 m/s). A faster fall is slowed to that, like a canopy opening.

  Without it, falls have no top speed. It starts once it has
  settled on the body part, and stops the moment it comes back into the hand or leaves the body. Two worn jellies
  count once. Rising in a jump is unchanged; only the fall is slowed. See
  [Worn creatures and influence](../Movement/README.md#worn-creatures-and-influence).
- **Worn on the Head** (since 2026-12-06, so the passive effect is visible). Put away, it always goes to the
  `BodyMounts` special part **Head** (`SpecialMount => "Head"`), whichever slot it is in.
  - There it floats small at a fixed spot above the head (since 2026-12-07; not tied to the view). Looking ahead it
    is out of view. The player looks up to see it, and its canopy and light show plainly while it slows a fall.
  - Checked: viewport y 3.4 looking ahead; centred in the view looking up 70 degrees.
  - Its arms are hidden while it is worn (also with the canopy open), so they do not hang across the screen.
  - If another jelly is already on the Head, it uses its slot's usual part until the Head is free.
  - **Only the jelly on the Head is active** (owner, 2026-12-07). A second worn jelly waiting on its slot's usual part
    neither slows the fall nor opens its canopy (`OnHead`, through `BodyMounts.MountNameOf(creature)`). It takes over
    once it moves to the Head. Checked in Scene_Tutorial: two worn, falling, Head canopy 1.0 (5.4x), Belly 0 (1x),
    fall held at 6 m/s.
- **Canopy (the worn feedback).** It opens while the jelly holds the wearer's fall: worn, airborne, and falling faster
  than 2.5 m/s.
  - The bell spreads to about twice its width, flattens and strokes in a steady rhythm.
  - The whole jelly also grows around its own spot (it does not move) up to `wornCanopyGrowth` (5.4x, owner round 5,
    2026-12-07). Looking straight ahead, the open bell's rim then shows as a thin pale band at the top of the view, so
    a worn slow fall is visible without looking up. `CanopyGrowth` reads the current factor.
  - Its light brightens to light the ground below (intensity up to about 1.9, range 8 m).
  - `Canopy` (0..1) reads how open it is.
  - Checked (`TutorialHollowTestDriver.RunRound5()`): looking ahead, the bell's lowest point is at viewport y 2.16
    closed (out of view) and 0.93 open. An earlier try that also grew the arms hung them across the whole view.

## How the dash moves the player

The dash claims the controller's `ExternalMotion` hook through `TryClaimExternalMotion` for its duration and gives it
back with `ReleaseExternalMotion`. Gravity water and the fish shoal use the same claim/release pair, so none of them
can overwrite another. Each physics step it sets the body's velocity, then cancels
that step's gravity. It sweeps a slightly slimmer, raised copy of the player capsule ahead and redirects the
velocity along any surface it is about to hit. Creatures being carried are ignored by the sweep. `Fling` lifts ground drag and the speed limit. The hook
is cleared when the dash ends, or if the jelly is disabled or dies.

## Setup

- **Prefab:** `Assets/Prefabs/Creatures/CaveParachute.prefab`. It has a Rigidbody (no gravity, frozen rotation), a 0.17 m
  sphere collider and `CaveParachute` (polarity None). Its **Model** child (mantle, eyes and pupils, still arms; meshes in
  `Assets/Models/CaveParachute/CaveParachute_Model.asset`, materials in `Assets/Materials/Creatures/CaveParachute/`) shows it
  in Edit mode. At Play the creature animates that model (pulse, fade, eye glow on per-creature material copies) and
  swaps the still arms for live swaying ones. **Tools > Creatures > Cave Parachute > Bake Model Into Prefab** remakes it
  (after changing size or arm counts). Without a Model it builds the same body in code, as before.
- **Scene_Yoyo** has a `Cave Parachute School` (five prefab instances) at (-6, 0.5, -5), a few metres in front of the
  player spawn and about 2.5 m above the floor.
- **Tools > Creatures > Cave Parachute > Add Cave Parachute School To Open Scene** places five prefab instances above
  the Scene view's centre (this edits the open scene; save it to keep them).
- Shader: `Capstone/Cave/Parachute` (`Assets/Shaders/Cave/Resources/CaveParachute.shader`). It is additive and unfogged
  like the other cave glow shaders, so it reads best in dark caves. A dim blue point light (no shadows) goes with each one.
- Food tag Meat, diet None. It dies the normal way and its corpse sinks with ordinary gravity.

## Verification

**Tools > Creatures > Cave Parachute > Validate (Play Mode)** (needs a scene with the player) runs
`Dev/CaveParachuteTestDriver`. It builds a test yard 900 m up, with a floor, roof, ramp, wall and sloping roof, and spawns
a school. Then it checks:

- the drift is slow sideways, quicker vertically, and stays between floor and roof
- the startle dash follows the drift
- the carried dash follows movement rather than view, and holds height on the ground and in the air
- standing still on the ground dashes the full way towards the view
- a second air dash before landing is refused, and landing gives it back
- the dash rises up a ramp and is blocked by a wall
- worn on the body, the fall speeds up half as fast and tops out at 6 m/s, also when already falling fast. Held, the fall is normal and has no top speed. Two worn count once. Taking it
  into the hand or destroying it ends the effect. Scene_Yoyo has no BodyMounts, so the test adds one for the run.

The report goes to the Console and `Temp/CaveParachuteValidation/report.txt`. Everything it builds is destroyed
afterwards. Last run (2026-12-01, Scene_Yoyo, with worn influence): all passed. Drift reached at most 0.45 m/s
sideways and 0.97 m/s vertically. The moving dash went 5.1 m with no height loss. The standing nudge went 0.25 m.
The ramp lifted the player 0.8 m. After 0.1 s of falling: 2.6 m/s worn, 4.7 m/s held (×0.56). After 0.6 s worn it held 6.00 m/s, and a 25 m/s fall slowed to 6.00 m/s within 0.32 s. Held, the fall reached 20 m/s after 0.4 s.

2026-12-06 (ground check, standing dash): checked by hand in Scene_Tutorial Play mode, because the driver cannot
keep the jelly carried there (the scene's carry drops without mouse input, and it snaps back teleports). Results:
standing on the ground 2.2 m towards the view; running 6 m/s while looking 90 degrees left, 6.2 m along the
movement and 0.1 m sideways; jump + dash, then while still airborne the dash is locked, and it is ready again on
landing. The driver's checks were updated for the new rules but not run to a pass.

## Known limits

- Only Scene_Yoyo has them. The dark caves (`World/DarkTunnels`) don't spawn any yet.
- Floor and ceiling probes are plain raycasts against every non-trigger collider. Over a pit with no floor in
  15 m it only holds its height roughly.
- Arms are a visual-only rope simulation (no collision with rock).
- The look was only checked in a bright test scene, not yet in the dark caves it is meant for.
