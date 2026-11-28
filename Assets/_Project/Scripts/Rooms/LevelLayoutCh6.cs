using System;
using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>
    /// Chapter 6 level data (<c>Ch6_Mechanics_Contract.md</c> §1.3 / §2.3 / §3.3). P0 skeleton: the data classes and
    /// the validation hooks only; each work package (W1 ice / W2 ice floors / W3 standing doors) fills its own hook.
    /// Every field is optional and defaults to "absent", so levels that do not use it parse, validate and generate
    /// exactly as before. Room-level arrays live on <see cref="RoomLayout"/> (<c>ice</c>, <c>iceFloors</c>,
    /// <c>standingDoors</c>) and the steam flag on <see cref="DoorLayout.steam"/>; coordinates are room-local.
    /// </summary>
    public partial class LevelLayout
    {
        /// <summary>Ch6 §1.3: seconds of continuous steam that melt an ice block. Range [0.25, 5].</summary>
        public float meltSeconds = DefaultMeltSeconds;
        /// <summary>Ch6 §2.3: speed of a box sliding on an ice floor (m/s). Range [1, 6].</summary>
        public float slideSpeed = DefaultSlideSpeed;

        public const float DefaultMeltSeconds = 1.5f;
        public const float DefaultSlideSpeed = 3f;

        /// <summary>The level uses any chapter 6 data (steam doors, ice blocks, ice floors, standing doors).</summary>
        public bool HasCh6Data
        {
            get
            {
                if (rooms == null) return false;
                foreach (RoomLayout room in rooms)
                {
                    if (room == null) continue;
                    if (room.ice?.Count > 0 || room.iceFloors?.Count > 0 || room.standingDoors?.Count > 0) return true;
                    if (room.doors != null)
                        foreach (DoorLayout door in room.doors)
                            if (door != null && door.steam) return true;
                }
                return false;
            }
        }

        void ValidateCh6(Dictionary<string, (RoomLayout room, DoorLayout door)> sockets)
        {
            if (rooms != null)
                foreach (RoomLayout room in rooms)
                {
                    if (room == null) continue;
                    room.ice ??= new List<IceLayout>();
                    room.iceFloors ??= new List<IceFloorLayout>();
                    room.standingDoors ??= new List<StandingDoorLayout>();
                }
            ValidateSteamAndIce(sockets);
            ValidateIceFloors(sockets);
            ValidateStandingDoors(sockets);
        }

        // ---------------------------------------------------------------- §1.3 steam + ice (W1)

        const float MinMeltSeconds = 0.25f, MaxMeltSeconds = 5f, OpeningExtrusionDepth = 0.5f;

        /// <summary>Ch6 §1.3: steam doors, ice ids, seal / box geometry and overlaps, meltFrom reachability, meltSeconds range.</summary>
        void ValidateSteamAndIce(Dictionary<string, (RoomLayout room, DoorLayout door)> sockets)
        {
            if (float.IsNaN(meltSeconds) || meltSeconds < MinMeltSeconds || meltSeconds > MaxMeltSeconds)
                throw new FormatException(
                    $"Level '{levelId}': meltSeconds {meltSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture)} must be in [0.25, 5].");

            var steamDoors = new List<(RoomLayout room, DoorLayout door)>();
            if (rooms != null)
                foreach (RoomLayout room in rooms)
                {
                    if (room == null) continue;
                    foreach (DoorLayout door in room.doors)
                    {
                        if (door == null || !door.steam) continue;
                        string doorPrefix = $"Level '{levelId}' room '{room.roomId}' door '{door.socketId}'";
                        if (door.IsFold || door.IsCut)
                            throw new FormatException(
                                $"{doorPrefix}: steam door cannot have kind '{door.kind}' (must be Fixed or Reconfigurable).");
                        if (door.concealed)
                            throw new FormatException($"{doorPrefix}: steam door cannot be concealed.");
                        steamDoors.Add((room, door));
                    }
                }

            var iceIds = new HashSet<string>(StringComparer.Ordinal);
            var sealedDoors = new HashSet<string>(StringComparer.Ordinal);
            if (rooms == null) return;

            foreach (RoomLayout room in rooms)
            {
                if (room == null || room.ice == null) continue;
                for (int i = 0; i < room.ice.Count; i++)
                {
                    IceLayout ice = room.ice[i];
                    if (ice == null || string.IsNullOrEmpty(ice.id))
                        throw new FormatException($"Level '{levelId}' room '{room.roomId}' ice '#{i}': is missing 'id'.");

                    string prefix = $"Level '{levelId}' room '{room.roomId}' ice '{ice.id}'";
                    if (!iceIds.Add(ice.id))
                        throw new FormatException($"{prefix}: duplicate ice id '{ice.id}'.");

                    bool hasSeal = !string.IsNullOrEmpty(ice.seal);
                    bool hasBox = ice.size.x != 0f || ice.size.y != 0f || ice.size.z != 0f;
                    if (hasSeal == hasBox)
                        throw new FormatException($"{prefix}: must specify exactly one of 'seal' or non-zero 'size'.");

                    if (hasSeal)
                        ValidateIceSeal(room, ice, prefix, sealedDoors);
                    else
                        ValidateIceBox(room, ice, prefix);

                    ValidateIceMeltFrom(room, ice, prefix, steamDoors);
                }
            }
        }

        void ValidateIceSeal(RoomLayout room, IceLayout ice, string prefix, HashSet<string> sealedDoors)
        {
            DoorLayout sealedDoor = room.doors.Find(d => d.socketId == ice.seal);
            if (sealedDoor == null)
                throw new FormatException($"{prefix}: seal names '{ice.seal}', which is not a door of room '{room.roomId}'.");
            if (sealedDoor.steam)
                throw new FormatException($"{prefix}: cannot seal steam door '{ice.seal}'.");
            if (sealedDoor.IsCut || sealedDoor.IsFold)
                throw new FormatException(
                    $"{prefix}: cannot seal {sealedDoor.kind} door '{ice.seal}' (must be Fixed or Reconfigurable).");
            if (!sealedDoors.Add(ice.seal))
                throw new FormatException($"{prefix}: door '{ice.seal}' is already sealed by another ice.");
        }

        void ValidateIceBox(RoomLayout room, IceLayout ice, string prefix)
        {
            Vector3 sz = ice.size, rs = room.size;
            if (float.IsNaN(sz.x) || float.IsNaN(sz.y) || float.IsNaN(sz.z)
                || float.IsInfinity(sz.x) || float.IsInfinity(sz.y) || float.IsInfinity(sz.z)
                || sz.x < 0.2f || sz.x > rs.x || sz.y < 0.2f || sz.y > rs.y || sz.z < 0.2f || sz.z > rs.z)
                throw new FormatException($"{prefix}: size {sz} must have each component in [0.2, room size {rs}].");

            Vector3 min = new Vector3(ice.center.x - sz.x * 0.5f, ice.center.y, ice.center.z - sz.z * 0.5f);
            Vector3 max = new Vector3(ice.center.x + sz.x * 0.5f, ice.center.y + sz.y, ice.center.z + sz.z * 0.5f);
            if (!InsideInterior(room, min.x, max.x, min.y, max.y, min.z, max.z))
                throw new FormatException($"{prefix}: box {min}-{max} must be entirely inside room '{room.roomId}'.");

            var iceBounds = new Bounds();
            iceBounds.SetMinMax(min, max);

            foreach (DoorLayout door in room.doors)
                if (OverlapsIce(iceBounds, DoorOpeningExtrusion(room, door)))
                    throw new FormatException($"{prefix}: overlaps door '{door.socketId}' opening.");

            foreach (WindowLayout window in room.windows)
                if (OverlapsIce(iceBounds, WindowOpeningExtrusion(room, window)))
                    throw new FormatException($"{prefix}: overlaps window on {window.Side} wall.");

            foreach (ApertureLayout aperture in room.apertures)
                if (OverlapsIce(iceBounds, ApertureOpeningExtrusion(room, aperture)))
                    throw new FormatException($"{prefix}: overlaps aperture '{aperture.id}'.");

            foreach (FixtureLayout fixture in room.fixtures)
                if (OverlapsIce(iceBounds, fixture.GetBounds(room)))
                    throw new FormatException($"{prefix}: overlaps fixture '{fixture.id}'.");

            if (objects != null)
                foreach (ObjectLayout obj in objects)
                {
                    if (obj == null || obj.roomId != room.roomId) continue;
                    var objBounds = new Bounds(obj.position + Vector3.up * (obj.size * 0.5f), Vector3.one * obj.size);
                    if (OverlapsIce(iceBounds, objBounds))
                        throw new FormatException($"{prefix}: overlaps object '{obj.id}'.");
                }
        }

        void ValidateIceMeltFrom(RoomLayout room, IceLayout ice, string prefix, List<(RoomLayout room, DoorLayout door)> steamDoors)
        {
            if (ice.meltFrom == null || ice.meltFrom.Count == 0)
                throw new FormatException($"{prefix}: meltFrom must be non-empty.");

            foreach (string entry in ice.meltFrom)
            {
                DoorLayout entryDoor = string.IsNullOrEmpty(entry) ? null : room.doors.Find(d => d.socketId == entry);
                if (entryDoor == null)
                    throw new FormatException($"{prefix}: meltFrom names '{entry}', which is not a door of room '{room.roomId}'.");
                if (entryDoor.IsCut || entryDoor.IsFold)
                    throw new FormatException(
                        $"{prefix}: meltFrom door '{entry}' cannot have kind '{entryDoor.kind}' (must be Fixed or Reconfigurable).");
                if (!CanReceiveSteam(room, entryDoor, steamDoors))
                    throw new FormatException($"{prefix}: meltFrom door '{entry}' can never get steam (no steam door can be linked to it).");
            }
        }

        bool CanReceiveSteam(RoomLayout targetRoom, DoorLayout entryDoor, List<(RoomLayout room, DoorLayout door)> steamDoors)
        {
            string targetZone = HasZones ? ZoneOf(targetRoom.roomId) : null;
            foreach ((RoomLayout sRoom, DoorLayout sDoor) in steamDoors)
            {
                if (sDoor.socketId == entryDoor.socketId) continue;
                if (HasInitialConnection(sDoor.socketId, entryDoor.socketId)) return true;
                if (sDoor.IsReconfigurable && entryDoor.IsReconfigurable
                    && string.Equals(sDoor.type ?? "Standard", entryDoor.type ?? "Standard", StringComparison.Ordinal)
                    && (!HasZones || ZoneOf(sRoom.roomId) == targetZone))
                    return true;
            }
            return false;
        }

        bool HasInitialConnection(string a, string b)
        {
            if (connections == null) return false;
            foreach (ConnectionLayout c in connections)
                if (c != null && ((c.a == a && c.b == b) || (c.a == b && c.b == a)))
                    return true;
            return false;
        }

        static Bounds DoorOpeningExtrusion(RoomLayout room, DoorLayout door)
        {
            Vector3 n = GreyboxRoomSolver.OutwardNormal(door);
            Vector3 up = door.LocalUp;
            Vector3 right = Vector3.Cross(up, n);
            Vector3 center = GreyboxRoomSolver.OpeningCenter(room, door);
            center += n * Vector3.Dot(FaceGeometry.InnerCenter(room, door.Side) - center, n);
            return new Bounds(center - n * (OpeningExtrusionDepth * 0.5f),
                FaceGeometry.Abs(right) * door.width + FaceGeometry.Abs(up) * door.height + FaceGeometry.Abs(n) * OpeningExtrusionDepth);
        }

        static Bounds WindowOpeningExtrusion(RoomLayout room, WindowLayout window)
        {
            WallSide side = window.Side;
            Vector3 n = FaceGeometry.Normal(side);
            Vector3 tangent = side == WallSide.North || side == WallSide.South ? Vector3.right : Vector3.forward;
            Vector3 center = Vector3.Scale(FaceGeometry.Abs(n), FaceGeometry.InnerCenter(room, side))
                + tangent * window.offset + Vector3.up * (window.elevation + window.height * 0.5f);
            return new Bounds(center - n * (OpeningExtrusionDepth * 0.5f),
                FaceGeometry.Abs(tangent) * window.width + Vector3.up * window.height + FaceGeometry.Abs(n) * OpeningExtrusionDepth);
        }

        static Bounds ApertureOpeningExtrusion(RoomLayout room, ApertureLayout aperture)
        {
            WallSide side = aperture.Side;
            Vector3 n = FaceGeometry.Normal(side);
            Vector3 center = GreyboxRoomSolver.ApertureCenter(room, aperture);
            center += n * Vector3.Dot(FaceGeometry.InnerCenter(room, side) - center, n);
            return new Bounds(center - n * (OpeningExtrusionDepth * 0.5f),
                (Vector3.one - FaceGeometry.Abs(n)) * aperture.size + FaceGeometry.Abs(n) * OpeningExtrusionDepth);
        }

        static bool OverlapsIce(Bounds a, Bounds b)
        {
            const float tol = RoomOverlapTolerance;
            return a.min.x < b.max.x - tol && b.min.x < a.max.x - tol
                && a.min.y < b.max.y - tol && b.min.y < a.max.y - tol
                && a.min.z < b.max.z - tol && b.min.z < a.max.z - tol;
        }

        // ---------------------------------------------------------------- §2.3 ice floors (W2)

        const float MinSlideSpeed = 1f, MaxSlideSpeed = 6f, IceFloorTouch = 1e-3f;

        /// <summary>
        /// Ch6 §2.3: ids (level-unique), face, rectangle inside the face's inner surface, no overlap with that face's door
        /// openings (touching a sill is fine: that is how a box slides into a door) or with other ice floors on the face,
        /// non-Floor faces only in rotatable rooms, slideSpeed in [1, 6].
        /// </summary>
        void ValidateIceFloors(Dictionary<string, (RoomLayout room, DoorLayout door)> sockets)
        {
            if (float.IsNaN(slideSpeed) || slideSpeed < MinSlideSpeed || slideSpeed > MaxSlideSpeed)
                throw new FormatException(
                    $"Level '{levelId}': slideSpeed {slideSpeed.ToString(System.Globalization.CultureInfo.InvariantCulture)} must be in [1, 6].");
            if (rooms == null) return;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (RoomLayout room in rooms)
            {
                if (room == null || room.iceFloors == null) continue;
                var placed = new List<(WallSide side, Rect rect, string id)>();
                for (int i = 0; i < room.iceFloors.Count; i++)
                {
                    IceFloorLayout floor = room.iceFloors[i];
                    if (floor == null || string.IsNullOrEmpty(floor.id))
                        throw new FormatException($"Level '{levelId}' room '{room.roomId}' ice floor '#{i}': is missing 'id'.");
                    string prefix = $"Level '{levelId}' room '{room.roomId}' ice floor '{floor.id}'";
                    if (!ids.Add(floor.id))
                        throw new FormatException($"{prefix}: duplicate ice floor id '{floor.id}'.");
                    WallSide side;
                    try { side = floor.FaceSide; }
                    catch (FormatException e) { throw new FormatException($"{prefix}: {e.Message}"); }
                    if (side != WallSide.Floor && !room.IsRotatable)
                        throw new FormatException(
                            $"{prefix}: face '{side}' is never underfoot in a room that cannot rotate (only Floor ice outside rotatable rooms).");
                    if (side == WallSide.Ceiling && !room.ceiling)
                        throw new FormatException($"{prefix}: is on the ceiling, but the room has none.");
                    Rect rect = floor.FaceRect(room);
                    if (rect.width <= 0f || rect.height <= 0f || float.IsNaN(rect.width) || float.IsNaN(rect.height))
                        throw new FormatException($"{prefix}: size must be positive in the plane of the {side} face.");
                    if (!FaceGeometry.Fits(room, side, Shrink(rect, IceFloorTouch)))
                        throw new FormatException($"{prefix}: rectangle must lie inside the {side} face of the room.");
                    foreach (DoorLayout door in room.doors)
                        if (door != null && door.Side == side
                            && Shrink(rect, IceFloorTouch).Overlaps(FaceGeometry.Project(side, GreyboxRoomSolver.DoorCut(room, door))))
                            throw new FormatException($"{prefix}: overlaps the opening of door '{door.socketId}' (it may only touch its sill).");
                    foreach (var other in placed)
                        if (other.side == side && Shrink(rect, IceFloorTouch).Overlaps(other.rect))
                            throw new FormatException($"{prefix}: overlaps ice floor '{other.id}' on the {side} face.");
                    placed.Add((side, rect, floor.id));
                }
            }
        }

        static Rect Shrink(Rect r, float by) => Rect.MinMaxRect(r.xMin + by, r.yMin + by, r.xMax - by, r.yMax - by);

        // ---------------------------------------------------------------- §3.3 standing doors (W3)

        /// <summary>P0: empty hook. W3 fills in §3.3 (room rules, clearance, socket ids, no sun).</summary>
        void ValidateStandingDoors(Dictionary<string, (RoomLayout room, DoorLayout door)> sockets)
        {
        }
    }

    /// <summary>
    /// Ch6 §1.3 an ice block (<c>rooms[].ice[]</c>): solid until steam from one of its <see cref="meltFrom"/> doors
    /// melts it. Either a door seal (<see cref="seal"/>) or an axis-aligned box (<see cref="center"/> / <see cref="size"/>).
    /// </summary>
    [Serializable]
    public class IceLayout
    {
        /// <summary>Level-unique id (required).</summary>
        public string id;
        /// <summary>Socket id of a door of this room the ice fills flush; empty = a box block.</summary>
        public string seal;
        /// <summary>Box blocks: room-local bottom-face centre (same convention as <see cref="GoalLayout.center"/>).</summary>
        public Vector3 center;
        /// <summary>Box blocks: size in metres.</summary>
        public Vector3 size;
        /// <summary>Doors of this room: steam coming out of any of them melts the block (required, non-empty).</summary>
        public List<string> meltFrom = new List<string>();

        /// <summary>The block seals a door rather than standing as a box.</summary>
        public bool IsSeal => !string.IsNullOrEmpty(seal);
    }

    /// <summary>
    /// Ch6 §2.3 an ice floor (<c>rooms[].iceFloors[]</c>): a rectangle on one face of the room where boxes (and the
    /// player) slide. Visual only: the face's collision is unchanged; <c>Puzzles/IceSurface</c> registers the rectangle.
    /// </summary>
    [Serializable]
    public class IceFloorLayout
    {
        /// <summary>Level-unique id (required).</summary>
        public string id;
        /// <summary>The face it lies on: "Floor" (default) | "Ceiling" | "North" | "South" | "East" | "West".</summary>
        public string face = "Floor";
        /// <summary>Room-local centre of the rectangle; the component along the face normal is ignored (snapped to the face).</summary>
        public Vector3 center;
        /// <summary>Rectangle size; the component along the face normal is ignored.</summary>
        public Vector3 size;

        /// <summary>The rectangle projected onto its face (<c>FaceGeometry.Project</c> coordinates; room-local).</summary>
        public Rect FaceRect(RoomLayout room)
        {
            WallSide side = FaceSide;
            Vector3 n = FaceGeometry.Abs(FaceGeometry.Normal(side));
            Vector3 extent = Vector3.Scale(FaceGeometry.Abs(size), Vector3.one - n);
            return FaceGeometry.Project(side, new Bounds(center, extent));
        }

        /// <summary>
        /// Ch6 §2.4 (W2p 实施记录): the strips of door threshold this Floor ice continues onto, room-local
        /// (centre on the floor plane, full size; y = 0). For every upright wall door at floor level whose sill the
        /// rectangle touches, the part of the sill the rectangle spans, from the wall's inner surface to its centre
        /// plane (half the wall thickness: the other half belongs to the room on the other side, which registers it
        /// when its own ice touches the door). Without it the floor inside the wall thickness is not ice and a body
        /// sliding through brakes hard at the threshold. Empty for non-Floor faces.
        /// </summary>
        public List<(string socketId, Vector3 center, Vector3 size)> Thresholds(RoomLayout room)
        {
            var result = new List<(string, Vector3, Vector3)>();
            if (FaceSide != WallSide.Floor || room?.doors == null) return result;
            Rect rect = FaceRect(room); // x = room x, y = room z
            float y = room.LocalPivot.y - room.size.y * 0.5f;
            float t = room.wallThickness;
            foreach (DoorLayout door in room.doors)
            {
                if (door == null || !door.IsUprightFloorDoor || door.IsCut || door.IsFold) continue;
                WallSide side = door.Side;
                Vector3 n = FaceGeometry.Normal(side);
                bool alongX = side == WallSide.North || side == WallSide.South;
                float inner = Vector3.Dot(FaceGeometry.InnerCenter(room, side), n);
                // The rectangle reaches the wall: its edge on that side is (within tolerance) on the inner surface.
                float edge = alongX ? (n.z > 0f ? rect.yMax : -rect.yMin) : (n.x > 0f ? rect.xMax : -rect.xMin);
                if (Mathf.Abs(edge - inner) > 1e-3f) continue;
                float along0 = alongX ? rect.xMin : rect.yMin, along1 = alongX ? rect.xMax : rect.yMax;
                float pivotAlong = alongX ? room.LocalPivot.x : room.LocalPivot.z;
                float lo = Mathf.Max(along0, pivotAlong + door.offset - door.width * 0.5f);
                float hi = Mathf.Min(along1, pivotAlong + door.offset + door.width * 0.5f);
                if (hi - lo <= 1e-3f) continue;
                float depth = t * 0.5f;
                float mid = (inner + depth * 0.5f) * (alongX ? n.z : n.x);
                Vector3 c = alongX ? new Vector3((lo + hi) * 0.5f, y, mid) : new Vector3(mid, y, (lo + hi) * 0.5f);
                Vector3 sz = alongX ? new Vector3(hi - lo, 0f, depth) : new Vector3(depth, 0f, hi - lo);
                result.Add((door.socketId, c, sz));
            }
            return result;
        }

        /// <summary><see cref="face"/> parsed; missing / empty = Floor. Unknown values throw (naming the ice floor).</summary>
        public WallSide FaceSide
        {
            get
            {
                if (string.IsNullOrEmpty(face)) return WallSide.Floor;
                if (Enum.TryParse(face, true, out WallSide side) && Enum.IsDefined(typeof(WallSide), side)) return side;
                throw new FormatException($"Ice floor '{id}' has unknown face '{face}' (Floor | Ceiling | North | South | East | West).");
            }
        }
    }

    /// <summary>
    /// Ch6 §3.3 a free-standing two-faced door (<c>rooms[].standingDoors[]</c>): two back-to-back ordinary sockets on
    /// one 2.2 m opening, each with its own link, nameplate and membrane.
    /// </summary>
    [Serializable]
    public class StandingDoorLayout
    {
        /// <summary>Door-panel thickness in metres (§3.3); the two membranes sit ±0.01 m either side of the centre plane.</summary>
        public const float PanelThickness = 0.2f;

        /// <summary>Level-unique id (required).</summary>
        public string id;
        /// <summary>Room-local midpoint of the sill (on the floor).</summary>
        public Vector3 center;
        /// <summary>"North" | "South" | "East" | "West": the side the front face looks at.</summary>
        public string facing;
        public StandingDoorFaceLayout front = new StandingDoorFaceLayout();
        public StandingDoorFaceLayout back = new StandingDoorFaceLayout();
    }

    /// <summary>Ch6 §3.3 one face of a standing door: a trimmed <see cref="DoorLayout"/> (size fixed at 2.2 m).</summary>
    [Serializable]
    public class StandingDoorFaceLayout
    {
        public string socketId;
        /// <summary>"Fixed" (default) | "Reconfigurable" (Fold / Cut are rejected by the W3 validation).</summary>
        public string kind = DoorKinds.Fixed;
        public string type = "Standard";
        public bool enabled = true;
        public bool discovered;
        public bool powered = true;
        public string passes = nameof(DoorPasses.Both);
        public float maxObjectSize;
    }
}
