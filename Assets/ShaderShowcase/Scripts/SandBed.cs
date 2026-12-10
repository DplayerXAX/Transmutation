using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// the height of the cave's sand floor, and a fine mesh that lies on it
// the rock shader raises that mesh into ridges, uv.x = 1 marks it
public static class SandBed
{
    // x, radius, z. the same list is in Rock.shader
    public static readonly Vector3[] Pillars =
    {
        new Vector3(-9.5f, 1.1f, -9f), new Vector3(9.5f, 1.2f, -8f), new Vector3(13f, 1f, 5f), new Vector3(-13.8f, 0.9f, -1.5f), new Vector3(3f, 0.9f, 14f)
    };

    // keeps the floor under the falling drop where the director has it
    static readonly float BedLift = -0.05f - Swell(-5.5f, -2.5f);

    public static float Noise(Vector3 p)
    {
        return (Mathf.PerlinNoise(p.x + 31.7f, p.y + 11.3f) + Mathf.PerlinNoise(p.y + 57.1f, p.z + 73.9f) + Mathf.PerlinNoise(p.z + 91.3f, p.x + 17.7f)) / 1.5f - 1f;
    }

    static float Swell(float x, float z)
    {
        return Noise(new Vector3(x * 0.07f, 3f, z * 0.07f)) * 0.3f;
    }

    // long low swells, higher towards the walls, a mound round every pillar
    public static float Bed(float x, float z)
    {
        float bed = BedLift + Swell(x, z) + Mathf.Max(0f, new Vector2(x, z).magnitude - 9f) * 0.08f;

        foreach (Vector3 pillar in Pillars)
        {
            float away = Mathf.Max(0f, new Vector2(x - pillar.x, z - pillar.z).magnitude - pillar.y - 0.8f);
            bed += 0.3f * Mathf.Exp(-away * away / 2.6f);
        }
        return bed;
    }

    // a disc of small squares, a little above the bed so the cave's floor never shows through
    public static Mesh MakeMesh(float cell = 0.06f, float radius = 16.5f, float lift = 0.05f)
    {
        int n = Mathf.CeilToInt(2f * radius / cell) + 1;
        int[] index = new int[n * n];
        var vertices = new List<Vector3>(n * n * 4 / 5);
        var normals = new List<Vector3>(n * n * 4 / 5);

        for (int z = 0; z < n; z++)
        {
            for (int x = 0; x < n; x++)
            {
                float px = -radius + x * cell;
                float pz = -radius + z * cell;
                if (px * px + pz * pz > radius * radius)
                {
                    index[x + n * z] = -1;
                    continue;
                }

                index[x + n * z] = vertices.Count;
                float here = Bed(px, pz);
                vertices.Add(new Vector3(px, here + lift, pz));
                normals.Add(new Vector3(here - Bed(px + 0.2f, pz), 0.2f, here - Bed(px, pz + 0.2f)).normalized);
            }
        }

        var triangles = new List<int>(vertices.Count * 6);
        for (int z = 0; z + 1 < n; z++)
        {
            for (int x = 0; x + 1 < n; x++)
            {
                int a = index[x + n * z];
                int b = index[x + 1 + n * z];
                int c = index[x + n * (z + 1)];
                int d = index[x + 1 + n * (z + 1)];
                if (a < 0 || b < 0 || c < 0 || d < 0) continue;

                triangles.Add(a);
                triangles.Add(c);
                triangles.Add(b);
                triangles.Add(b);
                triangles.Add(c);
                triangles.Add(d);
            }
        }

        // uv.x = 1 tells the rock shader this is sand
        Vector2[] uvs = new Vector2[vertices.Count];
        for (int i = 0; i < uvs.Length; i++) uvs[i] = new Vector2(1f, 0f);

        Mesh mesh = new Mesh();
        mesh.name = "sand ridges";
        mesh.indexFormat = IndexFormat.UInt32;
        mesh.hideFlags = HideFlags.HideAndDontSave;
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.uv = uvs;
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();

        // room for the ridges the shader adds
        Bounds bounds = mesh.bounds;
        bounds.Expand(new Vector3(0f, 1f, 0f));
        mesh.bounds = bounds;
        return mesh;
    }
}
