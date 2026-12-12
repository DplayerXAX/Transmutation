using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Where every creature sits in the hand: the player picks up each creature prefab in turn and a picture is taken
/// from the player's camera. No menu, and not in Scene_World: it builds a small unsaved scene (floor, light, player).
///   - In the open Editor: write anything to Temp/HeldCapture.request (refused while the open scene has unsaved
///     changes; the scene that was open is opened again afterwards). Progress: Temp/HeldCapture.status.
///   - Batch: Unity.exe -batchmode -projectPath P -executeMethod HeldCreatureCapture.Batch
/// Pictures, contact sheets and report.txt: ArtCaptures/HeldCreatures/. The report gives, per prefab, where the
/// creature's visible middle is from the camera (right, up, forward) and the gap between the right hand and the
/// nearest point of its visible box.
/// </summary>
[InitializeOnLoad]
public static class HeldCreatureCapture
{
    private const string Key = "HeldCreatureCapture", Request = "Temp/HeldCapture.request", Status = "Temp/HeldCapture.status";
    // Unity empties Temp when it starts, so a batch run reads its request from Logs.
    private const string BatchRequest = "Logs/HeldCapture.request";
    private const string Folder = "ArtCaptures/HeldCreatures", PlayerPath = "Assets/Prefabs/Player/PlayerObjects.prefab";
    private const int W = 1280, H = 720, ThumbW = 320, ThumbH = 180, Columns = 5, Rows = 5;

    private static readonly List<string> prefabs = new List<string>();
    private static readonly List<Color32[]> thumbs = new List<Color32[]>();
    private static readonly StringBuilder report = new StringBuilder();
    private static int index, phase;
    private static double started = -1, waitUntil;
    private static GameObject current;
    private static Creature creature;
    private static string label;
    private static int errorsBefore, errorCount;

    static HeldCreatureCapture() { EditorApplication.update += Tick; Application.logMessageReceived += OnLog; }

    private static bool Running { get => SessionState.GetBool(Key, false); set => SessionState.SetBool(Key, value); }

    private static void OnLog(string text, string stack, LogType type)
    {
        if (Running && (type == LogType.Exception || type == LogType.Error)) errorCount++;
    }

    public static void Batch() { if (File.Exists(BatchRequest)) ReadRequest(BatchRequest); else SessionState.SetString(Key + ".only", ""); Begin(); }

    private static void ReadRequest(string path = Request)
    {
        string only = "";
        foreach (string line in File.ReadAllLines(path))
        {
            string asked = line.Trim();
            if (asked.StartsWith("only:")) only = asked.Substring(5);
            else if (asked.StartsWith("grip:")) SetGrip(asked.Substring(5));
        }
        SessionState.SetString(Key + ".only", only);
        File.Delete(path);
    }

