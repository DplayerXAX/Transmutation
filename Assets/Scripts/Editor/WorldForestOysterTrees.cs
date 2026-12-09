using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Rebuilds the main forest's existing mesh assets in place; never writes a scene.</summary>
public static class WorldForestOysterTrees
{
    const string MaterialFolder = "Assets/Generated/WorldForestFinish/";
    static readonly string[] Parts = { "Crown membranes", "Crown membranes distant", "Tensioned silk strands", "Tensioned silk strands distant" };

    public static int Layers(float height) => OysterForestGeometry.Layers(height);

    [MenuItem("Tools/Capstone/World Map/Reshape Main Forest As Oyster Mushrooms (Assets Only)")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play mode before rebuilding assets.");
        var scene = SceneManager.GetActiveScene();
        if (scene.name != "Scene_World") throw new InvalidOperationException("Open Scene_World first.");
        var forest = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Single(t => t.name.StartsWith("02 Placeholder forest", StringComparison.Ordinal));
        var trees = forest.GetComponentsInChildren<CapsuleCollider>(true).Where(c => c.GetComponentInParent<LODGroup>(true) != null).ToArray();
        var heights = OysterForestVisuals.TargetHeights(trees);
        var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/World/OysterForest.shader");
        if (shader == null || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Oyster forest shader must compile first.");
        var owned = new HashSet<Mesh>();
        var jobs = new List<(Mesh target, Mesh replacement)>();
        int[] counts = new int[4];
        // Validate every destination before touching any saved mesh. Other regions may not share these assets.
        var filters = new HashSet<MeshFilter>(forest.GetComponentsInChildren<MeshFilter>(true));
        var targets = new HashSet<Mesh>();
        foreach (var tree in trees)
        {
            var group = tree.GetComponentInParent<LODGroup>(true);
            foreach (string name in Parts)
            {
                var filter = group.GetComponentsInChildren<MeshFilter>(true).Single(f => f.name == name);
                string path = AssetDatabase.GetAssetPath(filter.sharedMesh);
                if (!path.StartsWith("Assets/Generated/WorldForest", StringComparison.Ordinal)) throw new InvalidOperationException("Unexpected mesh owner: " + path);
                targets.Add(filter.sharedMesh);
            }
        }
        foreach (var filter in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (!filters.Contains(filter) && targets.Contains(filter.sharedMesh)) throw new InvalidOperationException("Mesh shared outside the main forest: " + filter.name);
        var materials = new[] { "ForestCrown_OrganicInk", "ForestVines_OrganicInk" }.Select(n => AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + n + ".mat")).ToArray();
        if (materials.Any(m => m == null)) throw new InvalidOperationException("Main forest materials missing.");
        var renderers = new HashSet<Renderer>(forest.GetComponentsInChildren<Renderer>(true));
        foreach (var renderer in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (!renderers.Contains(renderer) && renderer.sharedMaterials.Any(materials.Contains)) throw new InvalidOperationException("Material shared outside the main forest: " + renderer.name);
        try
        {
            int index = 0;
            foreach (var tree in trees)
            {
                if(tree.GetComponent<OysterBakedGiant>() != null || tree.GetComponent<OysterSlenderTree>() != null){index++;continue;}
                var group = tree.GetComponentInParent<LODGroup>(true);
                float height = heights[tree]/Mathf.Abs(tree.transform.lossyScale.y);
                int layers = Layers(heights[tree]);
                counts[layers - 1]++;
                Vector3 foot = tree.center - Vector3.up * tree.height * .5f;
                foreach (string name in Parts)
                {
                    var filter = group.GetComponentsInChildren<MeshFilter>(true).Single(f => f.name == name);
                    if (!owned.Add(filter.sharedMesh)) continue;
                    var mesh = OysterForestGeometry.Build(foot, height, OysterStalkVariation.Resolve(tree,Mathf.Min(tree.radius,height*.035f)), index, name.EndsWith("distant", StringComparison.Ordinal), name.StartsWith("Crown", StringComparison.Ordinal), layers);
                    var mapping = filter.transform.worldToLocalMatrix * tree.transform.localToWorldMatrix;
                    mesh.vertices = mesh.vertices.Select(mapping.MultiplyPoint3x4).ToArray();
                    mesh.RecalculateNormals();
                    mesh.RecalculateBounds();
                    jobs.Add((filter.sharedMesh, mesh));
                }
                index++;
            }
            // Preserve GUIDs and local file IDs, including outline and both LOD references.
            foreach (var job in jobs)
            {
                var dst = job.target; var src = job.replacement;
                dst.Clear(); dst.indexFormat = src.indexFormat;
                dst.vertices = src.vertices; dst.normals = src.normals; dst.colors = src.colors; dst.uv = src.uv; dst.triangles = src.triangles;
                dst.name = src.name; dst.RecalculateBounds(); EditorUtility.SetDirty(dst);
            }
            AssetDatabase.SaveAssets();
            Directory.CreateDirectory("ArtCaptures/OysterForest");
            File.WriteAllText("ArtCaptures/OysterForest/Report.txt", $"Main forest: {trees.Length} trees; 1/2/3/4 layers: {string.Join("/", counts)}. {jobs.Count} mesh assets updated in place. Closed oval caps with rounded solid lips. Adjacent fan bearings 123..147 degrees. Runtime height range {heights.Values.Min():F4}..{heights.Values.Max():F4}m (minimum = one fifth maximum); tallest unchanged. Tree roots, habitat references, scene files and outline/LOD references preserved; trunk collider height follows visual height at runtime. Near triangles: {jobs.Where(j => j.replacement.name.EndsWith("near")).Sum(j => (long)j.target.triangles.Length / 3):N0}.\n");
            Debug.Log(File.ReadAllText("ArtCaptures/OysterForest/Report.txt"));
        }
        finally { foreach (var job in jobs) Object.DestroyImmediate(job.replacement); }
    }
}
