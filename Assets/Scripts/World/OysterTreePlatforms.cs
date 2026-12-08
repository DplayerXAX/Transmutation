using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Splits decorative crowns into individually supported moving layers at Play start.</summary>
public sealed class OysterTreePlatforms : MonoBehaviour
{
    public float height=10, stemRadius=.25f,width=1,bearing;
    public int variant,layers=3;
    public bool giant;
    readonly List<Mesh> owned=new List<Mesh>();
    bool installed;
    static PhysicsMaterial friction;
    static int users;
    void Start()
    {
        if(!installed && OysterForestSettings.Current.solidCaps)
            Create(transform,GetComponent<LODGroup>(),Vector3.zero,height,stemRadius,variant,layers,width,bearing,giant);
    }
    public static void Install(Transform tree,LODGroup group,Vector3 foot,float height,float radius,int variant,int layers,float width,float bearing,bool giant=false)
    {
        var owner=tree.gameObject.AddComponent<OysterTreePlatforms>();
        owner.Create(tree,group,foot,height,radius,variant,layers,width,bearing,giant);
    }
    void Create(Transform tree,LODGroup group,Vector3 foot,float h,float radius,int shape,int count,float w,float angle,bool giant=false)
    {
        installed=true;users++;
        height=h;stemRadius=radius;variant=shape;layers=count;width=w;bearing=angle;this.giant=giant;
        var settings=OysterForestSettings.Current;
        if(!friction){friction=new PhysicsMaterial("Oyster platform friction"){staticFriction=settings.contactFriction,dynamicFriction=settings.contactFriction,bounciness=0};}
        var old=group.GetLODs();
        var sources=new MeshRenderer[2];var edges=new Material[2];
        var replacements=new List<Renderer>[2];
        for(int lod=0;lod<2;lod++){
            sources[lod]=old[lod].renderers.OfType<MeshRenderer>().First(r=>r.name=="Canopy" || r.name==(lod==0?"Crown membranes":"Crown membranes distant"));
            var outline=sources[lod].GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r=>r!=sources[lod]);
            if(outline)edges[lod]=outline.sharedMaterial;
            replacements[lod]=old[lod].renderers.Where(r=>r && r!=sources[lod] && r!=outline).ToList();
            sources[lod].enabled=false;if(outline)outline.enabled=false;
        }
        for(int layer=0;layer<count;layer++){
            Vector3 pivot=OysterForestGeometry.Attachment(foot,h,w,shape,angle,layer,count,radius,giant);
            var root=new GameObject("Oyster solid layer "+(layer+1));int groundLayer=LayerMask.NameToLayer("Ground");root.layer=groundLayer>=0?groundLayer:tree.gameObject.layer;
            root.transform.SetParent(tree,false);root.transform.localPosition=pivot;
            float r=h*OysterForestGeometry.RadiusRatio*w*OysterForestGeometry.LayerScale(layer,count,giant);
            var rb=root.AddComponent<Rigidbody>();rb.isKinematic=true;rb.useGravity=false;
            var collider=root.AddComponent<MeshCollider>();collider.convex=true;collider.sharedMaterial=friction;
            var collision=OysterForestGeometry.Build(foot,h,radius,shape,true,true,count,w,angle,layer,true,giant);
            Centre(collision,pivot);collider.sharedMesh=collision;
            var platform=root.AddComponent<OysterCapPlatform>();
            float phase=shape*2.399963f+angle+layer*(123+shape%5*6)*Mathf.Deg2Rad;
            float tilt=OysterForestGeometry.TiltDegrees(shape,layer,count)*Mathf.Deg2Rad;
            var normal=Vector3.up*Mathf.Cos(tilt)-new Vector3(Mathf.Cos(phase),0,Mathf.Sin(phase))*Mathf.Sin(tilt);
            bool flexible=r*Mathf.Abs(tree.lossyScale.x)>=settings.minimumFlexibleRadius && OysterForestGeometry.LayerScale(layer,count,giant)>=settings.minimumFlexibleLayerScale;
            platform.Initialize(r,flexible,tree.TransformDirection(normal),layer==count-1);
            for(int lod=0;lod<2;lod++){
                var mesh=OysterForestGeometry.Build(foot,h,radius,shape,lod==1,true,count,w,angle,layer,giant:giant);
                Centre(mesh,pivot);
                var visual=new GameObject(lod==0?"Layer near":"Layer far",typeof(MeshFilter),typeof(MeshRenderer));visual.transform.SetParent(root.transform,false);
                visual.GetComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=visual.GetComponent<MeshRenderer>();renderer.sharedMaterial=sources[lod].sharedMaterial;
                replacements[lod].Add(renderer);
                if(edges[lod]){
                    var edge=new GameObject("Layer rim",typeof(MeshFilter),typeof(MeshRenderer));edge.transform.SetParent(visual.transform,false);edge.GetComponent<MeshFilter>().sharedMesh=mesh;
                    var er=edge.GetComponent<MeshRenderer>();er.sharedMaterial=edges[lod];er.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;replacements[lod].Add(er);
                }
            }
        }
        for(int i=0;i<2;i++)old[i].renderers=replacements[i].ToArray();
        group.SetLODs(old);group.RecalculateBounds();
        var top=tree.GetComponentsInChildren<OysterCapPlatform>(true);
        foreach(var cap in top)if(cap.TopLayer){tree.gameObject.AddComponent<OysterStalkJunction>().Initialize(group,cap.transform);break;}
    }
    void Centre(Mesh mesh,Vector3 pivot){var v=mesh.vertices;for(int i=0;i<v.Length;i++)v[i]-=pivot;mesh.vertices=v;mesh.RecalculateBounds();owned.Add(mesh);}
    void OnDestroy(){foreach(var mesh in owned)if(mesh)Destroy(mesh);owned.Clear();if(installed && --users==0 && friction){Destroy(friction);friction=null;}}
}
