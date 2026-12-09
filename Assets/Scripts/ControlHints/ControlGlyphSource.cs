using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Droplet glyphs for control hints: keyboard keys and a mouse, drawn in strokes so droplet creatures can
/// write them. A key is items separated by spaces, laid out left to right, and an optional caption after '|':
///   wasd               the W A S D keys in their keyboard shape
///   key:SHIFT          one key with its label ('_' = space in a label)
///   bar:SPACE          a long key (the space bar) with its label
///   plus               a plus sign
///   mouse:left / mouse:right   a mouse with that button filled in
///   inventory                  four numbered inventory rings
///   mouse:wheel                a mouse with its wheel filled in and scroll arrows
///   reflect                    the reflection sign: a solid bottom half, a free centre dot, a shattered top half
///   ...|PICK UP / THROW         caption text under the items
/// Units match DropletGlyphs: a letter is 4 x 6, so a choir's glyph height is the height of one letter.
/// </summary>
public sealed class ControlGlyphSource : MonoBehaviour, IDropletGlyphSource
{
    private const float KeySize = 10f, Corner = 2f, Gap = 4f, CaptionGap = 3.5f, CaptionScale = 0.85f;

    public bool TryGetStrokes(string key, List<Vector2[]> strokes) => TryBuild(key, strokes);

    public static bool TryBuild(string key, List<Vector2[]> strokes)
    {
        strokes.Clear();
        if (string.IsNullOrWhiteSpace(key)) return false;
        string[] halves = key.Split(new[] { '|' }, 2);
        string[] items = halves[0].Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
        if (items.Length == 0) return false;

        // Build each item on its own, then place them side by side, centred on y = 0.
        var built = new List<List<Vector2[]>>();
        float total = 0f;
        foreach (string item in items)
        {
            var part = new List<Vector2[]>();
            if (!BuildItem(item, part)) { strokes.Clear(); return false; }
            built.Add(part);
            Bounds(part, out Vector2 min, out Vector2 max);
            total += max.x - min.x;
        }
        total += Gap * (built.Count - 1);
        float x = -total * 0.5f, bottom = float.MaxValue;
        foreach (List<Vector2[]> part in built)
        {
            Bounds(part, out Vector2 min, out Vector2 max);
            Vector2 shift = new Vector2(x - min.x, -(min.y + max.y) * 0.5f);
            foreach (Vector2[] stroke in part) strokes.Add(Moved(stroke, shift, 1f));
            bottom = Mathf.Min(bottom, min.y + shift.y);
            x += max.x - min.x + Gap;
        }

        if (halves.Length > 1 && !string.IsNullOrWhiteSpace(halves[1]))
        {
            var caption = new List<Vector2[]>();
            DropletGlyphs.AppendText(halves[1].Trim(), caption);
            // AppendText centres on x = 0 with letters from y 0 to 6; hang it under the items.
            Vector2 shift = new Vector2(0f, bottom - CaptionGap - 6f * CaptionScale);
            foreach (Vector2[] stroke in caption) strokes.Add(Moved(stroke, shift, CaptionScale));
        }
        return strokes.Count > 0;
    }

    private static bool BuildItem(string item, List<Vector2[]> part)
    {
        string lower = item.ToLowerInvariant();
        if (lower == "wasd")
        {
            float step = KeySize + 1.5f;
            Key(part, "W", new Vector2(0f, step), KeySize);
            Key(part, "A", new Vector2(-step, 0f), KeySize);
            Key(part, "S", Vector2.zero, KeySize);
            Key(part, "D", new Vector2(step, 0f), KeySize);
            return true;
        }
        if (lower == "plus")
        {
            part.Add(new[] { new Vector2(-3f, 0f), new Vector2(3f, 0f) });
            part.Add(new[] { new Vector2(0f, 3f), new Vector2(0f, -3f) });
            return true;
        }
        if (lower.StartsWith("key:") || lower.StartsWith("bar:"))
        {
            string label = item.Substring(4).Replace('_', ' ');
            float textWidth = Mathf.Max(0f, label.Length * 6f - 2f);
            float width = Mathf.Max(KeySize, textWidth + 6f);
            if (lower[0] == 'b') width = Mathf.Max(width * 1.9f, 50f);
            Key(part, label, Vector2.zero, width);
            return true;
        }
        if (lower == "inventory")
        {
            // Same downward selection marker as the hotbar, over the first slot.
            Vector2 selected = new Vector2(-1.5f * 13f, 0f);
            part.Add(Moved(new[] { new Vector2(-2.5f, 10.5f), new Vector2(2.5f, 10.5f),
                new Vector2(0f, 7f), new Vector2(-2.5f, 10.5f) }, selected, 1f));
            for (int i = 0; i < 4; i++)
            {
                Vector2 centre = new Vector2((i - 1.5f) * 13f, 0f);
                part.Add(RoundedRect(centre, KeySize, KeySize, KeySize * 0.5f));
                if (i == 3)
                {
                    // An open, upright 4 stays legible when the small liquid strokes merge.
                    part.Add(Moved(new[] { new Vector2(-1.5f, 3f), new Vector2(-1.5f, 0f), new Vector2(1.8f, 0f) }, centre, 0.9f));
                    part.Add(Moved(new[] { new Vector2(1.8f, 3f), new Vector2(1.8f, -3f) }, centre, 0.9f));
                }
                else
                {
                    var number = new List<Vector2[]>();
                    DropletGlyphs.AppendText((i + 1).ToString(), number);
                    foreach (Vector2[] stroke in number)
                        part.Add(Moved(stroke, centre + new Vector2(0f, -2.7f), 0.9f));
                }
            }
            return true;
        }
        if (lower == "mouse:left" || lower == "mouse:right" || lower == "mouse:wheel")
        {
            Mouse(part, lower.EndsWith("right"), lower.EndsWith("wheel"));
            return true;
        }
        if (lower == "reflect")
        {
            Reflect(part);
            return true;
        }
        return false;
    }

