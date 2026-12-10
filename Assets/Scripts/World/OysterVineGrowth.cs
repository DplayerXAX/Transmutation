using System.Collections.Generic;
using UnityEngine;

/// <summary>Saved surface-following vine bundles; bridge anchors are restricted to the top neck.</summary>
[DisallowMultipleComponent]
public sealed class OysterVineGrowth : MonoBehaviour
{
    public Vector3 localFoot;
    public float height=10,stemRadius=.3f,width=1,bearing;
    public int variant,seed,layers=3;
    public bool giant,twined;
    [Range(1,3)] public int strands=2;
    [Range(0,4)] public int colorVariant;
    [Range(0,1)] public float strandThicknessVariation=.65f;
    [Range(.05f,.45f)] public float giantSecondaryScale=.24f;
    [HideInInspector] public bool bakedVisuals;
    [HideInInspector] public GameObject bakedBridge;
    [HideInInspector] public MeshFilter farVisual;
    [Range(0,1)] public float braidLooseness=.8f;
    [Range(.5f,5)] public float braidTurns=1.6f;
    [Range(.005f,.5f)] public float thickness=.026f;
    [Range(0,6)] public int branches=2;
    public OysterVineGrowth connection;
    [HideInInspector] public OysterVineGrowth[] incomingConnections=new OysterVineGrowth[0];
    [HideInInspector] public bool receivesConnection;
    public MeshFilter visual;
    Mesh runtimeMesh,bridgeMesh;
    GameObject runtimeBridge;
    float nextVisibilityCheck;
    readonly Dictionary<OysterVineGrowth,float> anchorParameters=new Dictionary<OysterVineGrowth,float>();
    public bool RuntimeBridgeVisible=>runtimeBridge&&runtimeBridge.activeInHierarchy;
    public int StrandCount=>(giant||twined)?Mathf.Clamp(strands,2,3):1;
    public void RefreshParameters()
    {
        anchorParameters.Clear();var p=GetComponent<OysterTreePlatforms>();if(!p)return;
        height=p.height;stemRadius=p.stemRadius;width=p.width;bearing=p.bearing;variant=p.variant;giant=p.giant;layers=p.layers;
    }
    void Start()
    {
        RefreshParameters();if(connection)connection.RefreshParameters();if(!visual)return;
        if(bakedVisuals){runtimeBridge=bakedBridge;RefreshBridgeVisibility();return;}
        runtimeMesh=BuildMesh(false,false);visual.sharedMesh=runtimeMesh;
        if(connection){
            runtimeBridge=new GameObject("Top-to-top vine bundle",typeof(MeshFilter),typeof(MeshRenderer));runtimeBridge.transform.SetParent(transform,false);
            bridgeMesh=BuildMesh(true);runtimeBridge.GetComponent<MeshFilter>().sharedMesh=bridgeMesh;
            var r=runtimeBridge.GetComponent<MeshRenderer>();r.sharedMaterial=visual.GetComponent<MeshRenderer>().sharedMaterial;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            var group=GetComponentInParent<LODGroup>(true);var lods=group.GetLODs();for(int i=0;i<lods.Length;i++){var list=new List<Renderer>(lods[i].renderers);list.Add(r);lods[i].renderers=list.ToArray();}group.SetLODs(lods);group.RecalculateBounds();
            RefreshBridgeVisibility();
        }
    }
    void RefreshBridgeVisibility(){if(runtimeBridge)runtimeBridge.SetActive(connection&&connection.gameObject.activeInHierarchy);}
    void OnEnable(){RefreshBridgeVisibility();}
    void OnDisable(){if(runtimeBridge)runtimeBridge.SetActive(false);}
    void LateUpdate(){if(!runtimeBridge||Time.unscaledTime<nextVisibilityCheck)return;nextVisibilityCheck=Time.unscaledTime+.2f;RefreshBridgeVisibility();}
    void OnDestroy(){if(runtimeMesh)Destroy(runtimeMesh);if(bridgeMesh)Destroy(bridgeMesh);}
    float Noise(int n)=>OysterForestSettings.Noise(seed+n);
    public Vector3 Surface(float level,float angle,float tubeRadius)
    {
        // Never steer individual sections toward caps: that creates angular detours.
        // WrapAngle chooses one continuous helix whose phase passes behind side attachments.
        // Leave room for the complete twisted bundle, not only its central strand.
        float clearance=tubeRadius*(StrandCount>1?4.2f:1.5f);
        return OysterForestGeometry.StalkSurfacePoint(localFoot,height,stemRadius,variant,layers,width,bearing,level,angle,giant,clearance);
    }
    float WrapAngle(float t)
    {
        float direction=Noise(3)>.5f?1:-1;
        float phase=Noise(1)*Mathf.PI*2, turns=Mathf.Lerp(1.5f,3.2f,Noise(2))*direction;
        if(layers>1){
            float step=(123+variant%5*6)/360f;
            if(layers>2){
                float spacing=(OysterForestGeometry.LayerLevel(1,layers,giant)-OysterForestGeometry.LayerLevel(0,layers,giant))/.875f;
                turns=(direction>0?step+1:step-1)/spacing;
            }
            float at=(OysterForestGeometry.LayerLevel(0,layers,giant)-.035f)/.875f;
            phase=variant*2.399963f+bearing+Mathf.PI-at*turns*Mathf.PI*2;
        }
        // Small, low-frequency pitch changes preserve a strictly advancing spring shape.
        // Vary pitch between attachment heights, returning to the safe phase at every cap.
        float low=0,high=1;
        for(int l=0;l<layers-1;l++){
            float knot=Mathf.Clamp01((OysterForestGeometry.LayerLevel(l,layers,giant)-.035f)/.875f);
            if(knot<=t)low=Mathf.Max(low,knot);else high=Mathf.Min(high,knot);
        }
        float u=Mathf.InverseLerp(low,high,t);
        float pitch=Mathf.Sin(u*Mathf.PI);pitch*=pitch;
        float variation=direction*Mathf.Lerp(.18f,.65f,Noise(405))*pitch*Mathf.Sin(u*Mathf.PI*2+Noise(406)*6.28f);
        return phase+t*turns*Mathf.PI*2+variation;
    }
    public float StrandRadius(int strand)=>thickness*(giant?(strand==0?1:giantSecondaryScale*(strand==1?1:.6f)):Mathf.Lerp(1,strand==0?1:strand==1?.62f:.38f,strandThicknessVariation));

