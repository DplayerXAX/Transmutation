using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Gives Scene_World the audio setup Scene_Daniel has, when the scene loads: Wwise init, the AudioManager
/// with the event bank (Resources/AudioEvents), the spire climb channel, the climb reach sound, and the
/// region music (flower field, cave, mining island). Done at load time so rebuilding the scene keeps it.
/// Anything the scene already has is left alone.
/// Also starts the tutorial music (TutorialMusicRoute) where there is an underground tutorial: in Scene_World (the
/// group "Underground Tutorial - Forest exit") and in the standalone Scene_Tutorial, which gets the same Wwise
/// init, AudioManager, listener and footsteps so the music can be tried there without loading the world.
/// </summary>
public static class SceneAudioBoot
{
    private static readonly string[] Scenes = { RegionTitles.WorldSceneName };
    private const string TutorialScene = "Scene_Tutorial";
    private const string WorldTutorialGroup = "Underground Tutorial — Forest exit";
    private static bool hooked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { hooked = false; AudioManager.HoldStartMusic = false; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Hook()
    {
        if (hooked) return;
        // With domain reload off the handler survives from the last Play: never twice.
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        hooked = true;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        bool world = System.Array.IndexOf(Scenes, scene.name) >= 0, tutorial = scene.name == TutorialScene;
        // A new main scene starts its music by itself unless a tutorial below says otherwise.
        if (mode == LoadSceneMode.Single) AudioManager.HoldStartMusic = false;
        if (!world && !tutorial) return;

        var root = new GameObject("Audio (runtime)");
        SceneManager.MoveGameObjectToScene(root, scene);

        if (Object.FindFirstObjectByType<AkInitializer>() == null)
        {
            var wwise = new GameObject("WwiseGlobal (runtime)");
            SceneManager.MoveGameObjectToScene(wwise, scene);
            wwise.AddComponent<AkInitializer>();
        }

        Camera cam = Camera.main;
        if (cam != null && Object.FindFirstObjectByType<AkAudioListener>() == null) cam.gameObject.AddComponent<AkAudioListener>();

        if (AudioManager.Instance == null && Object.FindFirstObjectByType<AudioManager>() == null)
        {
            var go = new GameObject("AudioManager");
            go.transform.SetParent(root.transform);
            go.AddComponent<AudioManager>().SetBank(Resources.Load<AudioEventBank>("AudioEvents"));
        }

        HangingSpire spire = Object.FindFirstObjectByType<HangingSpire>();
        if (spire != null && spire.GetComponent<ClimbMusicChannel>() == null)
            spire.gameObject.AddComponent<ClimbMusicChannel>().layerEvent = "BGM_climb";

        HandClimber climber = Object.FindFirstObjectByType<HandClimber>();
        if (climber != null && climber.GetComponent<ClimbReachSound>() == null) climber.gameObject.AddComponent<ClimbReachSound>();

        FirstPersonBody body = Object.FindFirstObjectByType<FirstPersonBody>();
        if (body != null && body.GetComponent<Footsteps>() == null) body.gameObject.AddComponent<Footsteps>();

        if (world && Object.FindFirstObjectByType<RegionMusicChannel>() == null) AddWorldRegions(root.transform);
        AddTutorialMusic(root.transform, world);
    }

    // The tutorial music follows the player through the underground tutorial. Its object stands at the tutorial's
    // origin (the group's place and turn in Scene_World, the world origin in Scene_Tutorial) but is not parented to
    // the group, so switching the group off cannot leave the music hanging.
    private static void AddTutorialMusic(Transform parent, bool world)
    {
        if (Object.FindFirstObjectByType<TutorialMusicRoute>() != null) return;
        var go = new GameObject("Tutorial music (runtime)");
        go.transform.SetParent(parent);
        if (world)
        {
            GameObject group = GameObject.Find(WorldTutorialGroup);
            if (group == null) { Object.Destroy(go); return; }
            go.transform.SetPositionAndRotation(group.transform.position, group.transform.rotation);
        }
        go.AddComponent<TutorialMusicRoute>();
        // The game music waits: the route starts it when the player leaves the tutorial (or at once if it gives up).
        AudioManager.HoldStartMusic = true;
    }

    // Region music for the world map; the region shapes are the same ones the region titles use.
    private static void AddWorldRegions(Transform parent)
    {
        // One list for both, so a region's music and its title change at the same place.
        foreach (RegionTitles.Region r in RegionTitles.WorldMapRegions())
        {
            string layer = r.name == "Flower Field" ? "BGM_flowers" : r.name == "Cave" ? "BGM_hungrycave"
                : r.name == "Mining Island" ? "BGM_island" : null;
            if (layer != null && r.musicFade > 0f) Region(parent, r.name, layer, r.centre, r.radius, r.heightRange, r.musicFade);
        }
    }

    private static void Region(Transform parent, string name, string layer, Vector3 centre, float radius, Vector2 heights, float fade)
    {
        var go = new GameObject("Region Music - " + name);
        go.transform.SetParent(parent);
        go.transform.position = centre;
        var ch = go.AddComponent<RegionMusicChannel>();
        ch.layerEvent = layer;
        ch.radius = radius;
        ch.heightRange = heights;
        ch.fadeDistance = fade;
    }
}
