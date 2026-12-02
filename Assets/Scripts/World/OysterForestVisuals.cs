using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Scaled instances can share an authored mesh while requiring different layer counts.
/// Resolves those crowns at runtime without changing scene files or ecological anchors.
/// </summary>
public sealed class OysterForestVisuals : MonoBehaviour
{
    readonly List<Mesh> generatedMeshes = new List<Mesh>();
    public int ClearanceFailures { get; private set; }
    public int ClearanceConflicts { get; private set; }
    public int ReducedCrowns { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= Loaded;
        SceneManager.sceneLoaded += Loaded;
        Prepare(SceneManager.GetActiveScene());
    }

    static void Loaded(Scene scene, LoadSceneMode mode) => Prepare(scene);

    /// <summary>Keep short and full-height extremes, concentrating 75% of trees in the middle band.</summary>
    public static Dictionary<CapsuleCollider, float> TargetHeights(CapsuleCollider[] trees)
    {
        var ordered = trees.OrderBy(t => t.height * Mathf.Abs(t.transform.lossyScale.y)).ToArray();
        var result = new Dictionary<CapsuleCollider, float>();
        if (ordered.Length == 0) return result;
        float maximum = ordered[ordered.Length - 1].height * Mathf.Abs(ordered[ordered.Length - 1].transform.lossyScale.y);
        for (int i = 0; i < ordered.Length; i++)
        {
            float rank = ordered.Length == 1 ? 1 : i / (float)(ordered.Length - 1);
            float fraction = rank < .15f ? Mathf.Lerp(.2f, .4f, rank / .15f) :
                rank < .90f ? Mathf.Lerp(.4f, .72f, (rank - .15f) / .75f) :
                Mathf.Lerp(.72f, 1, (rank - .90f) / .10f);
            result.Add(ordered[i], maximum * fraction);
        }
        return result;
    }

    static void Prepare(Scene scene)
    {
        if (scene.name != "Scene_World") return;
        foreach (var root in scene.GetRootGameObjects())
            foreach (var candidate in root.GetComponentsInChildren<Transform>(true))
            {
                if (!candidate.name.StartsWith("02 Placeholder forest", System.StringComparison.Ordinal)) continue;
                if (candidate.GetComponent<OysterForestVisuals>() != null) return;
                var owner = candidate.gameObject.AddComponent<OysterForestVisuals>();
                owner.Resolve(candidate);
                return;
            }
    }

    sealed class Plan
    {
        public CapsuleCollider tree;
        public LODGroup group;
        public Vector3 foot, localFoot;
        public float height, localHeight, stemRadius, width = 1, bearing;
        public int variant, layers;
        public CapBounds[] caps;
    }

    struct CapBounds
    {
        public Vector3 centre;
        public float radius, bottom, top;
    }

    static CapBounds[] Bounds(Plan p, float width, float bearing)
    {
        float phase = p.variant * 2.399963f + bearing;
        float radius = p.localHeight * OysterForestGeometry.RadiusRatio * width;
        float stemHeight = p.localHeight - radius * OysterForestGeometry.DomeHeight;
        float scale = Mathf.Max(Mathf.Abs(p.tree.transform.lossyScale.x), Mathf.Abs(p.tree.transform.lossyScale.z));
        var result = new CapBounds[p.layers];
        for (int i = 0; i < p.layers; i++)
        {
            float t = p.layers == 1 ? 1 : Mathf.Lerp(.34f, 1, i / (float)(p.layers - 1));
            float r = radius * OysterForestGeometry.LayerScale(i, p.layers);
            float bend = Mathf.Sin(t * Mathf.PI * .75f) * stemHeight * .018f;
            var attachment = p.localFoot + new Vector3(Mathf.Cos(phase) * bend, stemHeight * t, Mathf.Sin(phase) * bend);
            float angle = phase + i * (123 + p.variant % 5 * 6) * Mathf.Deg2Rad;
            var facing = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            var worldAttachment = p.tree.transform.TransformPoint(attachment);
            result[i] = new CapBounds {
                centre = p.tree.transform.TransformPoint(attachment + facing * (.85f * r)),
                radius = r * scale * 1.075f,
                bottom = worldAttachment.y - (r * .15f + p.stemRadius) * scale,
                top = worldAttachment.y + r * scale * (OysterForestGeometry.DomeHeight + .02f)
            };
        }
        return result;
    }

