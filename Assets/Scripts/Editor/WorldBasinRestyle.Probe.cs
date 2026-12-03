using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class WorldBasinRestyle
{
    private static void Probe(Scene scene, List<string> log)
    {
        var world = Object.FindFirstObjectByType<ProceduralWorld>();
        log.Add("world " + (world != null) + " layoutReady " + (world != null && world.LayoutReady));
        var sb = new StringBuilder("rows z from 160 down to -100 step 20, cols x -160..200 step 20 : analytic height (radial of island)\n");
        for (int z = 160; z >= -100; z -= 20)
        {
            sb.Append(z.ToString().PadLeft(4) + ":");
            for (int x = -160; x <= 200; x += 20)
            {
                float h = WorldMapTerrain.Height(x, z);
                float r = WorldMapBuild.IslandRadial(x - WorldMapTerrain.IslandOffset.x, z - WorldMapTerrain.IslandOffset.z);
                sb.Append((h.ToString("0") + (r < WorldMapTerrain.IslandRadius ? "*" : "")).PadLeft(6));
            }
            sb.AppendLine();
        }
        System.IO.File.WriteAllText("Temp/Basin.probe.txt", sb.ToString());
    }

    private static void Overlap(Scene scene, List<string> log)
    {
        var islands = Object.FindFirstObjectByType<SkyIslands>();
        var sb = new StringBuilder();
        var renderers = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)
            .Where(r => r.enabled && r.gameObject.activeInHierarchy && !(r is ParticleSystemRenderer) && !r.transform.IsChildOf(islands.transform)
                && r.bounds.size.magnitude < 60f && r.GetComponentInParent<ProceduralWorld>() == null).ToArray();
        for (int i = 0; i < islands.stones.Length; i++)
        {
            var b = new Bounds(islands.stones[i] + Vector3.down * islands.radii[i] * 0.9f, new Vector3(islands.radii[i] * 2f, islands.radii[i] * 2.2f + 3f, islands.radii[i] * 2f));
            foreach (var r in renderers)
                if (r.bounds.Intersects(b)) sb.AppendLine(i + (islands.scenery[i] ? " deco " : " route ") + islands.stones[i].ToString("0") + " hits " + Path(r.transform) + " " + r.bounds.center.ToString("0") + " size " + r.bounds.size.ToString("0"));
        }
        System.IO.File.WriteAllText("Temp/Basin.overlap.txt", sb.ToString());
        log.Add("overlap lines " + sb.ToString().Split((char)10).Length);
    }

    private static void Column(Scene scene, List<string> log)
    {
        var world = Object.FindFirstObjectByType<ProceduralWorld>();
        foreach (var q in new[] { new Vector2(125f, 40f), new Vector2(110f, 30f), new Vector2(140f, 55f), new Vector2(100f, 60f), new Vector2(150f, 20f) })
        {
            world.ColumnHeights(new Vector3(q.x, 0f, q.y), out float surface, out float ceiling, out float inner);
            world.TryFindSurfaceBelow(new Vector3(q.x, 30f, q.y), out float real);
            log.Add(q + " surface " + surface.ToString("0.0") + " ceiling " + ceiling.ToString("0.0") + " inner " + inner.ToString("0.0") + " real " + real.ToString("0.0") + " analytic " + WorldMapTerrain.Height(q.x, q.y).ToString("0.0"));
        }
    }

    private static void Bones(Scene scene, List<string> log)
    {
        var sb = new StringBuilder();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Vector3 c = r.bounds.center;
            if (Vector2.Distance(new Vector2(c.x, c.z), WorldMapTerrain.MushroomCentre) > WorldMapTerrain.MushroomRadius + 36f) continue;
            string mats = string.Join(",", r.sharedMaterials.Where(m => m != null).Select(m => m.name));
            string path = Path(r.transform);
            if (path.Contains("06c Amber") || path.Contains("06 Mushroom basin")) continue;
            sb.AppendLine(path + " @" + c.ToString("0") + " size " + r.bounds.size.ToString("0") + " [" + mats + "]" + (r.gameObject.activeInHierarchy ? "" : " (off)"));
        }
        System.IO.File.WriteAllText("Temp/Basin.bones.txt", sb.ToString());
        log.Add("bones listed");
    }

    private static void GroundCheck(Scene scene, List<string> log)
    {
        EnsureTerrain(log);
        var w = Object.FindFirstObjectByType<ProceduralWorld>();
        log.Add("bounds " + w.VolumeBounds + " layer " + w.TerrainLayer + " progress " + w.LoadProgress + " children " + w.transform.childCount + " err " + w.LastUpdateError);
        var rs = w.GetComponentsInChildren<MeshRenderer>(true);
        int near = 0;
        foreach (var r in rs)
        {
            if (Mathf.Abs(r.bounds.center.x - 125f) > 40f || Mathf.Abs(r.bounds.center.z - 40f) > 40f) continue;
            if (near++ > 8) break;
            var mf = r.GetComponent<MeshFilter>();
            log.Add(r.name + " active " + r.gameObject.activeInHierarchy + " en " + r.enabled + " forceOff " + r.forceRenderingOff + " layer " + r.gameObject.layer + " hide " + r.gameObject.hideFlags + " v " + (mf.sharedMesh ? mf.sharedMesh.vertexCount : -1) + " " + r.bounds + " " + string.Join(",", r.sharedMaterials.Select(m => m ? m.name + "/" + m.shader.name : "null")));
        }
        log.Add("renderers " + rs.Length + " cam mask " + (Camera.main ? Camera.main.cullingMask.ToString("X") + " " + Camera.main.clearFlags + " " + Camera.main.backgroundColor : "none") + " sky " + RenderSettings.skybox + " fog " + RenderSettings.fog + " " + RenderSettings.fogMode + " " + RenderSettings.fogColor + " " + RenderSettings.fogDensity + " " + RenderSettings.fogStartDistance + "-" + RenderSettings.fogEndDistance);
        foreach (var q in new[] { new Vector2(125f, 40f), new Vector2(110f, 30f), new Vector2(140f, 55f), new Vector2(100f, 60f), new Vector2(150f, 20f), new Vector2(80f, 80f) })
        {
            bool ok = w.TryFindSurfaceBelow(new Vector3(q.x, 30f, q.y), out float real);
            string hit = string.Join(" ", Physics.RaycastAll(new Vector3(q.x, 60f, q.y), Vector3.down, 200f, 1 << w.TerrainLayer).Select(h => h.collider.name + ":" + h.point.y.ToString("0.0")));
            log.Add(q + " surf " + ok + " " + real.ToString("0.0") + " analytic " + WorldMapTerrain.Height(q.x, q.y).ToString("0.0") + " hits " + hit);
        }
    }
}
