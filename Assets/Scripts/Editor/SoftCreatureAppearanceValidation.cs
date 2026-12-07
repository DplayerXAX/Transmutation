using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

public static class SoftCreatureAppearanceValidation
{
    [MenuItem("Tools/Creatures/Validate Soft Creature Appearance (Play Mode)")]
    public static void Run()
    {
        if(!EditorApplication.isPlaying)throw new InvalidOperationException("Enter Play first.");
        var report=new System.Collections.Generic.List<string>();
        void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);report.Add("PASS "+message);}
        var scene=SceneManager.CreateScene("Soft Appearance Validation "+Guid.NewGuid(),new CreateSceneParameters(LocalPhysicsMode.Physics3D));
        try {
            foreach(string path in new[]{SoftCreatureAppearanceSetup.SquirrelPath,"Assets/Generated/WorldForestFinish/WorldForestSquirrel.prefab",SoftCreatureAppearanceSetup.BirdPath}) {
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);var instance=Object.Instantiate(prefab);SceneManager.MoveGameObjectToScene(instance,scene);
                try {
                    var creature=instance.GetComponent<Creature>();var body=instance.GetComponent<Rigidbody>();var motion=instance.GetComponentInChildren<SoftCreatureMotion>(true);var renderer=motion.GetComponent<MeshRenderer>();var mesh=motion.GetComponent<MeshFilter>().sharedMesh;
                    Check(creature && body && instance.GetComponent<Collider>() && (!(creature is BirdCreature) || instance.GetComponent<WebCapture>()),path+": original physics/capture components present");
                    Check(motion && EditorUtility.IsPersistent(mesh) && mesh.vertexCount>500 && mesh.subMeshCount==3,"Persistent soft mesh and motion controller");
                    Check(renderer.sharedMaterials.All(m=>m && m.shader.name=="Capstone/Creatures/SoftReferenceSkin"&&!ShaderUtil.ShaderHasError(m.shader)),"All skin material passes compile");
                    var rig=mesh.colors;bool bird=creature is BirdCreature;
                    Check(bird ? rig.Any(c=>c.r==3&&c.g>.9f)&&rig.Any(c=>c.r==4&&c.g>.9f) : rig.Any(c=>c.r==0)&&rig.Any(c=>c.r==1)&&rig.Any(c=>c.r==2&&c.g>.9f),"Body, locomotor surface and free appendage deformation weights");
                    creature.SetSimulationEnabled(true);body.linearVelocity=Vector3.forward*2;body.angularVelocity=new Vector3(.2f,.3f,.4f);
                    var pos=instance.transform.position;var velocity=body.linearVelocity;var angular=body.angularVelocity;float clock=motion.Clock;
                    motion.Step(.4f);Check(motion.Clock>clock && motion.Travel>.5f,"Alive locomotion advances visual phase and travel waves");
                    Check(instance.transform.position==pos && body.linearVelocity==velocity && body.angularVelocity==angular,"Animation never takes ownership of root position or Rigidbody velocity");
                    creature.SetSimulationEnabled(false);clock=motion.Clock;float travel=motion.Travel;motion.Step(.4f);Check(motion.Clock==clock&&motion.Travel==travel,"Semantic pause freezes phase and locomotor deformation");
                    creature.SetSimulationEnabled(true);body.linearVelocity=Vector3.zero;motion.Step(.5f);Check(bird || motion.Travel==0,"Idle squirrel retains breathing/sensing without foot locomotion");
                    creature.Die();motion.Step(.2f);var block=new MaterialPropertyBlock();renderer.GetPropertyBlock(block);Check(block.GetFloat("_MotionAmount")==0,"Death stops breathing and appendage motion");
                } finally {Object.DestroyImmediate(instance);}
            }
            Directory.CreateDirectory("ArtCaptures/SoftCreatureAppearance");File.WriteAllLines("ArtCaptures/SoftCreatureAppearance/Validation.txt",report);Debug.Log(string.Join("\n",report));
        } finally {SceneManager.UnloadSceneAsync(scene);}
    }
}
