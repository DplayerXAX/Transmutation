using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;

/// <summary>Who normally edits a layer, so people and AI tools can keep to their own layers.</summary>
public enum TerrainLayerAuthor { Human = 0, AI = 1, Imported = 2 }

/// <summary>
/// One non-destructive layer of level edits on a ProceduralWorld (see the Level Editor README):
///   - stamps: movable shapes (islands, arches, tunnels, mesas...) applied in order,
///   - sculpt: brush edits stored as density changes on a lattice in the layer's own space (not the world's grid
///     index), so the layer can be moved, shared between scenes and survives rebaking the world's base,
///   - placements: a saved copy of the prefabs placed on this layer, so they can travel with it to another scene.
/// The same layer asset can be used by several worlds; each world's slot gives it an offset and a turn.
/// </summary>
[CreateAssetMenu(menuName = "Capstone/Terrain Layer", fileName = "TerrainLayer")]
public sealed class TerrainLayer : ScriptableObject, ISerializationCallbackReceiver
{
    [Serializable]
    public struct Placement
    {
        public GameObject prefab;
        public string name;
        public Vector3 position;
        public Quaternion rotation;
        public Vector3 scale;
    }

    public TerrainLayerAuthor author;
    [TextArea(2, 6)] public string notes;
    public List<TerrainStamp> stamps = new List<TerrainStamp>();
    [Tooltip("Saved copy of the objects placed on this layer (positions in layer space). Written when the scene is saved.")]
    public List<Placement> placements = new List<Placement>();

    [Header("Sculpt (Read Only)")]
    [SerializeField] private float sculptCellSize = 1.25f;
    [SerializeField] private Vector3 sculptOrigin;
    [SerializeField] private int sculptSamples;
    [SerializeField, HideInInspector] private string packedSculpt;
    [SerializeField, HideInInspector] private int revision;

    [NonSerialized] private Dictionary<Vector3Int, float> sculpt = new Dictionary<Vector3Int, float>();
    [NonSerialized] private bool dirty;
    [NonSerialized] private bool hasSculptBounds;
    [NonSerialized] private Vector3Int sculptMin, sculptMax;

    /// <summary>Spacing of the sculpt lattice (m).</summary>
    public float SculptCellSize => sculptCellSize;
    /// <summary>Layer-space position of sculpt sample (0, 0, 0).</summary>
    public Vector3 SculptOrigin => sculptOrigin;
    public int SculptSampleCount => sculpt.Count;
    /// <summary>The current sculpt edits. Replaced (not changed) when Unity reloads the asset, e.g. on undo.</summary>
    public IReadOnlyDictionary<Vector3Int, float> Sculpt => sculpt;
    internal Dictionary<Vector3Int, float> SculptTable => sculpt;
    public int Revision => revision;

    /// <summary>Layer-space bounds of the sculpt edits (none when there are none).</summary>
    public bool TryGetSculptBounds(out Bounds bounds)
    {
        if (sculpt.Count == 0) { bounds = default; return false; }
        if (!hasSculptBounds) RecomputeSculptBounds();
        Vector3 min = sculptOrigin + (Vector3)sculptMin * sculptCellSize, max = sculptOrigin + (Vector3)sculptMax * sculptCellSize;
        bounds = new Bounds((min + max) * 0.5f, max - min);
        return true;
    }

    /// <summary>Sets the sculpt lattice. Only allowed while the layer has no sculpt edits.</summary>
    public bool SetSculptLattice(float cell, Vector3 origin)
    {
        if (sculpt.Count > 0) return Mathf.Abs(cell - sculptCellSize) < 1e-5f && (origin - sculptOrigin).sqrMagnitude < 1e-8f;
        sculptCellSize = Mathf.Max(0.05f, cell);
        sculptOrigin = origin;
        MarkChanged();
        return true;
    }

    public float GetSculpt(Vector3Int sample) => sculpt.TryGetValue(sample, out float value) ? value : 0f;

    /// <summary>Sets one sculpt sample's density change; zero removes it.</summary>
    public void SetSculpt(Vector3Int sample, float delta)
    {
        if (Mathf.Abs(delta) < 1e-4f) sculpt.Remove(sample);
        else
        {
            sculpt[sample] = delta;
            if (hasSculptBounds) { sculptMin = Vector3Int.Min(sculptMin, sample); sculptMax = Vector3Int.Max(sculptMax, sample); }
        }
        MarkChanged();
    }

