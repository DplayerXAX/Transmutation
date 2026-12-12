using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Puts the baked cave decoration (Resources/TutorialCaveDecor.prefab, made by Editor/TutorialCaveDecor) under the
/// tutorial group when a scene with that group loads. Nothing is computed at run time and no scene is changed.
/// </summary>
public static class TutorialCaveDecorBoot
{
    public const string PrefabName = "TutorialCaveDecor", ObjectName = "Tutorial Cave Decor (baked)";
    public const string RootName = WorldMapTerrain.TutorialRootName;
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
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name != WorldMapTerrain.TutorialRootName) continue;
            if (root.transform.Find(ObjectName) != null) return;
            GameObject prefab = Resources.Load<GameObject>(PrefabName);
            if (prefab == null) return;
            GameObject decor = Object.Instantiate(prefab, root.transform, false);
            decor.name = ObjectName;
            return;
        }
    }
}
