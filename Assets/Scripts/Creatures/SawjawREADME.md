# Sawjaw (held chainsaw)

`Chainsaw.cs` keeps its class name so existing prefabs and placements still work. The Sawjaw is a rust-plated root
worm from Asura land. Its toothed jaw runs like a saw chain. It belongs to Light or Dark and feeds on the other
side's linkage roots, cutting through any soldiers in the way. Held, it is the existing chainsaw drive.
Design background comes from the held-weapon creature proposal discussed with the owner. That proposal is a draft;
its tuning is not approved.

## Behavior

**Polarity:** a Sawjaw placed with polarity None picks Light or Dark at random when it spawns. Its eyes glow in that
colour.

**Free (wild)**
- **Crawl:** wanders slowly (2 m/s) within 6 m of where it settled. Its teeth creep.
- **Pick a target:** about once a second it looks for the nearest **non-permanent `AsuraLinkage` of the opposite
  side** within 60 m. If there is none, it looks for any opposite-side creature within 7 m instead, including a
  player whose coat targets them.
- **Rev (0.6 s):** the teeth spin up. This is the tell.
- **Charge (up to 6 s):** runs at the target, turning at most 90°/s and speeding up to 16 m/s.
  - Every creature it touches on the way takes one cut, scaled by speed: up to 70 damage at full speed.
  - A wall, or running out of time, ends the charge in Recover.
- **Gnaw:** when the jaw reaches a linkage, it stays on and saws it for 45 damage per second until the node dies.
  A 300 HP node lasts about 7 s.
- **Recover (1.5 s):** stands still. It can be picked up in every state except Charge.

**LMB on a free Sawjaw (INPUT-02):** after a 0.25 s rev it charges straight ahead for 1.5 s, like a held trigger
pull. Stand aside. Prompt: "Provoke".

**Held:** the existing chainsaw. LMB starts the drive, and the player rides behind the jaw. The body teeth run
while it drives.
- A player coated in the **opposite** blood gets bitten for 6 every 1.5 s.
- After 3 bites it cancels the ride and escapes the hand.

**Health:** 160. It is no longer invulnerable.

## Setup

- **Prefab:** `Assets/Prefabs/Creatures/Asura/Chainsaw.prefab`, made by `HeldWeaponSetup`.
- **Body:** Tools > Creatures > Asura > **Rebuild Sawjaw Body** (`HeldWeaponSetup.BuildSawjawBody`).
  - Keeps the `Blade tip` transform, which the drive ride pose uses.
  - Builds the body from primitives: head, crest, saw jaw, mandibles, 4 eyes, 9 upper + 9 lower `Tooth*` parts,
    3 plated segments with bristles, and a tail.
  - Sets a box collider, mass 3, max health 160 and a `HoldGrip`.
- **Naming contract:** `Chainsaw` slides the `Tooth*` children along local Z as the saw chain and lights the `Eye*`
  children in its polarity colour. Keep those name prefixes if you rebuild by hand.
- **Materials:** `Chainsaw Housing` (rust), `Sawjaw Plate`, `Sawjaw Jaw`, `Greatsword Material` (teeth) and
  `Lancefly Eye`.
- **Tuning:** on the component under **Wild** and **Held by an enemy**.
- **Not standalone:** linkage cutting needs `AsuraLinkage` nodes in the scene. Without them it only lunges at nearby
  enemies.

## Verification

Tested on 2026-12-06 in `Scene_WeaponTest`. The scene now also has `Linkage Light` and `Linkage Dark`, two standalone
non-permanent linkages at the far corners, plus a `Wild Sawjaw Dark`. See [LanceflyREADME.md](LanceflyREADME.md).
- The Dark Sawjaw revved and charged the Light linkage at about 15 m/s. It gnawed the node from 300 to 0 in about
  7 s, while defenders shot it down to 48 HP.
- The rack chainsaw rolled Light and went for the Dark linkage. Cover blocked it once; it recovered, charged again
  and destroyed the node.
- With no linkages left, both lunged only at nearby opposite-side creatures.
- The new body rendered correctly, with the teeth running.

Not yet verified:
- The held (non-drive) view with the new `HoldGrip`.
- Driving with the new body.
- The opposite-coat bite and escape.
- LMB on a free Sawjaw.
- Basilt or other level terrain.

## Known limits

- Basilt colony fighters target only opposing fighters and linkages, so they ignore it. Non-colony Asuras fight it
  normally.
- There are no link lines to cut. "Cutting a linkage" means killing the node.
- The pickup chainsaw placed in `Scene_World` (island 13) is an unpacked copy. It now crawls and charges like a wild
  Sawjaw but keeps the old visuals until it is replaced with the prefab.
- The carrier's `KeepOutOfWalls` pulls long held items toward the eye when they touch the ground, so the held pose
  may clip near the camera.
- Primitive-built body, no rig. No dedicated sounds.
