using System.Collections.Generic;
using UnityEngine;
using static MergeProperty;

// Passive motion for the second set of sources. The normal controller still owns
// input, view, capture and gravity. Steer replaces only its ordinary steering pass.
public sealed class MergeMotion : MonoBehaviour
{
    PlayerMergeController merge;
    SmoothFirstPersonController Player => merge.Player;
    Rigidbody body;
    CapsuleCollider capsule;
    readonly List<LuminosityReading> readings = new();
    readonly HashSet<Rigidbody> affected = new();
    readonly Collider[] hits = new Collider[96];
    MergeDecor[] crystals;
    Light[] lights;
    Vector3 home, launch, anchor, attraction, flock, wallPoint, normal = Vector3.up;
    float homeAt, breathAt, nextSense, tetherUntil, surfaceUntil, ignoreUntil, temperature;
    bool returning, lastFloor, attached, contact, surfaceJump;
    LineRenderer tether;
    Material cord;
    public float Size { get; private set; } = 1;
    public bool SurfaceEnabled => merge.Has(SurfaceGravity);
    public bool OnSurface => SurfaceEnabled && normal.y < 0.707f;
    bool HomingNow => merge.Has(Homing) && Mathf.Repeat(Time.time-homeAt,6) > 4.4f;
    public bool ControlsSpeed => OnSurface || merge.Has(Frictionless) || attraction.sqrMagnitude > 0.01f ||
        HomingNow || flock.sqrMagnitude > 0.01f || (tether && tether.enabled) || returning ||
        (Breath >= 2.8f && Breath < 3.5f);
    public float Breath => merge.Has(Respiration) ? Mathf.Repeat(Time.time - breathAt, 4) : 0;
    float WeightScale => merge.Has(Weight) ? merge.Settings.gravity : 1;
    Vector3 Forward => Player.PlayerCamera ? Player.PlayerCamera.transform.forward : transform.forward;

    void Awake()
    {
        merge = GetComponent<PlayerMergeController>();
        body = GetComponent<Rigidbody>();
        capsule = GetComponent<CapsuleCollider>();
        launch = body.position;
    }

    public void Acquired(MergeProperty p)
    {
        nextSense = 0;
        if (p == Homing) { home = body.position; homeAt = Time.time; }
        if (p == Return) { launch = body.position; returning = false; }
        if (p == Respiration) breathAt = Time.time;
        if (p == Phototaxis)
        {
            lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            crystals = FindObjectsByType<MergeDecor>(FindObjectsSortMode.None);
        }
        if (p == Expansion) temperature = 0.35f;
        if (p == Anchoring) tetherUntil = 0;
    }

    public void Lost(MergeProperty p)
    {
        if (p == SurfaceGravity) ResetSurface();
        if (p == Anchoring) Release();
        if (p == Phototaxis)
        {
            attraction = Vector3.zero;
            readings.Clear();
            lights = null;
            crystals = null;
        }
        if (p == Flocking) flock = Vector3.zero;
        if (p == Return) returning = false;
        if (p == Expansion) Resize(1);
    }

    public void Suspend()
    {
        Release();
        ResetSurface();
        launch = body.position;
        returning = false;
    }

    void ResetSurface()
    {
        if (normal.y < 0.707f && !body.isKinematic) body.useGravity = true;
        normal = Vector3.up;
        contact = attached = surfaceJump = false;
    }

    public void Surface(Vector3 n, Vector3 point)
    {
        if (Time.time < ignoreUntil) return;
        if (n.y >= 0.707f) return;
        if (OnSurface && Vector3.Dot(normal,n) < 0.3f) attached = false;
        normal = n;
        wallPoint = point;
        contact = true;
    }

    public void JumpOff()
    {
        if (attached) surfaceJump = true;
    }

