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
1 the water's drawing on the rock, 2 light waves, 3 mirror, 4 toon / clear water: switch each technique off to explain it.
5 kneaded rock lines (the look since 2026-12-09) / the first look, the water's own coloured lines on top.
Enter walk as the game's player / the film camera (once the player is in the scene, see Walking in the cave).

## How the water shows on the rock

First look: the rock had its ink lines, and each bead's water map drew a second set of coloured contour lines over
them. Daniel (2026-12-09): beautiful, but two sets of lines on top of each other are too busy; knead them into one,
towards a caustic. Now the water moves the rock's own lines: the meters of water a bead's light crossed are added to
the height the rock lines are drawn from, so the lines bend, wind and crowd round the water's shadow, and there is one
set of lines. Where the push squeezes extra lines into a meter of rock, light gathers (the bead's colour, a filled
glow, since lines that close are too thin to draw), and lines in the water's light take the bead's colour. Key 5
slides between the two looks in about 1.4 s. On the Rock material: `kneaded: meters the rock lines move per meter of
water` (0.9), `how soon squeezed lines start to glow` (0.9), `glow where the lines are squeezed` (2).

The rock's lines changed with it (2026-12-09, same key 5). First look: every line alike, and up to 0.62 of the gap
wide in strong light, which striped the pillars black and white and made the rock the brightest thing after the beads.
Now they are drawn like a map: every 4th line (`every n-th rock line is a thick one`) is thick and takes most of the
light, up to 0.36 of the gap (`thickest line`); the lines between stay thin; more light brings in finer lines instead
of wider ones; and no line is wider on screen than a pen (`widest thin line on screen`, 0.008 of the screen height,
thick lines 1.7 times that), so the floor, where the height hardly changes, has lines and not patches. The lines are
dimmer too (`brightness of the rock lines`, 0.55), so the highlights belong to the water. Far away only the thick
lines are left, and lines closer than about 4 pixels fade into the grey they would add up to.

The new look works out every slope itself (the noise's slope in closed form, the water map's from two more samples a
little to the side along the rock) and never asks the screen for one (`fwidth`). The cave is a mesh of small flat
triangles, and a screen slope jumps from one triangle to the next: line widths, the fading of close lines and the
glow all came out stepped and blocky while they were taken from it (Daniel, 2026-12-09: fix the jagged edges). The
water map is read as a smooth surface (cubic b-spline, 4 samples). Smoothing the map itself in a second pass was
tried and changed nothing visible, so it is not there. Left over: a few ragged line ends where a bead is very close to
the rock and the lines are at their closest (top left of `relief/still_5.png`).

## Tried on the map lines and taken out again

Daniel (2026-12-09) found the terrain lines still not interesting enough, looked at these, and preferred the plain
lines above. All of it is out of the code and its stills are deleted; listed so nobody tries the same again:

- drawing: brush strokes (lines that swell, thin and break off), steps (the rock lit under every thick line, fading
  to the next), dashed thin lines;
- colours: black lines on rock that takes the bead light, and Scene_World's underground colours (`MAT_World_Inner`:
  indigo rock, cyan to violet lines);
- thinner lines (half and a quarter of the width) in the underground colours.

## Black rock

Daniel (2026-12-09): the rock between the lines is pure black, only the lines carry light. On the Rock material,
new look only: `rock brightness` (`_rockBase`), 0 = black (set), 0.06 = the grey it was.

Tried with it and taken out again (Daniel kept only the black): a rugged rock surface from noise in space, in place
of a normal map (the rock is drawn without textures). The lights saw its slope as the rock's normal and the lines
climbed over its ridges. Mild, it only made the lines shiver; strong, it broke them into crumbs on the floor and
the ceiling.

## The floor as raked sand (trial)

Daniel (2026-12-10): the rock looks strange but still messy; try a dry garden (karesansui). Where the rock lies flat
(new look only) the height lines give way to furrows: eight rings round the foot of every pillar, eight round the spot
under every bead of water, four along the wall, straight furrows everywhere else that simply stop at the outermost
ring, which is one of the thick lines. Walls and pillars keep their height lines. On the Rock material:
`raked sand` (`_rakedFloor`), 1 = on, 0 = height lines as before.

