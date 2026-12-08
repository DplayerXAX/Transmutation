# Tutorial Hollow (Scene_Tutorial, area D)

Status: built 2026-12-06. Three review rounds: plan v1, plan v2, and the as-built level with in-game screenshots.
This document is the as-built layout and the design reasoning. The feature guide (setup, verification) is
[TutorialCave/README.md](../../Assets/Scripts/TutorialCave/README.md#area-d-the-tutorial-hollow).

Coordinates are **world metres** (x east, y up, z north). The Level World sits at (25, 0, -37.25), so the layer
JSON's local space is world minus that.

## Why it exists

Areas A–C can be finished with the keyboard only. The Hollow is a large open cavern after chamber 2, and its exit can
only be reached with creatures. The player learns by experimenting, not by being told:

1. **Pick up and use**: RMB picks up; LMB uses the held creature or one on the ground.
2. **Pick up and throw**: hold RMB, then release.
3. **Creatures do different things**.
4. **Switching inventory**: mouse wheel or 1–4. Several creatures are carried at once.
5. **Passive (worn) effects**: a Cave Parachute on the body slows falls.

## Creatures: variety and why they are here

| Creature | How you interact | Movement it changes | Why it lives here |
| --- | --- | --- | --- |
| Bounce Shroom | Carry it; LMB expands it into a 4 m spring pad for 10 s (also from the ground) | Vertical: about 10.5 m up | Fungal grove on the damp cavern floor |
| Static Mushroom Tree (3, low caps) | None: jump on it | Small fixed bounce (3.3 m) | The same fungi, grown. Coral means bouncy, learned before any mouse use |
| Cave Parachute | Held: LMB dash. Worn: it rides on the Head at the top of the view, and opens into a glowing canopy that slows falls. Free: LMB startles it | Sideways dash; gliding falls | Drifting jellies sheltered in a nook out of the draught |
| Ceiling BatBug | With an empty hand, hold LMB on one to grip it and ride it; Space jumps off | Riding up a vertical surface | Roosts on the rock column, lays eggs there |
| Light Moth | Carried, LMB lets it go toward light | None. It shows the way | Gathered at the daylight of the exit |
| Skate Gecko | Flees; cornered, LMB catches it. Worn, it goes under the feet and the player skates | Skating: fast, slippery, ramps launch | Basks in a dead-end pocket on the warm floor |
| Thief Swift (new, Phase 2) | Steals one random carried creature (hand or body) and sits on it at D5's far edge. Pick the loot up, LMB the thief, or hit it with a throw | None. It takes away a movement tool until you get it back | The one thing in the tutorial that takes from the player, on the island just before the exit |

## Player numbers (measured in Play)

| What | Value |
| --- | --- |
| Gravity | -30 m/s², falls ×1.7 |
| Plain jump | 2.52 m |
| Sprint (air) | about 7.5 m/s |
| Pad apex (launch 24) | 10.4–10.7 m above the ground under it |
| Throw | up to 26 m/s |
| Worn parachute | falls settle at 6 m/s |

## Layout (as built)

| Id | What | Where | Purpose |
| --- | --- | --- | --- |
| Hollow | Rounded Box carve | x -33…42, z -117…-51, floor -12, ceiling +22 | Big open cavern |
| T | Branch tunnel off chamber 2's tunnel. The old tunnel to the surface is filled | (47.5, 10.3, -42) → (41, 10.5, -56) | The Hollow is now the only way on |
| D0 | Overlook balcony | Top +8, x 36…45, z -63…-51 | View over everything |
| Approach | The tunnel from chamber 2 (x ≈ 47–49, z -27…-55) | Floor +6.8…+8.3 | Round 5: lone jelly + PICK UP sign, then a shroom + switch sign, then a shroom on D0's west lip |
| Nook | Recess at D0's south end, walled on the void side; its mouth faces the balcony | Floor +8, x 42…47, z -70…-61.5 | 3 Cave Parachutes, 1 Bounce Shroom (spares since round 5; the signs moved to the approach tunnel) |
| D1 | Floor | -12 | 6 shrooms, a school of 3 parachutes, 3 static trees (cap 2 m, launch 14) |
| Gecko pocket | Dead-end alcove in the east wall at floor level, under the overlook | x 37.5…49.5, z -75.5…-68.5, floor -12 | A Skate Gecko, cornered and catchable: the obvious worn effect, met where the player lands |
| G | Glide island | Top -5.5, radius 3.5, at (18, -74); 17 m out from the overlook corner | Only a worn glide from D0 reaches it. From G, a jump plus a held dash reaches D4: wear the jelly, then hold it |
| D4 | Mesa | Top -5.5, radius 6, at (6, -86) | One pad from the floor |
| D5 | Floating island | Top +2.5 (raised 1.5 m in round 2), radius 6, at (-8, -96) | One pad from D4. Two Light Moths on its south side. The Thief Swift roosts at (-9.5, -97.5) |
| D6 | Exit ledge | Top +4, lip x -28.5, at (-32.5, -98) | 1.5 m above D5, 14.5 m beyond its lip. A pad plus a worn glide or a held dash. Unworn falls short |
| D7 | Shelf cache on a floor-to-ceiling column | Shelf +3.5, x 21…29, roofed from x 23, column at (28, -86) | 2 shrooms. Reached by riding a BatBug up the column, or by a bounce from D4 plus a held dash |
| D7 grove | Floating island joined to the shelf, with a gourd-shaped lobe off its west tip (round 5) | Top +3.8…+4.4, centre (22.5, -91); lobe bulb +1.3 at (12.8, -92), neck +2.3…+3.1 | Optional. Reached on foot by the D4 steps, by one pad from D4 or from the SE stone, or by a BatBug ride |
| X | Exit tunnel | D6 → bend at (-42.5, 10, -96) → rest room (round 8: soft, ~350 m², floor +8…+10.5) → turns west, north and back east → block top at (-54, 30, -18), about 23–27° after the room | Sky Island crystals and teal/purple lights frame the mouth and follow the turns (round 6), plus the glow decor of round 3 |

## Routes

- **Down:** step off D0. With a parachute worn, the player glides down under the canopy (and can reach G); holding
  it, they drop fast.
- **Floor → D4 → D5:** a pad per step. Shrooms are carried in other slots, or one is thrown up ahead.
- **D5 → D6:** a pad plus a parachute, worn or held. This step needs two creatures at once.
- **Bonus:** ride a BatBug up the D7 column to the shelf cache.
- **Emergent (accepted):** shrooms expand where the hand is, even in mid-air, so stacking pads is possible.

## Supply and safety

- Hollow shrooms: Age Rate 0, launch 24. 6 on the floor, 1 in the nook, 2 on D7. A pad shrinks back after 10 s and
  can be carried again.
- Every fall lands on the floor, where the supply is.
- No Goo: hand climbing with goo would reach the exit straight up the walls.
- The BatBug habitat stops at y +5, so a ride never reaches the exit. Its lifetime is 150–210 s; eggs replace adults.

## Hints

- Since round 3 the Hollow has five kept signs (pick up, use, switch, worn) plus the throw; see "Round 3" below.
  Round 5 moved the first pick-up and the switch sign from D0 into the approach tunnel; see "Round 5".
- D4's south-west edge, facing D5: `mouse:right|HOLD`.

## Known gaps (follow-ups)

- **Throwing: addressed in Phase 2.** A throw now has two uses: knocking the Thief Swift off its loot, and expanding a
  Bounce Shroom it hits hard. Throwing is still never required.
- **Worn effect: addressed in Phase 1** (head mount, canopy, Skate Gecko, glide island G). The held dash still also
  crosses D5 → D6; G is where wearing is the only answer.
- From the overlook the exit glow is only a line of small dots (about 72 m away). It reads clearly from D5.
- **Rewind Coil** would suit an experiment area (a portable save point), but it has no prefab. It is built in code,
  so it was not placed (owner rule: every creature has a prefab).

## Phased plan (owner, 2026-12-06)

The independent evaluation ([TutorialHollowEvaluation.md](TutorialHollowEvaluation.md)) found that the worn
(passive) lesson was the weakest: only one creature had a worn effect, and it gave no feedback. That is solved
first; the rest follows slowly.

**Phase 1: the passive lesson (done 2026-12-06)**
- **Cave Parachute on the Head.** `SpecialMount => "Head"`, a new `BodyMounts` special part at the top edge of the
  view that is never hidden. Worn, the jelly is always seen.
- **Canopy.** While the jelly holds a fall, the bell spreads, strokes and lights the ground below.
- **Skate Gecko** (an existing creature with an obvious worn effect: skating) in a pocket where the player lands.
- **Glide island G.** A place only a worn glide reaches; from there the held dash continues to D4, so the same jelly
  is used worn and then held.
- Play test: all 12 checks pass (`TutorialHollowTestDriver`).

**Phase 2: stealing and throwing (done 2026-12-06)**
- **Thief Swift** (new creature; see [ThiefSwiftREADME.md](../../Assets/Scripts/Creatures/ThiefSwiftREADME.md)). It roosts on D5.
  - Soon after the player lands there, it snatches one creature at random from the hand or the body.
  - It sits on it at the island's far edge, on the side toward D6, so the loot stays on the route.
  - Getting it back works in three ways: pick it up (with an empty hand), poke the thief (LMB), or hit it with a
    throw. Each is a lesson the player already met.
  - It never eats the loot. It steals once per visit, so the rest of the tutorial stays calm.
- **Bounce Shroom hard hit.** A creature striking a compact shroom at 9 m/s or more expands it.
- Play test: 7 of 7 checks pass, two runs in a row (`TutorialHollowTestDriver.RunThief`). The 11 route checks still
  pass.
- Not yet checked by hand: the theft in a real playthrough, and a real aimed throw.

**Round 2: playtest 2 fixes (done 2026-12-07)**

Independent playtest: [TutorialHollowPlaytest2.md](TutorialHollowPlaytest2.md). Acted on:

- **Throws landing at the world origin** (E1). `CreatureThrower` now treats a sweep that starts touching something as a
  hit where the step starts.
- **Thief Swift** (C1):
  - a longer, lit warning (watch 2.6 s, a pulsing amber light);
  - a model 1.3x larger;
  - loot set 2 m in from the edge;
  - in the tutorial it steals once (`theftLimit` 1).
  - What it takes stays random (owner's rule).
- **Freed jellies drifting off D5** (C1a, P3). Cave Parachutes are now ledge-shy everywhere: they turn back from
  drops and return over the ledge they were on.
- **Head jelly covering the view when looking up** (E2). The Head part is view-locked and stays at the top edge.
- **Worn gecko sliding off islands** (E3). The skates have a standing grip on gentle slopes with no input.
- **D5 → D6 margin** (L1). D5 is raised 1.5 m:
  - worn lands 2.9 m past the lip (was 1.3 m);
  - the held dash still lands;
  - unworn still falls short, also from the lip.
  - D4 → D5 still takes one pad.
- **Route dark from D0** (L2, L3). Two jellies hover over G and one over D4, with a moth on D4. Glowing creatures show
  on the contour shader; point lights do not.
- **Moths blocking throws at the thief** (L4). D5's moths moved to its south side.
- **Exit bend stall** (L6). The tunnel's first bend is rounded with an extra path point. It was not walked by hand.

Checks: route 15 of 15 (`Run()`, now also checking the view-locked Head), thief and fixes 12 of 12 (`RunThief()`).

Not done (owner, or needs a hand playtest):

- a better D7 reward (L5);
- a hotbar identity dot (E5);
- less throw lift when aiming down, and showing the throw arc, which is off by default (E4);
- a hand playtest of the held dash, BatBug grip, moth release and the theft (E6);
- the Chimney Polyp, a new creature that needs owner approval.

**Phase 3: depth (later)**
- Lamp Tick (a visible worn glow) or Chimney Polyp (an updraft for worn gliders), from the evaluation's proposals.
- BatBug glow; moths at the overlook as wayfinders; one ecological link (BatBugs hunt moths).
- Rewind Coil and EchoBat prefabs (they are built in code, so they cannot be placed yet).

## Round 3: owner feedback (2026-12-07)

The owner played it. Moving, jumping and running are taught before the Hollow, in the owner's own areas, which this
round does not touch. In the Hollow, picking up, using, switching and worn (passive) effects must each have a sign.
The order between them is not strict.

- **Signs that stay.** `ControlHintZone.Hint.keepWritten` keeps a sign standing once written: leaving does not
  scatter it. Every Hollow sign uses it. The zones are much larger, so a sign is not missed.
  - **D0** (zone 18 × 9 × 26 m over the balcony and the nook):
    - `mouse:right|PICK UP` over the nook's mouth, above the jellies;
    - `inventory mouse:wheel` at the owner's hand-placed spot;
    - `inventory|WORN CREATURES STILL WORK` over the void off D0's west face, read just before stepping off.
  - **Landing floor** (36 × 12 × 28 m under D0): `mouse:right|PICK UP` beside a shroom, then `mouse:left|USE`, read
    left to right looking west.
  - **D4**: `mouse:right|HOLD` (throw), zone enlarged to 20 × 8 × 20 m.
  - The old Area B zone ("Area B Hints (pick up, interact)") had been moved into chamber 2, where its signs sat under
    the floor and inside rock. It is switched off, not deleted; the Hollow signs above do its job.
- **No text above the hotbar.** The gecko's catch toast, the skate toasts and the "Gecko board" status line are gone.
- **Gecko pick-up.** A wild Skate Gecko could not be picked up until caught with LMB. RMB now picks it up and catches it.
- **Head jelly.** It is no longer tied to the view. It floats at a fixed spot above the head (0.62 m up), out of view
  looking ahead and seen by looking up. The canopy and light during a fall carry the feedback.
- **A less boxy room** (terrain stamps, 44 now):
  - floor Hills (up to about 1 m);
  - two wall alcoves and three buttresses;
  - five stalactites, kept off the D5 → D6 jump;
  - four stalagmites.
- **Verticality without items: the pillar stair.** Seven blended rock pillars along the north wall (x 13…34,
  z -55…-58), from the floor up to -0.8. Each step is 1.5–1.7 m, a plain jump. From the top a shroom pad
  (apex about +9.6) reaches D0 (+7.9). So the way back up to the nook needs one important jump with a creature, and
  everything below it is free climbing.
- **Jumpable boulders:** a pile of three in the south-east (tops -10.3, -9, -7.4), two in the west, and a floor arch.
- **Exit light.** The unlit glow stones and the tunnel-end glow shape (and their material) were removed. They are
  replaced by Scene_World decor: glow crystals and sacs (`MAT_Decor_InnerGlow`, colliders off) on D6 and along the
  exit tunnel, plus two small point lights. Eight more WorldDecor pieces (fronds, mushrooms, polyps, pebbles, a glow
  sac) stand along the floor's walls.

Checks (Play, 2026-12-07):

- `Run()`: every route check passed. The Head check now tests out of view looking ahead (viewport y 3.4) and seen
  looking up 70 degrees.
- `RunThief()`: 11 passed, none failed.
- In Play, all five D0 and floor signs were written and were still standing after the player left. Screenshots were
  checked.
- A wild gecko was picked up with RMB.
- Measured: pillar tops -10.4, -8.7, -7.3, -5.7, -4.0, -2.3, -0.8; D0 +7.9.

Not checked yet:

- climbing the stair by hand;
- the pad jump from the top pillar to D0 (expected from the measured apex);
- how the glow decor reads in the lit game view.

## Round 4: owner feedback (2026-12-07)

The owner wanted three things.

- **Plain jumps on the way to the exit.** Not instead of the creature jumps: a few steps between them. The last jump
  still needs both a shroom and a jelly.
- **Islands that are more than blocks.**
- **A reason to go to the D7 column.**

They also asked that the theft be obvious.

- **Stepping stones D4 → D5** (floating rocks, plain jumps, shrooms can be carried across):

  | Stone | Top | At (x, z) |
  | --- | --- | --- |
  | S1 | -3.7 | (-0.5, -91) |
  | S2 | -2.6 | (-3.5, -88.5) |
  | S3 | about -2.1 | (-6, -86.5) |

  - From S3 a pad reaches D5.
  - S3 is 1.9 m out from D5 and about 4 m below its north rim (2.1). In an earlier try S3 sat 1.6 m higher and closer:
    a plain jump reached the rim wall and the player hand-climbed over it, so it was lowered.
  - D4 → D5 by one pad from D4 still works.
- **D7 grove island**: a floating island (top about +3.5 to +4.4, centred (22.5, -91), radii 6 × 4.5) joined to the
  column's shelf.
  - On it: 3 shrooms (one still on the shelf), a static coral tree and decor.
  - Reached by riding a BatBug up the column, or by one pad from D4 (checked).
- **Richer islands**:
  - a rock ridge on D5 (top +4.2) and a small satellite rock south-east of it;
  - a boulder on D4 and a side terrace (top -8.6);
  - Scene_World decor on D4, D5 and G (fronds, fungus, polyps, a glow sac; no colliders).
- **Thief reach**: see [ThiefSwiftREADME.md](../../Assets/Scripts/Creatures/ThiefSwiftREADME.md). Close in, it slows,
  its neck stretches out and its beak grows toward the player, its light flashes at the snatch, then it hauls the
  loot away.
- The D4 throw sign moved to D4's north-west side (it stood where S1 now is). A floor shroom moved off the new terrace.

Checks (`Run()`, Play): all route checks passed, including the new ones:

- D4 → S1 → S2 → S3 by walking plain jumps;
- S3 → D5 plain jump falls short (feet -11);
- S3 → D5 with one pad (feet 2.7);
- D4 → grove with one pad (feet 4.9).

The thief's reach was checked on a paused frame of a real swoop.

### Playtest 3 fixes (2026-12-07)

Report: [TutorialHollowPlaytest3.md](TutorialHollowPlaytest3.md). The grove question: a pad on the grove plus a worn
glide reaches D5 (about 28 m), so the grove is a second way up to D5. It was kept as a second route.

| Finding | Fix |
| --- | --- |
| F1 (bug): the new D4 terrace made floor → D4 two plain jumps | The terrace is now a low bulge at D4's foot (top about -10.1), with no step to stand on partway up. A new `Run()` check: D4 still needs a pad from it. |
| F3 (bug): the nook jellies drifted into the branch tunnel; the floor and route jellies wandered | New `CaveParachute.homeRadius` (a soft home leash, dropped once the player has carried it): nook 2.5 m, floor 6 m, route 2 m, grove 2.5 m. After 90 s in Play every group stayed within its radius. |
| F4 (should-fix): the worn sign was written on arrival at D0, before any pick-up | It has its own small zone at D0's west lip (centre (35.5, 10, -57), 4 × 6 × 10). The sign stands 5 m out over the drop, read while about to step off. |
| F5 (should-fix): the theft could start from out of view | The thief's warning (`watchSeconds`) only counts while it is within 30 degrees of the middle of the view, with no rock in between. If the player never looks, it still strikes after 4× the time. |
| F7: the grove had no parachute | One jelly placed on the grove (leash 2.5 m). |
| F8: from S3, D5 was a blank overhang | A glow sac on D5's north rim, visible from S3. |
| F6 (stacked pads to D6 without a jelly) | Not changed: stacking pads was accepted as emergent in round 1. Not tested. |
| F9 (`GameplayPrefabLibrary has no Resting Creature prefab`, `RestSpots.cs`) | Outside the Hollow. Not changed. |

Checks after the fixes (Play):

- `Run()`: every check passed, including the terrace check.
- `RunThief()`: every check passed. A theft took about 5.6 s with the player looking at the thief. The test now looks
  at it, and its arrival point moved off the new D5 ridge.

Not checked:

- the BatBug ride to the grove (the grip needs a held mouse button);
- climbing D4's steep sides by hand (`HandClimber` climbs any face steeper than 55 degrees);
- a hand playthrough.

Later the same day:

- **F6, stacked pads.** Now measured by `Run()` ("D5 -> D6 stacked pads, no jelly"): a pad at D5's lip, then a
  carried shroom expanded under the feet near the apex. It fell short (apex 11.1 m, feet -11.5), so the
  shroom + jelly rule holds for a plain stack. A perfectly timed stack is not ruled out. No gating code was added.
- **F9.** The cause is the Resting Creature prefab (`Assets/Prefabs/Creatures/RestingCreature.prefab`): its main
  component has lost its script (`m_Script: {fileID: 0}`), so `GameplayPrefabLibrary.restingCreature` cannot be
  linked. Fix: rebuild it with Tools > Creatures > Resting Creature > Build Prefab. That is the owner's feature, so it
  was left alone.

## Round 5: owner feedback (2026-12-07)

The owner asked for:

- other ways up to the optional grove;
- a less tidy grove (a gourd-shaped lobe);
- the pick-up and switch lessons earlier, in order, and never forced;
- a slow fall you can see without looking up.

**Steps from D4 to the grove (plain jumps).** Floating rocks spiral up from D4's south rim to a new gourd lobe on the
grove's west tip:

| Piece | Top | At (x, z) |
| --- | --- | --- |
| D4 south rim | -5.5 | (6.5, -90.5) |
| Step 1 | -4.1 | (7.5, -95) |
| Step 2 | -2.4 | (11, -97.5) |
| Step 3 | -0.65 | (14.5, -96) |
| Gourd bulb | +1.3 | (12.8, -92) |
| Gourd neck | +2.3…+3.1 | (15, -91.6) |
| Grove | +3.8…+4.4 | (22.5, -91) |

- The bulb is a small place to stand. The neck slopes up to the grove's edge.
- The grove stays optional: it leads nowhere new. From it, a pad plus a worn glide still reaches D5, as before.

**Grove SE stone (one stone, as asked).**
- A floating rock at (32.6, -97.6), top -5.6. It is a plain jump from the top SE boulder (-7.4).
- From it, one shroom pad lands on the grove's south-east edge. A plain or sprint jump falls short.

**Approach tunnel lessons.** All three are in the tunnel from chamber 2 to D0. None is forced, and the Hollow's own
signs stay.
1. A lone Cave Parachute (leash 1.5 m) with `mouse:right|PICK UP` just past it, read walking south.
2. A shroom with `inventory mouse:wheel` behind it. RMB with a full hand drops what is held, so carrying both needs the
   wheel. Switching puts the jelly on the Head (worn).
3. A shroom on D0's west lip, beside the worn sign's zone. With the jelly put away, it is picked up with an empty hand.
   The player steps off with the jelly worn and glides down.

The D0 zone that held PICK UP over the nook and the hand-placed switch sign was removed. The nook's jellies and shroom
stay as spares.

**Canopy in view.** Worn and holding a fall, the Cave Parachute grows 5.4x around its own spot
(`wornCanopyGrowth`). Looking ahead, a thin pale band of the open bell shows at the top of the screen. Its arms are now
hidden while worn: grown, they hung across the whole view.

Checks (Play, 2026-12-07):

- `RunRound5()`, all passed:
  - D4 → step 1 → 2 → 3 → bulb → neck → grove, each a plain jump;
  - top SE boulder → SE stone, a plain jump;
  - SE stone → grove: a sprint jump falls short, one pad lands;
  - canopy: bell lowest point at viewport y 2.16 closed and 0.93 open, looking ahead.
- `Run()`: all 19 route checks passed.
- `RunThief()`, in two runs:
  - Thefts 2 and 3 timed out in Watch both times. A third run with the canopy growth forced to 1 also failed theft 1.
    The view-gated warning (playtest 3, F5) looks flaky in the driver; this was not caused by round 5, but it is not
    fixed.
  - The worn-gecko grip failed once and passed once.
  - Every other check passed.
- In Play: both tunnel signs are written, and the whole switch sign is clear of the walls. The lip shroom stands on
  D0's edge.

Not checked:

- a hand playthrough of the tunnel order (pick up, switch, lip shroom, glide);
- how the canopy band reads at other field-of-view settings.

## Round 6: owner bug list (2026-12-07)

- **Exit marked with Sky Island crystals.** Nine clusters of the crystal that hangs under Scene_World's sky island
  (teal `MAT_SkyIsland_CrystalOre`, purple `MAT_SkyIsland_CrystalGeode`) in "Exit Sky Crystals":
  - two big ones (2.4 m and 2 m) flank the tunnel mouth at x -35.4;
  - three small ones stand on D6's near lip and south corner;
  - four more follow the tunnel's turns up to (-46, 20, -63).
  - Six teal and purple point lights go with them ("Exit Gate Teal/Purple", "D6 Lip Crystals", "Exit Tunnel
    Crystals 1–3").
  - The cluster is a generated mesh (`Assets/Generated/TutorialHollow/SkyCrystalCluster.asset`, rebuilt by Add Hollow
    Contents), with no collider and no shadows.
  - Checked in Play: from D5 the tunnel mouth shows as a lit crystal gate. From D6 the two gate clusters frame the
    tunnel.
- **Two worn Cave Parachutes.** Only the one on the Head acts (see the Cave Parachute README).
- **"The bat can't be thrown"**: not reproduced. With real mouse input (Input System events: press, hold 1.2 s,
  release) the throw worked every time:
  - BatBugs taken off the column alive, hatched ones and dead ones;
  - picked up both by interaction and with RMB;
  - each one flew about 12 m and a live one grabbed the far rock again.
  - Not changed. The cause still needs repro steps.

## Round 7: rest room after the Hollow (owner, 2026-12-08)

- **Why.** The TAB area in chamber 2 also taught the resting creature, but there the player cannot use creatures
  yet. Resting and the reflection space are now taught after the Hollow. Chamber 2 keeps only its TAB sign; its
  resting creature was removed.
- **Room.** Terrain stamp `rest_room` (Box carve, half extents 4.75 x 2.8 x 6, rounding 1.5) just after the exit
  tunnel's first bend: flat floor at +9.2, world x -47…-37.5, z -89…-77, ceiling about +15.3. It is kept 2.5 m
  inside the world's west side (x -50); a first try at x -49 broke through to the sky.
- **Tunnel.** To keep the room flat the tunnel path after the bend was changed: level through the room, then
  climbing to the surface, which it now meets about 10 m farther north (z ≈ -29.5 instead of -40). Slopes measured
  along the climb: 21–27°.
- **Contents** (`Tutorial Hollow Contents/Rest Room`, `TutorialHollowSetup.AddRestRoom`): a resting creature at
  (-42.3, 9.2, -83) and, 3.4 m behind it, two kept droplet signs read walking north: `mouse:left` and `reflect`
  (the reflection sign; see the ControlHints README), no words. A warm point light.
- **Moved to fit the new tunnel** (otherwise they floated in the room or sat inside rock): Decor_GlowSacs_4 (to the
  room's west wall), two Sky Crystals (one to the room's NE corner, one down onto the new tunnel floor at z -63), and
  the lights "Exit Tunnel Daylight", "Exit Tunnel Crystals 2" and "3". Nothing before the bend changed.
- **Checked in Play:** both signs are written and hold (reflect: 870 droplets, 738 of them in the glyph; mouse: 174 and 146); the room's
  walls are closed on all sides; the floor is flat (+9.2 ± 0.2).
- **Not checked:** walking the new climb to the surface by hand; sitting and entering the reflection space from this
  seat; how the 870-droplet sign costs while Burst is not running on this machine (the Console reported it).

## Round 8: a larger, softer rest room (owner, 2026-12-08)

- **Owner:** the room should be larger (at least half the TAB area, chamber 2, which has about 550 m² of floor),
  soft and curvy rather than square, and the sky must not show from it ("a mystery of what's outside"), so the
  way out needs another curve. Extending past the map's border is fine: this will be merged into the world later.
- **Room:** the box carve was replaced by three overlapping ellipsoid carves with noise: main hollow
  (`rest_room`, radii 10 x 4.5 x 9.5, world centre (-48, 13, -81)), a north-west lobe toward the exit and a
  south-east lobe at the entry from the bend. Measured: about 350 m² of walkable floor, a gentle bowl from +8.0 to
  +10.5.
- **Exit:** the tunnel now leaves the north-west lobe, turns west (-64, -63), north (-66, -51) and back east
  (-60, -39), and meets the surface at about (-54, 30, -18). Lowest-line slopes along it: 23–27°.
- **Map border:** the room and the new turns lie west of the old block edge (x -50). A rock fill
  (`west_rock`, first in the stamp list, world x -82…-49, z -112…-5, top +29.8, flush with the block top) and a
  wider Level World grid (`worldSize` 154.5 → 202.5, one 24 m chunk more on each side, x -83…133; the sample grid
  stays aligned) make room for them. Floor heights checked at eleven points across the level, from spawn to D6
  and the block top, are unchanged to the millimetre.
- **Contents:** the resting creature at (-46.5, 8.6, -80.5); the two signs by the north wall at (-47.5, -75.1)
  and (-44.1, -74.5), read looking a little west of north from the entry. The rest-room light reaches 15 m. Moved
  again to fit: Decor_GlowSacs_4 (south-east lobe wall), two Sky Crystals (room east wall; the exit's first turn),
  and the lights "Exit Tunnel Crystals 2" (north-west lobe), "Exit Tunnel Daylight" and "Exit Tunnel Crystals 3"
  (along the new turns, all checked clear of rock).
- **Checked:** 2000 random rays from each of four eye points in the room: none reaches the sky. In Play both signs
  are written and hold, and the room reads as one soft hollow with only a dark tunnel mouth out.
- **Not checked:** walking the new exit to the surface by hand; sitting and entering the reflection space from this
  seat.

## Round 9: one changing sign (owner, 2026-12-08)

- **Owner:** two signs side by side looked odd; one sign that changes is better. It forms the shattered `reflect`
  symbol first, holds it for a second, then shifts into the left mouse button and stays.
- **How:** a new hint option, `ControlHintZone.Hint.changeTo` (with `changeAfter`, default 1 s, and
  `changeBackAfter`, 0 = stay), drives the choir's existing gather (`DropletChoir.Show`). Small supporting changes
  in `DropletChoir`: a sign can be summoned with enough droplets for a second glyph (`alsoFits`), and spare droplets
  now fade out over 1.5 s whenever they leave the glyph, not only after the first writing, so a change does not make
  hundreds of droplets blink out.
- **Rest room:** one sign, "Rest Room Sign (reflect, then sit)", at (-45.8, 12.3, -74.8), letter height 0.42.
- **Checked in Play:** entering the room writes `reflect` (gather about 5 s, then hold), and about 1 s later the
  droplets shift into `mouse:left`, which holds. 870 droplets; the spare ones fade out.
- **Not checked:** the shift itself frame by frame (samples caught before and after it).
