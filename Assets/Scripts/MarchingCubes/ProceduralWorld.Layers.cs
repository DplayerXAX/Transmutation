using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Level layers (see Layers/ and the Level Editor README): an ordered stack of TerrainLayer assets applied on top of
/// the world's base (its recipe or saved layout, plus legacy sculpt). Stamps and sculpt in a layer live in the
/// layer's own space, so rebaking the base, moving a layer or using it in another scene keeps every edit.
/// </summary>
public sealed partial class ProceduralWorld
{
    [Header("Level Layers")]
    [Tooltip("Non-destructive edit layers, applied bottom (first) to top (last) on top of the base terrain. Edit them with Tools > Capstone > Terrain > Level Editor.")]
    [SerializeField] private List<TerrainLayerSlot> layers = new List<TerrainLayerSlot>();
    [Tooltip("Upward faces above Surface Material Above use the surface material, everything else the inner material. For layered worlds (e.g. an Empty base).")]
    [SerializeField] private bool splitMaterialByFacing;
    [Tooltip("Local height above which upward faces count as surface (used with Split Material By Facing).")]
    [SerializeField] private float surfaceMaterialAbove;
    [Tooltip("Build the terrain in the Scene view when the scene opens (layered worlds), so it is visible and editable without pressing Play.")]
    [SerializeField] private bool showInEditMode = true;

    private TerrainLayerStack layerStack;

    public IReadOnlyList<TerrainLayerSlot> LayerSlots => layers;
    public bool HasLayers
    {
        get
        {
            foreach (TerrainLayerSlot slot in layers) if (slot.layer != null) return true;
            return false;
        }
    }
    public bool ShowInEditMode => showInEditMode;
    /// <summary>Layers can be edited in the Scene view (built, not playing).</summary>
    public bool CanEditLayers => LayoutReady && !Application.isPlaying;

    private string LayerCacheKey => layerStack == null || layerStack.IsEmpty ? "" : "|layers:" + layerStack.Signature();

    private void CompileLayers()
    {
        layerStack = TerrainLayerStack.Build(layers, gridMin, CellSize, splitMaterialByFacing, surfaceMaterialAbove);
        if (layerStack.IsEmpty && !splitMaterialByFacing) layerStack = null;
    }

    /// <summary>The slot (offset, turn) through which this world uses a layer, if it does.</summary>
    public bool TryGetSlot(TerrainLayer layer, out TerrainLayerSlot slot)
    {
        foreach (TerrainLayerSlot s in layers)
            if (s.layer == layer) { slot = s; return true; }
        slot = default;
        return false;
    }

    /// <summary>World-local position of a point in a layer's space (through this world's slot for it).</summary>
    public Vector3 LayerToWorldLocal(TerrainLayer layer, Vector3 layerPoint) =>
        TryGetSlot(layer, out TerrainLayerSlot slot) ? slot.LayerToWorld.MultiplyPoint3x4(layerPoint) : layerPoint;

    public Vector3 WorldLocalToLayer(TerrainLayer layer, Vector3 worldLocal) =>
        TryGetSlot(layer, out TerrainLayerSlot slot) ? slot.LayerToWorld.inverse.MultiplyPoint3x4(worldLocal) : worldLocal;

    /// <summary>
    /// Re-reads every layer after a change (stamps moved, layer added, undo...) and, in edit mode, rebuilds only the
    /// chunks where the terrain can differ. Returns false when the world is not built.
    /// </summary>
    public bool RefreshLayers()
    {
        if (!LayoutReady) return false;
        // A layer now reaching above the grid needs a taller grid: build again.
        if (LayersTop() > gridMin.y + chunkCount.y * ChunkWidth - CellSize)
        {
            if (Application.isPlaying) Generate(false); else Generate(true);
            return true;
        }
        TerrainLayerStack before = layerStack;
        CompileLayers();
        Bounds? dirty = TerrainLayerStack.Difference(before ?? Empty(), layerStack ?? Empty());
        if (before != null && layerStack != null && before.splitByFacing != layerStack.splitByFacing) dirty = VolumeBoundsLocal;
        if (dirty == null) return true;
        if (Application.isPlaying) { Generate(false); return true; }
        RebuildLocal(dirty.Value);
        return true;
    }

    /// <summary>Highest local point any enabled layer can change (float.MinValue when none).</summary>
    private float LayersTop()
    {
        float top = float.MinValue;
        foreach (TerrainLayerSlot slot in layers)
        {
            if (slot.layer == null || !slot.enabled) continue;
            foreach (TerrainStamp stamp in slot.layer.stamps)
            {
                CompiledStamp compiled = CompiledStamp.Compile(stamp, slot.LayerToWorld);
                if (compiled != null) top = Mathf.Max(top, compiled.bounds.max.y);
            }
            if (slot.layer.TryGetSculptBounds(out Bounds sculpted))
                top = Mathf.Max(top, slot.LayerToWorld.MultiplyPoint3x4(sculpted.max).y);
        }
        return top;
    }

    /// <summary>True when a stamp reaches past this world's sides (x, z), where it is cut off.</summary>
    public bool StampOutsideWorld(TerrainLayer layer, TerrainStamp stamp)
    {
        if (!LayoutReady || !TryGetSlot(layer, out TerrainLayerSlot slot)) return false;
        CompiledStamp compiled = CompiledStamp.Compile(stamp, slot.LayerToWorld);
        if (compiled == null) return false;
        Bounds world = VolumeBoundsLocal;
        return compiled.bounds.min.x < world.min.x || compiled.bounds.max.x > world.max.x ||
               compiled.bounds.min.z < world.min.z || compiled.bounds.max.z > world.max.z || compiled.bounds.min.y < world.min.y;
    }

