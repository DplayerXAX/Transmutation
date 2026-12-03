using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// A world's layers frozen for sampling: compiled stamps with bounds and each layer's sculpt table, in the world's
/// local space. Built on the main thread whenever the layers change; read by chunk workers.
/// </summary>
internal sealed class TerrainLayerStack
{
    public readonly CompiledLayer[] layers;
    public readonly bool splitByFacing;
    public readonly float surfaceAbove;
    public readonly string structure;
    public bool IsEmpty => layers.Length == 0;

    private TerrainLayerStack(CompiledLayer[] layers, bool splitByFacing, float surfaceAbove, string structure)
    {
        this.layers = layers;
        this.splitByFacing = splitByFacing;
        this.surfaceAbove = surfaceAbove;
        this.structure = structure;
    }

    public static TerrainLayerStack Build(IList<TerrainLayerSlot> slots, Vector3 gridMin, float cell, bool splitByFacing, float surfaceAbove)
    {
        var compiled = new List<CompiledLayer>();
        var structure = new StringBuilder();
        if (slots != null)
            foreach (TerrainLayerSlot slot in slots)
            {
                if (slot.layer == null || !slot.enabled) continue;
                var layer = CompiledLayer.Build(slot, gridMin, cell);
                compiled.Add(layer);
                structure.Append(slot.layer.name).Append('@').Append(slot.offset).Append('/').Append(slot.yaw).Append(';');
            }
        structure.Append(splitByFacing).Append(surfaceAbove);
        return new TerrainLayerStack(compiled.ToArray(), splitByFacing, surfaceAbove, structure.ToString());
    }

    /// <summary>Text that changes whenever the result changes (for the saved chunk mesh check).</summary>
    public string Signature()
    {
        var text = new StringBuilder(structure);
        foreach (CompiledLayer layer in layers)
        {
            text.Append('|');
            foreach (CompiledStamp stamp in layer.stamps) text.Append(stamp.signature).Append(',');
            text.Append(layer.source.SculptSampleCount).Append('#').Append(SculptHash(layer.sculpt));
        }
        return Hash128.Compute(text.ToString()).ToString();
    }

    private static int SculptHash(Dictionary<Vector3Int, float> table)
    {
        unchecked
        {
            int hash = 17;
            foreach (var pair in table) hash += pair.Key.GetHashCode() * 31 ^ pair.Value.GetHashCode();
            return hash;
        }
    }

    /// <summary>The layers and stamps that can touch a box (null when none do).</summary>
    public View ViewFor(Bounds box)
    {
        List<View.Entry> entries = null;
        foreach (CompiledLayer layer in layers)
        {
            List<CompiledStamp> stamps = null;
            foreach (CompiledStamp stamp in layer.stamps)
                if (stamp.bounds.Intersects(box)) (stamps ??= new List<CompiledStamp>()).Add(stamp);
            bool sculpt = layer.hasSculpt && layer.sculptBounds.Intersects(box);
            if (stamps == null && !sculpt) continue;
            (entries ??= new List<View.Entry>()).Add(new View.Entry { layer = layer, stamps = stamps?.ToArray() ?? System.Array.Empty<CompiledStamp>(), sculpt = sculpt });
        }
        return entries == null ? null : new View(entries.ToArray());
    }

    /// <summary>Applies every layer at one point (slower than a View; for single samples).</summary>
    public float Apply(Vector3 p, Vector3Int key, float density)
    {
        foreach (CompiledLayer layer in layers)
        {
            foreach (CompiledStamp stamp in layer.stamps) density = stamp.Apply(p, density);
            if (layer.hasSculpt && layer.sculptBounds.Contains(p)) density += layer.SculptAt(p, key);
        }
        return density;
    }

