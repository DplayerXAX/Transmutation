using System.Collections.Generic;
using UnityEngine;

// Presentation is read-only with respect to the queue and movement.
[DefaultExecutionOrder(500)]
public sealed class MergeView : MonoBehaviour
{
    PlayerMergeController merge;
    MergeSettings Settings => merge.Settings;
    Camera eyes, orbit;
    MeshRenderer capsule;
    bool previouslyHidden;
    const float ShotSeconds = 5f;
    GameObject head;
    Material skin;
    readonly Dictionary<Renderer, Material> original = new();
    float revealAt = -10, changeAt = -10, impactAt = -10, waveAt = -10;
    float strength;
    bool seen, showing;
    AudioSource impact;
    AudioClip glass;
    Vector3 origin;
    MergeOverlay overlay;
    readonly Vector4[] patterns = new Vector4[5];

    void Awake()
    {
        merge = GetComponent<PlayerMergeController>();
        overlay = gameObject.AddComponent<MergeOverlay>();
        skin = new Material(Resources.Load<Shader>("MergeSkin"));
        impact = gameObject.AddComponent<AudioSource>();
        impact.playOnAwake = false;
        glass = MakeGlassImpact();
    }

    // A short non-musical glass impact with inharmonic decays and a noise transient.
    static AudioClip MakeGlassImpact()
    {
        const int rate = 44100;
        var samples = new float[rate / 2];
        var noise = new System.Random(73);
        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i / rate;
            samples[i] = (float)(noise.NextDouble() - 0.5) * Mathf.Exp(-185*t) +
                (0.31f*Mathf.Sin(7693*t) + 0.19f*Mathf.Sin(13840*t) + 0.13f*Mathf.Sin(21763*t)) * Mathf.Exp(-14*t);
        }
        var clip = AudioClip.Create("Crystal contact", samples.Length, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    public void Inserted(MergeProperty property, int old)
    {
        overlay.Inserted(old);
        if (old >= 0) return;
        if (!orbit) changeAt = Time.time;
        if (!seen && Settings.reveal) Replay();
        seen = true;
    }

    public void Removed(MergeProperty property) => overlay.Removed(property);
    public void Replay() => revealAt = changeAt = Time.time;

    public void Land(Vector3 point, float speed)
    {
        impactAt = Time.time;
        overlay.Impact();
        if (!merge.Has(MergeProperty.Resonance)) return;
        waveAt = Time.time;
        strength = Mathf.Lerp(0.23f, 1, Mathf.Clamp01(speed / 32));
        origin = point;
        if (Settings.sound) impact.PlayOneShot(glass, strength * 0.65f);
    }

    void LateUpdate()
    {
        if (!eyes) eyes = merge.Player.PlayerCamera;
        float phase = (Time.time - waveAt) / Settings.duration;
        if (phase < 1 && Settings.merging)
        {
            float r = phase * Settings.radius * Mathf.Lerp(0.55f, 1, strength);
            Shader.SetGlobalVector("_MergeWave", new Vector4(origin.x, origin.y, origin.z, r));
            Shader.SetGlobalFloat("_MergeStrength", strength * Mathf.Clamp01(4*(1-phase)));
        }
        else Shader.SetGlobalFloat("_MergeStrength", 0);

        bool show = Settings.skin && merge.Order.Count != 0;
        if (show && !showing)
        {
            var anatomy = transform.root.GetComponentInChildren<FirstPersonBody>();
            if (anatomy)
                foreach (var part in anatomy.MergeSkin)
                {
                    if (!part) continue;
                    original[part] = part.sharedMaterial;
                    part.sharedMaterial = skin;
                }
            showing = original.Count > 0;
        }
        else if (!show && showing) RestoreSkin();

        float Trait(MergeProperty p) => merge.Has(p) ? 1 : 0;
        skin.SetVector("_Traits", new Vector4(Trait(MergeProperty.Elasticity), Trait(MergeProperty.Buoyancy),
            Trait(MergeProperty.Adhesion), Trait(MergeProperty.Weight)));
        skin.SetFloat("_Crystal", Trait(MergeProperty.Resonance));
        int count = 0;
        for (int i = 0; i < merge.Order.Count; i++)
        {
            var p = merge.Order[i];
            if ((int)p < 5) continue;
            Color tint = MergeOverlay.Tint(p);
            patterns[count++] = new Vector4(tint.r,tint.g,tint.b,(int)p);
        }
        skin.SetVectorArray("_Patterns", patterns);
        skin.SetInt("_PatternCount", count);
        skin.SetFloat("_Flash", Mathf.Clamp01(1 - (Time.time - impactAt)*3));
        skin.SetVector("_Origin", transform.position);
        // Let the camera clear the shoulders before the transformation reaches the feet.
        float elapsed = Time.time - changeAt;
        float spread = Time.time - revealAt < ShotSeconds ? (elapsed - 0.55f) / 3.45f : elapsed / 0.35f;
        skin.SetFloat("_Spread", Mathf.Lerp(-0.18f, 1.26f, Mathf.Clamp01(spread)));
        UpdateCamera();
    }

    void UpdateCamera()
    {
        float t = (Time.time - revealAt) / ShotSeconds;
        if (!eyes || t >= 1 || !Settings.merging || !merge.Player.enabled || merge.Player.Restricted ||
            (!orbit && !eyes.enabled))
        {
            EndShot();
            return;
        }
        Vector3 centre = transform.position + Vector3.up*0.12f;
        Vector3 forward = Vector3.ProjectOnPlane(eyes.transform.forward, Vector3.up).normalized;
        Vector3 dir = (Quaternion.AngleAxis(Mathf.Lerp(58, 125, t), Vector3.up)*forward + Vector3.up*0.24f).normalized;
        float distance = Mathf.Clamp(1.48f / Mathf.Tan(eyes.fieldOfView * Mathf.Deg2Rad * 0.5f), 1.9f, 3.1f) * merge.Motion.Size;
        if (Physics.SphereCast(centre, 0.25f, dir, out var hit, distance, merge.Player.GroundLayers, QueryTriggerInteraction.Ignore))
            distance = hit.distance - 0.1f;
        if (distance < 1.65f || forward.sqrMagnitude < 0.5f) { EndShot(); return; }
        if (!orbit)
        {
            // The primitive on Player is just a debug hull. Leave the physical capsule and limbs alone.
            capsule = GetComponent<MeshRenderer>();
            if (capsule)
            {
                previouslyHidden = capsule.forceRenderingOff;
                capsule.forceRenderingOff = true;
            }
            orbit = new GameObject("Merge reveal").AddComponent<Camera>();
            orbit.CopyFrom(eyes);
            orbit.tag = "MainCamera";
            orbit.enabled = true;
            eyes.enabled = false;
            head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Merge reveal crown";
            head.GetComponent<Collider>().enabled = false;
            head.GetComponent<Renderer>().sharedMaterial = skin;
            head.transform.localScale = new Vector3(0.31f,0.38f,0.32f);
        }
        head.transform.position = eyes.transform.position - forward*0.09f;
        float blend = Mathf.SmoothStep(0,1,Mathf.Min(t,1-t)*6);
        head.SetActive(blend > 0.3f);
        orbit.transform.SetPositionAndRotation(Vector3.Lerp(eyes.transform.position,centre+dir*distance,blend),
            Quaternion.Slerp(eyes.transform.rotation,Quaternion.LookRotation(-dir),blend));
    }

    void EndShot()
    {
        revealAt = -10;
        if (capsule) capsule.forceRenderingOff = previouslyHidden;
        capsule = null;
        if (!orbit) return;
        if (eyes) eyes.enabled = true;
        orbit.enabled = false;
        Destroy(orbit.gameObject);
        Destroy(head);
        orbit = null;
    }

    void RestoreSkin()
    {
        foreach (var pair in original)
            if (pair.Key && pair.Key.sharedMaterial == skin) pair.Key.sharedMaterial = pair.Value;
        original.Clear();
        showing = false;
    }

    void OnDisable()
    {
        EndShot();
        RestoreSkin();
        Shader.SetGlobalFloat("_MergeStrength", 0);
    }

    void OnDestroy()
    {
        Destroy(skin);
        Destroy(glass);
    }
}
