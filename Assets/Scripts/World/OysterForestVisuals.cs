using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Scaled instances can share an authored mesh while requiring different layer counts.
/// Resolves those crowns at runtime without changing scene files or ecological anchors.
/// </summary>
public sealed class OysterForestVisuals : MonoBehaviour
{
    readonly List<Mesh> generatedMeshes = new List<Mesh>();
    public string ClearanceDiagnostics { get; private set; }
    public int ClearanceFailures { get; private set; }
    public int ClearanceConflicts { get; private set; }
    public Vector3 ForestInteriorCenter { get; private set; }
    public float ForestInteriorRadius { get; private set; }
    public float[] GiantOriginalHeights { get; private set; }
    public Transform[] ThickStalkTrees { get; private set; }
    public Transform[] NarrowCrownTrees { get; private set; }
    public int ReducedCrowns { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= Loaded;
        SceneManager.sceneLoaded += Loaded;
        Prepare(SceneManager.GetActiveScene());
    }

    static void Loaded(Scene scene, LoadSceneMode mode) => Prepare(scene);

    /// <summary>Keep short and full-height extremes, concentrating 75% of trees in the middle band.</summary>
    public static Dictionary<CapsuleCollider, float> TargetHeights(CapsuleCollider[] trees)
    {
        var ordered = trees.OrderBy(t => t.height * Mathf.Abs(t.transform.lossyScale.y)).ToArray();
        var result = new Dictionary<CapsuleCollider, float>();
        if (ordered.Length == 0) return result;
        float maximum = ordered[ordered.Length - 1].height * Mathf.Abs(ordered[ordered.Length - 1].transform.lossyScale.y);
        for (int i = 0; i < ordered.Length; i++)
        {
            float rank = ordered.Length == 1 ? 1 : i / (float)(ordered.Length - 1);
            var settings = OysterForestSettings.Current;
            float low = Mathf.Clamp(settings.smallestFraction,.01f,.3f);
            float shorter = Mathf.Clamp(settings.shorterFraction,0,.85f-low);
            float tall = Mathf.Clamp(settings.tallFraction,.01f,1-low-shorter-.01f);
            float middleEnd=1-tall;
            float fraction = rank < low ? Mathf.Lerp(.2f,.4f,rank/low) :
                rank < low+shorter ? Mathf.Lerp(.4f,.54f,(rank-low)/Mathf.Max(.001f,shorter)) :
                rank < middleEnd ? Mathf.Lerp(.54f,.72f,(rank-low-shorter)/Mathf.Max(.001f,middleEnd-low-shorter)) :
                Mathf.Lerp(.72f,1,(rank-middleEnd)/tall);
            result.Add(ordered[i], maximum * fraction);
        }
        return result;
    }

    static void Prepare(Scene scene)
    {
        if (scene.name != "Scene_World") return;
        foreach (var root in scene.GetRootGameObjects())
            foreach (var candidate in root.GetComponentsInChildren<Transform>(true))
            {
                if (!candidate.name.StartsWith("02 Placeholder forest", System.StringComparison.Ordinal)) continue;
                if (candidate.GetComponent<OysterForestVisuals>() != null) return;
                var owner = candidate.gameObject.AddComponent<OysterForestVisuals>();
                owner.Resolve(candidate);
                return;
            }
    }

    sealed class Plan
    {
        public CapsuleCollider tree;
        public LODGroup group;
        public Vector3 foot, localFoot;
        public float height, localHeight, stemRadius, width = 1, bearing;
        public int variant, layers;
        public float crownMultiplier=1;
        public float sourceHeight;
        public bool giant;
        public CapBounds[] caps;
    }

    struct CapBounds
    {
        public Vector3 centre;
        public float radius, bottom, top;
    }

