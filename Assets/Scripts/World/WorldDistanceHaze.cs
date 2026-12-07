using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Scene_World's soft distance haze (<see cref="DistanceHaze"/>). Boots itself when Scene_World loads (the scene file
/// is not changed). The scene's own linear fog (Lighting settings, 180-470 m) is kept as it is and still hides the far
/// edge; this adds a clear haze in the same colour from about 8 m out (about a quarter at 100 m, 40% at 200 m; round 1 was about half that and Daniel saw little difference), thinning with height, so land a hundred metres
/// off already sits a little back. Off underground (it fades with <see cref="DarkTunnels.Darkness"/>).
/// OFF by default since 2026-12-05 (Daniel: it made the distance murky); Shift+F5 turns it on and off in Play
/// (<see cref="DistanceHaze.On"/>). <see cref="Use"/> = false removes the driver altogether.
/// </summary>
[DefaultExecutionOrder(1000)]
public sealed class WorldDistanceHaze : MonoBehaviour
{
    /// <summary>False: Scene_World gets no distance haze (the look before 2026-12-05).</summary>
    public static bool Use = true;

    [Tooltip("Most of the picture the haze can cover; the scene fog still hides the far edge.")]
    [Range(0f, 1f)] public float strength = 0.65f;
    [Tooltip("Metres of ground-level air for the haze to reach about two thirds of its strength.")]
    [Min(10f)] public float reach = 180f;
    [Tooltip("No haze nearer than this (metres).")]
    [Min(0f)] public float nearClear = 8f;
    [Tooltip("Height over which the air thins to about a third (metres above the spawn ground).")]
    [Min(1f)] public float scaleHeight = 70f;

    private ProceduralWorld world;
    private float groundY = float.NaN;
    private static bool hooked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Hook()
    {
        if (hooked) return;
        hooked = true;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!Use || scene.name != RegionTitles.WorldSceneName || FindFirstObjectByType<WorldDistanceHaze>() != null) return;
        // A scene with its own AerialPerspective drives the fog itself.
        if (FindFirstObjectByType<AerialPerspective>() != null) return;
        var go = new GameObject("World Distance Haze (runtime)");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<WorldDistanceHaze>();
    }

    private void OnDisable() => DistanceHaze.Hide();

    private void LateUpdate()
    {
        DistanceHaze.PollToggle();
        Camera view = DistanceHaze.View;
        if (view == null) { DistanceHaze.Hide(); return; }
        if (world == null) world = FindFirstObjectByType<ProceduralWorld>();
        if (float.IsNaN(groundY) && world != null && world.LayoutReady)
        {
            world.ColumnHeights(world.transform.position, out float surface, out _, out _);
            groundY = surface;
        }
        float soft = strength * (1f - DarkTunnels.Darkness);
        if (soft <= 0.001f || !RenderSettings.fog) { DistanceHaze.Hide(); return; }
        DistanceHaze.Show(view, new DistanceHaze.Settings
        {
            colour = RenderSettings.fogColor,
            strength = soft,
            distance = reach,
            nearClear = nearClear,
            groundHeight = float.IsNaN(groundY) ? WorldMapTerrain.SpawnHeight : groundY,
            scaleHeight = scaleHeight,
        });
    }
}
