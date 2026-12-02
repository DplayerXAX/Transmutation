using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Colours the water of Scene_World a little by region, so each body belongs to its ground (shaders read it through
/// CwRegion in ClearWater.hlsl: blobs, streams, lakes, falls). It stays one family of water: only part of the colour
/// moves towards the region's tint, brightness is kept. Other scenes have no regions (count 0).
/// </summary>
public static class WaterRegionTint
{
    private static readonly int At = Shader.PropertyToID("_CwRegionAt"), Tint = Shader.PropertyToID("_CwRegionTint"),
        Count = Shader.PropertyToID("_CwRegionCount");

    private struct Entry { public Vector3 at; public float radius; public Color tint; public float strength; }

    private static Entry[] Regions()
    {
        Entry E(Vector3 at, float radius, float r, float g, float b, float strength) =>
            new Entry { at = at, radius = radius, tint = new Color(r, g, b), strength = strength };
        return new[]
        {
            // flower field: lilac blue; amber basin: moss and amber; sky island: icy quartz; canyon: warm, dusty; caves: deep green teal
            E(new Vector3(WorldMapTerrain.FlowerCentre.x, 0f, WorldMapTerrain.FlowerCentre.y), 75f, 0.38f, 0.66f, 1f, 0.28f),
            E(WorldMapTerrain.MushroomOffset, WorldMapTerrain.MushroomRadius, 0.62f, 0.85f, 0.42f, 0.35f),
            E(WorldMapTerrain.IslandOffset, WorldMapTerrain.IslandRadius, 0.7f, 0.88f, 1f, 0.35f),
            E(new Vector3(WorldMapTerrain.CanyonOrigin.x, WorldMapTerrain.CanyonFloor, WorldMapTerrain.CanyonOrigin.y), 60f, 0.85f, 0.78f, 0.6f, 0.28f),
            E(new Vector3(WorldMapTerrain.GooOffset.x, -30f, WorldMapTerrain.GooOffset.z), 110f, 0.2f, 0.8f, 0.68f, 0.3f),
        };
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded -= Loaded;
        SceneManager.sceneLoaded += Loaded;
        Apply(SceneManager.GetActiveScene());
    }

    private static void Loaded(Scene scene, LoadSceneMode mode) => Apply(mode == LoadSceneMode.Additive ? SceneManager.GetActiveScene() : scene);

    /// <summary>Sets the regions for this scene (the world scene only).</summary>
    public static void Apply(Scene scene)
    {
        if (scene.name != RegionTitles.WorldSceneName) { Shader.SetGlobalFloat(Count, 0f); return; }
        Entry[] regions = Regions();
        var at = new Vector4[8];
        var tint = new Vector4[8];
        for (int i = 0; i < regions.Length; i++)
        {
            Entry e = regions[i];
            at[i] = new Vector4(e.at.x, e.at.y, e.at.z, e.radius);
            tint[i] = new Vector4(e.tint.r, e.tint.g, e.tint.b, e.strength);
        }
        Shader.SetGlobalVectorArray(At, at);
        Shader.SetGlobalVectorArray(Tint, tint);
        Shader.SetGlobalFloat(Count, regions.Length);
    }
}
