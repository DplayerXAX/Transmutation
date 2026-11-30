using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Grows Filter Moss along the water of Scene_World at Play start (no scene edit): once the terrain is built and the
/// water has registered, it looks round every water volume for ground at its edge - the shore of a lake, the floor
/// under a hanging gravity blob, the foot of a fall - and plants a few cushions there, spaced apart. Only spots where
/// water stands between the ground and the sky are used, so most cushions start lit. Boots itself in any scene named
/// Scene_World; add the component by hand to use it elsewhere.
/// </summary>
public sealed class FilterMossGrowth : MonoBehaviour
{
    [Tooltip("Cushions at most, over the whole scene.")]
    [SerializeField] private int maxPatches = 60;
    [Tooltip("Cushions at most per water volume.")]
    [SerializeField] private int perVolume = 5;
    [Tooltip("Smallest gap between two cushions (metres).")]
    [SerializeField] private float spacing = 5f;
    [Tooltip("How far above a spot water may hang and still count as its water (metres).")]
    [SerializeField] private float waterAbove = 30f;
    [SerializeField] private int seed = 31;

    public int Planted { get; private set; }
    public bool Done { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (SceneManager.GetActiveScene().name != "Scene_World") return;
        if (FindFirstObjectByType<FilterMossGrowth>() != null) return;
        new GameObject("Filter Moss — grown at the water's edge").AddComponent<FilterMossGrowth>();
    }

    private IEnumerator Start()
    {
        var world = FindFirstObjectByType<ProceduralWorld>();
        float wait = Time.realtimeSinceStartup + 120f;
        // Things placed at Play start must land on built ground: wait for the terrain, then for the water to register.
        while (world != null && !world.GenerationComplete && Time.realtimeSinceStartup < wait) yield return null;
        yield return new WaitForSeconds(1f);
        while (WaterSystem.Volumes.Count == 0 && Time.realtimeSinceStartup < wait) yield return new WaitForSeconds(0.5f);
        Plant();
        Done = true;
        yield return new WaitForSeconds(6f);
        int lit = 0;
        foreach (FilterMoss moss in FilterMoss.All) if (moss.Glow > 0.1f) lit++;
        Debug.Log("Filter Moss: " + lit + " of " + Planted + " cushions lit through water.");
    }

    private void Plant()
    {
        var random = new System.Random(seed);
        float R(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
        var placed = new List<Vector3>();
        var volumes = new List<IWaterVolume>(WaterSystem.Volumes);
        foreach (IWaterVolume volume in volumes)
        {
            if (placed.Count >= maxPatches) break;
            Bounds b = volume.WaterBounds;
            float reach = Mathf.Max(b.extents.x, b.extents.z);
            int here = 0;
            for (int attempt = 0; attempt < 60 && here < perVolume && placed.Count < maxPatches; attempt++)
            {
                // Around and under the volume: its rim, and the ground below a hanging blob.
                float a = R(0f, Mathf.PI * 2f), d = reach * R(0.2f, 1.15f) + R(0f, 3f);
                Vector3 top = new Vector3(b.center.x + Mathf.Cos(a) * d, b.max.y + 4f, b.center.z + Mathf.Sin(a) * d);
                if (!Physics.Raycast(top, Vector3.down, out RaycastHit ground, b.size.y + waterAbove + 40f, 1 << 7, QueryTriggerInteraction.Ignore)) continue;
                if (ground.normal.y < 0.55f) continue;
                Vector3 spot = ground.point;
                // Not under water itself, but water close by: at the edge, or hanging over it.
                if (WaterSystem.Sample(spot + Vector3.up * 0.4f).inside) continue;
                if (!WaterNear(spot)) continue;
                if (placed.Exists(p => (p - spot).sqrMagnitude < spacing * spacing)) continue;
                var go = new GameObject("Filter Moss");
                go.transform.SetParent(transform, true);
                go.transform.SetPositionAndRotation(spot, Quaternion.FromToRotation(Vector3.up, ground.normal) * Quaternion.Euler(0f, R(0f, 360f), 0f));
                go.AddComponent<Rigidbody>().isKinematic = true;
                go.AddComponent<FilterMoss>();
                placed.Add(spot);
                here++;
            }
        }
        Planted = placed.Count;
        Debug.Log("Filter Moss: " + Planted + " cushions at the water's edge (" + volumes.Count + " water volumes).");
    }

    private bool WaterNear(Vector3 spot)
    {
        if (WaterSystem.Sample(spot + Vector3.up * 0.4f, 2.5f).inside) return true; // edge (the moss counts water within 3 m as wet)
        for (float h = 1f; h <= waterAbove; h += 1.5f)
            if (WaterSystem.Sample(spot + Vector3.up * h).inside) return true;
        return false;
    }
}
