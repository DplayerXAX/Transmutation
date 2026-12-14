using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Adds the tall canopy trees (Resources/ForestCanopyGiants.prefab, laid out by Editor/ForestCanopyGiants) when a scene
/// with the main oyster forest loads. The layout is baked; nothing is planned at run time and no scene is changed.
/// </summary>
public static class ForestCanopyBoot
{
    public const string PrefabName = "ForestCanopyGiants", ObjectName = "Forest canopy giants (baked)", ForestRoot = "02 Placeholder forest";
    public static bool Use = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!Use) return;
        if (scene.name != RegionTitles.WorldSceneName) return;
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == ObjectName) return;
        GameObject prefab = Resources.Load<GameObject>(PrefabName);
        if (prefab == null) return;
        Object.Instantiate(prefab).name = ObjectName;
    }
}