    static bool Fits(Plan p, CapBounds[] caps, Plan[] neighbours)
    {
        foreach (var cap in caps)
            foreach (var other in neighbours)
            {
                if (cap.top >= other.foot.y && cap.bottom <= other.foot.y + other.height)
                {
                    float trunk = other.stemRadius * Mathf.Abs(other.tree.transform.lossyScale.x) * 1.6f + other.height * .02f;
                    var delta = new Vector2(cap.centre.x - other.foot.x, cap.centre.z - other.foot.z);
                    if (delta.magnitude < cap.radius + trunk + .08f) return false;
                }
                if (other.caps == null) continue;
                foreach (var occupied in other.caps)
                {
                    if (cap.top + .08f < occupied.bottom || occupied.top + .08f < cap.bottom) continue;
                    var delta = new Vector2(cap.centre.x - occupied.centre.x, cap.centre.z - occupied.centre.z);
                    if (delta.magnitude < cap.radius + occupied.radius + .08f) return false;
                }
            }
        return true;
    }

    void Resolve(Transform forest)
    {
        var trees = forest.GetComponentsInChildren<CapsuleCollider>(true).Where(t => t.GetComponentInParent<LODGroup>(true) != null).ToArray();
        var heights = TargetHeights(trees);
        var plans = trees.Select((tree, index) => {
            var localFoot = tree.center - Vector3.up * tree.height * .5f;
            float localHeight = heights[tree] / Mathf.Abs(tree.transform.lossyScale.y);
            return new Plan { tree = tree, group = tree.GetComponentInParent<LODGroup>(true),
                localFoot = localFoot, foot = tree.transform.TransformPoint(localFoot), height = heights[tree],
                localHeight = localHeight, stemRadius = Mathf.Min(tree.radius, localHeight * .035f),
                variant = index % 11, layers = OysterForestGeometry.Layers(heights[tree]) };
        }).ToArray();
        // Reserve the largest crowns first. Rotate then reduce a crown only when its volume is obstructed.
        foreach (var p in plans.OrderByDescending(p => p.height))
        {
            var neighbours = plans.Where(o => o != p && new Vector2(o.foot.x - p.foot.x, o.foot.z - p.foot.z).sqrMagnitude < 16 * 16).ToArray();
            bool found = false;
            for (int size = 0; size <= 21 && !found; size++)
                for (int turn = 0; turn < 24; turn++)
                {
                    float width = 1 - size * .045f;
                    float bearing = turn * Mathf.PI * 2 / 24;
                    var caps = Bounds(p, width, bearing);
                    if (!Fits(p, caps, neighbours)) continue;
                    p.width = width; p.bearing = bearing; p.caps = caps; found = true;
                    break;
                }
            if (!found) { ClearanceFailures++; p.width = .04f; p.caps = Bounds(p, p.width, 0); }
            if (p.width < .999f) ReducedCrowns++;
        }
        foreach (var p in plans)
        {
            var neighbours = plans.Where(o => o != p && new Vector2(o.foot.x - p.foot.x, o.foot.z - p.foot.z).sqrMagnitude < 16 * 16).ToArray();
            if (!Fits(p, p.caps, neighbours)) ClearanceConflicts++;
        }
        foreach (var p in plans)
        {
            foreach (var filter in p.group.GetComponentsInChildren<MeshFilter>(true))
            {
                bool crown = filter.name == "Crown membranes" || filter.name == "Crown membranes distant";
                bool stalk = filter.name == "Tensioned silk strands" || filter.name == "Tensioned silk strands distant";
                if (!crown && !stalk) continue;
                var mesh = OysterForestGeometry.Build(p.localFoot, p.localHeight, p.stemRadius, p.variant,
                    filter.name.EndsWith("distant", System.StringComparison.Ordinal), crown, p.layers, p.width, p.bearing);
                var matrix = filter.transform.worldToLocalMatrix * p.tree.transform.localToWorldMatrix;
                var vertices = mesh.vertices;
                for (int i = 0; i < vertices.Length; i++) vertices[i] = matrix.MultiplyPoint3x4(vertices[i]);
                mesh.vertices = vertices; mesh.RecalculateNormals(); mesh.RecalculateBounds();
                generatedMeshes.Add(mesh); filter.sharedMesh = mesh;
                foreach (var outline in filter.GetComponentsInChildren<MeshFilter>(true))
                    if (outline != filter && outline.name.StartsWith("Tree brown outline", System.StringComparison.Ordinal)) outline.sharedMesh = mesh;
            }
            p.tree.height = p.localHeight;
            p.tree.center = p.localFoot + Vector3.up * p.localHeight * .5f;
            p.tree.radius = p.stemRadius;
            p.group.RecalculateBounds();
        }
    }

    void OnDestroy()
    {
        foreach (var mesh in generatedMeshes) if (mesh != null) Destroy(mesh);
        generatedMeshes.Clear();
    }
}
