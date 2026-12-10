using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Stills of the tutorial's meteor film (TutorialMeteor) in Scene_World, taken in Play mode without walking the
/// tutorial: the player is put at the forest exit, the meteor is started, and one still per shot is written to
/// ArtCaptures/TutorialMeteor. The stills are the film camera's picture; the black bars are not in them.
///   - In the open Editor: write anything to Temp/MeteorPreview.request (Scene_World open, or an unchanged scene);
///     progress is in Temp/MeteorPreview.status. Play mode ends by itself.
///   - Batch: Unity.exe -batchmode -projectPath . -executeMethod TutorialMeteorPreview.Batch
/// Nothing is saved to the scene.
/// </summary>
[InitializeOnLoad]
public static class TutorialMeteorPreview
{
    private const string ScenePath = "Assets/Scenes/Scene_World.unity";
    private const string Request = "Temp/MeteorPreview.request", Status = "Temp/MeteorPreview.status";
    private const string Folder = "ArtCaptures/TutorialMeteor", Key = "TutorialMeteorPreview";
    private static readonly Vector2 Exit = new Vector2(-134f, -97f);   // the forest exit of the tutorial (World README)

    private static double started = -1, stepAt;
    private static int step;
    private static TutorialMeteor meteor;
    private static float begunAt;

    static TutorialMeteorPreview() { EditorApplication.update += Tick; }

    private static bool Running { get => SessionState.GetBool(Key, false); set => SessionState.SetBool(Key, value); }

    public static void Batch()
    {
        EditorSettings.asyncShaderCompilation = false;
        EditorSceneManager.OpenScene(ScenePath);
        started = -1; step = 0; meteor = null;
        Running = true;
        SessionState.SetFloat(Key + ".asked", (float)EditorApplication.timeSinceStartup);
        EditorApplication.EnterPlaymode();
    }

    private static void Tick()
    {
        if (!Running)
        {
            if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode) return;
            File.Delete(Request);
            Scene open = SceneManager.GetActiveScene();
            if (open.path != ScenePath)
            {
                if (open.isDirty) { File.WriteAllText(Status, "refused: the open scene (" + open.name + ") has unsaved changes"); return; }
                EditorSceneManager.OpenScene(ScenePath);
            }
            // Play mode may start without reloading the scripts, so the last run's state is cleared here.
            started = -1; step = 0; meteor = null;
            Running = true;
            SessionState.SetFloat(Key + ".asked", (float)EditorApplication.timeSinceStartup);
            File.WriteAllText(Status, "entering play");
            EditorApplication.EnterPlaymode();
            return;
        }
        if (!EditorApplication.isPlaying)
        {
            // Play mode never came (compile errors, say): give up so the next request can run.
            if (!EditorApplication.isPlayingOrWillChangePlaymode &&
                EditorApplication.timeSinceStartup - SessionState.GetFloat(Key + ".asked", 0f) > 60.0) Finish("play mode did not start");
            return;
        }
        try { Step(); }
        catch (System.Exception e) { Finish("error: " + e); }
    }

    private static void Step()
    {
        if (started < 0) started = EditorApplication.timeSinceStartup;
        double t = EditorApplication.timeSinceStartup - started;
        if (t > 420) { Finish("timeout at step " + step); return; }
        var controller = Object.FindFirstObjectByType<SmoothFirstPersonController>();
        if (step == 0)
        {
            var world = Object.FindFirstObjectByType<ProceduralWorld>();
            if (world == null || !world.GenerationComplete || controller == null || controller.Body == null)
            {
                File.WriteAllText(Status, $"waiting for the world {t:0}s");
                return;
            }
            // The tutorial's own ending must not start as well.
            var route = Object.FindFirstObjectByType<TutorialMusicRoute>();
            if (route != null) route.enabled = false;
            Vector3 at = new Vector3(Exit.x, 4.6f, Exit.y);
            if (Physics.Raycast(new Vector3(Exit.x, 40f, Exit.y), Vector3.down, out RaycastHit hit, 80f, controller.GroundLayers, QueryTriggerInteraction.Ignore))
                at = hit.point + Vector3.up * 1.1f;
            controller.Body.position = at;
            controller.Body.transform.position = at;
            controller.Body.linearVelocity = Vector3.zero;
            controller.SnapCameraToEye();
            Debug.Log($"[Tutorial] Meteor preview: player put at {at}.");
            step = 1;
            stepAt = EditorApplication.timeSinceStartup;
            return;
        }
        if (controller == null) { Finish("the player is gone"); return; }
        if (step == 1)
        {
            File.WriteAllText(Status, "settling at the exit");
            if (EditorApplication.timeSinceStartup - stepAt < 4.0) return;
            meteor = TutorialMeteor.Begin(controller.transform.position + Vector3.up * 0.6f, controller.GroundLayers, true);
            if (meteor == null) { Finish("no meteor (no regions)"); return; }
            begunAt = Time.time;
            TutorialMeteor.ScreenHeightOverride = 900;   // the stills' height, so the lines are as wide as in a 900-line game
            Directory.CreateDirectory(Folder);
            step = 2;
            return;
        }
        if (meteor == null) { Finish("the meteor ended early at step " + step); return; }
        File.WriteAllText(Status, "filming, step " + step);
        // By the film's own clock (game time): slow frames stretch the film, and the stills go with it.
        int shot = meteor.ShotNumber;
        float age = meteor.ShotAge;
        if (step == 2 && (shot > 1 || age >= meteor.fallSeconds * 0.6f)) { Shot("1_meteor"); step = 3; }
        else if (step == 3 && (shot > 2 || shot == 2 && age >= 0.35f)) { Shot("2_breakup"); step = 4; }
        else if (step == 4 && (shot > 3 || shot == 3 && age >= 2.35f)) { Shot("3_map"); step = 5; }
        else if (step == 5 && (meteor.ShotsDone || shot == 4 && age >= 1.4f)) { Shot("4_landing"); Finish("done"); }
    }

    private static void Shot(string name)
    {
        Camera cam = Camera.main;
        if (cam == null) { Debug.LogWarning("[Tutorial] Meteor preview: no camera for " + name); return; }
        const int W = 1600, H = 900;
        var rt = new RenderTexture(W, H, 24);
        RenderTexture old = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = old;
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        RenderTexture.active = null;
        File.WriteAllBytes(Folder + "/" + name + ".png", tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        rt.Release();
        Object.DestroyImmediate(rt);
        Debug.Log($"[Tutorial] Meteor preview: {name}.png, camera at {cam.transform.position}, {cam.name}.");
    }

    private static void Finish(string status)
    {
        Running = false;
        TutorialMeteor.ScreenHeightOverride = 0;
        File.WriteAllText(Status, status);
        Debug.Log("[Tutorial] Meteor preview: " + status);
        if (Application.isBatchMode) EditorApplication.Exit(status == "done" ? 0 : 3);
        else if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
    }
}
