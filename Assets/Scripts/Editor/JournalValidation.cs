using System;
using System.Collections;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Journal checks in Play Mode: data, migration from the old wide slab pages, creature unlocks,
/// the spread view, and the slab. Uses scratch folders, so saved journals are untouched.
/// From the menu: enter Play Mode in any scene, then run it. In batch: -executeMethod JournalValidation.RunBatch.
/// </summary>
public static class JournalValidation
{
    private const string Key = "JournalValidation.Run";
    private static readonly System.Collections.Generic.Stack<IEnumerator> routines = new();
    private static int checks, lastFrame = -1;
    private static bool batch;
    private static double deadline;
    private static string Result => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/journal-validation.txt"));

    [InitializeOnLoadMethod]
    private static void Install() => EditorApplication.playModeStateChanged += OnPlay;

    [MenuItem("Tools/Capstone/Meditation/Validate Journal (Play Mode)")]
    private static void RunInPlayMode()
    {
        if (!Application.isPlaying) { Debug.LogError("Enter Play Mode first."); return; }
        Start(false);
    }

    public static void RunBatch()
    {
        // An empty, unsaved scene keeps authored scenes out of the run.
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool(Key, true);
        EditorApplication.isPlaying = true;
    }

    private static void OnPlay(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
        SessionState.SetBool(Key, false);
        Start(true);
    }

    private static void Start(bool exitWhenDone)
    {
        batch = exitWhenDone;
        checks = 0;
        lastFrame = -1;
        deadline = EditorApplication.timeSinceStartup + 90;
        routines.Clear();
        routines.Push(JournalSelfTest.Run((passed, text) =>
        {
            if (!passed) throw new InvalidOperationException("Journal: " + text);
            checks++;
        }));
        EditorApplication.update += Pump;
    }

    private static void Pump()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Journal checks timed out.");
            // One step per player frame; a yielded routine runs to completion before its parent resumes.
            if (lastFrame == Time.frameCount) return;
            lastFrame = Time.frameCount;
            while (routines.Count > 0)
            {
                IEnumerator top = routines.Peek();
                if (!top.MoveNext()) { routines.Pop(); continue; }
                if (top.Current is IEnumerator nested) { routines.Push(nested); continue; }
                return;
            }
            Finish("PASS: " + checks + " journal checks.", 0);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            Finish("FAIL after " + checks + " checks: " + e, 1);
        }
    }

    private static void Finish(string text, int code)
    {
        EditorApplication.update -= Pump;
        Directory.CreateDirectory(Path.GetDirectoryName(Result));
        File.WriteAllText(Result, text);
        Debug.Log(text);
        if (batch) EditorApplication.Exit(code);
    }
}
