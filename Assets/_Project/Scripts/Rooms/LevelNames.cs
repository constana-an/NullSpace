using System;
using System.Collections.Generic;
using NullSpace.Core;

namespace NullSpace.Rooms
{
    /// <summary>
    /// Ch4 §3.1 display names: room id → name (its optional <see cref="RoomLayout.nameKey"/>, else the short id) and
    /// zone id → name (its <see cref="ZoneLayout.nameKey"/>, else the string <c>zone.&lt;levelId&gt;.&lt;zoneId&gt;</c> when the
    /// table has one, so a level can be named without touching its JSON, else the id). Resolved through <see cref="UiText"/> on every
    /// call, so a language switch shows at once.
    /// </summary>
    public sealed class LevelNames
    {
        readonly string m_LevelId;
        readonly Dictionary<string, string> m_RoomKeys = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly Dictionary<string, string> m_ZoneKeys = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly Dictionary<string, string> m_RoomZone = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly List<string> m_Zones = new List<string>();

        public LevelNames(LevelLayout layout)
        {
            if (layout == null) throw new ArgumentNullException(nameof(layout));
            m_LevelId = layout.levelId;
            foreach (RoomLayout room in layout.rooms)
            {
                if (!string.IsNullOrEmpty(room.nameKey)) m_RoomKeys[room.roomId] = room.nameKey;
                else if (!string.IsNullOrEmpty(m_LevelId))
                {
                    string byRoom = $"room.{m_LevelId}.{room.roomId}";
                    if (UiText.Has(byRoom)) m_RoomKeys[room.roomId] = byRoom;
                }
            }
            if (!layout.HasZones) return;
            foreach (ZoneLayout zone in layout.zones)
            {
                m_Zones.Add(zone.id);
                string byId = $"zone.{layout.levelId}.{zone.id}";
                if (!string.IsNullOrEmpty(zone.nameKey)) m_ZoneKeys[zone.id] = zone.nameKey;
                else if (UiText.Has(byId)) m_ZoneKeys[zone.id] = byId;
                foreach (string room in zone.rooms) m_RoomZone[room] = zone.id;
            }
        }

        /// <summary>Zone ids in JSON order (empty without zones).</summary>
        public IReadOnlyList<string> Zones => m_Zones;

        /// <summary>Zone of <paramref name="roomId"/>; null without zones.</summary>
        public string ZoneOf(string roomId) =>
            roomId != null && m_RoomZone.TryGetValue(roomId, out string zone) ? zone : null;

        /// <summary>"Room_401" → "401"; ids without the prefix are returned as they are.</summary>
        public static string ShortRoomId(string roomId) =>
            roomId != null && roomId.StartsWith("Room_", StringComparison.Ordinal) ? roomId.Substring("Room_".Length) : roomId;

        public string RoomName(string roomId) =>
            roomId != null && m_RoomKeys.TryGetValue(roomId, out string key) ? UiText.Get(key) : ShortRoomId(roomId);

        public string ZoneName(string zoneId) =>
            zoneId != null && m_ZoneKeys.TryGetValue(zoneId, out string key) ? UiText.Get(key) : zoneId;
    }
}
