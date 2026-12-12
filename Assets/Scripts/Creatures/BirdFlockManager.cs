using System;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>One scene-wide flight coordinator. Owns shared queries, never creature identity or carrying.</summary>
[DisallowMultipleComponent]
public sealed class BirdFlockManager : MonoBehaviour
{
    [Header("World-space Sky Volume")]
    [SerializeField] private Bounds skyBounds = new Bounds(new Vector3(0f, 20f, -15f), new Vector3(100f, 24f, 100f));
    [Min(0.1f)] [SerializeField] private float boundaryMargin = 7f;
    [Min(0f)] [SerializeField] private float boundaryWeight = 3f;
    [SerializeField] private bool showOctree;
    [Tooltip("Birds further than this from the player steer on every fourth physics step and keep their velocity in between (0 = every bird steers every step).")]
    [Min(0f)] [SerializeField] private float steerEveryFourthBeyond = 60f;

    private static readonly Dictionary<int, BirdFlockManager> managers = new Dictionary<int, BirdFlockManager>();
    private static readonly ProfilerMarker stepMarker = new ProfilerMarker("BirdFlock.Simulation");
    private static readonly ProfilerMarker queryMarker = new ProfilerMarker("BirdFlock.NeighborQueries");
    private readonly List<BirdCreature> birds = new List<BirdCreature>(256);
    private readonly List<int> neighbors = new List<int>(256);
    private readonly BirdOctree octree = new BirdOctree();
    private readonly List<Creature> foods = new List<Creature>(256);
    private readonly List<Vector3> foodPositionsWS = new List<Vector3>(256);
    private readonly List<Creature> allFoods = new List<Creature>(1024);
    private readonly List<Vector3> allFoodPositionsWS = new List<Vector3>(1024);
    private float nextFoodSnapshot = float.NegativeInfinity, lastFoodSnapshot = float.NegativeInfinity;
    private bool snapshotUntagged;
    private int foodRegistryRevision=-1;
    private readonly List<BirdCreature> mealRecipients = new List<BirdCreature>(256);
    private BirdCreature[] activeBirds = new BirdCreature[256];
    private Vector3[] positionsWS = new Vector3[256];
    private Vector3[] velocitiesWS = new Vector3[256];
    private Vector3[] nextVelocitiesWS = new Vector3[256];
    private float[] steerDt = new float[256];   // 0 = this bird did not steer this step
    private Transform viewer;
    private float nextViewerSearch;
    private int stepCount;
    private int registeredScene;

    public Bounds SkyBounds { get => skyBounds; set => skyBounds = value; }
    public int RegisteredBirdCount => birds.Count;
    public int FlyingBirdCount { get; private set; }
    public int SteeredLastStep { get; private set; }
    public int CandidateChecks { get; private set; }
    public int OctreeNodeCount => octree.NodeCount;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRegistry() => managers.Clear();

