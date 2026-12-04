using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>
    /// Ch6 P2 §6.3 footprints in the snow (<c>Ch6_P2_Mechanics_Contract.md</c>): room-level <c>footprints</c> and the
    /// level-level <c>footprintSpeed</c>. Missing = none, so every older level parses, validates and generates as before.
    /// </summary>
    public partial class LevelLayout
    {
        /// <summary>Ch6 P2 §6.3: replay speed of a footprint trail (m/s). Range [1.5, 6].</summary>
        public float footprintSpeed = DefaultFootprintSpeed;

        public const float DefaultFootprintSpeed = 3f, MinFootprintSpeed = 1.5f, MaxFootprintSpeed = 6f;

        /// <summary>Radius of the start circle around a stone lantern (also where the bell can be rung).</summary>
        public const float FootprintStartRadius = 1.5f;
        /// <summary>Footprint of the stone lantern base (square side), and its required clearance from the walls.</summary>
        public const float LanternBase = 0.6f, LanternWallClearance = 0.3f;

        /// <summary>The level has at least one footprint trail.</summary>
        public bool HasFootprints
        {
            get
            {
                if (rooms == null) return false;
                foreach (RoomLayout room in rooms)
                    if (room?.footprints != null && room.footprints.Count > 0) return true;
                return false;
            }
        }

        /// <summary>The trail <paramref name="id"/> and its room, or (null, null).</summary>
        public (RoomLayout room, FootprintLayout trail) FindFootprints(string id)
        {
            if (rooms != null && id != null)
                foreach (RoomLayout room in rooms)
                    if (room?.footprints != null)
                        foreach (FootprintLayout f in room.footprints)
                            if (f != null && f.id == id) return (room, f);
            return (null, null);
        }

        /// <summary>Ch6 P2 §6.3: ids, room rules, lantern, snow rectangle, end plate, start circles, footprintSpeed.</summary>
        void ValidateFootprints()
        {
            if (float.IsNaN(footprintSpeed) || footprintSpeed < MinFootprintSpeed || footprintSpeed > MaxFootprintSpeed)
                throw new FormatException(
                    $"Level '{levelId}': footprintSpeed {footprintSpeed.ToString(CultureInfo.InvariantCulture)} must be in [1.5, 6].");
            if (rooms == null) return;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var endPlates = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (RoomLayout room in rooms)
            {
                if (room?.footprints == null) continue;
                for (int i = 0; i < room.footprints.Count; i++)
                {
                    FootprintLayout f = room.footprints[i];
                    if (f == null || string.IsNullOrEmpty(f.id))
                        throw new FormatException($"Level '{levelId}' room '{room.roomId}' footprints '#{i}': is missing 'id'.");
                    string prefix = $"Level '{levelId}' room '{room.roomId}' footprints '{f.id}'";
                    if (!ids.Add(f.id))
                        throw new FormatException($"{prefix}: duplicate footprints id '{f.id}'.");
                    ValidateFootprintRoom(room, prefix);
                    Rect snow = ValidateFootprintSnow(room, f, prefix);
                    ValidateFootprintLantern(room, f, snow, prefix);
                    ValidateFootprintPlate(room, f, snow, prefix, endPlates);
                }
                for (int i = 0; i < room.footprints.Count; i++)
                for (int j = i + 1; j < room.footprints.Count; j++)
                {
                    FootprintLayout a = room.footprints[i], b = room.footprints[j];
                    if (Vector2.Distance(a.LanternXZ, b.LanternXZ) < 2f * FootprintStartRadius)
                        throw new FormatException(
                            $"Level '{levelId}' room '{room.roomId}' footprints '{b.id}': its start circle overlaps the one of '{a.id}' " +
                            $"(lanterns must be at least {2f * FootprintStartRadius:0.##} m apart).");
                }
            }
        }

        static void ValidateFootprintRoom(RoomLayout room, string prefix)
        {
            if (room.IsRotatable)
                throw new FormatException($"{prefix}: footprints need a room that cannot rotate.");
            if (room.IsScalable)
                throw new FormatException($"{prefix}: footprints need a room that cannot scale.");
            if (room.GravityAxisDirection != Vector3.down)
                throw new FormatException($"{prefix}: footprints need gravity -Y (room gravity {room.GravityAxisDirection}).");
        }

        /// <summary>The snow rectangle (room-local x / z); the whole floor when <c>snow</c> is not written.</summary>
        static Rect ValidateFootprintSnow(RoomLayout room, FootprintLayout f, string prefix)
        {
            Rect floor = Rect.MinMaxRect(-room.size.x * 0.5f, -room.size.z * 0.5f, room.size.x * 0.5f, room.size.z * 0.5f);
            if (!f.HasSnow) return floor;
            Vector3 s = f.snow.size;
            if (!(s.x > 0f) || !(s.z > 0f) || float.IsInfinity(s.x) || float.IsInfinity(s.z))
                throw new FormatException($"{prefix}: snow size {s} must be positive in x and z.");
            Rect snow = f.SnowRect(room);
            const float eps = 1e-3f;
            if (snow.xMin < floor.xMin - eps || snow.xMax > floor.xMax + eps || snow.yMin < floor.yMin - eps || snow.yMax > floor.yMax + eps)
                throw new FormatException($"{prefix}: snow rectangle must lie on the floor of room '{room.roomId}'.");
            return snow;
        }

        static void ValidateFootprintLantern(RoomLayout room, FootprintLayout f, Rect snow, string prefix)
        {
            Vector3 l = f.lantern;
            if (Mathf.Abs(l.y) > 1e-3f)
                throw new FormatException($"{prefix}: lantern must stand on the floor (y 0, got {l.y.ToString(CultureInfo.InvariantCulture)}).");
            float half = LanternBase * 0.5f + LanternWallClearance;
            if (Mathf.Abs(l.x) > room.size.x * 0.5f - half || Mathf.Abs(l.z) > room.size.z * 0.5f - half)
                throw new FormatException(
                    $"{prefix}: lantern at {l} must be at least {LanternWallClearance:0.##} m from the walls of room '{room.roomId}'.");
            if (!snow.Contains(f.LanternXZ))
                throw new FormatException($"{prefix}: lantern must stand in the snow rectangle.");
            foreach (Rect ice in FootprintLayout.IceRects(room))
                if (ice.Contains(f.LanternXZ))
                    throw new FormatException($"{prefix}: lantern must not stand on ice (no prints on ice).");
            Bounds lantern = f.LanternBounds;
            if (room.fixtures != null)
                foreach (FixtureLayout fx in room.fixtures)
                {
                    if (fx == null) continue;
                    if (fx.GetBounds(room).Intersects(lantern))
                        throw new FormatException($"{prefix}: lantern overlaps fixture '{fx.id}'.");
                }
            foreach (DoorLayout door in room.doors)
            {
                Bounds zone = GreyboxRoomSolver.DoorTriggerZone(room, door);
                if (zone.Intersects(lantern))
                    throw new FormatException($"{prefix}: lantern overlaps door '{door.socketId}' or its trigger zone.");
            }
        }

        static void ValidateFootprintPlate(RoomLayout room, FootprintLayout f, Rect snow, string prefix, Dictionary<string, string> endPlates)
        {
            if (string.IsNullOrEmpty(f.plate))
                throw new FormatException($"{prefix}: is missing 'plate'.");
            FixtureLayout tray = room.fixtures?.Find(fx => fx != null && fx.HasPlate && fx.plate.id == f.plate);
            if (tray == null)
                throw new FormatException($"{prefix}: plate '{f.plate}' is not a pressure plate of room '{room.roomId}'.");
            if (tray.FaceSide != WallSide.Floor)
                throw new FormatException($"{prefix}: plate '{f.plate}' must be on the floor (tray '{tray.id}' is on the {tray.face}).");
            Rect plate = FootprintLayout.PlateRect(tray);
            const float eps = 1e-3f;
            if (plate.xMin < snow.xMin - eps || plate.xMax > snow.xMax + eps || plate.yMin < snow.yMin - eps || plate.yMax > snow.yMax + eps)
                throw new FormatException($"{prefix}: plate '{f.plate}' must lie inside the snow rectangle.");
            foreach (Rect ice in FootprintLayout.IceRects(room))
                if (ice.Overlaps(plate))
                    throw new FormatException($"{prefix}: plate '{f.plate}' must not overlap ice (no prints on ice).");
            float minDistance = FootprintStartRadius + tray.inner * 0.5f + 0.5f;
            if (Vector2.Distance(plate.center, f.LanternXZ) < minDistance)
                throw new FormatException(
                    $"{prefix}: plate '{f.plate}' is too close to the lantern (centre at least {minDistance.ToString("0.##", CultureInfo.InvariantCulture)} m away).");
            if (endPlates.TryGetValue(f.plate, out string other))
                throw new FormatException($"{prefix}: plate '{f.plate}' already ends footprints '{other}'.");
            endPlates[f.plate] = f.id;
        }
    }

    /// <summary>
    /// Ch6 P2 §6.3 a footprint trail (<c>rooms[].footprints[]</c>): a stone lantern with a bell (start circle), the
    /// copper floor plate that ends the recording, and the snow rectangle the prints are recorded on.
    /// </summary>
    [Serializable]
    public class FootprintLayout
    {
        /// <summary>Level-unique id (required).</summary>
        public string id;
        /// <summary>Room-local floor point of the stone lantern (y 0): centre of the start circle.</summary>
        public Vector3 lantern;
        /// <summary>Id of a Floor tray plate of the same room: stepping on it ends the recording; the replay holds it.</summary>
        public string plate;
        /// <summary>Optional floor rectangle where prints are recorded (x / z of center and size); missing = the whole floor.</summary>
        public FootprintSnowLayout snow = new FootprintSnowLayout();

        /// <summary>JsonUtility makes a missing <see cref="snow"/> an all-zero object: zero size = not written.</summary>
        public bool HasSnow => snow != null && (snow.size.x != 0f || snow.size.z != 0f);

        public Vector2 LanternXZ => new Vector2(lantern.x, lantern.z);

        /// <summary>Room-local bounds of the lantern (base square, 1.3 m tall).</summary>
        public Bounds LanternBounds =>
            new Bounds(lantern + Vector3.up * 0.65f, new Vector3(LevelLayout.LanternBase, 1.3f, LevelLayout.LanternBase));

        /// <summary>The snow rectangle in room-local x / z (the whole floor when not written).</summary>
        public Rect SnowRect(RoomLayout room)
        {
            if (!HasSnow)
                return Rect.MinMaxRect(-room.size.x * 0.5f, -room.size.z * 0.5f, room.size.x * 0.5f, room.size.z * 0.5f);
            Vector3 c = snow.center, s = snow.size;
            return new Rect(c.x - s.x * 0.5f, c.z - s.z * 0.5f, s.x, s.z);
        }

        /// <summary>
        /// Ch6 §6.1 (2026-12-04, lead 定（用户授权）): ice is not snow. The room's Floor ice rectangles (room-local x / z)
        /// inside the snow rectangle leave no prints: stepping on one breaks the recording (LeftSnow), like a veranda.
        /// </summary>
        public static List<Rect> IceRects(RoomLayout room)
        {
            var rects = new List<Rect>();
            if (room?.iceFloors == null) return rects;
            foreach (IceFloorLayout ice in room.iceFloors)
            {
                if (ice == null || ice.FaceSide != WallSide.Floor) continue;
                rects.Add(new Rect(ice.center.x - Mathf.Abs(ice.size.x) * 0.5f, ice.center.z - Mathf.Abs(ice.size.z) * 0.5f,
                    Mathf.Abs(ice.size.x), Mathf.Abs(ice.size.z)));
            }
            return rects;
        }

        /// <summary>The inner square of a Floor tray's plate in room-local x / z.</summary>
        public static Rect PlateRect(FixtureLayout tray) =>
            new Rect(tray.center.x - tray.inner * 0.5f, tray.center.z - tray.inner * 0.5f, tray.inner, tray.inner);
    }

    /// <summary>Ch6 P2 §6.3 the snow rectangle of a trail (y of both vectors ignored).</summary>
    [Serializable]
    public class FootprintSnowLayout
    {
        public Vector3 center;
        public Vector3 size;
    }
}
