using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum MergeProperty
{
    Elasticity, Buoyancy, Adhesion, Weight, Resonance,
    Frictionless, SurfaceGravity, Phototaxis, Theft, Homing,
    Flocking, Anchoring, Expansion, Return, Respiration
}

public sealed class MergeSettings
{
    public bool merging = true, pickup, refresh, swatches = true, edges = true, skin = true, reveal = true, sound = true;
    public int capacity = 3;
    public float launch = 24, descent = 4, gravity = 1.8f, grip = 1.2f, radius = 18, duration = 1.2f;
}

// Newest first. Only the controller mutates the queue, including debug grants.
[DefaultExecutionOrder(100)]
public sealed class PlayerMergeController : MonoBehaviour, IPlayerInfluenceSource
{
    public const string SceneName = "S_MergeExpriment";
    public MergeSettings Settings { get; private set; } = new();
    readonly List<MergeProperty> order = new(5);
    public IReadOnlyList<MergeProperty> Order => order;
    public bool Has(MergeProperty property) => order.Contains(property);
    public object InfluenceKind => this;
    public SmoothFirstPersonController Player { get; private set; }
    public MergeView View { get; private set; }
    public MergeMotion Motion { get; private set; }
    public MergeSources Sources { get; private set; }
    PlayerCreatureCarrier carrier;
    BodyMounts mounts;
    Rigidbody body;
    bool launchPending, onFloor, onWall, airborne, gripping, peeled;
    float gripStart, fallSpeed;
    Vector3 floorPoint, wallNormal;
    readonly Dictionary<Object, float> contacts = new();
    public bool Gripping => gripping;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Register()
    {
        SceneManager.sceneLoaded -= Loaded;
        SceneManager.sceneLoaded += Loaded;
    }

