using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Water terrain over the west part of the crack in Scene_World, beside the bone mother (approved by Daniel 2026-11-23):
///   - the reverse waterfall (ReverseWaterfall): time water rising from a pool on the dark cave floor, up a shaft it
///     bored through the crack floor, out of the crack's west chamber and 50 m into the air,
///   - gravity water (GravityWell): six floating blobs gathered at the top of the fall, each with its own "down",
///     leading north-east over the crack to the tower side; leaving one through its down side throws you to the next,
///   - the pool under the fall (a GravityWell with ordinary gravity),
///   - two Bubble Flowers copied from the scene: one by the fall's foot on the crack floor, one by the cave pool, so
///     a bubble can carry the player up the fall.
/// Ways across: a bubble up the fall into the top blob, then blob to blob; the tentacle up the regrown ledges to the
/// south rim and the low blob there; or the bone child's flight. Nothing is a ready bridge.
/// Added by itself when Scene_World loads (like DarkTunnels), so the scene file is not changed. Builds once the
/// terrain is complete.
/// Regional layout (2026-11-24, UseRegionalLayout): the six blobs stay as one path through a whole region of water
/// over the crack: big lakes you can swim around in, mid blobs, swarms of small satellites, thin streams between
/// them (some fed by the fall), and two more paths. UseRegionalLayout = false brings back the six blobs alone.
/// </summary>
public sealed class WaterTerrain : MonoBehaviour
{
    public static WaterTerrain Instance { get; private set; }
    public bool Built { get; private set; }
    public ReverseWaterfall Fall { get; private set; }
    public GravityWell Pool { get; private set; }
    public GravityWell[] Blobs { get; private set; }
    public BubbleFlower[] Flowers { get; private set; }
    public Vector3 Landing { get; private set; }

    /// <summary>True: the regional water area. False: only the original six blobs (the 2026-11-23 layout).</summary>
    public static bool UseRegionalLayout = true;
    /// <summary>Every gravity blob (the six route blobs first); just the six without the region.</summary>
    public GravityWell[] Region { get; private set; }
    /// <summary>The big bodies of water (West, High, North and Crack lakes).</summary>
    public GravityWell[] Lakes { get; private set; }
    /// <summary>The two extra paths through the region and where they put you down.</summary>
    public GravityWell[] PathWest { get; private set; }
    public GravityWell[] PathCrack { get; private set; }
    public Vector3 LandingWest { get; private set; }
    public Vector3 LandingEast { get; private set; }
    public int StreamCount => streams.Count;
    /// <summary>The "Crack Water Region" group: every blob and column of the region.</summary>
    public Transform Group { get; private set; }

    // ---------------- Layout (world metres) ----------------

    /// <summary>The fall's path: from inside the cave pool, up through the crack floor (-44..-33.5), out of the west
    /// chamber of the crack (floor -33.5) and into the air, winding a little.</summary>
    public static readonly Vector3[] FallPath =
    {
        new Vector3(-102f, -65f, 166f), new Vector3(-102.6f, -57f, 167.2f), new Vector3(-104.4f, -48f, 169.4f),
        new Vector3(-104.1f, -39f, 170.2f), new Vector3(-103.2f, -30f, 171.4f), new Vector3(-105.6f, -19f, 173.1f),
        new Vector3(-103.1f, -7f, 171.2f), new Vector3(-100.4f, 4f, 174.3f), new Vector3(-102.2f, 14f, 177.4f),
        new Vector3(-98.8f, 24.6f, 180.8f),
    };
    public const float FallRadius = 1.1f;
    /// <summary>Rock bored for the shaft: the crack floor slab between the cave ceiling and the crack floor.</summary>
    public const float ShaftBottom = -47f, ShaftTop = -31f, ShaftRadius = 3f;
    /// <summary>Heights of the ledges the water regrows on the crack walls (crack floor -33.5, rims about 0..10).</summary>
    public static readonly float[] LedgeHeights = { -28f, -20.5f, -13f, -5.5f, 1.5f };

