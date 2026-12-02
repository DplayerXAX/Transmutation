using UnityEditor;
using UnityEngine;

/// <summary>Keep the grove's serialized material references and the placeable prefabs in sync.</summary>
[InitializeOnLoad]
public static class OysterTreeMaterialSync
{
    static readonly string[,] Paths = {
        { "Assets/Materials/World/OysterTrees/OysterTree_Caps.mat", "Assets/Generated/WorldForestFinish/ForestCrown_OrganicInk.mat" },
        { "Assets/Materials/World/OysterTrees/OysterTree_Stalk.mat", "Assets/Generated/WorldForestFinish/ForestVines_OrganicInk.mat" },
        { "Assets/Materials/World/OysterTrees/OysterTree_Outline.mat", "Assets/Generated/WorldForestFinish/TreeDarkBrownOutline.mat" }
    };
    static readonly int[,] Previous = new int[3,2];
    static bool initialized;
    static double nextCheck, saveAt;
    static OysterTreeMaterialSync() { EditorApplication.update += Update; }
    static void Update()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.timeSinceStartup < nextCheck) return;
        nextCheck = EditorApplication.timeSinceStartup + .25;
        for (int pair=0; pair<3; pair++)
        {
            var a=AssetDatabase.LoadAssetAtPath<Material>(Paths[pair,0]);
            var b=AssetDatabase.LoadAssetAtPath<Material>(Paths[pair,1]);
            if (!a || !b) continue;
            int ca=a.ComputeCRC(), cb=b.ComputeCRC();
            // Establish a baseline without overwriting edits when scripts reload.
            if (initialized && (ca!=Previous[pair,0] || cb!=Previous[pair,1]))
            {
                bool fromA=ca!=Previous[pair,0];
                if (fromA && cb!=Previous[pair,1] && Selection.activeObject==b) fromA=false;
                var source=fromA?a:b; var target=fromA?b:a;
                Undo.RecordObject(target,"Synchronize oyster tree material");
                target.shader=source.shader;
                target.CopyPropertiesFromMaterial(source);
                EditorUtility.SetDirty(target);
                saveAt=EditorApplication.timeSinceStartup+1;
                SceneView.RepaintAll(); EditorApplication.QueuePlayerLoopUpdate();
            }
            Previous[pair,0]=a.ComputeCRC(); Previous[pair,1]=b.ComputeCRC();
        }
        initialized=true;
        if (saveAt>0 && EditorApplication.timeSinceStartup>=saveAt)
        {
            saveAt=0;
            foreach (string path in Paths)
            {
                var material=AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material) AssetDatabase.SaveAssetIfDirty(material);
            }
        }
    }
}