    void Crawl(Vector3 wish, float speed)
    {
        Vector3 tangent = Vector3.ProjectOnPlane(wish, normal);
        if (Mathf.Abs(normal.y) < 0.7f)
        {
            // Driving into a wall becomes upward travel. Backing out goes down.
            tangent += Vector3.ProjectOnPlane(Vector3.up,normal).normalized * -Vector3.Dot(wish,normal);
        }
        Vector3 v = body.linearVelocity;
        Vector3 lateral = Vector3.MoveTowards(Vector3.ProjectOnPlane(v,normal),
            Vector3.ClampMagnitude(tangent,1)*speed, (attached ? 42 : 12)*Time.fixedDeltaTime);
        body.useGravity = false;
        body.linearVelocity = lateral + normal*Vector3.Dot(v,normal);
        body.AddForce(-normal * Physics.gravity.magnitude * WeightScale, ForceMode.Acceleration);
    }

    public bool Steer(Vector3 wish, float speed)
    {
        if (!ControlsSpeed || Player.WearingSkateShoes || body.isKinematic || Player.Climbing || Player.Restricted) return false;
        if (OnSurface) { Crawl(wish,speed); return true; }
        bool ice = merge.Has(Frictionless);
        body.useGravity = true;
        Vector3 v = body.linearVelocity;
        Vector3 flat = Vector3.ProjectOnPlane(v, Vector3.up);
        float dt = Time.fixedDeltaTime;
        if (ice)
        {
            flat += Vector3.ClampMagnitude(wish,1)*dt*10;
            if (Player.Grounded && Player.CastGround(out var h))
                flat += Vector3.ProjectOnPlane(Physics.gravity,h.normal)*dt*WeightScale;
            flat.y = 0;
            flat = Vector3.ClampMagnitude(flat * Mathf.Exp(-0.065f*dt), 19);
        }
        else
        {
            // External pulls can overcome passive braking. Deliberate steering is stronger.
            float accel = wish.sqrMagnitude > 0.01f ? (Player.Grounded ? 27 : 12) : (Player.Grounded ? 5 : 0.6f);
            flat = Vector3.MoveTowards(flat,Vector3.ClampMagnitude(wish,1)*speed,dt*accel);
        }
        body.linearVelocity = flat + Vector3.up*v.y;
        return true;
    }

    public void Step(bool floor)
    {
        float now = Time.time;
        if (OnSurface && floor && !contact && now >= ignoreUntil) ResetSurface();
        if (OnSurface)
        {
            if (contact)
            {
                surfaceUntil = now + 0.09f;
                if (!attached) merge.View.Land(wallPoint, Mathf.Abs(Vector3.Dot(body.linearVelocity,normal)));
                if ((!attached && merge.Has(Elasticity)) || surfaceJump)
                {
                    float speed = surfaceJump ? 11 : merge.Settings.launch;
                    body.linearVelocity = Vector3.ProjectOnPlane(body.linearVelocity,normal) + normal*speed;
                    ignoreUntil = now + 0.16f;
                }
                attached = true;
            }
            else if (now > surfaceUntil) attached = false;
        }
        surfaceJump = contact = false;

        bool ground = OnSurface ? attached : floor || (Player.Grounded && body.linearVelocity.y <= 0.1f);
        if (ground || lastFloor) { launch = body.position; returning = false; }
        lastFloor = ground;
        if (merge.Order.Count == 0) return;
        if (now >= nextSense)
        {
            nextSense = now + 0.12f;
            if (merge.Has(Phototaxis)) SenseLight();
            if (merge.Has(Flocking) || merge.Has(Expansion)) SenseLife();
        }

        Vector3 pull = attraction + flock;
        if (HomingNow)
            pull += Vector3.ClampMagnitude((home-body.position)*6-body.linearVelocity*1.5f,32);
        if (merge.Has(Return) && !ground)
        {
            Vector3 back = Vector3.ProjectOnPlane(launch-body.position,normal);
            if (back.magnitude >= 4) returning = true;
            if (returning) pull += Vector3.ClampMagnitude(back*8-Vector3.ProjectOnPlane(body.linearVelocity,normal)*2,40);
        }
        if (merge.Has(Anchoring)) pull += TetherForce();
        if (merge.Has(Respiration) || merge.Has(Theft)) Exchange();
        if (merge.Has(Expansion)) Resize(Mathf.MoveTowards(Size, 1+temperature*0.65f, Time.fixedDeltaTime*0.32f));
        if (pull.sqrMagnitude > 0.01f)
        {
            // Limit sustained drift without clipping unrelated launch impulses.
            Vector3 axis = pull.normalized;
            float limit = Mathf.Max(0, (15-Vector3.Dot(body.linearVelocity,axis))/Time.fixedDeltaTime);
            body.AddForce(axis*Mathf.Min(pull.magnitude/WeightScale,limit), ForceMode.Acceleration);
        }
    }

