using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// One huge block of ground with the hand-drawn tutorial cave carved out of it, meshed with Marching Cubes.
///
/// The cave follows the owner's sketch (top-down + side view):
///   Chamber 1  large lumpy room, spawn (X) in its west end, floor dips into a basin toward the middle.
///   A          small square niche in the south wall, its floor a little below the cave floor.
///   B          narrow neck at the east end where the floor steps up a steep, climbable cliff.
///   Chamber 2  raised room that hooks south and back west round a rock tongue.
///   "...."     the cave continues: a tunnel from chamber 2's south edge ramps up and exits on top of the block.
///
/// Density convention matches the rest of the project: positive = rock, negative = air.
/// Local space: x east, z north, y up; the spawn point is the origin of the horizontal layout.
/// </summary>
[DisallowMultipleComponent]
public sealed class TutorialCaveBlock : MonoBehaviour
{
    [System.Serializable]
    public struct Circle
    {
        public Vector2 centre; // (x, z)
        public float radius;
        public Circle(float x, float z, float r) { centre = new Vector2(x, z); radius = r; }
    }

    [Header("Block")]
    [Tooltip("Local x range of the block.")]
    public Vector2 blockX = new Vector2(-50f, 100f);
    [Tooltip("Local z range of the block.")]
    public Vector2 blockZ = new Vector2(-125f, 50f);
    [Tooltip("Bottom of the block.")]
    public float blockBottom = -30f;
    [Tooltip("Height of the flat top (the surface the exit tunnel opens onto).")]
    public float blockTop = 30f;
    [Min(0f)] public float topNoise = 1.2f;
    [Range(0.4f, 2f)] public float cellSize = 0.75f;
    [Range(8, 48)] public int chunkCells = 32;

    [Header("Top-down outline (sketch, metres)")]
    [Tooltip("Chamber 1 (west, spawn side). Smoothly joined circles give the lumpy wall.")]
    public Circle[] chamberOne =
    {
        new Circle(-1f, 1f, 9.5f), new Circle(-2f, 7f, 6f), new Circle(-4f, -8f, 6f),
        new Circle(7f, 2f, 8f),
        // East half (owner asked for it larger than the sketch): wider north/south and longer toward B.
        new Circle(15f, 13f, 7f), new Circle(17f, 0f, 10.5f), new Circle(12f, -9f, 7.5f),
        new Circle(25f, 7f, 9f), new Circle(27f, -3f, 7.5f), new Circle(33f, 3f, 5f),
    };
    [Tooltip("Chamber 2 (east, raised), hooking south and back west.")]
    public Circle[] chamberTwo =
    {
        new Circle(47f, 4f, 6f), new Circle(54f, -3f, 7f), new Circle(50f, -12f, 8f),
        new Circle(42f, -16f, 6f), new Circle(36f, -15f, 3.5f), new Circle(46f, -22f, 6f),
    };
    [Tooltip("B: the narrow neck between the chambers (start, end, radius).")]
    public Vector2 neckStart = new Vector2(34.5f, 2.5f);
    public Vector2 neckEnd = new Vector2(43f, 2f);
    [Min(1f)] public float neckRadius = 2.6f;
    [Tooltip("How round the joins between circles are.")]
    [Min(0.1f)] public float outlineSmoothing = 4f;

