using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Lily groves (2026-12-01, Daniel): the flower field's old WorldDecor pieces (ribbons, polyps, glow sacs, shards -
/// the "glitch" look) are switched off and replaced by themed vignettes of lily-family plants in the lilies' own
/// palette (purple -> violet -> ice, picked from the nearby LilyField tones) and materials (BubbleLily_*):
///   giants  - tall curved stalks with big two-tier cups, teal strap leaves at the foot
///   spears  - clusters of closed, pointed lily buds
///   bells   - arching stems with small hanging lily bells
///   pods    - thin stems holding bubble spheres (the lilies' bubbles) in little sepal cups
///   fans    - low arching blades round the feet (ground the groups)
/// Each vignette is one GameObject with one baked mesh (submesh per material, no colliders), placed in irregular clumps
/// with open space, only where lilies grow (ground height from the lily points), never overlapping each other or any
/// scene collider. Meshes in Assets/Generated/WorldMap/LilyGroves. Rerun replaces the group; flora-restore removes it
/// and switches the old decor back on.
/// </summary>
public static partial class StreamFloraPass
{
    private const string GroupName = "05e Lily groves — flower field vignettes";
    private const string OldGroup = "Flower field";
    private const string OldParent = "09 Region decor — WorldDecor prefabs";
    private const string MeshDir = "Assets/Generated/WorldMap/LilyGroves";
    private const string Combined = "World — combined map";
    private static readonly Vector2 MeadowCentre = new Vector2(-55f, 45f), MeadowRadii = new Vector2(95f, 85f);

