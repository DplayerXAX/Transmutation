using UnityEngine;

/// <summary>Runtime references to authored assets kept in the classified Assets/Prefabs folders.</summary>
[CreateAssetMenu(menuName = "Transmutation/Gameplay Prefab Library")]
public sealed class GameplayPrefabLibrary : ScriptableObject
{
    public GlowHoney glowHoney;
    public SkateGecko skateGecko;
    public SkateShoesPickup skateShoes;
    public SkateShoesVisuals skateShoesVisual;
    [Tooltip("RestingCreature prefab: what RestSpotSystem spawns for recorded, landmark and spawn seats.")]
    public RestSpot restingCreature;
    public static GameplayPrefabLibrary Load() => Resources.Load<GameplayPrefabLibrary>("GameplayPrefabLibrary");
}
