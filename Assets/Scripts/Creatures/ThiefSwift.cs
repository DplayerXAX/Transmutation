using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A small cave swift that steals. When the player comes onto its platform carrying creatures, it watches for a
/// moment, then darts in and snatches one at random (from the hand or off the body), flies to the far edge of the
/// platform and sits on it. It never eats or harms what it took. The player takes it back by picking it up, by
/// poking the thief (LMB) or by hitting it with a thrown creature. After that it leaves the player alone until they
/// have gone away and come back. See ThiefSwiftREADME.md.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public sealed class ThiefSwift : Creature
{
    public const string ModelName = "Model";
    private enum State { Roost, Watch, Swoop, Haul, Guard, Return, Held }

    [Header("Territory")]
    [Tooltip("The player is noticed within this distance (level) of its roost...")]
    [Min(1f)] [SerializeField] private float noticeRadius = 7.5f;
    [Tooltip("...and within this height of the roost's ground.")]
    [Min(0.5f)] [SerializeField] private float noticeHeight = 3.5f;
    [Tooltip("Seconds it watches the player (head turning, wings twitching) before it strikes.")]
    [Min(0f)] [SerializeField] private float watchSeconds = 2.6f;
    [Tooltip("After a theft ends, it steals again only once the player has been this far away.")]
    [Min(2f)] [SerializeField] private float forgetRadius = 14f;
    [Tooltip("And never sooner than this many seconds after the theft ended.")]
    [Min(0f)] [SerializeField] private float cooldown = 20f;
    [Tooltip("How many times it steals in all (per scene load). 0 = no limit. The tutorial's thief steals once.")]
    [Min(0)] [SerializeField] private int theftLimit;
    [Header("Warning")]
    [Tooltip("Its amber light while it watches the player (pulsing), so the warning reads from across a platform.")]
    [Min(0f)] [SerializeField] private float watchLightIntensity = 3f;

    [Header("Edge (where it sits with its loot)")]
    [Tooltip("How far out from the roost it looks for the platform's edge.")]
    [Min(1f)] [SerializeField] private float edgeSearchRadius = 8f;
    [Tooltip("It sits this far in from the edge, so dropped loot stays on the platform.")]
    [Min(0f)] [SerializeField] private float edgeInset = 2f;
    [Tooltip("Ground that steps more than this up or down from the roost's ground is not the same platform.")]
    [Min(0.1f)] [SerializeField] private float edgeStep = 0.8f;

    [Header("Flight")]
    [Min(0.5f)] [SerializeField] private float flySpeed = 8f;
    [Min(0.5f)] [SerializeField] private float haulSpeed = 5f;
    [Min(0f)] [SerializeField] private float arcHeight = 1.3f;
    [Tooltip("It snatches once this close to the player's chest.")]
    [Min(0.2f)] [SerializeField] private float grabReach = 1.1f;
    [Tooltip("Distance (m) at which the neck and beak start stretching toward the player during the swoop.")]
    [Min(0.5f)] [SerializeField] private float reachStart = 3.5f;
    [Tooltip("How far the head moves out on the stretched neck, in the model's units (the model is baked at 1.3x).")]
    [Min(0f)] [SerializeField] private float neckStretch = 0.3f;
    [Tooltip("Beak length at full reach, as a multiple of its rest length.")]
    [Min(1f)] [SerializeField] private float beakStretch = 4f;
    [Min(1f)] [SerializeField] private float flapRate = 22f;

    private State state = State.Roost;
    private float stateTime, seenFor;
    private Vector3 roost, roostGround;
    private bool haveRoost;
    private ThiefGrip loot;
    private bool visitSpent;
    private int thefts;
    private Light glow;
    private float glowRest;
    private float calmUntil;
    private Vector3 flightFrom, flightTo;
    private float flightT, flightLength;
    private Vector3 guardSpot;

    private Transform model, wingL, wingR, head, beak, throat;
    private Quaternion wingLRest, wingRRest, headRest;
    private Vector3 headPosRest, beakPosRest, beakScaleRest, throatPosRest, throatScaleRest;
    private float reach, snatchFlash;
    private float flap;

    private static PlayerCreatureCarrier carrier;
    private static BodyMounts mounts;
    private static SmoothFirstPersonController player;
    private static Collider playerShape;
    private static float nextPlayerLookup;
    private static readonly List<int> slotPick = new List<int>();
    private static readonly RaycastHit[] groundHits = new RaycastHit[8];

    /// <summary>The creature it is holding, or null.</summary>
    public Creature Loot => loot != null ? loot.Creature : null;
    public bool IsHoldingLoot => Loot != null;
    public bool IsGuarding => state == State.Guard;
    public string StateName => state.ToString();

    public override float MinimumImpactSpeed => 3f;
    public override string InteractionPrompt => IsHoldingLoot ? "Shoo" : null;

    protected override void InitializeCreature()
    {
        SetCreatureName("Thief Swift");
        SetFoodAndDiet(FoodTag.Meat, FoodTag.None);
        SetMovementPhysics(true, false);
        model = transform.Find(ModelName);
        if (model != null)
        {
            wingL = model.Find("Wing L");
            wingR = model.Find("Wing R");
            head = model.Find("Head");
            if (wingL != null) wingLRest = wingL.localRotation;
            if (wingR != null) wingRRest = wingR.localRotation;
            if (head != null) { headRest = head.localRotation; headPosRest = head.localPosition; beak = head.Find("Beak"); }
            if (beak != null) { beakPosRest = beak.localPosition; beakScaleRest = beak.localScale; }
            throat = model.Find("Throat");
            if (throat != null) { throatPosRest = throat.localPosition; throatScaleRest = throat.localScale; }
            glow = model.GetComponentInChildren<Light>();
            if (glow != null) glowRest = glow.intensity;
        }
    }

    protected override void TickCreature(float dt)
    {
        if (!haveRoost) FindRoost();
        if (!FindPlayer()) { Animate(dt, false, Vector3.zero); return; }
        stateTime += dt;
        Vector3 chest = playerShape != null ? playerShape.bounds.center + Vector3.up * 0.2f : player.transform.position + Vector3.up;
        Vector3 toPlayer = chest - transform.position;
        bool inZone = InZone(chest);
        if (visitSpent && Flat(chest - roostGround).magnitude > forgetRadius) visitSpent = false;
        bool flying = false;

        switch (state)
        {
            case State.Roost:
                if (inZone && !visitSpent && Time.time >= calmUntil && (theftLimit <= 0 || thefts < theftLimit) && HasSomethingToSteal()) Enter(State.Watch);
                break;
            case State.Watch:
                Face(toPlayer, dt, 8f);
                if (!inZone || !HasSomethingToSteal()) { Enter(State.Roost); break; }
                // Playtest 3: a theft from out of view was confusing. The warning only counts while the player can see it
                // (near the middle of the view); if they never look, it still strikes after a long wait.
                if (InPlayerView()) seenFor += dt;
                if (seenFor >= watchSeconds || stateTime >= watchSeconds * 4f) { StartFlight(chest); Enter(State.Swoop); }
                break;
            case State.Swoop:
                flying = true;
                flightTo = chest;
                // Close in, it slows and reaches (neck and beak stretch, see Animate), so the theft reads clearly.
                Fly(dt, toPlayer.magnitude < reachStart ? flySpeed * 0.35f : flySpeed);
                if (Vector3.Distance(transform.position, chest) <= grabReach) Snatch();
                else if (stateTime > 4f || !inZone) FlyHome();
                break;
            case State.Haul:
                flying = true;
                Fly(dt, haulSpeed);
                HoldLootBelow();
                if (flightT >= 1f) SitOnLoot();
                break;
            case State.Guard:
                Face(toPlayer, dt, 3f);
                break;
            case State.Return:
                flying = true;
                Fly(dt, flySpeed);
                if (flightT >= 1f) { SetPosition(roost); Enter(State.Roost); }
                break;
            case State.Held:
                if (!IsCarried) FlyHome(); // a throw pauses the simulation, so this is after it lands
                break;
        }
        Animate(dt, flying, toPlayer);
    }

    // ---- Stealing

    private bool HasSomethingToSteal()
    {
        CollectSlots();
        return slotPick.Count > 0;
    }

    /// <summary>Every creature slot (hand and body) with something it can take. Never the tool slot.</summary>
    private static void CollectSlots()
    {
        slotPick.Clear();
        if (mounts != null)
        {
            for (int i = 0; i < mounts.ToolSlot; i++)
                if (Stealable(mounts.SlotCreature(i))) slotPick.Add(i);
        }
        else if (carrier != null && Stealable(carrier.CarriedCreature)) slotPick.Add(-1);
    }

    private static bool Stealable(Creature c) =>
        c != null && !c.IsDead && c.CanBeCaptured && !(c is ThiefSwift) && !(c is TentacleCreature) &&
        (carrier == null || !carrier.CarriesTentacle || carrier.CarriedCreature != c);

    private void Snatch()
    {
        snatchFlash = 1f;
        CollectSlots();
        if (slotPick.Count == 0) { FlyHome(); return; }
        int slot = slotPick[Random.Range(0, slotPick.Count)];
        Creature taken;
        if (slot >= 0) taken = mounts.TakeAway(slot);
        else { taken = carrier.CarriedCreature; carrier.Release(); }
        loot = ThiefGrip.Attach(this, taken);
        if (loot == null) { FlyHome(); return; }
        thefts++;
        loot.SetSolid(false);
        HoldLootBelow();
        guardSpot = EdgeAwayFrom(player.transform.position);
        StartFlight(guardSpot + Vector3.up * (loot.HalfHeight * 2f + 0.25f));
        Enter(State.Haul);
    }

    private void HoldLootBelow()
    {
        if (loot != null && loot.IsHeld) loot.PlaceCentre(transform.position + Vector3.down * (0.1f + loot.HalfHeight));
    }

    private void SitOnLoot()
    {
        if (loot == null || !loot.IsHeld) { FlyHome(); return; }
        loot.PlaceCentre(guardSpot + Vector3.up * loot.HalfHeight);
        loot.SetSolid(true);
        SetPosition(guardSpot + Vector3.up * (loot.HalfHeight * 2f));
        Enter(State.Guard);
    }

    /// <summary>Lets go of the loot where it is (it falls if it falls by nature), then flies home.</summary>
    private void Drop()
    {
        if (loot != null && loot.IsHeld) loot.Release(); // OnGripLost does the rest
        else FlyHome();
    }

    /// <summary>Called by ThiefGrip whenever the loot is let go, also when the player simply picks it up.</summary>
    internal void OnGripLost(ThiefGrip grip)
    {
        if (grip != loot) return;
        loot = null;
        visitSpent = true;
        calmUntil = Time.time + cooldown;
        if (state != State.Held) FlyHome();
    }

    // ---- Being handled

    public override void ReceiveInteraction(CreatureInteraction interaction)
    {
        if (IsDead) return;
        if (IsHoldingLoot) Drop();
        else if (state == State.Watch || state == State.Roost) { calmUntil = Time.time + 3f; Enter(State.Roost); }
    }

    public override void ReceiveImpact(CreatureImpact impact)
    {
        if (impact.OtherCreature != null && impact.OtherCreature == Loot) return;
        if (IsHoldingLoot) Drop();
        else if (state == State.Swoop) FlyHome();
    }

    protected override void OnCarryStarted()
    {
        if (IsHoldingLoot) loot.Release();
        Enter(State.Held);
    }

    protected override void OnCaptureStarted()
    {
        if (IsHoldingLoot) loot.Release();
    }

    protected override void OnDeath()
    {
        if (IsHoldingLoot) loot.Release();
    }

    protected override void OnDisable()
    {
        if (!ReflectionPhysics.SwitchingWorldRoots && IsHoldingLoot) loot.Release();
        base.OnDisable();
    }

    // ---- Flight

    private void Enter(State next) { state = next; stateTime = 0f; seenFor = 0f; }

    /// <summary>True when the thief is within 30 degrees of the middle of the player's view, with nothing in between.</summary>
    private bool InPlayerView()
    {
        Camera cam = carrier != null && carrier.CarryCamera != null ? carrier.CarryCamera : Camera.main;
        if (cam == null) return true;
        Vector3 to = transform.position - cam.transform.position;
        if (Vector3.Angle(cam.transform.forward, to) > 30f) return false;
        return !Physics.Raycast(cam.transform.position, to.normalized, to.magnitude - 0.4f, 1 << 7, QueryTriggerInteraction.Ignore);
    }

    private void FlyHome()
    {
        if (!haveRoost) FindRoost();
        SetMovementPhysics(true, false);
        StartFlight(roost);
        Enter(State.Return);
    }

    private void StartFlight(Vector3 to)
    {
        flightFrom = transform.position;
        flightTo = to;
        flightT = 0f;
        flightLength = Mathf.Max(0.3f, Vector3.Distance(flightFrom, flightTo));
    }

    private void Fly(float dt, float speed)
    {
        flightLength = Mathf.Max(0.3f, Vector3.Distance(flightFrom, flightTo));
        flightT = Mathf.Min(1f, flightT + dt * speed / flightLength);
        float t = flightT;
        float lift = arcHeight * Mathf.Min(1f, flightLength / 4f) * 4f * t * (1f - t);
        Vector3 next = Vector3.Lerp(flightFrom, flightTo, t) + Vector3.up * lift;
        Vector3 step = next - transform.position;
        SetPosition(next);
        if (Flat(step).sqrMagnitude > 1e-6f) Face(step, dt, 12f);
    }

    private void SetPosition(Vector3 at)
    {
        transform.position = at;
        if (TryGetComponent(out Rigidbody body)) body.position = at;
    }

    private void Face(Vector3 direction, float dt, float rate)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 1e-6f) return;
        Quaternion want = Quaternion.LookRotation(direction.normalized, Vector3.up);
        transform.rotation = Quaternion.Slerp(transform.rotation, want, 1f - Mathf.Exp(-rate * dt));
    }

    // ---- Places

    private void FindRoost()
    {
        roost = transform.position;
        roostGround = Ground(roost + Vector3.up * 0.5f, 6f, out Vector3 g) ? g : roost;
        if (Mathf.Abs(roostGround.y - roost.y) < 1f) roost = roostGround + Vector3.up * 0.02f; // stand on the ground, not in it
        SetPosition(roost);
        haveRoost = true;
    }

    private bool InZone(Vector3 chest) =>
        haveRoost && Flat(chest - roostGround).magnitude <= noticeRadius && Mathf.Abs(chest.y - 1f - roostGround.y) <= noticeHeight;

    /// <summary>A spot near the platform's edge, on the side away from the player (its "corner").</summary>
    private Vector3 EdgeAwayFrom(Vector3 playerAt)
    {
        Vector3 best = roostGround;
        float bestScore = float.NegativeInfinity;
        for (int k = 0; k < 16; k++)
        {
            float a = k * Mathf.PI * 2f / 16f;
            var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 lastGood = roostGround;
            float reach = 0f;
            for (float r = 0.5f; r <= edgeSearchRadius; r += 0.5f)
            {
                Vector3 probe = roostGround + dir * r;
                if (!Ground(probe + Vector3.up * (edgeStep + 0.5f), edgeStep * 2f + 0.5f, out Vector3 g) ||
                    Mathf.Abs(g.y - roostGround.y) > edgeStep) break;
                lastGood = g;
                reach = r;
            }
            float back = Mathf.Min(edgeInset, reach * 0.5f);
            Vector3 spot = lastGood - dir * back;
            if (!Ground(spot + Vector3.up * (edgeStep + 0.5f), edgeStep * 2f + 0.5f, out Vector3 sg)) continue;
            float score = Flat(sg - playerAt).magnitude;
            if (score > bestScore) { bestScore = score; best = sg; }
        }
        return best;
    }

    private bool Ground(Vector3 from, float depth, out Vector3 point)
    {
        int n = ReflectionPhysics.RaycastNonAlloc(from, Vector3.down, groundHits, depth, ~0, QueryTriggerInteraction.Ignore);
        float nearest = float.PositiveInfinity;
        point = default;
        for (int i = 0; i < n; i++)
        {
            Rigidbody rb = groundHits[i].rigidbody;
            if (rb != null && !rb.isKinematic) continue;
            if (groundHits[i].collider.GetComponentInParent<Creature>() != null) continue;
            if (playerShape != null && groundHits[i].collider == playerShape) continue;
            if (groundHits[i].distance < nearest) { nearest = groundHits[i].distance; point = groundHits[i].point; }
        }
        return nearest < float.PositiveInfinity;
    }

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    private static bool FindPlayer()
    {
        if (carrier != null && player != null) return true;
        if (Time.time < nextPlayerLookup) return false;
        nextPlayerLookup = Time.time + 2f;
        carrier = FindFirstObjectByType<PlayerCreatureCarrier>();
        player = FindFirstObjectByType<SmoothFirstPersonController>();
        if (carrier == null || player == null) return false;
        mounts = carrier.GetComponent<BodyMounts>();
        if (mounts == null) mounts = FindFirstObjectByType<BodyMounts>();
        playerShape = player.GetComponent<Collider>();
        return true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { carrier = null; mounts = null; player = null; playerShape = null; nextPlayerLookup = 0f; }

    // ---- Looks

    private void Animate(float dt, bool flying, Vector3 toPlayer)
    {
        if (model == null) return;
        float agitation = state == State.Watch ? 1f : state == State.Guard && toPlayer.magnitude < 3.5f ? 0.6f : 0f;
        flap += dt * (flying ? flapRate : 9f);
        // Flying: full strokes. Watching or guarding near the player: little twitches. Otherwise folded back.
        float stroke = flying ? Mathf.Sin(flap) * 55f : agitation * Mathf.Sin(flap) * 18f;
        float fold = flying ? 0f : 70f;
        if (wingL != null) wingL.localRotation = wingLRest * Quaternion.Euler(0f, -fold, stroke);
        if (wingR != null) wingR.localRotation = wingRRest * Quaternion.Euler(0f, fold, -stroke);
        if (glow != null)
        {
            // Watching: a quick bright pulse (its warning). Guarding with the player close: a slow glow. Otherwise at rest.
            float want = state == State.Watch ? Mathf.Lerp(glowRest, watchLightIntensity, 0.5f + 0.5f * Mathf.Sin(Time.time * 14f))
                : agitation > 0f ? glowRest * (1.3f + 0.3f * Mathf.Sin(Time.time * 4f)) : glowRest;
            glow.intensity = Mathf.MoveTowards(glow.intensity, want, dt * 30f);
        }
        float bob = flying ? Mathf.Sin(flap) * 0.02f : Mathf.Sin(Time.time * 3f) * 0.006f;
        model.localPosition = new Vector3(0f, bob, 0f);
        // The reach (owner, 2026-12-07: the theft must be obvious): closing in, the neck and beak stretch out toward the
        // player; at the snatch the eyes flash; hauling away, the neck pulls back in.
        float wantReach = 0f;
        if (state == State.Swoop) wantReach = 1f - Mathf.Clamp01((toPlayer.magnitude - grabReach) / Mathf.Max(0.1f, reachStart - grabReach));
        else if (state == State.Haul && stateTime < 0.35f) wantReach = 1f;
        reach = Mathf.MoveTowards(reach, wantReach, dt * (wantReach > reach ? 6f : 2.5f));
        snatchFlash = Mathf.MoveTowards(snatchFlash, 0f, dt * 2.5f);
        if (glow != null && snatchFlash > 0f) glow.intensity = Mathf.Max(glow.intensity, watchLightIntensity * 1.6f * snatchFlash);
        if (head != null)
        {
            // The head snaps about like a bird's while it watches.
            float look = agitation > 0f ? Mathf.Round(Mathf.Sin(Time.time * 2.3f) * 2f) * 12f : 0f;
            Quaternion rest = headRest * Quaternion.Euler(0f, look, 0f);
            Quaternion aim = rest;
            if (toPlayer.sqrMagnitude > 1e-4f && head.parent != null)
                aim = Quaternion.Inverse(head.parent.rotation) * Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
            head.localRotation = Quaternion.Slerp(rest, aim, reach);
            head.localPosition = headPosRest + head.localRotation * Vector3.forward * (neckStretch * reach);
            if (throat != null)
            {
                // The pale throat stretches into a neck between the body and the reaching head.
                Vector3 from = throatPosRest, to = head.localPosition;
                Vector3 span = to - from;
                if (reach > 0.01f && span.sqrMagnitude > 1e-6f)
                {
                    throat.localPosition = Vector3.Lerp(throatPosRest, (from + to) * 0.5f, reach);
                    throat.localRotation = Quaternion.LookRotation(span.normalized, Vector3.up);
                    throat.localScale = new Vector3(throatScaleRest.x * 0.8f, throatScaleRest.y * 0.8f,
                        Mathf.Lerp(throatScaleRest.z, span.magnitude + throatScaleRest.z * 0.5f, reach));
                }
                else { throat.localPosition = throatPosRest; throat.localRotation = Quaternion.identity; throat.localScale = throatScaleRest; }
            }
        }
        if (beak != null)
        {
            // The beak grows long and reaches forward (it is scaled about its centre, so its root stays put).
            float k = 1f + (beakStretch - 1f) * reach;
            beak.localScale = new Vector3(beakScaleRest.x, beakScaleRest.y, beakScaleRest.z * k);
            beak.localPosition = beakPosRest + Vector3.forward * (beakScaleRest.z * 0.5f * (k - 1f));
        }
    }
}
