using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Area D of Scene_Tutorial, the Tutorial Hollow (Docs/LevelDesign/TutorialHollow.md). The terrain is the
/// "Tutorial AI Layout" layer (Assets/Terrain/Layers/Scene_Tutorial/TutorialHollow.layer.json); this places the
/// creatures, hint zones and lights under the scene root "Tutorial Hollow Contents", replacing an existing one.
/// Positions are world metres. Creatures are put on the ground found by raycasts on the Ground layer.
/// </summary>
public static class TutorialHollowSetup
{
    private const string RootName = "Tutorial Hollow Contents";
    private const string ShroomPath = "Assets/Prefabs/Creatures/Traversal/BounceShroom.prefab";
    private const string ParachutePath = "Assets/Prefabs/Creatures/CaveParachute.prefab";
    private const string TreePath = "Assets/Prefabs/Creatures/MushroomTree.prefab";
    private const string MothPath = "Assets/Prefabs/Creatures/LightEcology/LightMoth.prefab";
    private const string BugPath = "Assets/Prefabs/Creatures/CeilingBatBug.prefab";
    private const string GeckoPath = "Assets/Prefabs/Creatures/SkateGecko/GiantSkateGecko.prefab";
    private const string ThiefPath = ThiefSwiftSetup.PrefabPath;
    private const string LayerJson = "Assets/Terrain/Layers/Scene_Tutorial/TutorialHollow.layer.json";

    /// <summary>Hollow shrooms: a pad throws the player ≈ 10.6 m up (one 6.5 m step with spare height) and never ages out.</summary>
    public const float ShroomLaunch = 24f;
    /// <summary>Static grove trees: a 2 m cap that throws ≈ 3.3 m; a first coral bounce that reaches no island.</summary>
    public const float GroveTreeLaunch = 14f;

