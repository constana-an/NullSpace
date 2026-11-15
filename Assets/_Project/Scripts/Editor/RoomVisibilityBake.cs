using System.Collections.Generic;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Ch4 §4 room culling, generation side: for levels whose JSON has <c>"culling": true</c>, solve the per-room
    /// visible sets (<see cref="RoomVisibilitySolver"/>) and store them on a scene object <c>RoomVisibility</c>
    /// (<see cref="RoomVisibility"/>). Levels without the flag get nothing, so their scenes stay byte-identical.
    /// </summary>
    public static class RoomVisibilityBake
    {
        public const string ObjectName = "RoomVisibility";

        /// <summary>Adds the baked <see cref="RoomVisibility"/> to the active scene; null when culling is off.</summary>
        public static RoomVisibility Bake(LevelLayout level)
        {
            if (level == null || !level.culling) return null;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            SortedDictionary<string, List<string>> sets = RoomVisibilitySolver.Solve(level);
            var entries = new List<RoomVisibility.Entry>();
            int total = 0;
            foreach (var pair in sets)
            {
                entries.Add(new RoomVisibility.Entry { roomId = pair.Key, visible = new List<string>(pair.Value) });
                total += pair.Value.Count;
            }
            var component = new GameObject(ObjectName).AddComponent<RoomVisibility>();
            component.SetEntries(entries);
            Debug.Log($"[RoomVisibilityBake] {level.levelId}: {sets.Count} rooms, mean visible set " +
                      $"{(sets.Count > 0 ? (float)total / sets.Count : 0f):0.0} rooms, solved in {watch.ElapsedMilliseconds} ms");
            return component;
        }
    }
}