    /// <summary>Replaces every sculpt edit (used by conversions and merges).</summary>
    public void ReplaceSculpt(float cell, Vector3 origin, Dictionary<Vector3Int, float> edits)
    {
        sculptCellSize = Mathf.Max(0.05f, cell);
        sculptOrigin = origin;
        sculpt = new Dictionary<Vector3Int, float>(edits ?? new Dictionary<Vector3Int, float>());
        hasSculptBounds = false;
        MarkChanged();
    }

    public void ClearSculpt()
    {
        sculpt = new Dictionary<Vector3Int, float>();
        hasSculptBounds = false;
        MarkChanged();
    }

    /// <summary>Call after changing sculpt (or anything) from code, so worlds notice and the asset is repacked.</summary>
    public void MarkChanged()
    {
        revision++;
        dirty = true;
    }

    /// <summary>Cheaper version for stamp / placement changes: the sculpt table is not repacked.</summary>
    public void MarkStampsChanged() => revision++;

    public TerrainStamp FindStamp(string id)
    {
        foreach (TerrainStamp stamp in stamps) if (stamp != null && stamp.id == id) return stamp;
        return null;
    }

    private void RecomputeSculptBounds()
    {
        bool first = true;
        foreach (Vector3Int key in sculpt.Keys)
        {
            if (first) { sculptMin = sculptMax = key; first = false; }
            else { sculptMin = Vector3Int.Min(sculptMin, key); sculptMax = Vector3Int.Max(sculptMax, key); }
        }
        hasSculptBounds = !first;
    }

    private void OnValidate()
    {
        // Inspector edits of stamps: bump the revision so open worlds rebuild.
        revision++;
        foreach (TerrainStamp stamp in stamps)
            if (stamp != null && string.IsNullOrEmpty(stamp.id)) stamp.id = TerrainStamp.NewId();
    }

    public void OnBeforeSerialize()
    {
        if (!dirty && packedSculpt != null) return;
        packedSculpt = Pack(sculpt);
        sculptSamples = sculpt.Count;
        dirty = false;
    }

    public void OnAfterDeserialize()
    {
        // A new table, so worker threads still reading the old one are not disturbed.
        sculpt = Unpack(packedSculpt);
        hasSculptBounds = false;
        dirty = false;
    }

    // Format: version, count, then x, y, z as ints and the delta as a float, all gzipped.
    private static string Pack(Dictionary<Vector3Int, float> source)
    {
        if (source == null || source.Count == 0) return string.Empty;
        using var memory = new MemoryStream();
        using (var zip = new GZipStream(memory, System.IO.Compression.CompressionLevel.Optimal, true))
        using (var writer = new BinaryWriter(zip))
        {
            writer.Write(1);
            writer.Write(source.Count);
            foreach (var pair in source)
            {
                writer.Write(pair.Key.x);
                writer.Write(pair.Key.y);
                writer.Write(pair.Key.z);
                writer.Write(pair.Value);
            }
        }
        return Convert.ToBase64String(memory.ToArray());
    }

    private static Dictionary<Vector3Int, float> Unpack(string packed)
    {
        var target = new Dictionary<Vector3Int, float>();
        if (string.IsNullOrEmpty(packed)) return target;
        try
        {
            using var memory = new MemoryStream(Convert.FromBase64String(packed));
            using var zip = new GZipStream(memory, CompressionMode.Decompress);
            using var reader = new BinaryReader(zip);
            int version = reader.ReadInt32();
            if (version != 1) throw new InvalidDataException("unknown sculpt format " + version);
            int count = reader.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                var key = new Vector3Int(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
                target[key] = reader.ReadSingle();
            }
        }
        catch (Exception error)
        {
            Debug.LogError("Terrain layer sculpt could not be read: " + error.Message);
            target.Clear();
        }
        return target;
    }
}

/// <summary>A layer as used by one world: on or off, moved by an offset and turned round the vertical axis.</summary>
[Serializable]
public struct TerrainLayerSlot
{
    public TerrainLayer layer;
    public bool enabled;
    [Tooltip("Moves the whole layer (stamps, sculpt and placements) in the world's local space.")]
    public Vector3 offset;
    [Tooltip("Turns the whole layer round the vertical axis (degrees). Sculpting needs 0.")]
    public float yaw;

    public Matrix4x4 LayerToWorld => Matrix4x4.TRS(offset, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
}