    [Header("Side profile (sketch, metres)")]
    [Tooltip("Chamber 1 floor height along x (side view).")]
    public AnimationCurve floorOne = new AnimationCurve(
        new Keyframe(-12f, 0.6f), new Keyframe(-3f, 0f), new Keyframe(3f, -1.4f), new Keyframe(7f, -4.2f),
        new Keyframe(20.75f, -4.9f), new Keyframe(25.75f, -5.4f), new Keyframe(32f, -4.2f), new Keyframe(37f, -2.2f),
        new Keyframe(46f, -2f));
    [Tooltip("Chamber 1 ceiling height along x (side view): waves, and a narrow hanging dip before B.")]
    public AnimationCurve ceilingOne = new AnimationCurve(
        new Keyframe(-12f, 6f), new Keyframe(-8f, 8.5f), new Keyframe(-1f, 11f), new Keyframe(7f, 9.8f),
        new Keyframe(13.9f, 13.3f), new Keyframe(20.1f, 14.7f), new Keyframe(25.75f, 11f), new Keyframe(28.25f, 9.5f),
        new Keyframe(29.5f, 7f), new Keyframe(30.75f, 10f), new Keyframe(33.9f, 11.5f), new Keyframe(37.6f, 16.8f),
        new Keyframe(46f, 16.8f));
    [Tooltip("Chamber 2 floor (top of the B cliff).")]
    public float floorTwo = 6.2f;
    [Tooltip("Chamber 2 ceiling at its north (x) and south (y) ends.")]
    public Vector2 ceilingTwo = new Vector2(16.5f, 14f);
    [Tooltip("Horizontal width of the B step; small = steep, climbable cliff (HandClimber needs > 55 degrees).")]
    [Min(0.2f)] public float cliffBlend = 1.1f;
    [Tooltip("Share of the room height the ceiling drops at the walls (dome shape).")]
    [Range(0f, 0.9f)] public float archDrop = 0.45f;
    [Min(0.5f)] public float archWidth = 6f;
    [Tooltip("How far the floor curls up into the walls.")]
    [Min(0f)] public float floorBowl = 1.2f;

    [Header("A: niche in the south wall")]
    public Vector3 nicheCentre = new Vector3(12f, -2.1f, -18.3f);
    public Vector3 nicheHalfSize = new Vector3(1.6f, 2.6f, 2.6f);

    [Header("Continuation (\"....\") to the surface")]
    public bool exitToSurface = true;
    [Tooltip("Tunnel centre line; the last point should poke above the block top.")]
    public Vector3[] exitPath =
    {
        new Vector3(46f, 8.6f, -24f), new Vector3(47f, 9f, -36f), new Vector3(49f, 11.5f, -49f),
        new Vector3(51f, 16.5f, -61f), new Vector3(52f, 22f, -73f), new Vector3(52f, 27.5f, -85f),
        new Vector3(52f, 34f, -97f),
    };
    [Min(1f)] public float exitRadius = 3f;
    [Tooltip("The tunnel floor is cut flat this far below its centre line.")]
    [Min(0f)] public float exitFloorDrop = 2.3f;

    [Header("Rock detail")]
    public int seed = 11;
    [Min(0f)] public float wallNoise = 1.4f;
    [Min(0.001f)] public float wallNoiseFrequency = 0.11f;

    [Header("Rendering")]
    public Material caveMaterial;
    public Material topMaterial;
    [Tooltip("Ground (7) lets the player jump and hands grip.")]
    public int chunkLayer = 7;

    /// <summary>Spawn mark (X) on the cave floor, local space.</summary>
    public Vector3 SpawnPoint => new Vector3(0f, FloorHeight(0f, 0f), 0f);
    /// <summary>Middle of the A niche floor, local space.</summary>
    public Vector3 NichePoint => new Vector3(nicheCentre.x, nicheCentre.y - nicheHalfSize.y, nicheCentre.z);
    /// <summary>Foot of the B cliff and its top, local space.</summary>
    public Vector3 CliffFoot => new Vector3(neckStart.x + 1.5f, FloorHeight(neckStart.x + 1.5f, neckStart.y), Mathf.Lerp(neckStart.y, neckEnd.y, 0.2f));
    public Vector3 CliffTop => new Vector3(neckEnd.x, floorTwo, neckEnd.y);
    public Vector3 ChamberTwoPoint => new Vector3(neckEnd.x + 7f, floorTwo, -8f);
    public Vector3 ExitPoint => exitPath != null && exitPath.Length > 0 ? exitPath[exitPath.Length - 1] : Vector3.zero;

    private Vector2 noiseOffset;

    // ---------------------------------------------------------------- shape

