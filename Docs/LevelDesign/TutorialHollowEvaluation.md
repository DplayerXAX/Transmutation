# Tutorial Hollow: independent evaluation (Scene_Tutorial, area D)

Written 2026-12-06 in a separate review session. Its main focus is creatures. **Nothing in the level, code, prefabs or
scene was changed.** The creature changes and new creatures below are **proposals awaiting owner review**. None of
them is approved or built.

Companion documents: the as-built layout [TutorialHollow.md](TutorialHollow.md) and the feature guide
[TutorialCave/README.md](../../Assets/Scripts/TutorialCave/README.md#area-d-the-tutorial-hollow).

## How this was evaluated

- **Read:** the layout document, the TutorialCave README, `TutorialHollow.layer.json`, `Editor/TutorialHollowSetup.cs`,
  `Dev/TutorialHollowTestDriver.cs` and its last report (`Temp/TutorialHollowValidation/report.txt`), the creature
  index and guides (Cave Parachute, Mushrooms, Ceiling BatBug, Light Ecology, Bellows, Bubble Flower), the Movement
  README (hotbar and worn creatures), and the [design guide](../DESIGN_GUIDE.md).
- **Play mode:** the Editor was idle (no other session playing). The player was placed at six viewpoints and the Game
  view was captured each time:
  - the overlook looking at the exit;
  - the overlook looking down;
  - the nook;
  - the floor looking at D4/D5;
  - the floor looking up the D7 column;
  - D5 looking at D6.

  Creature positions were also read after 81 s. Then Play was stopped. The scene was not dirty, and `git status`
  matched the start. The screenshots are not kept in the repo.
- **Not done:**
  - a hand-played run with real mouse input (grip ride, moth release, throws);
  - reading the hint glyphs, which only write themselves when the player enters their zone;
  - the pad-stacking estimates below. They are calculations, not measurements.

**Verdict in one line:** the Hollow works as a creature-gated climb. It teaches pick-up, use and slot switching well,
and it allows several solutions. Its two teaching weaknesses are throwing, which is never needed, and the worn effect,
which is invisible, has the smallest success margin and is beaten by the held dash. Its creatures are mostly *tools
placed in a room*, not yet an ecology. None of them affects another here, and nothing in the Hollow is a threat.

---

## 1. Visual

| Viewpoint | What reads | What does not |
| --- | --- | --- |
| **D0 overlook** (first view) | One coral shroom on the balcony; the exit as a row of five warm dots | The balcony's own top hides the floor from most of the balcony. Beyond it the cavern is a black void: the mesa, the island and the floor grove are not visible (their point lights are 40+ m away with ranges of 16–28 m). The view does not show the player where they will go. |
| **Nook** | The Cave Parachutes are bright white and read very well; the contour walls frame the nook | Only one jelly was in frame from the mouth; the others were deeper in. Fine. |
| **Floor → D4/D5** | The mesa silhouette reads; coral shrooms on the floor read strongly; the exit glow is visible past the mesa | D5 (the island) is not visible from the floor in front of the mesa |
| **Floor → D7 column** | The shelf and its roof read as a structure | The BatBugs are small, grey and low in contrast on the contour shader. The cache shrooms are hidden under the roof (intended). Nothing invites the player to look up the column. |
| **D5 → D6** | Strong. The tunnel-end glow, the lip glow stones and a moth in silhouette make the exit unmistakable. | — |

- **Landmarks:** the coral = bouncy rule (static trees, shrooms) is the strongest visual language in the room. The
  mesa is a good mid landmark. The column is a good vertical landmark, but it is dark.
- **Does the exit draw the eye?** From D5, yes. From D0 and the floor, only as small dots. The doc already notes this.
  The bigger issue is that **the route between them (D4, D5) is not lit from far away**, so the player cannot plan.
- **Lighting:** the warm exit against blue route lights is a good idea. In practice the contour shader shows light
  mostly through the coloured creatures, so the creatures are the lights. This argues for glowing creatures as
  landmarks (see BatBug and Lamp Tick below).

## 2. Spatial

Measured numbers are from the driver report. The estimates use gravity -30, falls ×1.7 (51 m/s²), pad launch 24 m/s
(0.8 s rise), air sprint 7.5 m/s, and a worn cap of 6 m/s.

| Step | Need | Result | Margin |
| --- | --- | --- | --- |
| Floor → D4 | +6.5 m | one pad, apex 10.4 m | about 4 m of spare height. Comfortable. |
| D4 → D5 | +6.5 m, about 5 m edge to edge | one pad | Comfortable (passed) |
| D5 → D6, no parachute | +3 m, 14.5 m gap | falls short by about 1.3 m even from the very lip | Correctly fails |
| D5 → D6, **worn** | same | landed at x -29.76; the lip is at -28.5 | **about 1.3 m past the lip.** The pad is 4 m wide, so a pad set 2 m further back fails. Too tight for a first try with human aim. |
| D5 → D6, **held dash** at apex | same | landed at x -44.5, inside the exit tunnel | **about 16 m past the lip**. The dash keeps height, so it dominates. |

Why: the worn glide's gain over a plain fall grows with **the height it drops**. Here the drop from the apex is only
7.5 m, so the gain is small (about 1.4 s against 0.54 s of falling). The held dash adds a fixed, generous distance
wherever it is used. **Wherever the drop is small, the dash will beat the worn effect.** A glide can only become the
best answer where the drop is large, or where something lifts the player (see Chimney Polyp).

**A hidden strength:** if the player carries a shroom and a parachute, holding the shroom leaves the parachute
**worn by default**. So the worn glide is the route most players take without choosing it. With a 1.3 m margin, many
of them will fall without ever knowing that the jelly on their body was helping.

**Possible bypasses (estimated, not tested):**

- **Pad stacking** (accepted in the doc). A shroom expanded mid-air gives another ~10.5 m.
  - Two shrooms from D5 reach the ceiling (+22). The longer fall then probably crosses to D6 with no parachute.
  - Three shrooms from the floor reach D5's height without D4.
  - This is good emergent play (P-04). It does make the parachute and the D4/D5 steps optional for a player who
    stacks.
- **Back to D0 from the floor** is possible with two stacked pads (20 m). It is harmless.

**Soft-locks:** none found in the geometry. Every fall ends on the floor, there is no fall damage, and the floor holds
6 shrooms and 3 jellies. The route needs about 3 shrooms and 1 jelly. Residual risks:

1. After repeated failed attempts, shrooms left on D4/D5 can empty the floor. D4's leftover shrooms are reused on the
   next climb, so this recovers if at least one floor shroom remains. The D7 cache is a backup, but it depends on the
   BatBug ride, which has not been verified with a real mouse.
2. **Shrooms hop on their own.** In 81 s, floor shrooms moved up to 4.5 m. A shroom left on D4/D5 can hop off the
   edge. That helps recovery, but it can annoy a player who parked a shroom for the next step.
3. The floor jelly school drifted about 5 m toward the north wall in 81 s. Check after a few minutes that it does not
   pin itself into a corner.

## 3. Tutorial

| Lesson | Natural moment | Needed to finish? | Assessment |
| --- | --- | --- | --- |
| Pick up (RMB) | Nook: jellies and a shroom at hand height | Yes | Good |
| Use (LMB), held and on the ground | Floor shrooms. The static trees pre-teach "coral bounces" before any mouse use. Poking a free jelly startles it. | Yes | Very good. Learning "coral = bouncy" before any mouse use is a strong first step. |
| Creatures do different things | Shroom (up), jelly (dash and glide), BatBug (ride) | Yes (two kinds) | Good |
| Several creatures / slot switching | Nook pairing, then the floor climb needs 2–3 shrooms plus a jelly | Yes | **The strongest lesson in the room** |
| Throw (hold RMB) | The D4 glyph. Throwing a shroom up to D5 saves a slot. | No | Weak. Known gap. Nothing in the room *reacts* to being hit. |
| Passive worn effect | The descent from D0 (a 3.5 s float against 0.9 s) and D5 → D6 | Partly (worn or dash) | **Weakest.** There is no feedback, the descent has no stakes (no fall damage), and the dash is the safer answer at the one gap where worn matters. |

- **Hints:** two glyphs, and both are control glyphs, not instructions. That suits UI-01. The wheel glyph sits in the
  right place. Their readability could not be judged in this session.
- **Multiple solutions:** yes. Worn or dash, carry ahead or throw ahead, pad stacking, and BatBug or bounce+dash for
  D7. This is a strength.
- **Exploration:** the structure invites it (the column, the shelf, the moths), but **the rewards do not pay**. The
  D7 cache holds 2 shrooms, while the floor already holds 6. The moths have no use: they already sit at the brightest
  light, so letting one go does nothing visible. Exploration should pay out in *knowledge or a new creature*, not more
  of the same supply.

## 4. Creatures (main focus)

### Interaction modes and movements covered

| Creature | Held LMB | Ground LMB | Worn | Grip / ride | Throw target | Movement |
| --- | --- | --- | --- | --- | --- | --- |
| Bounce Shroom | expand pad | expand pad | — | — | (no reaction) | vertical launch |
| Mushroom Tree (static) | — | — | — | — | — | small fixed bounce |
| Cave Parachute | dash | startle | slow fall | — | — | sideways burst; slowed fall |
| Ceiling BatBug | — | hold to grip | — | ride | — | carried up a surface |
| Light Moth | release toward light | — | — | — | — | none |

**Coverage:** vertical launch, sideways burst, slowed fall and riding are covered. Missing:

- a creature that **reacts to being thrown or hit**;
- a **second worn effect**, so "worn" reads as a system rather than "the parachute thing";
- **sustained or assisted lift** that rewards gliding;
- any **danger or creature with its own agenda.** The design intent names "the joy, curiosity, and scariness of the
  unknown", and the Hollow has only joy and curiosity.

### Varied and interesting?

Yes, by silhouette and use: a coral mushroom, a white jelly, a crawling bug and a violet moth. Three of the five are
movement tools, which suits a traversal tutorial. The moth is the odd one out: it is placed, but it has no job.

### Does it make sense that they live here?

| Creature | Fit | Gap |
| --- | --- | --- |
| Bounce Shroom / trees | Good (damp floor grove) | The life cycle (shroom → tree → essence) is switched off (Age Rate 0) and never shown. Fine for supply, but the Hollow could show one tree growing off-route. |
| Cave Parachute | Good (a still-air nook) | The doc says "out of the draught", but there is no draught in the room. The fiction asks for one. |
| Ceiling BatBug | Good (a roost column with eggs) | It eats nothing here. The bugs are almost invisible in the dark. |
| Light Moth | Fair (moths at the daylight) | It has no role and no link to the other creatures |

**The ecology is flat.** No creature affects another, so the design guide's draft P-02 ("creatures connect
mechanics") gets no showing in the most creature-dense tutorial room. One or two visible links, for example something
eats moths, jellies ride warm air, or a glow attracts something, would make the room feel lived in. They would also
teach the most transferable lesson in the game: *creatures interact with each other, not just with you*.

### Do we need more?

**One or two more, not five.** The room is readable now, and clutter would hurt the first lesson. The best value per
creature is:

1. a **throw-reactive** creature, which closes the known gap and is useful across the whole game;
2. something that makes **wearing a jelly** uniquely good **and visible**, either an updraft creature or a second,
   visible worn effect.

A danger creature fits later regions better than the tutorial.

---

## Prioritized feedback

**P1: affects whether the lessons land**

1. **Worn lesson.**
   - Give the worn effect feedback; see the Cave Parachute adaptation (a).
   - Give it at least one place where it is clearly the best answer with a forgiving margin. Today: worn about 1.3 m
     past the lip, the dash about 16 m.
   - Options, which are the owner's choice:
     - (a) an updraft between D5 and D6 that only lifts a worn jelly (Chimney Polyp proposal, or the Cave Parachute
       wind adaptation (b));
     - (b) a level-side descending glide where the drop is large, so the dash cannot match it;
     - (c) shorten the D5 → D6 gap by about 2–3 m, which leaves the worn route a ~4 m margin and the unworn still
       short. The dash would still work.
2. **Throwing is optional.** It needs a target that reacts to being hit: the Bounce Shroom adaptation (a), the Drip
   Limpet proposal, or a Flash Bloom with an Afterglow Pod (existing prefabs). Place it out of reach, so the throw is
   the natural, not the forced, answer.
3. **The first view from D0 does not show the route.** Make D4 and D5 visible from the overlook, for example with glowing
   creatures on their tops, or a balcony lip the player can see past. Let the player plan the climb before stepping
   off.

**P2: depth and polish**

4. **Pad stacking:** decide whether mid-air expansion is a rule of the species (it is global). Then test the two
   bypasses above. They are estimates.
5. **Make exploration pay:** the D7 cache should hold something not found elsewhere. Options: a new creature from the
   proposals, a BatBug egg, or the Rewind Coil once it has a prefab.
6. **Give the moths a job:** place two at the overlook or nook. Released there, a moth flies to the brightest light
   ahead, which is the exit. That turns the far-exit problem into a creature-based wayfinding moment.
7. **BatBug visibility:** the ride is the most interesting interaction in the room, and the creature is the hardest to
   see.
8. **Add one ecological link** (see the proposals).

**P3: verification**

9. A hand-played run: the grip ride to D7, releasing a moth, readability of the hints, and supply recovery after 2–3
   failed D5 → D6 attempts.
10. Rewind Coil and EchoBat are both built in code with no prefab. They cannot be placed under the prefab rule.

---

## Existing creature adaptations (suggestions)

These are written suggestions only. Each one is meant as a **global** rule of the species, not a Hollow-only setting,
unless it is marked *per instance*.

### Cave Parachute

- **(a) Worn canopy feedback (recommended, P1).** While worn and the fall is capped, the jelly leaves its hip slot and
  rides above the player's head. Its bell spreads, the ragged arms stream down past the edges of the view, and a soft
  pulse sounds each time the cap catches. When the fall ends, it settles back. No UI.
  - Why: it is the missing feedback for the whole worn system, and it shows the player *which* creature is helping.
  - Risk: the arms could block the view. Keep them at the edge of the screen.
- **(b) Catches the wind when worn.** A worn jelly makes the player take more of any `WindArea` wind, mostly upward.
  - Why: it ties the jelly to the shared wind system (Bellows streams, cave draughts) and gives worn gliding a use the
    dash cannot copy.
  - Risk: tuning, since strong Bellows streams in other scenes could fling a worn player. Clamp the effect.
- **(c) Option: a shorter air dash.** A held dash in mid-air goes, for example, 60% of a ground dash ("jellies push off
  ground better"). This would bring the dash nearer to the worn glide at gaps.
  - Risk: it changes how the dash feels everywhere. The dash is currently tested and liked. **Lower priority than (a)
    and (b).**
- **(d) Per instance: a school home radius**, so placed schools (the floor school) do not drift into corners.

### Bounce Shroom

- **(a) Reacts to a hard hit (recommended, P1).** A shroom struck by a thrown creature above a speed threshold does
  what LMB does: it expands where it sits. On a narrow ledge, the expanding pad tips it off, so it lands below. This
  keeps INPUT-02: throwing at a shroom means the same as clicking it.
  - Why: a throw lesson with no new creature. It is useful anywhere a shroom sits out of reach.
  - Risk: a stray throw could accidentally expand a pad the player is carefully lining up. Needs a speed threshold.
- **(b) Decide the mid-air expansion rule.**
  - Option 1: keep it. It is the creative pad stacking.
  - Option 2: the shroom expands only touching a surface; in the air it waits until it lands.
  - Option 3: a shroom expanded in the air is not anchored and falls as a pad.
  - Each option changes every scene. This is the owner's call.
- **(c) Edge-aware hopping.** Idle hops avoid drops of more than about 2 m unless the shroom is startled. That way a
  parked shroom stays where it was put.
  - Risk: it removes the accidental recovery of shrooms hopping down from D4/D5.
- **(d) Show launch strength.** Hollow pads launch at 24, the default is 22 and the trees are 14. Let launch strength
  show, for example as a taller cap or more saturated coral, so per-instance launch values are learnable everywhere.

### Mushroom Tree

- **Per instance:** one non-static young tree beside the grove, off the route, growing while the player is in the room.
  It shows the life cycle without costing supply.

### Ceiling BatBug

- **(a) Glow (recommended).** Dim glowing eyes or back spots, matching the tunnel glow creatures' look. It makes the
  colony visible from the floor and makes the column a landmark. See also the Lamp Tick proposal: the glow could
  *come from* ticks.
- **(b) A diet:** BatBugs hunt Light Moths that come within reach of their surface. This gives the bug a reason to
  live by light, links two Hollow creatures, and explains why moths keep to the open air.
  - Risk: it can wipe out moths in small scenes. Limit it with a short hunt cooldown.
- **Note:** hold-LMB grip and hold-LMB petting use the same input. Here this helps, because a player who tries to pet
  a bug discovers the grip. Confirm that the priority is intended.

### Light Moth

- **Per instance, placement:** two moths in the nook or on the overlook. Released there, one flies toward the exit
  glow, the brightest light ahead, and shows the way across the void.
- **(Global) A resting-light habit.** A moth that loses its light source settles on the nearest glowing creature
  (bugs, jellies). It shows that moths follow light *creatures*, and it supports the BatBug diet link.

### Existing creatures worth placing here

- **Flash Bloom + Afterglow Pod** (prefabs exist). A thrown Flash Bloom flashes on any impact (implemented). An
  Afterglow Pod on a high, dark ledge, charged by that flash, lights a hidden route and draws the moths.
  - This is the cheapest real throw lesson. A held flash within the pod's 12 m range also works, so put the pod out of
    reach.
  - Risk: it adds blinding to the tutorial, which may be too much at once.
- **Bellows:** wind needs heat (fire), which is too many links for the tutorial. It fits later, with the worn-jelly
  wind (Cave Parachute adaptation (b)).
- **Bubble Flower:** a trapping bubble that rises 0.25 m/s is a vertical elevator. It overlaps the shroom, so it is
  not recommended here.
- **Rewind Coil:** a portable save point that suits an experiment room. It needs a baked prefab first (the Cave
  Parachute's "Model child" pattern would work).

---

## Proposed new creatures

> **PROPOSALS AWAITING OWNER REVIEW.** Nothing here is approved, designed in detail, or built. The descriptions say
> what each creature *would do* and what it risks, so the owner can decide. They do not settle how it feels. Every
> one uses **LMB and RMB only** (INPUT-01). Its held LMB and its ground LMB mean the same thing (INPUT-02).

### 1. Drip Limpet (throw lesson)

- **Concept:** a soft limpet-snail that clings under ceilings, overhangs and island undersides. It grazes the mineral
  film that forms around drips. Its sticky back collects whatever falls on it: spores, eggs, small creatures.
- **Interaction:**
  - **LMB, held or nearby:** it "lets go and clams up". On a ceiling it drops; in the hand it shuts into a hard,
    heavy shell.
  - **Throw:** a creature thrown into it above about 8 m/s does the same from a distance. This is the only way to
    make a high limpet let go.
  - **RMB:** carry. A clamped limpet is a heavy, hard throwable that knocks loose other limpets or a perched shroom.
- **Lesson / movement:** throwing, with aim and arc. Indirectly it brings what it carries down within reach.
- **Cave fit:** drips, damp ceilings, the dark. It explains why things are stuck up high (something grew or fell onto
  a limpet).
- **Whole game:**
  - **Ecology and food:** a grazer of the drip film; mild, no Age drain on anything.
  - **Life cycle:** lays a cluster of 3–5 spat on rock. The spat creep up walls and settle where drips are, using
    BatBug-style surface crawling. A dropped limpet slowly crawls back up to a ceiling.
  - **Interactions:**
    - BatBugs eat young spat;
    - Recycle Network takes the corpses;
    - strong Bellows wind can knock limpets off;
    - shroom spores on a limpet's back grow a small Bounce Shroom up there (a natural "shroom out of reach").
  - **Regions:** caves, sky-island undersides (dropping one is a long throw down), canyon overhangs. In the fire
    canyon one may carry a fire bubble, so dropping it starts a fire below.
- **Risks:**
  - It may become a loot piñata (throw, fetch, repeat) if every limpet carries something. Most should carry nothing.
  - First-person throw aim at a ceiling is hard. It needs a generous hit radius.
  - It overlaps the Bounce Shroom "reacts to a hard hit" adaptation. **Choose one** as the primary throw lesson.
- **In the Hollow:** two limpets under the D7 roof hold the cache. Or one under D5 holds a jelly, which offers a
  second route to the parachute.

### 2. Chimney Polyp (makes gliding uniquely useful)

- **Concept:** a rooted, warm-bodied colony on the floor near cracks or warm rock. Every few seconds it breathes out a
  slow column of warm air. The air is visible as rising spores or dust motes: a **natural updraft** about 2–3 m wide
  and 15–25 m tall.
- **Interaction:**
  - **The updraft** (passive): a plain player barely feels it, because gravity wins. A player **wearing a Cave
    Parachute** is lifted slowly, and lighter creatures float up in it.
  - **LMB, held or on the ground:** "squeeze". It gives one stronger breath at once, then rests longer.
  - **RMB:** carry a small colony (a bud) and set it down elsewhere, so the player can plant an updraft.
- **Lesson / movement:** worn effects, and sustained lift. Gliding gets a payoff the dash cannot copy. Players
  **learn it by watching**: Cave Parachute schools ride the columns up and drift down outside them (P-01).
- **Cave fit:** warm air rising from depth is real cave physics. It also explains the doc's "draught" and why jellies
  gather where they do. Jellies gather in the columns to rise without spending pulses.
- **Whole game:**
  - **Ecology and food:** feeds on warmth. It grows near Geothermal Vents and Fire Sources, and goes dormant (no
    breath) when cold. That links it to the heat chain: fire source > polyp. Carried near fire, it breathes stronger.
  - **Life cycle:** buds off a carryable bud when warm for long enough. A bud set down on warm rock roots.
  - **Interactions:**
    - Cave Parachutes ride it;
    - Light Moths and fire bubbles drift up it;
    - Bellows wind bends the column;
    - a Bounce Shroom expanded inside the column launches higher. This one is optional, and it may be too strong.
  - **Regions:** caves, the fire canyon (strong columns), mountain vents. In open air its columns could be the way to
    climb sky islands by gliding.
- **Risks:**
  - It overlaps Bellows (wind) and the Bounce Shroom (vertical lift). Keep it slow, worn-gated and fixed-place to set
    it apart.
  - A plantable updraft could trivialise vertical puzzles. Limit the column height and add a bud cooldown.
  - It needs the worn-jelly wind rule (Cave Parachute adaptation (b)) or its own worn check.
- **In the Hollow:** one polyp on the floor under the D5 → D6 gap. A worn player who would fall short is carried up
  onto D6. A player without a worn jelly still falls. The worn route becomes the forgiving one.

### 3. Lamp Tick (a second, visible worn effect)

- **Concept:** a small glowing tick-like symbiont that rides on warm bodies (BatBugs, birds, the pack beast). Its
  host gets a soft light. When its host dies, it leaves to look for another.
- **Interaction:**
  - **Worn:** it moves onto the player's body and makes the player glow, through the existing luminosity system. Moths
    gather round the player, and dark rock near the player shows. Hands stay free, unlike a held Glim.
  - **LMB, held or on the ground:** "flare". A brief bright pulse that reveals the area around it and draws moths.
    It then dims for a while.
  - **RMB:** carry, or throw it to stick a light on a far wall or creature.
- **Lesson / movement:** passive worn effects. It is **visible feedback** that "a creature on my body changes me",
  learned before (or beside) the invisible fall cap. It also teaches slot switching: hand, body, hand.
- **Cave fit:** the glow of the BatBug colony could *be* its ticks, which explains the visibility adaptation. Moths
  drawn to tick-lit bugs become prey (BatBug diet adaptation). That gives a small visible food chain: tick → moth →
  bug.
- **Whole game:**
  - **Ecology and food:** feeds lightly on its host's warmth or Heat. It does not drain Age.
  - **Life cycle:** multiplies on healthy hosts, slowly. One tick at most per small host.
  - **Interactions:**
    - moths (attraction);
    - Afterglow Pods (a tick flare is too weak to charge one, unlike a Flash Bloom);
    - Lure Maw and dark-tunnel creatures (a lit player is heard and seen);
    - Echo sight (complementary).
  - **Regions:** anywhere warm-bodied creatures live; most visible in caves and at night.
- **Risks:**
  - It overlaps the honey body-glow, the Glim lantern and the Afterglow Pod. Mitigate by keeping it dim (a personal
    light, not a lamp).
  - It may make dark-cave navigation trivial.
  - "Parasite" may read as unpleasant. Present it as a symbiont.
- **In the Hollow:** ticks on the BatBugs light the column. One free tick in the nook beside the jellies gives the
  first worn moment: "I glow". Moths at the overlook then gather round the player.

### 4. Thief Swift (danger, mainly for later regions)

- **Concept:** a fast, shy cave swift. It snatches a **loose or carried glowing or small creature** and flies it to
  its nest on a high ledge. It drops its prey when startled by a flash, a hit or a sudden loud wind.
- **Interaction:**
  - **Threat:** passive. It swoops at what the player carries if the hand has been still for a while.
  - **RMB:** catch it as it swoops (hard).
  - **LMB, held or nearby:** "startle", so it drops what it holds.
  - **Throw:** hitting it does the same.
- **Lesson / movement:** "the world has its own agenda", plus a little scariness. Chasing it encourages exploring, and
  the nest is a reward cache.
- **Cave fit:** cave swifts and bats nesting on unreachable ledges is a strong real-world image.
- **Whole game:**
  - **Ecology and food:** eats moths and small jellies; hoards shiny things in nests.
  - **Life cycle:** pairs nest on high ledges; fledglings leave in a season.
  - **Interactions:** Flash Bloom drives it off; BatBugs compete for the same moths; Sky Spider webs catch it.
  - **Regions:** caves and cliffs. It is a recurring source of "where did that go?" moments.
- **Risks:**
  - It could soft-lock by stealing the only jelly or the last shroom.
  - It may frustrate in a tutorial, and a stolen creature punishes the player without teaching anything.
  - **Not recommended for the Hollow.** If used there at all: only off-route, with the nest as the D7 cache, and never
    taking creatures the route needs.

### Not recommended now

- **More vertical launchers:** the shroom covers this.
- **Rope, swing or zipline creatures:** a new movement system, larger than a tutorial needs.
- **Goo in the Hollow:** hand climbing would bypass the room. The doc's choice is right.

---

## Summary

- **Works:** a creature-gated climb with real choices; "coral = bouncy" taught before any mouse use; slot switching
  that is needed to finish; a clear exit from D5; no soft-lock found in the geometry.
- **Key issues:**
  1. The worn lesson is invisible and has the thinnest margin (about 1.3 m against the dash's 16 m).
  2. Throwing is never needed, because nothing reacts to a hit.
  3. From the overlook the route cannot be seen.
  4. The creatures do not interact with each other, and nothing is threatening.
  5. Exploration rewards duplicate supply.
- **Proposed new creatures, for owner review:**
  1. Drip Limpet: throw target;
  2. Chimney Polyp: updraft that rewards a worn jelly;
  3. Lamp Tick: a second, visible worn effect and a glow link to bugs and moths;
  4. Thief Swift: danger, for later regions.

  Recommended order of interest: the Cave Parachute worn feedback and the Bounce Shroom hit reaction (adaptations)
  first, then the Chimney Polyp or Lamp Tick, then the Drip Limpet.
