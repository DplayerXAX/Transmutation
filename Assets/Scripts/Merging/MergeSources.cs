using UnityEngine;
using UnityEngine.SceneManagement;

// References to the original prefab assets. The experiment owns only their placement.
public sealed class MergeSources : ScriptableObject
{
    public Creature[] sources;
    public FireSource heater;

    public Creature Spawn(PlayerMergeController owner, Creature prefab, Vector3 point)
    {
        if (!prefab) return null;
        var scene = owner.gameObject.scene;
        if (!scene.GetPhysicsScene().Raycast(point + Vector3.up*1.5f, Vector3.down, out var hit,
            30, owner.Player.GroundLayers, QueryTriggerInteraction.Ignore)) return null;
        float lift = prefab is FireFlower ? 0.05f : prefab is BirdCreature or Boomerang or LightMoth ? 1.6f : 0.85f;
        var c = Instantiate(prefab, hit.point + Vector3.up*lift, Quaternion.identity);
        if (scene != c.gameObject.scene) SceneManager.MoveGameObjectToScene(c.gameObject, scene);
        return c;
    }

    public void Populate(PlayerMergeController owner)
    {
        // The open floor of the first chamber, away from the existing tutorial route.
        Vector3[] points = { new(5,2,-6), new(10,2,1), new(14,2,-5), new(19,2,-2), new(23,2,4), new(28,2,-3) };
        for (int i = 0; i < points.Length; i++) Spawn(owner, sources[i+4], points[i]);
        Spawn(owner, heater, new Vector3(23,2,-2));
        Spawn(owner, sources[5], new Vector3(12,2,1));
        Spawn(owner, sources[5], new Vector3(10,2,3));
    }
}
