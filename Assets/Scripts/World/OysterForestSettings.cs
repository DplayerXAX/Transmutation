using UnityEngine;

[CreateAssetMenu(menuName="World/Oyster Forest Settings")]
public sealed class OysterForestSettings : ScriptableObject
{
    static OysterForestSettings fallback, cached;
    public static OysterForestSettings Current { get { if(!cached)cached=Resources.Load<OysterForestSettings>("OysterForestSettings");return cached ? cached : (fallback ? fallback : fallback=CreateInstance<OysterForestSettings>()); } }
    [Header("Initial layer tilt (degrees)")]
    [Range(0,1)] public float horizontalTreeFraction=.40f;
    [Range(0,.1f)] public float steepTreeFraction=.025f;
    [Range(0,35)] public float ordinaryMaxTilt=18;
    [Range(0,20)] public float middleMaxTilt=15;
    [Range(35,45)] public float rareMaxTilt=45;
    [Header("Height distribution (fractions of tallest)")]
    [Range(0,.3f)] public float smallestFraction=.15f;
    [Range(0,.7f)] public float shorterFraction=.35f;
    [Range(0,.3f)] public float tallFraction=.10f;
    [Header("Sparse trees with thick stalks")]
    [Min(0)] public int thickStalkCount=6;
    [Min(1)] public float thickStalkMultiplier=6f;
    [Tooltip("Fraction of trees nearest the densest grove core eligible for thick stalks.")]
    [Range(.1f,.8f)] public float thickInteriorFraction=.5f;
    [Min(5)] public float thickInteriorProbeRadius=30;
    [Min(5)] public float thickInteriorMaxDistance=45;
    [Range(3,8)] public int thickInteriorRequiredSectors=6;
    [Min(0)] public float thickTreeSeparation=12;
    [Range(.5f,1)] public float thickMinimumSourceHeightFraction=.70f;
    [Range(1.05f,1.5f)] public float thickHeightMultiplier=1.20f;
    [Range(1,3)] public float thickCrownMultiplier=1.6f;
    [Header("Dense trees with narrow crowns")]
    [Min(0)] public int narrowCrownCount=9;
    [Range(.15f,1)] public float narrowCrownMultiplier=.60f;
    [Min(1)] public float neighbourhoodRadius=10;
    [Header("Load and permanent bending")]
    public bool solidCaps=true;
    public bool allowCollapse=true;
    [Range(0,70)] public float maximumTilt=70;
    [Min(0)] public float minimumFlexibleRadius=.8f;
    [Range(0,1)] public float minimumFlexibleLayerScale=.5f;
    [Tooltip("Torque below this threshold does not produce permanent bending (N m).")]
    [Min(0)] public float yieldTorque=.6f;
    [Tooltip("Degrees per second per N m above the yield torque.")]
    [Min(0)] public float bendCompliance=.35f;
    [Range(.1f,20)] public float maximumBendSpeed=7;
    [Tooltip("Top caps yield faster than intermediate layers under the same torque.")]
    [Range(1,4)] public float topLayerBendMultiplier=1.8f;
    [Range(0,1)] public float contactFriction=.65f;

    public static float Noise(int seed) { uint x=unchecked((uint)seed);x^=x>>16;x*=0x7feb352du;x^=x>>15;x*=0x846ca68bu;x^=x>>16;return (x&0xffffff)/16777216f; }
    public float Tilt(int variant,int layer,int layers)
    {
        float tree=Noise(variant+109);
        if(tree<horizontalTreeFraction)return 0;
        float sign=Noise(variant*31+layer*19+9)<.5f?-1:1;
        if(tree>1-steepTreeFraction && layer==layers-1)return sign*Mathf.Lerp(36,rareMaxTilt,Noise(variant+56));
        float maxTilt=layer==layers-1?ordinaryMaxTilt:Mathf.Min(20,middleMaxTilt,ordinaryMaxTilt);
        return sign*maxTilt*Mathf.Pow(Noise(variant*17+layer*43+6),1.4f);
    }
}
