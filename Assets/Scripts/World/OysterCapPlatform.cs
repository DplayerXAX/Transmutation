using System.Collections.Generic;
using UnityEngine;

/// <summary>A supported, permanently yielding oyster layer. Torque is force times lever arm.</summary>
[RequireComponent(typeof(Rigidbody))]
public sealed class OysterCapPlatform : MonoBehaviour, IRideSurface
{
    public int SupportedBodyCount => contacts.Count;
    public float Radius { get; private set; }
    public bool Flexible { get; private set; }
    public float CurrentTilt => Vector3.Angle(currentNormal,Vector3.up);
    public float AccumulatedBend { get; private set; }
    public bool TopLayer { get; private set; }
    Rigidbody body;
    Quaternion restRotation;
    Vector3 restNormal,currentNormal, angularVelocity;
    readonly Dictionary<Rigidbody,Vector3> contacts=new Dictionary<Rigidbody,Vector3>();
    readonly List<Rigidbody> stale=new List<Rigidbody>();
    public void Initialize(float radius,bool flexible,Vector3 normal,bool topLayer=false)
    {
        Radius=radius;Flexible=flexible;TopLayer=topLayer;restRotation=transform.rotation;
        restNormal=currentNormal=normal.normalized;
        body=GetComponent<Rigidbody>();body.isKinematic=true;body.useGravity=false;
        body.interpolation=RigidbodyInterpolation.Interpolate;
    }
    public bool Supports(Collider collider) => collider && collider.attachedRigidbody==body;
    public Vector3 VelocityAt(Vector3 pointWS) => Vector3.Cross(angularVelocity,pointWS-body.position);
    void OnCollisionEnter(Collision collision) => Record(collision);
    void OnCollisionStay(Collision collision) => Record(collision);
    void OnCollisionExit(Collision collision) { if(collision.rigidbody)contacts.Remove(collision.rigidbody); }
    void OnDisable() { contacts.Clear();angularVelocity=Vector3.zero;loaded.Remove(this); }
    void Record(Collision collision)
    {
        var other=collision.rigidbody;
        if(!other || other.isKinematic)return;
        Vector3 point=Vector3.zero;int n=0;
        for(int i=0;i<collision.contactCount;i++){
            var contact=collision.GetContact(i);
            // Only weight on the upper face, not a body pushing the underside or brushing an edge.
            if(Vector3.Dot(other.worldCenterOfMass-contact.point,Vector3.up)<=0)continue;
            point+=contact.point;n++;
        }
        if(n>0){contacts[other]=transform.InverseTransformPoint(point/n);if(Flexible)Load();}
    }

    // Only caps with weight on them are stepped, by one shared driver. Thousands of forest caps each running their
    // own FixedUpdate cost several ms a frame in Scene_World while almost all of them carry nothing (2026-12-11).
    static readonly HashSet<OysterCapPlatform> loaded=new HashSet<OysterCapPlatform>();
    static readonly List<OysterCapPlatform> stepping=new List<OysterCapPlatform>();
    static Driver driver;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetLoaded(){loaded.Clear();stepping.Clear();driver=null;}
    void Load()
    {
        loaded.Add(this);
        if(driver)return;
        var go=new GameObject("Oyster cap driver (runtime)"){hideFlags=HideFlags.DontSave|HideFlags.HideInHierarchy};
        driver=go.AddComponent<Driver>();
    }
    sealed class Driver : MonoBehaviour
    {
        void FixedUpdate()
        {
            stepping.Clear();stepping.AddRange(loaded);
            float dt=Time.fixedDeltaTime;
            foreach(var cap in stepping)
            {
                if(!cap || !cap.isActiveAndEnabled){loaded.Remove(cap);continue;}
                cap.Step(dt);
                // Unloaded and settled: angularVelocity is zero again, so it can drop out until weight returns.
                if(cap.contacts.Count==0)loaded.Remove(cap);
            }
        }
        void OnDestroy(){if(driver==this)driver=null;}
    }
    public void Step(float dt)
    {
        angularVelocity=Vector3.zero;
        if(!Flexible || !OysterForestSettings.Current.allowCollapse)return;
        Vector3 torque=Vector3.zero;stale.Clear();
        foreach(var pair in contacts){
            if(!pair.Key || !pair.Key.gameObject.activeInHierarchy || pair.Key.isKinematic){stale.Add(pair.Key);continue;}
            torque+=Vector3.Cross(transform.TransformPoint(pair.Value)-body.position,Physics.gravity*pair.Key.mass);
        }
        foreach(var key in stale)contacts.Remove(key);
        AdvanceTorque(torque,dt);
    }
    /// <summary>Useful for controlled load verification. force is in newtons, point in world space.</summary>
    public void ApplyLoad(Vector3 point,Vector3 force,float duration) => AdvanceTorque(Vector3.Cross(point-transform.position,force),duration);
    void AdvanceTorque(Vector3 torque,float dt)
    {
        var s=OysterForestSettings.Current;
        if(!Flexible || !s.allowCollapse || dt<=0)return;
        torque=Vector3.ProjectOnPlane(torque,Vector3.up);
        float magnitude=torque.magnitude;
        if(magnitude<=s.yieldTorque)return;
        float step=Mathf.Min(s.maximumBendSpeed,(magnitude-s.yieldTorque)*s.bendCompliance)*dt*(TopLayer?s.topLayerBendMultiplier:1);
        Vector3 next=(Quaternion.AngleAxis(step,torque/magnitude)*currentNormal).normalized;
        float limit=Mathf.Clamp(s.maximumTilt,0,70);
        float angle=Vector3.Angle(Vector3.up,next);
        if(angle>limit)next=Vector3.Slerp(Vector3.up,next,limit/Mathf.Max(angle,.001f)).normalized;
        Quaternion delta=Quaternion.FromToRotation(currentNormal,next);
        delta.ToAngleAxis(out float degrees,out Vector3 axis);
        angularVelocity=axis*(degrees*Mathf.Deg2Rad/Mathf.Max(dt,.0001f));
        AccumulatedBend+=Vector3.Angle(currentNormal,next);
        currentNormal=next;
        body.MoveRotation(Quaternion.FromToRotation(restNormal,currentNormal)*restRotation);
    }
}
