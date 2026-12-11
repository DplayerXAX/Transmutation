using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

/// <summary>Saved pearl-fruit and petal-bowl props; gameplay roots and physics are preserved.</summary>
public static class SquirrelPropsSetup
{
    public const string MaterialFolder="Assets/Generated/SoftCreatureAppearance/SquirrelProps";
    public const string FoodPath="Assets/Prefabs/Creatures/Squirrels/Food.prefab";
    public const string NestPath="Assets/Prefabs/Creatures/Squirrels/Nest.prefab";
    sealed class Shape
    {
        readonly List<Vector3> vertices=new List<Vector3>();
        readonly List<int>[] triangles;
        public Shape(int materials){triangles=Enumerable.Range(0,materials).Select(_=>new List<int>()).ToArray();}
        int Add(Vector3 p){vertices.Add(p);return vertices.Count-1;}
        void Quad(int a,int b,int c,int d,int mat,bool reverse=false){if(reverse)triangles[mat].AddRange(new[]{a,c,b,b,c,d});else triangles[mat].AddRange(new[]{a,b,c,b,d,c});}
        public void Sphere(Vector3 centre,Vector3 radius,int material)
        {
            const int rows=14,sides=24;int start=vertices.Count;
            for(int y=0;y<=rows;y++)for(int x=0;x<=sides;x++){float p=Mathf.PI*y/rows,a=Mathf.PI*2*x/sides;Add(centre+Vector3.Scale(radius,new Vector3(Mathf.Sin(p)*Mathf.Cos(a),Mathf.Cos(p),Mathf.Sin(p)*Mathf.Sin(a))));}
            for(int y=0;y<rows;y++)for(int x=0;x<sides;x++){int a=start+y*(sides+1)+x;Quad(a,a+1,a+sides+1,a+sides+2,material);}
        }
        public void Tube(Func<float,Vector3> path,Func<float,float> radius,int material,int rows=48,int sides=8,bool loop=false)
        {
            int start=vertices.Count;
            for(int y=0;y<=rows;y++){
                float t=y/(float)rows;var point=path(t);
                var tangent=(path(loop?Mathf.Repeat(t+.001f,1):Mathf.Min(1,t+.001f))-path(loop?Mathf.Repeat(t-.001f,1):Mathf.Max(0,t-.001f))).normalized;
                var side=Vector3.Cross(tangent,Mathf.Abs(tangent.y)>.95f?Vector3.forward:Vector3.up).normalized;var normal=Vector3.Cross(tangent,side).normalized;
                for(int x=0;x<=sides;x++){float a=x*Mathf.PI*2/sides;Add(point+(side*Mathf.Cos(a)+normal*Mathf.Sin(a))*radius(t));}
            }
            for(int y=0;y<rows;y++)for(int x=0;x<sides;x++){int a=start+y*(sides+1)+x;Quad(a,a+1,a+sides+1,a+sides+2,material);}
            if(!loop){int a=Add(path(0)),b=Add(path(1));for(int x=0;x<sides;x++){triangles[material].AddRange(new[]{a,start+x+1,start+x,b,start+rows*(sides+1)+x,start+rows*(sides+1)+x+1});}}
        }
        public void Calyx(float angle)
        {
            const int rows=18,cols=8;int start=vertices.Count,stride=(rows+1)*(cols+1);
            for(int surface=0;surface<2;surface++)for(int y=0;y<=rows;y++)for(int x=0;x<=cols;x++){
                float t=y/(float)rows,w=x/(float)cols*2-1,a=angle+w*(.035f+.55f*Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*Mathf.PI)),.7f));
                float r=.055f+.065f*t+.043f*Mathf.Sin(t*Mathf.PI)+(surface==0?.004f:-.004f);
                Add(new Vector3(Mathf.Cos(a)*r,-.202f+.265f*t+.018f*Mathf.Sin(t*Mathf.PI)*(1-w*w),Mathf.Sin(a)*r));
            }
            for(int s=0;s<2;s++)for(int y=0;y<rows;y++)for(int x=0;x<cols;x++){int a=start+s*stride+y*(cols+1)+x;Quad(a,a+1,a+cols+1,a+cols+2,1,s==0);}
            for(int y=0;y<rows;y++)foreach(int x in new[]{0,cols}){int a=start+y*(cols+1)+x;Quad(a,a+cols+1,a+stride,a+stride+cols+1,1,x==cols);}
            for(int x=0;x<cols;x++){int a=start+x,b=start+rows*(cols+1)+x;Quad(a,a+stride,a+1,a+stride+1,1);Quad(b,b+1,b+stride,b+stride+1,1);}
        }
        public static float BowlHeight(float u,float a)=>-.115f+.21f*Mathf.Pow(u,2.4f)+.018f*Mathf.Cos(6*a)*Mathf.Pow(u,4);
        public void Bowl()
        {
            const int rings=18,sides=96;int start=vertices.Count,stride=(rings+1)*(sides+1);
            for(int surface=0;surface<2;surface++)for(int y=0;y<=rings;y++)for(int x=0;x<=sides;x++){
                float u=y/(float)rings,a=x*Mathf.PI*2/sides,r=(surface==0?.435f:.469f)*u*(1+.04f*Mathf.Cos(6*a)*u*u);
                float h=BowlHeight(u,a)-(surface==0?0:.025f+.012f*(1-u));Add(new Vector3(Mathf.Cos(a)*r,h,Mathf.Sin(a)*r*.94f));
            }
            for(int s=0;s<2;s++)for(int y=0;y<rings;y++)for(int x=0;x<sides;x++){int a=start+s*stride+y*(sides+1)+x;Quad(a,a+1,a+sides+1,a+sides+2,s==0?0:1,s==1);}
            for(int x=0;x<sides;x++){int a=start+rings*(sides+1)+x;Quad(a,a+stride,a+1,a+stride+1,1);}
            Tube(t=>{float a=t*Mathf.PI*2,r=.452f*(1+.04f*Mathf.Cos(6*a));return new Vector3(Mathf.Cos(a)*r,BowlHeight(1,a)-.006f,Mathf.Sin(a)*r*.94f);},t=>.025f,2,96,10,true);
            for(int i=0;i<6;i++){
                float angle=i*Mathf.PI/3;
                Tube(t=>{float u=Mathf.Lerp(.38f,.95f,t),a=angle+.11f*Mathf.Sin(t*Mathf.PI);float r=.435f*u*(1+.04f*Mathf.Cos(6*a)*u*u);return new Vector3(Mathf.Cos(a)*r,BowlHeight(u,a)+.005f,Mathf.Sin(a)*r*.94f);},t=>Mathf.Lerp(.006f,.0025f,t),2,22,6);
                float a=angle+.1f;Sphere(new Vector3(Mathf.Cos(a)*.448f,BowlHeight(1,a)+.004f,Mathf.Sin(a)*.448f*.94f),Vector3.one*.027f,3);
            }
        }
        public Mesh Finish(string name)
        {
            if(vertices.Any(p=>float.IsNaN(p.x)||float.IsNaN(p.y)||float.IsNaN(p.z)||float.IsInfinity(p.x)||float.IsInfinity(p.y)||float.IsInfinity(p.z)))throw new InvalidOperationException("Non-finite prop geometry: "+name);
            var mesh=new Mesh{name=name,indexFormat=IndexFormat.UInt32};mesh.SetVertices(vertices);mesh.SetColors(Enumerable.Repeat(Color.clear,vertices.Count).ToList());mesh.subMeshCount=triangles.Length;for(int i=0;i<triangles.Length;i++)mesh.SetTriangles(triangles[i],i);mesh.RecalculateNormals();
            // Smooth duplicated ring/seam vertices without changing topology or material boundaries.
            var normals=mesh.normals;var sums=new Dictionary<Vector3Int,Vector3>();
            Vector3Int Key(Vector3 v)=>Vector3Int.RoundToInt(v*1000000);
            for(int i=0;i<vertices.Count;i++){var k=Key(vertices[i]);sums.TryGetValue(k,out var n);sums[k]=n+normals[i];}
            for(int i=0;i<vertices.Count;i++)normals[i]=sums[Key(vertices[i])].normalized;mesh.normals=normals;mesh.RecalculateBounds();return mesh;
        }
    }
    [MenuItem("Tools/Creatures/Build Squirrel Pearl Fruit And Petal Nest")]
    public static void Configure()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play first.");
        if(!AssetDatabase.IsValidFolder(MaterialFolder))AssetDatabase.CreateFolder("Assets/Generated/SoftCreatureAppearance","SquirrelProps");
        var pearl=Material("FoodPearl",new Color(.98f,.98f,.78f),new Color(.84f,1,.88f),1,.19f);
        var calyx=Material("FoodCalyx",new Color(.96f,.73f,.91f),new Color(1,.79f,.94f),.87f,.16f);
        var mint=Material("FoodGlow",new Color(.62f,.95f,.91f),new Color(.8f,1,1),1,.32f);
        var lining=Material("NestLining",new Color(.075f,.19f,.28f),new Color(.5f,.85f,.95f),1,.13f);
        var shell=Material("NestShell",new Color(.63f,.55f,.83f),new Color(.86f,.78f,1),.9f,.17f);
        var rim=Material("NestRim",new Color(.85f,.77f,.99f),new Color(1,.88f,1),1,.34f);
        var food=new Shape(3);food.Sphere(new Vector3(0,-.015f,0),new Vector3(.113f,.18f,.106f),0);food.Sphere(new Vector3(.012f,.145f,0),new Vector3(.054f,.066f,.054f),0);
        for(int i=0;i<3;i++)food.Calyx(i*Mathf.PI*2/3);
        food.Tube(t=>new Vector3(.025f*Mathf.Sin(t*1.8f),.19f+.044f*t,.014f*t),t=>Mathf.Lerp(.009f,.004f,t),2,16,8);food.Sphere(new Vector3(.025f*Mathf.Sin(1.8f),.234f,.014f),Vector3.one*.011f,2);
        Save(FoodPath,"Pearl Fruit Visual","Assets/Models/SquirrelAcornMesh.asset",food.Finish("Squirrel pearl fruit"),new[]{pearl,calyx,mint});
        var nest=new Shape(4);nest.Bowl();Save(NestPath,"Petal Nest Visual","Assets/Models/SquirrelWovenNestMesh.asset",nest.Finish("Squirrel petal nest"),new[]{lining,shell,rim,pearl});
        AssetDatabase.SaveAssets();Debug.Log("Saved pearl fruit and petal nest. Existing gameplay roots, physics, inventory and asset GUIDs preserved.");
    }
    static Material Material(string name,Color color,Color rim,float opacity,float glow)
    {
        string path=MaterialFolder+"/"+name+".mat";var saved=AssetDatabase.LoadAssetAtPath<Material>(path);if(saved)return saved;
        var shader=Shader.Find("Capstone/Creatures/SoftReferenceSkin");if(!shader)throw new InvalidOperationException("Missing soft skin shader");
        saved=new Material(shader){name=name,enableInstancing=true};saved.SetColor("_BaseColor",color);saved.SetColor("_HighlightColor",new Color(.85f,.98f,1));saved.SetColor("_GelRimColor",rim);saved.SetFloat("_Gloss",.82f);saved.SetFloat("_Glow",glow);saved.SetFloat("_GelSheen",1.1f);saved.SetFloat("_SlimeSoftness",.4f);saved.SetFloat("_SurfaceOpacity",opacity);saved.SetFloat("_MotionAmount",0);saved.SetFloat("_Cull",2);saved.SetFloat("_ZWrite",1);
        if(opacity<1){saved.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);saved.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);saved.renderQueue=2990;saved.SetOverrideTag("RenderType","Transparent");}else{saved.renderQueue=2000;}
        AssetDatabase.CreateAsset(saved,path);return saved;
    }
    static void Save(string path,string visualName,string meshPath,Mesh mesh,Material[] materials)
    {
        var saved=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if(!saved){saved=mesh;AssetDatabase.CreateAsset(saved,meshPath);}
        else{
            // Explicit setters invalidate the live GPU buffers as well as serialized mesh data.
            saved.Clear();saved.indexFormat=mesh.indexFormat;saved.vertices=mesh.vertices;saved.normals=mesh.normals;saved.colors=mesh.colors;
            saved.subMeshCount=mesh.subMeshCount;for(int i=0;i<mesh.subMeshCount;i++)saved.SetTriangles(mesh.GetTriangles(i),i);
            saved.bounds=mesh.bounds;saved.UploadMeshData(false);Object.DestroyImmediate(mesh);EditorUtility.SetDirty(saved);
        }
        var root=PrefabUtility.LoadPrefabContents(path);
        try{
            foreach(string name in new[]{"Acorn Visual","Woven Nest Visual","Pearl Fruit Visual","Petal Nest Visual","Squirrel Acorn","Squirrel Woven Nest"}){var old=root.transform.Find(name);if(old)Object.DestroyImmediate(old.gameObject);}
            if(root.TryGetComponent<MeshRenderer>(out var renderer))Object.DestroyImmediate(renderer);if(root.TryGetComponent<MeshFilter>(out var filter))Object.DestroyImmediate(filter);
            var visual=new GameObject(visualName,typeof(MeshFilter),typeof(MeshRenderer));visual.layer=root.layer;visual.transform.SetParent(root.transform,false);visual.GetComponent<MeshFilter>().sharedMesh=saved;visual.GetComponent<MeshRenderer>().sharedMaterials=materials;
            PrefabUtility.SaveAsPrefabAsset(root,path);
        }finally{PrefabUtility.UnloadPrefabContents(root);}
    }
}
