# Mushrooms: BounceShroom, Mushroom Tree, Mushroom Essence

The mushroom life cycle: a **BounceShroom** dies of old age into a young **Mushroom Tree**; a grown tree forms
**Mushroom Essence** on its cap, and enough uncollected essence condenses into a new BounceShroom.

Code: `BounceShroom.cs`, `MushroomTree.cs`, `MushroomEssence.cs`, `BouncySurface.cs` (the shared top-face spring).
Tools: `Editor/BounceShroomSetup.cs`, `Editor/MushroomTreeSetup.cs`.

## Look

Both follow the basin colour rule (World README, "Colour rule"): **coral = bouncy, plum = solid**. The materials
live in `Assets/Generated/WorldMap/AlienGrove` (`Alien_Bounce`, `Alien_Cap`, `Alien_Stalk`).

- **BounceShroom**: a baked squat mushroom (`Assets/Models/BounceShroom/BounceShroom_Model.asset`) drawn by the
  `Platform` child in place of the old cube. It fills the same unit box, so the BoxCollider still matches, and it
  scales, squashes and expands with the Platform. Rebake: `Tools > Creatures > BounceShroom > Bake Model Into Prefab`.
- **Mushroom Tree**: unit stalk and cap meshes (`Assets/Generated/MushroomTree`) that growth rescales. The tree
  paints its own cap from `bounceCapMaterial` / `solidCapMaterial`, so set those fields, not just the renderer.
  Reapply the look to the prefab without rebuilding it: `Tools > Creatures > Mushroom Tree > Apply Basin Look To Prefab`.
  (`Build Prefabs` rebuilds from scratch and also uses the basin materials.)

## Mushroom Tree controls (Inspector)

- **Growth** (0 young … 1 grown): drag it and the model rescales in Edit mode. Cap top above the foot =
  lerp(Young Height, Adult Height, smoothstep(Growth)); the standable collider top is exactly there, the dome peaks
  about 0.1 x cap radius above it. Growth 1 = exactly **Adult Height** / **Adult Cap Radius**. This is how the Scene_World
  caps are made (the "Spiral Bounce Caps" are plain tree instances at Growth 1 with their own height, radius and launch).
- **Bouncy Cap**: the cap throws whatever lands on it as soon as the tree is rooted, while growing as well as grown
  (launch speed on `BouncySurface`, default 22 m/s). A loose or carried young tree does not bounce.
- **Static**: placed scenery. The tree is frozen at its Growth where it stands. It never drops, roots, grows, makes
  essence, gets carried or gets captured, and it cannot be damaged. Put its foot on the ground yourself (it will not
  settle). Use Growth 1 plus Adult Height for an exact jumpable height (a plain jump clears about 3.9 m).
- Young trees (not static, Growth < 1) are carryable; set down on Ground and left still for `rootDelay`, they root
  and grow over `growthDuration` seconds.

## BounceShroom

Carryable while compact; it hops about on its own. Interact (or LMB while held) to anchor it and expand it into a
4 x 1 x 4 spring platform for 10 s, then it shrinks back. It lives about 8 minutes and dies into a young Mushroom
Tree unless another tree is within 6 m.

**Hard hit (2026-12-07, like goo).** Any solid hit at `hardHitSpeed` (9 m/s) or more expands a compact shroom where
it is, as LMB does. A full throw is about 26 m/s.
- A shroom thrown at a wall, the floor or a creature expands where it strikes (it does not stick to the wall; it
  opens in place).
- A creature striking a resting shroom that fast expands it too: hit a shroom you cannot reach to open a pad there.
- A fall of about 4 m or more also reaches 9 m/s, so a dropped shroom can open on landing.
- Inventory: a shroom in the hand or put away on the body takes no impacts (carried creatures are skipped, and stowed
  ones have their solid colliders off). The player landing hard does nothing to it either. Nothing special is done
  for inventory yet; this is the current state, to be tried in play.
- Set `hardHitSpeed` to 0 to turn this off.

Until 2026-12-07 only a hit by another creature counted. Checked then in Scene_Tutorial
(`TutorialHollowTestDriver.RunThief`): a shroom driven into another at 12 m/s expands it. The any-surface version is
not yet checked in Play mode.

## Verify

- Edit mode: both prefabs show coral/plum models; dragging a tree's Growth rescales it.
- Play mode: a static tree keeps its position and keeps bouncing; a young tree bounces from the moment it roots.
  Checked 2026-12-06 in Scene_Tutorial with dropped test balls.

## Known limits

- A 22 m/s launch carries far above low cave ceilings (Scene_Tutorial's tree sits under about 10 m of headroom);
  lower `BouncySurface.launchSpeed` on an instance when it should only lift you a little.
- `BounceShroomSetup.Main` (the old "Add BounceShroom to Scene Yoyo" menu) rebuilds the prefab and saves Scene_Yoyo;
  use the bake menu to change only the look.
