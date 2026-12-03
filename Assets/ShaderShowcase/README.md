# Shader Showcase (Scene_ShaderShowcase)

A standalone scene for the computational drawing / shader class: a black cave that is only drawn where light reaches it,
and the light is carried, bent and recorded by water. It shares ideas with the game's water, ceiling mirror and cave
lights but none of their code, so this folder plus the scene can be handed in alone (Unity 6000.3, URP 17, with depth
and opaque textures; Input System).

## What happens

Five beads of light go round every 20 s: up the streams through three blobs, across the black lake on the ceiling, down
as a drop, back into the first blob. Reaching the lake or the floor sends out a wave of light. Film path: 40 s, loops.

## Keys (Play)

Tab film path / free look, WASD + Q/E + Shift fly, hold left mouse (free look) to conduct the beads, H key list.
1 projected lines, 2 light waves, 3 mirror, 4 toon / clear water: switch each technique off to explain it.

## Parts

- `Scripts/ShowcaseDirector` moves water and light (a pure function of time) and sets the globals.
- `Shaders/Field.hlsl` the shared water field, lights and waves.
- `Lens` water thickness maps; `Rock` line rock and projected water contours; `Water` ray-marched water lit from inside;
  `Lake` + `Scripts/Mirror` the ceiling mirror; `Bead` the beads.
- `Editor/ShowcaseBuild` rebuilds the scene and `Generated/` (overwrites only those).
  Tools > Capstone > Shader Showcase > Render Film writes `ArtCaptures/ShaderShowcase/ShaderShowcase.mp4`
  (1080p, 30 fps, 40 s) from the open showcase scene.

## Limits

No physics and no player; free look is clamped to the cave, not collided. In the mirror the water skips refraction and
rock occlusion. The water maps ignore rock, so a pillar can show lines from water behind it.
