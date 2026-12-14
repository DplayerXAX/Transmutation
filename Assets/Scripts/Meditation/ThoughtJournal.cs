using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// Tab opens the journal anywhere as the character's thoughts: the same giant stone slab as the
/// reflection space appears in front of the player, resting on a soft, shadowless thought bubble
/// in the reflection space's paper white. It is the real slab, drawn by its own camera on top of
/// the game view, so it never sinks into walls. Movement, look and gameplay input pause while it
/// is open; the world keeps running. Tab or Esc returns to the world.
/// </summary>
[DefaultExecutionOrder(-35)]
public sealed class ThoughtJournal : MonoBehaviour
{
    private const float FadeTime = 0.22f, ToastTime = 3.2f;
    // Far below every level, so the thought camera's short range sees only the slab and its bubble.
    private static readonly Vector3 RigPosition = new(0f, -5000f, 0f);
    // How much of the screen width the slab takes; the bubble reaches a little past it.
    private const float SlabScreenWidth = 0.7f;
    private const float SlabCenterHeight = 3.2f;
    private const float SeepTime = 0.7f;
    private static ThoughtJournal instance;
    private static readonly int OpenId = Shader.PropertyToID("_Open");

    private GameObject rig;
    private Camera thoughtCamera;
    private Transform pivot;
    private SlabJournal slab;
    private MeshRenderer bubble;
    private Material seep;
    private float seepBlend;
    private readonly List<Object> owned = new();
    private readonly List<GameObject> inscriptions = new();
    private readonly List<Object> inscriptionMeshes = new();
    private Material stone, glyphStone;
    private UniversalAdditionalCameraData stackedOn;
    private Canvas hintCanvas;
    private Text toast;
    private CanvasGroup toastGroup;
    private SmoothFirstPersonController player;
    private bool open, skipScene;
    private float blend, toastUntil, nextLook, nextSceneLook;

    /// <summary>True while the thought journal is open; gameplay input treats it like a pause.</summary>
    public static bool IsOpen => instance != null && instance.open;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (instance != null) return;
        var go = new GameObject("Thought Journal");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<ThoughtJournal>();
    }

    private void Awake()
    {
        BuildToast();
        JournalBook.PageUnlocked += OnPageUnlocked;
    }

    private void OnDestroy()
    {
        JournalBook.PageUnlocked -= OnPageUnlocked;
        Unstack();
        foreach (var item in owned) if (item != null) Destroy(item);
        foreach (var mesh in inscriptionMeshes) if (mesh != null) Destroy(mesh);
        if (instance == this) instance = null;
    }

    private void Update()
    {
        // Each search walks every object of the scene (5 ms a frame in Scene_World, 2026-12-11): the player is looked
        // for only while there is none, once a second; the showcase check runs when a player is found and every 10 s.
        bool found = false;
        if (player == null && Time.unscaledTime >= nextLook)
        {
            nextLook = Time.unscaledTime + 1f;
            player = FindFirstObjectByType<SmoothFirstPersonController>();
            found = player != null;
        }
        if (found || Time.unscaledTime >= nextSceneLook)
        {
            nextSceneLook = Time.unscaledTime + 10f;
            skipScene = FindFirstObjectByType<AsuraShowcase>() != null || FindFirstObjectByType<LeafGardenShowcase>() != null;
        }
        Keyboard keyboard = Keyboard.current;
        if (open && (player == null || !player.isActiveAndEnabled)) Close();
        else if (open && keyboard != null && keyboard.escapeKey.wasPressedThisFrame) { if (!slab.CancelSticker()) Close(); }
        else if (keyboard != null && keyboard.tabKey.wasPressedThisFrame) PressTab();

        if (rig != null && rig.activeSelf)
        {
            blend = Mathf.MoveTowards(blend, open ? 1f : 0f, Time.unscaledDeltaTime / FadeTime);
            float t = Mathf.SmoothStep(0f, 1f, blend);
            // The paper seeps out a little slower than the slab arrives, and draws back after it leaves.
            seepBlend = Mathf.MoveTowards(seepBlend, open ? 1f : 0f, Time.unscaledDeltaTime / SeepTime);
            if (seep != null) seep.SetFloat(OpenId, Mathf.SmoothStep(0f, 1f, seepBlend));
            pivot.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, t);
            Frame();
            if (!open && blend <= 0f && seepBlend <= 0f) Hide();
        }
        UpdateToast();
    }

    private void PressTab()
    {
        if (open) Close();
        else if (CanOpen()) Open();
    }

#if UNITY_EDITOR
    /// <summary>What a Tab press does, for validation runs that cannot deliver real key presses.</summary>
    internal static void PressTabForEditor()
    {
        if (instance == null) Boot();
        instance.player = FindFirstObjectByType<SmoothFirstPersonController>();
        instance.PressTab();
    }

    internal static Camera ThoughtCameraForEditor => instance != null ? instance.thoughtCamera : null;
    internal static SlabJournal SlabForEditor => instance != null ? instance.slab : null;
    internal static MeshRenderer BubbleForEditor => instance != null ? instance.bubble : null;
    internal static bool ShownForEditor => instance != null && instance.rig != null && instance.rig.activeSelf;
