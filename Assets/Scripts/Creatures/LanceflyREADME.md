# Lancefly (held spear)

`Spear.cs` (class name kept for existing prefabs and input routing). A hovering Asura-land hunter shaped like a
spear. It belongs to Light or Dark and picks off **wounded** creatures of the other side. Held, it is the spear
weapon. Design background: the held-weapon creature proposal discussed with the owner (draft, not approved tuning).

## Behavior

**Free (wild)**
- Hovers about 1.6 m above the ground, wandering within 4 m of where it last settled.
- When the player is within 4 m (`settleNearPlayer`) it stops wandering and hangs still, so RMB can grab it.
  At runtime it adds a capsule collider along the shaft; the prefab only has a small sphere at the butt, which
  aiming at the visible shaft missed.
- Every 0.4 s it looks for prey within 18 m: an eligible opposite-polarity combat target, visible, at or below
  half health. For the player this means a coat of the opposite blood at 50 or less. Healthy targets, carried
  creatures, invulnerable creatures and Asura linkages/homes are ignored.
- **Windup (0.6 s):** turns to the prey and draws back. This is the tell, with a dark-red blade.
- **Dash:** 26 m/s straight line, past the prey's position by 3 m. Everything on the line is struck once
  (20 damage, 6 m/s knockback), so it pierces bystanders too.
- **After a hit** it climbs up and away (hit and run), recovers for 1.6 s, then hovers there.
- **After a miss** into terrain it is lodged for 2.5 s. It can be pulled out (picked up) while lodged.
- Kills deepen its blood color. The blade always shows its side: gold for Light, purple for Dark.

**LMB on a free lancefly:** provokes the same thrust it makes in hand, a short 8 m dash where the player looks
(INPUT-02). If that dash misses, it lodges as above.

**Held:** unchanged spear weapon. Tap or hold LMB to charge, release to thrust (see `CarriedPrompt`). It cannot be
picked up mid-windup or mid-dash. Held by a player whose coat is the **opposite** blood, it shakes and bites the coat
(6 every 1.5 s). After three bites it breaks free and may then hunt that player.

**Health:** no longer invulnerable (prefab max health 100). Non-colony Asuras of the other side attack it. Basilt
colony fighters only target opposing fighters and linkages, so they ignore it.

## Setup

- Prefab: `Assets/Prefabs/Creatures/Asura/Spear.prefab`, made by `HeldWeaponSetup` (Tools > Creatures > Asura >
  Create Held Weapons) and placed in Basilt by `WorldPopulate`.
- Polarity: prefab instances authored as `None` are resolved to Light or Dark at random on Awake. New setup runs
  author `Random`. Set `initialPolarity` on an instance to fix its side.
- Tuning lives on the component under **Wild hunting** and **Held by an enemy**.
- Body: a dragonfly built from primitives under the `Blade` pivot (lance nose, compound eyes, thorax, four wings,
  segmented abdomen, legs), made by Tools > Creatures > Asura > **Rebuild Lancefly Body**
  (`HeldWeaponSetup.BuildLanceflyBody`). The body runs along local +Y, nose first, with the back toward local -Z.
  `Spear` tints the shell parts (those sharing the first part's material), lights the eyes in its side's colour,
  and flaps the `Wing*` pivots: a buzz in flight, folded back in a dash, idle in the hand, frantic while biting,
  drooped in death. Materials: `Spear Material` (shell), `Lancefly Lance`, `Lancefly Eye`, `Lancefly Wing`.
- Held pose: a `HoldGrip` on the prefab (grip behind the thorax, `heldEuler` 90,0,0, follows pitch) holds it like a
  lance, nose along the view. Charge and windup draw the body back along its length; a thrust pushes it out.

## Verification

Test scene: `Assets/Scenes/Scene_WeaponTest.unity`, built by `WeaponTestSceneSetup` (Tools > Creatures > Asura >
Create Weapon Test Scene; delete the scene to rebuild). A 60 m arena with 24 m walls: all five weapons on a rack
beside the player start, two wild lanceflies (one Light, one Dark) on the flanks, a wild Bonemaul in the middle, a wild Dark Sawjaw, two
non-permanent linkages (`Linkage Light`, `Linkage Dark`) in the far corners for the Sawjaw to gnaw, a wild
Scavcrow over the middle, one Rolling Asura per side for it to snatch, and
three melee plus one ranged Asura per side skirmishing at the far end. A lodge wall behind them tests misses. The skirmish ends in under a minute, so
re-enter Play mode for a fresh one. Fallen Asuras leave blood for the opposite-coat bite test.

Done on 2026-12-06 in an unsaved throwaway scene (ground cube, one Light lancefly, two Dark `MeleeAsura`):
the lancefly ignored both while healthy, struck the one damaged to 40%, retreated, then killed it on the
second pass. Poked toward the ground, it lodged and freed itself afterward. No new console errors.

Not yet verified in play: holding it (thrust, opposite-coat bites and escape), pulling it out while lodged, throws,
and behavior on Basilt's procedural terrain.

## Known limits

- It drinks no actual blood drops and does not heal. Kills only change its color.
- No perching on columns or vines; it hovers over open ground.
- The dash moves kinematically and does not slide along terrain. A miss stops at the first solid hit.
- Primitive-built body, no rig or skinned mesh; wing beats are code-driven. No dedicated sounds.