    private static float SmoothMin(float a, float b, float k)
    {
        float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
        return Mathf.Lerp(b, a, h) - k * h * (1f - h);
    }

    private static float CirclesDistance(Circle[] circles, Vector2 p, float k)
    {
        float d = 1e6f;
        foreach (var c in circles) d = SmoothMin(d, Vector2.Distance(p, c.centre) - c.radius, k);
        return d;
    }

    private float NeckDistance(Vector2 p)
    {
        Vector2 ab = neckEnd - neckStart;
        float t = Mathf.Clamp01(Vector2.Dot(p - neckStart, ab) / ab.sqrMagnitude);
        return Vector2.Distance(p, neckStart + ab * t) - neckRadius;
    }

    private struct Column { public float outline, floor, ceiling; }

    /// <summary>Top-down distance to the cave outline (negative inside) and the floor/ceiling for this column.</summary>
    private Column ColumnAt(float x, float z)
    {
        var p = new Vector2(x, z);
        float one = CirclesDistance(chamberOne, p, outlineSmoothing);
        float two = CirclesDistance(chamberTwo, p, outlineSmoothing);
        float neck = NeckDistance(p);
        float outline = SmoothMin(SmoothMin(one, two, outlineSmoothing), neck, 2f);

        // Which chamber this column belongs to: the B cliff sits where both are equally near.
        float w = Mathf.SmoothStep(0f, 1f, 0.5f + (one - two) / (2f * cliffBlend));
        float southShare = Mathf.InverseLerp(4f, -24f, z);
        float floorBase = Mathf.Lerp(floorOne.Evaluate(x), floorTwo + 0.4f * Mathf.Sin(x * 0.3f + z * 0.2f), w);
        float ceilBase = Mathf.Lerp(ceilingOne.Evaluate(x), Mathf.Lerp(ceilingTwo.x, ceilingTwo.y, southShare), w);

        float inside = Mathf.Max(0f, -outline);
        float arch = 1f - Mathf.Clamp01(inside / archWidth);
        float bowl = 1f - Mathf.Clamp01(inside / 3f);
        return new Column
        {
            outline = outline,
            floor = floorBase + floorBowl * bowl * bowl,
            ceiling = ceilBase - (ceilBase - floorBase) * archDrop * arch * arch,
        };
    }

    /// <summary>Cave floor height at a column (no wall noise), for placing things.</summary>
    public float FloorHeight(float x, float z) => ColumnAt(x, z).floor;

    private float Noise3(Vector3 p)
    {
        p *= wallNoiseFrequency;
        float a = Mathf.PerlinNoise(p.x + noiseOffset.x, p.y + noiseOffset.y);
        float b = Mathf.PerlinNoise(p.y + noiseOffset.y * 0.7f, p.z + noiseOffset.x * 1.3f);
        float c = Mathf.PerlinNoise(p.z + noiseOffset.x * 0.4f, p.x + noiseOffset.y * 0.9f);
        float fine = Mathf.PerlinNoise(p.x * 3.1f + p.z * 0.7f + 17f, p.y * 3.1f - p.z * 0.4f + 5f);
        return (a + b + c) / 3f - 0.5f + (fine - 0.5f) * 0.35f;
    }

    private float CaveDistance(Vector3 p, in Column column)
    {
        // Far from the cave the rock is solid; skip the noise.
        if (column.outline > 6f || p.y < column.floor - 6f || p.y > column.ceiling + 6f) return 6f;
        float n = Noise3(p) * wallNoise * 2f;
        float wall = column.outline + n;
        float floor = column.floor + n * 0.15f - p.y;
        float roof = p.y - (column.ceiling + n * 0.8f);
        return Mathf.Max(wall, Mathf.Max(floor, roof));
    }

    private float NicheDistance(Vector3 p)
    {
        Vector3 q = p - nicheCentre;
        Vector3 d = new Vector3(Mathf.Abs(q.x), Mathf.Abs(q.y), Mathf.Abs(q.z)) - nicheHalfSize;
        return Mathf.Max(d.x, Mathf.Max(d.y, d.z));
    }

