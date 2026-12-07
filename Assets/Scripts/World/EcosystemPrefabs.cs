using UnityEngine;

/// <summary>
/// Runtime references to the creature prefabs WorldEcosystem plants in Scene_World. Kept at
/// Resources/EcosystemPrefabs.asset; Editor/EcosystemPrefabsSync fills it from Assets/Prefabs/Creatures.
/// </summary>
public sealed class EcosystemPrefabs : ScriptableObject
{
    public GameObject fireSource, fireFlower, fuzz, tentacle, skySpider, bubbleFlower;
    public GameObject flashBloom, lightMoth, afterglowPod, goo, compost, bounceShroom, bird, corruptSeed;

    public static EcosystemPrefabs Load() => Resources.Load<EcosystemPrefabs>("EcosystemPrefabs");
}
