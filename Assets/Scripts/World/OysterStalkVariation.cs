using UnityEngine;

/// <summary>Authored radius baseline prevents repeat bakes from compounding thickness.</summary>
[DisallowMultipleComponent]
public sealed class OysterStalkVariation : MonoBehaviour
{
    [Min(.001f)] public float originalRadius;
    [Range(.8f,3f)] public float multiplier=1;
    public float Radius => originalRadius*multiplier;
    public static float Resolve(Component tree,float fallback)
    {
        var variation=tree.GetComponent<OysterStalkVariation>();
        return variation && !tree.GetComponent<OysterSlenderTree>() && !tree.GetComponent<OysterBakedGiant>() ? variation.Radius : fallback;
    }
}