    [MenuItem("Tools/Capstone/Tutorial Cave/Hollow (Area D)/Import Hollow Terrain Layer")]
    public static void ImportTerrain()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
        Debug.Log(LevelLayerTools.ImportJsonIntoOpenScene(LayerJson));
    }

    [MenuItem("Tools/Capstone/Tutorial Cave/Hollow (Area D)/Add Hollow Contents (Open Scene)")]
    public static void AddContentsMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
        Scene scene = SceneManager.GetActiveScene();
        AddContents(scene);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    public static string AddContents(Scene scene)
    {
        Physics.SyncTransforms();
        // Placement raycasts need the terrain's colliders; after a script reload the preview may not be built yet.
        if (!Physics.Raycast(new Vector3(6f, 0f, -86f), Vector3.down, 12f, 1 << 7, QueryTriggerInteraction.Ignore))
            throw new InvalidOperationException("The Hollow terrain has no colliders yet: run Import Hollow Terrain Layer first (it rebuilds the preview).");
        foreach (GameObject r in scene.GetRootGameObjects())
            if (r.name == RootName) UnityEngine.Object.DestroyImmediate(r);
        var root = new GameObject(RootName).transform;
        SceneManager.MoveGameObjectToScene(root.gameObject, scene);
        int missing = 0;

        // D0: parachute nook at the overlook. A shroom beside the jellies: carrying both means a slot switch,
        // so the jelly is usually worn when the player steps off.
        var nook = Group(root, "D0 Overlook Nook");
        Parachute(nook, new Vector3(44.6f, 10.2f, -63.2f), 2.5f);
        Parachute(nook, new Vector3(45.6f, 10.7f, -64.8f), 2.5f);
        Parachute(nook, new Vector3(44.2f, 11.1f, -66.0f), 2.5f);
        missing += Shroom(nook, new Vector3(45.6f, 8f, -63.6f), 20f);

        // D1: the floor. Supply of shrooms around the mesa, a low parachute school, three static coral trees.
        var floor = Group(root, "D1 Floor");
        missing += Shroom(floor, new Vector3(14.5f, -12f, -77f), 0f); // beside the D4 terrace
        missing += Shroom(floor, new Vector3(14f, -12f, -95f), 70f);
        missing += Shroom(floor, new Vector3(-4f, -12f, -79f), 140f);
        missing += Shroom(floor, new Vector3(21f, -12f, -69f), 200f);
        missing += Shroom(floor, new Vector3(1f, -12f, -68f), 260f);
        missing += Shroom(floor, new Vector3(-6f, -12f, -106f), 320f);
        Parachute(floor, new Vector3(12f, -9f, -66f), 6f);
        Parachute(floor, new Vector3(13.2f, -8.8f, -64.6f), 6f);
        Parachute(floor, new Vector3(11f, -8.4f, -64.2f), 6f);
        missing += GroveTree(floor, new Vector3(29f, -12f, -61f));
        missing += GroveTree(floor, new Vector3(26f, -12f, -104f));
        missing += GroveTree(floor, new Vector3(-18f, -12f, -70f));

        // D7 grove island (round 4, owner: the column alone led nowhere): a bigger island joined to the column's shelf,
        // with shrooms, a coral tree and fungus. Reached by riding a BatBug up the column, or by a pad from D4. From it a
        // pad plus a worn glide reaches D5: a second way to the exit.
        var shelf = Group(root, "D7 Grove Island");
        missing += Shroom(shelf, new Vector3(24.6f, 3.5f, -84.6f), 90f);
        missing += Shroom(shelf, new Vector3(20f, 3.5f, -93f), 210f);
        missing += Shroom(shelf, new Vector3(17.8f, 3.5f, -90.2f), 330f);
        missing += GroveTree(shelf, new Vector3(23.5f, 3.5f, -93.5f));
        Decor(shelf, "Mushrooms_0", new Vector3(26.5f, 3.5f, -91.5f), 40f, 0.45f, false);
        Decor(shelf, "Fronds_2", new Vector3(18.5f, 3.5f, -93.8f), 160f, 0.4f, false);
        Parachute(shelf, new Vector3(21f, 5.5f, -92f), 2.5f); // a jelly on the grove, so its pad + glide to D5 needs no carrying (playtest 3)

        // Gecko pocket under the overlook, where the player lands: a Skate Gecko. Cornered in the pocket it can be caught
        // (LMB); put away it goes under the feet and the player skates. The obvious worn effect, met first.
        var gecko = Group(root, "Gecko Pocket");
        bool geckoGround = Ground(new Vector3(46f, -12f, -72f), out Vector3 geckoAt);
        if (!geckoGround) missing++;
        Instance(gecko, GeckoPath, geckoAt + Vector3.up * 0.3f, 270f);

        // D5: a Thief Swift. The one place in the tutorial where something takes from the player: soon after they land on
        // D5 it snatches a random carried creature (hand or body) and sits on it at the island's far edge. Taken back by
        // picking it up, poking the thief (LMB) or hitting it with a throw. It never eats it, so nothing is lost.
        var thief = Group(root, "D5 Thief Swift");
        if (!Ground(new Vector3(-9.5f, 2.5f, -97.5f), out Vector3 thiefAt)) missing++;
        GameObject swift = Instance(thief, ThiefPath, thiefAt + Vector3.up * 0.05f, 45f);
        // Once only here (playtest 2): a second theft after a failed D5 -> D6 try turned the lesson into a chore.
        var swiftSettings = new SerializedObject(swift.GetComponent<ThiefSwift>());
        swiftSettings.FindProperty("theftLimit").intValue = 1;
        swiftSettings.ApplyModifiedPropertiesWithoutUndo();

        // D7 column: a Ceiling BatBug colony. Hold LMB on one (with an empty hand) to grip it and ride it up the
        // column; Space jumps off onto the shelf cache. Kept below the roof, so it never reaches the exit.
        missing += BatBugColony(root, scene);

        // Light Moths: two hover at the exit, two on D5's south side (where the exit is in view, out of the line between
        // the landing side and the thief's lip, so throws at the thief do not hit them). Carried, LMB lets one go to light.
        var moths = Group(root, "Light Moths");
        Instance(moths, MothPath, new Vector3(-30.5f, 5.9f, -96.5f), 0f);
        Instance(moths, MothPath, new Vector3(-31.4f, 6.3f, -99.5f), 90f);
        Instance(moths, MothPath, new Vector3(-10.5f, 3.9f, -101f), 180f);
        Instance(moths, MothPath, new Vector3(-7f, 4.1f, -101.5f), 270f);

        // Route lights (playtest 2: from D0 the route was dark silhouettes; point lights do not show on the contour
        // shader, glowing creatures do). Two jellies hover over G (they are ledge-shy, so they stay over it) and one
        // over D4; a moth on D4.
        var route = Group(root, "Route Glow Creatures");
        Parachute(route, new Vector3(17.5f, -2.8f, -74.5f), 2f);
        Parachute(route, new Vector3(19f, -2.2f, -73.2f), 2f);
        Parachute(route, new Vector3(6.5f, -2.5f, -86.5f), 2f);
        Instance(route, MothPath, new Vector3(4.5f, -3.5f, -84.5f), 0f);

        // Exit glow (round 3, owner: the old unlit glow stones were not creatures and looked ugly): glowing Scene_World
        // decor pieces (crystals, glow sacs; MAT_Decor_InnerGlow) at D6 and in the exit tunnel. Decoration only: no colliders.
        var glow = Group(root, "Exit Glow Decor");
        Decor(glow, "Crystals_1", new Vector3(-34.8f, 4f, -101.5f), 20f, 0.55f, false);
        Decor(glow, "Crystals_3", new Vector3(-34.5f, 4f, -94.8f), 140f, 0.45f, false);
        Decor(glow, "GlowSacs_2", new Vector3(-36.5f, 4f, -98f), 0f, 0.4f, false);
        Decor(glow, "GlowSacs_0", new Vector3(-40.5f, 9.5f, -98.6f), 60f, 0.4f, false);
        Decor(glow, "Crystals_2", new Vector3(-43.6f, 11.6f, -94.4f), 200f, 0.4f, false);
        Decor(glow, "GlowSacs_4", new Vector3(-45.5f, 14f, -86f), 110f, 0.4f, false);

        // Cave decor (Scene_World's WorldDecor pieces) along the walls, off the routes: a lived-in, less boxy floor.
        var decor = Group(root, "Hollow Decor");
        Decor(decor, "Fronds_0", new Vector3(-27f, -12f, -75f), 30f, 0.8f, true);
        Decor(decor, "Mushrooms_3", new Vector3(-24f, -12f, -111f), 80f, 0.8f, true);
        Decor(decor, "Polyps_2", new Vector3(37f, -12f, -111f), 150f, 0.8f, true);
        Decor(decor, "Fronds_4", new Vector3(-21f, -12f, -56f), 200f, 0.7f, true);
        Decor(decor, "Mushrooms_0", new Vector3(36f, -12f, -80f), 250f, 0.7f, true);
        Decor(decor, "Polyps_0", new Vector3(8f, -12f, -113f), 310f, 0.7f, true);
        Decor(decor, "GlowSacs_1", new Vector3(-29f, -12f, -91f), 10f, 0.6f, true);
        Decor(decor, "CavePebbles_3", new Vector3(16f, -12f, -108f), 90f, 0.8f, true);
        // Island tops (round 4): fungus and fronds so the islands read as places, not blocks. No colliders.
        Decor(decor, "Fronds_3", new Vector3(-4.5f, 3f, -99.5f), 70f, 0.4f, false);
        Decor(decor, "Mushrooms_3", new Vector3(9.5f, -5f, -89f), 200f, 0.4f, false);
        Decor(decor, "Polyps_1", new Vector3(18.5f, -5f, -72.5f), 120f, 0.35f, false);
        Decor(decor, "GlowSacs_3", new Vector3(0f, 1f, -104f), 0f, 0.35f, false);
        // A glow sac on D5's north rim, seen from stepping stone 3, so the overhanging wall reads as "the top is the goal".
        Decor(decor, "GlowSacs_5", new Vector3(-6.8f, 2.7f, -90.8f), 0f, 0.35f, false);

        // Hints (round 3, owner): the Hollow teaches pick up, use, switching and worn (passive) effects; moving, jumping and
        // running are taught before it. Every sign is kept once written (it never scatters while the player is near) and
        // each zone is large, so a sign is not missed. Same droplet signs (ControlHintZone prefab) as areas A and B.
        var hints = Group(root, "Hints");
        // D0: the first creatures of the Hollow. Pick up a jelly from the nook, then the wheel to carry the shroom too;
        // at the lip, the inventory sign says a put-away creature still works (the worn jelly glides).
        Vector3 d0 = new Vector3(41f, 10f, -60f);
        Keep(ControlHintSetup.Create(hints, "D0 Hints (pick up, switch)", d0, Quaternion.identity, new Vector3(18f, 9f, 26f),
            new ControlHintZone.Hint { glyph = "mouse:right|PICK UP", localPosition = new Vector3(3.5f, 1.9f, -0.6f), readerYaw = 180f, letterHeight = 0.34f },
            new ControlHintZone.Hint { glyph = "inventory mouse:wheel", localPosition = new Vector3(38.07f, 12.3f, -64.26f) - d0, readerYaw = 202f, letterHeight = 0.32f }));
        // The worn sign has its own small zone at D0's west lip (playtest 3: in the D0 zone it was written on arrival, before
        // any pick-up). It is read while standing at the edge, about to step off with a jelly put away.
        Vector3 lip = new Vector3(35.5f, 10f, -57f);
        Keep(ControlHintSetup.Create(hints, "D0 Lip Hint (worn)", lip, Quaternion.identity, new Vector3(4f, 6f, 10f),
            new ControlHintZone.Hint { glyph = "inventory|WORN CREATURES STILL WORK", localPosition = new Vector3(-5f, 1f, 0f), readerYaw = 270f, letterHeight = 0.3f }));
        // The landing floor under D0: pick up a shroom, use it (LMB) for a pad. The pillar stair back up to D0 ends in a
        // pad jump, and D4 needs one, so the use is needed right away.
        Vector3 landing = new Vector3(25f, -8f, -62f);
        Keep(ControlHintSetup.Create(hints, "Floor Hints (pick up, use)", landing, Quaternion.identity, new Vector3(36f, 12f, 28f),
            new ControlHintZone.Hint { glyph = "mouse:right|PICK UP", localPosition = new Vector3(24.5f, -9.3f, -68.5f) - landing, readerYaw = 270f, letterHeight = 0.34f },
            new ControlHintZone.Hint { glyph = "mouse:left|USE", localPosition = new Vector3(24.5f, -9.3f, -64f) - landing, readerYaw = 270f, letterHeight = 0.34f }));
        Keep(ControlHintSetup.Create(hints, "D4 Hint (throw)", new Vector3(7f, -3f, -86f), Quaternion.identity, new Vector3(20f, 8f, 20f),
            new ControlHintZone.Hint { glyph = "mouse:right|HOLD", localPosition = new Vector3(-5.5f, 0f, 2.5f), readerYaw = 235f, letterHeight = 0.32f }));
        // The Area B zone was moved into chamber 2, where its signs ended up under the floor; the Hollow's signs above
        // take over its pick-up / interact job. It is switched off, not deleted.
        GameObject strayB = GameObject.Find("Tutorial Contents/Area B Hints (pick up, interact)");
        if (strayB != null && strayB.transform.position.z < -15f) strayB.SetActive(false);

        // Lights: the exit is the brightest thing in the cavern.
        var lights = Group(root, "Lights");
        Light(lights, "D6 Exit Key", new Vector3(-30f, 8.5f, -98f), new Color(1f, 0.8f, 0.55f), 20f, 6f);
        Light(lights, "D6 Lip", new Vector3(-28.2f, 4.9f, -98f), new Color(1f, 0.72f, 0.45f), 6f, 3f);
        Light(lights, "D6 Crystals", new Vector3(-35.5f, 6.5f, -98f), new Color(0.75f, 0.85f, 1f), 9f, 2.2f);
        Light(lights, "Exit Tunnel Sacs", new Vector3(-42f, 11.5f, -95f), new Color(0.75f, 0.85f, 1f), 8f, 1.8f);
        Light(lights, "Pillar Stair", new Vector3(24f, -2f, -55f), new Color(1f, 0.82f, 0.62f), 14f, 1.4f);
        Light(lights, "Exit Tunnel Daylight", new Vector3(-44f, 20f, -70f), new Color(0.95f, 0.97f, 1f), 22f, 3f);
        Light(lights, "D4 Mesa", new Vector3(6f, 0f, -86f), new Color(0.6f, 0.75f, 1f), 16f, 2f);
        Light(lights, "D5 Island", new Vector3(-8f, 8f, -96f), new Color(0.6f, 0.75f, 1f), 16f, 2f);
        Light(lights, "D7 Grove", new Vector3(22f, 7.5f, -90f), new Color(0.65f, 0.8f, 1f), 11f, 1.5f);
        Light(lights, "D1 Grove", new Vector3(20f, -5f, -72f), new Color(1f, 0.75f, 0.55f), 28f, 1.6f);
        Light(lights, "D0 Overlook", new Vector3(40f, 13f, -55f), new Color(1f, 0.85f, 0.7f), 14f, 1.5f);
        Light(lights, "Nook", new Vector3(45f, 12.2f, -64.5f), new Color(0.6f, 0.8f, 1f), 7f, 1.2f);
        Light(lights, "Gecko Pocket", new Vector3(45f, -8.5f, -72f), new Color(1f, 0.8f, 0.6f), 9f, 1.6f);
        Light(lights, "G Glide Island", new Vector3(18f, -2f, -74f), new Color(0.6f, 0.75f, 1f), 10f, 1.8f);

        return $"Tutorial Hollow contents placed ({missing} without ground below).";
    }

    /// <summary>
    /// A BatBug habitat round the D7 column (x 22…32, y -14…5, z -92…-80) and five adults on the column
    /// between 2 and 11 m above the floor. Their life cycle (eggs, replacements) is the habitat's own.
    /// </summary>
    private static int BatBugColony(Transform root, Scene scene)
    {
        var group = Group(root, "D7 Column BatBugs");
        group.position = new Vector3(27f, -4.5f, -86f);
        var habitat = group.gameObject.AddComponent<CeilingBatBugHabitat>();
        foreach (GameObject r in scene.GetRootGameObjects())
            if (habitat.world == null) habitat.world = r.GetComponentInChildren<ProceduralWorld>();
        habitat.bugPrefab = AssetDatabase.LoadAssetAtPath<CeilingBatBug>(BugPath);
        habitat.eggPrefab = AssetDatabase.LoadAssetAtPath<CeilingBatBugEgg>("Assets/Prefabs/Creatures/CeilingBatBugEgg.prefab");
        habitat.localBounds = new Bounds(Vector3.zero, new Vector3(10f, 19f, 12f));
        habitat.roamRadius = 6f;
        habitat.sensingRadius = 6f;
        habitat.localLivingLimit = 5;
        habitat.lifetime = new Vector2(150f, 210f); // longer than the default 55–75 s: the tutorial colony should stay steady
        EditorUtility.SetDirty(habitat);

        int missing = 0;
        Vector3[] starts = { new Vector3(21f, -10f, -85.5f), new Vector3(21f, -6f, -86.5f), new Vector3(21f, -2f, -86f),
                             new Vector3(28f, -8f, -79f), new Vector3(28f, -4f, -93f) };
        Vector3[] towards = { Vector3.right, Vector3.right, Vector3.right, Vector3.back, Vector3.forward };
        for (int i = 0; i < starts.Length; i++)
        {
            if (!Physics.Raycast(starts[i], towards[i], out RaycastHit hit, 20f, 1 << 7, QueryTriggerInteraction.Ignore)) { missing++; continue; }
            var go = Instance(group, BugPath, hit.point, 0f);
            go.name = "BatBug " + (i + 1);
            Vector3 heading = Vector3.ProjectOnPlane(Vector3.up, hit.normal).normalized;
            go.transform.SetPositionAndRotation(hit.point + hit.normal * 0.23f, Quaternion.LookRotation(heading, hit.normal));
            var life = go.GetComponent<CeilingBatBugLife>();
            if (life == null) life = go.AddComponent<CeilingBatBugLife>();
            life.InitializeAdult(habitat, habitat.Home, 120f + i * 18f, 1201 + i * 17);
            EditorUtility.SetDirty(life);
            PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(life);
        }
        return missing;
    }

    /// <summary>A Scene_World decor piece (Assets/Prefabs/WorldDecor/Decor_{kind}) on the ground below near, scaled.
    /// Without solid, its collider is switched off (pure decoration, never in the way of a landing).</summary>
    private static void Decor(Transform parent, string kind, Vector3 near, float yaw, float scale, bool solid)
    {
        Ground(near, out Vector3 at);
        var go = Instance(parent, "Assets/Prefabs/WorldDecor/Decor_" + kind + ".prefab", at, yaw);
        go.transform.localScale = Vector3.one * scale;
        if (!solid)
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) { c.enabled = false; PrefabUtility.RecordPrefabInstancePropertyModifications(c); }
        PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
    }

    /// <summary>Tutorial Hollow signs stay once written (ControlHintZone.Hint.keepWritten).</summary>
    private static void Keep(ControlHintZone zone)
    {
        foreach (ControlHintZone.Hint hint in zone.Hints) hint.keepWritten = true;
        EditorUtility.SetDirty(zone);
        PrefabUtility.RecordPrefabInstancePropertyModifications(zone);
    }

    private static Transform Group(Transform parent, string name)
    {
        var g = new GameObject(name).transform;
        g.SetParent(parent, false);
        return g;
    }

    private static GameObject Instance(Transform parent, string path, Vector3 position, float yaw)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) throw new InvalidOperationException("Missing " + path + ".");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        return go;
    }

    /// <summary>A Cave Parachute kept near where it is placed (homeRadius, m) until the player first carries it (playtest 3: placed jellies drifted away).</summary>
    private static void Parachute(Transform parent, Vector3 position, float leash)
    {
        var go = Instance(parent, ParachutePath, position, 0f);
        var so = new SerializedObject(go.GetComponent<CaveParachute>());
        so.FindProperty("homeRadius").floatValue = leash;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static int Shroom(Transform parent, Vector3 near, float yaw)
    {
        bool found = Ground(near, out Vector3 ground);
        var go = Instance(parent, ShroomPath, ground + Vector3.up * 0.3f, yaw);
        var shroom = go.GetComponent<BounceShroom>();
        var so = new SerializedObject(shroom);
        so.FindProperty("ageRate").floatValue = 0f; // no dying of old age mid-tutorial
        so.ApplyModifiedPropertiesWithoutUndo();
        SetLaunch(go, ShroomLaunch);
        return found ? 0 : 1;
    }

    private static int GroveTree(Transform parent, Vector3 near)
    {
        bool found = Ground(near, out Vector3 ground);
        var go = Instance(parent, TreePath, ground - Vector3.up * 0.1f, 0f);
        var tree = go.GetComponent<MushroomTree>();
        var so = new SerializedObject(tree);
        so.FindProperty("isStatic").boolValue = true;
        so.ApplyModifiedPropertiesWithoutUndo();
        tree.Configure(2f, 1.6f, true, 1f);
        EditorUtility.SetDirty(tree);
        PrefabUtility.RecordPrefabInstancePropertyModifications(tree);
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) PrefabUtility.RecordPrefabInstancePropertyModifications(t);
        SetLaunch(go, GroveTreeLaunch);
        return found ? 0 : 1;
    }

    private static void SetLaunch(GameObject go, float speed)
    {
        foreach (BouncySurface surface in go.GetComponentsInChildren<BouncySurface>(true))
        {
            var so = new SerializedObject(surface);
            so.FindProperty("launchSpeed").floatValue = speed;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static bool Ground(Vector3 near, out Vector3 point)
    {
        if (Physics.Raycast(near + Vector3.up * 2.5f, Vector3.down, out RaycastHit hit, 8f, 1 << 7, QueryTriggerInteraction.Ignore))
        {
            point = hit.point;
            return true;
        }
        Debug.LogWarning($"Tutorial Hollow: no ground under {near}; placed at the planned height.");
        point = near;
        return false;
    }

    private static void Light(Transform parent, string name, Vector3 position, Color color, float range, float intensity)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        var light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.range = range;
        light.intensity = intensity;
        light.shadows = LightShadows.None;
    }
}