#endif

    private bool CanOpen() =>
        !skipScene && !ErosionDemoControls.PanelShowing && player != null && player.isActiveAndEnabled && !player.Restricted &&
        !MeditationController.BlocksPlayerInput && !RestSpotSystem.BlocksInteraction && !BoneAwakeningCutscene.Playing &&
        (Application.isFocused || Application.isBatchMode);

    private void Open()
    {
        if (rig == null) Build();
        open = true;
        rig.SetActive(true);
        hintCanvas.gameObject.SetActive(true);
        Stack();
        Inscribe();
        Frame();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        slab.View.RefreshSatchel(ReflectionProgress.Load().Unlocked);
        slab.BeginEditing(SlabJournalButton.Action.Type, thoughtCamera);
        // Thinking about the creature in hand turns straight to its page.
        var carrier = player.GetComponentInChildren<PlayerCreatureCarrier>();
        Creature carried = carrier != null ? carrier.CarriedCreature : null;
        if (carried != null) slab.View.ShowFamily(JournalBook.FamilyOf(carried));
        toastUntil = 0f;
    }

    private void Close()
    {
        if (!open) return;
        open = false;
        slab.EndEditing();
        hintCanvas.gameObject.SetActive(false);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Hide()
    {
        Unstack();
        rig.SetActive(false);
    }

    // ---------- The thought camera ----------

    private void Stack()
    {
        Camera main = Camera.main;
        if (main == null || main == thoughtCamera) return;
        thoughtCamera.fieldOfView = main.fieldOfView;
        var data = main.GetUniversalAdditionalCameraData();
        if (data.renderType != CameraRenderType.Base)
        {
            Debug.LogWarning("The thought journal needs the main camera to be a base camera.");
            return;
        }
        if (stackedOn != null && stackedOn != data) Unstack();
        if (!data.cameraStack.Contains(thoughtCamera)) data.cameraStack.Add(thoughtCamera);
        stackedOn = data;
    }

    private void Unstack()
    {
        if (stackedOn != null && thoughtCamera != null) stackedOn.cameraStack.Remove(thoughtCamera);
        stackedOn = null;
    }

#if UNITY_EDITOR
    internal static bool StackedForEditor(Camera main) =>
        instance != null && main != null && main.GetUniversalAdditionalCameraData().cameraStack.Contains(instance.thoughtCamera);
#endif

    /// <summary>Keeps the slab the same share of the screen at any aspect ratio.</summary>
    private void Frame()
    {
        float halfWidth = Mathf.Tan(thoughtCamera.fieldOfView * 0.5f * Mathf.Deg2Rad) * thoughtCamera.aspect;
        float distance = ReflectionSpace.SlabFace.width / (2f * SlabScreenWidth * Mathf.Max(0.1f, halfWidth));
        pivot.localPosition = new Vector3(0f, 0f, distance);
        thoughtCamera.farClipPlane = distance + 20f;
    }

    // ---------- Building ----------

    private void Build()
    {
        rig = new GameObject("Thought Space");
        rig.transform.SetParent(transform, false);
        rig.transform.position = RigPosition;

        thoughtCamera = new GameObject("Thought Camera").AddComponent<Camera>();
        thoughtCamera.transform.SetParent(rig.transform, false);
        thoughtCamera.nearClipPlane = 0.3f;
        var cameraData = thoughtCamera.GetUniversalAdditionalCameraData();
        cameraData.renderType = CameraRenderType.Overlay;
        cameraData.renderShadows = false;
        cameraData.renderPostProcessing = false;

        pivot = new GameObject("Thought Pivot").transform;
        pivot.SetParent(rig.transform, false);

        var source = Resources.Load<GameObject>("ReflectionRig");
        var space = source != null ? source.GetComponentInChildren<ReflectionSpace>(true) : null;
        stone = space != null && space.StoneMaterial != null ? space.StoneMaterial : Own(InkStone());
        glyphStone = Own(RestSpotSystem.MakeRestMaterial(new Color(0.88f, 0.87f, 0.84f)));

        // The same giant slab as the theater, facing the camera.
        var board = new GameObject("Thought Slab");
        board.transform.SetParent(pivot, false);
        board.transform.localPosition = new Vector3(0f, -SlabCenterHeight, 0f);
        board.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        board.AddComponent<MeshFilter>().sharedMesh = Own(MeditationShapes.Slab(ReflectionSpace.SlabFace, 32));
        var renderer = board.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = stone;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        slab = board.AddComponent<SlabJournal>();
        slab.Setup(ReflectionProgress.Load().Unlocked);

        BuildBubble();
        BuildHint();
        rig.SetActive(false);
    }

    private void Inscribe()
    {
        foreach (var glyph in inscriptions) if (glyph != null) Destroy(glyph);
        foreach (var mesh in inscriptionMeshes) if (mesh != null) Destroy(mesh);
        inscriptionMeshes.Clear();
        inscriptions.Clear();
        Transform board = slab.transform;
        int before = board.childCount;
        ReflectionSpace.Inscribe(board, glyphStone, inscriptionMeshes);
        for (int i = before; i < board.childCount; i++) inscriptions.Add(board.GetChild(i).gameObject);
    }

    /// <summary>
    /// A flat, unlit patch of reflection-space paper behind the slab, bigger than it, whose edge
    /// breaks into drifting, spinning dots that seep out into the world (Capstone/Meditation/ThoughtSeep).
    /// </summary>
    private void BuildBubble()
    {
        var shader = Resources.Load<Shader>("ThoughtSeep");
        if (shader == null) shader = Shader.Find("Capstone/Meditation/ThoughtSeep");
        if (shader == null) { Debug.LogWarning("The thought bubble shader is missing."); return; }
        seep = Own(new Material(shader));
        var quad = new GameObject("Thought Bubble");
        quad.transform.SetParent(pivot, false);
        quad.transform.localPosition = new Vector3(0f, 0f, 1.6f);
        var mesh = Own(new Mesh { name = "Thought bubble" });
        const float halfWidth = 24f, halfHeight = 14f;
        mesh.vertices = new[]
        {
            new Vector3(-halfWidth, -halfHeight, 0f), new Vector3(halfWidth, -halfHeight, 0f),
            new Vector3(-halfWidth, halfHeight, 0f), new Vector3(halfWidth, halfHeight, 0f)
        };
        mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(halfWidth * 2f, halfHeight * 2f, 1f));
        quad.AddComponent<MeshFilter>().sharedMesh = mesh;
        bubble = quad.AddComponent<MeshRenderer>();
        bubble.sharedMaterial = seep;
        bubble.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        bubble.receiveShadows = false;
    }

    private static Material InkStone()
    {
        var material = new Material(Shader.Find("Capstone/Meditation/Ink"));
        material.SetColor("_PaperColor", new Color(0.08f, 0.08f, 0.09f));
        material.SetColor("_ShadeColor", new Color(0.08f, 0.08f, 0.09f) * 0.65f);
        material.SetColor("_InkColor", Color.white);
        material.SetFloat("_EdgeRound", 0f);
        return material;
    }

    private T Own<T>(T item) where T : Object
    {
        owned.Add(item);
        return item;
    }

    // ---------- Screen text ----------

    private void BuildHint()
    {
        var root = new GameObject("Thought Hint", typeof(RectTransform));
        root.transform.SetParent(transform, false);
        hintCanvas = root.AddComponent<Canvas>();
        hintCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        hintCanvas.sortingOrder = 105;
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        var back = Label(root.transform, "[Tab] Back to the world", 20, new Color(0.96f, 0.92f, 0.82f, 0.75f));
        back.rectTransform.anchorMin = back.rectTransform.anchorMax = new Vector2(0f, 0f);
        back.alignment = TextAnchor.MiddleLeft;
        back.rectTransform.anchoredPosition = new Vector2(330f, 36f);
        back.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.7f);
        root.SetActive(false);
    }

    private void BuildToast()
    {
        var root = new GameObject("Thought Notice", typeof(RectTransform));
        root.transform.SetParent(transform, false);
        var notice = root.AddComponent<Canvas>();
        notice.renderMode = RenderMode.ScreenSpaceOverlay;
        notice.sortingOrder = 105;
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        toastGroup = root.AddComponent<CanvasGroup>();
        toastGroup.alpha = 0f;
        toastGroup.blocksRaycasts = false;
        toast = Label(root.transform, "", 24, new Color(0.96f, 0.92f, 0.82f, 0.9f));
        toast.fontStyle = FontStyle.Italic;
        toast.rectTransform.anchorMin = toast.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        toast.rectTransform.anchoredPosition = new Vector2(0f, 170f);
        toast.rectTransform.sizeDelta = new Vector2(900f, 40f);
        toast.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.7f);
    }

    private void OnPageUnlocked(SlabJournalData.Page page)
    {
        if (open) return;
        toast.text = "Something to remember...   [Tab]";
        toastUntil = Time.unscaledTime + ToastTime;
    }

    private void UpdateToast()
    {
        float left = toastUntil - Time.unscaledTime;
        toastGroup.alpha = open || left <= 0f ? 0f : Mathf.Clamp01(left / 0.6f) * Mathf.Clamp01((ToastTime - left) / 0.3f);
    }

    private static Text Label(Transform parent, string value, int size, Color color)
    {
        var label = new GameObject(value.Length > 0 ? value : "Label", typeof(RectTransform)).AddComponent<Text>();
        label.transform.SetParent(parent, false);
        label.rectTransform.sizeDelta = new Vector2(600f, 36f);
        label.font = JournalText.Font;
        label.fontSize = size;
        label.color = color;
        label.text = value;
        label.alignment = TextAnchor.MiddleCenter;
        label.supportRichText = false;
        label.raycastTarget = false;
        return label;
    }
}
