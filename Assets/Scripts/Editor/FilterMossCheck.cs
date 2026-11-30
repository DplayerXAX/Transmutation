using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Short batch check for Filter Moss (isolated copy only): -executeMethod FilterMossCheck.Run. Plays Scene_World until
/// the moss has grown, waits a few seconds for the glow to settle, writes counts to ArtCaptures/WorldMap/FilterMoss.txt.
/// </summary>
[InitializeOnLoad]
public static class FilterMossCheck
{
    private const string Key = "FilterMossCheck.Active";
    private static double doneAt = -1;

    static FilterMossCheck()
    {
        if (!SessionState.GetBool(Key, false)) return;
        EditorApplication.update += Tick;
    }

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Scene_World.unity");
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    private static void Tick()
    {
        if (EditorApplication.timeSinceStartup > 600) Finish("TIMEOUT");
        if (!EditorApplication.isPlaying) return;
        var growth = Object.FindFirstObjectByType<FilterMossGrowth>();
        if (growth == null || !growth.Done) return;
        if (doneAt < 0) doneAt = EditorApplication.timeSinceStartup;
        if (EditorApplication.timeSinceStartup - doneAt < 6) return;
        var moss = FilterMoss.All;
        int lit = moss.Count(m => m.Glow > 0.1f);
        string text = "Planted " + growth.Planted + ", lit " + lit + ", water on path (m): " +
                      string.Join(" ", moss.Take(20).Select(m => m.WaterOnPath.ToString("0.0")));
        Finish(text);
    }

    private static void Finish(string text)
    {
        Directory.CreateDirectory("ArtCaptures/WorldMap");
        File.WriteAllText("ArtCaptures/WorldMap/FilterMoss.txt", text);
        SessionState.SetBool(Key, false);
        EditorApplication.Exit(0);
    }
}
