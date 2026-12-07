using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Scene_World's creature communities (2026-12-06; Daniel: "a few steps in and I barely see any creatures; make it
/// richer, like an ecosystem"). Boots itself in Scene_World (no scene edit) and plants small clustered vignettes of
/// existing species, each a visible chain: a producer, what feeds on it, and what the player can do with them
/// (fire source -> fire flowers -> fire bubbles -> fire eaters / bellows; bubble flowers -> web -> spider -> remains ->
/// compost -> goo; afterglow pods -> moths; ...). Nothing is placed in rows: members gather round two or three loose
/// centres inside the vignette.
///
/// Cost: every vignette is built once, behind the loading veil, after the world and the scale decor are done (Daniel
/// 2026-12-06: things should be in place before you arrive, not appear as you walk up). The build is time-sliced
/// (<see cref="SliceUnderVeilMs"/> per frame under the veil, <see cref="SliceInPlayMs"/> if it runs past it) and
/// counted in the veil's progress (<see cref="Planting"/>, <see cref="BuildProgress"/>). Once built every creature is
/// under CreatureSleep's distance dormancy like the rest of the map. Members are put on the ground with a raycast
/// against the baked chunk colliders and fall the last few centimetres themselves.
/// </summary>
public sealed class WorldEcosystem : MonoBehaviour
{
    /// <summary>False: no vignettes (the map as it was).</summary>
    public static bool Use = true;
    private const double SliceUnderVeilMs = 30.0, SliceInPlayMs = 3.0;
    /// <summary>True from scene load until every vignette is built (the loading veil waits for it).</summary>
    public static bool Planting { get; private set; }
    /// <summary>0..1 share of vignettes built.</summary>
    public static float BuildProgress { get; private set; }

    public enum Kind
    {
        FireSource, FireFlower, FireEater, Fuzz, Tentacle, SkySpider, BubbleFlower, Bellows, RewindCoil, EchoBat,
        FlashBloom, LightMoth, AfterglowPod, Goo, Compost, BounceShroom, Bird, CorruptSeed,
    }

    public struct Member
    {
        public Kind kind; public int count; public float near, far; // distance band from the vignette centre
        public Member(Kind kind, int count, float near, float far) { this.kind = kind; this.count = count; this.near = near; this.far = far; }
    }

    public sealed class Vignette
    {
        public string name, chain;
        public Vector2 centre;
        public Member[] members;
        public bool built;
        public Transform root;
        public int placed, wanted;
        public Vector3 ground;
    }

    private static Vignette M(string name, string chain, float x, float z, params Member[] members) =>
        new Vignette { name = name, chain = chain, centre = new Vector2(x, z), members = members };
    private static Member C(Kind k, int n, float near, float far) => new Member(k, n, near, far);