    static CapBounds[] Bounds(Plan p, float width, float bearing)
    {
        float phase = p.variant * 2.399963f + bearing;
        float radius = p.localHeight * OysterForestGeometry.RadiusRatio * width;
        float stemHeight = p.localHeight - radius * OysterForestGeometry.DomeHeight;
        float scale = Mathf.Max(Mathf.Abs(p.tree.transform.lossyScale.x), Mathf.Abs(p.tree.transform.lossyScale.z));
        var result = new CapBounds[p.layers];
        for (int i = 0; i < p.layers; i++)
        {
            float t = OysterForestGeometry.LayerLevel(i,p.layers,p.giant);
            float r = radius * OysterForestGeometry.LayerScale(i, p.layers, p.giant);
            var attachment = OysterForestGeometry.Attachment(p.localFoot,p.localHeight,width,p.variant,bearing,i,p.layers,p.stemRadius,p.giant);
            float angle = phase + i * (123 + p.variant % 5 * 6) * Mathf.Deg2Rad;
            var facing = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            float tilt = OysterForestGeometry.TiltDegrees(p.variant, i, p.layers) * Mathf.Deg2Rad;
            facing = facing * Mathf.Cos(tilt) + Vector3.up * Mathf.Sin(tilt);
            var worldAttachment = p.tree.transform.TransformPoint(attachment);
            result[i] = new CapBounds {
                centre = p.tree.transform.TransformPoint(attachment + facing * (OysterForestGeometry.CapOffset(p.giant,i,p.layers) * r)),
                radius = r * scale * 1.15f,
                bottom = worldAttachment.y - (r * (.32f + 1.9f * Mathf.Max(0,-Mathf.Sin(tilt))) + (p.giant?Mathf.Min(p.stemRadius*.3f,r*.15f):p.stemRadius)) * scale,
                top = worldAttachment.y + r * scale * (1.9f * Mathf.Max(0,Mathf.Sin(tilt)) + .4f)
            };
        }
        return result;
    }

    static bool Fits(Plan p, CapBounds[] caps, Plan[] neighbours)
    {
        foreach (var cap in caps)
            foreach (var other in neighbours)
            {
                if (cap.top >= other.foot.y && cap.bottom <= other.foot.y + other.height + .15f)
                {
                    float trunk = other.stemRadius * Mathf.Abs(other.tree.transform.lossyScale.x) * 1.6f + other.height * .02f;
                    var delta = new Vector2(cap.centre.x - other.foot.x, cap.centre.z - other.foot.z);
                    if (delta.magnitude < cap.radius + trunk + (p.giant ? .5f : .08f)) return false;
                }
                if (other.caps == null) continue;
                foreach (var occupied in other.caps)
                {
                    if (cap.top + .08f < occupied.bottom || occupied.top + .08f < cap.bottom) continue;
                    var delta = new Vector2(cap.centre.x - occupied.centre.x, cap.centre.z - occupied.centre.z);
                    if (delta.magnitude < cap.radius + occupied.radius + .08f) return false;
                }
            }
        return true;
    }

