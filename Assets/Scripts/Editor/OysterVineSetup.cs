using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Explicit scene-authoring tool; only replaces this feature's owned vine meshes and components.</summary>
public static class OysterVineSetup
{
    const string Folder="Assets/Generated/OysterForestVines";
    struct Obstacle { public Transform root;public Vector3 foot;public float height,radius,width,bearing;public int variant,layers;public bool giant; public Bounds worldBounds; public Vector3[] spine; public float[] radii; }
    static bool StalkIntersects(Vector3 worldPoint,Obstacle o,float margin)
    {
        var p=o.root.InverseTransformPoint(worldPoint);float m=margin/Mathf.Max(.001f,Mathf.Abs(o.root.lossyScale.x));
        for(int i=1;i<o.spine.Length;i++){
            var d=o.spine[i]-o.spine[i-1];float t=Mathf.Clamp01(Vector3.Dot(p-o.spine[i-1],d)/Mathf.Max(.000001f,d.sqrMagnitude));
            float r=Mathf.Lerp(o.radii[i-1],o.radii[i],t)+m;
            if((p-Vector3.Lerp(o.spine[i-1],o.spine[i],t)).sqrMagnitude<r*r)return true;
        }return false;
    }
    static bool CapIntersects(Vector3 point,Obstacle o,float margin)
    {
        var p=o.root.InverseTransformPoint(point);float m=margin/Mathf.Max(.01f,Mathf.Abs(o.root.lossyScale.x));
        for(int l=0;l<o.layers;l++){
            float r=o.height*OysterForestGeometry.RadiusRatio*o.width*OysterForestGeometry.LayerScale(l,o.layers,o.giant);
            var at=OysterForestGeometry.Attachment(o.foot,o.height,o.width,o.variant,o.bearing,l,o.layers,o.radius,o.giant);
            float a=o.variant*2.399963f+o.bearing+l*(123+o.variant%5*6)*Mathf.Deg2Rad;
            var across=new Vector3(-Mathf.Sin(a),0,Mathf.Cos(a));var rot=Quaternion.AngleAxis(OysterForestGeometry.TiltDegrees(o.variant,l,o.layers),across);var facing=rot*new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));var up=rot*Vector3.up;
            var d=p-at;float x=Vector3.Dot(d,facing),z=Vector3.Dot(d,across)/OysterForestGeometry.Aspect(o.variant,l),off=OysterForestGeometry.CapOffset(o.giant,l,o.layers);
            float ellipse=(x/r-off)*(x/r-off)+z*z/(r*r);if(ellipse>1+2*m/r)continue;
            float theta=Mathf.Atan2(z,x),reach=r*(off*Mathf.Cos(theta)+Mathf.Sqrt(1-off*off*Mathf.Sin(theta)*Mathf.Sin(theta)));
            float u=Mathf.Clamp01(Mathf.Sqrt(x*x+z*z)/Mathf.Max(.001f,reach));float cx=Mathf.Cos(theta)*reach*u/r-off,cz=Mathf.Sin(theta)*reach*u/r;
            float top=r*(.36f*Mathf.Sqrt(Mathf.Max(0,1-cx*cx-cz*cz))-.36f*Mathf.Sqrt(1-off*off)*(1-u)+.05f*u);
            float bottom=top-r*(.09f+.08f*Mathf.Sin(Mathf.PI*u))-(1-u)*(o.giant?Mathf.Min(o.radius*.3f,r*.15f):o.radius);
            float y=Vector3.Dot(d,up);if(y>bottom-m&&y<top+m)return true;
        }return false;
    }
    static bool BridgeClear(OysterVineGrowth g,OysterVineGrowth target,System.Collections.Generic.List<Obstacle> obstacles)
    {
        g.connection=target;float scale=Mathf.Abs(g.transform.lossyScale.x);Vector3 previous=g.transform.TransformPoint(g.BridgePoint(0));
        for(int i=1;i<=100;i++){
            float t=i/100f;float margin=g.BridgeEnvelopeRadius(t)*scale;var p=g.transform.TransformPoint(g.BridgePoint(t));
            foreach(var o in obstacles)if(o.root.gameObject.activeInHierarchy&&o.worldBounds.SqrDistance(p)<=margin*margin&&(CapIntersects(p,o,margin)||StalkIntersects(p,o,margin)))return false;
            var delta=p-previous;foreach(var hit in Physics.SphereCastAll(previous,margin,delta.normalized,delta.magnitude,~0,QueryTriggerInteraction.Ignore)){
                if(hit.collider.transform.IsChildOf(g.transform)||hit.collider.transform.IsChildOf(target.transform))continue;
                return false;
            }previous=p;
        }return true;
    }
    [MenuItem("Tools/Capstone/World Map/Bake Luminous Forest Vines Into Scene")]
    public static void Build()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play before baking vines.");
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(scene.name!="Scene_World")throw new InvalidOperationException("Open Scene_World.");
        if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/Generated","OysterForestVines");
        var material=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/LilacVines.mat");if(!material){material=new Material(Shader.Find("Capstone/World/Luminous Lilac Vine")){name="Glowing pale lilac vines"};AssetDatabase.CreateAsset(material,Folder+"/LilacVines.mat");}
        var forest=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).First(t=>t.name.StartsWith("02 Placeholder forest",StringComparison.Ordinal));
        var trees=forest.GetComponentsInChildren<CapsuleCollider>(true).Where(c=>c.GetComponentInParent<LODGroup>(true)).ToArray();var heights=OysterForestVisuals.TargetHeights(trees);
        var growths=new System.Collections.Generic.List<OysterVineGrowth>();var obstacles=new System.Collections.Generic.List<Obstacle>();
        void Add(Transform root,Vector3 foot,float height,float radius,float width,float bearing,int variant,bool giant,int seed,int authoredLayers=0)
        {
            float reach=height*OysterForestGeometry.RadiusRatio*width*2.6f+radius+height*.03f;
            var bx=root.TransformVector(Vector3.right*reach);var by=root.TransformVector(Vector3.up*(height*.5f+reach));var bz=root.TransformVector(Vector3.forward*reach);
            Vector3 Abs(Vector3 v)=>new Vector3(Mathf.Abs(v.x),Mathf.Abs(v.y),Mathf.Abs(v.z));
            var bounds=new Bounds(root.TransformPoint(foot+Vector3.up*height*.5f),(Abs(bx)+Abs(by)+Abs(bz))*2);
            int layers=authoredLayers>0?authoredLayers:giant?4:OysterForestGeometry.Layers(height*Mathf.Abs(root.lossyScale.y));
            var spine=new Vector3[25];var radii=new float[25];
            for(int i=0;i<spine.Length;i++){
                float t=i/(float)(spine.Length-1);
                var a=OysterForestGeometry.StalkSurfacePoint(foot,height,radius,variant,layers,width,bearing,t,0,giant);
                var b=OysterForestGeometry.StalkSurfacePoint(foot,height,radius,variant,layers,width,bearing,t,Mathf.PI,giant);
                spine[i]=(a+b)*.5f;radii[i]=Vector3.Distance(a,b)*.5f+OysterForestGeometry.StalkRadius(radius,t,giant)*.07f;
            }
            obstacles.Add(new Obstacle{root=root,foot=foot,height=height,radius=radius,width=width,bearing=bearing,variant=variant,layers=layers,giant=giant,worldBounds=bounds,spine=spine,radii=radii});
            if(!giant && OysterForestSettings.Noise(seed+511)>.58f)return;
            var g=root.GetComponent<OysterVineGrowth>();if(!g)g=Undo.AddComponent<OysterVineGrowth>(root.gameObject);Undo.RecordObject(g,"Configure forest vine");g.localFoot=foot;g.height=height;g.stemRadius=radius;g.width=width;g.bearing=bearing;g.variant=variant;g.giant=giant;g.seed=seed;
            g.layers=layers;g.twined=giant||OysterForestSettings.Noise(seed+17)<.62f;g.strands=OysterForestSettings.Noise(seed+18)<.42f?3:2;g.braidLooseness=Mathf.Lerp(.6f,1f,OysterForestSettings.Noise(seed+303));g.braidTurns=Mathf.Lerp(.8f,2.1f,OysterForestSettings.Noise(seed+304));g.colorVariant=(int)(OysterForestSettings.Noise(seed+19)*4.999f);g.thickness=radius*Mathf.Lerp(.085f,.12f,OysterForestSettings.Noise(seed+42));g.branches=1+(int)(OysterForestSettings.Noise(seed+58)*3);growths.Add(g);
        }
        for(int i=0;i<trees.Length;i++){
            var c=trees[i];var b=c.GetComponent<OysterBakedGiant>();var thin=c.GetComponent<OysterSlenderTree>();float h=b?b.height:heights[c]/Mathf.Abs(c.transform.lossyScale.y);float r=b?b.stemRadius:OysterStalkVariation.Resolve(c,Mathf.Min(c.radius,h*.035f))*(thin?thin.stalkMultiplier:1);int seed=unchecked((int)GlobalObjectId.GetGlobalObjectIdSlow(c.gameObject).targetObjectId);
            Add(c.transform,b?b.localFoot:c.center-Vector3.up*c.height*.5f,h,r,b?b.width:thin?thin.crownMultiplier:1,b?b.bearing:0,b?b.variant:i,b!=null,seed);
        }
        foreach(var p in UnityEngine.Object.FindObjectsByType<OysterTreePlatforms>(FindObjectsInactive.Include,FindObjectsSortMode.None).Where(p=>p.gameObject.scene==scene&&p.GetComponent<LODGroup>()))Add(p.transform,Vector3.zero,p.height,p.stemRadius,p.width,p.bearing,p.variant,p.giant,unchecked((int)GlobalObjectId.GetGlobalObjectIdSlow(p.gameObject).targetObjectId),p.layers);
        foreach(var g in growths){
            g.connection=null;
            if(!g.gameObject.activeInHierarchy || (!g.giant&&OysterForestSettings.Noise(g.seed+77)>.62f))continue;
            var at=g.transform.TransformPoint(g.localFoot);
            g.connection=growths.Where(o=>o!=g&&(g.giant||o.seed<g.seed)&&o.gameObject.activeInHierarchy)
                .Select(o=>(o,d:Vector3.Distance(at,o.transform.TransformPoint(o.localFoot))))
                .Where(p=>p.d>6&&p.d<(g.giant?65:28)).OrderBy(p=>p.d)
                .Select(p=>p.o).FirstOrDefault(o=>BridgeClear(g,o,obstacles));
        }
        foreach(var g in growths)g.receivesConnection=growths.Any(other=>other.connection==g);
        BakeVisuals(growths.ToArray(),material);
        AssetDatabase.SaveAssets();UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);if(!UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Save failed");Debug.Log("Saved luminous vines on "+growths.Count+" trees, "+growths.Count(g=>g.connection)+" bridges, "+growths.Count(g=>g.twined)+" twin strands.");
    }

    static Mesh SaveMesh(string path,Mesh generated)
    {
        var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(!saved){AssetDatabase.CreateAsset(generated,path);return generated;}
        saved.Clear();saved.indexFormat=generated.indexFormat;saved.vertices=generated.vertices;
        saved.normals=generated.normals;saved.colors=generated.colors;saved.triangles=generated.triangles;
        saved.RecalculateBounds();saved.UploadMeshData(false);UnityEngine.Object.DestroyImmediate(generated);
        EditorUtility.SetDirty(saved);return saved;
    }
    static MeshFilter Filter(Transform parent,string name)
    {
        var child=parent.Find(name);if(child)return child.GetComponent<MeshFilter>();
        var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));go.transform.SetParent(parent,false);return go.GetComponent<MeshFilter>();
    }
    public static void BakeVisuals(OysterVineGrowth[] growths,Material material)
    {
        foreach(var receiver in growths)receiver.incomingConnections=growths.Where(source=>source.connection==receiver).ToArray();
        var duplicatedSeeds=new System.Collections.Generic.HashSet<int>(growths.GroupBy(g=>g.seed).Where(g=>g.Count()>1).Select(g=>g.Key));
        AssetDatabase.StartAssetEditing();try{
            foreach(var g in growths){
                var group=g.GetComponentInParent<LODGroup>(true);var lods=group.GetLODs();
                var old=new System.Collections.Generic.HashSet<Renderer>();
                if(g.visual)old.Add(g.visual.GetComponent<Renderer>());
                if(g.farVisual)old.Add(g.farVisual.GetComponent<Renderer>());
                if(g.bakedBridge)foreach(var r in g.bakedBridge.GetComponentsInChildren<Renderer>(true))old.Add(r);
                if(!g.visual)g.visual=Filter(g.transform,"Glowing lilac vines");
                g.farVisual=Filter(g.transform,"Vine distant wrap");
                string stem=Folder+"/Vine_"+g.seed.ToString("X8");
                if(duplicatedSeeds.Contains(g.seed))stem+="_Instance_"+GlobalObjectId.GetGlobalObjectIdSlow(g.gameObject).targetPrefabId.ToString("X");
                var near=new System.Collections.Generic.List<Renderer>();var far=new System.Collections.Generic.List<Renderer>();
                void Assign(MeshFilter filter,string suffix,bool bridge,bool distant){
                    filter.sharedMesh=SaveMesh(stem+suffix+".asset",g.BuildMesh(bridge,bridge,distant));
                    var r=filter.GetComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;
                    (distant?far:near).Add(r);
                }
                Assign(g.visual,"",false,false);Assign(g.farVisual,"_Far",false,true);
                if(g.connection){
                    if(!g.bakedBridge){g.bakedBridge=new GameObject("Baked top-to-top vine bundle");g.bakedBridge.transform.SetParent(g.transform,false);}
                    Assign(Filter(g.bakedBridge.transform,"Vine bridge near"),"_Bridge",true,false);
                    Assign(Filter(g.bakedBridge.transform,"Vine bridge far"),"_BridgeFar",true,true);
                }else if(g.bakedBridge){UnityEngine.Object.DestroyImmediate(g.bakedBridge);g.bakedBridge=null;}
                foreach(var r in near.Concat(far))old.Add(r);
                for(int i=0;i<lods.Length;i++)lods[i].renderers=lods[i].renderers.Where(r=>r&&!old.Contains(r)).Concat(i==0?near:far).ToArray();
                group.SetLODs(lods);group.RecalculateBounds();g.bakedVisuals=true;EditorUtility.SetDirty(g);EditorUtility.SetDirty(group);
                PrefabUtility.RecordPrefabInstancePropertyModifications(group);
            }
        }finally{AssetDatabase.StopAssetEditing();}
    }
}