Second round the same day (Daniel: every place the water hangs over should be a centre, and the rings should stay
round over the floor's ups and downs):

- The rings under the water follow the beads (`_beads`, x and z only) and move with them.
- Everything is measured in the plan, so a ring is a true circle seen from above whatever the floor's height does.
  Slopes now count as floor until they are nearly walls (`normal.y` 0.26 to 0.4), so the rings run over the terraces'
  risers unbroken.
- The water moves the sand much less than the rock (`sand push`, `_rakedKnead`, 0.15;
  1 = as much as the rock), or the rings, which now sit right under the water, would not stay round and the straight
  furrows between them would not stay straight.
- Third round (Daniel: the gaps between the rings do not look like a dry garden). Two things were wrong there: where
  two sets of rings met, the nearer centre won and cut the other set off along a seam, and the furrows in between
  were bent by the water (0.45 then). Now the distance to "the nearest centre" is one soft minimum over all pillar
  feet and beads (`soft`, 0.5 m, in `raked`): near one centre the rings are plain circles, between two close ones the
  outer rings flow together and go round both, as rings are raked round a group of stones. No seam is left.
- Where sand turns into rock the two sets of lines used to be mixed and crowded into speckle. That strip is now left
  dark, like the edge of a sand bed.

The pillars' places are written into `Rock.shader` (`PILLARS`), copied from `ShowcaseBuild.Pillars`: change both
together. Rendered with `LookStillsBatch` (the stills of these rounds were replaced by the anamorphic ones below; no shader errors, 10.6 to 11.9 ms a
frame at 1080p on the RTX 2060) and looked at as stills only: the rings read as rings and the speckle at the wall
feet is gone, the dark strip there is uneven in places. After the third round the rings are clean circles, close
sets share their outer rings and the furrows between sets are straight. Not seen in motion.

## Rings under the water as an anamorphic painting

Daniel (2026-12-10, with a picture of a Felice Varini installation): the rings still did not allow for the floor's
ups and downs; he wants that perspective illusion, and the rings on the pillars looked untidy.

- **What it is.** The rings under the beads are no longer measured in the plan. A ring is a cone round the line from
  a viewpoint to the ring's middle (the floor under a bead), so from that viewpoint every ring is a perfect circle,
  and it is painted on whatever rock lies behind it from there: floor, steps, pillar feet, walls (`anamorphic` in
  `Rock.shader`; only rock that faces the viewpoint is painted). Eight rings, 3.3 m across at the middle's own
  distance.
- **Where two sets overlap** the first bead's set is whole and the other stops at its outermost ring, so every edge
  is a piece of a circle. Flowing the sets together (as the pillar feet's plan rings still do) made ovals of them.
- **The viewpoint** is set by the Director (`_ringEye`, `_ringCentres`):
  - as set (`ringEyePinned` off), it goes with the camera, `ringEyeTrail` (0.4 s) behind. The rings are circles from
    wherever the camera is; while it moves they lean a little and slide over the rock, and close when it rests.
    With 0 they are always perfect and no longer look painted on.
  - pinned (`ringEyePinned` on), it stays where the film's camera is at `ringEyeTime` (7.5 s), like the real
    installations: the circles only close from that place and fall apart into long bent stripes from anywhere else.
    Tried first and not kept as the setting: the film passes that place once in 40 s and the rest of the time the
    floor looked messier than before.
  - `anamorphicRings` off: no such rings; the floor is pillar-foot rings, wall rings and straight furrows only.
- **Pillars.** Near a pillar (within about 3 m, in the plan) the height lines hardly bend any more: even rings up
  the shaft (`even pillar lines`, `_pillarCalm`, 0.85; 0 = as wobbly as the walls).
- **Checked** as stills only, on the terraced floor (no shader errors, about 12 to 13 ms a frame at 1080p on the RTX
  2060; the stills were removed when the floor became a sand bed, `LookStillsBatch` writes them again with
  `anamorphicRings` on, the pinned ones included). Not seen in motion: how the rings slide while the camera moves.
- **Not kept as the setting** (Daniel, the same day): seen level the upright circles looked odd. See the sand bed
  below; `anamorphicRings` is off.

## The floor as a sand bed

Daniel (2026-12-10, after the anamorphic rings): seen level they still looked odd; rather make the ground itself rise
and fall like a dry garden than be rugged.

- **The cave's floor** (`ShowcaseBuild.Rock`) is no longer terraces with small bumps. It is a sand bed: long low
  swells (0.3 m up and down over about 14 m), a little higher towards the walls, and a 0.3 m mound round every
  pillar's foot. Walls, ceiling and pillars are as they were. The furrows themselves are still drawn lines, not
  shapes in the mesh: its cells are 0.4 m, about the distance between two furrows.
- **The mesh was rebuilt in place** with `ShowcaseBuild.CaveBatch` (`Generated/ShowcaseCave.asset`, same asset, so
  the scene file is not touched; 28542 vertices). The floor under the lights' ground point is kept at the
  Director's `floorY` (-0.05) by `BedLift`. `Build` makes the same cave from scratch.
- **The rings lie on the sand again**: measured in the plan, so they are true circles on the ground and plain
  ellipses seen level. Eight round every pillar's foot (counted from where the flared foot meets the sand) and eight
  under every bead. Where two sets overlap, the first is whole and the other stops at its outermost ring, pillars
  before beads. The Director's `anamorphicRings` is off; on, the rings under the beads are painted from a viewpoint
  as described above (on the smooth bed that makes far less difference than it did on the terraces).
- **The furrows rise and fall** (Daniel, the same day: the raked ripples must have relief). Two steps:
  - First they were only shaded on the flat floor: the rock's direction tipped the way a ridge would tip it, the
    flank facing most of the beads' light glowing beside the line, the line's other half dimmed. Daniel could not
    see any relief in that. The shading is still there, on top of the real ridges.
  - Now they are real. The cave's mesh cannot hold them (0.4 m cells), so the Director lays a fine mesh on the
    floor at run time (`SandBed.MakeMesh`: a disc of 6 cm squares, 5 cm above the bed, marked by uv.x = 1; a hidden
    object with the cave's material, not saved in the scene or as an asset; Director `sandRidges`, off = the cave's
    own floor with drawn lines). `Rock.shader` raises its vertices in every pass: a crest on every drawn line, a
    groove between, moving with the rings. Ridges hide what is behind them and the bed's edge is no longer flat.
  - On the Rock material: `ridge height` (`_rakedRelief`, 0.09 m from groove to crest since 2026-12-10, before 0.2; 0 = flat)
    and `ridge shading` (`_rakedShade`, 0.45).
  - Ridge shape since 2026-12-10 (walking on it, the 0.2 m cosine ridges read as too tall and too even): round
    crests with sharp furrows (`abs(cos)`, function `ridge` in the shader, used for the mesh and for the shading),
    and `ridge unevenness` (`_rakedRough`, 0.6; 0 = every ridge the same) makes each ridge its own height (0.55 to
    1.15), lets the height wander along a ridge and wears the ridges flat in patches. The lines stay where they were.
    Not rendered yet: Unity was open, so neither the shader's compile nor the look has been checked.
  - The water no longer moves the sand's lines (`_rakedKnead` 0): a moved line would leave its crest.
  - `SandBed.Bed` is the bed's height for both the cave's shape (`ShowcaseBuild.Rock`) and the fine mesh; the
    pillars' places are there too (`SandBed.Pillars`, and still written into `Rock.shader`).
  - Not while `anamorphicRings` is on: those rings do not lie on the ground, the sand stays flat then.
- **Checked** as stills only (`ArtCaptures/ShaderShowcase/sandbed`, no shader errors, 10.8 to 12.8 ms a frame at
  1080p on the RTX 2060 with the fine mesh): from half a meter above the floor (`ridges_low`, `ridges_low_2`) the
  ridges are plainly raised, round, lit on one side. From the film's cameras, higher and further off, the relief is
  there but slight. Two half-second clips of it are in `ArtCaptures/ShaderShowcase/clips` (`ClipBatch`: `clip_film`
  on the film path from 37.2 s, `clip_low` from just above the floor); they were written without errors and not
  watched by the one who rendered them.

## Waves that move the water

First look: a wave of light was only light. On the lake it was drawn rings plus a push on the reflection; the blobs
did not move. Daniel (2026-12-09): the ripples should be real rises and falls of the water surface. In the new look
(key 5; strength `Wave Relief` on the Director, 1 = as below, 0 = only light):

- The lake: the waves that start on it are a real height, about 0.2 m at their strongest, hanging under the ceiling.
  The lake is still one flat quad; its shader walks the view ray through the slab the waves can be in (12 steps, then
  4 halvings) to where it enters the water, so a wave in front hides the hollow behind it. There it takes the true
  slope for the reflection, darkens the hollows, lights the sides that face the wave's middle with the wave's colour,
  and lets the beads glint on the slopes. The lake's depth is still the flat quad's (water in front of it is cut
  there as before).
- The blobs and streams: where a wave's shell crosses a water surface, a short train of ripples (5 cm, 0.9 m apart)
  runs over it. It is part of the water field, so the water map and the kneaded rock lines get it too.
- Cost on an RTX 2060 at 1080p, 16 frames of the film: 10.5 ms a frame with the waves only light, 12.2 to 13.0 ms
  with them (the whole frame; `LookStillsBatch` prints both).

`ShowcaseBuild.LookStillsBatch` (batch mode, `-stills name`) writes stills of the current look to
`ArtCaptures/ShaderShowcase/name`: `still_0..7` at the film's moments, `lake_0..2` looking at the ceiling lake, and
it logs the frame time with and without the real waves. The current look is in `relief`
(rendered again after the trials above were removed; the stills of earlier rounds are deleted), the first look's
stills stay in the folder above.

`ShowcaseBuild.ClipBatch` (batch mode; `-clipStart seconds`, 7.5 without it, and `-clipSeconds seconds`, 0.5) writes
two short 1080p clips of the current look to `ArtCaptures/ShaderShowcase/clips`: `clip_film.mp4` along the film path
and `clip_lake.mp4` looking at the ceiling lake.

The film has not been rendered again and still shows the first look.

## Walking in the cave

Asked for on 2026-12-10: the game's own player (`Assets/Prefabs/Player/PlayerObjects.prefab`) in the showcase scene,
riding the water, and a few light creatures.

- Tools > Capstone > Shader Showcase > Add Player (walk mode) (`ShowcaseBuild.AddPlayer`) changes the scene. It adds:
  - `Cave collider` under `Cave`: the cave's mesh as a MeshCollider on layer 7 (the player's ground layer), 0.15 m
    up because the sand's ridges stand above the cave mesh.
  - An instance of the player prefab, switched off, with `PlayerCreatureStats` and `PlayerLuminosityVisuals` added
    (what the Light Ecology scene gives its player).
  - `Walk mode` with `WalkMode` and `WaterRider`.
  - `Light creatures (walk mode)`, switched off: a Light Moth, an Afterglow Pod and a Flash Bloom (prefab
    instances from `Assets/Prefabs/Creatures/LightEcology`), a Tentacle Creature (`TentacleCreature.prefab`, in
    place of a second moth; it does not glow, its white rings are drawn by its own shader), an `InteractionPromptHUD`, and `CreatureGlow`.
  Running it again replaces what it added. `Build` does not add any of this.
- `Scripts/WalkMode` switches with Enter between the player and the film camera, and starts in walking on Play
  (`Walk On Play`). The player and the creatures are off in the saved scene, so the film, the stills and the clips
  render from the film camera as before (checked 2026-12-10: 15 stills byte for byte the same). On the first switch
  it turns the player towards the middle of the cave and gives the player's camera what the water and the bloom
  need (depth and colour textures, post-processing, black background). It also adds `TentacleTether` and the
  `CrosshairHUD`: the game adds those itself to a player it finds when a scene loads, and this player is still off
  then (found 2026-12-10: a carried Tentacle Creature could not shoot its arms).
- `Scripts/WaterRider`: the player rides the water the way the beads do. Touching a stream (0.9 m from its line) or
  a blob takes the player along the beads' path (`WaterDirector.PathPoint`): up the streams, into the lake, across
  it and down again as a drop, set down where the beads land. Space lets go. It moves the player through the
  controller's own hook for outside movement (`TryClaimExternalMotion`), like the game's stream ride; the game's
  `WaterSystem` is not used here, the showcase's water is only a shader. The first stream dips to about head height
  a few metres in front of where the player starts.
- `Scripts/CreatureGlow` sends the place and `Luminosity` of up to four creatures to the rock shader (`_glows`,
  `_glowColors`), which lights its lines round them like round a bead, without water in between. Reach is
  2.5 m + 4 m per power of ten of luminosity (0.5: about 3 m, 100: about 10 m). Colours are per species (moth violet,
  pod green, bloom blue-white). With no creatures the shader adds nothing.
- The scene has no Unity lights, so the player's own body and the creatures' bodies are dark apart from what glows
  on them. 1 to 5 still switch the techniques.
- Not played yet (2026-12-10): written, compiled, the scene step run in batch mode. Walking, the ride and the
  creatures have not been seen in Play.

## Parts

- `Scripts/WaterDirector` moves water and light (a pure function of time) and sets the globals.
- `Scripts/SandBed` the sand bed's height (shared with the cave's shape) and the fine mesh for its ridges.
- `Scripts/FilmCamera` the film path and free look.
- `Scripts/WalkMode`, `Scripts/WaterRider`, `Scripts/CreatureGlow` the game's player in the cave, riding the water, and the
  creatures' glow on the rock (none of them in the package; `Rock.shader` and `WaterDirector` are newer than the package).
