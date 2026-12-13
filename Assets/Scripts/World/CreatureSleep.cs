using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pauses creatures far from the player and wakes them again as the player comes near. Only creatures this
/// component paused are woken, so other systems that pause creatures keep control of theirs.
/// Tentacles have their own radii. Other eligible creatures, including Asura fighters, use the shared radii.
/// Wake radii are smaller than sleep radii so creatures stay stable near the boundary.
/// </summary>
public sealed class CreatureSleep : MonoBehaviour, ICreatureRelevancePolicy
{
    private const float DistanceScale = 0.5f;

    [Tooltip("Base tentacle sleep distance in metres. The runtime distance is half this value.")]
    [Min(10f)] [SerializeField] private float sleepBeyond = 75f;
    [Tooltip("Base tentacle wake distance in metres. The runtime distance is half this value.")]
    [Min(5f)] [SerializeField] private float wakeWithin = 60f;
    [Tooltip("Pause the other quiet kinds of creature too (off = tentacles only, as before).")]
    [SerializeField] private bool allKinds = true;
    [Tooltip("Base sleep distance for other eligible creatures in metres. The runtime distance is half this value.")]
    [Min(10f)] [SerializeField] private float otherSleepBeyond = 85f;
    [Tooltip("Base wake distance for other eligible creatures in metres. The runtime distance is half this value.")]
    [Min(5f)] [SerializeField] private float otherWakeWithin = 70f;

    sealed class Entry { public Creature creature; public float nextCheck; }
    [SerializeField, Min(1)] private int checksPerFrame = 32;
    [Tooltip("Bring a paused creature's body to rest. Without it the body keeps the velocity it was paused with: 278 paused Asura fighters slid on at 2 m/s and physics kept simulating them (2026-12-12).")]
    [SerializeField] private bool settleBodies = true;
    /// <summary>Bodies brought to rest since the scene started (diagnostics).</summary>
    public int BodiesSettled { get; private set; }
    private readonly List<Entry> creatures = new();
    private readonly HashSet<Creature> registered = new();
    private readonly HashSet<Creature> sleeping = new HashSet<Creature>();
    private int cursor;
    private float nextPlayerSearch;
    private Transform player;
    private CreatureSimulationScheduler scheduler;
    private bool previousAllKinds;
    public float RelevanceInterval=>0;
    public int CandidateCount=>creatures.Count;
    public int ChecksLastFrame {get;private set;}
    public int ChecksPerFrame=>checksPerFrame;

    public int SleepingCount => sleeping.Count;

    /// <summary>Kinds that are safe to pause: nothing that is flying, falling or carried by the world's own motion.
    /// Glow Bees fly but have no gravity and stop in place when paused (GlowBee.OnSimulationChanged), so they sleep:
    /// a couple of hundred bees foraging across the whole map cost several ms a frame.</summary>
    private static bool Sleepable(Creature c) =>
        !(c is SeaAngelCreature || c is DimensionStone || c is LeashBubble || c is BirdCreature || c is ErosiveFluidDroplet || c is ProjectileCreature || c is BlastCore ||
          c is SquirrelFood || c is GlowHoney);

