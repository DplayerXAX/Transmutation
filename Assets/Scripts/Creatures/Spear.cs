using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Lancefly: a hovering Asura-land hunter shaped like a spear. Free, it picks off wounded prey of the opposite
/// polarity with a drawn-back, straight piercing dash. Held, the same thrust carries the player.
/// See LanceflyREADME.md.
/// </summary>
[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public sealed class Spear : Creature
{
    [SerializeField] private float stabDamage = 20f;
    private readonly HashSet<int> struck = new HashSet<int>();
    private PlayerCreatureCarrier activeCarrier;
    private Vector3 attackDirection;
    [SerializeField, Range(1f, 15f)] private float spearKnockback = 6f;

    [Header("Wild hunting")]
    [Tooltip("How far a hovering lancefly notices wounded prey (m).")]
    [SerializeField, Min(1f)] private float huntRange = 18f;
    [Tooltip("Prey must be at or below this share of its health (the player's coat counts out of 100).")]
    [SerializeField, Range(0.05f, 1f)] private float preyHealthShare = 0.5f;
    [SerializeField, Min(0.1f)] private float windupSeconds = 0.6f;
    [SerializeField, Min(1f)] private float dashSpeed = 26f;
    [Tooltip("The dash runs this far past where the prey was when it launched (m).")]
    [SerializeField, Min(0f)] private float dashOvershoot = 3f;
    [SerializeField, Min(0.1f)] private float recoverSeconds = 1.6f;
    [Tooltip("Seconds it stays lodged after its dash hits terrain. It can be pulled out (carried) meanwhile.")]
    [SerializeField, Min(0f)] private float lodgedSeconds = 2.5f;
    [SerializeField, Min(0.2f)] private float hoverHeight = 1.6f;
    [SerializeField, Min(0f)] private float wanderRadius = 4f;
    [Tooltip("While the player is this close it stops wandering and hangs still, so it can be grabbed.")]
    [SerializeField, Min(0f)] private float settleNearPlayer = 4f;

    [Header("Held by an enemy")]
    [Tooltip("Held by a player coated in the opposite blood, it bites the coat this often (s).")]
    [SerializeField, Min(0.1f)] private float biteInterval = 1.5f;
    [SerializeField, Min(0f)] private float biteDamage = 6f;
    [SerializeField, Min(1)] private int bitesBeforeEscape = 3;

    private float chargeStarted;
    private float nextUse;
    private bool charging;

    private float dashUntil;
    private const float TapHitDuration = 0.10f;
    private const float FullChargeHitDuration = 0.45f;
    private const float PokeDashDistance = 8f;
    private const float DashRadius = 0.3f;
    private Transform blade;
    private Vector3 bladeRest;

    private enum Wild { Hover, Windup, Dash, Recover }
    private Wild wild;
    private Rigidbody body;
    private ICombatTarget prey;
    private Vector3 home, wanderPoint, dashDirection;
    private float phaseEnds, windupLength, dashRemaining, nextSearch, nextWander, nextGroundProbe, groundHeight;
    private bool lodged, hasGround;
    private static PlayerCreatureCarrier playerHand;
    private float nextPlayerLookup;
    private int kills;
    private float biteTimer;
    private int bites;
    private readonly List<ICombatTarget> candidates = new List<ICombatTarget>(32);
    private readonly List<int> indices = new List<int>(32);
    private RaycastHit[] hits = new RaycastHit[16];

    public override bool CanUseWhileCarried => !IsDead;
    public override bool CanBeCarried => wild != Wild.Windup && wild != Wild.Dash;
    public override string InteractionPrompt => IsDead ? null : IsCarried ? "Charge spear" : wild == Wild.Hover ? "Poke" : null;
    public override string CarriedPrompt => IsDead ? null : "[Hold LMB] Charge, release to thrust";
    private bool ThrustActive => IsCarried && SimulationEnabled && !IsDead && Carrier == activeCarrier && Time.time < dashUntil;
    private bool WildAttacking => wild == Wild.Windup || wild == Wild.Dash;
    private bool chargedThrust;
    private Renderer[] shellRenderers;
    private Transform[] wings;
    private Quaternion[] wingRest;
    private float wingPhase;
    private MaterialPropertyBlock tint;
    private Color idleColor, shownColor;
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
    private const float BodyLength = 1.6f;
    private static readonly Color AttackColor = new Color(0.52f, 0.055f, 0.065f);

    protected override void InitializeCreature()
    {
        // A lancefly always belongs to one side; older weapon prefabs authored it as None.
        if (Polarity == CreaturePolarity.None)
            SetResolvedPolarity(Random.value < 0.5f ? CreaturePolarity.Light : CreaturePolarity.Dark);
        SetCreatureName("Lancefly");
        SetFoodAndDiet(FoodTag.Matter, FoodTag.None);
        body = GetComponent<Rigidbody>();
        body.constraints |= RigidbodyConstraints.FreezeRotation;
        SetMovementPhysics(false, false);
        home = wanderPoint = transform.position;
        nextSearch = Time.time + Mathf.Abs(GetInstanceID() % 97) / 97f * 0.4f;
        blade = transform.Find("Blade");
        if (blade == null) return;
        bladeRest = blade.localPosition;
        // The prefab's only collider is a small sphere at the butt; aiming at the visible shaft missed it.
        if (GetComponent<CapsuleCollider>() == null)
        {
            var shaft = gameObject.AddComponent<CapsuleCollider>();
            shaft.direction = 1; // the blade runs along local Y
            shaft.center = bladeRest;
            shaft.height = BodyLength;
            shaft.radius = 0.12f;
        }
        CollectBody();
    }

    /// <summary>
    /// Finds the body parts under Blade (HeldWeaponSetup.BuildLanceflyBody). The shell is everything that shares the
    /// first renderer's material, so the steel lance keeps its own color. An older stick prefab still works.
    /// </summary>
    private void CollectBody()
    {
        tint = new MaterialPropertyBlock();
        var renderers = blade.GetComponentsInChildren<Renderer>(true);
        var shell = new List<Renderer>();
        Material shellMaterial = null;
        Color eyeColor = Polarity == CreaturePolarity.Light || Polarity == CreaturePolarity.Dark ? AsuraBloodPalette.For(Polarity) : Color.white;
        foreach (var part in renderers)
        {
            if (part.name.StartsWith("Eye"))
            {
                // Its side shows in its eyes from the start.
                tint.Clear();
                tint.SetColor(BaseColor, eyeColor * 0.6f);
                tint.SetColor(EmissionColor, eyeColor * 1.5f);
                part.SetPropertyBlock(tint);
                continue;
            }
            if (part.name == "Membrane") continue;
            if (shellMaterial == null) shellMaterial = part.sharedMaterial;
            if (part.sharedMaterial == shellMaterial) shell.Add(part);
        }
        tint.Clear();
        shellRenderers = shell.ToArray();
        idleColor = shellMaterial != null && shellMaterial.HasProperty(BaseColor) ? shellMaterial.GetColor(BaseColor) : Color.gray;
        shownColor = idleColor;
        var wingList = new List<Transform>();
        foreach (Transform child in blade) if (child.name.StartsWith("Wing")) wingList.Add(child);
        wings = wingList.ToArray();
        wingRest = new Quaternion[wings.Length];
        for (int i = 0; i < wings.Length; i++) wingRest[i] = wings[i].localRotation;
        wingPhase = Random.value * 10f;
    }

    protected override void OnCarryStarted()
    {
        charging = false;
        dashUntil = 0f;
        biteTimer = 0f;
        bites = 0;
        // Carry has just recorded the lodged (kinematic) state; release must return a hovering body.
        EndWild();
    }

    protected override void OnDeath()
    {
        wild = Wild.Hover;
        lodged = false;
        prey = null;
    }

    protected override void OnDisable()
    {
        EndWild();
        base.OnDisable();
    }

    // Thrown creatures pause their simulation, but their attack tint still follows flight.
    private void LateUpdate()
    {
        AnimateWings();
        if (shellRenderers == null || shellRenderers.Length == 0) return;
        Color color = idleColor;
        if (!IsDead && (Polarity == CreaturePolarity.Light || Polarity == CreaturePolarity.Dark))
            color = Color.Lerp(idleColor, AsuraBloodPalette.For(Polarity), Mathf.Clamp01(0.45f + 0.11f * kills));
        if (ThrustActive || WildAttacking || CreatureThrower.IsFlying(this))
            color = Color.Lerp(color, AttackColor, 0.7f);
        if (color == shownColor) return;
        foreach (var part in shellRenderers)
        {
            if (part == null) continue;
            part.GetPropertyBlock(tint);
            tint.SetColor(BaseColor, color);
            part.SetPropertyBlock(tint);
        }
        shownColor = color;
    }

    /// <summary>Dragonfly wings: a fast buzz while flying, folded back in a dash, idle in the hand, drooped in death.</summary>
    private void AnimateWings()
    {
        if (wings == null || wings.Length == 0) return;
        float rate, lift, fold = 0f, rest = 0f;
        bool struggling = IsCarried && (bites > 0 || biteTimer > biteInterval * 0.6f);
        if (IsDead) { rate = 0f; lift = 0f; rest = -25f; fold = 10f; }
        else if (wild == Wild.Dash || CreatureThrower.IsFlying(this)) { rate = 0f; lift = 0f; fold = 40f; rest = 10f; }
        else if (struggling) { rate = 45f; lift = 32f; }
        else if (IsCarried) { rate = 4f; lift = 5f; fold = 25f; rest = 8f; }
        else if (lodged) { rate = 6f; lift = 8f; }
        else if (wild == Wild.Windup) { rate = 50f; lift = 20f; fold = 15f; }
        else { rate = 34f; lift = 28f; }
        wingPhase += rate * Time.deltaTime;
        for (int i = 0; i < wings.Length; i++)
        {
            if (wings[i] == null) continue;
            float side = wings[i].name.EndsWith("L") ? -1f : 1f;
            float offset = wings[i].name.Contains("Hind") ? 1.7f : 0f; // fore and hind pairs beat out of step
            float up = rest + Mathf.Sin(wingPhase + offset) * lift;
            // Turning about the body axis (Y) raises the tip toward the back (-Z); Z folds it toward the tail.
            wings[i].localRotation = wingRest[i] * Quaternion.Euler(0f, side * up, -side * fold);
        }
    }

    protected override void TickCreature(float deltaTime)
    {
        if (!IsCarried) charging = false;
        else BiteHostileHolder(deltaTime);
        if (blade == null) return;
        float charge = charging ? Mathf.Clamp01((Time.time - chargeStarted) / 0.90f) : 0f;
        float drawBack = wild == Wild.Windup ? 1f - Mathf.Clamp01((phaseEnds - Time.time) / windupLength) : 0f;
        // The body runs along local Y, nose first: charging and the windup draw it back, a thrust pushes it out.
        blade.localPosition = bladeRest + Vector3.down * (0.35f * charge + 0.3f * drawBack) +
            Vector3.up * (ThrustActive ? 0.3f : 0f);
        float struggle = IsCarried && (bites > 0 || biteTimer > biteInterval * 0.6f) ? Mathf.Sin(Time.time * 45f) * 9f : 0f;
        blade.localRotation = Quaternion.Euler(-12f * charge, 0f, struggle);
    }

    private void FixedUpdate()
    {
        if (ThrustActive) HitCreatures(0.9f, chargedThrust ? 0.7f : 0.9f);
        StepWild(Time.fixedDeltaTime);
    }

    // ---------------- Held thrust (unchanged weapon behavior) ----------------

    public void SetSpearHeld(bool pressed, bool released, Vector3 direction)
    {
        if (!IsCarried || IsDead || Carrier == null) { charging = false; return; }
        if (pressed && !charging && Time.time >= nextUse)
        {
            activeCarrier = Carrier;
            chargeStarted = Time.time;
            charging = true;
        }
        if (!charging || !released) return;
        charging = false;
        if (activeCarrier != Carrier) return;
        attackDirection = direction.normalized;
        if (attackDirection.sqrMagnitude < 0.01f) return;
        float held = Time.time - chargeStarted;
        float charge = Mathf.Clamp01((held - 0.20f) / 0.70f);
        chargedThrust = charge > 0f;
        dashUntil = Time.time + Mathf.Lerp(TapHitDuration, FullChargeHitDuration, charge);
        struck.Clear();
        HitCreatures(0.9f, 0.9f);
        if (charge > 0f && Carrier.PlayerController != null)
        {
            var player = Carrier.PlayerController;
            float height = player.GetComponent<Collider>()?.bounds.size.y ?? 2f;
            // At a fixed launch angle, ballistic range scales with the square of launch speed.
            const float fullChargeSpeedInHeightsPerSecond = 15.4f;
            float launchSpeed = fullChargeSpeedInHeightsPerSecond * height * charge;
            float brakeDelay = Mathf.Lerp(0.12f, 0.55f, charge);
            player.AddMovementImpulse(attackDirection * launchSpeed, brakeDelay);
            nextUse = Time.time + 0.65f;
        }
        else nextUse = Time.time + 0.25f;
    }

    public void CancelSpearCharge() => charging = false;

    private void HitCreatures(float reachInHeights, float minDot)
    {
        if (Carrier == null || Carrier.PlayerController == null) return;
        var player = Carrier.PlayerController;
        float height = player.GetComponent<Collider>()?.bounds.size.y ?? 2f;
        Vector3 origin = player.transform.position + Vector3.up * height * 0.55f;
        float reach = reachInHeights * height;
        Vector3 center = origin + attackDirection * reach * 0.5f;
        foreach (var collider in Physics.OverlapSphere(center, reach * 0.7f, ~0, QueryTriggerInteraction.Ignore))
        {
            ICombatTarget target = CombatTarget.Owner(collider);
            if (!CombatTarget.Exists(target) || target.TargetComponent == this ||
                target.TargetComponent.transform.IsChildOf(player.transform)) continue;
            Vector3 toward = target.AimPosition - origin;
            Vector3 aimToTarget = toward;
            Vector3 facing = attackDirection;
            if (toward.magnitude > reach + height * 0.25f ||
                aimToTarget.sqrMagnitude < 0.001f || Vector3.Dot(aimToTarget.normalized, facing.normalized) < minDot) continue;
            int id = target.TargetComponent.GetInstanceID();
            if (struck.Contains(id)) continue;
            bool blocked = false;
            foreach (var obstacle in Physics.RaycastAll(origin, toward.normalized, toward.magnitude, ~0, QueryTriggerInteraction.Ignore))
            {
                if (obstacle.collider.transform.IsChildOf(player.transform) ||
                    obstacle.collider.transform.IsChildOf(transform) ||
                    CombatTarget.Owner(obstacle.collider) == target) continue;
                blocked = true;
                break;
            }
            if (blocked) continue;
            struck.Add(id);
            ApplySpearHit(target, collider.attachedRigidbody, attackDirection);
        }
    }

    public override void ReceiveThrownImpact(CreatureImpact impact)
    {
        base.ReceiveThrownImpact(impact);
        if (impact.OtherCollider == null) return;
        var target = CombatTarget.Owner(impact.OtherCollider);
        if (CombatTarget.Exists(target))
            ApplySpearHit(target, impact.OtherCollider.attachedRigidbody, impact.ReceiverVelocity.normalized);
    }

    private void ApplySpearHit(ICombatTarget target, Rigidbody hitBody, Vector3 direction)
    {
        if (!target.ApplyDamage(stabDamage, this)) return;
        CreatureImpulse.Apply(hitBody, direction * spearKnockback, 0.30f);
        if (target is Creature creature && creature.IsDead) kills++;
    }

    // ---------------- Held by the enemy side ----------------

    private void BiteHostileHolder(float deltaTime)
    {
        var stats = Carrier.PlayerController != null ? Carrier.PlayerController.GetComponent<PlayerCreatureStats>() : null;
        bool hostile = stats != null && stats.CanBeAITargeted && stats.Polarity != Polarity;
        if (!hostile) { biteTimer = 0f; bites = 0; return; }
        biteTimer += deltaTime;
        if (biteTimer < biteInterval) return;
        biteTimer = 0f;
        stats.ApplyDamage(biteDamage, this);
        if (++bites < bitesBeforeEscape) return;
        bites = 0;
        charging = false;
        ReleaseFromCarrier();
        nextSearch = Time.time + 1f;
    }

    // ---------------- Wild hunting ----------------

    /// <summary>LMB on a hovering lancefly provokes the same thrust it makes in hand: a short dash where the player looks.</summary>
    public override void ReceiveInteraction(CreatureInteraction interaction)
    {
        if (IsCarried || IsDead || wild != Wild.Hover || !WildFree) return;
        Vector3 direction = interaction.Direction.normalized;
        if (direction.sqrMagnitude < 0.01f) return;
        prey = null;
        dashDirection = direction;
        dashRemaining = PokeDashDistance;
        BeginWindup(0.25f);
    }

    private bool WildFree => !IsCarried && SimulationEnabled && !IsBubbleCaptured && body != null &&
        !CreatureThrower.IsFlying(this) && !(TryGetComponent<WebCapture>(out var web) && web.IsCaptured);

    private void StepWild(float dt)
    {
        if (body == null) return;
        if (!WildFree)
        {
            EndWild();
            // Optimization dormancy only: hold position instead of drifting on stale velocity without gravity.
            if (!SimulationPermitted || IsCarried || IsBubbleCaptured || CreatureThrower.IsFlying(this) || body.isKinematic) return;
            body.linearVelocity = Vector3.zero;
            return;
        }
        switch (wild)
        {
            case Wild.Hover: StepHover(); break;
            case Wild.Windup: StepWindup(); break;
            case Wild.Dash: StepDash(dt); break;
            case Wild.Recover: StepRecover(); break;
        }
    }

    private void StepHover()
    {
        if (Time.time >= nextSearch)
        {
            nextSearch = Time.time + 0.4f;
            if (FindPrey(out var found))
            {
                prey = found;
                BeginWindup(windupSeconds);
                return;
            }
        }
        if (Time.time >= nextWander)
        {
            nextWander = Time.time + Random.Range(2.5f, 4.5f);
            Vector2 offset = Random.insideUnitCircle * wanderRadius;
            wanderPoint = home + new Vector3(offset.x, 0f, offset.y);
        }
        if (PlayerClose())
        {
            // Hang still where it is so the player can take it.
            wanderPoint = body.position;
            nextWander = Time.time + 1f;
        }
        ProbeGround();
        Vector3 goal = wanderPoint;
        goal.y = (hasGround ? groundHeight : home.y) + hoverHeight + Mathf.Sin(Time.time * 1.7f + GetInstanceID()) * 0.15f;
        Vector3 velocity = Vector3.ClampMagnitude((goal - body.position) * 1.5f, 3f);
        SetCreatureVelocity(velocity);
        Vector3 flat = Vector3.ProjectOnPlane(velocity, Vector3.up);
        if (flat.sqrMagnitude > 0.09f) Face(flat.normalized, 0.08f);
    }

    private bool PlayerClose()
    {
        if (playerHand == null)
        {
            if (Time.time < nextPlayerLookup) return false;
            nextPlayerLookup = Time.time + 2f;
            playerHand = FindFirstObjectByType<PlayerCreatureCarrier>();
            if (playerHand == null) return false;
        }
        Vector3 eye = playerHand.CarryCamera != null ? playerHand.CarryCamera.transform.position : playerHand.transform.position;
        return (eye - body.position).sqrMagnitude < settleNearPlayer * settleNearPlayer;
    }

    private void BeginWindup(float seconds)
    {
        wild = Wild.Windup;
        windupLength = seconds;
        phaseEnds = Time.time + seconds;
    }

    private void StepWindup()
    {
        if (prey != null)
        {
            if (!PreyStillValid(prey)) { BeginRecover(false); return; }
            Vector3 toward = prey.AimPosition - AimPosition;
            if (toward.sqrMagnitude < 0.01f) { BeginRecover(false); return; }
            dashDirection = toward.normalized;
            dashRemaining = toward.magnitude + dashOvershoot;
        }
        Face(dashDirection, 0.35f);
        // Drawing back before the strike is the readable tell.
        SetCreatureVelocity(-dashDirection * 1.2f);
        if (Time.time < phaseEnds) return;
        struck.Clear();
        wild = Wild.Dash;
        SetMovementPhysics(true, false);
    }

    private void StepDash(float dt)
    {
        float step = Mathf.Min(dashSpeed * dt, dashRemaining);
        Vector3 origin = body.position;
        var physics = gameObject.scene.GetPhysicsScene();
        int count;
        while ((count = physics.SphereCast(origin, DashRadius, dashDirection, hits, step, ~0, QueryTriggerInteraction.Ignore)) == hits.Length)
            System.Array.Resize(ref hits, hits.Length * 2);
        System.Array.Sort(hits, 0, count, HitDistance.Instance);
        float travel = step;
        for (int i = 0; i < count; i++)
        {
            Collider other = hits[i].collider;
            if (other.transform.IsChildOf(transform)) continue;
            ICombatTarget target = CombatTarget.Owner(other);
            if (CombatTarget.Exists(target))
            {
                // Pierce: everything along the line is struck once, then the dash carries on through it.
                if (struck.Add(target.TargetComponent.GetInstanceID()))
                    ApplySpearHit(target, other.attachedRigidbody, dashDirection);
                continue;
            }
            travel = Mathf.Max(0f, hits[i].distance - 0.05f);
            body.MovePosition(origin + dashDirection * travel);
            // A miss buries the point (and leaves it there to be pulled out); a hit glances off and climbs away.
            BeginRecover(struck.Count == 0);
            return;
        }
        body.MovePosition(origin + dashDirection * travel);
        dashRemaining -= travel;
        if (dashRemaining <= 0.01f) BeginRecover(false);
    }

    private void BeginRecover(bool hitTerrain)
    {
        bool wasDashing = wild == Wild.Dash;
        wild = Wild.Recover;
        prey = null;
        lodged = hitTerrain;
        phaseEnds = Time.time + (hitTerrain ? lodgedSeconds : recoverSeconds);
        if (wasDashing && !hitTerrain) SetMovementPhysics(false, false);
        if (hitTerrain || body.isKinematic) return;
        // Hit and run: after a strike it climbs back out of melee reach instead of hanging over its prey.
        Vector3 away = Vector3.ProjectOnPlane(-dashDirection, Vector3.up);
        body.linearVelocity = struck.Count > 0 ? Vector3.up * 5f + away.normalized * 4f : dashDirection * 3f;
    }

    private void StepRecover()
    {
        if (!lodged && !body.isKinematic) body.linearVelocity *= 0.97f;
        if (Time.time < phaseEnds) return;
        EndWild();
        home = body.position;
        wanderPoint = home;
        nextSearch = Time.time + 0.4f;
    }

    /// <summary>Returns a free, hovering body from any wild phase. Safe to call repeatedly.</summary>
    private void EndWild()
    {
        if (wild == Wild.Dash || lodged) SetMovementPhysics(false, false);
        wild = Wild.Hover;
        lodged = false;
        prey = null;
    }

    private bool FindPrey(out ICombatTarget found)
    {
        found = null;
        CreatureSpatialQuery.NearbyCombat(gameObject.scene, AimPosition, huntRange, candidates, indices);
        float best = float.PositiveInfinity;
        for (int i = 0; i < candidates.Count; i++)
        {
            ICombatTarget candidate = candidates[i];
            float distance = (candidate.AimPosition - AimPosition).sqrMagnitude;
            if (distance >= best || !PreyStillValid(candidate)) continue;
            found = candidate;
            best = distance;
        }
        return found != null;
    }

    private bool PreyStillValid(ICombatTarget candidate)
    {
        if (!CombatTarget.Eligible(this, candidate) || !CreatureSpatialQuery.TryGetSolid(candidate, out _) ||
            (candidate.AimPosition - AimPosition).sqrMagnitude > huntRange * huntRange) return false;
        bool wounded = candidate switch
        {
            AsuraLinkage => false, // Rooted network nodes are not prey.
            Creature creature => !creature.IsCarried && !creature.Invulnerable &&
                creature.Health <= creature.MaxHealth * preyHealthShare,
            PlayerCreatureStats player => player.CoatHealth <= 100f * preyHealthShare,
            _ => false
        };
        return wounded && CreatureSpatialQuery.Visible(this, candidate, AimPosition, ref hits);
    }

    private void ProbeGround()
    {
        if (Time.time < nextGroundProbe) return;
        nextGroundProbe = Time.time + 0.25f;
        var physics = gameObject.scene.GetPhysicsScene();
        Vector3 from = body.position + Vector3.up * 0.5f;
        int count;
        while ((count = physics.Raycast(from, Vector3.down, hits, 40f, ~0, QueryTriggerInteraction.Ignore)) == hits.Length)
            System.Array.Resize(ref hits, hits.Length * 2);
        float nearest = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            if (hits[i].distance >= nearest || hits[i].collider.transform.IsChildOf(transform) ||
                CombatTarget.Owner(hits[i].collider) != null) continue;
            nearest = hits[i].distance;
            groundHeight = hits[i].point.y;
        }
        hasGround = !float.IsPositiveInfinity(nearest);
    }

    /// <summary>The blade runs along local Y, so point local Y along the heading.</summary>
    private void Face(Vector3 direction, float blend)
    {
        Vector3 up = Mathf.Abs(Vector3.Dot(direction, Vector3.up)) > 0.98f ? Vector3.forward : Vector3.up;
        Quaternion goal = Quaternion.LookRotation(direction, up) * Quaternion.Euler(90f, 0f, 0f);
        FaceCreature(Quaternion.Slerp(transform.rotation, goal, blend));
    }

    private sealed class HitDistance : IComparer<RaycastHit>
    {
        public static readonly HitDistance Instance = new HitDistance();
        public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
    }
}
