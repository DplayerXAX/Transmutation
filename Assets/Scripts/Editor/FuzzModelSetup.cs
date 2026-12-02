using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Bakes the Fuzz blob (its rest shape for the prefab's seed and radius) into a mesh asset and puts it in the prefab
/// as a "Model" child with the fur material, so Fuzz is visible and editable in the editor. At Play the live,
/// wobbling, furred body replaces it. Safe to run again (replaces the Model).
/// </summary>
public static class FuzzModelSetup
{
    private const string PrefabPath = "Assets/Prefabs/Creatures/FuzzCreature.prefab";
    private const string ModelPath = "Assets/Models/Fuzz/Fuzz_Model.asset";

    [MenuItem("Tools/Creatures/Fuzz/Bake Model Into Prefab")]
    public static void BakeModel()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
        if (!AssetDatabase.IsValidFolder("Assets/Models/Fuzz")) AssetDatabase.CreateFolder("Assets/Models", "Fuzz");
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var fuzz = root.GetComponent<FuzzCreature>();
            var serialized = new SerializedObject(fuzz);
            int seed = serialized.FindProperty("seed").intValue;
            float radius = serialized.FindProperty("radius").floatValue;
            var fur = serialized.FindProperty("furMaterial").objectReferenceValue as Material;

            FuzzCreature.BlobShape(seed, out Vector3[] directions, out float[] lumps, out List<int> triangles);
            var vertices = new Vector3[directions.Length];
            for (int v = 0; v < directions.Length; v++)
            {
                // Resting, the underside spreads a little, as the live body does.
                Vector3 p = directions[v] * radius * (1f + lumps[v]);
                if (p.y < 0f) { p.y *= 0.7f; p.x *= 1.12f; p.z *= 1.12f; }
                vertices[v] = p;
            }
            if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(ModelPath) != null) AssetDatabase.DeleteAsset(ModelPath);
            var mesh = new Mesh { name = "Fuzz_Blob" };
            mesh.vertices = vertices;
            mesh.SetTriangles(triangles, 0);
            mesh.SetUVs(0, new List<Vector3>(directions)); // the fur coordinates the live body uses
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, ModelPath);

            Transform old = root.transform.Find(FuzzCreature.ModelName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            var model = new GameObject(FuzzCreature.ModelName, typeof(MeshFilter), typeof(MeshRenderer));
            model.transform.SetParent(root.transform, false);
            model.GetComponent<MeshFilter>().sharedMesh = mesh;
            model.GetComponent<MeshRenderer>().sharedMaterial = fur;
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Fuzz model baked into " + PrefabPath + " (" + ModelPath + ").");
    }
}
