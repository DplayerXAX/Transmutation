using System;
using System.IO;
using System.Linq;
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Turns inspected runtime giants into persistent edit-time meshes; never needs ExecuteAlways.</summary>
public static class OysterGiantSceneBake
{
    const string Folder="Assets/Generated/WorldForestGiants";
    const string Snapshot="ArtCaptures/OysterForest/GiantBakeSnapshot.tsv";
    static readonly string[] Parts={"Crown membranes","Crown membranes distant","Tensioned silk strands","Tensioned silk strands distant"};
    static T Resolve<T>(string id) where T:UnityEngine.Object {
        if(!GlobalObjectId.TryParse(id,out var key))throw new InvalidOperationException("Invalid saved scene object ID");
        var value=GlobalObjectId.GlobalObjectIdentifierToObjectSlow(key) as T;
        if(!value)throw new InvalidOperationException("Saved scene object no longer exists: "+id);
        return value;
    }
    [MenuItem("Tools/Capstone/World Map/Capture Runtime Giant Shapes For Baking")]
    public static void CaptureRuntime()
    {
        var owner=UnityEngine.Object.FindFirstObjectByType<OysterForestVisuals>(UnityEngine.FindObjectsInactive.Include);if(!owner)throw new InvalidOperationException("Enter Play in Scene_World first.");var lines=owner.ThickStalkTrees.Select(t=>{var p=t.GetComponent<OysterTreePlatforms>();var c=t.GetComponent<UnityEngine.CapsuleCollider>();var foot=c.center-UnityEngine.Vector3.up*c.height*.5f;var group=t.GetComponentInParent<UnityEngine.LODGroup>(true);var fields=new System.Collections.Generic.List<string>{UnityEditor.GlobalObjectId.GetGlobalObjectIdSlow(t.gameObject).ToString()};foreach(float n in new[]{foot.x,foot.y,foot.z,p.height,p.stemRadius,p.width,p.bearing})fields.Add(n.ToString("R",System.Globalization.CultureInfo.InvariantCulture));fields.Add(p.variant.ToString());fields.Add(p.layers.ToString());foreach(var name in new[]{"Crown membranes","Crown membranes distant","Tensioned silk strands","Tensioned silk strands distant"})fields.Add(UnityEditor.GlobalObjectId.GetGlobalObjectIdSlow(group.GetComponentsInChildren<UnityEngine.MeshFilter>(true).Single(f=>f.name==name)).ToString());return string.Join("\t",fields);}).ToArray();System.IO.File.WriteAllLines("ArtCaptures/OysterForest/GiantBakeSnapshot.tsv",lines);Debug.Log("Captured "+lines.Length+" giants. Exit Play, then bake them into the scene.");

    }

    [MenuItem("Tools/Capstone/World Map/Bake Inspected Giant Trees Into Scene")]
    public static void Bake()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play before baking.");
        var scene=SceneManager.GetActiveScene();
        if(scene.name!="Scene_World")throw new InvalidOperationException("Open Scene_World first.");
        var rows=File.ReadAllLines(Snapshot).Where(s=>!string.IsNullOrWhiteSpace(s)).Select(s=>s.Split('\t')).ToArray();
        if(rows.Length==0)throw new InvalidOperationException("No inspected giants to bake.");
        // Resolve every target before changing any reference.
        foreach(var row in rows){if(row.Length!=14)throw new InvalidOperationException("Malformed snapshot");Resolve<GameObject>(row[0]);for(int j=0;j<4;j++)Resolve<MeshFilter>(row[10+j]);}
        Directory.CreateDirectory("ArtCaptures/OysterForest/Backups");
        string backup="ArtCaptures/OysterForest/Backups/Scene_World.before-giants-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity";
        File.Copy(scene.path,backup,false);
        if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/Generated","WorldForestGiants");
        GameObject selected=null;
        for(int index=0;index<rows.Length;index++){
            var row=rows[index];var root=Resolve<GameObject>(row[0]);
            float F(int n)=>float.Parse(row[n],CultureInfo.InvariantCulture);
            Undo.RecordObject(root,"Bake oyster giant");
            var data=root.GetComponent<OysterBakedGiant>();if(!data)data=Undo.AddComponent<OysterBakedGiant>(root);
            Undo.RecordObject(data,"Giant shape settings");
            data.localFoot=new Vector3(F(1),F(2),F(3));data.height=F(4);data.stemRadius=F(5);data.width=F(6);data.bearing=F(7);data.variant=int.Parse(row[8]);data.layers=int.Parse(row[9]);
            for(int part=0;part<4;part++){
                var filter=Resolve<MeshFilter>(row[10+part]);bool crown=part<2,distant=part%2==1;
                var mesh=OysterForestGeometry.Build(data.localFoot,data.height,data.stemRadius,data.variant,distant,crown,data.layers,data.width,data.bearing,giant:true);
                var mapping=filter.transform.worldToLocalMatrix*root.transform.localToWorldMatrix;
                mesh.vertices=mesh.vertices.Select(mapping.MultiplyPoint3x4).ToArray();mesh.RecalculateNormals();mesh.RecalculateBounds();
                string path=$"{Folder}/Giant_{index+1:00}_{(crown?"Canopy":"Stalk")}_{(distant?"Far":"Near")}.asset";
                var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if(saved){saved.Clear();saved.indexFormat=mesh.indexFormat;saved.vertices=mesh.vertices;saved.normals=mesh.normals;saved.colors=mesh.colors;saved.uv=mesh.uv;saved.triangles=mesh.triangles;saved.RecalculateBounds();saved.UploadMeshData(false);UnityEngine.Object.DestroyImmediate(mesh);EditorUtility.SetDirty(saved);}else{saved=mesh;AssetDatabase.CreateAsset(saved,path);}
                AssetDatabase.SaveAssetIfDirty(saved);
                Undo.RecordObject(filter,"Assign persistent giant mesh");filter.sharedMesh=saved;PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
                foreach(var outline in filter.GetComponentsInChildren<MeshFilter>(true).Where(f=>f!=filter && f.name.StartsWith("Tree brown outline",StringComparison.Ordinal))){Undo.RecordObject(outline,"Assign giant rim mesh");outline.sharedMesh=saved;PrefabUtility.RecordPrefabInstancePropertyModifications(outline);}
            }
            // Awake at edit time; the existing streaming system can still switch this unit off at Play start.
            for(var at=root.transform;at;at=at.parent){if(!at.gameObject.activeSelf){Undo.RecordObject(at.gameObject,"Show baked giant");at.gameObject.SetActive(true);}}
            var group=root.GetComponentInParent<LODGroup>(true);Undo.RecordObject(group,"Giant LOD bounds");group.RecalculateBounds();PrefabUtility.RecordPrefabInstancePropertyModifications(group);
            EditorUtility.SetDirty(data);selected=root;
        }
        EditorSceneManager.MarkSceneDirty(scene);
        if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Could not save giant scene references");
        Selection.activeGameObject=selected;
        var renderer=selected.GetComponentInParent<LODGroup>(true).GetComponentsInChildren<MeshRenderer>(true).First(r=>r.name=="Tensioned silk strands");
        EditorWindow.GetWindow<SceneView>().LookAtDirect(renderer.bounds.center,Quaternion.LookRotation(new Vector3(1,-.1f,1)),renderer.bounds.size.y);
        Debug.Log($"Saved {rows.Length} permanent giant trees and 20 mesh assets in {scene.path}. Backup: {backup}");
    }
}
