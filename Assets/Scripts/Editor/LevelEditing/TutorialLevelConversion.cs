using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Capstone > Tutorial Cave > Convert To Level Layers (Open Scene): the first scene moved onto level layers.
/// Scene_Tutorial's cave was a one-off mesh baked from TutorialCaveBlock's code; this captures that exact shape into a
/// layer (a Volume stamp) on a ProceduralWorld with an Empty base, adds empty Human and AI layers on top, checks the
/// floors match, saves chunk meshes for a fast Play start and switches the old meshes off.
///
/// Nothing is deleted: the Tutorial Cave Block object (and its inspector shape values) stays, its baked chunk meshes are
/// only deactivated, and Tutorial Contents is untouched. Recapture Cave copies a re-tuned block into the layer again.
/// </summary>
public static class TutorialLevelConversion
{
    public const string WorldName = "Level World (Tutorial)";
    private const string CaveLayerName = "Tutorial Cave (from block)";
    private const float Margin = 1.5f;

    [MenuItem("Tools/Capstone/Tutorial Cave/Convert To Level Layers (Open Scene)")]
    public static void ConvertMenu()
    {
        string report = Convert(true);
        Debug.Log(report);
        EditorUtility.DisplayDialog("Tutorial Cave", report, "OK");
    }

    [MenuItem("Tools/Capstone/Tutorial Cave/Recapture Cave Into Layer (Open Scene)")]
    public static void RecaptureMenu()
    {
        ProceduralWorld world = FindWorld();
        TutorialCaveBlock block = UnityEngine.Object.FindFirstObjectByType<TutorialCaveBlock>(FindObjectsInactive.Include);
        if (world == null || block == null) { EditorUtility.DisplayDialog("Tutorial Cave", "Convert the scene first.", "OK"); return; }
        TerrainLayer layer = CaveLayer(world);
        Capture(block, world, layer);
        world.RefreshLayers();
        TerrainSculptWindow.ShowTerrain(world);
        LevelLayerTools.BakeChunkMeshes(world);
        EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
        Debug.Log("Tutorial cave recaptured into " + AssetDatabase.GetAssetPath(layer) + ". Save the scene.");
    }

    public static bool IsConverted(UnityEngine.SceneManagement.Scene scene) => FindWorld() != null && FindWorld().gameObject.scene == scene;

