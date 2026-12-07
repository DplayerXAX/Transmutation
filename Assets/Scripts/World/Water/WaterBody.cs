using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A body of water you can place in any scene (World/Water). Pick a shape:
///   Blob   - a floating block of water made of soft spheres (lobes), with its own gravity; drawn by ray marching
///            (a GravityWell is built from it). The player swims inside; leaving through its "down" side throws the
///            player to Next (or onto Landing).
///   Lake   - fills a hollow up to a water level (this object's height): a flat rippled surface over a volume of
///            Lake Depth metres. Rock above the level simply hides it, so the disc may be bigger than the hollow.
///   Column - a flowing tube through the points (local to this object).
///   Fall   - the same as a column, usually thicker; flow up or down with the sign of Flow Speed.
/// Forces: the water's own gravity (down, a direction, or towards the centre), buoyancy and drag, a flow, a time
/// direction (-1 makes creatures younger, +1 ages them) and heat (warm water does not cool fire).
/// Look: Clarity, Tint Colour, Tint Depth, Caustic Strength (same meaning as on the water shaders).
/// Edit lobes and points with the handles in the Scene view (select the object). Everything runs through the
/// WaterSystem, which is made by itself. Runtime blobs of the crack region carry one too (Wrap), only to show and
/// tune their forces and look; they are not rebuilt.
/// </summary>
public sealed class WaterBody : MonoBehaviour
{
    public enum Shape { Blob, Lake, Column, Fall }
    public enum GravityMode { Down, Direction, TowardCentre, None }

    [Header("Shape")]
    public Shape shape = Shape.Blob;
    [Tooltip("Blob: soft spheres, (x, y, z) offset from this object, w = radius (metres).")]
    public List<Vector4> lobes = new List<Vector4> { new Vector4(0f, 0f, 0f, 3f), new Vector4(2f, 0.6f, 0.5f, 2f) };
    [Tooltip("Lake: radius of the water surface (metres). The water level is this object's height.")]
    public float lakeRadius = 12f;
    [Tooltip("Lake: how deep the water goes below the level (metres).")]
    public float lakeDepth = 5f;
    [Tooltip("Column / Fall: points of the line, local to this object.")]
    public List<Vector3> points = new List<Vector3> { Vector3.zero, new Vector3(0f, -4f, 3f), new Vector3(0f, -9f, 5f) };
    [Tooltip("Column / Fall: usual half-width (metres).")]
    public float columnRadius = 0.4f;

    [Header("Forces")]
    public GravityMode gravityMode = GravityMode.Down;
    [Tooltip("Gravity direction for Direction mode (world).")]
    public Vector3 gravityDirection = Vector3.down;
    public float gravity = 9.81f;
    [Tooltip("Share of the gravity cancelled for bodies inside (1 = weightless, above 1 floats up).")]
    [Range(0f, 1.2f)] public float buoyancy = 0.78f;
    public float drag = 1.4f;
    [Tooltip("Column / Fall: speed along the points (m/s); negative flows from the last point to the first.")]
    public float flowSpeed = 4.5f;
    [Tooltip("Blob / Lake: a steady current (m/s, world).")]
    public Vector3 flow = Vector3.zero;
    [Tooltip("-1 makes creatures younger (time water), +1 ages them, 0 neither.")]
    [Range(-1f, 1f)] public float timeDirection = 0f;
    [Tooltip("Share of a creature's lifespan given or taken per second at full time direction.")]
    public float timeRate = 0.05f;
    [Tooltip("0 = cool (puts out fire bubbles); above 0 = warm.")]
    public float heat = 0f;
    [Tooltip("Blob: leaving through its down side throws the player into this body.")]
    public WaterBody next;
    [Tooltip("Blob: where the player is thrown when there is no Next.")]
    public Transform landing;
    [Tooltip("Rising Fall: the player is carried only as far as the point of the line nearest to this place, then tossed onto it (FallLift). Bubbles and creatures go on to the end. None = carried to the end.")]
    public Transform setDown;

    [Header("Look")]
    [Range(0f, 1f)] public float clarity = 0.8f;
    public Color tintColor = new Color(0.62f, 0.95f, 0.86f);
    [Tooltip("Metres of water for the tint to build up.")]
    public float tintDepth = 14f;
    [HideInInspector] public float causticStrength = 1.2f;

    public GravityWell Well { get; private set; }
    public WaterStream Stream { get; private set; }
    public WaterLake Lake { get; private set; }
    public bool Wrapped { get; private set; }
    private bool built, linked;

    /// <summary>Gravity at a point (m/s² direction, unit).</summary>
    public Vector3 GravityAt(Vector3 p)
    {
        switch (gravityMode)
        {
            case GravityMode.Direction: return gravityDirection.sqrMagnitude > 1e-6f ? gravityDirection.normalized * gravity : Vector3.down * gravity;
            case GravityMode.TowardCentre:
                Vector3 d = transform.position - p;
                return d.sqrMagnitude > 1e-4f ? d.normalized * gravity : Vector3.zero;
            case GravityMode.None: return Vector3.zero;
            default: return Vector3.down * gravity;
        }
    }

