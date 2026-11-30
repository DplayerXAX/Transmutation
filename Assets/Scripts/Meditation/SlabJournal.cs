using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>The journal spread written on the giant slab, with stone controls and stone bookmark slips.</summary>
public sealed class SlabJournal : MonoBehaviour
{
    // Scale of the spread on the slab: it fills the face between the ground and the inscriptions.
    private const float Unit = 0.009f;
    private static readonly Vector3 FacePosition = new(0f, 2.6f, 0.64f);
    private static readonly Color SlabInk = new(0.07f, 0.07f, 0.08f);
    // Bookmark slips: their tops stand just above the slab's top edge, the rest hidden inside it.
    private const float SlipTop = 6.55f, SlipHeight = 1.3f, SlipPeek = 34f, SlipThickness = 0.008f;
    // The bookmark row runs nearly the full width of the slab's top edge (spread units).
    private const float SlipRowWidth = 1440f;
    private JournalSpreadView spread;
    private RectTransform face;
    private Material buttonStone, slipStone;
    private readonly List<Mesh> slipMeshes = new();
    private readonly List<Material> slipIcons = new();
    private bool ownStone;
    private static readonly int HatchId = Shader.PropertyToID("_HatchStrength");

    internal JournalSpreadView View => spread;
    /// <summary>Centre of the spread and its bookmark slips in world space, for framing the camera.</summary>
    internal Vector3 FocusCenter => transform.TransformPoint(new Vector3(0f, 3.45f, FacePosition.z));
    /// <summary>Size of the spread and its bookmark slips in metres (width, height).</summary>
    internal Vector2 FocusSize => new(face.sizeDelta.x * Unit, 7f);

    internal void Setup(IReadOnlyList<string> unlocked)
    {
        face = (RectTransform)new GameObject("Physical Journal", typeof(RectTransform)).transform;
        face.SetParent(transform, false);
        face.sizeDelta = new Vector2(JournalLayout.SpreadWidth + 40f, JournalSpreadView.TotalHeight);
        face.localPosition = FacePosition;
        face.localRotation = Quaternion.Euler(0, 180, 0);
        face.localScale = Vector3.one * Unit;
        var canvas = face.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = Camera.main;
        var raycaster = face.gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
        raycaster.enabled = false;

        var renderer = GetComponent<MeshRenderer>();
        if (renderer != null && renderer.sharedMaterial != null)
        {
            // Plain stone behind the writing: the shader's diagonal hatching makes text hard to read.
            slipStone = new Material(renderer.sharedMaterial) { name = "Journal slab stone" };
            if (slipStone.HasProperty(HatchId)) slipStone.SetFloat(HatchId, 0f);
            renderer.sharedMaterial = slipStone;
            ownStone = true;
        }
        spread = gameObject.AddComponent<JournalSpreadView>();
        // Writing sits straight on the stone: no page panels, frames or drawn tabs.
        spread.PhysicalControls = true;
        spread.BookmarkRowY = (SlipTop - FacePosition.y) / Unit - SlipPeek;
        spread.BookmarkBody = MakeSlip;
        spread.BookmarkRowWidth = SlipRowWidth;
        spread.Setup(face, canvas, raycaster, Color.clear, SlabInk, Color.clear, 110);
        spread.RefreshSatchel(unlocked);

        buttonStone = RestSpotSystem.MakeRestMaterial(new Color(0.16f, 0.14f, 0.12f));
        foreach (var (rect, action) in spread.Controls) MakePhysical(rect, action);
    }

