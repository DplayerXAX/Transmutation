# Tutorial Hollow: playtest round 2 (Scene_Tutorial, area D)

Written 2026-12-06/07 in a separate review session. **Nothing in the level, code, prefabs or scene was changed.** Everything
below is evaluation and suggestion; the owner decides. Companion documents: [as-built design](TutorialHollow.md),
[round 1 evaluation](TutorialHollowEvaluation.md).

## Summary

- **What works.** The worn lesson now exists: a put-away jelly is seen on the Head and its canopy opens in 0.3 s.
  Island G is a good worn-only target, and from G the whole route (D4, D5, exit) can be seen in one view. The exit
  reads clearly from D5 and D6 and ends in daylight. The D4 `HOLD` glyph is clear. Throwing now does something: a
  shroom thrown down from D4 opened a floor shroom on the first try, and a throw knocks the Thief Swift off its loot.
- **Biggest problems found (new).**
  1. **Throw bug: a thrown creature can land at the world origin.** 3 of about 15 real throws ended at world
     (0.3, -0.5, 0.1), out of the Hollow. It looks like an engine rule (see E1). It drains supply and could lead to a
     soft-lock.
  2. **The Thief's two easy recoveries lose the jelly.** After "Shoo" or a throw, the freed jelly drifted off D5's west
     lip and sank toward the floor (2 of 2 times). Only picking it up keeps it. The thief took the jelly in both
     visits (it picks at random), at the one step that needs it.
  3. **The Head jelly hides the view when looking up.** It sits at the top edge when looking level. Looking up 12–35°,
     it moves to the centre of the screen and covers D4, D5 and the overlook, which is exactly what the player looks
     at in this vertical room.
  4. **A worn Skate Gecko slides the player off the islands.** With no input, the player slid off D5's gently domed top
     (6–12°) in 1.2 s. A player carrying gecko + jelly + shrooms skates on every island unless the gecko is in the hand.