    private float ExitDistance(Vector3 p)
    {
        if (!exitToSurface || exitPath == null || exitPath.Length < 2) return 1e6f;
        float best = 1e6f;
        for (int i = 1; i < exitPath.Length; i++)
        {
            Vector3 a = exitPath[i - 1], ab = exitPath[i] - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
            Vector3 c = a + ab * t;
            float d = Mathf.Max(Vector3.Distance(p, c) - exitRadius, c.y - exitFloorDrop - p.y);
            best = Mathf.Min(best, d);
        }
        return best;
    }

    private float TopHeight(float x, float z) =>
        blockTop + (Mathf.PerlinNoise(x * 0.02f + noiseOffset.x, z * 0.02f + noiseOffset.y) - 0.5f) * 2f * topNoise;

    private float Density(Vector3 p, in Column column, float top)
    {
        float box = Mathf.Min(Mathf.Min(p.x - blockX.x, blockX.y - p.x), Mathf.Min(p.z - blockZ.x, blockZ.y - p.z));
        box = Mathf.Min(box, Mathf.Min(p.y - blockBottom, top - p.y));
        float air = CaveDistance(p, column);
        air = Mathf.Min(air, NicheDistance(p));
        float exit = ExitDistance(p);
        if (exit < 4f) exit += Noise3(p) * wallNoise * 0.6f;
        air = SmoothMin(air, exit, 1.5f);
        return Mathf.Min(box, air);
    }

    /// <summary>
    /// The block's density (positive = rock) at a point in this object's local space, exactly as the mesh is built
    /// from. Used to capture the cave into a level layer (Tutorial Cave > Convert To Level Layers).
    /// </summary>
    public float SampleDensity(Vector3 local)
    {
        PrepareNoise();
        return Density(local, ColumnAt(local.x, local.z), TopHeight(local.x, local.z));
    }

    /// <summary>Densities up one local column (x, z) from yStart in steps; the column shape is worked out once.</summary>
    public void SampleColumn(float x, float z, float yStart, float step, float[] into)
    {
        PrepareNoise();
        Column column = ColumnAt(x, z);
        float top = TopHeight(x, z);
        for (int i = 0; i < into.Length; i++) into[i] = Density(new Vector3(x, yStart + i * step, z), column, top);
    }

    /// <summary>Highest point of the block's top (local), for picking the surface material split.</summary>
    public float TopLine => blockTop - topNoise - 1.5f;

    private int preparedSeed = int.MinValue;

    private void PrepareNoise()
    {
        if (preparedSeed == seed) return;
        preparedSeed = seed;
        var random = new System.Random(seed);
        noiseOffset = new Vector2((float)random.NextDouble() * 500f, (float)random.NextDouble() * 500f);
    }

    // ---------------------------------------------------------------- meshing

    private static readonly Vector3Int[] CornerOffsets =
    {
        new Vector3Int(0, 0, 0), new Vector3Int(1, 0, 0), new Vector3Int(1, 0, 1), new Vector3Int(0, 0, 1),
        new Vector3Int(0, 1, 0), new Vector3Int(1, 1, 0), new Vector3Int(1, 1, 1), new Vector3Int(0, 1, 1),
    };
    private static readonly int[,] EdgeConnections =
    {
        { 0, 1 }, { 1, 2 }, { 2, 3 }, { 3, 0 }, { 4, 5 }, { 5, 6 }, { 6, 7 }, { 7, 4 },
        { 0, 4 }, { 1, 5 }, { 2, 6 }, { 3, 7 },
    };

