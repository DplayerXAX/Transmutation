using UnityEngine;

/// <summary>
/// Look of the Asura territory nodes (outposts and the two homes; visual only, added by <see cref="AsuraLinkage"/>):
/// a lopsided heart held up in a cage of five bone roots that grip the ground and close over its top, where a beacon
/// bead shines while the node is linked to its home. Three glowing slits on the heart beat with it: slowly at rest,
/// faster and harder the more it is hurt. A forming node is a small, dim heart that swells as it takes hold; a cut-off
/// node goes dark and beats weakly. Homes are the same, twice the size. The placeholder sphere and cylinders are hidden.
/// </summary>
[DisallowMultipleComponent]
public sealed class AsuraNodeBody : MonoBehaviour
{
    static readonly int ColorId = Shader.PropertyToID("_Color");
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int CenterId = Shader.PropertyToID("_Center");
    static readonly int ActivityId = Shader.PropertyToID("_Activity");
    static readonly Vector3 HeartScale = new Vector3(0.85f, 1.15f, 0.85f);
    static float HeartShape(Vector3 d) => 1f + 0.16f * Mathf.Max(0f, d.y) + 0.1f * d.x - 0.08f * Mathf.Max(0f, -d.y);

    public const string RootName = "Asura node body";

    AsuraLinkage node;
    Transform root, heart;
    MeshRenderer heartRenderer, beacon;
    MeshRenderer[] slits, bones;
    MeshRenderer[] skins;
    MaterialPropertyBlock block, glowBlock;
    CreaturePolarity shownPolarity = (CreaturePolarity)(-1);
    bool shownDead, primed;
    float clock, beat, size = 1f;

