using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// While the camera is in the sealed part of the underground tutorial (Scene_World), the surface above it cannot be
/// seen, so it is neither drawn nor simulated (2026-12-13, Daniel: the tutorial stuttered; the picture must not change).
///   - Drawing: every renderer entirely above the highest cave ceiling, or entirely outside the tutorial block, is
///     hidden with forceRenderingOff (about 39,000 of them; draw calls about 10,000 -> 2,200 at the spawn). Only the
///     renderers this hid are shown again, and only if nothing else has switched them back on meanwhile.
///   - Simulation: CreatureSleep pauses creatures outside the cave (OutsideCave) as if they were far away, and
///     FluidNearPlayer stops the surface water as it does in the dark caves.
/// "Sealed" ends within openWithin of the exit tunnel's mouth, before any of the surface can show down the ramp, and
/// when the camera leaves the block some other way (a teleport). Coming back down past sealBeyond seals it again.
/// Added at run time in scenes with the tutorial group; nothing is saved in a scene.
/// </summary>
public sealed class TutorialSurfaceCull : MonoBehaviour
{
    public static TutorialSurfaceCull Active { get; private set; }
    /// <summary>True while the surface is hidden and asleep.</summary>
    public static bool Sealed => Active != null && Active.isSealed;
    /// <summary>Off: nothing is hidden or paused (for comparisons).</summary>
    public static bool Use = true;

    [Tooltip("Tutorial metres: above every cave ceiling away from the exit mouth (the highest is 23.3).")]
    public float ceiling = 24f;
    [Tooltip("The exit tunnel's mouth, tutorial metres (TutorialExitSequence.path, mouthAlong along its third stretch).")]
    public Vector3 mouth = new Vector3(-55.2f, 33f, -20.7f);
    [Tooltip("The surface comes back when the camera is this close to the mouth (flat metres). The straight ramp up to " +
             "the mouth starts about 32 m from it.")]
    public float openWithin = 45f;
    [Tooltip("... and goes again beyond this.")]
    public float sealBeyond = 52f;
    [Tooltip("The tutorial block, tutorial metres (as TutorialMusicRoute's).")]
    public Vector3 blockMin = new Vector3(-90f, -32f, -130f), blockMax = new Vector3(105f, 34f, 56f);
    [Tooltip("Seconds after sealing at which renderers made while the world loads are looked for again.")]
    public float[] rescanAfter = { 4f, 12f, 30f, 60f };

    [Header("Runtime State (Read Only)")]
    [SerializeField] private bool isSealed;
    [SerializeField] private int hiddenCount;

    private readonly List<Renderer> hidden = new List<Renderer>();
    private Bounds worldBlock;
    private float sealedAt;
    private int nextRescan;
    private Transform playerRoot, playerVisual;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        Active = null;
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name != WorldMapTerrain.TutorialRootName) continue;
            var go = new GameObject("Tutorial surface cull (runtime)");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.SetPositionAndRotation(root.transform.position, root.transform.rotation);
            go.AddComponent<TutorialSurfaceCull>();
            return;
        }
    }

    private void Awake()
    {
        if (Active != null && Active != this) { Destroy(this); return; }
        Active = this;
        worldBlock = new Bounds(transform.TransformPoint(blockMin), Vector3.zero);
        for (int i = 0; i < 8; i++)
            worldBlock.Encapsulate(transform.TransformPoint(new Vector3((i & 1) == 0 ? blockMin.x : blockMax.x,
                (i & 2) == 0 ? blockMin.y : blockMax.y, (i & 4) == 0 ? blockMin.z : blockMax.z)));
        WorldStreaming.ObjectWoke += OnWoke;
    }

    private void OnDestroy()
    {
        WorldStreaming.ObjectWoke -= OnWoke;
        Unseal();
        if (Active == this) Active = null;
    }

    /// <summary>True while sealed for a point outside the cave: above every ceiling or outside the block.</summary>
    public static bool OutsideCave(Vector3 world) => Sealed && Active.Outside(world);

    private bool Outside(Vector3 world)
    {
        Vector3 p = transform.InverseTransformPoint(world);
        return p.y > ceiling || p.x < blockMin.x || p.x > blockMax.x || p.z < blockMin.z || p.z > blockMax.z || p.y < blockMin.y;
    }

    private void Update()
    {
        Camera view = Camera.main;
        if (view == null) return;
        Vector3 p = transform.InverseTransformPoint(view.transform.position);
        bool inBlock = p.x >= blockMin.x && p.x <= blockMax.x && p.z >= blockMin.z && p.z <= blockMax.z &&
                       p.y >= blockMin.y && p.y <= ceiling;
        float toMouth = new Vector2(p.x - mouth.x, p.z - mouth.z).magnitude;
        if (isSealed)
        {
            if (!Use || !inBlock || toMouth < openWithin) Unseal();
            else if (nextRescan < rescanAfter.Length && Time.time - sealedAt >= rescanAfter[nextRescan])
            {
                nextRescan++;
                HideAll();
            }
        }
        else if (Use && inBlock && toMouth > sealBeyond) Seal();
    }

    private void Seal()
    {
        isSealed = true;
        // The player's own body is never hidden: at the first seal, while the world is still loading, its parts can
        // still be outside the block (2026-12-13, Daniel: no hands in the tutorial until the exit cutscene).
        var body = FindFirstObjectByType<FirstPersonBody>();
        playerRoot = body != null ? body.transform.root : null;
        playerVisual = body != null && body.VisualRoot != null ? body.VisualRoot.root : null;
        sealedAt = Time.time;
        nextRescan = 0;
        HideAll();
    }

    private void Unseal()
    {
        if (!isSealed) return;
        isSealed = false;
        foreach (Renderer r in hidden)
            if (r != null && r.forceRenderingOff) r.forceRenderingOff = false;
        hidden.Clear();
        hiddenCount = 0;
    }

    private void HideAll()
    {
        // Anything hidden earlier that has since come inside (stale bounds while loading) is shown again.
        for (int i = hidden.Count - 1; i >= 0; i--)
        {
            Renderer r = hidden[i];
            if (r == null) { hidden.RemoveAt(i); continue; }
            if (!Keep(r) && !Inside(r.bounds)) continue;
            if (r.forceRenderingOff) r.forceRenderingOff = false;
            hidden.RemoveAt(i);
        }
        foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) Hide(r);
        hiddenCount = hidden.Count;
    }

    private void OnWoke(GameObject woke)
    {
        if (!isSealed || woke == null) return;
        foreach (Renderer r in woke.GetComponentsInChildren<Renderer>()) Hide(r);
        hiddenCount = hidden.Count;
    }

    private void Hide(Renderer r)
    {
        if (r == null || r.forceRenderingOff || Keep(r) || Inside(r.bounds)) return;
        r.forceRenderingOff = true;
        hidden.Add(r);
    }

    private bool Inside(Bounds b) => b.min.y <= transform.position.y + ceiling && b.Intersects(worldBlock);

    private bool Keep(Renderer r) =>
        (playerRoot != null && r.transform.IsChildOf(playerRoot)) || (playerVisual != null && r.transform.IsChildOf(playerVisual));
}
