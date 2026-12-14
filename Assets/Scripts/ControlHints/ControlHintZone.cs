using System;
using UnityEngine;

/// <summary>
/// Teaches controls with signs written by droplet creatures (the same creatures as region titles), standing
/// in the world rather than on the screen. While the player is inside this zone's box, each hint's sign is
/// written at its own spot; when the player leaves, the signs scatter. A trigger-once sign (the default) is not
/// written again on return; others are. A Keep Written sign, once written, stays standing after the player leaves.
/// A zone can clear all its signs permanently when the player lands in its destination box.
/// A hint with a dismiss action stops showing for good once the player has done that action (at any time
/// this session, inside the zone or not). A hint with a Change To glyph shifts into it once its own glyph has formed
/// and held (and back again in turn if Change Back After is set): one sign that changes rather than two side by side.
/// </summary>
public sealed class ControlHintZone : MonoBehaviour
{
    public enum Dismiss { None, PickUpOrThrow, Interact }

    [Serializable]
    public sealed class Hint
    {
        [Tooltip("ControlGlyphSource key, e.g. 'wasd', 'plus key:SHIFT', 'bar:SPACE', 'mouse:right|PICK UP / THROW'.")]
        public string glyph = "wasd";
        [Tooltip("Centre of the sign, in this zone's space.")]
        public Vector3 localPosition;
        [Tooltip("The way a reader looks while reading the sign, in degrees round this zone's up axis.")]
        public float readerYaw;
        [Tooltip("Height of one letter in metres (keys are about 1.7 letters tall).")]
        [Min(0.05f)] public float letterHeight = 0.3f;
        public Dismiss dismissOn = Dismiss.None;
        [Tooltip("Write this sign only the first time the player enters; after they leave it never comes back (this session).")]
        public bool triggerOnce = true;
        [Tooltip("Once written, the sign stays: leaving the zone does not scatter it (a tutorial sign that should be " +
                 "there to look back at). It is only taken down while the player is farther than the zone's Keep Radius, " +
                 "and written again when they come back. Overrides Trigger Once after the first writing.")]
        public bool keepWritten;
        [Tooltip("Optional second glyph: once the sign has formed and held for Change After seconds, its droplets shift " +
                 "into this one (DropletChoir.Show). Empty = the sign keeps its glyph.")]
        public string changeTo = "";
        [Tooltip("Seconds the first glyph holds, once formed, before the sign changes into Change To.")]
        [Min(0f)] public float changeAfter = 1f;
        [Tooltip("Seconds Change To holds before the sign changes back, and so on in turn. 0 = it stays as Change To.")]
        [Min(0f)] public float changeBackAfter;
    }

    [Tooltip("The zone: a box this size, centred on this object, in its space.")]
    [SerializeField] private Vector3 size = new Vector3(20f, 12f, 20f);
    [Tooltip("Seconds inside before the signs are written, so passing a corner does not set them off.")]
    [Min(0f)] [SerializeField] private float settleTime = 0.5f;
    [SerializeField] private Hint[] hints = new Hint[0];
    [Tooltip("Keep Written signs are taken down while the player is farther than this from them (m), to save the droplets' cost.")]
    [Min(5f)] [SerializeField] private float keepRadius = 70f;
    [Tooltip("Optional box in zone space. Landing here permanently clears this zone's signs. A zero size disables it.")]
    [SerializeField] private Bounds clearOnLanding;
    [Tooltip("Droplet material; Resources/GlyphCreatures/MAT_GlyphGold when empty.")]
    [SerializeField] private Material material;

    private const string MaterialResource = "GlyphCreatures/MAT_GlyphGold";
    private ControlGlyphSource glyphs;
    private DropletChoir[] signs = new DropletChoir[0];
    private bool[] written = new bool[0];
    private float[] heldFor = new float[0];
    private SmoothFirstPersonController player;
    private PlayerCreatureCarrier carrier;
    private float insideTime;
    private bool clearedOnLanding;