    Vector3 WrapPoint(float t)=>Surface(Mathf.Lerp(.035f,.91f,t)+Mathf.Max(0,t-1)*.018f,WrapAngle(t),thickness);
    Vector3 WrapTangent(float t)=>(WrapPoint(t+.001f)-WrapPoint(t-.001f)).normalized;
    float AnchorParameter(OysterVineGrowth other)
    {
        if(!other)return 1;
        if(anchorParameters.TryGetValue(other,out var cached))return cached;
        var destination=transform.InverseTransformPoint(other.transform.TransformPoint(other.localFoot+Vector3.up*other.height*.87f));
        float best=1,score=-100;
        // Search the upper helix for a genuine branch point facing the span.
        for(int i=0;i<=80;i++){
            float t=Mathf.Lerp(1,1.65f,i/80f);var p=WrapPoint(t);
            var direction=(destination-p).normalized;
            float candidate=Vector3.Dot(WrapTangent(t),direction);
            if(candidate>score){score=candidate;best=t;}
            if(candidate>.96f)break;
        }
        anchorParameters[other]=best;return best;
    }
    public Vector3 BridgeAnchor(OysterVineGrowth other)=>WrapPoint(AnchorParameter(other));
    public Vector3 BridgePoint(float t)
    {
        if(!connection)return localFoot;
        var a=BridgeAnchor(connection);var b=transform.InverseTransformPoint(connection.transform.TransformPoint(connection.BridgeAnchor(this)));
        float distance=Vector3.Distance(a,b);
        var ta=WrapTangent(AnchorParameter(connection));
        var tb=transform.InverseTransformDirection(connection.transform.TransformDirection(connection.WrapTangent(connection.AnchorParameter(this)))).normalized;
        float handle=Mathf.Min(distance*.22f,Mathf.Min(height,connection.height)*.16f);
        var c=a+ta*handle;var d=b+tb*handle;
        float q=1-t;
        float sag=Mathf.Min(Mathf.Min(height,connection.height)*.18f,distance*.14f);
        // Cubic endpoints follow the actual helix tangents; sag has zero endpoint derivative.
        return q*q*q*a+3*q*q*t*c+3*q*t*t*d+t*t*t*b-Vector3.up*(16*t*t*q*q*sag);
    }
    float Tip(float t,float start=.84f)=>1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,1,t));
    float Spread(float t,bool bridge)
    {
        float wave=Mathf.Pow(.5f+.5f*Mathf.Sin(t*Mathf.PI*2*1.35f+Noise(302)*6.28f),1.4f);
        float maximum=thickness*2.8f;
        if(bridge&&connection){
            float open=Mathf.Max(thickness*5,Vector3.Distance(BridgeAnchor(connection),transform.InverseTransformPoint(connection.transform.TransformPoint(connection.BridgeAnchor(this))))*.05f);
            // Keep full-radius, separated strands at anchors; the wide loops open over the clear span.
            maximum=Mathf.Lerp(maximum,open,Mathf.Pow(Mathf.Sin(t*Mathf.PI),2));
        }
        float spread=Mathf.Lerp(thickness*1.1f,maximum,wave*braidLooseness);
        if(bridge)return spread*Mathf.Pow(Mathf.Sin(t*Mathf.PI),2);
        // Gather the braid into one continuous neck before any bridge junction.
        return spread*((connection||receivesConnection)?1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.75f,.81f,t)):Tip(t));
    }
    public float BridgeEnvelopeRadius(float t)=>thickness+(StrandCount>1?Spread(t,true):0);
    static void Frames(Vector3[] points,out Vector3[] right,out Vector3[] normal)
    {
        right=new Vector3[points.Length];normal=new Vector3[points.Length];Vector3 previous=Vector3.up;
        for(int i=0;i<points.Length;i++){
            var tangent=(points[Mathf.Min(i+1,points.Length-1)]-points[Mathf.Max(0,i-1)]).normalized;
            if(tangent.sqrMagnitude<.01f)tangent=previous;
            if(i==0){var axis=Mathf.Abs(tangent.y)<.9f?Vector3.up:Vector3.right;right[i]=Vector3.Cross(tangent,axis).normalized;}
            else{right[i]=Vector3.ProjectOnPlane(Quaternion.FromToRotation(previous,tangent)*right[i-1],tangent).normalized;if(right[i].sqrMagnitude<.01f)right[i]=right[i-1];}
            normal[i]=Vector3.Cross(tangent,right[i]).normalized;previous=tangent;
        }
    }
    public Mesh BuildMesh(bool onlyBridge=false,bool includeBridge=true,bool distant=false)
    {
        anchorParameters.Clear();if(connection)connection.anchorParameters.Clear();
        var verts=new List<Vector3>();var tris=new List<int>();var colors=new List<Color>();
        void Vertex(Vector3 p,int palette){verts.Add(p);colors.Add(new Color(palette*.25f,0,0,1));}
        void Tube(Vector3[] points,float radius,int palette,bool taperEnd=false,float endRadius=-1,bool gatherEnds=false)
        {
            int sides=distant?4:6;int rows=points.Length-1,start=verts.Count;int rings=taperEnd?rows:rows+1;Frames(points,out var right,out var normal);
            // Transported frames keep adjacent rings aligned even where a vine turns vertical.
            // Only an unconnected upper end tapers; bridge ends and bases retain a closed full-width ring.
            for(int y=0;y<rings;y++){
                float t=y/(float)rows;float end=taperEnd?Tip(t):1;float begin=1;
                float section=endRadius<0?radius:Mathf.Lerp(radius,endRadius,Mathf.SmoothStep(0,1,t));
                float gather=gatherEnds?Mathf.SmoothStep(0,1,Mathf.Clamp01(t/.12f))*Mathf.SmoothStep(0,1,Mathf.Clamp01((1-t)/.12f)):1;
                float r=section*Mathf.Pow(end,.7f)*begin*gather;
                for(int x=0;x<sides;x++){float a=x*Mathf.PI*2/sides;Vertex(points[y]+(right[y]*Mathf.Cos(a)+normal[y]*Mathf.Sin(a))*r,palette);}
            }
            for(int y=0;y<rings-1;y++)for(int x=0;x<sides;x++){int i=start+y*sides+x,j=start+y*sides+(x+1)%sides;tris.AddRange(new[]{i,j,i+sides,j,j+sides,i+sides});}
            int bottom=verts.Count;Vertex(points[0],palette);int tip=verts.Count;Vertex(points[rows],palette);
            for(int x=0;x<sides;x++){int next=(x+1)%sides;tris.AddRange(new[]{bottom,start+next,start+x,start+(rings-1)*sides+x,start+(rings-1)*sides+next,tip});}
        }
        Vector3[] Bundle(System.Func<float,Vector3> path,float radius,int rows,bool bridge)
        {
            var centres=new Vector3[rows+1];for(int i=0;i<=rows;i++)centres[i]=path(i/(float)rows);
            Frames(centres,out var u,out var v);Vector3[] first=null;
            for(int strand=0;strand<StrandCount;strand++){
                var points=new Vector3[rows+1];
                for(int i=0;i<=rows;i++){
                    float t=i/(float)rows;float phase=(t+.12f*Mathf.Sin(t*Mathf.PI*2))*Mathf.PI*2*(bridge?braidTurns:braidTurns+1)+strand*Mathf.PI*2/StrandCount;
                    points[i]=centres[i]+(StrandCount==1?Vector3.zero:(u[i]*Mathf.Cos(phase)+v[i]*Mathf.Sin(phase))*Spread(t,bridge));
                }
                if(strand==0)first=points;
                float targetRadius=bridge&&connection?connection.StrandRadius(Mathf.Min(strand,connection.StrandCount-1)):-1;
                Tube(points,radius*StrandRadius(strand)/thickness,(colorVariant+strand)%5,!bridge&&!connection&&!receivesConnection,targetRadius,bridge&&strand>0);
            }return first;
        }
        if(!onlyBridge){
            float extension=connection?AnchorParameter(connection):1;
            if(incomingConnections!=null)foreach(var incoming in incomingConnections)if(incoming)extension=Mathf.Max(extension,AnchorParameter(incoming));
            Vector3 MainPath(float t){float u=t+Mathf.Max(0,extension-1)*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.72f,1,t));return WrapPoint(u);}
            var main=Bundle(MainPath,thickness,distant?48:144,false);
            for(int b=0;b<branches;b++){
                float at=Mathf.Lerp(.12f,.76f,Noise(20+b)),direction=Noise(40+b)>.5f?1:-1;var points=new Vector3[distant?13:29];
                for(int i=0;i<points.Length;i++){float t=i/(float)(points.Length-1);points[i]=Surface(Mathf.Lerp(.035f,.91f,at)-t*Mathf.Lerp(.05f,.12f,Noise(60+b)),WrapAngle(at)+direction*Mathf.Sin(t*Mathf.PI*.65f)*1.2f,Mathf.Lerp(thickness,thickness*.6f,t));}
                float sample=at*(main.Length-1);int index=Mathf.Min(main.Length-2,(int)sample);var anchor=Vector3.Lerp(main[index],main[index+1],sample-index);
                for(int i=0;i<points.Length;i++){float t=i/(float)(points.Length-1);points[i]=Vector3.Lerp(anchor,points[i],Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.22f,t)));}
                Tube(points,thickness*.42f,colorVariant,true);
                // A short second fork grows from the actual branch and stays on the bark.
                var fork=new Vector3[distant?9:17];float split=.48f;
                var startPoint=Vector3.Lerp(points[(int)(split*(points.Length-1))],points[(int)(split*(points.Length-1))+1],split*(points.Length-1)%1);
                for(int i=0;i<fork.Length;i++){
                    float t=i/(float)(fork.Length-1);
                    float level=Mathf.Lerp(.035f,.91f,at)-split*Mathf.Lerp(.05f,.12f,Noise(60+b))-t*.035f;
                    float angle=WrapAngle(at)+direction*Mathf.Sin(split*Mathf.PI*.65f)*1.2f-direction*t*.65f;
                    fork[i]=Vector3.Lerp(startPoint,Surface(level,angle,thickness*.25f),Mathf.SmoothStep(0,1,Mathf.Clamp01(t/.3f)));
                }
                Tube(fork,thickness*.23f,colorVariant,true);
            }
        }
        if(includeBridge&&connection)Bundle(BridgePoint,thickness,distant?48:128,true);
        var mesh=new Mesh{name=distant?"Spring vines distant":"Spring vines near",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};mesh.SetVertices(verts);mesh.SetColors(colors);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
    }
}
