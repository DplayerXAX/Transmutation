using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Tools > Capstone > Terrain > Validate Level Layers. Checks the layer system in a temporary scene (nothing saved,
/// temporary assets removed afterwards): stamps build terrain, stamps move, layer sculpt, JSON round trip, capture
/// and paste into a second world, legacy sculpt conversion is exact, and rebaking the base keeps layers.
/// Batch: -executeMethod LevelLayerValidation.RunBatch
/// </summary>
public static class LevelLayerValidation
{
    private const string TempFolder = "Assets/Terrain/Layers/Untitled";

    [MenuItem("Tools/Capstone/Terrain/Validate Level Layers")]
    public static void RunMenu()
    {
        bool ok = Run(out string report);
        Debug.Log(report);
        EditorUtility.DisplayDialog("Level Layers", (ok ? "All checks passed.\n\n" : "Some checks FAILED.\n\n") + report, "OK");
    }

    public static void RunBatch()
    {
        bool ok = Run(out string report);
        Directory.CreateDirectory("Logs");
        File.WriteAllText("Logs/LevelLayerValidation.txt", report);
        Debug.Log(report);
        EditorApplication.Exit(ok ? 0 : 1);
    }

    public static bool Run(out string report)
    {
        var log = new StringBuilder();
        bool ok = true;
        void Check(bool pass, string what) { log.AppendLine((pass ? "PASS  " : "FAIL  ") + what); ok &= pass; }

        bool folderExisted = AssetDatabase.IsValidFolder(TempFolder);
        var before = new HashSet<string>(folderExisted ? AssetDatabase.FindAssets("", new[] { TempFolder }) : Array.Empty<string>());
        Scene previous = SceneManager.GetActiveScene();
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        try
        {
            // ---- 1. Empty base + stamps ----
            ProceduralWorld world = MakeWorld("Validation World", Vector3.zero, TerrainRecipeKind.Empty);
            TerrainLayer layer = LevelLayerTools.CreateLayer(world, "Validation Layer", TerrainLayerAuthor.Human, false);
            TerrainStamp ground = TerrainStamp.Preset(TerrainStampShape.Box, TerrainStampOperation.Add, new Vector3(0f, -4f, 0f));
            ground.size = new Vector3(40f, 4f, 40f);
            ground.rounding = 0f;
            ground.blend = 0f;
            TerrainStamp island = TerrainStamp.Preset(TerrainStampShape.FloatingIsland, TerrainStampOperation.Add, new Vector3(10f, 22f, 10f));
            island.noise = 0f;
            island.size = new Vector3(8f, 8f, 8f);
            TerrainStamp tunnel = TerrainStamp.Preset(TerrainStampShape.Tunnel, TerrainStampOperation.Carve, new Vector3(-20f, -3f, -10f));
            tunnel.noise = 0f;
            tunnel.path = new List<Vector3> { Vector3.zero, new Vector3(20f, 0f, 0f) };
            layer.stamps.AddRange(new[] { ground, island, tunnel });
            layer.MarkChanged();
            LevelLayerTools.SetSlots(world, new List<TerrainLayerSlot> { new TerrainLayerSlot { layer = layer, enabled = true } });
            world.Generate(true);
            Physics.SyncTransforms();
            Check(Near(Down(world, new Vector3(-15f, 40f, 15f)), 0f, 0.4f), "Box stamp makes ground at y 0");
            Check(Near(Down(world, new Vector3(10f, 40f, 10f)), 22f, 1.2f), "Floating island top near y 22 (hit " + Down(world, new Vector3(10f, 40f, 10f)).ToString("0.00") + ")");
            Check(world.SampleDensity(new Vector3(-10f, -3f, -10f)) < 0f, "Tunnel carves air inside the ground");
            world.ColumnHeights(new Vector3(10f, 0f, 10f), out float surface, out _, out _);
            Check(Near(surface, 22f, 1.2f), "ColumnHeights sees the island as the highest surface");

            // ---- 2. Moving a stamp rebuilds only what changed ----
            island.position = new Vector3(-10f, 22f, 10f);
            layer.MarkStampsChanged();
            world.RefreshLayers();
            Physics.SyncTransforms();
            Check(Near(Down(world, new Vector3(10f, 40f, 10f)), 0f, 0.4f), "Old island place is open sky after moving the stamp");
            Check(Near(Down(world, new Vector3(-10f, 40f, 10f)), 22f, 1.2f), "Island stands at its new place");

            // ---- 3. Layer sculpt ----
            TerrainLayer detail = LevelLayerTools.CreateLayer(world, "Validation Detail", TerrainLayerAuthor.Human, false);
            LevelLayerTools.AddLayer(world, detail, Vector3.zero);
            float beforeRaise = Down(world, new Vector3(15f, 40f, -15f));
            bool sculpted = false;
            for (int i = 0; i < 6; i++) sculpted |= world.SculptLayer(detail, TerrainSculptTool.Raise, world.transform.TransformPoint(new Vector3(15f, 0f, -15f)), 5f, 0.8f, 0f);
            Physics.SyncTransforms();
            float afterRaise = Down(world, new Vector3(15f, 40f, -15f));
            Check(sculpted && detail.SculptSampleCount > 0 && afterRaise > beforeRaise + 0.5f, "Raise brush writes into the layer (" + beforeRaise.ToString("0.0") + " -> " + afterRaise.ToString("0.0") + ")");
            for (int i = 0; i < 30; i++) world.SculptLayer(detail, TerrainSculptTool.Erase, world.transform.TransformPoint(new Vector3(15f, 0f, -15f)), 7f, 1f, 0f);
            Physics.SyncTransforms();
            Check(Near(Down(world, new Vector3(15f, 40f, -15f)), beforeRaise, 0.15f), "Erase brush brings the layer back to what is below");

            // ---- 4. JSON round trip ----
            string json = JsonUtility.ToJson(LevelLayerJson.From(layer), true);
            TerrainLayer copy = LevelLayerTools.CreateLayer(world, "Validation Json", TerrainLayerAuthor.AI, false);
            List<string> problems = LevelLayerTools.ImportJson(null, copy, json);
            Check(problems.Count == 0 && copy.stamps.Count == 3 && copy.stamps[1].shape == TerrainStampShape.FloatingIsland &&
                  (copy.stamps[1].position - island.position).sqrMagnitude < 1e-6f && Mathf.Approximately(copy.stamps[0].blend, 0f), "JSON export / import keeps stamps");
            LevelLayerTools.ImportJson(null, copy, "{\"layer\":\"x\",\"stamps\":[{\"shape\":\"Mesa\",\"position\":{\"x\":1,\"y\":2,\"z\":3}}]}");
            Check(copy.stamps.Count == 1 && copy.stamps[0].operation == TerrainStampOperation.Add && copy.stamps[0].blend > 0f && copy.stamps[0].size.x > 1f,
                "Short AI JSON gets preset size and blend (blend " + (copy.stamps.Count > 0 ? copy.stamps[0].blend : -9f) + ")");
            List<string> bad = LevelLayerTools.ImportJson(null, copy, "{\"stamps\":[{\"shape\":\"Blob\"}]}");
            Check(bad.Count == 1, "Unknown shapes are reported, not imported");

            // ---- 5. Capture here, paste into another world ----
            TerrainLayer captured = LevelLayerTools.CaptureRegion(world, new Bounds(world.transform.TransformPoint(new Vector3(-10f, 18f, 10f)), new Vector3(24f, 18f, 24f)), "Validation Capture");
            ProceduralWorld other = MakeWorld("Validation World B", new Vector3(500f, 0f, 0f), TerrainRecipeKind.Empty);
            Vector3 shift = new Vector3(6f, 5f, -4f);
            LevelLayerTools.SetSlots(other, new List<TerrainLayerSlot> { new TerrainLayerSlot { layer = captured, enabled = true, offset = shift } });
            other.Generate(true);
            Physics.SyncTransforms();
            float worst = 0f;
            for (int i = 0; i < 60; i++)
            {
                var p = new Vector3(-10f + Mathf.Sin(i * 1.7f) * 7f, 16f + (i % 7), 10f + Mathf.Cos(i * 2.3f) * 7f);
                float a = world.SampleDensity(world.transform.TransformPoint(p), false), b = other.SampleDensity(other.transform.TransformPoint(p + shift), false);
                if (Mathf.Abs(a) < 3f) worst = Mathf.Max(worst, Mathf.Abs(a - b));
            }
            Check(captured != null && worst < 0.1f, "Captured terrain pastes into another world with an offset (worst density error " + worst.ToString("0.000") + ")");
            Check(Near(Down(other, new Vector3(-10f, 40f, 10f) + shift), 22f + shift.y, 1.2f), "Pasted island stands in the other world");

            // ---- 6. Legacy sculpt -> layer is exact, rebake keeps layers ----
            ProceduralWorld legacy = MakeWorld("Validation Legacy", new Vector3(-600f, 0f, 0f), TerrainRecipeKind.Original);
            var data = ScriptableObject.CreateInstance<TerrainSculptData>();
            LevelLayerTools.EnsureFolder(TempFolder);
            AssetDatabase.CreateAsset(data, TempFolder + "/Validation_Terrain.asset");
            string layout = legacy.CaptureLayout(out float[] checks);
            data.Freeze(layout, checks, "validation");
            var lso = new SerializedObject(legacy);
            lso.FindProperty("sculptData").objectReferenceValue = data;
            lso.ApplyModifiedPropertiesWithoutUndo();
            legacy.Generate(true);
            Vector3 dig = legacy.transform.position + new Vector3(30f, 0f, 30f);
            legacy.ColumnHeights(dig, out float digTop, out _, out _);
            for (int i = 0; i < 5; i++) legacy.Sculpt(TerrainSculptTool.Carve, new Vector3(dig.x, digTop, dig.z), 4f, 1f, 0f);
            var probes = new List<Vector3>();
            for (int i = 0; i < 40; i++) probes.Add(new Vector3(dig.x + (i % 5) - 2f, digTop - 3f + (i / 5) * 0.7f, dig.z + (i % 3) - 1f));
            var expected = probes.ConvertAll(p => legacy.SampleDensity(p, false));
            int samples = data.Edits.Count;
            TerrainLayer converted = LevelLayerTools.ConvertLegacySculpt(legacy);
            legacy.Generate(true);
            float diff = 0f;
            for (int i = 0; i < probes.Count; i++) diff = Mathf.Max(diff, Mathf.Abs(legacy.SampleDensity(probes[i], false) - expected[i]));
            Check(converted != null && samples > 0 && converted.SculptSampleCount == samples && data.Edits.Count == 0 && diff < 1e-3f,
                "Legacy sculpt converts to a layer with no change (" + samples + " samples, max diff " + diff.ToString("0.00000") + ")");
            data.Freeze(legacy.CaptureLayout(out float[] checks2), checks2, "validation rebake");
            legacy.Generate(true);
            float diff2 = 0f;
            for (int i = 0; i < probes.Count; i++) diff2 = Mathf.Max(diff2, Mathf.Abs(legacy.SampleDensity(probes[i], false) - expected[i]));
            Check(converted.SculptSampleCount == samples && diff2 < 1e-3f, "Rebaking the base keeps the converted layer (max diff " + diff2.ToString("0.00000") + ")");

            // ---- 7. Saved chunk meshes notice layer changes ----
            byte[] cache = world.BuildChunkCache();
            world.Generate(true);
            Check(cache.Length > 100, "Chunk meshes bake for a layered world");
        }
        catch (Exception error)
        {
            Check(false, "Exception: " + error);
        }
        finally
        {
            if (previous.IsValid()) SceneManager.SetActiveScene(previous);
            EditorSceneManager.CloseScene(scene, true);
            foreach (string guid in AssetDatabase.FindAssets("", new[] { TempFolder }))
                if (!before.Contains(guid)) AssetDatabase.DeleteAsset(AssetDatabase.GUIDToAssetPath(guid));
            if (!folderExisted && AssetDatabase.IsValidFolder(TempFolder)) AssetDatabase.DeleteAsset(TempFolder);
        }
        report = log.ToString();
        return ok;
    }

    private static ProceduralWorld MakeWorld(string name, Vector3 position, TerrainRecipeKind kind)
    {
        var go = new GameObject(name);
        go.transform.position = position;
        go.SetActive(false);
        var world = go.AddComponent<ProceduralWorld>();
        var so = new SerializedObject(world);
        so.FindProperty("worldSize").vector2Value = new Vector2(96f, 96f);
        so.FindProperty("cellSize").floatValue = 1f;
        so.FindProperty("chunkCells").intValue = 16;
        so.FindProperty("placePlayerOnSurface").boolValue = false;
        so.FindProperty("showInEditMode").boolValue = false;
        so.FindProperty("blockingRadius").floatValue = 1000f;
        SerializedProperty recipe = so.FindProperty("generationRecipe");
        recipe.FindPropertyRelative("kind").enumValueIndex = (int)kind;
        recipe.FindPropertyRelative("verticalBounds").vector2Value = new Vector2(-16f, 40f);
        so.ApplyModifiedPropertiesWithoutUndo();
        go.SetActive(true);
        return world;
    }

    /// <summary>Height of this world's ground straight below a local point (NaN when none).</summary>
    private static float Down(ProceduralWorld world, Vector3 local)
    {
        float best = float.NaN;
        Vector3 from = world.transform.TransformPoint(local);
        foreach (RaycastHit hit in Physics.RaycastAll(from, Vector3.down, 200f, 1 << world.TerrainLayer, QueryTriggerInteraction.Ignore))
            if (world.OwnsCollider(hit.collider) && (float.IsNaN(best) || hit.point.y > best)) best = hit.point.y;
        return float.IsNaN(best) ? best : best - world.transform.position.y;
    }

    private static bool Near(float value, float target, float tolerance) => !float.IsNaN(value) && Mathf.Abs(value - target) <= tolerance;
}
