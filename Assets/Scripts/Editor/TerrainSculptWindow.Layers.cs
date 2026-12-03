using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Level Editor tabs for layers: the layer stack (Layers), movable shapes (Stamps) and moving terrain between places
/// and scenes (Transfer). See Assets/Scripts/MarchingCubes/Layers/README.md.
/// </summary>
public sealed partial class TerrainSculptWindow
{
    private TerrainLayer activeLayer;
    private float terraceStep = 2f;

    // Stamps
    private int selectedStamp = -1;
    private bool clickToAdd;
    private TerrainStampShape addShape = TerrainStampShape.FloatingIsland;
    private TerrainStampOperation addOperation = TerrainStampOperation.Add;
    private bool liveRebuild = true;
    private bool refreshPending;
    private double lastRefresh;

    // Transfer
    private Bounds captureBox = new Bounds(Vector3.zero, new Vector3(30f, 20f, 30f));
    private string captureName = "Captured Terrain";
    private float captureCell;
    private readonly BoxBoundsHandle boxHandle = new BoxBoundsHandle();
    private TerrainLayer layerToAdd;

    // ---------------- Shared ----------------

    private Object SculptTarget => activeLayer != null ? activeLayer : (Object)world.SculptData;

    private bool CanSculptTarget()
    {
        if (world == null) return false;
        if (activeLayer != null) return world.CanSculptLayer(activeLayer, out _);
        return world.CanSculpt;
    }

