using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Puts the creatures Scene_World did not have yet into the places their relations fit, and yoyo's fishing scene (the
/// flying sea angel island) into its sky. Everything goes under three root groups, so "remove" undoes it.
/// Batch (isolated copy): -executeMethod WorldPopulate.Batch. In the open editor: write build, asura, remove or save into
/// Temp/Populate.request; the answer is in Temp/Populate.status. Source scenes are never saved.
/// </summary>
[InitializeOnLoad]
public static class WorldPopulate
{
    private const string ScenePath = "Assets/Scenes/Scene_World.unity";
    private const string CreatureGroup = "12 Added creatures - by habitat", FishingGroup = "13 Fishing - flying sea angel island (yoyo)";
    private const string Request = "Temp/Populate.request", Status = "Temp/Populate.status";
    private const string P = "Assets/Prefabs/Creatures/";
    /// <summary>Where the fishing scene's origin lands: high enough that the island clears the sky island and the mountains.</summary>
    private static readonly Vector3 FishingOffset = new Vector3(0f, 165f, -20f);

    static WorldPopulate()
    {
        if (!Application.isBatchMode) EditorApplication.update += Poll;
    }

    private static void Poll()
    {
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        string command = File.ReadAllText(Request).Trim();
        File.Delete(Request);
        var log = new List<string>();
        try
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) log.Add("Busy: the editor is in Play Mode.");
            else
            {
                Scene scene = SceneManager.GetSceneByPath(ScenePath);
                if (!scene.isLoaded) log.Add("Scene_World is not open.");
                else if (command == "build") Build(scene, log);
                else if (command == "asura") Asura(scene, log);
                else if (command == "remove") Remove(scene, log);
                else if (command == "save") log.Add("saved " + EditorSceneManager.SaveScene(scene));
                else log.Add("unknown command " + command);
            }
        }
        catch (System.Exception e) { log.Add("FAIL " + e); }
        File.WriteAllText(Status, string.Join("\n", log));
    }

    public static void Batch()
    {
        if (!Application.isBatchMode) return;
        var log = new List<string>();
        try
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Build(scene, log);
            EditorSceneManager.SaveScene(scene);
        }
        catch (System.Exception e) { log.Add("FAIL " + e); }
        File.WriteAllText("Logs/Populate.txt", string.Join("\n", log));
    }

    public static void AsuraBatch()
    {
        if (!Application.isBatchMode) return;
        var log = new List<string>();
        try
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Asura(scene, log);
            EditorSceneManager.SaveScene(scene);
        }
        catch (System.Exception e) { log.Add("FAIL " + e); }
        File.WriteAllText("Logs/Populate.txt", string.Join("\n", log));
    }

    private static void Remove(Scene scene, List<string> log)
    {
        foreach (var go in scene.GetRootGameObjects().Where(g => g.name == CreatureGroup || g.name == FishingGroup || g.name == AsuraGroup).ToArray())
        {
            log.Add("removed " + go.name);
            Object.DestroyImmediate(go);
        }
        EditorSceneManager.MarkSceneDirty(scene);
    }

    private static void Build(Scene scene, List<string> log)
    {
        SceneManager.SetActiveScene(scene);
        Remove(scene, log);
        ProceduralWorld world = scene.GetRootGameObjects().Select(g => g.GetComponent<ProceduralWorld>()).First(w => w != null);
        // Always: the open editor can have a layout without the saved sculpt edits loaded.
        {
            const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(ProceduralWorld).GetMethod("UseSavedLayout", F).Invoke(world, null);
            typeof(ProceduralWorld).GetMethod("PrepareGrid", F).Invoke(world, new object[] { world.SculptData.Headroom });
            typeof(ProceduralWorld).GetMethod("LoadSculpt", F).Invoke(world, null);
        }
        bool island = world.TryFindSurfaceBelow(new Vector3(60f, 126f, 96f), out float top) && top > 80f;
        log.Add("sculpt edits " + world.SculptData.Edits.Count + ", loaded " + world.SculptedSampleCount + ", sky island top " + top.ToString("0.0"));
        if (!island) throw new System.InvalidOperationException("The saved terrain is not loaded; nothing was placed.");
        Creatures(world, log);
        Fishing(scene, log);
        ConvexShrooms(scene, log);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    // ---------------- Creatures ----------------

    private static void Creatures(ProceduralWorld world, List<string> log)
    {
        var root = new GameObject(CreatureGroup).transform;
        var random = new System.Random(1203);

        // Each habitat: centre, height to look down from, spread (m), what lives there.
        // Light ecology: moths follow light, pods store it, blooms flash; the forest bees beside them are light sources.
        Habitat(world, root, random, "Forest light clearing (moths, pods, blooms by the glow bees)", new Vector3(-124f, 40f, -98f), 9f, log,
            (P + "LightEcology/AfterglowPod.prefab", 3, 0f), (P + "LightEcology/FlashBloom.prefab", 3, 0f), (P + "LightEcology/LightMoth.prefab", 6, 1.4f));
        // Corrupt seeds are plant food: squirrels and other plant eaters of the same forest carry the infection.
        Habitat(world, root, random, "Forest floor (corrupt seeds beside the squirrels)", new Vector3(-84f, 40f, -76f), 8f, log,
            (P + "Seeds/CorruptSeed.prefab", 2, 0.2f));
        Habitat(world, root, random, "Forest (skate gecko, free ground to run)", new Vector3(-60f, 40f, -112f), 6f, log,
            (P + "SkateGecko/GiantSkateGecko.prefab", 1, 0.2f));
        // The chameleon samples skins: one between lilies and mushrooms, one among the ruins.
        Habitat(world, root, random, "Flower field edge (chameleon)", new Vector3(8f, 60f, 20f), 5f, log, (P + "ChameleonCreature.prefab", 1, 0.2f));
        Habitat(world, root, random, "Ruins (chameleon)", new Vector3(58f, 70f, 222f), 5f, log, (P + "ChameleonCreature.prefab", 1, 0.2f));
        // The furnace takes bones and bloodstones: on the tower terraces, with some of both within reach.
        Habitat(world, root, random, "Ruins (furnace and what it burns)", new Vector3(-52f, 70f, 236f), 2f, log, (P + "Furnace/FurnaceCreature.prefab", 1, 0f));
        Habitat(world, root, random, "Ruins (furnace fuel)", new Vector3(-52f, 70f, 218f), 5f, log,
            (P + "Asura/Resources/Bloodstone.prefab", 4, 0.5f), ("name:BirdBones", 4, 0.4f));
        // The larva refills beside Ore Colossi.
        Habitat(world, root, random, "Crystal sky island (geode larva near the colossi)", new Vector3(60f, 126f, 96f), 8f, log, (P + "OreColossus/GeodeLarva.prefab", 1, 0.4f));
        // Bellows drink heat: canyon floor, by the fire flowers.
        Bellows(world, root, random, log);
        // Fishing that can be reached on foot: sleeping angels, a pole and a sight stone on the crystal sky island.
        Habitat(world, root, random, "Crystal sky island (fishing spot)", new Vector3(8f, 126f, 72f), 3f, log,
            (P + "Fishing/FishingPoleCreature.prefab", 1, 0.5f), (P + "Fishing/DimensionStone.prefab", 1, 1.5f));
        Habitat(world, root, random, "Crystal sky island (sleeping sea angels)", new Vector3(8f, 126f, 84f), 7f, log, (P + "Fishing/SeaAngelCreature.prefab", 5, 2.2f));
    }

    private static GameObject Load(string path)
    {
        if (!path.StartsWith("name:")) return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        string name = path.Substring(5);
        return AssetDatabase.FindAssets(name + " t:Prefab").Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => Path.GetFileNameWithoutExtension(p) == name).Select(AssetDatabase.LoadAssetAtPath<GameObject>).FirstOrDefault();
    }

    private static void Habitat(ProceduralWorld world, Transform root, System.Random random, string name, Vector3 from, float spread, List<string> log,
        params (string path, int count, float lift)[] kinds)
    {
        var group = new GameObject(name).transform;
        group.SetParent(root, false);
        var used = new List<Vector3>();
        foreach (var (path, count, lift) in kinds)
        {
            GameObject prefab = Load(path);
            if (prefab == null) { log.Add("MISSING prefab " + path); continue; }
            int placed = 0;
            for (int i = 0; i < count; i++)
            {
                if (!Spot(world, random, from, spread, used, out Vector3 at)) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group);
                go.transform.SetPositionAndRotation(at + Vector3.up * lift, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f));
                Settle(go, lift);
                placed++;
            }
            log.Add(name + ": " + prefab.name + " " + placed + "/" + count + (used.Count > 0 ? " at " + used[used.Count - 1].ToString("0") : ""));
        }
    }

    /// <summary>Open, fairly level ground near the centre, with some space to the others placed there.</summary>
    private static bool Spot(ProceduralWorld world, System.Random random, Vector3 from, float spread, List<Vector3> used, out Vector3 at)
    {
        at = default;
        for (int attempt = 0; attempt < 120; attempt++)
        {
            float a = (float)random.NextDouble() * Mathf.PI * 2f, d = spread * Mathf.Sqrt((float)random.NextDouble()) * (1f + attempt / 60f);
            Vector3 p = from + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
            if (!world.TryFindSurfaceBelow(p, out float y)) continue;
            bool level = true;
            for (int k = 0; k < 4 && level; k++)
            {
                Vector3 side = p + Quaternion.Euler(0f, k * 90f, 0f) * Vector3.forward * 1.2f;
                level = world.TryFindSurfaceBelow(side, out float s) && Mathf.Abs(s - y) < 0.9f;
            }
            at = new Vector3(p.x, y, p.z);
            Vector3 spot = at;
            if (!level || used.Any(u => (u - spot).sqrMagnitude < 2.2f * 2.2f)) continue;
            used.Add(at);
            return true;
        }
        return false;
    }

    /// <summary>Physics bodies wait for the terrain at Play start; kinematic and rooted ones stay where they are.</summary>
    private static void Settle(GameObject go, float lift)
    {
        var body = go.GetComponent<Rigidbody>();
        if (body == null || body.isKinematic || !body.useGravity || go.GetComponent<SettleWhenGroundReady>() != null) return;
        go.AddComponent<SettleWhenGroundReady>().lift = Mathf.Max(0.2f, lift);
    }

    private static void Bellows(ProceduralWorld world, Transform root, System.Random random, List<string> log)
    {
        var group = new GameObject("Flame Canyon (bellows by the fire flowers)").transform;
        group.SetParent(root, false);
        var used = new List<Vector3>();
        foreach (Vector3 from in new[] { new Vector3(24f, -22f, 128f), new Vector3(-6f, -22f, 158f), new Vector3(-14f, -22f, 168f) })
        {
            Vector3 at = default;
            bool found = false;
            // Not down the fissure: only the canyon floor itself.
            for (int tries = 0; tries < 12 && !found; tries++) found = Spot(world, random, from, 4f + tries, used, out at) && at.y > -40f;
            if (!found) { log.Add("no canyon spot near " + from); continue; }
            var go = new GameObject("Bellows");
            go.transform.SetParent(group, false);
            go.transform.position = at + Vector3.up * 0.6f;
            go.AddComponent<Rigidbody>();
            go.AddComponent<SphereCollider>();
            go.AddComponent<BellowsCreature>();
            go.AddComponent<SettleWhenGroundReady>().lift = 0.6f;
            log.Add("Bellows at " + at.ToString("0"));
        }
    }

    /// <summary>Dynamic bodies cannot use concave mesh colliders: the bounce shrooms of the basin fell out of the world.</summary>
    private static void ConvexShrooms(Scene scene, List<string> log)
    {
        int made = 0;
        foreach (var shroom in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<BounceShroom>(true)))
            foreach (var collider in shroom.GetComponentsInChildren<MeshCollider>(true))
                if (!collider.convex) { collider.convex = true; EditorUtility.SetDirty(collider); made++; }
        log.Add("Bounce shroom platforms made convex: " + made);
    }

    // ---------------- Asura beside the tower ruins ----------------

    private const string AsuraGroup = "14 Asura - tower ruins (yoyo)", SurfacePath = "Assets/Generated/AsuraTerritory/RuinsSurfaces.asset";

    /// <summary>
    /// The Asura land of Scene Basilt, sized to the free terraces either side of the towers: the light home under the
    /// fossil ribs in the west, the dark home among basalt columns in the east, outposts between them, weapons on the
    /// way in from the crack. Needs the terrain's chunks (colliders) to bake the ground the fighters walk on.
    /// </summary>
    private static void Asura(Scene scene, List<string> log)
    {
        SceneManager.SetActiveScene(scene);
        foreach (var go in scene.GetRootGameObjects().Where(g => g.name == AsuraGroup).ToArray()) Object.DestroyImmediate(go);
        ProceduralWorld world = scene.GetRootGameObjects().Select(g => g.GetComponent<ProceduralWorld>()).First(w => w != null);
        if (world.GetComponentsInChildren<ProceduralWorldChunk>(true).Length < 100) world.Generate(true);
        Physics.SyncTransforms();
        if (!Ground(world, 100f, 225f, out _)) throw new System.InvalidOperationException("The ruin terrain has no colliders; nothing was placed.");

        var root = new GameObject(AsuraGroup);
        Scene source = EditorSceneManager.OpenScene("Assets/Scenes/Scene Basilt.unity", OpenSceneMode.Additive);
        GameObject land;
        try
        {
            SceneManager.SetActiveScene(scene);
            var all = source.GetRootGameObjects();
            // Fossil rib vault, turned to run along the west terrace.
            var vault = all.SelectMany(g => g.GetComponentsInChildren<Transform>(true)).First(t => t.name.StartsWith("The Unnamed Remnant"));
            Place(vault.gameObject, root.transform, scene, "Fossil rib vault (west, light home)", new Vector3(-100f, 14f - 1.8f, 215f), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 0.55f);
            // Basalt columns along both mountain feet.
            var columns = all.First(g => g.name.Contains("Megavine")).transform.GetChild(0).Cast<Transform>()
                .Where(t => Box(t.gameObject).size.y > 14f && Box(t.gameObject).size.y < 60f).OrderBy(t => t.GetSiblingIndex()).ToArray();
            var random = new System.Random(66);
            int made = 0;
            foreach (Vector2 at in new[] { new Vector2(78f, 200f), new Vector2(92f, 202f), new Vector2(106f, 204f), new Vector2(118f, 206f), new Vector2(126f, 212f), new Vector2(128f, 220f), new Vector2(126f, 230f), new Vector2(118f, 238f), new Vector2(104f, 244f), new Vector2(90f, 246f), new Vector2(78f, 240f), new Vector2(-78f, 200f), new Vector2(-124f, 204f), new Vector2(-130f, 212f), new Vector2(-128f, 222f), new Vector2(-122f, 232f), new Vector2(-112f, 238f), new Vector2(-84f, 240f), new Vector2(-72f, 244f) })
            {
                if (!Level(world, at.x, at.y, out Vector3 point)) continue;
                var piece = columns[(made * 7 + 3) % columns.Length];
                float s = Mathf.Lerp(0.4f, 0.6f, (float)random.NextDouble());
                Place(piece.gameObject, root.transform, scene, "Basalt column " + (++made), point + Vector3.down * 1f, Quaternion.Euler(0f, random.Next(6) * 60f + 10f, 0f), new Vector3(s, s * 0.8f, s));
            }
            log.Add("basalt columns " + made + " on level ground");
            land = Object.Instantiate(all.First(g => g.GetComponent<AsuraTerritory>() != null));
            SceneManager.MoveGameObjectToScene(land, scene);
        }
        finally { EditorSceneManager.CloseScene(source, true); SceneManager.SetActiveScene(scene); }
        land.name = "Asura territory";
        land.transform.SetParent(root.transform, false);
        Physics.SyncTransforms();

        AsuraSurfaceMap map = BakeRuins(log);
        var territory = land.GetComponent<AsuraTerritory>();
        // The coverage overlay is a development view (F8 and a HUD button).
        var overlay = land.GetComponent<AsuraTerritoryOverlay>(); if (overlay != null) Object.DestroyImmediate(overlay);
        territory.surfaceMap = map;
        territory.influenceRadius = 45f; territory.minimumLinkDistance = 30f; territory.maximumLinkDistance = 75f;
        territory.maximumNodesPerHome = 6; territory.initialPopulation = 10; territory.vineSpawnChance = 0f;
        foreach (var node in land.GetComponentsInChildren<AsuraLinkage>(true).Where(n => !n.Permanent).ToArray()) Object.DestroyImmediate(node.gameObject);
        foreach (var home in land.GetComponentsInChildren<AsuraHome>(true))
        {
            bool light = home.name.StartsWith("Light");
            home.populationCap = 22; home.spawnsPerSecond = 0.4f;
            Seat(home, map, light ? new Vector3(-100f, 14f, 214f) : new Vector3(112f, 14f, 226f), log);
            var spots = light ? new[] { new Vector3(-72f, 14f, 222f), new Vector3(-46f, 18f, 206f), new Vector3(-24f, 20f, 222f), new Vector3(-62f, 20f, 252f) }
                : new[] { new Vector3(82f, 18f, 232f), new Vector3(60f, 18f, 206f), new Vector3(42f, 18f, 222f), new Vector3(66f, 18f, 262f) };
            int k = 0;
            foreach (Vector3 spot in spots)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(territory.linkagePrefab.gameObject);
                go.transform.SetParent(land.transform, false);
                go.name = home.name + " / outpost " + (++k);
                var node = go.GetComponent<AsuraLinkage>();
                node.home = home;
                Seat(node, map, spot, log);
                var so = new SerializedObject(node);
                so.FindProperty("initialPolarity").enumValueIndex = (int)(light ? CreaturePolarity.Light : CreaturePolarity.Dark);
                so.ApplyModifiedPropertiesWithoutUndo();
                var material = home.GetComponentInChildren<Renderer>().sharedMaterial;
                foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterial = material;
            }
            var reach = map.Distances(home.surfaceIndex, 4000f);
            var other = land.GetComponentsInChildren<AsuraHome>(true).First(h => h != home);
            log.Add("way to the other home: " + (other.surfaceIndex >= 0 && reach.ContainsKey(map.Nearest(other.name.StartsWith("Light") ? new Vector3(-100f, 14f, 214f) : new Vector3(112f, 14f, 226f), 20f))));
            log.Add(home.name + " ground x " + reach.Keys.Min(k => map.surfaces[k].position.x).ToString("0") + ".." + reach.Keys.Max(k => map.surfaces[k].position.x).ToString("0"));
            log.Add(home.name + " reaches " + reach.Count + " of " + map.surfaces.Length + " ground points");
        }
        var arms = new GameObject("Weapons on the way in").transform;
        arms.SetParent(root.transform, false);
        float x = -8f;
        foreach (string weapon in new[] { "Spear", "Greatsword", "Boomerang", "Chainsaw", "BlastCore" })
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(P + "Asura/" + weapon + ".prefab");
            x += 5f;
            if (prefab == null || !Ground(world, x, 219f, out Vector3 point)) { log.Add("weapon not placed " + weapon); continue; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, arms);
            go.transform.position = point + Vector3.up * 1.1f;
            Settle(go, 1.1f);
        }
        EditorUtility.SetDirty(territory);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    private static void Seat(AsuraLinkage node, AsuraSurfaceMap map, Vector3 near, List<string> log)
    {
        int index = map.Nearest(near, 20f);
        if (index < 0) { log.Add("no ground for " + node.name + " near " + near); node.transform.position = near; return; }
        node.surfaceIndex = index;
        node.transform.position = map.surfaces[index].position + Vector3.up * 0.1f;
        log.Add(node.name + " at " + node.transform.position.ToString("0"));
        EditorUtility.SetDirty(node);
    }

    /// <summary>The lowest ground of a column's footprint, only where that footprint is nearly flat.</summary>
    private static bool Level(ProceduralWorld world, float x, float z, out Vector3 point)
    {
        if (!Ground(world, x, z, out point)) return false;
        float low = point.y, high = point.y;
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI / 4f;
            if (!Ground(world, x + Mathf.Cos(a) * 5f, z + Mathf.Sin(a) * 5f, out Vector3 side)) return false;
            low = Mathf.Min(low, side.y); high = Mathf.Max(high, side.y);
        }
        point.y = low;
        return high - low < 4.5f;
    }

    private static bool Ground(ProceduralWorld world, float x, float z, out Vector3 point)
    {
        point = default;
        foreach (var hit in Physics.RaycastAll(new Vector3(x, 75f, z), Vector3.down, 100f, 1 << 7, QueryTriggerInteraction.Ignore).OrderByDescending(h => h.point.y))
            if (world.OwnsCollider(hit.collider)) { point = hit.point; return true; }
        return false;
    }

    private static Bounds Box(GameObject go)
    {
        var r = go.GetComponentsInChildren<Renderer>(true);
        Bounds b = r[0].bounds;
        foreach (var x in r) b.Encapsulate(x.bounds);
        return b;
    }

    /// <summary>A copy turned and scaled round the middle of its foot, which lands at the given point.</summary>
    private static void Place(GameObject original, Transform parent, Scene scene, string name, Vector3 foot, Quaternion turn, Vector3 scale)
    {
        Bounds b = Box(original);
        var pivot = new GameObject(name);
        SceneManager.MoveGameObjectToScene(pivot, scene);
        pivot.transform.position = new Vector3(b.center.x, b.min.y, b.center.z);
        var copy = Object.Instantiate(original, original.transform.position, original.transform.rotation, pivot.transform);
        copy.transform.localScale = original.transform.lossyScale;
        pivot.transform.SetParent(parent, true);
        pivot.transform.SetPositionAndRotation(foot, turn);
        pivot.transform.localScale = scale;
    }

    /// <summary>The walkable ground of the ruin terraces, sampled the way AsuraTerritorySetup.Bake does for Scene Basilt.</summary>
    private static AsuraSurfaceMap BakeRuins(List<string> log)
    {
        var map = AssetDatabase.LoadAssetAtPath<AsuraSurfaceMap>(SurfacePath);
        if (map == null) { map = ScriptableObject.CreateInstance<AsuraSurfaceMap>(); AssetDatabase.CreateAsset(map, SurfacePath); }
        map.bounds = new Bounds(new Vector3(0f, 25f, 246f), new Vector3(304f, 50f, 124f));
        map.spacing = 6f;
        var samples = new List<AsuraSurfaceMap.Surface>();
        var cells = new Dictionary<Vector2Int, List<int>>();
        for (int z = 198; z <= 306; z += 6)
            for (int x = -150; x <= 150; x += 6)
            {
                // The towers are built at run time, so their ground is left out here.
                if (Vector2.Distance(new Vector2(x, z), new Vector2(4f, 250f)) < 27f) continue;
                // The lip of the crack: fighters walking here fell in.
                if ((z < 208 && x > -80 && x < 44) || (z < 215 && x > -6 && x < 32)) continue;
                var list = new List<int>();
                float previous = -1000f;
                foreach (var hit in Physics.RaycastAll(new Vector3(x, 75f, z), Vector3.down, 85f, 1 << 7, QueryTriggerInteraction.Ignore).OrderBy(h => h.point.y))
                {
                    if (hit.normal.y < 0.72f || hit.point.y < 4f || hit.point.y - previous < 1.5f || !map.bounds.Contains(hit.point)) continue;
                    if (Physics.CheckCapsule(hit.point + Vector3.up * 1.05f, hit.point + Vector3.up * 1.85f, 0.7f, 1 << 7, QueryTriggerInteraction.Ignore)) continue;
                    previous = hit.point.y;
                    list.Add(samples.Count);
                    samples.Add(new AsuraSurfaceMap.Surface { position = hit.point, area = 36f / hit.normal.y });
                }
                cells[new Vector2Int(x, z)] = list;
            }
        foreach (var cell in cells)
            foreach (int index in cell.Value)
            {
                var neighbours = new List<int>();
                Vector3 a = samples[index].position;
                for (int dz = -6; dz <= 6; dz += 6)
                    for (int dx = -6; dx <= 6; dx += 6)
                    {
                        if ((dx == 0 && dz == 0) || !cells.TryGetValue(cell.Key + new Vector2Int(dx, dz), out var others)) continue;
                        foreach (int other in others)
                        {
                            Vector3 b = samples[other].position;
                            // Terraces here step by 3.5 m: a little more climb than in Scene Basilt is allowed.
                            if (Mathf.Abs(a.y - b.y) > new Vector2(dx, dz).magnitude * 0.9f) continue;
                            if (Physics.Linecast(a + Vector3.up * 1.2f, b + Vector3.up * 1.2f, 1 << 7, QueryTriggerInteraction.Ignore)) continue;
                            bool valid = true;
                            for (int j = 1; j <= 3 && valid; j++)
                            {
                                Vector3 p = Vector3.Lerp(a, b, j / 4f);
                                valid = Physics.RaycastAll(p + Vector3.up * 2f, Vector3.down, 4f, 1 << 7, QueryTriggerInteraction.Ignore).Any(h => h.normal.y >= 0.5f);
                            }
                            if (valid) neighbours.Add(other);
                        }
                    }
                samples[index].neighbours = neighbours.ToArray();
            }
        map.surfaces = samples.ToArray();
        EditorUtility.SetDirty(map);
        AssetDatabase.SaveAssetIfDirty(map);
        log.Add("ruin ground points " + samples.Count);
        return map;
    }

    // ---------------- Fishing scene ----------------

    private static void Fishing(Scene scene, List<string> log)
    {
        string[] skip = { "Soft Light", "PlayerObjects", "WwiseGlobal", "Flight Reference Scenery", "Island Overview Camera (enable for showcase)", "Creature Distance Relevance" };
        Scene source = EditorSceneManager.OpenScene("Assets/Scenes/Scene-Fishing.unity", OpenSceneMode.Additive);
        try
        {
            // One parent for everything, so references between the copied objects stay inside the copy.
            var carrier = new GameObject(FishingGroup);
            SceneManager.MoveGameObjectToScene(carrier, source);
            foreach (var go in source.GetRootGameObjects())
                if (go != carrier && !skip.Contains(go.name)) go.transform.SetParent(carrier.transform, true);
            SceneManager.SetActiveScene(scene);
            var copy = Object.Instantiate(carrier);
            copy.name = FishingGroup;
            SceneManager.MoveGameObjectToScene(copy, scene);
            int moved = Retarget(copy, source, scene, out int cleared);
            copy.transform.position = FishingOffset;
            // It would pull the player up to the island from anywhere below it.
            foreach (var recovery in copy.GetComponentsInChildren<IslandRecovery>(true)) Object.DestroyImmediate(recovery);
            var frame = copy.GetComponentInChildren<MovingFrame>(true);
            log.Add("Fishing: " + copy.GetComponentsInChildren<Creature>(true).Length + " creatures, references moved " + moved + ", cleared " + cleared + ", island at " + (frame != null ? frame.transform.position.ToString("0") : "none"));
        }
        finally
        {
            EditorSceneManager.CloseScene(source, true);
            SceneManager.SetActiveScene(scene);
        }
    }

    /// <summary>References that still point into the source scene (its player, HUD ...) go to Scene_World's of the same type.</summary>
    private static int Retarget(GameObject copy, Scene source, Scene target, out int cleared)
    {
        int moved = 0; cleared = 0;
        foreach (var component in copy.GetComponentsInChildren<Component>(true))
        {
            if (component == null || component is Transform) continue;
            var so = new SerializedObject(component);
            var it = so.GetIterator();
            bool changed = false;
            while (it.Next(true))
            {
                if (it.propertyType != SerializedPropertyType.ObjectReference || it.objectReferenceValue == null || it.name == "m_GameObject") continue;
                Object value = it.objectReferenceValue;
                GameObject owner = value is GameObject g ? g : value is Component c ? c.gameObject : null;
                if (owner == null || owner.scene != source) continue;
                Object found = null;
                var controller = owner.GetComponentInParent<SmoothFirstPersonController>();
                var own = target.GetRootGameObjects().Select(r => r.GetComponentInChildren<SmoothFirstPersonController>(true)).FirstOrDefault(x => x != null);
                if (controller != null && own != null) found = value is GameObject ? own.gameObject : own.GetComponent(value.GetType());
                it.objectReferenceValue = found;
                changed = true;
                if (found != null) moved++; else cleared++;
            }
            if (changed) so.ApplyModifiedPropertiesWithoutUndo();
        }
        return moved;
    }
}