    // Scene_World is not edited by hand, so it gets its sleeper at run time (like WorldStreaming): without one,
    // every creature on the map runs its full logic at any distance.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= SceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += SceneLoaded;
        AddToWorld(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
    }
    static void SceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode) => AddToWorld(scene);
    static void AddToWorld(UnityEngine.SceneManagement.Scene scene)
    {
        if (WorldStreaming.FindRoot(scene) != null) EnsureInScene(scene);
    }

    internal static void EnsureInScene(UnityEngine.SceneManagement.Scene scene)
    {
        foreach (var existing in FindObjectsByType<CreatureSleep>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (existing.gameObject.scene == scene) return;
        var host = new GameObject("Creature sleep (runtime)");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(host, scene);
        host.AddComponent<CreatureSleep>();
    }

    void OnEnable()
    {
        if(!Application.isPlaying)return;
        previousAllKinds=allKinds;
        CreatureRegistry.Added+=Add;CreatureRegistry.Removed+=Remove;
        foreach(var creature in CreatureRegistry.All)Add(creature);
        RegisterScheduler();
    }
    void Start()=>RegisterScheduler();
    void RegisterScheduler(){scheduler=CreatureSimulationScheduler.For(gameObject.scene);if(scheduler)scheduler.Register(this,this);}
    void Add(Creature creature)
    {
        if(!creature || creature.gameObject.scene!=gameObject.scene || (!allKinds && !(creature is TentacleCreature)) ||
            !Sleepable(creature) || !registered.Add(creature))return;
        creatures.Add(new Entry{creature=creature,nextCheck=Time.time+Mathf.Repeat(Mathf.Abs(creature.GetInstanceID())*.618034f,1)*.5f});
    }
    void Remove(Creature creature)
    {
        registered.Remove(creature);sleeping.Remove(creature);
        CreatureSimulation.DistanceDormant(creature,this,false);
        creatures.RemoveAll(e=>e.creature==creature);
        if(cursor>=creatures.Count)cursor=0;
    }
    public void RefreshRelevance()
    {
        ChecksLastFrame=0;
        if(previousAllKinds!=allKinds)
        {
            previousAllKinds=allKinds;
            foreach(var creature in CreatureRegistry.All)Add(creature);
        }
        if (player == null)
        {
            if(Time.time<nextPlayerSearch)return;
            nextPlayerSearch=Time.time+1;
            foreach(var carrier in FindObjectsByType<PlayerCreatureCarrier>(FindObjectsSortMode.None))
                if(carrier.gameObject.scene==gameObject.scene){player=carrier.PlayerBody?carrier.PlayerBody.transform:carrier.transform;break;}
            if(!player)return;
        }
        int visits=Mathf.Min(Mathf.Max(1,checksPerFrame),creatures.Count);
        for(int visit=0;visit<visits;visit++)
        {
            if(creatures.Count==0)break;
            if(cursor>=creatures.Count)cursor=0;
            var entry=creatures[cursor++];var creature=entry.creature;
            if (!creature || creature.IsDead || Time.time<entry.nextCheck) continue;
            entry.nextCheck=Time.time+.5f;ChecksLastFrame++;
            // Summoned signs manage their own lifetime and can be read beyond the wake radius.
            if (creature is GlyphDroplet droplet && droplet.Choir != null && droplet.Choir.IsSummoned) continue;
            if(!allKinds && !(creature is TentacleCreature))
            {CreatureSimulation.DistanceDormant(creature,this,false);sleeping.Remove(creature);continue;}
            bool tentacle = creature is TentacleCreature;
            float beyond = (tentacle ? sleepBeyond : otherSleepBeyond) * DistanceScale;
            float within = (tentacle ? wakeWithin : otherWakeWithin) * DistanceScale;
            float distanceSquared = (creature.transform.position - player.position).sqrMagnitude;
            // From the sealed underground tutorial nothing outside the cave can be seen: pause it as if far away.
            if (TutorialSurfaceCull.OutsideCave(creature.transform.position)) distanceSquared = float.MaxValue;
            // An offscreen Asura battle can hold targets indefinitely. Let those fighters sleep, but finish an armed fuse.
            bool keepFighting = creature is RollingAsura { Armed: true } ||
                (!AsuraTerritory.IsFighter(creature) && creature.TryGetComponent<CreatureCombat>(out var combat) && combat.Target != null);
            bool busy = creature.IsCarried || creature.IsBubbleCaptured || creature.IsPetted || CreatureThrower.IsFlying(creature) ||
                (creature.TryGetComponent<WebCapture>(out var capture) && capture.IsCaptured) ||
                keepFighting ||
                creature is SquirrelNest nest && nest.IsMoving || creature is Squirrel squirrel && squirrel.IsMigrating ||
                tentacle && (((TentacleCreature)creature).PinnedCount > 0 || ((TentacleCreature)creature).Suspended);
            // Do not freeze autonomous decisions in the middle of an unresolved fall.
            var rb=creature.GetComponent<Rigidbody>();
            if(rb && !rb.isKinematic && rb.useGravity)
            {
                Vector3 relative=rb.linearVelocity-(creature.TryGetComponent<MovementFrameMember>(out var member)?member.PointVelocity:Vector3.zero);
                busy|=Mathf.Abs(relative.y)>1f;
            }
            if (!sleeping.Contains(creature))
            {
                if (busy || distanceSquared <= beyond * beyond || !creature.SimulationPermitted) continue;
                CreatureSimulation.DistanceDormant(creature, this, true);
                sleeping.Add(creature);
                Settle(creature, rb);
            }
            else if (busy || distanceSquared < within * within)
            {
                CreatureSimulation.DistanceDormant(creature, this, false);
                sleeping.Remove(creature);
                if (rb && !rb.isKinematic) rb.WakeUp();
            }
            // Something bumped it awake while it is still paused: put it back to rest.
            else Settle(creature, rb);
        }
    }

    /// <summary>A paused creature no longer steers itself, so its body should not keep moving either. A fall is never
    /// paused (see 'busy'), and a body riding a moving frame is left to the frame, which writes its velocity every step.</summary>
    private void Settle(Creature creature, Rigidbody rb)
    {
        if (!settleBodies || !rb || rb.isKinematic || rb.IsSleeping()) return;
        if (creature.TryGetComponent<MovementFrameMember>(out var member) && member.Frame) return;
        rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
        rb.Sleep();
        BodiesSettled++;
    }

    private void OnDisable()
    {
        CreatureRegistry.Added-=Add;CreatureRegistry.Removed-=Remove;
        if(scheduler)scheduler.Unregister(this);
        foreach (var creature in sleeping) if (creature != null) CreatureSimulation.DistanceDormant(creature, this, false);
        sleeping.Clear();
        creatures.Clear();registered.Clear();cursor=0;
    }
}
