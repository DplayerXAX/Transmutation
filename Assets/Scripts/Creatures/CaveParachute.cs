using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Cave Parachute: a pale, see-through jelly with two orange eyes on top of a narrow mantle and long ragged arms and
/// filaments trailing below. It floats in loose schools (boids): slow horizontally, quicker vertically, rising in
/// soft pulses of its bell and sinking slowly between them while it keeps a hover height above the floor.
/// LMB on it (free): it startles and shoots a short way along the way it is already drifting.
/// LMB while carried: it dashes the player along the way the player is moving (not where they look), keeping their
/// height: it never pushes them down, rides up slopes it meets, slides down under sloping roofs and stops at walls.
/// A player standing still dashes just as far the way they face. It dashes on the ground or in the air, but only once
/// per landing: after a dash, the holder must touch the ground before it can dash in the air again.
/// Body, arms and glow are built in code; see CaveParachuteREADME.md.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public sealed class CaveParachute : Creature
{
    [Header("Drift (boids)")]
    [SerializeField] private float neighbourRadius = 6f;
    [SerializeField] private float separationRadius = 1.5f;
    [SerializeField] private float separationWeight = 1.4f;
    [SerializeField] private float alignmentWeight = 0.5f;
    [SerializeField] private float cohesionWeight = 0.35f;
    [SerializeField] private float wanderWeight = 0.7f;
    [Tooltip("Top horizontal drift speed (m/s). Kept slow: it mostly hangs and bobs.")]
    [SerializeField] private float maxHorizontalSpeed = 0.35f;
    [SerializeField] private float horizontalAcceleration = 0.25f;
    [Tooltip("Top vertical speed (m/s): pulses lift it much faster than it drifts sideways.")]
    [SerializeField] private float maxVerticalSpeed = 1.5f;
    [Tooltip("Height band above the floor it likes to hover in (it wanders inside it).")]
    [SerializeField] private Vector2 hoverHeight = new Vector2(1.6f, 4.5f);
    [SerializeField] private Vector2 pulseInterval = new Vector2(1.6f, 2.8f);
    [Tooltip("Upward speed one bell pulse adds.")]
    [SerializeField] private float pulseKick = 1f;
    [Tooltip("Slow sinking speed between pulses.")]
    [SerializeField] private float sinkSpeed = 0.25f;
    [SerializeField] private float obstacleLook = 1.6f;
    [Tooltip("Ledge-shy: ground further below than the hover band's top plus this counts as a drop. A free jelly turns back " +
             "from a drop ahead, and one already over a drop holds its height and drifts back to where it last had ground " +
             "(within Ledge Return Radius). Keeps freed or dropped jellies over the ledge they were on. 0 = off.")]
    [SerializeField, Min(0f)] private float ledgeDrop = 4f;
    [SerializeField, Min(0f)] private float ledgeReturnRadius = 8f;
    [Tooltip("Home leash: a free jelly further than this (m, level) from where it started drifts back. 0 = none. " +
             "Dropped for good once the player has carried it, so a jelly the player moved stays where they left it. " +
             "Used for placed jellies a level relies on (the Tutorial Hollow's nook, floor and route jellies).")]
    [SerializeField, Min(0f)] private float homeRadius;

    [Header("Startle dash (LMB, not carried)")]
    [SerializeField] private float selfDashSpeed = 4.5f;
    [SerializeField] private float selfDashSeconds = 0.8f;

    [Header("Player dash (LMB, carried)")]
    [Tooltip("Speed added along the dash direction at the start of the dash (m/s); it eases out.")]
    [SerializeField] private float dashBoost = 11f;
    [SerializeField] private float dashSeconds = 0.42f;
    [Tooltip("Horizontal speed below which the player counts as standing still: the dash then goes where they look.")]
    [SerializeField] private float movingThreshold = 1f;
    [Tooltip("After the dash, the walking speed limit stays lifted this long so the momentum bleeds off.")]
    [SerializeField] private float carryOnSeconds = 0.25f;
    [SerializeField] private float dashCooldown = 0.6f;

    [Header("Worn")]
    [Tooltip("While worn on the body (not held), the player falls this much as fast. Several worn count once.")]
    [Range(0.05f, 1f)] [SerializeField] private float wornFallSpeed = 0.5f;
    [Tooltip("While worn, the player never falls faster than this (m/s). Normal falls have no top speed.")]
    [Min(0.5f)] [SerializeField] private float wornMaxFallSpeed = 6f;
    [Tooltip("Worn and holding a fall, the whole jelly grows this many times around its own spot (it does not move), so " +
             "the open bell's rim just shows at the top of the view looking ahead. 1 = no growth.")]
    [Min(1f)] [SerializeField] private float wornCanopyGrowth = 5.4f;

    [Header("Look")]
    [SerializeField] private float size = 1f;
    [SerializeField] private int armCount = 7;
    [SerializeField] private int filamentCount = 12;

    static readonly List<CaveParachute> School = new List<CaveParachute>();
    static readonly Color BodyColor = new Color(0.42f, 0.6f, 0.85f);
    static readonly Color EyeColor = new Color(1f, 0.5f, 0.38f);
    // For baking the prefab's Model (Editor/CaveParachuteSetup).
    public float BodySize => size;
    public int ArmCount => armCount;
    public int FilamentCount => filamentCount;
    public static Color BodyTint => BodyColor;
    public static Color EyeTint => EyeColor;

    private Rigidbody body;
    private Vector3 lastGround;
    private Vector3 home;
    private bool hasHome;

    /// <summary>The player took it: the home leash no longer applies.</summary>
    protected override void OnCarryStarted() { base.OnCarryStarted(); homeRadius = 0f; }
    private float lastGroundFloorY;
    private bool hasGround;
    private float seed, pulseTimer, pulse, readyAt, lastSelfDash = -10f, yaw;
    private Vector3 lastWind, selfDashDir;
    private float selfDashStart = -10f;
    private readonly RaycastHit[] rayHits = new RaycastHit[12];

    // Ground check: one dash per landing. Standing on the ground the dash is always ready (cooldown only); in the air
    // only if the holder has touched the ground since the last dash.
    private bool airDashReady = true;
    // Whoever dashed last: their landing gives the dash back even if the jelly was put away or dropped meanwhile.
    private SmoothFirstPersonController lastDasher;

    public bool CanDash => !IsDead && Time.time >= readyAt && (airDashReady || HolderGrounded);
    public bool PlayerDashing => dashController != null;
    /// <summary>True while the player holding it stands on the ground (the controller's own ground check).</summary>
    public bool HolderGrounded => IsCarried && Carrier.PlayerController != null && Carrier.PlayerController.Grounded;
    /// <summary>False after a dash until the holder lands again.</summary>
    public bool AirDashReady => airDashReady;

    public override bool IgnoreCarrySizeLimit => true;

    /// <summary>
    /// Held by the bell. The long trailing arms do not count: measured with them (2026-12-10) the hold point was the
    /// middle of bell and arms, about 1 m under the bell, and the jelly was held about 2 m out from the hand.
    /// </summary>
    public override bool TryGetHoldBounds(out Bounds bounds)
    {
        bounds = new Bounds(transform.position, Vector3.one * (0.4f * size * Mathf.Abs(transform.lossyScale.y)));
        return true;
    }

    /// <summary>Put away, it floats at a fixed spot above the head (BodyMounts special part "Head"); look up to see it.</summary>
    public override string SpecialMount => "Head";

    /// <summary>0..1: how open the canopy is. It opens while worn and holding the wearer's fall.</summary>
    public float Canopy => canopy;
    /// <summary>How many times its size the whole jelly is drawn: 1, up to wornCanopyGrowth with the canopy open.</summary>
    public float CanopyGrowth => Mathf.Lerp(1f, wornCanopyGrowth, canopy);
    private float canopy, baseScale;
    private Vector3 visualScale = Vector3.one;
    private MeshRenderer strandRenderer;

    /// <summary>
    /// Worn on the Head special part: the active parachute. A second jelly waiting on its slot's usual part does
    /// nothing until the Head is free.
    /// </summary>
    public bool OnHead => IsWorn && WornBy.MountNameOf(this) == SpecialMount;

    void UpdateCanopy(float dt)
    {
        var player = OnHead && !IsDead && Carrier != null ? Carrier.PlayerController : null;
        bool holding = player != null && player.Body != null && !player.Grounded && player.Body.linearVelocity.y < -2.5f;
        canopy = Mathf.MoveTowards(canopy, holding ? 1f : 0f, dt * (holding ? 5f : 2.5f));
    }

    /// <summary>
    /// Worn on the body it acts as a parachute: the fall speeds up half as fast and tops out at wornMaxFallSpeed.
    /// Held in the hand it does nothing.
    /// </summary>
    public override void AddWornInfluence(ref PlayerInfluence influence)
    {
        if (!OnHead) return; // only the jelly on the Head is the active parachute
        influence.FallSpeed *= wornFallSpeed;
        influence.LimitFall(wornMaxFallSpeed);
    }
    public override bool CanUseWhileCarried => !IsDead;
    public override string InteractionPrompt => IsDead ? null : IsCarried ? (CanDash ? "Dash" : null) : "Startle";
    public override string CarriedPrompt => "[LMB] Parachute dash (the way you move, or look when still)";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSchool() => School.Clear();

    protected override void InitializeCreature()
    {
        SetCreatureName("Cave Parachute");
        SetFoodAndDiet(FoodTag.Meat, FoodTag.None);
        body = GetComponent<Rigidbody>();
        baseScale = transform.lossyScale.y;
        body.isKinematic = false;
        body.useGravity = false;
        body.mass = 0.3f;
        body.linearDamping = 0.4f;
        body.angularDamping = 2f;
        body.constraints = RigidbodyConstraints.FreezeRotation;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        var sphere = GetComponent<SphereCollider>();
        if (sphere == null) sphere = gameObject.AddComponent<SphereCollider>();
        sphere.radius = 0.17f * size;
        sphere.center = Vector3.zero;
        seed = Random.value * 100f;
        pulseTimer = Random.Range(0f, pulseInterval.y);
        yaw = transform.eulerAngles.y;
        if (visual == null) Build();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        if (!School.Contains(this)) School.Add(this);
    }

    protected override void OnDisable()
    {
        FinishPlayerDash(false);
        School.Remove(this);
        base.OnDisable();
    }

    protected override void OnDeath() => FinishPlayerDash(false);

    // ---------------- Interaction ----------------

    public override void ReceiveInteraction(CreatureInteraction interaction)
    {
        if (IsCarried) TryPlayerDash();
        else Startle(interaction.Direction);
    }

    /// <summary>Free: shoots a short way along the way it is drifting (away from the poke if it is still).</summary>
    public bool Startle(Vector3 pokeDirection)
    {
        if (IsDead || IsCarried || IsBubbleCaptured || body == null || body.isKinematic) return false;
        if (Time.time - lastSelfDash < selfDashSeconds * 0.6f) return false;
        Vector3 v = body.linearVelocity - lastWind;
        Vector3 dir = v.sqrMagnitude > 0.0025f ? v.normalized : pokeDirection;
        if (dir.sqrMagnitude < 1e-4f) dir = transform.forward;
        selfDashDir = dir.normalized;
        selfDashStart = lastSelfDash = Time.time;
        pulse = 1f;
        return true;
    }

    // ---------------- Free drifting ----------------

    void FixedUpdate()
    {
        // Landing (after the dash has ended) gives the air dash back.
        if (!airDashReady && !PlayerDashing && (HolderGrounded || (lastDasher != null && lastDasher.Grounded)))
        {
            airDashReady = true;
            lastDasher = null;
        }
        if (body == null || IsDead || IsCarried || IsBubbleCaptured || body.isKinematic || !SimulationEnabled || CreatureThrower.IsFlying(this)) return;
        if (body.useGravity) SetMovementPhysics(false, false);
        float dt = Time.fixedDeltaTime;
        Vector3 v = body.linearVelocity - lastWind;

        float dashT = Time.time - selfDashStart;
        if (dashT < selfDashSeconds)
        {
            float e = 1f - dashT / selfDashSeconds;
            Vector3 want = selfDashDir * selfDashSpeed * e * e * (3f - 2f * e);
            v = Vector3.Lerp(v, want, Mathf.Clamp01(dt * 20f));
            SlideOffSurfaces(ref v, dt);
        }
        else v = Drift(v, dt);

        SetCreatureVelocity(v);
        lastWind = WindOffset;
    }

    Vector3 Drift(Vector3 v, float dt)
    {
        Vector3 pos = body.position;
        Vector3 separation = Vector3.zero, alignment = Vector3.zero, centre = Vector3.zero;
        int neighbours = 0;
        float r2 = neighbourRadius * neighbourRadius, s2 = separationRadius * separationRadius;
        for (int i = 0; i < School.Count; i++)
        {
            var other = School[i];
            if (other == this || other == null || other.IsDead || other.IsCarried || other.body == null) continue;
            Vector3 d = other.body.position - pos;
            float d2 = d.sqrMagnitude;
            if (d2 > r2 || d2 < 1e-6f) continue;
            neighbours++;
            centre += other.body.position;
            alignment += other.body.linearVelocity;
            if (d2 < s2) separation -= d / d2; // stronger the closer
        }

        // Horizontal steering only; height has its own rules below.
        float t = Time.time;
        float angle = (Mathf.PerlinNoise(seed, t * 0.04f) * 2f - 1f) * Mathf.PI * 2f;
        Vector3 steer = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * wanderWeight;
        if (neighbours > 0)
        {
            steer += Flat(separation) * separationWeight;
            steer += Flat(alignment / neighbours).normalized * alignmentWeight;
            steer += Flat(centre / neighbours - pos).normalized * cohesionWeight;
        }
        Vector3 h = Flat(v);
        Vector3 look = h.sqrMagnitude > 0.0004f ? h.normalized : Flat(steer).normalized;
        float floor = Probe(pos, Vector3.down, 15f);
        bool overDrop = LedgeShy(pos, floor, look, ref steer);
        if (homeRadius > 0f)
        {
            if (!hasHome) { home = pos; hasHome = true; }
            Vector3 toHome = Flat(home - pos);
            float over = toHome.magnitude - homeRadius;
            if (over > 0f) steer += toHome.normalized * Mathf.Min(3f, 1f + over); // soft: stronger the further out
        }
        if (look.sqrMagnitude > 0.5f && Physics.SphereCast(pos, 0.2f * size, look, out RaycastHit wall, obstacleLook, ~0, QueryTriggerInteraction.Ignore)
            && !wall.collider.transform.IsChildOf(transform))
            steer += Flat(wall.normal).normalized * 2.5f;
        Vector3 desired = Vector3.ClampMagnitude(steer, 1f) * maxHorizontalSpeed;
        h = Vector3.MoveTowards(h, desired, horizontalAcceleration * dt);
        if (h.magnitude > maxHorizontalSpeed * 1.6f) h = h.normalized * Mathf.MoveTowards(h.magnitude, maxHorizontalSpeed, dt);

        // Height: pulse up when below its wandering target height, sink slowly otherwise.
        float vy = v.y;
        float roof = Probe(pos, Vector3.up, 4f);
        float target = Mathf.Lerp(hoverHeight.x, hoverHeight.y, Mathf.PerlinNoise(seed + 31f, t * 0.03f));
        if (floor < 0.7f * size) pulseTimer = Mathf.Min(pulseTimer, 0.1f);
        pulseTimer -= dt;
        if (pulseTimer <= 0f)
        {
            pulseTimer = Random.Range(pulseInterval.x, pulseInterval.y);
            // Over a drop next to its ledge it keeps the height it had above that ledge.
            bool wantsUp = overDrop ? pos.y - lastGroundFloorY < target : float.IsInfinity(floor) ? vy < -0.15f : floor < target;
            if (wantsUp && roof > 1f * size)
            {
                vy = Mathf.Max(vy, 0f) + pulseKick;
                h += desired.normalized * pulseKick * 0.1f; // a little forward push with each stroke
                pulse = 1f;
            }
        }
        vy = Mathf.MoveTowards(vy, -sinkSpeed, (vy > 0f ? 0.9f : 0.4f) * dt);
        if (roof < 0.6f * size) vy = Mathf.Min(vy, -0.2f);
        vy = Mathf.Clamp(vy, -maxVerticalSpeed, maxVerticalSpeed);
        return new Vector3(h.x, vy, h.z);
    }

    /// <summary>Ledge-shy steering (see ledgeDrop). Returns true when it is over a drop beside remembered ground.</summary>
    bool LedgeShy(Vector3 pos, float floor, Vector3 look, ref Vector3 steer)
    {
        if (ledgeDrop <= 0f) return false;
        float dropBelow = hoverHeight.y + ledgeDrop;
        if (!float.IsInfinity(floor) && floor <= dropBelow)
        {
            lastGround = pos;
            lastGroundFloorY = pos.y - floor;
            hasGround = true;
            // A drop just ahead: turn back before going over it.
            if (look.sqrMagnitude > 0.5f)
            {
                float ahead = Probe(pos + look * 1.2f, Vector3.down, 15f);
                float aheadFloorY = pos.y - ahead;
                if (float.IsInfinity(ahead) || lastGroundFloorY - aheadFloorY > ledgeDrop) steer -= look * 2f;
            }
            return false;
        }
        if (!hasGround) return false;
        Vector3 back = Flat(lastGround - pos);
        if (back.magnitude > ledgeReturnRadius) { hasGround = false; return false; }
        steer += back.normalized * 2f;
        return true;
    }

    float Probe(Vector3 from, Vector3 dir, float range)
    {
        int count = Physics.RaycastNonAlloc(from, dir, rayHits, range, ~0, QueryTriggerInteraction.Ignore);
        float best = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            var hit = rayHits[i];
            if (hit.collider.transform.IsChildOf(transform) || hit.collider.attachedRigidbody != null && hit.collider.attachedRigidbody.GetComponent<CaveParachute>()) continue;
            if (hit.distance < best) best = hit.distance;
        }
        return best;
    }

    void SlideOffSurfaces(ref Vector3 v, float dt)
    {
        float speed = v.magnitude;
        if (speed < 0.01f) return;
        if (body.SweepTest(v / speed, out RaycastHit hit, speed * dt + 0.05f, QueryTriggerInteraction.Ignore))
            Slide(ref v, hit.normal, false);
    }

    /// <summary>
    /// Redirects a dash that runs into a surface. Ramps keep most of the speed and turn it upward (a floor never pushes
    /// it down), sloping roofs turn it downward, and a wall met head on simply blocks it.
    /// </summary>
    static void Slide(ref Vector3 v, Vector3 normal, bool neverDown)
    {
        float into = Vector3.Dot(v, normal);
        if (into >= 0f) return;
        Vector3 slid = v - normal * into;
        float slope = Mathf.InverseLerp(0.08f, 0.45f, Mathf.Abs(normal.y)); // 0 = wall, 1 = ramp or roof
        float keep = Mathf.Lerp(slid.magnitude, v.magnitude * 0.9f, slope);
        if (slid.sqrMagnitude > 1e-6f) slid = slid.normalized * keep;
        if (normal.y > 0f && slid.y < 0f) slid.y = 0f;
        if (neverDown && normal.y >= -0.08f && slid.y < 0f) slid.y = 0f;
        v = slid;
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    // ---------------- Carried: dash the player ----------------

    private SmoothFirstPersonController dashController;
    private Rigidbody dashBody;
    private CapsuleCollider dashCapsule;
    private Vector3 dashDir, dashCarry;
    private float dashExtra, dashStart, dashLength, dashRise;
    private readonly RaycastHit[] sweepHits = new RaycastHit[16];

    /// <summary>
    /// Dashes the holder along the way they are moving (ignoring where they look). Standing still, it dashes them just
    /// as far the way they look (level, not up or down). Height is kept for the whole dash. Works on the ground and in
    /// the air; in the air only once until the holder lands again.
    /// </summary>
    public bool TryPlayerDash()
    {
        if (!IsCarried || !CanDash || PlayerDashing) return false;
        var controller = Carrier.PlayerController;
        if (controller == null) return false;
        Rigidbody rb = controller.Body;
        if (rb == null || rb.isKinematic || controller.Climbing || controller.Restricted || controller.BubbleMovementBlocked) return false;

        Vector3 moving = Flat(controller.LocomotionVelocity);
        bool isMoving = moving.magnitude >= movingThreshold;
        Vector3 dir;
        if (isMoving) dir = moving.normalized;
        else
        {
            Transform view = controller.Orientation != null ? controller.Orientation : controller.transform;
            dir = Flat(view.forward);
            if (dir.sqrMagnitude < 1e-4f && controller.PlayerCamera != null) dir = Flat(controller.PlayerCamera.transform.forward);
            if (dir.sqrMagnitude < 1e-4f) return false;
            dir.Normalize();
        }

        dashDir = dir;
        dashCarry = Flat(rb.linearVelocity);
        dashExtra = dashBoost;
        dashLength = dashSeconds;
        dashRise = Mathf.Max(0f, rb.linearVelocity.y);
        dashStart = Time.time;
        readyAt = Time.time + dashCooldown;
        airDashReady = false;
        lastDasher = controller;
        pulse = 1f;

        if (!controller.TryClaimExternalMotion(DashStep))
        {
            // Something else (water, a fish shoal) drives the body: give a plain push instead.
            Vector3 push = dashCarry + dashDir * dashExtra * 0.6f;
            push.y = dashRise;
            controller.Fling(push, dashLength + carryOnSeconds);
            return true;
        }
        dashController = controller;
        dashBody = rb;
        dashCapsule = rb.GetComponentInChildren<CapsuleCollider>();
        // Lift the walking speed limit and ground drag for the dash and the coast after it.
        controller.Fling(rb.linearVelocity, dashLength + carryOnSeconds);
        return true;
    }

    bool DashStep(Rigidbody rb)
    {
        float t = Time.time - dashStart;
        if (rb != dashBody || t >= dashLength) { FinishPlayerDash(true); return false; }
        float dt = Time.fixedDeltaTime;
        float e = 1f - t / dashLength;
        float boost = dashExtra * e * e * (3f - 2f * e) * Mathf.Clamp01(0.35f + t / 0.06f); // quick swell, eased fade
        Vector3 v = dashCarry + dashDir * boost;
        dashRise = Mathf.Max(0f, dashRise + Physics.gravity.y * 0.4f * dt); // a rise carries on but softens
        v.y = dashRise;

        if (SweepPlayer(rb, v, dt, out Vector3 normal))
        {
            Slide(ref v, normal, true);
            if (v.y > dashRise) dashRise = v.y; // riding up a ramp keeps some lift past its top
            // A wall that stops the dash also stops the speed it carried in.
            Vector3 flat = Flat(v);
            if (Vector3.Dot(Flat(dashCarry), Flat(normal)) < 0f) dashCarry = Vector3.ProjectOnPlane(dashCarry, Flat(normal).normalized);
            dashDir = flat.sqrMagnitude > 1e-4f ? flat.normalized : dashDir;
        }
        if (rb.useGravity) v.y -= Physics.gravity.y * dt; // cancel this step's gravity: height is held
        rb.linearVelocity = v;
        return true;
    }

    bool SweepPlayer(Rigidbody rb, Vector3 v, float dt, out Vector3 normal)
    {
        normal = Vector3.zero;
        float speed = v.magnitude;
        if (speed < 0.01f) return false;
        Vector3 dir = v / speed;
        float distance = speed * dt + 0.08f;
        int count;
        if (dashCapsule != null)
        {
            // Cast a slightly slimmer, slightly raised capsule so the floor it stands on is not a hit.
            Transform ct = dashCapsule.transform;
            Vector3 scale = ct.lossyScale;
            float radius = dashCapsule.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)) * 0.92f;
            float height = Mathf.Max(dashCapsule.height * Mathf.Abs(scale.y), radius * 2f);
            Vector3 axis = dashCapsule.direction == 0 ? ct.right : dashCapsule.direction == 2 ? ct.forward : ct.up;
            Vector3 centre = ct.TransformPoint(dashCapsule.center) + Vector3.up * 0.06f;
            Vector3 half = axis * Mathf.Max(0f, height * 0.5f - radius);
            count = Physics.CapsuleCastNonAlloc(centre + half, centre - half, radius, dir, sweepHits, distance, ~0, QueryTriggerInteraction.Ignore);
        }
        else
        {
            var all = rb.SweepTestAll(dir, distance, QueryTriggerInteraction.Ignore);
            count = Mathf.Min(all.Length, sweepHits.Length);
            for (int i = 0; i < count; i++) sweepHits[i] = all[i];
        }

        float best = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            var hit = sweepHits[i];
            if (hit.collider == null || hit.distance <= 0f) continue; // starting overlaps say nothing about direction
            var other = hit.collider.attachedRigidbody;
            if (other == rb) continue;
            var creature = hit.collider.GetComponentInParent<Creature>();
            if (creature != null && creature.IsCarried) continue; // what the player holds is no obstacle
            if (Vector3.Dot(hit.normal, dir) >= 0f) continue;
            if (hit.distance < best) { best = hit.distance; normal = hit.normal; }
        }
        return best < float.PositiveInfinity;
    }

    void FinishPlayerDash(bool coast)
    {
        var controller = dashController;
        if (controller == null) return;
        dashController = null;
        controller.ReleaseExternalMotion(DashStep);
        if (coast && dashBody != null && !dashBody.isKinematic)
        {
            Vector3 v = dashBody.linearVelocity;
            v.y = Mathf.Max(v.y, 0f);
            controller.Fling(v, carryOnSeconds);
        }
        dashBody = null;
    }

    // ---------------- Look ----------------

    private Transform visual, mantle;
    private Material jellyMaterial, eyeMaterial;
    private Light glow;
    private Mesh strandMesh;
    private Transform strandRoot;
    private Strand[] strands;
    private Vector3[] strandVerts;
    private Color[] strandColors;
    private bool strandsPlaced;
    private const int StrandPoints = 14;
    private const float SkirtY = -0.2f;

    sealed class Strand
    {
        public Vector3 anchor;   // on the bell, visual space (before the pulse squeeze)
        public float length, width, phase, brightness;
        public bool ribbon;
        public Vector3[] pos = new Vector3[StrandPoints], prev = new Vector3[StrandPoints];
    }

    void Build()
    {
        // The prefab's Model (mantle, eyes, still arms; Tools > Creatures > Cave Parachute > Bake Model Into Prefab)
        // is the body. Play animates it; only the swaying arms and the light are made here.
        if (!UseModel(transform.Find(ModelName))) BuildBody();
        visualScale = visual.localScale;

        var lightGo = new GameObject("Glow");
        lightGo.transform.SetParent(visual, false);
        glow = lightGo.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(0.55f, 0.75f, 1f);
        glow.range = 3.5f * size;
        glow.intensity = 0.5f;
        glow.shadows = LightShadows.None;

        BuildStrands();
    }

    public const string ModelName = "Model", StillArmsName = "Arms (still)";

    bool UseModel(Transform model)
    {
        Transform modelMantle = model != null ? model.Find("Mantle") : null;
        var renderer = modelMantle != null ? modelMantle.GetComponent<MeshRenderer>() : null;
        if (renderer == null || renderer.sharedMaterial == null) return false;
        visual = model;
        mantle = modelMantle;
        // Per-creature copies: the pulse, fade and eye glow change them every frame.
        jellyMaterial = new Material(renderer.sharedMaterial) { name = "Cave parachute jelly" };
        renderer.sharedMaterial = jellyMaterial;
        foreach (MeshRenderer part in mantle.GetComponentsInChildren<MeshRenderer>())
        {
            if (!part.name.StartsWith("Eye")) continue;
            if (eyeMaterial == null) eyeMaterial = new Material(part.sharedMaterial) { name = "Cave parachute eye" };
            part.sharedMaterial = eyeMaterial;
        }
        if (eyeMaterial == null) { eyeMaterial = GlowMaterial("Cave parachute eye"); SetGlow(eyeMaterial, EyeColor * 1.6f); }
        Transform still = model.Find(StillArmsName);
        if (still != null) still.gameObject.SetActive(false); // the live arms below replace them
        return true;
    }

    void BuildBody()
    {
        var shader = Shader.Find("Capstone/Cave/Parachute");
        jellyMaterial = new Material(shader != null ? shader : Shader.Find("Universal Render Pipeline/Unlit")) { name = "Cave parachute jelly" };
        jellyMaterial.SetColor("_Color", BodyColor);
        eyeMaterial = GlowMaterial("Cave parachute eye");
        SetGlow(eyeMaterial, EyeColor * 1.6f);
        var pupil = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "Cave parachute pupil" };
        pupil.SetColor("_BaseColor", new Color(0.02f, 0.01f, 0.02f));

        visual = new GameObject("Visual").transform;
        visual.SetParent(transform, false);
        mantle = new GameObject("Mantle").transform;
        mantle.SetParent(visual, false);
        mantle.localPosition = new Vector3(0f, 0.18f * size, 0f);
        mantle.gameObject.AddComponent<MeshFilter>().sharedMesh = MantleMesh(size);
        var mr = mantle.gameObject.AddComponent<MeshRenderer>();
        mr.sharedMaterial = jellyMaterial;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 at = new Vector3(side * 0.048f, -0.035f, 0.045f) * size;
            Part(PrimitiveType.Sphere, mantle, at, Vector3.one * 0.05f * size, eyeMaterial);
            Part(PrimitiveType.Sphere, mantle, at + new Vector3(side * 0.006f, 0.002f, 0.017f) * size, Vector3.one * 0.026f * size, pupil);
        }
    }

    static Material GlowMaterial(string name)
    {
        var shader = Shader.Find("Capstone/Cave/Glow");
        var m = new Material(shader != null ? shader : Shader.Find("Universal Render Pipeline/Unlit")) { name = name };
        if (shader != null) { m.SetFloat("_Core", 0.9f); m.SetFloat("_Rim", 1.4f); }
        return m;
    }

    static void SetGlow(Material m, Color c) { m.SetColor("_Color", c); m.SetColor("_BaseColor", c); }

    static void Part(PrimitiveType type, Transform parent, Vector3 local, Vector3 scale, Material material)
    {
        var go = VisualPrimitive.Create(type);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = local;
        go.transform.localScale = scale;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    /// <summary>A tall, narrow lathed mantle: rounded top, slim waist, flared skirt (origin at the top).</summary>
    public static Mesh MantleMesh(float size)
    {
        Vector2[] profile =
        {
            new(0f, 0.02f), new(0.04f, 0.01f), new(0.07f, -0.02f), new(0.085f, -0.07f), new(0.09f, -0.13f),
            new(0.085f, -0.2f), new(0.09f, -0.27f), new(0.11f, -0.33f), new(0.15f, -0.37f), new(0.17f, -0.38f),
        };
        const int around = 20;
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var colors = new List<Color>();
        var tris = new List<int>();
        for (int p = 0; p < profile.Length; p++)
        {
            float k = p / (profile.Length - 1f);
            for (int a = 0; a <= around; a++)
            {
                float ang = a / (float)around * Mathf.PI * 2f;
                // A slightly uneven skirt so the rim reads as soft tissue.
                float wobble = 1f + 0.12f * k * k * Mathf.Sin(ang * 5f + 1.3f);
                verts.Add(new Vector3(Mathf.Cos(ang) * profile[p].x * wobble, profile[p].y, Mathf.Sin(ang) * profile[p].x * wobble) * size);
                uvs.Add(new Vector2(0.5f, k));
                colors.Add(new Color(1f, 1f, 1f, Mathf.Lerp(0.9f, 0.55f, k)));
            }
        }
        for (int p = 0; p < profile.Length - 1; p++)
            for (int a = 0; a < around; a++)
            {
                int i0 = p * (around + 1) + a, i1 = i0 + 1, i2 = i0 + around + 1, i3 = i2 + 1;
                tris.Add(i0); tris.Add(i2); tris.Add(i1);
                tris.Add(i1); tris.Add(i2); tris.Add(i3);
            }
        var mesh = new Mesh { name = "Cave parachute mantle" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetColors(colors);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    void BuildStrands()
    {
        var rng = new System.Random(GetInstanceID());
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        int total = Mathf.Max(0, armCount) + Mathf.Max(0, filamentCount);
        strands = new Strand[total];
        for (int i = 0; i < total; i++)
        {
            bool ribbon = i < armCount;
            float ang = ribbon ? (i + R(-0.2f, 0.2f)) / Mathf.Max(1, armCount) * Mathf.PI * 2f : R(0f, Mathf.PI * 2f);
            float radius = ribbon ? R(0.04f, 0.09f) : R(0.1f, 0.16f);
            strands[i] = new Strand
            {
                ribbon = ribbon,
                anchor = new Vector3(Mathf.Cos(ang) * radius, SkirtY + (ribbon ? 0.01f : 0f), Mathf.Sin(ang) * radius) * size,
                length = (ribbon ? R(0.8f, 1.5f) : R(1.1f, 2.2f)) * size,
                width = (ribbon ? R(0.035f, 0.065f) : R(0.004f, 0.008f)) * size,
                phase = R(0f, 10f),
                brightness = ribbon ? R(0.8f, 1.05f) : R(1.1f, 1.5f),
            };
        }

        var go = new GameObject("Arms");
        go.transform.SetParent(transform, false);
        strandRoot = go.transform;
        strandMesh = new Mesh { name = "Cave parachute arms" };
        strandMesh.MarkDynamic();
        int vertCount = total * StrandPoints * 2;
        strandVerts = new Vector3[vertCount];
        strandColors = new Color[vertCount];
        var uvs = new Vector2[vertCount];
        var tris = new int[total * (StrandPoints - 1) * 6];
        int ti = 0;
        for (int s = 0; s < total; s++)
            for (int p = 0; p < StrandPoints; p++)
            {
                int v = (s * StrandPoints + p) * 2;
                float k = p / (StrandPoints - 1f);
                uvs[v] = new Vector2(0f, k);
                uvs[v + 1] = new Vector2(1f, k);
                if (p == StrandPoints - 1) continue;
                tris[ti++] = v; tris[ti++] = v + 2; tris[ti++] = v + 1;
                tris[ti++] = v + 1; tris[ti++] = v + 2; tris[ti++] = v + 3;
            }
        strandMesh.vertices = strandVerts;
        strandMesh.uv = uvs;
        strandMesh.colors = strandColors;
        strandMesh.triangles = tris;
        var normals = new Vector3[vertCount];
        for (int i = 0; i < vertCount; i++) normals[i] = Vector3.forward;
        strandMesh.normals = normals;
        go.AddComponent<MeshFilter>().sharedMesh = strandMesh;
        var r = go.AddComponent<MeshRenderer>();
        strandRenderer = r;
        r.sharedMaterial = jellyMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        strandsPlaced = false;
    }

    protected override void TickCreature(float deltaTime)
    {
        if (CanDash && pulse > 0f) pulse = Mathf.MoveTowards(pulse, 0f, deltaTime * 1.6f);
        else if (!CanDash) pulse = Mathf.Max(pulse, 0.5f);
    }

    void LateUpdate()
    {
        if (visual == null) return;
        // Paused far from the player (CreatureSleep): the pose stays as it is, so there is nothing to animate.
        if (!IsCarried && CreatureSimulation.IsDistanceDormant(this)) return;
        float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
        if (IsDead) pulse = Mathf.MoveTowards(pulse, 0f, dt);

        // Always upright; the eyes turn slowly towards where it drifts (or where its holder looks).
        Vector3 heading = IsCarried && Carrier != null && Carrier.PlayerController != null && Carrier.PlayerController.Orientation != null
            ? Carrier.PlayerController.Orientation.forward
            : body != null ? body.linearVelocity : Vector3.zero;
        heading.y = 0f;
        if (heading.sqrMagnitude > 0.0025f)
            yaw = Mathf.MoveTowardsAngle(yaw, Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg, dt * 60f);
        visual.rotation = Quaternion.Euler(0f, yaw, 0f);

        // Bell stroke: the mantle squeezes in and stretches on a pulse, then relaxes.
        UpdateCanopy(dt);
        // Worn and holding a fall it grows around its own spot, so the open bell's rim peeks into the top of the view.
        visual.localScale = visualScale * CanopyGrowth;
        float squeeze = Mathf.Sin(Mathf.Clamp01(pulse) * Mathf.PI * 0.5f);
        // Holding a fall, the canopy strokes in a steady rhythm.
        squeeze = Mathf.Lerp(squeeze, 0.5f + 0.5f * Mathf.Sin(Time.time * 6f), canopy);
        float breathe = 0.03f * Mathf.Sin(Time.time * 1.3f + seed);
        float spread = 1f + 0.9f * canopy;
        mantle.localScale = new Vector3((1f - 0.2f * squeeze + breathe) * spread, (1f + 0.1f * squeeze) * (1f - 0.3f * canopy), (1f - 0.2f * squeeze + breathe) * spread);

        float life = IsDead ? 0.25f : 1f;
        jellyMaterial.SetFloat("_Pulse", squeeze);
        jellyMaterial.SetFloat("_Opacity", 0.6f * life);
        SetGlow(eyeMaterial, EyeColor * (IsDead ? 0.2f : 1.6f + squeeze));
        if (glow != null)
        {
            // An open canopy lights the ground the wearer is gliding down to.
            glow.intensity = IsDead ? 0f : Mathf.Lerp(0.45f + 0.5f * squeeze, 1.5f + 0.4f * squeeze, canopy);
            glow.range = Mathf.Lerp(3.5f * size, 8f, canopy);
        }

        StepStrands(dt, squeeze);
    }

    void StepStrands(float dt, float squeeze)
    {
        if (strands == null) return;
        // Riding over the head the arms would hang across the view (the open canopy grows into the top of it): hidden while worn.
        if (strandRenderer != null) strandRenderer.enabled = !IsWorn;
        Camera cam = Camera.main;
        Vector3 camPos = cam != null ? cam.transform.position : transform.position + Vector3.back * 5f;
        Vector3 squeezeScale = new Vector3(1f - 0.25f * squeeze, 1f + 0.1f * squeeze, 1f - 0.25f * squeeze);
        Matrix4x4 toLocal = strandRoot.worldToLocalMatrix;
        float time = Time.time;
        // Put away, the body is shrunk: arms shrink with it. Over the head they drape back, out of the view.
        float shrink = baseScale > 0f ? Mathf.Clamp(transform.lossyScale.y / baseScale, 0.05f, 1f) : 1f;
        Vector3 drape = Vector3.zero;
        if (IsWorn && Carrier != null && Carrier.PlayerController != null && Carrier.PlayerController.Orientation != null)
            drape = -Carrier.PlayerController.Orientation.forward * (2.5f * (1f - canopy));
        for (int s = 0; s < strands.Length; s++)
        {
            var st = strands[s];
            Vector3 root = visual.TransformPoint(Vector3.Scale(st.anchor, squeezeScale));
            float seg = st.length * shrink / (StrandPoints - 1);
            if (!strandsPlaced || (st.pos[0] - root).sqrMagnitude > 9f)
                for (int p = 0; p < StrandPoints; p++) st.pos[p] = st.prev[p] = root + Vector3.down * seg * p;

            st.pos[0] = st.prev[0] = root;
            for (int p = 1; p < StrandPoints; p++)
            {
                float k = p / (StrandPoints - 1f);
                Vector3 vel = (st.pos[p] - st.prev[p]) * 0.9f; // water drag
                st.prev[p] = st.pos[p];
                // Weak sag plus a slow sideways undulation that grows towards the tip.
                Vector3 sway = new Vector3(Mathf.Sin(time * 0.9f + st.phase + k * 3f), 0f, Mathf.Cos(time * 0.7f + st.phase * 1.3f + k * 2.5f)) * (0.35f * k);
                st.pos[p] += vel + (Vector3.down * 1.6f + sway + drape) * dt * dt;
            }
            for (int iter = 0; iter < 3; iter++)
                for (int p = 1; p < StrandPoints; p++)
                {
                    Vector3 d = st.pos[p] - st.pos[p - 1];
                    float len = d.magnitude;
                    if (len < 1e-5f) continue;
                    Vector3 fix = d * (1f - seg / len);
                    if (p == 1) st.pos[p] -= fix;
                    else { st.pos[p] -= fix * 0.5f; st.pos[p - 1] += fix * 0.5f; }
                }

            for (int p = 0; p < StrandPoints; p++)
            {
                float k = p / (StrandPoints - 1f);
                Vector3 tangent = p < StrandPoints - 1 ? st.pos[p + 1] - st.pos[p] : st.pos[p] - st.pos[p - 1];
                Vector3 side = Vector3.Cross(tangent, camPos - st.pos[p]);
                side = side.sqrMagnitude > 1e-8f ? side.normalized : Vector3.right;
                float w = st.ribbon
                    ? st.width * (1f - 0.55f * k) * (0.8f + 0.35f * Mathf.Sin(k * 9f + st.phase))
                    : st.width * (1f - 0.6f * k);
                w *= shrink;
                int v = (s * StrandPoints + p) * 2;
                strandVerts[v] = toLocal.MultiplyPoint3x4(st.pos[p] - side * w);
                strandVerts[v + 1] = toLocal.MultiplyPoint3x4(st.pos[p] + side * w);
                float a = (1f - Mathf.Pow(k, 1.6f)) * (st.ribbon ? 0.85f : 1f);
                Color c = new Color(st.brightness, st.brightness, st.brightness, a);
                strandColors[v] = strandColors[v + 1] = c;
            }
        }
        strandsPlaced = true;
        strandMesh.vertices = strandVerts;
        strandMesh.colors = strandColors;
        strandMesh.RecalculateBounds();
    }
}
