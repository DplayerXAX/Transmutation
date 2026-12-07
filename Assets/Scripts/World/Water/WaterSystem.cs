using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>What the water is like at one point (WaterSystem.Sample).</summary>
public struct WaterSample
{
    /// <summary>True inside the water (or within the margin asked for).</summary>
    public bool inside;
    /// <summary>Metres inside the surface (positive inside, negative outside within the margin).</summary>
    public float depth;
    /// <summary>The water's own gravity here (m/s², before buoyancy).</summary>
    public Vector3 gravity;
    /// <summary>Velocity the water carries things at (m/s).</summary>
    public Vector3 flow;
    /// <summary>-1 makes creatures younger, +1 ages them, 0 neither.</summary>
    public float timeDirection;
    /// <summary>0 = cool water; above 0 = warm.</summary>
    public float heat;
    /// <summary>Columns and falls: from the point to the nearest point of their axis (zero elsewhere).</summary>
    public Vector3 toAxis;
    /// <summary>The body of water, if any.</summary>
    public IWaterVolume volume;
    public GravityWell Well => volume as GravityWell;
    public WaterBody Body => volume != null ? volume.Body : null;
}

/// <summary>A piece of water the WaterSystem knows: a gravity blob, a lake, a column, a fall.</summary>
public interface IWaterVolume
{
    Bounds WaterBounds { get; }
    /// <summary>Fills the sample and returns true when p is inside, or within "margin" metres of the surface.</summary>
    bool SampleWater(Vector3 p, float margin, ref WaterSample s);
    /// <summary>True: the WaterSystem moves creatures in it and lets the player swim (lakes, authored columns).
    /// False: the volume does that itself (gravity blobs, the reverse waterfall) or is scenery.</summary>
    bool GenericContact { get; }
    bool Swimmable { get; }
    WaterBody Body { get; }
}

/// <summary>
/// The one place that runs water in a scene. Made by itself when the first water registers. It:
///   - keeps every water volume and answers Sample(position): inside?, gravity, flow, time direction, heat,
///   - runs the gravity blobs each frame (shared lobe buffer, distance culling and cheap far shading follow the
///     camera and the GraphicsQuality preset) and their physics step,
///   - owns the drops and spray (one WaterDrops for everything),
///   - moves creatures in lakes and authored columns/falls (gravity, buoyancy, flow, ageing or rejuvenating, fire
///     cooled, Rewind Coils refilled, bubbles carried) and lets the player swim in lakes.
/// Gravity blobs and the reverse waterfall do their own contact (GravityWell, ReverseWaterfall) but find each other
/// and are found through Sample too.
/// </summary>
public sealed class WaterSystem : MonoBehaviour
{
    public static WaterSystem Instance { get; private set; }
    private static readonly List<IWaterVolume> volumes = new List<IWaterVolume>();
    public static IReadOnlyList<IWaterVolume> Volumes => volumes;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { volumes.Clear(); grid.Clear(); gridDirty = true; nearWater.Clear(); Instance = null; drops = null; }

    public static void Register(IWaterVolume v)
    {
        if (v == null || volumes.Contains(v)) return;
        volumes.Add(v);
        gridDirty = true;
        Ensure();
    }

    public static void Unregister(IWaterVolume v) { if (volumes.Remove(v)) gridDirty = true; }

    /// <summary>Makes the system if there is none (only while playing).</summary>
    public static WaterSystem Ensure()
    {
        if (Instance != null || !Application.isPlaying) return Instance;
        var go = new GameObject("Water System (runtime)");
        Instance = go.AddComponent<WaterSystem>();
        return Instance;
    }

    private static WaterDrops drops;
    /// <summary>The shared drops and spray.</summary>
    public static WaterDrops Drops
    {
        get
        {
            if (drops == null && Ensure() != null)
            {
                drops = new GameObject("Water Drops").AddComponent<WaterDrops>();
                drops.transform.SetParent(Instance.transform, false);
            }
            return drops;
        }
    }

    // ---------------- Query ----------------

