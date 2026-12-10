using UnityEngine;

// sends the glow of the creatures under this object to the rock shader, so the lines show round them
public class CreatureGlow : MonoBehaviour
{
    const int Glows = 4;

    Creature[] creatures;
    Vector4[] glow = new Vector4[Glows];
    Vector4[] tint = new Vector4[Glows];

    void OnEnable()
    {
        creatures = GetComponentsInChildren<Creature>(true);
    }

    void LateUpdate()
    {
        int count = 0;
        for (int i = 0; i < creatures.Length && count < Glows; i++)
        {
            Creature c = creatures[i];
            if (c == null || !c.isActiveAndEnabled || c.Luminosity <= 0f) continue;

            // brighter creatures reach further, 0.5 about 3 m, 100 about 10 m
            float bright = Mathf.Log10(1f + c.Luminosity);
            Vector3 p = c.transform.position;
            Color color = ColorOf(c);
            glow[count] = new Vector4(p.x, p.y, p.z, 2.5f + 4f * bright);
            tint[count] = new Vector4(color.r, color.g, color.b, 0.5f + 0.5f * Mathf.Clamp01(bright * 0.5f));
            count++;
        }
        for (int i = count; i < Glows; i++)
        {
            glow[i] = Vector4.zero;
            tint[i] = Vector4.zero;
        }
        Send();
    }

    void OnDisable()
    {
        for (int i = 0; i < Glows; i++)
        {
            glow[i] = Vector4.zero;
            tint[i] = Vector4.zero;
        }
        Send();
    }

    void Send()
    {
        Shader.SetGlobalVectorArray("_glows", glow);
        Shader.SetGlobalVectorArray("_glowColors", tint);
    }

    static Color ColorOf(Creature c)
    {
        if (c is LightMoth) return new Color(0.72f, 0.45f, 1f);
        if (c is AfterglowPod) return new Color(0.5f, 1f, 0.62f);
        if (c is FlashBloom) return new Color(0.75f, 0.9f, 1f);
        return Color.white;
    }
}
