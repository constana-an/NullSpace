using System;
using System.Collections.Generic;

namespace NullSpace.Rooms
{
    /// <summary>Player-facing door names follow room and door JSON order, never socket-id hints.</summary>
    public static class DoorLabels
    {
        public static Dictionary<string, string> DisplayNames(LevelLayout level)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (RoomLayout room in level.rooms)
            {
                string letter = room.roomId.StartsWith("Room_", StringComparison.Ordinal)
                    ? room.roomId.Substring("Room_".Length) : room.roomId;
                for (int i = 0; i < room.doors.Count; i++)
                {
                    string name = $"{letter}-{i + 1}";
                    if (!used.Add(name) || result.ContainsKey(room.doors[i].socketId))
                        throw new InvalidOperationException($"Level '{level.levelId}': duplicate door label '{name}' or socket '{room.doors[i].socketId}'.");
                    result.Add(room.doors[i].socketId, name);
                }
            }
            return result;
        }
    }
}
