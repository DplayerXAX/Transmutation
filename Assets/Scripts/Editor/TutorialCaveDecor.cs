using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Decorates the underground tutorial in Scene_World with the world's own decorator (WorldDecorator.PlanPieces, the
/// inner-world shapes and materials) and bakes the result: merged meshes in Assets/Generated/TutorialDecor and
/// Resources/TutorialCaveDecor.prefab, which TutorialCaveDecorBoot puts under the tutorial group at Play.
/// The scene is read, never saved. Run from the menu, by writing Temp/TutorialDecor.request with Scene_World open,
/// or in batch (-executeMethod TutorialCaveDecor.Batch). Stills go to ArtCaptures/TutorialDecor.
/// </summary>
[InitializeOnLoad]
public static class TutorialCaveDecor
{
    private const string Request = "Temp/TutorialDecor.request", Status = "Temp/TutorialDecor.status";
    private const string Folder = "Assets/Generated/TutorialDecor", MeshPath = Folder + "/TutorialCaveDecor meshes.asset";
    private const string PrefabPath = "Assets/Resources/" + TutorialCaveDecorBoot.PrefabName + ".prefab";
    private const string Captures = "ArtCaptures/TutorialDecor";
    private const float Cell = 20f;
    private const int Seed = 1212, Variants = 8;

    static TutorialCaveDecor() { EditorApplication.update += Poll; }

    private static void Poll()
    {
        if (!File.Exists(Request) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        File.Delete(Request);
        try { File.WriteAllText(Status, Run()); }
        catch (System.Exception error) { File.WriteAllText(Status, "error: " + error); }
    }

    [MenuItem("Tools/Capstone/Tutorial Cave/Bake Cave Decor (Scene_World open, scene not saved)")]
    private static void Menu() { Debug.Log("Tutorial cave decor: " + Run()); }

    public static void Batch()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Scene_World.unity");
        string result = Run();
        Directory.CreateDirectory("Logs");
        File.WriteAllText("Logs/TutorialDecor.txt", result);
        Debug.Log("Tutorial cave decor: " + result);
    }

    private static WorldDecorator.Kind Kind(string name, DecorShapes.Shape shape, bool glow, float clusters, int min, int max, float radius,
        float minScale, float maxScale, float minY, float maxY, float align, float patch, float coverage)
    {
        return new WorldDecorator.Kind
        {
            name = name, shape = shape, group = glow ? WorldDecorator.Group.InnerGlow : WorldDecorator.Group.Inner, inner = true,
            clustersPer1000m2 = clusters, membersPerCluster = new Vector2Int(min, max), clusterRadius = radius,
            scaleRange = new Vector2(minScale, maxScale), normalYRange = new Vector2(minY, maxY), alignToNormal = align,
            sink = 0.04f, patchSize = patch, patchCoverage = coverage, uniformClusters = true,
        };
    }

