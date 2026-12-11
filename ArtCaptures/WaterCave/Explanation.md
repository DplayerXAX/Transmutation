# The Water Draws the Cave

## Intent

In the underground of my game the player cannot see the world directly. It has to be revealed by something living. I wanted water that is not a surface to look at but the thing that makes the cave visible.

The cave is completely black and exists only as lines, like a contour map. Five beads of light travel inside water that ignores gravity: up through streams and floating blobs to a black lake on the ceiling, then down again as drops. Where their light reaches the rock, the lines appear. Where the light has passed through water first, the water pushes those lines around, so the rock shows the shape of the water that lit it. The floor is a raked sand garden (karesansui): the rings follow the pillars and the beads, and the ridges are real.

## How it works

**One body of water** (`Field.hlsl`, `Water.shader`). Blobs, streams and drops are capsules in one GPU buffer, joined with a smooth minimum, so they merge on their own. The shader ray-marches this distance field. Capsules are grouped inside bounding spheres, and a ray that misses every sphere stops at once.

**Light inside the water** (`Water.shader`). The glow of a bead is the integral of 1 / distance² along the part of the view ray that is inside water. That integral has an exact answer, `(atan(b / h) - atan(a / h)) / h`, so it needs no second march. Cutting the result into bands gives the toon look.

**Water thickness maps** (`Lens.shader`). Each bead has a small octahedral map, like a shadow map, that stores how many meters of water its light crosses in every direction. The five maps sit side by side in one texture. The rock reads them instead of marching the water in every pixel.

**Line rock** (`Rock.shader`). The rock has no texture and no lit surface. A line is drawn wherever a height value (world height plus noise) passes a whole number; every fourth line is thick. Light does not brighten a surface, it decides how bright and how wide the lines are, and with no light there are no lines.

**The water moves the lines** (`Rock.shader`). The water thickness from the maps is added to that height value, so lines bend and crowd where light came through water. Crowded lines glow, like a caustic. The line width needs the slope of the height value. I work it out analytically (the noise returns its own derivative) instead of using `fwidth`, because the cave is made of small flat triangles and screen derivatives jump at every edge.

**Raked sand** (`SandBed.cs`, `Rock.shader`). On flat ground the height value is replaced by a pattern: eight rings round every pillar, eight under every bead, four along the wall, straight lines everywhere else. One set of rings stops at the outer ring of another. A fine mesh is laid on the floor at run time, and the vertex stage lifts it into a ridge on every line, 0.2 m from groove to crest. The side of each ridge that faces the beads is lit.

**Waves** (`Field.hlsl`, `Lake.shader`). A bead reaching the lake or the floor sends out a growing sphere. Rock, water and lake all measure their distance to the same sphere. On the lake the waves have real height: the shader marches the view ray through the thin layer the waves are in, so a wave in front hides what is behind it. On the blobs the sphere adds a short train of ripples to the distance field.

**Ceiling mirror** (`Mirror.cs`, `Lake.shader`). The camera is reflected through the lake and the scene is rendered a second time, with an oblique near plane that cuts at the water. The slope of the waves offsets the lookup.

**Timing** (`WaterDirector.cs`, `FilmCamera.cs`). Everything is a function of time, with a 20 second cycle for the beads and a 40 second camera path, so the film loops exactly and can be previewed without pressing Play.

## Controls (Play)

| Key | What it does |
|---|---|
| Tab | film path / free look |
| WASD, Q / E, Shift | fly in free look |
| hold left mouse | pull the beads in front of the camera |
| 1 | water on the rock on / off |
| 2 | waves on / off |
| 3 | mirror on / off |
| 4 | toon / clear water |
| 5 | current look / first look (the water draws its own coloured lines) |
| H | show the keys |

## Cost

About 11 to 13 ms a frame at 1080p on an RTX 2060.

## Limits

- The thickness maps reach 22 m and ignore rock, so a pillar can show the effect of water that is behind it.
- In the mirror the water has no refraction.
- The sand ridges are a mesh raised in the vertex stage. Free look is clamped to the cave, there is no collision.
- The pillar positions are written twice, in `SandBed.cs` and in `Rock.shader`.

## Files

| Folder | Files |
|---|---|
| `Shaders` | `Field.hlsl` shared water field, lights and waves; `Water`, `Rock`, `Lake`, `Lens`, `Bead` |
| `Scripts` | `WaterDirector` moves water and light and sets the shader globals; `FilmCamera`; `Mirror`; `SandBed` |
| `Materials` | one for each shader |