    /// <summary>Builds every chunk mesh. Returns them (named) so an editor tool can save them as assets.</summary>
    public List<Mesh> Generate()
    {
        var random = new System.Random(seed);
        noiseOffset = new Vector2((float)random.NextDouble() * 500f, (float)random.NextDouble() * 500f);

        Transform old = transform.Find("Chunks");
        if (old != null)
        {
            if (Application.isPlaying) Destroy(old.gameObject); else DestroyImmediate(old.gameObject);
        }
        var parent = new GameObject("Chunks").transform;
        parent.SetParent(transform, false);
        parent.gameObject.layer = chunkLayer;

        // One sample margin outside the block so its faces close.
        Vector3 min = new Vector3(blockX.x, blockBottom, blockZ.x) - Vector3.one * cellSize;
        Vector3 max = new Vector3(blockX.y, blockTop + topNoise + 4f, blockZ.y) + Vector3.one * cellSize;
        int nx = Mathf.CeilToInt((max.x - min.x) / cellSize) + 1;
        int ny = Mathf.CeilToInt((max.y - min.y) / cellSize) + 1;
        int nz = Mathf.CeilToInt((max.z - min.z) / cellSize) + 1;

        // Sample the whole field once; columns (outline, floor, ceiling) are shared by every height.
        var density = new float[nx * ny * nz];
        for (int z = 0; z < nz; z++)
        for (int x = 0; x < nx; x++)
        {
            float px = min.x + x * cellSize, pz = min.z + z * cellSize;
            Column column = ColumnAt(px, pz);
            float top = TopHeight(px, pz);
            for (int y = 0; y < ny; y++)
                density[(y * nz + z) * nx + x] = Density(new Vector3(px, min.y + y * cellSize, pz), column, top);
        }

        var meshes = new List<Mesh>();
        int cx = Mathf.CeilToInt((nx - 1) / (float)chunkCells);
        int cy = Mathf.CeilToInt((ny - 1) / (float)chunkCells);
        int cz = Mathf.CeilToInt((nz - 1) / (float)chunkCells);
        for (int k = 0; k < cz; k++)
        for (int j = 0; j < cy; j++)
        for (int i = 0; i < cx; i++)
        {
            Mesh mesh = BuildChunk(density, nx, ny, nz, min, i * chunkCells, j * chunkCells, k * chunkCells, out bool onlyTop);
            if (mesh == null) continue;
            mesh.name = $"TutorialCave_{i}_{j}_{k}";
            meshes.Add(mesh);
            var go = new GameObject(mesh.name);
            go.layer = chunkLayer;
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            Material topOrCave = topMaterial != null ? topMaterial : caveMaterial;
            renderer.sharedMaterials = mesh.subMeshCount > 1
                ? new[] { caveMaterial, topOrCave }
                : new[] { onlyTop ? topOrCave : caveMaterial };
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }
        return meshes;
    }