    void Resolve(Transform forest)
    {
        var trees = forest.GetComponentsInChildren<CapsuleCollider>(true).Where(t => t.GetComponentInParent<LODGroup>(true) != null).ToArray();
        var heights = TargetHeights(trees);
        var plans = trees.Select((tree, index) => {
            var localFoot = tree.center - Vector3.up * tree.height * .5f;
            float localHeight = heights[tree] / Mathf.Abs(tree.transform.lossyScale.y);
            return new Plan { tree = tree, group = tree.GetComponentInParent<LODGroup>(true),
                localFoot = localFoot, foot = tree.transform.TransformPoint(localFoot), height = heights[tree], sourceHeight = heights[tree],
                localHeight = localHeight, stemRadius = OysterStalkVariation.Resolve(tree, Mathf.Min(tree.radius, localHeight * .035f)),
                variant = index, layers = OysterForestGeometry.Layers(heights[tree]) };
        }).ToArray();
        SelectVariations(plans);
        foreach(var p in plans.Where(p=>!p.giant)) {
            var slender=p.tree.GetComponent<OysterSlenderTree>();
            if(!slender)continue;
            p.stemRadius*=slender.stalkMultiplier;
            p.crownMultiplier=slender.crownMultiplier;
        }
        float Reach(Plan p)=>p.height*OysterForestGeometry.RadiusRatio*p.crownMultiplier*2.2f+p.stemRadius*Mathf.Abs(p.tree.transform.lossyScale.x)*1.6f+1;
        float maximumReach=plans.Max(Reach);
        var nearby=plans.ToDictionary(p=>p,p=>plans.Where(o=>o!=p && new Vector2(o.foot.x-p.foot.x,o.foot.z-p.foot.z).sqrMagnitude<Mathf.Pow(Reach(p)+maximumReach,2)).ToArray());
        // Reserve the largest crowns first. Rotate then reduce a crown only when its volume is obstructed.
        foreach (var p in plans.OrderByDescending(p => p.height))
        {
            if(p.giant)continue;
            // Authored variations have matching saved crowns and vines; retain that shape at Play.
            if(p.tree.GetComponent<OysterStalkVariation>()) {
                p.width=1;p.bearing=0;p.caps=Bounds(p,p.width,p.bearing);continue;
            }
            var neighbours = nearby[p];
            bool found = false;
            for (int size = 0; size <= 21 && !found; size++)
                for (int turn = 0; turn < 24; turn++)
                {
                    float width = p.giant ? Mathf.Max(p.crownMultiplier*.75f,(1 - size * .045f)*p.crownMultiplier) : (1 - size * .045f) * p.crownMultiplier;
                    float bearing = turn * Mathf.PI * 2 / 24;
                    var caps = Bounds(p, width, bearing);
                    if (!Fits(p, caps, neighbours)) continue;
                    p.width = width; p.bearing = bearing; p.caps = caps; found = true;
                    break;
                }
            if (!found) { ClearanceDiagnostics+="No fit at "+p.foot+" h="+p.height+" giant="+p.giant+"\n"; ClearanceFailures++; p.width = .04f; p.caps = Bounds(p, p.width, 0); }
            if (p.width < .999f) ReducedCrowns++;
        }
        foreach (var p in plans)
        {
            var neighbours = nearby[p];
            if (!Fits(p, p.caps, neighbours)) { ClearanceConflicts++; foreach(var other in neighbours)if(!Fits(p,p.caps,new[]{other}))ClearanceDiagnostics+="Conflict "+p.foot+" h="+p.height+" with "+other.foot+" h="+other.height+" giant="+other.giant+"\n"; }
        }
        foreach (var p in plans)
        {
            foreach (var filter in p.group.GetComponentsInChildren<MeshFilter>(true))
            {
                bool crown = filter.name == "Crown membranes" || filter.name == "Crown membranes distant";
                bool stalk = filter.name == "Tensioned silk strands" || filter.name == "Tensioned silk strands distant";
                if (!crown && !stalk) continue;
                if (crown && OysterForestSettings.Current.solidCaps) continue;
                var mesh = OysterForestGeometry.Build(p.localFoot, p.localHeight, p.stemRadius, p.variant,
                    filter.name.EndsWith("distant", System.StringComparison.Ordinal), crown, p.layers, p.width, p.bearing, giant:p.giant);
                var matrix = filter.transform.worldToLocalMatrix * p.tree.transform.localToWorldMatrix;
                var vertices = mesh.vertices;
                for (int i = 0; i < vertices.Length; i++) vertices[i] = matrix.MultiplyPoint3x4(vertices[i]);
                mesh.vertices = vertices; mesh.RecalculateNormals(); mesh.RecalculateBounds();
                generatedMeshes.Add(mesh); filter.sharedMesh = mesh;
                if (stalk && p.giant && !filter.name.EndsWith("distant",System.StringComparison.Ordinal)) { var solid=filter.gameObject.AddComponent<MeshCollider>();solid.sharedMesh=mesh;filter.gameObject.layer=LayerMask.NameToLayer("Ground"); }
                foreach (var outline in filter.GetComponentsInChildren<MeshFilter>(true))
                    if (outline != filter && outline.name.StartsWith("Tree brown outline", System.StringComparison.Ordinal)) outline.sharedMesh = mesh;
            }
            // Keep the simple trunk collider below the filled cap instead of projecting through its centre.
            p.tree.height = Mathf.Max(p.stemRadius*2,p.localHeight*(1-OysterForestGeometry.RadiusRatio*p.width*(OysterForestGeometry.DomeHeight+.09f))-p.stemRadius);
            p.tree.center = p.localFoot + Vector3.up * p.tree.height * .5f;
            p.tree.radius = p.stemRadius;
            if(p.giant)p.tree.enabled=false;
            if (OysterForestSettings.Current.solidCaps)
                OysterTreePlatforms.Install(p.tree.transform, p.group, p.localFoot, p.localHeight, p.stemRadius, p.variant, p.layers, p.width, p.bearing, p.giant);
            p.group.RecalculateBounds();
        }
    }

