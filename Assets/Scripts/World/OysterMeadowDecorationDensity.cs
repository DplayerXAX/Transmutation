using UnityEngine;

/// <summary>Authoring baseline for decorative flowers; nectar plants are excluded.</summary>
[DisallowMultipleComponent]
public sealed class OysterMeadowDecorationDensity : MonoBehaviour
{
    [Range(0,1)] public float visibleFraction=.5f;
    [HideInInspector] public GameObject[] originalFlowers;
}