    /// <summary>
    /// The reflection sign: a broken circle. The bottom half is whole (a solid half-disc: what is already gathered),
    /// a filled dot floats free in the centre (the player), and the top half is shattered: solid triangle and quad
    /// shards fill it with gaps between them, and smaller ones fly farther out past the rim (what is not gathered
    /// yet). Solid areas are packed strokes about 0.7 units apart: at a sign's droplet spacing the beads overlap and
    /// flow into one surface. Same height as the mouse.
    /// </summary>
    private static void Reflect(List<Vector2[]> part)
    {
        const float outer = 10f, inner = 5f, core = 3f, pack = 0.7f;
        for (float r = outer; r >= inner - 0.01f; r -= pack) part.Add(Arc(r, Mathf.PI, Mathf.PI * 2f));
        for (float r = core; r > 0.3f; r -= pack) part.Add(Arc(r, 0f, Mathf.PI * 2f));
        part.Add(new[] { Vector2.zero });
        // Shards, hand-placed: angle (degrees from the right), distance from the centre, size (corner radius),
        // corners (3 or 4) and turn (degrees). Two rings inside the top half, then smaller ones thrown outward.
        float[,] shards =
        {
            { 28, 6.1f, 1.7f, 3, 10 }, { 62, 6.3f, 1.8f, 4, 25 }, { 98, 6.0f, 1.7f, 3, 70 }, { 133, 6.2f, 1.8f, 4, 5 },
            { 160, 6.0f, 1.5f, 3, 40 },
            { 14, 9.0f, 1.6f, 4, 35 }, { 38, 9.4f, 1.9f, 3, 95 }, { 61, 9.8f, 1.7f, 4, 10 }, { 84, 9.5f, 1.9f, 3, 20 },
            { 108, 9.8f, 1.7f, 4, 50 }, { 131, 9.4f, 1.9f, 3, 140 }, { 152, 9.2f, 1.6f, 4, 15 }, { 168, 8.8f, 1.3f, 3, 80 },
            { 24, 13.0f, 1.2f, 3, 50 }, { 52, 13.6f, 1.3f, 4, 30 }, { 78, 14.0f, 1.1f, 3, 120 }, { 102, 13.4f, 1.3f, 4, 60 },
            { 126, 13.8f, 1.1f, 3, 15 }, { 152, 12.8f, 1.2f, 4, 5 },
            { 40, 16.8f, 0.8f, 4, 20 }, { 68, 17.6f, 0.7f, 3, 0 }, { 114, 17.2f, 0.8f, 4, 45 }, { 140, 16.6f, 0.7f, 3, 90 },
        };
        for (int i = 0; i < shards.GetLength(0); i++)
        {
            float a = shards[i, 0] * Mathf.Deg2Rad;
            Vector2 centre = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * shards[i, 1];
            Shard(part, centre, shards[i, 2], (int)shards[i, 3], shards[i, 4] * Mathf.Deg2Rad, pack);
        }
    }

    /// <summary>A solid shard: a triangle or quad, filled with copies shrunk toward its centre every pack units.</summary>
    private static void Shard(List<Vector2[]> part, Vector2 centre, float radius, int corners, float turn, float pack)
    {
        // Slightly uneven corners so the shards look broken, not stamped.
        float[] wobble = { 1f, 0.78f, 0.92f, 0.7f };
        float inradius = radius * Mathf.Cos(Mathf.PI / corners);
        for (float shrink = 1f; shrink > 0.05f; shrink -= pack / Mathf.Max(inradius, pack))
        {
            var outline = new Vector2[corners + 1];
            for (int c = 0; c <= corners; c++)
            {
                float angle = turn + Mathf.PI * 2f * (c % corners) / corners;
                outline[c] = centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (radius * wobble[c % corners] * shrink);
            }
            part.Add(outline);
        }
        part.Add(new[] { centre });
    }

