# Control hints

The game's only on-screen teaching of controls, made the same way as region titles: droplet creatures write the
hint. Unlike a region title (fixed to the camera), a hint is a **sign standing in the world**: it stays where it was
written and does not turn to follow the view. Used in `Scene_World` and `Scene_Tutorial` (see [TutorialCave/README.md](../TutorialCave/README.md)).

## The pattern for every tutorial hint

Every control hint in the game is a `ControlHintZone` from one prefab, `Assets/Prefabs/Gameplay/ControlHintZone.prefab`
(a zone box + its in-world signs). To add one:

1. **Tools > Capstone > Control Hints > Add Hint Zone At Scene View** (or drag the prefab in). It lands under the
   Scene view centre with one `wasd` sign.
2. Select it. In the Scene view:
   - **Gold box** = the zone. Drag its face handles to size it. The label says what it does: entering the box
     writes the signs (after `settleTime`), leaving it scatters them.
   - **Gold lines** = each sign's glyph, exactly where and how the droplets will write it.
   - **Cyan frame + arrow** = the sign's front; the arrow and the small ball show where a reader stands and which
     way they look. Move a sign with its move handle; turn it with the **cyan ring**.
   - Each sign is labelled with its glyph, whether it triggers once, its dismiss rule and its facing.
3. In the inspector, per hint: `glyph` (table below), `letterHeight`, `dismissOn`, `triggerOnce`.

Gizmos are drawn for every zone at all times (brighter when selected); the handles appear when it is selected.
Scene_Tutorial's hint zones are instances of this prefab (made by `ControlHintSetup.Create`).

## Behaviour

- `ControlHintZone` is a box (`size`, centred on its object). While the player is inside it (after `settleTime`,
  0.5 s), each of its hints is written at its own spot by `DropletChoir.SummonSign`. When the player leaves, the
  signs scatter and evaporate. With `triggerOnce` (on by default, and on for every tutorial sign) a sign is written
  only the first time; coming back does not write it again. Turn it off to have it written on every entry.
- In `Scene_World`, droplets condense and gather at twice the usual speed. Each glyph reaches Hold about 2.35 s
  after writing starts, including when an existing sign changes glyph. The zone's `settleTime` and the glyph's
  hold timers still use their authored values.
- A hint's `dismissOn` makes it go away for good once the player has done that action, at any time in this session
  (inside the zone or not):
  - `PickUpOrThrow`: the player has carried something (`PlayerCreatureCarrier.CarriedCreature`). A throw always
    starts with a pick-up, so a pick-up counts.
  - `Interact`: a left click reached something (`PlayerCreatureInteractor.Interacted`: a held creature's use, a
    creature under the crosshair, skate shoes).
  - `None`: it goes only when the player leaves.
- `keepWritten` (2026-12-07): once written, the sign stays standing. Leaving the zone does not scatter it, so a
  tutorial sign can be looked back at.
  - An optional `clearOnLanding` box clears the zone's signs for the rest of the run when the player is grounded
    inside it. The Hollow beacon uses this to stay visible from the entrance until the player lands on D6.
  - It is taken down only while the player is farther than the zone's `keepRadius` (70 m), to save the droplets'
    cost, and written again when they come back.
  - It overrides `triggerOnce` after the first writing. A dismiss action still removes it.
  - All Tutorial Hollow signs use it.
- `changeTo` (2026-12-08): one sign that changes instead of two side by side. Once the hint's own glyph has formed
  and held `changeAfter` seconds (default 1), its droplets shift into `changeTo` with the choir's usual gather
  (`DropletChoir.Show`): droplets already in the glyph glide to new places, spare ones fade out over 1.5 s, missing
  ones come in from the cloud. With `changeBackAfter` above 0 it changes back after that long, and so on in turn; 0
  (default) keeps `changeTo`. The sign is summoned with enough droplets for the larger of the two glyphs. The rest
  room's sign uses it: `reflect`, then `mouse:left`.
- Each hint has `triggerOnce`, `localPosition` (zone space), `readerYaw` (the way a reader looks while reading it) and
  `letterHeight` (one letter's height in metres; a key is about 1.7 letters tall).

## Glyphs (`ControlGlyphSource`)

Items separated by spaces, laid out left to right, and an optional caption after `|`:

| Item | Draws |
| --- | --- |
| `wasd` | W A S D keys in their keyboard shape |
| `key:LABEL` | one key with its label (`_` = space) |
| `bar:LABEL` | a long key (the space bar) |
| `plus` | a plus sign |
| `mouse:left` / `mouse:right` | a mouse with that button filled in |
| `inventory` | four hollow inventory circles labelled 1, 2, 3, 4, with a downward selection triangle above 1 |
| `mouse:wheel` | a mouse with its wheel filled in and up/down scroll arrows |
| `reflect` | the reflection sign, no words: a solid bottom half-disc (what is already whole), a free filled dot in the centre (the player) and a top half shattered into solid triangle and quad shards that fly outward (what is not gathered yet). About 870 droplets at letter height 0.42, so a summoned sign may now use up to 900 (was 700) |
| `...|TEXT` | caption under the items (DropletGlyphs font: A-Z, 0-9, `. ! ? - : / +`) |

Examples: `wasd`, `plus key:SHIFT`, `bar:SPACE`, `mouse:right|PICK UP / THROW`.
`inventory mouse:wheel` is the caption-free inventory hint in Scene_Tutorial's second area (B).
It uses the same droplet signs and trigger-once behaviour, and disperses when the player leaves the zone.
The mouse wheel cycles slots; keys 1–4 also select those slots directly. Key 5 selects the optional tool slot when present.

## Setup

Use the prefab (see the pattern above). A bare `ControlHintZone` also works: it adds `ControlGlyphSource` itself. The droplet
material is `Resources/GlyphCreatures/MAT_GlyphGold` unless one is assigned. Selecting the zone shows its box,
each sign's spot and its reading direction.

## Verification

Checked in Play mode in `Scene_Tutorial` (2026-12-01): area A's three signs write and hold (about 300 to 390
creatures each, merged surface under 1 ms each), scatter when the player moves to area B; area B's two mouse signs
write, the right-click one scatters after a pick-up, the left-click one after interacting with a creature. After the
prefab change: walking A -> B -> A did not write area A's signs again (trigger once). The Scene view gizmos and handles
compile but were not checked by eye.

Inventory hint (2026-12-03): compiled successfully; checked the existing keyboard/mouse glyphs and new inventory/wheel
glyphs for valid strokes. In Scene_Tutorial Play mode the new hint reached Hold with 363 glyph droplets; an isolated
camera capture confirmed readable numbered circles and wheel arrows. A full walkthrough of its placement remains unverified.
The downward selection triangle above 1 was subsequently checked in the liquid-sign preview (380 glyph droplets).

## Known limits

- What the player has done, and which trigger-once signs were written, is remembered for the session only, not saved.
- Handles assume the zone object is not scaled.
- Signs are not hidden behind other things specially; place them in open air.
- Only the items above exist; other keys use `key:LABEL`.
