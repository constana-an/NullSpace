using System;
using System.Collections.Generic;
using System.IO;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Impossible spaces #12 (Documentation/GDD/Impossible_Spaces_v0.1.md §11): a "set" = a copy of the school's looks,
    /// shifted by <c>offset</c>, for a room that stands far away from where the player believes it is (chapter 4's 601,
    /// physically 1 km east, drawn on the plan over 504). Read from <see cref="DataPath"/>; run by
    /// <see cref="SchoolLevelStyle"/> after the exterior props.
    ///
    ///  - The compiled exterior (sky dome, ground, yard, roofs; <see cref="SchoolLevelStyle.ExteriorRootName"/>) is copied
    ///    at the top level (<see cref="ExteriorCopyName"/>): never culled, so the sky also surrounds the other rooms of the
    ///    copy space (chapter 4's zone S).
    ///  - Every real room's visible mesh renderers (not the rooms in <c>skipRooms</c>; no membranes, text or lines) and
    ///    the exterior props are copied under the set room's root (<see cref="SetRootName"/>), so room culling shows
    ///    them only while that room is visible.
    /// Presentation only: no colliders (checked), shared meshes and materials (no new assets).
    /// </summary>
    public static class SchoolSets
    {
        public const string DataPath = "Assets/_Project/Data/Styles/SchoolSets.json";
        public const string SetRootName = "SchoolSet";
        public const string ExteriorCopyName = "SchoolExteriorSet";

        [Serializable] public class SetData
        {
            public string levelId;
            public string room;
            public Vector3 offset;
            public List<string> skipRooms = new List<string>();
            public string note;
        }

        [Serializable] class FileData { public List<SetData> sets = new List<SetData>(); }

        public static List<SetData> Load(string levelId)
        {
            var list = new List<SetData>();
            if (!File.Exists(DataPath)) return list;
            FileData file = JsonUtility.FromJson<FileData>(File.ReadAllText(DataPath));
            if (file?.sets == null) return list;
            foreach (SetData set in file.sets)
                if (set != null && set.levelId == levelId) list.Add(set);
            return list;
        }

        public static string Apply(LevelBuildContext ctx)
        {
            var notes = new List<string>();
            foreach (SetData set in Load(ctx.Level.levelId))
            {
                if (!ctx.Rooms.TryGetValue(set.room, out Transform host))
                    throw new InvalidOperationException($"[SchoolSets] {ctx.Level.levelId}: set room '{set.room}' does not exist.");
                var skip = new HashSet<string>(set.skipRooms ?? new List<string>(), StringComparer.Ordinal);
                var root = new GameObject(SetRootName).transform;
                root.SetParent(host, false);
                root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                root.localScale = Vector3.one;
                int copied = 0;
                foreach (KeyValuePair<string, Transform> room in ctx.Rooms)
                    if (!skip.Contains(room.Key)) copied += CopyRenderers(room.Value, root, set.offset, room.Key);
                GameObject props = GameObject.Find(SchoolExterior.RootName);
                if (props != null) copied += CopyRenderers(props.transform, root, set.offset, "Props");
                GameObject exterior = GameObject.Find(SchoolLevelStyle.ExteriorRootName);
                if (exterior != null)
                {
                    var top = new GameObject(ExteriorCopyName).transform;
                    copied += CopyRenderers(exterior.transform, top, set.offset, "Exterior");
                }
                foreach (Collider c in root.GetComponentsInChildren<Collider>(true))
                    throw new InvalidOperationException($"[SchoolSets] {c.name} has a collider: a set is presentation only");
                notes.Add($"set {set.room} +{set.offset}: {copied} renderers");
            }
            return notes.Count > 0 ? string.Join("; ", notes) : "no sets";
        }

        static bool Skipped(Renderer r)
        {
            if (!(r is MeshRenderer) || !r.enabled || !r.gameObject.activeInHierarchy) return true;
            if (r.GetComponent<TextMesh>() != null) return true;
            for (Transform t = r.transform; t != null; t = t.parent)
                if (t.name.StartsWith("Membrane_", StringComparison.Ordinal) || t.name == SetRootName) return true;
            return false;
        }

        static int CopyRenderers(Transform from, Transform into, Vector3 offset, string tag)
        {
            int n = 0;
            foreach (MeshRenderer r in from.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (Skipped(r)) continue;
                MeshFilter f = r.GetComponent<MeshFilter>();
                if (f == null || f.sharedMesh == null) continue;
                var go = new GameObject($"{tag}_{r.name}");
                go.transform.SetParent(into, false);
                go.transform.SetPositionAndRotation(r.transform.position + offset, r.transform.rotation);
                go.transform.localScale = r.transform.lossyScale;
                go.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh;
                var copy = go.AddComponent<MeshRenderer>();
                copy.sharedMaterials = r.sharedMaterials;
                copy.shadowCastingMode = r.shadowCastingMode;
                copy.receiveShadows = r.receiveShadows;
                copy.lightmapIndex = r.lightmapIndex;
                copy.lightmapScaleOffset = r.lightmapScaleOffset;
                n++;
            }
            return n;
        }
    }
}