    /// <summary>What the water is like at a point. margin > 0 also reports water just outside (depth negative).
    /// Where bodies overlap, the one the point is deepest in wins. blobsOnly: only gravity blobs (their own step).</summary>
    public static WaterSample Sample(Vector3 p, float margin = 0f, bool blobsOnly = false)
    {
        var best = new WaterSample();
        float bestDepth = float.NegativeInfinity;
        List<IWaterVolume> list = margin <= NearMargin ? CandidatesAt(p) : volumes;
        for (int i = 0; i < list.Count; i++)
        {
            IWaterVolume v = list[i];
            if (blobsOnly && !(v is GravityWell)) continue;
            Bounds b = v.WaterBounds;
            b.Expand(margin * 2f);
            if (!b.Contains(p)) continue;
            var s = new WaterSample();
            if (!v.SampleWater(p, margin, ref s) || s.depth <= bestDepth) continue;
            s.volume = v;
            best = s;
            bestDepth = s.depth;
        }
        return best;
    }

    /// <summary>True when p is in any water.</summary>
    public static bool IsInWater(Vector3 p) => Sample(p).inside;

    // ---------------- Running ----------------

    private void Awake()
    {
        if (Instance == null) Instance = this;
        gameObject.AddComponent<WaterLights>();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        GravityWell.ReleaseBuffer();
    }

    private void Update()
    {
        Camera view = Camera.main;
        if (view != null) GravityWell.ViewPoint = view.transform.position;
        GravityWell.DrawnCount = 0;
        GravityWell.CheapCount = 0;
        if (GravityWell.All.Count == 0) return;
        float t = Time.time;
        foreach (GravityWell well in GravityWell.All) well.UpdateLobes(t);
        GravityWell.UploadAll();
    }

    // Creatures within a few metres of any water's bounds, refreshed ten times a second. The per-step water checks
    // (blob forces, lake contact) only look at these, instead of every creature against every water each step.
    private static readonly List<Creature> nearWater = new List<Creature>();
    public static IReadOnlyList<Creature> NearWater => nearWater;
    private const float NearMargin = 4f, NearRefresh = 0.1f;
    private float nextNearScan;

    // Volumes bucketed on a coarse x/z grid by their bounds (grown by NearMargin each side), rebuilt every refresh and
    // whenever a volume is added or removed. Sample and the near-water scan then test only the volumes in the point's
    // cell instead of all of them (2026-12-06: with ~2000 creatures and ~100 volumes the plain loops cost several ms
    // per frame in Scene_World). Volumes move at most a few metres between refreshes, inside the margin.
    private const float NearCell = 40f;
    private static readonly Dictionary<long, List<IWaterVolume>> grid = new Dictionary<long, List<IWaterVolume>>();
    private static readonly Stack<List<IWaterVolume>> gridPool = new Stack<List<IWaterVolume>>();
    private static bool gridDirty = true;
    private static float gridBuilt = float.NegativeInfinity;
    private static readonly List<IWaterVolume> noVolumes = new List<IWaterVolume>();

    private static long CellKey(int x, int z) => ((long)x << 32) ^ (uint)z;

    private static void RebuildGrid()
    {
        gridDirty = false;
        gridBuilt = Time.time;
        foreach (var list in grid.Values) { list.Clear(); gridPool.Push(list); }
        grid.Clear();
        for (int v = 0; v < volumes.Count; v++)
        {
            Bounds b = volumes[v].WaterBounds;
            b.Expand(NearMargin * 2f);
            int x0 = Mathf.FloorToInt(b.min.x / NearCell), x1 = Mathf.FloorToInt(b.max.x / NearCell);
            int z0 = Mathf.FloorToInt(b.min.z / NearCell), z1 = Mathf.FloorToInt(b.max.z / NearCell);
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                {
                    long key = CellKey(x, z);
                    if (!grid.TryGetValue(key, out var list)) grid[key] = list = gridPool.Count > 0 ? gridPool.Pop() : new List<IWaterVolume>();
                    list.Add(volumes[v]);
                }
        }
    }

    /// <summary>Volumes whose (grown) bounds reach p's grid cell.</summary>
    private static List<IWaterVolume> CandidatesAt(Vector3 p)
    {
        if (gridDirty || Time.time - gridBuilt > 0.25f || Time.time < gridBuilt) RebuildGrid();
        return grid.TryGetValue(CellKey(Mathf.FloorToInt(p.x / NearCell), Mathf.FloorToInt(p.z / NearCell)), out var list) ? list : noVolumes;
    }

