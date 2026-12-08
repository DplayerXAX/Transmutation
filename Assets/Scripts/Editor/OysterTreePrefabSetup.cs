using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Bakes standalone oyster trees. Does not change or save any authored scene.</summary>
public static class OysterTreePrefabSetup
{
    public const string PrefabFolder = "Assets/Prefabs/WorldDecor/OysterTrees";
    public const string MaterialFolder = "Assets/Materials/World/OysterTrees";
    const string MeshFolder = "Assets/Generated/OysterTreePrefabs";
    static readonly (string name, float height, int layers, int shape, float width, float yaw)[] Forms = {
        ("OysterTree_01_ShortRound", 3.4f, 1, 3, 1.10f, -25),
        ("OysterTree_02_MediumOval", 7.6f, 2, 9, 1.12f, 20),
        ("OysterTree_03_MediumRound", 10.3f, 3, 10, 1.03f, -40),
        ("OysterTree_04_TallLayered", 16f, 4, 4, 1.02f, 35)
    };

    [MenuItem("Tools/Capstone/World Map/Create Or Rebuild Standalone Oyster Tree Prefabs")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play mode before baking prefabs.");
        Folder(PrefabFolder); Folder(MaterialFolder); Folder(MeshFolder);
        Material canopy = MaterialCopy("ForestCrown_OrganicInk", "OysterTree_Caps");
        Material stalk = MaterialCopy("ForestVines_OrganicInk", "OysterTree_Stalk");
        Material outline = MaterialCopy("TreeDarkBrownOutline", "OysterTree_Outline");
        Scene preview = EditorSceneManager.NewPreviewScene();
        try
        {
            foreach (var form in Forms)
            {
                var root = new GameObject(form.name);
                SceneManager.MoveGameObjectToScene(root, preview);
                try
                {
                    string libraryPath = MeshFolder + "/" + form.name + "_Meshes.asset";
                    var library = AssetDatabase.LoadAssetAtPath<SilkForestMeshLibrary>(libraryPath);
                    if (library == null)
                    {
                        library = ScriptableObject.CreateInstance<SilkForestMeshLibrary>();
                        AssetDatabase.CreateAsset(library, libraryPath);
                    }
                    var levels = new LOD[2];
                    Mesh colliderMesh = null;
                    float radius = Mathf.Clamp(form.height * .025f, .12f, .42f);
                    for (int lod = 0; lod < 2; lod++)
                    {
                        var group = new GameObject(lod == 0 ? "LOD0_Detailed" : "LOD1_Distant");
                        group.transform.SetParent(root.transform, false);
                        var renderers = new List<Renderer>();
                        foreach (bool crown in new[] { true, false })
                        {
                            string part = crown ? "Canopy" : "Stalk";
                            var generated = OysterForestGeometry.Build(Vector3.zero, form.height, radius, form.shape,
                                lod == 1, crown, form.layers, form.width, form.yaw * Mathf.Deg2Rad - form.shape * 2.399963f);
                            Mesh mesh = SaveMesh(libraryPath, library, generated, part + (lod == 0 ? "_Near" : "_Far"));
                            var visual = new GameObject(part, typeof(MeshFilter), typeof(MeshRenderer));
                            visual.transform.SetParent(group.transform, false);
                            visual.GetComponent<MeshFilter>().sharedMesh = mesh;
                            var renderer = visual.GetComponent<MeshRenderer>();
                            renderer.sharedMaterial = crown ? canopy : stalk;
                            renderer.shadowCastingMode = ShadowCastingMode.On;
                            renderers.Add(renderer);
                            var edge = new GameObject("Outline", typeof(MeshFilter), typeof(MeshRenderer));
                            edge.transform.SetParent(visual.transform, false);
                            edge.GetComponent<MeshFilter>().sharedMesh = mesh;
                            var edgeRenderer = edge.GetComponent<MeshRenderer>();
                            edgeRenderer.sharedMaterial = outline;
                            edgeRenderer.shadowCastingMode = ShadowCastingMode.Off;
                            edgeRenderer.receiveShadows = false;
                            renderers.Add(edgeRenderer);
                            if (!crown && lod == 0) colliderMesh = mesh;
                        }
                        levels[lod] = new LOD(lod == 0 ? .12f : .008f, renderers.ToArray());
                    }
                    var lodGroup = root.AddComponent<LODGroup>();
                    lodGroup.SetLODs(levels); lodGroup.RecalculateBounds();
                    // A static mesh collider follows the actual bent stalk. No runtime generator is required.
                    var collision = new GameObject("StalkCollision", typeof(MeshCollider));
                    collision.transform.SetParent(root.transform, false);
                    collision.GetComponent<MeshCollider>().sharedMesh = colliderMesh;
                    var platforms = root.AddComponent<OysterTreePlatforms>();
                    platforms.height=form.height;platforms.stemRadius=radius;platforms.variant=form.shape;platforms.layers=form.layers;platforms.width=form.width;platforms.bearing=form.yaw*Mathf.Deg2Rad-form.shape*2.399963f;
                    PrefabUtility.SaveAsPrefabAsset(root, PrefabFolder + "/" + form.name + ".prefab");
                }
                finally { Object.DestroyImmediate(root); }
            }
            AssetDatabase.SaveAssets();
        }
        finally { EditorSceneManager.ClosePreviewScene(preview); }
        Validate();
        Debug.Log("Created 4 standalone oyster tree prefabs in " + PrefabFolder);
    }

