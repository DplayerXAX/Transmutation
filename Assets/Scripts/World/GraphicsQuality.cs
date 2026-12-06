using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Low / Medium / High graphics presets, to cut stutter on slower machines.
/// F5 cycles High -> Medium -> Low; the choice is kept in PlayerPrefs. A build can start with "-quality low".
/// While switching, three small bars show the level for a moment (no text).
/// What a preset changes:
///   - URP: render scale, shadow distance, shadow map size, cascades, soft shadows (main light),
///   - shadows of point and spot lights (off below High),
///   - SSAO renderer feature (off on Medium and Low),
///   - gravity water (GravityWell): distance where blobs switch to the cheap shading (no caustics, ripples or shafts),
///     where they stop drawing, and (Low) no caustics cast on the rock below,
///   - bubble lilies (LilyField) and meadow flowers (FloraPatch): thin out / stop drawing nearer,
///   - decor (the WorldStreaming groups): small pieces stop drawing at one distance, bigger ones further out,
///   - LOD bias.
/// Everything changed on shared assets (URP asset, renderer features, LOD bias) is put back when Play ends.
/// Numbers per setting: Editor/GraphicsQualityBench writes Logs/GraphicsQualityBench.txt.
/// </summary>
public sealed class GraphicsQuality : MonoBehaviour
{
    public enum Level { Low, Medium, High }

    /// <summary>One preset. 0 for a distance means "no limit".</summary>
    [System.Serializable]
    public struct Preset
    {
        public float renderScale;
        public float shadowDistance;
        public int shadowResolution;
        public int cascades;
        public bool softShadows;
        public bool localLightShadows;
        public bool ssao;
        public float waterCheapBeyond, waterHideBeyond;
        public float lilyScale, lilyHideBeyond;
        public float flowerScale;
        public float decorSmallBeyond, decorLargeBeyond;
        public float lodBias;
    }

    public static readonly Preset High = new Preset
    {
        renderScale = 1f, shadowDistance = 50f, shadowResolution = 2048, cascades = 4, softShadows = true,
        localLightShadows = true, ssao = true, waterCheapBeyond = 45f, waterHideBeyond = 320f,
        lilyScale = 1f, lilyHideBeyond = 0f, flowerScale = 1f, decorSmallBeyond = 0f, decorLargeBeyond = 0f, lodBias = 2f,
    };
    public static readonly Preset Medium = new Preset
    {
        renderScale = 0.85f, shadowDistance = 35f, shadowResolution = 2048, cascades = 2, softShadows = true,
        localLightShadows = false, ssao = false, waterCheapBeyond = 25f, waterHideBeyond = 220f,
        lilyScale = 0.8f, lilyHideBeyond = 180f, flowerScale = 0.85f, decorSmallBeyond = 110f, decorLargeBeyond = 260f, lodBias = 1.5f,
    };
    public static readonly Preset Low = new Preset
    {
        renderScale = 0.7f, shadowDistance = 22f, shadowResolution = 1024, cascades = 1, softShadows = false,
        localLightShadows = false, ssao = false, waterCheapBeyond = 0f, waterHideBeyond = 150f,
        lilyScale = 0.55f, lilyHideBeyond = 110f, flowerScale = 0.65f, decorSmallBeyond = 70f, decorLargeBeyond = 160f, lodBias = 1f,
    };

    public static Preset For(Level level) => level == Level.Low ? Low : level == Level.Medium ? Medium : High;

    public static GraphicsQuality Instance { get; private set; }
    public static Level Current { get; private set; } = Level.High;
    /// <summary>The settings in use now (a preset, or a mix set by the bench).</summary>
    public static Preset Active { get; private set; } = High;