    private static ProceduralWorld FindWorld()
    {
        foreach (ProceduralWorld world in UnityEngine.Object.FindObjectsByType<ProceduralWorld>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (world.name == WorldName) return world;
        return null;
    }

    /// <summary>Converts the open scene. Returns a report; throws when the scene is not Scene_Tutorial-like.</summary>
    public static string Convert(bool saveScene)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
        TutorialCaveBlock block = UnityEngine.Object.FindFirstObjectByType<TutorialCaveBlock>(FindObjectsInactive.Include);
        if (block == null) throw new InvalidOperationException("No TutorialCaveBlock in the open scene.");
        if (FindWorld() != null) return "Already converted (" + WorldName + " exists). Use Recapture Cave Into Layer after changing the block.";
        if (block.transform.rotation != Quaternion.identity || block.transform.lossyScale != Vector3.one)
            throw new InvalidOperationException("The block must not be turned or scaled.");
        var scene = block.gameObject.scene;
        float cell = block.cellSize;
        var report = new StringBuilder("Scene_Tutorial converted to level layers.\n");

        // The block meshed its samples from (blockX.x, blockBottom, blockZ.x) - cell. The world's grid (and the captured
        // volume) use that same lattice, so the copy is exact: an even number of cells across keeps the world's
        // centred grid on it too.
        int margin = Mathf.CeilToInt(Margin / cell);
        Vector3 lattice = new Vector3(block.blockX.x, block.blockBottom, block.blockZ.x) - Vector3.one * cell;
        Vector3 min = lattice - Vector3.one * (margin * cell);
        Vector3 max = new Vector3(block.blockX.y, block.blockTop + block.topNoise + 4f, block.blockZ.y) + Vector3.one * Margin;
        int cellsX = EvenCells(max.x - min.x, cell), cellsZ = EvenCells(max.z - min.z, cell);
        float halfX = cellsX * cell * 0.5f, halfZ = cellsZ * cell * 0.5f;
        var centre = new Vector3(min.x + halfX, 0f, min.z + halfZ);
        float bottom = min.y;
        float top = bottom + Mathf.CeilToInt((max.y - bottom) / cell - 1e-4f) * cell;

        var go = new GameObject(WorldName);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
        go.transform.position = block.transform.TransformPoint(centre);
        go.SetActive(false);
        var world = go.AddComponent<ProceduralWorld>();
        var so = new SerializedObject(world);
        so.FindProperty("worldSize").vector2Value = new Vector2(halfX * 2f, halfZ * 2f);
        so.FindProperty("cellSize").floatValue = cell;
        so.FindProperty("chunkCells").intValue = 32;
        SerializedProperty recipe = so.FindProperty("generationRecipe");
        recipe.FindPropertyRelative("kind").enumValueIndex = (int)TerrainRecipeKind.Empty;
        recipe.FindPropertyRelative("verticalBounds").vector2Value = new Vector2(bottom, top);
        so.FindProperty("surfaceMaterial").objectReferenceValue = block.topMaterial != null ? block.topMaterial : block.caveMaterial;
        so.FindProperty("innerMaterial").objectReferenceValue = block.caveMaterial;
        so.FindProperty("chunkLayer").intValue = block.chunkLayer;
        so.FindProperty("blockingRadius").floatValue = 400f;
        so.FindProperty("placePlayerOnSurface").boolValue = false;
        so.FindProperty("respawnFallingPlayer").boolValue = true;
        so.FindProperty("splitMaterialByFacing").boolValue = true;
        so.FindProperty("surfaceMaterialAbove").floatValue = block.TopLine;
        so.FindProperty("showInEditMode").boolValue = true;
        so.ApplyModifiedPropertiesWithoutUndo();
        go.SetActive(true);

        // Layers: the captured cave at the bottom, then empty layers for hand detail and AI passes.
        TerrainLayer cave = LevelLayerTools.CreateLayer(world, CaveLayerName, TerrainLayerAuthor.Imported, false);
        cave.notes = "Exact copy of TutorialCaveBlock's shape (Tools > Capstone > Tutorial Cave > Recapture Cave Into Layer redoes it). " +
                     "Edit the cave by sculpting or stamping in the layers above, so a recapture never loses that work.";
        Capture(block, world, cave);
        TerrainLayer human = LevelLayerTools.CreateLayer(world, "Tutorial Human Detail", TerrainLayerAuthor.Human, false);
        TerrainLayer ai = LevelLayerTools.CreateLayer(world, "Tutorial AI Layout", TerrainLayerAuthor.AI, false);
        LevelLayerTools.SetSlots(world, new List<TerrainLayerSlot>
        {
            new TerrainLayerSlot { layer = cave, enabled = true },
            new TerrainLayerSlot { layer = ai, enabled = true },
            new TerrainLayerSlot { layer = human, enabled = true },
        });
        TerrainSculptWindow.ShowTerrain(world);

        // Same floors and ceilings as the old meshes?
        Transform chunks = block.transform.Find("Chunks");
        report.Append(Compare(block, world, chunks)).Append('\n');
        if (chunks != null) { chunks.gameObject.SetActive(false); report.Append("Old cave meshes (Tutorial Cave Block/Chunks) switched off, not deleted.\n"); }

        string cache = LevelLayerTools.BakeChunkMeshes(world);
        report.Append("Chunk meshes saved to ").Append(cache).Append(".\n");
        report.Append("Layers: ").Append(AssetDatabase.GetAssetPath(cave)).Append(", ").Append(AssetDatabase.GetAssetPath(ai)).Append(", ").Append(AssetDatabase.GetAssetPath(human)).Append('\n');
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        if (saveScene) EditorSceneManager.SaveScene(scene);
        return report.ToString();
    }

    private static int EvenCells(float length, float cell)
    {
        int cells = Mathf.CeilToInt(length / cell - 1e-4f);
        return cells % 2 == 0 ? cells : cells + 1;
    }

    private static TerrainLayer CaveLayer(ProceduralWorld world)
    {
        foreach (TerrainLayerSlot slot in world.LayerSlots) if (slot.layer != null && slot.layer.name == CaveLayerName) return slot.layer;
        throw new InvalidOperationException("The world has no '" + CaveLayerName + "' layer.");
    }