    void SelectVariations(Plan[] plans)
    {
        var s=OysterForestSettings.Current;
        float Distance(Plan a,Plan b) => new Vector2(a.foot.x-b.foot.x,a.foot.z-b.foot.z).magnitude;
        float Space(Plan p) => plans.Where(q=>q!=p).Select(q=>Distance(p,q)).OrderBy(d=>d).Take(3).DefaultIfEmpty(100).Average();
        // Anchor selection on the main dense grove, rather than sparse outlying forest edges.
        var core=plans.OrderByDescending(p=>plans.Count(q=>Distance(p,q)<s.thickInteriorProbeRadius)).First();
        var coreNeighbours=plans.Where(p=>Distance(p,core)<s.thickInteriorProbeRadius).ToArray();
        ForestInteriorCenter=coreNeighbours.Aggregate(Vector3.zero,(sum,p)=>sum+p.foot)/coreNeighbours.Length;
        float CoreDistance(Plan p)=>new Vector2(p.foot.x-ForestInteriorCenter.x,p.foot.z-ForestInteriorCenter.z).magnitude;
        var distances=plans.Select(CoreDistance).OrderBy(d=>d).ToArray();
        ForestInteriorRadius=Mathf.Min(s.thickInteriorMaxDistance,distances[Mathf.Clamp(Mathf.FloorToInt((plans.Length-1)*s.thickInteriorFraction),0,plans.Length-1)]);
        bool Surrounded(Plan p) {
            var sectors=new HashSet<int>();
            foreach(var q in plans) {
                if(q==p || Distance(p,q)>s.thickInteriorProbeRadius)continue;
                float angle=Mathf.Atan2(q.foot.z-p.foot.z,q.foot.x-p.foot.x)+Mathf.PI;
                sectors.Add(Mathf.FloorToInt(angle/(Mathf.PI*2)*8)%8);
            }
            return sectors.Count>=s.thickInteriorRequiredSectors;
        }
        float ordinaryMaximum=plans.Max(p=>p.height);
        bool hasBakedGiants=plans.Any(p=>p.tree.GetComponent<OysterBakedGiant>());
        var ranked=plans.Where(p=>!hasBakedGiants || p.tree.GetComponent<OysterBakedGiant>()).Where(p=>p.height>=ordinaryMaximum*s.thickMinimumSourceHeightFraction && CoreDistance(p)<=ForestInteriorRadius && Surrounded(p)).OrderByDescending(Space).ToArray();
        var thick=new List<Plan>();
        // Saved giants are authored scene landmarks, not candidates for automatic reselection.
        // Preserve their inspected proportions and positions even when the surrounding grove changes.
        foreach (var p in plans.Where(p=>p.tree.GetComponent<OysterBakedGiant>())) {
            var saved=p.tree.GetComponent<OysterBakedGiant>();
            p.giant=true;p.localFoot=saved.localFoot;p.foot=p.tree.transform.TransformPoint(p.localFoot);
            p.localHeight=saved.height;p.height=saved.height*Mathf.Abs(p.tree.transform.lossyScale.y);
            p.stemRadius=saved.stemRadius;p.variant=saved.variant;p.layers=saved.layers;
            p.width=saved.width;p.bearing=saved.bearing;p.crownMultiplier=saved.width;
            p.caps=Bounds(p,p.width,p.bearing);thick.Add(p);
        }
        foreach(var p in ranked) {
            if(hasBakedGiants)break;
            if(thick.Count>=s.thickStalkCount)break;
            if(thick.Any(q=>Distance(p,q)<s.thickTreeSeparation))continue;
            float oldHeight=p.height,oldLocalHeight=p.localHeight,oldRadius=p.stemRadius;
            int oldLayers=p.layers;
            p.giant=true;
            p.height=ordinaryMaximum*s.thickHeightMultiplier*Mathf.Lerp(1,1.05f,OysterForestSettings.Noise(p.variant+90));
            p.localHeight=p.height/Mathf.Abs(p.tree.transform.lossyScale.y);
            p.layers=OysterForestGeometry.Layers(p.height);
            p.stemRadius*=s.thickStalkMultiplier;
            p.crownMultiplier=s.thickCrownMultiplier;
            bool placed=false;
            var neighbours=plans.Where(q=>q!=p).ToArray();
            // Reserve a complete large silhouette before accepting a giant. Never replace it with tiny caps.
            for(int size=0;size<=6 && !placed;size++)for(int turn=0;turn<24;turn++) {
                float width=Mathf.Max(.75f,1-size*.045f)*p.crownMultiplier;
                float bearing=turn*Mathf.PI*2/24;
                var caps=Bounds(p,width,bearing);
                if(!Fits(p,caps,neighbours))continue;
                p.caps=caps;
                if(thick.Any(q=>!Fits(q,q.caps,new[]{p}))){p.caps=null;continue;}
                p.width=width;p.bearing=bearing;placed=true;break;
            }
            if(placed)thick.Add(p);
            else {p.giant=false;p.height=oldHeight;p.localHeight=oldLocalHeight;p.stemRadius=oldRadius;p.layers=oldLayers;p.crownMultiplier=1;p.width=1;p.bearing=0;p.caps=null;}

        }
        var narrow=plans.Where(p=>!thick.Contains(p)).OrderByDescending(p=>plans.Count(q=>q!=p&&Distance(p,q)<s.neighbourhoodRadius)).ThenBy(Space).Take(s.narrowCrownCount).ToArray();
        foreach(var p in narrow)p.crownMultiplier=s.narrowCrownMultiplier;
        GiantOriginalHeights=thick.Select(p=>p.sourceHeight).ToArray();
        ThickStalkTrees=thick.Select(p=>p.tree.transform).ToArray();
        NarrowCrownTrees=narrow.Select(p=>p.tree.transform).ToArray();
    }

    void OnDestroy()
    {
        foreach (var mesh in generatedMeshes) if (mesh != null) Destroy(mesh);
        generatedMeshes.Clear();
    }
}
