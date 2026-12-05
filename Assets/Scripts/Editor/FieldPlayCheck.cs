using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Short Play check of the flower field's life and labyrinth (FlowerFieldLife, PetalLabyrinth): write anything to
/// Temp/FieldPlay.request. Enters Play in the open Scene_World, stands the player in the field, waits for the field to
/// start, triggers a bloom tide, saves review shots to ArtCaptures/FlowerField (from above, from the entrance, inside a
/// corridor, the stair) and the report to Temp/FieldPlay.status, then leaves Play.
/// </summary>
[InitializeOnLoad]
public static class FieldPlayCheck
{
    private const string Request = "Temp/FieldPlay.request", Status = "Temp/FieldPlay.status", Key = "FieldPlayCheck";
    private static double at = -1, began;
    private static int step;

    static FieldPlayCheck() => EditorApplication.update += Tick;

    private static void Tick()
    {
        if (!SessionState.GetBool(Key, false))
        {
            if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode) return;
            File.Delete(Request);
            SessionState.SetBool(Key, true);
            step = 0; at = -1; began = EditorApplication.timeSinceStartup;
            EditorApplication.EnterPlaymode();
            return;
        }
        double now = EditorApplication.timeSinceStartup;
        if (began <= 0) began = now;
        if (now - began > 300) { Finish("TIMEOUT step " + step + " " + (FlowerFieldLife.Instance != null ? FlowerFieldLife.Instance.Report : "no field life")); return; }
        if (!EditorApplication.isPlaying) return;
        FlowerFieldLife life = FlowerFieldLife.Instance;
        var player = Object.FindFirstObjectByType<SmoothFirstPersonController>();
        if (life == null || player == null || string.IsNullOrEmpty(life.Report)) return;
        Vector3 c = life.Clearing;
        if (step == 0)
        {
            Place(player, c + new Vector3(-30f, 3f, -30f));
            step = 1; at = now;
            return;
        }
        if (step == 1 && now - at > 8)
        {
            life.TriggerTide();
            step = 2; at = now;
            return;
        }
        if (step == 2 && now - at > 20)
        {
            Directory.CreateDirectory("ArtCaptures/FlowerField");
            Shot("above", c + new Vector3(-30f, 70f, -55f), c);
            Shot("entrance", c + new Vector3(-34f, 4f, -30f), c + new Vector3(0f, 4f, 0f));
            Vector3 a = OnGround(c + new Vector3(24f * Mathf.Cos(175f * Mathf.Deg2Rad), 0f, 24f * Mathf.Sin(175f * Mathf.Deg2Rad)), 1.7f);
            Vector3 b = OnGround(c + new Vector3(24f * Mathf.Cos(150f * Mathf.Deg2Rad), 0f, 24f * Mathf.Sin(150f * Mathf.Deg2Rad)), 1.5f);
            Shot("corridor", a, b);
            Shot("stair", OnGround(c + new Vector3(-6f, 0f, -42f), 8f), c + new Vector3(0f, 20f, 0f));
            Shot("close", OnGround(c + new Vector3(-37f, 0f, -12f), 1.7f), OnGround(c + new Vector3(-30f, 0f, -6f), 2f));
            Shot("open_field", c + new Vector3(60f, 8f, 10f), c + new Vector3(0f, 2f, 20f));
            Finish("OK " + life.Report + "\ntides " + life.TidesRun + ", seeds " + life.SeedsPlanted + ", bubbles " + TrappingBubble.LiveCount +
                ", frame " + (Time.smoothDeltaTime * 1000f).ToString("0") + " ms");
        }
    }

    private static void Place(SmoothFirstPersonController player, Vector3 p)
    {
        if (Physics.Raycast(p + Vector3.up * 20f, Vector3.down, out RaycastHit hit, 60f, ~0, QueryTriggerInteraction.Ignore)) p = hit.point + Vector3.up * 1.2f;
        player.GetComponent<Rigidbody>().position = p;
        player.transform.position = p;
    }

    private static Vector3 OnGround(Vector3 p, float eye)
    {
        if (Physics.Raycast(p + Vector3.up * 30f, Vector3.down, out RaycastHit hit, 80f, ~0, QueryTriggerInteraction.Ignore)) p = hit.point;
        return p + Vector3.up * eye;
    }

    private static void Shot(string name, Vector3 from, Vector3 to)
    {
        var cam = Camera.main;
        var go = new GameObject("field check camera");
        var c = go.AddComponent<Camera>();
        if (cam != null) c.CopyFrom(cam);
        c.transform.position = from;
        c.transform.LookAt(to);
        var rt = new RenderTexture(1280, 720, 24);
        c.targetTexture = rt; c.Render();
        RenderTexture.active = rt;
        var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); image.Apply();
        File.WriteAllBytes("ArtCaptures/FlowerField/" + name + ".png", image.EncodeToPNG());
        RenderTexture.active = null;
        c.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(go);
    }

    private static void Finish(string text)
    {
        File.WriteAllText(Status, text);
        SessionState.SetBool(Key, false);
        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
    }
}