    private Mesh BuildChunk(float[] density, int nx, int ny, int nz, Vector3 min, int x0, int y0, int z0, out bool onlyTop)
    {
        onlyTop = false;
        int x1 = Mathf.Min(x0 + chunkCells, nx - 1), y1 = Mathf.Min(y0 + chunkCells, ny - 1), z1 = Mathf.Min(z0 + chunkCells, nz - 1);
        int Index(int x, int y, int z) => (y * nz + z) * nx + x;

        bool positive = false, negative = false;
        for (int y = y0; y <= y1 && !(positive && negative); y++)
        for (int z = z0; z <= z1; z++)
        for (int x = x0; x <= x1; x++)
        {
            if (density[Index(x, y, z)] > 0f) positive = true; else negative = true;
        }
        if (!positive || !negative) return null;

        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var cave = new List<int>();
        var top = new List<int>();
        var lookup = new Dictionary<long, int>();
        var corners = new int[8];
        var cornerPos = new Vector3Int[8];
        var edges = new int[12];
        float topLine = blockTop - topNoise - 1.5f;

        Vector3 Gradient(int x, int y, int z)
        {
            float gx = density[Index(Mathf.Max(x - 1, 0), y, z)] - density[Index(Mathf.Min(x + 1, nx - 1), y, z)];
            float gy = density[Index(x, Mathf.Max(y - 1, 0), z)] - density[Index(x, Mathf.Min(y + 1, ny - 1), z)];
            float gz = density[Index(x, y, Mathf.Max(z - 1, 0))] - density[Index(x, y, Mathf.Min(z + 1, nz - 1))];
            return new Vector3(gx, gy, gz);
        }

        for (int z = z0; z < z1; z++)
        for (int y = y0; y < y1; y++)
        for (int x = x0; x < x1; x++)
        {
            int cube = 0;
            for (int c = 0; c < 8; c++)
            {
                Vector3Int o = CornerOffsets[c];
                cornerPos[c] = new Vector3Int(x + o.x, y + o.y, z + o.z);
                corners[c] = Index(x + o.x, y + o.y, z + o.z);
                if (density[corners[c]] > 0f) cube |= 1 << c;
            }
            int mask = MarchingCubesTables.EdgeTable[cube];
            if (mask == 0) continue;
            for (int e = 0; e < 12; e++)
            {
                if ((mask & (1 << e)) == 0) continue;
                int ca = EdgeConnections[e, 0], cb = EdgeConnections[e, 1];
                int a = corners[ca], b = corners[cb];
                long key = Mathf.Min(a, b) + (long)Mathf.Max(a, b) * density.Length;
                if (!lookup.TryGetValue(key, out int vertex))
                {
                    float da = density[a], db = density[b];
                    float t = Mathf.Abs(da - db) < 1e-6f ? 0.5f : Mathf.Clamp01(da / (da - db));
                    Vector3 pa = min + (Vector3)cornerPos[ca] * cellSize, pb = min + (Vector3)cornerPos[cb] * cellSize;
                    vertex = vertices.Count;
                    vertices.Add(Vector3.Lerp(pa, pb, t));
                    Vector3 ga = Gradient(cornerPos[ca].x, cornerPos[ca].y, cornerPos[ca].z);
                    Vector3 gb = Gradient(cornerPos[cb].x, cornerPos[cb].y, cornerPos[cb].z);
                    Vector3 n = Vector3.Lerp(ga, gb, t);
                    normals.Add(n.sqrMagnitude > 1e-8f ? n.normalized : Vector3.up);
                    lookup.Add(key, vertex);
                }
                edges[e] = vertex;
            }
            for (int i = 0; MarchingCubesTables.TriTable[cube, i] != -1; i += 3)
            {
                int a = edges[MarchingCubesTables.TriTable[cube, i]];
                int b = edges[MarchingCubesTables.TriTable[cube, i + 1]];
                int c = edges[MarchingCubesTables.TriTable[cube, i + 2]];
                Vector3 centre = (vertices[a] + vertices[b] + vertices[c]) / 3f;
                Vector3 normal = (normals[a] + normals[b] + normals[c]).normalized;
                var list = centre.y > topLine && normal.y > 0.6f ? top : cave;
                list.Add(a); list.Add(b); list.Add(c);
            }
        }
        if (cave.Count + top.Count == 0) return null;
        onlyTop = cave.Count == 0;

        var mesh = new Mesh { indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        if (top.Count > 0 && cave.Count > 0)
        {
            mesh.subMeshCount = 2;
            mesh.SetTriangles(cave, 0);
            mesh.SetTriangles(top, 1);
        }
        else
        {
            mesh.SetTriangles(cave.Count > 0 ? cave : top, 0);
        }
        mesh.RecalculateBounds();
        return mesh;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = Color.green; Gizmos.DrawWireSphere(SpawnPoint + Vector3.up, 0.8f);
        Gizmos.color = Color.yellow; Gizmos.DrawWireCube(nicheCentre, nicheHalfSize * 2f);
        Gizmos.color = Color.cyan; Gizmos.DrawLine(CliffFoot, CliffTop);
        Gizmos.color = Color.magenta;
        if (exitPath != null) for (int i = 1; i < exitPath.Length; i++) Gizmos.DrawLine(exitPath[i - 1], exitPath[i]);
    }
}
