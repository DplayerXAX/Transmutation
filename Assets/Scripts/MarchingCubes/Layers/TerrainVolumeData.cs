using System;
using System.IO;
using System.IO.Compression;
using UnityEngine;

/// <summary>
/// A captured block of terrain density (positive = rock) on a regular grid, used by Volume stamps to paste terrain
/// from one place, world or scene into another. Values are clamped to +-<see cref="Range"/> metres (only the sign
/// matters further from a surface) and stored as 16-bit numbers, gzipped, so mostly solid or empty blocks stay small.
/// Made by the Level Editor's Capture tool (and by the tutorial conversion).
/// </summary>
public sealed class TerrainVolumeData : ScriptableObject, ISerializationCallbackReceiver
{
    public const float Range = 6f;

    [SerializeField] private Vector3 origin;
    [SerializeField] private float cellSize = 1f;
    [SerializeField] private Vector3Int dimensions;
    [SerializeField] private string capturedFrom;
    [SerializeField, HideInInspector] private string packed;
    [SerializeField, HideInInspector] private int revision;

    [NonSerialized] private short[] values;

    public bool HasData => dimensions.x > 1 && dimensions.y > 1 && dimensions.z > 1 && (values != null || !string.IsNullOrEmpty(packed));
    /// <summary>Lowest corner, in the space of the stamp that pastes it (the stamp position is the volume's centre).</summary>
    public Vector3 Origin => origin;
    public float CellSize => cellSize;
    public Vector3Int Dimensions => dimensions;
    public Vector3 Size => (Vector3)(dimensions - Vector3Int.one) * cellSize;
    public string CapturedFrom => capturedFrom;
    public int Revision => revision;

    /// <summary>Stores a new grid; the volume is centred on its stamp (origin = -size / 2).</summary>
    public void Store(float[] densities, Vector3Int size, float cell, string source)
    {
        if (densities == null || densities.Length != size.x * size.y * size.z) throw new ArgumentException("Volume size does not match its values.");
        dimensions = size;
        cellSize = cell;
        origin = -(Vector3)(size - Vector3Int.one) * cell * 0.5f;
        capturedFrom = source;
        values = new short[densities.Length];
        for (int i = 0; i < densities.Length; i++)
            values[i] = (short)Mathf.RoundToInt(Mathf.Clamp(densities[i], -Range, Range) / Range * short.MaxValue);
        packed = Pack(values);
        revision++;
    }

    public void OnBeforeSerialize() { }

    public void OnAfterDeserialize() => values = null;

    private short[] Values
    {
        get
        {
            if (values == null) values = Unpack(packed, dimensions.x * dimensions.y * dimensions.z);
            return values;
        }
    }

    /// <summary>A read-only view for worker threads (call on the main thread).</summary>
    public Sampler CreateSampler() => new Sampler(Values, dimensions, cellSize, origin);

    public sealed class Sampler
    {
        private readonly short[] data;
        private readonly Vector3Int n;
        private readonly float cell;
        private readonly Vector3 min;
        public readonly Bounds LocalBounds;

        public Sampler(short[] data, Vector3Int n, float cell, Vector3 min)
        {
            this.data = data;
            this.n = n;
            this.cell = cell;
            this.min = min;
            Vector3 size = (Vector3)(n - Vector3Int.one) * cell;
            LocalBounds = new Bounds(min + size * 0.5f, size);
        }

        /// <summary>Trilinear density at a point in volume space, and how far the point is inside the volume's box.</summary>
        public bool TrySample(Vector3 p, out float value, out float edgeDistance)
        {
            value = 0f;
            Vector3 g = (p - min) / cell;
            edgeDistance = Mathf.Min(Mathf.Min(Mathf.Min(g.x, n.x - 1 - g.x), Mathf.Min(g.y, n.y - 1 - g.y)), Mathf.Min(g.z, n.z - 1 - g.z)) * cell;
            if (edgeDistance < 0f || data == null) return false;
            int x = Mathf.Min((int)g.x, n.x - 2), y = Mathf.Min((int)g.y, n.y - 2), z = Mathf.Min((int)g.z, n.z - 2);
            float fx = g.x - x, fy = g.y - y, fz = g.z - z;
            int sx = 1, sy = n.x * n.z, sz = n.x;
            int i = y * sy + z * sz + x;
            float c00 = Mathf.Lerp(data[i], data[i + sx], fx);
            float c01 = Mathf.Lerp(data[i + sz], data[i + sz + sx], fx);
            float c10 = Mathf.Lerp(data[i + sy], data[i + sy + sx], fx);
            float c11 = Mathf.Lerp(data[i + sy + sz], data[i + sy + sz + sx], fx);
            value = Mathf.Lerp(Mathf.Lerp(c00, c01, fz), Mathf.Lerp(c10, c11, fz), fy) / short.MaxValue * Range;
            return true;
        }
    }

    /// <summary>Index of a grid sample in the arrays passed to <see cref="Store"/> (y-major, then z, then x).</summary>
    public static int Index(int x, int y, int z, Vector3Int size) => (y * size.z + z) * size.x + x;

    private static string Pack(short[] source)
    {
        using var memory = new MemoryStream();
        using (var zip = new GZipStream(memory, System.IO.Compression.CompressionLevel.Optimal, true))
        {
            var bytes = new byte[source.Length * 2];
            Buffer.BlockCopy(source, 0, bytes, 0, bytes.Length);
            zip.Write(bytes, 0, bytes.Length);
        }
        return Convert.ToBase64String(memory.ToArray());
    }

    private static short[] Unpack(string text, int count)
    {
        var result = new short[Mathf.Max(0, count)];
        if (string.IsNullOrEmpty(text) || count <= 0) return result;
        try
        {
            using var zip = new GZipStream(new MemoryStream(Convert.FromBase64String(text)), CompressionMode.Decompress);
            using var unpacked = new MemoryStream();
            zip.CopyTo(unpacked);
            byte[] bytes = unpacked.ToArray();
            Buffer.BlockCopy(bytes, 0, result, 0, Mathf.Min(bytes.Length, result.Length * 2));
        }
        catch (Exception error)
        {
            Debug.LogError("Terrain volume could not be read: " + error.Message);
        }
        return result;
    }
}
