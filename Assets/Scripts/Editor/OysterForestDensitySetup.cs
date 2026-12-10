using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

/// <summary>Explicit scene authoring: trunk-only variation and decorative meadow thinning.</summary>
public static class OysterForestDensitySetup
{
    const string Folder="Assets/Generated/WorldForestAlignedOysters";
    [MenuItem("Tools/Capstone/World Map/Apply Forest Stalk Variation And Half Meadow")]
    public static void Apply()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play first");
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if(scene.name!="Scene_World")throw new InvalidOperationException("Open Scene_World");
        Directory.CreateDirectory("ArtCaptures/OysterForest/Backups");
        File.Copy(scene.path,"ArtCaptures/OysterForest/Backups/Scene_World.before-stalk-density-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity");
        var forest=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).First(t=>t.name.StartsWith("02 Placeholder forest",StringComparison.Ordinal));
        var trees=forest.GetComponentsInChildren<CapsuleCollider>(true).Where(c=>c.GetComponentInParent<LODGroup>(true)).ToArray();
        var heights=OysterForestVisuals.TargetHeights(trees);
        var standalone=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<OysterTreePlatforms>(true)).Where(p=>p.GetComponent<LODGroup>()).ToArray();
        var normal=trees.Where(c=>!c.GetComponent<OysterBakedGiant>()&&!c.GetComponent<OysterSlenderTree>()).Select(c=>(Component)c)
            .Concat(standalone.Where(p=>!p.giant&&!p.GetComponent<OysterSlenderTree>()).Select(p=>(Component)p))
            .OrderBy(c=>OysterForestSettings.Noise(unchecked((int)GlobalObjectId.GetGlobalObjectIdSlow(c.gameObject).targetObjectId)+1991)).ToArray();
        OysterStalkVariation Set(Component c,float radius,float multiplier){
            var v=c.GetComponent<OysterStalkVariation>();if(!v){v=Undo.AddComponent<OysterStalkVariation>(c.gameObject);v.originalRadius=radius;}
            Undo.RecordObject(v,"Author stalk thickness");v.multiplier=multiplier;EditorUtility.SetDirty(v);PrefabUtility.RecordPrefabInstancePropertyModifications(v);return v;
        }
        for(int i=0;i<normal.Length;i++){
            var c=normal[i];var capsule=c as CapsuleCollider;var p=c as OysterTreePlatforms;
            float radius=capsule?Mathf.Min(capsule.radius,heights[capsule]/Mathf.Abs(c.transform.lossyScale.y)*.035f):p.stemRadius;
            var v=Set(c,radius,Mathf.Lerp(.8f,3f,i/(float)Mathf.Max(1,normal.Length-1)));
            if(p){Undo.RecordObject(p,"Vary standalone stalk");p.stemRadius=v.Radius;EditorUtility.SetDirty(p);PrefabUtility.RecordPrefabInstancePropertyModifications(p);}
        }
        int giants=0;
        foreach(var b in trees.Select(c=>c.GetComponent<OysterBakedGiant>()).Where(b=>b)){
            var v=Set(b,b.stemRadius,1.25f);Undo.RecordObject(b,"Thicken giant stalk");b.stemRadius=v.Radius;EditorUtility.SetDirty(b);PrefabUtility.RecordPrefabInstancePropertyModifications(b);giants++;
        }
        foreach(var p in standalone.Where(p=>p.giant)){
            var v=Set(p,p.stemRadius,1.25f);Undo.RecordObject(p,"Thicken standalone giant");p.stemRadius=v.Radius;EditorUtility.SetDirty(p);PrefabUtility.RecordPrefabInstancePropertyModifications(p);giants++;
        }
        int flowerTotal=0,flowerVisible=0;
        foreach(var meadow in scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).Where(t=>t.name=="Imported spaced hyacinths and pale meadow")){
            var density=meadow.GetComponent<OysterMeadowDecorationDensity>(); if(!density){density=Undo.AddComponent<OysterMeadowDecorationDensity>(meadow.gameObject);density.originalFlowers=meadow.Cast<Transform>().Where(t=>t.gameObject.activeSelf&&(t.name.StartsWith("Low wildflower ")||t.name.StartsWith("Dense low wildflower "))).Select(t=>t.gameObject).ToArray();} EditorUtility.SetDirty(density); var flowers=density.originalFlowers.Where(g=>g).Select(g=>g.transform).OrderBy(t=>OysterForestSettings.Noise(unchecked((int)GlobalObjectId.GetGlobalObjectIdSlow(t.gameObject).targetObjectId)+219)).ToArray();
            for(int i=0;i<flowers.Length;i++){Undo.RecordObject(flowers[i].gameObject,"Thin decorative meadow");bool visible=i<Mathf.FloorToInt(flowers.Length*density.visibleFraction);flowers[i].gameObject.SetActive(visible);PrefabUtility.RecordPrefabInstancePropertyModifications(flowers[i].gameObject);if(visible)flowerVisible++;}flowerTotal+=flowers.Length;
        }
        File.WriteAllText("ArtCaptures/OysterForest/StalkDensityProgress.txt",$"Configured ordinary={normal.Length}, giants={giants}, decorative flowers={flowerVisible}/{flowerTotal}; baking meshes next.");
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        OysterForestAlignedBake.Bake();
        AssetDatabase.StartAssetEditing();try{foreach(var p in standalone)BakeStandalone(p);}finally{AssetDatabase.StopAssetEditing();}
        AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        File.AppendAllText("ArtCaptures/OysterForest/StalkDensityProgress.txt","\nTree meshes saved; rebuilding vines.");
        OysterVineSetup.Build();
        File.AppendAllText("ArtCaptures/OysterForest/StalkDensityProgress.txt","\nCOMPLETE: tree and vine meshes saved into Scene_World.");
    }
    static void BakeStandalone(OysterTreePlatforms p)
    {
        var group=p.GetComponent<LODGroup>();Mesh stalk=null;
        var id=GlobalObjectId.GetGlobalObjectIdSlow(p.gameObject);string key=id.targetObjectId.ToString("X")+"_"+id.targetPrefabId.ToString("X");
        var lods=group.GetLODs();
        for(int l=0;l<lods.Length;l++)foreach(var f in lods[l].renderers.Where(r=>r&&(r.name=="Canopy"||r.name=="Stalk")).Select(r=>r.GetComponent<MeshFilter>()).Distinct()){
            var mesh=OysterForestGeometry.Build(Vector3.zero,p.height,p.stemRadius,p.variant,l>0,f.name=="Canopy",p.layers,p.width,p.bearing,giant:p.giant);
            var map=f.transform.worldToLocalMatrix*p.transform.localToWorldMatrix;mesh.vertices=mesh.vertices.Select(map.MultiplyPoint3x4).ToArray();mesh.RecalculateNormals();mesh.RecalculateBounds();
            string path=Folder+"/Standalone_"+key+"_"+f.name+"_"+l+".asset";var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!saved){saved=mesh;AssetDatabase.CreateAsset(saved,path);}else{saved.Clear();saved.indexFormat=mesh.indexFormat;saved.vertices=mesh.vertices;saved.normals=mesh.normals;saved.colors=mesh.colors;saved.uv=mesh.uv;saved.triangles=mesh.triangles;saved.RecalculateBounds();saved.UploadMeshData(false);Object.DestroyImmediate(mesh);EditorUtility.SetDirty(saved);}
            foreach(var mf in f.GetComponentsInChildren<MeshFilter>(true)){Undo.RecordObject(mf,"Bake varied standalone mesh");mf.sharedMesh=saved;PrefabUtility.RecordPrefabInstancePropertyModifications(mf);}
            if(l==0&&f.name=="Stalk")stalk=saved;
        }
        if(stalk)foreach(var c in p.GetComponentsInChildren<MeshCollider>(true)){Undo.RecordObject(c,"Refresh stalk collider");c.sharedMesh=stalk;PrefabUtility.RecordPrefabInstancePropertyModifications(c);}
        group.RecalculateBounds();PrefabUtility.RecordPrefabInstancePropertyModifications(group);
    }
}
