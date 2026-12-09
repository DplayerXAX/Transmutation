using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Scavcrow (the held boomerang). A neutral Asura-land scavenger with bent, blade-like wings. Free, it glides near
/// its roost and snatches rolling bombers out of the fight, lights them and tosses them into the bomber's enemies; now
/// and then it lifts a light soldier high and drops it. Held, it is the boomerang: one outbound retrieval contact
/// followed by a collision-free return to the owner. A fetched bomber keeps burning so the player can throw it on.
/// See ScavcrowREADME.md.
/// </summary>
[RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
public sealed class Boomerang : Creature
{
    private enum Flight { Idle, Outbound, ArcingBack, Returning, Releasing }
    private enum Wild { Glide, Swoop, Haul, Rest }
    [SerializeField, Min(1f)] private float rangeMultiplier = 2f;
    [SerializeField, Min(0.05f)] private float sweepRadius = 0.35f;
    [SerializeField, Min(0.05f)] private float retrievalRadius = 0.85f;
    [Tooltip("Fuse a bomber gets when the held crow fetches it already burning, so it can be thrown on.")]
    [SerializeField, Min(0.5f)] private float heldBomberFuse = 3f;

    [Header("Wild")]
    [SerializeField, Min(0.5f)] private float glideHeight = 2.4f;
    [SerializeField, Min(0f)] private float glideRadius = 4f;
    [SerializeField, Min(1f)] private float searchRange = 24f;
    [SerializeField, Min(1f)] private float swoopSpeed = 13f;
    [SerializeField, Min(1f)] private float haulSpeed = 9f;
    [Tooltip("Fuse lit on a snatched bomber; it burns from the toss.")]
    [SerializeField, Min(0.2f)] private float bomberFuse = 1.8f;
    [SerializeField, Min(0f)] private float bomberCooldown = 2.5f;
    [Tooltip("Seconds between soldier drops; bombers are always taken first.")]
    [SerializeField, Min(0f)] private float soldierCooldown = 7f;
    [Tooltip("Largest creature it can lift, by its biggest bounds dimension (m).")]
    [SerializeField, Min(0.1f)] private float maxPreySize = 2.2f;
    [SerializeField, Min(1f)] private float liftHeight = 9f;
    [SerializeField, Min(0f)] private float fallDamagePerMeter = 5f;
    [SerializeField, Min(0f)] private float settleNearPlayer = 4f;
    [Tooltip("LMB on a free crow sends it along the look direction to fetch something within this range.")]
    [SerializeField, Min(1f)] private float pokeRange = 15f;
    private Flight flight;
    private PlayerCreatureCarrier owner;
    private Rigidbody body;
    private Transform visual;
    private Vector3 start, control, end, previous, lastClearCargo;
    private Vector3 returnControl, returnBow;
    private float elapsed, duration, returnSpeed, pressedAt;
    private int button;
    private Creature cargo;
    private bool cargoSimulation;
    private readonly List<(Collider collider, bool enabled)> cargoColliders = new();
    private bool bodyKinematic, bodyGravity, bodyCollisions;
    private CollisionDetectionMode bodyMode;
    private Collider[] ownColliders;
    private bool[] ownEnabled;

    // Wild state.
    private Wild wild;
    private Creature quarry, snatched;
    private PlayerCreatureCarrier deliverTo;
    private bool snatchedSimulation, snatchedKinematic;
    private Rigidbody snatchedBody;
    private readonly List<(Collider collider, bool enabled)> snatchedColliders = new();
    private readonly List<(Creature creature, float fromY, float at)> falls = new();
    private readonly List<Creature> nearby = new();
    private readonly List<int> indices = new();
    private readonly List<Creature> enemies = new(); // its own list: FindQuarry asks while walking nearby
    private readonly List<int> enemyIndices = new();
    private readonly RaycastHit[] groundHits = new RaycastHit[8];
    private Vector3 home, hauledFrom;
    // What it just set down for the player stays theirs for a while.
    private Creature given;
    private float givenUntil;
    private float phaseStarted, phaseEnds, nextSearch, nextSoldier, glideAngle, sideSign = 1f, groundY;
    private bool hasGround;
    private static PlayerCreatureCarrier playerHand;
    private float nextPlayerLookup;
    // A creature one crow holds is not another's to take.
    private static readonly HashSet<Creature> claimed = new();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { claimed.Clear(); playerHand = null; }

    // Body (HeldWeaponSetup.BuildScavcrowBody).
    private Transform wingLeft, wingRight;
    private Quaternion wingLeftRest, wingRightRest;
    private float spin;
    private bool InputBlocked => !Application.isFocused || RestSpotSystem.BlocksInteraction ||
        MeditationController.BlocksPlayerInput || ReflectionVisitor.ConsumedClick ||
        BoneAwakeningCutscene.Playing || BoneRide.Busy || Time.timeScale == 0f ||
        Carrier != null && Carrier.PlayerController != null &&
        Carrier.PlayerController.TryGetComponent<PlayerBugGrip>(out var grip) && grip.ConsumesInput;

    public bool InFlight => flight != Flight.Idle;
    /// <summary>True while it swoops at, or carries, a creature of its own choosing.</summary>
    public bool Hunting => wild == Wild.Swoop || wild == Wild.Haul;
    public Creature Snatched => snatched;
    public override bool CanBeCarried => !InFlight && !Hunting;
    public override bool CanBeConsumed => false;
    public override bool CanBeCaptured => !InFlight;
    public override bool IsInPhysicalWorld => !InFlight;
    public override bool CanUseWhileCarried => true;
    public override string InteractionPrompt => IsCarried ? "Throw boomerang" : WildFree && wild == Wild.Glide ? "Send to fetch" : null;
    public override string CarriedPrompt => "[Hold LMB] Throw · [Tap RMB] Put down · [Hold RMB] Throw";

    protected override void InitializeCreature()
    {
        SetCreatureName("Scavcrow");
        SetResolvedPolarity(CreaturePolarity.None);
        SetFoodAndDiet(FoodTag.Matter, FoodTag.None);
        ConfigureLifespan(300f, 0f);
        body = GetComponent<Rigidbody>();
        body.constraints |= RigidbodyConstraints.FreezeRotation;
        SetMovementPhysics(false, false);
        home = transform.position;
        glideAngle = Random.Range(0f, Mathf.PI * 2f);
        nextSearch = Time.time + Mathf.Abs(GetInstanceID() % 97) / 97f * 0.4f;
        visual = transform.Find("Visual");
        if (visual != null)
        {
            wingLeft = visual.Find("Wing L");
            wingRight = visual.Find("Wing R");
            if (wingLeft != null) wingLeftRest = wingLeft.localRotation;
            if (wingRight != null) wingRightRest = wingRight.localRotation;
        }
        ownColliders = GetComponentsInChildren<Collider>();
        ownEnabled = new bool[ownColliders.Length];
    }

    protected override void TickCreature(float dt)
    {
        if (!IsCarried || InFlight) { button = 0; return; }
        if (cargo != null) { button = 0; return; }
        if (InputBlocked)
        { button = 0; return; }
        var mouse = Mouse.current;
        if (mouse == null) { button = 0; return; }
        // A press aimed at another creature is that creature's click, not a throw.
        HandleButton(1, mouse.leftButton.wasPressedThisFrame && !PlayerCreatureInteractor.LeftClickGoesToAimed, mouse.leftButton.wasReleasedThisFrame);
        if (button == 1 && !mouse.leftButton.isPressed && !mouse.leftButton.wasReleasedThisFrame) button = 0;
    }

    private void HandleButton(int which, bool pressed, bool released)
    {
        if (pressed && button == 0) { button = which; pressedAt = Time.time; }
        if (!released || button != which || !IsCarried) return;
        float held = Time.time - pressedAt;
        button = 0;
        if (which == 2 && held < Carrier.ThrowHoldThreshold) { Carrier.Drop(); return; }
        Launch(Mathf.InverseLerp(Carrier.ThrowHoldThreshold, Carrier.FullThrowHoldTime, held));
    }

    public override bool TryHandleCarriedRightMouse(PlayerCreatureCarrier carrier, bool pressed, bool held, bool released)
    {
        if (InputBlocked)
        { button = 0; return true; }
        HandleButton(2, pressed, released);
        if (button == 2 && !held && !released) button = 0;
        return true;
    }

    public void Launch(float charge)
    {
        if (!IsCarried || InFlight || cargo != null || Carrier.CarryCamera == null) return;
        owner = Carrier;
        var camera = owner.CarryCamera.transform;
        float height = owner.PlayerBody != null ? owner.PlayerBody.GetComponent<Collider>()?.bounds.size.y ?? 2f : 2f;
        float maxRange = owner.GetComponent<CreatureThrower>().LevelThrowRange(height * 0.85f) * rangeMultiplier;
        charge = Mathf.Clamp01(charge);
        start = camera.position + camera.forward * 0.6f;
        end = start + camera.forward * Mathf.Lerp(4f, maxRange, charge);
        // Aim at the visible item's position when it is inside this charge's reach.
        // Otherwise the sideways bow can pass an aimed item before reaching a distant endpoint.
        var aimHits = new RaycastHit[32];
        var physics = gameObject.scene.GetPhysicsScene();
        int aimCount = physics.Raycast(camera.position, camera.forward, aimHits,
            Vector3.Distance(start, end), ~0, QueryTriggerInteraction.Ignore);
        while (aimCount == aimHits.Length)
        {
            aimHits = new RaycastHit[aimHits.Length * 2];
            aimCount = physics.Raycast(camera.position, camera.forward, aimHits,
                Vector3.Distance(start, end), ~0, QueryTriggerInteraction.Ignore);
        }
        float aimDistance = float.MaxValue;
        RaycastHit aimed = default;
        for (int i = 0; i < aimCount; i++)
        {
            if (aimHits[i].transform.IsChildOf(transform) || aimHits[i].rigidbody == owner.PlayerBody ||
                aimHits[i].distance >= aimDistance) continue;
            aimed = aimHits[i];
            aimDistance = aimed.distance;
        }
        if (aimDistance < float.MaxValue)
        {
            var target = CreatureSpatialQuery.Owner(aimed.collider);
            if (owner.CanRetrieve(target)) end = target.AimPosition;
        }
        control = (start + end) * 0.5f + camera.right * Vector3.Distance(start, end) * 0.24f +
            camera.up * Vector3.Distance(start, end) * 0.12f;
        returnBow = (start + end) * 0.5f - camera.right * Vector3.Distance(start, end) * 0.48f +
            camera.up * Vector3.Distance(start, end) * 0.24f;
        duration = Mathf.Lerp(0.30f, 0.85f, charge);
        returnSpeed = Mathf.Max(20f, Vector3.Distance(start, end) / duration * 1.5f);
        owner.Release();
        bodyKinematic = body.isKinematic; bodyGravity = body.useGravity; bodyCollisions = body.detectCollisions;
        bodyMode = body.collisionDetectionMode;
        body.collisionDetectionMode = CollisionDetectionMode.Discrete;
        body.isKinematic = true; body.detectCollisions = false;
        for (int i = 0; i < ownColliders.Length; i++) { ownEnabled[i] = ownColliders[i].enabled; ownColliders[i].enabled = false; }
        flight = Flight.Outbound; elapsed = 0;
        previous = camera.position;
        transform.position = start;
        Sweep(previous, start);
        previous = transform.position;
    }

    private void FixedUpdate()
    {
        StepFalls();
        if (!InFlight) { StepWild(Time.fixedDeltaTime); return; }
        if (owner == null || !owner.isActiveAndEnabled || !owner.gameObject.activeInHierarchy ||
            owner.gameObject.scene != gameObject.scene)
        { FinishWithoutOwner(); return; }
        if (flight == Flight.Outbound)
        {
            elapsed += Time.fixedDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            Vector3 next = (1f - t) * (1f - t) * start + 2f * (1f - t) * t * control + t * t * end;
            if (!Sweep(previous, next)) transform.position = next;
            previous = transform.position;
            if (t >= 1f && flight == Flight.Outbound)
            {
                flight = Flight.ArcingBack;
                elapsed = 0f;
                returnControl = end + (end - control) * 0.5f;
            }
        }
        else if (flight == Flight.ArcingBack)
        {
            elapsed += Time.fixedDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float u = 1f - t;
            Vector3 target = owner.CatchPosition;
            Vector3 next = u * u * u * end + 3f * u * u * t * returnControl +
                3f * u * t * t * returnBow + t * t * t * target;
            if (!Sweep(previous, next)) transform.position = next;
            previous = transform.position;
            if (t >= 1f && flight == Flight.ArcingBack) CatchAtHand();
        }
        else if (flight == Flight.Returning)
        {
            Vector3 target = owner.CatchPosition;
            float catchSpeed = returnSpeed + (owner.PlayerBody != null ? owner.PlayerBody.linearVelocity.magnitude : 0f);
            transform.position = Vector3.MoveTowards(transform.position, target, catchSpeed * Time.fixedDeltaTime);
            if (transform.position == target)
            {
                CatchAtHand();
            }
        }
        if (cargo != null) cargo.transform.position = transform.position + Vector3.down * 0.45f;
        if (flight == Flight.Releasing && TryReleaseCargo())
        {
            if (IsCarried || PlaceLooseBlade()) flight = Flight.Idle;
        }
    }

    private void CatchAtHand()
    {
        RestoreBody();
        // Allow the carrier to adopt this component while cargo waits for clearance.
        flight = Flight.Idle;
        owner.TryCarryFromInteraction(this);
        if (!IsCarried)
        {
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.isKinematic = true;
            body.detectCollisions = false;
        }
        flight = Flight.Releasing;
    }

    private bool Sweep(Vector3 from, Vector3 to)
    {
        Vector3 delta = to - from;
        if (delta.sqrMagnitude < 0.000001f) return false;
        var physics = gameObject.scene.GetPhysicsScene();
        var hits = new RaycastHit[32];
        int count = physics.SphereCast(from, sweepRadius, delta.normalized, hits, delta.magnitude, ~0, QueryTriggerInteraction.Ignore);
        while (count == hits.Length)
        { hits = new RaycastHit[hits.Length * 2]; count = physics.SphereCast(from, sweepRadius, delta.normalized, hits, delta.magnitude, ~0, QueryTriggerInteraction.Ignore); }
        float nearest = float.MaxValue; RaycastHit contact = default;
        for (int i = 0; i < count; i++)
        {
            if (hits[i].collider.transform.IsChildOf(transform) ||
                owner.PlayerBody != null && hits[i].rigidbody == owner.PlayerBody || hits[i].distance >= nearest) continue;
            nearest = hits[i].distance; contact = hits[i];
        }
        // Keep terrain contact tight to the blade, while giving collectible targets a forgiving sweep.
        int retrievalCount = physics.SphereCast(from, Mathf.Max(sweepRadius, retrievalRadius),
            delta.normalized, hits, delta.magnitude, ~0, QueryTriggerInteraction.Ignore);
        while (retrievalCount == hits.Length)
        {
            hits = new RaycastHit[hits.Length * 2];
            retrievalCount = physics.SphereCast(from, Mathf.Max(sweepRadius, retrievalRadius),
                delta.normalized, hits, delta.magnitude, ~0, QueryTriggerInteraction.Ignore);
        }
        for (int i = 0; i < retrievalCount; i++)
        {
            var target = CreatureSpatialQuery.Owner(hits[i].collider);
            if (hits[i].distance >= nearest || !owner.CanRetrieve(target) ||
                BlockedFromPlayer(from, target.AimPosition, target)) continue;
            nearest = hits[i].distance;
            contact = hits[i];
        }
        if (nearest == float.MaxValue) return false;
        transform.position = from + delta.normalized * Mathf.Max(0f, nearest - 0.02f);
        var candidate = CreatureSpatialQuery.Owner(contact.collider);
        // A bomber about to go off keeps burning on a longer fuse, so the player can throw it on.
        if (candidate is RollingAsura bomber && owner.CanRetrieve(candidate) && (bomber.Armed || bomber.Lit))
            bomber.LightFuse(Mathf.Max(bomber.FuseLeft, heldBomberFuse));
        if (owner.CanRetrieve(candidate) && candidate.TryBeginCarry(owner, transform))
        {
            cargo = candidate;
            lastClearCargo = cargo.transform.position;
            cargoSimulation = cargo.SimulationEnabled;
            cargo.SetSimulationEnabled(false);
            AudioManager.PostEvent("Play_PickUp", gameObject);
            cargoColliders.Clear();
            foreach (var collider in cargo.GetComponentsInChildren<Collider>())
            { cargoColliders.Add((collider, collider.enabled)); collider.enabled = false; }
        }
        flight = Flight.Returning;
        return true;
    }

    private bool TryReleaseCargo()
    {
        if (cargo == null) return true;
        if (cargo.IsDead || cargo.IsConsumptionPending) { RestoreCargo(lastClearCargo); return true; }
        if (!CreatureBounds.TryMeasure(cargo.transform, out var bounds)) { RestoreCargo(lastClearCargo); return true; }
        Vector3 centerOffset = bounds.center - cargo.transform.position;
        var physics = gameObject.scene.GetPhysicsScene();
        var overlap = new Collider[1];
        Vector3 origin = owner.PlayerBody != null ? owner.PlayerBody.worldCenterOfMass : owner.transform.position;
        float bottom = owner.PlayerBody != null && owner.PlayerBody.TryGetComponent<Collider>(out var playerCollider)
            ? playerCollider.bounds.min.y : origin.y - 1f;
        float radius = Mathf.Max(bounds.extents.x, bounds.extents.z) + 0.6f;
        for (int i = 0; i < 24; i++)
        {
            float angle = i * Mathf.PI * 0.5f;
            Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (radius + i / 8 * 0.6f);
            Vector3 center = origin + offset + Vector3.up * (i % 8 >= 4 ? 0.4f : 0f);
            center.y = Mathf.Max(center.y, bottom + bounds.extents.y + 0.1f);
            if (physics.OverlapBox(center, bounds.extents + Vector3.one * 0.04f, overlap, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore) != 0 ||
                BlockedFromPlayer(origin, center)) continue;
            RestoreCargo(center - centerOffset);
            return true;
        }
        return false;
    }

    private bool BlockedFromPlayer(Vector3 from, Vector3 to, Creature target = null)
    {
        var hits = new RaycastHit[32];
        Vector3 delta = to - from;
        var physics = gameObject.scene.GetPhysicsScene();
        int count = physics.Raycast(from, delta.normalized, hits, delta.magnitude, ~0, QueryTriggerInteraction.Ignore);
        if (count == hits.Length) return true;
        for (int i = 0; i < count; i++)
            if (hits[i].rigidbody != owner.PlayerBody && !hits[i].transform.IsChildOf(transform) &&
                (target == null || CreatureSpatialQuery.Owner(hits[i].collider) != target)) return true;
        return false;
    }

    private void RestoreCargo(Vector3 position)
    {
        if (cargo == null) return;
        cargo.transform.position = position;
        cargo.EndCarry(owner);
        foreach (var pair in cargoColliders) if (pair.collider != null) pair.collider.enabled = pair.enabled;
        cargo.SetSimulationEnabled(cargoSimulation);
        cargo = null;
        cargoColliders.Clear();
    }

    private void RestoreBody()
    {
        body.isKinematic = bodyKinematic; body.useGravity = bodyGravity; body.detectCollisions = bodyCollisions;
        body.collisionDetectionMode = bodyMode;
        for (int i = 0; i < ownColliders.Length; i++) if (ownColliders[i] != null) ownColliders[i].enabled = ownEnabled[i];
        if (!body.isKinematic) body.linearVelocity = Vector3.zero;
    }

    private bool PlaceLooseBlade()
    {
        Vector3 center = owner.PlayerBody != null ? owner.PlayerBody.worldCenterOfMass : owner.transform.position;
        var physics = gameObject.scene.GetPhysicsScene();
        var overlaps = new Collider[8];
        for (int i = 0; i < 16; i++)
        {
            float angle = i * Mathf.PI * 0.5f;
            Vector3 position = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (1.1f + i / 4 * 0.4f);
            int count = physics.OverlapSphere(position, sweepRadius, overlaps, ~0, QueryTriggerInteraction.Ignore);
            bool blocked = count == overlaps.Length;
            for (int j = 0; j < count; j++)
                if (!overlaps[j].transform.IsChildOf(transform)) blocked = true;
            if (blocked || BlockedFromPlayer(center, position)) continue;
            body.position = position;
            transform.position = position;
            RestoreBody();
            return true;
        }
        return false;
    }

    private void FinishWithoutOwner()
    {
        RestoreCargo(lastClearCargo);
        flight = Flight.Idle;
        RestoreBody();
    }

    protected override void OnDisable()
    {
        if (InFlight) FinishWithoutOwner();
        DropSnatched(Vector3.zero);
        EndWild();
        base.OnDisable();
    }

    protected override void OnCarryStarted()
    {
        DropSnatched(Vector3.zero);
        EndWild();
    }

    protected override void OnDeath()
    {
        DropSnatched(body != null ? body.linearVelocity : Vector3.zero);
        EndWild();
        SetMovementPhysics(false, true);
        if (body != null) body.constraints &= ~RigidbodyConstraints.FreezeRotation;
    }

    // ---------------- Body ----------------

    private void LateUpdate()
    {
        if (visual == null) return;
        float dt = Time.deltaTime;
        // Thrown, the crow tucks into a spinning blade; charging a throw it winds up.
        if (InFlight) spin += 1600f * dt;
        else if (button != 0) spin += 300f * dt;
        else spin = Mathf.MoveTowardsAngle(spin, 0f, 720f * dt);
        spin = Mathf.Repeat(spin, 360f);
        float pitch = 0f, flap = 0f, sweep = 0f;
        if (IsDead) { flap = -50f; }
        else if (InFlight || IsCarried) { flap = 0f; sweep = InFlight ? 10f : 0f; }
        else if (wild == Wild.Swoop) { sweep = 45f; flap = 15f; pitch = 20f; }
        else if (wild == Wild.Haul) { flap = Mathf.Sin(Time.time * 11f) * 40f; pitch = -10f; }
        else { flap = Mathf.Sin(Time.time * 4f + GetInstanceID()) * 22f + 8f; }
        visual.localRotation = Quaternion.Euler(pitch, spin, 0f);
        if (wingLeft != null) wingLeft.localRotation = Quaternion.Euler(0f, -sweep, -flap) * wingLeftRest;
        if (wingRight != null) wingRight.localRotation = Quaternion.Euler(0f, sweep, flap) * wingRightRest;
    }

    // ---------------- Wild ----------------

    private bool WildFree => !IsCarried && !InFlight && SimulationEnabled && !IsDead && !IsBubbleCaptured && body != null &&
        !CreatureThrower.IsFlying(this) && !(TryGetComponent<WebCapture>(out var web) && web.IsCaptured);

    /// <summary>LMB on a gliding crow: the same fetch as a held throw. It flies along the look and brings back the first
    /// thing it can carry near that line, setting it down beside the player.</summary>
    public override void ReceiveInteraction(CreatureInteraction interaction)
    {
        if (!WildFree || wild != Wild.Glide) return;
        var hand = interaction.Source != null ? interaction.Source.GetComponentInParent<PlayerCreatureCarrier>() : null;
        if (hand == null) hand = FindHand();
        if (hand == null) return;
        Vector3 direction = interaction.Direction.normalized;
        if (direction.sqrMagnitude < 0.01f) return;
        CreatureSpatialQuery.Nearby(gameObject.scene, body.position, pokeRange, nearby, indices);
        Creature best = null;
        float bestScore = float.PositiveInfinity;
        foreach (Creature c in nearby)
        {
            if (!Snatchable(c) || !hand.CanRetrieve(c)) continue;
            Vector3 to = c.AimPosition - body.position;
            float along = Vector3.Dot(to, direction);
            if (along < 0.5f) continue;
            float off = (to - direction * along).magnitude;
            if (off > 1.5f + along * 0.3f) continue;
            float score = along + off * 3f;
            if (score < bestScore) { bestScore = score; best = c; }
        }
        if (best == null) return;
        deliverTo = hand;
        BeginSwoop(best);
    }

    private void StepWild(float dt)
    {
        if (!WildFree)
        {
            if (snatched != null) DropSnatched(body != null && !body.isKinematic ? body.linearVelocity : Vector3.zero);
            EndWild();
            // Optimization dormancy only: hold position instead of drifting on stale velocity without gravity.
            if (body == null || IsDead || !SimulationPermitted || IsCarried || IsBubbleCaptured || CreatureThrower.IsFlying(this) || body.isKinematic) return;
            body.linearVelocity = Vector3.zero;
            return;
        }
        // A loose landing from a held throw leaves the body kinematic or falling: take off again.
        if (body.isKinematic || body.useGravity) { SetMovementPhysics(false, false); home = body.position; }
        switch (wild)
        {
            case Wild.Glide: StepGlide(dt); break;
            case Wild.Swoop: StepSwoop(dt); break;
            case Wild.Haul: StepHaul(dt); break;
            case Wild.Rest: StepRest(); break;
        }
    }

    private void StepGlide(float dt)
    {
        if (Time.time >= nextSearch)
        {
            nextSearch = Time.time + 0.4f;
            if (FindQuarry(out Creature found)) { deliverTo = null; BeginSwoop(found); return; }
        }
        ProbeGround();
        Vector3 goal;
        if (PlayerClose()) goal = body.position; // hang still so the player can take it
        else
        {
            glideAngle += dt * 2.5f / Mathf.Max(1f, glideRadius);
            goal = home + new Vector3(Mathf.Cos(glideAngle), 0f, Mathf.Sin(glideAngle)) * glideRadius;
        }
        goal.y = (hasGround ? groundY : home.y) + glideHeight + Mathf.Sin(Time.time * 1.3f + GetInstanceID()) * 0.2f;
        Vector3 velocity = Vector3.ClampMagnitude((goal - body.position) * 1.5f, 6f);
        SetCreatureVelocity(velocity);
        Face(velocity, 0.08f);
    }

    private void BeginSwoop(Creature target)
    {
        quarry = target;
        claimed.Add(target);
        wild = Wild.Swoop;
        phaseStarted = Time.time;
        phaseEnds = Time.time + 4f;
        sideSign = Random.value < 0.5f ? -1f : 1f;
    }

    private void StepSwoop(float dt)
    {
        if (!Snatchable(quarry, true) || Time.time >= phaseEnds) { BeginRest(1f); return; }
        Vector3 to = quarry.AimPosition - body.position;
        float distance = to.magnitude;
        if (distance < 1.1f) { Snatch(quarry); return; }
        // A curved approach, like the thrown blade's bow: a sideways lean that straightens out on arrival.
        Vector3 lean = Vector3.Cross(Vector3.up, to / distance) * sideSign * Mathf.Clamp01(distance / 10f) * 0.6f;
        Vector3 desired = (to / distance + lean).normalized * swoopSpeed;
        SetCreatureVelocity(Vector3.MoveTowards(body.linearVelocity, desired, 45f * dt));
        Face(desired, 0.25f);
    }

    private void Snatch(Creature target)
    {
        quarry = null;
        snatched = target;
        snatchedSimulation = target.SimulationEnabled;
        target.SetSimulationEnabled(false);
        snatchedColliders.Clear();
        foreach (var collider in target.GetComponentsInChildren<Collider>())
        { snatchedColliders.Add((collider, collider.enabled)); collider.enabled = false; }
        snatchedBody = target.GetComponent<Rigidbody>();
        if (snatchedBody != null)
        {
            snatchedKinematic = snatchedBody.isKinematic;
            if (!snatchedBody.isKinematic) snatchedBody.linearVelocity = Vector3.zero;
            snatchedBody.isKinematic = true;
        }
        // Its own catch is lit as it is taken: it flashes on the way and goes off where it lands. One fetched for the
        // player keeps burning only if it already was, on the held throw's longer fuse.
        if (target is RollingAsura bomber)
        {
            if (deliverTo == null) bomber.LightFuse(bomberFuse);
            else if (bomber.Armed || bomber.Lit) bomber.LightFuse(Mathf.Max(bomber.FuseLeft, heldBomberFuse));
        }
        AudioManager.PostEvent("Play_PickUp", gameObject);
        wild = Wild.Haul;
        phaseStarted = Time.time;
        hauledFrom = body.position;
        HoldSnatched();
    }

    private void HoldSnatched()
    {
        if (snatched == null) return;
        float drop = 0.35f + (CreatureBounds.TryMeasure(snatched.transform, out var bounds) ? bounds.extents.y : 0.4f);
        Vector3 at = body.position + Vector3.down * drop;
        if (snatchedBody != null) snatchedBody.position = at;
        snatched.transform.position = at;
    }

    private void StepHaul(float dt)
    {
        if (snatched == null || snatched.IsDead || !snatched.isActiveAndEnabled) { ForgetSnatched(); BeginRest(1f); return; }
        ProbeGround();
        float ground = hasGround ? groundY : hauledFrom.y;
        float elapsed = Time.time - phaseStarted;
        Vector3 goal;
        if (deliverTo != null)
        {
            // Fetched for the player: set it down a step in front of them.
            Vector3 eye = deliverTo.CarryCamera != null ? deliverTo.CarryCamera.transform.position : deliverTo.transform.position;
            Vector3 toward = Vector3.ProjectOnPlane(body.position - eye, Vector3.up);
            goal = eye + (toward.sqrMagnitude > 0.01f ? toward.normalized : Vector3.forward) * 1.8f;
            if ((goal - body.position).magnitude < 1.2f || elapsed > 5f)
            {
                given = snatched; givenUntil = Time.time + 10f;
                DropSnatched(Vector3.zero);
                BeginRest(1.5f);
                return;
            }
        }
        else if (snatched is RollingAsura bomber)
        {
            // Loop up and over toward the bomber's enemies, then toss it onto them.
            goal = EnemyCentre(bomber, out bool found);
            Vector3 flat = Vector3.ProjectOnPlane(goal - body.position, Vector3.up);
            if (!found) goal = body.position + transform.forward * 10f;
            if (elapsed > 0.6f && (flat.magnitude < 10f || elapsed > 3f || !found)) { Toss(goal); return; }
            goal.y = ground + 6f;
        }
        else
        {
            // A soldier is lifted straight up and dropped.
            goal = hauledFrom; goal.y = ground + liftHeight;
            if (body.position.y >= ground + liftHeight - 0.4f || elapsed > 3.5f)
            {
                falls.Add((snatched, snatched.transform.position.y, Time.time));
                DropSnatched(Vector3.zero);
                nextSoldier = Time.time + soldierCooldown;
                BeginRest(1f);
                return;
            }
        }
        Vector3 desired = Vector3.ClampMagnitude((goal - body.position) * 2f, haulSpeed);
        SetCreatureVelocity(Vector3.MoveTowards(body.linearVelocity, desired, 25f * dt));
        Face(desired, 0.12f);
        HoldSnatched();
    }

    private void Toss(Vector3 target)
    {
        Vector3 from = snatched.transform.position;
        Vector3 flat = Vector3.ProjectOnPlane(target - from, Vector3.up);
        float time = Mathf.Clamp(flat.magnitude / 9f, 0.6f, 1.4f);
        Vector3 velocity = (target - from - 0.5f * Physics.gravity * time * time) / time;
        DropSnatched(velocity);
        nextSearch = Time.time + bomberCooldown;
        BeginRest(1f);
    }

    private Vector3 EnemyCentre(RollingAsura bomber, out bool found)
    {
        found = false;
        CreatureSpatialQuery.Nearby(gameObject.scene, body.position, 30f, enemies, enemyIndices);
        Creature nearest = null;
        float best = float.PositiveInfinity;
        foreach (Creature c in enemies)
        {
            if (!Enemy(bomber, c)) continue;
            float d = (c.transform.position - body.position).sqrMagnitude;
            if (d < best) { best = d; nearest = c; }
        }
        if (nearest == null) return body.position;
        // Aim at the middle of the knot around the nearest one.
        Vector3 sum = Vector3.zero;
        int count = 0;
        foreach (Creature c in enemies)
            if (Enemy(bomber, c) && (c.transform.position - nearest.transform.position).sqrMagnitude < 36f) { sum += c.transform.position; count++; }
        found = true;
        return sum / count;
    }

    private static bool Enemy(RollingAsura bomber, Creature c) =>
        c != null && c != bomber && c.IsCombatActive && !c.IsCarried && c is not Boomerang &&
        (c.Polarity == CreaturePolarity.Light || c.Polarity == CreaturePolarity.Dark) && c.Polarity != bomber.Polarity;

    private void BeginRest(float seconds)
    {
        if (quarry != null) claimed.Remove(quarry);
        quarry = null;
        deliverTo = null;
        wild = Wild.Rest;
        phaseEnds = Time.time + seconds;
    }

    private void StepRest()
    {
        SetCreatureVelocity(body.linearVelocity * 0.92f);
        if (Time.time >= phaseEnds) wild = Wild.Glide;
    }

    /// <summary>Lets go of whatever it holds with this velocity, giving the creature back its own physics and logic.</summary>
    private void DropSnatched(Vector3 velocity)
    {
        if (snatched == null) { ForgetSnatched(); return; }
        HoldSnatched();
        foreach (var pair in snatchedColliders) if (pair.collider != null) pair.collider.enabled = pair.enabled;
        if (snatchedBody != null)
        {
            snatchedBody.isKinematic = snatchedKinematic;
            if (!snatchedBody.isKinematic) snatchedBody.linearVelocity = velocity;
        }
        if (snatched.TryGetComponent<AsuraMotor>(out var motor)) motor.AcceptPush(2f);
        snatched.SetSimulationEnabled(snatchedSimulation);
        ForgetSnatched();
    }

    private void ForgetSnatched()
    {
        if (snatched != null) claimed.Remove(snatched);
        snatched = null;
        snatchedBody = null;
        snatchedColliders.Clear();
    }

    /// <summary>Returns a gliding body from any wild phase. Safe to call repeatedly.</summary>
    private void EndWild()
    {
        if (quarry != null) claimed.Remove(quarry);
        quarry = null;
        deliverTo = null;
        if (snatched == null) wild = Wild.Glide;
    }

    /// <summary>A dropped soldier is hurt by how far it fell once it lands.</summary>
    private void StepFalls()
    {
        for (int i = falls.Count - 1; i >= 0; i--)
        {
            var (creature, fromY, at) = falls[i];
            if (creature == null || creature.IsDead || Time.time - at > 6f) { falls.RemoveAt(i); continue; }
            if (Time.time - at < 0.3f || !creature.TryGetComponent<Rigidbody>(out var rb) || rb.isKinematic || rb.linearVelocity.y < -0.5f) continue;
            float fallen = fromY - creature.transform.position.y;
            if (fallen > 2f) creature.ApplyDamage((fallen - 2f) * fallDamagePerMeter, this);
            falls.RemoveAt(i);
        }
    }

    private bool FindQuarry(out Creature found)
    {
        found = null;
        CreatureSpatialQuery.Nearby(gameObject.scene, body.position, searchRange, nearby, indices);
        float best = float.PositiveInfinity;
        // Bombers first, the lit ones most of all.
        foreach (Creature c in nearby)
        {
            if (c is not RollingAsura bomber || bomber.Spent || bomber.Detonated || !Snatchable(c)) continue;
            EnemyCentre(bomber, out bool hasEnemies); // no one to throw it at: leave it be
            if (!hasEnemies) continue;
            float d = (c.transform.position - body.position).sqrMagnitude * (bomber.Armed ? 0.25f : 1f);
            if (d < best) { best = d; found = c; }
        }
        if (found != null || Time.time < nextSoldier) return found != null;
        foreach (Creature c in nearby)
        {
            // Only foot soldiers: other side-aligned wildlife and the held weapons are left alone.
            if (c is RollingAsura || !c.TryGetComponent<AsuraMotor>(out _) || !Snatchable(c) ||
                c.Polarity != CreaturePolarity.Light && c.Polarity != CreaturePolarity.Dark || !c.IsCombatActive) continue;
            if (!CreatureBounds.TryMeasure(c.transform, out var bounds) || Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z) > maxPreySize) continue;
            float d = (c.transform.position - body.position).sqrMagnitude;
            if (d < best) { best = d; found = c; }
        }
        return found != null;
    }

    private bool Snatchable(Creature c, bool mine = false) =>
        c != null && c != this && c.isActiveAndEnabled && !c.IsDead && !c.IsCarried && !c.IsBubbleCaptured &&
        !c.IsConsumptionPending && c.CanBeCarried && c.IsInPhysicalWorld && c.SimulationEnabled &&
        !CreatureThrower.IsFlying(c) && (mine || !claimed.Contains(c)) && (mine || c != given || Time.time >= givenUntil) &&
        !(c.TryGetComponent<WebCapture>(out var web) && web.IsCaptured) && c.TryGetComponent<Rigidbody>(out _);

    private void ProbeGround()
    {
        int count = gameObject.scene.GetPhysicsScene().Raycast(body.position + Vector3.up * 0.2f, Vector3.down, groundHits, 40f, ~0, QueryTriggerInteraction.Ignore);
        hasGround = false;
        float nearest = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            var hit = groundHits[i];
            if (hit.collider.transform.IsChildOf(transform) || hit.rigidbody != null && !hit.rigidbody.isKinematic || hit.distance >= nearest) continue;
            nearest = hit.distance;
            groundY = hit.point.y;
            hasGround = true;
        }
    }

    private PlayerCreatureCarrier FindHand()
    {
        if (playerHand != null || Time.time < nextPlayerLookup) return playerHand;
        nextPlayerLookup = Time.time + 2f;
        return playerHand = FindFirstObjectByType<PlayerCreatureCarrier>();
    }

    private bool PlayerClose()
    {
        var hand = FindHand();
        if (hand == null) return false;
        Vector3 eye = hand.CarryCamera != null ? hand.CarryCamera.transform.position : hand.transform.position;
        return (eye - body.position).sqrMagnitude < settleNearPlayer * settleNearPlayer;
    }

    private void Face(Vector3 direction, float rate)
    {
        Vector3 flat = Vector3.ProjectOnPlane(direction, Vector3.up);
        if (flat.sqrMagnitude < 0.09f) return;
        FaceCreature(Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat.normalized), rate));
    }
}
