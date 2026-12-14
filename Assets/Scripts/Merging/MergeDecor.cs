using UnityEngine;
using UnityEngine.SceneManagement;

// Only the authored crystal groups and the experiment's shell clusters grant properties.
public sealed class MergeDecor : MonoBehaviour
{
    internal MergeProperty property;

    internal static void Install(SmoothFirstPersonController player)
    {
        var scene = player.gameObject.scene;
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name != "Tutorial Hollow Contents") continue;
            foreach (Transform group in root.transform)
            {
                if (group.name != "Exit Sky Crystals" && group.name != "Exit Glow Decor") continue;
                foreach (var mesh in group.GetComponentsInChildren<MeshFilter>())
                    if (mesh.sharedMesh) Sensor(mesh, MergeProperty.Resonance);
            }
        }

        var pebbles = Resources.Load<GameObject>("MergePebbles");
        if (!pebbles) return;
        Vector3[] probes = { new(9, 5, -3), new(26, 5, 2), new(-33, 9, -98) };
        foreach (var probe in probes)
        {
            if (!scene.GetPhysicsScene().Raycast(probe, Vector3.down, out var hit, 32, player.GroundLayers, QueryTriggerInteraction.Ignore)) continue;
            var rock = Instantiate(pebbles, hit.point, Quaternion.FromToRotation(Vector3.up, hit.normal));
            SceneManager.MoveGameObjectToScene(rock, scene);
            rock.transform.localScale = Vector3.one * 0.68f;
            foreach (var c in rock.GetComponentsInChildren<Collider>()) c.enabled = false;
            Sensor(rock.GetComponent<MeshFilter>(), MergeProperty.Weight);
        }
    }

    static void Sensor(MeshFilter mesh, MergeProperty property)
    {
        var sensor = new GameObject("Merge contact " + property) { layer = 2 };
        sensor.transform.SetParent(mesh.transform, false);
        var box = sensor.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = mesh.sharedMesh.bounds.center;
        box.size = mesh.sharedMesh.bounds.size;
        sensor.AddComponent<MergeDecor>().property = property;
    }
}
