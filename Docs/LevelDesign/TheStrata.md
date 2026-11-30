# The Strata (inhuman megastructure region): look plan

**Status: proposal, not approved.** Revision 2, 2026-11-29. Covers appearance only. The creatures at the end are
ideas; none is implemented. "The Strata" is a working name.

Revision 2 follows owner feedback that revision 1 was too human and too simple: no rooms, stepwells or doorframes.
It is now a heap of unrelated giant masses stacked over one another, tied by giant pipes. It is mostly outdoors,
runs a long way up and down, and is meant to be hard to cross.

## Where it goes

Scene_World, above and around the tower-ruin plateau round the Hanging Spire (`WorldMapTerrain.SpireSpot` =
(0, 250), plateau about 30 m, spire crown about 100 m). The map's north edge is z = 320; the top layer overhangs it.
The inner-world cavern under the map runs from about -33 to -65 m.

| Layer (bottom to top) | Footprint x, z (m) | Height (m) | What it is |
| --- | --- | --- | --- |
| Footing drum | -120..-60, 255..290 | 70 to 115, hovering | Dark iron cylinder with vertical ribs |
| Rib tower | -105..-35, 245..290 | 150 to 262 | Pale concrete block, ribbed every few metres, broken bottom edge. Sits over the drum |
| Lattice | 60..150, 230..275 | 120 to 240 | Open steel truss like a radar array. Climbable, exposed |
| Shelves | three slabs between -60 and 280 | 248 to 334 | Thick slabs stacked offset, each overhanging the last, conduits hanging under them |
| The Lid | -160..240, 235..330 | 360 to 400, spikes to about 430 | A vast ribbed slab over almost everything. Hung machinery and an upside-down cooling-tower shell hang from it |
| Pipes | between layers and into the ground | -65 to 400 | 15 to 20 m wide, flange rings every 20 m or so |

Pipe routes: ground (west of the plateau) to the drum; rib tower to the lid; rib tower across to the lattice at
200 m; lid down to the lattice; lattice down through the plateau into the cavern; top shelf down to the lower land
east of the plateau and on into the cavern. One broken stub hangs in the air.

## Visual rules

1. **Nothing human.** No doors, windows, stairs or railings. The smallest feature is a rib or rivet row about 4 m
   apart. Footholds are accidents: ribs, flanges, cable trays, broken edges.
2. **Each layer a different thing.** Drum, rib tower, lattice, shelves, lid: they don't match and they overhang each
   other. Something always hangs from an underside.
3. **Up and down.** From the cavern at -65 m to over 400 m. Pipes connect the surface to the inner world, so going
   down is a route as much as going up.
4. **Hard to cross.** Gaps of 25 to 40 m between layers, no walkable path from bottom to top. The ways up are
   pipes, the lattice, cables, drafts and creatures.
5. **Etched plates.** Pale concrete layers and dark iron layers, both with line hatching to match `TerrainLinesLit`'s
   white-line ground. Rust at the joints. Undersides almost black.
6. **Sky light only.** No built lights. Light comes through the gaps and from creatures.
7. **Distance read.** From the spawn (about 450 m) a dark vertical heap on the north horizon, taller than the ring
   mountains, top lost in haze (`AerialPerspective`).

Most of the region is outdoors. The few interiors are the inside of a broken pipe, a drum, or the gap between two
slabs: big, empty, lit from one end.

## References

| Reference | What to take |
| --- | --- |
| Lorn's Lure, MEGANAUT (Rubeki Games) | Machinery hanging from above, riveted walls dwarfing the player, pipes into the dark |
| BLACKSHARD (Redlock Studio) | Blocks hanging over vast drops, masses floating over each other |
| Bleak Faith: Forsaken (Archangel Studios) | Towers on towers fading into haze, the gap between slabs as a space |
| Armored Core VI (FromSoftware) | Structures sized for machines, layered wreckage |
| Scorn (Ebb Software) | A mass with no human logic |
| NaissanceE, Rain World | Light picking out the way; creatures that own the structure |
| Duga radar, Bagger 288, CMS detector | Lattice, booms and conduits at an inhuman scale |
| Tokyo underground flood channel, cooling towers, Oberhausen Gasometer | Infrastructure nobody is meant to see; shell and drum shapes |
| Piranesi, Hugh Ferriss | Etched line look; massing read as silhouettes in haze |

A block-built look study is in `Scene_Structure`, described in [the Strata shaders README](../../Assets/Shaders/Strata/README.md).
After owner feedback on it (2026-11-29), the direction moved away from the layer stack above. It is now geometric,
impossible, brutalist concrete (no iron lattice, pipes or cables). Repeating module types sit far apart across a
field with volume in every direction, stacked in tiers up to about 1.2 km, and spans and vertical shafts join them
on shared levels. The far masses fade into the haze so the
field has no visible end. The layer table and pipe routes above are kept as the earlier proposal.

The mood board (images with credits, a side view and a map view to scale) was shared as a private artifact with
the owner.

## Creature ideas (not implemented)

Follow the design guide: discovery first, LMB/RMB only for creature actions, held and world LMB mean roughly the
same thing. Since the structure is hard to cross, creatures are the way across or the danger in it.

| Creature | Role | Movement idea | LMB (held / nearby) |
| --- | --- | --- | --- |
| Plumb Spinner | Help | Hangs from undersides on a straight thread, reeling between layers | Held: shoots a thread to the underside under the crosshair and reels you up. Nearby: grab its thread and ride it |
| Drift Ray | Help | Huge slow flyer on a fixed spiral round the heap; its back is a moving platform | Nearby: pet it to make it hold still for a few seconds (not carryable) |
| Conduit Worm | Hazard and help | Travels inside the giant pipes from the lid to the cavern, pushing a wall of air | None. In a broken pipe when it passes, you are blown up or down it; in its way, you are knocked out |
| Bellows | Hazard and help | Lung in a pipe or shell mouth. Breathing out is an updraft; breathing in pulls you in | Held pup: a puff that pushes you (small double jump). Nearby: makes it breathe out early |
| Ledge Shrike | Attacks | Perches under ribs and flanges, dives at a climber's hands so you let go | None. Feeding it, or carrying a Ceiling BatBug, makes it leave you alone |
| Rust Ticks | Changes the space | Swarm that eats rust; its trails leave clean, grippy, climbable metal that changes over time | Nearby: drop remains on a surface and they gather there, opening a new trail |

Existing creatures that fit: Ceiling BatBug on undersides, SkySpider webs across the gaps, birds round the lattice,
FuzzCreature chains along cables.

## Open questions for the owner

- Is a top near 430 m right, or should it go higher and vanish into the haze?
- Should the pipes really reach the cavern, as a second way between the surface and the inner world?
- Built by code like `HangingSpire` (no scene edit), or authored as prefabs placed in the scene?
- Dead wreckage, or a machine that still runs (a slow turning part, sound, drafts)?