    // Floors stay low so signs, creatures and the way through stay readable; walls and ceilings carry the tall growths.
    private static List<WorldDecorator.Kind> Kinds() => new List<WorldDecorator.Kind>
    {
        Kind("Floor Pebbles", DecorShapes.Shape.Pebbles, false, 22f, 1, 3, 4f, 0.45f, 1f, 0.6f, 1f, 0.9f, 16f, 0.6f),
        Kind("Floor Carpets", DecorShapes.Shape.ShellTentacle, false, 5f, 6, 12, 2.2f, 0.3f, 0.55f, 0.6f, 1f, 0.95f, 14f, 0.45f),
        Kind("Floor Crystals", DecorShapes.Shape.Shards, true, 10f, 2, 5, 2.5f, 0.3f, 0.7f, 0.6f, 1f, 0.8f, 18f, 0.5f),
        Kind("Floor Sacs", DecorShapes.Shape.Bladders, true, 9f, 1, 4, 2.5f, 0.35f, 0.75f, 0.6f, 1f, 0.8f, 15f, 0.5f),
        Kind("Floor Mushrooms", DecorShapes.Shape.Mushrooms, false, 8f, 2, 5, 3f, 0.4f, 0.85f, 0.6f, 1f, 0.3f, 15f, 0.5f),
        Kind("Wall Tentacles", DecorShapes.Shape.ShellTentacle, false, 6f, 4, 9, 3.5f, 0.6f, 1.3f, -0.45f, 0.6f, 0.85f, 18f, 0.5f),
        Kind("Wall Crystals", DecorShapes.Shape.Shards, true, 10f, 2, 5, 3f, 0.35f, 0.9f, -0.45f, 0.6f, 0.8f, 20f, 0.5f),
        Kind("Wall Creepers", DecorShapes.Shape.Creepers, false, 9f, 1, 4, 4f, 0.7f, 1.4f, -0.45f, 0.6f, 1f, 16f, 0.55f),
        Kind("Wall Fronds", DecorShapes.Shape.Fronds, false, 6f, 1, 3, 4f, 0.6f, 1.1f, -0.2f, 0.6f, 0.6f, 16f, 0.5f),
        Kind("Ceiling Beards", DecorShapes.Shape.Needles, false, 10f, 3, 6, 3f, 0.7f, 1.4f, -1f, -0.45f, 0.9f, 16f, 0.55f),
        Kind("Ceiling Veils", DecorShapes.Shape.Ribbon, false, 6f, 2, 4, 3f, 0.45f, 1f, -1f, -0.45f, 0.95f, 18f, 0.5f),
        Kind("Ceiling Stalks", DecorShapes.Shape.HangingStalk, true, 9f, 1, 4, 3f, 0.6f, 1.3f, -1f, -0.45f, 0.95f, 15f, 0.5f),
        Kind("Ceiling Crystals", DecorShapes.Shape.Shards, true, 8f, 2, 5, 3f, 0.35f, 0.9f, -1f, -0.45f, 0.8f, 20f, 0.5f),
    };

