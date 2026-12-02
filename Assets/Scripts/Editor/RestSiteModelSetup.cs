using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Gives each authored rest site (WorldMapRestSite) a "Model" child: the resting creature's stone seat, the same
/// shape RestSpot builds at Play, standing on the Ground below the marker. It shows the seat in Edit mode; at Play
/// WorldMapRestSites hides it when the live resting creature is placed. No colliders, so it never blocks anything.
/// </summary>
public static class RestSiteModelSetup
{
    private const string MaterialPath = "Assets/Materials/World/MAT_RestSeat_Stone.mat";

    [MenuItem("Tools/Capstone/Meditation/Add Seat Models To Rest Sites (Open Scene)")]
    public static void AddToOpenScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
        int count = 0;
        foreach (WorldMapRestSite site in UnityEngine.Object.FindObjectsByType<WorldMapRestSite>(FindObjectsSortMode.None))
        {
            AddModel(site);
            count++;
        }
        if (count > 0) EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log($"Seat models added to {count} rest site(s). Save the scene to keep them.");
    }

    public static void AddModel(WorldMapRestSite site)
    {
        Transform old = site.transform.Find(WorldMapRestSite.ModelName);
        if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
        Physics.SyncTransforms();
        Vector3 ground = Physics.Raycast(site.transform.position + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 8f, 1 << 7,
            QueryTriggerInteraction.Ignore) ? hit.point : site.transform.position;
        var model = new GameObject(WorldMapRestSite.ModelName).transform;
        model.SetParent(site.transform, false);
        model.position = ground;
        Material stone = StoneMaterial();
        // Same blocks as RestSpot.Build: a slab on a short block, slightly askew.
        Block(model, new Vector3(0f, 0.2f, 0f), new Vector3(0.9f, 0.4f, 0.7f), 3f, stone);
        Block(model, new Vector3(0f, 0.43f, 0f), new Vector3(1.2f, 0.08f, 0.9f), 2f, stone);
    }

    private static void Block(Transform parent, Vector3 local, Vector3 size, float tilt, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
        go.name = "Rest Stone";
        go.transform.SetParent(parent, false);
        go.transform.localPosition = local;
        go.transform.localRotation = Quaternion.Euler(tilt, 0f, tilt * 0.5f);
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = material;
    }

    private static Material StoneMaterial()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material != null) return material;
        material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "MAT_RestSeat_Stone" };
        material.SetColor("_BaseColor", new Color(0.88f, 0.87f, 0.84f)); // RestSpotSystem's stone
        AssetDatabase.CreateAsset(material, MaterialPath);
        return material;
    }
}
