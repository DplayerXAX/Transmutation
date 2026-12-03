using UnityEngine;

/// <summary>
/// Scene root for the objects (decor, creatures, structures) placed on one terrain layer. The Level Editor places
/// into the active layer's root, saves a copy of its children into the layer asset when the scene is saved, and can
/// spawn that copy in another scene, so placed things travel with their terrain. Has no runtime behaviour.
/// </summary>
[DisallowMultipleComponent]
public sealed class LevelLayerObjects : MonoBehaviour
{
    [Tooltip("The layer these objects belong to.")]
    public TerrainLayer layer;
    [Tooltip("The world whose slot (offset, turn) places this layer.")]
    public ProceduralWorld world;
}
