using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Scale-giving decoration for Scene_World's bare land (2026-12-05: "the world still lacks decor" and does not read as
/// big). Boots itself when Scene_World loads (the scene file is not changed) and builds once the terrain is complete:
///   - Giant: colossal bone-pale stalks 110-170 m tall (well above the 60-100 m ridges) on the mountain ring, leaning in, crowned with a lens cap, drooping
///     filaments or a halo. They stand behind everything, so every view has a far, huge thing to measure against.
///   - Large: young stalks and big stone/organic forms 10-24 m tall in the open belts with little decor.
///   - Medium and small: dense clumps of 2-6 m pieces with a skirt of 0.5-1.5 m ones (same shapes as the world
///     decorations) in bare patches, each clump in its own bright colour (coral, teal, amber, lilac, rose; stone in ice,
///     jade, sand-rose) so they stand out from the dark ground (2026-12-05 round 3: "denser, brighter").
/// Everything sits on the main terrain (never on the island, stones or other objects, never under the island), keeps
/// off walked routes, spawn, the cave mouth, the crack, the basin, the flower field and the north ruins, and keeps away
/// from existing decor and colliders. Medium clumps hide beyond <see cref="mediumDistance"/>.
/// <see cref="Use"/> = false is the world without it.
/// </summary>
public sealed partial class WorldScaleDecor : MonoBehaviour
{
    /// <summary>False: Scene_World gets none of this decor.</summary>
    public static bool Use = true;
    /// <summary>The built decor (for review shots); null until built.</summary>
    public static Transform Root { get; private set; }
    public static bool Built { get; private set; }
    public static string Report { get; private set; } = "";
    /// <summary>Where the medium clumps stand (for review shots).</summary>
    public static readonly List<Vector3> Clumps = new List<Vector3>();

    [SerializeField] private int seed = 1205;
    [SerializeField] private int giants = 12;
    [SerializeField] private int large = 30;
    [SerializeField] private int mediumClumps = 340;
    [Tooltip("Small pieces around each medium clump (a random count up to this).")]
    [SerializeField] private int smallPerClump = 9;
    [Tooltip("Medium and small clumps are hidden beyond this distance from the camera (the scene fog has them by then).")]
    [SerializeField] private float mediumDistance = 220f;
    [Tooltip("Set by Editor/WorldScaleBake: the decor below is saved in the scene (meshes and materials are assets in " +
             "Assets/Generated/WorldMap/ScaleDecor), so nothing is built in Play; only the distance hiding runs.")]
    [SerializeField] private bool baked;

    /// <summary>For Editor/WorldScaleBake, before it saves this object as a prefab.</summary>
    public void MarkBaked() => baked = true;
    public bool IsBaked => baked;

    private ProceduralWorld world;
    private System.Random rng;
    private Material bone, ice, rose, stone, organic;
    private Material[] organicTints, stoneTints;
    private readonly HashSet<long> busy = new HashSet<long>();      // 8 m cells already holding decor
    private readonly List<(Vector3 centre, float radius)> placed = new List<(Vector3, float)>();
    private readonly List<(Renderer renderer, Vector3 centre)> mediumCells = new List<(Renderer, Vector3)>();
    // Small pieces waiting to be merged, one mesh per 64 m cell and material (clumps and the landforms' accents).
    private readonly Dictionary<(long cell, Material material), (List<CombineInstance> list, Vector3 centre)> mergedCells =
        new Dictionary<(long, Material), (List<CombineInstance>, Vector3)>();
    private float nextCull;

    // Build pacing: the whole build runs in Play (about 20+ s of work), so each frame gets a time slice instead of a
    // fixed number of tries (2026-12-06 stutter: Seams alone took 20-40 ms per frame, single frames up to a second).
    // While the loading veil is up the slice is large, so most of the build finishes behind it.
    private const double SliceUnderVeilMs = 45.0, SliceInPlayMs = 3.0;
    private readonly System.Diagnostics.Stopwatch slice = new System.Diagnostics.Stopwatch();
    private int sliceFrame = -1;
    private double workMs;

    /// <summary>Phases done out of five (giants, landforms, seams, large, medium), for the loading veil.</summary>
    public static float BuildProgress { get; private set; }

    /// <summary>True when this frame's slice is used up: the caller yields, and the next frame starts a new slice.</summary>
    private bool Slice()
    {
        if (Time.frameCount != sliceFrame)
        {
            if (slice.IsRunning) workMs += slice.Elapsed.TotalMilliseconds;
            sliceFrame = Time.frameCount;
            slice.Restart();
            return false;
        }
        return slice.Elapsed.TotalMilliseconds > (LoadingVeil.Showing ? SliceUnderVeilMs : SliceInPlayMs);
    }

    private static bool hooked;
    private const int TerrainLayer = 7;
    private const float Half = 8f; // busy-cell size

