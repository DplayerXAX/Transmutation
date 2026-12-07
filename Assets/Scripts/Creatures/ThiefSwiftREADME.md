# Thief Swift

`ThiefSwift.cs`, `ThiefGrip.cs` (2026-12-06). A small cave swift with a dark body, a pale gold throat, glowing amber
eyes and scythe wings. It steals one creature from the player and sits on it. It never eats or harms what it took,
so nothing is ever lost.

## Behaviour

- **Roost.** It sits where it was placed (its roost), wings folded. The roost is its territory's centre.
- **Watch.** When the player comes within `noticeRadius` (7.5 m, level) and `noticeHeight` (3.5 m) of the roost's
  ground, carrying anything it can take, it turns to face them. Its head snaps about and its wings twitch for
  `watchSeconds` (2.6 s). Its amber light pulses brightly while it watches (`watchLightIntensity` 3), the warning.
  - Since 2026-12-07 the warning only counts while the thief is in view: within 30 degrees of the middle of the
    player's view, with no rock in between. A theft never starts from behind the player.
  - If the player never looks at it, it still strikes after 4 × `watchSeconds`.
- **Swoop and snatch.** It darts at the player's chest (8 m/s, a short arc). Within 1.1 m it takes **one creature at
  random from every creature slot**: the one in the hand or one put away on the body (`BodyMounts.TakeAway`).
  - **The reach (2026-12-07, owner: the theft has to be obvious).** Within `reachStart` (3.5 m) it slows to a third of
    its speed. Its head turns to the player and moves out on a neck: the pale throat stretches to join it
    (`neckStretch` 0.3). Its beak grows to `beakStretch` (4x) its length.
  - At the snatch its amber light flashes. The neck pulls back in during the first part of the haul.
  - The tool slot is never touched, and neither is a tentacle creature.
  - A creature taken off the body comes back to full size first, as when it is taken into the hand.
- **Haul and guard.** It carries the creature below it (colliders off, so it does not shove the player) to the
  platform's edge farthest from the player (`edgeInset` 2 m in from the edge). There it sets the creature down and
  sits on top of it.
- **Taking it back.** Any of these works:
  - **Pick the loot up** (RMB). The hand must be empty, which is a small inventory lesson of its own. The thief lets go.
  - **Poke the thief** (LMB, prompt "Shoo"). It drops the loot where it is.
  - **Hit it with a thrown creature** (any hit of at least 3 m/s). A throw that strikes the loot counts as a hit on
    the thief.
  - **Pick the thief up.** It lets go at once.
  - Walking hard into the loot can also knock it loose.
- **Theft limit.** `theftLimit` (0 = no limit) caps thefts per scene load. The tutorial's thief has 1.
- **One theft per visit.** After a theft ends it flies home and leaves the player alone. It steals again only once
  the player has been more than `forgetRadius` (14 m) away, and not within `cooldown` (20 s).
- It is an ordinary creature everywhere: carried, it does nothing; put down or thrown, it flies home. Food tag Meat,
  diet None (it eats nothing).

## How the hold works (ThiefGrip)

`ThiefGrip` sits on the stolen creature, like `WebCapture`. Attach records and takes over:

- its semantic simulation flag (paused);
- its body (kinematic, no gravity);
- its colliders (off while flown, on while it sits).

Release gives all of them back.

- `Creature.TryBeginCarry` releases a grip first, so picking the loot up is just a normal pickup.
- `CreatureImpactRelay.Dispatch` sends a hit on a held creature to the thief, so the loot itself is never struck.
  This keeps a held shroom from expanding under the thief.
- The grip also lets go if the creature dies or is disabled, and the thief lets go if it dies, is disabled, carried or
  captured.

## Setup

- **Prefab:** `Assets/Prefabs/Creatures/ThiefSwift.prefab`.
  - Rigidbody: kinematic, no gravity.
  - Sphere collider: 0.2 m (the model is baked at 1.3x since 2026-12-06, to read at landing distance).
  - `ThiefSwift`: polarity None, health 20.
  - **Model** child: Body, Throat, Head (Eyes, Beak), Wing L/R pivots with a Blade each, and a Tail. Also a small
    amber point light.
  - Meshes are in `Assets/Models/ThiefSwift/ThiefSwift_Model.asset`. Materials are in
    `Assets/Materials/Creatures/ThiefSwift/`.
  - At Play it only moves those parts: wing strokes in flight, folded at rest, twitching while it watches, and head
    turns.
- **Tools > Creatures > Thief Swift > Make Prefab And Bake Model** makes the prefab if it is missing and replaces the
  Model.
- **Scene_Tutorial:** one on D5 of the Tutorial Hollow ("Tutorial Hollow Contents/D5 Thief Swift"), placed by
  `TutorialHollowSetup.AddContents`. See [the Hollow design doc](../../../Docs/LevelDesign/TutorialHollow.md).

## Verification

`TutorialHollowTestDriver.RunThief()` (Scene_Tutorial, Play mode). The report is written to
`Temp/TutorialHollowValidation/report.txt`.

After playtest 2 (2026-12-07): 12 of 12 passed. That includes the theft limit; dropped loot still on D5
15 s later; a jelly pushed toward the lip that stays; the throw origin fix; and the worn gecko standing still on D5's
11° dome (0 m in 3 s, 16 m with the grip off). Theft takes 5.1 s from landing; the loot sits 3.9 m from D5's centre.

Last runs (2026-12-06), two runs in a row, 7 of 7 passed each time:

- The player lands on D5 with a jelly worn on the Head and a shroom in the hand. A theft follows after about 4.5 s.
  It took the jelly in one run and the shroom in the other.
- The loot sits 4.6 m from D5's centre, on the far side from the player.
- It keeps sitting on the loot.
- Picking the loot up (after switching to an empty slot) takes it back.
- There is no second theft while the player stays.
- After the player leaves and comes back (cooldown skipped), it steals again; LMB on the thief drops the loot on D5.
- A third theft: a creature driven into the loot at 12 m/s knocks it loose.
- Real aimed throws from the hand were not automated: the test aim was unreliable. A throw uses the same hit path
  (`CreatureImpactRelay.Dispatch`).

## Known limits

- **A dropped Cave Parachute floats.** Since jellies are ledge-shy (2026-12-06), it stays over the platform. Over a
  platform smaller than about 2 m it may still leave.
- **Flight is a straight arc with no obstacle avoidance.** It is meant for open platforms. Under a low roof, or with
  rock between it and the player, it flies through.
- **The edge is found by probing the ground** in 16 directions from the roost. On a ground with holes, it may pick a
  spot just before a hole.
- **Not checked by hand yet:** how readable the wing fold is at a distance, and how the theft feels in a real
  playthrough.