    private IEnumerable<Transform> AllPlacedRoots()
    {
        GameObject legacy = null;
        foreach (GameObject root in world.gameObject.scene.GetRootGameObjects())
            if (root.name == PlacedRootName) legacy = root;
        if (legacy != null) yield return legacy.transform;
        foreach (LevelLayerObjects layerRoot in FindObjectsByType<LevelLayerObjects>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (layerRoot.gameObject.scene == world.gameObject.scene) yield return layerRoot.transform;
    }

    private void SaveLevelAssets()
    {
        if (world.SculptData != null) AssetDatabase.SaveAssetIfDirty(world.SculptData);
        foreach (TerrainLayerSlot slot in world.LayerSlots)
            if (slot.layer != null)
            {
                LevelLayerTools.StorePlacements(world, slot.layer);
                AssetDatabase.SaveAssetIfDirty(slot.layer);
            }
    }

    private void ActiveLayerGUI()
    {
        var names = new List<string> { world.UsingSculptedTerrain ? "(Base: legacy sculpt)" : "(none)" };
        var options = new List<TerrainLayer> { null };
        foreach (TerrainLayerSlot slot in world.LayerSlots)
            if (slot.layer != null) { names.Add(slot.layer.name + "  [" + slot.layer.author + "]" + (slot.enabled ? "" : " (off)")); options.Add(slot.layer); }
        if (activeLayer != null && !options.Contains(activeLayer)) activeLayer = null;
        int index = options.IndexOf(activeLayer);
        int next = EditorGUILayout.Popup(new GUIContent("Active Layer", "Sculpt, stamps and placing work on this layer."), index, names.ToArray());
        if (next != index) { activeLayer = options[next]; selectedStamp = -1; }
        if (activeLayer != null && activeLayer.author == TerrainLayerAuthor.AI)
            EditorGUILayout.HelpBox("This is an AI layer: re-importing its JSON replaces its stamps and placements. Hand edits belong in a Human layer.", MessageType.None);
    }

    // ---------------- Layers tab ----------------

    private void LayersGUI()
    {
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Stack (top is applied last)", EditorStyles.boldLabel);
        List<TerrainLayerSlot> slots = LevelLayerTools.Slots(world);
        bool changed = false;
        for (int i = slots.Count - 1; i >= 0; i--)
        {
            TerrainLayerSlot slot = slots[i];
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    bool isActive = slot.layer != null && slot.layer == activeLayer;
                    if (GUILayout.Toggle(isActive, GUIContent.none, EditorStyles.radioButton, GUILayout.Width(18f)) && !isActive) { activeLayer = slot.layer; selectedStamp = -1; }
                    bool on = EditorGUILayout.Toggle(slot.enabled, GUILayout.Width(16f));
                    var layer = (TerrainLayer)EditorGUILayout.ObjectField(slot.layer, typeof(TerrainLayer), false);
                    if (slot.layer != null) GUILayout.Label(slot.layer.author.ToString(), EditorStyles.miniLabel, GUILayout.Width(56f));
                    if (GUILayout.Button("▲", GUILayout.Width(22f)) && i < slots.Count - 1) { (slots[i], slots[i + 1]) = (slots[i + 1], slots[i]); changed = true; }
                    if (GUILayout.Button("▼", GUILayout.Width(22f)) && i > 0) { (slots[i], slots[i - 1]) = (slots[i - 1], slots[i]); changed = true; }
                    if (GUILayout.Button("✕", GUILayout.Width(22f)) &&
                        EditorUtility.DisplayDialog("Level", "Take '" + (slot.layer != null ? slot.layer.name : "empty") + "' out of this world? The layer asset and its scene objects are kept.", "Remove", "Cancel"))
                    { slots.RemoveAt(i); changed = true; continue; }
                    if (on != slot.enabled || layer != slot.layer) { slot.enabled = on; slot.layer = layer; changed = true; }
                }
                if (slot.layer != null)
                {
                    EditorGUILayout.LabelField(slot.layer.stamps.Count + " stamps, " + slot.layer.SculptSampleCount.ToString("N0") + " sculpt samples, " +
                                               slot.layer.placements.Count + " saved placements", EditorStyles.miniLabel);
                    Vector3 offset = EditorGUILayout.Vector3Field("Offset", slot.offset);
                    float yaw = EditorGUILayout.FloatField("Yaw", slot.yaw);
                    if (offset != slot.offset || !Mathf.Approximately(yaw, slot.yaw)) { slot.offset = offset; slot.yaw = yaw; changed = true; }
                }
            }
            slots[i] = slot;
        }
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            string baseText = world.UsingSculptedTerrain
                ? "Base: saved terrain '" + world.SculptData.name + "'" + (world.SculptedSampleCount > 0 || world.SculptData.Edits.Count > 0 ? " + " + world.SculptData.Edits.Count.ToString("N0") + " legacy sculpt samples" : "")
                : "Base: live recipe from the inspector (" + (world.IsVolumeTerrain ? "volume recipe" : "original generator") + ")";
            EditorGUILayout.LabelField(baseText, EditorStyles.wordWrappedMiniLabel);
        }
        if (changed) { LevelLayerTools.SetSlots(world, slots); GUIUtility.ExitGUI(); }

        EditorGUILayout.Space();
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("New Human Layer")) activeLayer = LevelLayerTools.CreateLayer(world, "Human Detail", TerrainLayerAuthor.Human);
            if (GUILayout.Button("New AI Layer")) activeLayer = LevelLayerTools.CreateLayer(world, "AI Layout", TerrainLayerAuthor.AI);
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            layerToAdd = (TerrainLayer)EditorGUILayout.ObjectField("Add Existing Layer", layerToAdd, typeof(TerrainLayer), false);
            using (new EditorGUI.DisabledScope(layerToAdd == null))
                if (GUILayout.Button("Add", GUILayout.Width(50f)))
                {
                    LevelLayerTools.AddLayer(world, layerToAdd, Vector3.zero);
                    if (layerToAdd.placements.Count > 0 && LevelLayerTools.FindRoot(world, layerToAdd, false) == null &&
                        EditorUtility.DisplayDialog("Level", "'" + layerToAdd.name + "' has " + layerToAdd.placements.Count + " saved placements. Place them in this scene?", "Place Them", "Not Now"))
                        LevelLayerTools.SpawnPlacements(world, layerToAdd, false);
                    activeLayer = layerToAdd;
                    layerToAdd = null;
                }
        }

        using (new EditorGUI.DisabledScope(activeLayer == null))
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Duplicate Active"))
                {
                    TerrainLayer copy = LevelLayerTools.Duplicate(activeLayer);
                    if (copy != null) { world.TryGetSlot(activeLayer, out TerrainLayerSlot s); LevelLayerTools.AddLayer(world, copy, s.offset, -1, s.yaw); activeLayer = copy; }
                }
                if (GUILayout.Button("Merge Active Down"))
                {
                    int index = slots.FindIndex(s => s.layer == activeLayer);
                    if (EditorUtility.DisplayDialog("Level", "Merge '" + activeLayer.name + "' into the layer below it? Its asset is kept but leaves this stack.", "Merge", "Cancel"))
                    {
                        TerrainLayer below = index > 0 ? slots[index - 1].layer : null;
                        if (!LevelLayerTools.MergeDown(world, index, out string problem)) ShowNotification(new GUIContent(problem));
                        else activeLayer = below;
                    }
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Export Active To JSON"))
                {
                    string path = LevelLayerTools.ExportJson(activeLayer);
                    EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<Object>(path));
                    ShowNotification(new GUIContent("Saved " + Path.GetFileName(path)));
                }
                if (GUILayout.Button("Import JSON Into Active..."))
                {
                    string path = EditorUtility.OpenFilePanel("Layer JSON", LevelLayerTools.FolderFor(world.gameObject.scene), "json");
                    if (!string.IsNullOrEmpty(path)) ReportProblems(LevelLayerTools.ImportJson(world, activeLayer, File.ReadAllText(path)));
                }
            }
        }
        if (GUILayout.Button("Import JSON As Layer (by its \"layer\" name)..."))
        {
            string path = EditorUtility.OpenFilePanel("Layer JSON", Application.dataPath, "json");
            if (!string.IsNullOrEmpty(path)) Debug.Log(LevelLayerTools.ImportJsonIntoOpenScene(path));
        }
        if (GUILayout.Button("Copy Level Description For AI"))
        {
            EditorGUIUtility.systemCopyBuffer = LevelLayerTools.Describe(world);
            ShowNotification(new GUIContent("Copied"));
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Base And Saving", EditorStyles.boldLabel);
        if (world.SculptData != null && world.SculptData.Edits.Count > 0 &&
            GUILayout.Button("Convert Legacy Sculpt To A Layer (Keeps A Backup)") &&
            EditorUtility.DisplayDialog("Level", "Move the " + world.SculptData.Edits.Count.ToString("N0") + " legacy sculpt samples of '" + world.SculptData.name +
                "' into a new layer? The terrain looks the same; a backup copy of the saved terrain is made first.", "Convert", "Cancel"))
            activeLayer = LevelLayerTools.ConvertLegacySculpt(world);
        if (GUILayout.Button(world.UsingSculptedTerrain ? "Rebake Base From Inspector (Layers Kept)" : "Freeze Base Into Saved Terrain"))
            TerrainSculptSetup.Bake(world);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Bake Chunk Meshes (Fast Play Load)")) ShowNotification(new GUIContent("Saved " + Path.GetFileName(LevelLayerTools.BakeChunkMeshes(world))));
            using (new EditorGUI.DisabledScope(world.ChunkCache == null))
                if (GUILayout.Button("Drop Saved Meshes", GUILayout.Width(130f)))
                {
                    Undo.RecordObject(world, "Drop Chunk Meshes");
                    world.ChunkCache = null;
                    EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
                }
        }
        if (world.ChunkCache != null)
            EditorGUILayout.HelpBox("Saved chunk meshes are used at Play only while they match the terrain; after edits the world is generated as usual until you bake again.", MessageType.None);

        var serialized = new SerializedObject(world);
        EditorGUI.BeginChangeCheck();
        EditorGUILayout.PropertyField(serialized.FindProperty("splitMaterialByFacing"));
        EditorGUILayout.PropertyField(serialized.FindProperty("surfaceMaterialAbove"));
        EditorGUILayout.PropertyField(serialized.FindProperty("showInEditMode"));
        if (EditorGUI.EndChangeCheck()) { serialized.ApplyModifiedProperties(); world.RefreshLayers(); }
    }

    private void ReportProblems(List<string> problems)
    {
        if (problems.Count == 0) { ShowNotification(new GUIContent("Imported")); return; }
        Debug.LogWarning("Layer JSON imported with problems:\n" + string.Join("\n", problems));
        ShowNotification(new GUIContent(problems.Count + " problems (see Console)"));
    }

    // ---------------- Stamps tab ----------------

    private void StampsGUI()
    {
        if (activeLayer == null) { EditorGUILayout.HelpBox("Pick or make an active layer (Layers tab) to add stamps to.", MessageType.Info); return; }
        EditorGUILayout.Space();
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            addShape = (TerrainStampShape)EditorGUILayout.EnumPopup("New Shape", addShape);
            addOperation = (TerrainStampOperation)EditorGUILayout.EnumPopup("Operation", addOperation);
            clickToAdd = GUILayout.Toggle(clickToAdd, clickToAdd ? "Click the terrain to place... (on)" : "Place By Clicking The Terrain", "Button");
            if (GUILayout.Button("Add At Scene View Centre")) AddStamp(SceneViewPivot());
        }
        liveRebuild = EditorGUILayout.Toggle(new GUIContent("Live Rebuild While Dragging", "Off: the terrain updates when the handle is let go."), liveRebuild);

        List<TerrainStamp> stamps = activeLayer.stamps;
        EditorGUILayout.LabelField(stamps.Count + " stamps (applied top to bottom of this list)", EditorStyles.boldLabel);
        for (int i = 0; i < stamps.Count; i++)
        {
            TerrainStamp stamp = stamps[i];
            if (stamp == null) continue;
            using (new EditorGUILayout.HorizontalScope())
            {
                bool selected = i == selectedStamp;
                if (GUILayout.Toggle(selected, (stamp.enabled ? "" : "(off) ") + (string.IsNullOrEmpty(stamp.name) ? stamp.shape.ToString() : stamp.name) +
                    "  ·  " + stamp.shape + " " + stamp.operation, "Button") && !selected) { selectedStamp = i; SceneView.RepaintAll(); }
                if (GUILayout.Button("Frame", GUILayout.Width(48f))) FrameStamp(stamp);
                if (GUILayout.Button("▲", GUILayout.Width(22f)) && i > 0) { MutateStamps("Move Stamp", () => (stamps[i], stamps[i - 1]) = (stamps[i - 1], stamps[i])); selectedStamp = i - 1; GUIUtility.ExitGUI(); }
                if (GUILayout.Button("▼", GUILayout.Width(22f)) && i < stamps.Count - 1) { MutateStamps("Move Stamp", () => (stamps[i], stamps[i + 1]) = (stamps[i + 1], stamps[i])); selectedStamp = i + 1; GUIUtility.ExitGUI(); }
                if (GUILayout.Button("⧉", GUILayout.Width(22f)))
                {
                    MutateStamps("Duplicate Stamp", () =>
                    {
                        TerrainStamp copy = stamp.Clone();
                        copy.id = TerrainStamp.NewId();
                        copy.position += new Vector3(stamp.size.x, 0f, 0f);
                        stamps.Insert(i + 1, copy);
                    });
                    selectedStamp = i + 1;
                    GUIUtility.ExitGUI();
                }
                if (GUILayout.Button("✕", GUILayout.Width(22f))) { MutateStamps("Delete Stamp", () => stamps.RemoveAt(i)); selectedStamp = -1; GUIUtility.ExitGUI(); }
            }
        }

        int outside = stamps.Count(s => s != null && s.enabled && world.StampOutsideWorld(activeLayer, s));
        if (outside > 0)
            EditorGUILayout.HelpBox(outside + " stamp(s) reach past the sides or bottom of this world (World Size / vertical bounds) and are cut off there. " +
                "The top grows by itself.", MessageType.Warning);

        if (selectedStamp >= 0 && selectedStamp < stamps.Count)
        {
            EditorGUILayout.Space();
            var serialized = new SerializedObject(activeLayer);
            SerializedProperty property = serialized.FindProperty("stamps").GetArrayElementAtIndex(selectedStamp);
            EditorGUI.BeginChangeCheck();
            foreach (string name in new[] { "name", "enabled", "shape", "operation", "position", "rotation", "size", "blend", "rounding", "noise", "noiseScale", "seed" })
                EditorGUILayout.PropertyField(property.FindPropertyRelative(name));
            TerrainStampShape shape = stamps[selectedStamp].shape;
            if (shape == TerrainStampShape.Tunnel) EditorGUILayout.PropertyField(property.FindPropertyRelative("path"), true);
            if (shape == TerrainStampShape.Volume) EditorGUILayout.PropertyField(property.FindPropertyRelative("volume"));
            EditorGUILayout.HelpBox(SizeHelp(shape), MessageType.None);
            if (EditorGUI.EndChangeCheck())
            {
                serialized.ApplyModifiedProperties();
                activeLayer.MarkStampsChanged();
                world.RefreshLayers();
            }
            EditorGUILayout.HelpBox("Scene view: Move / Rotate / Scale tools (W, E, R) drive the selected stamp. Scale changes its size.", MessageType.None);
        }
    }

    private static string SizeHelp(TerrainStampShape shape)
    {
        switch (shape)
        {
            case TerrainStampShape.Sphere: return "Size: radii.";
            case TerrainStampShape.Box: return "Size: half extents. Rounding rounds the corners.";
            case TerrainStampShape.Capsule: return "Size: x radius, y half height.";
            case TerrainStampShape.Cylinder: return "Size: x / z radii, y half height.";
            case TerrainStampShape.Cone: return "Size: x base radius, y height.";
            case TerrainStampShape.Torus: return "Size: x ring radius, y tube radius.";
            case TerrainStampShape.FloatingIsland: return "Size: x / z radii of the flat top (at the stamp position), y depth of the rock hanging below.";
            case TerrainStampShape.Arch: return "Size: x span radius, y leg thickness, z depth. Stands on the stamp position.";
            case TerrainStampShape.Mesa: return "Size: x / z top radii, y half height (sloped sides).";
            case TerrainStampShape.Crater: return "Size: x radius, y depth, z rim height. Always carves a bowl and raises a rim.";
            case TerrainStampShape.Tunnel: return "Size: x radius, y floor drop below the path (flat floor). Path: points from the stamp position. Usually Carve.";
            case TerrainStampShape.Ramp: return "Size: half extents; rises along +z.";
            case TerrainStampShape.Hills: return "Size: x / z half extents of the patch, y hill height. Noise Scale sets how wide the hills are.";
            default: return "Volume: pastes the captured terrain centred on the stamp. Replace swaps it in, Add only adds rock, Carve only removes.";
        }
    }

    private void MutateStamps(string undo, System.Action change)
    {
        Undo.RecordObject(activeLayer, undo);
        change();
        activeLayer.MarkStampsChanged();
        EditorUtility.SetDirty(activeLayer);
        world.RefreshLayers();
    }

    private void AddStamp(Vector3 worldPoint)
    {
        Vector3 local = world.WorldLocalToLayer(activeLayer, world.transform.InverseTransformPoint(worldPoint));
        TerrainStamp stamp = TerrainStamp.Preset(addShape, addOperation, local);
        if (addShape == TerrainStampShape.FloatingIsland) stamp.position += Vector3.up * (stamp.size.y + 6f);
        if (addShape == TerrainStampShape.Mesa || addShape == TerrainStampShape.Box) stamp.position += Vector3.up * (stamp.size.y * 0.5f);
        stamp.seed = Random.Range(0, 9999);
        MutateStamps("Add Stamp", () => activeLayer.stamps.Add(stamp));
        selectedStamp = activeLayer.stamps.Count - 1;
        Repaint();
    }

    private Vector3 SceneViewPivot() => SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : world.transform.position;

    private Matrix4x4 LayerMatrix()
    {
        world.TryGetSlot(activeLayer, out TerrainLayerSlot slot);
        return world.transform.localToWorldMatrix * slot.LayerToWorld;
    }

    private void FrameStamp(TerrainStamp stamp)
    {
        if (SceneView.lastActiveSceneView == null) return;
        Vector3 centre = LayerMatrix().MultiplyPoint3x4(stamp.position);
        SceneView.lastActiveSceneView.Frame(new Bounds(centre, stamp.size * 2.5f), false);
    }

    private void StampsSceneGUI(SceneView view)
    {
        if (activeLayer == null) return;
        Event e = Event.current;
        Matrix4x4 layerMatrix = LayerMatrix();
        List<TerrainStamp> stamps = activeLayer.stamps;
        for (int i = 0; i < stamps.Count; i++)
        {
            TerrainStamp stamp = stamps[i];
            if (stamp == null) continue;
            Matrix4x4 m = layerMatrix * Matrix4x4.TRS(stamp.position, Quaternion.Euler(stamp.rotation), Vector3.one);
            Color colour = stamp.operation == TerrainStampOperation.Carve ? new Color(1f, 0.45f, 0.35f) : stamp.operation == TerrainStampOperation.Replace ? new Color(0.4f, 0.85f, 1f) : new Color(0.5f, 1f, 0.5f);
            if (!stamp.enabled) colour.a = 0.35f;
            using (new Handles.DrawingScope(colour, m))
            {
                DrawStampShape(stamp, i == selectedStamp);
                float pick = HandleUtility.GetHandleSize(Vector3.zero) * 0.12f;
                if (i != selectedStamp && Handles.Button(Vector3.zero, Quaternion.identity, pick, pick * 1.4f, Handles.SphereHandleCap))
                { selectedStamp = i; Repaint(); }
            }
        }

        if (selectedStamp >= 0 && selectedStamp < stamps.Count && stamps[selectedStamp] != null) StampHandles(stamps[selectedStamp], layerMatrix);

        // Click to add.
        if (clickToAdd)
        {
            int control = GUIUtility.GetControlID(FocusType.Passive);
            if (e.type == EventType.Layout) HandleUtility.AddDefaultControl(control);
            Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
            if (TerrainHit(ray, out RaycastHit ground))
            {
                Handles.color = new Color(1f, 0.9f, 0.4f);
                Handles.DrawWireDisc(ground.point, ground.normal, 2f);
                if (e.type == EventType.MouseDown && e.button == 0 && !e.alt) { AddStamp(ground.point); clickToAdd = false; e.Use(); }
            }
            if (e.type == EventType.MouseMove) view.Repaint();
        }
        if (refreshPending && (e.rawType == EventType.MouseUp || EditorApplication.timeSinceStartup - lastRefresh > 0.25)) FlushRefresh();
    }

    private void StampHandles(TerrainStamp stamp, Matrix4x4 layerMatrix)
    {
        Vector3 position = layerMatrix.MultiplyPoint3x4(stamp.position);
        Quaternion layerTurn = layerMatrix.rotation;
        Quaternion rotation = layerTurn * Quaternion.Euler(stamp.rotation);
        EditorGUI.BeginChangeCheck();
        Vector3 newPosition = position;
        Quaternion newRotation = rotation;
        Vector3 newSize = stamp.size;
        switch (Tools.current)
        {
            case Tool.Rotate: newRotation = Handles.RotationHandle(rotation, position); break;
            case Tool.Scale:
                newSize = Handles.ScaleHandle(stamp.size, position, rotation, HandleUtility.GetHandleSize(position) * 1.2f);
                break;
            default: newPosition = Handles.PositionHandle(position, Tools.pivotRotation == PivotRotation.Local ? rotation : Quaternion.identity); break;
        }
        var pathPoints = new List<Vector3>();
        if (stamp.shape == TerrainStampShape.Tunnel && stamp.path != null)
        {
            Matrix4x4 stampMatrix = layerMatrix * Matrix4x4.TRS(stamp.position, Quaternion.Euler(stamp.rotation), Vector3.one);
            for (int p = 0; p < stamp.path.Count; p++)
            {
                Vector3 at = stampMatrix.MultiplyPoint3x4(stamp.path[p]);
                float size = HandleUtility.GetHandleSize(at) * 0.1f;
                Handles.color = Color.yellow;
                Vector3 moved = Handles.FreeMoveHandle(at, size, Vector3.zero, Handles.SphereHandleCap);
                pathPoints.Add(stampMatrix.inverse.MultiplyPoint3x4(moved));
            }
        }
        if (!EditorGUI.EndChangeCheck()) return;
        Undo.RecordObject(activeLayer, "Edit Stamp");
        stamp.position = layerMatrix.inverse.MultiplyPoint3x4(newPosition);
        stamp.rotation = (Quaternion.Inverse(layerTurn) * newRotation).eulerAngles;
        stamp.size = new Vector3(Mathf.Max(0.1f, newSize.x), Mathf.Max(0.1f, newSize.y), Mathf.Max(0.1f, newSize.z));
        if (pathPoints.Count > 0) stamp.path = pathPoints;
        activeLayer.MarkStampsChanged();
        EditorUtility.SetDirty(activeLayer);
        refreshPending = true;
        if (liveRebuild && EditorApplication.timeSinceStartup - lastRefresh > 0.2) FlushRefresh();
        Repaint();
    }

    private void FlushRefresh()
    {
        refreshPending = false;
        lastRefresh = EditorApplication.timeSinceStartup;
        if (world != null) world.RefreshLayers();
    }

    /// <summary>A light wire sketch of a stamp in its own space.</summary>
    private static void DrawStampShape(TerrainStamp stamp, bool selected)
    {
        Vector3 s = stamp.size;
        float thickness = selected ? 2.5f : 1f;
        switch (stamp.shape)
        {
            case TerrainStampShape.Sphere:
                Handles.DrawWireDisc(Vector3.zero, Vector3.up, Mathf.Max(s.x, s.z), thickness);
                Handles.DrawWireDisc(Vector3.zero, Vector3.right, Mathf.Max(s.y, s.z), thickness);
                Handles.DrawWireDisc(Vector3.zero, Vector3.forward, Mathf.Max(s.x, s.y), thickness);
                break;
            case TerrainStampShape.FloatingIsland:
                Handles.DrawWireDisc(Vector3.zero, Vector3.up, Mathf.Max(s.x, s.z), thickness);
                Handles.DrawLine(Vector3.zero, Vector3.down * s.y, thickness);
                Handles.DrawLine(new Vector3(s.x, 0f, 0f), Vector3.down * s.y, thickness);
                Handles.DrawLine(new Vector3(-s.x, 0f, 0f), Vector3.down * s.y, thickness);
                Handles.DrawLine(new Vector3(0f, 0f, s.z), Vector3.down * s.y, thickness);
                Handles.DrawLine(new Vector3(0f, 0f, -s.z), Vector3.down * s.y, thickness);
                break;
            case TerrainStampShape.Cylinder:
            case TerrainStampShape.Capsule:
            case TerrainStampShape.Mesa:
                Handles.DrawWireDisc(Vector3.up * s.y, Vector3.up, s.x, thickness);
                Handles.DrawWireDisc(Vector3.down * s.y, Vector3.up, s.x * (stamp.shape == TerrainStampShape.Mesa ? 1.7f : 1f), thickness);
                break;
            case TerrainStampShape.Cone:
                Handles.DrawWireDisc(Vector3.zero, Vector3.up, s.x, thickness);
                Handles.DrawLine(new Vector3(s.x, 0f, 0f), Vector3.up * s.y, thickness);
                Handles.DrawLine(new Vector3(-s.x, 0f, 0f), Vector3.up * s.y, thickness);
                break;
            case TerrainStampShape.Torus:
            case TerrainStampShape.Crater:
                Handles.DrawWireDisc(Vector3.zero, Vector3.up, s.x, thickness);
                Handles.DrawWireDisc(Vector3.zero, Vector3.up, s.x + s.y, 1f);
                break;
            case TerrainStampShape.Arch:
                Handles.DrawWireArc(Vector3.zero, Vector3.forward, Vector3.right, 180f, s.x, thickness);
                Handles.DrawWireArc(Vector3.zero, Vector3.forward, Vector3.right, 180f, s.x + s.y, 1f);
                break;
            case TerrainStampShape.Tunnel:
                if (stamp.path != null)
                    for (int i = 1; i < stamp.path.Count; i++) Handles.DrawLine(stamp.path[i - 1], stamp.path[i], thickness * 2f);
                if (stamp.path != null) foreach (Vector3 p in stamp.path) Handles.DrawWireDisc(p, Vector3.up, s.x);
                break;
            case TerrainStampShape.Volume:
                if (stamp.volume != null) Handles.DrawWireCube(Vector3.zero, stamp.volume.Size);
                break;
            case TerrainStampShape.Hills:
                Handles.DrawWireCube(new Vector3(0f, s.y * 0.5f, 0f), new Vector3(s.x * 2f, s.y, s.z * 2f));
                break;
            default:
                Handles.DrawWireCube(Vector3.zero, s * 2f);
                break;
        }
        if (selected) Handles.Label(Vector3.up * (s.y + 1f), string.IsNullOrEmpty(stamp.name) ? stamp.shape.ToString() : stamp.name, EditorStyles.whiteBoldLabel);
    }

    // ---------------- Transfer tab ----------------

    private void TransferGUI()
    {
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Capture Terrain Into A Layer", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Copies the finished terrain inside the box (base, layers and sculpt) into a new layer with one Volume stamp. " +
            "Add that layer to any world - here or in another scene - and move it with its slot Offset to paste the terrain there.", MessageType.None);
        captureBox.center = EditorGUILayout.Vector3Field("Box Centre (world)", captureBox.center);
        captureBox.size = EditorGUILayout.Vector3Field("Box Size", captureBox.size);
        captureName = EditorGUILayout.TextField("Name", captureName);
        captureCell = EditorGUILayout.FloatField(new GUIContent("Cell (0 = world's)", "Spacing of the captured samples."), captureCell);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Box At Scene View Centre")) captureBox.center = SceneViewPivot();
            if (GUILayout.Button("Capture To New Layer"))
            {
                TerrainLayer layer = LevelLayerTools.CaptureRegion(world, captureBox, captureName, captureCell);
                if (layer != null)
                {
                    EditorGUIUtility.PingObject(layer);
                    if (EditorUtility.DisplayDialog("Level", "Captured into '" + layer.name + "'. Add it to this world now (switched off), to duplicate the terrain elsewhere here?", "Add (Off)", "No"))
                    {
                        List<TerrainLayerSlot> slots = LevelLayerTools.Slots(world);
                        slots.Add(new TerrainLayerSlot { layer = layer, enabled = false });
                        LevelLayerTools.SetSlots(world, slots, "Add Captured Layer");
                    }
                }
            }
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Active Layer In This Scene", EditorStyles.boldLabel);
        if (activeLayer == null) { EditorGUILayout.HelpBox("Pick an active layer.", MessageType.Info); return; }
        if (GUILayout.Button("Move Active Layer So Its Centre Is At Scene View Centre") && TryLayerCentre(activeLayer, out Vector3 centre))
        {
            List<TerrainLayerSlot> slots = LevelLayerTools.Slots(world);
            int index = slots.FindIndex(s => s.layer == activeLayer);
            TerrainLayerSlot slot = slots[index];
            Vector3 target = world.transform.InverseTransformPoint(SceneViewPivot());
            Vector3 current = slot.LayerToWorld.MultiplyPoint3x4(centre);
            slot.offset += target - current;
            slots[index] = slot;
            LevelLayerTools.SetSlots(world, slots, "Move Layer");
            ShowNotification(new GUIContent("Moved. Its placed objects stay put; respawn them below if needed."));
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Store Placements Now")) ShowNotification(new GUIContent(LevelLayerTools.StorePlacements(world, activeLayer) + " stored"));
            if (GUILayout.Button("Respawn Placements (Replace)") &&
                EditorUtility.DisplayDialog("Level", "Replace the scene objects of '" + activeLayer.name + "' with its " + activeLayer.placements.Count + " saved placements?", "Replace", "Cancel"))
                LevelLayerTools.SpawnPlacements(world, activeLayer, true);
        }
        GameObject legacy = world.gameObject.scene.GetRootGameObjects().FirstOrDefault(g => g.name == PlacedRootName);
        if (legacy != null && legacy.transform.childCount > 0 && GUILayout.Button("Move '" + PlacedRootName + "' Objects Into Active Layer"))
        {
            LevelLayerObjects root = LevelLayerTools.FindRoot(world, activeLayer, true);
            for (int i = legacy.transform.childCount - 1; i >= 0; i--) Undo.SetTransformParent(legacy.transform.GetChild(i), root.transform, "Move Placed Objects");
            LevelLayerTools.StorePlacements(world, activeLayer);
        }
    }

    private bool TryLayerCentre(TerrainLayer layer, out Vector3 centre)
    {
        bool any = false;
        var bounds = new Bounds();
        foreach (TerrainStamp stamp in layer.stamps)
        {
            if (stamp == null) continue;
            if (!any) { bounds = new Bounds(stamp.position, Vector3.zero); any = true; }
            else bounds.Encapsulate(stamp.position);
        }
        if (layer.TryGetSculptBounds(out Bounds sculpted))
        {
            if (!any) { bounds = sculpted; any = true; }
            else bounds.Encapsulate(sculpted);
        }
        centre = bounds.center;
        if (!any) ShowNotification(new GUIContent("The layer is empty"));
        return any;
    }

    private void TransferSceneGUI(SceneView view)
    {
        boxHandle.center = captureBox.center;
        boxHandle.size = captureBox.size;
        boxHandle.SetColor(new Color(0.4f, 0.85f, 1f));
        EditorGUI.BeginChangeCheck();
        Vector3 centre = Handles.PositionHandle(captureBox.center, Quaternion.identity);
        boxHandle.center = centre;
        boxHandle.DrawHandle();
        if (EditorGUI.EndChangeCheck())
        {
            captureBox = new Bounds(boxHandle.center, boxHandle.size);
            Repaint();
        }
        Handles.Label(captureBox.max + Vector3.up, "Capture: " + captureName, EditorStyles.whiteBoldLabel);
    }
}
