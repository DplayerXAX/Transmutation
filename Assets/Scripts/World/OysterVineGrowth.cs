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
    [Range(0,2)] public int colorVariant;
    [Range(.005f,.5f)] public float thickness=.026f;
    [Range(0,6)] public int branches=2;
    public OysterVineGrowth connection;
    public MeshFilter visual;
    Mesh runtimeMesh;
    public int StrandCount=>twined?Mathf.Clamp(strands,2,3):1;
    public void RefreshParameters()
    {
        var p=GetComponent<OysterTreePlatforms>();if(!p)return;
        height=p.height;stemRadius=p.stemRadius;width=p.width;bearing=p.bearing;variant=p.variant;giant=p.giant;layers=p.layers;
    }
    void Start(){RefreshParameters();if(connection)connection.RefreshParameters();if(visual){runtimeMesh=BuildMesh();visual.sharedMesh=runtimeMesh;}}
    void OnDestroy(){if(runtimeMesh)Destroy(runtimeMesh);}
    float Noise(int n)=>OysterForestSettings.Noise(seed+n);
    public Vector3 Surface(float level,float angle,float tubeRadius)
    {
        // Leave room for the complete twisted bundle, not only its central strand.
        float clearance=tubeRadius*(StrandCount>1?4.2f:1.5f);
        return OysterForestGeometry.StalkSurfacePoint(localFoot,height,stemRadius,variant,layers,width,bearing,level,angle,giant,clearance);
    }
    float WrapAngle(float t)=>Noise(1)*Mathf.PI*2+t*Mathf.PI*2*Mathf.Lerp(1.1f,2.8f,Noise(2));
    public Vector3 BridgeAnchor(OysterVineGrowth other)
    {
        var to=transform.InverseTransformPoint(other.transform.TransformPoint(other.localFoot))-localFoot;
        return Surface(.965f,Mathf.Atan2(to.z,to.x),thickness);
    }
    public Vector3 BridgePoint(float t)
    {
        if(!connection)return localFoot;
        var a=BridgeAnchor(connection);var b=transform.InverseTransformPoint(connection.transform.TransformPoint(connection.BridgeAnchor(this)));
        float distance=Vector3.Distance(a,b);
        float sag=Mathf.Min(Mathf.Min(height,connection.height)*.22f,distance*.18f);
        return Vector3.Lerp(a,b,t)-Vector3.up*(4*t*(1-t)*sag);
    }
    public Mesh BuildMesh()
    {
        var verts=new List<Vector3>();var tris=new List<int>();var colors=new List<Color>();
        void Tube(System.Func<float,Vector3> path,float radius,int rows,int palette,bool taper=false)
        {
            const int sides=7;int start=verts.Count;
            for(int y=0;y<=rows;y++){
                float t=y/(float)rows;Vector3 point=path(t),dir=(path(Mathf.Min(1,t+.002f))-path(Mathf.Max(0,t-.002f))).normalized;
                var right=Vector3.Cross(dir,Vector3.up).normalized;if(right.sqrMagnitude<.01f)right=Vector3.right;var normal=Vector3.Cross(dir,right).normalized;
                float r=radius*(.92f+.08f*Mathf.Sin(t*12+seed))*(taper?Mathf.Lerp(1,.10f,t):1);
                for(int x=0;x<=sides;x++){float a=x*Mathf.PI*2/sides;verts.Add(point+(right*Mathf.Cos(a)+normal*Mathf.Sin(a))*r);colors.Add(new Color(palette*.5f,0,0,1));}
            }
            for(int y=0;y<rows;y++)for(int x=0;x<sides;x++){int i=start+y*(sides+1)+x;tris.AddRange(new[]{i,i+1,i+sides+1,i+1,i+sides+2,i+sides+1});}
        }
        void Bundle(System.Func<float,Vector3> path,float radius,int rows,int turns,bool taper=false)
        {
            int count=StrandCount;
            for(int strand=0;strand<count;strand++){
                int index=strand;
                Vector3 Strand(float t){var centre=path(t);if(count==1)return centre;var dir=(path(Mathf.Min(1,t+.002f))-path(Mathf.Max(0,t-.002f))).normalized;var u=Vector3.Cross(dir,Vector3.up).normalized;if(u.sqrMagnitude<.01f)u=Vector3.right;var v=Vector3.Cross(dir,u).normalized;float angle=t*Mathf.PI*2*turns+index*Mathf.PI*2/count;return centre+(u*Mathf.Cos(angle)+v*Mathf.Sin(angle))*radius*1.35f*(taper?1-t:1);}
                Tube(Strand,radius,rows,(colorVariant+index)%3,taper);
            }
        }
        Bundle(t=>Surface(Mathf.Lerp(.035f,.965f,t),WrapAngle(t),thickness),thickness,112,10);
        for(int b=0;b<branches;b++){
            float at=Mathf.Lerp(.12f,.76f,Noise(20+b));float direction=Noise(40+b)>.5f?1:-1;
            // Forks remain on the same fleshy surface and curl sideways/down the trunk.
            Vector3 Fork(float t)=>Surface(Mathf.Lerp(.035f,.965f,at)-t*Mathf.Lerp(.05f,.12f,Noise(60+b)),WrapAngle(at)+direction*(Mathf.Sin(t*Mathf.PI*.65f)*1.2f),thickness*.6f);
            Tube(Fork,thickness*.6f,30,(colorVariant+1)%3,true);
        }
        if(connection)Bundle(BridgePoint,thickness,120,12);
        var mesh=new Mesh{name="Surface-hugging luminous vine bundles",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};mesh.SetVertices(verts);mesh.SetColors(colors);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
    }
}
