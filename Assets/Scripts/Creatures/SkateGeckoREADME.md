# Skate Gecko

`SkateGecko.cs` (with `SkateGeckoVisuals.cs`): a long, flat lizard (about 2.8 m) that flees the player on a
gliding belly. Caught, it is the player's skates. It replaced the old skate-shoe pickups: an old
`SkateShoesPickup` in a scene now releases a gecko at Play.

## Behaviour

- **Wild:** it runs away while it sees the player (`sightRange` 18 m, `fleeSpeed` 10 m/s), steering round trees and
  braking before drops. With no ground anywhere below, it is put back on the last safe ground.
- **Catch:** LMB when close (`catchDistance` 2.2 m) and in its sight. A caught gecko stops fleeing for good.
  **Since 2026-12-07 RMB picks up a wild gecko too**, like any creature, and the pick-up catches it. Before, a wild one
  refused the pick-up, which read as a bug.
- **No on-screen text** (2026-12-07, owner): the catch toast, the skate toasts and the "Gecko board ... m/s" status
  line were removed.
- **Main way: worn on the feet.** A gecko can be picked up (RMB) like any creature; it ignores the carry size
  limit. In the hand it does nothing. Put away (mouse wheel or 1–4 to another slot), it goes to the special
  **Feet** body part (`SpecialMount => "Feet"`, see `BodyMounts`), shrunk to a 0.95 m board under the soles, facing
  forward. Once it has settled there (worn, about 0.4 s) the player skates (`PlayerSkateShoes`): glide downhill,
  WASD steer, reverse input brakes, ramps launch. Taking it back into the hand, putting it down or throwing it ends
  skating. No K toggle is needed.
  - **Standing grip (2026-12-06).** With no input, on ground flatter than `holdSlopeAngle` (12°) and slower than
    `holdBelowSpeed` (2.5 m/s), the skates brake to a stop (`PlayerSkateShoes`). A player can stand on a gentle dome,
    such as a floating island top, instead of sliding off. Moving fast still coasts. Checked on D5 of the Tutorial
    Hollow (11°): 0 m slid in 3 s, and 16 m with the grip off.
  - Only one gecko is on the feet. A second one put away goes to its slot's usual part (hip, belly...); it is still
    worn, so skating stays on, and it moves down to the feet when the first one leaves.
- **Secondary way: riding.** LMB on a caught gecko lying on the ground stands the player on its back (the older way).
  K steps off; sharp turns in the air separate rider and gecko. Wearing a gecko ends any ride.

## Setup

- Prefab: `Assets/Prefabs/Creatures/SkateGecko/GiantSkateGecko.prefab`, referenced by `GameplayPrefabLibrary.skateGecko`.
  **Tools > Creatures** gecko setup and validation live in `Editor/SkateGeckoSetup.cs` / `SkateGeckoValidation.cs`.
- Worn skating needs `BodyMounts` on the player (Scene_Tutorial, Scene_Daniel, Scene_World). The Feet part is a
  default of `BodyMounts.specialMounts`, so every scene with the inventory has it.

## Verification

2026-12-06, Scene_Tutorial Play mode, by eval scripts (two spawned, caught geckos):
- first one put away went to Feet (0.06 m above the soles, centred, board size) and skating turned on; the second
  went to the Belly, both worn
- taking the first into the hand moved the second down to Feet, skating stayed on; swapping again worked the same way
- with no gecko put away, skating turned off
- an 8 m/s push: gecko in the hand, stopped within 0.6 s; gecko on the feet, still 6 m/s after 0.6 s.

`SkateGeckoValidation` (riding) was not re-run.

## Known limits

- In the hand the gecko is held full size, so it sits far out in front of the player.
- Worn on the feet it is only a picture: the player's own body skates (low-friction material), the gecko has no
  collider there.