    // Blobs: centre, then lobes (offset x, y, z, radius). The first hangs low over the south rim (jump in from the
    // ground), the second is the head of the fall, the rest wander north-east over the crack, up and down.
    private static readonly Vector3 SouthRimSpot = new Vector3(-113f, 0f, 154f);
    private static readonly Vector3[] BlobCentres =
    {
        new Vector3(0f, 0f, 0f),                       // over the south rim: placed on the ground at run time
        new Vector3(-98.4f, 27f, 181.5f),              // the head of the fall
        new Vector3(-89.5f, 33.5f, 192.5f),
        new Vector3(-81f, 28.5f, 203.5f),
        new Vector3(-72.5f, 35f, 212f),
        new Vector3(-63f, 27.5f, 223.5f),
    };
    private static readonly Vector4[][] BlobLobes =
    {
        new[] { new Vector4(0f, 0f, 0f, 2.6f), new Vector4(1.6f, 0.8f, 0.6f, 1.8f), new Vector4(-1.2f, 1.4f, -0.8f, 1.5f) },
        new[] { new Vector4(0f, 0f, 0f, 4.2f), new Vector4(2.8f, 1.4f, 1.6f, 2.8f), new Vector4(-2.6f, -1.6f, 1f, 2.4f), new Vector4(0.6f, -3.2f, -1.8f, 2f), new Vector4(-1.4f, 2.6f, -2.4f, 2.2f) },
        new[] { new Vector4(0f, 0f, 0f, 3f), new Vector4(2f, -1f, 1.2f, 2f), new Vector4(-1.5f, 1.6f, 0.5f, 1.7f) },
        new[] { new Vector4(0f, 0f, 0f, 2.7f), new Vector4(-1.8f, 0.6f, 1.6f, 2.1f), new Vector4(1.4f, -1.4f, -1f, 1.6f), new Vector4(0.3f, 2f, -1.6f, 1.3f) },
        new[] { new Vector4(0f, 0f, 0f, 3.4f), new Vector4(2.4f, 1.2f, -1.4f, 2.2f), new Vector4(-2.2f, -0.8f, -1.2f, 2f) },
        new[] { new Vector4(0f, 0f, 0f, 2.9f), new Vector4(1.8f, 1.2f, 1.4f, 1.9f), new Vector4(-1.6f, -1.2f, 1.2f, 1.8f), new Vector4(0.2f, 0.4f, -2.4f, 1.5f) },
    };
    /// <summary>Where the last blob throws you: the ruin plateau north of the crack, towards the spire.</summary>
    private static readonly Vector3 LandingSpot = new Vector3(-55f, 0f, 233f);

    // ---------------- Boot ----------------

    private static bool hooked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { hooked = false; Instance = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Hook()
    {
        if (hooked) return;
        SceneManager.sceneLoaded += OnSceneLoaded;
        hooked = true;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != RegionTitles.WorldSceneName || FindFirstObjectByType<WaterTerrain>() != null) return;
        var go = new GameObject("Water Terrain (runtime)");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<WaterTerrain>();
    }

    private ProceduralWorld world;
    private WaterDrops drops;
    private float nextRemember;

    private void Awake() => Instance = this;

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        foreach (CisternSnail snail in FindObjectsByType<CisternSnail>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            snail.Released -= GravityWell.SnailSprayed;
        GravityWell.ReleaseBuffer();
    }

    private void Update()
    {
        if (!Built)
        {
            if (world == null) world = FindFirstObjectByType<ProceduralWorld>();
            if (world != null && world.GenerationComplete) Build();
            return;
        }
        float t = Time.time;
        // The blobs' lobes, culling and GPU upload run in WaterSystem.
        EmitStreams(Time.deltaTime);
        // Creatures born later are remembered young, as their full lifespan for the time water.
        if (t >= nextRemember) { nextRemember = t + 2f; ReverseWaterfall.RememberLifespans(); }
    }

