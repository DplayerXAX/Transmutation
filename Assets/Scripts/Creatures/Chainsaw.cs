using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Sawjaw: the held chainsaw as a segmented Asura-land worm with a serrated jaw (see SawjawREADME.md). Class name kept
/// for existing prefabs, input routing and the player's drive mode. Free, it sides with Light or Dark, charges the
/// nearest opposite-side linkage, saws through whatever stands in its path and gnaws the node down. Held, it is the
/// drive-and-saw weapon.
/// </summary>
[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public sealed class Chainsaw : Creature
{
    [field: SerializeField, Min(0.1f)] public float TopSpeed { get; private set; } = 32f;
    [field: SerializeField, Min(0.1f)] public float Acceleration { get; private set; } = 8f;
    [field: SerializeField, Min(0.1f)] public float SideAcceleration { get; private set; } = 34.2f;
    [field: SerializeField, Min(0f)] public float TurnRate { get; private set; } = 65f;
    [field: SerializeField, Range(0f, 80f)] public float MaximumSlope { get; private set; } = 65f;
    [SerializeField] private Transform bladeTip;
    [Tooltip("Radius around the planted blade that can hit a creature during a drive.")]
    [SerializeField, Min(0.05f)] private float damageRadius = 1f;

    [Header("Wild")]
    [Tooltip("How far it notices an opposite-side linkage to feed on.")]
    [SerializeField, Min(1f)] private float linkageRange = 60f;
    [Tooltip("With no linkage to eat, it lunges at opposite-side creatures this close.")]
    [SerializeField, Min(0f)] private float threatRange = 7f;
    [Tooltip("The tell: it stops and revs its jaw this long before a charge.")]
    [SerializeField, Min(0.05f)] private float revSeconds = 0.6f;
    [SerializeField, Min(1f)] private float wildTopSpeed = 16f;
    [SerializeField, Min(0f)] private float wildTurnRate = 90f;
    [SerializeField, Min(0.5f)] private float chargeSeconds = 6f;
    [Tooltip("Damage per second it gnaws into a linkage.")]
    [SerializeField, Min(0f)] private float gnawDamage = 45f;
    [SerializeField, Min(0f)] private float recoverSeconds = 1.5f;
    [SerializeField, Min(0f)] private float crawlSpeed = 2f;
    [SerializeField, Min(0f)] private float wanderRadius = 6f;

    [Header("Held by an enemy")]
    [SerializeField, Min(0.1f)] private float biteInterval = 1.5f;
    [SerializeField, Min(0f)] private float biteDamage = 6f;
    [SerializeField, Min(1)] private int bitesBeforeEscape = 3;

    private SmoothFirstPersonController driver;
    private Rigidbody body;
    private Vector3 heading, plantedOffset, lastStart, lastTip, lastCenter;
    private Quaternion plantedRotation;
    private bool hasPose, planted, hasSweep;
    private readonly HashSet<int> contacts = new HashSet<int>();
    private readonly HashSet<int> sampleContacts = new HashSet<int>();
    private Collider[] overlaps = new Collider[16];
    private RaycastHit[] obstacles = new RaycastHit[16];

    private enum Wild { Crawl, Rev, Charge, Gnaw, Recover }
    private Wild wild;
    private Creature quarry; // the linkage or creature it charges, or null for a poke charge
    private Vector3 home, wanderPoint, chargeHeading;
    private float phaseEnds, nextSearch, nextWander, nextGnaw, wildSpeed, biteTimer, chainPhase;
    private int bites;
    private readonly HashSet<int> wildContacts = new HashSet<int>();
    private readonly HashSet<int> wildSampleContacts = new HashSet<int>();
    private readonly List<Creature> nearby = new List<Creature>();
    private readonly List<int> indices = new List<int>();
    private Transform[] teeth;
    private float[] toothStart;
    private const float ToothSpacing = 0.128f;
    private const float PokeChargeSeconds = 1.5f;
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

    public override bool IgnoreCarrySizeLimit => true;
    public override bool CanUseWhileCarried => !IsDead;
    public override bool CanBeCarried => wild != Wild.Charge;
    public override string CarriedPrompt => "[Hold LMB] Drive chainsaw   [A/D] Steer";
    public override string InteractionPrompt => IsDead ? null : IsCarried ? "Drive chainsaw" : wild == Wild.Crawl ? "Provoke" : null;

    protected override void InitializeCreature()
    {
        // A sawjaw always belongs to one side; the weapon prefab authored it as None.
        if (Polarity == CreaturePolarity.None)
            SetResolvedPolarity(UnityEngine.Random.value < 0.5f ? CreaturePolarity.Light : CreaturePolarity.Dark);
        SetCreatureName("Sawjaw");
        SetFoodAndDiet(FoodTag.Matter, FoodTag.None);
        body = GetComponent<Rigidbody>();
        body.constraints |= RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        SetMovementPhysics(false, true);
        home = wanderPoint = transform.position;
        nextSearch = Time.time + Mathf.Abs(GetInstanceID() % 83) / 83f * 0.5f;
        CollectBody();
    }

    /// <summary>Teeth for the running-chain animation, and the eyes lit in its side's colour (HeldWeaponSetup body).</summary>
    private void CollectBody()
    {
        var toothList = new List<Transform>();
        var block = new MaterialPropertyBlock();
        Color eye = AsuraBloodPalette.For(Polarity);
        foreach (Transform child in transform)
        {
            if (child.name.StartsWith("Tooth")) toothList.Add(child);
            if (!child.name.StartsWith("Eye") || !child.TryGetComponent<Renderer>(out var renderer)) continue;
            block.SetColor(BaseColor, eye * 0.6f);
            block.SetColor(EmissionColor, eye * 1.5f);
            renderer.SetPropertyBlock(block);
        }
        teeth = toothList.ToArray();
        toothStart = new float[teeth.Length];
        for (int i = 0; i < teeth.Length; i++) toothStart[i] = teeth[i].localPosition.z;
    }

    protected override void OnCarryStarted()
    {
        EndWild();
        biteTimer = 0f;
        bites = 0;
    }

    protected override void OnDeath() => EndWild();

    protected override void TickCreature(float deltaTime)
    {
        if (IsCarried) BiteHostileHolder(deltaTime);
    }

    private void LateUpdate()
    {
        if (teeth == null || teeth.Length == 0) return;
        // The jaw's teeth run like a saw chain: fast while it drives, charges, revs or gnaws; a slow creep at rest.
        bool running = driver != null || wild == Wild.Rev || wild == Wild.Charge || wild == Wild.Gnaw;
        bool struggling = IsCarried && (bites > 0 || biteTimer > biteInterval * 0.6f);
        float rate = IsDead ? 0f : running || struggling ? 6f : 0.15f;
        chainPhase = (chainPhase + rate * Time.deltaTime) % ToothSpacing;
        float span = ToothSpacing * Mathf.Max(1, teeth.Length / 2);
        for (int i = 0; i < teeth.Length; i++)
        {
            if (teeth[i] == null) continue;
            Vector3 position = teeth[i].localPosition;
            bool upper = teeth[i].localPosition.y > 0f;
            float start = 0.32f; // first tooth on the jaw (HeldWeaponSetup)
            float offset = Mathf.Repeat(toothStart[i] - start + (upper ? chainPhase : -chainPhase), span);
            position.z = start + offset;
            teeth[i].localPosition = position;
        }
    }

    private void FixedUpdate() => StepWild();

    internal bool CanDrive(SmoothFirstPersonController player) =>
        isActiveAndEnabled && SimulationEnabled && !IsDead && IsCarried && Carrier.PlayerController == player;

    internal void PressTrigger()
    {
        var player = Carrier != null ? Carrier.PlayerController : null;
        if (player == null || !CanDrive(player) || !player.EngageChainsaw(this)) return;
        driver = player;
    }

    internal void ReleaseTrigger()
    {
        if (driver != null) CancelRide();
    }

    private void ClearSweep()
    {
        planted = false;
        hasSweep = false;
        contacts.Clear();
    }

    internal void CancelRide()
    {
        if (driver != null) driver.EndChainsaw(this);
        driver = null;
        hasPose = false;
        ClearSweep();
    }

    protected override void OnDisable()
    {
        CancelRide();
        base.OnDisable();
    }

    internal void UpdateRidePose(Vector3 center, Vector3 forward, RaycastHit ground, bool supported, float speed)
    {
        heading = forward;
        hasPose = true;
        if (!supported)
        {
            ClearSweep();
            ApplyRidePose();
            return;
        }

        planted = true;
        Vector3 along = Vector3.ProjectOnPlane(forward, ground.normal).normalized;
        Vector3 right = Vector3.Cross(ground.normal, along);
        Vector3 foot = center - ground.normal * Vector3.Dot(center - ground.point, ground.normal);
        Vector3 tip = foot + along * 1.4f + right * 0.34f + ground.normal * 0.06f;
        plantedRotation = Quaternion.LookRotation(along - ground.normal * 0.9f, ground.normal);
        Vector3 position = tip - plantedRotation * bladeTip.localPosition;
        plantedOffset = position - center;
        ApplyRidePose();
        Vector3 start = position + plantedRotation * (Vector3.forward * 0.22f);
        float travel = hasSweep ? Mathf.Max(Vector3.Distance(lastStart, start), Vector3.Distance(lastTip, tip)) : 0f;
        int steps = Mathf.Max(1, Mathf.CeilToInt(travel / (damageRadius * 0.5f)));
        for (int i = 1; i <= steps; i++)
        {
            float t = (float)i / steps;
            SampleBlade(hasSweep ? Vector3.Lerp(lastCenter, center, t) : center,
                hasSweep ? Vector3.Lerp(lastStart, start, t) : start,
                hasSweep ? Vector3.Lerp(lastTip, tip, t) : tip, speed);
        }
        lastCenter = center;
        lastStart = start;
        lastTip = tip;
        hasSweep = true;
    }

    internal bool ApplyRidePose()
    {
        if (!hasPose || driver == null || !IsCarried) return false;
        Vector3 offset = planted ? plantedOffset : heading * 0.55f +
            Vector3.Cross(Vector3.up, heading) * 0.34f + Vector3.up * 0.12f;
        Quaternion rotation = planted ? plantedRotation : Quaternion.LookRotation(heading + Vector3.up * 0.12f);
        Vector3 position = driver.transform.position + offset;
        transform.SetPositionAndRotation(position, rotation);
        body.position = position;
        body.rotation = rotation;
        return true;
    }

    private void SampleBlade(Vector3 center, Vector3 start, Vector3 tip, float speed)
    {
        int count;
        while ((count = ReflectionPhysics.OverlapCapsuleNonAlloc(start, tip, damageRadius, overlaps, ~0,
                   QueryTriggerInteraction.Ignore)) == overlaps.Length)
            Array.Resize(ref overlaps, overlaps.Length * 2);

        sampleContacts.Clear();
        for (int i = 0; i < count; i++)
        {
            Collider collider = overlaps[i];
            ICombatTarget target = CombatTarget.Owner(collider);
            if (!CombatTarget.Exists(target) || target.TargetComponent == this ||
                target.TargetComponent.transform.IsChildOf(driver.transform)) continue;
            int id = target.TargetComponent.GetInstanceID();
            sampleContacts.Add(id);
            if (contacts.Contains(id) || speed <= 0f) continue;
            Vector3 point = collider.ClosestPoint(start);
            if (Covered(center, point, target)) continue;
            contacts.Add(id);
            target.ApplyDamage(70f * Mathf.Clamp01(speed / TopSpeed), this);
        }
        contacts.IntersectWith(sampleContacts);
    }

    private bool Covered(Vector3 from, Vector3 point, ICombatTarget target)
    {
        Vector3 ray = point - from;
        if (ray.sqrMagnitude < 0.000001f) return false;
        int count;
        while ((count = ReflectionPhysics.RaycastNonAlloc(from, ray.normalized, obstacles, ray.magnitude,
                   ~0, QueryTriggerInteraction.Ignore)) == obstacles.Length)
            Array.Resize(ref obstacles, obstacles.Length * 2);
        for (int i = 0; i < count; i++)
        {
            Collider hit = obstacles[i].collider;
            if (hit.transform.IsChildOf(transform) || hit.transform.IsChildOf(driver.transform) ||
                CombatTarget.Owner(hit) == target) continue;
            return true;
        }
        return false;
    }

    // ---------------- Held by an enemy ----------------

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
        CancelRide();
        ReleaseFromCarrier();
        nextSearch = Time.time + 1f;
    }

    // ---------------- Wild ----------------

    public override void ReceiveInteraction(CreatureInteraction interaction)
    {
        // A free sawjaw answers a poke with a short charge where the player looks (INPUT-02).
        if (IsCarried || IsDead || wild != Wild.Crawl || !WildFree) return;
        Vector3 direction = Vector3.ProjectOnPlane(interaction.Direction, Vector3.up);
        if (direction.sqrMagnitude < 0.01f) return;
        quarry = null;
        chargeHeading = direction.normalized;
        BeginRev(0.25f);
    }

    private bool WildFree => !IsCarried && !IsDead && SimulationEnabled && !IsBubbleCaptured && body != null && !body.isKinematic &&
        !CreatureThrower.IsFlying(this) && !(TryGetComponent<WebCapture>(out var web) && web.IsCaptured);

    private void EndWild()
    {
        wild = Wild.Crawl;
        quarry = null;
        wildSpeed = 0f;
        wildContacts.Clear();
    }

    private void StepWild()
    {
        if (body == null) return;
        if (!WildFree)
        {
            if (wild != Wild.Crawl && wild != Wild.Recover) EndWild();
            return;
        }
        switch (wild)
        {
            case Wild.Crawl: StepCrawl(); break;
            case Wild.Rev:
                SetCreatureHorizontalVelocity(Vector3.zero);
                if (quarry != null) chargeHeading = Flat(quarry.transform.position - body.position, chargeHeading);
                Face(chargeHeading, 0.25f);
                if (Time.time < phaseEnds) break;
                wild = Wild.Charge;
                wildSpeed = 0f;
                wildContacts.Clear();
                phaseEnds = Time.time + (quarry != null ? chargeSeconds : PokeChargeSeconds);
                break;
            case Wild.Charge: StepCharge(); break;
            case Wild.Gnaw: StepGnaw(); break;
            case Wild.Recover:
                SetCreatureHorizontalVelocity(Vector3.zero);
                if (Time.time < phaseEnds) break;
                EndWild();
                home = wanderPoint = body.position;
                break;
        }
    }

    private void StepCrawl()
    {
        if (Time.time >= nextSearch)
        {
            nextSearch = Time.time + 0.5f;
            if (FindQuarry(out Creature found))
            {
                quarry = found;
                chargeHeading = Flat(found.transform.position - body.position, transform.forward);
                BeginRev(revSeconds);
                return;
            }
        }
        if (Time.time >= nextWander)
        {
            nextWander = Time.time + UnityEngine.Random.Range(3f, 6f);
            Vector2 offset = UnityEngine.Random.insideUnitCircle * wanderRadius;
            wanderPoint = home + new Vector3(offset.x, 0f, offset.y);
        }
        Vector3 toward = Vector3.ProjectOnPlane(wanderPoint - body.position, Vector3.up);
        if (toward.sqrMagnitude < 0.36f) { SetCreatureHorizontalVelocity(Vector3.zero); return; }
        Face(toward, 0.06f);
        SetCreatureHorizontalVelocity(transform.forward * crawlSpeed);
    }

    private void BeginRev(float seconds)
    {
        wild = Wild.Rev;
        phaseEnds = Time.time + seconds;
    }

    private void StepCharge()
    {
        if (quarry != null)
        {
            if (!quarry.IsCombatActive) { BeginRecover(); return; }
            Vector3 desired = Flat(quarry.transform.position - body.position, chargeHeading);
            chargeHeading = Vector3.RotateTowards(chargeHeading, desired, wildTurnRate * Mathf.Deg2Rad * Time.fixedDeltaTime, 0f);
            if (quarry is AsuraLinkage && JawReaches(quarry))
            {
                wild = Wild.Gnaw;
                nextGnaw = Time.time;
                return;
            }
        }
        float before = Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up).magnitude;
        wildSpeed = Mathf.MoveTowards(Mathf.Min(wildSpeed, before + 2f), wildTopSpeed, Acceleration * 1.5f * Time.fixedDeltaTime);
        Face(chargeHeading, 0.35f);
        SetCreatureHorizontalVelocity(chargeHeading * wildSpeed);
        SawPath();
        // A wall stops it: speed it asked for but did not get.
        bool blocked = wildSpeed > 4f && before < wildSpeed * 0.25f && Time.time > phaseEnds - (quarry != null ? chargeSeconds : PokeChargeSeconds) + 0.5f;
        if (Time.time >= phaseEnds || blocked) BeginRecover();
    }

    private void StepGnaw()
    {
        SetCreatureHorizontalVelocity(Vector3.zero);
        if (quarry == null || !quarry.IsCombatActive) { BeginRecover(); return; }
        Face(quarry.transform.position - body.position, 0.2f);
        if (!JawReaches(quarry, 1.5f)) { wild = Wild.Charge; phaseEnds = Time.time + chargeSeconds; return; }
        if (Time.time < nextGnaw) return;
        nextGnaw = Time.time + 0.2f;
        quarry.ApplyDamage(gnawDamage * 0.2f, this);
    }

    private void BeginRecover()
    {
        wild = Wild.Recover;
        quarry = null;
        wildSpeed = 0f;
        phaseEnds = Time.time + recoverSeconds;
    }

    /// <summary>Opposite-side, non-permanent linkages first (its food); otherwise an opposite-side creature too close.</summary>
    private bool FindQuarry(out Creature found)
    {
        found = null;
        CreatureSpatialQuery.Nearby(gameObject.scene, body.position, linkageRange, nearby, indices);
        float best = float.PositiveInfinity;
        foreach (Creature c in nearby)
        {
            if (c is not AsuraLinkage linkage || linkage.Permanent || !OpposingSide(c)) continue;
            float distance = (c.transform.position - body.position).sqrMagnitude;
            if (distance < best) { best = distance; found = c; }
        }
        if (found != null) return true;
        best = threatRange * threatRange;
        foreach (Creature c in nearby)
        {
            if (c is AsuraLinkage || c.IsCarried || c.Invulnerable || !OpposingSide(c)) continue;
            float distance = (c.transform.position - body.position).sqrMagnitude;
            if (distance < best) { best = distance; found = c; }
        }
        return found != null;
    }

    private bool OpposingSide(Creature c) => c != this && c.IsCombatActive &&
        (c.Polarity == CreaturePolarity.Light || c.Polarity == CreaturePolarity.Dark) && c.Polarity != Polarity;

    private bool JawReaches(Creature target, float slack = 0.8f)
    {
        Vector3 tip = bladeTip != null ? bladeTip.position : body.position + transform.forward * 1.4f;
        foreach (var collider in target.GetComponentsInChildren<Collider>())
            if (collider.enabled && !collider.isTrigger && (collider.ClosestPoint(tip) - tip).sqrMagnitude <= slack * slack) return true;
        return false;
    }

    /// <summary>The held saw's damage rule on a free charge: each creature on the jaw is cut once per contact, by speed.</summary>
    private void SawPath()
    {
        Vector3 start = body.position + transform.forward * 0.3f;
        Vector3 tip = bladeTip != null ? bladeTip.position : body.position + transform.forward * 1.4f;
        int count;
        while ((count = ReflectionPhysics.OverlapCapsuleNonAlloc(start, tip, damageRadius * 0.7f, overlaps, ~0,
                   QueryTriggerInteraction.Ignore)) == overlaps.Length)
            Array.Resize(ref overlaps, overlaps.Length * 2);
        wildSampleContacts.Clear();
        for (int i = 0; i < count; i++)
        {
            ICombatTarget target = CombatTarget.Owner(overlaps[i]);
            if (!CombatTarget.Exists(target) || target.TargetComponent == this) continue;
            int id = target.TargetComponent.GetInstanceID();
            wildSampleContacts.Add(id);
            if (!wildContacts.Add(id) || wildSpeed <= 0.5f) continue;
            target.ApplyDamage(70f * Mathf.Clamp01(wildSpeed / TopSpeed), this);
        }
        wildContacts.IntersectWith(wildSampleContacts);
    }

    private static Vector3 Flat(Vector3 direction, Vector3 fallback)
    {
        direction = Vector3.ProjectOnPlane(direction, Vector3.up);
        return direction.sqrMagnitude > 0.0001f ? direction.normalized : fallback;
    }

    private void Face(Vector3 direction, float blend)
    {
        direction = Vector3.ProjectOnPlane(direction, Vector3.up);
        if (direction.sqrMagnitude < 0.0001f) return;
        FaceCreature(Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction.normalized, Vector3.up), blend));
    }
}