    void Start()
    {
        node = GetComponent<AsuraLinkage>();
        if (node == null) { enabled = false; return; }
        foreach (Transform child in transform)
            if (child.name == "Living core" || child.name == "Root claw")
                if (child.TryGetComponent<Renderer>(out var old)) old.enabled = false;
        float s = node.Permanent ? 2f : 1f;
        block = new MaterialPropertyBlock();
        glowBlock = new MaterialPropertyBlock();
        clock = (GetInstanceID() & 255) * 0.21f;

        root = AsuraLook.Joint(RootName, transform, Vector3.zero, Quaternion.identity);
        root.localScale = Vector3.one * s;
        heart = AsuraLook.Joint("Heart", root, new Vector3(0f, 1.6f, 0f), Quaternion.Euler(0f, 0f, 6f));
        heartRenderer = AsuraLook.Part("Heart skin", heart, AsuraLook.Lumpy("node heart", HeartScale, 0.2f, 9.1f, HeartShape), null, Vector3.zero, Quaternion.identity, true);

        slits = new MeshRenderer[3];
        skins = new MeshRenderer[4];
        skins[0] = heartRenderer;
        for (int k = 0; k < 3; k++)
        {
            float a = k * 2.1f + 0.4f;
            var line = new Vector3[7];
            var lips = new Vector3[7];
            for (int i = 0; i < 7; i++)
            {
                float y = -0.65f + 1.3f * i / 6f;
                Vector3 d = new Vector3(Mathf.Cos(a + y * 0.3f), y, Mathf.Sin(a + y * 0.3f));
                lips[i] = AsuraLook.OnSurface(d, HeartScale, 0.2f, 9.1f, HeartShape, 0f);
                line[i] = AsuraLook.OnSurface(d, HeartScale, 0.2f, 9.1f, HeartShape, 0.035f);
            }
            skins[k + 1] = AsuraLook.Part("Slit lips", heart, AsuraLook.Tube("node lips " + k, lips, t => 0.02f + 0.07f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t)), 12, 7), null, Vector3.zero, Quaternion.identity);
            slits[k] = AsuraLook.Part("Glow slit", heart, AsuraLook.Tube("node slit " + k, line, t => 0.008f + 0.035f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t)), 12, 6), null, Vector3.zero, Quaternion.identity);
        }

        var claw = AsuraLook.Tube("node root", new[]
        {
            new Vector3(0f, 0.05f, 2.75f), new Vector3(0f, 0.75f, 2.45f), new Vector3(0f, 2.1f, 1.85f), new Vector3(0f, 3.25f, 1.05f), new Vector3(0f, 3.85f, 0.45f), new Vector3(0f, 3.95f, 0.12f)
        }, t => Mathf.Lerp(0.22f, 0.04f, t) * (1f + 0.2f * Mathf.Sin(t * 26f)), 26, 8);
        var toe = AsuraLook.Tube("node toe", new[] { Vector3.zero, new Vector3(0.25f, 0.06f, 0.35f), new Vector3(0.45f, 0f, 0.75f) }, t => Mathf.Lerp(0.12f, 0.02f, t), 8, 6);
        bones = new MeshRenderer[15];
        for (int k = 0; k < 5; k++)
        {
            var yaw = Quaternion.Euler(0f, k * 72f + 10f * Mathf.Sin(k * 3.1f), 0f);
            bones[k * 3] = AsuraLook.Part("Root claw", root, claw, null, Vector3.zero, yaw, true);
            Vector3 foot = yaw * new Vector3(0f, 0.05f, 2.7f);
            bones[k * 3 + 1] = AsuraLook.Part("Root toe", root, toe, null, foot, yaw * Quaternion.Euler(0f, 30f, 0f));
            bones[k * 3 + 2] = AsuraLook.Part("Root toe", root, toe, null, foot, yaw * Quaternion.Euler(0f, -95f, 0f));
        }
        beacon = AsuraLook.Bead("Link beacon", root, null, new Vector3(0f, 4.02f, 0f), 0.32f);

        // None of these move on their own: fold each set into one renderer (15 roots, 3 lips, 3 slits).
        bones = new[] { Fold("node roots", bones, root, true) };
        slits = new[] { Fold("node slits", slits, heart, false) };
        var lipParts = new MeshRenderer[3];
        System.Array.Copy(skins, 1, lipParts, 0, 3);
        skins = new[] { heartRenderer, Fold("node lips", lipParts, heart, false) };
        ApplyPalette();
        Tick(0f);
    }

    static MeshRenderer Fold(string key, MeshRenderer[] parts, Transform parent, bool shadows)
    {
        var mesh = AsuraLook.Merged(key, new System.Collections.Generic.List<MeshRenderer>(parts), parent);
        foreach (var p in parts) Destroy(p.gameObject);
        return AsuraLook.Part(key, parent, mesh, null, Vector3.zero, Quaternion.identity, shadows);
    }

    void ApplyPalette()
    {
        CreaturePolarity polarity = node.home != null ? node.home.Polarity : node.Polarity;
        if (polarity == shownPolarity && node.IsDead == shownDead) return;
        shownPolarity = polarity;
        shownDead = node.IsDead;
        var p = AsuraLook.For(polarity, shownDead);
        heartRenderer.sharedMaterial = p.Skin;
        for (int i = 1; i < skins.Length; i++) skins[i].sharedMaterial = p.Flesh;
        foreach (var b in bones) b.sharedMaterial = p.Bone;
        foreach (var g in slits) g.sharedMaterial = p.Glow;
        beacon.sharedMaterial = p.Glow;
    }

    void Update() => Tick(Time.deltaTime);

    void Tick(float dt)
    {
        if (heartRenderer == null) return;
        if (primed && (!heartRenderer.isVisible || CreatureSimulation.IsDistanceDormant(node))) return;
        primed = true;
        ApplyPalette();
        clock += dt;

        float hurt = Mathf.Clamp01(node.Pressure / 12f);
        bool cut = node.state == AsuraLinkState.Disconnected;
        bool forming = node.state == AsuraLinkState.Forming;
        float rate = (cut ? 0.5f : 0.9f) + 1.8f * hurt;
        beat = Mathf.Repeat(beat + dt * rate, 1f);
        // Double thump: a strong beat, then a softer echo.
        float thump = Mathf.Exp(-beat * 14f) + 0.5f * Mathf.Exp(-Mathf.Abs(beat - 0.22f) * 22f);
        float targetSize = forming ? Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(node.Formation / 6f)) : node.IsDead ? 0.8f : 1f;
        size = Mathf.MoveTowards(size, targetSize, dt * 0.5f);
        float strength = (node.IsDead ? 0f : cut ? 0.35f : 1f) * (1f + 0.5f * hurt);
        float swell = 1f + 0.07f * thump * strength;
        heart.localScale = new Vector3(swell, 1f + 0.05f * thump * strength, swell) * size;

        Color glow = AsuraLook.For(shownPolarity, false).GlowColor;
        float light = node.IsDead ? 0f : (cut ? 0.15f : forming ? 0.4f : 0.55f) + 0.7f * thump * strength;
        Color c = Color.Lerp(glow * light, new Color(3f, 0.4f, 0.2f) * light, hurt * 0.5f);
        glowBlock.SetColor(ColorId, c);
        glowBlock.SetColor(BaseColorId, c);
        foreach (var g in slits) g.SetPropertyBlock(glowBlock);
        bool linked = node.Connected && !cut && !node.IsDead;
        beacon.enabled = linked || node.Permanent;
        Color b = glow * (0.8f + 0.4f * Mathf.Sin(clock * 2f));
        glowBlock.SetColor(ColorId, b);
        glowBlock.SetColor(BaseColorId, b);
        beacon.SetPropertyBlock(glowBlock);

        block.SetVector(CenterId, transform.position - Vector3.up * 3f * root.lossyScale.y);   // below ground: level bands, no blots
        block.SetFloat(ActivityId, node.IsDead ? 0f : hurt);
        foreach (var skin in skins) skin.SetPropertyBlock(block);   // membrane needs a block (see AsuraBody)
    }
}
