using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Editor operations on level layers, shared by the Level Editor window and command-line / AI use
/// (unity command script eval ... LevelLayerTools.ImportJsonIntoOpenScene("path")). Nothing here deletes saved
/// terrain: conversions keep a backup copy, merges keep the merged layer asset.
/// </summary>
public static class LevelLayerTools
{
    public const string LayersRoot = "Assets/Terrain/Layers";
    public const string LevelLayersRootName = "Level Layers";

    public static string FolderFor(Scene scene) => LayersRoot + "/" + (string.IsNullOrEmpty(scene.name) ? "Untitled" : scene.name);

    // ---------------- Slots ----------------

    public static List<TerrainLayerSlot> Slots(ProceduralWorld world) => new List<TerrainLayerSlot>(world.LayerSlots);

    /// <summary>Writes the world's layer list (undoable) and rebuilds what changed.</summary>
    public static void SetSlots(ProceduralWorld world, IList<TerrainLayerSlot> slots, string undoName = "Change Level Layers")
    {
        var serialized = new SerializedObject(world);
        SerializedProperty list = serialized.FindProperty("layers");
        list.arraySize = slots.Count;
        for (int i = 0; i < slots.Count; i++)
        {
            SerializedProperty item = list.GetArrayElementAtIndex(i);
            item.FindPropertyRelative("layer").objectReferenceValue = slots[i].layer;
            item.FindPropertyRelative("enabled").boolValue = slots[i].enabled;
            item.FindPropertyRelative("offset").vector3Value = slots[i].offset;
            item.FindPropertyRelative("yaw").floatValue = slots[i].yaw;
        }
        Undo.RecordObject(world, undoName);
        serialized.ApplyModifiedProperties();
        if (world.gameObject.scene.IsValid()) EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
        world.RefreshLayers();
    }