    /// <summary>The plan. Centres are rough: each member searches nearby flat, dry, open ground.</summary>
    public static readonly List<Vignette> Vignettes = new List<Vignette>
    {
        // Right outside the spawn chamber, the first thing in view: the whole fire cycle round one source.
        M("Spawn hearth", "fire source heats flowers -> flowers bloom fire bubbles -> fire eater eats fallen bubbles; bellows drink the heat and blow the bubble flowers' bubbles; fuzz huddle in the warmth",
            -136f, -84f,
            C(Kind.FireSource, 1, 0f, 1f), C(Kind.FireFlower, 1, 2.5f, 4.5f), C(Kind.FireEater, 1, 3f, 7f), C(Kind.Fuzz, 2, 2f, 5f),
            C(Kind.Bellows, 1, 4f, 6f), C(Kind.BubbleFlower, 2, 7f, 10f)),
        // Along the forest path east: light ecology.
        M("Lantern glade", "afterglow pods store light and pulse -> moths gather on the brightest light; a flash bloom blinds what comes too near; a tentacle grazes",
            -96f, -104f,
            C(Kind.AfterglowPod, 2, 0f, 4f), C(Kind.LightMoth, 5, 1f, 6f), C(Kind.FlashBloom, 2, 4f, 8f), C(Kind.Tentacle, 1, 5f, 10f)),
        // Where the path bends north: hunting and recycling.
        M("Web and compost", "bubble flowers trap small things -> the sky spider's web catches them and it drains their age -> remains -> compost feeds -> goo to climb with",
            -40f, -86f,
            C(Kind.BubbleFlower, 3, 2f, 7f), C(Kind.SkySpider, 1, 0f, 3f), C(Kind.CorruptSeed, 2, 3f, 7f), C(Kind.Compost, 1, 6f, 9f), C(Kind.Goo, 2, 5f, 10f)),
        // East ridge, on the way to the basin.
        M("Ridge outpost", "fire source -> fire flower -> bubbles -> fire eaters; the rewind coil feeds its beads from the heat; an echo bat roosts by it; fuzz follow passers-by",
            58f, -74f,
            C(Kind.FireSource, 1, 0f, 1f), C(Kind.FireFlower, 1, 2.5f, 4f), C(Kind.FireEater, 2, 3f, 8f), C(Kind.Fuzz, 3, 3f, 8f),
            C(Kind.RewindCoil, 1, 3f, 5f), C(Kind.EchoBat, 1, 4f, 6f)),
        // Mushroom basin floor (it had one compost creature and nothing else).
        M("Basin grazers", "tentacles graze between bounce shrooms -> what dies goes to the compost -> goo; a flash bloom and moths in the dim",
            108f, 22f,
            C(Kind.Tentacle, 3, 2f, 9f), C(Kind.BounceShroom, 2, 3f, 8f), C(Kind.Compost, 1, 6f, 10f), C(Kind.Goo, 2, 4f, 10f),
            C(Kind.FlashBloom, 1, 6f, 10f), C(Kind.LightMoth, 3, 5f, 10f)),
        M("Basin bellows", "fire source -> flower -> fire bubbles feed two bellows -> their wind carries the bubble flowers' bubbles across the basin",
            146f, 58f,
            C(Kind.FireSource, 1, 0f, 1f), C(Kind.FireFlower, 1, 2.5f, 4f), C(Kind.Bellows, 2, 3.5f, 6f), C(Kind.BubbleFlower, 2, 6f, 10f), C(Kind.FireEater, 1, 3f, 8f)),
        // South-east, empty before.
        M("Seed flats", "birds eat the corrupt seeds (and catch the infection) -> bird bones -> compost; a sky spider waits by the bubble flowers",
            150f, -150f,
            C(Kind.Bird, 6, 0f, 8f), C(Kind.CorruptSeed, 3, 2f, 7f), C(Kind.Compost, 1, 5f, 9f), C(Kind.SkySpider, 1, 6f, 10f), C(Kind.BubbleFlower, 2, 7f, 11f)),
        // Flower field's dim west edge.
        M("Field edge glow", "afterglow pods pulse -> moths; tentacles drift between them",
            -112f, 18f,
            C(Kind.AfterglowPod, 2, 0f, 5f), C(Kind.LightMoth, 4, 1f, 6f), C(Kind.Tentacle, 2, 4f, 10f)),
        // West rim.
        M("West rim hearth", "fire source -> flower -> bubbles -> fire eater; fuzz in the warmth; goo on the stones",
            -214f, 40f,
            C(Kind.FireSource, 1, 0f, 1f), C(Kind.FireFlower, 1, 2.5f, 4f), C(Kind.FireEater, 1, 3f, 8f), C(Kind.Fuzz, 3, 2f, 6f), C(Kind.Goo, 2, 5f, 10f)),
        // South of the crack, under the sky island.
        M("Crack-side bellows", "fire flower -> bubbles -> bellows; a spider's web and two tentacles",
            36f, 112f,
            C(Kind.FireSource, 1, 0f, 1f), C(Kind.FireFlower, 1, 2.5f, 4f), C(Kind.Bellows, 2, 3.5f, 6f), C(Kind.SkySpider, 1, 6f, 10f), C(Kind.Tentacle, 2, 4f, 10f)),
    };

