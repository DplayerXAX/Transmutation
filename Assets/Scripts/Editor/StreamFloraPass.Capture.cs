using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class StreamFloraPass
{
    // Review shots: four lily groves at eye level + a field overview; "capture-water" adds two test ribbons
    // (built for the shot, removed after) since the streams only exist in Play.
    private static void Capture(Scene scene, List<string> log, bool water, bool survey = false)
    {
        const string Dir = "ArtCaptures/StreamFlora";
        Directory.CreateDirectory(Dir);
        var shots = new List<(string name, Vector3 from, Vector3 look, float fov)>();
        Transform combined = Find(scene, Combined);
        Transform group = combined != null ? combined.Find(GroupName) : null;
        var temp = new List<GameObject>();
        log.Add("combined " + (combined != null) + ", groves " + (group != null ? group.childCount : -1));
        if (group != null && !water)
        {
            for (int i = 0; i < group.childCount && shots.Count < 5; i += Mathf.Max(1, group.childCount / 5))
            {
                Vector3 c = group.GetChild(i).position;
                Vector3 back = new Vector3(Mathf.Cos(i), 0f, Mathf.Sin(i)) * 11f;
                shots.Add(("grove_" + i.ToString("00"), c + back + Vector3.up * 2.2f, c + Vector3.up * 1.4f, 58f));
            }
            shots.Add(("field_overview", new Vector3(-55f, 40f, -40f), new Vector3(-55f, 0f, 45f), 60f));
        }
        if (survey)
        {
            shots.Clear();
            if (!LoadLilies(log)) return;
            for (int k = 0; k < 8; k++)
            {
                float a = k / 8f * Mathf.PI * 2f;
                Vector2 at = MeadowCentre + new Vector2(Mathf.Cos(a) * MeadowRadii.x, Mathf.Sin(a) * MeadowRadii.y) * 0.55f;
                if (!LilyGround(at.x, at.y, out float gy, out _)) gy = WorldMapTerrain.Height(at.x, at.y);
                Vector3 eye = new Vector3(at.x, gy + 2.5f, at.y);
                Vector3 outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                shots.Add(("survey_" + k + "_in", eye, eye - outward * 20f + Vector3.down * 1.5f, 75f));
                shots.Add(("survey_" + k + "_out", eye, eye + outward * 20f + Vector3.down * 1.5f, 75f));
            }
        }
        if (water)
        {
            Vector3 c = new Vector3(-30f, 0f, 20f);
            if (LoadLilies(log) && LilyGround(c.x, c.z, out float gy, out _)) c.y = gy;
            var holder = new GameObject("Ribbon test") { hideFlags = HideFlags.DontSave };
            temp.Add(holder);
            WaterStream.CreatePath(holder.transform, "ribbon a", new[]
            {
                c + new Vector3(-6f, 7f, 0f), c + new Vector3(-2f, 4.5f, 1.5f), c + new Vector3(2f, 5.5f, -1f), c + new Vector3(6f, 2.5f, 0.5f)
            }, 0.55f, 4.5f, null);
            WaterStream.CreatePath(holder.transform, "ribbon b", new[]
            {
                c + new Vector3(-4f, 1.5f, 4f), c + new Vector3(0f, 3f, 5f), c + new Vector3(4f, 1f, 4.5f)
            }, 0.25f, 4.5f, null);
            // A blob beside the ribbons, to check they read as the same water.
            var blob = GravityWell.Create(holder.transform, "blob test", c + new Vector3(8.5f, 4.5f, 2f), Vector3.down,
                new[] { new Vector4(0f, 0f, 0f, 2.2f), new Vector4(1.3f, 0.6f, 0.4f, 1.5f), new Vector4(-1.1f, -0.5f, -0.3f, 1.4f) });
            // A stream from one blob into another, to check the joins.
            var blob2 = GravityWell.Create(holder.transform, "blob test 2", c + new Vector3(-9f, 8f, 3f), Vector3.down,
                new[] { new Vector4(0f, 0f, 0f, 1.6f), new Vector4(-1f, 0.4f, 0.3f, 1.2f) });
            Vector3 p0 = blob2.Centre, p2 = blob.Centre;
            WaterStream.Create(holder.transform, "ribbon join", blob2, blob, p0, (p0 + p2) * 0.5f + Vector3.down * 2.5f, p2, 0.32f);
            GravityWell.ViewPoint = c;
            blob.UpdateLobes(0f); blob2.UpdateLobes(0f);
            WaterRegionTint.Apply(scene);
            GravityWell.UploadAll();
            // A lake surface over a tilted slab in the amber basin's and the island's colours, to check shore and tint.
            Vector3[] spots = { WorldMapTerrain.MushroomOffset + Vector3.up * 30f, WorldMapTerrain.IslandOffset + Vector3.up * 45f };
            var surface = new Material(Shader.Find("Capstone/World/WaterSurface"));
            for (int k = 0; k < spots.Length; k++)
            {
                GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Sphere), plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
                slab.transform.SetParent(holder.transform); plane.transform.SetParent(holder.transform);
                slab.transform.position = spots[k] + new Vector3(0f, -7f, 4f); slab.transform.localScale = new Vector3(40f, 15f, 30f);
                plane.transform.position = spots[k]; plane.transform.localScale = new Vector3(3.2f, 1f, 2f);
                plane.GetComponent<MeshRenderer>().sharedMaterial = surface;
                foreach (var col in new[] { slab.GetComponent<Collider>(), plane.GetComponent<Collider>() }) Object.DestroyImmediate(col);
                shots.Add(("water_shore_" + k, spots[k] + new Vector3(3f, 6f, -14f), spots[k], 55f));
            }
            // The cave ceiling water on a bumpy sheet: uv.y rises from the rim inwards, uv2.x is the depth.
            {
                var sheet = new Mesh { name = "Ceiling water test" };
                const int G = 48;
                var v = new List<Vector3>(); var u0 = new List<Vector2>(); var u1 = new List<Vector2>(); var tri = new List<int>();
                for (int z = 0; z <= G; z++)
                    for (int x = 0; x <= G; x++)
                    {
                        float px = (x / (float)G - 0.5f) * 12f, pz = (z / (float)G - 0.5f) * 12f, r = new Vector2(px, pz).magnitude / 5.6f;
                        float e = Mathf.Clamp01((1f - r) * 3f), sag = 0.16f + 0.3f * Mathf.PerlinNoise(px * 0.3f + 9f, pz * 0.3f + 9f);
                        foreach (Vector2 t in new[] { new Vector2(1f, 0f), new Vector2(-2f, 1.5f), new Vector2(0f, -2.4f) }) sag += 0.6f * Mathf.Exp(-(new Vector2(px, pz) - t).sqrMagnitude / 0.5f);
                        v.Add(new Vector3(px, -e * sag, pz)); u0.Add(new Vector2(1f, e)); u1.Add(new Vector2(e * sag, 0f));
                        if (x < G && z < G) { int a = z * (G + 1) + x; tri.AddRange(new[] { a, a + 1, a + G + 1, a + 1, a + G + 2, a + G + 1 }); }
                    }
                sheet.SetVertices(v); sheet.SetUVs(0, u0); sheet.SetUVs(1, u1); sheet.SetTriangles(tri, 0); sheet.RecalculateNormals(); sheet.RecalculateBounds();
                var ceiling = new GameObject("Ceiling water test");
                ceiling.transform.SetParent(holder.transform);
                ceiling.transform.position = c + Vector3.up * 14f;
                ceiling.AddComponent<MeshFilter>().sharedMesh = sheet;
                ceiling.AddComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Capstone/Cave/HangingWater"));
                shots.Add(("water_ceiling", c + new Vector3(0f, 10f, -9f), c + Vector3.up * 13.6f, 60f));
            }
            var dir = (p2 - p0).normalized;
            shots.Add(("water_join_a", p0 + dir * 2.5f + new Vector3(2f, 0.5f, -7f), p0 + dir * 2.5f, 50f));
            shots.Add(("water_join_b", p2 - dir * 2.5f + new Vector3(-2f, 1f, -7f), p2 - dir * 2.5f, 50f));
            foreach (var t in holder.GetComponentsInChildren<Transform>()) t.gameObject.hideFlags = HideFlags.DontSave;
            shots.Add(("water_ribbon_front", c + new Vector3(1.5f, 4f, -11f), c + new Vector3(2f, 4f, 1f), 60f));
            shots.Add(("water_ribbon_side", c + new Vector3(-10f, 6f, -4f), c + new Vector3(0f, 3.5f, 1f), 60f));
            shots.Add(("water_ribbon_close", c + new Vector3(1f, 4.5f, -3.5f), c + new Vector3(0f, 4.3f, 1f), 60f));
        }

        var go = new GameObject("StreamFlora capture camera") { hideFlags = HideFlags.HideAndDontSave };
        var camera = go.AddComponent<Camera>();
        var main = Camera.main;
        if (main != null) { camera.CopyFrom(main); camera.targetTexture = null; }
        camera.nearClipPlane = 0.1f; camera.farClipPlane = 1200f;
        int W = survey ? 960 : 1600, H = survey ? 540 : 900;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        var image = new Texture2D(W, H, TextureFormat.RGB24, false);
        bool async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
        try
        {
            foreach (var shot in shots)
            {
                camera.transform.position = shot.from; camera.transform.LookAt(shot.look); camera.fieldOfView = shot.fov;
                camera.targetTexture = rt; camera.Render();
                RenderTexture.active = rt; image.ReadPixels(new Rect(0, 0, W, H), 0, 0); image.Apply();
                File.WriteAllBytes(Dir + "/" + shot.name + ".png", image.EncodeToPNG());
            }
            log.Add("captured " + shots.Count);
        }
        finally
        {
            ShaderUtil.allowAsyncCompilation = async;
            RenderTexture.active = null; camera.targetTexture = null;
            Object.DestroyImmediate(rt); Object.DestroyImmediate(image); Object.DestroyImmediate(go);
            foreach (var t in temp) if (t != null) Object.DestroyImmediate(t);
        }
    }
}
