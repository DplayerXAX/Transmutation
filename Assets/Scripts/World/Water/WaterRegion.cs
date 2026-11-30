using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A cluster of water in any scene (World/Water): inside a box (this object's position and Size) it scatters blobs of
/// very different sizes (a few big lake-like ones, mid ones, swarms of small satellites) in loose irregular groups,
/// kept off rock and off each other, and joins some of them with flowing columns. Each small blob's gravity points at
/// a bigger neighbour, so its drips and the player fall into it; columns run from small to big.
/// The generalised form of the crack region in WaterTerrain.
/// At Start it builds child WaterBodies if it has none. "Bake to child WaterBodies" (Inspector button) does the same
/// in the editor, so they are saved in the scene and can be edited one by one with the WaterBody handles.
/// Rock is only avoided where colliders exist when it runs (procedural terrain exists only in Play).
/// </summary>
public sealed class WaterRegion : MonoBehaviour
{
    [Tooltip("Size of the box the water is scattered in (metres), centred on this object.")]
    public Vector3 size = new Vector3(60f, 30f, 60f);
    [Tooltip("Number of blobs (big, mid and small together).")]
    [Range(1, 60)] public int blobs = 18;
    [Tooltip("How many of them are big (lake-like).")]
    [Range(0, 8)] public int bigOnes = 2;
    [Tooltip("Radius range of the big ones and of the small ones (metres).")]
    public Vector2 bigRadius = new Vector2(6f, 9f), smallRadius = new Vector2(0.6f, 2.8f);
    [Tooltip("Share of small blobs joined to a bigger neighbour by a flowing column.")]
    [Range(0f, 1f)] public float columns = 0.35f;
    public int seed = 1234;
    [Tooltip("Layers counted as rock to stay off.")]
    public LayerMask rock = ~0;
    [Tooltip("Look of every blob made.")]
    [Range(0f, 1f)] public float clarity = 0.8f;
    public Color tintColor = new Color(0.62f, 0.95f, 0.86f);

    private void Start()
    {
        if (GetComponentInChildren<WaterBody>() == null) Generate();
    }

    /// <summary>Removes the child WaterBodies made before (in the editor the Inspector button does this with undo).</summary>
    public void Clear()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            GameObject child = transform.GetChild(i).gameObject;
            if (child.GetComponent<WaterBody>() == null) continue;
            if (Application.isPlaying) Destroy(child); else DestroyImmediate(child);
        }
    }

    private struct Placed { public WaterBody body; public Vector3 centre; public float reach; }

    /// <summary>Makes the child WaterBodies (blobs and columns). Returns the new objects.</summary>
    public List<GameObject> Generate()
    {
        var made = new List<GameObject>();
        Random.State saved = Random.state;
        Random.InitState(seed);
        var placed = new List<Placed>();
        Vector3 half = size * 0.5f;
        // Big ones first, then the rest from mid to small; small ones gather near bigger ones (loose groups).
        for (int i = 0; i < blobs; i++)
        {
            bool big = i < bigOnes;
            float k = big ? 0f : Mathf.Pow(Random.value, 0.6f);
            float r = big ? Random.Range(bigRadius.x, bigRadius.y) : Mathf.Lerp(smallRadius.y, smallRadius.x, k);
            for (int tries = 0; tries < 40; tries++)
            {
                Vector3 c;
                if (!big && placed.Count > 0 && Random.value < 0.75f)
                {
                    Placed host = placed[Random.Range(0, placed.Count)];
                    Vector3 dir = Random.onUnitSphere;
                    dir.y = dir.y * 0.7f + 0.2f;
                    c = host.centre + dir.normalized * (host.reach + r * 2f + Random.Range(1f, 7f));
                }
                else c = transform.position + Vector3.Scale(new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), Random.Range(-1f, 1f)), half);
                Vector3 local = c - transform.position;
                if (Mathf.Abs(local.x) > half.x || Mathf.Abs(local.y) > half.y || Mathf.Abs(local.z) > half.z) continue;
                float reach = r * 1.6f + 1.6f;
                if (Physics.CheckSphere(c, reach, rock, QueryTriggerInteraction.Ignore)) continue;
                bool clear = true;
                foreach (Placed p in placed)
                    if (Vector3.Distance(p.centre, c) < p.reach + reach + 1f) { clear = false; break; }
                if (!clear) continue;
                WaterBody b = MakeBlob(placed.Count, c, r, big);
                made.Add(b.gameObject);
                placed.Add(new Placed { body = b, centre = c, reach = reach });
                break;
            }
        }
        // Small ones drain into the nearest bigger one; some are joined to it by a column.
        foreach (Placed p in placed)
        {
            Placed host = default;
            float best = float.MaxValue;
            foreach (Placed q in placed)
            {
                if (q.reach <= p.reach) continue;
                float d = Vector3.Distance(p.centre, q.centre);
                if (d < best) { best = d; host = q; }
            }
            if (host.body == null) continue;
            p.body.gravityMode = WaterBody.GravityMode.Direction;
            p.body.gravityDirection = (host.centre - p.centre).normalized;
            p.body.next = host.body;
            if (Random.value < columns) made.Add(MakeColumn(p, host).gameObject);
        }
        Random.state = saved;
        return made;
    }

    private WaterBody MakeBlob(int index, Vector3 centre, float r, bool big)
    {
        var go = new GameObject((big ? "Big Blob " : "Blob ") + (index + 1));
        go.transform.SetParent(transform, false);
        go.transform.position = centre;
        WaterBody b = go.AddComponent<WaterBody>();
        b.shape = WaterBody.Shape.Blob;
        b.lobes = new List<Vector4> { new Vector4(0f, 0f, 0f, r) };
        int lumps = big ? Random.Range(5, 9) : Random.Range(0, 4);
        for (int i = 0; i < lumps; i++)
        {
            Vector3 dir = Random.onUnitSphere;
            dir.y *= big ? 0.6f : 1f;
            Vector3 off = dir.normalized * r * Random.Range(0.5f, 0.95f);
            b.lobes.Add(new Vector4(off.x, off.y, off.z, r * Random.Range(0.38f, 0.72f)));
        }
        b.clarity = clarity;
        b.tintColor = tintColor;
        if (big) b.drag = 1.2f;
        return b;
    }

    private WaterBody MakeColumn(Placed from, Placed to)
    {
        var go = new GameObject(from.body.name + " -> " + to.body.name);
        go.transform.SetParent(transform, false);
        Vector3 dir = (to.centre - from.centre).normalized;
        Vector3 start = from.centre + dir * from.reach * 0.45f, end = to.centre - dir * to.reach * 0.45f;
        go.transform.position = start;
        WaterBody b = go.AddComponent<WaterBody>();
        b.shape = WaterBody.Shape.Column;
        // Bows along the small blob's gravity a little, like water pouring over.
        Vector3 bend = (start + end) * 0.5f + Vector3.down * Vector3.Distance(start, end) * 0.15f;
        b.points = new List<Vector3> { Vector3.zero, go.transform.InverseTransformPoint(bend), go.transform.InverseTransformPoint(end) };
        b.columnRadius = Mathf.Clamp(from.reach * 0.08f, 0.2f, 0.45f);
        b.flowSpeed = 4.5f;
        b.gravityMode = WaterBody.GravityMode.None;
        b.clarity = Mathf.Min(clarity, 0.75f);
        b.tintColor = tintColor;
        b.tintDepth = 4f;
        return b;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.4f, 0.95f, 0.85f, 0.5f);
        Gizmos.DrawWireCube(transform.position, size);
    }
}