    public static BirdFlockManager GetOrCreate(Scene scene, Vector3 firstBirdPositionWS)
    {
        if (!scene.IsValid() || !scene.isLoaded) throw new InvalidOperationException("A bird needs a loaded scene.");
        if (managers.TryGetValue(scene.handle, out BirdFlockManager existing) && existing != null) return existing;
        // Discovery runs only once per scene, not once per bird or simulation step.
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            existing = root.GetComponentInChildren<BirdFlockManager>(true);
            if (existing == null) continue;
            managers[scene.handle] = existing;
            return existing;
        }
        GameObject managerObject = new GameObject("Bird Flock Manager (Automatic)");
        SceneManager.MoveGameObjectToScene(managerObject, scene);
        existing = managerObject.AddComponent<BirdFlockManager>();
        existing.skyBounds.center = firstBirdPositionWS;
        return existing;
    }

    private void OnEnable()
    {
        if (!Application.isPlaying) return;
        registeredScene = gameObject.scene.handle;
        if (managers.TryGetValue(registeredScene, out BirdFlockManager existing) && existing != null && existing != this)
        {
            Debug.LogWarning("Only one BirdFlockManager is needed per scene. Using " + existing.name, this);
            enabled = false;
            return;
        }
        managers[registeredScene] = this;
        // Handles Play Mode with domain/scene reload disabled as well as ordinary scene loading.
        birds.Clear();
        foods.Clear();
        foodPositionsWS.Clear();
        allFoods.Clear();
        allFoodPositionsWS.Clear();
        nextFoodSnapshot = lastFoodSnapshot = float.NegativeInfinity;
        mealRecipients.Clear();
        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
            foreach (BirdCreature bird in root.GetComponentsInChildren<BirdCreature>())
                if (bird.isActiveAndEnabled) Register(bird);
    }

    private void OnDestroy()
    {
        if (managers.TryGetValue(registeredScene, out BirdFlockManager current) && current == this)
            managers.Remove(registeredScene);
        birds.Clear();
        foods.Clear();
        foodPositionsWS.Clear();
        allFoods.Clear();
        allFoodPositionsWS.Clear();
        nextFoodSnapshot = lastFoodSnapshot = float.NegativeInfinity;
        mealRecipients.Clear();
    }

    public void Register(BirdCreature bird)
    {
        if (bird == null || bird.gameObject.scene != gameObject.scene || birds.Contains(bird)) return;
        birds.Add(bird);
        if (birds.Count <= activeBirds.Length) return;
        int capacity = Mathf.NextPowerOfTwo(birds.Count);
        Array.Resize(ref activeBirds, capacity);
        Array.Resize(ref positionsWS, capacity);
        Array.Resize(ref velocitiesWS, capacity);
        Array.Resize(ref nextVelocitiesWS, capacity);
        Array.Resize(ref steerDt, capacity);
        neighbors.Capacity = capacity;
        mealRecipients.Capacity = capacity;
    }

    public void Unregister(BirdCreature bird) => birds.Remove(bird);

    /// <summary>One fixed meal budget, equally shared using current physics positions.</summary>
    internal void ShareNutrition(BirdCreature eater, BirdMeal meal)
    {
        mealRecipients.Clear();
        if (meal.Nutrition <= 0f || meal.Scene != gameObject.scene) return;
        if (eater != null && eater.CanReceiveNutrition(meal)) mealRecipients.Add(eater);
        float radiusSquared = meal.SharingRadius * meal.SharingRadius;
        for (int i = 0; i < birds.Count; i++)
        {
            BirdCreature bird = birds[i];
            if (bird == null || bird == eater || !bird.CanReceiveNutrition(meal)) continue;
            if ((bird.FlightBody.position - meal.Position).sqrMagnitude <= radiusSquared) mealRecipients.Add(bird);
        }

        BirdNutritionSharing.Distribute(mealRecipients, meal.Nutrition);
        mealRecipients.Clear();
    }

    private void FixedUpdate() => SimulateStep(Time.fixedDeltaTime, Time.fixedTime);

    /// <summary>Snapshots first, computes second, applies last. Also used by explicit editor validation.</summary>
    public void SimulateStep(float deltaTime, float simulationTime)
    {
        if (deltaTime <= 0f) return;
        using (stepMarker.Auto())
        {
            int previousCount = FlyingBirdCount;
            FlyingBirdCount = 0;
            bool includeUntaggedFood = false;
            for (int i = birds.Count - 1; i >= 0; i--)
            {
                BirdCreature bird = birds[i];
                if (bird == null || !bird.isActiveAndEnabled || bird.gameObject.scene != gameObject.scene)
                {
                    birds.RemoveAt(i);
                    continue;
                }
                if (!bird.CaptureFlightState(out Vector3 position, out Vector3 velocity)) continue;
                includeUntaggedFood |= bird.DietTags == Creature.FoodTag.Everything && bird.EffectiveHuntDesire > 0f;
                int index = FlyingBirdCount++;
                activeBirds[index] = bird;
                positionsWS[index] = position;
                velocitiesWS[index] = velocity;
            }
            for (int i = FlyingBirdCount; i < previousCount; i++) activeBirds[i] = null;
            // All food is listed ten times a second (it walks every creature of the scene), and each step only the
            // food within hunting reach of the flock's box is handed to the birds: every bird tested every food
            // creature of the map each physics step, several ms a frame in Scene_World (2026-12-06).
            if (simulationTime >= nextFoodSnapshot || simulationTime < lastFoodSnapshot || includeUntaggedFood != snapshotUntagged || foodRegistryRevision!=CreatureRegistry.CombatRevision)
            {
                CreatureRegistry.SnapshotFood(gameObject.scene, includeUntaggedFood, allFoods, allFoodPositionsWS);
                lastFoodSnapshot = simulationTime;
                nextFoodSnapshot = simulationTime + 0.1f;
                snapshotUntagged = includeUntaggedFood;
                foodRegistryRevision=CreatureRegistry.CombatRevision;
            }
            foods.Clear();
            foodPositionsWS.Clear();
            if (FlyingBirdCount > 0)
            {
                Bounds reach = new Bounds(positionsWS[0], Vector3.zero);
                float hunt = 0f;
                for (int i = 0; i < FlyingBirdCount; i++) { reach.Encapsulate(positionsWS[i]); hunt = Mathf.Max(hunt, activeBirds[i].HuntRadius); }
                reach.Expand(hunt * 2f + 2f);
                for (int i = 0; i < allFoods.Count; i++)
                    if (reach.Contains(allFoodPositionsWS[i])) { foods.Add(allFoods[i]); foodPositionsWS.Add(allFoodPositionsWS[i]); }
            }
            octree.Rebuild(positionsWS, FlyingBirdCount);
            CandidateChecks = 0;
            // Far flocks: the neighbour query, the steering and the food search are the cost of a bird, and nobody can
            // tell at a distance whether a bird turned 50 or 12 times a second (14 ms a frame in Scene_World, 2026-12-11).
            bool thin = TryViewer(out Vector3 eye);
            float farSquared = steerEveryFourthBeyond * steerEveryFourthBeyond;
            stepCount++;
            SteeredLastStep = 0;
            using (queryMarker.Auto())
            {
                for (int i = 0; i < FlyingBirdCount; i++)
                {
                    BirdCreature bird = activeBirds[i];
                    float dt = deltaTime;
                    if (thin && (positionsWS[i] - eye).sqrMagnitude > farSquared)
                    {
                        if (((stepCount + bird.GetInstanceID()) & 3) != 0) { steerDt[i] = 0f; continue; }
                        dt = deltaTime * 4f;
                    }
                    steerDt[i] = dt;
                    SteeredLastStep++;
                    octree.Query(positionsWS[i], bird.SearchRadius, neighbors);
                    CandidateChecks += octree.LastCandidateChecks;
                    nextVelocitiesWS[i] = bird.CalculateFlightVelocity(i, positionsWS, velocitiesWS, neighbors,
                        BoundaryDirection(positionsWS[i], bird), boundaryWeight, simulationTime, dt,
                        bird.FoodDirection(positionsWS[i], foods, foodPositionsWS));
                }
            }
            for (int i = 0; i < FlyingBirdCount; i++)
                if (steerDt[i] > 0f) activeBirds[i].ApplyFlightVelocity(nextVelocitiesWS[i], steerDt[i]);
        }
    }

    // The player's position, for thinning far flocks. No player (validation scenes, edit mode): every bird steers every step.
    private bool TryViewer(out Vector3 eye)
    {
        eye = default;
        if (steerEveryFourthBeyond <= 0f || !Application.isPlaying) return false;
        if (viewer == null)
        {
            if (Time.unscaledTime < nextViewerSearch) return false;
            nextViewerSearch = Time.unscaledTime + 1f;
            foreach (PlayerCreatureCarrier carrier in FindObjectsByType<PlayerCreatureCarrier>(FindObjectsSortMode.None))
                if (carrier.gameObject.scene == gameObject.scene) { viewer = carrier.PlayerBody ? carrier.PlayerBody.transform : carrier.transform; break; }
            if (viewer == null) return false;
        }
        eye = viewer.position;
        return true;
    }

    private Vector3 BoundaryDirection(Vector3 positionWS, BirdCreature bird = null)
    {
        if (bird && bird.TryGetComponent<MovementFrameMember>(out var member) && member.Frame)
        {
            var frame = member.Frame;
            var bounds = new Bounds(frame.habitatCenter, frame.habitatSize - Vector3.one * 8);
            Vector3 local = frame.transform.InverseTransformPoint(positionWS);
            return frame.transform.TransformVector(bounds.ClosestPoint(local) - local);
        }
        Vector3 margin = Vector3.Min(Vector3.one * boundaryMargin, skyBounds.extents * 0.9f);
        Vector3 minimum = skyBounds.min + margin, maximum = skyBounds.max - margin;
        Vector3 inside = new Vector3(Mathf.Clamp(positionWS.x, minimum.x, maximum.x),
            Mathf.Clamp(positionWS.y, minimum.y, maximum.y), Mathf.Clamp(positionWS.z, minimum.z, maximum.z));
        return inside - positionWS;
    }

    private void OnValidate()
    {
        Vector3 size = skyBounds.size;
        skyBounds.size = new Vector3(Mathf.Max(1f, size.x), Mathf.Max(1f, size.y), Mathf.Max(1f, size.z));
        boundaryMargin = Mathf.Max(0.1f, boundaryMargin);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.3f, 0.85f, 1f, 0.7f);
        Gizmos.DrawWireCube(skyBounds.center, skyBounds.size);
        if (!showOctree) return;
        Gizmos.color = new Color(0.4f, 1f, 0.5f, 0.35f);
        octree.DrawGizmos();
    }
}
