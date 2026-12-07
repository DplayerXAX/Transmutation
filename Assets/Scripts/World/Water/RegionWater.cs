using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Water in the regions of Scene_World, built with the generic WaterBody / WaterRegion (World/Water), 2026-11-30:
///   1. Sky Fall: a big reverse waterfall rising from the flower field's east side, winding up the west side of the
///      crystal sky island and curling over its edge into a lip pool and a shallow lake on top. Four gravity blobs
///      peel off along the way on thin columns. Routes up: a bubble from a Bubble Flower at its foot is carried up
///      the flow into the lip pool (the player inside is taken into the water), or hop blob to blob (each throws you
///      to the next, the last into the lip pool). Since 2026-12-05 the foot is a spring pool on a stone of the sky
///      climb (FallFromSpring), not the field.
///   2. Basin Lake: a small lake in the lowest hollow of the mushroom basin (level found from the ground).
///   3. Slope Cluster: a WaterRegion of hanging blobs over the flower slope's west side.
/// Around each, decor in three layers (like Big Walk): near (crystal shards, blue-teal flower clusters at the water's
/// edge), mid (icy bone ribcages the water passes through, an arch, rocks to climb), far (a giant vertebra arc and
/// a tall crystal spire that read from far away). Time-blue: translucent icy bone (BoneComb), refracting crystal
/// (ArtDirection/Crystal), teal flora (Landmarks/Flora). Decor is merged into one mesh per material per site; only
/// the rocks and ribcages get colliders.
/// Added by itself when Scene_World loads, like WaterTerrain (the scene file is not changed); built once the terrain
/// is complete, everything placed from rays against the finished ground. All under the group "Region Water".
/// RegionWater.Enabled = false leaves it out.
/// </summary>
public sealed class RegionWater : MonoBehaviour
{
    public static bool Enabled = true;
    public static RegionWater Instance { get; private set; }
    /// <summary>A scene without the generated world that still gets the Sky Fall, alone (the sky climb test scene,
    /// Editor/SkyClimbTestScene): the fall is built from rays against that scene's baked ground and island.</summary>
    public const string SkyFallOnlyScene = "Scene_SkyClimbTest";

    // ---------------- Layout (world metres) ----------------

    /// <summary>Foot of the sky fall: flower field, east side, outside the island's shadow.</summary>
    public static readonly Vector2 FallFoot = new Vector2(-64f, 52f);
    /// <summary>
    /// Since 2026-12-05 (Daniel picked option A) the fall no longer reaches the field: it rises from a pool on the
    /// "Spring" stone of the sky climb (Editor/SkyClimbLevel, branch off Rest 3), so it carries players only once they
    /// have climbed half way. The island lip is still found from FallFoot, so the top of the fall is where it was.
    /// False brings back the fall from the field with its two Bubble Flowers.
    /// </summary>
    public static bool FallFromSpring = true;
    public static readonly Vector3 FallSpring = new Vector3(-60f, 57.2f, 31.2f);
    /// <summary>
    /// Since 2026-12-07 (sky climb layout 2) the fall carries the player only one stretch: from the Spring to this
    /// stone of the climb, where it tosses them off (WaterBody.setDown, FallLift); the rim arc to the altar is walked.
    /// Bubbles and creatures still go all the way to the lip pool. Empty = the player is carried to the top as before.
    /// </summary>
    public static string FallSetDownStone = "Sky Climb — Rest 4";
    /// <summary>Slope cluster centre (x, z) and height above the ground.</summary>
    public static readonly Vector2 SlopeCluster = new Vector2(-112f, 18f);
    public const float SlopeClusterHeight = 13f;