    /// <summary>Samples the block over the world's whole grid box into the cave layer's volume (overwritten in place).</summary>
    private static void Capture(TutorialCaveBlock block, ProceduralWorld world, TerrainLayer layer)
    {
        var so = new SerializedObject(world);
        Vector2 size = so.FindProperty("worldSize").vector2Value;
        Vector2 vertical = so.FindProperty("generationRecipe").FindPropertyRelative("verticalBounds").vector2Value;
        float cell = so.FindProperty("cellSize").floatValue;
        var n = new Vector3Int(Mathf.RoundToInt(size.x / cell) + 1, Mathf.RoundToInt((vertical.y - vertical.x) / cell) + 1, Mathf.RoundToInt(size.y / cell) + 1);
        Vector3 minLocal = new Vector3(-size.x * 0.5f, vertical.x, -size.y * 0.5f);
        Vector3 blockOffset = block.transform.InverseTransformPoint(world.transform.TransformPoint(minLocal));
        var values = new float[n.x * n.y * n.z];
        var column = new float[n.y];
        try
        {
            for (int z = 0; z < n.z; z++)
            {
                if (z % 8 == 0) EditorUtility.DisplayProgressBar("Tutorial Cave", "Capturing the cave...", (float)z / n.z);
                for (int x = 0; x < n.x; x++)
                {
                    block.SampleColumn(blockOffset.x + x * cell, blockOffset.z + z * cell, blockOffset.y, cell, column);
                    for (int y = 0; y < n.y; y++) values[TerrainVolumeData.Index(x, y, z, n)] = column[y];
                }
            }
        }
        finally { EditorUtility.ClearProgressBar(); }

        string folder = LevelLayerTools.FolderFor(world.gameObject.scene) + "/Volumes";
        LevelLayerTools.EnsureFolder(folder);
        string path = folder + "/TutorialCave_Volume.asset";
        var volume = AssetDatabase.LoadAssetAtPath<TerrainVolumeData>(path);
        bool fresh = volume == null;
        if (fresh) volume = ScriptableObject.CreateInstance<TerrainVolumeData>();
        volume.Store(values, n, cell, block.gameObject.scene.name + " / " + block.name + " (TutorialCaveBlock)");
        if (fresh) AssetDatabase.CreateAsset(volume, path);
        EditorUtility.SetDirty(volume);
        AssetDatabase.SaveAssetIfDirty(volume);

        Undo.RecordObject(layer, "Capture Tutorial Cave");
        TerrainStamp stamp = layer.stamps.Count > 0 && layer.stamps[0] != null && layer.stamps[0].shape == TerrainStampShape.Volume ? layer.stamps[0] : null;
        if (stamp == null)
        {
            stamp = TerrainStamp.Preset(TerrainStampShape.Volume, TerrainStampOperation.Replace, Vector3.zero);
            stamp.name = "Tutorial cave";
            layer.stamps.Insert(0, stamp);
        }
        stamp.volume = volume;
        stamp.blend = 0f;
        stamp.position = minLocal + (Vector3)(n - Vector3Int.one) * cell * 0.5f;
        layer.MarkStampsChanged();
        EditorUtility.SetDirty(layer);
        AssetDatabase.SaveAssetIfDirty(layer);
    }

    /// <summary>Raycasts down and up at many columns inside the cave; reports how far the new terrain is from the old meshes.</summary>
    private static string Compare(TutorialCaveBlock block, ProceduralWorld world, Transform oldChunks)
    {
        if (oldChunks == null) return "Old meshes not found; floors not compared.";
        bool wasActive = oldChunks.gameObject.activeSelf;
        oldChunks.gameObject.SetActive(true);
        Physics.SyncTransforms();
        float worst = 0f;
        int compared = 0, missed = 0;
        var random = new System.Random(5);
        for (int i = 0; i < 400; i++)
        {
            float x = Mathf.Lerp(block.blockX.x + 2f, block.blockX.y - 2f, (float)random.NextDouble());
            float z = Mathf.Lerp(block.blockZ.x + 2f, block.blockZ.y - 2f, (float)random.NextDouble());
            Vector3 start = block.transform.TransformPoint(new Vector3(x, block.blockTop + 10f, z));
            float oldY = NearestHit(start, oldChunks, null), newY = NearestHit(start, null, world);
            if (float.IsNaN(oldY) || float.IsNaN(newY)) { if (float.IsNaN(oldY) != float.IsNaN(newY)) missed++; continue; }
            worst = Mathf.Max(worst, Mathf.Abs(oldY - newY));
            compared++;
            // Inside the cave: floor below the spawn height.
            Vector3 inside = block.transform.TransformPoint(new Vector3(x, block.FloorHeight(x, z) + 2f, z));
            float oldFloor = NearestHit(inside, oldChunks, null), newFloor = NearestHit(inside, null, world);
            if (!float.IsNaN(oldFloor) && !float.IsNaN(newFloor)) { worst = Mathf.Max(worst, Mathf.Abs(oldFloor - newFloor)); compared++; }
        }
        oldChunks.gameObject.SetActive(wasActive);
        return "Compared " + compared + " ground heights with the old meshes: largest difference " + worst.ToString("0.000") + " m" +
               (missed > 0 ? ", " + missed + " columns hit only one of them" : "") + ".";
    }

    private static float NearestHit(Vector3 from, Transform oldChunks, ProceduralWorld world)
    {
        float best = float.NaN;
        foreach (RaycastHit hit in Physics.RaycastAll(from, Vector3.down, 200f, ~0, QueryTriggerInteraction.Ignore))
        {
            bool mine = world != null ? world.OwnsCollider(hit.collider) : hit.collider.transform.IsChildOf(oldChunks);
            if (!mine) continue;
            if (float.IsNaN(best) || hit.point.y > best) best = hit.point.y;
        }
        return best;
    }
}
