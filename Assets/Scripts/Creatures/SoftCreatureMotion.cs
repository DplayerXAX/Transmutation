using UnityEngine;

/// <summary>Visual-only procedural motion. Never changes the creature's physics or movement ownership.</summary>
[DisallowMultipleComponent]
public sealed class SoftCreatureMotion : MonoBehaviour
{
    public bool manta;
    [Range(0,2)] public float animationAmount=1;
    [Min(.1f)] public float travelSpeed=1.8f;
    public float Clock { get; private set; }
    public float Travel { get; private set; }
    Creature creature; Rigidbody body; WebCapture web; Renderer skin;
    MaterialPropertyBlock properties;
    static readonly int ClockId=Shader.PropertyToID("_MotionClock"),AmountId=Shader.PropertyToID("_MotionAmount"),TravelId=Shader.PropertyToID("_Travel");
    void Awake(){creature=GetComponentInParent<Creature>();body=GetComponentInParent<Rigidbody>();web=creature?creature.GetComponent<WebCapture>():null;skin=GetComponent<Renderer>();properties=new MaterialPropertyBlock();Clock=Mathf.Repeat(GetInstanceID()*.618034f,6.28f);}
    void LateUpdate(){Step(Time.deltaTime);}
    public void Step(float deltaTime)
    {
        if(!skin || !creature)return;
        bool alive=creature.SimulationEnabled && !creature.IsDead && !creature.IsConsumptionPending;
        if(!alive && !creature.IsDead)return;
        if(alive)Clock+=Mathf.Max(0,deltaTime);
        bool free=alive && !creature.IsCarried && !creature.IsWorn && !creature.IsBubbleCaptured && !(web && web.IsCaptured);
        float speed=body?Vector3.ProjectOnPlane(body.linearVelocity,transform.up).magnitude:0;
        float target=free?(manta?1:Mathf.Clamp01(speed/Mathf.Max(.1f,travelSpeed))):0;
        Travel=Mathf.MoveTowards(Travel,target,deltaTime*4);
        skin.GetPropertyBlock(properties);properties.SetFloat(ClockId,Clock);properties.SetFloat(AmountId,creature.IsDead?0:animationAmount);properties.SetFloat(TravelId,Travel);skin.SetPropertyBlock(properties);
    }
}
