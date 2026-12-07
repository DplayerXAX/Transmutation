using UnityEngine;

/// <summary>
/// Legacy marker for one resting creature, from before it had a prefab (see WorldMapRestSites). Place the
/// RestingCreature prefab instead.
/// </summary>
public sealed class WorldMapRestSite : MonoBehaviour
{
    /// <summary>Optional child drawing the seat in Edit mode; hidden once the resting creature is placed.</summary>
    public const string ModelName = "Model";

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.55f, 0.95f, 1f, 0.8f);
        Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.3f, 0.6f);
        Gizmos.DrawRay(transform.position + Vector3.up * 0.3f, transform.forward * 2f);
    }
}
