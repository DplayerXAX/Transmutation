using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Bonemaul: the held greatsword as a heavy, bone-plated Asura-land beast (see BonemaulREADME.md). Class name kept for
/// existing prefabs and placement. Free, it is drawn to crowds of three or more creatures of either side, leaps in and
/// slams the ground, launching everything around the landing. Held, it is the leap-and-slam weapon.
/// </summary>
[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public sealed class Greatsword : Creature
{
    [SerializeField] private float swordDamage = 35f;
    private readonly HashSet<int> struck = new HashSet<int>();
    private enum SlamPhase { Ready, Rising, Falling, Impact }
    private SlamPhase slam;
    [SerializeField, Range(0.5f, 4f)] private float jumpHeights = 2.5f;
    [SerializeField, Range(8f, 45f)] private float slamSpeed = 24f;
    [SerializeField, Range(1f, 8f)] private float slamRadius = 6.75f;
    [SerializeField, Range(1f, 15f)] private float knockupHeights = 10f;

    [Header("Wild")]
    [Tooltip("How far it notices a crowd.")]
    [SerializeField, Min(1f)] private float senseRange = 20f;
    [Tooltip("Creatures this close to one another count as one crowd.")]
    [SerializeField, Min(0.5f)] private float crowdRadius = 4f;
    [SerializeField, Min(2)] private int crowdSize = 3;
    [Tooltip("The tell: it crouches this long before it leaps.")]
    [SerializeField, Min(0.1f)] private float crouchSeconds = 0.8f;
    [SerializeField, Min(0.5f)] private float leapApex = 4f;
    [Tooltip("Seconds it stands winded after a wild slam. It can be picked up meanwhile.")]
    [SerializeField, Min(0f)] private float recoverSeconds = 2.5f;
    [Tooltip("Seconds from one wild leap to the next possible one.")]
    [SerializeField, Min(0f)] private float leapCooldown = 7f;
    [SerializeField, Min(0f)] private float plodSpeed = 1.2f;
    [SerializeField, Min(0f)] private float wanderRadius = 5f;
    [Tooltip("Creatures caught by a wild slam are thrown up this many body heights (the held slam uses Knockup Heights).")]
    [SerializeField, Range(1f, 15f)] private float wildKnockupHeights = 4f;
    [Tooltip("A player caught by a wild slam is thrown up this many body heights.")]
    [SerializeField, Range(0f, 10f)] private float playerKnockupHeights = 3f;

    private const float ReferenceHeight = 2f; // body height that scales a wild slam, as the player's does held
    private const float PokeCrouchSeconds = 0.35f;
    private Transform blade;
    private float nextUse;
    private float swingStarted;

    private enum Wild { Idle, Crouch, Leap, Recover }
    private Wild wild;
    private Rigidbody body;
    private Vector3 home, wanderPoint, leapTarget;
    private float phaseEnds, nextSearch, nextWander, nextLeapAllowed, leapStarted;
    private readonly List<Creature> nearby = new List<Creature>();
    private readonly List<Creature> crowd = new List<Creature>();
    private readonly List<int> indices = new List<int>();
    private readonly RaycastHit[] groundHits = new RaycastHit[8];

    public override bool IgnoreCarrySizeLimit => true;
    public override bool CanUseWhileCarried => !IsDead;
    public override bool CanBeCarried => wild != Wild.Crouch && wild != Wild.Leap;
    public override string InteractionPrompt => IsDead ? null : IsCarried ? "Leap and slam" : wild == Wild.Idle ? "Provoke" : null;
    public override string CarriedPrompt => IsDead ? null : "[LMB] Leap and slam";

    protected override void InitializeCreature()
    {
        SetResolvedPolarity(CreaturePolarity.None);
        SetCreatureName("Bonemaul");
        SetFoodAndDiet(FoodTag.Matter, FoodTag.None);
        body = GetComponent<Rigidbody>();
        body.constraints |= RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        SetMovementPhysics(false, true);
        home = wanderPoint = transform.position;
        nextSearch = Time.time + Mathf.Abs(GetInstanceID() % 89) / 89f * 0.5f;
        nextLeapAllowed = Time.time + 2f;
        blade = transform.Find("Blade");
    }

    protected override void OnCarryStarted()
    {
        slam = SlamPhase.Ready;
        wild = Wild.Idle;
    }

    protected override void OnDeath() => wild = Wild.Idle;

    protected override void TickCreature(float deltaTime)
    {
        if (blade == null) return;
        if (!IsCarried) slam = SlamPhase.Ready;
        // Positive X turns the head down, negative raises it (the pivot is at the tail, where the hand holds it).
        float angle = IsCarried ? slam switch
        {
            SlamPhase.Rising => -35f,
            SlamPhase.Falling => 65f,
            SlamPhase.Impact => Mathf.Lerp(80f, 0f, Mathf.Clamp01((Time.time - swingStarted) / 0.38f)),
            _ => 0f
        } : wild switch
        {
            Wild.Crouch => 10f + Mathf.Sin(Time.time * 40f) * 2f,
            Wild.Leap => body != null && body.linearVelocity.y > 0f ? -20f : 25f,
            Wild.Recover => Mathf.Lerp(18f, 0f, Mathf.Clamp01(1f - (phaseEnds - Time.time) / Mathf.Max(0.01f, recoverSeconds))) +
                Mathf.Sin(Time.time * 7f) * 2f,
            _ => 0f
        };
        blade.localRotation = Quaternion.Slerp(blade.localRotation, Quaternion.Euler(angle, 0f, 0f), 1f - Mathf.Exp(-18f * deltaTime));
        // Squash low while crouching.
        float squash = !IsCarried && wild == Wild.Crouch ? 0.85f : 1f;
        blade.localScale = Vector3.Lerp(blade.localScale, new Vector3(1f / Mathf.Sqrt(squash), squash, 1f), 1f - Mathf.Exp(-14f * deltaTime));
    }

    private void FixedUpdate()
    {
        StepSlam();
        StepWild();
    }

    public override void ReceiveInteraction(CreatureInteraction interaction)
    {
        if (!IsCarried)
        {
            // A free one answers a slap with the same slam, in place (INPUT-02).
            if (IsDead || wild != Wild.Idle || !WildFree) return;
            BeginCrouch(body.position, PokeCrouchSeconds);
            return;
        }
        if (IsDead || Time.time < nextUse) return;
        var player = Carrier.PlayerController;
        var playerBody = Carrier.PlayerBody;
        if (player == null || playerBody == null || playerBody.isKinematic ||
            slam == SlamPhase.Rising || slam == SlamPhase.Falling) return;
        float height = player.GetComponent<Collider>()?.bounds.size.y ?? 2f;
        float rise = player.Grounded ? jumpHeights : jumpHeights * 0.5f;
        float lift = Mathf.Sqrt(2f * Physics.gravity.magnitude * height * rise);
        player.AddMovementImpulse(Vector3.up * Mathf.Max(0f, lift - playerBody.linearVelocity.y));
        slam = SlamPhase.Rising;
    }

    // ---------------- Held slam (unchanged weapon behavior) ----------------

    private void StepSlam()
    {
        if (slam == SlamPhase.Ready) return;
        if (!IsCarried || IsDead || !SimulationEnabled || Carrier.PlayerBody == null || Carrier.PlayerBody.isKinematic)
        {
            slam = SlamPhase.Ready;
            return;
        }
        if (slam == SlamPhase.Impact)
        {
            if (Time.time >= nextUse) slam = SlamPhase.Ready;
            return;
        }
        var playerBody = Carrier.PlayerBody;
        if (slam == SlamPhase.Rising)
        {
            if (playerBody.linearVelocity.y > 0.1f) return;
            Carrier.PlayerController.AddMovementImpulse(Vector3.down * (slamSpeed + playerBody.linearVelocity.y));
            slam = SlamPhase.Falling;
        }
        if (!Carrier.PlayerController.CastGround(out var ground)) return;
        slam = SlamPhase.Impact;
        swingStarted = Time.time;
        nextUse = Time.time + 0.45f;
        float height = Carrier.PlayerController.GetComponent<Collider>()?.bounds.size.y ?? 2f;
        SlamAt(ground.point, ground.normal, height, knockupHeights, false);
    }

    /// <summary>Damages and launches every creature in the ring; a wild slam also throws a player standing in it.</summary>
    private void SlamAt(Vector3 point, Vector3 normal, float height, float knockup, bool hitsPlayer)
    {
        ShowImpact(point, normal);
        struck.Clear();
        foreach (var collider in Physics.OverlapBox(point + Vector3.up * height * 0.5f,
            new Vector3(slamRadius, height * 0.6f, slamRadius), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
        {
            Vector3 closest = collider.ClosestPoint(point);
            if (Vector3.ProjectOnPlane(closest - point, Vector3.up).sqrMagnitude > slamRadius * slamRadius) continue;
            var target = CombatTarget.Owner(collider);
            if (hitsPlayer && target is PlayerCreatureStats stats)
            {
                if (!struck.Add(stats.GetInstanceID())) continue;
                stats.ApplyDamage(swordDamage, this);
                var player = stats.GetComponentInParent<SmoothFirstPersonController>();
                var playerBody = player != null ? player.GetComponent<Rigidbody>() : null;
                if (player == null || playerBody == null || playerKnockupHeights <= 0f) continue;
                float lift = Mathf.Sqrt(2f * Physics.gravity.magnitude * ReferenceHeight * playerKnockupHeights);
                player.AddMovementImpulse(Vector3.up * Mathf.Max(0f, lift - playerBody.linearVelocity.y));
                continue;
            }
            if (target is not Creature creature || creature == this || !creature.IsCombatActive || creature.IsCarried ||
                !struck.Add(creature.GetInstanceID())) continue;
            var victim = collider.attachedRigidbody;
            creature.ApplyDamage(swordDamage, this);
            if (victim == null || victim.isKinematic) continue;
            float speed = Mathf.Sqrt(2f * Physics.gravity.magnitude * height * knockup);
            CreatureImpulse.Apply(victim, Vector3.up * Mathf.Max(0f, speed - victim.linearVelocity.y), 0.9f);
        }
    }

    // ---------------- Wild ----------------

    private bool WildFree => !IsCarried && !IsDead && SimulationEnabled && !IsBubbleCaptured && body != null && !body.isKinematic &&
        !CreatureThrower.IsFlying(this) && !(TryGetComponent<WebCapture>(out var web) && web.IsCaptured);

    private void StepWild()
    {
        if (body == null) return;
        if (!WildFree)
        {
            if (wild == Wild.Crouch || wild == Wild.Leap) wild = Wild.Idle;
            return;
        }
        switch (wild)
        {
            case Wild.Idle: StepIdle(); break;
            case Wild.Crouch: StepCrouch(); break;
            case Wild.Leap: StepLeap(); break;
            case Wild.Recover:
                SetCreatureHorizontalVelocity(Vector3.zero);
                if (Time.time < phaseEnds) break;
                wild = Wild.Idle;
                home = wanderPoint = body.position;
                break;
        }
    }

    private void StepIdle()
    {
        if (Time.time >= nextSearch)
        {
            nextSearch = Time.time + 0.5f;
            if (Time.time >= nextLeapAllowed && FindCrowd(out Vector3 center))
            {
                BeginCrouch(center, crouchSeconds);
                return;
            }
        }
        if (Time.time >= nextWander)
        {
            nextWander = Time.time + Random.Range(4f, 8f);
            Vector2 offset = Random.insideUnitCircle * wanderRadius;
            wanderPoint = home + new Vector3(offset.x, 0f, offset.y);
        }
        Vector3 toward = Vector3.ProjectOnPlane(wanderPoint - body.position, Vector3.up);
        if (toward.sqrMagnitude < 0.36f) { SetCreatureHorizontalVelocity(Vector3.zero); return; }
        SetCreatureHorizontalVelocity(toward.normalized * plodSpeed);
        Face(toward, 0.05f);
    }

    private void BeginCrouch(Vector3 target, float seconds)
    {
        leapTarget = target;
        wild = Wild.Crouch;
        phaseEnds = Time.time + seconds;
    }

    private void StepCrouch()
    {
        SetCreatureHorizontalVelocity(Vector3.zero);
        Face(leapTarget - body.position, 0.2f);
        if (Time.time < phaseEnds) return;
        // Ballistic arc that peaks leapApex above the higher end and lands on the target.
        Vector3 offset = leapTarget - body.position;
        Vector3 flat = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(offset, Vector3.up), senseRange);
        float g = Physics.gravity.magnitude;
        float apex = Mathf.Max(flat.sqrMagnitude < 1f ? leapApex * 0.5f : leapApex, offset.y + 1f);
        float up = Mathf.Sqrt(2f * g * apex);
        float time = up / g + Mathf.Sqrt(2f * Mathf.Max(0.1f, apex - offset.y) / g);
        SetCreatureVelocity(flat / time + Vector3.up * up);
        wild = Wild.Leap;
        leapStarted = Time.time;
    }

    private void StepLeap()
    {
        Vector3 flat = Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up);
        if (flat.sqrMagnitude > 0.25f) Face(flat, 0.15f);
        Vector3 point = body.position, normal = Vector3.up;
        if (Time.time - leapStarted <= 4f)
        {
            if (Time.time - leapStarted < 0.15f || body.linearVelocity.y > 0.5f || !Ground(out RaycastHit ground)) return;
            point = ground.point;
            normal = ground.normal;
        }
        SlamAt(point, normal, ReferenceHeight, wildKnockupHeights, true);
        SetCreatureHorizontalVelocity(Vector3.zero);
        wild = Wild.Recover;
        phaseEnds = Time.time + recoverSeconds;
        nextLeapAllowed = Time.time + leapCooldown;
    }

    /// <summary>
    /// The densest group of at least crowdSize living creatures that belong to a side (Light or Dark, either one) within
    /// sense range. Neutral creatures, including the other held weapons, never make a crowd.
    /// </summary>
    private bool FindCrowd(out Vector3 center)
    {
        center = default;
        CreatureSpatialQuery.Nearby(gameObject.scene, body.position, senseRange, nearby, indices);
        for (int i = nearby.Count - 1; i >= 0; i--)
        {
            Creature c = nearby[i];
            if (c == this || c is Greatsword || c is AsuraLinkage || !c.IsCombatActive || c.IsCarried || c.IsBubbleCaptured ||
                (c.Polarity != CreaturePolarity.Light && c.Polarity != CreaturePolarity.Dark))
                nearby.RemoveAt(i);
        }
        int best = 0;
        float radius = crowdRadius * crowdRadius;
        foreach (Creature seed in nearby)
        {
            crowd.Clear();
            foreach (Creature other in nearby)
                if (Vector3.ProjectOnPlane(other.transform.position - seed.transform.position, Vector3.up).sqrMagnitude <= radius)
                    crowd.Add(other);
            if (crowd.Count <= best) continue;
            best = crowd.Count;
            center = Vector3.zero;
            foreach (Creature member in crowd) center += member.transform.position;
            center /= crowd.Count;
        }
        return best >= crowdSize;
    }

    private bool Ground(out RaycastHit ground)
    {
        ground = default;
        Vector3 origin = body.position + Vector3.up * 0.4f;
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, groundHits, 0.75f, ~0, QueryTriggerInteraction.Ignore);
        float nearest = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            if (groundHits[i].collider.transform.IsChildOf(transform) || groundHits[i].collider.attachedRigidbody != null) continue;
            if (groundHits[i].distance >= nearest) continue;
            nearest = groundHits[i].distance;
            ground = groundHits[i];
        }
        return !float.IsPositiveInfinity(nearest);
    }

    private void Face(Vector3 direction, float blend)
    {
        direction = Vector3.ProjectOnPlane(direction, Vector3.up);
        if (direction.sqrMagnitude < 0.0001f) return;
        FaceCreature(Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction.normalized, Vector3.up), blend));
    }

    private void ShowImpact(Vector3 point, Vector3 normal)
    {
        var effect = new GameObject("Bonemaul impact");
        effect.transform.SetPositionAndRotation(point + normal * 0.055f, Quaternion.FromToRotation(Vector3.up, normal));
        var impactRing = effect.AddComponent<LineRenderer>();
        impactRing.useWorldSpace = false;
        impactRing.loop = true;
        var look = blade != null ? blade.GetComponentInChildren<Renderer>() : null;
        if (look != null) impactRing.sharedMaterial = look.sharedMaterial;
        impactRing.widthMultiplier = 0.13f;
        impactRing.positionCount = 72;
        for (int i = 0; i < impactRing.positionCount; i++)
        {
            float angle = i * Mathf.PI * 2f / impactRing.positionCount;
            impactRing.SetPosition(i, new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * slamRadius);
        }
        Destroy(effect, 0.35f);
    }
}
