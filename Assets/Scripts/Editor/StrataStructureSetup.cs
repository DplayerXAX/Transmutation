using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Random = System.Random;

/// <summary>
/// Authors Scene_Structure: a look study of The Strata (Docs/LevelDesign/TheStrata.md), a field of giant brutalist
/// concrete masses floating all around the player, far apart, joined by spans on a shared rhythm.
///
/// How it is put together:
///   - Modules. A small library of brutalist segments (monolith, hanging ziggurat, stacked slabs, portal frame,
///     holed cube, buttressed wall, setback tower), each built only from Unity's primitive cube.
///   - Field. One module per cell of a 7 x 7 grid of 235 m cells (some cells left empty for big open space),
///     jittered, at random heights, so masses stand in every direction and the far ones are lost in the haze.
///   - Connections. Every module has ports at the shared strata levels (every 90 m from 100 m). Grid neighbours that
///     both reach a level may be joined there by a span of one fixed cross-section, so the spans repeat across the
///     whole field at the same heights.
/// Materials: Capstone/Strata/Monolith (pale concrete, dark concrete) and Capstone/Strata/Void for openings.
/// Blocks must not be marked static: static batching bakes the scale away and the shaders read it.
/// </summary>
public static class StrataStructureSetup
{
    public const string ScenePath = "Assets/Scenes/Scene_Structure.unity";
    private const string MaterialFolder = "Assets/Materials/Strata";
    private const string RootName = "Strata Structure";
    private static readonly Vector3 Spawn = new Vector3(0f, 0f, -60f);

    private const int GridRadius = 3;          // cells -3..3 on each axis
    private const float CellSize = 310f;
    private const float MaxAltitude = 1300f;
    private static readonly float[] Levels = BuildLevels();   // every 90 m from 100 m up to the ceiling

    private static float[] BuildLevels()
    {
        var levels = new List<float>();
        for (float y = 100f; y < MaxAltitude; y += 90f) levels.Add(y);
        return levels.ToArray();
    }
    private const float SpanWidth = 28f, SpanHeight = 18f;
    private const float ModuleScale = 1.35f;      // every module is built this much larger than its recipe
    private static float localScale = 1f;

    private static Material concrete, concreteDark, voidMat, ground;
    private static Random random;

    private sealed class Module
    {
        public string Kind;
        public Transform Root;
        public Bounds Bounds;
    }

    [MenuItem("Tools/Capstone/Strata/Build Scene_Structure")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode before building Scene_Structure.");
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            throw new InvalidOperationException(ScenePath + " already exists. Open it and use Tools > Capstone > Strata > Rebuild Structure (Open Scene).");
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save or discard changes in the open scenes first.");

        var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player/PlayerObjects.prefab");
        if (playerPrefab == null) throw new InvalidOperationException("Scene_Structure needs Assets/Prefabs/Player/PlayerObjects.prefab.");
        CreateMaterials();

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        BuildStructure();

        var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, scene);
        // PlayerObjects must stay a scene root: carry collision filtering uses transform.root.
        player.name = "PlayerObjects";
        player.transform.SetPositionAndRotation(Spawn + Vector3.up * 1.2f, Quaternion.identity);
        var hud = new GameObject("Interaction Hints").AddComponent<InteractionPromptHUD>();
        var hudFields = new SerializedObject(hud);
        hudFields.FindProperty("showText").boolValue = true;
        hudFields.FindProperty("hintsVisible").boolValue = true;
        hudFields.FindProperty("carrier").objectReferenceValue = player.GetComponentInChildren<PlayerCreatureCarrier>(true);
        hudFields.FindProperty("interactor").objectReferenceValue = player.GetComponentInChildren<PlayerCreatureInteractor>(true);
        hudFields.ApplyModifiedPropertiesWithoutUndo();

        foreach (GameObject existing in scene.GetRootGameObjects())
            if (existing.name == "Main Camera") { existing.name = "Original Scene Camera (inactive)"; existing.SetActive(false); }
        ApplyAtmosphere(scene);

