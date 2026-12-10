using System;
using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>
    /// Ch7 stage machinery §3 follow spots (room-level <c>followSpots</c>). Missing = none.
    /// </summary>
    public partial class LevelLayout
    {
        public const int MaxSpotAims = 8;
        /// <summary>Follow-spot body (interaction box, centred on its position).</summary>
        public static readonly Vector3 FollowSpotSize = new Vector3(0.5f, 0.5f, 0.5f);

        public bool HasFollowSpots
        {
            get
            {
                if (rooms == null) return false;
                foreach (RoomLayout room in rooms) if (room?.followSpots?.Count > 0) return true;
                return false;
            }
        }

        /// <summary>
        /// A chapter 7 level (check_ch7.has_ch7_data): items or item slots, follow spots, a prompt book, or a Stage door.
        /// Ch7_Stage_Machinery_Contract §8 (user 2026-12-09): such a level may give power sources <c>latch: true</c>
        /// without <c>sun.night</c> (the opera's pit door stays powered once the gallery spot has lit its lintel).
        /// </summary>
        public bool IsCh7Level
        {
            get
            {
                if (HasCarry || HasFollowSpots || HasCues) return true;
                if (rooms == null) return false;
                foreach (RoomLayout room in rooms)
                    if (room?.doors != null)
                        foreach (DoorLayout d in room.doors)
                            if (d != null && d.IsStage) return true;
                return false;
            }
        }

        public (RoomLayout room, FollowSpotLayout spot) FindFollowSpot(string id)
        {
            if (rooms != null && id != null)
                foreach (RoomLayout room in rooms)
                    if (room?.followSpots != null)
                        foreach (FollowSpotLayout s in room.followSpots)
                            if (s != null && s.id == id) return (room, s);
            return (null, null);
        }

        void ValidateSpots(Dictionary<string, (RoomLayout room, DoorLayout door)> sockets)
        {
            if (rooms == null) return;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (RoomLayout room in rooms)
            {
                if (room == null) continue;
                room.followSpots ??= new List<FollowSpotLayout>();
                foreach (ItemLayout i in room.items ?? new List<ItemLayout>()) if (i?.id != null) ids.Add(i.id);
                foreach (ItemSlotLayout s in room.itemSlots ?? new List<ItemSlotLayout>()) if (s?.id != null) ids.Add(s.id);
            }
            foreach (CueGoLayout g in cueDesk?.go ?? new List<CueGoLayout>()) if (g?.id != null) ids.Add(g.id);
            foreach (RoomLayout room in rooms)
            {
                if (room == null) continue;
                for (int i = 0; i < room.followSpots.Count; i++)
                {
                    FollowSpotLayout s = room.followSpots[i];
                    if (s == null || string.IsNullOrEmpty(s.id))
                        throw new FormatException($"Level '{levelId}' room '{room.roomId}' follow spot '#{i}': is missing 'id'.");
                    string prefix = $"Level '{levelId}' room '{room.roomId}' follow spot '{s.id}'";
                    if (!ids.Add(s.id)) throw new FormatException($"{prefix}: duplicate id (follow spots share the item namespace).");
                    if (room.IsScalable) throw new FormatException($"{prefix}: follow spots need a room that cannot scale.");
                    s.aims ??= new List<SpotAimLayout>();
                    if (s.aims.Count == 0 || s.aims.Count > MaxSpotAims)
                        throw new FormatException($"{prefix}: needs 1 to {MaxSpotAims} aims (has {s.aims.Count}).");
                    if (s.initialAim < 0 || s.initialAim >= s.aims.Count)
                        throw new FormatException($"{prefix}: initialAim {s.initialAim} (it has {s.aims.Count} aims).");
                    foreach (SpotAimLayout a in s.aims)
                        if (a == null || a.pitch < -89f || a.pitch > 89f)
                            throw new FormatException($"{prefix}: aim '{a?.id}' pitch must be within [-89, 89] degrees.");
                    var b = new Bounds(s.position, FollowSpotSize);
                    const float eps = 1e-3f;
                    if (b.min.x < -room.size.x * 0.5f - eps || b.max.x > room.size.x * 0.5f + eps || b.min.z < -room.size.z * 0.5f - eps
                        || b.max.z > room.size.z * 0.5f + eps || b.min.y < -eps || b.max.y > room.size.y + eps)
                        throw new FormatException($"{prefix}: at {s.position} its body must lie inside room '{room.roomId}'.");
                    // slice batch 2: the gel port sits right against the lamp, but the two boxes must not share space
                    // (the crosshair would pick either, and the beam would start inside the port)
                    foreach (ItemSlotLayout other in room.itemSlots ?? new List<ItemSlotLayout>())
                        if (other != null && Overlaps(other.Bounds, b))
                            throw new FormatException($"{prefix}: its body overlaps item slot '{other.id}'.");
                    if (string.IsNullOrEmpty(s.gelSlot)) continue;
                    (RoomLayout slotRoom, ItemSlotLayout slot) = FindItemSlot(s.gelSlot);
                    if (slot == null) throw new FormatException($"{prefix}: gelSlot '{s.gelSlot}' is not an item slot of this level.");
                    if (slotRoom != room) throw new FormatException($"{prefix}: gelSlot '{s.gelSlot}' must be in room '{room.roomId}'.");
                    if (slot.accepts?.kind != "gel") throw new FormatException($"{prefix}: gelSlot '{s.gelSlot}' must accept kind 'gel'.");
                }
            }
        }
    }

    /// <summary>Ch7 stage machinery §3.2 a follow spot (turns between aims; a gel in its port colours the beam).</summary>
    [Serializable]
    public class FollowSpotLayout
    {
        public string id;
        /// <summary>Room-local centre of the lamp head.</summary>
        public Vector3 position;
        public List<SpotAimLayout> aims = new List<SpotAimLayout>();
        public int initialAim;
        /// <summary>Item slot (kind gel, same room) whose gel colours the beam; empty = always white.</summary>
        public string gelSlot;
    }

    /// <summary>A follow-spot aim: yaw around room +Y from +Z (degrees), pitch up positive.</summary>
    [Serializable]
    public class SpotAimLayout
    {
        public string id;
        public float yaw;
        public float pitch;

        /// <summary>Room-local beam direction.</summary>
        public Vector3 LocalDirection => Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward;
    }
}
