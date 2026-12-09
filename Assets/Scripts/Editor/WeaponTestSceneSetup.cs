using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Builds Scene_WeaponTest: a flat arena with every held weapon and two small Asura squads.</summary>
public static class WeaponTestSceneSetup
{
    public const string ScenePath = "Assets/Scenes/Scene_WeaponTest.unity";
    private const string Folder = AsuraPrototypeSetup.Folder;
    private const string PlayerPath = "Assets/Prefabs/Player/PlayerObjects.prefab";
    private const int GroundLayer = 7, WallLayer = 8;

    [MenuItem("Tools/Creatures/Asura/Create Weapon Test Scene")]
    public static void Create()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            throw new InvalidOperationException(ScenePath + " already exists; delete it first to rebuild.");
        HeldWeaponSetup.CreateAssets();

        Scene previous = SceneManager.GetActiveScene();
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        try { Build(scene); EditorSceneManager.SaveScene(scene, ScenePath); }
        finally
        {
            if (previous.IsValid()) SceneManager.SetActiveScene(previous);
            EditorSceneManager.CloseScene(scene, true);
        }
        Debug.Log("Weapon test arena saved to " + ScenePath);
    }

    private static void Build(Scene scene)
    {
        var arena = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Creatures/Asura/Arena.mat");
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional; sun.intensity = 2f; sun.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(48f, -28f, 0f);
        RenderSettings.sun = sun;
        RenderSettings.ambientLight = new Color(0.5f, 0.55f, 0.65f);
        CopyWwise(scene);

        var root = new GameObject("Weapon Test Arena").transform;
        Box(root, "Ground", new Vector3(0f, -0.5f, 0f), new Vector3(60f, 1f, 60f), arena, GroundLayer);
        // A wall to miss into (Lancefly lodges) and cover to break line of sight.
        Box(root, "Lodge Wall", new Vector3(0f, 2f, 22f), new Vector3(14f, 4f, 1f), arena, WallLayer);
        Box(root, "Cover Block", new Vector3(-10f, 0.75f, 2f), new Vector3(2f, 1.5f, 4f), arena, WallLayer);
        Box(root, "Cover Block", new Vector3(10f, 0.75f, 2f), new Vector3(2f, 1.5f, 4f), arena, WallLayer);
        // Perimeter keeps knocked-back creatures in the arena.
        for (int i = 0; i < 4; i++)
        {
            var dir = Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward;
            // Tall: slams throw creatures high and sideways.
            var size = i % 2 == 0 ? new Vector3(62f, 24f, 1f) : new Vector3(1f, 24f, 62f);
            Box(root, "Perimeter", dir * 30.5f + Vector3.up * 12f, size, arena, WallLayer);
        }

        var rack = new GameObject("Weapons").transform; rack.SetParent(root, false);
        string[] weapons = { "Spear", "Greatsword", "Chainsaw", "Boomerang", "BlastCore" };
        for (int i = 0; i < weapons.Length; i++)
            Spawn(weapons[i], rack, new Vector3(-6f + i * 3f, 0.6f, -20f), null);
        // Two wild Lanceflies of fixed, opposite polarity, off to the sides of the skirmish.
        Spawn("Spear", rack, new Vector3(-18f, 1.6f, 0f), CreaturePolarity.Light).name = "Wild Lancefly Light";
        Spawn("Spear", rack, new Vector3(18f, 1.6f, 0f), CreaturePolarity.Dark).name = "Wild Lancefly Dark";
        // A wild Bonemaul between the rack and the skirmish; it leaps at the crowd once it notices it.
        Spawn("Greatsword", rack, new Vector3(0f, 0.1f, -4f), null).name = "Wild Bonemaul";
        // Sawjaw food: one standalone linkage per side, and a Dark sawjaw that goes for the Light one.
        Spawn("AsuraLinkage", Squads(root), new Vector3(-22f, 0f, 20f), CreaturePolarity.Light).name = "Linkage Light";
        Spawn("AsuraLinkage", Squads(root), new Vector3(22f, 0f, 20f), CreaturePolarity.Dark).name = "Linkage Dark";
        Spawn("Chainsaw", rack, new Vector3(10f, 0.3f, -8f), CreaturePolarity.Dark).name = "Wild Sawjaw Dark";
        // Scavcrow food: one rolling bomber per side, and a wild crow gliding over the middle.
        Spawn("RollingAsura", Squads(root), new Vector3(-12f, 0.5f, 15f), CreaturePolarity.Light).name = "Rolling Light";
        Spawn("RollingAsura", Squads(root), new Vector3(12f, 0.5f, 15f), CreaturePolarity.Dark).name = "Rolling Dark";
        Spawn("Boomerang", rack, new Vector3(0f, 2.5f, 4f), null).name = "Wild Scavcrow";

        var squads = Squads(root);
        foreach (var polarity in new[] { CreaturePolarity.Light, CreaturePolarity.Dark })
        {
            float side = polarity == CreaturePolarity.Light ? -1f : 1f;
            var face = Quaternion.LookRotation(Vector3.right * -side);
            for (int i = 0; i < 3; i++)
                Spawn("MeleeAsura", squads, new Vector3(side * 9f, 0.5f, 8f + i * 3f), polarity, face).name = "Melee " + polarity + " " + (i + 1);
            Spawn("RangedAsura", squads, new Vector3(side * 15f, 0.5f, 12f), polarity, face).name = "Ranged " + polarity;
        }

        var effects = root.gameObject.AddComponent<AsuraPrototypeEffects>();
        var so = new SerializedObject(effects);
        so.FindProperty("explosionMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Creatures/Asura/Explosion.mat");
        so.ApplyModifiedPropertiesWithoutUndo();

        var player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath), scene);
        var controller = player.GetComponentInChildren<SmoothFirstPersonController>(true);
        Transform body = controller != null ? controller.transform : player.transform;
        body.position = new Vector3(0f, 1.5f, -25f);
        Transform orientation = body.Find("Orientation");
        if (orientation != null) orientation.rotation = Quaternion.identity;
    }

    private static Transform Squads(Transform root)
    {
        var existing = root.Find("Asura");
        if (existing != null) return existing;
        var squads = new GameObject("Asura").transform;
        squads.SetParent(root, false);
        return squads;
    }

    private static GameObject Spawn(string prefab, Transform parent, Vector3 position, CreaturePolarity? polarity, Quaternion? rotation = null)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/" + prefab + ".prefab");
        if (asset == null) throw new InvalidOperationException("Missing prefab " + prefab);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
        go.transform.localPosition = position;
        if (rotation.HasValue) go.transform.localRotation = rotation.Value;
        if (polarity.HasValue)
        {
            var so = new SerializedObject(go.GetComponent<Creature>());
            so.FindProperty("initialPolarity").enumValueIndex = (int)polarity.Value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        return go;
    }

    private static void Box(Transform parent, string name, Vector3 position, Vector3 scale, Material material, int layer)
    {
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name; box.layer = layer; box.transform.SetParent(parent, false);
        box.transform.localPosition = position; box.transform.localScale = scale;
        box.GetComponent<Renderer>().sharedMaterial = material;
    }

    /// <summary>Copies the Wwise bootstrap object from Scene_Yoyo, read-only, so weapon sounds initialise.</summary>
    private static void CopyWwise(Scene scene)
    {
        Scene source = SceneManager.GetSceneByPath(AsuraPrototypeSetup.Yoyo);
        bool opened = !source.isLoaded;
        if (opened) source = EditorSceneManager.OpenScene(AsuraPrototypeSetup.Yoyo, OpenSceneMode.Additive);
        try
        {
            var audio = source.GetRootGameObjects().FirstOrDefault(g => g.name == "WwiseGlobal");
            if (audio == null) return;
            var copy = Object.Instantiate(audio); copy.name = "WwiseGlobal";
            SceneManager.MoveGameObjectToScene(copy, scene);
        }
        finally { if (opened) EditorSceneManager.CloseScene(source, true); }
    }
}
