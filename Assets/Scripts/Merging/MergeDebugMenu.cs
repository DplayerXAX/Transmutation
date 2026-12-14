using UnityEngine;

public sealed class MergeDebugMenu : MonoBehaviour
{
    PlayerMergeController merge;
    float speed;
    int page;
    readonly string[] pages = { "Original", "Cave + home", "Body + air" };
    static readonly string[] spawnLabels =
    {
        "Gecko", "BatBug", "Moth", "Swift", "Squirrel",
        "Bird", "Tentacle", "Flower", "Scavcrow", "Bellows"
    };
    string message;

    void Bring(Creature source)
    {
        var player = merge.Player;
        Vector3 ahead = player.transform.position + player.Orientation.forward*3;
        var spawned = merge.Sources.Spawn(merge,source,ahead);
        message = spawned ? "Placed " + source.name : "No ground ahead";
    }
    public bool Visible { get; private set; }

    public void Open(PlayerMergeController target)
    {
        merge = target;
        speed = Time.timeScale;
        Time.timeScale = 0;
        Visible = true;
    }

    public void Close()
    {
        Visible = false;
        Time.timeScale = speed;
    }

    static float Slider(string label, float v, float min, float max)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, GUILayout.Width(120));
        float next = GUILayout.HorizontalSlider(v, min, max);
        GUILayout.Label(next.ToString("0.00"), GUILayout.Width(46));
        GUILayout.EndHorizontal();
        return next;
    }

    void OnGUI()
    {
        if (!Visible || !merge) return;
        var old = GUI.matrix;
        float scale = Mathf.Min(Screen.width / 780f, Screen.height / 495f, 1.45f);
        GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 750 * scale) / 2, (Screen.height - 470 * scale) / 2), Quaternion.identity, Vector3.one * scale);
        GUI.Box(new Rect(0, 0, 750, 470), "");
        GUILayout.BeginArea(new Rect(0, 0, 750, 470), GUI.skin.window);
        var s = merge.Settings;
        GUILayout.Label("TRANSMUTATION      /      CONTACT EXPERIMENT                                             F8 or Esc to resume");
        GUILayout.Space(10);
        GUILayout.BeginHorizontal();
        GUILayout.BeginVertical(GUILayout.Width(335));
        bool enabled = GUILayout.Toggle(s.merging, " Merge on contact");
        if (s.merging != enabled) merge.SetMerging(enabled);
        bool pickup = GUILayout.Toggle(s.pickup, " Pickup and inventory");
        if (pickup != s.pickup) merge.SetPickup(pickup);
        s.refresh = GUILayout.Toggle(s.refresh, " Move repeated property to newest");
        merge.SetCapacity(Mathf.RoundToInt(Slider("Capacity", s.capacity, 1, 5)));
        GUILayout.Space(10);
        s.swatches = GUILayout.Toggle(s.swatches, " Material swatches");
        s.edges = GUILayout.Toggle(s.edges, " Peripheral effects");
        s.skin = GUILayout.Toggle(s.skin, " Body transformation");
        s.reveal = GUILayout.Toggle(s.reveal, " First merge camera");
        s.sound = GUILayout.Toggle(s.sound, " Resonance sound");
        GUILayout.Space(10);
        if (GUILayout.Button("Replay camera on resume")) merge.View.Replay();
        if (GUILayout.Button("Restore defaults and clear")) merge.ResetSettings();
        GUILayout.EndVertical();
        GUILayout.Space(24);
        GUILayout.BeginVertical();
        s.launch = Slider("Launch m/s", s.launch, 6, 36);
        s.descent = Slider("Fall cap m/s", s.descent, 1, 14);
        s.gravity = Slider("Gravity scale", s.gravity, 1, 3);
        s.grip = Slider("Grip seconds", s.grip, 0.2f, 4);
        s.radius = Slider("Wave metres", s.radius, 4, 36);
        s.duration = Slider("Wave seconds", s.duration, 0.3f, 3);
        page = GUILayout.Toolbar(page,pages);
        GUI.enabled = s.merging;
        for (int i = page*5; i < page*5+5; i++)
        {
            var p = (MergeProperty)i;
            GUILayout.BeginHorizontal();
            GUILayout.Label(p.ToString(), GUILayout.Width(110));
            if (GUILayout.Button("Grant")) merge.Grant(p);
            if (GUILayout.Button("Remove")) merge.Remove(p);
            if (i >= 5 && merge.Sources && GUILayout.Button("Spawn " + spawnLabels[i-5], GUILayout.Width(114)))
                Bring(merge.Sources.sources[i-5]);
            GUILayout.EndHorizontal();
        }
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Clear properties")) merge.Clear();
        if (page == 2 && merge.Sources && GUILayout.Button("Spawn heat source")) Bring(merge.Sources.heater);
        GUILayout.EndHorizontal();
        GUI.enabled = true;
        GUILayout.EndVertical();
        GUILayout.EndHorizontal();
        GUILayout.Label("Newest first     " + string.Join("    /    ", merge.Order));
        var total = merge.Player.RefreshInfluence();
        GUILayout.Label($"Gravity ×{total.Gravity:F2}     Fall pull ×{total.FallSpeed * total.Gravity:F2}     Descent cap {total.MaxFallSpeed:F1} m/s");
        GUILayout.Label($"Size ×{merge.Motion.Size:F2}      {message}");
        GUILayout.EndArea();
        GUI.matrix = old;
    }
}
