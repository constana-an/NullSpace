using System.Collections.Generic;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Bake the per-room visible sets for opted-in levels and the opera into a scene object.
    /// The opera opts in at build time to keep existing checkpoint hashes (the full JSON) intact.
    /// </summary>
    public static class RoomVisibilityBake
    {
        public const string ObjectName = "RoomVisibility";

        /// <summary>Adds the baked <see cref="RoomVisibility"/> to the active scene; null when culling is off.</summary>
        public static RoomVisibility Bake(LevelLayout level)
        {
            if (level == null) return null;
            bool opera = level.levelId == NullSpace.Core.OperaSanctuaryProgress.Opera;
            if (!level.culling && !opera) return null;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            SortedDictionary<string, List<string>> sets = RoomVisibilitySolver.Solve(level);
            // Through two facing panes the player sees the opposite box interiors.
            // The general portal walk stops at the auditorium. Only add sightlines,
            // never discovery edges or the separate stage box.
            if (opera && sets.TryGetValue("Room_STALLS", out var stalls))
            {
                var boxes = level.rooms.FindAll(r => r.roomId.StartsWith("Room_LOGE", System.StringComparison.Ordinal)
                    && stalls.Contains(r.roomId));
                foreach (var box in boxes)
                {
                    var visible = sets[box.roomId];
                    foreach (var peer in boxes)
                        if (box.position.x * peer.position.x < 0 && !visible.Contains(peer.roomId))
                            visible.Add(peer.roomId);
                    visible.Sort(System.StringComparer.Ordinal);
                }
            }
            var entries = new List<RoomVisibility.Entry>();
            int total = 0;
            foreach (var pair in sets)
            {
                entries.Add(new RoomVisibility.Entry { roomId = pair.Key, visible = new List<string>(pair.Value) });
                total += pair.Value.Count;
            }
            var component = new GameObject(ObjectName).AddComponent<RoomVisibility>();
            // OperaLevelStyle uses time-sliced OnAwake reflections. Allow a full capture before hiding rooms.
            component.SetEntries(entries, warmupFrames: opera ? 16 : 0);
            Debug.Log($"[RoomVisibilityBake] {level.levelId}: {sets.Count} rooms, mean visible set " +
                      $"{(sets.Count > 0 ? (float)total / sets.Count : 0f):0.0} rooms, solved in {watch.ElapsedMilliseconds} ms");
            return component;
        }
    }
}
