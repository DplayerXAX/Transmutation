# The Strata: Scene_Structure and block shaders

This is a look study of the megastructure region planned in [TheStrata.md](../../../Docs/LevelDesign/TheStrata.md).
It is a field of giant brutalist concrete masses floating all around the player. They are far apart and joined by
spans on a shared rhythm, so in the haze you cannot see where the field ends. It lives in its own scene,
`Assets/Scenes/Scene_Structure.unity`, and is not in Scene_World yet.

Revision 2 changed the direction after owner feedback. Revision 1 was a single stack of masses: too modern (iron
lattice, pipes, cables) and too flat. Revision 2 is geometric and impossible, all concrete, with volume and large
open space in every direction.

## How it is built

Everything is made from Unity's primitive cube, one GameObject per block, with no procedural meshes.
`Assets/Scripts/Editor/StrataStructureSetup.cs` builds the scene. Use **Tools > Capstone > Strata**:

- **Build Scene_Structure** makes the scene, the player, the sun, the sky and the fog. It refuses to run if the
  scene already exists.
- **Rebuild Structure (Open Scene)** deletes the `Strata Structure` root, builds it again and moves the player back
  to spawn. Anything edited by hand inside that root is lost. The layout is seeded, so a rebuild gives the same
  result.

The field is built in four parts.

1. **Shapes from blocks.** Everything is a cube, but helpers combine cubes into other shapes:
   - **Prism:** a regular 8-, 12- or 16-sided polygon made of `sides / 2` crossing bars. Their union is exactly the
     polygon, and the bars' vertical edges fall on its corners. This gives octagons and near-circles.
   - **Ring:** a flat ring of straight segments whose outer corners meet.
   - **UprightRing:** the same ring standing on its edge.
   - **Spirals:** steps turned a fixed angle and raised a fixed height each time.
2. **Modules.** There are 17 brutalist segment recipes in three families.
   - **Square:**
     - **Monolith:** a tall slab with black slots and ledges. Sometimes it leans.
     - **Hanging Ziggurat:** a stepped pyramid hanging point down.
     - **Slab Stack:** long slabs stacked crosswise.
     - **Portal:** a square frame in the air.
     - **Holed Cube:** a huge cube whose sides are blank, or have one big square opening or one tall slot.
     - **Buttress Wall:** a long wall with a row of fins.
     - **Setback Tower:** tiers that shrink as they rise.
   - **Round, ring and spiral:**
     - **Round Tower:** stacked drums of different radii.
     - **Halo:** a flat ring round an octagonal hub, joined by spokes.
     - **Circle Gate:** a giant ring standing on its edge.
     - **Spiral Ramp:** a round core wound by a giant helical ramp, broken into runs (see stair breaks below).
     - **Twist Tower:** square or octagonal slabs stacked with a steady twist.
     - **Stepped Bowl:** a floating amphitheatre, open to the sky.
     - **Silo Bank:** a cluster of round silos.
     - **Stepped Dome:** upright, or hanging upside down.
   - **Hollow (interiors):**
     - **Hollow Chimney:** a round shaft 450–820 m tall with doorways at the bottom and gaps higher up. Inside are a
       ramp winding up the inner wall, bridges across the shaft, inner ledges, a core hanging from high up and
       floating blocks.
     - **Hollow Hall:** a huge broken hall with paneled walls with gaps and a roof with holes that let light in.
       Inside are a forest of columns (some hang short of the floor), floating mezzanines and a mass hanging from
       the roof.
   - **Stair breaks:** both winding stairs (the Spiral Ramp and the ramp inside the Hollow Chimney) come in runs of
     3–7 steps. Then there's a gap: usually a short one of 1–2 missing steps (a jump), and about a third of the
     time a long one of 5–10 missing steps (a storey or more of nothing). So nobody can just walk to the top: the
     long gaps need another way up. The rules live in `StairBreaks`.
3. **Field.** A 7 x 7 grid of 310 m cells covers about 2 km x 2 km.
   - Each cell holds a base module, jittered and at a random height. About 28% of cells are left empty for big open
     space.
   - **Tiers:** a cell may stack a second module above its base (60% chance), then a third (40%). Each is lifted
     60–240 m clear of the one below and nudged sideways. Tiers stop near 1.2 km, but a colossal top tier can still
     reach about 1.9 km, where it is lost in the haze.
   - **Vertical shafts:** stacked tiers are tied by one to three square shafts with the same section as the spans,
     ribbed every 30 m with dark collars. They run up from the top of each mass into the underside of the one above.
   - **Hanging pylons:** about 30% of the floating masses hang a long pylon, square or octagonal, 80–400 m down,
     ending in a weight. About a third of those reach all the way to the ground as legs.
   - Each module gets a size class: small 0.6x (22%), medium 1.15x (44%), large 1.7x (26%) or colossal 2.5x (8%).
   - Up to four small fragments float near each module (cubes, octagon stubs, small rings) to give the masses a
     scale.
   - The centre cell always holds a Holed Cube floating about 310 m above the spawn.
   - Walk-in examples at their recipe size: a grounded Hollow Chimney in cell (1, 0), just east of the spawn, and a
     grounded Hollow Hall in cell (-1, 1), to the northwest.
   - A **colossal ring**, 700 m in radius, floats 470 m up over the whole field, and a second one, 520 m in radius
     and turned against the first, floats 990 m up. They read at every distance and mark the height.