    private TerrainLayerStack Empty() => TerrainLayerStack.Build(null, gridMin, CellSize, splitMaterialByFacing, surfaceMaterialAbove);

    private Bounds VolumeBoundsLocal => new Bounds(gridMin + (Vector3)chunkCount * ChunkWidth * 0.5f, (Vector3)chunkCount * ChunkWidth);

    /// <summary>Rebuilds (edit mode, right away) every chunk touching a world-local box.</summary>
    private void RebuildLocal(Bounds local)
    {
        local.Expand(CellSize * 4f);
        Vector3Int min = Vector3Int.Max(ChunkAt(local.min), Vector3Int.zero);
        Vector3Int max = Vector3Int.Min(ChunkAt(local.max), chunkCount - Vector3Int.one);
        var coords = new HashSet<Vector3Int>();
        for (int y = min.y; y <= max.y; y++) for (int z = min.z; z <= max.z; z++) for (int x = min.x; x <= max.x; x++)
            coords.Add(new Vector3Int(x, y, z));
        if (coords.Count == 0) return;
        RebuildNow(coords, new Bounds(transform.TransformPoint(local.center), local.size));
    }

    // ---------------- Sculpting into a layer ----------------

    /// <summary>
    /// Whether brushes can write into this layer here: it must be in the stack, not turned, and its sculpt lattice
    /// must sit on this world's sample grid. A layer with no sculpt yet is lined up automatically.
    /// </summary>
    public bool CanSculptLayer(TerrainLayer layer, out string reason)
    {
        reason = null;
        if (!CanEditLayers) { reason = "Build the terrain in the Scene view first."; return false; }
        if (layer == null || !TryGetSlot(layer, out TerrainLayerSlot slot)) { reason = "The layer is not in this world's stack."; return false; }
        if (!slot.enabled) { reason = "The layer is switched off."; return false; }
        if (Mathf.Abs(Mathf.DeltaAngle(0f, slot.yaw)) > 1e-3f) { reason = "Turned layers cannot be sculpted (set Yaw to 0, or Resample)."; return false; }
        if (layer.SculptSampleCount == 0) return true;
        CompiledLayer compiled = Compiled(layer);
        if (compiled != null && compiled.aligned) return true;
        reason = "This layer's sculpt grid does not line up with this world's grid (moved by a fraction of a cell, other cell size, or another world). Use Resample To This World.";
        return false;
    }

    private CompiledLayer Compiled(TerrainLayer layer)
    {
        if (layerStack == null) return null;
        foreach (CompiledLayer compiled in layerStack.layers) if (compiled.source == layer) return compiled;
        return null;
    }

    /// <summary>
    /// One brush dab into a layer (edit mode). Same tools and amounts as <see cref="Sculpt"/>; Erase pulls this
    /// layer's own sculpt back to nothing, Noise roughens and Terrace makes steps of terraceStep metres.
    /// </summary>
    public bool SculptLayer(TerrainLayer layer, TerrainSculptTool tool, Vector3 worldPoint, float radius, float amount, float flattenHeight, float terraceStep = 2f)
    {
        if (!CanSculptLayer(layer, out _) || radius <= 0f || amount <= 0f) return false;
        TryGetSlot(layer, out TerrainLayerSlot slot);
        if (layer.SculptSampleCount == 0)
        {
            // Line the empty lattice up with this world's samples: layer space = world-local - offset.
            float cell = CellSize;
            Vector3 origin = gridMin - slot.offset;
            if (!layer.SetSculptLattice(cell, origin)) return false;
            CompileLayers();
        }
        CompiledLayer compiled = Compiled(layer);
        if (compiled == null || !compiled.aligned) return false;
        Vector3Int offset = compiled.keyOffset;
        bool changed = SculptCore(tool, worldPoint, radius, amount, flattenHeight, terraceStep,
            key => layer.GetSculpt(key + offset),
            (key, delta) =>
            {
                layer.SetSculpt(key + offset, delta);
                compiled.Include(gridMin + (Vector3)key * CellSize);
            });
        return changed;
    }

    /// <summary>
    /// The local grid minimum this world's current settings or saved layout give, without building it (the corner
    /// legacy sculpt sample (0, 0, 0) sits on). Uses the built grid when the world is built.
    /// </summary>
    public Vector3 ComputeGridMinimumLocal()
    {
        if (LayoutReady) return gridMin;
        DensityField savedField = field;
        Vector3 savedMin = gridMin;
        Vector3Int savedCount = chunkCount;
        float savedTop = yMax, savedBottom = yMin;
        try
        {
            if (!UseSavedLayout()) { PrepareLayout(); field = new DensityField(this); ApplyLeafScale(); }
            PrepareGrid(SculptHeadroom);
            return gridMin;
        }
        finally
        {
            field = savedField;
            gridMin = savedMin;
            chunkCount = savedCount;
            yMax = savedTop;
            yMin = savedBottom;
        }
    }

    // ---------------- Heights ----------------

    /// <summary>Column heights where a layer reaches: walks the real (layered) density from the top of the grid.</summary>
    private void LayeredColumn(Vector3 local, ref float surface, ref float ceiling, ref float ground)
    {
        float cell = CellSize;
        float top = gridMin.y + chunkCount.y * ChunkWidth - cell;
        float bottom = gridMin.y + cell;
        if (!Crossing(local, top, bottom, true, out float found)) return;
        surface = found;
        if (!Crossing(local, surface - cell * 0.5f, bottom, false, out float air)) return;
        ceiling = air;
        if (Crossing(local, air - cell * 0.5f, bottom, true, out float floor)) ground = floor;
    }

    private float ApplyLayers(Vector3 local, Vector3Int key, float density) =>
        layerStack == null || layerStack.IsEmpty ? density : layerStack.Apply(local, key, density);
}