    private static System.Random rng;
    private static float R(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
    private static int RI(int a, int b) => rng.Next(a, b + 1);

    // ---------------- Lily points (ground + tone) ----------------

    private static float[] lily;
    private static Dictionary<Vector2Int, List<int>> lilyGrid;
    private const float Cell = 4f;

    private static bool LoadLilies(List<string> log)
    {
        var data = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Generated/WorldMap/WorldLilies.bytes");
        if (data == null) { log.Add("no WorldLilies.bytes"); return false; }
        byte[] bytes = data.bytes;
        lily = new float[bytes.Length / 4];
        System.Buffer.BlockCopy(bytes, 0, lily, 0, lily.Length * 4);
        lilyGrid = new Dictionary<Vector2Int, List<int>>();
        for (int i = 0; i * 6 + 5 < lily.Length; i++)
        {
            var c = new Vector2Int(Mathf.FloorToInt(lily[i * 6] / Cell), Mathf.FloorToInt(lily[i * 6 + 2] / Cell));
            if (!lilyGrid.TryGetValue(c, out var l)) lilyGrid[c] = l = new List<int>();
            l.Add(i);
        }
        log.Add("lilies " + lily.Length / 6);
        return true;
    }

    private static IEnumerable<int> LiliesNear(float x, float z, float r)
    {
        int x0 = Mathf.FloorToInt((x - r) / Cell), x1 = Mathf.FloorToInt((x + r) / Cell);
        int z0 = Mathf.FloorToInt((z - r) / Cell), z1 = Mathf.FloorToInt((z + r) / Cell);
        for (int cx = x0; cx <= x1; cx++)
            for (int cz = z0; cz <= z1; cz++)
                if (lilyGrid.TryGetValue(new Vector2Int(cx, cz), out var l))
                    foreach (int i in l)
                    {
                        float dx = lily[i * 6] - x, dz = lily[i * 6 + 2] - z;
                        if (dx * dx + dz * dz <= r * r) yield return i;
                    }
    }

    /// <summary>Ground under (x, z) from the nearest lilies (they sit on the real field surface).</summary>
    private static bool LilyGround(float x, float z, out float y, out float slope)
    {
        y = 0f; slope = 0f;
        var near = LiliesNear(x, z, 3.5f).ToList();
        if (near.Count < 2) return false;
        float wsum = 0f, lo = float.MaxValue, hi = float.MinValue;
        foreach (int i in near)
        {
            float dx = lily[i * 6] - x, dz = lily[i * 6 + 2] - z;
            float w = 1f / (0.3f + dx * dx + dz * dz);
            y += lily[i * 6 + 1] * w; wsum += w;
            lo = Mathf.Min(lo, lily[i * 6 + 1]); hi = Mathf.Max(hi, lily[i * 6 + 1]);
        }
        y /= wsum;
        slope = (hi - lo) / 7f;
        return true;
    }

    private static int ToneAt(float x, float z)
    {
        var counts = new int[3];
        foreach (int i in LiliesNear(x, z, 14f)) counts[Mathf.Clamp(Mathf.RoundToInt(lily[i * 6 + 5]), 0, 2)]++;
        return counts[0] >= counts[1] && counts[0] >= counts[2] ? 0 : counts[1] >= counts[2] ? 1 : 2;
    }

    // ---------------- Materials ----------------

    // Submesh slots: 0 stem/leaves (teal), 1 petals tone A, 2 petals tone B, 3 inner (white), 4 bud (glow), 5 bubble.
    private static Material[] Materials(int toneA, int toneB)
    {
        const string P = "Assets/Generated/LeafMap/TimePass/";
        string[] tones = { "BubbleLily_Petal_Purple", "BubbleLily_Petal_Violet", "BubbleLily_Petal" };
        return new[]
        {
            AssetDatabase.LoadAssetAtPath<Material>(P + "BubbleLily_Stem.mat"),
            AssetDatabase.LoadAssetAtPath<Material>(P + tones[toneA] + ".mat"),
            AssetDatabase.LoadAssetAtPath<Material>(P + tones[toneB] + ".mat"),
            AssetDatabase.LoadAssetAtPath<Material>(P + "BubbleLily_Inner.mat"),
            AssetDatabase.LoadAssetAtPath<Material>(P + "BubbleLily_Bud.mat"),
            AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/HabitatBlock/HB_Bubble.mat"),
        };
    }

    // ---------------- Mesh builder (flat-shaded facets: the flora is "designed", like the lily) ----------------

    private sealed class Builder
    {
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<Vector3> n = new List<Vector3>();
        public readonly List<int>[] tris = Enumerable.Range(0, 6).Select(_ => new List<int>()).ToArray();

        public void Tri(int slot, Vector3 a, Vector3 b, Vector3 c, bool twoSided = false)
        {
            Vector3 nn = Vector3.Cross(b - a, c - a);
            if (nn.sqrMagnitude < 1e-12f) return;
            nn.Normalize();
            int k = v.Count;
            v.Add(a); v.Add(b); v.Add(c); n.Add(nn); n.Add(nn); n.Add(nn);
            tris[slot].Add(k); tris[slot].Add(k + 1); tris[slot].Add(k + 2);
            if (twoSided)
            {
                k = v.Count;
                v.Add(a); v.Add(c); v.Add(b); n.Add(-nn); n.Add(-nn); n.Add(-nn);
                tris[slot].Add(k); tris[slot].Add(k + 1); tris[slot].Add(k + 2);
            }
        }

        public void Quad(int slot, Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool twoSided = false)
        {
            Tri(slot, a, b, c, twoSided); Tri(slot, a, c, d, twoSided);
        }
    }

    private static Vector3 Perp(Vector3 axis)
    {
        Vector3 p = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.95f ? Vector3.up : Vector3.right);
        return p.normalized;
    }

    /// <summary>A faceted tube along a path, radius from r0 at the foot to r1 at the top.</summary>
    private static void Tube(Builder b, int slot, IList<Vector3> path, float r0, float r1, int sides = 6)
    {
        Vector3 prevN = Perp((path[1] - path[0]).normalized);
        Vector3[] prev = null;
        for (int i = 0; i < path.Count; i++)
        {
            Vector3 t = (path[Mathf.Min(path.Count - 1, i + 1)] - path[Mathf.Max(0, i - 1)]).normalized;
            Vector3 nn = Vector3.ProjectOnPlane(prevN, t).normalized;
            if (nn.sqrMagnitude < 1e-6f) nn = Perp(t);
            prevN = nn;
            Vector3 bb = Vector3.Cross(t, nn);
            float r = Mathf.Lerp(r0, r1, i / (float)(path.Count - 1));
            var ring = new Vector3[sides];
            for (int j = 0; j < sides; j++)
            {
                float a = j / (float)sides * Mathf.PI * 2f;
                ring[j] = path[i] + (nn * Mathf.Cos(a) + bb * Mathf.Sin(a)) * r;
            }
            if (prev != null)
                for (int j = 0; j < sides; j++)
                {
                    int k = (j + 1) % sides;
                    b.Quad(slot, prev[j], prev[k], ring[k], ring[j]);
                }
            prev = ring;
        }
    }

