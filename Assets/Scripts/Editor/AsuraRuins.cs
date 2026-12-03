using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Batch (isolated copy): free ground beside the tower ruins of Scene_World and the pieces of Scene Basilt.</summary>
public static class AsuraRuins
{
    public static void Survey()
    {
        if (!Application.isBatchMode) return;
        var lines = new List<string>();
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Scene_World.unity");
        var world = scene.GetRootGameObjects().Select(g => g.GetComponent<ProceduralWorld>()).First(w => w != null);
        world.Generate(true);
        Physics.SyncTransforms();
        lines.Add("ground (x -170..170 step 10 across, z 320..170 down): height; # = something else stands there; ! = steep");
        for (int z = 320; z >= 170; z -= 10)
        {
            string row = z.ToString().PadLeft(4) + ":";
            for (int x = -170; x <= 170; x += 10)
            {
                string cell = "  .";
                foreach (var hit in Physics.RaycastAll(new Vector3(x, 140, z), Vector3.down, 230f, 1 << 7, QueryTriggerInteraction.Ignore).OrderByDescending(h => h.point.y))
                {
                    if (!world.OwnsCollider(hit.collider)) continue;
                    if (hit.point.y > 100f) continue;
                    bool other = Physics.OverlapBox(hit.point + Vector3.up * 3f, new Vector3(4f, 2.5f, 4f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore).Any(c => !world.OwnsCollider(c));
                    cell = Mathf.RoundToInt(hit.point.y).ToString().PadLeft(3) + (other ? "#" : hit.normal.y < 0.72f ? "!" : " ");
                    break;
                }
                row += cell.PadLeft(5);
            }
            lines.Add(row);
        }
        foreach (var near in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Where(t => t.parent != null && t.parent.parent == null))
            lines.Add("group " + near.name);
        var spire = Object.FindFirstObjectByType<HangingSpire>();
        lines.Add("spire object " + (spire != null ? spire.transform.position.ToString("0") : "none"));

        var basalt = EditorSceneManager.OpenScene("Assets/Scenes/Scene Basilt.unity", OpenSceneMode.Single);
        var territory = Object.FindFirstObjectByType<AsuraTerritory>();
        lines.Add("territory children " + territory.transform.childCount + " sites " + territory.Sites.Count);
        foreach (var home in territory.GetComponentsInChildren<AsuraHome>())
            lines.Add("home " + home.name + " " + home.transform.position.ToString("0") + " cap " + home.populationCap + " rate " + home.spawnsPerSecond + " scale " + home.transform.lossyScale + " size " + Size(home.gameObject));
        foreach (var node in territory.GetComponentsInChildren<AsuraLinkage>().Where(n => !n.Permanent).Take(4)) lines.Add("node " + node.name + " " + node.transform.position.ToString("0") + " size " + Size(node.gameObject));
        lines.Add("members " + territory.GetComponentsInChildren<AsuraTerritoryMember>(true).Length);
        var columns = basalt.GetRootGameObjects().First(g => g.name.Contains("Megavine")).transform.GetChild(0);
        foreach (Transform piece in columns.Cast<Transform>().OrderByDescending(t => Volume(t)).Take(25)) lines.Add("basalt " + piece.name + " " + Size(piece.gameObject) + " at " + piece.GetComponentInChildren<Renderer>().bounds.center.ToString("0") + " tris " + piece.GetComponentInChildren<MeshFilter>().sharedMesh.triangles.Length / 3);
        lines.Add("basalt small " + string.Join(" | ", columns.Cast<Transform>().OrderBy(t => Volume(t)).Take(6).Select(t => t.name + " " + Size(t.gameObject))));
        File.WriteAllLines("Logs/AsuraSurvey.txt", lines);
    }

    private static float Volume(Transform t) { var s = t.GetComponentInChildren<Renderer>().bounds.size; return s.x * s.y * s.z; }
    private static string Size(GameObject go) { var r = go.GetComponentsInChildren<Renderer>(); if (r.Length == 0) return "-"; var b = r[0].bounds; foreach (var x in r) b.Encapsulate(x.bounds); return b.size.ToString("0.0"); }
}
