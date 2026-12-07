using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>One-time native static batching for fixed imported meadow meshes; keeps source renderers and nectar logic.</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(1800)]
public sealed class WorldMeadowStaticBatching : MonoBehaviour
{
    [Tooltip("Combine compatible fixed meadow renderers once after entering Play. Disable before Play to compare.")]
    public bool batchOnStart = true;
    public int CandidateCount { get; private set; }
    public int BatchedRendererCount { get; private set; }
    public bool Completed { get; private set; }

    IEnumerator Start()
    {
        // Let world/flower initialization settle without adding work to the initial Awake burst.
        yield return null;
        if (!batchOnStart) yield break;
        var objects = new List<GameObject>();
        var renderers = new List<MeshRenderer>();
        foreach (var renderer in GetComponentsInChildren<MeshRenderer>(false))
        {
            // Only fixed, ordinary opaque Lit meshes. Dynamic/LOD/procedural shader paths keep their own rendering.
            if (!renderer.enabled || renderer.isPartOfStaticBatch || renderer.HasPropertyBlock() ||
                renderer.GetComponentInParent<Rigidbody>() || renderer.GetComponentInParent<Creature>() ||
                renderer.GetComponentInParent<LODGroup>() || renderer.GetComponentInParent<Animator>() ||
                renderer.GetComponentInParent<Animation>()) continue;
            var materials = renderer.sharedMaterials;
            if (materials.Length != 1 || !materials[0] || materials[0].shader.name != "Universal Render Pipeline/Lit" ||
                materials[0].renderQueue > 2500) continue;
            if (!renderer.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh || !filter.sharedMesh.isReadable) continue;
            objects.Add(renderer.gameObject);
            renderers.Add(renderer);
        }
        CandidateCount = objects.Count;
        if (objects.Count > 1) StaticBatchingUtility.Combine(objects.ToArray(), gameObject);
        foreach (var renderer in renderers) if (renderer && renderer.isPartOfStaticBatch) BatchedRendererCount++;
        Completed = true;
    }
}
