using System;
using System.Collections.Generic;

namespace NullSpace.Rooms
{
    /// <summary>Player-facing door names follow room and door JSON order, never socket-id hints (or a door's authored <c>label</c>).</summary>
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
                int i = 0;
                foreach (DoorLayout door in room.DoorsAndFaces()) // Ch6 §3.3: standing-door faces after the wall doors
                {
                    string name = $"{letter}-{++i}";
                    bool authored = !string.IsNullOrEmpty(door.label);
                    if (authored) name = door.label; // Ch7 slice: may repeat on purpose; automatic names stay unique
                    if ((!used.Add(name) && !authored) || result.ContainsKey(door.socketId))
                        throw new InvalidOperationException($"Level '{level.levelId}': duplicate door label '{name}' or socket '{door.socketId}'.");
                    result.Add(door.socketId, name);
                }
            }
            return result;
        }
    }
}
