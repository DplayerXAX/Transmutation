using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>F8 territory coverage and travel shortcuts in Scene_World playtests.</summary>
[DefaultExecutionOrder(-100)]
public sealed class WorldDebugMenu : MonoBehaviour
{
    public static bool IsOpen { get; private set; }
    private static int closedFrame = -1;
    internal static bool BlocksPlayerInput => IsOpen || closedFrame == Time.frameCount;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private readonly struct Destination
    {
        public readonly string Label;
        public readonly Vector3 Probe;
        public readonly float Depth;
        public readonly float Yaw;

        public Destination(string label, Vector3 probe, float depth, float yaw)
        {
            Label = label;
            Probe = probe;
            Depth = depth;
            Yaw = yaw;
        }
    }

    private static readonly Destination[] Destinations =
    {
        new Destination("Forest", new Vector3(WorldMapTerrain.SpawnExit.x + 10f, 22f, WorldMapTerrain.SpawnExit.y + 4f), 24f, 40f),
        new Destination("Sky Island", WorldMapTerrain.IslandOffset + new Vector3(0f, 80f, 0f), 110f, 0f),
        // The full-size Basilt battlefield's connecting shelf (donor x -72, z -42), above the ravine.
        new Destination("Asura", new Vector3(-612f, 43f, 103f), 15f, 75f),
        new Destination("Mushroom", WorldMapTerrain.MushroomOffset + new Vector3(0f, 8f, 0f), 24f, 0f),
        new Destination("Bubble", new Vector3(WorldMapTerrain.FlowerCentre.x, 48f, WorldMapTerrain.FlowerCentre.y), 48f, 200f),
        // On the street south of the Gate tower in the north-west ruins district.
        new Destination("Structures", new Vector3(-62f, 32f, 253f), 28f, 0f),
    };

    private static readonly Vector2[] ProbeOffsets =
    {
        Vector2.zero, new Vector2(3f, 0f), new Vector2(-3f, 0f), new Vector2(0f, 3f), new Vector2(0f, -3f),
        new Vector2(6f, 0f), new Vector2(-6f, 0f), new Vector2(0f, 6f), new Vector2(0f, -6f),
    };