    private const string PrefKey = "Capstone.GraphicsQuality";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Instance = null; Current = Level.High; Active = High; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (Instance != null) return;
        var go = new GameObject("Graphics quality");
        DontDestroyOnLoad(go);
        go.AddComponent<GraphicsQuality>();
    }

    // ---------------- Saved originals ----------------

    private UniversalRenderPipelineAsset asset;
    private bool savedAsset;
    private float origScale, origShadowDistance, origLodBias;
    private int origResolution, origCascades;
    private readonly Dictionary<ScriptableRendererFeature, bool> ssaoFeatures = new Dictionary<ScriptableRendererFeature, bool>();
    private readonly Dictionary<Light, LightShadows> lightShadows = new Dictionary<Light, LightShadows>();
    private float nextLightScan;

    private struct Decor { public Renderer renderer; public float size; public bool culled; }
    private readonly List<Decor> decor = new List<Decor>();
    private int decorCursor;
    private Transform eye;

    private float showUntil;

    private void Awake()
    {
        Instance = this;
        Level start = (Level)Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, (int)Level.High), 0, 2);
        string[] args = System.Environment.GetCommandLineArgs();
        int at = System.Array.IndexOf(args, "-quality");
        if (at >= 0 && at + 1 < args.Length && System.Enum.TryParse(args[at + 1], true, out Level fromArgs)) start = fromArgs;
        SceneManager.sceneLoaded += SceneLoaded;
        Set(start, false);
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= SceneLoaded;
        Restore();
        if (Instance == this) Instance = null;
    }

    private void OnApplicationQuit() => Restore();

    private void SceneLoaded(Scene scene, LoadSceneMode mode)
    {
        decor.Clear();
        decorCursor = 0;
        lightShadows.Clear();
        Apply(Active);
    }

    // ---------------- Switching ----------------

    /// <summary>Picks a preset (and remembers it when save is true).</summary>
    public static void Set(Level level, bool save = true)
    {
        Current = level;
        if (save) { PlayerPrefs.SetInt(PrefKey, (int)level); PlayerPrefs.Save(); }
        if (Instance != null) { Instance.Apply(For(level)); Instance.showUntil = Time.unscaledTime + 1.5f; }
        else Active = For(level);
    }

    /// <summary>Applies any mix of settings (the bench uses this to change one setting at a time).</summary>
    public void Apply(Preset p)
    {
        Active = p;
        ApplyPipeline(p);
        ApplyLights(p);
        GravityWell.LodDistance = p.waterCheapBeyond;
        GravityWell.CullDistance = p.waterHideBeyond > 0f ? p.waterHideBeyond : 1e6f;
        // Low: no caustics thrown on the rock below the blobs (they are all cheap there anyway).
        // Low: the waterfall and the water columns between blobs drop ripples, spray and sparkle.
        Shader.SetGlobalFloat("_WaterSimple", p.waterCheapBeyond > 0f ? 0f : 1f);
        // Light beads in the water, and the ceiling lakes' mirror (an extra render; off on Low).
        WaterLights.MaxBeads = p.waterCheapBeyond >= 40f ? 16 : p.waterCheapBeyond > 0f ? 10 : 5;
        MirrorPool.MirrorCeilings = p.waterCheapBeyond > 0f;
        // Light shafts in the water: full on High, short on Medium, off on Low.
        Shader.SetGlobalFloat("_WaterShaftSteps", p.waterCheapBeyond >= 40f ? 10f : p.waterCheapBeyond > 0f ? 5f : 0f);
        LilyField.DistanceScale = p.lilyScale;
        LilyField.HideBeyond = p.lilyHideBeyond;
        FloraPatch.DistanceScale = p.flowerScale;
        if (p.decorSmallBeyond <= 0f && p.decorLargeBeyond <= 0f) ShowAllDecor();
    }

    private void ApplyPipeline(Preset p)
    {
        if (asset == null) asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (asset == null) return;
        if (!savedAsset)
        {
            savedAsset = true;
            origScale = asset.renderScale;
            origShadowDistance = asset.shadowDistance;
            origResolution = asset.mainLightShadowmapResolution;
            origCascades = asset.shadowCascadeCount;
            origLodBias = QualitySettings.lodBias;
            foreach (ScriptableRendererData data in asset.rendererDataList)
            {
                if (data == null) continue;
                foreach (ScriptableRendererFeature feature in data.rendererFeatures)
                    if (feature != null && feature.GetType().Name == "ScreenSpaceAmbientOcclusion") ssaoFeatures[feature] = feature.isActive;
            }
        }
        asset.renderScale = p.renderScale;
        asset.shadowDistance = p.shadowDistance;
        asset.mainLightShadowmapResolution = p.shadowResolution;
        asset.shadowCascadeCount = Mathf.Clamp(p.cascades, 1, 4);
        QualitySettings.lodBias = p.lodBias;
        foreach (var pair in ssaoFeatures)
            if (pair.Key != null) pair.Key.SetActive(pair.Value && p.ssao);
    }

    private void ApplyLights(Preset p)
    {
        foreach (Light light in FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!lightShadows.TryGetValue(light, out LightShadows original))
            {
                original = light.shadows;
                lightShadows[light] = original;
            }
            if (original == LightShadows.None) continue;
            LightShadows want = original;
            if (light.type == LightType.Directional) { if (!p.softShadows) want = LightShadows.Hard; }
            else if (!p.localLightShadows) want = LightShadows.None;
            else if (!p.softShadows) want = LightShadows.Hard;
            if (light.shadows != want) light.shadows = want;
        }
        nextLightScan = Time.unscaledTime + 3f;
    }

    private void Restore()
    {
        if (asset != null && savedAsset)
        {
            asset.renderScale = origScale;
            asset.shadowDistance = origShadowDistance;
            asset.mainLightShadowmapResolution = origResolution;
            asset.shadowCascadeCount = origCascades;
            QualitySettings.lodBias = origLodBias;
            foreach (var pair in ssaoFeatures) if (pair.Key != null) pair.Key.SetActive(pair.Value);
            savedAsset = false;
        }
        foreach (var pair in lightShadows) if (pair.Key != null) pair.Key.shadows = pair.Value;
        lightShadows.Clear();
        ShowAllDecor();
    }

    // ---------------- Every frame ----------------

    private void Update()
    {
        Keyboard keys = Keyboard.current;
        // Shift+F5 is the distance haze switch (AerialPerspective), not a quality step.
        if (keys != null && keys.f5Key.wasPressedThisFrame && !keys.shiftKey.isPressed)
            Set(Current == Level.High ? Level.Medium : Current == Level.Medium ? Level.Low : Level.High);

        // Lights made later (landmarks build their own) get the same shadow rule.
        if (Time.unscaledTime > nextLightScan) ApplyLights(Active);
        CullDecor();
    }

    // Decor: a slice of renderers a frame, each switched off when further than its size's limit.
    private void CullDecor()
    {
        Preset p = Active;
        if (p.decorSmallBeyond <= 0f && p.decorLargeBeyond <= 0f) return;
        if (decor.Count == 0 && !CollectDecor()) return;
        if (eye == null)
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            eye = cam.transform;
        }
        Vector3 at = eye.position;
        int slice = Mathf.Min(decor.Count, 500);
        for (int n = 0; n < slice; n++)
        {
            decorCursor = (decorCursor + 1) % decor.Count;
            Decor d = decor[decorCursor];
            if (d.renderer == null || !d.renderer.gameObject.activeInHierarchy) continue;
            Bounds b = d.renderer.bounds;
            if (d.size <= 0f) d.size = b.extents.magnitude;
            // Big pieces (cliffs, trees) keep drawing far; the very biggest always draw.
            float limit = d.size > 12f ? 0f : d.size > 2f ? p.decorLargeBeyond : p.decorSmallBeyond;
            bool off = limit > 0f && b.SqrDistance(at) > limit * limit;
            if (off != d.culled) { d.renderer.forceRenderingOff = off; d.culled = off; }
            decor[decorCursor] = d;
        }
    }

    private bool CollectDecor()
    {
        for (int s = 0; s < SceneManager.sceneCount; s++)
        {
            Transform root = WorldStreaming.FindRoot(SceneManager.GetSceneAt(s));
            if (root == null) continue;
            foreach (WorldStreaming.Group group in WorldStreaming.Groups)
            {
                Transform folder = WorldStreaming.FindGroup(root, group.path);
                if (folder == null) continue;
                foreach (Renderer r in folder.GetComponentsInChildren<Renderer>(true))
                    if (!r.forceRenderingOff) decor.Add(new Decor { renderer = r });
            }
        }
        // Nothing to cull here: do not search again every frame.
        if (decor.Count == 0) decor.Add(new Decor());
        return true;
    }

    private void ShowAllDecor()
    {
        for (int i = 0; i < decor.Count; i++)
        {
            Decor d = decor[i];
            if (!d.culled) continue;
            if (d.renderer != null) d.renderer.forceRenderingOff = false;
            d.culled = false;
            decor[i] = d;
        }
    }

    /// <summary>For the bench: how many decor renderers are switched off right now, out of how many.</summary>
    public void DecorCount(out int culled, out int total)
    {
        culled = 0; total = 0;
        foreach (Decor d in decor) { if (d.renderer == null) continue; total++; if (d.culled) culled++; }
    }

    /// <summary>For the bench: runs the decor check over every renderer at once.</summary>
    public void CullAllDecorNow()
    {
        int n = Mathf.Max(1, decor.Count / 500 + 1);
        for (int i = 0; i < n; i++) CullDecor();
    }

    // ---------------- Level marker ----------------

    // Three small bars in the bottom-right corner, filled up to the level.
    private void OnGUI()
    {
        if (Time.unscaledTime > showUntil || Event.current.type != EventType.Repaint) return;
        float size = Mathf.Max(8f, Screen.height * 0.012f), gap = size * 0.6f;
        int filled = (int)Current + 1;
        for (int i = 0; i < 3; i++)
        {
            float h = size * (1.2f + i * 0.9f);
            var rect = new Rect(Screen.width - (3 - i) * (size + gap) - size, Screen.height - size * 2f - h, size, h);
            GUI.color = i < filled ? new Color(1f, 1f, 1f, 0.85f) : new Color(1f, 1f, 1f, 0.2f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
        }
        GUI.color = Color.white;
    }
}