    /// <summary>
    /// A bookmark is a thin slip of the same black stone, tucked into the slab's top edge so only
    /// its head shows. The returned transform sits at the top centre of the slip.
    /// </summary>
    private Transform MakeSlip(RectTransform tab, Texture2D art, string text)
    {
        float width = tab.sizeDelta.x * Unit;
        var shape = new SlabShape
        {
            width = width * 0.96f, height = SlipHeight, depth = SlipThickness, taper = 0.94f, roughness = 0.004f,
            seed = 31 + slipMeshes.Count
        };
        Mesh mesh = MeditationShapes.Slab(shape, 10);
        slipMeshes.Add(mesh);
        var slip = new GameObject(text != null ? "Notes Slip" : "Bookmark Slip").transform;
        slip.SetParent(transform, false);
        slip.localPosition = new Vector3(0f, SlipTop, 0f);
        var body = new GameObject("Stone");
        body.transform.SetParent(slip, false);
        body.transform.localPosition = Vector3.down * SlipHeight;
        body.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = body.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = slipStone != null ? slipStone : buttonStone;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (art != null)
        {
            // The family sticker rides on the slip's face, so slips in front hide it like any card.
            var icon = GameObject.CreatePrimitive(PrimitiveType.Quad);
            icon.name = "Sticker";
            Destroy(icon.GetComponent<Collider>());
            icon.transform.SetParent(slip, false);
            // Near the top of the slip, so it shows even while the slip rests low.
            float size = Mathf.Min(width * 0.55f, 0.34f);
            float aspect = art.width / (float)Mathf.Max(1, art.height);
            icon.transform.localPosition = new Vector3(0f, -size * 0.56f - 0.02f, SlipThickness * 0.5f + 0.004f);
            // A quad faces -z; the slab's front is +z.
            icon.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            icon.transform.localScale = aspect >= 1f ? new Vector3(size, size / aspect, 1f) : new Vector3(size * aspect, size, 1f);
            var material = new Material(Shader.Find("UI/Default")) { mainTexture = art };
            slipIcons.Add(material);
            var iconRenderer = icon.GetComponent<MeshRenderer>();
            iconRenderer.sharedMaterial = material;
            iconRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        return slip;
    }

    private void MakePhysical(RectTransform rect, SlabJournalButton.Action action)
    {
        var collider = rect.gameObject.AddComponent<BoxCollider>();
        collider.size = new Vector3(62, 46, 12);
        collider.center = new Vector3(0, 0, 5);
        rect.gameObject.AddComponent<SlabJournalButton>().Setup(this, action);
        var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.name = "Stone Button";
        block.transform.SetParent(rect, false);
        block.transform.localPosition = Vector3.forward * 7;
        block.transform.localScale = new Vector3(66, 49, 12);
        block.GetComponent<Collider>().enabled = false;
        block.GetComponent<Renderer>().sharedMaterial = buttonStone;
    }

    internal void BeginEditing(SlabJournalButton.Action initialTool, Camera camera) => spread.BeginEditing(initialTool, camera);
    internal void EndEditing() => spread.EndEditing();
    internal bool CancelSticker() => spread.CancelSticker();
    internal void Turn(int step) => spread.Turn(step);
    internal bool Save() => spread == null || spread.Save();

    private void OnDestroy()
    {
        if (buttonStone != null) Destroy(buttonStone);
        foreach (Mesh mesh in slipMeshes) if (mesh != null) Destroy(mesh);
        foreach (Material material in slipIcons) if (material != null) Destroy(material);
        if (ownStone && slipStone != null) Destroy(slipStone);
    }
}

internal sealed class SlabJournalButton : MonoBehaviour
{
    internal enum Action { Previous, Next, Type, Draw, Erase, None }
    internal SlabJournal Journal { get; private set; }
    internal Action Command { get; private set; }
    internal void Setup(SlabJournal journal, Action action) { Journal = journal; Command = action; }
}

internal sealed class SlabJournalClick : MonoBehaviour, IPointerClickHandler
{
    internal System.Action Click;
    public void OnPointerClick(PointerEventData data)
    {
        if (data.button == PointerEventData.InputButton.Left) Click?.Invoke();
    }
}

/// <summary>Engraved line symbols for the journal controls and check boxes.</summary>
internal static class SlabControlIcons
{
    internal static readonly (Vector2, Vector2, float)[] Check =
        { (new(-9, 0), new(-3, -7), 2.2f), (new(-3, -7), new(10, 9), 2.2f) };
    internal static readonly (Vector2, Vector2, float)[] Cross =
        { (new(-8, -8), new(8, 8), 2f), (new(-8, 8), new(8, -8), 2f) };
    internal static readonly (Vector2, Vector2, float)[] Box =
        { (new(-11, -11), new(11, -11), 1.2f), (new(11, -11), new(11, 11), 1.2f),
          (new(11, 11), new(-11, 11), 1.2f), (new(-11, 11), new(-11, -11), 1.2f) };

    internal static (Vector2, Vector2, float)[] For(SlabJournalButton.Action action) => action switch
    {
        SlabJournalButton.Action.Type => new (Vector2, Vector2, float)[]
            { (new(-9, 8), new(9, 8), 1.7f), (new(0, 8), new(0, -10), 1.7f) },
        SlabJournalButton.Action.Draw => new (Vector2, Vector2, float)[]
            { (new(-6, -6), new(8, 8), 2.8f), (new(-11, -11), new(-6, -6), 1.3f) },
        SlabJournalButton.Action.Erase => new (Vector2, Vector2, float)[]
            { (new(-9, -3), new(2, 8), 1.6f), (new(2, 8), new(9, 1), 1.6f),
              (new(9, 1), new(-2, -10), 1.6f), (new(-2, -10), new(-9, -3), 1.6f),
              (new(-5, 1), new(2, -6), 1.2f) },
        _ => Arrow(action == SlabJournalButton.Action.Previous ? -1f : 1f)
    };

    internal static Texture2D Draw((Vector2 start, Vector2 end, float radius)[] strokes)
    {
        const int size = 64;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            Vector2 point = new Vector2(x + 0.5f, y + 0.5f) * (30f / size) - Vector2.one * 15f;
            float coverage = 0f;
            foreach (var (start, end, radius) in strokes)
            {
                Vector2 line = end - start;
                float along = Mathf.Clamp01(Vector2.Dot(point - start, line) / line.sqrMagnitude);
                float distance = (point - (start + along * line)).magnitude;
                coverage = Mathf.Max(coverage, Mathf.Clamp01((radius - distance) * 2f + 0.5f));
            }
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(coverage * 255));
        }
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Journal symbol", wrapMode = TextureWrapMode.Clamp };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    private static (Vector2, Vector2, float)[] Arrow(float dir) =>
        new (Vector2, Vector2, float)[]
        {
            (new(-10 * dir, 0), new(10 * dir, 0), 1.7f),
            (new(3 * dir, 7), new(10 * dir, 0), 1.7f),
            (new(10 * dir, 0), new(3 * dir, -7), 1.7f)
        };
}