    public Vector3 FallBase { get; private set; }
    public Vector3 IslandLip { get; private set; }
    public WaterBody Fall { get; private set; }
    public WaterBody LipPool { get; private set; }
    public WaterBody BasinLake { get; private set; }
    public readonly List<WaterBody> Peels = new List<WaterBody>();
    public readonly List<string> Notes = new List<string>();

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
        bool fallOnly = scene.name == SkyFallOnlyScene;
        if (!Enabled || (scene.name != RegionTitles.WorldSceneName && !fallOnly) || FindFirstObjectByType<RegionWater>() != null) return;
        var go = new GameObject("Region Water");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<RegionWater>().skyFallOnly = fallOnly;
    }

    private ProceduralWorld world;
    private bool started, skyFallOnly;
    private int mask;

    private void Awake() => Instance = this;
    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        foreach (Material m in materials) if (m != null) Destroy(m);
    }

    private void Update()
    {
        if (started) return;
        if (skyFallOnly)
        {
            // No generated world here: the ground is already there (layer 7, like the world's chunks).
            if (Time.timeSinceLevelLoad < 0.5f) return;
            started = true;
            mask = (1 << 7) | 1;
            Random.State saved = Random.state;
            Random.InitState(9031);
            BuildSkyFall(Group("Sky Fall"));
            Random.state = saved;
            return;
        }
        if (world == null) world = FindFirstObjectByType<ProceduralWorld>();
        if (world == null || !world.GenerationComplete) return;
        started = true;
        mask = (1 << world.TerrainLayer) | 1;
        StartCoroutine(Build());
    }

    private IEnumerator Build()
    {
        Random.State saved = Random.state;
        Random.InitState(9031);
        Transform skyFall = Group("Sky Fall"), basin = Group("Basin Lake"), slope = Group("Slope Cluster");
        BuildSkyFall(skyFall);
        BuildBasinLake(basin);
        BuildSlopeCluster(slope);
        CopyFlowers(skyFall);
        Random.state = saved;
        // The water bodies build in their Start; decor waits for them, so it can stay clear of the water.
        yield return null;
        yield return null;
        Random.InitState(9032);
        DecorSkyFall(skyFall);
        DecorBasin(basin);
        DecorSlope(slope);
        foreach (Transform g in new[] { skyFall, basin, slope }) MergeDecor(g);
        Random.state = saved;
    }

    private Transform Group(string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(transform, false);
        return t;
    }

    // ---------------- Ground ----------------

    // Highest ground under (x, z) below "from" (the island is skipped by starting under it where needed).
    private bool Ground(Vector2 xz, float from, out RaycastHit hit) =>
        Physics.Raycast(new Vector3(xz.x, from, xz.y), Vector3.down, out hit, from + 120f, mask, QueryTriggerInteraction.Ignore);

    private bool Blocked(Vector3 p, float r) => Physics.CheckSphere(p, r, mask, QueryTriggerInteraction.Ignore);

    // ---------------- 1. Sky fall ----------------

    private void BuildSkyFall(Transform group)
    {
        if (!Ground(FallFoot, 70f, out RaycastHit foot)) { Notes.Add("sky fall: no ground at the foot"); return; }
        FallBase = foot.point;
        // The island's edge: walk from the foot towards the island centre until a ray from high up lands on it.
        Vector2 island = new Vector2(WorldMapTerrain.IslandOffset.x, WorldMapTerrain.IslandOffset.z);
        Vector2 dir2 = (island - FallFoot).normalized;
        bool found = false;
        RaycastHit top = default;
        for (float d = 0f; d < 160f; d += 1.5f)
        {
            Vector2 at = FallFoot + dir2 * d;
            // A stone of the sky climb over the foot is not the island (Rest 4 hangs close to this line since layout 2).
            if (Ground(at, 240f, out top) && top.point.y > FallBase.y + 40f && !top.collider.name.StartsWith("Sky Climb")) { found = true; break; }
        }
        if (!found) { Notes.Add("sky fall: island edge not found"); return; }
        Vector3 inward = new Vector3(dir2.x, 0f, dir2.y);
        Vector3 side = Vector3.Cross(Vector3.up, inward);
        IslandLip = top.point;
        Vector3 start = FallFromSpring ? FallSpring : FallBase;
        Vector3 rise = IslandLip - start;

        // The curve: winding up outside the island, then over the lip into the pool.
        var pts = new List<Vector3> { start + Vector3.down * 1.5f };
        const int N = 9;
        for (int i = 1; i <= N; i++)
        {
            float f = i / (float)(N + 1);
            Vector3 p = start + new Vector3(rise.x, 0f, rise.z) * (f * 0.75f) + Vector3.up * rise.y * Mathf.Pow(f, 0.85f)
                        + side * Mathf.Sin(f * 7.5f) * 7f * (1f - f) - inward * 6f * Mathf.Sin(f * Mathf.PI);
            // Kept off rock (the island's flank): pushed back out.
            for (int k = 0; k < 12 && Blocked(p, 2.5f); k++) p -= inward * 2.5f;
            pts.Add(p);
        }
        pts.Add(IslandLip - inward * 4f + Vector3.up * 5f);
        Vector3 poolCentre = IslandLip + inward * 3.5f + Vector3.up * 1.2f;
        pts.Add(poolCentre + Vector3.up * 0.5f);

        Fall = Body(group, "Sky Fall (reverse waterfall)", WaterBody.Shape.Fall, start);
        Fall.points = Local(Fall.transform, pts);
        Fall.columnRadius = 1.3f;
        Fall.flowSpeed = 4.5f;
        Fall.gravityMode = WaterBody.GravityMode.None;
        Fall.timeDirection = -0.6f;            // time water, like the crack's fall: creatures grow younger in it
        Fall.clarity = 0.75f; Fall.tintDepth = 6f;
        GameObject balcony = FallFromSpring && !string.IsNullOrEmpty(FallSetDownStone) ? GameObject.Find(FallSetDownStone) : null;
        if (balcony != null)
        {
            Transform down = new GameObject("Sky Fall set-down").transform;
            down.SetParent(group, false);
            down.position = balcony.transform.position + Vector3.up * 1.1f;   // a stone's position is the middle of its top
            Fall.setDown = down;
            float best = float.MaxValue;
            for (float u = 0f; u <= 1f; u += 0.01f) best = Mathf.Min(best, Vector3.Distance(PointOn(pts, u), down.position));
            Notes.Add($"sky fall: sets the player down on {balcony.name}, {best:0.0} m from the flow");
        }

        // Lip pool (catches the bubble ride) and a shallow lake on the island top beyond it.
        LipPool = Body(group, "Sky Fall Lip Pool", WaterBody.Shape.Blob, poolCentre);
        LipPool.lobes = new List<Vector4> { new Vector4(0f, 0f, 0f, 3.6f), new Vector4(2.4f, -0.8f, 1.2f, 2.4f), new Vector4(-1.8f, -1f, -1.6f, 2.2f), new Vector4(0.5f, -1.6f, 2.6f, 1.9f) };
        LipPool.buoyancy = 1.05f; LipPool.drag = 2f;
        if (Ground(new Vector2(IslandLip.x + inward.x * 11f, IslandLip.z + inward.z * 11f), 240f, out RaycastHit lakeGround) && lakeGround.point.y > FallBase.y + 40f)
        {
            WaterBody lake = Body(group, "Sky Fall Top Lake", WaterBody.Shape.Lake, lakeGround.point + Vector3.up * 0.6f);
            lake.lakeRadius = 7f; lake.lakeDepth = 2.5f; lake.tintDepth = 5f;
        }

        if (FallFromSpring)
        {
            // The spring: a shallow pool sunk in the stone top, the fall rising out of its middle.
            WaterBody spring = Body(group, "Sky Fall Spring", WaterBody.Shape.Blob, FallSpring + Vector3.up * 0.4f);
            spring.lobes = new List<Vector4> { new Vector4(0f, 0f, 0f, 2.2f), new Vector4(1.4f, -0.3f, 0.6f, 1.5f), new Vector4(-1.1f, -0.4f, -0.9f, 1.4f) };
            spring.tintDepth = 5f;
        }

        // Blobs peeling off on thin columns; hop from one to the next, the last throws you into the lip pool.
        float[] at_ = { 0.28f, 0.47f, 0.64f, 0.8f };
        WaterBody previous = null;
        for (int i = 0; i < at_.Length; i++)
        {
            Vector3 on = PointOn(pts, at_[i]);
            Vector3 off = (i % 2 == 0 ? side : -side) * Random.Range(8f, 12f) - inward * Random.Range(2f, 6f) + Vector3.up * Random.Range(-2f, 3f);
            Vector3 c = on + off;
            for (int k = 0; k < 10 && Blocked(c, 4f); k++) c -= inward * 2f;
            float r = Random.Range(2f, 3.4f);
            WaterBody blob = Body(group, "Sky Fall Blob " + (i + 1), WaterBody.Shape.Blob, c);
            blob.lobes = Lumps(r, Random.Range(2, 5));
            blob.tintDepth = 10f;
            Peels.Add(blob);
            WaterBody column = Body(group, "Sky Fall Stream " + (i + 1), WaterBody.Shape.Column, on);
            Vector3 mid = (on + c) * 0.5f + Vector3.down * Vector3.Distance(on, c) * 0.18f;
            column.points = Local(column.transform, new List<Vector3> { on, mid, c });
            column.columnRadius = 0.3f; column.flowSpeed = 4f; column.gravityMode = WaterBody.GravityMode.None;
            column.clarity = 0.75f; column.tintDepth = 4f;
            if (previous != null) Link(previous, blob);
            previous = blob;
        }
        if (previous != null) Link(previous, LipPool);
        // The lowest blob can be reached from the ground: a jump off the rock beside the foot.
        Notes.Add($"sky fall: foot {FallBase}, lip {IslandLip}, {pts.Count} points, {Peels.Count} blobs");
    }

    private static void Link(WaterBody from, WaterBody to)
    {
        from.gravityMode = WaterBody.GravityMode.Direction;
        from.gravityDirection = (to.transform.position - from.transform.position).normalized;
        from.next = to;
    }

    private static Vector3 PointOn(List<Vector3> pts, float u)
    {
        float f = Mathf.Clamp01(u) * (pts.Count - 1);
        int i = Mathf.Min(pts.Count - 2, Mathf.FloorToInt(f));
        return Vector3.Lerp(pts[i], pts[i + 1], f - i);
    }

    // ---------------- 2. Basin lake ----------------

    private void BuildBasinLake(Transform group)
    {
        Vector2 c = WorldMapTerrain.MushroomCentre;
        // The lowest ground in the middle part of the basin.
        Vector3 low = Vector3.zero;
        bool any = false;
        for (float x = -42f; x <= 42f; x += 6f)
        for (float z = -42f; z <= 42f; z += 6f)
        {
            if (x * x + z * z > 42f * 42f) continue;
            if (!Ground(c + new Vector2(x, z), 40f, out RaycastHit h)) continue;
            if (!any || h.point.y < low.y) { low = h.point; any = true; }
        }
        if (!any) { Notes.Add("basin lake: no ground"); return; }
        // Grow the water to the largest ring that is still higher than the level all round (a real hollow).
        float level = low.y + 1.4f, radius = 0f;
        for (float r = 2f; r <= 12f; r += 1f)
        {
            bool closed = true;
            for (int k = 0; k < 16 && closed; k++)
            {
                float a = k / 16f * Mathf.PI * 2f;
                Vector2 q = new Vector2(low.x + Mathf.Cos(a) * r, low.z + Mathf.Sin(a) * r);
                if (Ground(q, 40f, out RaycastHit h)) closed = h.point.y >= level - 0.05f;
            }
            if (!closed) break;
            radius = r;
        }
        if (radius < 3f) { level = low.y + 0.8f; radius = 4f; }
        BasinLake = Body(group, "Basin Lake", WaterBody.Shape.Lake, new Vector3(low.x, level, low.z));
        BasinLake.lakeRadius = radius + 2f;   // the rim hides under the rock
        BasinLake.lakeDepth = level - low.y + 0.5f;
        BasinLake.tintDepth = 4f;
        Notes.Add($"basin lake: at {BasinLake.transform.position}, radius {BasinLake.lakeRadius:0}, deepest {level - low.y:0.0} m");
    }

    // ---------------- 3. Slope cluster ----------------

    private void BuildSlopeCluster(Transform group)
    {
        if (!Ground(SlopeCluster, 70f, out RaycastHit h)) { Notes.Add("slope cluster: no ground"); return; }
        var go = new GameObject("Slope Cluster (water region)");
        go.transform.SetParent(group, false);
        go.transform.position = h.point + Vector3.up * SlopeClusterHeight;
        go.SetActive(false);   // settings first, then Start scatters it
        WaterRegion region = go.AddComponent<WaterRegion>();
        region.size = new Vector3(34f, 10f, 28f);
        region.blobs = 10;
        region.bigOnes = 1;
        region.bigRadius = new Vector2(4f, 5.5f);
        region.smallRadius = new Vector2(0.6f, 2f);
        region.columns = 0.4f;
        region.seed = 4471;
        region.rock = mask;
        go.SetActive(true);
        Notes.Add($"slope cluster: centre {go.transform.position}");
    }

    // ---------------- Bodies ----------------

    private static WaterBody Body(Transform parent, string name, WaterBody.Shape shape, Vector3 at)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = at;
        WaterBody b = go.AddComponent<WaterBody>();
        b.shape = shape;
        return b;
    }

    private static List<Vector3> Local(Transform t, List<Vector3> world)
    {
        var l = new List<Vector3>(world.Count);
        foreach (Vector3 p in world) l.Add(t.InverseTransformPoint(p));
        return l;
    }

    private static List<Vector4> Lumps(float r, int count)
    {
        var l = new List<Vector4> { new Vector4(0f, 0f, 0f, r) };
        for (int i = 1; i < count; i++)
        {
            Vector3 off = Random.onUnitSphere * r * Random.Range(0.5f, 0.95f);
            l.Add(new Vector4(off.x, off.y, off.z, r * Random.Range(0.4f, 0.7f)));
        }
        return l;
    }

    // Two Bubble Flowers at the fall's foot (copies of one in the scene): their bubbles are caught by the flow.
    private void CopyFlowers(Transform group)
    {
        if (Fall == null || FallFromSpring) return;   // the spring stone has its own flower, saved in the scene
        BubbleFlower source = null;
        foreach (BubbleFlower f in FindObjectsByType<BubbleFlower>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (f != null && !f.IsDead && !f.IsCarried) { source = f; break; }
        if (source == null) { Notes.Add("no Bubble Flower to copy"); return; }
        for (int i = 0; i < 2; i++)
        {
            float a = i * 2.6f + 0.7f;
            Vector2 xz = new Vector2(FallBase.x + Mathf.Cos(a) * 3.2f, FallBase.z + Mathf.Sin(a) * 3.2f);
            if (!Ground(xz, FallBase.y + 20f, out RaycastHit h)) continue;
            BubbleFlower copy = Instantiate(source, h.point + Vector3.up * 0.05f, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), group);
            copy.name = "Bubble Flower (sky fall)";
            if (copy.TryGetComponent(out SettleWhenGroundReady settle)) DestroyImmediate(settle);
            copy.gameObject.SetActive(true);
            copy.ConfigureGroundEmission(true, new Vector2(4f, 7f));
        }
    }

    // ---------------- Decor ----------------

    private readonly List<Material> materials = new List<Material>();
    private Material ice, crystal, flora, rock;
    // Pieces gathered per site and material, merged at the end. Collide = gets a mesh collider.
    private struct Piece { public Mesh mesh; public Matrix4x4 matrix; public Material material; public bool collide; }
    private readonly Dictionary<Transform, List<Piece>> pieces = new Dictionary<Transform, List<Piece>>();
    private readonly List<Vector3> taken = new List<Vector3>();

    private void Materials()
    {
        if (ice != null) return;
        Shader comb = Shader.Find("Capstone/Landmarks/BoneComb");
        Shader glass = Shader.Find("Capstone/ArtDirection/Crystal");
        Shader plant = Shader.Find("Capstone/Landmarks/Flora");
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        ice = new Material(comb != null ? comb : lit) { name = "Region ice bone" };
        ice.SetColor("_Body", new Color(0.1f, 0.38f, 0.95f, 0.22f));
        ice.SetColor("_Rim", new Color(0.6f, 0.95f, 1f, 1f));
        ice.SetColor("_Core", new Color(0.8f, 0.95f, 1f, 1f));
        ice.SetFloat("_CombRows", 60f);
        crystal = new Material(glass != null ? glass : lit) { name = "Region crystal" };
        crystal.SetColor("_Tint", new Color(0.72f, 0.9f, 1f, 1f));
        crystal.SetFloat("_GlowAmount", 1.2f);
        crystal.SetFloat("_Dispersion", 0.8f);
        flora = new Material(plant != null ? plant : lit) { name = "Region teal flora" };
        flora.SetColor("_FringeColor", new Color(0.3f, 0.95f, 1f, 1f));
        flora.SetFloat("_FringeStrength", 0.6f);
        if (flora.HasProperty("_BaseColor")) flora.SetColor("_BaseColor", new Color(0.1f, 0.55f, 0.62f));
        if (flora.HasProperty("_Color")) flora.SetColor("_Color", new Color(0.1f, 0.55f, 0.62f));
        // Rocks match the line terrain.
        foreach (MeshRenderer r in world.GetComponentsInChildren<MeshRenderer>())
            if (r.gameObject.layer == world.TerrainLayer && r.sharedMaterial != null) { rock = r.sharedMaterial; break; }
        if (rock == null) rock = new Material(lit) { name = "Region rock" };
        materials.Add(ice); materials.Add(crystal); materials.Add(flora);
        if (rock.name == "Region rock") materials.Add(rock);
    }

    private readonly Dictionary<string, Mesh> shapes = new Dictionary<string, Mesh>();

    private Mesh Shape(DecorShapes.Shape shape, int variant)
    {
        string key = shape + "_" + variant;
        if (shapes.TryGetValue(key, out Mesh m)) return m;
        DecorMesh d = DecorShapes.Build(shape, 9100 + variant * 104729 + (int)shape * 1299709);
        var uvs = new List<Vector2>(d.lengths.Count);
        foreach (float l in d.lengths) uvs.Add(new Vector2(l, variant / 8f));
        m = new Mesh { name = "Region " + key, hideFlags = HideFlags.DontSave };
        m.SetVertices(d.vertices); m.SetNormals(d.normals); m.SetUVs(0, uvs); m.SetTriangles(d.triangles, 0);
        m.RecalculateBounds();
        shapes[key] = m;
        return m;
    }

    private void Add(Transform site, Mesh mesh, Vector3 at, Quaternion rot, float scale, Material mat, bool collide)
    {
        if (!pieces.TryGetValue(site, out List<Piece> list)) pieces[site] = list = new List<Piece>();
        list.Add(new Piece { mesh = mesh, matrix = Matrix4x4.TRS(at, rot, Vector3.one * scale), material = mat, collide = collide });
    }

    // A free spot on the ground near a centre: off the water, off other decor, not in rock.
    private bool Spot(Vector3 centre, float minR, float maxR, float clearance, float spacing, out RaycastHit hit)
    {
        for (int tries = 0; tries < 24; tries++)
        {
            float a = Random.value * Mathf.PI * 2f, r = Mathf.Lerp(minR, maxR, Mathf.Sqrt(Random.value));
            Vector2 xz = new Vector2(centre.x + Mathf.Cos(a) * r, centre.z + Mathf.Sin(a) * r);
            if (!Ground(xz, centre.y + 30f, out hit)) continue;
            if (Mathf.Abs(hit.point.y - centre.y) > 25f || hit.normal.y < 0.55f) continue;
            if (WaterSystem.Sample(hit.point + Vector3.up * 0.5f, clearance).volume != null) continue;
            bool free = true;
            foreach (Vector3 t in taken) if ((t - hit.point).sqrMagnitude < spacing * spacing) { free = false; break; }
            if (!free) continue;
            taken.Add(hit.point);
            return true;
        }
        hit = default;
        return false;
    }

    private static Quaternion OnGround(RaycastHit h, float lean = 0.3f) =>
        Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, h.normal), lean) * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

    // Near: crystal shard clusters and teal flower clusters by the water, in small loose vignettes.
    private void Near(Transform site, Vector3 centre, float minR, float maxR, int groups)
    {
        for (int g = 0; g < groups; g++)
        {
            if (!Spot(centre, minR, maxR, 1.2f, 5f, out RaycastHit h)) continue;
            bool crystals = Random.value < 0.45f;
            int n = Random.Range(2, 5);
            for (int i = 0; i < n; i++)
            {
                Vector3 p = h.point + new Vector3(Random.Range(-1.6f, 1.6f), 0f, Random.Range(-1.6f, 1.6f));
                if (!Ground(new Vector2(p.x, p.z), p.y + 4f, out RaycastHit q)) continue;
                if (crystals) Add(site, Shape(DecorShapes.Shape.Shards, Random.Range(0, 6)), q.point - q.normal * 0.15f, OnGround(q, 0.6f), Random.Range(0.8f, 1.8f), crystal, false);
                else
                {
                    DecorShapes.Shape s = Random.value < 0.5f ? DecorShapes.Shape.Fronds : (Random.value < 0.5f ? DecorShapes.Shape.Flower : DecorShapes.Shape.Polyps);
                    Add(site, Shape(s, Random.Range(0, 6)), q.point - q.normal * 0.05f, OnGround(q, 0.8f), Random.Range(0.7f, 1.4f), flora, false);
                }
            }
        }
    }

    // Mid: a climbable rock heap.
    private void Rocks(Transform site, Vector3 centre, float minR, float maxR, int count)
    {
        for (int i = 0; i < count; i++)
        {
            if (!Spot(centre, minR, maxR, 2f, 7f, out RaycastHit h)) continue;
            Add(site, Shape(DecorShapes.Shape.Cairn, Random.Range(0, 6)), h.point - Vector3.up * 0.4f, OnGround(h, 0.4f), Random.Range(2.2f, 3.6f), rock, true);
        }
    }

    // Mid: an arch over a way past the water.
    private void Arch(Transform site, Vector3 at, Vector3 across, float scale)
    {
        if (!Ground(new Vector2(at.x, at.z), at.y + 20f, out RaycastHit h)) return;
        Quaternion rot = Quaternion.LookRotation(Vector3.ProjectOnPlane(across, Vector3.up).normalized, Vector3.up);
        Add(site, Shape(DecorShapes.Shape.Arch, Random.Range(0, 6)), h.point - Vector3.up * 0.6f, rot, scale, crystal, false);
    }

    // Mid / far: an icy bone ribcage: a curved spine of vertebrae with ribs hooping down to the ground on both sides.
    // The water passes through its middle. Colliders on (it is an obstacle).
    private void Ribcage(Transform site, Vector3 centre, Vector3 along, float size, bool collide)
    {
        along = Vector3.ProjectOnPlane(along, Vector3.up).normalized;
        if (along.sqrMagnitude < 0.01f) along = Vector3.forward;
        Vector3 side = Vector3.Cross(Vector3.up, along);
        var tubes = new TubeBuilder();
        int ribs = Random.Range(5, 8);
        var spine = new List<Vector3>();
        for (int i = 0; i <= 12; i++)
        {
            float u = i / 12f;
            spine.Add(centre + along * (u - 0.5f) * size * 1.6f + Vector3.up * (size * (0.9f + 0.15f * Mathf.Sin(u * Mathf.PI)) - size * 0.25f * u));
        }
        tubes.Tube(spine, size * 0.05f, size * 0.035f);
        // Vertebrae: short fat rings along the spine.
        for (int i = 1; i < spine.Count - 1; i++)
        {
            Vector3 t = (spine[i + 1] - spine[i - 1]).normalized;
            tubes.Tube(new List<Vector3> { spine[i] - t * size * 0.03f, spine[i] + t * size * 0.03f }, size * 0.09f, size * 0.09f);
        }
        for (int r = 0; r < ribs; r++)
        {
            float u = 0.15f + 0.7f * r / (ribs - 1f);
            Vector3 root = PointOn(spine, u);
            float span = size * (0.55f + 0.25f * Mathf.Sin(u * Mathf.PI)) * Random.Range(0.9f, 1.1f);
            for (int s = -1; s <= 1; s += 2)
            {
                var rib = new List<Vector3>();
                for (int k = 0; k <= 10; k++)
                {
                    float v = k / 10f;
                    // Out and down, curling in a little at the tip.
                    Vector3 p = root + side * s * span * Mathf.Sin(v * Mathf.PI * 0.62f) - Vector3.up * (root.y - centre.y + 0.3f) * v * v
                                + along * size * 0.08f * v;
                    rib.Add(p);
                }
                tubes.Tube(rib, size * 0.035f, size * 0.015f);
            }
        }
        Mesh mesh = tubes.ToMesh("Region ribcage");
        Add(site, mesh, Vector3.zero, Quaternion.identity, 1f, ice, collide);
    }

    // Far: a giant vertebra arc (a curve of big vertebrae) leaping over the place.
    private void VertebraArc(Transform site, Vector3 a, Vector3 b, float height, float size)
    {
        var tubes = new TubeBuilder();
        var line = new List<Vector3>();
        for (int i = 0; i <= 16; i++)
        {
            float u = i / 16f;
            line.Add(Vector3.Lerp(a, b, u) + Vector3.up * height * Mathf.Sin(u * Mathf.PI));
        }
        tubes.Tube(line, size * 0.25f, size * 0.25f);
        for (int i = 1; i < line.Count - 1; i++)
        {
            Vector3 t = (line[i + 1] - line[i - 1]).normalized;
            Vector3 n = Vector3.Cross(t, Vector3.Cross(Vector3.up, t)).normalized;
            tubes.Tube(new List<Vector3> { line[i] - t * size * 0.2f, line[i] + t * size * 0.2f }, size * 0.6f, size * 0.55f);
            // A spine fin on each vertebra.
            tubes.Tube(new List<Vector3> { line[i], line[i] + n * size * 1.4f }, size * 0.18f, size * 0.03f);
        }
        Add(site, tubes.ToMesh("Region vertebra arc"), Vector3.zero, Quaternion.identity, 1f, ice, false);
    }

    // Far: a tall crystal spire made of stacked obelisk shards.
    private void Spire(Transform site, Vector3 at, float height)
    {
        if (!Ground(new Vector2(at.x, at.z), at.y + 30f, out RaycastHit h)) return;
        for (int i = 0; i < 4; i++)
        {
            Vector3 p = h.point + new Vector3(Random.Range(-2f, 2f), -0.5f, Random.Range(-2f, 2f));
            Quaternion rot = Quaternion.Euler(Random.Range(-10f, 10f), Random.Range(0f, 360f), Random.Range(-10f, 10f));
            Add(site, Shape(DecorShapes.Shape.Obelisk, i), p, rot, height * (i == 0 ? 1f : Random.Range(0.4f, 0.7f)) / 6f, crystal, false);
        }
    }

    private void DecorSkyFall(Transform site)
    {
        if (Fall == null) return;
        Materials();
        Vector3 foot = FallBase;
        Vector2 island = new Vector2(WorldMapTerrain.IslandOffset.x, WorldMapTerrain.IslandOffset.z);
        Vector3 inward = new Vector3(island.x - foot.x, 0f, island.y - foot.z).normalized;
        Vector3 side = Vector3.Cross(Vector3.up, inward);
        // Nothing at the foot in the flower field (Daniel 2026-12-05: the ribcage, arch, rock heaps, crystals, teal
        // flora and vertebra arc there did not fit the field and looked interactive; the field has its own labyrinth,
        // FlowerFieldLife). Only the crystal spire and clusters at the island edge stay.
        Spire(site, IslandLip + inward * 6f - side * 9f, 26f);
        Near(site, IslandLip + inward * 8f, 3f, 12f, 5);
    }

    private void DecorBasin(Transform site)
    {
        if (BasinLake == null) return;
        Materials();
        Vector3 c = BasinLake.transform.position;
        // Only rocks on the shore. No bones, crystals or teal flora here (Daniel 2026-12-05: the ribcage, the vertebra
        // arc and the white/green pieces did not fit the mushroom basin).
        Rocks(site, c, BasinLake.lakeRadius + 2f, BasinLake.lakeRadius + 12f, 3);
    }

    private void DecorSlope(Transform site)
    {
        // No ground decor under the hanging blobs: they float over the flower field, whose own plants are enough
        // (Daniel 2026-12-05: the crystals, arch and spire here did not fit and looked interactive).
        return;
    }

    // One mesh per material per site; obstacles also get one mesh collider.
    private void MergeDecor(Transform site)
    {
        if (!pieces.TryGetValue(site, out List<Piece> list) || list.Count == 0) return;
        var byMaterial = new Dictionary<Material, List<CombineInstance>>();
        var colliders = new List<CombineInstance>();
        foreach (Piece p in list)
        {
            if (p.material == null || p.mesh == null) continue;
            if (!byMaterial.TryGetValue(p.material, out List<CombineInstance> l)) byMaterial[p.material] = l = new List<CombineInstance>();
            var ci = new CombineInstance { mesh = p.mesh, transform = p.matrix };
            l.Add(ci);
            if (p.collide) colliders.Add(ci);
        }
        foreach (var pair in byMaterial)
        {
            var mesh = new Mesh { name = site.name + " decor " + pair.Key.name, hideFlags = HideFlags.DontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.CombineMeshes(pair.Value.ToArray(), true, true);
            mesh.RecalculateBounds();
            var go = new GameObject(site.name + " Decor (" + pair.Key.name + ")", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(site, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = pair.Key;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        if (colliders.Count > 0)
        {
            var mesh = new Mesh { name = site.name + " obstacles", hideFlags = HideFlags.DontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.CombineMeshes(colliders.ToArray(), true, true);
            var go = new GameObject(site.name + " Obstacles (collider)");
            go.transform.SetParent(site, false);
            go.layer = world.TerrainLayer;   // stands on like ground
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }
    }

    // Simple tube meshes (rings of 8) for bones.
    private sealed class TubeBuilder
    {
        private readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly List<int> t = new List<int>();

        public void Tube(List<Vector3> pts, float r0, float r1)
        {
            const int R = 8;
            if (pts.Count < 2) return;
            int start = v.Count;
            Vector3 prev = Vector3.zero;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 dir = (pts[Mathf.Min(pts.Count - 1, i + 1)] - pts[Mathf.Max(0, i - 1)]).normalized;
                Vector3 a = i == 0 ? Vector3.Cross(dir, Mathf.Abs(dir.y) < 0.9f ? Vector3.up : Vector3.right).normalized : Vector3.ProjectOnPlane(prev, dir).normalized;
                if (a.sqrMagnitude < 1e-6f) a = Vector3.Cross(dir, Vector3.right).normalized;
                prev = a;
                Vector3 b = Vector3.Cross(dir, a);
                float u = i / (float)(pts.Count - 1);
                float r = Mathf.Lerp(r0, r1, u);
                for (int j = 0; j < R; j++)
                {
                    float ang = j / (float)R * Mathf.PI * 2f;
                    Vector3 d = a * Mathf.Cos(ang) + b * Mathf.Sin(ang);
                    v.Add(pts[i] + d * r);
                    n.Add(d);
                    uv.Add(new Vector2(u, 0.5f));
                }
            }
            for (int i = 0; i < pts.Count - 1; i++)
                for (int j = 0; j < R; j++)
                {
                    int a = start + i * R + j, b = start + i * R + (j + 1) % R, c = a + R, d = b + R;
                    t.Add(a); t.Add(c); t.Add(b);
                    t.Add(b); t.Add(c); t.Add(d);
                }
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name, hideFlags = HideFlags.DontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