    /// <summary>What the player has done this session, for hints that go away once learned.</summary>
    public static bool HasPickedUp { get; private set; }
    public static bool HasInteracted { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetProgress()
    {
        HasPickedUp = false;
        HasInteracted = false;
        PlayerCreatureInteractor.Interacted -= OnInteracted;
        PlayerCreatureInteractor.Interacted += OnInteracted;
    }

    private static void OnInteracted() => HasInteracted = true;

    /// <summary>Sets the zone box and its hints (scene setup tools).</summary>
    public void Configure(Vector3 zoneSize, Hint[] zoneHints)
    {
        size = zoneSize;
        hints = zoneHints ?? new Hint[0];
        signs = new DropletChoir[hints.Length];
        written = new bool[hints.Length];
        heldFor = new float[hints.Length];
    }

    /// <summary>Writes immediately on entry and clears permanently when the player lands in the destination box.</summary>
    public void ConfigureDestination(Bounds localDestination, float visibleRadius)
    {
        clearOnLanding = localDestination;
        keepRadius = visibleRadius;
        settleTime = 0f;
    }

    public bool Contains(Vector3 worldPoint)
    {
        Vector3 local = transform.InverseTransformPoint(worldPoint);
        Vector3 half = size * 0.5f;
        return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
    }

    public bool IsDone(Hint hint) => hint.dismissOn switch
    {
        Dismiss.PickUpOrThrow => HasPickedUp,
        Dismiss.Interact => HasInteracted,
        _ => false,
    };

    private void Awake()
    {
        glyphs = GetComponent<ControlGlyphSource>();
        if (glyphs == null) glyphs = gameObject.AddComponent<ControlGlyphSource>();
        if (material == null) material = Resources.Load<Material>(MaterialResource);
        signs = new DropletChoir[hints.Length];
        written = new bool[hints.Length];
        heldFor = new float[hints.Length];
    }

    private void Update()
    {
        if (clearedOnLanding) return;
        if (player == null)
        {
            player = FindFirstObjectByType<SmoothFirstPersonController>();
            if (player == null) return;
            carrier = player.GetComponentInChildren<PlayerCreatureCarrier>();
            if (carrier == null) carrier = FindFirstObjectByType<PlayerCreatureCarrier>();
        }
        if (carrier != null && carrier.CarriedCreature != null) HasPickedUp = true;

        Vector3 playerPosition = player.transform.position;
        bool inside = Contains(playerPosition);
        insideTime = inside ? insideTime + Time.deltaTime : 0f;
        for (int i = 0; i < hints.Length; i++)
        {
            // A kept sign, once written, stays while the player is anywhere near it (written again on return).
            if (carrier && carrier.PickupBlocked && (hints[i].glyph.StartsWith("inventory") ||
                hints[i].glyph.StartsWith("mouse:right") || hints[i].glyph == "mouse:left|USE"))
            {
                if (signs[i] != null) { signs[i].Release(); signs[i] = null; written[i] = false; }
                continue;
            }
            if (hints[i].keepWritten && written[i])
            {
                bool near = (transform.TransformPoint(hints[i].localPosition) - playerPosition).sqrMagnitude <= keepRadius * keepRadius;
                bool keep = near && !IsDone(hints[i]);
                if (keep && signs[i] == null) signs[i] = Write(hints[i]);
                else if (!keep && signs[i] != null) { signs[i].Release(); signs[i] = null; }
                continue;
            }
            // A trigger-once sign that has been written and then left never comes back.
            bool spent = hints[i].triggerOnce && written[i] && signs[i] == null;
            bool want = inside && insideTime >= settleTime && !IsDone(hints[i]) && !spent;
            if (want && signs[i] == null) { signs[i] = Write(hints[i]); written[i] = true; }
            else if (!want && signs[i] != null) { signs[i].Release(); signs[i] = null; }
        }
        for (int i = 0; i < hints.Length; i++) StepChange(i);
    }

    private void LateUpdate()
    {
        // Grounded is refreshed by the movement controller in Update.
        if (clearedOnLanding || clearOnLanding.size == Vector3.zero || player == null || !player.Grounded ||
            !clearOnLanding.Contains(transform.InverseTransformPoint(player.transform.position))) return;

        clearedOnLanding = true;
        ReleaseSigns();
    }

    /// <summary>
    /// A sign with a Change To glyph: once its glyph has formed and held long enough, its droplets shift into the
    /// other one (the choir's own gather), and with Change Back After, back again in turn.
    /// </summary>
    private void StepChange(int i)
    {
        Hint hint = hints[i];
        DropletChoir sign = signs[i];
        if (sign == null || string.IsNullOrEmpty(hint.changeTo) || sign.CurrentPhase != DropletChoir.Phase.Hold)
        {
            heldFor[i] = 0f;
            return;
        }
        heldFor[i] += Time.deltaTime;
        bool showingFirst = sign.CurrentGlyph == hint.glyph;
        float wait = showingFirst ? hint.changeAfter : hint.changeBackAfter;
        if (!showingFirst && wait <= 0f) return; // stays as Change To
        if (heldFor[i] < wait) return;
        heldFor[i] = 0f;
        sign.Show(showingFirst ? hint.changeTo : hint.glyph);
    }

    private DropletChoir Write(Hint hint)
    {
        Vector3 centre = transform.TransformPoint(hint.localPosition);
        float yaw = transform.eulerAngles.y + hint.readerYaw;
        float gatherSpeed = gameObject.scene.name == RegionTitles.WorldSceneName ? 2f : 1f;
        return DropletChoir.SummonSign(centre, yaw, hint.glyph, glyphs, material, hint.letterHeight,
            alsoFits: hint.changeTo, gatherSpeed: gatherSpeed);
    }

    private void OnDisable()
    {
        ReleaseSigns();
        insideTime = 0f;
    }

    private void ReleaseSigns()
    {
        for (int i = 0; i < signs.Length; i++)
            if (signs[i] != null) { signs[i].Release(); signs[i] = null; }
    }

    // ---------------- Editor view: the zone and each sign exactly as it will be written ----------------

    public Vector3 Size { get => size; set => size = Vector3.Max(value, Vector3.one * 0.5f); }
    public float SettleTime => settleTime;
    public Hint[] Hints => hints;

    /// <summary>Where a hint's sign is centred and how its glyph plane is turned (forward = the way the reader looks).</summary>
    public void SignPose(Hint hint, out Vector3 centre, out Quaternion rotation)
    {
        centre = transform.TransformPoint(hint.localPosition);
        rotation = Quaternion.Euler(0f, transform.eulerAngles.y + hint.readerYaw, 0f);
    }

    private static readonly System.Collections.Generic.Dictionary<string, Vector2[][]> previewCache =
        new System.Collections.Generic.Dictionary<string, Vector2[][]>();

    /// <summary>The sign's strokes centred on the glyph's middle and scaled to metres, in the sign's own plane (x right, y up), as DropletChoir places them.</summary>
    public static Vector2[][] SignStrokes(Hint hint, out Vector2 halfExtent)
    {
        string key = hint.glyph ?? "";
        if (!previewCache.TryGetValue(key, out Vector2[][] unit))
        {
            var list = new System.Collections.Generic.List<Vector2[]>();
            if (!ControlGlyphSource.TryBuild(key, list) || list.Count == 0) DropletGlyphs.TryGetStrokes(key, list);
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = -min;
            foreach (Vector2[] s in list) foreach (Vector2 p in s) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
            Vector2 mid = (min + max) * 0.5f;
            unit = new Vector2[list.Count][];
            for (int i = 0; i < list.Count; i++)
            {
                unit[i] = new Vector2[list[i].Length];
                for (int j = 0; j < list[i].Length; j++) unit[i][j] = list[i][j] - mid;
            }
            previewCache[key] = unit;
        }
        float scale = hint.letterHeight / 6f;
        halfExtent = Vector2.zero;
        var scaled = new Vector2[unit.Length][];
        for (int i = 0; i < unit.Length; i++)
        {
            scaled[i] = new Vector2[unit[i].Length];
            for (int j = 0; j < unit[i].Length; j++)
            {
                scaled[i][j] = unit[i][j] * scale;
                halfExtent = Vector2.Max(halfExtent, new Vector2(Mathf.Abs(scaled[i][j].x), Mathf.Abs(scaled[i][j].y)));
            }
        }
        return scaled;
    }

    private void OnDrawGizmos()
    {
        bool selected = UnityEditorSelected();
        Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
        // The zone: the player entering it writes the signs, leaving it scatters them.
        Gizmos.color = new Color(1f, 0.82f, 0.3f, selected ? 0.9f : 0.45f);
        Gizmos.DrawWireCube(Vector3.zero, size);
        Gizmos.color = new Color(1f, 0.82f, 0.3f, selected ? 0.06f : 0.025f);
        Gizmos.DrawCube(Vector3.zero, size);
        if (clearOnLanding.size != Vector3.zero)
        {
            Gizmos.color = new Color(0.4f, 0.9f, 1f, selected ? 0.9f : 0.45f);
            Gizmos.DrawWireCube(clearOnLanding.center, clearOnLanding.size);
        }
        Gizmos.matrix = Matrix4x4.identity;
        if (hints == null) return;
        foreach (Hint hint in hints)
        {
            if (hint == null) continue;
            SignPose(hint, out Vector3 centre, out Quaternion rotation);
            Vector2[][] strokes = SignStrokes(hint, out Vector2 half);
            Vector3 right = rotation * Vector3.right, up = rotation * Vector3.up, forward = rotation * Vector3.forward;
            // The glyph itself, gold, exactly where the droplets will write it.
            Gizmos.color = new Color(1f, 0.8f, 0.25f, 1f);
            foreach (Vector2[] s in strokes)
            {
                if (s.Length == 1) { Gizmos.DrawSphere(centre + right * s[0].x + up * s[0].y, 0.02f); continue; }
                for (int j = 1; j < s.Length; j++)
                    Gizmos.DrawLine(centre + right * s[j - 1].x + up * s[j - 1].y, centre + right * s[j].x + up * s[j].y);
            }
            // A frame round it, the reading side brighter, and an arrow from where a reader stands.
            Vector3 a = centre + right * (half.x + 0.1f) + up * (half.y + 0.1f), b = centre - right * (half.x + 0.1f) + up * (half.y + 0.1f);
            Vector3 c = centre - right * (half.x + 0.1f) - up * (half.y + 0.1f), d = centre + right * (half.x + 0.1f) - up * (half.y + 0.1f);
            Gizmos.color = new Color(0.4f, 0.9f, 1f, 0.8f);
            Gizmos.DrawLine(a, b); Gizmos.DrawLine(b, c); Gizmos.DrawLine(c, d); Gizmos.DrawLine(d, a);
            Vector3 reader = centre - forward * 3f;
            Gizmos.DrawLine(reader, centre - forward * 0.15f);
            Gizmos.DrawLine(centre - forward * 0.15f, centre - forward * 0.45f + right * 0.15f);
            Gizmos.DrawLine(centre - forward * 0.15f, centre - forward * 0.45f - right * 0.15f);
            Gizmos.DrawWireSphere(reader, 0.12f);
        }
    }

    private bool UnityEditorSelected()
    {
#if UNITY_EDITOR
        return UnityEditor.Selection.Contains(gameObject);
#else
        return false;
#endif
    }
}