    private static void Begin()
    {
        SessionState.SetString(Key + ".scene", SceneManager.GetActiveScene().path);
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Floor"; floor.layer = 7;
        floor.transform.position = new Vector3(0f, -0.5f, 0f);
        floor.transform.localScale = new Vector3(80f, 1f, 80f);
        var sun = new GameObject("Light").AddComponent<Light>();
        sun.type = LightType.Directional; sun.intensity = 1.2f;
        sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.58f);
        var player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath), scene);
        player.transform.position = new Vector3(0f, 1.2f, 0f);
        started = -1; index = 0; phase = 0;
        Running = true;
        SessionState.SetFloat(Key + ".asked", (float)EditorApplication.timeSinceStartup);
        File.WriteAllText(Status, "entering play");
        EditorApplication.EnterPlaymode();
    }

    private static void Tick()
    {
        if (!Running)
        {
            // After a run: open the scene that was open before.
            string back = SessionState.GetString(Key + ".scene", "");
            if (back.Length > 0 && !EditorApplication.isPlayingOrWillChangePlaymode && !Application.isBatchMode)
            {
                SessionState.SetString(Key + ".scene", "");
                if (File.Exists(back)) EditorSceneManager.OpenScene(back);
            }
            if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode) return;
            // The request may name the prefabs to take ("only: BounceShroom, Squirrel"); anything else takes them all.
            // A line "grip: FuzzCreature; 0 -0.7 0; 0.1 0 0.05; 0 0 0" first sets that type's entry in the grip table
            // (grip in bounds; hand nudge; held rotation), so values can be tried from outside the Editor.
            ReadRequest();
            Scene open = SceneManager.GetActiveScene();
            if (open.isDirty) { File.WriteAllText(Status, "refused: the open scene (" + open.name + ") has unsaved changes"); return; }
            Begin();
            return;
        }
        // Temp/HeldCapture.abort stops a run and leaves Play mode.
        if (File.Exists("Temp/HeldCapture.abort")) { File.Delete("Temp/HeldCapture.abort"); Finish("aborted"); return; }
        if (!EditorApplication.isPlaying)
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode &&
                EditorApplication.timeSinceStartup - SessionState.GetFloat(Key + ".asked", 0f) > 60.0) Finish("play mode did not start, or was stopped before the run finished");
            return;
        }
        try { Step(); }
        catch (System.Exception e) { Finish("error: " + e); }
    }

    private static bool partial;

    private static void Step()
    {
        // Game time, so that nothing is judged while the game stands still (an Editor without focus).
        double now = Time.timeAsDouble;
        if (started < 0)
        {
            started = now; waitUntil = now + 4.0;
            if (!Application.isBatchMode) EditorApplication.ExecuteMenuItem("Window/General/Game");
            prefabs.Clear(); thumbs.Clear(); report.Clear(); errorCount = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset != null && asset.GetComponent<Creature>() != null) prefabs.Add(path);
            }
            prefabs.Sort(System.StringComparer.Ordinal);
            // The spider and its web go last: their web stays behind and catches whatever is put there after them.
            var webs = prefabs.FindAll(path => path.Contains("SkySpider") || path.Contains("SkyWeb"));
            prefabs.RemoveAll(path => webs.Contains(path));
            prefabs.AddRange(webs);
            string only = SessionState.GetString(Key + ".only", "");
            if (only.Length > 0)
            {
                var names = new HashSet<string>();
                foreach (string name in only.Split(',')) names.Add(name.Trim());
                prefabs.RemoveAll(path => !names.Contains(Path.GetFileNameWithoutExtension(path)));
            }
            Directory.CreateDirectory(Folder);
            partial = only.Length > 0;
            if (!partial) foreach (string old in Directory.GetFiles(Folder, "*.png")) File.Delete(old);
            report.AppendLine($"Held creature capture {System.DateTime.Now:yyyy-MM-dd HH:mm}: {prefabs.Count} creature prefabs under Assets/Prefabs.");
            report.AppendLine("centre = the creature's visible middle from the camera (right, up, forward, metres); gap = from the right hand to the nearest point of its visible box.");
            report.AppendLine("sheet = contact sheet number and place (row, column) of its picture.");
            report.AppendLine();
            return;
        }
        if (now < waitUntil) return;
        var carrier = Object.FindFirstObjectByType<PlayerCreatureCarrier>();
        if (carrier == null || carrier.CarryCamera == null) { Finish("no player carrier in the scene"); return; }
        if (index >= prefabs.Count) { if (!partial) Sheets(); Finish("done"); return; }
        // The carrier lets go of what it holds when the game loses focus, so the run waits and takes this creature again.
        if (!Application.isBatchMode && !Application.isFocused)
        {
            if (current != null) Object.Destroy(current);
            current = null; creature = null; phase = 0; waitUntil = now + 0.3;
            File.WriteAllText(Status, $"waiting for the Unity Game view to have focus ({index}/{prefabs.Count} done)");
            return;
        }
        Transform eye = carrier.CarryCamera.transform;
        // A level view straight ahead in every picture, whatever the mouse did meanwhile.
        var controller = Object.FindFirstObjectByType<SmoothFirstPersonController>();
        if (controller != null) controller.SetLook(0f, 0f);

        switch (phase)
        {
            case 0:
            {
                string path = prefabs[index];
                label = Path.GetFileNameWithoutExtension(path);
                errorsBefore = errorCount;
                File.WriteAllText(Status, $"{index + 1}/{prefabs.Count} {label}");
                Vector3 flat = Vector3.ProjectOnPlane(eye.forward, Vector3.up).normalized;
                // Just above the floor: some creatures burst or open when they land hard.
                Vector3 spot = eye.position + flat * 2.5f; spot.y = 0.35f;
                current = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path), spot, Quaternion.identity);
                creature = current.GetComponent<Creature>();
                waitUntil = now + 0.5; phase = 1;
                break;
            }
            case 1:
            {
                if (creature == null) { Note("destroyed itself before it could be picked up"); Next(now); break; }
                if (!carrier.CanRetrieve(creature))
                {
                    string why = !creature.CanBeCarried ? "CanBeCarried is false" :
                        !string.IsNullOrEmpty(creature.PickupActionPrompt) ? "has its own pickup action (" + creature.PickupActionPrompt + ")" : Refusal(creature, carrier);
                    Note("not picked up: " + why); Next(now); break;
                }
                if (!carrier.TryCarryFromInteraction(creature)) { Note("pickup refused by the creature"); Next(now); break; }
                waitUntil = now + 1.3; phase = 2;
                break;
            }
            case 2:
            {
                if (creature == null || carrier.CarriedCreature != creature) { Note("was not in the hand after 1.3 s"); Next(now); break; }
                string file = $"{index:000}_{creature.GetType().Name}__{label}.png";
                Color32[] thumb = Shot(carrier.CarryCamera, Folder + "/" + file);
                thumbs.Add(thumb);
                int sheet = (thumbs.Count - 1) / (Columns * Rows) + 1, place = (thumbs.Count - 1) % (Columns * Rows);
                string measure = "no visible box";
                if (creature.TryGetHoldBounds(out Bounds box))
                {
                    Vector3 centre = eye.InverseTransformPoint(box.center);
                    float radius = Mathf.Max(box.extents.x, Mathf.Max(box.extents.y, box.extents.z));
                    string gap = "no hand anchor";
                    if (carrier.HandAnchor != null) gap = $"{Vector3.Distance(carrier.HandAnchor.position, box.ClosestPoint(carrier.HandAnchor.position)):0.00}";
                    Vector3 screen = carrier.CarryCamera.WorldToViewportPoint(box.center);
                    measure = $"centre ({centre.x:0.00}, {centre.y:0.00}, {centre.z:0.00})  radius {radius:0.00}  gap {gap}  on screen ({screen.x:0.00}, {screen.y:0.00})  floor under it {box.min.y:0.00}";
                    if (carrier.HandAnchor != null)
                    {
                        Vector3 hand = carrier.CarryCamera.WorldToViewportPoint(carrier.HandAnchor.position);
                        bool seen = hand.z > 0f && hand.x > 0f && hand.x < 1f && hand.y > 0f && hand.y < 1f;
                        measure += $"  hand to grip {Vector3.Distance(carrier.HandAnchor.position, carrier.HeldHandPoint):0.00}  hand {(seen ? "in view" : "out of view")}";
                    }
                }
                report.AppendLine($"{index:000}  {creature.GetType().Name,-22} {label,-28} sheet {sheet} ({place / Columns + 1},{place % Columns + 1})  {measure}{(errorCount > errorsBefore ? $"  [{errorCount - errorsBefore} errors logged]" : "")}");
                carrier.Drop();
                Next(now);
                break;
            }
        }
    }

    private static void SetGrip(string text)
    {
        string[] parts = text.Split(';');
        var table = Resources.Load<HoldGripTable>("HoldGrips");
        if (parts.Length < 4 || table == null) return;
        HoldGripTable.Entry entry = table.entries.Find(e => e.creatureType == parts[0].Trim());
        if (entry == null) return;
        entry.gripInBounds = Vec(parts[1]); entry.handNudge = Vec(parts[2]); entry.heldEuler = Vec(parts[3]);
        EditorUtility.SetDirty(table);
        AssetDatabase.SaveAssetIfDirty(table);
    }

    private static Vector3 Vec(string text)
    {
        string[] n = text.Trim().Split(' ');
        var c = System.Globalization.CultureInfo.InvariantCulture;
        return new Vector3(float.Parse(n[0], c), float.Parse(n[1], c), float.Parse(n[2], c));
    }

    private static string Refusal(Creature creature, PlayerCreatureCarrier carrier)
    {
        float size = CreatureBounds.TryMeasure(creature.transform, out Bounds b) ? Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) : 0f;
        if (!creature.IgnoreCarrySizeLimit && size > 2.2f) return $"too big ({size:0.0} m across, the limit is 2.2 m)";
        if (creature.IsConsumptionPending) return "being eaten";
        if (creature.IsCarried || creature.IsBubbleCaptured) return "already carried or in a bubble";
        if (!creature.isActiveAndEnabled) return "its Creature component is switched off";
        if (BoneChild.IsCradled(creature)) return "bound to a bone";
        if (ReflectionSpotlight.IsFrozen(creature)) return "frozen by a spotlight";
        if (creature.TryGetComponent<WebCapture>(out var web) && web.IsCaptured) return "caught in a web";
        return $"refused, cause not found (size {size:0.0} m, ignores the size limit: {creature.IgnoreCarrySizeLimit})";
    }

    private static void Note(string text)
    {
        report.AppendLine($"{index:000}  {(creature != null ? creature.GetType().Name : "?"),-22} {label,-28} {text}{(errorCount > errorsBefore ? $"  [{errorCount - errorsBefore} errors logged]" : "")}");
    }

    private static void Next(double now)
    {
        if (current != null) Object.Destroy(current);
        current = null; creature = null;
        index++; phase = 0; waitUntil = now + 0.35;
        File.WriteAllText(Folder + (partial ? "/report_only.txt" : "/report.txt"), report.ToString());
    }

    private static Color32[] Shot(Camera cam, string path)
    {
        var rt = new RenderTexture(W, H, 24);
        RenderTexture old = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = old;
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(path, tex.EncodeToPNG());
        // A quarter-size copy for the contact sheet (every fourth pixel).
        Color32[] full = tex.GetPixels32();
        var small = new Color32[ThumbW * ThumbH];
        for (int y = 0; y < ThumbH; y++)
            for (int x = 0; x < ThumbW; x++) small[y * ThumbW + x] = full[y * 4 * W + x * 4];
        Object.DestroyImmediate(tex);
        rt.Release();
        Object.DestroyImmediate(rt);
        return small;
    }

    private static void Sheets()
    {
        int per = Columns * Rows;
        for (int s = 0; s * per < thumbs.Count; s++)
        {
            var sheet = new Texture2D(ThumbW * Columns, ThumbH * Rows, TextureFormat.RGB24, false);
            var pixels = new Color32[sheet.width * sheet.height];
            for (int i = 0; i < per && s * per + i < thumbs.Count; i++)
            {
                Color32[] thumb = thumbs[s * per + i];
                int column = i % Columns, row = Rows - 1 - i / Columns;   // first picture top left
                for (int y = 0; y < ThumbH; y++)
                    System.Array.Copy(thumb, y * ThumbW, pixels, (row * ThumbH + y) * sheet.width + column * ThumbW, ThumbW);
            }
            sheet.SetPixels32(pixels);
            File.WriteAllBytes($"{Folder}/sheet_{s + 1}.png", sheet.EncodeToPNG());
            Object.DestroyImmediate(sheet);
        }
        File.WriteAllText(Folder + (partial ? "/report_only.txt" : "/report.txt"), report.ToString());
    }

    private static void Finish(string status)
    {
        Running = false;
        if (report.Length > 0) { Directory.CreateDirectory(Folder); File.WriteAllText(Folder + (partial ? "/report_only.txt" : "/report.txt"), report + "\nfinished: " + status + "\n"); }
        File.WriteAllText(Status, status);
        UnityEngine.Debug.Log("Held creature capture: " + status);
        if (Application.isBatchMode) EditorApplication.Exit(status == "done" ? 0 : 3);
        else if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
    }
}