    private GameObject panel;
    private MergeDebugMenu mergeMenu;
    private Text coverageLabel, status;
    private Font font;
    private bool coverage;
    private CursorLockMode previousLock;
    private bool previousCursorVisible;
    private SmoothFirstPersonController player;
    private AsuraTerritoryOverlay[] overlays;
    private Material coverageMaterial;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        IsOpen = false;
        closedFrame = -1;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        bool experiment = scene.name == PlayerMergeController.SceneName;
        if (!experiment && scene.name != RegionTitles.WorldSceneName) return;
        var host = new GameObject("World debug (F8)");
        SceneManager.MoveGameObjectToScene(host, scene);
        var menu = host.AddComponent<WorldDebugMenu>();
        if (experiment) menu.mergeMenu = host.AddComponent<MergeDebugMenu>();
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (IsOpen)
        {
            if (keyboard.f8Key.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame) Close();
        }
        else if (keyboard.f8Key.wasPressedThisFrame)
        {
            if (player == null) player = FindFirstObjectByType<SmoothFirstPersonController>();
            if (player != null && player.isActiveAndEnabled && player.gameObject.scene == gameObject.scene &&
                !MeditationController.BlocksPlayerInput && !RestSpotSystem.BlocksInteraction)
                Open();
        }
    }

    private void Open()
    {
        if (!mergeMenu && panel == null) BuildPanel();
        if (FindFirstObjectByType<EventSystem>() == null)
        {
            var events = new GameObject("World debug events", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.transform.SetParent(transform, false);
        }
        previousLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        IsOpen = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        if (mergeMenu) { mergeMenu.Open(player.GetComponent<PlayerMergeController>()); return; }
        status.text = "";
        panel.SetActive(true);
        SetCoverage(true);
    }

    private void Close()
    {
        if (mergeMenu && mergeMenu.Visible) mergeMenu.Close();
        else
        {
            if (panel == null || !panel.activeSelf) return;
            SetCoverage(false);
            panel.SetActive(false);
        }
        IsOpen = false;
        closedFrame = Time.frameCount;
        Cursor.lockState = previousLock;
        Cursor.visible = previousCursorVisible;
    }

    private void OnDisable() => Close();

    private void OnDestroy()
    {
        if (coverageMaterial != null) Destroy(coverageMaterial);
    }

    private void SetCoverage(bool visible)
    {
        if (visible && (overlays == null || overlays.Length == 0))
        {
            var shader = Resources.Load<Shader>("AsuraTerritoryOverlay");
            if (shader != null && coverageMaterial == null)
                coverageMaterial = new Material(shader) { name = "World territory debug", hideFlags = HideFlags.DontSave };
            var found = new System.Collections.Generic.List<AsuraTerritoryOverlay>();
            foreach (AsuraTerritory territory in FindObjectsByType<AsuraTerritory>(FindObjectsSortMode.None))
            {
                if (territory.gameObject.scene != gameObject.scene) continue;
                var overlay = territory.GetComponent<AsuraTerritoryOverlay>();
                if (overlay == null) overlay = territory.gameObject.AddComponent<AsuraTerritoryOverlay>();
                if (overlay.overlayMaterial == null) overlay.overlayMaterial = coverageMaterial;
                if (overlay.overlayMaterial != null) found.Add(overlay);
            }
            overlays = found.ToArray();
        }
        coverage = visible && overlays != null && overlays.Length > 0;
        if (overlays != null)
            foreach (AsuraTerritoryOverlay overlay in overlays)
                if (overlay != null) overlay.showCoverage = coverage;
        coverageLabel.text = "Territory  " + (coverage ? "ON" : "OFF");
    }

    private void TeleportToTutorial()
    {
        var tutorial = GameObject.Find(WorldMapTerrain.TutorialRootName);
        if (tutorial == null)
        {
            status.text = "Tutorial start unavailable.";
            return;
        }
        Teleport(new Destination("Tutorial Start", tutorial.transform.TransformPoint(Vector3.up * 3f),
            9f, tutorial.transform.eulerAngles.y + 90f));
    }

    private void Teleport(Destination destination)
    {
        if (player == null || !player.isActiveAndEnabled || player.Body == null || player.Body.isKinematic ||
            player.Climbing || player.WallRunning || player.Restricted || player.RidingGecko || player.ChainsawRiding ||
            player.BubbleMovementBlocked || player.ExternalMotion != null ||
            player.TryGetComponent(out PlayerBugGrip grip) && grip.IsGripping ||
            BoneAwakeningCutscene.Playing || FindFirstObjectByType<TutorialExitSequence>() is { Running: true })
        {
            status.text = "Teleport is available when you have movement control.";
            return;
        }

        if (!TryFindLanding(destination, out Vector3 landing))
        {
            status.text = "No clear ground near " + destination.Label + ".";
            return;
        }

        player.TeleportForDebug(landing, destination.Yaw);
        Close();
    }

    private bool TryFindLanding(Destination destination, out Vector3 landing)
    {
        landing = default;
        var capsule = player.GetComponent<CapsuleCollider>();
        if (capsule == null || !capsule.enabled) return false;
        Bounds bounds = capsule.bounds;
        Vector3 centreOffset = bounds.center - player.transform.position;
        float radius = Mathf.Max(bounds.extents.x, bounds.extents.z);
        Vector3 endOffset = Vector3.up * Mathf.Max(0f, bounds.extents.y - radius);
        Physics.SyncTransforms();
        foreach (Vector2 offset in ProbeOffsets)
        {
            Vector3 probe = destination.Probe + new Vector3(offset.x, 0f, offset.y);
            if (!Physics.Raycast(probe, Vector3.down, out RaycastHit hit, destination.Depth,
                player.GroundLayers, QueryTriggerInteraction.Ignore) || hit.normal.y < 0.65f) continue;
            Vector3 centre = hit.point + Vector3.up * (bounds.extents.y + 0.2f);
            if (Physics.CheckCapsule(centre - endOffset, centre + endOffset, radius, player.GroundLayers,
                QueryTriggerInteraction.Ignore)) continue;
            landing = centre - centreOffset;
            return true;
        }
        return false;
    }

    private void BuildPanel()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var canvas = new GameObject("World debug canvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas.transform.SetParent(transform, false);
        canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.GetComponent<Canvas>().sortingOrder = 90;
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.matchWidthOrHeight = 0.5f;
        var background = new GameObject("World debug panel", typeof(RectTransform), typeof(Image));
        panel = background;
        var rect = background.GetComponent<RectTransform>();
        rect.SetParent(canvas.transform, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
        rect.anchoredPosition = new Vector2(-18f, -18f);
        rect.sizeDelta = new Vector2(308f, 474f);
        background.GetComponent<Image>().color = new Color(0.035f, 0.05f, 0.065f, 0.97f);

        AddLabel(rect, "World Debug  ·  F8", 20, 16f, 28f);
        coverageLabel = AddButton(rect, "Territory", 52f, () => SetCoverage(!coverage));
        AddLabel(rect, "Gold Light   ·   Purple Dark\nIvory overlap   ·   Grey unclaimed", 14, 92f, 44f);
        AddButton(rect, "Tutorial Start", 142f, TeleportToTutorial);
        for (int i = 0; i < Destinations.Length; i++)
        {
            Destination destination = Destinations[i];
            AddButton(rect, destination.Label, 180f + i * 38f, () => Teleport(destination));
        }
        status = AddLabel(rect, "", 14, 410f, 46f);
        panel.SetActive(false);
    }

    private Text AddLabel(RectTransform parent, string label, int size, float top, float height)
    {
        var go = new GameObject("Label", typeof(RectTransform), typeof(Text));
        Place(go.GetComponent<RectTransform>(), parent, top, height);
        var text = go.GetComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.text = label;
        text.color = Color.white;
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;
        return text;
    }

    private Text AddButton(RectTransform parent, string label, float top, UnityEngine.Events.UnityAction action)
    {
        var go = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button));
        var rect = go.GetComponent<RectTransform>();
        Place(rect, parent, top, 32f);
        go.GetComponent<Image>().color = new Color(0.18f, 0.25f, 0.31f);
        var button = go.GetComponent<Button>();
        button.onClick.AddListener(action);
        return AddLabel(rect, label, 16, 0f, 32f);
    }

    private static void Place(RectTransform rect, RectTransform parent, float top, float height)
    {
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -top);
        rect.sizeDelta = new Vector2(-24f, height);
    }
#endif
}