- **Still open from round 1.** The route (D4, D5, G) is dark from the overlook; the D7 cache only adds more of the same
  supply; the moths have no job. D5 → D6 now has thin margins for **both** worn and dash (1.3 m and 2.7 m past the lip,
  from today's driver report), right after the theft.
- **Thief Swift verdict.** Good look and good placement (it guards the loot right in front of the exit glow). Its
  warning is invisible at landing distance, and recovery is costly. In its current form it adds frustration more than
  learning. It needs tuning, not removal (see C1).

---

## How this was tested

- **Editor, Play mode** (it was stopped and the scene clean at the start; I left it stopped, scene not dirty,
  `git status` unchanged). 58 Game-view captures in `Temp/HollowPlaytest2/` (named below as `#NN`).
- **Limitation: no real keyboard or mouse.** The Unity window could not get OS focus (another full-screen app was in
  front). While unfocused, `PlayerCreatureCarrier` drops the hand creature every frame, and the Input System ignores
  queued keys. So:
  - Movement was driven through `SmoothFirstPersonController.ScriptedMove` (the keyboard device was detached for the
    test and re-attached afterwards). Without Shift, a sprint was imitated by setting the speed at the edge.
  - Worn effects were tested by picking up and putting away in the same frame (that works). Throws were real
    `CreatureThrower.Throw` calls, done in the same frame as the pickup.
  - Held-hand use (held dash, BatBug grip, moth release, RMB pickup of loot) was **not** tested by me.
  - `TutorialHollowTestDriver.Run()` / `RunThief()` were **not** run (they need input focus). I used their last report
    (`Temp/TutorialHollowValidation/report.txt`, 2026-12-06 23:16) for the D5 → D6 numbers.
- No audio was heard. The prompt text (e.g. "Shoo") was not seen in captures.

## Route walk, with measurements

| Step | What happened | Evidence |
| --- | --- | --- |
| Arrival in D0 | The nook is behind its wall at first; the exit shows as 5 warm dots. The nook reads well from its mouth (coral shroom, white jelly). | #02, #05 |
| D0 edge, looking down | Floor shrooms, the trees, the D7 shelf shrooms and the jelly school read. G, D4 and D5 are dark shapes. | #01, #04 |
| Pick jelly + shroom | Jelly to the Head (top-centre of view), shroom to the Belly (seen only when looking down) | #08, #09 |
| Walk off D0 (worn, no sprint, no jump) | Canopy opens in 0.3 s; glides 15.5 m, 3.4 s to the floor; lands ~5 m short of G | log |
| Sprint-jump off D0 (worn) | Lands near G's centre (about 3.5 m spare). Driver: unworn jump + held dash misses G | log |
| From G | **The best planning view in the room**: D4, D5, moths and exit in one frame | #15 |
| Floor, looking up at D4 | The Head jelly sits in the middle of the view; D4 is a dark blob; D5 is not visible | #10, #11, #13, #14 |
| Gecko pocket | The gecko reads (green, eyes) at ~12 m. It slipped past a straight walk-in; caught when cornered | #44 |
| Skating (gecko on Feet) | 8.5–9 m/s on the floor; keeps sliding over 3 s after input stops | #46, log |
| D4 top | `HOLD` glyph floats in front of D5, clear | #17, #18 |
| D5 landing → theft | Watch 1.8 s → swoop 0.8 s → haul 1.8 s → guarding at **4.4 s** at the west lip, in front of the exit | #19–#22 |
| D6 → exit | Walk to the top (y +31) in ~16 s. Short stall at the bend until the player turns. Daylight at the end | #39, #41 |
| D7 column | BatBugs read as pale bugs within ~10 m; the column is dark from further | #42 |

D5 → D6 (driver report, not re-run): unworn falls 1.3 m short even from the lip; worn lands at x -29.8 (lip -28.5,
**1.3 m spare**); held dash at the apex lands at x -31.2 (**2.7 m spare**). Round 1 measured the dash at 16 m spare,
so the dash has become much shorter since. Both answers now need a well-placed pad.

## 1. Tutorial

| Lesson | Status now | Notes |
| --- | --- | --- |
| RMB pick-up | Good | Nook at hand height |
| LMB use | Good | Shrooms; trees pre-teach "coral bounces" |
| Throw (hold RMB) | **Now meaningful, but fiddly** | Two reasons to throw: the hard hit and the thief. See below |
| Creatures differ | Good | Up (shroom), dash/glide (jelly), skate (gecko), ride (BatBug), take (thief) |
| Several creatures / switching | Good, still the strongest | Body parts show what is carried (Head, Belly, Feet). In captures the hotbar shows filled vs empty only |
| Passive worn effect | **Much better** | Seen on the Head, canopy opens, G only by worn glide, gecko skates. New problems: view blocking and island sliding |

- **Throwing.**
  - From above it is easy: from D4's edge, a shroom thrown at a floor shroom 7.6 m below expanded both on the first
    try (#28).
  - Flat throws are hard. A compact shroom's collider is only 0.5 m tall; 7 throws from 7.5 m on the floor all passed
    over it or hit the ground before it. The throw also lifts by 0.18, so targets below the eye need a big aim-down:
    from 3.9 m, hitting the thief needed ~33° down.
  - The arc preview (`CreatureThrower` draws one while charging) should make this learnable. Not verified by hand.
- **Light Moths on D5 intercept throws.** Twice a shroom thrown at the thief hit a moth hovering in between and opened
  into a 4 m pad in mid-air over the player's head (#32). Funny once, confusing as a lesson.
- **Hints.** The two glyphs are enough. Nothing explains the thief, which is fine (P-01), but then its warning must be
  readable.
- **Multiple solutions.** Still several (worn vs dash; carry vs throw; stacking). Emergent: a shroom thrown at the
  guarding thief opens a pad right at D5's lip, the D6 launch spot (#38).
- **Soft-lock risk.** There is no geometry soft-lock. The supply can be drained by:
  - the origin bug (2 shrooms lost in my ~15 throws);
  - freed jellies sinking off D5;
  - shrooms left on D4/D5 after failed tries.
  
  The D7 backup still depends on the untested BatBug grip. Not a hard soft-lock yet, but the margin is smaller than in
  round 1.

## 2. Visual and spatial

- **Verticality** reads well once below: big drop, mesa, floating bowl island, exit high up with daylight.
- **From D0 the route is still not visible.** G, D4 and D5 are dark silhouettes; their point lights do not show on the
  contour shader. Only creatures light the room. (Round 1 P1-3, still open.)
- **G is the room's best viewpoint** (#15). Players reach it only with a sprint-jump plus a worn glide. Walking off
  lands 5 m short, on the floor beside the gecko pocket. That is fine, but most first-timers will not see this view.
- **Exit**: unmistakable from D5/D6 (#22, #39). The lip glow stones read as flat discs, acceptable.
- **The Head jelly** is the largest bright object in view whenever the player looks up 10–35° (#10, #11, #14).
- **The guard scene** composes well: the loot sits between the player and the exit glow (#34).

## 3. Creatures

| Creature | Interaction mode | Movement | Fits here? | Notes this round |
| --- | --- | --- | --- | --- |
| Bounce Shroom | LMB use, held or on the ground; now also a hard hit | Vertical | Yes | Hard hit works from above; flat throws miss its 0.5 m collider |
| Mushroom Tree | Passive | Small bounce | Yes | Unchanged |
| Cave Parachute | Held dash / worn glide | Dash, glide | Yes | Canopy works; Head mount blocks the view when looking up; freed loot drifts off edges |
| Skate Gecko | Corner + LMB catch, worn on Feet | Skating | Yes, on the warm floor | Good floor lesson; harmful on the domed islands |
| Ceiling BatBug | Grip ride | Climb | Yes | Not tested by hand; readable only near |
| Light Moth | Release | None | Yes | Still no job; on D5 it blocks throws |
| Thief Swift | Takes from you; shoo / throw / pick up | Removes a tool | Plausible (cave swift on an island) | See below |

**Thief Swift in detail**

- **Timing.** 4.4 s from landing to guarding. The 1.8 s watch phase is where the warning should be. At landing
  distance (7.6 m) the bird is 6–8 pixels wide (#19), so the theft feels sudden.
- **Readability.** The haul is readable because the loot is bright (#20). At 9 m the guarding bird is a gold dot on the
  loot (#22); at 5 m it reads well as a dark bird with amber eyes (#34). The Head jelly vanishing from the top of the
  view is a clear "it was taken" signal.
- **Frustration.**
  - It struck twice in a row and took the jelly both times. A player on D5 normally carries a jelly and a shroom.
  - Shoo or a throw frees the jelly at the lip, and it drifts west off D5 (x -12.4 → -14.9 in 12 s), then sinks (y 1.2
    → -6.3 in 32 s).
  - The player must then go down, get the jelly back, climb D4 and D5 again, and is robbed again once they have been
    more than 14 m away.
  - The step that follows (D5 → D6) has only 1.3–2.7 m of spare distance.
- **Does recovery teach?**
  - Picking up the loot teaches "empty hand" well.
  - Shoo teaches LMB on a creature, but the reward is losing the jelly.
  - The throw is the best idea (it gives throwing a real purpose). In practice it needs a steep aim-down, and the
    moths get in the way.
- **Look.** A dark body with a gold throat and amber eyes. The silhouette is good up close but too small at its
  working distance.

**Shroom hard hit:** yes, throwing is now meaningful, but only as a lob from above or with the arc preview. Where in
the Hollow is a shroom out of reach and worth opening? The thief scene and the lip pad. The D7 shelf shrooms would
open under their roof (not tested).

---

## Prioritized improvements

Owner decisions are marked **(owner)**. Numbers are suggestions to try, not tested values.

### P1: correctness and frustration

- **E1 (bug, CreatureThrower): a thrown creature can land at the world origin.**
  - Seen 3 times, each after a flat or grazing throw that hit terrain.
  - Likely cause: `FindFlightHit` uses a 0.25 m `SphereCast`. When a step starts already touching the ground, Unity
    returns distance 0 and `hit.point = (0,0,0)`, and `Land` then uses `hit.point + normal * 0.3`.
  - Fix idea: treat a zero-distance hit as "landed at `f.position`". Verify by hand.
- **C1 (Thief Swift tuning, owner picks):**
  - (a) A freed floating loot must not leave the island. Options: release it with a small push toward the island
    centre; set `edgeInset` 1.1 → 2.5 m; or make the thief drop floating loot on the inner side.
  - (b) Make the warning visible.
    - `watchSeconds` 1.8 → 2.5–3 s.
    - Model about 1.3×.
    - A brighter amber light pulse and a call while watching.
    - Roost on a small raised perch on D5 so its silhouette is against the exit glow.
  - (c) Limit repeats: steal at most once or twice per session, or skip a visit after a recovery **(owner)**.
  - (d) What it takes **(owner)**: stay random (current), prefer the hand, or never the last jelly. Random plus "never
    the only creature that can finish the next step" keeps the surprise without the loop.
- **E2: Head-mounted jelly blocks the view when looking up.** Keep it clamped to the top edge of the screen whatever the
  pitch, or shrink or fade it while looking up. Keep it visible while the canopy is open, since that is the feedback.
- **E3: Worn gecko on islands.**
  - Options **(owner)**: skating brakes when there is no input on slopes under ~12°; or skating only while moving with
    input.
  - Or keep the rule and flatten the island tops. Either way, a player should not lose D5 for wearing the gecko lesson
    item.
- **L1: D5 → D6 margin.** Worn 1.3 m and dash 2.7 m past the lip (driver), right after the theft. Shorten the gap by
  about 2 m, or lower D6 by about 1 m, then re-run the driver to check that unworn still falls short (now 1.3 m short).

### P2: level

- **L2: Show the route from D0** (round 1, still open). Put glowing creatures on D4/D5/G tops (a jelly near G, a moth on
  D4), or lower the balcony lip so the floor grove and mesa are in view.
- **L3: Make G discoverable.** It is the best view and the only worn-only target, but walking off misses it by 5 m. A
  jelly or two drifting over G, or a faint glow on its rim, would invite the sprint-jump.
- **L4: Moths on D5.** Move them out of the line between the landing side and the lip (or accept the mid-air pad as a
  feature **(owner)**).
- **L5: D7 cache** still holds only 2 more shrooms. Round 1's idea stands: a reward that is new knowledge or a new
  creature.
- **L6: Exit bend.** Round the inner corner so walking straight does not stall.

### P2: experience

- **E4: Throw aim.** Verify by hand that the arc preview is visible on dark terrain. Consider less upward lift when
  aiming down (now +0.18 at all pitches). Consider a larger creature-impact volume on the compact shroom (now
  1.4 × 0.5 × 1.4 m).
- **E5: Hotbar identity.** If the bar only shows filled or empty, a small creature colour dot per slot would help the
  switching lesson. Not verified closely; check by hand.
- **E6: A hand playtest** of what I could not do: held dash at D5 → D6 with a real pad placement, BatBug grip to D7,
  moth release, RMB pickup of the loot, and supply after 3 failed D5 → D6 tries with the thief active.

### P3: creatures (adaptations of existing ones)

- **Cave Parachute.** A freed or dropped jelly could prefer to drift toward the nearest open ground rather than over
  drops. That helps everywhere (loot, accidental drops). Global rule **(owner)**.
- **Light Moth.** Still no job. Round 1's wayfinding idea (release near D0 → it flies to the exit) is the cheapest way
  to fix L2 with creatures.
- **Bounce Shroom.** The hard hit works. If thrown shrooms often open in mid-air on small flyers (moths), consider
  ignoring hits on creatures under a size threshold.
- **Thief Swift outside the tutorial.** Its rules (one theft per visit, never eats, sits on loot) are sound for later
  regions. There, losing a floating jelly over a drop is a fair, dramatic moment rather than a teaching cost.

No brand-new creature is proposed this round. Round 1's Chimney Polyp (updraft for worn gliders) would still give the
worn glide a forgiving place at D5 → D6 instead of L1's geometry change **(owner)**.

## Screenshot index (`Temp/HollowPlaytest2/`)

- **D0, the nook and the floor:**
  - `01` D0 toward the exit; `02` arrival; `04` D0 edge looking down; `05` nook mouth.
  - `08` Head jelly; `09` belly shroom.
  - `10`/`11`/`14` the Head jelly blocking the view; `13` the same view without it.
- **G, D4 and the hard hit:** `15` from G; `17`/`18` D4 and its glyph; `23`–`28` hard-hit tries.
- **D5 and the thief:**
  - `19`–`22` theft sequence; `29`–`38` throws at the thief.
  - `32` mid-air pad after hitting a moth; `34` the thief guarding up close; `38` pad at the lip.
- **D6 and the exit:** `39`/`40`/`41`.
- **D7 and the gecko:** `42`/`43` D7 column; `44` gecko pocket; `46` skating.
