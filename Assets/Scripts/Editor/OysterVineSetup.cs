using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Explicit scene-authoring tool; only replaces this feature's owned vine meshes and components.</summary>
public static class OysterVineSetup
{
    const string Folder="Assets/Generated/OysterForestVines";
    [MenuItem("Tools/Capstone/World Map/Bake Luminous Forest Vines Into Scene")]
    public static void Build()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play before baking vines.");
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(scene.name!="Scene_World")throw new InvalidOperationException("Open Scene_World.");
        if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/Generated","OysterForestVines");
        var material=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/LilacVines.mat");if(!material){material=new Material(Shader.Find("Capstone/World/Luminous Lilac Vine")){name="Glowing pale lilac vines"};AssetDatabase.CreateAsset(material,Folder+"/LilacVines.mat");}
        var forest=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).First(t=>t.name.StartsWith("02 Placeholder forest",StringComparison.Ordinal));
        var trees=forest.GetComponentsInChildren<CapsuleCollider>(true).Where(c=>c.GetComponentInParent<LODGroup>(true)).ToArray();var heights=OysterForestVisuals.TargetHeights(trees);
        var growths=new System.Collections.Generic.List<OysterVineGrowth>();
        void Add(Transform root,Vector3 foot,float height,float radius,float width,float bearing,int variant,bool giant,int seed)
        {
            if(!giant && OysterForestSettings.Noise(seed+511)>.58f)return;
            var g=root.GetComponent<OysterVineGrowth>();if(!g)g=Undo.AddComponent<OysterVineGrowth>(root.gameObject);Undo.RecordObject(g,"Configure forest vine");g.localFoot=foot;g.height=height;g.stemRadius=radius;g.width=width;g.bearing=bearing;g.variant=variant;g.giant=giant;g.seed=seed;
            g.layers=OysterForestGeometry.Layers(height*Mathf.Abs(root.lossyScale.y));if(giant)g.layers=4;g.twined=OysterForestSettings.Noise(seed+17)<.62f;g.strands=OysterForestSettings.Noise(seed+18)<.42f?3:2;g.colorVariant=(int)(OysterForestSettings.Noise(seed+19)*2.999f);g.thickness=radius*Mathf.Lerp(.085f,.12f,OysterForestSettings.Noise(seed+42));g.branches=1+(int)(OysterForestSettings.Noise(seed+58)*3);growths.Add(g);
        }
        for(int i=0;i<trees.Length;i++){
            var c=trees[i];var b=c.GetComponent<OysterBakedGiant>();var thin=c.GetComponent<OysterSlenderTree>();float h=b?b.height:heights[c]/Mathf.Abs(c.transform.lossyScale.y);float r=b?b.stemRadius:Mathf.Min(c.radius,h*.035f)*(thin?thin.stalkMultiplier:1);int seed=unchecked((int)GlobalObjectId.GetGlobalObjectIdSlow(c.gameObject).targetObjectId);
            Add(c.transform,b?b.localFoot:c.center-Vector3.up*c.height*.5f,h,r,b?b.width:thin?thin.crownMultiplier:1,b?b.bearing:0,b?b.variant:i,b!=null,seed);
        }
        foreach(var p in UnityEngine.Object.FindObjectsByType<OysterTreePlatforms>(FindObjectsInactive.Include,FindObjectsSortMode.None).Where(p=>p.gameObject.scene==scene&&p.GetComponent<LODGroup>()))Add(p.transform,Vector3.zero,p.height,p.stemRadius,p.width,p.bearing,p.variant,p.giant,unchecked((int)GlobalObjectId.GetGlobalObjectIdSlow(p.gameObject).targetObjectId));
        foreach(var g in growths){g.connection=null;if(!g.gameObject.activeInHierarchy || OysterForestSettings.Noise(g.seed+77)>.24f)continue;var at=g.transform.TransformPoint(g.localFoot);g.connection=growths.Where(o=>o!=g&&o.seed<g.seed&&o.gameObject.activeInHierarchy).Select(o=>(o,d:Vector3.Distance(at,o.transform.TransformPoint(o.localFoot)))).Where(p=>p.d>6&&p.d<19).OrderBy(p=>p.d).Select(p=>p.o).FirstOrDefault();}
        AssetDatabase.StartAssetEditing();try{
        foreach(var g in growths){var group=g.GetComponentInParent<LODGroup>(true);var filter=g.visual;if(!filter){var go=new GameObject("Glowing lilac vines",typeof(MeshFilter),typeof(MeshRenderer));Undo.RegisterCreatedObjectUndo(go,"Add glowing vines");go.transform.SetParent(g.transform,false);filter=go.GetComponent<MeshFilter>();g.visual=filter;}
            string path=Folder+"/Vine_"+g.seed.ToString("X8")+".asset";var generated=g.BuildMesh();var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(!saved){saved=generated;AssetDatabase.CreateAsset(saved,path);}else{saved.Clear();saved.indexFormat=generated.indexFormat;saved.vertices=generated.vertices;saved.normals=generated.normals;saved.colors=generated.colors;saved.triangles=generated.triangles;saved.RecalculateBounds();saved.UploadMeshData(false);UnityEngine.Object.DestroyImmediate(generated);EditorUtility.SetDirty(saved);}filter.sharedMesh=saved;var r=filter.GetComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;var lods=group.GetLODs();for(int l=0;l<lods.Length;l++)if(!lods[l].renderers.Contains(r))lods[l].renderers=lods[l].renderers.Concat(new Renderer[]{r}).ToArray();Undo.RecordObject(group,"Include vines in tree LOD");group.SetLODs(lods);group.RecalculateBounds();EditorUtility.SetDirty(g);PrefabUtility.RecordPrefabInstancePropertyModifications(group);}
        }finally{AssetDatabase.StopAssetEditing();}
        AssetDatabase.SaveAssets();UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);if(!UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Save failed");Debug.Log("Saved luminous vines on "+growths.Count+" trees, "+growths.Count(g=>g.connection)+" bridges, "+growths.Count(g=>g.twined)+" twin strands.");
    }
}