    /// <summary>True when some layer can change this column (x, z in world-local metres).</summary>
    public bool CoversColumn(float x, float z)
    {
        foreach (CompiledLayer layer in layers)
        {
            foreach (CompiledStamp stamp in layer.stamps)
                if (x >= stamp.bounds.min.x && x <= stamp.bounds.max.x && z >= stamp.bounds.min.z && z <= stamp.bounds.max.z) return true;
            if (layer.hasSculpt && x >= layer.sculptBounds.min.x && x <= layer.sculptBounds.max.x && z >= layer.sculptBounds.min.z && z <= layer.sculptBounds.max.z) return true;
        }
        return false;
    }

    /// <summary>
    /// Where the terrain can differ between two stacks (world-local), or null when nothing changed. Brush strokes
    /// change sculpt tables in place and rebuild their own chunks, so only replaced tables (undo, merges) count here.
    /// </summary>
    public static Bounds? Difference(TerrainLayerStack before, TerrainLayerStack after)
    {
        Bounds? dirty = null;
        void Add(Bounds b) { if (dirty == null) dirty = b; else { Bounds d = dirty.Value; d.Encapsulate(b); dirty = d; } }
        void AddAll(TerrainLayerStack stack)
        {
            if (stack == null) return;
            foreach (CompiledLayer layer in stack.layers)
            {
                foreach (CompiledStamp stamp in layer.stamps) Add(stamp.bounds);
                if (layer.hasSculpt) Add(layer.sculptBounds);
            }
        }
        if (before == null || after == null || before.structure != after.structure || before.layers.Length != after.layers.Length)
        {
            AddAll(before);
            AddAll(after);
            return dirty;
        }
        for (int i = 0; i < after.layers.Length; i++)
        {
            CompiledLayer a = before.layers[i], b = after.layers[i];
            var old = new Dictionary<string, CompiledStamp>();
            foreach (CompiledStamp stamp in a.stamps) old[stamp.signature] = stamp;
            var fresh = new HashSet<string>();
            bool reordered = a.stamps.Length != b.stamps.Length;
            for (int s = 0; s < b.stamps.Length; s++)
            {
                fresh.Add(b.stamps[s].signature);
                if (!old.ContainsKey(b.stamps[s].signature)) Add(b.stamps[s].bounds);
                else if (!reordered && a.stamps[s].signature != b.stamps[s].signature) reordered = true;
            }
            foreach (CompiledStamp stamp in a.stamps) if (!fresh.Contains(stamp.signature)) Add(stamp.bounds);
            if (reordered)
            {
                foreach (CompiledStamp stamp in a.stamps) Add(stamp.bounds);
                foreach (CompiledStamp stamp in b.stamps) Add(stamp.bounds);
            }
            if (!ReferenceEquals(a.sculpt, b.sculpt))
            {
                Bounds? changed = b.SculptDifference(a.sculpt);
                if (changed != null) Add(changed.Value);
            }
        }
        return dirty;
    }

    internal sealed class View
    {
        internal struct Entry { public CompiledLayer layer; public CompiledStamp[] stamps; public bool sculpt; }
        private readonly Entry[] entries;
        public View(Entry[] entries) => this.entries = entries;

        public float Apply(Vector3 p, Vector3Int key, float density)
        {
            for (int i = 0; i < entries.Length; i++)
            {
                CompiledStamp[] stamps = entries[i].stamps;
                for (int s = 0; s < stamps.Length; s++) density = stamps[s].Apply(p, density);
                if (entries[i].sculpt) density += entries[i].layer.SculptAt(p, key);
            }
            return density;
        }
    }
}

/// <summary>One layer slot compiled for a world grid.</summary>
internal sealed class CompiledLayer
{
    public TerrainLayer source;
    public CompiledStamp[] stamps;
    public Dictionary<Vector3Int, float> sculpt;
    public Matrix4x4 worldToLayer, layerToWorld;
    public float cell;
    public Vector3 latticeOrigin;
    /// <summary>World grid sample key + offset = layer sculpt key, when the lattices line up.</summary>
    public bool aligned;
    public Vector3Int keyOffset;
    public bool hasSculpt;
    public Bounds sculptBounds;

