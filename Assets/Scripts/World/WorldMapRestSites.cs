using System.Collections;
using UnityEngine;

/// <summary>
/// Legacy: rest site markers (WorldMapRestSite children) from before resting creatures had a prefab. At Play each
/// marker gets a RestingCreature prefab instance once the ground is ready. Replace markers with prefab instances
/// (Tools > Creatures > Resting Creature > Replace Rest Site Markers In Open Scene); then this is no longer needed.
/// </summary>
public sealed class WorldMapRestSites : MonoBehaviour
{
    private IEnumerator Start()
    {
        var world = FindFirstObjectByType<ProceduralWorld>();
        if (world == null)
        {
            RestSpotSystem.EnsureInScene(gameObject.scene);
            while (RestSpotSystem.Instance == null) yield return null;
            foreach (var site in GetComponentsInChildren<WorldMapRestSite>())
            {
                RestSpotSystem.Instance.AddSpot(site.transform.position, site.transform.eulerAngles.y, snap: true);
                HideModel(site);
            }
            yield break;
        }
        while (world == null || !world.GenerationComplete || RestSpotSystem.Instance == null)
        {
            yield return null;
            if (world == null) world = FindFirstObjectByType<ProceduralWorld>();
        }
        foreach (var site in GetComponentsInChildren<WorldMapRestSite>())
        {
            Vector3 at = site.transform.position;
            if (world.TryFindSurfaceBelow(at + Vector3.up * 6f, out float ground) && ground >= at.y - 4f) at.y = ground;
            RestSpotSystem.Instance.AddSpot(at, site.transform.eulerAngles.y, snap: false);
            HideModel(site);
        }
    }
    /// <summary>Hides a marker's editor model once the resting creature stands there.</summary>
    private static void HideModel(WorldMapRestSite site)
    {
        Transform model = site.transform.Find(WorldMapRestSite.ModelName);
        if (model != null) model.gameObject.SetActive(false);
    }
}