    private static void Set(object target, string field, object value) =>
        target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).SetValue(target, value);

    public static string Run()
    {
        Scene scene = SceneManager.GetActiveScene();
        Transform root = null;
        foreach (GameObject candidate in scene.GetRootGameObjects())
            if (candidate.name == TutorialCaveDecorBoot.RootName) root = candidate.transform;
        if (root == null) return "refused: no '" + TutorialCaveDecorBoot.RootName + "' in " + scene.name;
        Transform meshes = null;
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == "Original underground terrain") meshes = t;
        if (meshes == null) return "refused: no Original underground terrain";

        var temporary = new List<Object>();
        var report = new StringBuilder();
        try
        {
            // The cave's triangles as the decorator's "inner" submesh, so the inner-world rules apply to all of them.
            var chunks = new List<GameObject>();
            float area = 0f;
            foreach (MeshFilter filter in meshes.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh source = filter.sharedMesh;
                if (source == null || !filter.gameObject.activeInHierarchy || !filter.name.StartsWith("Tutorial World Chunk")) continue;
                var all = new List<int>();
                for (int s = 0; s < source.subMeshCount; s++) all.AddRange(source.GetTriangles(s));
                var copy = new Mesh { hideFlags = HideFlags.HideAndDontSave, indexFormat = source.indexFormat };
                copy.vertices = source.vertices; copy.normals = source.normals;
                copy.subMeshCount = 2;
                copy.SetTriangles(new int[0], 0); copy.SetTriangles(all, 1);
                var chunk = new GameObject("decor source " + filter.name, typeof(MeshFilter)) { hideFlags = HideFlags.HideAndDontSave };
                chunk.transform.SetPositionAndRotation(filter.transform.position, filter.transform.rotation);
                chunk.transform.localScale = filter.transform.lossyScale;
                chunk.GetComponent<MeshFilter>().sharedMesh = copy;
                chunks.Add(chunk); temporary.Add(chunk); temporary.Add(copy);
                area += source.bounds.size.x * source.bounds.size.z;
            }
            if (chunks.Count == 0) return "refused: the tutorial has no meshes";

            var holder = new GameObject("decor planner") { hideFlags = HideFlags.HideAndDontSave };
            holder.SetActive(false); temporary.Add(holder);
            WorldDecorator planner = holder.AddComponent<WorldDecorator>();
            List<WorldDecorator.Kind> kinds = Kinds();
            Set(planner, "seed", Seed); Set(planner, "variantsPerShape", Variants); Set(planner, "spawnClearRadius", 0f);
            Set(planner, "density", 1f); Set(planner, "clusterFullness", 0.8f); Set(planner, "kinds", kinds);

            // Keep signs, creatures, lights and props clear.
            var reserved = new List<Bounds>();
            foreach (Transform child in root)
            {
                if (child == meshes || child.name == TutorialCaveDecorBoot.ObjectName) continue;
                foreach (Renderer renderer in child.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer.transform.IsChildOf(meshes)) continue;
                    Bounds b = renderer.bounds;
                    if (b.size.magnitude > 30f) continue;
                    b.Expand(1.2f); reserved.Add(b);
                }
            }

            List<WorldDecorator.BakedPiece> pieces = planner.PlanPieces(chunks, default, null);

            var shapes = new Dictionary<DecorShapes.Shape, DecorMesh[]>();
            var buffers = new Dictionary<(bool glow, int x, int z), (List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t)>();
            var counts = new int[kinds.Count];
            var random = new System.Random(Seed);
            int skipped = 0, vertices = 0;
            Matrix4x4 toRoot = root.worldToLocalMatrix;
            foreach (WorldDecorator.BakedPiece piece in pieces)
            {
                // Nothing where the player starts (the group's origin).
                bool blocked = (piece.position - root.position).magnitude < 6f;
                foreach (Bounds b in reserved) if (b.Contains(piece.position)) { blocked = true; break; }
                if (blocked) { skipped++; continue; }
                WorldDecorator.Kind kind = kinds[piece.kind];
                if (!shapes.TryGetValue(kind.shape, out DecorMesh[] list))
                {
                    list = new DecorMesh[Variants];
                    for (int i = 0; i < Variants; i++) list[i] = DecorShapes.Build(kind.shape, Seed * 7919 + i * 104729 + (int)kind.shape * 1299709);
                    shapes.Add(kind.shape, list);
                }
                DecorMesh shape = list[piece.variant];
                Vector3 local = toRoot.MultiplyPoint3x4(piece.position);
                var key = (kind.group == WorldDecorator.Group.InnerGlow, Mathf.FloorToInt(local.x / Cell), Mathf.FloorToInt(local.z / Cell));
                if (!buffers.TryGetValue(key, out var buffer))
                {
                    buffer = (new List<Vector3>(), new List<Vector3>(), new List<Vector2>(), new List<int>());
                    buffers.Add(key, buffer);
                }
                Matrix4x4 place = toRoot * Matrix4x4.TRS(piece.position, piece.rotation, Vector3.one * piece.scale);
                int start = buffer.v.Count;
                float pieceRandom = (float)random.NextDouble();
                for (int i = 0; i < shape.vertices.Count; i++)
                {
                    buffer.v.Add(place.MultiplyPoint3x4(shape.vertices[i]));
                    buffer.n.Add(place.MultiplyVector(shape.normals[i]).normalized);
                    buffer.uv.Add(new Vector2(shape.lengths[i], pieceRandom));
                }
                foreach (int index in shape.triangles) buffer.t.Add(start + index);
                counts[piece.kind]++; vertices += shape.vertices.Count;
            }

            // Assets: one file of meshes, one prefab.
            Directory.CreateDirectory(Folder); Directory.CreateDirectory("Assets/Resources");
            AssetDatabase.DeleteAsset(MeshPath);
            Material shell = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/World/MAT_Decor_InnerShell.mat");
            Material glow = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/World/MAT_Decor_InnerGlow.mat");
            var built = new GameObject(TutorialCaveDecorBoot.ObjectName);
            bool first = true;
            foreach (var entry in buffers)
            {
                var mesh = new Mesh
                {
                    name = (entry.Key.glow ? "Glow " : "Shell ") + entry.Key.x + " " + entry.Key.z,
                    indexFormat = entry.Value.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16,
                };
                mesh.SetVertices(entry.Value.v); mesh.SetNormals(entry.Value.n); mesh.SetUVs(0, entry.Value.uv); mesh.SetTriangles(entry.Value.t, 0);
                mesh.RecalculateBounds();
                Bounds bounds = mesh.bounds; bounds.Expand(2f); mesh.bounds = bounds; // Room for the shader's sway.
                MeshUtility.SetMeshCompression(mesh, ModelImporterMeshCompression.Medium);
                MeshUtility.Optimize(mesh);
                if (first) { AssetDatabase.CreateAsset(mesh, MeshPath); first = false; } else AssetDatabase.AddObjectToAsset(mesh, MeshPath);
                var part = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
                part.transform.SetParent(built.transform, false);
                part.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = part.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = entry.Key.glow ? glow : shell;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            AssetDatabase.SaveAssets();
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(built, PrefabPath);
            Object.DestroyImmediate(built);
            AssetDatabase.SaveAssets();

            report.AppendLine("done: " + (pieces.Count - skipped) + " pieces (" + skipped + " kept clear of contents), " + vertices + " vertices, " +
                buffers.Count + " meshes, " + chunks.Count + " cave meshes, " + reserved.Count + " reserved boxes");
            for (int k = 0; k < kinds.Count; k++) report.AppendLine("  " + kinds[k].name + ": " + counts[k]);
            report.Append(Capture(root, prefab));
        }
        finally
        {
            foreach (Object o in temporary) if (o != null) Object.DestroyImmediate(o);
        }
        return report.ToString();
    }

    // Views in tutorial metres (x east, z north, spawn at the origin): position, yaw, pitch.
    private static readonly (string name, Vector3 at, float yaw, float pitch)[] Views =
    {
        ("1_spawn_east", new Vector3(0f, 0.9f, 0f), 90f, 0f),
        ("2_basin_east", new Vector3(16f, -2.5f, 0f), 90f, -8f),
        ("3_basin_west", new Vector3(30f, -1.5f, -4f), 270f, -5f),
        ("4_ceiling", new Vector3(22f, -2f, 4f), 60f, -40f),
        ("5_chamber2", new Vector3(47f, 8f, -6f), 200f, 0f),
        ("6_niche", new Vector3(12f, 0f, -8f), 180f, 0f),
    };

    private static string Capture(Transform root, GameObject prefab)
    {
        Directory.CreateDirectory(Captures);
        var report = new StringBuilder();
        var shown = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        shown.hideFlags = HideFlags.HideAndDontSave;
        shown.transform.SetParent(root, false);
        var cameraObject = new GameObject("decor capture camera") { hideFlags = HideFlags.HideAndDontSave };
        var camera = cameraObject.AddComponent<Camera>();
        camera.fieldOfView = 70f; camera.nearClipPlane = 0.1f; camera.farClipPlane = 300f; camera.enabled = false;
        var target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
        var picture = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        try
        {
            for (int pass = 0; pass < 2; pass++)
            {
                shown.SetActive(pass == 1);
                foreach (var view in Views)
                {
                    camera.transform.SetPositionAndRotation(root.TransformPoint(view.at), root.rotation * Quaternion.Euler(-view.pitch, view.yaw, 0f));
                    camera.targetTexture = target;
                    camera.Render();
                    RenderTexture.active = target;
                    picture.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); picture.Apply();
                    RenderTexture.active = null; camera.targetTexture = null;
                    File.WriteAllBytes(Captures + "/" + view.name + (pass == 0 ? "_before" : "_after") + ".png", picture.EncodeToPNG());
                }
            }
            report.AppendLine("stills: " + Captures);
        }
        finally
        {
            Object.DestroyImmediate(cameraObject); Object.DestroyImmediate(shown);
            target.Release(); Object.DestroyImmediate(target); Object.DestroyImmediate(picture);
        }
        return report.ToString();
    }
}
