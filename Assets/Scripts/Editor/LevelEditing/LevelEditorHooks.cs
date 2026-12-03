using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Keeps layered worlds visible and their saved data in step:
///   - opening a scene, reloading scripts or leaving Play Mode builds every ProceduralWorld that has level layers or a
///     saved (sculpted) terrain and Show In Edit Mode on, so the terrain is there to look at and edit without pressing
///     Play, even with the Level Editor window closed (purely procedural worlds behave as before);
///   - saving a scene stores each layer's placed objects into its layer asset and saves the layer assets.
/// </summary>
[InitializeOnLoad]
internal static class LevelEditorHooks
{
    static LevelEditorHooks()
    {
        EditorSceneManager.sceneOpened += (scene, mode) => EditorApplication.delayCall += () => Show(scene);
        EditorSceneManager.sceneSaving += Saving;
        EditorApplication.playModeStateChanged += change =>
        {
            if (change == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += ShowOpenScenes;
        };
        EditorApplication.delayCall += ShowOpenScenes;
    }

    private static void ShowOpenScenes()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++) Show(SceneManager.GetSceneAt(i));
    }

    private static void Show(Scene scene)
    {
        if (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid() || !scene.isLoaded) return;
        if (Application.isBatchMode) return;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (ProceduralWorld world in root.GetComponentsInChildren<ProceduralWorld>(true))
            {
                if (world == null || !world.isActiveAndEnabled || !world.ShowInEditMode || world.LayoutReady) continue;
                // Saved terrains (Scene_World) are built too; before this they only showed with the Level Editor open.
                if (!world.HasLayers && !world.UsingSculptedTerrain) continue;
                try { TerrainSculptWindow.ShowTerrain(world); }
                catch (System.Exception error) { Debug.LogException(error, world); }
            }
    }

    private static void Saving(Scene scene, string path)
    {
        foreach (LevelLayerObjects root in Object.FindObjectsByType<LevelLayerObjects>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (root.gameObject.scene != scene || root.layer == null || root.world == null) continue;
            LevelLayerTools.StorePlacements(root.world, root.layer);
        }
        foreach (GameObject top in scene.GetRootGameObjects())
            foreach (ProceduralWorld world in top.GetComponentsInChildren<ProceduralWorld>(true))
                foreach (TerrainLayerSlot slot in world.LayerSlots)
                    if (slot.layer != null) AssetDatabase.SaveAssetIfDirty(slot.layer);
    }
}