    // Walked routes (from WorldMapTerrain): keep large pieces off them.
    private static readonly Vector2[][] Routes =
    {
        new[] { new Vector2(5f, -20f), new Vector2(28f, 22f), new Vector2(42f, 36f), new Vector2(52f, 40f) },
        new[] { new Vector2(-10f, -40f), new Vector2(-28f, -5f), new Vector2(-45f, 30f), new Vector2(-70f, 62f) },
        new[] { WorldMapTerrain.Spawn, WorldMapTerrain.SpawnExit, new Vector2(-10f, -40f) },
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Root = null; Built = false; BuildProgress = 0f; Report = ""; Clumps.Clear(); Heroes.Clear(); SeamSpots.Clear(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Hook()
    {
        if (hooked) return;
        hooked = true;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!Use || scene.name != RegionTitles.WorldSceneName || FindFirstObjectByType<WorldScaleDecor>() != null) return;
        var go = new GameObject("World Scale Decor (runtime)");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<WorldScaleDecor>();
    }

    private IEnumerator Start()
    {
        Root = transform;
        Built = false;
        if (baked)
        {
            // Pre-placed: the merged clump meshes (named "Clumps") are the ones hidden by distance.
            foreach (MeshRenderer r in GetComponentsInChildren<MeshRenderer>(true))
                if (r.name == "Clumps") mediumCells.Add((r, r.bounds.center));
            Report = "baked into the scene";
            BuildProgress = 1f;
            Built = true;
            yield break;
        }
        foreach (ProceduralWorld candidate in FindObjectsByType<ProceduralWorld>(FindObjectsSortMode.None))
        {
            if (!candidate.UsesWorldMap || candidate.gameObject.scene != gameObject.scene) continue;
            world = candidate;
            break;
        }
        if (world == null)
        {
            Report = "combined map terrain missing";
            Debug.LogWarning("World Scale Decor: " + Report, this);
            BuildProgress = 1f;
            Built = true;
            yield break;
        }
        while (!world.GenerationComplete) yield return null;
        // Let landmarks, water and other boot-time builders put their colliders down first.
        yield return new WaitForSeconds(1f);
        rng = new System.Random(seed);
        MakeMaterials();
        MarkExistingDecor();
        var log = new List<string>();
        float began = Time.realtimeSinceStartup;
        BuildProgress = 0f;
        yield return Giants(log);
        BuildProgress = 0.15f;
        if (UseRidges) yield return Ridges(log);
        BuildProgress = 0.2f;
        if (UseLandforms) yield return Landforms(log);
        BuildProgress = 0.4f;
        if (UseSeams) yield return Seams(log);
        BuildProgress = 0.6f;
        yield return Large(log);
        BuildProgress = 0.8f;
        yield return Medium(log);
        BuildProgress = 1f;
        if (slice.IsRunning) workMs += slice.Elapsed.TotalMilliseconds;
        slice.Stop();
        Report = string.Join("; ", log);
        Debug.Log("World Scale Decor: built in " + (Time.realtimeSinceStartup - began).ToString("0.0") + " s (" + (workMs / 1000.0).ToString("0.0") +
                  " s of build work); " + Report);
        Built = true;
    }

    private void Update()
    {
        if (!Built || Time.time < nextCull) return;
        nextCull = Time.time + 0.4f;
        Camera view = DistanceHaze.View;
        if (view == null) return;
        Vector3 eye = view.transform.position;
        float limit = mediumDistance * mediumDistance;
        foreach (var (r, c) in mediumCells)
            if (r != null) r.enabled = (c - eye).sqrMagnitude < limit;
    }

    // ---------------- Where things may go ----------------

    private bool Excluded(Vector2 p, float margin, bool tall)
    {
        if (WorldMapTerrain.OverlapsBasiltRavine(p, margin)) return true;
        if (Mathf.Abs(p.x) > 275f - margin * 0.5f || Mathf.Abs(p.y) > 315f - margin * 0.5f) return true;
        if (Vector2.Distance(p, WorldMapTerrain.Spawn) < 30f + margin) return true;
        if (Vector2.Distance(p, WorldMapTerrain.CaveMouth) < WorldMapTerrain.GooMouthRadius + 10f + margin) return true;
        if (WorldMapTerrain.CanyonDistance(p) < 12f + margin) return true;
        if (Vector2.Distance(p, WorldMapTerrain.MushroomCentre) < WorldMapTerrain.MushroomRadius + 14f + margin) return true;
        if (Oval(p, WorldMapTerrain.FlowerCentre, 95f, 85f) < 1f) return true;
        // The crack, the ruins plateau and the Asura homes: other work owns the north.
        if (p.y > 140f && Mathf.Abs(p.x) < 200f) return true;
        if (tall && WorldMapTerrain.InGooExterior(p.x, p.y)) return true;
        foreach (var route in Routes)
            for (int i = 1; i < route.Length; i++)
                if (WorldMapTerrain.Distance(p, route[i - 1], route[i], out _) < 8f + margin) return true;
        return false;
    }

    private static float Oval(Vector2 p, Vector2 c, float rx, float rz) => new Vector2((p.x - c.x) / rx, (p.y - c.y) / rz).magnitude;

    private bool IsTerrain(Collider c) => c != null && world != null && c.transform.IsChildOf(world.transform);

    /// <summary>The main terrain's surface here (not the island, a stone or decor), with its normal.</summary>
    private bool Ground(Vector2 p, out Vector3 point, out Vector3 normal)
    {
        point = default; normal = Vector3.up;
        float surface = TopSurface(p);
        // The column's highest surface is the sky island's top where it floats over the middle: aim under it instead.
        float generated = WorldMapTerrain.Height(p.x, p.y);
        bool underIsland = surface > generated + 25f;
        float start = underIsland ? generated + 14f : surface + 40f, expect = underIsland ? generated : surface;
        if (!Physics.Raycast(new Vector3(p.x, start, p.y), Vector3.down, out RaycastHit hit, 80f, ~0, QueryTriggerInteraction.Ignore)) return false;
        if (!IsTerrain(hit.collider) || Mathf.Abs(hit.point.y - expect) > (underIsland ? 6f : 3f)) return false;
        point = hit.point; normal = hit.normal;
        return true;
    }

    private readonly RaycastHit[] columnHits = new RaycastHit[32];

    /// <summary>
    /// The column's highest terrain surface, read from the baked chunk colliders. Stands in for world.ColumnHeights,
    /// which marches the density field three times per call (Scene_World is a volume recipe) and made the build take
    /// 20-40 ms per placement try (2026-12-06 stutter). One hit per collider is the topmost one, which is what we want.
    /// </summary>
    private float TopSurface(Vector2 p)
    {
        Bounds b = world.VolumeBounds;
        float top = TerrainHeightBelow(p, b.max.y + 1f, b.size.y + 2f);
        return float.IsNegativeInfinity(top) ? b.min.y : top;
    }

    private float TerrainHeightBelow(Vector2 p, float y, float depth)
    {
        int n = Physics.RaycastNonAlloc(new Vector3(p.x, y, p.y), Vector3.down, columnHits, depth,
            1 << world.TerrainLayer, QueryTriggerInteraction.Ignore);
        float top = float.NegativeInfinity;
        for (int i = 0; i < n; i++)
            if (columnHits[i].point.y > top && IsTerrain(columnHits[i].collider)) top = columnHits[i].point.y;
        return top;
    }

    /// <summary>Lowest ground under a footprint (so nothing hangs over a slope), or NaN if any sample is off the terrain.</summary>
    private float LowestUnder(Vector2 p, float radius)
    {
        float low = float.PositiveInfinity;
        for (int k = 0; k < 7; k++)
        {
            Vector2 q = k == 0 ? p : p + new Vector2(Mathf.Cos(k * 1.047f), Mathf.Sin(k * 1.047f)) * radius;
            if (!Ground(q, out Vector3 g, out _)) return float.NaN;
            low = Mathf.Min(low, g.y);
        }
        return low;
    }

    /// <summary>Nothing but terrain in the column the piece will fill, and no terrain overhead (the island).</summary>
    private bool Clear(Vector3 foot, float height, float radius)
    {
        if (WorldMapTerrain.OverlapsBasiltRavine(new Vector2(foot.x, foot.z), radius))
        { clearFail = "Basilt ravine"; return false; }
        Vector3 a = foot + Vector3.up * (radius + 1.5f), b = foot + Vector3.up * Mathf.Max(radius + 1.6f, height - radius);
        foreach (Collider c in Physics.OverlapCapsule(a, b, radius, ~0, QueryTriggerInteraction.Ignore))
            if (!IsTerrain(c)) { clearFail = "collider " + c.name; return false; }
        if (Physics.Raycast(foot + Vector3.up * 2f, Vector3.up, out RaycastHit roof, height + 25f, ~0, QueryTriggerInteraction.Ignore)) { clearFail = "roof"; return false; }
        for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
                if (busy.Contains(Key(foot.x + x * radius, foot.z + z * radius))) { clearFail = "decor cell"; return false; }
        foreach (var (centre, r) in placed)
            if (new Vector2(centre.x - foot.x, centre.z - foot.z).magnitude < r + radius) { clearFail = "placed"; return false; }
        return true;
    }

    /// <summary>Why the last Clear() said no (for the landform log).</summary>
    private string clearFail = "";

    private readonly Collider[] overlaps = new Collider[16];

    /// <summary>A clump member's spot: not in an existing decor cell and touching nothing but terrain.</summary>
    private bool Free(Vector3 foot, float height)
    {
        if (busy.Contains(Key(foot.x, foot.z))) return false;
        float r = Mathf.Max(0.3f, height * 0.35f);
        if (WorldMapTerrain.OverlapsBasiltRavine(new Vector2(foot.x, foot.z), r)) return false;
        int n = Physics.OverlapSphereNonAlloc(foot + Vector3.up * (r + 0.2f), r, overlaps, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (!IsTerrain(overlaps[i])) return false;
        return true;
    }

    private static long Key(float x, float z) => ((long)Mathf.FloorToInt(x / Half) << 32) ^ (uint)Mathf.FloorToInt(z / Half);

    private void MarkExistingDecor()
    {
        int n = 0;
        foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            if (world != null && r.transform.IsChildOf(world.transform)) continue;
            if (r.transform.IsChildOf(transform)) continue;
            // Hidden decor takes no room; nor do things floating well above the ground (the sky island's planting and
            // the sky stones would otherwise mark the whole floor under the island as taken).
            if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
            Bounds b = r.bounds;
            if (b.min.y > WorldMapTerrain.Height(b.center.x, b.center.z) + 20f) continue;
            float size = Mathf.Max(b.size.x, b.size.z);
            if (size > 300f) continue;
            float reach = Mathf.Min(size * 0.5f, 30f);
            for (float x = b.center.x - reach; x <= b.center.x + reach + 0.01f; x += Half)
                for (float z = b.center.z - reach; z <= b.center.z + reach + 0.01f; z += Half)
                {
                    long k = Key(x, z);
                    busy.Add(k);
                    if (!busyBy.ContainsKey(k)) busyBy[k] = r.transform.root.name + "/" + r.name;
                }
            n++;
        }
    }

    /// <summary>Which existing renderer first took each busy cell (for the capture's seam probe).</summary>
    private readonly Dictionary<long, string> busyBy = new Dictionary<long, string>();

    private void Occupy(Vector3 foot, float radius)
    {
        placed.Add((foot, radius));
        for (float x = foot.x - radius; x <= foot.x + radius; x += Half)
            for (float z = foot.z - radius; z <= foot.z + radius; z += Half)
                busy.Add(Key(x, z));
    }

    private float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

    // ---------------- Layers ----------------

    private IEnumerator Giants(List<string> log)
    {
        int made = 0, tries = 0;
        var spots = new List<Vector2>();
        while (made < giants && tries++ < 4000)
        {
            // Out on the ring: beyond about three quarters of the way to the edge.
            float a = R(0f, Mathf.PI * 2f), ring = R(0.74f, 0.97f);
            var p = new Vector2(Mathf.Cos(a) * 280f * ring, Mathf.Sin(a) * 320f * ring);
            if (Excluded(p, 6f, true)) continue;
            bool near = false;
            foreach (Vector2 s in spots) if (Vector2.Distance(s, p) < 95f) { near = true; break; }
            if (near) continue;
            float height = R(110f, 170f), baseRadius = height * R(0.035f, 0.05f);
            float low = LowestUnder(p, baseRadius * 1.4f);
            if (float.IsNaN(low)) continue;
            Vector3 foot = new Vector3(p.x, low - baseRadius * 0.6f, p.y);
            // Crowns reach out up to a fifth of the height: keep that column clear too (the island, sky stones).
            if (!Clear(foot, height, baseRadius * 1.2f) || !Clear(foot + Vector3.up * height * 0.6f, height * 0.45f, height * 0.18f)) continue;
            Vector3 inward = new Vector3(-p.x, 0f, -p.y).normalized;
            int crown = rng.Next(3);
            Mesh body = Colossus(foot, inward, height, baseRadius, crown, out Mesh crownMesh, out Vector3 top);
            var go = Piece("Giant stalk " + made, body, bone, true);
            if (crownMesh != null) Piece("Giant crown " + made, crownMesh, rng.Next(2) == 0 ? ice : rose, false).transform.SetParent(go.transform, true);
            Occupy(foot, Mathf.Max(baseRadius * 2f, 10f));
            spots.Add(p);
            made++;
            if (Slice()) yield return null;
        }
        log.Add("giants " + made);
    }

    private static readonly DecorShapes.Shape[] LargeShapes =
    {
        // Organic and spired forms only: scaled-up boxy stones (totems, cairns, shards) read as blocks.
        DecorShapes.Shape.Arch, DecorShapes.Shape.Obelisk, DecorShapes.Shape.Needles, DecorShapes.Shape.Fronds,
        DecorShapes.Shape.ShellTentacle, DecorShapes.Shape.Halo,
    };

    private IEnumerator Large(List<string> log)
    {
        int made = 0, tries = 0;
        while (made < large && tries++ < 6000)
        {
            if (Slice()) yield return null;
            var p = new Vector2(R(-268f, 268f), R(-308f, 300f));
            if (Excluded(p, 4f, true)) continue;
            if (!Ground(p, out Vector3 g, out Vector3 n) || n.y < 0.8f) continue;
            float height = R(10f, 24f);
            bool stalk = rng.Next(2) == 0;
            DecorShapes.Shape shape = LargeShapes[rng.Next(LargeShapes.Length)];
            int shapeSeed = rng.Next();
            // Footprint: a stalk's crown reaches about a fifth of its height; other shapes are measured.
            float radius = stalk ? height * 0.2f : Footprint(shape, shapeSeed, height, height * 0.45f);
            float low = LowestUnder(p, Mathf.Min(radius, 6f));
            if (float.IsNaN(low) || g.y - low > height * 0.15f) continue;
            Vector3 foot = new Vector3(p.x, low, p.y);
            if (!Clear(foot, height, Mathf.Max(radius, 2f))) continue;
            GameObject go;
            if (stalk)
            {
                Vector3 lean = Quaternion.Euler(0f, R(0f, 360f), 0f) * Vector3.forward;
                float trunk = height * 0.06f;
                Mesh body = Colossus(foot + Vector3.down * trunk * 0.6f, lean, height, trunk, rng.Next(3), out Mesh crownMesh, out _);
                go = Piece("Young stalk " + made, body, bone, true);
                if (crownMesh != null) Piece("Young crown " + made, crownMesh, rng.Next(2) == 0 ? ice : rose, false).transform.SetParent(go.transform, true);
            }
            else
            {
                Mesh mesh = Shape(shape, shapeSeed, foot, height, R(0f, 360f), height * 0.45f, out _);
                bool faceted = DecorShapes.IsFaceted(shape);
                Material[] tints = faceted ? stoneTints : organicTints;
                go = Piece("Large " + shape + " " + made, mesh, rng.Next(3) == 0 ? (faceted ? stone : organic) : tints[rng.Next(tints.Length)], true);
            }
            Occupy(foot, Mathf.Max(radius * 1.2f, 6f));
            made++;
        }
        log.Add("large " + made);
    }

    private static readonly DecorShapes.Shape[] MediumShapes =
    {
        DecorShapes.Shape.Polyps, DecorShapes.Shape.Bladders, DecorShapes.Shape.Needles, DecorShapes.Shape.Fronds,
        DecorShapes.Shape.Mushrooms, DecorShapes.Shape.Shards, DecorShapes.Shape.Cairn, DecorShapes.Shape.Ribbon,
        DecorShapes.Shape.Creepers, DecorShapes.Shape.Pebbles,
    };

    /// <summary>Queues one small world-decor shape standing at foot, to be merged with others in its 64 m cell.</summary>
    private void AddMerged(DecorShapes.Shape s, Vector3 foot, Vector3 normal, float h, Material organicTint, Material stoneTint)
    {
        Mesh mesh = Shape(s, rng.Next(), foot + Vector3.down * h * 0.05f, h, R(0f, 360f), h * 0.8f, out _, normal);
        if (!Finite(mesh)) { Destroy(mesh); return; }
        Material mat = DecorShapes.IsFaceted(s) ? stoneTint : organicTint;
        long key = ((long)Mathf.FloorToInt(foot.x / 64f) << 32) ^ (uint)Mathf.FloorToInt(foot.z / 64f);
        var target = toSeams ? seamCells : mergedCells;
        if (!target.TryGetValue((key, mat), out var cell))
            target[(key, mat)] = cell = (new List<CombineInstance>(), new Vector3(Mathf.Floor(foot.x / 64f) * 64f + 32f, foot.y, Mathf.Floor(foot.z / 64f) * 64f + 32f));
        cell.list.Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.identity });
    }

    private static readonly DecorShapes.Shape[] SmallShapes =
    {
        DecorShapes.Shape.Pebbles, DecorShapes.Shape.Polyps, DecorShapes.Shape.Mushrooms, DecorShapes.Shape.Creepers,
        DecorShapes.Shape.Needles, DecorShapes.Shape.Bladders, DecorShapes.Shape.Fronds,
    };

    private IEnumerator Medium(List<string> log)
    {
        // Each clump takes one organic and one stone colour; pieces are merged per 64 m cell and material.
        var cells = mergedCells;
        int clumps = 0, pieces = 0, small = 0, tries = 0;
        Clumps.Clear();
        void Add(DecorShapes.Shape s, Vector2 q, Vector3 gq, Vector3 nq, float h, Material organicTint, Material stoneTint) =>
            AddMerged(s, gq, nq, h, organicTint, stoneTint);

        while (clumps < mediumClumps && tries++ < 24000)
        {
            if (Slice()) yield return null;
            var p = new Vector2(R(-268f, 268f), R(-308f, 300f));
            if (Excluded(p, 0f, false)) continue;
            if (!Ground(p, out Vector3 g, out Vector3 n) || n.y < 0.75f) continue;
            if (!Clear(g, 6f, 4f)) continue;
            Material organicTint = organicTints[rng.Next(organicTints.Length)];
            Material stoneTint = stoneTints[rng.Next(stoneTints.Length)];
            DecorShapes.Shape shape = MediumShapes[rng.Next(MediumShapes.Length)];
            DecorShapes.Shape second = MediumShapes[rng.Next(MediumShapes.Length)];
            int members = rng.Next(5, 12);
            float size = R(1.8f, 5.5f);
            int got = 0;
            for (int m = 0; m < members; m++)
            {
                // Bunched near the middle, thinning out: never a row or a grid.
                float d = m == 0 ? 0f : 6.5f * Mathf.Sqrt((float)rng.NextDouble());
                float a = R(0f, Mathf.PI * 2f);
                Vector2 q = p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
                if (!Ground(q, out Vector3 gq, out Vector3 nq) || nq.y < 0.7f) continue;
                DecorShapes.Shape s = m % 3 == 2 ? second : shape;
                // Taller in the middle of the clump, lower at its edge.
                float h = size * R(0.55f, 1.15f) * Mathf.Lerp(1f, 0.6f, d / 6.5f);
                if (m > 0 && !Free(gq, h)) continue;
                Add(s, q, gq, nq, h, organicTint, stoneTint);
                got++;
            }
            if (got == 0) continue;
            // A skirt of small pieces reaching a little further out.
            int smalls = rng.Next(smallPerClump / 2, smallPerClump + 1);
            for (int k = 0; k < smalls; k++)
            {
                float d = R(3f, 10f), a = R(0f, Mathf.PI * 2f);
                Vector2 q = p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
                if (!Ground(q, out Vector3 gq, out Vector3 nq) || nq.y < 0.65f) continue;
                float hs = R(0.5f, 1.5f);
                if (!Free(gq, hs)) continue;
                Add(SmallShapes[rng.Next(SmallShapes.Length)], q, gq, nq, hs, rng.Next(3) == 0 ? organicTints[rng.Next(organicTints.Length)] : organicTint, stoneTint);
                small++;
            }
            Occupy(g, 5f);
            Clumps.Add(g);
            clumps++;
            pieces += got;
        }
        long vertices = FlushMerged(cells, "Medium clumps");
        log.Add("medium clumps " + clumps + " (" + pieces + " medium + " + small + " small pieces, " + mediumCells.Count + " meshes, " + (vertices / 1000) + "k vertices)");
    }

    /// <summary>Merges queued pieces per cell and material into one mesh each, under a new group; hidden far away by Update.</summary>
    private long FlushMerged(Dictionary<(long cell, Material material), (List<CombineInstance> list, Vector3 centre)> cells, string groupName)
    {
        var group = new GameObject(groupName).transform;
        group.SetParent(transform, false);
        long vertices = 0;
        foreach (var kv in cells)
        {
            var list = kv.Value.list;
            var merged = new Mesh { name = "Scale decor clumps", indexFormat = IndexFormat.UInt32 };
            merged.CombineMeshes(list.ToArray(), true, true);
            merged.RecalculateBounds();
            vertices += merged.vertexCount;
            foreach (var ci in list) Destroy(ci.mesh);
            var go = new GameObject("Clumps", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(group, false);
            go.GetComponent<MeshFilter>().sharedMesh = merged;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = kv.Key.material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            mediumCells.Add((r, kv.Value.centre));
        }
        cells.Clear();
        return vertices;
    }

    // ---------------- Meshes ----------------

    private GameObject Piece(string name, Mesh mesh, Material material, bool collide)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(transform, false);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
        if (collide)
        {
            go.layer = TerrainLayer;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }
        return go;
    }

    /// <summary>Scale that gives the height without the shape reaching wider than maxRadius.</summary>
    private static float Fit(DecorMesh d, float height, float maxRadius, out float footRadius)
    {
        float top = 0.01f, wide = 0.01f;
        foreach (Vector3 v in d.vertices) { top = Mathf.Max(top, v.y); wide = Mathf.Max(wide, new Vector2(v.x, v.z).magnitude); }
        float scale = Mathf.Min(height / top, maxRadius / wide);
        footRadius = wide * scale;
        return scale;
    }

    private static float Footprint(DecorShapes.Shape shape, int seed, float height, float maxRadius)
    {
        Fit(DecorShapes.Build(shape, seed), height, maxRadius, out float r);
        return r;
    }

    /// <summary>A world decoration shape, scaled to the given height (no wider than maxRadius), baked into world space.</summary>
    private static Mesh Shape(DecorShapes.Shape shape, int seed, Vector3 foot, float height, float yaw, float maxRadius, out float footRadius, Vector3? normal = null)
    {
        DecorMesh d = DecorShapes.Build(shape, seed);
        float scale = Fit(d, height, maxRadius, out footRadius);
        Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
        if (normal.HasValue) turn = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, normal.Value), 0.4f) * turn;
        var matrix = Matrix4x4.TRS(foot, turn, Vector3.one * scale);
        float pieceRandom = (float)new System.Random(seed).NextDouble();
        var verts = new Vector3[d.vertices.Count];
        var normals = new Vector3[d.vertices.Count];
        var uv = new Vector2[d.vertices.Count];
        for (int i = 0; i < verts.Length; i++)
        {
            verts[i] = matrix.MultiplyPoint3x4(d.vertices[i]);
            normals[i] = i < d.normals.Count ? (turn * d.normals[i]).normalized : Vector3.up;
            uv[i] = new Vector2(d.lengths[i], pieceRandom);
        }
        var mesh = new Mesh { name = "Scale decor " + shape, indexFormat = IndexFormat.UInt32 };
        mesh.vertices = verts;
        mesh.uv = uv;
        mesh.triangles = d.triangles.ToArray();
        if (d.normals.Count == verts.Length) mesh.normals = normals; else mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// A colossal stalk: a tapering, gently bending trunk leaning towards <paramref name="lean"/>, with swollen nodes,
    /// and a crown (0 = flat lens cap, 1 = drooping filaments, 2 = a halo ring round the upper trunk).
    /// </summary>
    private Mesh Colossus(Vector3 foot, Vector3 lean, float height, float baseRadius, int crown, out Mesh crownMesh, out Vector3 top)
    {
        float tilt = R(4f, 12f) * Mathf.Deg2Rad;
        Vector3 axis = (Vector3.up * Mathf.Cos(tilt) + lean.normalized * Mathf.Sin(tilt)).normalized;
        Vector3 side = Vector3.Cross(axis, lean).normalized;
        if (side.sqrMagnitude < 0.1f) side = Vector3.right;
        float bendA = R(-0.08f, 0.08f), bendB = R(-0.06f, 0.06f), phase = R(0f, 6.28f);
        const int Rings = 48;
        var path = new List<Vector3>(Rings);
        for (int i = 0; i < Rings; i++)
        {
            float t = i / (float)(Rings - 1);
            Vector3 p = foot + axis * (t * height)
                        + side * (Mathf.Sin(t * 3.1f + phase) * bendA * height)
                        + lean * (Mathf.Sin(t * 1.7f) * bendB * height);
            path.Add(p);
        }
        top = path[Rings - 1];
        int nodes = rng.Next(3, 7);
        var nodeT = new float[nodes];
        for (int k = 0; k < nodes; k++) nodeT[k] = R(0.15f, 0.9f);
        float Radius(float t)
        {
            float r = baseRadius * Mathf.Lerp(1f, 0.38f, Mathf.Pow(t, 0.8f));
            r *= 1f + 0.7f * Mathf.Exp(-t * 22f);                          // root flare
            foreach (float n in nodeT) r *= 1f + 0.35f * Mathf.Exp(-Mathf.Pow((t - n) / 0.025f, 2f));
            return r;
        }
        var body = new MeshBuilder();
        body.Tube(path, Radius, 18, 0.08f, rng, 0f, 1f);
        crownMesh = null;
        var c = new MeshBuilder();
        if (crown == 0)
        {
            float capR = height * R(0.13f, 0.22f);
            c.Lens(top, axis, capR, capR * R(0.18f, 0.3f), rng);
        }
        else if (crown == 1)
        {
            int strands = rng.Next(7, 13);
            float reach = height * R(0.08f, 0.14f);
            for (int s = 0; s < strands; s++)
            {
                float ang = s / (float)strands * Mathf.PI * 2f + R(-0.2f, 0.2f);
                Vector3 outDir = (Quaternion.AngleAxis(ang * Mathf.Rad2Deg, axis) * side).normalized;
                float drop = height * R(0.18f, 0.38f);
                var strand = new List<Vector3>();
                for (int i = 0; i < 14; i++)
                {
                    float t = i / 13f;
                    strand.Add(top + outDir * (reach * Mathf.Sin(t * 1.9f)) + axis * (reach * 0.35f * Mathf.Sin(t * 3.1f)) - Vector3.up * (drop * t * t));
                }
                float w = baseRadius * R(0.1f, 0.18f);
                c.Tube(strand, t => w * (1f - 0.75f * t), 6, 0.05f, rng, 0f, 1f);
            }
            c.Lens(top, axis, baseRadius * 0.9f, baseRadius * 0.7f, rng);
        }
        else
        {
            float at = R(0.62f, 0.82f);
            Vector3 centre = path[Mathf.RoundToInt(at * (Rings - 1))];
            float ringR = height * R(0.12f, 0.2f);
            var loop = new List<Vector3>();
            for (int i = 0; i <= 40; i++)
            {
                float ang = i / 40f * Mathf.PI * 2f;
                Vector3 d = Quaternion.AngleAxis(ang * Mathf.Rad2Deg, axis) * side;
                loop.Add(centre + d * ringR * (1f + 0.08f * Mathf.Sin(ang * 3f + phase)) + axis * (Mathf.Sin(ang * 2f) * ringR * 0.12f));
            }
            c.Tube(loop, t => baseRadius * 0.22f, 8, 0.1f, rng, 0f, 1f);
            // Three thin spokes hold the halo to the trunk.
            for (int s = 0; s < 3; s++)
            {
                Vector3 d = Quaternion.AngleAxis(s * 120f + R(-15f, 15f), axis) * side;
                var spoke = new List<Vector3> { centre, centre + d * ringR * 0.5f + axis * ringR * 0.08f, centre + d * ringR };
                c.Tube(spoke, t => baseRadius * 0.12f, 6, 0.05f, rng, 0f, 1f);
            }
        }
        if (c.Count > 0) crownMesh = c.ToMesh("Colossus crown");
        return body.ToMesh("Colossus");
    }

    /// <summary>Small mesh builder for the stalks: uv.x runs base 0 to tip 1, uv.y is one random value per mesh.</summary>
    private sealed partial class MeshBuilder
    {
        private readonly List<Vector3> v = new List<Vector3>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly List<int> tri = new List<int>();
        private readonly float pieceRandom = Random.value;
        public int Count => v.Count;

        public void Tube(IList<Vector3> path, System.Func<float, float> radius, int sides, float noise, System.Random random, float t0, float t1)
        {
            int rings = path.Count, start = v.Count;
            var harm = new (int k, float a, float p)[3];
            for (int h = 0; h < 3; h++) harm[h] = (random.Next(2, 6), noise * (0.3f + 0.7f * (float)random.NextDouble()), (float)random.NextDouble() * 6.28f);
            Vector3 tangent = (path[1] - path[0]).normalized;
            Vector3 normal = Vector3.Cross(tangent, Mathf.Abs(tangent.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            for (int i = 0; i < rings; i++)
            {
                tangent = (path[Mathf.Min(i + 1, rings - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                normal = (normal - tangent * Vector3.Dot(normal, tangent)).normalized;
                Vector3 bin = Vector3.Cross(tangent, normal);
                float t = i / (float)(rings - 1), r = radius(t);
                for (int j = 0; j < sides; j++)
                {
                    float th = j / (float)sides * Mathf.PI * 2f, bump = 1f;
                    foreach (var h in harm) bump += h.a * Mathf.Sin(h.k * th + h.p + t * 5f);
                    v.Add(path[i] + (normal * Mathf.Cos(th) + bin * Mathf.Sin(th)) * r * bump);
                    uv.Add(new Vector2(Mathf.Lerp(t0, t1, t), pieceRandom));
                }
            }
            for (int i = 0; i < rings - 1; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a = start + i * sides + j, b = start + i * sides + (j + 1) % sides;
                    tri.Add(a); tri.Add(a + sides); tri.Add(b);
                    tri.Add(b); tri.Add(a + sides); tri.Add(b + sides);
                }
            int tip = v.Count;
            v.Add(path[rings - 1] + (path[rings - 1] - path[rings - 2]).normalized * radius(1f));
            uv.Add(new Vector2(t1, pieceRandom));
            int last = start + (rings - 1) * sides;
            for (int j = 0; j < sides; j++) { tri.Add(last + j); tri.Add(tip); tri.Add(last + (j + 1) % sides); }
        }

        /// <summary>A lumpy flattened dome (cap) centred on top of a trunk, facing along up.</summary>
        public void Lens(Vector3 centre, Vector3 up, float radius, float thickness, System.Random random)
        {
            const int Rings = 10, Sides = 32;
            int start = v.Count;
            Quaternion turn = Quaternion.FromToRotation(Vector3.up, up);
            float wob = 0.06f + 0.06f * (float)random.NextDouble(), ph = (float)random.NextDouble() * 6.28f;
            for (int i = 0; i <= Rings; i++)
            {
                float polar = i / (float)Rings * Mathf.PI;
                for (int j = 0; j < Sides; j++)
                {
                    float az = j / (float)Sides * Mathf.PI * 2f;
                    float edge = 1f + wob * Mathf.Sin(az * 5f + ph) + wob * 0.5f * Mathf.Sin(az * 9f + ph * 2f);
                    // Upper half a dome, lower half a shallow dish with a droop at the rim.
                    float y = Mathf.Cos(polar) * thickness * (polar < Mathf.PI * 0.5f ? 1f : 0.35f) - Mathf.Pow(Mathf.Sin(polar), 6f) * thickness * 0.6f;
                    var local = new Vector3(Mathf.Sin(polar) * Mathf.Cos(az) * radius * edge, y, Mathf.Sin(polar) * Mathf.Sin(az) * radius * edge);
                    v.Add(centre + turn * local);
                    uv.Add(new Vector2(1f - i / (float)Rings * 0.5f, pieceRandom));
                }
            }
            for (int i = 0; i < Rings; i++)
                for (int j = 0; j < Sides; j++)
                {
                    int a = start + i * Sides + j, b = start + i * Sides + (j + 1) % Sides;
                    tri.Add(a); tri.Add(b); tri.Add(a + Sides);
                    tri.Add(b); tri.Add(b + Sides); tri.Add(a + Sides);
                }
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    // ---------------- Materials ----------------

    private void MakeMaterials()
    {
        Material organicBase = null, stoneBase = null;
        foreach (Material m in Resources.FindObjectsOfTypeAll<Material>())
        {
            if (m.name == "MAT_Decor_Organic") organicBase = m;
            else if (m.name == "MAT_Decor_Stone") stoneBase = m;
        }
        Shader decor = Shader.Find("Capstone/World/Decor");
        Material Make(Material from) => from != null ? new Material(from) : new Material(decor);
        organic = Make(organicBase); organic.name = "Scale decor organic";
        stone = Make(stoneBase); stone.name = "Scale decor stone";

        // Giant stalks: pale bone with slow rings, lines spaced for their size, a little sway at the top.
        bone = Make(organicBase); bone.name = "Scale decor bone";
        bone.SetColor("_Color", new Color(0.84f, 0.82f, 0.78f));
        bone.SetColor("_ShadowColor", new Color(0.3f, 0.31f, 0.36f));
        bone.SetFloat("_RingCount", 26f); bone.SetFloat("_RingKeep", 0.55f); bone.SetFloat("_RingSpeed", 0.04f);
        bone.SetFloat("_HatchScale", 2.2f); bone.SetFloat("_DotScale", 3f); bone.SetFloat("_GridScale", 2f);
        bone.SetFloat("_SwayAmount", 0.9f); bone.SetFloat("_SwaySpeed", 0.22f);
        bone.SetFloat("_BreathAmount", 0.12f); bone.SetFloat("_BreathSpeed", 0.35f);
        bone.SetFloat("_GlitchAmount", 0.45f);

        // Crowns: icy blue and rose, swaying more.
        ice = new Material(bone) { name = "Scale decor ice crown" };
        ice.SetColor("_Color", new Color(0.55f, 0.84f, 0.95f));
        ice.SetColor("_ShadowColor", new Color(0.16f, 0.3f, 0.42f));
        ice.SetFloat("_SwayAmount", 1.8f); ice.SetFloat("_RingCount", 9f);
        rose = new Material(ice) { name = "Scale decor rose crown" };
        rose.SetColor("_Color", new Color(0.95f, 0.62f, 0.8f));
        rose.SetColor("_ShadowColor", new Color(0.4f, 0.18f, 0.32f));

        // Large and medium pieces are a few times the usual decor size: spread their line patterns out a little.
        foreach (Material m in new[] { organic, stone })
        {
            if (m.HasProperty("_HatchScale")) m.SetFloat("_HatchScale", m.GetFloat("_HatchScale") * 0.5f);
            if (m.HasProperty("_DotScale")) m.SetFloat("_DotScale", m.GetFloat("_DotScale") * 0.5f);
            if (m.HasProperty("_GridScale")) m.SetFloat("_GridScale", m.GetFloat("_GridScale") * 0.5f);
            if (m.HasProperty("_StrataFrequency")) m.SetFloat("_StrataFrequency", m.GetFloat("_StrataFrequency") * 0.5f);
        }

        // Bright colours for the clumps (the base decor is grey): lit colour, then the colour of its shaded side.
        organicTints = new[]
        {
            Tint(organic, "coral", new Color(1f, 0.5f, 0.42f), new Color(0.46f, 0.14f, 0.17f)),
            Tint(organic, "teal", new Color(0.28f, 0.9f, 0.8f), new Color(0.06f, 0.32f, 0.36f)),
            Tint(organic, "amber", new Color(1f, 0.76f, 0.3f), new Color(0.46f, 0.22f, 0.08f)),
            Tint(organic, "lilac", new Color(0.8f, 0.62f, 1f), new Color(0.28f, 0.16f, 0.46f)),
            Tint(organic, "rose", new Color(1f, 0.58f, 0.82f), new Color(0.44f, 0.15f, 0.34f)),
        };
        stoneTints = new[]
        {
            Tint(stone, "ice", new Color(0.64f, 0.87f, 1f), new Color(0.17f, 0.29f, 0.47f)),
            Tint(stone, "jade", new Color(0.6f, 0.95f, 0.72f), new Color(0.12f, 0.35f, 0.25f)),
            Tint(stone, "sand rose", new Color(0.98f, 0.74f, 0.66f), new Color(0.42f, 0.21f, 0.23f)),
        };
    }

    private static Material Tint(Material from, string name, Color lit, Color shade)
    {
        var m = new Material(from) { name = "Scale decor " + name };
        m.SetColor("_Color", lit);
        m.SetColor("_ShadowColor", shade);
        // Dark lines and hatching in the same hue, lighter than the grey decor's, so the colour carries.
        Color Dark(float f) => new Color(shade.r * f, shade.g * f, shade.b * f, 1f);
        m.SetColor("_HatchColor", Dark(0.7f));
        m.SetColor("_LineColor", Dark(0.45f));
        m.SetColor("_LineColor2", Dark(0.45f));
        m.SetColor("_DotColor", Dark(0.6f));
        m.SetFloat("_HatchStrength", 0.5f);
        m.SetFloat("_FakeLightAmount", 0.45f);
        return m;
    }

    private void OnDestroy()
    {
        if (Root == transform) { Root = null; Built = false; }
        if (baked) return; // its materials are assets (or were just saved as assets by the bake)
        foreach (Material m in new[] { bone, ice, rose, stone, organic }) if (m != null) Destroy(m);
        foreach (Material[] set in new[] { organicTints, stoneTints })
            if (set != null) foreach (Material m in set) if (m != null) Destroy(m);
        DestroyLandMaterials();
        DestroySeamMaterials();
    }
}