    private void FixedUpdate()
    {
        if (!Built) return;
        float dt = Time.fixedDeltaTime;
        if (Fall != null) Fall.Step(dt);
        // The blobs' physics step runs in WaterSystem.
    }

    // ---------------- Building ----------------

    private void Build()
    {
        Built = true;
        int mask = 1 << world.TerrainLayer;
        Random.State saved = Random.state;
        Random.InitState(5521);
        ReverseWaterfall.RememberLifespans();

        drops = WaterSystem.Drops;
        // The blobs and columns of the region are grouped (each blob also carries a WaterBody describing it).
        Group = new GameObject("Crack Water Region").transform;
        Group.SetParent(transform, false);

        // The fall, its shaft and its ledges.
        Fall = ReverseWaterfall.Create(transform, FallPath, FallRadius, world, drops);
        Fall.BoreShaft(ShaftBottom, ShaftTop, ShaftRadius);
        Fall.PlanLedges(LedgeHeights, mask, 0.65f);

        // The pool on the cave floor: soft spheres sunk into the floor, only their caps show.
        Vector3 poolAt = FallPath[0] + Vector3.up * 1.5f;
        if (Physics.Raycast(FallPath[0] + Vector3.up * 8f, Vector3.down, out RaycastHit floor, 16f, mask)) poolAt = floor.point;
        Pool = GravityWell.Create(transform, "Fall Pool", poolAt, Vector3.down, new[]
        {
            new Vector4(0f, -2.5f, 0f, 3.4f), new Vector4(2.4f, -2.1f, 1.2f, 2.6f), new Vector4(-2f, -2.3f, -1.5f, 2.9f), new Vector4(0.6f, -1.9f, -2.8f, 2.2f),
        }, pool: true);

        // The blobs.
        Blobs = new GravityWell[BlobCentres.Length];
        for (int i = 0; i < BlobCentres.Length; i++)
        {
            Vector3 centre = BlobCentres[i];
            if (i == 0) centre = Ground(SouthRimSpot, mask) + Vector3.up * 4.4f;
            Blobs[i] = GravityWell.Create(Group, "Gravity Water " + (i + 1), centre, Vector3.down, BlobLobes[i]);
        }
        Landing = Ground(LandingSpot, mask) + Vector3.up * 1.2f;
        for (int i = 0; i < Blobs.Length; i++)
        {
            Vector3 to = (i + 1 < Blobs.Length ? Blobs[i + 1].Centre : Landing) - Blobs[i].Centre;
            Blobs[i].Down = to.normalized;
            if (i + 1 < Blobs.Length) Blobs[i].Next = Blobs[i + 1];
            else Blobs[i].Landing = Landing;
        }

        // Bubble Flowers by the fall's foot (crack floor) and by the pool (cave floor).
        Flowers = new[]
        {
            CopyFlower(new Vector3(-101.3f, -26f, 172.2f), mask),
            CopyFlower(new Vector3(-99.6f, -52f, 166.4f), mask),
        };

        // Cistern Snails spraying beside a blob make it grow.
        foreach (CisternSnail snail in FindObjectsByType<CisternSnail>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            snail.Released -= GravityWell.SnailSprayed;
            snail.Released += GravityWell.SnailSprayed;
        }
        Region = Blobs;
        if (UseRegionalLayout) BuildRegion(mask);
        // Each blob gets a WaterBody showing its shape and forces in the Inspector (it does not rebuild it).
        foreach (GravityWell w in Region) WaterBody.Wrap(w);
        WaterBody.Wrap(Pool);
        Random.state = saved;
        foreach (GravityWell well in GravityWell.All) well.UpdateLobes(Time.time);
        GravityWell.UploadAll();
    }

    // ---------------- Regional layout ----------------

    private readonly List<GravityWell> region = new List<GravityWell>();

    // A flowing water column between two blobs (or from the top of the fall when "from" is null): WaterStream.
    private sealed class Stream
    {
        public GravityWell from, to;
        public float rate, carry;
        public WaterStream column;
    }
    private readonly List<Stream> streams = new List<Stream>();