    /// <summary>An arc of radius r round the origin from angle a0 to a1 (radians), about one point per unit.</summary>
    private static Vector2[] Arc(float r, float a0, float a1)
    {
        int steps = Mathf.Max(4, Mathf.CeilToInt(r * Mathf.Abs(a1 - a0)));
        var arc = new Vector2[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            float a = Mathf.Lerp(a0, a1, i / (float)steps);
            arc[i] = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
        }
        return arc;
    }

    /// <summary>A key cap (rounded square or long key) with its label centred inside.</summary>
    private static void Key(List<Vector2[]> part, string label, Vector2 centre, float width)
    {
        part.Add(RoundedRect(centre, width, KeySize, Corner));
        var text = new List<Vector2[]>();
        DropletGlyphs.AppendText(label, text);
        foreach (Vector2[] stroke in text) part.Add(Moved(stroke, centre + new Vector2(0f, -3f), 1f));
    }

    /// <summary>A mouse seen from above: body, the two buttons, and the pressed one filled with a zigzag.</summary>
    private static void Mouse(List<Vector2[]> part, bool right, bool wheel)
    {
        const float width = 14f, height = 20f, split = 2f;
        part.Add(RoundedRect(Vector2.zero, width, height, 6f));
        part.Add(new[] { new Vector2(-width * 0.5f, split), new Vector2(width * 0.5f, split) });
        if (wheel)
        {
            part.Add(RoundedRect(new Vector2(0f, 5.4f), 2.8f, 5f, 1.1f));
            // Dense strokes light the wheel in the same way as the existing button hints.
            for (int i = 0; i < 5; i++)
            {
                float y = 3.8f + i * 0.8f;
                part.Add(new[] { new Vector2(-0.8f, y), new Vector2(0.8f, y) });
            }
            // Two arrowheads make this read as scrolling rather than a wheel click.
            part.Add(new[] { new Vector2(-2f, 12f), new Vector2(0f, 14f), new Vector2(2f, 12f) });
            part.Add(new[] { new Vector2(0f, 14f), new Vector2(0f, 10.8f) });
            part.Add(new[] { new Vector2(-2f, -12f), new Vector2(0f, -14f), new Vector2(2f, -12f) });
            part.Add(new[] { new Vector2(0f, -14f), new Vector2(0f, -10.8f) });
            return;
        }
        part.Add(new[] { new Vector2(0f, split), new Vector2(0f, height * 0.5f) });
        // The pressed button: a zigzag filling it, so it reads as lit.
        float side = right ? 1f : -1f, inner = 1.3f, outer = 5.6f, low = split + 1.3f, high = height * 0.5f - 1.6f;
        var fill = new List<Vector2>();
        int rows = 6;
        for (int i = 0; i <= rows; i++)
        {
            float y = Mathf.Lerp(low, high, i / (float)rows);
            // Narrower near the top, where the body rounds off.
            float reach = Mathf.Lerp(outer, outer - 1.8f, Mathf.InverseLerp(low + 4f, high, y));
            Vector2 a = new Vector2(side * inner, y), b = new Vector2(side * reach, y);
            if (i % 2 == 0) { fill.Add(a); fill.Add(b); } else { fill.Add(b); fill.Add(a); }
        }
        part.Add(fill.ToArray());
    }

    private static Vector2[] RoundedRect(Vector2 centre, float width, float height, float radius)
    {
        radius = Mathf.Min(radius, Mathf.Min(width, height) * 0.5f);
        float hx = width * 0.5f - radius, hy = height * 0.5f - radius;
        var points = new List<Vector2>();
        // Clockwise from the top left corner, as a pen would draw it.
        Corners(points, centre + new Vector2(-hx, hy), radius, 180f, 90f);
        Corners(points, centre + new Vector2(hx, hy), radius, 90f, 0f);
        Corners(points, centre + new Vector2(hx, -hy), radius, 0f, -90f);
        Corners(points, centre + new Vector2(-hx, -hy), radius, -90f, -180f);
        points.Add(points[0]);
        return points.ToArray();
    }

    private static void Corners(List<Vector2> points, Vector2 centre, float radius, float from, float to)
    {
        const int steps = 5;
        for (int i = 0; i <= steps; i++)
        {
            float a = Mathf.Deg2Rad * Mathf.Lerp(from, to, i / (float)steps);
            points.Add(centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
        }
    }

    private static Vector2[] Moved(Vector2[] stroke, Vector2 shift, float scale)
    {
        var moved = new Vector2[stroke.Length];
        for (int i = 0; i < stroke.Length; i++) moved[i] = stroke[i] * scale + shift;
        return moved;
    }

    private static void Bounds(List<Vector2[]> strokes, out Vector2 min, out Vector2 max)
    {
        min = new Vector2(float.MaxValue, float.MaxValue);
        max = -min;
        foreach (Vector2[] stroke in strokes)
            foreach (Vector2 p in stroke) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
    }
}
