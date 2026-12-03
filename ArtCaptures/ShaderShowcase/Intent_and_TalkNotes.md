# The Water Draws the Cave

## Intent (draft)

In the underground of my game, the player cannot see the world directly; it has to be revealed by something living. I wanted an effect where water is not a surface to look at but the instrument that makes the cave visible. The cave is completely black and exists only as ink lines. Five beads of light travel inside gravity-defying water, up through streams and floating blobs to a black lake on the ceiling, and fall back as drops. As their light leaves the water, the thickness of water it crossed is projected onto the rock as coloured contour lines, so the water continuously draws a map of itself on the world around it, while the ceiling lake holds the whole scene upside down.

## Talking notes (live demo, about 3 minutes)

Play Scene_ShaderShowcase. Let the film path run, then press Tab for free look. Switch each part off and on while explaining it.

1. **One water (no key).** Blobs, streams and drops are capsules in one GPU buffer, joined by a smooth minimum, so they merge on their own. The shader ray-marches this field once. Each group has a bounding sphere, and rays that miss every sphere stop at once.
2. **Light inside the water (key 4 toon / clear).** Light scattered toward the eye is the integral of 1/d^2 along the part of the view ray that is in water. It has an exact answer, (atan(b/h) - atan(a/h)) / h, so it needs no second march. Cutting that value into bands gives the toon rings.
3. **The water draws on the rock (key 1).** Each bead has a small octahedral map, like a shadow map, that stores how many metres of water its light crosses in each direction. The rock reads the map and draws a line wherever the thickness passes a step. fwidth keeps the lines the same width on screen. Marching this in every rock pixel instead was part of a first version that took about 215 ms a frame on an Intel integrated GPU; after this map, ray culling and a smaller mirror it takes about 61 ms.
4. **Ink rock (no key).** The cave mesh is made from a noise density with surface nets. Its strata lines get thicker with light: light is drawn as line width, like engraving.
5. **Waves (key 2).** A bead reaching the lake or floor sends out an expanding shell. Rock, water and lake all test their distance to the same shell; on the lake it also bends the reflection.
6. **Ceiling mirror (key 3).** The camera is reflected through the lake plane and rendered again, with an oblique near plane cutting at the water. Ring slopes offset the lookup.
7. **Conducting (free look, hold left mouse).** Beads gather in front of you; all lines and colours follow, since every material reads the same lights.

Known limit to admit if asked: the thickness map stops at 22 m and ignores rock, so a pillar can show lines from water behind it.