    private void BuildRegion(int mask)
    {
        Random.InitState(7741);
        region.Clear();
        region.AddRange(Blobs);

        // The big lakes: one round core plus lumps. The crack lake hangs inside the crack, between its walls.
        GravityWell west = Make("West Lake", new Vector3(-123f, 38f, 183f), Lumps(8f, 6, 0.7f), mask);
        GravityWell high = Make("High Lake", new Vector3(-94f, 55f, 211f), Lumps(9.5f, 7, 0.6f), mask);
        GravityWell north = Make("North Lake", new Vector3(-113f, 31f, 221f), Lumps(7f, 5, 0.8f), mask);
        GravityWell crack = Make("Crack Lake", new Vector3(-81f, -5f, 186.5f), CrackLobes(), mask, lift: false);
        Lakes = new[] { west, high, north, crack };
        foreach (GravityWell lake in Lakes) { lake.drag = 1.2f; lake.refillPerSecond = 0.03f; }

        // West path: a low blob on the west rim -> West Lake -> up -> High Lake -> out north.
        GravityWell westRim = Make("West Rim Blob", Ground(new Vector3(-131f, 0f, 160f), mask) + Vector3.up * 4.6f, Lumps(2.6f, 3, 1f), mask);
        GravityWell westStep = Make("West Step", new Vector3(-117f, 50f, 199f), Lumps(3f, 4, 1f), mask);
        GravityWell northStep = Make("North Step", new Vector3(-80f, 50f, 228f), Lumps(2.8f, 4, 1f), mask);
        PathWest = new[] { westRim, west, westStep, high, northStep };
        LandingWest = Ground(new Vector3(-86f, 0f, 238f), mask) + Vector3.up * 1.2f;
        Chain(PathWest, LandingWest);

        // Crack path: a low blob on the south rim -> down into the Crack Lake -> up and out east.
        GravityWell southRim = Make("South Rim Blob", Ground(new Vector3(-88f, 0f, 161f), mask) + Vector3.up * 4.4f, Lumps(2.4f, 3, 1f), mask);
        GravityWell rimDrop = Make("Rim Drop", new Vector3(-79f, 22f, 172f), Lumps(2.6f, 4, 1f), mask);
        GravityWell eastRise = Make("East Rise", new Vector3(-58f, 13f, 192f), Lumps(2.7f, 3, 1f), mask);
        GravityWell eastHigh = Make("East High", new Vector3(-45f, 25f, 201f), Lumps(3.2f, 4, 1f), mask);
        PathCrack = new[] { southRim, rimDrop, crack, eastRise, eastHigh };
        LandingEast = Ground(new Vector3(-38f, 0f, 158f), mask) + Vector3.up * 1.2f;
        Chain(PathCrack, LandingEast);

        // The North Lake spills into the West Lake.
        Link(north, west);

        // Loose mid blobs, each draining into the nearest lake.
        Vector3[] mids = { new Vector3(-110f, 21f, 166f), new Vector3(-66f, 45f, 199f), new Vector3(-100f, 42f, 233f), new Vector3(-128f, 22f, 205f), new Vector3(-104f, 33f, 160f) };
        float[] midSizes = { 2.2f, 2.6f, 2.4f, 1.9f, 2f };
        for (int i = 0; i < mids.Length; i++)
        {
            GravityWell mid = Make("Mid Blob " + (i + 1), mids[i], Lumps(midSizes[i], Random.Range(2, 5), 1f), mask);
            Link(mid, Nearest(mid.Centre, Lakes));
        }

        // Swarms of small satellites round the lakes and some blobs; each falls back into its parent.
        Swarm(west, 4, mask);
        Swarm(high, 5, mask);
        Swarm(north, 3, mask);
        Swarm(crack, 2, mask);
        Swarm(Blobs[1], 2, mask);
        Swarm(Blobs[4], 2, mask);
        Swarm(eastHigh, 2, mask);
        Region = region.ToArray();

        // Flowing water columns: three fed by the top of the fall, the rest between blobs.
        AddStream(null, west, 16f, 0.25f, 0.004f);
        AddStream(null, crack, 14f, -0.15f, 0.004f);
        AddStream(null, high, 12f, 0.1f, 0.004f);
        AddStream(north, west, 10f, 0.2f, 0f);
        AddStream(west, westStep, 6f, 0.15f, 0f);
        AddStream(high, Blobs[4], 8f, 0.2f, 0f);
        AddStream(rimDrop, crack, 10f, 0.15f, 0f);
        AddStream(crack, eastRise, 7f, 0.2f, 0f);
        AddStream(Blobs[3], crack, 6f, 0.1f, 0f);
        AddStream(high, northStep, 5f, 0.25f, 0f);
    }