    static void Loaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != SceneName) return;
        foreach (var root in scene.GetRootGameObjects())
        {
            var player = root.GetComponentInChildren<SmoothFirstPersonController>();
            if (!player || player.GetComponent<PlayerMergeController>()) continue;
            player.gameObject.AddComponent<PlayerMergeController>();
            return;
        }
    }

    void Awake()
    {
        Player = GetComponent<SmoothFirstPersonController>();
        body = GetComponent<Rigidbody>();
        carrier = GetComponentInChildren<PlayerCreatureCarrier>();
        mounts = GetComponentInChildren<BodyMounts>();
        if (carrier) carrier.Merge = this;
        View = gameObject.AddComponent<MergeView>();
        Motion = gameObject.AddComponent<MergeMotion>();
        Player.MergeMotion = Motion;
    }

    void Start()
    {
        MergeDecor.Install(Player);
        Sources = Resources.Load<MergeSources>("MergeSources");
        if (Sources) Sources.Populate(this);
        SetPickup(Settings.pickup);
    }

    public void SetPickup(bool enabled)
    {
        if (!enabled && carrier)
        {
            if (carrier.TentacleLockedForRide) return;
            carrier.Release();
            if (mounts) mounts.EmptyForMerge();
        }
        Settings.pickup = enabled;
    }

    public void ResetSettings()
    {
        Clear();
        SetPickup(false);
        Settings = new MergeSettings { pickup = Settings.pickup };
    }

    public void SetMerging(bool enabled)
    {
        if (enabled == Settings.merging) return;
        Settings.merging = enabled;
        contacts.Clear();
        Clear();
    }

    public void SetCapacity(int count)
    {
        Settings.capacity = Mathf.Clamp(count, 1, 5);
        while (order.Count > Settings.capacity) Remove(order[^1]);
    }

    public void Clear()
    {
        while (order.Count > 0) Remove(order[^1]);
    }

    public void Remove(MergeProperty property)
    {
        if (!order.Remove(property)) return;
        Motion.Lost(property);
        if (property == MergeProperty.Elasticity) launchPending = false;
        if (property == MergeProperty.Adhesion) gripping = false;
        View.Removed(property);
    }

    public void Grant(MergeProperty property)
    {
        if (!Settings.merging) return;
        int old = order.IndexOf(property);
        if (old >= 0)
        {
            if (!Settings.refresh || old == 0) return;
            order.RemoveAt(old);
        }
        if (order.Count == Settings.capacity) Remove(order[^1]);
        order.Insert(0, property);
        if (old < 0) Motion.Acquired(property);
        if (old < 0 && property == MergeProperty.Elasticity) launchPending = true;
        View.Inserted(property, old);
    }

    public void AddInfluence(ref PlayerInfluence influence)
    {
        if (Has(MergeProperty.Weight)) influence.Gravity *= Settings.gravity;
        if (!Has(MergeProperty.Buoyancy)) return;
        influence.FallSpeed *= 0.5f;
        influence.LimitFall(Settings.descent * (Has(MergeProperty.Weight) ? Settings.gravity : 1));
    }

    public static bool Source(Creature creature, out MergeProperty property)
    {
        property = creature switch
        {
            BounceShroom or MushroomTree => MergeProperty.Elasticity,
            CaveParachute => MergeProperty.Buoyancy,
            FuzzCreature => MergeProperty.Adhesion,
            SkateGecko => MergeProperty.Frictionless,
            CeilingBatBug => MergeProperty.SurfaceGravity,
            LightMoth => MergeProperty.Phototaxis,
            ThiefSwift => MergeProperty.Theft,
            Squirrel => MergeProperty.Homing,
            BirdCreature => MergeProperty.Flocking,
            TentacleCreature => MergeProperty.Anchoring,
            FireFlower => MergeProperty.Expansion,
            Boomerang => MergeProperty.Return,
            BellowsCreature => MergeProperty.Respiration,
            _ => (MergeProperty)(-1)
        };
        return (int)property >= 0;
    }

    internal void Pickup(Creature creature)
    {
        if (Source(creature, out var property)) Touch(creature, property);
    }

    // All colliders on one creature count as a single contact. Stay renews the latch.
    void Touch(Object key, MergeProperty property)
    {
        if (!Settings.merging) return;
        bool fresh = !contacts.TryGetValue(key, out float last) || Time.fixedTime - last > 1.5f * Time.fixedDeltaTime;
        contacts[key] = Time.fixedTime;
        if (fresh) Grant(property);
    }

    void CheckSource(Collider other)
    {
        if (other.TryGetComponent<MergeDecor>(out var decor)) Touch(decor, decor.property);
        else if (!other.isTrigger && other.GetComponentInParent<Creature>() is Creature c && Source(c, out var property) &&
                 !c.IsCarried && !c.IsWorn && !c.IsBubbleCaptured && c.IsAvailableForPerception)
            Touch(c, property);
    }

    void OnTriggerEnter(Collider other) => CheckSource(other);
    void OnTriggerStay(Collider other) => CheckSource(other);
    void OnCollisionEnter(Collision collision) => Contact(collision);
    void OnCollisionStay(Collision collision) => Contact(collision);

    void Contact(Collision collision)
    {
        CheckSource(collision.collider);
        for (int i = 0; i < collision.contactCount; i++)
        {
            var hit = collision.GetContact(i);
            if (Has(MergeProperty.SurfaceGravity) && (Player.GroundLayers.value & (1 << collision.gameObject.layer)) != 0)
                Motion.Surface(hit.normal, hit.point);
            if (hit.normal.y >= 0.707f)
            {
                onFloor = true;
                floorPoint = hit.point;
            }
            else if (Mathf.Abs(hit.normal.y) < 0.55f && (Player.GroundLayers.value & (1 << collision.gameObject.layer)) != 0)
            {
                onWall = true;
                wallNormal = hit.normal;
            }
        }
    }

    void FixedUpdate()
    {
        bool floor = onFloor, wall = onWall;
        onFloor = onWall = false;
        if (!Settings.merging || body.isKinematic || Player.Climbing || Player.Restricted ||
            Player.BubbleMovementBlocked || Player.ExternalMotion != null || !Player.isActiveAndEnabled ||
            Player.WearingSkateShoes || BoneRide.Busy)
        {
            airborne = gripping = false;
            Motion.Suspend();
            return;
        }
        Motion.Step(floor);
        if (Motion.OnSurface)
        {
            airborne = gripping = false;
            return;
        }
        // Slope steering can turn off gravity and settle inside the ground probe's
        // tolerance without a collision. Treat that support as one real landing.
        if (!floor && Player.Grounded && (!body.useGravity || body.IsSleeping()) &&
            body.linearVelocity.y <= 0.1f && Player.CastGround(out var support) && support.normal.y >= 0.707f)
        {
            floor = true;
            floorPoint = support.point;
        }
        bool landed = floor && airborne;
        if (landed) View.Land(floorPoint, fallSpeed);
        if (floor || !wall) gripping = peeled = false;
        if ((floor || (launchPending && Player.Grounded)) && Has(MergeProperty.Elasticity) &&
            (landed || launchPending || body.linearVelocity.y <= 0.1f))
        {
            body.useGravity = true;
            Player.AddMovementImpulse(Vector3.up * (Settings.launch - body.linearVelocity.y), 0.08f);
            launchPending = false;
        }
        if (!floor && wall && Has(MergeProperty.Adhesion) && !peeled)
        {
            if (!gripping) gripStart = Time.time;
            gripping = true;
            float t = (Time.time - gripStart) * (Has(MergeProperty.Weight) ? Settings.gravity : 1) / Settings.grip;
            if (t >= 1) { gripping = false; peeled = true; }
            else body.linearVelocity = -wallNormal * 0.65f + Vector3.down * (t * t * 1.8f);
        }
        airborne = !floor;
        fallSpeed = Mathf.Max(0, -body.linearVelocity.y);
    }
}
