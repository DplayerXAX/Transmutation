# Bellows

`BellowsCreature.cs`. A glassy bladder in bone hoops with a bone spout. It drinks heat from fire bubbles and fire
sources that touch it, swells, and sighs the heat out as a stream of air.
The [merge experiment](../Merging/README.md) spawns `Assets/Prefabs/Creatures/Bellows.prefab`. Its
`Bellows Look` children use the baked meshes in `BellowsModel.asset`. Keep the Membrane, Ember, Spout,
Hoop 0–4, Spine 0–3 and Leg 0–3 names. Play reuses those meshes and animates private materials.
Legacy placements without this hierarchy still build their visuals at startup.

## Behaviour

- **Heat:** charge = Heat / `heatToFull` (30). Max 2. Starts at 0.6 so a fresh one can be tried at once. It cools slowly.
- **Squeeze (LMB on the ground):** vents until empty. A bump by a moving rigidbody above `bumpSpeed` (1.5 m/s) does the
  same, harder for a harder bump. A fire bubble drifting into it is food, not a bump.
- **Carried (RMB):** LMB puffs along the view for 0.6 s, holding LMB keeps the stream going.
- **Floating:** at charge 1.25 or more it hovers 1.5 to 10.5 m above the ground. Venting while floating drives it backwards.

## How the stream pushes (2026-12-06)

The stream is **shared wind** (`Physics/Wind`), not forces of its own. While it vents it keeps two `WindArea` boxes in
front of the spout (a narrow strong one, then a wider one at 55%), moved every physics step. Speed =
`gustWind` (9 m/s) x charge (0.15 to 1.3) x sqrt(squeeze). So the player is pushed but keeps steering, walking creature
motors take the wind on top of their own motion, and props and thrown creatures follow the passive rule. Creature
`WindResistance` applies. Trapping bubbles are still tugged directly.

Carried, a third box round the player blows backwards at `carriedKick` (45%) of the stream: puffing pushes you back
but you can still walk. A grounded Bellows only nudges itself back a little and stays put.

Before this, the stream used `AddForce` (walking creatures' motors overwrote it, sleeping ones flew) and flung the
player every physics step (controls taken away, a carried puff could launch you backwards at 15 m/s² or more).

## Setup

Menu **Tools/Capstone/Creatures/Add Bellows To Open Scene** (`Editor/BellowsSetup.cs`). `World/FlowerFieldLife` also
spawns some, and `Editor/WorldPopulate` places them in Scene_World.

## Verify

Batch test in the test copy: `-executeMethod ClimbTestLauncher.Run -climbTest -climbTestBellows -climbTestOut <file>`
(feeding, squeeze pushing a box, bumps, floating, carried puffs, player standing in the stream).
`-climbTestBellows2` checks picking a swollen one up and one Bellows blowing another.

## Limits

- The wind boxes are a rough cone; the wind does not weaken smoothly along the stream, only in two steps.
- Wind ignores mass: a heavy loose prop with no `WindResistance` is blown like a light one.
- The stream passes through walls (the boxes are not blocked by rock).
