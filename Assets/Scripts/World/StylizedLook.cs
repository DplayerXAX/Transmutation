using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Swaps decoration materials (shader Capstone/World/Decor) for the shared StylizedRim look when Play starts,
/// picking the palette theme from the piece's name, and puts the old materials back on Restore.
/// Nothing is saved: scenes and prefabs keep their old materials, so turning it off is the backup.
/// On for the whole map since 2026-11-30 (UseByDefault). Dev key (editor and development builds):
/// F12 = old look / stylised look.
/// </summary>
public sealed class StylizedLook : MonoBehaviour
{
    /// <summary>False = scenes start with the old decor materials (F12 still switches in dev builds).</summary>
    public static bool UseByDefault = true;
    private static bool wanted;
    private const string DecorShader = "Capstone/World/Decor";

    // Name part -> palette theme. First match wins.
    // Crystals and shards keep their old look (Daniel 2026-11-30: prefers the original refracting ore design).
    private static readonly (string part, string theme)[] Rules =
    {
        ("NeedleBeard", "Time"), ("HangingVeil", "Time"), ("Shell", "Time"),
        ("Mushroom", "Life"), ("Polyp", "Life"), ("Frond", "Life"), ("Bladder", "Life"), ("GlowSac", "Life"),
        ("Creeper", "Life"), ("Ribbon", "Life"), ("Needles", "Life"),
        ("Arch", "Stone"), ("Obelisk", "Stone"), ("Totem", "Stone"), ("Cairn", "Stone"), ("Halo", "Stone"),
        ("Cage", "Stone"), ("Pebble", "Stone"),
    };

    // Groups that keep the old look: the flower meadows (green decor clashed with the flowers) and the
    // crystal sky island.
    private static readonly string[] KeepOldGroups = { "Flower field", "meadow", "sky island" };

    // The floating crystal island in Scene_World keeps its old look (its underside should stay ground lines
    // with crystals set in it).
    private static bool OnSkyIsland(Vector3 p)
    {
        Vector3 c = WorldMapTerrain.IslandOffset;
        return p.y > c.y - 45f && new Vector2(p.x - c.x, p.z - c.z).magnitude < WorldMapTerrain.IslandRadius + 15f;
    }

    private static readonly Dictionary<Renderer, Material[]> swapped = new Dictionary<Renderer, Material[]>();
    private static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
    private static StylizedPalette palette;

    public static bool Active => swapped.Count > 0;
    /// <summary>Renderers currently on the stylised look (for checks).</summary>
    public static IEnumerable<Renderer> Swapped => swapped.Keys;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        swapped.Clear();
        materials.Clear();
        palette = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        wanted = UseByDefault;
        if (FindFirstObjectByType<StylizedLook>() != null) return;
        var go = new GameObject("Stylized look (F12)");
        DontDestroyOnLoad(go);
        go.AddComponent<StylizedLook>();
    }

    private void OnEnable() => UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    private void OnDisable() => UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
    private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (wanted) ApplyAll();
    }

    // Pieces made after the scene loads (streamed or generated) are caught by a few later passes.
    private System.Collections.IEnumerator Start()
    {
        float[] passes = { 0f, 5f, 20f, 60f };
        float last = 0f;
        foreach (float at in passes)
        {
            yield return new WaitForSecondsRealtime(at - last);
            last = at;
            if (wanted) ApplyAll();
        }
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private void Update()
    {
        Keyboard k = Keyboard.current;
        if (k == null || !k.f12Key.wasPressedThisFrame) return;
        wanted = !wanted;
        if (wanted) Debug.Log($"Stylized look on: {ApplyAll()} decorations (F12 = old look).");
        else { Restore(); Debug.Log("Stylized look off: old decor materials (F12 = stylised)."); }
    }
#endif

    /// <summary>Swaps every decoration in the loaded scenes.</summary>
    public static int ApplyAll() => Apply(Vector3.zero, float.PositiveInfinity);

    /// <summary>Theme for a WorldDecor piece ("Decor_&lt;Kind&gt;..."), from its name (null = leave it alone).</summary>
    public static string ThemeFor(Transform t)
    {
        if (t == null || !t.name.StartsWith("Decor_")) return null;
        for (Transform p = t.parent; p != null; p = p.parent)
            foreach (string group in KeepOldGroups)
                if (p.name.Contains(group)) return null;
        if (OnSkyIsland(t.position)) return null;
        foreach (var rule in Rules)
            if (t.name.Contains(rule.part)) return rule.theme;
        return null;
    }

    /// <summary>Swaps decorations within radius of centre. Returns how many renderers changed.</summary>
    public static int Apply(Vector3 centre, float radius)
    {
        int count = 0;
        float r2 = float.IsPositiveInfinity(radius) ? float.PositiveInfinity : radius * radius;
        foreach (Renderer renderer in FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (swapped.ContainsKey(renderer)) continue;
            if ((renderer.bounds.center - centre).sqrMagnitude > r2) continue;
            Material[] old = renderer.sharedMaterials;
            if (old.Length == 0 || old[0] == null || old[0].shader == null || old[0].shader.name != DecorShader) continue;
            // Decorations only: creature bodies keep their own materials.
            if (renderer.GetComponentInParent<Creature>(true) != null) continue;
            string theme = ThemeFor(renderer.transform);
            Material stylized = theme != null ? MaterialFor(theme) : null;
            if (stylized == null) continue;
            var next = new Material[old.Length];
            for (int i = 0; i < next.Length; i++) next[i] = stylized;
            swapped[renderer] = old;
            renderer.sharedMaterials = next;
            count++;
        }
        return count;
    }

    /// <summary>Puts every swapped renderer back to its old materials.</summary>
    public static void Restore()
    {
        foreach (var pair in swapped)
            if (pair.Key != null) pair.Key.sharedMaterials = pair.Value;
        swapped.Clear();
    }

    public static Material MaterialFor(string theme)
    {
        if (materials.TryGetValue(theme, out Material m) && m != null) return m;
        if (palette == null) palette = Resources.Load<StylizedPalette>("StylizedPalette");
        StylizedPalette.Theme t = palette != null ? palette.Find(theme) : null;
        Shader shader = palette != null && palette.shader != null ? palette.shader : Shader.Find("Capstone/World/StylizedRim");
        if (t == null || shader == null) return null;
        m = new Material(shader) { name = "Stylized " + theme, hideFlags = HideFlags.DontSave };
        StylizedPalette.Apply(t, m);
        materials[theme] = m;
        return m;
    }
}
