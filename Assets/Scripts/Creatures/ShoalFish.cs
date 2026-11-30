using UnityEngine;

/// <summary>One fish of a FishShoal: a glowing body and tail. The shoal moves it; it is food for birds and bone children.</summary>
public sealed class ShoalFish : Creature
{
    public float Angle { get; private set; }
    public float Ring { get; private set; }
    public float Lead { get; private set; }
    private Transform tail;
    private float beat, phase;

    protected override void InitializeCreature()
    {
        SetCreatureName("Shoal Fish");
        // Birds here eat Plant food; bone children take fish by contact (FishShoal).
        SetFoodAndDiet(FoodTag.Meat | FoodTag.Plant, FoodTag.None);
    }

    public void Shape(Material body, Material fins, int index, int count)
    {
        Angle = index / (float)Mathf.Max(1, count) * Mathf.PI * 2f + Random.Range(-0.3f, 0.3f);
        Ring = Random.Range(0.25f, 0.85f);
        Lead = Random.Range(-1.2f, 1.2f);
        phase = Random.value * 10f;
        float size = Random.Range(0.8f, 1.2f);
        Part(PrimitiveType.Sphere, transform, Vector3.zero, new Vector3(0.12f, 0.15f, 0.42f) * size, body);
        Part(PrimitiveType.Sphere, transform, new Vector3(0f, 0.08f, -0.02f) * size, new Vector3(0.02f, 0.1f, 0.2f) * size, fins);
        tail = new GameObject("Tail").transform;
        tail.SetParent(transform, false);
        tail.localPosition = new Vector3(0f, 0f, -0.2f) * size;
        Part(PrimitiveType.Sphere, tail, new Vector3(0f, 0f, -0.08f) * size, new Vector3(0.02f, 0.2f, 0.16f) * size, fins);
    }

    private static void Part(PrimitiveType type, Transform parent, Vector3 local, Vector3 scale, Material m)
    {
        var go = GameObject.CreatePrimitive(type);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = local;
        go.transform.localScale = scale;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    /// <summary>How hard the tail beats (1 = swimming against the current).</summary>
    public void Beat(float strength) => beat = strength;

    protected override void TickCreature(float deltaTime)
    {
        if (tail == null) return;
        phase += deltaTime * (4f + beat * 8f);
        tail.localRotation = Quaternion.Euler(0f, Mathf.Sin(phase) * (12f + beat * 22f), 0f);
    }
}
