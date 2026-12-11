using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Builds the approved slime squirrel and manta bird visual meshes; physics roots remain authored.</summary>
public static class SoftCreatureAppearanceSetup
{
    const string Folder="Assets/Generated/SoftCreatureAppearance";
    public const string SquirrelPath="Assets/Prefabs/Creatures/Squirrels/Squirrel.prefab";
    public const string BirdPath="Assets/Prefabs/Creatures/Birds/BirdCreature.prefab";
    sealed class Shape
    {
        public readonly List<Vector3> v=new List<Vector3>();
        readonly List<Color> rig=new List<Color>();
        readonly List<int>[] triangles={new List<int>(),new List<int>(),new List<int>()};
        int Add(Vector3 p,int kind,float weight=0,float phase=0){v.Add(p);rig.Add(new Color(kind,weight,phase,1));return v.Count-1;}
        void Quad(int a,int b,int c,int d,int material){triangles[material].AddRange(new[]{a,c,b,b,c,d});}
        public void Sphere(Vector3 centre,Vector3 scale,int material,int kind=0,float weight=0,float phase=0)
        {
            const int rows=12,sides=20;int start=v.Count;
            for(int y=0;y<=rows;y++)for(int x=0;x<=sides;x++){float p=Mathf.PI*y/rows,a=Mathf.PI*2*x/sides;Add(centre+Vector3.Scale(scale,new Vector3(Mathf.Sin(p)*Mathf.Cos(a),Mathf.Cos(p),Mathf.Sin(p)*Mathf.Sin(a))),kind,weight,phase);}
            for(int y=0;y<rows;y++)for(int x=0;x<sides;x++){int i=start+y*(sides+1)+x;Quad(i+1,i,i+sides+2,i+sides+1,material);}
        }
        public void Tube(Func<float,Vector3> path,Func<float,float> radius,int material,int kind,Func<Vector3,float> weight,int rows=20,int sides=8,float phase=0)
        {
            int start=v.Count;
            for(int y=0;y<=rows;y++){float t=y/(float)rows;Vector3 p=path(t);var tangent=(path(Mathf.Min(1,t+.005f))-path(Mathf.Max(0,t-.005f))).normalized;Vector3 u=Vector3.Cross(tangent,Vector3.up).normalized;if(u.sqrMagnitude<.01f)u=Vector3.right;var w=Vector3.Cross(tangent,u).normalized;
                for(int x=0;x<=sides;x++){float a=x*Mathf.PI*2/sides;Add(p+radius(t)*(u*Mathf.Cos(a)+w*Mathf.Sin(a)),kind,weight(p),phase);}}
            for(int y=0;y<rows;y++)for(int x=0;x<sides;x++){int i=start+y*(sides+1)+x;Quad(i+1,i,i+sides+2,i+sides+1,material);}
        }
        public void Slime()
        {
            int start=v.Count;const int sides=48,rows=36;
            for(int y=0;y<=rows;y++)for(int x=0;x<=sides;x++){float height=Mathf.Lerp(-.44f,.49f,y/(float)rows);float a=x*Mathf.PI*2/sides;float profile=height>.16f?.30f*Mathf.Sqrt(Mathf.Max(0,1-Mathf.Pow((height-.16f)/.33f,2))):.305f+.008f*Mathf.Sin((height+.44f)*9);float r=profile*(1+.018f*Mathf.Sin(a*3+height));Add(new Vector3(Mathf.Cos(a)*r,height,Mathf.Sin(a)*r*.82f+.025f*(height+.44f)),0);}
            for(int y=0;y<rows;y++)for(int x=0;x<sides;x++){int i=start+y*(sides+1)+x;Quad(i,i+1,i+sides+1,i+sides+2,0);}
            Tube(t=>{float a=t*Mathf.PI*2;float r=1+.08f*Mathf.Cos(a*9);return new Vector3(Mathf.Cos(a)*.34f*r,-.415f+.012f*Mathf.Sin(a*9),Mathf.Sin(a)*.30f*r);},t=>.065f,0,1,p=>0,72,10);
            for(int side=-1;side<=1;side+=2){int s=side;Tube(t=>new Vector3(s*(.13f+.13f*t*t),.39f+.64f*t,.09f+.045f*t-.025f*t*t),t=>Mathf.Lerp(.028f,.014f,t),0,2,p=>Mathf.Clamp01((p.y-.39f)/.64f),26,9,s);
                Sphere(new Vector3(s*.26f,1.03f,.11f),new Vector3(.042f,.067f,.042f),0,2,1,s);}
            for(int i=0;i<7;i++){float a=Mathf.Lerp(-1.28f,1.28f,i/6f);Sphere(new Vector3(Mathf.Sin(a)*.32f,-.025f+.012f*Mathf.Cos(a*2),Mathf.Cos(a)*.275f),Vector3.one*(i%2==0?.081f:.076f),1);}
            Sphere(new Vector3(0,-.29f,-.252f),new Vector3(.062f,.067f,.022f),1);
        }
        public static float FinWeight(Vector3 p)=>Mathf.Pow(Mathf.Clamp01(Mathf.Abs(p.x)/.72f),1.65f);
        static float BodyThickness(float x)=>.28f+.72f*Mathf.Exp(-Mathf.Pow(x/.24f,2));
        static float Top(float x,float z){float r=0,q=z;for(int i=0;i<10;i++){r=Mathf.Clamp01(Mathf.Sqrt(x*x/(.72f*.72f)+q*q/Mathf.Pow(z>0?.45f:.34f,2)));if(z>0){float sine=q/Mathf.Max(.00001f,.45f*r);q=z+.075f*Mathf.Exp(-x*x/.025f)*r*sine*sine;}}return .24f*BodyThickness(x)*Mathf.Sqrt(Mathf.Max(0,1-r*r))+.004f;}
        public void Manta()
        {
            const int sides=128,rings=24;int start=v.Count;
            for(int surface=0;surface<2;surface++)for(int r=0;r<=rings;r++)for(int a=0;a<=sides;a++){
                float phi=r/(float)rings*Mathf.PI*.5f,t=Mathf.Sin(phi),angle=a*Mathf.PI*2/sides;float x=Mathf.Cos(angle)*.72f*t;float z=Mathf.Sin(angle)*(Mathf.Sin(angle)>0?.45f:.34f)*t;
                if(z>0)z-=.075f*Mathf.Exp(-x*x/.025f)*t*Mathf.Pow(Mathf.Sin(angle),2);
                float dome=r==rings?0:Mathf.Cos(phi);float y=(surface==0?.24f:-.11f)*BodyThickness(x)*dome;
                Add(new Vector3(x,y,z),3,FinWeight(new Vector3(x,0,z)));}
            int stride=(rings+1)*(sides+1);
            for(int surface=0;surface<2;surface++)for(int r=0;r<rings;r++)for(int a=0;a<sides;a++){int i=start+surface*stride+r*(sides+1)+a;if(surface==0)Quad(i,i+1,i+sides+1,i+sides+2,0);else Quad(i+1,i,i+sides+2,i+sides+1,0);}
            for(int a=0;a<sides;a++){int i=start+rings*(sides+1)+a;Quad(i,i+1,i+stride,i+stride+1,0);}
            float junctionY=-(Top(0,-.28f)-.004f)*(.11f/.24f)-.008f;
            // Match root position, radius and tangent; lateral branches emerge gradually.
            Tube(t=>new Vector3(.05f*t*t,junctionY-.045f*t*t,-.28f-.72f*t),t=>Mathf.Lerp(.026f,.003f,t*t),1,4,p=>Mathf.Clamp01((-p.z-.28f)/.72f),48,14);
            for(int branch=-1;branch<=1;branch++){int b=branch;Tube(t=>{float x=b*.29f*t*t,z=-.28f+.55f*t;float underside=-(Top(x,z)-.004f)*(.11f/.24f)-.008f;float blend=Mathf.SmoothStep(0,1,Mathf.Clamp01(t*4));return new Vector3(x,Mathf.Lerp(junctionY,underside,blend),z);},t=>b==0?Mathf.Lerp(.026f,0,Mathf.SmoothStep(0,1,t)):.014f*Mathf.Sin(Mathf.PI*t)*Mathf.SmoothStep(0,1,Mathf.Clamp01(t*5)),1,3,FinWeight,48,14);}
            for(int side=-1;side<=1;side+=2){int s=side;Tube(t=>{float x=s*(.28f+.30f*Mathf.Sin(t*Mathf.PI*.84f)),z=.29f-.52f*t;return new Vector3(x,.012f,z);},t=>.009f*Mathf.Max(0,Mathf.Sin(Mathf.PI*t)),2,3,FinWeight,48,12);}
            // Near-equal body length and span; retain appendage continuity and rig weights.
            for(int i=start;i<v.Count;i++){var p=v[i];p.z*=1.8f;v[i]=p;}
        }
        public Mesh Finish(string name){var m=new Mesh{name=name,indexFormat=IndexFormat.UInt32};m.SetVertices(v);m.SetColors(rig);m.subMeshCount=3;for(int i=0;i<3;i++)m.SetTriangles(triangles[i],i);m.RecalculateNormals();
            if(name.StartsWith("Manta",StringComparison.Ordinal)){
                var normals=m.normals;var sums=new Dictionary<Vector3Int,Vector3>();
                for(int i=0;i<v.Count;i++){var key=Vector3Int.RoundToInt(v[i]*100000);sums.TryGetValue(key,out var n);sums[key]=n+normals[i];}
                for(int i=0;i<v.Count;i++)normals[i]=sums[Vector3Int.RoundToInt(v[i]*100000)].normalized;m.normals=normals;
            }
            m.RecalculateBounds();var b=m.bounds;b.Expand(new Vector3(.4f,.5f,.3f));m.bounds=b;return m;}
    }
    static void EnsureFolder(){if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/Generated","SoftCreatureAppearance");}
    [MenuItem("Tools/Creatures/Smooth Manta Bird Mesh Only")]
    public static void SmoothBird()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play first.");
        EnsureFolder();MeshAsset(true);AssetDatabase.SaveAssets();
    }
    static Mesh MeshAsset(bool bird)
    {
        var shape=new Shape();if(bird)shape.Manta();else shape.Slime();var m=shape.Finish(bird?"Manta bird soft body":"Slime squirrel soft body");string path=Folder+(bird?"/MantaBird.asset":"/SlimeSquirrel.asset");var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(!saved){AssetDatabase.CreateAsset(m,path);return m;}
        saved.Clear();saved.indexFormat=m.indexFormat;saved.vertices=m.vertices;saved.normals=m.normals;saved.colors=m.colors;
        saved.subMeshCount=m.subMeshCount;for(int i=0;i<m.subMeshCount;i++)saved.SetTriangles(m.GetTriangles(i),i);
        saved.bounds=m.bounds;saved.UploadMeshData(false);UnityEngine.Object.DestroyImmediate(m);EditorUtility.SetDirty(saved);return saved;
    }
    static Material Mat(string name,Color color,float gloss=.65f)
    {
        string path=Folder+"/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(m)return m;
        m=new Material(Shader.Find("Capstone/Creatures/SoftReferenceSkin")){name=name,enableInstancing=true};m.SetColor("_BaseColor",color);m.SetColor("_HighlightColor",new Color(.85f,1,1));m.SetFloat("_Gloss",gloss);AssetDatabase.CreateAsset(m,path);return m;
    }
    public static void ApplyVisual(GameObject root,bool bird,Mesh mesh,Material[] materials)
    {
        string name=bird?"Manta Bird Visual":"Squirrel Visual";
        foreach(var label in bird?new[]{"Body","Manta Bird Visual"}:new[]{"Front (green)","Back (blue)","Squirrel Visual"}){var old=root.transform.Find(label);if(old)UnityEngine.Object.DestroyImmediate(old.gameObject);}
        // Only retire the legacy visual on the physics root; retain all gameplay components and attachments.
        if(root.TryGetComponent<MeshRenderer>(out var r))UnityEngine.Object.DestroyImmediate(r);if(root.TryGetComponent<MeshFilter>(out var f))UnityEngine.Object.DestroyImmediate(f);
        var visual=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer),typeof(SoftCreatureMotion));visual.layer=root.layer;visual.transform.SetParent(root.transform,false);visual.GetComponent<MeshFilter>().sharedMesh=mesh;visual.GetComponent<MeshRenderer>().sharedMaterials=materials;visual.GetComponent<SoftCreatureMotion>().manta=bird;
    }
    [MenuItem("Tools/Creatures/Apply Slime Squirrel And Manta Bird Appearance")]
    public static void Build()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play before baking creature appearances.");EnsureFolder();
        var squirrelMesh=MeshAsset(false);var birdMesh=MeshAsset(true);
        var pink=Mat("SlimePink",new Color(.98f,.72f,.95f));var yellow=Mat("SlimePearls",new Color(.96f,1,.72f));
        var cyan=Mat("MantaCyan",new Color(0,.86f,.95f),.85f);var dark=Mat("MantaSpine",new Color(.06f,.24f,.27f));var glint=Mat("MantaHighlights",new Color(.65f,1,1),.9f);
        foreach(string path in new[]{SquirrelPath,"Assets/Generated/WorldForestFinish/WorldForestSquirrel.prefab",BirdPath}){if(!AssetDatabase.LoadAssetAtPath<GameObject>(path))continue;bool bird=path==BirdPath;var root=PrefabUtility.LoadPrefabContents(path);try{ApplyVisual(root,bird,bird?birdMesh:squirrelMesh,bird?new[]{cyan,dark,glint}:new[]{pink,yellow,pink});PrefabUtility.SaveAsPrefabAsset(root,path);}finally{PrefabUtility.UnloadPrefabContents(root);}}
        AssetDatabase.SaveAssets();Debug.Log("Saved slime squirrel and manta bird visual meshes, shared materials and prefab animations.");
    }
}
