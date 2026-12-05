using UnityEngine;

/// <summary>Shared oyster fans and fleshy stalk geometry for the main forest.</summary>
public static class OysterForestGeometry
{
    public const float RadiusRatio = .21f;
    public const float DomeHeight = .30f;
    public static int Layers(float worldHeight) => worldHeight < 5.5f ? 1 : worldHeight < 9f ? 2 : worldHeight < 12.5f ? 3 : 4;
    public static float LayerScale(int layer, int count) => count == 1 ? 1 : Mathf.Lerp(.35f, 1, layer / (float)(count - 1));
    public static float Aspect(int variant, int layer) => Mathf.Lerp(.64f, 1f, ((variant * 7 + layer * 3) % 11) / 10f);

    static Vector3 Spine(Vector3 foot, float height, float phase, float t)
    {
        float bend = Mathf.Sin(t * Mathf.PI * .75f) * height * .018f;
        return foot + new Vector3(Mathf.Cos(phase) * bend, height * t, Mathf.Sin(phase) * bend);
    }

    public static Mesh Build(Vector3 foot, float height, float stemRadius, int variant, bool distant, bool crown, int layers, float widthScale = 1f, float bearing = 0f)
    {
        var b = new SilkForestGeometry.MeshBuffer();
        float phase = variant * 2.399963f + bearing;
        float capRadius = height * RadiusRatio * widthScale;
        float stemHeight = height - capRadius * DomeHeight;
        Vector3 At(float t) => Spine(foot, stemHeight, phase, t);
        if (!crown)
        {
            // Continuous fleshy stalk: a swollen foot, a slim neck, and subtle longitudinal fibres.
            int rows = distant ? 9 : 17, sides = distant ? 9 : 16;
            for (int row = 0; row <= rows; row++)
            {
                float t = row / (float)rows;
                float radius = stemRadius * (1.05f + .48f * Mathf.Pow(1 - t, 5) - .26f * t);
                for (int s = 0; s <= sides; s++)
                {
                    float a = s * Mathf.PI * 2 / sides;
                    float flute = 1 + .035f * Mathf.Sin(a * 7 + phase + t * 2);
                    b.Vertex(At(t) + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * radius * flute,
                        new Color(.91f, .98f, .91f, 0), new Vector2(s / (float)sides, t));
                    if (row == 0 || s == 0) continue;
                    int k = row * (sides + 1) + s;
                    b.Triangle(k - sides - 2, k, k - sides - 1);
                    b.Triangle(k - sides - 2, k - 1, k);
                }
            }
        }
        for (int layer = 0; layer < layers; layer++)
        {
            float level = layers == 1 ? 1 : Mathf.Lerp(.34f, 1, layer / (float)(layers - 1));
            // Consecutive bearings differ by 123..147 degrees, even after wrapping through north.
            float angle = phase + layer * (123 + variant % 5 * 6) * Mathf.Deg2Rad;
            var facing = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            var across = new Vector3(-facing.z, 0, facing.x);
            float radius = capRadius * LayerScale(layer, layers);
            float aspect = Aspect(variant, layer);
            var attachment = At(level);
            if (!crown) continue;

            // A closed offset ellipse: its narrow rear overlaps the stalk instead of ending at a cut.
            int spokes = distant ? 28 : 64, bands = distant ? 7 : 12;
            float Reach(float theta) => radius * (.85f * Mathf.Cos(theta) + Mathf.Sqrt(1 - .85f * .85f * Mathf.Sin(theta) * Mathf.Sin(theta)));
            Vector3 Surface(float u, float theta, bool bottom)
            {
                float reach = Reach(theta);
                float ripple = 1 + .014f * Mathf.Sin(theta * 5 + phase) * u;
                float x = Mathf.Cos(theta) * reach * u / radius - .85f;
                float z = Mathf.Sin(theta) * reach * u / radius;
                float dome = Mathf.Sqrt(Mathf.Max(0, 1 - x * x - z * z));
                float lift = radius * (.36f * dome - .1896f * (1 - u) + .05f * u);
                // Follow the upper dome with a fleshy thickness; the gills use this exact curved skin.
                float underside = lift - radius * (.09f + .08f * Mathf.Sin(Mathf.PI * u)) - (1 - u) * stemRadius;
                float gill = bottom && !distant ? radius * .009f * Mathf.Pow(Mathf.Sin(theta * 24), 8) * Mathf.Sin(Mathf.PI * u) : 0;
                return attachment + facing * (Mathf.Cos(theta) * reach * u * ripple)
                    + across * (Mathf.Sin(theta) * reach * u * ripple * aspect)
                    + Vector3.up * (bottom ? underside - gill : lift);
            }
            for (int side = 0; side < 2; side++)
            {
                bool bottom = side == 1;
                Color tint = bottom ? new Color(.73f, .85f, .76f, .65f) : new Color(.94f, 1, .94f, .25f);
                int centre = b.Vertex(Surface(0, 0, bottom), tint, Vector2.zero);
                int start = b.vertices.Count;
                for (int band = 1; band <= bands; band++)
                    for (int s = 0; s < spokes; s++)
                    {
                        float theta = s * Mathf.PI * 2 / spokes;
                        b.Vertex(Surface(band / (float)bands, theta, bottom), tint, new Vector2(s / (float)spokes, band / (float)bands));
                    }
                for (int s = 0; s < spokes; s++)
                {
                    int next = (s + 1) % spokes;
                    if (bottom) b.Triangle(centre, start + s, start + next);
                    else b.Triangle(centre, start + next, start + s);
                    for (int band = 1; band < bands; band++)
                    {
                        int a = start + (band - 1) * spokes + s, c = start + (band - 1) * spokes + next;
                        int k = start + band * spokes + next, d = start + band * spokes + s;
                        if (bottom) { b.Triangle(a, k, c); b.Triangle(a, d, k); }
                        else { b.Triangle(a, c, k); b.Triangle(a, k, d); }
                    }
                }
            }
            // Rounded fleshy lip joins the upper skin to the gilled underside all the way around.
            int rimStart = b.vertices.Count, rimBands = distant ? 4 : 8;
            for (int ring = 0; ring <= rimBands; ring++)
                for (int s = 0; s < spokes; s++)
                {
                    float theta = s * Mathf.PI * 2 / spokes, t = ring / (float)rimBands;
                    var upper = Surface(1, theta, false); var lower = Surface(1, theta, true);
                    var outward = (facing * Mathf.Cos(theta) + across * Mathf.Sin(theta) * aspect).normalized;
                    var p = Vector3.Lerp(upper, lower, .5f - .5f * Mathf.Cos(t * Mathf.PI)) + outward * (radius * .045f * Mathf.Sin(t * Mathf.PI));
                    b.Vertex(p, new Color(.91f, .98f, .89f), new Vector2(s / (float)spokes, t));
                    if (ring == 0) continue;
                    int a = rimStart + (ring - 1) * spokes + s, c = rimStart + (ring - 1) * spokes + (s + 1) % spokes;
                    int k = rimStart + ring * spokes + (s + 1) % spokes, d = rimStart + ring * spokes + s;
                    b.Triangle(a, c, k); b.Triangle(a, k, d);
                }
            if (!distant)
                for (int gill = 0; gill < 42; gill++)
                {
                    float theta = gill * Mathf.PI * 2 / 42;
                    var path = new Vector3[11];
                    for (int i = 0; i < path.Length; i++)
                    {
                        float u = Mathf.Lerp(.04f, .96f, i / (float)(path.Length - 1));
                        path[i] = Surface(u, theta, true) - Vector3.up * (.002f * radius);
                    }
                    b.Tube(path, radius * .004f, 3, new Color(.63f, .77f, .67f, .78f), true);
                }
        }
        return b.CreateMesh($"Oyster {(crown ? "fans" : "stalk")} {layers} layers {(distant ? "far" : "near")}");
    }

}
