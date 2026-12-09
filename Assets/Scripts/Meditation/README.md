# Mind Palace

On the ground, aim at a resting creature and left-click to sit. A second left click enters the
Reflection Space. Right-click or Space stands. Pick up and move a resting creature with the usual
right-click carry controls. Left click has no effect while carrying one.

The central resting place in the theater works the same way and sends you back to your world seat.
The resting creature's stone (`MAT_RestSeat_Stone`, shader [RestStone](../../Shaders/World/RestStone.shader)) keeps its
pale colour with a slowly shifting pattern: inked edges that stay visible at any distance (so the central seat
can be picked out on the reflection space's paper), drifting contour lines and grain. Its "Glyph Droplets" child is
a drift-only `DropletChoir` of 18 real gold glyph droplets: about half crawl over the slab's and base's faces, the
rest drift around the seat and slip in and out of the stone. It never writes a glyph. Set up by
`RestingCreatureSetup.AddGlyphDroplets` (part of **Build Prefab**).

## Field journal

There is one journal, shown as a two-page spread in two places:

- **The giant slab** in the theater. Left-click it to step up and edit. Its physical stone arrows
  turn spreads while standing nearby or while editing. Esc steps back.
- **Tab, anywhere** the player can walk, opens the same journal as the character's thoughts:
  the giant stone slab itself appears in front of the player, with the same mesh, stone, stone
  controls, bookmark slips and inscriptions as in the theater. Behind it, a flat, unlit patch of
  reflection-space paper, larger than the slab, seeps into the world: its edge breathes, and past it
  the paper breaks into dots that swell outward in shells and fade, like the Bellows' heat haze. The
  dot field turns slowly and each dot spins on its own; a few carry the reflection space's ink
  ([ThoughtSeep.shader](../../Shaders/Meditation/Resources/ThoughtSeep.shader)). The slab is not
  held; it is drawn by its own overlay camera in the main camera's URP stack, kept far below the
  level, so it never clips into walls. The player only works the journal: movement, look, clicks,
  traversal keys and held-creature actions stop, and the crosshair and prompts hide, but the world
  keeps running and shows past the dots. (The controller stays enabled, since many systems treat a
  disabled controller as "no player".) Tab or Esc returns to the world.
  Opening it while carrying a creature turns straight to that creature's page. Tab does nothing
  while sitting, during reflection transitions, cutscenes, or while focused on the slab.
  Showcase scenes that use Tab for their own menus (Asura, Leaf Garden) are skipped. In scenes with the erosion demo (Scene_World's "Erosive Fluid"), Tab opens the journal unless that demo's F9 developer panel is showing (`ErosionDemoControls.PanelShowing`); until 2026-12-05 the demo's presence blocked the journal in the whole scene.

The book has two sections:

1. **Creature pages**, in the order they were unlocked. Picking up a creature or left-clicking it
   adds a blank page for its catalog family (the same family IDs as the exhibits). Nothing is filled
   in for you. Each creature fills a whole spread. The left page has the family sticker, a **Name**
   line and one column of five check boxes (*Can be picked up*, *Left-click interaction*, *Hold
   interaction*, *Special throw*, *Acts differently when held*); each box cycles blank, ✓ and ✗, so
   "tried it, it can't" can be recorded too. The right page ("What it does...") is free writing
   and drawing for that creature. Both pages take ink and stickers of their own.
2. **Notes**, endless free pages. The right arrow on the last spread adds a new pair.

The spread fills the slab's face between the ground and the inscriptions. The journal slab uses its own
copy of the stone with the shader's diagonal hatching turned off, so writing stays readable.
There is no UI layer on the slab: writing, check boxes and stickers sit straight on the stone, and
the controls are stone blocks (the chosen tool's symbol glows the warm colour of the theater's light
switches). Bookmarks are thin slips of the same black stone tucked into the slab's top edge, one per
creature page with its sticker on the face, plus a wider **Notes** slip. Every slip keeps the same
size; with many, they overlap like a fanned stack of cards, later ones in front. They rest low,
the current spread's slips stand a little higher, and hovering one lifts it clear and brings it to
the front (showing the name you wrote, if any). Click to jump to its page. The area that catches
the pointer stays where the slip rests and only reaches up to the raised head, so a lifted slip never
slides out from under the pointer. That area lies in the slip's own plane, inside the slab, not on the
writing's face in front of it; otherwise the camera saw the two at different angles and clicks missed
the visible slip, most of all near the ends of the row.

Use **T** for writing, the **pen** to draw with left click, or the **eraser** to erase with
left click. Click the selected tool again to return to neutral mode, where clicks can move
stickers without typing or drawing. Right click also erases while using the pen. Check boxes work
in any mode. Pages stop accepting text when full.

The black satchel on the right shows in-game creature cutouts for families unlocked as exhibits,
in two columns. Scroll to browse, click a sticker to pick up a copy, and click either page to
place it. Click a placed sticker to move it in any mode, including to the other page.
Right-click or click the satchel to discard a held sticker. Press Esc to cancel a move and
put the sticker back.

Code: [JournalBook.cs](JournalBook.cs) holds the shared data, unlocks, layout, ink and migration;
[JournalSpreadView.cs](JournalSpreadView.cs) builds the spread for both places;
[SlabJournal.cs](SlabJournal.cs) mounts it on the slab and [ThoughtJournal.cs](ThoughtJournal.cs)
on Tab. Touches are reported from `PlayerCreatureCarrier` (carry start) and
`PlayerCreatureInteractor` (left-click interaction).

Outside Play Mode, **Tools > Capstone > Meditation > Unlock All Journal Pages** adds a page for every
catalog family, and **Clear Journal Creature Pages** removes them (anything written on one is kept
as a note). In Play Mode in a new empty scene, **Validate Journal (Play Mode)** runs the journal checks against scratch
folders. In batch: `-executeMethod JournalValidation.RunBatch`, result in `Logs/journal-validation.txt`.

Known limits: new gameplay scripts that read the mouse or keys directly must check
`MeditationController.BlocksPlayerInput`, or they will react while the Tab journal is open. A
creature's notes are limited to its right page; longer notes belong in the Notes section. Drawing
on a creature's right page is saved as `<page id>-notes.png`.

To add a sticker, add its transparent texture and an entry to **SlabStickerCatalog** in
**Assets/Resources**. Use a unique sticker ID, the parent's exhibit ID as **Family Id**, and
a short display name. Several sticker entries can share the same unlock.

A world seat records eligible families within 10 metres when you enter. To adjust or preview this
range in the editor, select a resting creature in Play Mode and use its Discovery Radius and Show
Discovery Range fields. The theater places exhibits in the order they were discovered. Click a
frozen member or the light switch to release the group. Use the fixture to turn the beam back on.
Only its own members freeze when they enter a lit beam. The room resets every visit.

## Implemented roster and grouping

The current catalogs contain **29 unlock families and 37 stickers**. Each row is one unlock
and one exhibit beam. The discovery type must be inside the world resting creature's scan range
when entering. Every sticker in that row becomes available with the same unlock.

| Unlock ID | Discovery type | Initial exhibit | Stickers sharing this unlock |
| --- | --- | --- | --- |
| `birds` | `BirdCreature` | 6 birds | Bird, Bird Bones |
| `bat-bugs` | `CeilingBatBug` | 5 adults, a perch, and a habitat that supports eggs | Ceiling Bat Bug, Bat Bug Egg |
| `sky-spider` | `SkySpider` | 1 spider and its web | Sky Spider, Sky Web |
| `glow-bees` | `GlowBee` | 1 colony with 4 bees, a nest, and nectar flowers | Glow Bee, Glow Bee Nest, Glow Honey |
| `squirrel` | `Squirrel` | 1 squirrel, a nest, 3 starting food items, tree anchors, and a manager | Squirrel |
| `mushroom-tree` | `MushroomTree` | 1 young tree and 1 grown bouncy-cap tree | Grown Mushroom Tree, Young Mushroom Tree |
| `bounce-shroom` | `BounceShroom` | 1 compact specimen that expands through its normal interaction | Bounce Shroom, Expanded Bounce Shroom |
| `water` | `ErosiveFluidDroplet` | 30 droplets | Water |
| `general-asura` | `GeneralAsura` | 1 General that can produce its Blast Core | General Asura, Blast Core |
| `melee-asura` | `MeleeAsura` | 1 specimen | Melee Asura |
| `ranged-asura` | `RangedAsura` | 1 specimen | Ranged Asura |
| `rolling-asura` | `RollingAsura` | 1 specimen | Rolling Asura |
| `fuzz` | `FuzzCreature` | 1 specimen | Fuzz Creature |
| `bellows` | `BellowsCreature` | 1 specimen | Bellows Creature |
| `chameleon` | `ChameleonCreature` | 1 specimen | Chameleon |
| `compost` | `CompostCreature` | 1 specimen | Compost Creature |
| `cistern-snail` | `CisternSnail` | 1 specimen | Cistern Snail |
| `geode-larva` | `GeodeLarva` | 1 specimen | Geode Larva |
| `ore-colossus` | `OreColossus` | 1 natural-size Colossus with its ore and Geode Larva lifecycle | Ore Colossus |
| `goo` | `GooCreature` | 1 specimen | Goo Creature |
| `tentacle` | `TentacleCreature` | 1 specimen | Tentacle Creature |
| `fire-eater` | `FireEater` | 1 specimen | Fire Eater |
| `recycle-flower` | `RecycleFlower` | 1 specimen | Recycle Flower |
| `light-moth` | `LightMoth` | 1 specimen | Light Moth |
| `flash-bloom` | `FlashBloom` | 1 specimen | Flash Bloom |
| `afterglow-pod` | `AfterglowPod` | 1 specimen | Afterglow Pod |
| `corrupt-seed` | `CorruptSeed` | 1 specimen | Corrupt Seed |
| `fire-flower` | `FireFlower` | 1 specimen | Fire Flower |
| `bubble-flower` | `BubbleFlower` | 1 specimen | Bubble Flower |

Supporting objects can appear through the parent creature's behavior without their own unlock.
Webs, bat eggs, bird bones, bee nests and honey, squirrel nests and food, Mushroom Essence,
Fire Bubbles, Trapping Bubbles, Blast Cores, and projectiles have no independent exhibit entry.
Their presence alone does not unlock a parent family. Some have stickers, as listed above.

Geode Larva, Bounce Shroom, Recycle Flower, and Corrupt Seed each have their own unlock even
though another creature can produce them. Detect that creature itself to unlock its exhibit.
The central resting creature is always present. Fire sources and cave harvest items are
outside the current exhibit roster.

Use [ReflectionCatalog](../../Resources/ReflectionCatalog.asset) and
[SlabStickerCatalog](../../Resources/SlabStickerCatalog.asset) as the source of truth when changing
the roster. Update this table when adding a family, changing an exhibit group, or adding a variant.

## Adding a creature exhibit

Most creatures need one prefab and one entry in [ReflectionCatalog](../../Resources/ReflectionCatalog.asset).
The theater places the exhibit automatically.

1. **Start with a working prefab.** The root needs the creature script and its interaction
   collider. Assign the same materials, shader assets, and required references as the world
   creature. If the creature currently exists only in a scene, make a prefab from a configured
   specimen. The Fuzz Creature and Tentacle Creature are examples.
2. **Add an entry in the catalog Inspector.** Use a unique, permanent **Id** such as
   `light-moth`, and set **Creature Type** to the exact C# class name, such as `LightMoth`.
   The type controls discovery and the ID is what the save stores. Keep the ID stable when
   renaming the prefab or script. If the class name changes, update the catalog type.
3. **Set up the exhibit.** Select **Prefab**, assign the prefab, and set **Count** (usually 1).
   **Radius** and **Height** are in metres and define the beam volume. The radius also reserves
   space in the spiral. Allow room for the full group, including its supports, at natural size.
4. **Decide what grants the unlock.** Give the main creature a catalog entry. Supporting
   objects like eggs, webs, bones, and honey can appear or spawn as part of an exhibit without
   a separate entry.

### Creatures with special setup

Use [ReflectionSpace.cs](ReflectionSpace.cs) for exhibits that need a habitat, multiple forms,
or a manager. Existing examples include the five Bat Bugs and their perch, the young and grown
Mushroom Trees, and the Sky Spider and its web. Give new recipe values explicit numbers so
existing catalog assets keep their recipe assignments.

- Set up required materials and dependencies before the creature builds its visuals. Adding
  the script to an empty object skips the prefab's Inspector assignments. That produced pink
  fur and a missing membrane in the original Fuzz and Tentacle exhibits.
- Build any first-frame geometry before registering the creature with the spotlight. The
  spotlight pauses simulation immediately, so visuals that normally appear on the first update
  need an initial setup step. Register each starting group member and any supporting creatures
  that should freeze with it.
- Spawn supports, managers, and descendants in the exhibit's scene so exiting removes them.
  Use the owner's `PhysicsScene` for physics queries. Existing reflection-aware queries can
  also use `ReflectionPhysics`.

### Verify in Play Mode

1. Outside Play Mode, choose **Tools > Capstone > Meditation > Unlock All Exhibits** to preview
   the new exhibit. Check its materials, pose, footprint, and frozen state when you enter.
2. Click its fixture or a frozen member. Check normal movement and interactions. Turn the beam
   back on and check that only its own members freeze inside it.
3. Leave and re-enter. Check that the exhibit resets under its beam and any spawned objects from
   the previous visit are gone.
4. To verify discovery, choose **Clear Exhibit Unlocks** outside Play Mode. Enter from a seat
   with the eligible creature within 10 metres. Check that its exhibit appears and persists
   on a later visit. For grouped exhibits, also check that a supporting object alone does
   not grant the unlock.

Discoveries use Reflection/exhibits-v1.json under Unity's persistent data directory. The journal
uses Reflection/slab-journal-v2.json with a PNG of ink per page in Reflection/drawings.
The first time it loads, an older slab-journal-v1.json (one wide page drawn straight onto the slab)
is converted: each old page becomes a left and right page, its ink cut at the middle and scaled
to the new page width against the top, its stickers kept on their half, and its text flowed onto
as many pages as it needs. Ink that was outside the old writing area is not carried over. The old
files are left in place; delete slab-journal-v2.json to convert again.

Outside Play Mode, use **Tools > Capstone > Meditation > Unlock All Exhibits** or
**Clear Exhibit Unlocks** to change discovery progress without affecting drawings or glyphs.


## Creature unlock sphere

A shattered black sphere above the tablet follows the same creature-family unlocks as the exhibits.
Tune it on ReflectionSpace > Unlock Sphere. The inspector has save-free previews for shattered,
partial, whole, and animated restoration states, plus an isolated editor preview window.
See Docs/ReflectionUnlockSphere.md for geometry, lifecycle, tuning, and verification details.

## Resting creature

Every resting creature is an instance of `Assets/Prefabs/Creatures/RestingCreature.prefab` (`RestSpot`, in
`World/RestSpot.cs`): a Rigidbody root, the stone seat under `Model` (two cubes, `MAT_RestSeat_Stone`, solid on
layer 8) and a hidden `New Rest Marker` glyph (`MAT_RestSeat_Glow`). Rebuild it with Tools > Creatures > Resting
Creature > Build Prefab, which also links it as `GameplayPrefabLibrary.restingCreature`.

- **Placed in a scene:** drop the prefab in. It registers itself with `RestSpotSystem` at Play. In a scene whose
  `ProceduralWorld` is still generating it is held still, then set down on the Ground collider beneath the seat.
- **Spawned:** `RestSpotSystem.AddSpot` instantiates the prefab for seats recorded with F6
  (`Resources/RestSpots.json`, Scene World positions, loaded only with a `ProceduralWorld`), the Hanging Spire landings
  and crown, the Bone Kiln hearth, the sky island altar, and a seat beside the spawn when the scene places none.
  The reflection space's central seat is the same prefab, made fixed.
- **Legacy markers:** `WorldMapRestSites` + `WorldMapRestSite` (from before the prefab) still spawn a prefab instance
  at each marker. Convert them with Tools > Creatures > Resting Creature > Replace Rest Site Markers In Open Scene,
  then save the scene. There are no seat kinds any more; the old `Kind` label (Seat, Hollow, ...) did nothing.

Resting creatures ensure the shared Resources/ReflectionRig prefab exists at runtime when
no MeditationController is present in their scene. Placing the prefab is sufficient; the normal
player/camera and floor are still required for interaction. Existing authored rigs are reused.
World seats stay invulnerable and can be carried; only the reflection return seat is fixed.
Creature > Ignore Carry Size Limit lets other creatures opt out of the pickup size cap.
Resting creatures, Bellows, and Tentacle creatures use this override by default.

The unlock sphere restores bottom-to-top. Each valid discovery restores the next lowest group
of chunks, leaving a broken-egg rim and a missing upper cap. Existing saves reconstruct the
same lower portion immediately. Dense and one-fragment modes both follow this order.