4. **Connections.** There is one repeating rule, horizontal and vertical:
   - The strata levels are every 90 m from 100 m to 1.2 km.
   - Modules in neighbouring cells (any tier) that both reach a level may be joined there. Each pair of modules gets
     at most two spans, and each pair of cells at most three.
   - Stacked tiers in the same cell are joined by the vertical shafts above.
   - Every span has the same 28 x 18 m cross-section, dark collars, a black underside slot and ribs every 30 m.
   - Long spans hang a counterweight.
   - So spans line up at the same heights across the whole field.

The current seed gives 53 modules (14 second tiers, 4 third tiers), 30 spans, 35 vertical shafts and about 4,400
blocks. Monoliths reach 680 m, chimneys 820 m and spiral ramps 620 m. The ground is one 4.2 km block using the
world's `MAT_World_Surface` (TerrainLinesLit). The player starts on the ground near the centre.

To change the look, edit or add module recipes and their weights in `ModuleTable`. To change the spread, edit
`CellSize`, the 28% empty-cell chance and `PickScale`.
To change the rhythm, edit `Levels` and the span size.

## Shaders (`Capstone/Strata/*`)

All of them are made for unit cubes. Most blocks are upright. Circle Gate segments are rolled, so their streaks
follow the segment instead of falling straight down. The shaders read the block's scale from its matrix, so **never mark the
blocks static**: static batching bakes the scale away and breaks the panels, the edges and the streaks.

**Monolith** is used for the two concrete materials, `MAT_Strata_Monolith` (pale) and `MAT_Strata_MonolithDark`.
It is brutalist concrete that is not quite real:
- Board-form panel joints (32 x 16 m) and tie holes, in each block's own frame.
- Dark rain streaks hanging from the top of each block.
- Stepped light with hatching in the shade.

It also has impossible touches:
- Light runs through the panel joints in slow waves across the whole field.
- Faint bands climb through every block.
- Undersides glow softly, as if lit from below by nothing.

**Void** (`MAT_Strata_Void`) is used for openings, slots and bands. A block becomes a hole: near-black faces with
motes deep "inside" that shift with the view and drift upward. Placing a thin Void plate on a concrete face reads
as a deep opening.
- Its oil tint is set to 0. Post-processing turns even a trace into loud rainbow bands.

**Pale, Flow and Ghost** are from revision 1 (semi-white mass, conduit swells, see-through film). They are kept as
shaders but are not used in the scene, and their materials were removed.

`StrataCommon.hlsl` holds the edge and line helpers. `StrataPasses.hlsl` holds the shadow and depth passes. Lighting
and haze come from `World/LineWorldLighting.hlsl`, the same code the terrain shader uses. The builder creates any
material that is missing and keeps existing ones, so hand tweaks survive a rebuild.

Atmosphere: the black QuietLines sky, with dark linear fog from 200 to 1550 m. Each material's own haze uses the
same dark colour and is reapplied on every build. So far masses become dark silhouettes and the field has no
visible edge. In this scene only, the player camera's far clip is overridden to 1800 m (the prefab keeps 1000 m), so
the upper tiers stay in view.

## Verify

1. Run **Build Scene_Structure**, or open the scene and run **Rebuild**. Check the console has no shader errors.
2. Press Play. Look around from the ground: there should be masses in every direction and overhead, with open
   space between them, and the far ones fading into black.
3. Walk east from the spawn into the Hollow Chimney through a ground doorway and look up. Then go northwest into
   the Hollow Hall.

## Known limits

- This is a look only. There are no creatures or climbing routes, and most masses cannot be reached from the
  ground.
- Spans run straight between module centres and are clipped to the module bounds. A span can cross the corner of a
  third module.
- Shadows only reach as far as the URP shadow distance, so far masses cast none.
- About 4,400 blocks, all unbatched, seen out to 1.8 km. Play mode ran at about 100 fps in the Editor on this
  machine, which is not a profile. A full game build would want culling or merging.
