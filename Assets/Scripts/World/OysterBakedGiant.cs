using UnityEngine;

/// <summary>Marks a giant whose two visual LODs are saved as ordinary scene mesh references.</summary>
[DisallowMultipleComponent]
public sealed class OysterBakedGiant : MonoBehaviour
{
    public Vector3 localFoot;
    public float height, stemRadius, width, bearing;
    public int variant, layers;
}
