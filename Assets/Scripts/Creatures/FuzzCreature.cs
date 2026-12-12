using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A sticky, furry blob. When the player comes close it joins a single-file chain behind them,
/// like the children in "eagle catches chicks": the first one follows the player, every other one
/// follows the one in front. Neighbours in the chain stay joined by a sagging strand of goo.
///
/// Rope: carry one (right click) to a drop (a cliff edge, a ledge, a rim) and let go over it: being sticky, it
/// clings where it was let go, and every fuzzy creature following the player hangs down from it in a line,
/// joined by thick goo. The rope can be climbed (HandClimber grips the bodies and the goo). Pick the top one up
/// again and the rope comes apart. Other scripts can call Anchor() to make a rope (the bubble well, for one).
///
/// Heat turns its black fur red (it cools slowly). Goo applied to it (or thrown at it) turns it green and stays
/// on it: left click it any time, carried or not, to take a coat of goo for your own hands.
///
/// The body is a lumpy procedural blob; fur is drawn as stacked shells by the StickyFur shader,
/// which droops the hair and drags it behind the motion.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public sealed class FuzzCreature : Creature
{
    private static readonly List<FuzzCreature> Chain = new List<FuzzCreature>();
    // A hanging rope: the anchor (stuck where it was let go) first, then the ones hanging below it.
    private static readonly List<FuzzCreature> Rope = new List<FuzzCreature>();

    [Header("Following")]
    [Tooltip("The player joins a creature into the chain when closer than this.")]
    [Min(0f)] [SerializeField] private float noticeRadius = 6f;
    [Tooltip("A creature leaves the chain when the player is further than this.")]
    [Min(0f)] [SerializeField] private float loseRadius = 30f;
    [Tooltip("Gap kept to whoever is in front.")]
    [Min(0.2f)] [SerializeField] private float spacing = 1.3f;
    [Min(0f)] [SerializeField] private float maxSpeed = 6.5f;
    [Min(0f)] [SerializeField] private float wanderRadius = 3f;

    [Header("Body")]
    [Min(0.05f)] [SerializeField] private float radius = 0.38f;
    [SerializeField] private int seed = 3;
    [Tooltip("How far the bottom of the blob sits off the ground.")]
    [SerializeField] private float groundClearance = 0.02f;
    [Min(0f)] [SerializeField] private float hopHeight = 0.18f;
    [Min(0.1f)] [SerializeField] private float hopRate = 2.2f;
    [SerializeField] private LayerMask groundLayers = (1 << 0) | (1 << 7) | (1 << 8);
    [Tooltip("Height of the happy hop when petted.")]
    [Min(0f)] [SerializeField] private float petHopHeight = 0.4f;
    [Min(0.1f)] [SerializeField] private float petHopTime = 0.55f;

    // Petting: time into the current happy hop (negative = not hopping) and time until the next one.
    private float petHop = -1f;
    private float nextPetHop;

    [Header("Look")]
    [SerializeField] private Material furMaterial;
    [SerializeField] private Material gooMaterial;
    [Range(1, 24)] [SerializeField] private int furShells = 12;

    [Header("Heat And Goo")]
    [Tooltip("Heat at which the fur is fully red.")]
    [Min(0.1f)] [SerializeField] private float heatForRed = 15f;
    [Tooltip("Heat lost per second.")]
    [Min(0f)] [SerializeField] private float coolRate = 0.6f;
    [SerializeField] private Color hotRoot = new Color(0.45f, 0.03f, 0.02f, 1f);
    [SerializeField] private Color hotTip = new Color(1f, 0.32f, 0.12f, 1f);
    [SerializeField] private Color gooRoot = new Color(0.03f, 0.3f, 0.07f, 1f);
    [SerializeField] private Color gooTip = new Color(0.45f, 1f, 0.35f, 1f);
    [Tooltip("Coats of goo it can hold.")]
    [Range(1, 4)] [SerializeField] private int maxGoo = 2;

    [Header("Grown (Pack Beast)")]
    [Tooltip("A grown-up fuzz: too big to carry, never hangs in a rope, and only follows the player while it is warm " +
             "(Heat at least Follow Heat). Cold, it sits where it is. FuzzPackBeast on the same object lets it carry things.")]
    [SerializeField] private bool grown;
    [Tooltip("Grown only: the Heat it needs to keep following the player.")]
    [Min(0f)] [SerializeField] private float followHeat = 2f;
    [Tooltip("Grown only: cold, it walks to a fire within this many metres to warm up (0 = it just sits).")]
    [Min(0f)] [SerializeField] private float seekFireRadius = 35f;
    [Tooltip("Grown only: it stays by the fire until its Heat is this many times Follow Heat, then goes back to the player.")]
    [Min(1f)] [SerializeField] private float warmEnoughFactor = 3f;
    [Tooltip("Grown only: once warm it walks back to the player from this far (then joins the chain at Notice Radius).")]
    [Min(0f)] [SerializeField] private float returnRadius = 60f;

    // Grown: the fire it is walking to while cold, and whether it is still warming up there.
    private FireSource heatGoal;
    private bool warmingUp;
    private float nextFireSearch;

    [Header("Runtime State (Read Only)")]
    [SerializeField] private int gooCoats;
    [SerializeField] private bool following;
    [SerializeField] private int chainIndex = -1;

    private static readonly int ShellId = Shader.PropertyToID("_Shell");
    private static readonly int RootColorId = Shader.PropertyToID("_RootColor");
    private static readonly int TipColorId = Shader.PropertyToID("_TipColor");
    private Color baseRoot = new Color(0.03f, 0.03f, 0.035f, 1f), baseTip = new Color(0.9f, 0.9f, 0.88f, 1f);
    private float gooBlend;
    private static readonly int VelocityId = Shader.PropertyToID("_Velocity");
    private static readonly RaycastHit[] Hits = new RaycastHit[8];

    private Transform player;
    private Vector3 velocity;
    private Vector3 home;
    private Vector3 wanderTarget;
    private float wanderTimer;
    private float hopPhase;
    private float squash = 1f;

    private Mesh blobMesh;
    private Vector3[] restDirections;
    private Vector3[] blobVertices;
    private float[] lumps;
    private Transform visual;
    private MeshRenderer[] shells;
    private MaterialPropertyBlock block;

    private Mesh gooMesh;
    private Vector3[] gooVertices;
    private MeshRenderer gooRenderer;
    private const int GooRings = 10, GooSides = 6;

    public bool IsFollowing => following;
    public bool Grown => grown;
    public float Radius => radius;
    // The fur mesh's bounds are padded to four times the radius so it is never culled; in the hand it goes by the body and its fur.
    public override bool HoldBoundsAreOwn => true;
    public override bool TryGetHoldBounds(out Bounds bounds)
    {
        bounds = new Bounds(transform.position, Vector3.one * radius * 2.5f);
        return true;
    }
    public float HeatForRed => heatForRed;
    public float FollowHeat => followHeat;
    /// <summary>Grown: warm enough to follow. Small ones always are.</summary>
    public bool WarmEnoughToFollow => !grown || Heat >= followHeat;
    /// <summary>Current up-down squash of the body (1 = round), so things on its back can ride the hop.</summary>
    public float Squash => squash;
    public override bool CanBeCarried => !grown;
    /// <summary>True for the top of a hanging rope.</summary>
    public bool Anchored => Rope.Count > 0 && Rope[0] == this;
    public bool InRope => Rope.Contains(this);
    /// <summary>How many fuzzy creatures make up the rope right now (0 = none).</summary>
    public static int RopeLength => Rope.Count;

    [Header("Rope")]
    [Tooltip("Let go with at least this much drop below, it sticks there and the chain hangs from it as a rope.")]
    [Min(0.5f)] [SerializeField] private float ropeDrop = 2f;
    [Tooltip("Gap between creatures hanging in a rope.")]
    [Min(0.3f)] [SerializeField] private float ropeSpacing = 1.05f;

    private bool wasCarried;
    private GameObject ropeGrip;
    private CapsuleCollider ropeStrand;

    /// <summary>
    /// Sticks this creature where it is and hangs every fuzzy creature following the player below it, as a rope.
    /// </summary>
    public void Anchor()
    {
        if (IsDead) return;
        DissolveRope();
        LeaveChain();
        Rope.Add(this);
        foreach (FuzzCreature f in new List<FuzzCreature>(Chain))
        {
            if (f == null || f == this || f.IsDead || f.grown) continue;
            f.LeaveChain();
            Rope.Add(f);
        }
        foreach (FuzzCreature f in Rope) f.SetGrip(true);
    }

    /// <summary>The rope comes apart: everyone drops back to the ground and carries on.</summary>
    public static void DissolveRope()
    {
        foreach (FuzzCreature f in Rope) if (f != null) { f.SetGrip(false); f.home = f.transform.position; }
        Rope.Clear();
    }

    private void SetGrip(bool on)
    {
        if (on && ropeGrip == null)
        {
            // Solid, climbable stand-ins for the body and the goo up to the one above.
            ropeGrip = new GameObject(name + " Rope Grip") { layer = 7 };
            var bodyGrip = ropeGrip.AddComponent<SphereCollider>();
            bodyGrip.radius = radius * 1.05f;
            var strandObject = new GameObject("Strand") { layer = 7 };
            strandObject.transform.SetParent(ropeGrip.transform, false);
            ropeStrand = strandObject.AddComponent<CapsuleCollider>();
            ropeStrand.direction = 2;
            ropeStrand.radius = 0.18f;
        }
        if (ropeGrip != null) ropeGrip.SetActive(on);
    }

    /// <summary>Hanging in a rope: straight down from the one above, resting on the ground if it reaches it.</summary>
    private void HangInRope(float deltaTime)
    {
        int index = Rope.IndexOf(this);
        Vector3 position = transform.position;
        if (index > 0 && Rope[index - 1] != null)
        {
            Vector3 above = Rope[index - 1].transform.position;
            Vector3 target = above + Vector3.down * ropeSpacing + Vector3.ProjectOnPlane(position - above, Vector3.up) * 0.15f;
            // Rests on the ground below rather than going into it.
            if (ReflectionPhysics.Raycast(above, Vector3.down, out RaycastHit hit, ropeSpacing + radius, groundLayers, QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponentInParent<Creature>() == null && (ropeGrip == null || !hit.collider.transform.IsChildOf(ropeGrip.transform)))
                target.y = Mathf.Max(target.y, hit.point.y + radius);
            // Sways a little.
            target += new Vector3(Mathf.Sin(Time.time * 0.8f + index), 0f, Mathf.Cos(Time.time * 0.6f + index * 1.3f)) * 0.06f;
            MoveCreature((target - position) * Mathf.Min(1f, 8f * deltaTime));
        }
        velocity = Vector3.zero;
        if (ropeGrip != null)
        {
            ropeGrip.transform.position = transform.position;
            if (index > 0 && Rope[index - 1] != null)
            {
                Vector3 up = Rope[index - 1].transform.position;
                Vector3 mid = (transform.position + up) * 0.5f;
                ropeStrand.transform.SetPositionAndRotation(mid, Quaternion.LookRotation((up - transform.position).normalized + new Vector3(0f, 0f, 1e-4f)));
                ropeStrand.height = Vector3.Distance(transform.position, up) + ropeStrand.radius * 2f;
                ropeStrand.enabled = true;
            }
            else ropeStrand.enabled = false;
        }
    }

    protected override void InitializeCreature()
    {
        Rigidbody body = GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        var controller = FindFirstObjectByType<SmoothFirstPersonController>();
        if (controller != null) player = controller.transform;
        home = transform.position;
        wanderTarget = home;
        hopPhase = seed * 1.3f;
        if (furMaterial != null && furMaterial.HasProperty(RootColorId))
        {
            baseRoot = furMaterial.GetColor(RootColorId);
            baseTip = furMaterial.GetColor(TipColorId);
        }
        BuildBlob();
        BuildGoo();
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        if (!ReflectionPhysics.SwitchingWorldRoots) LeaveChain();
    }

    private void OnDestroy()
    {
        LeaveChain();
        if (InRope) { if (Anchored) DissolveRope(); else Rope.Remove(this); }
        if (ropeGrip != null) Destroy(ropeGrip);
        if (visual != null) Destroy(visual.gameObject);
        if (blobMesh != null) Destroy(blobMesh);
        if (gooMesh != null) Destroy(gooMesh);
        if (gooRenderer != null) Destroy(gooRenderer.gameObject);
    }

    // ---------------- Caught ----------------

    /// <summary>True while a tentacle creature has wrapped its arms round this one.</summary>
    public bool Caught => captor != null;
    private Transform captor;
    private Vector3 holdOffset;

    /// <summary>A tentacle creature grabs it: it stops, is held under the hunter's body, and struggles.</summary>
    public void Catch(Transform by)
    {
        if (IsDead || by == null) return;
        captor = by;
        holdOffset = Vector3.ProjectOnPlane(transform.position - by.position, Vector3.up).normalized * 0.9f;
    }

    /// <summary>Let go (the hunter gives up, or the player pets or picks it up).</summary>
    public void Free() => captor = null;

    protected override void OnDeath()
    {
        LeaveChain();
        if (InRope) DissolveRope();
        Free();
        velocity = Vector3.zero;
        wasCarried = false;
        if (gooRenderer != null) gooRenderer.enabled = false;
    }

    protected override void TickCreature(float deltaTime)
    {
        if (deltaTime <= 0f) return;
        if (Heat > 0f && coolRate > 0f) SpendHeat(coolRate * deltaTime);
        gooBlend = Mathf.MoveTowards(gooBlend, gooCoats > 0 ? 1f : 0f, deltaTime * 2f);
        // Picked up: if it was the top of a rope, the rope comes apart.
        if (IsCarried && Anchored) DissolveRope();
        else if (IsCarried && InRope) { Rope.Remove(this); SetGrip(false); }
        // Let go over a drop: it sticks there and the chain hangs from it.
        if (wasCarried && !IsCarried && Chain.Count > 0)
        {
            bool drop = !ReflectionPhysics.Raycast(transform.position, Vector3.down, out _, ropeDrop + radius, groundLayers, QueryTriggerInteraction.Ignore);
            if (drop) Anchor();
        }
        wasCarried = IsCarried;
        if (InRope && !IsCarried)
        {
            HangInRope(deltaTime);
            UpdateBlob(deltaTime);
            UpdateGoo();
            return;
        }
        // The player's touch frees it from a hunter.
        if (captor != null && (IsPetted || IsCarried || !captor.gameObject.activeInHierarchy)) Free();
        if (captor != null)
        {
            // Held next to the hunter, squirming.
            Vector3 hold = captor.position + holdOffset + Vector3.down * 0.4f;
            Vector3 pull = hold - transform.position;
            pull.y = Mathf.Min(pull.y, 0f);
            MoveCreature(pull * Mathf.Min(1f, 4f * deltaTime));
            FaceCreature(Quaternion.Euler(0f, transform.eulerAngles.y + Mathf.Sin(Time.time * 17f) * 40f * deltaTime, 0f));
            velocity = Vector3.zero;
            StickToGround(deltaTime);
            UpdateBlob(deltaTime);
            UpdateGoo();
            return;
        }
        UpdateMembership();

        Vector3 position = transform.position;
        Vector3 desired = Vector3.zero;

        if (IsCarried)
        {
            velocity = Vector3.zero;
        }
        else if (IsPetted)
        {
            // Stays under the hand and turns towards it.
            Vector3 toHand = Vector3.ProjectOnPlane(PetPoint - position, Vector3.up);
            if (toHand.sqrMagnitude > 1e-4f)
                FaceCreature(Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toHand.normalized, Vector3.up), 1f - Mathf.Exp(-4f * deltaTime)));
        }
        else if (following)
        {
            // Rope-like follow: stay `spacing` behind whoever is ahead, on the line towards them.
            Vector3 leader = LeaderPosition();
            Vector3 toLeader = Vector3.ProjectOnPlane(leader - position, Vector3.up);
            float gap = toLeader.magnitude - spacing - LeaderBulk();
            if (gap > 0.05f) desired = toLeader.normalized * Mathf.Min(maxSpeed, gap * 3f);
        }
        else if (grown && (warmingUp || !WarmEnoughToFollow))
        {
            // Cold: it goes to the nearest fire and sits by it until it is properly warm.
            desired = SeekHeat(position, deltaTime);
        }
        else if (grown && player != null && Vector3.Distance(position, player.position) < returnRadius)
        {
            // Warm again but away from the player: it walks back until it joins the chain.
            Vector3 toPlayer = Vector3.ProjectOnPlane(player.position - position, Vector3.up);
            if (toPlayer.magnitude > spacing) desired = toPlayer.normalized * maxSpeed * 0.7f;
        }
        else
        {
            wanderTimer -= deltaTime;
            if (wanderTimer <= 0f)
            {
                Vector2 offset = Random.insideUnitCircle * wanderRadius;
                wanderTarget = home + new Vector3(offset.x, 0f, offset.y);
                wanderTimer = Random.Range(2f, 5f);
            }
            Vector3 toTarget = Vector3.ProjectOnPlane(wanderTarget - position, Vector3.up);
            if (toTarget.magnitude > 0.3f) desired = toTarget.normalized * 0.8f;
        }

        if (!IsCarried)
        {
            velocity = Vector3.Lerp(velocity, desired, 1f - Mathf.Exp(-5f * deltaTime));
            MoveCreature(velocity * deltaTime);
            if (velocity.sqrMagnitude > 0.01f)
                FaceCreature(Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(velocity.normalized, Vector3.up), 1f - Mathf.Exp(-6f * deltaTime)));
            StickToGround(deltaTime);
        }

        UpdateBlob(deltaTime);
        UpdateGoo();
    }

    // ---------------- Goo ----------------

    public bool HasGoo => gooCoats > 0 && !IsDead;
    public override bool CanUseWhileCarried => HasGoo;
    public override string InteractionPrompt => HasGoo ? "Take goo" : null;
    public override string CarriedPrompt => HasGoo ? "[LMB] Take goo" : null;

    /// <summary>Goo applied to (or thrown at) it: it holds one more coat. False when full or dead.</summary>
    public bool TryCoatWithGoo()
    {
        if (IsDead || gooCoats >= maxGoo) return false;
        gooCoats++;
        return true;
    }

    /// <summary>Left click: one coat of its goo goes onto the player's hands.</summary>
    public override void ReceiveInteraction(CreatureInteraction interaction)
    {
        if (!HasGoo || interaction.Source == null) return;
        PlayerGooCoating coating = PlayerGooCoating.FindFor(interaction.Source);
        if (coating != null && coating.TryApplyGoo()) gooCoats--;
    }

    // ---------------- Petting ----------------

    // A hop straight away when the hand first touches it, and a last one when the hand lets go.
    protected override void OnPetStart()
    {
        petHop = 0f;
        nextPetHop = 1.2f;
    }

    protected override void OnPetEnd()
    {
        if (petHop < 0f) petHop = 0f;
    }

    // ---------------- Chain ----------------

    private void UpdateMembership()
    {
        if (player == null || InRope) return;
        float distance = Vector3.Distance(transform.position, player.position);
        if (IsCarried)
        {
            LeaveChain();
            return;
        }
        if (!WarmEnoughToFollow || warmingUp)
        {
            if (following) { LeaveChain(); home = transform.position; }
            chainIndex = -1;
            return;
        }
        // With the creature song on, it joins only after its phrase has been played.
        bool called = CreatureSong.IsFollowing(this);
        if (!following && (CreatureSong.Active ? called : distance < noticeRadius))
        {
            Chain.Add(this);
            following = true;
        }
        else if (following && (CreatureSong.Active ? !called : distance > loseRadius))
        {
            LeaveChain();
            home = transform.position;
        }
        chainIndex = following ? Chain.IndexOf(this) : -1;
    }

    /// <summary>Grown and cold: walk to the nearest burning fire and stay beside it until warm. Returns the walk velocity.</summary>
    private Vector3 SeekHeat(Vector3 position, float deltaTime)
    {
        if (!WarmEnoughToFollow) warmingUp = true;
        else if (Heat >= followHeat * warmEnoughFactor) { warmingUp = false; heatGoal = null; return Vector3.zero; }
        if (seekFireRadius <= 0f) return Vector3.zero;
        nextFireSearch -= deltaTime;
        if (heatGoal == null || heatGoal.IsDead || heatGoal.IsCarried || heatGoal.Heat <= 0f || nextFireSearch <= 0f)
        {
            nextFireSearch = 3f;
            heatGoal = null;
            float best = seekFireRadius;
            foreach (FireSource fire in FindObjectsByType<FireSource>(FindObjectsSortMode.None))
            {
                if (fire == null || fire.IsDead || fire.IsCarried || fire.Heat <= 0f || !fire.isActiveAndEnabled) continue;
                float d = Vector3.Distance(position, fire.transform.position);
                if (d < best) { best = d; heatGoal = fire; }
            }
        }
        if (heatGoal == null)
        {
            // No fire anywhere near: it huddles where it is; once warm enough to follow (petting) it gets up.
            if (WarmEnoughToFollow) warmingUp = false;
            return Vector3.zero;
        }
        // Close enough to feel its heat (half its radiation range), just clear of its body.
        Vector3 toFire = Vector3.ProjectOnPlane(heatGoal.transform.position - position, Vector3.up);
        float stop = Mathf.Max(radius + 1f, heatGoal.RadiationRadius * 0.45f);
        if (toFire.magnitude <= stop) return Vector3.zero;
        return toFire.normalized * Mathf.Min(maxSpeed * 0.6f, (toFire.magnitude - stop) * 2f + 0.5f);
    }

    private void LeaveChain()
    {
        if (!following) return;
        Chain.Remove(this);
        following = false;
        chainIndex = -1;
    }

    /// <summary>Extra gap behind a grown one, so a small one never walks into its big body.</summary>
    private float LeaderBulk()
    {
        int index = Chain.IndexOf(this);
        if (index <= 0 || Chain[index - 1] == null || !Chain[index - 1].grown) return 0f;
        return Chain[index - 1].radius;
    }

    private Vector3 LeaderPosition()
    {
        int index = Chain.IndexOf(this);
        if (index <= 0 || Chain[index - 1] == null) return player.position;
        return Chain[index - 1].transform.position;
    }

    // ---------------- Ground ----------------

    private void StickToGround(float deltaTime)
    {
        Vector3 origin = transform.position + Vector3.up * 3f;
        int count = ReflectionPhysics.RaycastNonAlloc(origin, Vector3.down, Hits, 10f, groundLayers, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        Vector3 ground = Vector3.zero;
        for (int i = 0; i < count; i++)
        {
            if (Hits[i].collider.GetComponentInParent<Creature>() != null) continue;
            if (player != null && Hits[i].collider.transform.IsChildOf(player.root)) continue;
            if (Hits[i].distance < best)
            {
                best = Hits[i].distance;
                ground = Hits[i].point;
            }
        }

        float moving = Mathf.Clamp01(velocity.magnitude / 2f);
        hopPhase += deltaTime * hopRate * Mathf.Lerp(0.6f, 2.2f, moving) * Mathf.PI;
        float hop = Mathf.Abs(Mathf.Sin(hopPhase)) * hopHeight * moving;
        // Squash on landing, stretch in the air.
        float squashTarget = 1f - 0.25f * (1f - Mathf.Abs(Mathf.Sin(hopPhase))) * moving + 0.08f * Mathf.Sin(Time.time * 2f + seed);

        // Petted: it squishes down under each stroke of the hand and now and then hops up happily,
        // more often the more it likes the player.
        if (IsPetted)
        {
            squashTarget = 0.86f + 0.12f * Mathf.Sin(Time.time * 4.2f);
            nextPetHop -= deltaTime;
            if (petHop < 0f && nextPetHop <= 0f)
            {
                petHop = 0f;
                nextPetHop = Mathf.Lerp(2.2f, 0.9f, Affection) + Random.Range(0f, 0.6f);
            }
        }
        if (petHop >= 0f)
        {
            float u = petHop / petHopTime;
            petHop += deltaTime;
            if (u >= 1f) petHop = -1f;
            else if (u < 0.18f) squashTarget = 0.62f;                       // crouch to jump
            else if (u < 0.85f)
            {
                hop += Mathf.Sin((u - 0.18f) / 0.67f * Mathf.PI) * petHopHeight; // up and down
                squashTarget = 1.25f;                                         // stretched in the air
            }
            else squashTarget = 0.7f;                                         // squash on landing
        }
        squash = Mathf.Lerp(squash, squashTarget, 1f - Mathf.Exp(-(petHop >= 0f ? 22f : 14f) * deltaTime));

        if (best < float.MaxValue)
        {
            float targetY = ground.y + radius * squash + groundClearance + hop;
            float y = Mathf.Lerp(transform.position.y, targetY, 1f - Mathf.Exp(-(petHop >= 0f ? 30f : 18f) * deltaTime));
            y = Mathf.Max(y, ground.y + radius * squash + groundClearance);
            MoveCreature(Vector3.up * (y - transform.position.y));
        }
        else
        {
            MoveCreature(Vector3.down * (6f * deltaTime));
        }
    }

    // ---------------- Body ----------------

    /// <summary>
    /// The blob's rest shape for a seed: unit directions, a few soft bulges so no two blobs match, and outward
    /// triangles. Shared by the live body and the prefab's baked Model (Tools > Creatures > Fuzz > Bake Model Into Prefab).
    /// </summary>
    public static void BlobShape(int shapeSeed, out Vector3[] directions, out float[] bulgeAmounts, out List<int> triangles)
    {
        var random = new System.Random(shapeSeed);
        const int latitudes = 12, longitudes = 18;
        var list = new List<Vector3> { Vector3.up };
        for (int i = 1; i < latitudes; i++)
        {
            float theta = Mathf.PI * i / latitudes;
            for (int j = 0; j < longitudes; j++)
            {
                float phi = 2f * Mathf.PI * j / longitudes;
                list.Add(new Vector3(Mathf.Sin(theta) * Mathf.Cos(phi), Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Sin(phi)));
            }
        }
        list.Add(Vector3.down);
        directions = list.ToArray();

        bulgeAmounts = new float[directions.Length];
        var bulges = new Vector3[4];
        for (int i = 0; i < bulges.Length; i++)
            bulges[i] = new Vector3((float)random.NextDouble() * 2f - 1f, (float)random.NextDouble(), (float)random.NextDouble() * 2f - 1f).normalized;
        for (int v = 0; v < directions.Length; v++)
        {
            float lump = 0f;
            foreach (Vector3 bulge in bulges)
                lump += 0.22f * Mathf.Pow(Mathf.Max(0f, Vector3.Dot(directions[v], bulge)), 4f);
            bulgeAmounts[v] = lump;
        }

        triangles = new List<int>();
        int bottom = directions.Length - 1;
        for (int j = 0; j < longitudes; j++)
        {
            int next = (j + 1) % longitudes;
            AddOutward(directions, triangles, 0, 1 + j, 1 + next);
            for (int i = 0; i < latitudes - 2; i++)
            {
                int a = 1 + i * longitudes + j, b = 1 + i * longitudes + next;
                AddOutward(directions, triangles, a, a + longitudes, b);
                AddOutward(directions, triangles, b, a + longitudes, b + longitudes);
            }
            int last = 1 + (latitudes - 2) * longitudes;
            AddOutward(directions, triangles, bottom, last + next, last + j);
        }
    }

    /// <summary>The Model child baked into the prefab; the live fur replaces it at Play.</summary>
    public const string ModelName = "Model";

    private void BuildBlob()
    {
        Transform model = transform.Find(ModelName);
        if (model != null) model.gameObject.SetActive(false);
        BlobShape(seed, out restDirections, out lumps, out List<int> triangles);
        blobVertices = new Vector3[restDirections.Length];

        blobMesh = new Mesh { name = "Fuzz Blob", hideFlags = HideFlags.DontSave };
        blobMesh.MarkDynamic();
        blobMesh.vertices = restDirections;
        blobMesh.SetTriangles(triangles, 0);
        blobMesh.SetUVs(0, new List<Vector3>(restDirections)); // Stable fur coordinates.
        blobMesh.RecalculateNormals();

        // Each shell is one layer of fur; shell 0 is the solid skin.
        visual = new GameObject(name + " Fur").transform;
        visual.SetParent(transform, false);
        shells = new MeshRenderer[furShells + 1];
        for (int s = 0; s <= furShells; s++)
        {
            var shell = new GameObject("Shell " + s, typeof(MeshFilter), typeof(MeshRenderer));
            shell.transform.SetParent(visual, false);
            shell.GetComponent<MeshFilter>().sharedMesh = blobMesh;
            var renderer = shell.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = furMaterial;
            renderer.shadowCastingMode = s == 0 ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            shells[s] = renderer;
        }
        block = new MaterialPropertyBlock();
    }


    private static void AddOutward(Vector3[] directions, List<int> triangles, int a, int b, int c)
    {
        Vector3 pa = directions[a], pb = directions[b], pc = directions[c];
        bool outward = Vector3.Dot(Vector3.Cross(pb - pa, pc - pa), pa + pb + pc) > 0f;
        triangles.Add(a);
        triangles.Add(outward ? b : c);
        triangles.Add(outward ? c : b);
    }

    private void UpdateBlob(float deltaTime)
    {
        float time = Time.time;
        Vector3 localVelocity = transform.InverseTransformDirection(velocity);
        for (int v = 0; v < restDirections.Length; v++)
        {
            Vector3 d = restDirections[v];
            float wobble = 0.05f * Mathf.Sin(d.x * 5f + time * 3.1f + seed) + 0.04f * Mathf.Sin(d.z * 6f - time * 2.3f);
            float r = radius * (1f + lumps[v] + wobble);
            // Sag: the underside spreads and flattens like something wet.
            Vector3 p = d * r;
            p.y *= squash * (d.y < 0f ? 0.7f : 1f);
            float spread = 1f / Mathf.Sqrt(Mathf.Max(squash, 0.3f));
            p.x *= spread * (d.y < 0f ? 1.12f : 1f);
            p.z *= spread * (d.y < 0f ? 1.12f : 1f);
            // The back half lags behind motion.
            p -= localVelocity * (0.03f * Mathf.Max(0f, -Vector3.Dot(d, localVelocity.normalized)));
            blobVertices[v] = p;
        }
        blobMesh.vertices = blobVertices;
        blobMesh.RecalculateNormals();
        blobMesh.RecalculateBounds();
        blobMesh.bounds = new Bounds(Vector3.zero, Vector3.one * radius * 4f); // Room for fur.

        Vector3 drag = -velocity;
        // Black, warming to red; green while it holds goo.
        float warm = Mathf.Clamp01(Heat / heatForRed);
        Color root = Color.Lerp(Color.Lerp(baseRoot, hotRoot, warm), gooRoot, gooBlend);
        Color tip = Color.Lerp(Color.Lerp(baseTip, hotTip, warm), gooTip, gooBlend);
        for (int s = 0; s < shells.Length; s++)
        {
            shells[s].GetPropertyBlock(block);
            block.SetColor(RootColorId, root);
            block.SetColor(TipColorId, tip);
            block.SetFloat(ShellId, s / (float)Mathf.Max(1, furShells));
            block.SetVector(VelocityId, drag);
            shells[s].SetPropertyBlock(block);
        }
    }

    // ---------------- Goo strand to the one ahead ----------------

    private void BuildGoo()
    {
        if (gooMaterial == null) return;
        var triangles = new List<int>();
        for (int r = 0; r < GooRings - 1; r++)
        for (int s = 0; s < GooSides; s++)
        {
            int a = r * GooSides + s, b = r * GooSides + (s + 1) % GooSides;
            int c = a + GooSides, d = b + GooSides;
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
            triangles.Add(b); triangles.Add(d); triangles.Add(c);
        }
        gooVertices = new Vector3[GooRings * GooSides];
        gooMesh = new Mesh { name = "Fuzz Goo", hideFlags = HideFlags.DontSave };
        gooMesh.MarkDynamic();
        gooMesh.vertices = gooVertices;
        gooMesh.SetTriangles(triangles, 0);

        var goo = new GameObject(name + " Goo", typeof(MeshFilter), typeof(MeshRenderer));
        goo.GetComponent<MeshFilter>().sharedMesh = gooMesh;
        gooRenderer = goo.GetComponent<MeshRenderer>();
        gooRenderer.sharedMaterial = gooMaterial;
        gooRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        gooRenderer.enabled = false;
    }

    private void UpdateGoo()
    {
        if (gooMesh == null) return;
        int ropeIndex = Rope.IndexOf(this);
        int index = following ? Chain.IndexOf(this) : -1;
        bool inRope = ropeIndex > 0 && Rope[ropeIndex - 1] != null;
        bool linked = inRope || (index > 0 && Chain[index - 1] != null);
        gooRenderer.enabled = linked;
        if (!linked) return;

        Transform ahead = inRope ? Rope[ropeIndex - 1].transform : Chain[index - 1].transform;
        Vector3 from = transform.position + transform.forward * radius * 0.7f;
        Vector3 to = ahead.position - ahead.forward * radius * 0.7f;
        float length = Vector3.Distance(from, to);
        // Thins as it stretches, sags more when slack.
        float thickness = inRope ? 0.11f : Mathf.Lerp(0.05f, 0.012f, Mathf.InverseLerp(spacing * 0.8f, spacing * 2.5f, length));
        float sag = inRope ? 0.02f : Mathf.Lerp(0.35f, 0.05f, Mathf.InverseLerp(spacing * 0.8f, spacing * 2.5f, length));
        Vector3 along = (to - from).normalized;
        Vector3 side = Vector3.Cross(along, Vector3.up);
        if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
        side.Normalize();
        Vector3 up = Vector3.Cross(along, side); // (side, up, along) winds the tube outward.

        for (int r = 0; r < GooRings; r++)
        {
            float t = r / (float)(GooRings - 1);
            Vector3 centre = Vector3.Lerp(from, to, t) + Vector3.down * (sag * 4f * t * (1f - t));
            // Fat where it sticks to each body, thin in the middle.
            float radiusHere = thickness * (1f + 1.5f * Mathf.Pow(Mathf.Abs(t - 0.5f) * 2f, 3f));
            for (int s = 0; s < GooSides; s++)
            {
                float angle = 2f * Mathf.PI * s / GooSides;
                gooVertices[r * GooSides + s] = centre + (side * Mathf.Cos(angle) + up * Mathf.Sin(angle)) * radiusHere;
            }
        }
        gooMesh.vertices = gooVertices;
        gooMesh.RecalculateNormals();
        gooMesh.RecalculateBounds();
    }
}
