using System;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

public static class OysterForestPhysicsValidation
{
    [MenuItem("Tools/Capstone/World Map/Validate Oyster Forest Physics (Play Mode)")]
    public static void Run()
    {
        if(!EditorApplication.isPlaying)throw new InvalidOperationException("Run in Play mode.");
        var report=new List<string>();
        void Check(bool condition,string message){if(!condition)throw new InvalidOperationException(message);report.Add("PASS "+message);}
        var settings=OysterForestSettings.Current;
        var owner=Object.FindFirstObjectByType<OysterForestVisuals>(FindObjectsInactive.Include);
        Check(owner!=null,"Main grove initialized");
        int authoredCount=owner.GetComponentsInChildren<OysterBakedGiant>(true).Length;
        Check(authoredCount>0 ? owner.ThickStalkTrees.Length==authoredCount : owner.ThickStalkTrees.Length>=Mathf.Min(5,settings.thickStalkCount) && owner.ThickStalkTrees.Length<=settings.thickStalkCount,"Authored or automatically selected thick stalk count: "+owner.ThickStalkTrees.Length);
        Check(owner.ThickStalkTrees.All(t=>{var c=t.GetComponent<CapsuleCollider>();var foot=t.TransformPoint(c.center-Vector3.up*c.height*.5f);var saved=t.GetComponent<OysterBakedGiant>();return saved ? Vector3.Distance(foot,t.TransformPoint(saved.localFoot))<.01f : new Vector2(foot.x-owner.ForestInteriorCenter.x,foot.z-owner.ForestInteriorCenter.z).magnitude<=owner.ForestInteriorRadius+.01f;}),"Giants retain authored feet; automatically selected giants lie inside the dense grove core");
        var giantSet=new HashSet<Transform>(owner.ThickStalkTrees);
        var treeCapsules=owner.GetComponentsInChildren<CapsuleCollider>(true).Where(c=>c.GetComponentInParent<LODGroup>(true)!=null).ToArray();
        float ordinaryMaximum=treeCapsules.Where(c=>!giantSet.Contains(c.transform)).Max(c=>c.height*Mathf.Abs(c.transform.lossyScale.y));
        Check(owner.GiantOriginalHeights.All(h=>h>=ordinaryMaximum*settings.thickMinimumSourceHeightFraction-.01f),"Only originally tall trees become giants");
        Check(owner.ThickStalkTrees.All(t=>t.GetComponent<CapsuleCollider>().height*Mathf.Abs(t.lossyScale.y)>ordinaryMaximum),"Every giant is taller than the tallest ordinary tree");
        Check(owner.ThickStalkTrees.All(t=>{var setup=t.GetComponent<OysterTreePlatforms>();return setup.giant && setup.width>=settings.thickCrownMultiplier*.75f-.001f && setup.layers==4;}),"Giant crowns stay enlarged, with four layers");
        Check(owner.ThickStalkTrees.All(t=>!t.GetComponent<CapsuleCollider>().enabled && t.GetComponentInParent<LODGroup>(true).GetComponentsInChildren<MeshCollider>(true).Any(c=>!c.convex)),"Giant stalk uses its tapered surface collider rather than an oversized capsule");
        Check(owner.ThickStalkTrees.All(t=>{var setup=t.GetComponent<OysterTreePlatforms>();float neck=OysterForestGeometry.StalkRadius(setup.stemRadius,1,true)*1.035f;float rear=setup.height*OysterForestGeometry.RadiusRatio*setup.width*(1-OysterForestGeometry.CapOffset(true,setup.layers-1,setup.layers))*OysterForestGeometry.Aspect(setup.variant,setup.layers-1);return neck<rear;}),"Full-width stalk top fits beneath the broader cap attachment without poking out");
        Check(owner.NarrowCrownTrees.Length==settings.narrowCrownCount,"Dense narrow crown selection: "+owner.NarrowCrownTrees.Length);
        Check(owner.ClearanceFailures==0 && owner.ClearanceConflicts==0,"Initial crown reservations have no conflicts");
        var platforms=owner.GetComponentsInChildren<OysterCapPlatform>(true);
        Check(platforms.Length>795,"Individual solid layers: "+platforms.Length);
        Check(platforms.All(p=>p.GetComponent<MeshCollider>().convex&&p.GetComponent<Rigidbody>().isKinematic),"All layer hulls are convex kinematic platforms");
        var controller=Object.FindFirstObjectByType<SmoothFirstPersonController>();
        Check(controller && platforms.All(p=>(controller.GroundLayers.value&(1<<p.gameObject.layer))!=0),"Platform layers participate in player ground and moving-support checks");
        Check(platforms.Any(p=>!p.Flexible)&&platforms.Any(p=>p.Flexible),"Small rigid and large yielding layers both exist");
        int flat=0,steep=0,up=0,down=0;
        for(int tree=0;tree<795;tree++){
            var values=Enumerable.Range(0,4).Select(l=>OysterForestGeometry.TiltDegrees(tree,l,4)).ToArray();
            if(values.All(a=>a==0))flat++;
            if(values.Any(a=>Mathf.Abs(a)>35))steep++;
            up+=values.Count(a=>a>0);down+=values.Count(a=>a<0);
            CheckAngle(values);
            CheckMiddle(values);
        }
        report.Add("PASS All non-top initial pitches are at most 20 degrees");
        Check(flat>200&&steep<40&&up>0&&down>0,$"Tilt distribution: horizontal trees={flat}, >35 degree trees={steep}, upward layers={up}, downward layers={down}");
        var scene=SceneManager.CreateScene("Oyster load validation",new CreateSceneParameters(LocalPhysicsMode.Physics3D));
        var objects=new List<GameObject>();
        try{
            OysterCapPlatform Make(string name,Vector3 position,bool flexible){
                var go=new GameObject(name);objects.Add(go);SceneManager.MoveGameObjectToScene(go,scene);go.transform.position=position;
                go.AddComponent<Rigidbody>().isKinematic=true;go.AddComponent<BoxCollider>().size=new Vector3(4,.25f,4);
                var cap=go.AddComponent<OysterCapPlatform>();cap.Initialize(2,flexible,Vector3.up);return cap;
            }
            var near=Make("near",Vector3.zero,true);var far=Make("far",new Vector3(10,0,0),true);var rigid=Make("rigid",new Vector3(20,0,0),false);
            for(int i=0;i<50;i++){
                near.ApplyLoad(near.transform.position+Vector3.right*.05f,Physics.gravity,.02f);
                far.ApplyLoad(far.transform.position+Vector3.right,Physics.gravity,.02f);
                rigid.ApplyLoad(rigid.transform.position+Vector3.right,Physics.gravity,.02f);
            }
            Check(far.CurrentTilt>near.CurrentTilt+1,"Equal weight at longer lever arm bends more");
            Check(rigid.CurrentTilt<.001f,"Small rigid layer ignores sustained load");
            for(int i=0;i<2000;i++)far.ApplyLoad(far.transform.position+Vector3.right,Physics.gravity*100,.02f);
            Check(far.CurrentTilt<=70.01f&&far.CurrentTilt>=69.5f,"Extreme sustained load stops at 70 degrees");
            var support=Make("standing load",new Vector3(30,0,0),true);
            // Exercise the real cooked oyster hull, rather than only the analytical load model.
            var source=platforms.Where(p=>p.Flexible).OrderBy(p=>p.CurrentTilt).First();
            support.GetComponent<BoxCollider>().enabled=false;
            support.transform.rotation=source.transform.rotation;support.transform.localScale=source.transform.lossyScale;
            var realHull=support.gameObject.AddComponent<MeshCollider>();realHull.convex=true;realHull.sharedMesh=source.GetComponent<MeshCollider>().sharedMesh;
            Physics.SyncTransforms();
            var bounds=realHull.bounds;
            Check(realHull.Raycast(new Ray(bounds.center+Vector3.up*(bounds.extents.y+2),Vector3.down),out var landing,bounds.size.y+4),"Real oyster collision hull cooks and receives a top raycast");
            support.Initialize(source.Radius,true,Vector3.up);
            var weight=new GameObject("dynamic standing probe");objects.Add(weight);SceneManager.MoveGameObjectToScene(weight,scene);
            weight.transform.position=landing.point+Vector3.up*1.2f;weight.AddComponent<SphereCollider>().radius=.25f;
            var rb=weight.AddComponent<Rigidbody>();rb.mass=1;rb.constraints=RigidbodyConstraints.FreezeRotation;rb.sleepThreshold=0;
            var physics=scene.GetPhysicsScene();
            for(int i=0;i<130;i++){support.Step(.02f);physics.Simulate(.02f);}
            Check(support.SupportedBodyCount>0 && rb.linearVelocity.y>-3,"Dynamic body stands on actual oyster hull instead of falling through");
            Check(support.CurrentTilt>.5f,"Real collision weight produces gradual bending");
            report.Add($"Measured supported load: tilt={support.CurrentTilt:F2} degrees, probe y={rb.position.y:F3}");
        }finally{foreach(var go in objects)if(go)Object.DestroyImmediate(go);SceneManager.UnloadSceneAsync(scene);}
        System.IO.Directory.CreateDirectory("ArtCaptures/OysterForest");
        System.IO.File.WriteAllLines("ArtCaptures/OysterForest/PhysicsValidation.txt",report);
        Debug.Log(string.Join("\n",report));
    }
    static void CheckMiddle(float[] values){if(values.Take(values.Length-1).Any(a=>Mathf.Abs(a)>20.001f))throw new InvalidOperationException("Non-top initial pitch exceeds 20 degrees");}
    static void CheckAngle(float[] values){if(values.Any(a=>Mathf.Abs(a)>45.01f))throw new InvalidOperationException("Initial pitch exceeds 45 degrees");}
}
