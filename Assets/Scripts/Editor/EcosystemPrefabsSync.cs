using UnityEditor;
using UnityEngine;

/// <summary>Keeps Resources/EcosystemPrefabs.asset filled with the creature prefabs WorldEcosystem uses (no menu).</summary>
[InitializeOnLoad]
public static class EcosystemPrefabsSync
{
    private const string AssetPath = "Assets/Resources/EcosystemPrefabs.asset", P = "Assets/Prefabs/Creatures/";

    static EcosystemPrefabsSync() => EditorApplication.delayCall += Sync;

    public static void Sync()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var lib = AssetDatabase.LoadAssetAtPath<EcosystemPrefabs>(AssetPath);
        bool created = lib == null;
        if (created) lib = ScriptableObject.CreateInstance<EcosystemPrefabs>();
        bool changed = false;
        void Set(ref GameObject field, string path)
        {
            if (field != null) return;
            field = AssetDatabase.LoadAssetAtPath<GameObject>(P + path);
            if (field != null) changed = true;
            else Debug.LogWarning("EcosystemPrefabs: missing " + P + path);
        }
        Set(ref lib.fireSource, "Fire/FireSource.prefab");
        Set(ref lib.fireFlower, "Fire/Fire Flower.prefab");
        Set(ref lib.fuzz, "FuzzCreature.prefab");
        Set(ref lib.tentacle, "TentacleCreature.prefab");
        Set(ref lib.skySpider, "Spiders/SkySpider.prefab");
        Set(ref lib.bubbleFlower, "Bubbles/BubbleFlower.prefab");
        Set(ref lib.flashBloom, "LightEcology/FlashBloom.prefab");
        Set(ref lib.lightMoth, "LightEcology/LightMoth.prefab");
        Set(ref lib.afterglowPod, "LightEcology/AfterglowPod.prefab");
        Set(ref lib.goo, "Traversal/GooCreature.prefab");
        Set(ref lib.compost, "Compost/CompostCreature.prefab");
        Set(ref lib.bounceShroom, "Traversal/BounceShroom.prefab");
        Set(ref lib.bird, "Birds/BirdCreature.prefab");
        Set(ref lib.corruptSeed, "Seeds/CorruptSeed.prefab");
        if (created) AssetDatabase.CreateAsset(lib, AssetPath);
        else if (changed) EditorUtility.SetDirty(lib);
        if (created || changed) AssetDatabase.SaveAssetIfDirty(lib);
    }
}