    static Material MaterialCopy(string sourceName, string name)
    {
        string path = MaterialFolder + "/" + name + ".mat";
        var saved = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (saved != null) return saved; // Preserve the user's chosen shader and material edits on rebuild.
        var source = AssetDatabase.LoadAssetAtPath<Material>("Assets/Generated/WorldForestFinish/" + sourceName + ".mat");
        if (source == null) throw new InvalidOperationException("Missing source material " + sourceName);
        saved = new Material(source) { name = name };
        AssetDatabase.CreateAsset(saved, path);
        return saved;
    }

    static Mesh SaveMesh(string path, SilkForestMeshLibrary library, Mesh generated, string name)
    {
        var saved = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault(m => m.name == name);
        generated.name = name;
        if (saved == null) { AssetDatabase.AddObjectToAsset(generated, library); return generated; }
        saved.Clear(); saved.indexFormat = generated.indexFormat;
        saved.vertices = generated.vertices; saved.normals = generated.normals; saved.colors = generated.colors;
        saved.uv = generated.uv; saved.triangles = generated.triangles; saved.RecalculateBounds();
        EditorUtility.SetDirty(saved); Object.DestroyImmediate(generated);
        return saved;
    }

    [MenuItem("Tools/Capstone/World Map/Validate Standalone Oyster Tree Prefabs")]
    public static void Validate()
    {
        var report = new List<string>();
        foreach (var form in Forms)
        {
            string path = PrefabFolder + "/" + form.name + ".prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(path + ": " + message); }
                Require(root.transform.localPosition == Vector3.zero && root.transform.localScale == Vector3.one, "Root must be at the foot with unit scale.");
                Require(root.GetComponent<OysterTreePlatforms>() != null, "Playable cap setup missing.");
                Require(root.GetComponentsInChildren<Transform>(true).All(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) == 0), "Missing script.");
                var lods = root.GetComponent<LODGroup>().GetLODs();
                Require(lods.Length == 2 && lods.All(l => l.renderers.Length == 4 && l.renderers.All(r => r != null)), "Two complete LODs required.");
                Require(root.GetComponentsInChildren<MeshFilter>(true).All(f => f.sharedMesh != null && AssetDatabase.Contains(f.sharedMesh)), "Unsaved or missing mesh.");
                Require(root.GetComponentsInChildren<Renderer>(true).All(r => r.sharedMaterial != null && r.sharedMaterial.shader != null && !ShaderUtil.ShaderHasError(r.sharedMaterial.shader)), "Invalid material or shader.");
                Require(root.GetComponentsInChildren<MeshCollider>(true).Length == 1 && root.GetComponentInChildren<MeshCollider>(true).sharedMesh != null, "Stalk collision missing.");
                Require(root.GetComponentsInChildren<Rigidbody>(true).Length == 0, "Decorative tree must be stationary.");
                var canopy = root.transform.Find("LOD0_Detailed/Canopy").GetComponent<MeshFilter>().sharedMesh;
                float capRadius = form.height * OysterForestGeometry.RadiusRatio * form.width;
                float tilt = OysterForestGeometry.TiltDegrees(form.shape, form.layers - 1, form.layers) * Mathf.Deg2Rad;
                float stemTop = form.height - capRadius * OysterForestGeometry.DomeHeight;
                Require(canopy.bounds.max.y >= stemTop - capRadius * 1.9f && canopy.bounds.max.y <= stemTop + capRadius * (1.9f * Mathf.Max(0,Mathf.Sin(tilt)) + .4f) + .01f, "Tilted canopy exceeds its conservative height envelope.");
                report.Add($"PASS {form.name}: {form.height:F1}m, {form.layers} layers, 2 LODs, saved mesh/material references, static stalk collider, runtime solid cap platforms.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        Directory.CreateDirectory("ArtCaptures/OysterForest");
        File.WriteAllLines("ArtCaptures/OysterForest/PrefabValidation.txt", report);
        Debug.Log(string.Join("\n", report));
    }

    static void Folder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/'); Folder(path.Substring(0, slash));
        AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }
}