    /// <summary>Describes a blob made in code (the crack region) so it can be seen and tuned; nothing is rebuilt.</summary>
    public static WaterBody Wrap(GravityWell well)
    {
        if (well == null) return null;
        WaterBody b = well.GetComponent<WaterBody>();
        if (b == null) b = well.gameObject.AddComponent<WaterBody>();
        b.Wrapped = true;
        b.built = true;
        b.linked = true;
        b.shape = Shape.Blob;
        b.lobes = new List<Vector4>(well.GetLobes());
        b.gravityMode = GravityMode.Direction;
        b.gravityDirection = well.Down;
        b.gravity = well.gravity;
        b.buoyancy = well.buoyancy;
        b.drag = well.drag;
        b.Well = well;
        well.Body = b;
        return b;
    }

    private void Start()
    {
        if (!built) Build();
    }

    private void Update()
    {
        // Next is linked once every body has been built.
        if (!linked && Well != null && (next == null || next.Well != null || next.shape != Shape.Blob))
        {
            linked = true;
            if (next != null && next.Well != null) Well.Next = next.Well;
            else if (landing != null) Well.Landing = landing.position;
        }
        if (Stream != null) Stream.Spray(WaterSystem.Drops, Time.time);
    }

    /// <summary>Builds the runtime water for this body (done at Start).</summary>
    public void Build()
    {
        if (built) return;
        built = true;
        switch (shape)
        {
            case Shape.Blob:
            {
                var world = new Vector4[lobes.Count];
                float scale = transform.lossyScale.x;
                for (int i = 0; i < lobes.Count; i++)
                {
                    Vector3 o = transform.rotation * (Vector3)lobes[i] * scale;
                    world[i] = new Vector4(o.x, o.y, o.z, lobes[i].w * scale);
                }
                Vector3 down = gravityMode == GravityMode.Direction ? gravityDirection : Vector3.down;
                Well = GravityWell.Create(transform, name + " (water)", transform.position, down, world);
                Well.Body = this;
                Well.TowardCentre = gravityMode == GravityMode.TowardCentre;
                Apply();
                break;
            }
            case Shape.Lake:
                Lake = WaterLake.Create(transform, this);
                break;
            case Shape.Column:
            case Shape.Fall:
            {
                var world = new Vector3[points.Count];
                for (int i = 0; i < points.Count; i++) world[i] = transform.TransformPoint(points[i]);
                Stream = WaterStream.CreatePath(transform, name + " (water)", world, columnRadius, flowSpeed, this);
                break;
            }
        }
    }

    // Forces and look go to the built water (also while tuning in Play).
    private void Apply()
    {
        if (Well != null)
        {
            Well.gravity = gravityMode == GravityMode.None ? 0f : gravity;
            Well.buoyancy = buoyancy;
            Well.drag = drag;
            if (gravityMode == GravityMode.Direction && gravityDirection.sqrMagnitude > 1e-6f) Well.Down = gravityDirection.normalized;
            Well.TowardCentre = gravityMode == GravityMode.TowardCentre;
            if (!Wrapped)
            {
                Well.CustomLook = true;
                Well.Clarity = clarity; Well.TintColor = tintColor; Well.TintDepth = tintDepth;
            }
        }
        if (Lake != null) Lake.ApplyLook();
    }

    private void OnValidate()
    {
        if (Application.isPlaying && built) Apply();
    }

    // ---------------- Gizmos (the handles are in Editor/WaterBodyEditor) ----------------

    private void OnDrawGizmos()
    {
        if (Wrapped) return;
        Gizmos.color = new Color(0.4f, 0.95f, 0.85f, 0.6f);
        switch (shape)
        {
            case Shape.Blob:
                float scale = transform.lossyScale.x;
                foreach (Vector4 l in lobes) Gizmos.DrawWireSphere(transform.position + transform.rotation * (Vector3)l * scale, l.w * scale);
                break;
            case Shape.Lake:
                DrawCircle(transform.position, lakeRadius);
                DrawCircle(transform.position + Vector3.down * lakeDepth, lakeRadius * 0.8f);
                break;
            default:
                for (int i = 0; i + 1 < points.Count; i++)
                    Gizmos.DrawLine(transform.TransformPoint(points[i]), transform.TransformPoint(points[i + 1]));
                foreach (Vector3 p in points) Gizmos.DrawWireSphere(transform.TransformPoint(p), columnRadius);
                break;
        }
    }

    private static void DrawCircle(Vector3 c, float r)
    {
        const int N = 40;
        for (int i = 0; i < N; i++)
        {
            float a = i / (float)N * Mathf.PI * 2f, b = (i + 1) / (float)N * Mathf.PI * 2f;
            Gizmos.DrawLine(c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r, c + new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)) * r);
        }
    }
}