- `Shaders/Field.hlsl` the shared water field, lights and waves.
- `Lens` water thickness maps; `Rock` line rock, kneaded or with projected water contours; `Water` ray-marched water lit from inside;
  `Lake` + `Scripts/Mirror` the ceiling mirror; `Bead` the beads.
- `Editor/ShowcaseBuild` rebuilds the scene and `Generated/` (overwrites only those); `CaveBatch` rebuilds only the
  cave's mesh, in place.
  Tools > Capstone > Shader Showcase > Render Film writes `ArtCaptures/ShaderShowcase/ShaderShowcase.mp4`
  (1080p, 30 fps, 40 s) from the open showcase scene.

What is handed in from `ArtCaptures/ShaderShowcase` (`ShaderShowcase.mp4`, `still_0` to `still_7`,
`Intent_and_TalkNotes.md`, `ShaderShowcase_Assets.zip`) dates from 2026-12-03 and shows the first look: terraced floor,
the water's own coloured lines, the old file names in the zip. None of it has been made again since.

## The package

`ArtCaptures/WaterCave/WaterCave.unitypackage` (and `WaterCave.zip`, the same files to read) holds the six shader
files, the four scripts and the five materials, under `Assets/WaterCave/{Shaders,Scripts,Materials}` with their
`.meta` files, so the materials still find their shaders. It was put together by hand from the files here (not
with Unity's exporter) so that it can sit in a folder of another name; `ShowcaseBuild`, the scene and the cave's
mesh are not in it, so on its own it compiles (with URP and the Input System) but shows nothing.

For it (Daniel, 2026-12-10) the scripts lost "Showcase" from their names (`WaterDirector`, `FilmCamera`, `SandBed`;
the `.meta` files and so the scene's references are the same), `_showTime` became `_waterTime`, the Rock material's
sliders got short names, and the comments in the code were cut down to a line each. Why things are the way they
are is written here, not in the code. Make the package again after changing any of those files.

## Limits

No physics and no player; free look is clamped to the cave, not collided. In the mirror the water skips refraction and
rock occlusion. The water maps ignore rock, so a pillar can show lines from water behind it.
