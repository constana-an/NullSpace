using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace NullSpace.UI
{
    /// <summary>
    /// Ch4 §5.2 floor-plan page of the scanner, as pure data (no GameObject; EditMode-tested). The view only paints it.
    ///
    ///  - <b>Map space</b>: metres, x = world X, y = −world Z (north is up on screen, y grows downwards like UI).
    ///  - <b>Storeys</b>: every room's floor Y, sorted and clustered: a floor within <see cref="StoreyTolerance"/> of a
    ///    cluster's lowest floor joins it; the cluster's lowest floor is the storey's height.
    ///  - <b>Rooms per storey</b>: a room is on every storey whose height lies in [floor − tol, floor + height − tol)
    ///    (its interior span), so an 8 m cube shows on its own storey and the next one, never on the storey that starts
    ///    at its ceiling slab.
    ///  - <b>Drawn rooms</b>: visited, or holding a discovered socket. The rest of the level stays hidden.
    ///  - <b>Bounds</b>: union of every drawn room on every storey (does not jump when the storey changes).
    ///  - <b>Links</b>: only the current room's connected doors, only while the current room is on the shown storey: a
    ///    segment to the partner door when the partner's room is drawn on this storey, else a stub labelled with the
    ///    partner door when its room is drawn on another storey, or "?" when it is not drawn at all.
    /// </summary>
    public static class FloorPlanModel
    {
        public const float StoreyTolerance = 0.5f;
        const float StubLength = 1.6f;

        public struct RoomInput
        {
            public string RoomId;
            /// <summary>Short label drawn on the map (the room's short id, e.g. 401).</summary>
            public string Label;
            public string ZoneId;
            /// <summary>Interior footprint (world X / Z).</summary>
            public float MinX, MaxX, MinZ, MaxZ;
            /// <summary>Floor height (world Y of the floor top) and interior height.</summary>
            public float FloorY, Height;
            /// <summary>Impossible spaces #8 (room <c>planOffset</c>): drawn away from where it is. Such a room still
            /// gets its storey, but does not count toward <see cref="Plan.BuildingStoreys"/>.</summary>
            public bool Relocated;
        }

        public struct DoorInput
        {
            public string Label;
            public string RoomId;
            public Vector3 Position;
            /// <summary>World outward normal of the door (stub direction).</summary>
            public Vector3 Outward;
            public string PartnerLabel;
            public string PartnerRoomId;
            public Vector3 PartnerPosition;
            /// <summary>World height the door stands at (its lowest point: a wall door's sill, a hatch's plane); null =
            /// unknown (the door is drawn on every storey its room is drawn on, as before).</summary>
            public float? LevelY;
        }

        public sealed class MapRoom
        {
            public string RoomId, Label, ZoneId;
            public int ZoneIndex;
            public Rect Rect;
            public bool Visited, Current;
        }

        public sealed class MapLink
        {
            public string From, To;
            public Vector2 A, B;
            public bool Stub;
        }

        public sealed class Plan
        {
            public readonly List<float> Storeys = new List<float>();
            /// <summary>Index into <see cref="Storeys"/> shown; −1 when the level has no rooms.</summary>
            public int Storey = -1;
            /// <summary>Storey the player stands on (default selection).</summary>
            public int PlayerStorey = -1;
            /// <summary>
            /// The building's storey count shown after "storey N /": the storeys of the rooms drawn where they are. Equals
            /// <see cref="Storeys"/>.Count unless a room is drawn elsewhere (<see cref="RoomInput.Relocated"/>) on a
            /// storey of its own: chapter 4's sixth floor reads "6 / 5" (Impossible_Spaces_v0.1.md §8.4).
            /// </summary>
            public int BuildingStoreys;
            public readonly List<MapRoom> Rooms = new List<MapRoom>();
            public readonly List<MapLink> Links = new List<MapLink>();
            public Rect Bounds;
            public string CurrentRoomId;

            /// <summary>Plain text mirror (tests, logs).</summary>
            public string Text
            {
                get
                {
                    var sb = new StringBuilder();
                    sb.Append("storey ").Append(Storey + 1).Append('/').Append(BuildingStoreys);
                    if (Storey >= 0) sb.Append(" y=").Append(Storeys[Storey].ToString("0.0", CultureInfo.InvariantCulture));
                    foreach (MapRoom room in Rooms)
                    {
                        sb.Append('\n').Append("room ").Append(room.Label).Append(" zone=").Append(room.ZoneId ?? "-");
                        if (!room.Visited) sb.Append(" seen");
                        if (room.Current) sb.Append(" current");
                    }
                    foreach (MapLink link in Links)
                        sb.Append('\n').Append("link ").Append(link.From).Append(" -> ").Append(link.To);
                    return sb.ToString();
                }
            }
        }

        /// <summary>Storey heights (ascending) for these rooms.</summary>
        public static List<float> Storeys(IEnumerable<RoomInput> rooms)
        {
            var floors = new List<float>();
            foreach (RoomInput room in rooms) floors.Add(room.FloorY);
            floors.Sort();
            var storeys = new List<float>();
            foreach (float y in floors)
                if (storeys.Count == 0 || y - storeys[storeys.Count - 1] > StoreyTolerance) storeys.Add(y);
            return storeys;
        }

        /// <summary>The room's interior spans the storey at height <paramref name="storeyY"/>.</summary>
        public static bool OnStorey(RoomInput room, float storeyY) =>
            storeyY >= room.FloorY - StoreyTolerance && storeyY < room.FloorY + room.Height - StoreyTolerance;

        /// <summary>Highest storey at or below the feet (with tolerance); the lowest storey when below all of them.</summary>
        public static int StoreyAt(IReadOnlyList<float> storeys, float feetY)
        {
            int index = storeys.Count > 0 ? 0 : -1;
            for (int i = 0; i < storeys.Count; i++)
                if (storeys[i] <= feetY + StoreyTolerance) index = i;
            return index;
        }

        /// <summary>
        /// The storey a door of <paramref name="room"/> belongs to: the storey at its height <paramref name="doorY"/>,
        /// kept within the storeys the room spans (a ceiling hatch belongs to the room's top storey). A room on one
        /// storey has all its doors there; a tall room (the chapter 4 shaft, 5 storeys) has each door on its own.
        /// </summary>
        public static int DoorStorey(IReadOnlyList<float> storeys, RoomInput room, float doorY)
        {
            int first = -1, last = -1;
            for (int i = 0; i < storeys.Count; i++)
                if (OnStorey(room, storeys[i])) { if (first < 0) first = i; last = i; }
            int at = StoreyAt(storeys, doorY);
            return first < 0 ? at : Mathf.Clamp(at, first, last);
        }

        /// <summary>
        /// A room drawn <paramref name="offset"/> (world metres) away from where it is (room <c>planOffset</c>): its
        /// footprint and floor move, and it is marked <see cref="RoomInput.Relocated"/>. Zero = unchanged.
        /// </summary>
        public static RoomInput Relocate(RoomInput room, Vector3 offset)
        {
            if (offset == Vector3.zero) return room;
            room.MinX += offset.x; room.MaxX += offset.x;
            room.MinZ += offset.z; room.MaxZ += offset.z;
            room.FloorY += offset.y;
            room.Relocated = true;
            return room;
        }

        /// <summary>
        /// Rooms whose floors make the plan's storeys: every room drawn where it is, and a relocated room only once the
        /// player has been in it. Chapter 4's sixth floor (Impossible_Spaces_v0.1.md §11): the plan says "storey 6 / 5"
        /// only after the player has walked into 601, never earlier (e.g. at the top of the stair).
        /// </summary>
        public static List<RoomInput> StoreyRooms(IReadOnlyList<RoomInput> rooms, ICollection<string> visited)
        {
            var list = new List<RoomInput>(rooms.Count);
            foreach (RoomInput room in rooms)
                if (!room.Relocated || (visited != null && visited.Contains(room.RoomId))) list.Add(room);
            return list.Count > 0 ? list : new List<RoomInput>(rooms);
        }

        /// <summary>Storeys counted for the building: those of the rooms drawn where they are (all rooms when every
        /// one is relocated).</summary>
        public static int BuildingStoreyCount(IReadOnlyList<RoomInput> rooms)
        {
            var real = new List<RoomInput>();
            foreach (RoomInput room in rooms) if (!room.Relocated) real.Add(room);
            return Storeys(real.Count > 0 ? real : (IEnumerable<RoomInput>)rooms).Count;
        }

        public static Rect RectOf(RoomInput room) =>
            new Rect(room.MinX, -room.MaxZ, room.MaxX - room.MinX, room.MaxZ - room.MinZ);

        public static Vector2 ToMap(Vector3 world) => new Vector2(world.x, -world.z);

        /// <param name="selectedStorey">Storey index to show; out of range = the player's storey.</param>
        public static Plan Build(IReadOnlyList<RoomInput> rooms, IReadOnlyList<string> zones, ICollection<string> visited,
            ICollection<string> discoveredRooms, string currentRoomId, float playerFeetY, int selectedStorey,
            IReadOnlyList<DoorInput> doors)
        {
            var plan = new Plan { CurrentRoomId = currentRoomId };
            plan.Storeys.AddRange(Storeys(StoreyRooms(rooms, visited)));
            plan.BuildingStoreys = BuildingStoreyCount(rooms);
            plan.PlayerStorey = StoreyAt(plan.Storeys, playerFeetY);
            plan.Storey = selectedStorey >= 0 && selectedStorey < plan.Storeys.Count ? selectedStorey : plan.PlayerStorey;
            if (plan.Storey < 0) return plan;
            float shown = plan.Storeys[plan.Storey];

            var drawnHere = new HashSet<string>(StringComparer.Ordinal);
            var drawnAnywhere = new HashSet<string>(StringComparer.Ordinal);
            bool any = false;
            Rect bounds = default;
            foreach (RoomInput room in rooms)
            {
                bool isVisited = visited != null && visited.Contains(room.RoomId);
                if (!isVisited && (discoveredRooms == null || !discoveredRooms.Contains(room.RoomId))) continue;
                drawnAnywhere.Add(room.RoomId);
                Rect rect = RectOf(room);
                bounds = any ? Union(bounds, rect) : rect;
                any = true;
                if (!OnStorey(room, shown)) continue;
                drawnHere.Add(room.RoomId);
                int zoneIndex = -1;
                if (zones != null)
                    for (int z = 0; z < zones.Count; z++) if (zones[z] == room.ZoneId) zoneIndex = z;
                plan.Rooms.Add(new MapRoom
                {
                    RoomId = room.RoomId, Label = room.Label, ZoneId = room.ZoneId, ZoneIndex = zoneIndex, Rect = rect,
                    Visited = isVisited, Current = room.RoomId == currentRoomId
                });
            }
            plan.Bounds = bounds;

            if (currentRoomId == null || !drawnHere.Contains(currentRoomId) || doors == null) return plan;
            RoomInput currentRoom = default;
            foreach (RoomInput room in rooms) if (room.RoomId == currentRoomId) currentRoom = room;
            foreach (DoorInput door in doors)
            {
                if (door.RoomId != currentRoomId || door.PartnerLabel == null) continue;
                if (door.LevelY.HasValue && DoorStorey(plan.Storeys, currentRoom, door.LevelY.Value) != plan.Storey)
                    continue; // on another storey of a tall room
                Vector2 a = ToMap(door.Position);
                if (drawnHere.Contains(door.PartnerRoomId))
                {
                    plan.Links.Add(new MapLink { From = door.Label, To = door.PartnerLabel, A = a, B = ToMap(door.PartnerPosition) });
                    continue;
                }
                Vector2 dir = new Vector2(door.Outward.x, -door.Outward.z);
                dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : new Vector2(0.7071f, -0.7071f); // hatch: a diagonal stub
                plan.Links.Add(new MapLink
                {
                    From = door.Label, To = drawnAnywhere.Contains(door.PartnerRoomId) ? door.PartnerLabel : "?",
                    A = a, B = a + dir * StubLength, Stub = true
                });
            }
            return plan;
        }

        static Rect Union(Rect a, Rect b) => Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin),
            Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));
    }
}
