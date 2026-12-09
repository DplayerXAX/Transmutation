# Bonemaul (held greatsword)

`Greatsword.cs` (class name kept for existing prefabs and placement). A heavy, bone-plated Asura-land beast. It belongs
to neither side and breaks up crowds of soldiers from both. Held, it is the greatsword's leap-and-slam weapon.
Design background: the held-weapon creature proposal discussed with the owner (draft, not approved tuning).

## Behavior

**Free (wild)**
- Plods slowly (1.2 m/s) within 5 m of where it last settled.
- Every 0.5 s it looks within 20 m for a **crowd**: at least 3 living creatures that belong to a side (Light or
  Dark, either or both) within 4 m of one another. Neutral creatures, including the other held weapons, never count.
  This makes it break up fights and the 3-ally capture of a linkage.
- **Crouch (0.8 s):** turns to the crowd, squats low and shakes. This is the tell.
- **Leap:** a ballistic arc peaking 4 m up that lands on the crowd's centre. On landing it **slams**: everything within
  6.75 m takes 35 damage and is thrown up about 4 body heights (8 m). A player standing in the ring takes the hit on
  their coat and is thrown up 3 body heights. The held slam keeps its own 10-height knock-up.
- **Recover (2.5 s):** stands winded, and can be picked up. Wild leaps are at least 7 s apart.

**LMB on a free Bonemaul:** it hops and slams in place after a 0.35 s crouch (INPUT-02). Stand clear.

**Held:** unchanged greatsword. LMB jumps the player up, then slams down for the same ring of damage and knock-up
(creatures only, not the player). It cannot be picked up mid-crouch or mid-leap. No carry size limit.

**Health:** 220, polarity None, no longer invulnerable. Non-colony Asuras of either side attack it. Basilt colony
fighters only target opposing fighters and linkages, so they ignore it.

## Setup

- Prefab: `Assets/Prefabs/Creatures/Asura/Greatsword.prefab`, made by `HeldWeaponSetup` and placed in Basilt by
  `WorldPopulate`. Body: Tools > Creatures > Asura > **Rebuild Bonemaul Body** (`HeldWeaponSetup.BuildBonemaulBody`).
  It replaces the slab with a body under the `Blade` pivot. The pivot sits at the tail, where the hand grips it, and
  the body runs forward along +Z. It also sets a box body collider, mass 6, max health 220 and a `HoldGrip` (head
  raised 35° ahead).
- `Greatsword` swings the `Blade` pivot about X: head down to slam, up while rising, squashed during the crouch.
- Materials: `Greatsword Material` (bone), `Bonemaul Hide`, `Bonemaul Eye`.
- Tuning is on the component under **Wild**.

## Verification

Done on 2026-12-06 in `Scene_WeaponTest`. A wild Bonemaul stands between the weapon rack and the skirmish (see
[LanceflyREADME.md](LanceflyREADME.md) for the scene). It ignored the rack and, about 3 s in, crouched, leapt about
14 m into the brawl and slammed: every soldier there lost 35. A held slam launched the wild one, as expected. No new
console errors. In the first version the rack counted as a crowd, and the 10-height knock-up threw a Bonemaul over the
arena wall. Both were fixed: crowds now need sides, the wild slam got its own knock-up, and the arena walls are 24 m.

Not yet verified: the player-hit branch of the wild slam, LMB on a free one, throwing it, Basilt terrain, and how
it feels to carry a 2 m beast.

## Known limits

- No fossil-dome habitat or perching. It plods on open ground and leaps straight at crowds, even across gaps.
- A creature thrown out of a level has no kill plane, so it falls forever (an existing project issue).
- Primitive-built body, no rig. No dedicated sounds.
