using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Persists a single authored tree's geometry without touching shared source meshes or saving scenes.</summary>
public static class OysterVariationMeshes
{
    public static void Bake(CapsuleCollider tree, Vector3 foot, float height, float radius,
        int variant, int layers, float width, float bearing, bool giant, string assetPrefix)
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play before baking.");
        var group=tree.GetComponentInParent<LODGroup>(true);
        string[] parts={"Crown membranes","Crown membranes distant","Tensioned silk strands","Tensioned silk strands distant"};
        var filters=parts.Select(name=>group.GetComponentsInChildren<MeshFilter>(true).Single(f=>f.name==name)).ToArray();
        for(int i=0;i<4;i++) {
            var filter=filters[i];
            var mesh=OysterForestGeometry.Build(foot,height,radius,variant,i%2==1,i<2,layers,width,bearing,giant:giant);
            var mapping=filter.transform.worldToLocalMatrix*tree.transform.localToWorldMatrix;
            mesh.vertices=mesh.vertices.Select(mapping.MultiplyPoint3x4).ToArray();mesh.RecalculateNormals();mesh.RecalculateBounds();
            string path=assetPrefix+"_"+(i<2?"Canopy":"Stalk")+"_"+(i%2==1?"Far":"Near")+".asset";
            var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(saved) {
                saved.Clear();saved.indexFormat=mesh.indexFormat;saved.vertices=mesh.vertices;saved.normals=mesh.normals;
                saved.colors=mesh.colors;saved.uv=mesh.uv;saved.triangles=mesh.triangles;saved.RecalculateBounds();saved.UploadMeshData(false);
                UnityEngine.Object.DestroyImmediate(mesh);EditorUtility.SetDirty(saved);
            } else {saved=mesh;AssetDatabase.CreateAsset(saved,path);}
            AssetDatabase.SaveAssetIfDirty(saved);
            foreach(var target in filter.GetComponentsInChildren<MeshFilter>(true).Where(f=>f==filter || f.name.StartsWith("Tree brown outline",StringComparison.Ordinal))) {
                Undo.RecordObject(target,"Assign saved oyster variation");target.sharedMesh=saved;
                PrefabUtility.RecordPrefabInstancePropertyModifications(target);
            }
        }
        Undo.RecordObject(group,"Refresh oyster variation bounds");group.RecalculateBounds();
        PrefabUtility.RecordPrefabInstancePropertyModifications(group);
    }

    [MenuItem("Tools/Capstone/World Map/Rebake Selected Slender Trees (No Scene Save)")]
    public static void RebakeSelectedSlenderTrees()
    {
        var forest=UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()
            .SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).Single(t=>t.name.StartsWith("02 Placeholder forest",StringComparison.Ordinal));
        var trees=forest.GetComponentsInChildren<CapsuleCollider>(true).Where(c=>c.GetComponentInParent<LODGroup>(true)).ToArray();
        var heights=OysterForestVisuals.TargetHeights(trees);
        foreach(var tree in trees.Where(t=>t.GetComponent<OysterSlenderTree>() && Selection.transforms.Any(s=>t.transform.IsChildOf(s)))) {
            var slender=tree.GetComponent<OysterSlenderTree>();
            float h=heights[tree]/Mathf.Abs(tree.transform.lossyScale.y);
            var path=AssetDatabase.GetAssetPath(tree.GetComponentInParent<LODGroup>(true).GetComponentsInChildren<MeshFilter>(true).Single(f=>f.name=="Crown membranes").sharedMesh);
            if(!path.EndsWith("_Canopy_Near.asset",StringComparison.Ordinal))throw new InvalidOperationException("Not an owned slender mesh");
            Bake(tree,tree.center-Vector3.up*tree.height*.5f,h,Mathf.Min(tree.radius,h*.035f)*slender.stalkMultiplier,
                Array.IndexOf(trees,tree),OysterForestGeometry.Layers(heights[tree]),slender.crownMultiplier,0,false,path.Replace("_Canopy_Near.asset",""));
        }
        SceneView.RepaintAll();
    }
}