    private void RefreshNearWater()
    {
        nearWater.Clear();
        RebuildGrid();
        if (grid.Count == 0) return;
        IReadOnlyList<Creature> creatures = CreatureRegistry.All;
        for (int i = 0; i < creatures.Count; i++)
        {
            Creature c = creatures[i];
            // Far, sleeping creatures are frozen anyway: water need not touch them every physics step.
            if (c == null || !c.isActiveAndEnabled || c.IsDead || CreatureSimulation.IsDistanceDormant(c)) continue;
            Vector3 p = c.transform.position;
            List<IWaterVolume> cell = CandidatesAt(p);
            for (int k = 0; k < cell.Count; k++)
            {
                Bounds b = cell[k].WaterBounds;
                b.Expand(NearMargin * 2f);
                if (b.Contains(p)) { nearWater.Add(c); break; }
            }
        }
    }

    private static readonly Unity.Profiling.ProfilerMarker MarkNear = new Unity.Profiling.ProfilerMarker("Water.NearScan"),
        MarkRides = new Unity.Profiling.ProfilerMarker("Water.Rides"), MarkWells = new Unity.Profiling.ProfilerMarker("Water.Wells"),
        MarkGeneric = new Unity.Profiling.ProfilerMarker("Water.Generic");

    private void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        if (Time.time >= nextNearScan) { nextNearScan = Time.time + NearRefresh; using (MarkNear.Auto()) RefreshNearWater(); }
        using (MarkRides.Auto()) { WaterRide.Step(); FallLift.Step(); }
        if (GravityWell.All.Count > 0) using (MarkWells.Auto()) GravityWell.StepAll(dt, Drops);
        using (MarkGeneric.Auto()) StepGeneric(dt);
    }

    // ---------------- Lakes and authored columns ----------------

    private static SmoothFirstPersonController player;
    private static Rigidbody playerBody;
    private static IWaterVolume playerVolume;
    /// <summary>The lake (or other generic water) the player is swimming in, if any.</summary>
    public static IWaterVolume PlayerVolume => playerVolume;

    private bool anyGeneric;
    private float nextScan;

    private void StepGeneric(float dt)
    {
        // Skip all of it when no lake or authored column exists (the crack region has none).
        if (Time.time >= nextScan)
        {
            nextScan = Time.time + 1f;
            anyGeneric = false;
            foreach (IWaterVolume v in volumes) if (v.GenericContact) { anyGeneric = true; break; }
        }
        if (!anyGeneric) return;
        IReadOnlyList<Creature> creatures = nearWater;
        for (int i = 0; i < creatures.Count; i++)
        {
            Creature c = creatures[i];
            if (c == null || !c.isActiveAndEnabled || c.IsDead) continue;
            // Bubbles count from their skin, so one touching a column is caught by it.
            float margin = c is TrappingBubble tb ? tb.Radius : 0.2f;
            WaterSample s = Sample(c.transform.position, margin);
            if (s.volume == null || !s.volume.GenericContact) continue;
            Touch(c, s, dt);
        }
        StepPlayer();
    }

    private static void Touch(Creature c, WaterSample s, float dt)
    {
        WaterBody body = s.Body;
        float rate = body != null ? body.timeRate : 0.05f;
        // Time water: younger towards the lifespan it had at the start, or older.
        if (s.timeDirection < -0.01f)
        {
            float full = ReverseWaterfall.FullAgeOf(c);
            if (full > 0f && c.Age < full && !c.IsConsumptionPending)
                c.SetRemainingAge(Mathf.Min(full, c.Age + Mathf.Max(full, 10f) * rate * -s.timeDirection * dt));
            if (c is RewindCoil coil) coil.RefillBeads();
        }
        else if (s.timeDirection > 0.01f && !c.IsConsumptionPending)
            c.SetRemainingAge(c.Age - Mathf.Max(c.Age, 10f) * rate * s.timeDirection * dt);
        // Cool water takes the heat out of fire; warm water does not.
        if (c is FireBubble fire && fire.Heat > 0f && s.heat <= 0f) fire.SetHeat(Mathf.Max(0f, fire.Heat - 6f * dt));
        if (c.IsCarried) return;
        if (c is TrappingBubble bubble)
        {
            if (bubble.IsPopped) return;
            if (s.flow.sqrMagnitude > 0.01f)
            {
                // Held by the flow (it does not burst or run out of time on the way; it bursts in a blob).
                bubble.LifetimeLimited = false;
                bubble.RequiresExplicitInteraction = true;
                bubble.Tug(s.flow + s.toAxis * 2f - s.gravity.normalized * 0.5f);
            }
            return;
        }
        if (c.IsBubbleCaptured || !c.TryGetComponent(out Rigidbody rb) || rb.isKinematic) return;
        float buoyancy = body != null ? body.buoyancy : 0.9f;
        Vector3 a = s.gravity * (1f - buoyancy);
        if (rb.useGravity) a -= Physics.gravity;
        rb.AddForce(a, ForceMode.Acceleration);
        float drag = body != null ? body.drag : 1.4f;
        Vector3 v = rb.linearVelocity;
        rb.linearVelocity = s.flow + (v - s.flow) * Mathf.Exp(-drag * 0.6f * dt);
    }

    // The player swims in lakes: W/S/A/D along the view, Space up (against the water's gravity), Left Ctrl down.
    private static void StepPlayer()
    {
        if (player == null) { player = FindFirstObjectByType<SmoothFirstPersonController>(); playerBody = player != null ? player.GetComponent<Rigidbody>() : null; }
        if (player == null || playerBody == null) return;
        if (playerVolume != null)
        {
            if (playerBody.isKinematic || player.Climbing || player.Restricted || player.BubbleMovementBlocked) Release();
            return;
        }
        if (playerBody.isKinematic || player.Climbing || player.Restricted || player.BubbleMovementBlocked || player.ExternalMotion != null) return;
        WaterSample s = Sample(playerBody.worldCenterOfMass);
        if (!s.inside || s.depth < 0.35f || s.volume == null || !s.volume.Swimmable) return;
        playerVolume = s.volume;
        player.ExternalMotion = Swim;
        playerBody.useGravity = false;
        playerBody.linearVelocity *= 0.55f;
    }

    private static void Release()
    {
        playerVolume = null;
        if (player == null || playerBody == null) return;
        player.ExternalMotion = null;
        if (!playerBody.isKinematic) playerBody.useGravity = true;
    }

    private static bool Swim(Rigidbody rb)
    {
        var s = new WaterSample();
        if (playerVolume == null || !playerVolume.SampleWater(rb.worldCenterOfMass, 0.6f, ref s) || s.depth < -0.3f)
        {
            Release();
            return false;
        }
        WaterBody body = playerVolume.Body;
        float buoyancy = body != null ? body.buoyancy : 1.05f, drag = body != null ? body.drag : 1.6f;
        float dt = Time.fixedDeltaTime;
        Vector3 up = s.gravity.sqrMagnitude > 0.001f ? -s.gravity.normalized : Vector3.up;
        Vector3 v = rb.linearVelocity + s.gravity * (1f - buoyancy) * dt;
        Vector3 wish = SwimInput(up, out bool upPressed);
        if (wish.sqrMagnitude > 0.001f && Vector3.Dot(v, wish) < 5f) v += wish * 12f * dt;
        // At the surface, Space lifts the player out (onto a bank or into a jump).
        if (upPressed && s.depth < 0.6f && Vector3.Dot(v, up) < 5f) v += up * 30f * dt;
        v = s.flow + (v - s.flow) * Mathf.Exp(-drag * dt);
        rb.linearVelocity = v;
        return true;
    }

    private static Vector3 SwimInput(Vector3 up, out bool upPressed)
    {
        Camera view = player.PlayerCamera != null ? player.PlayerCamera : Camera.main;
        Vector3 forward = view != null ? view.transform.forward : player.transform.forward;
        Vector3 right = view != null ? view.transform.right : player.transform.right;
        Vector3 input = GravityWell.ScriptedSwim;
        Keyboard k = Keyboard.current;
        if (k != null && Application.isFocused)
            input += new Vector3((k.dKey.isPressed ? 1f : 0f) - (k.aKey.isPressed ? 1f : 0f),
                (k.wKey.isPressed ? 1f : 0f) - (k.sKey.isPressed ? 1f : 0f),
                (k.spaceKey.isPressed ? 1f : 0f) - (k.leftCtrlKey.isPressed ? 1f : 0f));
        upPressed = input.z > 0.5f;
        return Vector3.ClampMagnitude(forward * input.y + right * input.x + up * input.z, 1f);
    }
}
