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
        /// <summary>
        /// Remote glimpse (ch6 review v1 §2-2): a box that goes through a door into a room the player is not in is shown in
        /// a small inset until it comes to rest (<see cref="NullSpace.Puzzles.RemoteGlimpse"/>). Default off.
        /// </summary>
        public bool remoteGlimpse;

        public const float DefaultMeltSeconds = 4.0f;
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
                    if (room.footprints?.Count > 0) return true; // Ch6 P2 §6
                    if (room.lamps?.Count > 0 || room.lampSockets?.Count > 0 || room.shoji?.Count > 0) return true; // Ch6 P2 §7
                    if (room.platforms?.Count > 0) return true; // Ch6 P2 §8.0
                    if (room.snowSources?.Count > 0 || room.snowBuckets?.Count > 0) return true; // Ch6 P2 §8
                    if (room.pools?.Count > 0 || room.poolValves?.Count > 0 || room.poolInlets?.Count > 0) return true; // Ch6 P2 §9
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
                    room.footprints ??= new List<FootprintLayout>();
                    room.lamps ??= new List<LampLayout>();
                    room.lampSockets ??= new List<LampSocketLayout>();
                    room.shoji ??= new List<ShojiLayout>();
                    foreach (LampSocketLayout s in room.lampSockets) if (s != null) s.shoji ??= new List<string>();
                    room.platforms ??= new List<PlatformLayout>();
                    foreach (PlatformLayout p in room.platforms) if (p != null) p.stops ??= new List<float>();
                    room.snowSources ??= new List<SnowSourceLayout>();
                    room.snowBuckets ??= new List<SnowBucketLayout>();
                    foreach (SnowBucketLayout b in room.snowBuckets) if (b != null) b.from ??= new List<string>();
                    room.pools ??= new List<PoolLayout>();
                    foreach (PoolLayout p in room.pools) if (p != null) p.floats ??= new List<string>();
                    room.poolValves ??= new List<PoolValveLayout>();
                    room.poolInlets ??= new List<PoolInletLayout>();
                }
            ValidateSteamAndIce(sockets);
            ValidateIceFloors(sockets);
            ValidateStandingDoors(sockets);
            ValidateFootprints(); // Ch6 P2 §6.3 (LevelLayoutCh6Footprints.cs)
            ValidateShoji(); // Ch6 P2 §7.3 (LevelLayoutCh6Shoji.cs)
            ValidatePlatforms(); // Ch6 P2 §8.0.3 (LevelLayoutCh6Platforms.cs)
            ValidateSnow(); // Ch6 P2 §8.3 (LevelLayoutCh6Snow.cs)
            ValidateWater(); // Ch6 P2 §9.3 (LevelLayoutCh6Water.cs)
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

        /// <summary>Ch6 §3.3 (W3): the JSON writes a top-level <c>sun</c> key (set by <see cref="FromJson"/>; not a JSON key).</summary>
        [NonSerialized] internal bool m_WritesSun;

        /// <summary>
        /// Ch6 §3.3 (W3), from <see cref="ValidateContents"/>'s room loop: checks a room's standing-door ids and face socket
        /// ids, then registers both faces (as <see cref="StandingDoorLayout.FaceDoor"/>) in the level's socket table, so
        /// connections, power targets and zones see them as ordinary sockets of the room.
        /// </summary>
        void RegisterStandingFaces(RoomLayout room, HashSet<string> socketIds,
            Dictionary<string, (RoomLayout room, DoorLayout door)> sockets, HashSet<string> standingIds)
        {
            if (room.standingDoors == null) return;
            for (int i = 0; i < room.standingDoors.Count; i++)
            {
                StandingDoorLayout sd = room.standingDoors[i];
                string label = StandingLabel(room, sd, i);
                if (sd == null) throw new FormatException($"{label}: is null.");
                if (string.IsNullOrEmpty(sd.id)) throw new FormatException($"{label}: is missing 'id'.");
                if (!standingIds.Add(sd.id)) throw new FormatException($"{label}: duplicate standing door id.");
                if (sd.front == null || sd.back == null) throw new FormatException($"{label}: needs both 'front' and 'back'.");
                if (string.IsNullOrEmpty(sd.front.socketId) || string.IsNullOrEmpty(sd.back.socketId))
                    throw new FormatException($"{label}: 'front' and 'back' each need a 'socketId'.");
                if (sd.front.socketId == sd.back.socketId)
                    throw new FormatException($"{label}: front and back need different socket ids ('{sd.front.socketId}').");
                try { _ = sd.FacingSide; }
                catch (FormatException e) { throw new FormatException($"{label}: {e.Message}", e); }
                foreach (bool back in new[] { false, true })
                {
                    StandingDoorFaceLayout face = back ? sd.back : sd.front;
                    string kind = string.IsNullOrEmpty(face.kind) ? DoorKinds.Fixed : face.kind;
                    if (!string.Equals(kind, DoorKinds.Fixed, StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(kind, DoorKinds.Reconfigurable, StringComparison.OrdinalIgnoreCase))
                        throw new FormatException($"{label}: {(back ? "back" : "front")} kind '{face.kind}' must be Fixed or Reconfigurable.");
                    DoorLayout door = sd.FaceDoor(back);
                    _ = door.PassRule; // throws on unknown values
                    if (!socketIds.Add(door.socketId))
                        throw new FormatException($"{label}: duplicate socketId '{door.socketId}'.");
                    sockets.Add(door.socketId, (room, door));
                    if (!objectTraversal && (door.PassRule != DoorPasses.Both || door.maxObjectSize != 0f))
                        throw new FormatException(
                            $"{label}: face '{door.socketId}' sets passes / maxObjectSize, which need \"objectTraversal\": true on the level.");
                }
            }
        }

        /// <summary>
        /// A raised standing door (ch1 playtest v1 I1, 1-09: the exit stands on the 3F ledge) is allowed when its sill is the
        /// top of a Block fixture whose footprint holds the whole frame.
        /// </summary>
        static bool StandsOnBlock(RoomLayout room, StandingDoorLayout sd)
        {
            Bounds frame = sd.FrameBounds;
            foreach (FixtureLayout f in room.fixtures)
            {
                if (f == null || !f.IsBlock) continue;
                Bounds fb = f.GetBounds(room);
                if (Mathf.Abs(fb.max.y - sd.center.y) <= 1e-3f
                    && frame.min.x >= fb.min.x - 1e-4f && frame.max.x <= fb.max.x + 1e-4f
                    && frame.min.z >= fb.min.z - 1e-4f && frame.max.z <= fb.max.z + 1e-4f)
                    return true;
            }
            return false;
        }

        static string StandingLabel(RoomLayout room, StandingDoorLayout sd, int index) =>
            $"Room '{room.roomId}' standing door '{(sd != null && !string.IsNullOrEmpty(sd.id) ? sd.id : "#" + index)}'";

        /// <summary>Clear space each side of a standing door, from the panel surface (§3.3 / Issue #43 two-sided).</summary>
        public const float StandingDoorClearance = 1.5f;

        /// <summary>Ch6 §3.3 (W3): room rules, footprint + clearance, initial links, no sun.</summary>
        void ValidateStandingDoors(Dictionary<string, (RoomLayout room, DoorLayout door)> sockets)
        {
            bool any = false;
            foreach (RoomLayout room in rooms)
            {
                if (room == null || room.standingDoors.Count == 0) continue;
                any = true;
                for (int i = 0; i < room.standingDoors.Count; i++)
                {
                    StandingDoorLayout sd = room.standingDoors[i];
                    string label = StandingLabel(room, sd, i);
                    if (room.IsRotatable) throw new FormatException($"{label}: a room with standing doors must not be rotatable.");
                    if (room.IsScalable) throw new FormatException($"{label}: a room with standing doors must not be scalable.");
                    if (room.GravityAxisDirection != Vector3.down)
                        throw new FormatException($"{label}: a room with standing doors needs gravity -Y.");
                    if (Mathf.Abs(sd.center.y) > 1e-4f && !StandsOnBlock(room, sd))
                        throw new FormatException(
                            $"{label}: center.y must be 0 (the sill stands on the floor) or the top of a Block fixture the whole frame stands on.");
                    Vector3 half = room.size * 0.5f;
                    foreach (Bounds b in sd.SpaceBounds())
                        if (b.min.x < -half.x - 1e-4f || b.max.x > half.x + 1e-4f || b.min.z < -half.z - 1e-4f
                            || b.max.z > half.z + 1e-4f || b.max.y > room.size.y + 1e-4f)
                            throw new FormatException(
                                $"{label}: the frame and {StandingDoorClearance} m of clear space on each side must be inside the room.");
                    foreach (FixtureLayout fixture in room.fixtures)
                    {
                        Bounds fb = fixture.GetBounds(room);
                        foreach (Bounds b in sd.SpaceBounds())
                            if (StrictOverlap(b, fb))
                                throw new FormatException($"{label}: the frame or its clear space overlaps fixture '{fixture.id}'.");
                    }
                    for (int j = 0; j < room.standingDoors.Count; j++)
                    {
                        if (j == i) continue;
                        foreach (Bounds a in sd.SpaceBounds())
                        foreach (Bounds b in room.standingDoors[j].SpaceBounds())
                            if (StrictOverlap(a, b))
                                throw new FormatException(
                                    $"{label}: the frame or its clear space overlaps standing door '{room.standingDoors[j].id}'.");
                    }
                    if (objects != null)
                        foreach (ObjectLayout obj in objects)
                        {
                            if (obj == null || obj.roomId != room.roomId) continue;
                            var box = new Bounds(obj.position + Vector3.up * (obj.size * 0.5f), Vector3.one * obj.size);
                            foreach (Bounds b in sd.SpaceBounds())
                                if (StrictOverlap(b, box))
                                    throw new FormatException($"{label}: the frame or its clear space overlaps object '{obj.id}'.");
                        }
                }
            }
            if (!any) return;

            foreach (ConnectionLayout c in connections)
                if (StandingDoorOf(c.a) is StandingDoorLayout sd && StandingDoorOf(c.b) == sd)
                    throw new FormatException(
                        $"Connection '{c.a}' <-> '{c.b}': the front and back of standing door '{sd.id}' cannot be connected to each other.");

            if (m_WritesSun)
                throw new FormatException("a level with standing doors cannot have a 'sun' in P1 (beams through standing doors come later).");
            foreach (RoomLayout room in rooms)
            {
                if (room.apertures.Count > 0)
                    throw new FormatException(
                        $"a level with standing doors cannot use the sun in P1: room '{room.roomId}' has apertures.");
                foreach (FixtureLayout fixture in room.fixtures)
                    if (fixture.IsSensor)
                        throw new FormatException(
                            $"a level with standing doors cannot use the sun in P1: room '{room.roomId}' has sensor '{fixture.id}'.");
            }
        }

        static bool StrictOverlap(Bounds a, Bounds b) =>
            a.min.x < b.max.x - 1e-4f && a.max.x > b.min.x + 1e-4f && a.min.y < b.max.y - 1e-4f && a.max.y > b.min.y + 1e-4f
            && a.min.z < b.max.z - 1e-4f && a.max.z > b.min.z + 1e-4f;

        /// <summary>The standing door one of whose faces is <paramref name="socketId"/>, or null.</summary>
        public StandingDoorLayout StandingDoorOf(string socketId)
        {
            if (socketId == null || rooms == null) return null;
            foreach (RoomLayout room in rooms)
            {
                if (room?.standingDoors == null) continue;
                foreach (StandingDoorLayout sd in room.standingDoors)
                    if (sd?.front?.socketId == socketId || sd?.back?.socketId == socketId) return sd;
            }
            return null;
        }

        /// <summary>The level has at least one standing door.</summary>
        public bool HasStandingDoors
        {
            get
            {
                if (rooms != null)
                    foreach (RoomLayout room in rooms)
                        if (room?.standingDoors?.Count > 0) return true;
                return false;
            }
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
        /// rectangle touches, the part of the sill the rectangle spans, through the whole wall thickness. Without it
        /// the floor inside the wall is not ice and a body sliding through brakes hard at the threshold. Past the
        /// centre plane too: the door takes the player once per frame, after all of the motor's sub-steps, so below
        /// 60 fps some sub-steps stand on the outer half of the sill. Empty for non-Floor faces.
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
                float depth = t;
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

        /// <summary>Clear opening (v1.1 Q3) and frame of each face.</summary>
        public const float Opening = DoorLayout.StandardOpening, FrameThickness = 0.15f;

        /// <summary><see cref="facing"/> parsed (North / South / East / West). Throws naming the door otherwise.</summary>
        public WallSide FacingSide
        {
            get
            {
                if (!string.IsNullOrEmpty(facing) && Enum.TryParse(facing, true, out WallSide side)
                    && (side == WallSide.North || side == WallSide.South || side == WallSide.East || side == WallSide.West))
                    return side;
                throw new FormatException($"Standing door '{id}' has facing '{facing}' (North | South | East | West).");
            }
        }

        /// <summary>Room-local unit vector the front face looks along (+facing).</summary>
        public Vector3 FacingVector => FaceGeometry.Normal(FacingSide);

        /// <summary>Room-local in-plane axis across the opening (facing × ... : +X for North/South, +Z for East/West).</summary>
        public Vector3 Tangent => Mathf.Abs(FacingVector.z) > 0.5f ? Vector3.right : Vector3.forward;

        [NonSerialized] DoorLayout m_Front, m_Back;

        /// <summary>
        /// The face as an ordinary <see cref="DoorLayout"/> (cached; not serialised): its <c>wall</c> is the wall a wall
        /// door with the same forward would be on (front: the side opposite <see cref="facing"/>, forward = −facing; back:
        /// <see cref="facing"/>, forward = +facing), so <see cref="GreyboxRoomSolver.OutwardNormal"/> is right; it is never
        /// placed on that wall (<see cref="DoorLayout.IsStandingFace"/>).
        /// </summary>
        public DoorLayout FaceDoor(bool backFace)
        {
            ref DoorLayout cached = ref backFace ? ref m_Back : ref m_Front;
            StandingDoorFaceLayout f = backFace ? back : front;
            if (cached != null && cached.socketId == f.socketId) return cached;
            WallSide side = FacingSide;
            WallSide wall = backFace ? side : Opposite(side);
            cached = new DoorLayout
            {
                socketId = f.socketId, wall = wall.ToString(),
                kind = string.IsNullOrEmpty(f.kind) ? DoorKinds.Fixed : f.kind,
                type = string.IsNullOrEmpty(f.type) ? "Standard" : f.type,
                enabled = f.enabled, discovered = f.discovered, powered = f.powered,
                passes = f.passes, maxObjectSize = f.maxObjectSize,
                width = Opening, height = Opening, frameThickness = FrameThickness,
                m_StandingDoor = this, m_StandingBack = backFace,
            };
            return cached;
        }

        static WallSide Opposite(WallSide side) => side switch
        {
            WallSide.North => WallSide.South, WallSide.South => WallSide.North,
            WallSide.East => WallSide.West, _ => WallSide.East,
        };

        /// <summary>Room-local socket pose of a face: origin = sill midpoint on the centre plane, forward into the face.</summary>
        public (Vector3 position, Quaternion rotation) SocketPose(bool backFace) =>
            (center, Quaternion.LookRotation(backFace ? FacingVector : -FacingVector, Vector3.up));

        /// <summary>Room-local bounds of the frame (posts + lintel + panel depth), 2.5 × 2.35 × 0.2.</summary>
        public Bounds FrameBounds
        {
            get
            {
                Vector3 t = Tangent, n = FaceGeometry.Abs(FacingVector);
                float w = Opening + 2f * FrameThickness, h = Opening + FrameThickness;
                return new Bounds(center + Vector3.up * (h * 0.5f), t * w + Vector3.up * h + n * PanelThickness);
            }
        }

        /// <summary>The frame and the clear-space box on each side (<see cref="LevelLayout.StandingDoorClearance"/> deep).</summary>
        public IEnumerable<Bounds> SpaceBounds()
        {
            Bounds frame = FrameBounds;
            yield return frame;
            Vector3 f = FacingVector, n = FaceGeometry.Abs(f);
            float depth = LevelLayout.StandingDoorClearance, offset = PanelThickness * 0.5f + depth * 0.5f;
            Vector3 size = frame.size - n * PanelThickness + n * depth;
            yield return new Bounds(frame.center + f * offset, size);
            yield return new Bounds(frame.center - f * offset, size);
        }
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

    /// <summary>Ch6 §3.3 room helpers: wall doors and standing-door faces together.</summary>
    public static class StandingDoorRooms
    {
        /// <summary>Both faces of every standing door of the room (front, back, in JSON order).</summary>
        public static IEnumerable<DoorLayout> StandingFaces(this RoomLayout room)
        {
            if (room?.standingDoors == null) yield break;
            foreach (StandingDoorLayout sd in room.standingDoors)
            {
                if (sd == null) continue;
                yield return sd.FaceDoor(false);
                yield return sd.FaceDoor(true);
            }
        }

        /// <summary>Wall doors / hatches first, then standing-door faces.</summary>
        public static IEnumerable<DoorLayout> DoorsAndFaces(this RoomLayout room)
        {
            foreach (DoorLayout door in room.doors) yield return door;
            foreach (DoorLayout face in room.StandingFaces()) yield return face;
        }

        /// <summary>The room's door or standing-door face <paramref name="socketId"/>, or null.</summary>
        public static DoorLayout FindDoorOrFace(this RoomLayout room, string socketId)
        {
            foreach (DoorLayout door in room.DoorsAndFaces())
                if (door.socketId == socketId) return door;
            return null;
        }
    }
}