    public static TerrainLayer CreateLayer(ProceduralWorld world, string name, TerrainLayerAuthor author, bool addToWorld = true, int index = -1)
    {
        string folder = FolderFor(world.gameObject.scene);
        EnsureFolder(folder);
        var layer = ScriptableObject.CreateInstance<TerrainLayer>();
        layer.author = author;
        string path = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + Safe(name) + ".asset");
        AssetDatabase.CreateAsset(layer, path);
        AssetDatabase.SaveAssetIfDirty(layer);
        if (addToWorld) AddLayer(world, layer, Vector3.zero, index);
        return layer;
    }

    public static void AddLayer(ProceduralWorld world, TerrainLayer layer, Vector3 offset, int index = -1, float yaw = 0f)
    {
        List<TerrainLayerSlot> slots = Slots(world);
        if (slots.Any(s => s.layer == layer)) return;
        var slot = new TerrainLayerSlot { layer = layer, enabled = true, offset = offset, yaw = yaw };
        if (index < 0 || index > slots.Count) slots.Add(slot); else slots.Insert(index, slot);
        SetSlots(world, slots, "Add Layer");
    }

    // ---------------- Legacy sculpt -> layer ----------------

    /// <summary>
    /// Moves the saved terrain's old brush edits (stored by grid index) into a new layer stored in layer space, so
    /// they survive rebaking. The original asset is copied to *_BeforeLayers.asset first. Exact: the terrain is the same.
    /// </summary>
    public static TerrainLayer ConvertLegacySculpt(ProceduralWorld world)
    {
        TerrainSculptData data = world.SculptData;
        if (data == null || data.Edits.Count == 0) return null;
        string dataPath = AssetDatabase.GetAssetPath(data);
        string backup = AssetDatabase.GenerateUniqueAssetPath(Path.ChangeExtension(dataPath, null) + "_BeforeLayers.asset");
        AssetDatabase.SaveAssetIfDirty(data);
        if (!AssetDatabase.CopyAsset(dataPath, backup)) { Debug.LogError("Could not back up " + dataPath + "; nothing converted."); return null; }

        Vector3 gridMin = world.ComputeGridMinimumLocal();
        TerrainLayer layer = CreateLayer(world, world.gameObject.scene.name + " Sculpt (from saved terrain)", TerrainLayerAuthor.Human, false);
        layer.notes = "Brush edits converted from " + data.name + " on " + System.DateTime.Now.ToString("yyyy-MM-dd") + ". Backup: " + backup;
        layer.ReplaceSculpt(world.CellSize, gridMin, new Dictionary<Vector3Int, float>(data.Edits.ToDictionary(p => p.Key, p => p.Value)));
        EditorUtility.SetDirty(layer);
        AssetDatabase.SaveAssetIfDirty(layer);

        Undo.RegisterCompleteObjectUndo(data, "Convert Sculpt To Layer");
        data.ClearEdits();
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssetIfDirty(data);
        // Directly above the base, where the edits were before.
        AddLayer(world, layer, Vector3.zero, 0);
        if (world.LayoutReady) TerrainSculptWindow.ShowTerrain(world);
        Debug.Log("Converted " + layer.SculptSampleCount + " sculpt samples into layer " + AssetDatabase.GetAssetPath(layer) + " (backup " + backup + ").");
        return layer;
    }

    // ---------------- Capture / paste ----------------

    /// <summary>
    /// Captures the finished terrain (base, layers, legacy sculpt; no erosion) inside a world box into a new layer
    /// holding one Volume stamp. Add that layer to any world (this scene or another) to paste the terrain there.
    /// </summary>
    public static TerrainLayer CaptureRegion(ProceduralWorld world, Bounds worldBox, string name, float cell = 0f)
    {
        if (!world.LayoutReady) { Debug.LogError("Build the terrain first (Show Terrain)."); return null; }
        cell = cell > 0f ? cell : world.CellSize;
        string folder = FolderFor(world.gameObject.scene);
        TerrainVolumeData volume = Capture(p => world.SampleDensity(p, false), worldBox, cell, folder, name,
            world.gameObject.scene.name + " / " + world.name);
        if (volume == null) return null;
        TerrainLayer layer = CreateLayer(world, name, TerrainLayerAuthor.Imported, false);
        Vector3 centre = world.transform.InverseTransformPoint(worldBox.center);
        TerrainStamp stamp = TerrainStamp.Preset(TerrainStampShape.Volume, TerrainStampOperation.Replace, centre);
        stamp.name = name;
        stamp.volume = volume;
        stamp.blend = Mathf.Min(3f, Mathf.Min(worldBox.size.x, Mathf.Min(worldBox.size.y, worldBox.size.z)) * 0.1f);
        layer.stamps.Add(stamp);
        layer.notes = "Captured from " + volume.CapturedFrom + " at " + worldBox.center + " size " + worldBox.size + ".";
        layer.MarkChanged();
        EditorUtility.SetDirty(layer);
        AssetDatabase.SaveAssetIfDirty(layer);
        return layer;
    }

    /// <summary>Samples any density source (world space, positive = rock) on a grid into a volume asset.</summary>
    public static TerrainVolumeData Capture(System.Func<Vector3, float> density, Bounds worldBox, float cell, string folder, string name, string source)
    {
        var size = new Vector3Int(
            Mathf.Max(2, Mathf.CeilToInt(worldBox.size.x / cell) + 1),
            Mathf.Max(2, Mathf.CeilToInt(worldBox.size.y / cell) + 1),
            Mathf.Max(2, Mathf.CeilToInt(worldBox.size.z / cell) + 1));
        long count = (long)size.x * size.y * size.z;
        if (count > 40_000_000) { Debug.LogError("Capture box too big (" + count + " samples). Use a smaller box or a bigger cell."); return null; }
        var values = new float[count];
        Vector3 min = worldBox.center - (Vector3)(size - Vector3Int.one) * cell * 0.5f;
        try
        {
            for (int y = 0; y < size.y; y++)
            {
                if (y % 4 == 0 && EditorUtility.DisplayCancelableProgressBar("Capture Terrain", name, (float)y / size.y)) return null;
                for (int z = 0; z < size.z; z++) for (int x = 0; x < size.x; x++)
                    values[TerrainVolumeData.Index(x, y, z, size)] = density(min + new Vector3(x, y, z) * cell);
            }
        }
        finally { EditorUtility.ClearProgressBar(); }
        return StoreVolume(values, size, cell, folder, name, source);
    }

    /// <summary>Saves sampled densities (index with TerrainVolumeData.Index) as a volume asset in folder/Volumes.</summary>
    public static TerrainVolumeData StoreVolume(float[] values, Vector3Int size, float cell, string folder, string name, string source)
    {
        EnsureFolder(folder + "/Volumes");
        var volume = ScriptableObject.CreateInstance<TerrainVolumeData>();
        volume.Store(values, size, cell, source);
        AssetDatabase.CreateAsset(volume, AssetDatabase.GenerateUniqueAssetPath(folder + "/Volumes/" + Safe(name) + "_Volume.asset"));
        AssetDatabase.SaveAssetIfDirty(volume);
        return volume;
    }

    // ---------------- Copies, merges, resampling ----------------

    public static TerrainLayer Duplicate(TerrainLayer layer, string suffix = " Copy")
    {
        string path = AssetDatabase.GetAssetPath(layer);
        string target = AssetDatabase.GenerateUniqueAssetPath(Path.GetDirectoryName(path).Replace('\\', '/') + "/" + layer.name + suffix + ".asset");
        AssetDatabase.SaveAssetIfDirty(layer);
        if (!AssetDatabase.CopyAsset(path, target)) return null;
        var copy = AssetDatabase.LoadAssetAtPath<TerrainLayer>(target);
        foreach (TerrainStamp stamp in copy.stamps) if (stamp != null) stamp.id = TerrainStamp.NewId();
        copy.MarkChanged();
        EditorUtility.SetDirty(copy);
        return copy;
    }

    /// <summary>
    /// Bakes a layer's slot (offset and turn) and sculpt grid into a copy that sits exactly on this world's grid,
    /// so it can be sculpted here. The copy replaces the original in this world's stack; the original is kept.
    /// </summary>
    public static TerrainLayer ResampleToWorld(ProceduralWorld world, TerrainLayer layer)
    {
        if (!world.LayoutReady || !world.TryGetSlot(layer, out TerrainLayerSlot slot)) return null;
        TerrainLayer copy = Duplicate(layer, " (here)");
        Matrix4x4 toWorld = slot.LayerToWorld;
        Quaternion turn = Quaternion.Euler(0f, slot.yaw, 0f);
        foreach (TerrainStamp stamp in copy.stamps)
        {
            if (stamp == null) continue;
            stamp.position = toWorld.MultiplyPoint3x4(stamp.position);
            stamp.rotation = (turn * Quaternion.Euler(stamp.rotation)).eulerAngles;
        }
        for (int i = 0; i < copy.placements.Count; i++)
        {
            TerrainLayer.Placement p = copy.placements[i];
            p.position = toWorld.MultiplyPoint3x4(p.position);
            p.rotation = turn * p.rotation;
            copy.placements[i] = p;
        }
        var resampled = new Dictionary<Vector3Int, float>();
        float cell = world.CellSize;
        Vector3 gridMin = world.GridMinimum - world.transform.position;
        if (layer.TryGetSculptBounds(out Bounds local))
        {
            local.Expand(layer.SculptCellSize * 2f);
            Matrix4x4 toLayer = toWorld.inverse;
            Bounds box = TransformBounds(local, toWorld);
            Vector3Int min = Vector3Int.FloorToInt((box.min - gridMin) / cell), max = Vector3Int.CeilToInt((box.max - gridMin) / cell);
            for (int y = min.y; y <= max.y; y++) for (int z = min.z; z <= max.z; z++) for (int x = min.x; x <= max.x; x++)
            {
                Vector3 p = gridMin + new Vector3(x, y, z) * cell;
                float v = Trilinear(layer, toLayer.MultiplyPoint3x4(p));
                if (Mathf.Abs(v) > 1e-4f) resampled[new Vector3Int(x, y, z) - min] = v;
            }
            copy.ReplaceSculpt(cell, gridMin + (Vector3)min * cell, resampled);
        }
        else copy.ReplaceSculpt(cell, gridMin, null);
        copy.MarkChanged();
        EditorUtility.SetDirty(copy);
        AssetDatabase.SaveAssetIfDirty(copy);

        List<TerrainLayerSlot> slots = Slots(world);
        int index = slots.FindIndex(s => s.layer == layer);
        slots[index] = new TerrainLayerSlot { layer = copy, enabled = slot.enabled, offset = Vector3.zero, yaw = 0f };
        SetSlots(world, slots, "Resample Layer");
        LevelLayerObjects root = FindRoot(world, layer, false);
        if (root != null) { Undo.RecordObject(root, "Resample Layer"); root.layer = copy; root.name = RootName(copy); }
        return copy;
    }

    private static float Trilinear(TerrainLayer layer, Vector3 layerPoint)
    {
        Vector3 g = (layerPoint - layer.SculptOrigin) / layer.SculptCellSize;
        Vector3Int lo = Vector3Int.FloorToInt(g);
        Vector3 f = g - lo;
        float value = 0f;
        for (int i = 0; i < 8; i++)
        {
            int x = i & 1, y = (i >> 1) & 1, z = (i >> 2) & 1;
            float v = layer.GetSculpt(lo + new Vector3Int(x, y, z));
            if (v == 0f) continue;
            value += v * (x == 0 ? 1f - f.x : f.x) * (y == 0 ? 1f - f.y : f.y) * (z == 0 ? 1f - f.z : f.z);
        }
        return value;
    }

    /// <summary>
    /// Merges the layer at index into the one below it (stamps, sculpt and placements), then takes it out of the
    /// stack. Its asset is kept. Sculpt merges only between layers on the same grid.
    /// </summary>
    public static bool MergeDown(ProceduralWorld world, int index, out string problem)
    {
        problem = null;
        List<TerrainLayerSlot> slots = Slots(world);
        if (index <= 0 || index >= slots.Count) { problem = "Nothing below to merge into."; return false; }
        TerrainLayerSlot top = slots[index], below = slots[index - 1];
        if (top.layer == null || below.layer == null) { problem = "Empty slot."; return false; }
        Matrix4x4 topToBelow = below.LayerToWorld.inverse * top.LayerToWorld;
        Quaternion turn = Quaternion.Euler(0f, top.yaw - below.yaw, 0f);
        bool sameGrid = top.layer.SculptSampleCount == 0 || (Mathf.Abs(top.yaw - below.yaw) < 1e-3f &&
            Mathf.Abs(top.layer.SculptCellSize - below.layer.SculptCellSize) < 1e-5f);
        Vector3 shift = Vector3.zero;
        Vector3Int keyShift = Vector3Int.zero;
        if (sameGrid && top.layer.SculptSampleCount > 0)
        {
            if (below.layer.SculptSampleCount == 0) below.layer.SetSculptLattice(top.layer.SculptCellSize, topToBelow.MultiplyPoint3x4(top.layer.SculptOrigin));
            shift = (topToBelow.MultiplyPoint3x4(top.layer.SculptOrigin) - below.layer.SculptOrigin) / below.layer.SculptCellSize;
            keyShift = Vector3Int.RoundToInt(shift);
            sameGrid = (shift - (Vector3)keyShift).sqrMagnitude < 1e-6f;
        }
        if (!sameGrid) { problem = "The two layers' sculpt grids do not line up. Resample both to this world first."; return false; }

        Undo.RecordObject(below.layer, "Merge Layer Down");
        foreach (TerrainStamp stamp in top.layer.stamps)
        {
            if (stamp == null) continue;
            TerrainStamp copy = stamp.Clone();
            copy.position = topToBelow.MultiplyPoint3x4(copy.position);
            copy.rotation = (turn * Quaternion.Euler(copy.rotation)).eulerAngles;
            below.layer.stamps.Add(copy);
        }
        foreach (TerrainLayer.Placement p in top.layer.placements)
        {
            TerrainLayer.Placement moved = p;
            moved.position = topToBelow.MultiplyPoint3x4(p.position);
            moved.rotation = turn * p.rotation;
            below.layer.placements.Add(moved);
        }
        foreach (var pair in top.layer.Sculpt)
            below.layer.SetSculpt(pair.Key + keyShift, below.layer.GetSculpt(pair.Key + keyShift) + pair.Value);
        below.layer.MarkChanged();
        EditorUtility.SetDirty(below.layer);
        AssetDatabase.SaveAssetIfDirty(below.layer);

        // Scene objects of the merged layer move under the lower layer's root.
        LevelLayerObjects from = FindRoot(world, top.layer, false);
        if (from != null)
        {
            LevelLayerObjects to = FindRoot(world, below.layer, true);
            for (int i = from.transform.childCount - 1; i >= 0; i--) Undo.SetTransformParent(from.transform.GetChild(i), to.transform, "Merge Layer Down");
            Undo.DestroyObjectImmediate(from.gameObject);
        }
        slots.RemoveAt(index);
        SetSlots(world, slots, "Merge Layer Down");
        return true;
    }

    // ---------------- JSON ----------------

    public static string ExportJson(TerrainLayer layer, string path = null)
    {
        path ??= Path.ChangeExtension(AssetDatabase.GetAssetPath(layer), null) + ".layer.json";
        File.WriteAllText(path, JsonUtility.ToJson(LevelLayerJson.From(layer), true));
        AssetDatabase.ImportAsset(path);
        return path;
    }

    /// <summary>Applies JSON text to a layer, rebuilds the world and (when the text lists placements) respawns them.</summary>
    public static List<string> ImportJson(ProceduralWorld world, TerrainLayer layer, string text)
    {
        var parsed = JsonUtility.FromJson<LevelLayerJson>(text);
        if (parsed == null) return new List<string> { "Not readable as layer JSON." };
        bool placements = text.Contains("\"placements\"");
        Undo.RecordObject(layer, "Import Layer JSON");
        List<string> problems = parsed.ApplyTo(layer, placements);
        EditorUtility.SetDirty(layer);
        AssetDatabase.SaveAssetIfDirty(layer);
        if (world != null)
        {
            world.RefreshLayers();
            if (placements) SpawnPlacements(world, layer, true);
        }
        return problems;
    }

    /// <summary>
    /// Command-line entry for AI tools: imports a .json layer file into the open scene's world. The layer named in the
    /// file is found in this scene's layer folder (or made, on top of the stack) and replaced by the file's stamps and
    /// placements. Human layers are left alone unless the file names one. Returns a report.
    /// </summary>
    public static string ImportJsonIntoOpenScene(string jsonPath, bool saveScene = false)
    {
        ProceduralWorld world = Object.FindFirstObjectByType<ProceduralWorld>();
        if (world == null) return "No ProceduralWorld in the open scene.";
        if (!world.LayoutReady) TerrainSculptWindow.ShowTerrain(world);
        string text = File.ReadAllText(jsonPath);
        var parsed = JsonUtility.FromJson<LevelLayerJson>(text);
        if (parsed == null || string.IsNullOrEmpty(parsed.layer)) return "The file has no \"layer\" name.";
        TerrainLayer layer = world.LayerSlots.Select(s => s.layer).FirstOrDefault(l => l != null && l.name == parsed.layer);
        if (layer == null)
        {
            string folder = FolderFor(world.gameObject.scene);
            layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(folder + "/" + Safe(parsed.layer) + ".asset");
            if (layer != null) AddLayer(world, layer, Vector3.zero);
            else
            {
                System.Enum.TryParse(parsed.author ?? "AI", true, out TerrainLayerAuthor author);
                layer = CreateLayer(world, parsed.layer, author);
            }
        }
        List<string> problems = ImportJson(world, layer, text);
        if (saveScene) EditorSceneManager.SaveScene(world.gameObject.scene);
        var report = new StringBuilder("Imported " + jsonPath + " into layer " + AssetDatabase.GetAssetPath(layer) +
            ": " + layer.stamps.Count + " stamps, " + layer.placements.Count + " placements.");
        foreach (string problem in problems) report.Append("\n  problem: ").Append(problem);
        return report.ToString();
    }

    /// <summary>A text summary of the open scene's level (layers, stamps, bounds) for AI tools.</summary>
    public static string Describe(ProceduralWorld world)
    {
        var text = new StringBuilder();
        text.AppendLine("World '" + world.name + "' in " + world.gameObject.scene.path + ", position " + world.transform.position +
                        ", size " + world.WorldSize + ", cell " + world.CellSize + (world.LayoutReady ? ", bounds " + world.VolumeBounds : ""));
        text.AppendLine("Base: " + (world.UsingSculptedTerrain ? "saved terrain " + world.SculptData.name + " (" + world.SculptData.Edits.Count + " legacy sculpt samples)" : "inspector recipe"));
        int i = 0;
        foreach (TerrainLayerSlot slot in world.LayerSlots)
        {
            TerrainLayer layer = slot.layer;
            text.Append("Layer ").Append(i++).Append(": ");
            if (layer == null) { text.AppendLine("(empty)"); continue; }
            text.AppendLine(layer.name + " [" + layer.author + "]" + (slot.enabled ? "" : " OFF") + " offset " + slot.offset + " yaw " + slot.yaw +
                            ", " + layer.stamps.Count + " stamps, " + layer.SculptSampleCount + " sculpt samples, " + layer.placements.Count + " placements" +
                            " (" + AssetDatabase.GetAssetPath(layer) + ")");
            foreach (TerrainStamp s in layer.stamps)
                if (s != null) text.AppendLine("    " + s.id + " " + s.shape + " " + s.operation + " at " + s.position + " size " + s.size + (s.enabled ? "" : " OFF"));
        }
        return text.ToString();
    }

    // ---------------- Placements ----------------

    public static string RootName(TerrainLayer layer) => "Layer · " + (layer != null ? layer.name : "?");

    /// <summary>The scene root holding a layer's placed objects (made under 'Level Layers' when asked).</summary>
    public static LevelLayerObjects FindRoot(ProceduralWorld world, TerrainLayer layer, bool create)
    {
        Scene scene = world.gameObject.scene;
        foreach (LevelLayerObjects candidate in Object.FindObjectsByType<LevelLayerObjects>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (candidate.layer == layer && candidate.gameObject.scene == scene) return candidate;
        if (!create) return null;
        GameObject container = scene.GetRootGameObjects().FirstOrDefault(g => g.name == LevelLayersRootName);
        if (container == null)
        {
            container = new GameObject(LevelLayersRootName);
            SceneManager.MoveGameObjectToScene(container, scene);
            Undo.RegisterCreatedObjectUndo(container, "Create Level Layers");
        }
        var root = new GameObject(RootName(layer)).AddComponent<LevelLayerObjects>();
        root.layer = layer;
        root.world = world;
        root.transform.SetParent(container.transform, false);
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Create Layer Root");
        return root;
    }

    /// <summary>Saves the prefab instances under a layer's root into the layer asset (layer space).</summary>
    public static int StorePlacements(ProceduralWorld world, TerrainLayer layer)
    {
        LevelLayerObjects root = FindRoot(world, layer, false);
        if (root == null) return 0;
        var list = new List<TerrainLayer.Placement>();
        world.TryGetSlot(layer, out TerrainLayerSlot slot);
        Matrix4x4 worldToLayer = slot.LayerToWorld.inverse * world.transform.worldToLocalMatrix;
        Quaternion toLayerTurn = Quaternion.Inverse(world.transform.rotation * Quaternion.Euler(0f, slot.yaw, 0f));
        foreach (Transform child in root.transform)
        {
            var prefab = PrefabUtility.GetCorrespondingObjectFromSource(child.gameObject);
            if (prefab == null || !PrefabUtility.IsAnyPrefabInstanceRoot(child.gameObject)) continue;
            Vector3 baseScale = prefab.transform.localScale;
            Vector3 scale = child.localScale;
            list.Add(new TerrainLayer.Placement
            {
                prefab = prefab, name = child.name,
                position = worldToLayer.MultiplyPoint3x4(child.position),
                rotation = toLayerTurn * child.rotation,
                scale = new Vector3(Ratio(scale.x, baseScale.x), Ratio(scale.y, baseScale.y), Ratio(scale.z, baseScale.z)),
            });
        }
        bool same = list.Count == layer.placements.Count && !list.Where((p, i) => !Same(p, layer.placements[i])).Any();
        if (same) return list.Count;
        Undo.RecordObject(layer, "Store Placements");
        layer.placements = list;
        layer.MarkChanged();
        EditorUtility.SetDirty(layer);
        return list.Count;
    }

    private static float Ratio(float a, float b) => Mathf.Abs(b) < 1e-6f ? a : a / b;

    private static bool Same(TerrainLayer.Placement a, TerrainLayer.Placement b) =>
        a.prefab == b.prefab && a.name == b.name && (a.position - b.position).sqrMagnitude < 1e-8f &&
        Quaternion.Angle(a.rotation, b.rotation) < 1e-3f && (a.scale - b.scale).sqrMagnitude < 1e-8f;

    /// <summary>Instantiates the layer's saved placements in this scene (replacing its current objects when asked).</summary>
    public static int SpawnPlacements(ProceduralWorld world, TerrainLayer layer, bool replace)
    {
        LevelLayerObjects root = FindRoot(world, layer, true);
        if (replace)
            for (int i = root.transform.childCount - 1; i >= 0; i--) Undo.DestroyObjectImmediate(root.transform.GetChild(i).gameObject);
        world.TryGetSlot(layer, out TerrainLayerSlot slot);
        Matrix4x4 layerToScene = world.transform.localToWorldMatrix * slot.LayerToWorld;
        Quaternion turn = world.transform.rotation * Quaternion.Euler(0f, slot.yaw, 0f);
        int made = 0;
        foreach (TerrainLayer.Placement p in layer.placements)
        {
            if (p.prefab == null) continue;
            var placed = (GameObject)PrefabUtility.InstantiatePrefab(p.prefab, root.gameObject.scene);
            Undo.RegisterCreatedObjectUndo(placed, "Spawn Placements");
            placed.transform.SetParent(root.transform, true);
            if (!string.IsNullOrEmpty(p.name)) placed.name = p.name;
            Quaternion rotation = p.rotation.x == 0f && p.rotation.y == 0f && p.rotation.z == 0f && p.rotation.w == 0f ? Quaternion.identity : p.rotation;
            placed.transform.SetPositionAndRotation(layerToScene.MultiplyPoint3x4(p.position), turn * rotation);
            Vector3 scale = p.scale == Vector3.zero ? Vector3.one : p.scale;
            placed.transform.localScale = Vector3.Scale(p.prefab.transform.localScale, scale);
            if (placed.GetComponentInChildren<Rigidbody>() != null && placed.GetComponent<SettleWhenGroundReady>() == null)
                Undo.AddComponent<SettleWhenGroundReady>(placed);
            made++;
        }
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        return made;
    }

    // ---------------- Saved chunk meshes ----------------

    /// <summary>Saves the finished chunk meshes so Play loads the world without generating it (rebake after edits).</summary>
    public static string BakeChunkMeshes(ProceduralWorld world)
    {
        string folder = FolderFor(world.gameObject.scene);
        EnsureFolder(folder);
        string path = folder + "/" + world.gameObject.scene.name + "_ChunkMeshes.bytes";
        if (world.ChunkCache != null) path = AssetDatabase.GetAssetPath(world.ChunkCache);
        byte[] bytes;
        try
        {
            EditorUtility.DisplayProgressBar("Level", "Building every chunk...", 0.5f);
            bytes = world.BuildChunkCache();
        }
        finally { EditorUtility.ClearProgressBar(); }
        File.WriteAllBytes(path, bytes);
        AssetDatabase.ImportAsset(path);
        Undo.RecordObject(world, "Bake Chunk Meshes");
        world.ChunkCache = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
        EditorUtility.SetDirty(world);
        EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
        TerrainSculptWindow.ShowTerrain(world);
        return path;
    }

    // ---------------- Helpers ----------------

    public static string Safe(string name) => System.Text.RegularExpressions.Regex.Replace(string.IsNullOrEmpty(name) ? "Layer" : name, "[^A-Za-z0-9 _()-]", "_").Trim();

    public static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }

    public static Bounds TransformBounds(Bounds local, Matrix4x4 matrix)
    {
        Vector3 min = local.min, max = local.max;
        var result = new Bounds(matrix.MultiplyPoint3x4(min), Vector3.zero);
        for (int i = 1; i < 8; i++)
            result.Encapsulate(matrix.MultiplyPoint3x4(new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z)));
        return result;
    }
}
