# Tutorial Hollow: playtest round 3 (Scene_Tutorial, area D)

Written 2026-12-07 in a separate review session. Nothing in the level, code, prefabs or scene was changed.

## Summary

- **Open question answered:** yes. A grove pad plus a worn jelly reaches D5, even from the grove's centre (28 m
  of glide). Unworn, the player falls to the floor. This gives a second route to D5, which suits the goal of several
  solutions (F2).
- **One gate is broken:** the round 4 D4 terrace turns floor -> D4 into two plain jumps (F1). The other gates
  tested (floor -> D4 direct, floor -> G, S3 -> D5) hold against a bare-hand lip pull.
- **Creature placement does not hold:** the nook jellies drift out of the nook into the branch tunnel within
  minutes (F3).
- **Teaching:** the floor PICK UP / USE pair reads well. At D0, all three signs appear at once, and the worn sign
  comes before any pick-up (F4). The theft is clear once done but easy to miss as it happens (F5).

## Findings

### F1. Floor -> D4 no longer needs a pad: the round 4 terrace is a plain-jump stair (bug)

- Evidence (Play, driver `Hop` with real W + Space, no creature):
  - floor (16, -10.9, -79) -> terrace: landed feet -9.2 on the terrace edge at (13.9, -80.1).
  - terrace (12.3, -8.6, -80.3) -> D4: landed feet -6.0 on the rim, then stood on D4 top at (10.0, -5.55, -81.6).
  - The same step from a standing apex next to the wall with W held also ended on D4 top (feet -5.55): the
    bare-hand lip pull (`HandClimber.TryLipPull`, `lipReach` 1.5 m) lifts the player over any rim up to about
    5 m above the take-off feet (2.52 jump + 1 body + 1.5 reach).
  - Heights: floor -10.9/-10.7 at (16, -79)/(15, -80), terrace -8.6…-8.9, D4 rim -5.5. Two steps of 2.2 m and 3.1 m.
- Fix: the terrace was meant as decor. Either lower it so its top is at most 0.5 m above the floor (`d4_terrace`
  y -10.9 -> about -12.4, keeping its size), or move it to D4's far side (west/south-west, away from the floor
  shrooms) and drop it so the terrace -> rim step is at least 5.5 m (terrace top <= -11). Rule of thumb for every
  creature gate here: the rim must be **more than 5.1 m above any standable surface within 1 m of its wall**, not
  just 2.52 m.

### F2. Grove question: yes, a grove pad plus a worn glide reaches D5, with a wide margin (nice-to-have: decide if wanted)

- Evidence (Play, driver `Bounce`, W + Shift held toward D5, jelly worn, thief off):
  - pad at the grove's west edge (17.5, 3.9, -91): apex 10.5 m, landed on D5 at (-4.1, 2.6, -95.3).
  - pad at (19, 4.1, -91.5): landed on D5 at (-3.6, 2.5, -95.5).
  - pad at the grove **centre** (22.5, 4.4, -91): landed on D5 at (-5.2, 2.6, -95.7). That is 28 m of glide.
  - Control, same pad at the west edge, unworn: fell to the floor (feet -10.7 at (3.0, -94.1)).
- So grove -> D5 is a real second route to D5 (pad + worn jelly), skipping D4, the stones and S3's pad. It fits the
  "multiple solutions" goal and is the same tool pair as the final jump, so it is good practice. Nothing to fix,
  unless the owner wants the stones to be the only way. If so, push the grove east by 6 m or lower it 4 m.
- Side effect worth knowing: after a pad, the worn glide covers about 28 m horizontally (apex +14.4 down to +2.6). Any future island within about 25 m of a pad spot and below it is
  reachable with a worn jelly.

### F3. The nook jellies leave the nook and wander up the branch tunnel (bug)

- Evidence (Play, positions read from `Tutorial Hollow Contents`):
  - About 1 minute after Play started, before the player had been near D0, the three nook jellies (placed at
    x 44.2…45.6, z -63…-66) were already on the balcony at (41.8, 10, -60.3), (43.8, 10, -60.5), (42.5, 9.9, -61.4).
  - About 10 minutes later they were at (48, 11, -44), (45, 11, -47), (44, 11, -46): inside the branch tunnel T,
    heading back toward chamber 2. The nook `PICK UP` sign then floats over a lone shroom.
  - The floor school (placed near (12, -9, -65)) had drifted to about (2, -9.5, -57), 12 m west.
  - One D4 "route glow" jelly (placed at (6.5, -2.5, -86.5)) ended at (-18.8, -8, -89.6), off D4 and over the floor.
    I teleported the player across D4 during tests, so a body push may have helped this one; the nook drift had no
    player near it.
- Cause: `CaveParachute.Drift` has no home or leash. Ledge-shy only stops drifting over drops; the balcony and the
  tunnel are continuous floor, so nothing stops them.
- Fix: give free jellies a home anchor (set at spawn, or from the setup tool) and a soft leash: beyond `homeRadius`
  the wander steers back toward home. Suggested radii: nook 2.5 m (home = placed spots), floor school 6 m, route glow
  jellies 2 m. The leash should be dropped once the player has carried the jelly (a released jelly may go anywhere).

### F4. D0 shows all three signs at once; the worn sign comes before any pick-up (should-fix)

- Evidence: screenshot from the tunnel mouth (42, 11, -53), looking 200°: `PICK UP`, the `1 2 3 4 + wheel` sign and
  `1 2 … WORN CREATURES STILL WORK` are all written at the same moment in one view. The two inventory signs share the
  same `1 2 3` glyph row, so they read as one idea repeated. The worn sign is also the only long text in the Hollow.
