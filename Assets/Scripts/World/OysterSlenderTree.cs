using UnityEngine;

/// <summary>Inspector controls for an authored slender tree, retained during runtime regeneration.</summary>
[DisallowMultipleComponent]
public sealed class OysterSlenderTree : MonoBehaviour
{
    [Range(.15f,1f)] public float stalkMultiplier=.55f;
    [Range(.25f,1f)] public float crownMultiplier=.6f;
}