    private static bool hooked;
    private ProceduralWorld world;
    private EcosystemPrefabs prefabs;
    private GameObject fireEaterTemplate;
    private readonly Queue<Vignette> queue = new Queue<Vignette>();
    private readonly System.Diagnostics.Stopwatch slice = new System.Diagnostics.Stopwatch();
    private readonly RaycastHit[] hits = new RaycastHit[16];
    private System.Random rng;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        foreach (Vignette v in Vignettes) { v.built = false; v.root = null; v.placed = v.wanted = 0; }
        Planting = false; BuildProgress = 0f;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Hook()
    {
        if (hooked) return;
        hooked = true;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!Use || scene.name != RegionTitles.WorldSceneName || FindFirstObjectByType<WorldEcosystem>() != null) return;
        var go = new GameObject("World Ecosystem (runtime)");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<WorldEcosystem>();
        Planting = true; BuildProgress = 0f;
    }

    private void OnDestroy() => Planting = false;

    /// <summary>True when this frame's build time is used up (then yield).</summary>
    private bool Slice()
    {
        if (!slice.IsRunning) { slice.Restart(); return false; }
        if (slice.Elapsed.TotalMilliseconds <= (LoadingVeil.Showing ? SliceUnderVeilMs : SliceInPlayMs)) return false;
        slice.Reset();
        return true;
    }

    private IEnumerator Start()
    {
        rng = new System.Random(1206);
        prefabs = EcosystemPrefabs.Load();
        if (prefabs == null) { Debug.LogWarning("World Ecosystem: Resources/EcosystemPrefabs is missing; nothing planted."); Planting = false; yield break; }
        while (world == null || !world.GenerationComplete)
        {
            world = FindFirstObjectByType<ProceduralWorld>();
            yield return null;
        }
        // The scale decor puts down swells and clumps; plant after it so nothing lands inside them.
        float waitUntil = Time.time + 40f;
        while (WorldScaleDecor.Root != null && !WorldScaleDecor.Built && Time.time < waitUntil) yield return null;
        foreach (FireEater eater in FindObjectsByType<FireEater>(FindObjectsSortMode.None))
            if (eater != null && !eater.IsDead) { fireEaterTemplate = eater.gameObject; break; }
        float began = Time.realtimeSinceStartup;
        slice.Reset();
        for (int n = 0; n < Vignettes.Count; n++)
        {
            Vignette v = Vignettes[n];
            if (v.built) continue;
            v.built = true;
            yield return Build(v);
            BuildProgress = (n + 1f) / Vignettes.Count;
        }
        slice.Reset();
        BuildProgress = 1f;
        Planting = false;
#if UNITY_EDITOR
        Debug.Log($"World Ecosystem: all {Vignettes.Count} vignettes planted in {Time.realtimeSinceStartup - began:0.0} s{(LoadingVeil.Showing ? " (under the veil)" : " (after the veil)")}.");
#endif
    }

    private IEnumerator Build(Vignette v)
    {
        v.root = new GameObject("Vignette: " + v.name).transform;
        v.root.SetParent(transform, false);
        if (!FindCentre(v.centre, out Vector3 centre))
        {
            Debug.LogWarning("World Ecosystem: no ground for " + v.name + " near " + v.centre);
            yield break;
        }
        v.ground = centre;
        centreY = centre.y;
        v.root.position = centre;
        // Two or three loose centres, so the members gather in knots rather than an even spread.
        var knots = new List<Vector2> { new Vector2(centre.x, centre.z) };
        int extra = rng.Next(1, 3);
        for (int k = 0; k < extra; k++)
        {
            float a = R(0f, Mathf.PI * 2f), d = R(3f, 6f);
            knots.Add(knots[0] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d);
        }
        var taken = new List<Vector3>();
        foreach (Member m in v.members)
            for (int i = 0; i < m.count; i++)
            {
                v.wanted++;
                if (!Spot(knots, m, taken, out Vector3 point)) continue;
                GameObject made = Make(m.kind, point, v.root);
                if (made == null) continue;
                taken.Add(point);
                v.placed++;
                if (Slice()) yield return null;
            }
#if UNITY_EDITOR
        Debug.Log("World Ecosystem: " + v.name + " " + v.placed + "/" + v.wanted + " at " + centre.ToString("0"));
#endif
    }

    // ---------------- Where ----------------

    private float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

    private bool FindCentre(Vector2 c, out Vector3 point)
    {
        for (int k = 0; k < 40; k++)
        {
            float d = k == 0 ? 0f : 2f + k * 0.8f, a = k * 2.399f; // golden-angle spiral outwards
            Vector2 q = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
            if (Ground(q, out point, 2.5f)) return true;
        }
        point = default;
        return false;
    }

    private float centreY;

    private bool Spot(List<Vector2> knots, Member m, List<Vector3> taken, out Vector3 point)
    {
        for (int tries = 0; tries < 14; tries++)
        {
            // Bands are measured from the main centre; small things may lean toward a side knot.
            Vector2 from = m.near < 1.5f || rng.NextDouble() < 0.6 ? knots[0] : knots[rng.Next(knots.Count)];
            float a = R(0f, Mathf.PI * 2f), d = Mathf.Lerp(m.near, m.far, Mathf.Sqrt((float)rng.NextDouble()));
            Vector2 q = from + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
            if (!Ground(q, out point, Clearance(m.kind), Rolls(m.kind) ? 0.94f : 0.75f)) continue;
            if (Mathf.Abs(point.y - centreY) > 4.5f) continue; // a ledge above or a hole below: not this vignette's ground
            bool crowded = false;
            foreach (Vector3 t in taken) if ((t - point).sqrMagnitude < 1.3f * 1.3f) { crowded = true; break; }
            if (!crowded) return true;
        }
        point = default;
        return false;
    }

    /// <summary>Loose round bodies that roll away on a slope: they get flatter ground.</summary>
    private static bool Rolls(Kind k) => k == Kind.AfterglowPod || k == Kind.BubbleFlower || k == Kind.FlashBloom || k == Kind.CorruptSeed ||
                                         k == Kind.Goo || k == Kind.Fuzz;

    private static float Clearance(Kind k) => k == Kind.Tentacle || k == Kind.Compost || k == Kind.BounceShroom ? 1.6f : 0.8f;

    /// <summary>Open, dry, gentle ground at q: the first solid surface below that is not a creature, with room above.</summary>
    private bool Ground(Vector2 q, out Vector3 point, float clearance, float minUp = 0.75f)
    {
        point = default;
        float start = WorldMapTerrain.Height(q.x, q.y) + 22f;
        int n = Physics.RaycastNonAlloc(new Vector3(q.x, start, q.y), Vector3.down, hits, 90f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue; int pick = -1;
        for (int i = 0; i < n; i++)
            if (hits[i].distance < best && hits[i].collider.attachedRigidbody == null) { best = hits[i].distance; pick = i; }
        // A hit on something with a body (a creature, a carried prop) means the spot is taken.
        for (int i = 0; i < n; i++) if (hits[i].collider.attachedRigidbody != null && hits[i].distance < best) return false;
        if (pick < 0 || hits[pick].normal.y < minUp) return false;
        // Real ground only: the terrain, or a broad floor such as the mushroom basin's mesh or a seam swell; not the
        // top of a mushroom cap, bracket or boulder.
        Collider floor = hits[pick].collider;
        if (!IsTerrain(floor) && (floor.bounds.size.x < 25f || floor.bounds.size.z < 25f)) return false;
        point = hits[pick].point;
        if (WaterSystem.IsInWater(point + Vector3.up * 0.3f)) return false;
        // Room for the body: nothing but the ground itself in a sphere just above the spot.
        Collider ground = hits[pick].collider;
        foreach (Collider c in Physics.OverlapSphere(point + Vector3.up * (clearance + 0.15f), clearance, ~0, QueryTriggerInteraction.Ignore))
            if (c != ground && !IsTerrain(c)) return false;
        return true;
    }

    private bool IsTerrain(Collider c) => c != null && world != null && c.transform.IsChildOf(world.transform);

    // ---------------- What ----------------

    private GameObject Make(Kind kind, Vector3 point, Transform parent)
    {
        Quaternion yaw = Quaternion.Euler(0f, R(0f, 360f), 0f);
        GameObject prefab = null;
        float lift = 0.35f;
        switch (kind)
        {
            case Kind.FireSource: prefab = prefabs.fireSource; break;
            case Kind.FireFlower: prefab = prefabs.fireFlower; lift = 0f; break;
            case Kind.Fuzz: prefab = prefabs.fuzz; break;
            case Kind.Tentacle: prefab = prefabs.tentacle; lift = 1f; break;
            case Kind.SkySpider: prefab = prefabs.skySpider; lift = 1.2f; break;
            case Kind.BubbleFlower: prefab = prefabs.bubbleFlower; lift = 0.05f; break;
            case Kind.FlashBloom: prefab = prefabs.flashBloom; break;
            case Kind.LightMoth: prefab = prefabs.lightMoth; lift = R(1.2f, 2.4f); break;
            case Kind.AfterglowPod: prefab = prefabs.afterglowPod; lift = 0.12f; break;
            case Kind.Goo: prefab = prefabs.goo; break;
            case Kind.Compost: prefab = prefabs.compost; lift = 0.1f; break;
            case Kind.BounceShroom: prefab = prefabs.bounceShroom; lift = 0f; break;
            case Kind.Bird: prefab = prefabs.bird; lift = R(2f, 4f); break;
            case Kind.CorruptSeed: prefab = prefabs.corruptSeed; lift = 0.12f; break;
            case Kind.FireEater:
                if (fireEaterTemplate == null) return null;
                prefab = fireEaterTemplate; lift = 0.6f; break;
            case Kind.Bellows: return Built<BellowsCreature>("Bellows", point + Vector3.up * 1.1f, yaw, parent, true, true);
            case Kind.RewindCoil: return Built<RewindCoil>("Rewind Coil", point + Vector3.up * 0.4f, yaw, parent, true, false);
            case Kind.EchoBat: return Built<EchoBat>("Echo Bat", point + Vector3.up * 0.2f, yaw, parent, false, false);
        }
        if (prefab == null) return null;
        GameObject go = Instantiate(prefab, point + Vector3.up * lift, yaw, parent);
        go.name = prefab.name;
        return go;
    }

    private static GameObject Built<T>(string name, Vector3 at, Quaternion rotation, Transform parent, bool dynamic, bool sphere) where T : Component
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(at, rotation);
        go.AddComponent<Rigidbody>().isKinematic = !dynamic;
        if (sphere || dynamic) go.AddComponent<SphereCollider>();
        go.AddComponent<T>();
        return go;
    }
}