- The floor `PICK UP` / `USE` pair reads well: clean, left to right, next to a shroom (screenshot from (32, -10, -66)
  looking west).
- Fix:
  - Give the worn sign its own small zone at D0's west lip only, e.g. centre (35.5, 10, -57), size 4 × 6 × 10, so it
    writes when the player walks to the edge (after the nook), not on arrival.
  - Or move it next to the gecko pocket's mouth (around (38, -9, -72), reader yaw 90) where the first worn creature
    with an obvious effect is met.
  - Shorten the text to `WORN` (or glyph only), as the owner dislikes text.

### F5. Thief Swift: the snatch is hard to see at landing distance (should-fix)

- Evidence (Play, thief enabled, shroom in hand, jelly worn, player put at (-3.5, 3.8, -95) on D5, 6.5 m from the
  roost, looking at it):
  - The shroom was taken within about 3 s. In the capture 2 s after landing, the thief is a dot of about 15 px and the
    held shroom covers the right third of the view. No amber warning was visible in that frame.
  - 3 s later the loot reads well: the shroom sits on D5's far edge at (-12, 3.1, -95) with the thief on it, framed by
    the exit tunnel.
- Fix: start the watch phase only once the thief is in view (camera dot > 0.8) and within 5 m, so the warning
  light and the stretched neck are on screen. Optionally raise the warning light range or intensity so it lights the
  ground around the player.

### F6. Stacked pads may make the final jump without a jelly (nice-to-have, not measured)

- The design accepts stacking ("shrooms expand where the hand is, even in mid-air"). Estimate from the measured
  numbers: a second pad at the first apex gives about 18 m of air travel, more than the 14.5 m from D5's lip to D6.
  That would make the last jump "two shrooms" instead of "shroom + jelly", against the owner's round 4 rule.
- Not tested: it needs an expansion timed at the apex, which the remote driver could not do reliably.
- Fix if the owner wants the rule strict: a mid-air expansion only works if the player has been grounded since the
  last pad launch, or a pad expanded in the air gives half launch speed.

### F7. The grove and the BatBug column (nice-to-have)

- The grove is worth visiting now because it is a second route to D5 (F2). With a BatBug ride up the column, a player
  can go floor -> grove -> D5 without touching D4 or the stones.
- BatBug column: at the time of the check there were 10 adults and 4 eggs on the column, several at floor level
  (y -11 to -12), so there is always one in reach from the floor. The habitat top (+5) is just above the shelf (+3.5),
  which is sensible. The ride itself was not tested (the grip needs a held LMB).
- Gap: the grove has 3 shrooms but no jelly. A player who rides up with empty hands can only drop back down. Place
  one Cave Parachute on the grove (e.g. (21, 5.5, -92), with the leash from F3) so the grove becomes a small
  self-contained rehearsal of the final "shroom + jelly" jump, toward D5, in view of the exit.

### F8. From S3, D5 is a blank overhanging wall (nice-to-have)

- Evidence: screenshot from S3 (-6, -1, -86.5) looking toward D5: the island's underside fills the view, its top
  cannot be seen, and nothing hints that it is a destination. The mantle probe also shows the overhang (wall normal
  124° from up), which is why the plain-jump gate holds here.
- Fix: one hanging frond or glow sac on D5's north rim, around (-6.5, 2.7, -90.5), lit by the existing D5 light, so
  the top is suggested from below.

### F9. Console error in Play, outside the Hollow (bug)

- `GameplayPrefabLibrary has no Resting Creature prefab (Tools > Creatures > Resting Creature > Build Prefab).`
  logged 4 times from `RestSpotSystem.AddSpot` (`Assets/Scripts/World/RestSpots.cs:348`) at Play start. No other
  errors; the rest are shadow-atlas notes.
- Fix: build or assign the Resting Creature prefab in `GameplayPrefabLibrary` (related to commit e3408bfe).

## Gates checked that hold

Mantle probe: the player was put at plain-jump apex height (feet + 2.52) against the wall, facing the target, with
`HandClimber.ScriptedInput` = up for 4 s. This is the best case for a bare-hand lip pull (no goo in the Hollow).

| Step | Result |
| --- | --- |
| Floor -> D4 direct, the three highest floor spots around the mesa (-10.5 at (8.8, -78.2), (3.2, -93.8), (0.7, -92.3)) | Fell back (rim 5 m up) |
| Floor -> G (from (18, -11.3, -69)) | Fell back (underside 48°) |
| S3 -> D5 (two take-off spots) | Fell back (overhang); the driver's earlier plain jump also falls short |
| Grove pad -> D5 unworn | Falls to the floor |
| Floor -> D4 via the terrace | **Not held** (F1) |

Not checked: D5 -> D6 (the driver checked it in round 4), the held dash, BatBug grip, moth release, a full
`Run()` / `RunThief()`.

## How this was tested

- Play mode in the shared Editor, driven by `unity command ... script eval`. The test driver's private `Bounce` and
  `Hop` coroutines were run by reflection from an inactive driver object (real W/Shift/Space through the Input
  System). Captures were viewed but kept outside the project.
- Keyboard state queued from an eval is not visible to later evals (editor and player input states differ), so a W
  can stay pressed for the game unnoticed. Always queue an empty `KeyboardState` after a manual key test.
- Play mode was stopped at the end; the scene was not saved.