    public static CompiledLayer Build(TerrainLayerSlot slot, Vector3 gridMin, float worldCell)
    {
        TerrainLayer layer = slot.layer;
        var compiled = new CompiledLayer
        {
            source = layer,
            layerToWorld = slot.LayerToWorld,
            sculpt = layer.SculptTable,
            cell = layer.SculptCellSize,
            latticeOrigin = layer.SculptOrigin,
        };
        compiled.worldToLayer = compiled.layerToWorld.inverse;
        var stamps = new List<CompiledStamp>();
        foreach (TerrainStamp stamp in layer.stamps)
        {
            CompiledStamp built = CompiledStamp.Compile(stamp, compiled.layerToWorld);
            if (built != null) stamps.Add(built);
        }
        compiled.stamps = stamps.ToArray();

        // Lattices line up when the layer is not turned, has the world's spacing and an origin on the world's grid.
        Vector3 shift = (gridMin - slot.offset - compiled.latticeOrigin) / Mathf.Max(compiled.cell, 1e-4f);
        Vector3Int rounded = Vector3Int.RoundToInt(shift);
        compiled.aligned = Mathf.Abs(Mathf.DeltaAngle(0f, slot.yaw)) < 1e-3f && Mathf.Abs(compiled.cell - worldCell) < 1e-5f &&
                           (shift - (Vector3)rounded).sqrMagnitude < 1e-6f;
        compiled.keyOffset = rounded;
        if (layer.TryGetSculptBounds(out Bounds local))
        {
            local.Expand(compiled.cell * 2f);
            compiled.sculptBounds = Transform(local, compiled.layerToWorld);
            compiled.hasSculpt = true;
        }
        return compiled;
    }

    /// <summary>Grows the sculpt bounds while a brush adds edits (world-local point).</summary>
    public void Include(Vector3 worldLocal)
    {
        var b = new Bounds(worldLocal, Vector3.one * cell * 4f);
        if (!hasSculpt) { sculptBounds = b; hasSculpt = true; }
        else sculptBounds.Encapsulate(b);
    }

    /// <summary>The layer's sculpt change at a world grid sample.</summary>
    public float SculptAt(Vector3 worldLocal, Vector3Int worldKey)
    {
        if (aligned) return sculpt.TryGetValue(worldKey + keyOffset, out float exact) ? exact : 0f;
        Vector3 g = (worldToLayer.MultiplyPoint3x4(worldLocal) - latticeOrigin) / cell;
        Vector3Int lo = Vector3Int.FloorToInt(g);
        Vector3 f = g - lo;
        float value = 0f;
        for (int i = 0; i < 8; i++)
        {
            int x = i & 1, y = (i >> 1) & 1, z = (i >> 2) & 1;
            if (!sculpt.TryGetValue(lo + new Vector3Int(x, y, z), out float v)) continue;
            value += v * (x == 0 ? 1f - f.x : f.x) * (y == 0 ? 1f - f.y : f.y) * (z == 0 ? 1f - f.z : f.z);
        }
        return value;
    }

    public Bounds? SculptDifference(Dictionary<Vector3Int, float> previous)
    {
        Bounds? dirty = null;
        void Add(Vector3Int key)
        {
            Vector3 p = layerToWorld.MultiplyPoint3x4(latticeOrigin + (Vector3)key * cell);
            if (dirty == null) dirty = new Bounds(p, Vector3.one * cell * 4f);
            else { Bounds d = dirty.Value; d.Encapsulate(new Bounds(p, Vector3.one * cell * 4f)); dirty = d; }
        }
        foreach (var pair in sculpt) if (!previous.TryGetValue(pair.Key, out float v) || v != pair.Value) Add(pair.Key);
        foreach (var pair in previous) if (!sculpt.ContainsKey(pair.Key)) Add(pair.Key);
        return dirty;
    }

    private static Bounds Transform(Bounds local, Matrix4x4 matrix)
    {
        Vector3 min = local.min, max = local.max;
        var result = new Bounds(matrix.MultiplyPoint3x4(min), Vector3.zero);
        for (int i = 1; i < 8; i++)
            result.Encapsulate(matrix.MultiplyPoint3x4(new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z)));
        return result;
    }
}