    private GravityWell Make(string name, Vector3 centre, Vector4[] lobes, int mask, bool lift = true)
    {
        // Lifted out of the rock if its core would sit in it.
        for (int k = 0; lift && k < 12 && Physics.CheckSphere(centre, lobes[0].w * 0.8f, mask); k++) centre += Vector3.up * 2f;
        GravityWell well = GravityWell.Create(Group, name, centre, Vector3.down, lobes);
        region.Add(well);
        return well;
    }

    // A round core of radius r with lumps on it; flatten < 1 keeps the lumps nearer the middle height.
    private static Vector4[] Lumps(float r, int count, float flatten)
    {
        var l = new Vector4[count];
        l[0] = new Vector4(0f, 0f, 0f, r);
        for (int i = 1; i < count; i++)
        {
            Vector3 dir = Random.onUnitSphere;
            dir.y *= flatten;
            Vector3 off = dir.normalized * r * Random.Range(0.5f, 0.95f);
            l[i] = new Vector4(off.x, off.y, off.z, r * Random.Range(0.38f, 0.72f));
        }
        return l;
    }

    // Lobes laid along the crack between its walls (the crack runs east-north-east here), two hanging below.
    private static Vector4[] CrackLobes()
    {
        Vector3 along = new Vector3(0.96f, 0f, 0.28f);
        float[] at = { 0f, -6f, 6f, -11f, 11f };
        float[] size = { 6f, 5.5f, 5.5f, 4.4f, 4.6f };
        var l = new Vector4[at.Length + 2];
        for (int i = 0; i < at.Length; i++)
        {
            Vector3 o = along * at[i] + Vector3.up * Random.Range(-1f, 1f);
            l[i] = new Vector4(o.x, o.y, o.z, size[i]);
        }
        l[at.Length] = new Vector4(-3f, -6f, -0.5f, 3.4f);
        l[at.Length + 1] = new Vector4(5f, -5.5f, 1f, 3f);
        return l;
    }

    // Each blob of a path pulls towards the next one; the last throws you onto the landing.
    private static void Chain(GravityWell[] path, Vector3 landing)
    {
        for (int i = 0; i < path.Length; i++)
        {
            if (i + 1 < path.Length) Link(path[i], path[i + 1]);
            else { path[i].Down = (landing - path[i].Centre).normalized; path[i].Landing = landing; }
        }
    }

    private static void Link(GravityWell from, GravityWell to)
    {
        from.Down = (to.Centre - from.Centre).normalized;
        from.Next = to;
    }

    private static GravityWell Nearest(Vector3 p, GravityWell[] wells)
    {
        GravityWell best = wells[0];
        foreach (GravityWell w in wells)
            if ((w.Centre - p).sqrMagnitude < (best.Centre - p).sqrMagnitude) best = w;
        return best;
    }