        var view = SceneView.lastActiveSceneView;
        if (view != null) view.LookAt(new Vector3(0f, 200f, 0f), Quaternion.Euler(10f, 20f, 0f), 900f);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("Scene_Structure saved to " + ScenePath + ".");
    }

    [MenuItem("Tools/Capstone/Strata/Rebuild Structure (Open Scene)")]
    public static void Rebuild()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode before rebuilding.");
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath) throw new InvalidOperationException("Open " + ScenePath + " first.");
        CreateMaterials();
        foreach (GameObject existing in scene.GetRootGameObjects())
            if (existing.name == RootName) Object.DestroyImmediate(existing);
        BuildStructure();
        ApplyAtmosphere(scene);
        foreach (GameObject existing in scene.GetRootGameObjects())
            if (existing.name == "PlayerObjects") existing.transform.SetPositionAndRotation(Spawn + Vector3.up * 1.2f, Quaternion.identity);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Strata structure rebuilt in " + ScenePath + ".");
    }

    /// <summary>Black line sky and a dark haze, so the field has no visible end: far masses sink into the sky.</summary>
    private static void ApplyAtmosphere(Scene scene)
    {
        foreach (GameObject existing in scene.GetRootGameObjects())
        {
            var light = existing.GetComponent<Light>();
            if (light == null || light.type != LightType.Directional) continue;
            existing.name = "Sun";
            light.transform.rotation = Quaternion.Euler(32f, -35f, 0f);
            light.intensity = 1.15f;
            light.shadows = LightShadows.Soft;
            light.color = new Color(1f, 0.97f, 0.93f);
        }
        var sky = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/World/MAT_Sky_QuietLines.mat");
        if (sky != null) RenderSettings.skybox = sky;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.55f, 0.57f, 0.6f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.06f, 0.06f, 0.075f);
        RenderSettings.fogStartDistance = HazeStart;
        RenderSettings.fogEndDistance = HazeEnd;

        // The stacked tiers reach about 1.3 km up, so this scene's player camera sees further than the prefab's 1 km
        // (an override on this scene's instance only; the prefab is untouched).
        foreach (GameObject existing in scene.GetRootGameObjects())
        {
            if (existing.name != "PlayerObjects") continue;
            foreach (Camera cam in existing.GetComponentsInChildren<Camera>(true))
            {
                cam.farClipPlane = ViewDistance;
                PrefabUtility.RecordPrefabInstancePropertyModifications(cam);
            }
        }
    }

    private const float HazeStart = 200f, HazeEnd = 1550f, ViewDistance = 1800f;

    // ---------------- Materials ----------------

    private static void CreateMaterials()
    {
        if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder("Assets/Materials", "Strata");
        concrete = MaterialAsset("MAT_Strata_Monolith", "Capstone/Strata/Monolith", null);
        concreteDark = MaterialAsset("MAT_Strata_MonolithDark", "Capstone/Strata/Monolith", m =>
        {
            m.SetColor("_Color", new Color(0.58f, 0.58f, 0.58f));
            m.SetColor("_ShadowColor", new Color(0.24f, 0.25f, 0.29f));
            m.SetColor("_JointColor", new Color(0.3f, 0.3f, 0.32f));
            m.SetVector("_PanelSize", new Vector4(22f, 11f, 0f, 0f));
            m.SetFloat("_StreakAmount", 0.45f);
        });
        voidMat = MaterialAsset("MAT_Strata_Void", "Capstone/Strata/Void", m => m.SetFloat("_Iridescence", 0f));
        ground = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/World/MAT_World_Surface.mat") ?? concreteDark;
        // Material haze follows the scene fog (atmosphere, not a per-material look), so it is reapplied every build.
        foreach (Material m in new[] { concrete, concreteDark, voidMat })
        {
            m.SetFloat("_HazeStart", HazeStart);
            m.SetFloat("_HazeEnd", HazeEnd);
            EditorUtility.SetDirty(m);
        }
        AssetDatabase.SaveAssets();
    }

    /// <summary>Loads the material if it exists (keeping hand tweaks), otherwise creates it.</summary>
    private static Material MaterialAsset(string name, string shaderName, Action<Material> configure)
    {
        string path = MaterialFolder + "/" + name + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;
        Shader shader = Shader.Find(shaderName);
        if (shader == null) throw new InvalidOperationException("Shader " + shaderName + " not found. Wait for the shaders to import.");
        var material = new Material(shader) { name = name };
        configure?.Invoke(material);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    // ---------------- Field ----------------

    private static void BuildStructure()
    {
        random = new Random(2611);
        var root = new GameObject(RootName).transform;
        Block(Group(root, "Ground"), "Ground", new Vector3(0f, -1f, 0f), new Vector3(4200f, 2f, 4200f), ground);

        var modulesRoot = Group(root, "Modules");
        var grid = new Dictionary<Vector2Int, List<Module>>();
        for (int i = -GridRadius; i <= GridRadius; i++)
        {
            for (int j = -GridRadius; j <= GridRadius; j++)
            {
                var cell = new Vector2Int(i, j);
                bool centre = i == 0 && j == 0;
                bool walkIn = (i == 1 && j == 0) || (i == -1 && j == 1);
                if (!centre && !walkIn && Range(0f, 1f) < 0.28f) continue; // open space
                var at = new Vector3(i * CellSize + Range(-60f, 60f), 0f, j * CellSize + Range(-60f, 60f));
                if (centre) at = new Vector3(30f, 0f, 70f);
                // Next to the spawn: one walk-in example of each interior, at its recipe size.
                bool chimney = i == 1 && j == 0, hall = i == -1 && j == 1;
                string size;
                float scale;
                if (centre) { scale = ModuleScale; size = "large"; }
                else if (chimney || hall) { scale = 1f; size = "walk-in"; }
                else scale = PickScale(out size);
                localScale = scale;
                Module module = centre ? HoledCube(modulesRoot, at, 230f)
                    : chimney ? HollowChimney(modulesRoot, at, true)
                    : hall ? HollowHall(modulesRoot, at, true)
                    : RandomModule(modulesRoot, at);
                localScale = 1f;
                module.Root.name = module.Kind + " (" + i + ", " + j + ", " + size + ", tier 0)";
                module.Bounds = RendererBounds(module.Root);
                var stack = new List<Module> { module };
                grid[cell] = stack;

                // Tiers: more masses stacked high above this one, each lifted clear of the one below.
                float[] tierChance = { 0.6f, 0.4f };
                for (int tier = 1; tier <= tierChance.Length; tier++)
                {
                    if (Range(0f, 1f) > tierChance[tier - 1]) break;
                    float floor = stack[stack.Count - 1].Bounds.max.y + Range(60f, 240f);
                    if (floor > MaxAltitude - 100f) break;
                    var above = new Vector3(at.x + Range(-70f, 70f), 0f, at.z + Range(-70f, 70f));
                    localScale = PickScale(out string upperSize);
                    Module upper = RandomModule(modulesRoot, above);
                    localScale = 1f;
                    Bounds b = RendererBounds(upper.Root);
                    upper.Root.position += Vector3.up * (floor - b.min.y);
                    upper.Root.name = upper.Kind + " (" + i + ", " + j + ", " + upperSize + ", tier " + tier + ")";
                    upper.Bounds = RendererBounds(upper.Root);
                    stack.Add(upper);
                }
            }
        }

        var shafts = Group(root, "Vertical Shafts (between stacked tiers)");
        foreach (var stack in grid.Values)
            for (int t = 1; t < stack.Count; t++)
                VerticalShafts(shafts, stack[t - 1], stack[t]);

        var pylons = Group(root, "Hanging Pylons");
        foreach (var stack in grid.Values)
            foreach (Module module in stack)
                if (module.Bounds.min.y > 120f && Range(0f, 1f) < 0.3f) HangingPylon(pylons, module);

        var fragments = Group(root, "Fragments (scale cues)");
        foreach (var stack in grid.Values)
            foreach (Module module in stack) Satellites(fragments, module);

        // A second colossal ring far higher, turned against the first, so the field reads in height as well.
        var upperRing = ModuleRoot(Group(root, "Upper Colossal Ring"), new Vector3(-120f, 0f, 160f), 19f);
        upperRing.name = "Upper Colossal Ring (r 520 m, 990 m up)";
        Ring(upperRing, "Upper Ring Segment", new Vector3(0f, 990f, 0f), 520f, 38f, 26f, 56, concreteDark);

        // One colossal ring over the whole field: it passes through and over many cells, so it reads at every distance.
        var colossus = ModuleRoot(Group(root, "Colossal Ring"), new Vector3(80f, 0f, -40f), 7f);
        colossus.name = "Colossal Ring (r 700 m, 470 m up)";
        Ring(colossus, "Colossal Ring Segment", new Vector3(0f, 470f, 0f), 700f, 46f, 30f, 64, concrete);
        Ring(colossus, "Colossal Ring Slot", new Vector3(0f, 470f - 15.3f, 0f), 700f - 18f, 8f, 0.6f, 64, voidMat);

        var spans = Group(root, "Spans (shared levels every 90 m from 100 m)");
        foreach (var pair in grid)
        {
            foreach (var step in new[] { Vector2Int.right, Vector2Int.up })
            {
                if (!grid.TryGetValue(pair.Key + step, out List<Module> others)) continue;
                int madeForCells = 0;
                foreach (Module a in pair.Value)
                    foreach (Module b in others)
                    {
                        int made = 0;
                        foreach (float level in Levels)
                        {
                            if (made >= 2 || madeForCells >= 3) break;
                            if (!Reaches(a, level) || !Reaches(b, level)) continue;
                            if (Range(0f, 1f) > 0.45f) continue;
                            Span(spans, a, b, level);
                            made++;
                            madeForCells++;
                        }
                    }
            }
        }
    }

    /// <summary>
    /// The vertical half of the repeating connection: one to three square shafts of fixed section from the top of a
    /// mass up into the underside of the mass stacked above it, ribbed every 30 m with dark collars at both ends.
    /// </summary>
    private static void VerticalShafts(Transform parent, Module lower, Module upper)
    {
        float y0 = lower.Bounds.max.y - 6f, y1 = upper.Bounds.min.y + 6f;
        if (y1 - y0 < 20f) return;
        // Where the two footprints overlap, if they do; otherwise between their centres.
        float minX = Mathf.Max(lower.Bounds.min.x, upper.Bounds.min.x), maxX = Mathf.Min(lower.Bounds.max.x, upper.Bounds.max.x);
        float minZ = Mathf.Max(lower.Bounds.min.z, upper.Bounds.min.z), maxZ = Mathf.Min(lower.Bounds.max.z, upper.Bounds.max.z);
        Vector3 mid = (lower.Bounds.center + upper.Bounds.center) * 0.5f;
        int count = 1 + random.Next(3);
        for (int s = 0; s < count; s++)
        {
            float x = maxX > minX + 20f ? Range(minX + 10f, maxX - 10f) : mid.x + Range(-15f, 15f);
            float z = maxZ > minZ + 20f ? Range(minZ + 10f, maxZ - 10f) : mid.z + Range(-15f, 15f);
            var shaft = ModuleRoot(parent, new Vector3(x, 0f, z), Yaw15());
            shaft.name = "Shaft: " + lower.Root.name + " up to " + upper.Root.name;
            float len = y1 - y0, section = SpanHeight;
            Local(shaft, "Shaft", new Vector3(0f, (y0 + y1) * 0.5f, 0f), new Vector3(section, len, section), concrete);
            Local(shaft, "Shaft Slot", new Vector3(0f, (y0 + y1) * 0.5f, -section * 0.5f - 0.3f), new Vector3(section * 0.3f, len - 10f, 0.6f), voidMat);
            for (float y = y0 + 15f; y < y1 - 10f; y += 30f)
                Local(shaft, "Rib", new Vector3(0f, y, 0f), new Vector3(section + 1.2f, 2.5f, section + 1.2f), concreteDark);
            Local(shaft, "Collar", new Vector3(0f, y0 + 5f, 0f), new Vector3(section * 1.8f, 10f, section * 1.8f), concreteDark);
            Local(shaft, "Collar", new Vector3(0f, y1 - 5f, 0f), new Vector3(section * 1.8f, 10f, section * 1.8f), concreteDark);
        }
    }

    /// <summary>A long thin pylon hanging from under a floating mass; some reach all the way down to the ground.</summary>
    private static void HangingPylon(Transform parent, Module module)
    {
        Bounds b = module.Bounds;
        float top = b.min.y + 4f;
        bool toGround = Range(0f, 1f) < 0.35f;
        float bottom = toGround ? 0f : Mathf.Max(top - Range(80f, 400f), 30f);
        var pylon = ModuleRoot(parent, new Vector3(b.center.x + Range(-b.extents.x, b.extents.x) * 0.5f, 0f, b.center.z + Range(-b.extents.z, b.extents.z) * 0.5f), Yaw15());
        pylon.name = (toGround ? "Leg under " : "Pylon under ") + module.Root.name;
        float w = Range(5f, 10f);
        if (Range(0f, 1f) < 0.5f) Prism(pylon, "Pylon", new Vector3(0f, (top + bottom) * 0.5f, 0f), w * 0.5f, top - bottom, 8, concreteDark);
        else Local(pylon, "Pylon", new Vector3(0f, (top + bottom) * 0.5f, 0f), new Vector3(w, top - bottom, w), concreteDark);
        if (!toGround) Local(pylon, "Pylon Weight", new Vector3(0f, bottom - 8f, 0f), Vector3.one * Range(14f, 26f), Range(0f, 1f) < 0.3f ? voidMat : concrete);
    }

    private static bool Reaches(Module module, float level) =>
        level > module.Bounds.min.y + SpanHeight && level < module.Bounds.max.y - SpanHeight;

    /// <summary>Module size class: many ordinary, some small and some large, a few colossal.</summary>
    private static float PickScale(out string size)
    {
        float r = Range(0f, 1f);
        if (r < 0.22f) { size = "small"; return 0.6f; }
        if (r < 0.66f) { size = "medium"; return 1.15f; }
        if (r < 0.92f) { size = "large"; return 1.7f; }
        size = "colossal"; return 2.5f;
    }

    private static readonly (float weight, Func<Transform, Vector3, Module> make)[] ModuleTable =
    {
        (0.09f, Monolith), (0.06f, HangingZiggurat), (0.07f, SlabStack), (0.05f, Portal),
        (0.06f, (p, a) => HoledCube(p, a, Range(140f, 420f))), (0.05f, ButtressWall), (0.05f, SetbackTower),
        (0.10f, RoundTower), (0.08f, Halo), (0.07f, CircleGate), (0.08f, SpiralRamp), (0.07f, TwistTower),
        (0.06f, SteppedBowl), (0.06f, SiloBank), (0.05f, SteppedDome),
        (0.05f, (p, a) => HollowChimney(p, a, Range(0f, 1f) < 0.4f)), (0.05f, (p, a) => HollowHall(p, a, Range(0f, 1f) < 0.4f)),
    };

    private static Module RandomModule(Transform parent, Vector3 at)
    {
        float total = 0f;
        foreach (var entry in ModuleTable) total += entry.weight;
        float r = Range(0f, total);
        foreach (var entry in ModuleTable)
        {
            if (r < entry.weight) return entry.make(parent, at);
            r -= entry.weight;
        }
        return Monolith(parent, at);
    }

    // ---------------- Modules ----------------

    /// <summary>A tall plain slab, grounded or floating, with deep black slots and cantilevered ledges at the levels.</summary>
    private static Module Monolith(Transform parent, Vector3 at)
    {
        var root = ModuleRoot(parent, at, Yaw15());
        float w = Range(45f, 90f), d = Range(45f, 90f), h = Range(260f, 680f);
        float bottom = Range(0f, 1f) < 0.3f ? 0f : Range(30f, 160f);
        Local(root, "Mass", new Vector3(0f, bottom + h * 0.5f, 0f), new Vector3(w, h, d), concrete);
        int slots = 1 + random.Next(3);
        for (int s = 0; s < slots; s++)
        {
            float sw = Range(4f, 9f), sh = h * Range(0.4f, 0.85f);
            float x = Range(-w * 0.35f, w * 0.35f);
            float y = bottom + Range(sh * 0.5f + 8f, h - sh * 0.5f - 8f);
            Local(root, "Slot", new Vector3(x, y, -d * 0.5f - 0.3f), new Vector3(sw, sh, 0.6f), voidMat);
        }
        foreach (float level in Levels)
        {
            if (level < bottom + 30f || level > bottom + h - 20f || Range(0f, 1f) > 0.35f) continue;
            float len = Range(20f, 50f), thick = Range(6f, 11f);
            bool alongX = Range(0f, 1f) < 0.5f;
            float side = Range(0f, 1f) < 0.5f ? -1f : 1f;
            Vector3 c = alongX ? new Vector3(side * (w * 0.5f + len * 0.5f), level, 0f) : new Vector3(0f, level, side * (d * 0.5f + len * 0.5f));
            Vector3 size = alongX ? new Vector3(len, thick, d * 0.6f) : new Vector3(w * 0.6f, thick, len);
            Local(root, "Ledge", c, size, concreteDark);
        }
        if (Range(0f, 1f) < 0.5f)
            Local(root, "Crown", new Vector3(0f, bottom + h + 12f, 0f), new Vector3(w * 0.65f, 24f, d * 0.65f), concreteDark);
        if (Range(0f, 1f) < 0.15f) root.rotation *= Quaternion.Euler(Range(-7f, 7f), 0f, Range(-7f, 7f)); // an unsettling lean
        return new Module { Kind = "Monolith", Root = root };
    }

    /// <summary>A stepped pyramid hanging point down from nothing.</summary>
    private static Module HangingZiggurat(Transform parent, Vector3 at)
    {
        var root = ModuleRoot(parent, at, Yaw15());
        int steps = 5 + random.Next(4);
        float top = Range(320f, 580f), size = Range(130f, 190f), stepH = Range(14f, 22f);
        float y = top;
        for (int s = 0; s < steps; s++)
        {
            float f = 1f - s / (float)steps;
            float side = Mathf.Max(size * f, 14f);
            Local(root, "Step", new Vector3(0f, y - stepH * 0.5f, 0f), new Vector3(side, stepH, side * Range(0.85f, 1f)), s % 3 == 2 ? concreteDark : concrete);
            y -= stepH;
        }
        Local(root, "Tip", new Vector3(0f, y - 6f, 0f), new Vector3(10f, 12f, 10f), voidMat);
        return new Module { Kind = "Hanging Ziggurat", Root = root };
    }

    /// <summary>Long thick slabs stacked crosswise and offset, cantilevering far past each other.</summary>
    private static Module SlabStack(Transform parent, Vector3 at)
    {
        var root = ModuleRoot(parent, at, Yaw15());
        int count = 4 + random.Next(4);
        float y = Range(60f, 260f);
        for (int s = 0; s < count; s++)
        {
            float len = Range(130f, 210f), width = Range(28f, 42f), thick = Range(18f, 30f);
            bool cross = s % 2 == 1;
            var c = new Vector3(Range(-25f, 25f), y + thick * 0.5f, Range(-25f, 25f));
            Local(root, "Slab", c, cross ? new Vector3(width, thick, len) : new Vector3(len, thick, width), s % 2 == 0 ? concrete : concreteDark);
            // A black band along the slab's side face.
            Local(root, "Slab Band", c + (cross ? new Vector3(-width * 0.5f - 0.3f, 0f, 0f) : new Vector3(0f, 0f, -width * 0.5f - 0.3f)),
                cross ? new Vector3(0.6f, thick * 0.25f, len * 0.9f) : new Vector3(len * 0.9f, thick * 0.25f, 0.6f), voidMat);
            y += thick;
        }
        return new Module { Kind = "Slab Stack", Root = root };
    }

    /// <summary>A giant square frame standing on its edge in the air: a gate to nowhere.</summary>
    private static Module Portal(Transform parent, Vector3 at)
    {
        var root = ModuleRoot(parent, at, Yaw15());
        float outer = Range(150f, 240f), t = Range(24f, 36f), depth = Range(26f, 40f);
        float bottom = Range(40f, 260f);
        float cy = bottom + outer * 0.5f;
        Local(root, "Frame Top", new Vector3(0f, bottom + outer - t * 0.5f, 0f), new Vector3(outer, t, depth), concrete);
        Local(root, "Frame Bottom", new Vector3(0f, bottom + t * 0.5f, 0f), new Vector3(outer, t, depth), concrete);
        Local(root, "Frame Left", new Vector3(-outer * 0.5f + t * 0.5f, cy, 0f), new Vector3(t, outer - 2f * t, depth), concreteDark);
        Local(root, "Frame Right", new Vector3(outer * 0.5f - t * 0.5f, cy, 0f), new Vector3(t, outer - 2f * t, depth), concreteDark);
        // The inner face of the frame is black, so the opening seems deeper than the frame.
        float inner = outer - 2f * t;
        Local(root, "Inner Lining", new Vector3(0f, bottom + t + 0.3f, 0f), new Vector3(inner, 0.6f, depth * 0.8f), voidMat);
        return new Module { Kind = "Portal", Root = root };
    }

    /// <summary>A huge plain cube; each side is blank, or has one big square opening, or one tall slot.</summary>
    private static Module HoledCube(Transform parent, Vector3 at, float bottom)
    {
        var root = ModuleRoot(parent, at, Yaw15());
        float size = Range(110f, 170f);
        float cy = bottom + size * 0.5f;
        Local(root, "Cube", new Vector3(0f, cy, 0f), Vector3.one * size, concrete);
        for (int face = 0; face < 4; face++)
        {
            var turn = Quaternion.Euler(0f, face * 90f, 0f);
            float pick = Range(0f, 1f);
            if (pick < 0.3f) continue; // blank face
            Vector3 opening = pick < 0.7f ? new Vector3(size * 0.42f, size * 0.42f, 0.6f) : new Vector3(size * 0.1f, size * 0.75f, 0.6f);
            float offsetX = pick < 0.7f ? 0f : Range(-size * 0.3f, size * 0.3f);
            var go = Local(root, pick < 0.7f ? "Square Opening" : "Tall Slot", new Vector3(0f, cy, 0f) + turn * new Vector3(offsetX, 0f, -size * 0.5f - 0.3f), opening, voidMat);
            go.transform.localRotation = turn;
        }
        // A smaller cube bitten into one corner.
        Local(root, "Corner Block", new Vector3(size * 0.45f, cy + size * 0.45f, size * 0.45f), Vector3.one * size * 0.35f, concreteDark);
        return new Module { Kind = "Holed Cube", Root = root };
    }

    /// <summary>A long thick wall with a row of deep buttress fins on one side and a black slot band along the top.</summary>
    private static Module ButtressWall(Transform parent, Vector3 at)
    {
        var root = ModuleRoot(parent, at, Yaw15());
        float len = Range(260f, 380f), h = Range(140f, 240f), t = Range(18f, 26f);
        float bottom = Range(0f, 1f) < 0.35f ? 0f : Range(20f, 200f);
        Local(root, "Wall", new Vector3(0f, bottom + h * 0.5f, 0f), new Vector3(len, h, t), concrete);
        for (float x = -len * 0.5f + 12f; x < len * 0.5f; x += 26f)
            Local(root, "Fin", new Vector3(x, bottom + h * 0.47f, t * 0.5f + 8f), new Vector3(5f, h * 0.94f, 16f), concreteDark);
        Local(root, "Top Slot", new Vector3(0f, bottom + h - 14f, -t * 0.5f - 0.3f), new Vector3(len * 0.92f, 6f, 0.6f), voidMat);
        return new Module { Kind = "Buttress Wall", Root = root };
    }

    /// <summary>A stepped tower whose tiers shrink as it rises, a black band round each tier.</summary>
    private static Module SetbackTower(Transform parent, Vector3 at)
    {
        var root = ModuleRoot(parent, at, Yaw15());
        float w = Range(90f, 140f), d = Range(80f, 130f);
        float y = Range(0f, 1f) < 0.4f ? 0f : Range(30f, 150f);
        int tiers = 4 + random.Next(3);
        for (int s = 0; s < tiers; s++)
        {
            float h = Range(40f, 85f);
            Local(root, "Tier", new Vector3(0f, y + h * 0.5f, 0f), new Vector3(w, h, d), s % 2 == 0 ? concrete : concreteDark);
            Local(root, "Tier Band", new Vector3(0f, y + h - 9f, -d * 0.5f - 0.3f), new Vector3(w * 0.8f, 5f, 0.6f), voidMat);
            y += h;
            w *= Range(0.7f, 0.85f);
            d *= Range(0.7f, 0.85f);
        }
        return new Module { Kind = "Setback Tower", Root = root };
    }

    // ---------------- Round, ring and spiral modules ----------------

    private static int RoundSides() => new[] { 8, 12, 16 }[random.Next(3)];

    /// <summary>Drums stacked on each other, each its own radius (octagon to near-circle), black bands between them.</summary>
    private static Module RoundTower(Transform parent, Vector3 at)
    {
        var root = ModuleRoot(parent, at, Yaw15());
        float y = Range(0f, 1f) < 0.35f ? 0f : Range(30f, 200f);
        int drums = 3 + random.Next(4);
        int sides = RoundSides();
        for (int s = 0; s < drums; s++)
        {
            float r = Range(22f, 62f), h = Range(35f, 110f);
            Prism(root, "Drum", new Vector3(0f, y + h * 0.5f, 0f), r, h, sides, s % 2 == 0 ? concrete : concreteDark);
            y += h;
            if (s < drums - 1)
            {
                Prism(root, "Drum Gap", new Vector3(0f, y + 3f, 0f), r * Range(0.55f, 0.8f), 6f, sides, voidMat);
                y += 6f;
            }
        }
        return new Module { Kind = "Round Tower", Root = root };
    }

    /// <summary>A flat ring floating level in the air round an octagonal hub, joined by a few spokes.</summary>
    private static Module Halo(Transform parent, Vector3 at)
    {
        var root = ModuleRoot(parent, at, Yaw15());
        float r = Range(80f, 150f), y = Range(140f, 520f);
        float width = Range(16f, 28f), thick = Range(12f, 20f);
        Ring(root, "Halo", new Vector3(0f, y, 0f), r, width, thick, 24, concrete);
        Ring(root, "Halo Inner Lip", new Vector3(0f, y - thick * 0.5f - 2f, 0f), r - width + 3f, 5f, 4f, 24, voidMat);
        float hubH = Range(40f, 120f);
        Prism(root, "Hub", new Vector3(0f, y, 0f), Range(14f, 22f), hubH, 8, concreteDark);
        int spokes = 3 + random.Next(3);
        float start = Range(0f, 360f);
        for (int s = 0; s < spokes; s++)
        {
            var turn = Quaternion.Euler(0f, start + s * 360f / spokes, 0f);
            float len = r - width * 0.5f;
            var go = Local(root, "Spoke", new Vector3(0f, y, 0f) + turn * Vector3.forward * (len * 0.5f), new Vector3(7f, 7f, len), concreteDark);
            go.transform.localRotation = turn;
        }
        if (Range(0f, 1f) < 0.4f)
            Ring(root, "Upper Halo", new Vector3(0f, y + Range(40f, 90f), 0f), r * Range(0.5f, 0.7f), width * 0.8f, thick * 0.8f, 20, concreteDark, 9f);
        return new Module { Kind = "Halo", Root = root };
    }

    /// <summary>A great circle standing on its edge in the air, thick as a building, a black disc of depth inside.</summary>
    private static Module CircleGate(Transform parent, Vector3 at)
    {
        var root = ModuleRoot(parent, at, Yaw15());
        float r = Range(85f, 150f), width = Range(20f, 32f), depth = Range(26f, 40f);
        float centreY = Range(r + 20f, r + 250f);
        UprightRing(root, "Gate Ring", new Vector3(0f, centreY, 0f), r, width, depth, 20, concrete);
        if (Range(0f, 1f) < 0.5f) // a thin black rim inside makes the hole look deeper than the ring
            UprightRing(root, "Gate Lining", new Vector3(0f, centreY, 0f), r - width + 1f, 2f, depth * 0.8f, 20, voidMat);
        return new Module { Kind = "Circle Gate", Root = root };
    }

    /// <summary>A round core wound by a giant helical ramp of slabs, each a step higher and a turn further.</summary>
    private static Module SpiralRamp(Transform parent, Vector3 at)
    {
        var root = ModuleRoot(parent, at, Yaw15());
        float core = Range(18f, 32f), ramp = Range(22f, 34f), thick = Range(7f, 11f);
        float bottom = Range(0f, 1f) < 0.3f ? 0f : Range(30f, 160f);
        float height = Range(260f, 620f), stepAngle = Range(14f, 22f), rise = Range(6f, 10f);
        Prism(root, "Core", new Vector3(0f, bottom + height * 0.5f, 0f), core, height, 12, concreteDark);
        float tangent = 2f * (core + ramp) * Mathf.Tan(stepAngle * 0.5f * Mathf.Deg2Rad) * 1.05f;
        float a = Range(0f, 360f);
        int steps = 0;
        var breaks = new StairBreaks();
        for (float y = bottom + 12f; y < bottom + height - 6f; y += rise, a += stepAngle)
        {
            if (breaks.Skip()) continue;
            var turn = Quaternion.Euler(0f, a, 0f);
            var go = Local(root, "Ramp Step", new Vector3(0f, y, 0f) + turn * Vector3.forward * (core + ramp * 0.5f - 1f), new Vector3(tangent, thick, ramp), concrete);
            go.transform.localRotation = turn;
            if (++steps % 9 == 0) // a black notch now and then along the ramp's outer edge
            {
                var notch = Local(root, "Ramp Notch", new Vector3(0f, y, 0f) + turn * Vector3.forward * (core + ramp + 0.3f), new Vector3(tangent * 0.7f, thick * 0.5f, 0.6f), voidMat);
                notch.transform.localRotation = turn;
            }
        }
        Prism(root, "Cap", new Vector3(0f, bottom + height + 8f, 0f), core * 1.6f, 16f, 12, concrete);
        return new Module { Kind = "Spiral Ramp", Root = root };
    }

    /// <summary>
    /// Breaks in a winding stair, so nobody can simply walk to the top: runs of 3 to 7 steps, then a gap. Most gaps
    /// are short (1 or 2 missing steps, a jump); about a third are long (5 to 10 missing steps, a full storey or more
    /// of nothing), which need another way up.
    /// </summary>
    private sealed class StairBreaks
    {
        private int left;
        private bool inGap = true;

        public bool Skip()
        {
            if (left <= 0)
            {
                inGap = !inGap;
                left = !inGap ? 3 + random.Next(5) : Range(0f, 1f) < 0.68f ? 1 + random.Next(2) : 5 + random.Next(6);
            }
            left--;
            return inGap;
        }
    }

    /// <summary>Slabs stacked with a steady twist; every other layer is smaller, so the twist shows as a rhythm.</summary>
    private static Module TwistTower(Transform parent, Vector3 at)
    {
        var root = ModuleRoot(parent, at, Yaw15());
        float size = Range(55f, 95f), twist = Range(5f, 11f) * (Range(0f, 1f) < 0.5f ? -1f : 1f);
        float y = Range(0f, 1f) < 0.3f ? 0f : Range(40f, 200f);
        int layers = 10 + random.Next(9);
        bool octagonal = Range(0f, 1f) < 0.4f;
        for (int i = 0; i < layers; i++)
        {
            bool thin = i % 2 == 1;
            float h = thin ? 6f : Range(16f, 26f);
            float s = (thin ? size * 0.72f : size * (1f + 0.15f * Mathf.Sin(i * 0.6f))) * 0.5f;
            if (octagonal) Prism(root, "Layer", new Vector3(0f, y + h * 0.5f, 0f), s, h, 8, thin ? voidMat : concrete, i * twist);
            else
            {
                var go = Local(root, "Layer", new Vector3(0f, y + h * 0.5f, 0f), new Vector3(s * 2f, h, s * 2f), thin ? voidMat : (i % 4 == 0 ? concreteDark : concrete));
                go.transform.localRotation = Quaternion.Euler(0f, i * twist, 0f);
            }
            y += h;
        }
        return new Module { Kind = "Twist Tower", Root = root };
    }

    /// <summary>A stepped bowl floating open to the sky: rings widening as they rise, like an amphitheatre with no ground.</summary>
    private static Module SteppedBowl(Transform parent, Vector3 at)
    {
        var root = ModuleRoot(parent, at, Yaw15());
        float y = Range(80f, 380f), r = Range(28f, 45f), stepR = Range(14f, 22f), stepH = Range(10f, 16f);
        int rings = 4 + random.Next(4);
        Prism(root, "Bowl Floor", new Vector3(0f, y, 0f), r, stepH, 16, concreteDark);
        for (int i = 1; i <= rings; i++)
        {
            float outer = r + i * stepR;
            Ring(root, "Bowl Step", new Vector3(0f, y + i * stepH, 0f), outer, stepR + 4f, stepH, 16 + 4 * (i / 2), i % 3 == 0 ? concreteDark : concrete);
        }
        Prism(root, "Bowl Drain", new Vector3(0f, y - stepH * 0.5f - 0.3f, 0f), r * 0.4f, 0.6f, 8, voidMat);
        return new Module { Kind = "Stepped Bowl", Root = root };
    }

    /// <summary>A cluster of round silos of different widths and heights, some floating, each capped darker.</summary>
    private static Module SiloBank(Transform parent, Vector3 at)
    {
        var root = ModuleRoot(parent, at, Yaw15());
        int count = 3 + random.Next(4);
        for (int i = 0; i < count; i++)
        {
            float r = Range(10f, 32f), h = Range(80f, 340f);
            float bottom = Range(0f, 1f) < 0.4f ? 0f : Range(20f, 160f);
            var c = new Vector3(Range(-70f, 70f), bottom + h * 0.5f, Range(-70f, 70f));
            int sides = new[] { 8, 12, 16 }[random.Next(3)];
            Prism(root, "Silo", c, r, h, sides, concrete);
            Prism(root, "Silo Cap", c + Vector3.up * (h * 0.5f + 5f), r * 0.75f, 10f, sides, concreteDark);
            if (Range(0f, 1f) < 0.5f) Prism(root, "Silo Band", c + Vector3.up * Range(-h * 0.3f, h * 0.3f), r + 0.3f, 5f, sides, voidMat);
        }
        return new Module { Kind = "Silo Bank", Root = root };
    }

    /// <summary>A stepped dome of round discs, upright, or hanging upside down from nothing.</summary>
    private static Module SteppedDome(Transform parent, Vector3 at)
    {
        var root = ModuleRoot(parent, at, Yaw15());
        float radius = Range(60f, 110f), stepH = Range(9f, 14f);
        bool hanging = Range(0f, 1f) < 0.5f;
        float baseY = hanging ? Range(300f, 560f) : Range(60f, 300f);
        int steps = 8;
        for (int i = 0; i < steps; i++)
        {
            float t = (i + 0.5f) / steps;
            float r = radius * Mathf.Sqrt(Mathf.Max(1f - t * t, 0.04f));
            float y = hanging ? baseY - (i + 0.5f) * stepH : baseY + (i + 0.5f) * stepH;
            Prism(root, "Dome Step", new Vector3(0f, y, 0f), r, stepH, 16, i % 3 == 2 ? concreteDark : concrete);
        }
        Prism(root, "Oculus", new Vector3(0f, hanging ? baseY - steps * stepH - 0.3f : baseY + steps * stepH + 0.3f, 0f), radius * 0.12f, 0.6f, 8, voidMat);
        return new Module { Kind = "Stepped Dome", Root = root };
    }

    // ---------------- Hollow modules (interiors) ----------------

    /// <summary>
    /// A giant open chimney: a round shaft hundreds of metres tall whose wall is built in 40 m courses of straight
    /// segments, with doorways at the bottom and a few missing segments higher up letting light in. Inside: a ramp
    /// winding up the inner wall, bridges straight across the shaft, inner ledges, a core hanging from high up and
    /// blocks floating in the void.
    /// </summary>
    private static Module HollowChimney(Transform parent, Vector3 at, bool grounded)
    {
        var root = ModuleRoot(parent, at, Yaw15());
        const int sides = 16;
        const float course = 40f, wall = 8f;
        float radius = Range(75f, 110f), height = Range(450f, 820f);
        float bottom = grounded ? 0f : Range(40f, 120f);
        int courses = Mathf.CeilToInt(height / course);
        float length = 2f * radius * Mathf.Tan(Mathf.PI / sides);
        float mid = radius - wall * 0.5f;
        for (int c = 0; c < courses; c++)
        {
            Material m = c % 3 == 2 ? concreteDark : concrete;
            for (int i = 0; i < sides; i++)
            {
                bool door = c == 0 && i % 5 == 0;
                if (door || (c > 0 && Range(0f, 1f) < 0.07f)) continue;
                var turn = Quaternion.Euler(0f, i * 360f / sides, 0f);
                var go = Local(root, "Shaft Wall", new Vector3(0f, bottom + (c + 0.5f) * course, 0f) + turn * Vector3.forward * mid, new Vector3(length, course, wall), m);
                go.transform.localRotation = turn;
            }
        }
        float top = bottom + courses * course;
        Ring(root, "Shaft Rim", new Vector3(0f, top + 3f, 0f), radius + 4f, 16f, 6f, sides, concreteDark);

        // Inside.
        float inner = radius - wall;
        float stepAngle = 11f, rise = 7f, rampWidth = 16f;
        float tangent = 2f * inner * Mathf.Tan(stepAngle * 0.5f * Mathf.Deg2Rad) * 1.08f;
        float a = Range(0f, 360f);
        var breaks = new StairBreaks();
        for (float y = bottom + 8f; y < bottom + height * 0.75f; y += rise, a += stepAngle)
        {
            if (breaks.Skip()) continue;
            var turn = Quaternion.Euler(0f, a, 0f);
            var go = Local(root, "Inner Ramp", new Vector3(0f, y, 0f) + turn * Vector3.forward * (inner - rampWidth * 0.5f + 0.5f), new Vector3(tangent, 5f, rampWidth), concreteDark);
            go.transform.localRotation = turn;
        }
        for (int b = 0; b < 4; b++)
        {
            float y = bottom + Range(60f, height - 60f);
            var go = Local(root, "Bridge Across", new Vector3(0f, y, 0f), new Vector3(Range(8f, 14f), Range(6f, 10f), inner * 2f), concrete);
            go.transform.localRotation = Quaternion.Euler(0f, Range(0f, 180f), 0f);
        }
        for (int l = 0; l < 2; l++)
            Ring(root, "Inner Ledge", new Vector3(0f, bottom + Range(90f, height - 40f), 0f), inner, Range(8f, 14f), 4f, sides, concrete, 11.25f);
        float coreLength = Range(110f, 220f), coreTop = top - Range(20f, 60f);
        Prism(root, "Hanging Core", new Vector3(0f, coreTop - coreLength * 0.5f, 0f), Range(12f, 20f), coreLength, 8, concrete);
        Prism(root, "Core Band", new Vector3(0f, coreTop - coreLength * Range(0.3f, 0.7f), 0f), 21f, 6f, 8, voidMat);
        for (int f = 0; f < 6; f++)
        {
            float ang = Range(0f, Mathf.PI * 2f), r = Range(25f, inner - 20f);
            Local(root, "Floating Block", new Vector3(Mathf.Cos(ang) * r, bottom + Range(40f, height - 30f), Mathf.Sin(ang) * r), Vector3.one * Range(6f, 22f), Range(0f, 1f) < 0.3f ? voidMat : concrete);
        }
        return new Module { Kind = "Hollow Chimney", Root = root };
    }

    /// <summary>
    /// A huge broken hall: walls of tall panels with gaps, a roof of slabs with holes that let light shafts in, and
    /// inside a forest of columns (some stop short and hang), floating mezzanine slabs and a mass hanging from the roof.
    /// </summary>
    private static Module HollowHall(Transform parent, Vector3 at, bool grounded)
    {
        var root = ModuleRoot(parent, at, Yaw15());
        float w = Range(230f, 320f), d = Range(170f, 240f), h = Range(170f, 260f);
        const float wall = 10f, panel = 30f;
        float bottom = grounded ? 0f : Range(40f, 150f);
        if (!grounded) Local(root, "Hall Floor", new Vector3(0f, bottom - 4f, 0f), new Vector3(w, 8f, d), concreteDark);

        // Walls: two courses of panels round the outline, a few panels missing.
        for (int side = 0; side < 4; side++)
        {
            bool alongX = side % 2 == 0;
            float span = alongX ? w : d;
            float offset = (alongX ? d : w) * 0.5f * (side < 2 ? -1f : 1f);
            int count = Mathf.RoundToInt(span / panel);
            float pw = span / count;
            for (int p = 0; p < count; p++)
                for (int course = 0; course < 2; course++)
                {
                    bool door = grounded && course == 0 && side == 0 && (p == count / 2 || p == count / 2 - 1);
                    if (door || Range(0f, 1f) < 0.12f) continue;
                    float along = -span * 0.5f + (p + 0.5f) * pw;
                    var c = alongX ? new Vector3(along, bottom + (course + 0.5f) * h * 0.5f, offset) : new Vector3(offset, bottom + (course + 0.5f) * h * 0.5f, along);
                    var size = alongX ? new Vector3(pw, h * 0.5f, wall) : new Vector3(wall, h * 0.5f, pw);
                    Local(root, "Hall Wall", c, size, course == 1 && p % 3 == 0 ? concreteDark : concrete);
                }
        }
        // Roof: slabs in a grid with holes.
        const float bay = 40f;
        for (float x = -w * 0.5f + bay * 0.5f; x < w * 0.5f; x += bay)
            for (float z = -d * 0.5f + bay * 0.5f; z < d * 0.5f; z += bay)
                if (Range(0f, 1f) < 0.68f)
                    Local(root, "Roof Slab", new Vector3(x, bottom + h + 5f, z), new Vector3(bay, 10f, bay), concrete);

        // Inside: columns on a grid; some reach the floor, some hang short, some are octagonal.
        for (float x = -w * 0.5f + bay; x < w * 0.5f - 10f; x += bay)
            for (float z = -d * 0.5f + bay; z < d * 0.5f - 10f; z += bay)
            {
                float pick = Range(0f, 1f);
                if (pick < 0.25f) continue;
                float len = pick < 0.45f ? Range(40f, h * 0.7f) : h; // short ones hang from the roof
                var c = new Vector3(x, bottom + h - len * 0.5f, z);
                if (Range(0f, 1f) < 0.4f) Prism(root, "Column", c, Range(3f, 5f), len, 8, concreteDark);
                else Local(root, "Column", c, new Vector3(Range(6f, 10f), len, Range(6f, 10f)), concreteDark);
            }
        int floors = 3 + random.Next(3);
        for (int f = 0; f < floors; f++)
            Local(root, "Mezzanine", new Vector3(Range(-w * 0.3f, w * 0.3f), bottom + Range(25f, h - 40f), Range(-d * 0.3f, d * 0.3f)),
                new Vector3(Range(50f, 120f), 6f, Range(30f, 70f)), concrete);
        float massH = Range(50f, 100f);
        Local(root, "Hanging Mass", new Vector3(0f, bottom + h - massH * 0.5f, 0f), new Vector3(Range(40f, 70f), massH, Range(40f, 70f)), concrete);
        Local(root, "Hanging Mass Slot", new Vector3(0f, bottom + h - massH * 0.5f, -35.3f), new Vector3(6f, massH * 0.7f, 0.6f), voidMat);
        return new Module { Kind = "Hollow Hall", Root = root };
    }

    // ---------------- Scale cues ----------------

    /// <summary>Small floating fragments near a module (cubes, octagon stubs, small rings), so the masses have a scale.</summary>
    private static void Satellites(Transform parent, Module module)
    {
        int count = random.Next(5);
        Bounds b = module.Bounds;
        for (int i = 0; i < count; i++)
        {
            float a = Range(0f, Mathf.PI * 2f);
            float dist = Mathf.Max(b.extents.x, b.extents.z) + Range(15f, 70f);
            var at = new Vector3(b.center.x + Mathf.Cos(a) * dist, 0f, b.center.z + Mathf.Sin(a) * dist);
            float y = Mathf.Max(Range(b.min.y, b.max.y), 25f);
            var root = ModuleRoot(parent, at, Yaw15());
            root.name = "Fragment near " + module.Root.name;
            float pick = Range(0f, 1f);
            if (pick < 0.4f) Local(root, "Fragment Cube", new Vector3(0f, y, 0f), Vector3.one * Range(6f, 22f), Range(0f, 1f) < 0.3f ? voidMat : concrete);
            else if (pick < 0.75f) Prism(root, "Fragment Drum", new Vector3(0f, y, 0f), Range(4f, 12f), Range(8f, 40f), 8, concreteDark);
            else Ring(root, "Fragment Ring", new Vector3(0f, y, 0f), Range(12f, 26f), 4f, 4f, 12, concrete);
        }
    }

    // ---------------- Connections ----------------

    /// <summary>
    /// The one repeating connection: a straight span of fixed cross-section at a shared level, face to face,
    /// with dark collars where it enters each mass, a black slot along its underside and ribs every 30 m.
    /// Long spans hang a counterweight block from their middle.
    /// </summary>
    private static void Span(Transform parent, Module a, Module b, float level)
    {
        var from = new Vector3(a.Bounds.center.x, level, a.Bounds.center.z);
        var to = new Vector3(b.Bounds.center.x, level, b.Bounds.center.z);
        Vector3 dir = (to - from).normalized;
        float start = ExitDistance(a.Bounds, from, dir) - 6f;
        float end = Vector3.Distance(from, to) - ExitDistance(b.Bounds, to, -dir) + 6f;
        if (end - start < 20f) return;
        Vector3 p0 = from + dir * start, p1 = from + dir * end;
        float length = end - start;
        float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;

        var span = ModuleRoot(parent, (p0 + p1) * 0.5f, yaw);
        span.name = "Span at " + level + " m: " + a.Root.name + " to " + b.Root.name;
        span.position = new Vector3(span.position.x, 0f, span.position.z);
        Local(span, "Deck", new Vector3(0f, level, 0f), new Vector3(SpanWidth, SpanHeight, length), concrete);
        Local(span, "Underside Slot", new Vector3(0f, level - SpanHeight * 0.5f - 0.3f, 0f), new Vector3(SpanWidth * 0.35f, 0.6f, length - 8f), voidMat);
        for (float z = -length * 0.5f + 15f; z < length * 0.5f - 10f; z += 30f)
            Local(span, "Rib", new Vector3(0f, level, z), new Vector3(SpanWidth + 1.2f, SpanHeight + 1.2f, 2.5f), concreteDark);
        Local(span, "Collar", new Vector3(0f, level, -length * 0.5f + 5f), new Vector3(SpanWidth * 1.6f, SpanHeight * 1.8f, 10f), concreteDark);
        Local(span, "Collar", new Vector3(0f, level, length * 0.5f - 5f), new Vector3(SpanWidth * 1.6f, SpanHeight * 1.8f, 10f), concreteDark);
        if (length > 180f && Range(0f, 1f) < 0.5f)
        {
            float drop = Range(25f, 70f);
            Local(span, "Hanger", new Vector3(0f, level - SpanHeight * 0.5f - drop * 0.5f, 0f), new Vector3(6f, drop, 6f), concreteDark);
            Local(span, "Counterweight", new Vector3(0f, level - SpanHeight * 0.5f - drop - 12f, 0f), new Vector3(28f, 24f, 28f), concrete);
        }
    }

    /// <summary>Distance from a point inside the bounds (in XZ) along a horizontal direction to where it leaves them.</summary>
    private static float ExitDistance(Bounds bounds, Vector3 origin, Vector3 dir)
    {
        float t = float.MaxValue;
        if (Mathf.Abs(dir.x) > 1e-4f) t = Mathf.Min(t, ((dir.x > 0f ? bounds.max.x : bounds.min.x) - origin.x) / dir.x);
        if (Mathf.Abs(dir.z) > 1e-4f) t = Mathf.Min(t, ((dir.z > 0f ? bounds.max.z : bounds.min.z) - origin.z) / dir.z);
        return Mathf.Max(t, 0f);
    }

    // ---------------- Block helpers ----------------

    private static Transform Group(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static Transform ModuleRoot(Transform parent, Vector3 at, float yaw)
    {
        var root = Group(parent, "Module");
        root.SetPositionAndRotation(new Vector3(at.x, 0f, at.z), Quaternion.Euler(0f, yaw, 0f));
        return root;
    }

    private static GameObject Block(Transform parent, string name, Vector3 centre, Vector3 size, Material material)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = centre;
        go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
        return go;
    }

    /// <summary>A block in the module's own frame (module roots sit at ground height, y is metres above ground).</summary>
    private static GameObject Local(Transform module, string name, Vector3 localCentre, Vector3 size, Material material)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(module, false);
        go.transform.localPosition = localCentre * localScale;
        go.transform.localScale = size * localScale;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
        return go;
    }

    /// <summary>
    /// A regular polygon prism (octagon, 12-gon, 16-gon...) made of sides/2 crossing bars, each 2 x inradius long and
    /// one side wide, turned 360/sides apart. Their union is exactly the polygon, and the bars' vertical edges fall on
    /// its corners. Sides must be even.
    /// </summary>
    private static void Prism(Transform root, string name, Vector3 centre, float inradius, float height, int sides, Material material, float yaw = 0f)
    {
        float side = 2f * inradius * Mathf.Tan(Mathf.PI / sides);
        for (int k = 0; k < sides / 2; k++)
        {
            var go = Local(root, name, centre, new Vector3(2f * inradius, height, side), material);
            go.transform.localRotation = Quaternion.Euler(0f, yaw + k * 360f / sides, 0f);
        }
    }

    /// <summary>A flat ring (annulus) of straight segments lying in the horizontal plane; outer corners meet.</summary>
    private static void Ring(Transform root, string name, Vector3 centre, float outerRadius, float width, float thickness, int segments, Material material, float yaw = 0f)
    {
        float length = 2f * outerRadius * Mathf.Tan(Mathf.PI / segments);
        float mid = outerRadius - width * 0.5f;
        for (int i = 0; i < segments; i++)
        {
            var turn = Quaternion.Euler(0f, yaw + i * 360f / segments, 0f);
            var go = Local(root, name, centre + turn * Vector3.forward * mid, new Vector3(length, thickness, width), material);
            go.transform.localRotation = turn;
        }
    }

    /// <summary>A ring standing upright in the module's XY plane (a circular gate); outer corners meet.</summary>
    private static void UprightRing(Transform root, string name, Vector3 centre, float outerRadius, float width, float depth, int segments, Material material)
    {
        float length = 2f * outerRadius * Mathf.Tan(Mathf.PI / segments);
        float mid = outerRadius - width * 0.5f;
        for (int i = 0; i < segments; i++)
        {
            var turn = Quaternion.Euler(0f, 0f, i * 360f / segments);
            var go = Local(root, name, centre + turn * Vector3.up * mid, new Vector3(length, width, depth), i % 4 == 0 ? concreteDark : material);
            go.transform.localRotation = turn;
        }
    }

    private static Bounds RendererBounds(Transform root)
    {
        var renderers = root.GetComponentsInChildren<Renderer>();
        Bounds b = renderers[0].bounds;
        foreach (var r in renderers) b.Encapsulate(r.bounds);
        return b;
    }

    private static float Yaw15() => random.Next(24) * 15f;
    private static float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);
}
