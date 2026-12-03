using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Plain-text form of a terrain layer, for AI tools (Claude, ChatGPT) and diffs. Written by Export, read by Import
/// (Level Editor window, or LevelLayerTools.ImportJsonIntoOpenScene from the command line). Positions are metres in
/// the layer's space (the world's local space when the slot has no offset). Vectors are {"x":..,"y":..,"z":..}.
/// Sculpt edits are not in the text (only their count); import never touches them.
///
/// Example:
/// {
///   "layer": "AI Rough Layout", "author": "AI", "notes": "two islands and a cave",
///   "stamps": [
///     { "id": "isle1", "shape": "FloatingIsland", "op": "Add", "position": {"x":0,"y":40,"z":30}, "size": {"x":18,"y":20,"z":15}, "noise": 1.2 },
///     { "id": "cave1", "shape": "Tunnel", "op": "Carve", "position": {"x":-20,"y":0,"z":0}, "size": {"x":3,"y":1.5,"z":0},
///       "path": [ {"x":0,"y":0,"z":0}, {"x":10,"y":-6,"z":12} ] }
///   ],
///   "placements": [ { "prefab": "Assets/Prefabs/LevelKit/Kit_Slab_4x4.prefab", "position": {"x":5,"y":2,"z":8}, "rotation": {"x":0,"y":45,"z":0}, "scale": 1 } ]
/// }
/// </summary>
[Serializable]
public sealed class LevelLayerJson
{
    public string layer;
    public string author;
    public string notes;
    public int sculptSamples;
    public StampJson[] stamps;
    public PlacementJson[] placements;

    [Serializable]
    public sealed class StampJson
    {
        public string id;
        public string name;
        public bool disabled;
        public string shape;
        public string op;
        public Vector3 position;
        public Vector3 rotation;
        public Vector3 size;
        public float blend = -1f;
        public float rounding = -1f;
        public float noise = -1f;
        public float noiseScale = -1f;
        public int seed;
        public Vector3[] path;
        /// <summary>Asset path of a captured volume (Volume stamps).</summary>
        public string volume;
    }

    [Serializable]
    public sealed class PlacementJson
    {
        /// <summary>Asset path of the prefab, e.g. Assets/Prefabs/Creatures/FuzzCreature.prefab.</summary>
        public string prefab;
        public string name;
        public Vector3 position;
        public Vector3 rotation;
        /// <summary>Uniform scale (0 = 1).</summary>
        public float scale;
        /// <summary>Per-axis scale; used instead of scale when not zero.</summary>
        public Vector3 scale3;
    }

    public static LevelLayerJson From(TerrainLayer layer)
    {
        var json = new LevelLayerJson
        {
            layer = layer.name,
            author = layer.author.ToString(),
            notes = layer.notes,
            sculptSamples = layer.SculptSampleCount,
        };
        var stamps = new List<StampJson>();
        foreach (TerrainStamp s in layer.stamps)
        {
            if (s == null) continue;
            stamps.Add(new StampJson
            {
                id = s.id, name = s.name, disabled = !s.enabled, shape = s.shape.ToString(), op = s.operation.ToString(),
                position = s.position, rotation = s.rotation, size = s.size, blend = s.blend, rounding = s.rounding,
                noise = s.noise, noiseScale = s.noiseScale, seed = s.seed,
                path = s.path != null && s.path.Count > 0 ? s.path.ToArray() : null,
                volume = s.volume != null ? AssetDatabase.GetAssetPath(s.volume) : null,
            });
        }
        json.stamps = stamps.ToArray();
        var placements = new List<PlacementJson>();
        foreach (TerrainLayer.Placement p in layer.placements)
        {
            if (p.prefab == null) continue;
            Vector3 scale = p.scale;
            bool uniform = Mathf.Approximately(scale.x, scale.y) && Mathf.Approximately(scale.y, scale.z);
            placements.Add(new PlacementJson
            {
                prefab = AssetDatabase.GetAssetPath(p.prefab), name = p.name, position = p.position,
                rotation = p.rotation.eulerAngles, scale = uniform ? scale.x : 0f, scale3 = uniform ? Vector3.zero : scale,
            });
        }
        json.placements = placements.ToArray();
        return json;
    }

    /// <summary>
    /// Writes the stamps (replacing all of them) and, when the text has a "placements" list, the saved placements into
    /// a layer. Problems (unknown shapes, missing prefabs) are returned as messages; the rest still imports.
    /// </summary>
    public List<string> ApplyTo(TerrainLayer layer, bool replacePlacements)
    {
        var problems = new List<string>();
        if (!string.IsNullOrEmpty(author) && Enum.TryParse(author, true, out TerrainLayerAuthor who)) layer.author = who;
        if (notes != null) layer.notes = notes;
        var result = new List<TerrainStamp>();
        if (stamps != null)
            foreach (StampJson s in stamps)
            {
                if (s == null) continue;
                if (!Enum.TryParse(s.shape ?? "", true, out TerrainStampShape shape)) { problems.Add("Unknown shape '" + s.shape + "' (stamp " + s.id + ")"); continue; }
                TerrainStampOperation op = TerrainStampOperation.Add;
                if (!string.IsNullOrEmpty(s.op) && !Enum.TryParse(s.op, true, out op)) { problems.Add("Unknown op '" + s.op + "' (stamp " + s.id + ")"); continue; }
                TerrainStamp stamp = TerrainStamp.Preset(shape, op, s.position);
                stamp.operation = op;
                stamp.id = string.IsNullOrEmpty(s.id) ? TerrainStamp.NewId() : s.id;
                stamp.name = string.IsNullOrEmpty(s.name) ? stamp.id : s.name;
                stamp.enabled = !s.disabled;
                stamp.rotation = s.rotation;
                if (s.size != Vector3.zero) stamp.size = s.size;
                if (s.blend >= 0f) stamp.blend = s.blend;
                if (s.rounding >= 0f) stamp.rounding = s.rounding;
                if (s.noise >= 0f) stamp.noise = s.noise;
                if (s.noiseScale > 0f) stamp.noiseScale = s.noiseScale;
                stamp.seed = s.seed;
                if (s.path != null && s.path.Length > 0) stamp.path = new List<Vector3>(s.path);
                if (!string.IsNullOrEmpty(s.volume))
                {
                    stamp.volume = AssetDatabase.LoadAssetAtPath<TerrainVolumeData>(s.volume);
                    if (stamp.volume == null) problems.Add("Volume not found: " + s.volume);
                }
                result.Add(stamp);
            }
        layer.stamps = result;

        if (replacePlacements)
        {
            var list = new List<TerrainLayer.Placement>();
            if (placements != null)
                foreach (PlacementJson p in placements)
                {
                    if (p == null) continue;
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p.prefab ?? "");
                    if (prefab == null) { problems.Add("Prefab not found: " + p.prefab); continue; }
                    Vector3 scale = p.scale3 != Vector3.zero ? p.scale3 : Vector3.one * (p.scale > 0f ? p.scale : 1f);
                    list.Add(new TerrainLayer.Placement
                    {
                        prefab = prefab, name = string.IsNullOrEmpty(p.name) ? prefab.name : p.name,
                        position = p.position, rotation = Quaternion.Euler(p.rotation), scale = scale,
                    });
                }
            layer.placements = list;
        }
        layer.MarkChanged();
        return problems;
    }
}
