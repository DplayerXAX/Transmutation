using System.Collections;
using UnityEngine;

/// <summary>
/// Authored meditation seats (WorldMapRestSite children), created once the ground is ready: in Scene World when
/// the generated terrain is done; in a scene without a ProceduralWorld (e.g. Scene_Tutorial) at once, dropped
/// onto the Ground layer below each marker. Its presence also stops the automatic seat beside the spawn.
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
                RestSpotSystem.Instance.AddSpot(site.Kind, site.transform.position, site.transform.eulerAngles.y, snap: true);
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
            RestSpotSystem.Instance.AddSpot(site.Kind, at, site.transform.eulerAngles.y, snap: false);
            HideModel(site);
        }
    }
    /// <summary>Hides a site's editor model (the seat drawn in Edit mode) once the live resting creature stands there.</summary>
    private static void HideModel(WorldMapRestSite site)
    {
        Transform model = site.transform.Find(WorldMapRestSite.ModelName);
        if (model != null) model.gameObject.SetActive(false);
    }
}
