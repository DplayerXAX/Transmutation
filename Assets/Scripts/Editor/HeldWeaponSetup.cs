using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class HeldWeaponSetup
{
    private const string Folder = "Assets/Prefabs/Creatures/Asura";

    [MenuItem("Tools/Creatures/Asura/Create Held Weapons")]
    public static void CreateAndPlace()
    {
        CreateAssets();
        Scene scene = EditorSceneManager.OpenScene(AsuraPrototypeSetup.Yoyo, OpenSceneMode.Single);
        GameObject root = GameObject.Find(AsuraPrototypeSetup.RootName);
        if (root == null) throw new System.InvalidOperationException("Create the Asura prototype scene first.");
        Place(scene, root.transform);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
    }

    public static void CreateAssets()
    {
        Create<Spear>("Spear", Color.gray);
        if (!HasLanceflyBody()) BuildLanceflyBody();
        Create<Greatsword>("Greatsword", Color.gray);
        if (!HasBonemaulBody()) BuildBonemaulBody();
        CreateChainsaw();
        if (!HasSawjawBody()) BuildSawjawBody();
        CreateBoomerang();
        if (!HasScavcrowBody()) BuildScavcrowBody();
    }

    public static void Place(Scene scene, Transform parent)
    {
        PlaceOne(scene, parent, "Spear", new Vector3(-14.5f, 0.5f, -13.3f));
        PlaceOne(scene, parent, "Greatsword", new Vector3(-13f, 0.5f, -13.3f));
        PlaceOne(scene, parent, "Chainsaw", parent.Find("Greatsword").localPosition + Vector3.right * 1.5f);
        PlaceOne(scene, parent, "Boomerang", parent.Find("Greatsword").localPosition + Vector3.right * 3f);
    }

    private static void PlaceOne(Scene scene, Transform parent, string name, Vector3 localPosition)
    {
        if (parent.Find(name) != null) return;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/" + name + ".prefab");
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        instance.name = name;
        instance.transform.SetParent(parent, false);
        instance.transform.localPosition = localPosition;
    }

    private static void CreateBoomerang()
    {
        string path = Folder + "/Boomerang.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) return;
        var root = new GameObject("Boomerang");
        try
        {
            root.SetActive(false);
            root.AddComponent<Rigidbody>().collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            root.AddComponent<SphereCollider>().radius = 0.35f;
            root.AddComponent<Boomerang>();
            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            var material = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Greatsword Material.mat");
            for (int side = -1; side <= 1; side += 2)
            {
                var arm = GameObject.CreatePrimitive(PrimitiveType.Cube);
                arm.name = "Wing";
                arm.transform.SetParent(visual, false);
                arm.transform.localPosition = new Vector3(side * 0.20f, 0f, 0.1f);
                arm.transform.localRotation = Quaternion.Euler(0f, side * -35f, 0f);
                arm.transform.localScale = new Vector3(0.55f, 0.065f, 0.15f);
                Object.DestroyImmediate(arm.GetComponent<Collider>());
                arm.GetComponent<Renderer>().sharedMaterial = material;
            }
            var fields = new SerializedObject(root.GetComponent<Boomerang>());
            fields.FindProperty("initialPolarity").enumValueIndex = (int)CreaturePolarity.None;
            fields.ApplyModifiedPropertiesWithoutUndo();
            root.SetActive(true);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { Object.DestroyImmediate(root); }
    }

    private static void CreateChainsaw()
    {
        string path = Folder + "/Chainsaw.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) return;
        var root = new GameObject("Chainsaw");
        try
        {
            root.SetActive(false);
            root.AddComponent<Rigidbody>().collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            root.AddComponent<BoxCollider>().size = new Vector3(0.43f, 0.42f, 0.62f);
            var weapon = root.AddComponent<Chainsaw>();
            var metal = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Greatsword Material.mat");
            string pathOrange = Folder + "/Chainsaw Housing.mat";
            var orange = AssetDatabase.LoadAssetAtPath<Material>(pathOrange);
            if (orange == null)
            {
                orange = new Material(metal) { color = new Color(0.9f, 0.24f, 0.045f) };
                AssetDatabase.CreateAsset(orange, pathOrange);
            }
            void Part(string name, Vector3 position, Vector3 size, Material material, float tilt = 0f)
            {
                var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
                part.name = name;
                part.transform.SetParent(root.transform, false);
                part.transform.localPosition = position;
                part.transform.localRotation = Quaternion.Euler(tilt, 0f, 0f);
                part.transform.localScale = size;
                Object.DestroyImmediate(part.GetComponent<Collider>());
                part.GetComponent<Renderer>().sharedMaterial = material;
            }
            Part("Motor housing", Vector3.zero, new Vector3(0.43f, 0.42f, 0.62f), orange);
            Part("Grip", new Vector3(0f, 0.28f, -0.22f), new Vector3(0.1f, 0.1f, 0.48f), metal);
            Part("Grip support", new Vector3(0f, 0.15f, -0.42f), new Vector3(0.1f, 0.26f, 0.09f), metal);
            Part("Guide bar", Vector3.forward * 0.80f, new Vector3(0.085f, 0.19f, 1.13f), metal);
            for (int i = 0; i < 9; i++)
            {
                float z = 0.32f + i * 0.128f;
                Part("Upper tooth", new Vector3(0f, 0.104f, z), new Vector3(0.105f, 0.065f, 0.08f), metal, 35f);
                Part("Lower tooth", new Vector3(0f, -0.104f, z), new Vector3(0.105f, 0.065f, 0.08f), metal, -35f);
            }
            var tip = new GameObject("Blade tip").transform;
            tip.SetParent(root.transform, false);
            tip.localPosition = Vector3.forward * 1.37f;
            var settings = new SerializedObject(weapon);
            settings.FindProperty("bladeTip").objectReferenceValue = tip;
            settings.FindProperty("initialPolarity").enumValueIndex = (int)CreaturePolarity.None;
            settings.ApplyModifiedPropertiesWithoutUndo();
            root.SetActive(true);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { Object.DestroyImmediate(root); }
    }

    private static void Create<T>(string name, Color color) where T : Creature
    {
        string path = Folder + "/" + name + ".prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) return;
        var root = new GameObject(name);
        root.SetActive(false);
        var body = root.AddComponent<Rigidbody>();
        body.mass = 1f;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        root.AddComponent<SphereCollider>().radius = 0.25f;
        var weapon = root.AddComponent<T>();

        var settings = new SerializedObject(weapon);
        // The spear is a Lancefly creature that sides with Light or Dark; the greatsword stays neutral.
        settings.FindProperty("initialPolarity").enumValueIndex =
            (int)(weapon is Spear ? CreaturePolarity.Random : CreaturePolarity.None);
        settings.ApplyModifiedPropertiesWithoutUndo();
        var visual = GameObject.CreatePrimitive(weapon is Spear ? PrimitiveType.Cylinder : PrimitiveType.Cube);
        visual.name = "Blade";
        visual.transform.SetParent(root.transform, false);
        visual.transform.localPosition = new Vector3(0f, weapon is Spear ? 0.65f : 1.1f, 0f);
        visual.transform.localScale = weapon is Spear
            ? new Vector3(0.08f, 0.75f, 0.08f) : new Vector3(0.62f, 2.65f, 0.19f);
        Object.DestroyImmediate(visual.GetComponent<Collider>());
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
        string materialPath = Folder + "/" + name + " Material.mat";
        AssetDatabase.CreateAsset(material, materialPath);
        visual.GetComponent<Renderer>().sharedMaterial = material;
        root.SetActive(true);
        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
    }

    private const string LanceflyPath = Folder + "/Spear.prefab";

    private static bool HasLanceflyBody()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(LanceflyPath);
        return prefab == null || prefab.transform.Find("Blade/Head") != null;
    }

    /// <summary>
    /// Replaces the spear's stick with a dragonfly body. The "Blade" pivot is kept (Spear animates and tints it);
    /// its children run along local +Y (nose, lance first) with the back toward local -Z, matching Spear.Face.
    /// </summary>
    [MenuItem("Tools/Creatures/Asura/Rebuild Lancefly Body")]
    public static void BuildLanceflyBody()
    {
        var root = PrefabUtility.LoadPrefabContents(LanceflyPath);
        try
        {
            Transform old = root.transform.Find("Blade");
            Vector3 pivot = old != null ? old.localPosition : new Vector3(0f, 0.65f, 0f);
            var oldRenderer = old != null ? old.GetComponent<Renderer>() : null;
            Material shell = oldRenderer != null ? oldRenderer.sharedMaterial : null;
            if (old != null) Object.DestroyImmediate(old.gameObject);
            if (shell == null) shell = WeaponMaterial("Spear Material", new Color(0.3f, 0.33f, 0.38f));
            shell.SetColor("_BaseColor", new Color(0.3f, 0.33f, 0.38f));
            shell.SetFloat("_Smoothness", 0.45f);
            EditorUtility.SetDirty(shell);
            Material lance = WeaponMaterial("Lancefly Lance", new Color(0.78f, 0.8f, 0.84f), metallic: 0.85f, smoothness: 0.75f);
            Material eye = WeaponMaterial("Lancefly Eye", new Color(0.12f, 0.1f, 0.08f), smoothness: 0.9f, emission: true);
            Material wing = WeaponMaterial("Lancefly Wing", new Color(0.8f, 0.9f, 1f, 0.22f), smoothness: 0.8f, transparent: true);

            var blade = new GameObject("Blade").transform;
            blade.SetParent(root.transform, false);
            blade.localPosition = pivot;

            Part(blade, "Lance", PrimitiveType.Cylinder, new Vector3(0f, 0.56f, 0f), new Vector3(0.035f, 0.16f, 0.035f), lance);
            Part(blade, "Lance Tip", PrimitiveType.Sphere, new Vector3(0f, 0.75f, 0f), new Vector3(0.05f, 0.12f, 0.05f), lance);
            Part(blade, "Head", PrimitiveType.Sphere, new Vector3(0f, 0.36f, -0.01f), new Vector3(0.15f, 0.13f, 0.14f), shell);
            Part(blade, "Eye L", PrimitiveType.Sphere, new Vector3(-0.065f, 0.38f, -0.04f), new Vector3(0.09f, 0.1f, 0.09f), eye);
            Part(blade, "Eye R", PrimitiveType.Sphere, new Vector3(0.065f, 0.38f, -0.04f), new Vector3(0.09f, 0.1f, 0.09f), eye);
            Part(blade, "Thorax", PrimitiveType.Sphere, new Vector3(0f, 0.17f, -0.01f), new Vector3(0.15f, 0.26f, 0.17f), shell);
            float[] segmentY = { -0.02f, -0.22f, -0.4f, -0.57f };
            float[] segmentWidth = { 0.1f, 0.085f, 0.075f, 0.065f };
            for (int i = 0; i < segmentY.Length; i++)
                Part(blade, "Abdomen " + (i + 1), PrimitiveType.Capsule, new Vector3(0f, segmentY[i], 0f),
                    new Vector3(segmentWidth[i], i == 0 ? 0.11f : 0.1f, segmentWidth[i]), shell);
            Part(blade, "Tail", PrimitiveType.Sphere, new Vector3(0f, -0.71f, 0f), new Vector3(0.05f, 0.09f, 0.05f), shell);
            for (int side = -1; side <= 1; side += 2)
            {
                string s = side < 0 ? " L" : " R";
                Part(blade, "Cercus" + s, PrimitiveType.Cube, new Vector3(side * 0.03f, -0.78f, 0f), new Vector3(0.014f, 0.09f, 0.014f), shell,
                    Quaternion.Euler(0f, 0f, side * 20f));
                for (int leg = 0; leg < 3; leg++)
                    Part(blade, "Leg " + (leg + 1) + s, PrimitiveType.Cube, new Vector3(side * 0.05f, 0.25f - leg * 0.07f, 0.1f),
                        new Vector3(0.012f, 0.012f, 0.1f), shell, Quaternion.Euler(0f, side * 28f, 0f));
                Wing(blade, "Wing Fore" + s, side, 0.23f, 0.6f, 0.11f, wing);
                Wing(blade, "Wing Hind" + s, side, 0.11f, 0.56f, 0.13f, wing);
            }

            // Held like a lance: nose forward along the view, gripped behind the thorax.
            var grip = root.GetComponent<HoldGrip>();
            if (grip == null) grip = root.AddComponent<HoldGrip>();
            grip.gripPoint = pivot + new Vector3(0f, -0.3f, 0f);
            grip.heldEuler = new Vector3(90f, 0f, 0f);
            grip.followPitch = true;
            PrefabUtility.SaveAsPrefabAsset(root, LanceflyPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
    }

    private static void Wing(Transform blade, string name, int side, float y, float span, float chord, Material material)
    {
        // The pivot sits on the back; Spear flaps it about the body axis (local Y).
        var pivot = new GameObject(name).transform;
        pivot.SetParent(blade, false);
        pivot.localPosition = new Vector3(side * 0.05f, y, -0.07f);
        var sweep = Quaternion.Euler(0f, 0f, -side * 8f); // tips swept slightly back
        Part(pivot, "Membrane", PrimitiveType.Sphere, sweep * new Vector3(side * span * 0.5f, 0f, 0f), new Vector3(span, chord, 0.006f), material, sweep);
    }

    private static void Part(Transform parent, string name, PrimitiveType type, Vector3 position, Vector3 scale, Material material,
        Quaternion? rotation = null)
    {
        var part = GameObject.CreatePrimitive(type);
        part.name = name;
        Object.DestroyImmediate(part.GetComponent<Collider>());
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localRotation = rotation ?? Quaternion.identity;
        part.transform.localScale = scale;
        part.GetComponent<Renderer>().sharedMaterial = material;
    }

    private static Material WeaponMaterial(string name, Color color, float metallic = 0f, float smoothness = 0.4f,
        bool emission = false, bool transparent = false)
    {
        string path = Folder + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool created = material == null;
        if (created) material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name, enableInstancing = true };
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Smoothness", smoothness);
        if (emission)
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", Color.black); // Spear lights the eyes in its side's color.
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        if (transparent)
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = 3000;
        }
        if (created) AssetDatabase.CreateAsset(material, path);
        else EditorUtility.SetDirty(material);
        return material;
    }

    private const string BonemaulPath = Folder + "/Greatsword.prefab";

    private static bool HasBonemaulBody()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BonemaulPath);
        return prefab == null || prefab.transform.Find("Blade/Head") != null;
    }

    /// <summary>
    /// Replaces the greatsword's slab with a bone-plated beast. "Blade" stays the visual pivot, now at the tail where
    /// the hand grips it; the body runs forward along local +Z. Greatsword swings the pivot about X for its slams.
    /// </summary>
    [MenuItem("Tools/Creatures/Asura/Rebuild Bonemaul Body")]
    public static void BuildBonemaulBody()
    {
        var root = PrefabUtility.LoadPrefabContents(BonemaulPath);
        try
        {
            Transform old = root.transform.Find("Blade");
            var oldRenderer = old != null ? old.GetComponent<Renderer>() : null;
            Material bone = oldRenderer != null ? oldRenderer.sharedMaterial : null;
            if (old != null) Object.DestroyImmediate(old.gameObject);
            if (bone == null) bone = WeaponMaterial("Greatsword Material", Color.white);
            bone.SetColor("_BaseColor", new Color(0.86f, 0.82f, 0.7f));
            bone.SetFloat("_Smoothness", 0.25f);
            EditorUtility.SetDirty(bone);
            Material hide = WeaponMaterial("Bonemaul Hide", new Color(0.24f, 0.2f, 0.19f), smoothness: 0.2f);
            Material eye = WeaponMaterial("Bonemaul Eye", new Color(0.9f, 0.45f, 0.1f), smoothness: 0.8f, emission: true);
            eye.SetColor("_EmissionColor", new Color(0.9f, 0.4f, 0.08f) * 1.4f);
            EditorUtility.SetDirty(eye);

            // Add the body box before removing the old sphere: Greatsword requires a collider.
            var box = root.GetComponent<BoxCollider>();
            if (box == null) box = root.AddComponent<BoxCollider>();
            foreach (var sphere in root.GetComponents<SphereCollider>()) Object.DestroyImmediate(sphere);
            box.center = new Vector3(0f, 0.52f, -0.05f);
            box.size = new Vector3(1.2f, 1f, 2.2f);
            root.GetComponent<Rigidbody>().mass = 6f;
            var settings = new SerializedObject(root.GetComponent<Greatsword>());
            settings.FindProperty("maxHealth").floatValue = 220f;
            settings.ApplyModifiedPropertiesWithoutUndo();

            var pivot = new GameObject("Blade").transform;
            pivot.SetParent(root.transform, false);
            pivot.localPosition = new Vector3(0f, 0.55f, -0.95f);
            // The head first: the slam ring takes the first part's material.
            Part(pivot, "Head", PrimitiveType.Cube, new Vector3(0f, 0f, 1.72f), new Vector3(0.95f, 0.7f, 0.5f), bone);
            Part(pivot, "Brow", PrimitiveType.Cube, new Vector3(0f, 0.3f, 1.78f), new Vector3(1.05f, 0.16f, 0.42f), bone);
            Part(pivot, "Jaw", PrimitiveType.Cube, new Vector3(0f, -0.28f, 1.7f), new Vector3(0.7f, 0.2f, 0.4f), hide);
            for (int side = -1; side <= 1; side += 2)
            {
                string label = side < 0 ? " L" : " R";
                Part(pivot, "Tusk" + label, PrimitiveType.Capsule, new Vector3(side * 0.36f, -0.2f, 2.05f), new Vector3(0.1f, 0.22f, 0.1f), bone,
                    Quaternion.Euler(-40f, 0f, side * -18f));
                Part(pivot, "Horn" + label, PrimitiveType.Capsule, new Vector3(side * 0.42f, 0.42f, 1.62f), new Vector3(0.11f, 0.24f, 0.11f), bone,
                    Quaternion.Euler(-30f, 0f, side * -35f));
            }
            Part(pivot, "Eye L", PrimitiveType.Sphere, new Vector3(-0.3f, 0.12f, 1.98f), Vector3.one * 0.11f, eye);
            Part(pivot, "Eye R", PrimitiveType.Sphere, new Vector3(0.3f, 0.12f, 1.98f), Vector3.one * 0.11f, eye);
            Part(pivot, "Torso", PrimitiveType.Sphere, new Vector3(0f, 0f, 0.95f), new Vector3(1.15f, 0.85f, 1.45f), hide);
            Part(pivot, "Tail", PrimitiveType.Capsule, new Vector3(0f, -0.05f, 0.05f), new Vector3(0.26f, 0.3f, 0.26f), hide,
                Quaternion.Euler(90f, 0f, 0f));
            float[] plateZ = { 0.45f, 0.8f, 1.15f, 1.45f };
            float[] plateY = { 0.36f, 0.42f, 0.42f, 0.36f };
            float[] plateWidth = { 0.75f, 0.95f, 0.95f, 0.8f };
            for (int i = 0; i < plateZ.Length; i++)
            {
                Part(pivot, "Plate " + (i + 1), PrimitiveType.Cube, new Vector3(0f, plateY[i], plateZ[i]),
                    new Vector3(plateWidth[i], 0.12f, 0.34f), bone, Quaternion.Euler(-12f, 0f, 0f));
                Part(pivot, "Spike " + (i + 1), PrimitiveType.Cube, new Vector3(0f, plateY[i] + 0.12f, plateZ[i]),
                    new Vector3(0.09f, 0.2f, 0.09f), bone, Quaternion.Euler(-12f, 45f, 0f));
            }
            for (int side = -1; side <= 1; side += 2)
                foreach (float z in new[] { 0.5f, 1.35f })
                {
                    string label = (z < 1f ? "Hind" : "Fore") + (side < 0 ? " L" : " R");
                    Part(pivot, "Leg " + label, PrimitiveType.Cylinder, new Vector3(side * 0.48f, -0.4f, z), new Vector3(0.26f, 0.2f, 0.26f), hide);
                    Part(pivot, "Foot " + label, PrimitiveType.Cube, new Vector3(side * 0.48f, -0.58f, z + 0.04f), new Vector3(0.3f, 0.08f, 0.36f), bone);
                }

            // Held by the tail like a maul, head raised ahead of the player.
            var grip = root.GetComponent<HoldGrip>();
            if (grip == null) grip = root.AddComponent<HoldGrip>();
            grip.gripPoint = pivot.localPosition;
            grip.heldEuler = new Vector3(-35f, 0f, 0f);
            grip.followPitch = false;
            PrefabUtility.SaveAsPrefabAsset(root, BonemaulPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
    }

    private const string SawjawPath = Folder + "/Chainsaw.prefab";

    private static bool HasSawjawBody()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SawjawPath);
        return prefab == null || prefab.transform.Find("Head") != null;
    }

    /// <summary>
    /// Replaces the chainsaw's housing with a segmented worm whose jaw is the saw bar. "Blade tip" is kept: the drive
    /// pose plants it. Chainsaw runs the "Tooth*" children like a chain and lights the "Eye*" children.
    /// </summary>
    [MenuItem("Tools/Creatures/Asura/Rebuild Sawjaw Body")]
    public static void BuildSawjawBody()
    {
        var root = PrefabUtility.LoadPrefabContents(SawjawPath);
        try
        {
            for (int i = root.transform.childCount - 1; i >= 0; i--)
            {
                var child = root.transform.GetChild(i);
                if (child.name != "Blade tip") Object.DestroyImmediate(child.gameObject);
            }
            Material hide = WeaponMaterial("Chainsaw Housing", new Color(0.55f, 0.16f, 0.07f), smoothness: 0.35f);
            Material plate = WeaponMaterial("Sawjaw Plate", new Color(0.3f, 0.22f, 0.17f), smoothness: 0.3f);
            Material jaw = WeaponMaterial("Sawjaw Jaw", new Color(0.42f, 0.36f, 0.3f), metallic: 0.3f, smoothness: 0.45f);
            Material tooth = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Greatsword Material.mat");
            Material eye = WeaponMaterial("Lancefly Eye", new Color(0.12f, 0.1f, 0.08f), smoothness: 0.9f, emission: true);
            Transform t = root.transform;

            Part(t, "Head", PrimitiveType.Sphere, new Vector3(0f, 0f, 0.02f), new Vector3(0.46f, 0.4f, 0.58f), hide);
            Part(t, "Crest", PrimitiveType.Cube, new Vector3(0f, 0.18f, -0.02f), new Vector3(0.3f, 0.07f, 0.4f), plate);
            Part(t, "Saw Jaw", PrimitiveType.Cube, Vector3.forward * 0.8f, new Vector3(0.085f, 0.19f, 1.13f), jaw);
            for (int side = -1; side <= 1; side += 2)
            {
                string label = side < 0 ? " L" : " R";
                Part(t, "Mandible" + label, PrimitiveType.Cube, new Vector3(side * 0.13f, -0.02f, 0.36f), new Vector3(0.1f, 0.2f, 0.3f), plate,
                    Quaternion.Euler(0f, side * -15f, 0f));
                Part(t, "Eye Front" + label, PrimitiveType.Sphere, new Vector3(side * 0.1f, 0.14f, 0.27f), Vector3.one * 0.07f, eye);
                Part(t, "Eye Side" + label, PrimitiveType.Sphere, new Vector3(side * 0.18f, 0.08f, 0.2f), Vector3.one * 0.06f, eye);
            }
            for (int i = 0; i < 9; i++)
            {
                float z = 0.32f + i * 0.128f;
                Part(t, "Tooth Upper " + (i + 1), PrimitiveType.Cube, new Vector3(0f, 0.104f, z), new Vector3(0.105f, 0.065f, 0.08f), tooth,
                    Quaternion.Euler(35f, 0f, 0f));
                Part(t, "Tooth Lower " + (i + 1), PrimitiveType.Cube, new Vector3(0f, -0.104f, z), new Vector3(0.105f, 0.065f, 0.08f), tooth,
                    Quaternion.Euler(-35f, 0f, 0f));
            }
            // A short body: in the drive pose it trails up behind the planted jaw toward the player.
            float[] segmentZ = { -0.32f, -0.56f, -0.78f };
            float[] segmentY = { 0.03f, 0.06f, 0.09f };
            float[] segmentSize = { 0.4f, 0.34f, 0.27f };
            for (int i = 0; i < segmentZ.Length; i++)
            {
                float size = segmentSize[i];
                Part(t, "Segment " + (i + 1), PrimitiveType.Sphere, new Vector3(0f, segmentY[i], segmentZ[i]), new Vector3(size, size * 0.92f, size * 0.85f), hide);
                Part(t, "Plate " + (i + 1), PrimitiveType.Cube, new Vector3(0f, segmentY[i] + size * 0.42f, segmentZ[i]),
                    new Vector3(size * 0.8f, 0.05f, size * 0.5f), plate, Quaternion.Euler(-10f, 0f, 0f));
                for (int side = -1; side <= 1; side += 2)
                    Part(t, "Bristle " + (i + 1) + (side < 0 ? " L" : " R"), PrimitiveType.Cube,
                        new Vector3(side * size * 0.45f, segmentY[i] - size * 0.42f, segmentZ[i]), new Vector3(0.035f, 0.09f, 0.035f), plate,
                        Quaternion.Euler(0f, 0f, side * 25f));
            }
            Part(t, "Tail", PrimitiveType.Sphere, new Vector3(0f, 0.12f, -0.95f), new Vector3(0.16f, 0.15f, 0.2f), hide);

            var box = root.GetComponent<BoxCollider>();
            if (box != null) { box.center = new Vector3(0f, 0.02f, -0.25f); box.size = new Vector3(0.46f, 0.42f, 1.15f); }
            root.GetComponent<Rigidbody>().mass = 3f;
            // Carried (not driving): held by the tail, the whole worm and its jaw ahead. Driving uses its own pose.
            var grip = root.GetComponent<HoldGrip>();
            if (grip == null) grip = root.AddComponent<HoldGrip>();
            grip.gripPoint = new Vector3(0f, 0.12f, -0.95f);
            // Raised and angled up: PlayerCreatureCarrier pulls a held thing back toward the eye when a sphere of half its
            // length would touch the ground, and this worm is 2.4 m long.
            grip.heldEuler = new Vector3(-8f, 0f, 0f);
            grip.handNudge = new Vector3(0.25f, 0.25f, 0.1f);
            grip.followPitch = false;
            var settings = new SerializedObject(root.GetComponent<Chainsaw>());
            settings.FindProperty("maxHealth").floatValue = 160f;
            settings.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, SawjawPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
    }

    private const string ScavcrowPath = Folder + "/Boomerang.prefab";

    private static bool HasScavcrowBody()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ScavcrowPath);
        return prefab == null || prefab.transform.Find("Visual/Head") != null;
    }

    /// <summary>
    /// Replaces the boomerang's two bone slats with a black scavenger crow whose bone-edged wings, spread, make the
    /// boomerang's V. Everything sits under "Visual", which Boomerang spins in a throw; it flaps "Wing L" and "Wing R".
    /// </summary>
    [MenuItem("Tools/Creatures/Asura/Rebuild Scavcrow Body")]
    public static void BuildScavcrowBody()
    {
        var root = PrefabUtility.LoadPrefabContents(ScavcrowPath);
        try
        {
            Transform visual = root.transform.Find("Visual");
            if (visual == null) { visual = new GameObject("Visual").transform; visual.SetParent(root.transform, false); }
            for (int i = visual.childCount - 1; i >= 0; i--) Object.DestroyImmediate(visual.GetChild(i).gameObject);
            Material feather = WeaponMaterial("Scavcrow Feather", new Color(0.07f, 0.065f, 0.085f), smoothness: 0.55f);
            Material bone = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Greatsword Material.mat");
            Material eye = WeaponMaterial("Scavcrow Eye", new Color(1f, 0.62f, 0.1f), smoothness: 0.9f, emission: true);
            eye.SetColor("_EmissionColor", new Color(1f, 0.55f, 0.08f) * 1.5f);
            EditorUtility.SetDirty(eye);
            Transform t = visual;

            Part(t, "Body", PrimitiveType.Sphere, Vector3.zero, new Vector3(0.22f, 0.2f, 0.42f), feather);
            Part(t, "Chest", PrimitiveType.Sphere, new Vector3(0f, -0.02f, 0.12f), new Vector3(0.2f, 0.18f, 0.22f), feather);
            Part(t, "Head", PrimitiveType.Sphere, new Vector3(0f, 0.06f, 0.27f), Vector3.one * 0.17f, feather);
            // A scrap of skull worn like a helmet: it lives off what the fights leave behind.
            Part(t, "Skull Plate", PrimitiveType.Cube, new Vector3(0f, 0.14f, 0.27f), new Vector3(0.13f, 0.03f, 0.14f), bone,
                Quaternion.Euler(-8f, 0f, 0f));
            Part(t, "Beak", PrimitiveType.Cube, new Vector3(0f, 0.04f, 0.4f), new Vector3(0.05f, 0.05f, 0.16f), bone, Quaternion.Euler(8f, 0f, 0f));
            Part(t, "Beak Hook", PrimitiveType.Cube, new Vector3(0f, 0.01f, 0.47f), new Vector3(0.04f, 0.06f, 0.035f), bone);
            for (int side = -1; side <= 1; side += 2)
            {
                string label = side < 0 ? " L" : " R";
                Part(t, "Eye" + label, PrimitiveType.Sphere, new Vector3(side * 0.075f, 0.085f, 0.32f), Vector3.one * 0.04f, eye);
                Part(t, "Leg" + label, PrimitiveType.Cube, new Vector3(side * 0.06f, -0.14f, 0.04f), new Vector3(0.03f, 0.1f, 0.03f), bone);
                for (int toe = -1; toe <= 1; toe++)
                    Part(t, "Talon" + label + " " + (toe + 2), PrimitiveType.Cube, new Vector3(side * 0.06f + toe * 0.025f, -0.19f, 0.07f),
                        new Vector3(0.018f, 0.018f, 0.08f), bone, Quaternion.Euler(30f, toe * 20f, 0f));
                // Wing pivot on the shoulder. Swept back 28 degrees, the spread wings are the boomerang's V.
                var wing = new GameObject("Wing" + label).transform;
                wing.SetParent(t, false);
                wing.localPosition = new Vector3(side * 0.09f, 0.04f, 0.04f);
                wing.localRotation = Quaternion.Euler(0f, side * 28f, 0f);
                Part(wing, "Bone Edge", PrimitiveType.Cube, new Vector3(side * 0.3f, 0f, 0.04f), new Vector3(0.6f, 0.035f, 0.06f), bone);
                Part(wing, "Membrane", PrimitiveType.Cube, new Vector3(side * 0.28f, -0.005f, -0.07f), new Vector3(0.54f, 0.018f, 0.2f), feather);
                for (int f = 0; f < 3; f++)
                    Part(wing, "Primary " + (f + 1), PrimitiveType.Cube, new Vector3(side * (0.58f + f * 0.03f), -0.005f, -0.04f - f * 0.06f),
                        new Vector3(0.2f, 0.012f, 0.055f), feather, Quaternion.Euler(0f, side * (10f + f * 14f), 0f));
            }
            Part(t, "Tail", PrimitiveType.Cube, new Vector3(0f, 0.02f, -0.3f), new Vector3(0.14f, 0.02f, 0.22f), feather, Quaternion.Euler(-8f, 0f, 0f));
            for (int side = -1; side <= 1; side += 2)
                Part(t, "Tail Fan" + (side < 0 ? " L" : " R"), PrimitiveType.Cube, new Vector3(side * 0.06f, 0.02f, -0.32f),
                    new Vector3(0.08f, 0.018f, 0.2f), feather, Quaternion.Euler(-8f, side * 18f, 0f));

            root.GetComponent<Rigidbody>().useGravity = false;
            var settings = new SerializedObject(root.GetComponent<Boomerang>());
            settings.FindProperty("maxHealth").floatValue = 80f;
            settings.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, ScavcrowPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
    }
}