    // Small blobs scattered round a parent at irregular distances, kept off rock, off the fall and off each other.
    private void Swarm(GravityWell parent, int count, int mask)
    {
        parent.UpdateLobes(0f);
        int made = 0;
        for (int tries = 0; made < count && tries < count * 30; tries++)
        {
            float r = Random.Range(0.55f, 1.7f);
            Vector3 dir = Random.onUnitSphere;
            dir.y = dir.y * 0.8f + 0.25f;
            Vector3 c = parent.Centre + dir.normalized * (parent.BoundRadius + r * 2f + Random.Range(1.5f, 8f));
            if (Physics.CheckSphere(c, r * 2f + 0.8f, mask)) continue;
            if (NearFall(c, r * 2f + 3f)) continue;
            bool clear = true;
            foreach (GravityWell w in region)
                if (Vector3.Distance(w.Centre, c) < w.BoundRadius + r * 2f + 1.2f) { clear = false; break; }
            if (!clear) continue;
            int lobes = Random.value < 0.5f ? 1 : Random.Range(2, 4);
            GravityWell sat = GravityWell.Create(Group, parent.name + " Satellite " + (made + 1), c, Vector3.down, Lumps(r, lobes, 1f));
            sat.UpdateLobes(0f);
            region.Add(sat);
            Link(sat, parent);
            made++;
        }
    }

    private static bool NearFall(Vector3 p, float distance)
    {
        for (int i = 0; i + 1 < FallPath.Length; i++)
        {
            Vector3 a = FallPath[i], ab = FallPath[i + 1] - a;
            float u = Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
            if (Vector3.Distance(p, a + ab * u) < distance) return true;
        }
        return false;
    }

    // rate = how much flows (thicker column); sag = how far it bows along the source's gravity (share of its length);
    // carry = fill the target gains per second per unit of rate (the fall feeding a lake).
    private void AddStream(GravityWell from, GravityWell to, float rate, float sag, float carry)
    {
        if (to == null) return;
        Vector3 a = from != null ? from.Centre : FallPath[FallPath.Length - 1];
        Vector3 b = to.Centre;
        Vector3 dir = (b - a).normalized;
        float length = Vector3.Distance(a, b);
        // Start and end a little inside each surface, so the column comes out of the water and goes into it.
        Vector3 start = from != null ? a + dir * from.BoundRadius * 0.55f : a;
        Vector3 end = b - dir * to.BoundRadius * 0.55f;
        Vector3 down = from != null ? from.Down : Vector3.up;
        Vector3 bend = (start + end) * 0.5f + down * length * sag;
        string name = "Water Stream " + (from != null ? from.name : "Fall") + " -> " + to.name;
        WaterStream column = WaterStream.Create(Group, name, from, to, start, bend, end, 0.16f + rate * 0.013f);
        streams.Add(new Stream { from = from, to = to, rate = rate, carry = carry, column = column });
    }

    private void EmitStreams(float dt)
    {
        float time = Time.time;
        foreach (Stream s in streams)
        {
            if (s.carry > 0f) s.to.fill = Mathf.Min(1f, s.to.fill + s.carry * s.rate * dt);
            if (s.column != null) s.column.Spray(drops, time);
        }
    }

    private static Vector3 Ground(Vector3 spot, int mask)
    {
        Vector3 from = new Vector3(spot.x, 70f, spot.z);
        return Physics.Raycast(from, Vector3.down, out RaycastHit hit, 160f, mask) ? hit.point : new Vector3(spot.x, 10f, spot.z);
    }

    // A copy of a Bubble Flower already in the scene, stood on the rock under a point.
    private BubbleFlower CopyFlower(Vector3 near, int mask)
    {
        BubbleFlower source = null;
        foreach (BubbleFlower f in FindObjectsByType<BubbleFlower>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (f != null && !f.IsDead && !f.IsCarried) { source = f; break; }
        if (source == null) return null;
        Vector3 at = near;
        if (Physics.Raycast(near, Vector3.down, out RaycastHit hit, 20f, mask)) at = hit.point + Vector3.up * 0.05f;
        BubbleFlower copy = Instantiate(source, at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), transform);
        copy.name = "Bubble Flower (fall)";
        // The ground is already built; the settle ray from 20 m up would find the crack floor over the cave.
        if (copy.TryGetComponent(out SettleWhenGroundReady settle)) DestroyImmediate(settle);
        copy.gameObject.SetActive(true);
        copy.ConfigureGroundEmission(true, new Vector2(4f, 7f));
        return copy;
    }
}
