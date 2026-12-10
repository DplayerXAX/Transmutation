# Scavcrow (held boomerang)

The code is `Boomerang.cs`; the class name is unchanged so existing prefabs and placements keep working. The Scavcrow
is a black scavenger crow from Asura land. It wears a scrap of skull, and its bone-edged wings, spread, form the
boomerang's V. It belongs to neither side and turns the fight's own bombs against it. Held, it is the retrieval
boomerang ([BoomerangDesignPlan.md](../../../Docs/BoomerangDesignPlan.md)). The design comes from the held-weapon
creature proposal discussed with the owner. That proposal is a draft and its tuning is not approved.

## Behavior

### Free (wild)

**Glide.** It circles 4 m around its roost, 2.4 m above the ground. While the player is within 4 m it hangs still,
so the player can take it.

**Bombers first.** Every 0.4 s it looks for a living, unspent `RollingAsura` within 24 m. A bomber already armed
counts as four times closer.
- It takes a bomber only when that bomber has enemies within 30 m: Light or Dark creatures of the other side.
- **Swoop:** it flies at the bomber on a curved path at 13 m/s.
- **Grab:** within 1.1 m it grabs the bomber and lights its fuse (1.8 s). The bomber flashes while carried.
- **Toss:** it climbs to about 6 m and flies toward the middle of the nearest cluster of the bomber's enemies. Within
  10 m of them, or after 3 s, it throws the bomber in a ballistic arc. The bomber goes off where it lands.

**Soldiers.** If there is no bomber to take, it hunts a foot soldier, at most once every 7 s. A target must be a Light
or Dark creature with an `AsuraMotor`, no larger than 2.2 m.
- It lifts the soldier to 9 m above the ground and lets go.
- On landing, the soldier takes 5 damage for each metre fallen beyond the first 2.
- Lanceflies, held weapons, linkages and the player are never taken.

**Rest.** After each drop it hovers for 1 s, then glides back toward its roost.

**What it cannot do.** It cannot be picked up while it swoops or carries something. Anything it is carrying cannot be
targeted, because the creature's colliders are off and its logic is paused.

**Poke (LMB on a gliding crow, INPUT-02).** This does the same job as a held throw.
- It flies along your look direction and grabs the first thing you could carry near that line, within 15 m.
- It sets the thing down about 1.8 m in front of you. It does not take that thing back for 10 s.
- A fetched bomber keeps burning only if it was already armed.

### Held

Hold LMB or RMB to throw, or tap RMB to put it down. The crow tucks into a spinning blade and flies straight
toward the aim point. It can retrieve one creature on that outbound pass. At the first contact or at the end of
its range, it curves back to the player's hand. The return follows the hand while the player moves.

New: when it fetches a bomber that is armed or lit, the fuse is set to at least 3 s. A lit fuse no longer goes out
when the bomber is picked up, so you can catch it and throw it on. Hold it too long and it goes off in your hand.

### Health

80 HP and polarity None. It is no longer invulnerable. When it dies it drops what it carries and falls. Non-colony
Asuras of either side can attack it.

## Setup

- **Prefab:** `Assets/Prefabs/Creatures/Asura/Boomerang.prefab`, made by `HeldWeaponSetup`.
- **Body:** Tools > Creatures > Asura > **Rebuild Scavcrow Body** (`HeldWeaponSetup.BuildScavcrowBody`). It rebuilds
  everything under `Visual` from primitives and sets gravity off and max health 80.
- **Animation:** `Boomerang` spins `Visual` during a throw. It flaps and sweeps the `Wing L` and `Wing R` pivots. If you
  rebuild by hand, keep those names.
- **Materials:** `Scavcrow Feather`, `Scavcrow Eye`, and `Greatsword Material` (bone).
- **Tuning:** on the component under **Wild**, plus `heldBomberFuse`.
- **Rolling Asura change:** `RollingAsura.LightFuse(seconds)` lights a fuse that keeps burning while the bomber is
  carried. Only a bubble capture puts it out.
- **Test scene:** `Scene_WeaponTest` has a `Wild Scavcrow` above the middle and one `Rolling Light` and one
  `Rolling Dark` near the skirmish. The rack boomerang is wild as well and roosts at the rack. See
  [LanceflyREADME.md](LanceflyREADME.md).

## Verification

Done on 2026-12-06 in `Scene_WeaponTest`. Scene setup and actions were scripted with Editor evals. No console errors
or exceptions.

- **Bombers:** within 2 s the wild crow snatched `Rolling Light` and lit it. It tossed it into the Dark soldiers, and
  both bombers went off in the middle of the fight. Every soldier there dropped from 100 HP to about 25.
- **Soldiers:** it lifted `Melee Light 1` and dropped it. The soldier was on 19 HP and died from the fall. A dropped
  `Ranged Light` lost 28 HP.
- **Held throw:** the rack crow, held by the player, fetched a lit bomber from 6 m. The fuse rose from 1.1 s to 3 s,
  the bomber was set down beside the player, and it went off there.
- **Poke:** fetched an unlit bomber about 20 m to the player. The bomber stayed unlit, and the crow left it alone
  afterwards.
- **Pickup:** a lit bomber picked up by the player kept burning and went off in the hand.
- **Looks:** the body and the held view were captured and look right. The crow sits in the right hand with its wings
  spread.

Not yet verified:
- A real mouse throw or poke. The tests called `Launch` and `ReceiveInteraction` directly.
- Throwing a lit bomber on from the hand.
- Basilt terrain, and the crows in `Scene_World` and `Scene_Yoyo`.

## Known limits

- No roost tower or nest: it glides around wherever it was placed or last landed.
- Steering is direct. It does not path around walls, so a wall can block a swoop until the 4 s timeout.
- With no bomber in sight, it may take soldiers of both sides; it has no preference.
- Basilt colony fighters target only opposing fighters and linkages, so they ignore it.
- Primitive-built body, no rig. No dedicated sounds; it reuses `Play_PickUp`.
