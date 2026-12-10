using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Explicit save: isolate each original tree's mesh references so its authored parameters cannot overwrite a clone.</summary>
public static class OysterForestAlignedBake
{
    const string Folder="Assets/Generated/WorldForestAlignedOysters";
    [MenuItem("Tools/Capstone/World Map/Bake Individually Aligned Oyster Trees Into Scene")]
    public static void Bake()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play first.");
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(scene.name!="Scene_World")throw new InvalidOperationException("Open Scene_World first.");
        System.IO.File.Copy(scene.path,"ArtCaptures/OysterForest/Backups/Scene_World.before-individual-tree-meshes-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity");
        if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/Generated","WorldForestAlignedOysters");
        var forest=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).First(t=>t.name.StartsWith("02 Placeholder forest",StringComparison.Ordinal));
        var trees=forest.GetComponentsInChildren<CapsuleCollider>(true).Where(c=>c.GetComponentInParent<LODGroup>(true)).ToArray();var heights=OysterForestVisuals.TargetHeights(trees);
        string[] parts={"Crown membranes","Crown membranes distant","Tensioned silk strands","Tensioned silk strands distant"};int count=0;
        AssetDatabase.StartAssetEditing();try{
            for(int i=0;i<trees.Length;i++){
                var c=trees[i];var b=c.GetComponent<OysterBakedGiant>();var thin=c.GetComponent<OysterSlenderTree>();var group=c.GetComponentInParent<LODGroup>(true);
                float h=b?b.height:heights[c]/Mathf.Abs(c.transform.lossyScale.y),radius=b?b.stemRadius:OysterStalkVariation.Resolve(c,Mathf.Min(c.radius,h*.035f))*(thin?thin.stalkMultiplier:1);
                var foot=b?b.localFoot:c.center-Vector3.up*c.height*.5f;int shape=b?b.variant:i,layers=b?b.layers:OysterForestGeometry.Layers(heights[c]);float width=b?b.width:thin?thin.crownMultiplier:1,bearing=b?b.bearing:0;
                string key=GlobalObjectId.GetGlobalObjectIdSlow(c.gameObject).targetObjectId.ToString("X");
                for(int part=0;part<parts.Length;part++){
                    var filter=group.GetComponentsInChildren<MeshFilter>(true).Single(f=>f.name==parts[part]);string path=Folder+"/Tree_"+key+"_"+part+".asset";
                    var mesh=OysterForestGeometry.Build(foot,h,radius,shape,part%2==1,part<2,layers,width,bearing,giant:b!=null);
                    var map=filter.transform.worldToLocalMatrix*c.transform.localToWorldMatrix;mesh.vertices=mesh.vertices.Select(map.MultiplyPoint3x4).ToArray();mesh.RecalculateNormals();mesh.RecalculateBounds();
                    var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if(!saved){saved=mesh;AssetDatabase.CreateAsset(saved,path);}else{saved.Clear();saved.indexFormat=mesh.indexFormat;saved.vertices=mesh.vertices;saved.normals=mesh.normals;saved.colors=mesh.colors;saved.uv=mesh.uv;saved.triangles=mesh.triangles;saved.RecalculateBounds();saved.UploadMeshData(false);UnityEngine.Object.DestroyImmediate(mesh);EditorUtility.SetDirty(saved);}
                    foreach(var f in filter.GetComponentsInChildren<MeshFilter>(true)){
                        Undo.RecordObject(f,"Assign individually aligned oyster mesh");f.sharedMesh=saved;PrefabUtility.RecordPrefabInstancePropertyModifications(f);
                        var collider=f.GetComponent<MeshCollider>();if(collider){Undo.RecordObject(collider,"Refresh oyster collision mesh");collider.sharedMesh=saved;PrefabUtility.RecordPrefabInstancePropertyModifications(collider);}
                    }count++;
                }
                Undo.RecordObject(group,"Update aligned oyster LOD bounds");group.RecalculateBounds();PrefabUtility.RecordPrefabInstancePropertyModifications(group);
            }
        }finally{AssetDatabase.StopAssetEditing();}
        AssetDatabase.SaveAssets();UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);if(!UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Scene save failed.");
        System.IO.File.WriteAllText("ArtCaptures/OysterForest/IndividualTreeBake.txt","Saved "+trees.Length+" individually aligned trees and "+count+" persistent mesh references; source capsules, global IDs, hierarchy and materials preserved.");
        Debug.Log("Saved individually aligned oyster trees: "+trees.Length);
    }
}
