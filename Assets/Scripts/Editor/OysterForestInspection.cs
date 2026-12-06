using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Visit the runtime grove without saving a scene or changing the player's saved spawn.</summary>
[InitializeOnLoad]
public static class OysterForestInspection
{
    const string Pending="OysterForestInspection.Pending";
    const string Started="OysterForestInspection.Started";
    static OysterForestInspection(){if(SessionState.GetBool(Pending,false))EditorApplication.update+=WaitForGrove;}

    [MenuItem("Tools/Capstone/World Map/Visit Giant Oyster Trees")]
    public static void Visit()
    {
        SessionState.SetBool(Pending,true);
        SessionState.SetFloat(Started,(float)EditorApplication.timeSinceStartup);
        EditorApplication.update-=WaitForGrove;
        EditorApplication.update+=WaitForGrove;
        if(!EditorApplication.isPlaying)EditorApplication.EnterPlaymode();
    }
    static void WaitForGrove()
    {
        if(EditorApplication.timeSinceStartup-SessionState.GetFloat(Started,0)>90){Finish();Debug.LogWarning("Giant inspection timed out. Open Scene_World and try again.");return;}
        if(!EditorApplication.isPlaying || EditorApplication.isCompiling)return;
        var owner=Object.FindFirstObjectByType<OysterForestVisuals>(FindObjectsInactive.Include);
        var player=Object.FindFirstObjectByType<SmoothFirstPersonController>();
        if(!owner || owner.ThickStalkTrees==null || owner.ThickStalkTrees.Length==0 || !player)return;
        var tree=owner.ThickStalkTrees.Where(t=>t).OrderByDescending(t=>t.GetComponent<CapsuleCollider>().height*Mathf.Abs(t.lossyScale.y)).First();
        var capsule=tree.GetComponent<CapsuleCollider>();
        var foot=tree.TransformPoint(capsule.center-Vector3.up*capsule.height*.5f);
        float height=capsule.height*Mathf.Abs(tree.lossyScale.y);
        var body=player.GetComponent<Rigidbody>();
        var position=foot+new Vector3(-16,3,18);
        body.position=position;body.linearVelocity=Vector3.zero;
        var direction=foot+Vector3.up*height*.6f-position;
        player.SetLook(Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg,-Mathf.Atan2(direction.y,new Vector2(direction.x,direction.z).magnitude)*Mathf.Rad2Deg);
        Selection.activeGameObject=tree.gameObject;
        var view=EditorWindow.GetWindow<SceneView>();
        view.LookAtDirect(foot+Vector3.up*height*.5f,Quaternion.LookRotation(new Vector3(16,-3,-18)),height*.8f);
        Finish();
        Debug.Log($"Visiting giant oyster tree: foot {foot}, height {height:F1}m. Play mode remains running; forest streaming wakes nearby trees automatically.");
    }
    static void Finish(){SessionState.SetBool(Pending,false);EditorApplication.update-=WaitForGrove;}
}