    /// <summary>A petal or blade: pointed, creased along its middle, bending away from "dir" towards "bend".</summary>
    private static void Petal(Builder b, int slot, Vector3 root, Vector3 dir, Vector3 bend, float length, float width, float curl, bool twoSided)
    {
        dir.Normalize();
        Vector3 side = Vector3.Cross(dir, bend).normalized;
        if (side.sqrMagnitude < 1e-6f) side = Perp(dir);
        Vector3 face = Vector3.Cross(side, dir).normalized;
        const int Seg = 5;
        Vector3[] L = new Vector3[Seg + 1], C = new Vector3[Seg + 1], Rr = new Vector3[Seg + 1];
        for (int s = 0; s <= Seg; s++)
        {
            float u = s / (float)Seg;
            Vector3 p = root + dir * length * u + bend.normalized * length * curl * u * u;
            float w = width * 0.5f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.12f, 1f, u)), 0.75f);
            if (s == Seg) w = 0f;
            L[s] = p - side * w; Rr[s] = p + side * w;
            C[s] = p + face * w * 0.35f;   // the crease
        }
        for (int s = 0; s < Seg; s++)
        {
            b.Quad(slot, L[s], L[s + 1], C[s + 1], C[s], twoSided);
            b.Quad(slot, C[s], C[s + 1], Rr[s + 1], Rr[s], twoSided);
        }
    }

    /// <summary>A lily cup at "at" opening along "axis": outer tier (tone A), second tier (tone B), white inner, bud.</summary>
    private static void Cup(Builder b, Vector3 at, Vector3 axis, float size, float open, int toneA, int toneB, bool second = true)
    {
        axis.Normalize();
        Vector3 x = Perp(axis), z = Vector3.Cross(axis, x);
        float spin = R(0f, 360f);
        int petals = 6;
        for (int k = 0; k < petals; k++)
        {
            float a = (spin + k * 360f / petals + R(-6f, 6f)) * Mathf.Deg2Rad;
            Vector3 radial = x * Mathf.Cos(a) + z * Mathf.Sin(a);
            Vector3 dir = Vector3.Slerp(axis, radial, open / 90f);
            Petal(b, toneA, at, dir, radial, size * R(0.9f, 1.1f), size * 0.62f, 0.3f, false);
            if (second)
            {
                float a2 = a + Mathf.PI / petals;
                Vector3 radial2 = x * Mathf.Cos(a2) + z * Mathf.Sin(a2);
                Petal(b, toneB, at + axis * size * 0.04f, Vector3.Slerp(axis, radial2, open * 0.7f / 90f), radial2, size * 0.8f, size * 0.55f, 0.22f, false);
            }
        }
        for (int k = 0; k < 3; k++)
        {
            float a = (spin + 30f + k * 120f) * Mathf.Deg2Rad;
            Vector3 radial = x * Mathf.Cos(a) + z * Mathf.Sin(a);
            Petal(b, 3, at + axis * size * 0.06f, Vector3.Slerp(axis, radial, open * 0.35f / 90f), radial, size * 0.5f, size * 0.36f, 0.15f, false);
        }
        Spindle(b, 4, at + axis * size * 0.1f, axis, size * 0.32f, size * 0.09f);
    }

    /// <summary>A small faceted spindle (bud, drop) from "at" along "axis".</summary>
    private static void Spindle(Builder b, int slot, Vector3 at, Vector3 axis, float length, float radius)
    {
        Vector3 x = Perp(axis), z = Vector3.Cross(axis, x);
        Vector3 top = at + axis * length, mid = at + axis * length * 0.4f;
        const int S = 5;
        for (int k = 0; k < S; k++)
        {
            float a0 = k / (float)S * Mathf.PI * 2f, a1 = (k + 1) / (float)S * Mathf.PI * 2f;
            Vector3 p0 = mid + (x * Mathf.Cos(a0) + z * Mathf.Sin(a0)) * radius, p1 = mid + (x * Mathf.Cos(a1) + z * Mathf.Sin(a1)) * radius;
            b.Tri(slot, at, p1, p0);
            b.Tri(slot, p0, p1, top);
        }
    }

    /// <summary>A low-poly sphere (bubble pod).</summary>
    private static void Ball(Builder b, int slot, Vector3 c, float r)
    {
        const int Lat = 5, Lon = 8;
        for (int i = 0; i < Lat; i++)
            for (int j = 0; j < Lon; j++)
            {
                Vector3 P(int ii, int jj)
                {
                    float th = ii / (float)Lat * Mathf.PI, ph = jj / (float)Lon * Mathf.PI * 2f;
                    return c + new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph)) * r;
                }
                Vector3 a = P(i, j), bb = P(i, j + 1), cc = P(i + 1, j + 1), d = P(i + 1, j);
                if (i == 0) b.Tri(slot, a, cc, d);
                else if (i == Lat - 1) b.Tri(slot, a, bb, d);
                else b.Quad(slot, a, bb, cc, d);
            }
    }

    private static Vector3 Flat(float angle) => new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));

    private static List<Vector3> Curve(Vector3 foot, float h, Vector3 lean, float steps)
    {
        var path = new List<Vector3>();
        float wob = R(0f, 6f);
        for (int i = 0; i <= steps; i++)
        {
            float u = i / steps;
            path.Add(foot + Vector3.up * h * u + lean * u * u + Flat(wob) * Mathf.Sin(u * 3f + wob) * h * 0.02f);
        }
        return path;
    }

    // ---------------- Species (return the footprint radius) ----------------

    private static float Giant(Builder b, Vector3 foot, float h, int tA, int tB)
    {
        Vector3 lean = Flat(R(0f, 6.28f)) * h * R(0.08f, 0.22f);
        var path = Curve(foot + Vector3.down * 0.1f, h, lean, 9);
        float r = 0.05f + h * 0.016f;
        Tube(b, 0, path, r * 1.3f, r * 0.7f, 6);
        Vector3 top = path[path.Count - 1], axis = (top - path[path.Count - 3]).normalized;
        axis = (axis + lean.normalized * 0.35f).normalized;
        float size = 0.4f + h * 0.15f;
        Cup(b, top, axis, size, R(30f, 42f), tA, tB);
        // A side head on a branch now and then.
        if (rng.NextDouble() < 0.45)
        {
            Vector3 from = path[5];
            Vector3 out1 = Flat(R(0f, 6.28f)) * h * 0.28f;
            var branch = Curve(from, h * 0.3f, out1, 5);
            Tube(b, 0, branch, r * 0.75f, r * 0.5f, 5);
            Vector3 bt = branch[branch.Count - 1];
            Cup(b, bt, (bt - branch[branch.Count - 3]).normalized, size * 0.6f, R(28f, 40f), tB, tA, false);
        }
        // Teal strap leaves at the foot.
        int leaves = RI(2, 4);
        for (int k = 0; k < leaves; k++)
        {
            Vector3 o = Flat(R(0f, 6.28f));
            Petal(b, 0, foot + Vector3.down * 0.05f, (Vector3.up * 1.4f + o).normalized, o, h * R(0.22f, 0.32f), 0.09f + h * 0.02f, 0.7f, true);
        }
        return Mathf.Max(0.6f, lean.magnitude + size * 1.1f);
    }

    private static float Spears(Builder b, Vector3 foot, int count, float hMin, float hMax, int tA, int tB)
    {
        float reach = 0.2f + count * 0.06f;
        for (int k = 0; k < count; k++)
        {
            Vector3 off = Flat(R(0f, 6.28f)) * R(0f, reach);
            float h = R(hMin, hMax);
            var path = Curve(foot + off + Vector3.down * 0.05f, h, off.normalized * h * R(0.05f, 0.18f), 6);
            Tube(b, 0, path, 0.03f, 0.018f, 5);
            Vector3 top = path[path.Count - 1], axis = (top - path[path.Count - 2]).normalized;
            float len = h * R(0.22f, 0.3f);
            int tone = k % 2 == 0 ? tA : tB;
            Vector3 x = Perp(axis), z = Vector3.Cross(axis, x);
            for (int p = 0; p < 5; p++)
            {
                float a = (p * 72f + R(-8f, 8f)) * Mathf.Deg2Rad;
                Vector3 radial = x * Mathf.Cos(a) + z * Mathf.Sin(a);
                // Closed bud: petals lean in, swell, then close to a point.
                Petal(b, tone, top - axis * len * 0.05f, Vector3.Slerp(axis, radial, 0.2f), -radial, len, len * 0.55f, 0.2f, false);
            }
            Spindle(b, 4, top + axis * len * 0.72f, axis, len * 0.4f, len * 0.05f);
        }
        return reach + hMax * 0.2f;
    }

    private static float Bells(Builder b, Vector3 foot, float h, int tA, int tB)
    {
        Vector3 o = Flat(R(0f, 6.28f));
        float reach = h * R(0.5f, 0.7f);
        var path = new List<Vector3>();
        for (int i = 0; i <= 12; i++)
        {
            float u = i / 12f;
            // Up, then over in an arch, the tip sinking a little.
            float ang = u * Mathf.PI * 0.62f;
            path.Add(foot + Vector3.down * 0.05f + o * reach * (1f - Mathf.Cos(ang)) / (1f - Mathf.Cos(Mathf.PI * 0.62f)) + Vector3.up * h * Mathf.Sin(ang) / Mathf.Sin(Mathf.PI * 0.62f) * (1f - 0.15f * u * u));
        }
        Tube(b, 0, path, 0.026f, 0.012f, 5);
        int bells = RI(3, 5);
        for (int k = 0; k < bells; k++)
        {
            int at = Mathf.Clamp(5 + k * (7 / bells) + 1, 5, 12);
            Vector3 p = path[at];
            float drop = R(0.08f, 0.2f) * h;
            Vector3 hang = p + Vector3.down * drop + o * 0.03f;
            Tube(b, 0, new[] { p, Vector3.Lerp(p, hang, 0.5f) + o * 0.04f, hang }, 0.009f, 0.007f, 4);
            float size = R(0.12f, 0.2f) * (0.6f + h * 0.25f);
            Cup(b, hang, (Vector3.down * 3f + o * 0.6f).normalized, size, R(32f, 45f), k % 2 == 0 ? tA : tB, tB, false);
        }
        return reach * 0.6f + 0.35f;
    }

    private static float Pods(Builder b, Vector3 foot, int count, float hMin, float hMax, int tA)
    {
        float reach = 0.15f + count * 0.08f;
        for (int k = 0; k < count; k++)
        {
            Vector3 off = Flat(R(0f, 6.28f)) * R(0f, reach);
            float h = R(hMin, hMax);
            var path = Curve(foot + off + Vector3.down * 0.05f, h, off.normalized * h * R(0.1f, 0.3f), 6);
            Tube(b, 0, path, 0.016f, 0.01f, 4);
            Vector3 top = path[path.Count - 1], axis = (top - path[path.Count - 2]).normalized;
            float r = R(0.1f, 0.22f);
            Vector3 x = Perp(axis), z = Vector3.Cross(axis, x);
            for (int p = 0; p < 3; p++)
            {
                float a = (p * 120f + R(0f, 30f)) * Mathf.Deg2Rad;
                Vector3 radial = x * Mathf.Cos(a) + z * Mathf.Sin(a);
                Petal(b, tA, top, Vector3.Slerp(axis, radial, 0.55f), radial, r * 1.3f, r * 0.8f, 0.3f, false);
            }
            Ball(b, 5, top + axis * r * 0.9f, r);
        }
        return reach + 0.3f;
    }

    private static float Fan(Builder b, Vector3 foot, int blades, float len, int tA)
    {
        for (int k = 0; k < blades; k++)
        {
            Vector3 o = Flat(k / (float)blades * 6.28f + R(-0.3f, 0.3f));
            bool tinted = k % 3 == 0;
            Petal(b, tinted ? tA : 0, foot + Vector3.down * 0.04f, (Vector3.up * R(0.7f, 1.3f) + o).normalized, o, len * R(0.75f, 1.15f), len * 0.2f, 0.55f, true);
        }
        return len * 0.7f;
    }

    // ---------------- Placement ----------------

    private struct Placed { public Vector2 at; public float r; }

    private static readonly string[] Themes = { "lily giants", "bud thicket", "bubble garden", "bell walk" };

    private static void Flora(Scene scene, List<string> log)
    {
        if (!LoadLilies(log)) return;
        rng = new System.Random(1201);
        Transform combined = Find(scene, Combined);
        if (combined == null) { log.Add("no " + Combined); return; }
        Transform oldParent = Find(scene, OldParent);
        Transform old = oldParent != null ? oldParent.Find(OldGroup) : null;
        if (old != null) { Undo.RecordObject(old.gameObject, "Lily groves"); old.gameObject.SetActive(false); log.Add("old decor off: " + old.childCount + " pieces"); }
        Transform existing = combined.Find(GroupName);
        if (existing != null) Object.DestroyImmediate(existing.gameObject);
        if (AssetDatabase.IsValidFolder(MeshDir)) AssetDatabase.DeleteAsset(MeshDir);
        Directory.CreateDirectory(MeshDir);
        AssetDatabase.Refresh();
        Physics.SyncTransforms();

        var group = new GameObject(GroupName);
        group.transform.SetParent(combined, false);
        Undo.RegisterCreatedObjectUndo(group, "Lily groves");

        // Vignette centres: loose Poisson over the meadow, only where lilies grow thick enough.
        var centres = new List<Vector2>();
        for (int attempt = 0; attempt < 6000 && centres.Count < 26; attempt++)
        {
            Vector2 c = MeadowCentre + new Vector2(R(-1f, 1f) * MeadowRadii.x, R(-1f, 1f) * MeadowRadii.y);
            float rim = new Vector2((c.x - MeadowCentre.x) / MeadowRadii.x, (c.y - MeadowCentre.y) / MeadowRadii.y).magnitude;
            if (rim > 0.88f) continue;
            if (centres.Any(o => (o - c).magnitude < 21f)) continue;
            if (LiliesNear(c.x, c.y, 12f).Count() < 10) continue;
            if (!LilyGround(c.x, c.y, out _, out float slope) || slope > 0.45f) continue;
            centres.Add(c);
        }

        int plants = 0, verts = 0, rejected = 0;
        for (int vi = 0; vi < centres.Count; vi++)
        {
            Vector2 c = centres[vi];
            int theme = vi % Themes.Length;
            int tA = ToneAt(c.x, c.y);
            int tB = tA == 0 ? 1 : tA == 2 ? 1 : (rng.NextDouble() < 0.5 ? 0 : 2);
            LilyGround(c.x, c.y, out float cy, out _);
            var origin = new Vector3(c.x, cy, c.y);
            var b = new Builder();
            var placed = new List<Placed>();

            // One or two clumps off-centre, leaving the rest of the vignette open.
            int clumps = RI(1, 2);
            var clumpAt = new List<Vector2>();
            for (int k = 0; k < clumps; k++) clumpAt.Add(Flat(R(0f, 6.28f)).XZ() * R(1.5f, 4.5f));

            // Species list per theme: (kind, count).
            var list = new List<int>();   // 0 giant, 1 spears, 2 bells, 3 pods, 4 fan
            switch (theme)
            {
                case 0: list.AddRange(Enumerable.Repeat(0, RI(3, 5))); list.AddRange(Enumerable.Repeat(4, RI(3, 5))); list.AddRange(Enumerable.Repeat(3, RI(1, 2))); break;
                case 1: list.AddRange(Enumerable.Repeat(1, RI(4, 6))); list.AddRange(Enumerable.Repeat(2, RI(1, 2))); list.AddRange(Enumerable.Repeat(4, RI(2, 4))); break;
                case 2: list.AddRange(Enumerable.Repeat(3, RI(5, 7))); list.AddRange(Enumerable.Repeat(4, RI(2, 4))); list.Add(0); list.Add(1); break;
                default: list.AddRange(Enumerable.Repeat(2, RI(3, 5))); list.AddRange(Enumerable.Repeat(1, RI(1, 3))); list.AddRange(Enumerable.Repeat(4, RI(2, 3))); break;
            }

            foreach (int kind in list)
            {
                bool done = false;
                for (int tries = 0; tries < 30 && !done; tries++)
                {
                    Vector2 clump = clumpAt[rng.Next(clumpAt.Count)];
                    float spread = kind == 4 ? 3.2f : kind == 0 ? 2.6f : 2.2f;
                    Vector2 p = clump + new Vector2(Gauss(), Gauss()) * spread;
                    Vector2 world = c + p;
                    if (!LilyGround(world.x, world.y, out float gy, out float slope) || slope > 0.5f) { rejected++; continue; }
                    // Size first so the footprint is known.
                    float h = kind == 0 ? R(2.4f, 4.6f) : kind == 1 ? R(1.0f, 2.0f) : kind == 2 ? R(1.1f, 2.0f) : kind == 3 ? R(0.6f, 1.3f) : R(0.45f, 0.9f);
                    float foot = kind == 0 ? 0.45f + h * 0.28f : kind == 2 ? h * 0.45f : kind == 4 ? h * 0.6f : 0.55f;
                    if (placed.Any(o => (o.at - p).magnitude < o.r + foot)) { rejected++; continue; }
                    Vector3 w3 = new Vector3(world.x, gy, world.y);
                    if (Blocked(w3, foot, kind == 4 ? 0.6f : h)) { rejected++; continue; }

                    var sub = new Builder();
                    Vector3 local = w3 - origin;
                    float r = kind switch
                    {
                        0 => Giant(b, local, h, 1 + 0, 2),
                        1 => Spears(b, local, RI(4, 8), h * 0.6f, h, 1, 2),
                        2 => Bells(b, local, h, 1, 2),
                        3 => Pods(b, local, RI(2, 5), h * 0.6f, h, rng.NextDouble() < 0.5 ? 1 : 2),
                        _ => Fan(b, local, RI(5, 9), h, rng.NextDouble() < 0.5 ? 1 : 2),
                    };
                    placed.Add(new Placed { at = p, r = Mathf.Max(foot, r) });
                    plants++;
                    done = true;
                }
            }

            if (b.v.Count == 0) continue;
            var mesh = new Mesh { name = "LilyGrove_" + vi.ToString("00") };
            if (b.v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(b.v);
            mesh.SetNormals(b.n);
            var mats = Materials(tA, tB);
            var used = new List<Material>();
            var subs = new List<List<int>>();
            for (int s = 0; s < 6; s++) if (b.tris[s].Count > 0) { subs.Add(b.tris[s]); used.Add(mats[s]); }
            mesh.subMeshCount = subs.Count;
            for (int s = 0; s < subs.Count; s++) mesh.SetTriangles(subs[s], s);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            AssetDatabase.CreateAsset(mesh, MeshDir + "/" + mesh.name + ".asset");
            verts += b.v.Count;

            var go = new GameObject("Lily grove " + vi.ToString("00") + " — " + Themes[theme]);
            go.transform.SetParent(group.transform, false);
            go.transform.position = origin;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = used.ToArray();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // like the instanced lilies; keeps the shadow pass cheap
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }
        AssetDatabase.SaveAssets();
        log.Add($"lily groves: {centres.Count} vignettes, {plants} plants, {verts} vertices, {rejected} rejected spots");
    }

    private static float Gauss()
    {
        double u1 = 1.0 - rng.NextDouble(), u2 = rng.NextDouble();
        return (float)(System.Math.Sqrt(-2.0 * System.Math.Log(u1)) * System.Math.Cos(2.0 * System.Math.PI * u2)) * 0.5f;
    }

    private static Vector2 XZ(this Vector3 v) => new Vector2(v.x, v.z);

    /// <summary>True when a plant of this footprint and height would touch any non-terrain collider.</summary>
    private static bool Blocked(Vector3 foot, float radius, float height)
    {
        int mask = ~(1 << 7);
        var hits = Physics.OverlapCapsule(foot + Vector3.up * (0.3f + radius), foot + Vector3.up * Mathf.Max(0.3f + radius, height), radius, mask, QueryTriggerInteraction.Ignore);
        foreach (var h in hits)
        {
            if (h == null || h.gameObject.layer == 7) continue;
            if (h.transform.IsChildOf(h.transform.root) && h.GetComponentInParent<ProceduralWorld>() != null) continue;
            return true;
        }
        return false;
    }

    private static void FloraRestore(Scene scene, List<string> log)
    {
        Transform combined = Find(scene, Combined);
        Transform existing = combined != null ? combined.Find(GroupName) : null;
        if (existing != null) Object.DestroyImmediate(existing.gameObject);
        Transform oldParent = Find(scene, OldParent);
        Transform old = oldParent != null ? oldParent.Find(OldGroup) : null;
        if (old != null) old.gameObject.SetActive(true);
        log.Add("lily groves removed, old decor on");
    }

    internal static Transform Find(Scene scene, string name) =>
        scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == name);
}
