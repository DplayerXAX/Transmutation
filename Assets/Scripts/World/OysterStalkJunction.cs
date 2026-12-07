using System.Collections.Generic;
using UnityEngine;

/// <summary>Keep the short fleshy neck sealed to the top platform while that platform yields under weight.</summary>
public sealed class OysterStalkJunction : MonoBehaviour
{
    sealed class Skin
    {
        public Mesh mesh;public MeshFilter filter;public MeshCollider collider;
        public Vector3[] original,positions,normals,originalNormals;public Vector2[] uv;
    }
    readonly List<Skin> skins=new List<Skin>();
    Transform cap;Quaternion rest,last;
    public void Initialize(LODGroup group,Transform top)
    {
        cap=top;rest=last=cap.rotation;
        foreach(var f in group.GetComponentsInChildren<MeshFilter>(true)){
            if(f.name!="Stalk"&&f.name!="Tensioned silk strands"&&f.name!="Tensioned silk strands distant")continue;
            var source=f.sharedMesh;var m=Instantiate(source);m.name=source.name+" flexible neck";m.MarkDynamic();f.sharedMesh=m;
            foreach(var outline in f.GetComponentsInChildren<MeshFilter>(true))if(outline!=f&&outline.sharedMesh==source)outline.sharedMesh=m;
            var c=f.GetComponent<MeshCollider>();if(c)c.sharedMesh=m;
            skins.Add(new Skin{mesh=m,filter=f,collider=c,original=m.vertices,positions=m.vertices,originalNormals=m.normals,normals=m.normals,uv=m.uv});
        }
    }
    void LateUpdate()
    {
        if(!cap||Quaternion.Angle(last,cap.rotation)<.025f)return;
        last=cap.rotation;var delta=cap.rotation*Quaternion.Inverse(rest);var pivot=cap.position;
        foreach(var s in skins){
            var tr=s.filter.transform;
            for(int i=0;i<s.positions.Length;i++){
                float weight=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.80f,1,s.uv[i].y));
                var rotation=Quaternion.Slerp(Quaternion.identity,delta,weight);
                var point=tr.TransformPoint(s.original[i]);s.positions[i]=tr.InverseTransformPoint(pivot+rotation*(point-pivot));
                s.normals[i]=tr.InverseTransformDirection(rotation*tr.TransformDirection(s.originalNormals[i])).normalized;
            }
            s.mesh.vertices=s.positions;s.mesh.normals=s.normals;s.mesh.RecalculateBounds();
            if(s.collider){s.collider.sharedMesh=null;s.collider.sharedMesh=s.mesh;}
        }
    }
    void OnDestroy(){foreach(var s in skins)if(s.mesh)Destroy(s.mesh);skins.Clear();}
}