    void SenseLight()
    {
        Vector3 pos = body.position;
        Vector3 sum = Vector3.zero;
        void Add(Vector3 target, float power)
        {
            Vector3 delta = target-pos;
            float d = delta.magnitude;
            if (d < 0.45f || d > 18 || Physics.Raycast(pos,delta/d,d-0.35f,Player.GroundLayers,QueryTriggerInteraction.Ignore)) return;
            sum += delta/d * power * Mathf.Clamp01((18-d)/12) * Mathf.Clamp01(d-0.45f);
        }
        foreach (var l in lights)
            if (l && l.isActiveAndEnabled && l.gameObject.scene == gameObject.scene &&
                l.type == LightType.Point && !l.transform.IsChildOf(transform.root))
                Add(l.transform.position, Mathf.Min(55, l.intensity*8));
        foreach (var c in crystals)
            if (c && c.gameObject.scene == gameObject.scene && c.property == Resonance)
                Add(c.GetComponent<Collider>().bounds.center, 22);
        LuminosityQuery.Nearby(gameObject.scene,pos,18,0,transform,LuminosityQuery.DefaultObstructionMask,readings);
        foreach (var r in readings)
            if (!r.Source.StatRoot.IsChildOf(transform.root))
                Add(r.Source.EmissionPosition,Mathf.Min(55,r.PerceivedBrightness*14));
        sum = Vector3.ClampMagnitude(sum,60);
        attraction = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(sum,Vector3.up),20) + Vector3.up*sum.y;
    }

    static bool Free(Creature c) => c && c.IsAvailableForPerception && c.SimulationEnabled && !c.IsCarried &&
        !c.IsWorn && !c.IsBubbleCaptured && c.IsInPhysicalWorld && !(c.TryGetComponent<WebCapture>(out var web) && web.IsCaptured);

    void SenseLife()
    {
        float heat = 0;
        Vector3 group = Vector3.zero;
        int count = 0;
        foreach (var c in CreatureRegistry.All)
        {
            if (!c || c.gameObject.scene != gameObject.scene) continue;
            Vector3 delta = c.transform.position-body.position;
            if (delta.sqrMagnitude > 225 || !Free(c)) continue;
            if (c.Heat > 0) heat = Mathf.Max(heat, Mathf.Clamp01(c.Heat/30)*Mathf.Clamp01(1-delta.magnitude/8));
            if (!merge.Has(Flocking) || !c.TryGetComponent<Rigidbody>(out var rb) || rb.isKinematic ||
                rb.linearVelocity.sqrMagnitude < 0.5f) continue;
            group += Vector3.ClampMagnitude(rb.linearVelocity,8) + Vector3.ClampMagnitude(delta,6);
            count++;
        }
        temperature = Mathf.MoveTowards(temperature, heat, heat > temperature ? 0.12f : 0.035f);
        if (!merge.Has(Flocking)) return;
        flock = count == 0 ? Vector3.zero : Vector3.ClampMagnitude((group/count-body.linearVelocity)*3,25);
        if (count > 0 && group.y/count > 1) flock.y += Physics.gravity.magnitude;
    }

    void Resize(float size)
    {
        if (!capsule || Mathf.Approximately(size,Size)) return;
        float ratio = size / Size;
        Vector3 scale = transform.localScale * ratio;
        float height = capsule.height*scale.y;
        float radius = capsule.radius*scale.x;
        Vector3 pos = body.position + Vector3.up * (capsule.height*(scale.y-transform.localScale.y)*0.5f);
        Vector3 span = Vector3.up*Mathf.Max(0,height*0.5f-radius);
        if (size > Size && Physics.CheckCapsule(pos-span+Vector3.up*0.04f,pos+span,radius*0.97f,
            Player.GroundLayers,QueryTriggerInteraction.Ignore)) return;
        transform.localScale = scale;
        body.position = pos;
        Size = size;
    }

    void Exchange()
    {
        float phase = Breath;
        bool exhale = phase >= 2.8f && phase < 3.25f;
        bool inhale = phase > 0 && phase < 2.8f;
        if (exhale) body.AddForce(-Forward*27/WeightScale, ForceMode.Acceleration);
        int n = Physics.OverlapSphereNonAlloc(body.position,8,hits,~0,QueryTriggerInteraction.Ignore);
        affected.Clear();
        for (int i=0;i<n;i++)
        {
            var rb = hits[i].attachedRigidbody;
            if (!rb || rb == body || rb.isKinematic || !affected.Add(rb) || rb.transform.IsChildOf(transform.root)) continue;
            var c = rb.GetComponentInParent<Creature>();
            if (c && (!Free(c) || !c.CanBeCarried)) continue;
            Vector3 d = rb.worldCenterOfMass-body.position;
            float distance = d.magnitude;
            if (distance < 0.1f || distance > 8 || Physics.Raycast(body.position,d/distance,distance-0.45f,
                Player.GroundLayers,QueryTriggerInteraction.Ignore)) continue;
            float inward = (c && merge.Has(Theft) ? 20 : 0) + (inhale ? 16 : 0);
            if (c && c.TryGetComponent<IWindResistant>(out var w)) inward *= 1-Mathf.Clamp01(w.WindResistance);
            Vector3 force = -d.normalized*inward;
            if (exhale && Vector3.Dot(d.normalized,Forward)>0.48f) force += Forward*65;
            rb.AddForce(force*Mathf.Clamp01((8-distance)/4), ForceMode.Acceleration);
        }
    }

    Vector3 TetherForce()
    {
        if (Time.time > tetherUntil)
        {
            if (tether && tether.enabled) { Release(); return Vector3.zero; }
            Vector3 dir = (Forward + Vector3.up*0.6f).normalized;
            if (!Physics.Raycast(body.position,dir,out var hit,9,Player.GroundLayers,QueryTriggerInteraction.Ignore) &&
                !Physics.Raycast(body.position,Vector3.up,out hit,9,Player.GroundLayers,QueryTriggerInteraction.Ignore) &&
                !Physics.Raycast(body.position,Vector3.down,out hit,7,Player.GroundLayers,QueryTriggerInteraction.Ignore))
                return Vector3.zero;
            if (!tether)
            {
                tether = new GameObject("Merged tendril").AddComponent<LineRenderer>();
                tether.transform.SetParent(transform,false);
                cord = new Material(Shader.Find("Sprites/Default"));
                tether.sharedMaterial = cord;
                tether.positionCount = 18;
                tether.startWidth = 0.12f;
                tether.endWidth = 0.035f;
                tether.startColor = new Color(0.39f,0.12f,0.6f);
                tether.endColor = new Color(1,0.65f,0.86f);
            }
            anchor = hit.point;
            tether.enabled = true;
            tetherUntil = Time.time + 2.3f;
        }
        if (!tether || !tether.enabled) return Vector3.zero;
        Vector3 delta = anchor-body.position;
        for (int i=0;i<tether.positionCount;i++)
        {
            float u = i/(tether.positionCount-1f);
            tether.SetPosition(i,body.position + delta*u + Vector3.down*(0.46f*Mathf.Sin(u*Mathf.PI)) +
                transform.right*(0.08f*Mathf.Sin(11*u+Time.time*6)*Mathf.Sin(u*Mathf.PI)));
        }
        return delta.normalized*Mathf.Clamp((delta.magnitude-2)*16-Vector3.Dot(body.linearVelocity,delta.normalized)*4,0,80);
    }

    void Release()
    {
        if (!tether || !tether.enabled) return;
        tether.enabled = false;
        tetherUntil = Time.time + 0.65f;
    }

    void OnDisable()
    {
        if (!body) return;
        Suspend();
        Resize(1);
    }

    void OnDestroy() { if (cord) Destroy(cord); }
}
