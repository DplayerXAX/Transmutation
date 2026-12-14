# Creatures

Interactive creatures and passive carryable items derive from `Creature`.
Shaders for them are in `Assets/Shaders/Creatures`.

Use this README, the individual local creature guides, and the owning code/prefabs for current behavior and player-facing uses. The owner has confirmed that the older **Creature Wiki** in
[Transmutation Design Docs](https://docs.google.com/document/d/17oOwAjg1onIAHYJW-9AEE0JaH0u00GqgwTtQK19nS0Y/edit?tab=t.2eknj3ryt44y)
is not well updated; treat it as background and check its claims against local implementation.

**Every creature has a prefab** (owner rule, see the [project README](../../../README.md)): a prefab under `Assets/Prefabs/Creatures/` whose model is visible in Edit mode. Scenes place instances of it; runtime spawners instantiate it. No creature is assembled with `AddComponent` at Play, and no scene marker stands in for one.

**Maintenance:** when changing a creature, keep its local guide accurate. If none covers it, create a concise `<CreatureName>README.md` here (or `README.md` in its own folder) and add a link in this index. Cover relevant behavior/controls, setup, verification and limits; related creatures can share a guide. See [AGENTS.md](../../../AGENTS.md).

## Creature (base class)

`Creature.cs` holds only what all creatures share:

- **Identity:** `creatureName` (shown in prompts and the meditation journal).
- **Wind:** `windResistance` (0 = carried fully, 1 = immune; virtual `WindResistance`). The velocity helpers
  (`SetCreatureVelocity`, `SetLocomotionVelocity`, `SetCreatureHorizontalVelocity`, `MoveCreature`) add the
  current wind offset, so motors feel `WindArea` wind without extra code. See [Wind](../Physics/Wind/README.md).
- **Lifecycle:** subclasses override `InitializeCreature()` (instead of Awake) and `TickCreature(dt)`
  (called each frame while simulation runs). `SetSimulationEnabled` pauses logic and Age;
  it does not freeze the Rigidbody. Bird Hunger follows this simulation clock too.
- **Lifespan:** `Age` is remaining lifetime (default 40), spent at `Age Rate` per second
  (default 0) while simulation runs. At zero, `Die()` records death and disables logic.
  `IsDead` is the single serialized death state and prevents capture release from resuming a dead creature.
  `Die()` retains the original active, visible, collidable body, releases carry/web/bubble ownership,
  and gives mobile corpses passive gravity physics. Compost and Sky Web stay stationary.
  `Died` notifies independent components once, after ability cleanup; listener exceptions
  are isolated so normal death behavior continues. Only shared lifespan expiry then calls
  `OnAgeDeath()` for age-specific remains; birds use it to leave bones.
- **Consumption:** `Consume(consumer)` is an overridable effects hook with an empty base implementation.
  It does not call `Die()` or destroy anything. `TryConsumeFood(food)` checks diet and claims
  food once, calls its consumption hook, then separately calls death and removes the original.
- **Invulnerable:** override to `true` for structural or unique creatures. `ApplyDamage` then refuses all
  damage before the `Damaged` event, and erosive water does not age them. Direct `Die()`, `SetRemainingAge`
  and consumption still work.
- **Heat:** a shared float. `AddHeat`, `SetHeat`, `SpendHeat` (returns the amount actually removed),
  and the `OnHeatChanged()` hook.
- **Diet:** inherited food tags, accepted diet tags, and a same-type eating option.
  `CanEat(target)` checks shared dietary compatibility; individual creatures can add further conditions.
  See [CreatureDietREADME.md](CreatureDietREADME.md) for setup and examples.
- **Nutrition:** one food object's total meal value (default 120), independent of diet.
  Bird eaters split it among eligible nearby birds; their Hunger affects food attraction.
- **Interaction:** `ReceiveInteraction(CreatureInteraction)` is called on left click.
  `InteractionPrompt` (verb, e.g. "Ignite") and `CarriedPrompt` feed the prompt HUD. Null = no prompt.
  `CanUseWhileCarried` explicitly opts into held-use priority. That use consumes left-click even on cooldown.
  `PickupActionPrompt` / `ReceivePickupAttempt` allow a pickup action without beginning a carry.
- **Carry:** `TryBeginCarry` / `PullTowards` / `EndCarry` let `PlayerCreatureCarrier` move the creature with
  forces without stopping its behaviour. A Rigidbody is added if the creature has none.
  Subclasses use `MoveCreature`, `SetCreatureHorizontalVelocity`, full-3D `SetCreatureVelocity`,
  and `FaceCreature`; they yield movement to carrying or bubble capture. `SetMovementPhysics`
  updates the eventual release physics while a creature is held or bubble-captured.
- Carry Physics settings: `carryStrength`, `carryDamping`, `maximumCarryAcceleration`, `maximumCarryDistance`.
- **Worn and influence:** a creature put away on a part of the player's body (not in the hand) is **worn**
  (`IsWorn`, `WornBy`). Override `AddWornInfluence(ref PlayerInfluence)` to change the player while it is worn,
  for example `influence.FallSpeed *= 0.5f`. The influence is asked every physics step and has nothing to undo.
  `OnWornStarted` / `OnWornEnded` are for looks and sounds. By default, worn creatures of the same species apply once
  (`WornInfluenceKind`). See [Movement: Worn creatures and influence](../Movement/README.md#worn-creatures-and-influence).

To add a creature: subclass `Creature`, implement `TickCreature`, and use the protected movement helpers.
If overriding `OnEnable` or `OnDisable`, call base so the active-creature food registry and
carry/capture cleanup still run. Hunger is currently bird-specific; Nutrition belongs to every creature.

## Food, nutrition, and death

Health damage also starts the shared `CreatureHurtResponse`: a short red tint and safe visual
recoil where a separate collider-free Visual pivot exists. Ashura compose the recoil with their
locomotion/attack animation. Procedural fire and recycle shaders expose `_CreatureHurt` for the
same feedback. Age loss and rejected damage do not trigger it. Hurt presentation never changes
carry/capture ownership or applies physical push; successful attacks and explosions use
`CreatureImpulse` separately. See [AsuraPrototype.md](AsuraPrototype.md) for the contact showcase.

| Setting | Default | Meaning |
| --- | --- | --- |
| Food Tags | None | What this creature provides as food: Meat, Plant, Matter, or a combination. |
| Diet Tags | None | Food categories this creature accepts. Everything also accepts untagged creatures. |
| Can Eat Same Type | Off | Allows compatible food with the same concrete script class; self-eating is always rejected. |
| Nutrition | 120 | Total value of this food object, independent of its tags. |
| Age | 40 | Remaining lifetime, rather than elapsed time. |
| Age Rate | 0 | Lifetime spent per simulated second; zero disables automatic ageing. |

`CanEat(target)` checks dietary compatibility only. It does not seek food, check contact,
or apply nutrition. A feeding behavior must check its own readiness and reach conditions.
`TryConsumeFood(food)` then claims the food once, runs `food.Consume(eater)`, separately
runs `food.Die()`, and destroys any surviving original. Failed and duplicate attempts do not
repeat the meal. Food's simulation may be paused or dead; the eater must be active and running.

Override `Consume(consumer)` for the food's special effects; the base hook is empty and does
not kill or destroy anything. Override `OnDeath()` to stop abilities and release owned occupants;
never destroy, deactivate, or replace the corpse there. Death sets Age to zero and disables simulation.
For remains specific to lifespan expiry, override `OnAgeDeath()`. The shared Age countdown
calls it once after `Die()` and all `Died` listeners; the default hook does nothing. Direct
`Die()` calls (including Inspector Kill) and consumption never run this hook, even though
all deaths set Age to zero. A listener consuming or removing the original skips this hook.
Birds leave the flock on every death. Age expiry replaces the bird with one Bird Bones object,
preserving pose and motion after attachment release; other deaths retain the original corpse.
Bird Bones initialize as dead remains without a death event. Consuming food removes its original
even when base death alone would leave that object in place.

`SetRemainingAge(value)` is an assembly-internal lifetime setter. It clamps at zero and
uses the same age-death path even during simulation pause; it cannot revive dead creatures
or mutate food already pending consumption. It contains no food selection or Age-transfer rules.

The inherited Inspector shows read-only **Is Dead** and **Simulation Running** values in Play Mode,
including mixed values for multiple selections. **Kill** calls normal `Die()` on active scene
creatures; it cannot revive them. The serialized flag survives script reloads and is not directly editable.
Simulation pause does not change `IsDead`, freeze physics, or determine pickup eligibility.
Eating, Goo application, composting, popping, and transformation own intentional removal separately.

Bird meals cache nutrition and food identity/position before callbacks, then share nutrition
only after accepted consumption. A food's `Consume()` override does not have to call base
to provide nutrition. Corrupt Seed infection applies only to its actual eater; nearby birds
receive nutrition without infection. Fire Eater retains its separate legacy feeding routine.

## Bird hunger and shared meals

| Bird setting | Default | Meaning |
| --- | --- | --- |
| Hunger | 50 | 0 is full; 100 is very hungry. |
| Hunger Rate | 0.25/s | Increases while simulation runs, including carrying. |
| Appetite Threshold | 20 | Below this, the bird does not seek or physically eat food. |
| Nutrition Sharing Radius | 10 m | Distance from the food within which eligible peers receive a share. |
| Hunt Desire | Existing tuning | Maximum food attraction weight; authoring and runtime overrides are preserved. |

At or above the appetite threshold, `EffectiveHuntDesire = HuntDesire * Hunger / 100`;
below it, the effective weight is zero. This scales only the food attraction contribution
alongside the other flock weights. Speed and acceleration remain capped. Hunger stops
at 100 without starvation death or any change to Age. Web/bubble capture, simulation pause,
disabling, and death stop hunger growth; carrying alone does not.

One accepted meal splits its fixed Nutrition budget among the eater and compatible hungry
flying birds within the sharing radius in the same scene. Peers may come from another
spawn area or be targeting another food. Birds below the appetite threshold may receive
shares while Hunger is positive. Full, carried, captured, paused, disabled, dead, or
already-consumed birds cannot receive shares. The actual eater is included even when a
large food's origin is outside the peer radius.

Shares are equal, capped at each bird's Hunger. Unused portions are redistributed among
birds still needing food; discard any remainder once all are full. A 120-point meal reduces
Hunger by 20 each for 6 hungry birds, or 5 each for 24. At the default rate, 24 birds need
roughly three such meals per minute to maintain collective hunger, excluding wasted surplus.
Sharing uses current Rigidbody positions and reusable buffers rather than the last octree snapshot.

Food attraction still needs to bring the bird into collider contact: Hunt Radius is detection
distance, not an automatic feeding radius. See [BirdFlockPrototype.md](BirdFlockPrototype.md)
for tuning and [CreatureDietREADME.md](CreatureDietREADME.md) for compatibility rules.

Explicit validation menus include **Validate Creature Diet**, **Validate Bird Life and Food
(Play Mode)**, **Validate Bird Hunger and Sharing (Play Mode)**, and the bird octree/runtime/web
checks. Play Mode checks create disposable test scenes only when invoked. Reports are written
under `Temp/BirdFlockValidation`.

**Validate Bird Life and Food (Play Mode)** also checks retained bodies, serialized death,
Inspector multi-selection, passive corpse physics, ability shutdown, occupant release, and
age-only bird bones (including automatic fallback, carried death, and notification order).
Goo, Compost, bubble, and infection validations cover intentional consumption/removal separately.

## The fire cycle

```text
FireSource --heat--> FireFlower --blooms--> FireBubble --falls, lies still--> new FireFlower
                                                 \
                                                  FireEater eats a fallen bubble --digests--> FireFlower
```

| Script | What it does |
| --- | --- |
| `FireSource` | Stores Heat and radiates it each physics step to every creature inside its trigger sphere, less with distance. The trigger radius follows the remaining Heat. Carried, left click shoots a fire bubble along the view (`shotHeat` 20 from its own Heat, `shotSpeed` 4, it keeps that heading). |
| `FireFlower` | States: Closed, Heating, Blooming, Recovering. Heat spreads its linked `DensityShapeOverlay`s outward and grows its body cylinder. At `bloomHeatThreshold` (70) it blooms, spawns one `FireBubble` per shape (sharing leftover Heat), then pulls the shapes back in. |
| `FireBubble` | Floats on one heading with sway, then falls (lifetime or `fallStartWorldY`). After lying still for a delay it turns into a `fireFlowerPrefab`. Its shader flow speed follows Heat. |
| `FireEater` | Wanders on the ground (aligns to the surface normal, slides along walls, unsticks itself). Seeks fallen bubbles within `detectionRadius`, flees the player inside `playerAwarenessRadius` unless eating, digests, then plants a Fire Flower. |

The flower's shape comes from `MarchingCubes/DensityShapeOverlay` objects injecting density into a
`MarchingCubesVolume` (see `Scripts/MarchingCubes/README.md`).

### Heat haze

`HeatHaze` makes heat visible as a 3D heat wave: shells of evenly spaced dots swell outward from the warm thing and
fade, one after another. Each shell's surface folds with slow waves; crests carry bigger, brighter dots (trough red,
heat colour, pale crest), the far side of a shell is dimmer, and a few horizontal bands glitch to cyan / magenta now
and then (shader `Capstone/Effects/HeatHaze`, loaded from `Assets/Shaders/Effects/Resources`).
It only reads heat; it never changes it.

- **Auto attach:** at runtime it is added to every `FireSource`, `FireBubble`, `FireFlower` and `FuzzCreature`
  (through `Creature.Activated`), and to `BoneChild` / `BoneKiln` when they build. Add it by hand to any other
  Creature to show its `Heat`.
- **Intensity (0..1):** `Heat / fullHeat` for creatures (`baseline` keeps always-hot fire bubbles going),
  `Warmth` for the bone child and mother. Eased, so the haze swells and settles. Below `threshold` it is hidden.
  The look follows intensity squared: low heat shows only a sparse scatter of small, faint dots (about 12%);
  the full dense, bright shells need real heat. Fire sources use `fullHeat` 6000, fire bubbles 40, fuzz 25.
- **Shells:** centred on the heat (the mother's kiln heart or, once awake, her skull; a child's chest). They leave at
  `inner` and fade at `radius` (a fire source uses its radiation radius); more intensity = wider shells and deeper
  folds (`fold`). `shells`, `dotsPerShell`, `cycle` (seconds per shell) and `dotScale` are set per kind in
  `HeatHaze.Attach`.
- **Cost:** one draw per source. The dotted shell mesh (Fibonacci spheres) is built once per count and shared;
  radius, folds and colour are all in the vertex shader.
- **Bone mother:** wider and deeper than before (radius 20, fold 0.11, 5 shells) and faintly visible while cold
  (`baseline` 0.3, which also counts for the mother).
- **Scenery heat:** a HeatHaze on an object without a creature shows its `baseline` as intensity. Flame Canyon's
  `CanyonSteam` (Realm) can use this (`look` = DottedShells: 3-4 stacked hazes per seep). Its default look is
  Shimmer: one camera-facing column per seep drawn with `Capstone/Effects/HeatShimmer` (Effects/Resources) that bends
  the scene behind it in climbing waves through the URP Opaque Texture, with a few warm dots drifting up; SmokePuffs
  is the original particle steam. Scenery hazes are only drawn within 170 m of the camera.

### Filter Moss

`FilterMoss` (World/`FilterMossGrowth` plants it): a dark moss cushion with glassy tips that glows only when sunlight
reaches it through water (it marches the sun ray through `WaterSystem.Sample`; terrain blocks it). More water on the
way = brighter; the colour is the water's `tintColor`; within 3 m of water it is wet and glows at half strength.
With no water it fades to black. Lit moss shows an unfogged halo and, within 140 m, a small lamp (distant landmark). Under rock in the dark caves: no halo or lamp, its tips glow and uncover the ground (CaveReveal) like the other cave creatures. Check: `Temp/MossPlay.request` (`Editor/MossPlayCheck`).
RMB carries it like any creature; set it down under water to light a new spot. In Scene_World `FilterMossGrowth`
boots itself, waits for the terrain and water, and plants up to 60 cushions at water edges and under hanging blobs;
the Console reports how many are lit. Known limit: shore moss away from the sun's path through water stays at half
glow or dark.

## Other creatures

**Mushrooms** (BounceShroom, Mushroom Tree, Mushroom Essence) form one life cycle of carryable spring
platforms and growing bouncy caps. See [MushroomREADME.md](MushroomREADME.md) for the look, the tree's
Growth and Static controls, and the bake tools.

**Skate Gecko** is picked up (RMB, or caught with LMB), then worn on the feet (put away in the inventory) to skate; riding it is the older way.
See [SkateGeckoREADME.md](SkateGeckoREADME.md).

**Thief Swift** (2026-12-06) is a small cave swift. It snatches one random creature from the player's hand or body,
then sits on it at the far edge of its platform. Pick the loot up, poke the thief or hit it with a throw to get it
back. It never eats what it took. See [ThiefSwiftREADME.md](ThiefSwiftREADME.md).

**Ceiling BatBug** crawls on floors, walls and ceilings, serves as a moving handhold,
and lays one replacement egg per lifetime. See [CeilingBatBugREADME.md](CeilingBatBugREADME.md)
for controls, lifecycle, habitat tuning and setup.

**Recycle Network** is the rooted fungal replacement for the old Compost platform.
It consumes corpses, expands over terrain and grows portable Goo-producing flowers.
See [RecycleNetworkREADME.md](RecycleNetworkREADME.md) for growth, flower limits,
resource costs, surface attachment and seeding.

**Ore Colossus** is a huge, peaceful creature on four long legs that roams the procedural map with a geode
shrine on its back, after Elden Ring's Walking Mausoleum. Its stomps fling the player. Only erosive water
wears away the giant ore heart on its back (an `ErosionTarget`), carving it wherever it touches. When it rests
it kneels with its tail down as a ramp, so the player can walk up onto its back to reach the ore. The
shattering heart drops one **Geode Larva**, and the colossus kneels for good: its tail becomes a ramp and its
body becomes walkable and climbable static remains. Carried, the larva's left click gives its stored life (Age)
to the creature under the crosshair, and it recharges near any colossus. Set down, it radiates an aura in which
creatures do not age. See [OreColossusREADME.md](OreColossusREADME.md).

**Lancefly** (`Spear`) is the held spear as a hovering Asura-land hunter. Free, it sides with Light or Dark,
draws back and pierces wounded opposite-side creatures (including a weakly coated player) in a straight dash, then
retreats; a missed dash lodges it in terrain. Held, it is the charge-and-thrust spear, but it bites and escapes a
player coated in the opposite blood. See [LanceflyREADME.md](LanceflyREADME.md); all held weapons can be tried in `Scene_WeaponTest`.

**Bonemaul** (`Greatsword`) is the held greatsword as a heavy, neutral Asura-land beast. Free, it leaps at crowds of
three or more side-aligned creatures and slams the ground, launching everything around the landing. Held, it is the
leap-and-slam weapon. See [BonemaulREADME.md](BonemaulREADME.md).

**Sawjaw** (`Chainsaw`) is the held chainsaw as a Light or Dark Asura-land root worm. Free, it revs and charges the
nearest opposite-side linkage node, cutting soldiers in its path, then gnaws the node down; with no nodes it lunges at
nearby enemies. Held, it is the chainsaw drive, but it bites and escapes a player coated in the opposite blood. See
[SawjawREADME.md](SawjawREADME.md).

**Scavcrow** (`Boomerang`) is the held boomerang as a neutral Asura-land scavenger crow. Free, it snatches rolling
bombers, lights them and tosses them into their own enemies, and now and then lifts a foot soldier high and drops it.
Held, it is the retrieval boomerang; a bomber it fetches keeps burning so the player can throw it on. See
[ScavcrowREADME.md](ScavcrowREADME.md).

**Cistern Snail** (`CisternSnail`) is a slow snail with a hollow crystal shell that drinks erosive water. Free,
it crawls to droplets within 14 m and drinks any within 1.2 m of its shell, up to 30; with nothing to drink it
trails the nearest Ore Colossus about 11 m away. Carried, left click sprays 5 droplets where the player aims
(0.3 s apart), so a shellful can be carried up a knelt colossus's tail ramp to its ore; tapped on the ground it
spills 8 around itself. It waits 3 s before drinking again so it does not swallow its own spray. The shell
glows and swells as it fills. Stored water costs it up to 2 s of Age per second, scaled by how full it is,
except inside a Geode Larva's aura. Add one with **Tools > Creatures > Cistern Snail > Add Cistern Snail To Open
Scene**; **Validate (Play Mode)** checks its ageing, the larva's stillness, and spraying and drinking real water.

**Corrupt Seed** is passive Plant food that infects its consumer through a separate
component. Host death produces 3-5 seeds alongside normal remains, accumulating seed
and host food flags across generations. See [CorruptSeedREADME.md](CorruptSeedREADME.md).

**SkySpider (TimeSpider)** hunts living, positive-Age creatures captured by its current
`SkyWeb`. It keeps a target until invalidated, approaches using existing flight/patrol movement,
and drains all remaining Age at **Bite Range** (default 0.75 m from its Rigidbody position to
the prey's nearest solid collider surface). That Age is added to its own lifetime before the
victim's age-death callbacks. Its runtime Food Tag is Meat and Diet is Everything. This is
spider-specific Age feeding: no `Consume`, Nutrition, or Hunger sharing; ordinary corpses remain,
birds leave age-death bones, and existing infection death effects still run. Age Rate stays
unchanged (default zero). See [SkySpiderPrototype.md](SkySpiderPrototype.md) for eligibility,
interruption rules, and **Validate TimeSpider Age Hunting (Play Mode)**.

**BubbleFlower** — a stationary flower emitting trapping bubbles every 3–6 seconds. While held through
the existing carry system, left-click shoots toward the crosshair with a 0.5-second cooldown and stops
automatic emission. `TrappingBubble` is separate from `FireBubble`; neither changes the fire cycle.
See [BubbleFlowerPrototype.md](BubbleFlowerPrototype.md) for setup, controls, and tuning.

**BirdCreature** — carryable cube bird with 3D separation, alignment, cohesion, and wandering.
Birds register automatically with a scene-local `BirdFlockManager`, which creates a pooled
octree and snapshots all flight state before movement. Spawn areas only place initial
clusters; groups merge when they meet. See [BirdFlockPrototype.md](BirdFlockPrototype.md)
for setup, controls, and validation. Hunger scales food attraction; accepted meals share
nutrition with eligible nearby birds while special consumption effects stay with the eater.
Bird age expiry replaces it with falling `BirdBones`; other deaths retain the original falling
corpse. Shared death releases capture/carry attachments first. Bones are dead Matter remains;
both kinds can be carried or composted. Eating a living bird leaves no additional bones.

**FuzzCreature** — a sticky furry blob. The prefab has a baked **Model** (the rest shape for its seed and radius,
`Assets/Models/Fuzz/Fuzz_Model.asset`, fur material) so it shows in Edit mode; at Play the live furred, wobbling
body replaces it. Remake with **Tools > Creatures > Fuzz > Bake Model Into Prefab** (`FuzzCreature.BlobShape` is shared). Inside `noticeRadius` (6 m) it joins a single-file chain behind the
player (static `Chain` list); each one follows the one in front, joined by a sagging goo strand. Leaves the
chain past `loseRadius`. Body is a procedural lumpy mesh; fur is stacked shells drawn by the `StickyFur`
shader (`furShells`).

**Held left-click abilities** (right click takes, left click uses; each comes from the creature's own body):

| Creature | Left click while held |
| --- | --- |
| FlashBloom | flashes (`TryFlash`), blinding creatures nearby; the player is not blinded |
| FireBubble | leaves the hand and floats off along the view (`heldShotSpeed` 3) |
| GlimLantern | flies to the point under the crosshair and glows there for `sentSeconds` (8), then goes back to its own ways |
| AfterglowPod | lets all its stored light out as one bright pulse (`pulseLuminosity` 2500, fades over `pulseSeconds`), which draws moths; empty until it charges again |
| FireFlower | with at least `forcedBloomMinHeat` (15) Heat, blooms at once and sprays its fire bubbles along the view (`forcedSpraySpeed` 3) |
| FireEater | while digesting, spits the fire back out as a fire bubble ahead (no flower grows); otherwise an empty chomp |
| SkySpider | shoots a web to the point under the crosshair (`shotRange` 20, `shotCooldown` 1.5 s), with a silk line from its body |
| LightMoth | is let go and flies to the brightest light ahead (`releaseCone`), circling it; nothing bright ahead: flutters off forward |
| Bloodstone | draws up to `drawAmount` (15) Heat out of the creature in front (4 m) and glows redder the hotter it is |

**Pack beast (grown fuzz)** — a `FuzzCreature` with **Grown** ticked plus `FuzzPackBeast`. Radius 1 m, too big to
carry, never part of a rope, and it only follows while `Heat >= followHeat` (2). It cools slowly (`coolRate` 0.05).
Cold, its fur turns black, it leaves the chain and walks to the nearest burning `FireSource` within
`seekFireRadius` (35 m), sits at about half its radiation range until `Heat >= followHeat * warmEnoughFactor` (6),
then walks back to the player (within `returnRadius` 60 m) and joins the chain again. No fire near: it huddles where
it is; petting (LMB) warms it a little (up to 2 x followHeat), enough to get it up.
`FuzzPackBeast` can still carry up to five creatures in its fur (`Load`, heat evens out with them), but since the
inventory became a hotbar there is no player control for loading it. In Scene_Daniel:
`Pack Beast (Grown Fuzz)` beside the spawn and `FireSource (pack beast warms here)` 16 m away (radiation 6/s, so
its warmth reaches 6 m and it lasts about 11 minutes). A small fuzz following behind the beast keeps an extra gap
of the beast's radius.

The `TentacleCreature.prefab` **Rest pose** child displays a baked snapshot of its membrane
(`TentaclePose.asset`) in Edit mode. Play hides the snapshot when the moving arms and membrane initialize.

**TentacleCreature** — an abstract octopus: primitive bones wrapped in a translucent membrane rebuilt every
frame. Tentacles reach for and stick to nearby surfaces and step when stretched. It wanders and floats on
them. **While carried**, if at least `minGripsToClimb` tentacles hold a surface, the player can climb:
**Space** up, **Ctrl** down (shown through `CarriedPrompt`). On a moving island, a living tentacle is moved
from the island's drawn pose, free arms included. When it dies, the corpse switches to the island's physics pose and
interpolation (see [moving-island smoothness](../../../Docs/MovingIslandSmoothnessResearch.md)).
Bones and skin are laid out in world space only while it simulates. Whenever it does not (thrown, caught in a bubble,
frozen, distance-dormant or dead), the whole pose is parented to the body so it moves with it, and the ring shader's
world-space `_Center` keeps following the body. When simulation resumes after the body moved, the arms let go and
reach again.
Frame cost (2026-12-06):
- GPU skin (`TentacleCreature.UseGpuSkin`, default on): the membrane mesh is fixed; uv2 says where each vertex sits
  (body direction, or arm/ring/angle, or a tip) and the script only sends ring centres, radii and frames plus the body
  pose per renderer. `Capstone/Creatures/Membrane` with keyword `_GPU_SKIN` (on a shared copy of the material, so the
  squirrels and the tether keep the original) shapes the same lumps, pulses and swellings and takes normals from
  neighbouring surface points. About 0.12 ms per creature instead of 0.48 ms. Falls back to the CPU rebuild when an
  arm count over 12 or arms x rings over 256 would not fit. Check: write anything to `Temp/TentacleSkin.request`
  (Editor/TentacleSkinCheck) for GPU vs CPU shots of the nearest three plus a frozen pose in ArtCaptures/TentacleSkin.
- Hanging, pinned or externally moved tentacles (sky-stone hangers, spire crawlers) run at full rate only within
  60 m of the camera; far or unseen ones are throttled like idle ones (visible: every frame within 45 m, every 2nd to
  80 m, every 3rd beyond; unseen: every 4th beyond 25 m). Carried, petted or holding prey: every frame.
- Profiler markers `Tentacle.Run busy/seen/unseen`, `Tentacle.Hunt/Wander/Limbs/Membrane`.

**Droplet Choir** (`DropletChoir` + `GlyphDroplet`, glyph shapes in `DropletGlyphs`) — a cloud of small floating
water beads that every 12-20 s (after 5 s when the player is within 10 m) gathers in the air and *writes* a glyph,
holds it about 9 s with a faint shimmer running along the strokes, then lets it go in reverse order.
Each `GlyphDroplet` is its own Creature: a code-built bead (`Capstone/Creature/WaterDroplet` shader, material
`Assets/Materials/Creatures/Droplets/MAT_GlyphDroplet.mat`), a kinematic body and a collider that touches nothing
but can be aimed at. It eases toward the goal the choir gives it on a critically damped spring
(`Vector3.SmoothDamp`, its own smooth time 0.9-1.8 s, top speed 2.2 m/s) and stretches a little along its motion,
so nothing snaps or jitters. It can be picked up; once let go it floats back to its place (or the cloud).
The choir samples the glyph's strokes every 0.16 m; in pen order each point calls the nearest free droplet, which
sets off after `order * writeDuration` (5 s) and glides there over 2.4 s on a small arc, so the glyph appears
stroke by stroke. Spare droplets keep behind the glyph plane. The glyph turns slowly to face the camera.
**Glyphs:** the `glyphs` list is shown in turn. Text uses a placeholder stroke font (A-Z, 0-9, `. ! ? - :`,
`\n` for a new line, 4 x 6 cell, letter height `glyphHeight` 1.6 m, wider than 9 m is scaled down); `@circle`,
`@spiral`, `@wave`, `@star`, `@eye` are figures. To plug in another script (the planet's glyph language), put a
component implementing `IDropletGlyphSource.TryGetStrokes(key, strokes)` on the **Glyph Source** field: strokes
are 2D polylines in writing order, y up, any units (a one-point stroke is a dot); it is asked first, the test font is
the fallback. Code can call `Show(key)`, `Release()` and listen to `GlyphFormed`.
**Surface droplets:** with **Surface Share** above 0 and one or more **Surface Boxes** (bounds in the choir's own
space), that share of the droplets crawls over the boxes' faces (mostly tops and sides, a bead's radius off the face)
instead of drifting in the cloud; the resting creature's drift-only choir uses its slab and base.
**Test scene:** `Scene_Droplets` (one choir of words in front of the spawn, one of figures to the left), built by
`Editor/DropletSceneBuilder.Build()` (no menu). `DropletSceneBuilder.BuildAndTest` with `-dropletTest` runs
`Dev/DropletTestDriver`: five glyphs placed within 5 cm, a pushed droplet returning, the choir starting by itself,
and smoothness (top speed, 99th-percentile acceleration).

**Glyph creatures: look, merging and summoning.** The creatures are liquid gold glass: shader
`Capstone/Creature/GoldenGlyph`, material `Assets/Resources/GlyphCreatures/MAT_GlyphGold.mat` (set by
`DropletSceneBuilder`): the scene behind is bent through the URP opaque texture and stained amber, a molten core
and drifting threads of light glow inside, a gold rim, a sharp sun glint and sparse glitter sit on top (HDR, so
bloom catches them). The earlier looks stay available: `WaterDroplet` shader / `MAT_GlyphDroplet` (dark ink with
`_Iridescence` thin-film rainbow and `_Motes` sparks; both 0 = plain clear water).
> **⚠ Burst and the Scene_World freeze (2026-11-29).** The droplet surface jobs used to be
> `[BurstCompile(CompileSynchronously = true)]`. On a machine where Windows Smart App Control / Code
> Integrity blocks the DLLs Burst writes to `Library/BurstCache/JIT` (Burst logs *"Unable to load the
> unmanaged library … error code 4551"*, Windows logs Code Integrity event 3077), the editor waited for a
> compile that never arrived. Entering Play in Scene_World then froze the whole editor: "Not Responding",
> no CPU use, nothing useful in the Console. Any script edit makes Burst recompile, so the freeze seemed
> to appear "after" unrelated changes. The jobs now compile in the background and run as plain C# until
> Burst is ready, and `DropletSurface.CheckBurst` logs a large red error if Burst still hasn't taken over
> after 30 seconds (a warning if Burst compilation is switched off). **Do not put `CompileSynchronously`
> back.** If that error appears, droplets still work but slowly; fix the cause (allow the DLLs, for
> example by turning off Smart App Control) rather than hiding the message.

With **Merge Surface** on, the choir hides the beads and draws all free droplets as one metaball surface
(`DropletSurface`: Burst Marching Cubes in 6-cell bricks round the droplets, parallel per brick, `surfaceCell`
0.034 m, `influence` 2.6 radii, gradient normals, glow in vertex colour), so droplets that come close reach out
with a neck, flow together, and tear apart again; moving ones stretch into teardrops. Droplets in a hand show
their own bead. **Stickiness** (surface tension) leans a drifting droplet's goal toward any droplet within
`clingReach` diameters, so touching ones drift together for a while. Cost in the tests: 56k vertices for a full
150-droplet word, about 6 ms per rebuild at the 95th percentile in a batch editor (2-11 ms in Scene_World).
`DropletChoir.SummonTitle(view, key, source, material, height, distance, hold, raise)` makes a region title like
a game's area title, fixed to the screen but made of real creatures: the choir becomes a child of the camera at
(0, raise, distance) in camera space, its glyph plane is the camera's own rotation, and the merged surface is
built in the choir's local space, so turning the view moves it with no lag. Creature count comes from the
glyph's stroke length (spacing 0.045 m, 6 cm beads, flowing into solid strokes); writes in ~2.4 s, holds `hold`
seconds. Title creatures have no active collider and cannot be carried.
When a screen title scatters, its creatures fly off the screen (each along its own exit direction, mostly up
and out) and only fade once they are outside the view; the spare creatures the glyph did not need leave the
same way while it is being written. A safety net fades any straggler 6 s after the title has gone.
`DropletChoir.SummonSign(centre, readerYaw, key, source, material, height)` makes a sign standing in the world
(control hints): dense like a title, fixed facing, holds until `Release()`, then scatters and evaporates.
`DropletChoir.Summon(groundPoint, key, source, material, count, height, hover, hold)` makes a one-off choir:
its creatures condense out of the air (staggered fade-in), write the key once, the unneeded ones dissolve, the
glyph holds, scatters, everything evaporates and the object removes itself.
`PlanetGlyphSource` (an `IDropletGlyphSource`) writes the planet's script from `LandmarkGlyphs` / `GlyphLexicon`:
a key is space-separated tokens, e.g. `flower grow _`; `~id` = flipped (opposite), `spire@0.9` = spire with its
height bar, and place marks `_` (bar under = land), `^` (bar over = under the ground), `U` (bowl = hollow).
Region titles (constants on `PlanetGlyphSource`): flower field `flower grow _`, cave `~door ^`, mushroom basin
`shroom shroom U`, tower `spire@0.95 _`. `World/RegionTitles` summons them (see World README).

**Rewind Coil** (`RewindCoil.cs`, time / blue) — a small, deformed glass ammonite (log-spiral tube whose last whorl peels
away from the coil, leaning out of its plane, swelling into beads of chambers with a twisting three-lobed section and a
bell-flared mouth; BoneComb glass, BoneMarble septa and lip, four feelers) with a tilted ring of 12 ticks round its whorl and up to 3 glowing beads in
its chambers. All built in code at Play. It is a portable save point:
- LMB (carried or on the ground) **marks**: it sheds a ghost copy of its shell on the spot (the echo) and pays out a
  blue thread along the way it travels (samples every 0.3 m; body centre of the carrier while held, its own position
  + `playerLift` on the ground; thinned past `maxSamples`; a jump > `breakJump` such as a respawn breaks it). The
  ticks count the seconds.
- LMB again while **carried** rewinds the player: kinematic + restricted, reeled back along the thread (16 m/s,
  0.9-5 s, smoothstep), view eased back to the recorded look, 30 speed lines streaming along the thread on narrowing orbits (gathering towards the mark); ends on the mark, lifted
  out of anything solid, then restores physics. Costs one bead. Refused (shudder) with no bead, while riding, in a
  bubble or seated.
- LMB again on the **ground** calls only the coil home along its thread (no bead).
- Beads regrow by themselves (`beadRegrowSeconds` 45) and at once from heat: free fire bubbles and fire sources
  touching it lose heat (`heatPerBead` 10). Chain: fire source > fire bubble > coil > player.
Placed: Scene_Daniel by the spawn, Scene_World in the spawn chamber and on 6 route stones of the sky-island climb
("Rewind Coil (Sky Stone 1-6)"). Placed ones hold still (`HoldUntilGround`) until a short down-ray finds ground.
Test: `-climbTestRewind` in `ClimbTestDriver` (mark, walk 5.5 s, rewind, then a thrown coil called home, fire beads).
Time water (2026-11-23): touching the reverse waterfall over the crack (`World/ReverseWaterfall`) fills all beads at once
(`RefillBeads`). The same water gives every creature back lifespan, up to what it had when the level started.

Rewind Coil, tied thread (2026-11-15): a mark ties the thread to the player who made it (one coil at a time), so the
coil can be set down or left behind; the thread then runs shell > mark > path > player. Rewind = LMB while holding it,
LMB on it, or the **middle mouse button** from anywhere while it is not held. A rewind pops any bubble holding the player
(at the start, on the way and at the end), the coil cannot be bubble-captured while reeling, and a coil clicked inside a
bubble frees itself first. The old "coil alone goes home" only remains for marks made without a player.

Rewind Coil, habit (2026-11-16, `Restless`): left alone on the ground with the camera within `restlessRange` (60 m), every
`restSeconds` (9-22 s) it has a fit: marks its own spot (echo + thread, no player tie), makes `fitHops` (3-5) quick
zigzag hops (`hopSpeed` 4-6.5 m/s, each turning 40-140 degrees from the last, only from the ground), then reels itself
home along its thread. No bead cost. A click or pickup during a fit drops its own thread (a click then marks for the
player). `restless` switches it off.

### Tunnel glow creatures (dark caves, 2026-11-16)

Four species live in the dark caves under the crack of Scene_World (`World/DarkTunnels.cs` places them).
They share `CaveGlowCreature`: the only lights down there (unfogged `Capstone/Cave/Glow` / `GlowHalo` shaders in
`Assets/Shaders/Cave/Resources`, plus one shadowless point light each), and a **voice**: each one is heard by the
others within `voiceReach` metres (2.5 times as far while the conductor baton plays it alone, not at all while muted).
Each species is also mapped to its own music layer in the event bank (`BGM_glim`, `BGM_maw`, `BGM_bell`).
Each one has a **note** (`CaveNote` E, G, B, D, set by DarkTunnels: Glims E or B, snails G, the Maw D, each mesa its own); the baton moves the creatures of the note it plays and mutes the rest. Movement is slow eased following, checked against the terrain (`Fly` slides along rock, `Crawl` sticks to surfaces
and wraps over edges); a blocked step is not taken, so they hold still instead of clipping.

| Creature | Body (what it can do) | Chain | Baton guide |
| --- | --- | --- | --- |
| `GlimLantern` (cyan) | glowing heart in a black skin bell that swims like a jelly, trailing glowing tentacles: a lamp that flies | drifts to Bell Snails and circles their shells; flees the Maw's voice; eaten by the Maw, buds again from a snail after `regrowSeconds` | flies straight to the crosshair at the distance it was picked at |
| `LureMaw` (magenta) | long black crawler, lit mouth and teeth, glowing lure on a stalk | hunts by ear: crawls to the loudest Glim it hears (`hearing` x their reach), eats one in reach, rests `restSeconds`; its voice scares Glims and shuts snails | crawls over floors (not walls) to the rock the crosshair points at |
| `BellSnail` (amber) | gnarled coiled shell glowing through holes in a black crust, on a soft slug body: a lantern on the wall | marks the way; Glims feed round it; shuts its shell (light out) while it hears the Maw | creeps along walls and ceilings towards the crosshair point |
| (2026-11-18) | creatures answer the baton much faster (Glim 7, Maw 5, snail 2.6 m/s, mesa kick 9 m/s); mesas now vary in size, and heavy ones need Note Seeds of their note | | |
| (notes) | every species has a note in `Assets/Resources/CreatureNotes.asset` (`CreatureNoteTable`): E drifting and glowing things, G growing things and grazers, B stone, water and slow bodies, D fire and hunters; mesas keep their own | changing note shows a small note over nearby creatures of that note, of any species; while a note plays, other species in reach drop out of the music | only cave glow creatures walk to the crosshair so far |
| (guiding) | `CaveGlowCreature.GuidedTarget`: when the way is blocked or a guided creature stops making progress, it searches a route (Glims through open air; snails and the Maw along rock with their own `Crawl` rules, at most one search a frame, 700 points). No route: it goes as near as it can and waits | | |
| `ToneCrate` = **Tone Mesa** (its note's colour) | huge flat-topped lump of living rock (generated mesa mesh about 7 x 4.5 x 7 m with strata ledges, the terrain's own material, on the ground layer with a mesh collider: walk on it, climb it with both hands), lying over the holes into the floor tunnels; it leans, twists and bulges; 1-4 glowing slit eyes in each side show its note, and roots tipped with its light reach over the floor | never turns; its note slides it in a straight line along the axis nearest the crosshair, with inertia, until it hits rock and thumps; the thump brings the Lure Maw to look, shuts Bell Snails, scatters Glims | slides towards the crosshair point (one push per note, on the beat); `Play_Crate_<note>` / `Play_Crate_Thump` |

Looks (2026-12-06, code-built, gameplay unchanged; helpers in `OrganicMesh`, incl. `SoftChain` for lagging tentacles/roots):
- `GlimLanternBody`: a lumpy glowing heart inside a black membrane bell with a scalloped rim and rim lights. The bell
  squeezes crown to rim (a jelly swim), faster the faster it flies, slow and shallow when muted; light leaks through small
  drifting tears. Five glowing tentacles are world-space soft chains (lag behind turns, flick on each squeeze) with a bead
  of light sliding down each. Budding again resets them. Replaces the old fins and LineRenderer threads.
- `BellSnailBody`: a spiral tube shell with growth ridges; an amber glowing tube inside a black crust with big drifting
  tears, so the light shows through holes that crawl. Shutting in closes the holes (`_TearAmount` 0.32 -> 0.03), draws
  the slug body back under the shell and pulls in the two eye stalks and two feelers. A wave runs along the sole while it
  creeps; the stalks swing against turns and spring back.
- `ToneCrateBody`: note crystals became slit eyes in dark sockets (blink, squint while sliding, clench at a thump, open
  wide at its note). Nine root chains from the foot lie over the floor with note-coloured tips; they drag behind a slide
  and flinch at a thump (purely visual, no colliders). The mesa mesh itself now has uneven lobes, a bulge, a lean and a
  twist (radius capped at 1.1 x half width, so the slide box cast still fits); the collider uses the same mesh.
- All skip rebuilding while not seen. Membrane parts are fogged like the rock, so in the black fog only the glowing
  parts read from far away.

A Glim can be carried (RMB) as a lantern: it widens the sight in the tunnels and opens the skeleton's fist that holds
the conductor baton (see Movement README). Playing a Glim alone calls the Maw from far away; muting a Glim hides it
from the Maw; muting the Maw stops it and lets the snails open.

**BellowsCreature** — heat-drinking bladder that blows a stream of shared wind; see [BellowsREADME.md](BellowsREADME.md).

**EchoBat** (2026-11-29) — a small sleepy dark bat with glowing violet ears, carried like the Rewind Coil. One is
placed beside every Rewind Coil a scene starts with (`EchoBat.PlaceBesideCoils`, at scene load; `AutoPlace` off stops it).
LMB while carried: it screeches, one echo scan (`EchoSight.Scan`, see `Assets/Rendering/EchoSight/README.md`): a wave
runs out 60 m and what it touches shows as outlines for ~4 s, then fades back to the normal view. Each screech costs a
charge (`maxCharges` 3, the violet beads down its spine; one regrows every `chargeRegrowSeconds`, 10 s); with none its ears droop and dim. Set down, it folds its wings and stays (physics body,
held still until the ground under it exists, like the coil).
Look (`EchoBatVisuals`, 2026-12-06, built in code, no prefab): a lumpy ink body with the head grown out of it, two
cupped ears whose hollow glows violet, membrane wings with small drifting tears stretched over pale finger bones, and the
charge beads half sunk in the back. Skin uses the Tentacle Creature's `Capstone/Creatures/Membrane` shader (back faces
show the coloured inner flesh), bones use `TentacleLines`. Every part follows its own smoothed target with its own delay
(outer fingers after inner ones, one ear after the other), and wing and finger points are pushed out of the body, so it
folds round itself without clipping. Resting it breathes, flicks an ear now and then and slowly stretches its wings every
9-18 s; carried it holds them half open with a slow flutter. A screech runs light up the spine beads (tail to neck), flares
the ears, throws the head back then lunges, beats the wings once with a wave out to the tips, and sends three broken violet
rings out of the mouth (toward where the holder looks). Dead: wings half spread and limp, ears down, glow out; it settles
for 2 s then holds still. Paused (bubble, frozen, dormant) it holds its pose. Meshes skip rebuilding while not seen.
Shared helpers are in `OrganicMesh` (also used by the Flash Bloom). Shaders are found by name: the Membrane and
TentacleLines shaders reach a build only through materials that use them (the Tentacle Creature prefab).

**Cave Parachute** (`CaveParachute`, 2026-12-01) — a pale, see-through jelly that floats in slow boid schools.
They drift slowly sideways and bob up faster with pulses of the bell. LMB on one startles it a short way along its drift.
Carried, LMB dashes the player along the way they are moving (not where they look). The dash keeps height, rides up
ramps, slides under sloping roofs and is blocked by walls; standing still it only nudges. See
[CaveParachuteREADME.md](CaveParachuteREADME.md).

Rewind Coil, camera (2026-12-05): the rewind moves the player from the coil's own `Update`, so it calls
`SmoothFirstPersonController.SnapCameraToEye()` right after each move and on landing. Without it the view trailed one
frame behind (about half a metre at reel speed) and showed the player's own capsule from outside.

Rewind Coil, straight thread (2026-12-06, replaces the recorded path described above): the thread is one straight line
from the mark to the current position (no path samples). The way back is built at rewind
time (`BuildReturnPath`): straight along the thread, or bowed upwards (2-16 m apex) when scenery is in the way.

Rewind Coil, no thread limit (2026-12-07, owner request): the thread no longer has a longest length. `maxThread`, the
rewind forced at 30 m and the thin "taut" look near the limit are removed; only the player (LMB, or MMB when the coil
is left behind) rewinds, and that still needs a bead. A long thread still reels in at most 5 s (`rewindSeconds`). A
jump of more than `breakJump` in one frame (a respawn) still drops the thread. Not play-tested.

Rewind Coil, mark dropped with the coil (2026-12-07, owner request): putting a carried coil down, or throwing it,
gives up its mark (thread and echo go; mark again to use it). So "set it down and rewind from anywhere with the middle
mouse button" (tied thread, above) now only works for a mark made with LMB on a coil that already lies on the ground;
picking that coil up and putting it down again drops the mark too. Not run or play-tested.

**CaveHarvestItem** (in `Scripts/World`) — fruit and flowers. Not alive; uses `Creature` only so pickup,
prompts and carry work.

## Links to other systems

- **Player:** carried by `PlayerCreatureCarrier`, clicked through `PlayerCreatureInteractor`, named by
  `InteractionPromptHUD`.
- **Petting:** holding left click on a creature within arm's reach makes the left hand stroke it
  (`PlayerCreaturePetter`). Override `OnPetStart`, `OnPet(deltaTime)` and `OnPetEnd` to react; read
  `IsPetted`, `PetPoint`/`PetNormal` (where the hand touches) and `Affection` (0..1, rises while petted,
  fades slowly). `TentacleCreature` is the example: it stops, turns to the hand and wraps two arms round it.
- **Meditation:** `CreatureJournal` records each creature type the first time the player is near it and
  saves a cast of its meshes.
- **Audio:** the `AudioEventBank`'s creature channels map a creature class name (e.g. `FuzzCreature`) to a
  music layer that fades in near it.

## Misc

`Scripts/Animation/SkinnedMeshAnimator` ping-pongs blend shapes on SkinnedMeshRenderers (for modelled creatures).

## Squirrels: food, real nest inventory and construction

Drag `Assets/Prefabs/Systems/Squirrels/SquirrelSystemManager.prefab` into a scene to add the complete system.
`Scene_Ariia` already contains an instance. Its single `SquirrelSystemManager` component owns population,
nests, food spawning/refresh and food fights, with all three creature prefab references assigned.
At startup it discovers scene-local `SquirrelTree` anchors and authored squirrel/food/nest components.
Trees named `Tree`, `Tree (...)` or `Environment Trunk ...` are also recognized automatically.
Disable Auto Discover Scene and assign the Trees list to use explicit anchors instead.
The source is split into main, Food and Discovery partial files, all belonging to the same component.
The previous `FoodManager`, `SquirrelManager` and Ariia-only bootstrap have been removed.
Food and Nest prefabs now include Creature-derived components and rigidbodies for the player's existing
carry system. Their combat polarity and diet tags are None; nests cannot be consumed.

### Player controls

- Right mouse picks up world food or a nest using the player's configured carry mode.
- Empty-handed left click on a nest withdraws **one original stored food instance** into the hand.
  This interaction pickup stays held until right click drops it.
- With food in hand, left click at a nest deposits that same item if there is room.
- The nest prompt displays current stock/capacity. Empty nests cannot create food; full nests reject
  deposits without deleting the held item. Stock stays with the nest while the player moves it.

### Food and inventory

Food grows near trees every **15 seconds**, **3 per cycle**, up to **24 unstored items** including held
and squirrel-carried food. Stored items remain inside their nest and are **never recycled by food growth**.
Each nest holds **12 real items** by default (`foodCapacity` on Nest.prefab); its displayed count comes
from the actual inventory. Withdrawing and redepositing does not duplicate items or preserve a historical count.

### Multiple homes and building

A full home selects another known non-full owned nest, or starts gathering **3 food items** to build one.
Construction consumes those exact collected items after reaching and validating a site, then takes **2 seconds**.
The full nest and its stock remain intact. New overflow nests are at most **10 m** from that home,
at least **3.5 m** from another owned nest, within **6 m** of a registered tree, and at least **6 m**
from other squirrels' nests. The site must have clear, supported Ground-layer terrain.
No materials or valid site means waiting and retrying, rather than creating a free nest.

The owner navigates to remembered home coordinates. An unseen player pickup does not send it the nest's new position.
Only after reaching the former site does it discover an unseen loss and prioritize gathering materials for a replacement.
Replacement sites can be searched within **45 m**. On later journeys, a missing old nest can be rediscovered
within **6 m** with line of sight. An owner still rebuilding can reuse a non-full recovered home;
a stocked old home found later is worth carrying back beside the present home when a valid site exists.
Otherwise the recovered home is retained as known spare storage.

### Shortage migration and validation

After **30 seconds** finding no local food, a squirrel searches **45 m** for new food and carries its existing
nest there at **70% speed**, retaining owner and inventory. Migration has a **90 second** timeout.
Construction and migration do not start food fights and pause with creature control. Death/disable releases
carried items and detaches a squirrel-carried nest.

**Tools > Creatures > Validate Squirrel System Prefab (Play Mode)** checks the prefab in an isolated
scene and runs ecology, inventory/building and physics regressions.
Other Play Mode checks under **Tools > Creatures**: **Validate Squirrel Physics**, **Validate Squirrel Ecology**,
**Validate Squirrel Squeeze**, and **Validate Squirrel Nest Inventory And Building**. The latter verifies real
player transfer, empty/full behavior, no remote knowledge, paid rebuilding, nearby overflow storage and old-home recovery.
**Configure Squirrel Food And Nest Prefabs** is an edit-mode utility for upgrading model-only prefab assets.

### Witnessed player actions

`Squirrel.prefab` contains the squirrel and motor components. Its **+Z side with pale-yellow beads is the front**;
the **blue -Z face is the back**. The nest owner reacts only when it sees the player at the moment
of a successful action: within **18 m**, inside its **120 degree forward cone**, and with unobstructed
line of sight. Back-facing or occluded actions retain the normal remembered-home behavior.

- A real deposit starts one physical orbit around the player (radius **2.5 m**). Dropped/thrown food
  colliding with a nest can also enter storage within **5 seconds** of being held; full nests reject it.
- A witnessed withdrawal starts a jumping pursuit of that exact held item. The player must still hold
  the item and the squirrel must reach it while rising; success releases the hand and returns the item home.
- A witnessed nest pickup starts following. Behind cover, it searches the last seen player position.
  After the nest is dropped, it retrieves the same nest and carries it back to its remembered position.
- At placement, a player within **6 m** who maintains mutual facing triggers a warning. **Warning Clip**
  on the squirrel prefab is an optional spatial `AudioClip` slot, currently empty. The red marker above
  the squirrel flashes and Console logs **Squirrel warning triggered**, so the branch works without audio.
- Looking away or leaving allows placement. Continuing to face each other for the **2 second warning**
  plus **2 further seconds** triggers escape. Default escape speed is **80 m/s**, raised above measured
  player speed when needed. The same nest and contents move to clear Ground near a registered tree,
  at least **12 m** from the player, with spacing from other nests. If no valid site exists, it retains
  the nest and continues searching instead of placing it at an invalid point.

Reaction settings and the empty audio slot are on **Squirrel.prefab > Squirrel**. Social reactions take
priority over foraging and food fights; creature carrying/capture still pauses autonomous movement.
**Tools > Creatures > Validate Squirrel Player Reactions (Play Mode)** exercises facing, occlusion,
real inventory, full orbit, jumping retrieval, following, return, silent warning, broken eye contact,
escalation and physics-based escape placement in isolated scenes.
**Configure Squirrel Reaction Prefab** can reapply the prefab components and visual markers in edit mode.

### Museum display prefab

Drag **Assets/Prefabs/Systems/Squirrels/SquirrelMuseumDisplay.prefab** into a museum/display level with an
existing player. This is a **variant of SquirrelSystemManager.prefab**, retaining the same creature,
food, nest and player-reaction behavior. The original system prefab is unchanged.

The exhibit includes a **32 x 22 m Ground-layer platform** and **two simple tree anchors**. Keep the
root upright at scale one; place its origin at the desired floor height. It starts with **two equal-size
squirrels and two owned nests**, each with an **8 m territory**. Only its explicitly assigned child
trees are used; scene-wide discovery is disabled, so other trees and squirrels are not added to the exhibit.
Population is fixed at two initial squirrels; food replenishment never creates more squirrels.

There are **six initial food items**, then **one new item every 12 seconds**, capped at **eight unstored
items**. Normal gathering, nest storage/expansion, missing-home rebuilding, migration and witnessed
player reactions remain available. Forage and building begin around the included trees, but witnessed
player pursuit can leave the platform; this is an interactive habitat, not a sealed enclosure.

Adjust **Population**, **Size Range**, **Territory Radius** and food settings on the variant's manager
if a different exhibit size is needed. Keep **Auto Discover Scene** off and the **Trees** list bound to
this exhibit's child anchors. Add suitable ground around it if players should be able to lead squirrels
farther away. A player/camera is supplied by the museum level, not by this prefab.

**Tools > Creatures > Validate Squirrel Museum Display (Play Mode)** verifies variant inheritance,
relocated placement, the two-squirrel population, local anchor isolation and capped periodic food.
**Create Squirrel Museum Display Prefab** rebuilds a missing asset without overwriting an existing one.

Every living creature is now played with the body's controls in Scene_World: see "Creature song" in the World README. Its role (melody, accompaniment, drums) and how it follows are in `Resources/CreatureNotes.asset`.

### Slime squirrel / manta bird reference appearance

The squirrel and bird now use the supplied slime and manta designs, with idle feelers/breathing, a travelling squirrel foot wave, and manta wing/tail deformation. The squirrel front is the +Z side with pale-yellow beads; the rear has one small yellow spot. The independent WorldForestSquirrel prefab and Scene_World's five authored birds are updated too. See [Soft creature appearance](SoftCreatureAppearance.md) for assets, material/animation controls, rebuild setup, verification and known limits. This replaces the earlier green-front/blue-back FBX display; behavior and facing remain unchanged.

Slime squirrel follow-up: both squirrel prefabs bypass the carry-size limit for the enlarged decorative feeler bounds. The shared skin material now exposes Surface Opacity / Slime Softness. Scene_World habitat readiness, home placement and spawn rays ignore oyster platforms through `SquirrelTree.TryFindGround`, preventing canopy colliders from blocking initialization; squirrel motors still use ordinary platform collision. Three visited habitats spawned six squirrels each, and their largest squirrels passed actual player pickup/drop checks. Bird food snapshots now refresh on registry revision and disabled food is rejected immediately. See the linked soft creature guide for functional verification reports.

Food and home visuals now use a pale-gold pearl fruit and a lavender petal nest with dark-blue lining and a luminous rolled rim. Their original root physics, player carry and real inventory contracts are preserved. The prefab rebuild command, shared Inspector materials and verification details are in [Soft creature appearance](SoftCreatureAppearance.md#pearl-fruit-and-petal-nest-props).
