using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Bakes the sky island underside look (World/SkyIslandUnderside) into Scene_World. No menu.
/// Batch: Unity.exe -batchmode -projectPath P -executeMethod SkyIslandUndersideBake.Batch
/// Gem walls -> MAT_World_Inner, loose shards and gem glow lights off, "Quartz clusters" object with the mesh saved to
/// Assets/Generated/WorldMap/SkyIslandQuartz.asset. Safe to run again (replaces the quartz). Saves the scene.
/// </summary>
public static class SkyIslandUndersideBake
{
    private const string ScenePath = "Assets/Scenes/Scene_World.unity";
    private const string MeshPath = "Assets/Generated/WorldMap/SkyIslandQuartz.asset";
    private const string InnerPath = "Assets/Materials/World/MAT_World_Inner.mat";
    private const string QuartzPath = "Assets/Resources/SkyIslandQuartz.mat";
    private const string QuartzName = "Quartz clusters";

    public static void Batch()
    {
        int code = 0;
        try
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            Debug.Log("Sky island bake: " + Bake());
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }
        catch (System.Exception e) { Debug.LogError("Sky island bake failed: " + e); code = 1; }
        EditorApplication.Exit(code);
    }

    public static string Bake()
    {
        var rock = AssetDatabase.LoadAssetAtPath<Material>(InnerPath);
        var quartz = AssetDatabase.LoadAssetAtPath<Material>(QuartzPath);
        if (rock == null || quartz == null) return "missing material";
        var gemRenderer = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(r => r.name == SkyIslandUnderside.GemName && r.transform.parent != null
                && r.transform.parent.name.StartsWith(SkyIslandUnderside.GroupName));
        if (gemRenderer == null) return "gem not found";
        Transform group = gemRenderer.transform.parent;

        var mats = gemRenderer.sharedMaterials;
        for (int i = 0; i < mats.Length; i++) mats[i] = rock;
        gemRenderer.sharedMaterials = mats;
        int off = 0;
        foreach (Transform child in group)
            if (child.name.StartsWith("Loose gem shards") || child.GetComponent<Light>() != null) { child.gameObject.SetActive(false); off++; }

        Mesh gem = gemRenderer.GetComponent<MeshFilter>().sharedMesh;
        Mesh mesh = SkyIslandUnderside.BuildQuartz(gemRenderer.transform, gem);
        var saved = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        if (saved == null) { AssetDatabase.CreateAsset(mesh, MeshPath); saved = mesh; }
        else { EditorUtility.CopySerialized(mesh, saved); saved.name = "Sky island quartz"; EditorUtility.SetDirty(saved); }

        Transform old = group.Find(QuartzName);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var go = new GameObject(QuartzName, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(group, false);
        go.transform.SetPositionAndRotation(gemRenderer.transform.position, Quaternion.identity);
        go.GetComponent<MeshFilter>().sharedMesh = saved;
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = quartz;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return $"gem walls -> MAT_World_Inner, {off} shard/light objects off, quartz {saved.vertexCount} vertices";
    }
}
