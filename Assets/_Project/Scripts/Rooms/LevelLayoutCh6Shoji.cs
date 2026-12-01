using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>
    /// Ch6 P2 §7.3 warm-lit shoji (<c>Ch6_P2_Mechanics_Contract.md</c>): room-level <c>lamps</c>, <c>lampSockets</c> and
    /// <c>shoji</c>. Missing = none, so every older level parses, validates and generates as before.
    /// </summary>
    public partial class LevelLayout
    {
        public const float DefaultShojiDepth = 4f, MinShojiDepth = 0.5f, MaxShojiDepth = 12f;
        public const float DefaultShojiWidth = 3f, DefaultShojiHeight = 2.6f, MinShojiSize = 0.5f;
        /// <summary>The paper stands this far proud of the wall's interior face (into the room).</summary>
        public const float ShojiProud = 0.04f;
        /// <summary>Lamp stand: square top side, height; its clearance from the walls.</summary>
        public const float LampSocketSide = 0.5f, LampSocketHeight = 0.15f, LampSocketWallClearance = 0.1f;
        /// <summary>The lantern itself: square base side, height; a floor lantern's clearance from the walls.</summary>
        public const float LampSide = 0.32f, LampHeight = 0.5f, LampWallClearance = 0.2f;

        /// <summary>The level has lamps, lamp sockets or shoji.</summary>
        public bool HasShoji
        {
            get
            {
                if (rooms == null) return false;
                foreach (RoomLayout room in rooms)
                    if (room != null && (room.lamps?.Count > 0 || room.lampSockets?.Count > 0 || room.shoji?.Count > 0)) return true;
                return false;
            }
        }

        public (RoomLayout room, LampSocketLayout socket) FindLampSocket(string id)
        {
            if (rooms != null && id != null)
                foreach (RoomLayout room in rooms)
                    if (room?.lampSockets != null)
                        foreach (LampSocketLayout s in room.lampSockets)
                            if (s != null && s.id == id) return (room, s);
            return (null, null);
        }

        public (RoomLayout room, LampLayout lamp) FindLamp(string id)
        {
            if (rooms != null && id != null)
                foreach (RoomLayout room in rooms)
                    if (room?.lamps != null)
                        foreach (LampLayout l in room.lamps)
                            if (l != null && l.id == id) return (room, l);
            return (null, null);
        }

        public (RoomLayout room, ShojiLayout shoji) FindShoji(string id)
        {
            if (rooms != null && id != null)
                foreach (RoomLayout room in rooms)
                    if (room?.shoji != null)
                        foreach (ShojiLayout s in room.shoji)
                            if (s != null && s.id == id) return (room, s);
            return (null, null);
        }

        /// <summary>Ch6 P2 §7.3: ids, shoji panels, lamp sockets, lamps.</summary>
        void ValidateShoji()
        {
            if (rooms == null) return;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            // shoji first (sockets refer to them), then sockets (lamps refer to them), then lamps
            foreach (RoomLayout room in rooms)
            {
                if (room?.shoji == null) continue;
                for (int i = 0; i < room.shoji.Count; i++)
                {
                    ShojiLayout s = room.shoji[i];
                    if (s == null || string.IsNullOrEmpty(s.id))
                        throw new FormatException($"Level '{levelId}' room '{room.roomId}' shoji '#{i}': is missing 'id'.");
                    string prefix = $"Level '{levelId}' room '{room.roomId}' shoji '{s.id}'";
                    if (!ids.Add(s.id)) throw new FormatException($"{prefix}: duplicate id '{s.id}' (lamps, lamp sockets and shoji share one namespace).");
                    ValidateShojiPanel(room, s, prefix);
                }
            }
            var sockets = new Dictionary<string, (RoomLayout room, LampSocketLayout socket)>(StringComparer.Ordinal);
            foreach (RoomLayout room in rooms)
            {
                if (room?.lampSockets == null) continue;
                for (int i = 0; i < room.lampSockets.Count; i++)
                {
                    LampSocketLayout s = room.lampSockets[i];
                    if (s == null || string.IsNullOrEmpty(s.id))
                        throw new FormatException($"Level '{levelId}' room '{room.roomId}' lamp socket '#{i}': is missing 'id'.");
                    string prefix = $"Level '{levelId}' room '{room.roomId}' lamp socket '{s.id}'";
                    if (!ids.Add(s.id)) throw new FormatException($"{prefix}: duplicate id '{s.id}' (lamps, lamp sockets and shoji share one namespace).");
                    ValidateLampSocket(room, s, prefix);
                    sockets[s.id] = (room, s);
                }
                for (int i = 0; i < room.lampSockets.Count; i++)
                for (int j = i + 1; j < room.lampSockets.Count; j++)
                    if (Overlaps(room.lampSockets[i].StandBounds, room.lampSockets[j].StandBounds))
                        throw new FormatException(
                            $"Level '{levelId}' room '{room.roomId}' lamp socket '{room.lampSockets[j].id}': overlaps lamp socket '{room.lampSockets[i].id}'.");
            }
            var socketLamp = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (RoomLayout room in rooms)
            {
                if (room?.lamps == null) continue;
                for (int i = 0; i < room.lamps.Count; i++)
                {
                    LampLayout l = room.lamps[i];
                    if (l == null || string.IsNullOrEmpty(l.id))
                        throw new FormatException($"Level '{levelId}' room '{room.roomId}' lamp '#{i}': is missing 'id'.");
                    string prefix = $"Level '{levelId}' room '{room.roomId}' lamp '{l.id}'";
                    if (!ids.Add(l.id)) throw new FormatException($"{prefix}: duplicate id '{l.id}' (lamps, lamp sockets and shoji share one namespace).");
                    bool onSocket = !string.IsNullOrEmpty(l.socket);
                    if (onSocket == l.HasPosition)
                        throw new FormatException($"{prefix}: needs exactly one of 'socket' or 'position'.");
                    if (onSocket)
                    {
                        if (!sockets.ContainsKey(l.socket))
                            throw new FormatException($"{prefix}: socket '{l.socket}' is not a lamp socket of this level.");
                        if (socketLamp.TryGetValue(l.socket, out string other))
                            throw new FormatException($"{prefix}: socket '{l.socket}' already holds lamp '{other}'.");
                        socketLamp[l.socket] = l.id;
                    }
                    else ValidateFloorLamp(room, l, prefix);
                }
            }
        }

        void ValidateShojiPanel(RoomLayout room, ShojiLayout s, string prefix)
        {
            if (room.IsRotatable) throw new FormatException($"{prefix}: shoji need a room that cannot rotate.");
            if (room.IsScalable) throw new FormatException($"{prefix}: shoji need a room that cannot scale.");
            if (!s.TryWall(out WallSide side))
                throw new FormatException($"{prefix}: wall '{s.wall}' must be North, South, East or West.");
            if (!(s.width >= MinShojiSize) || !(s.height >= MinShojiSize) || float.IsInfinity(s.width) || float.IsInfinity(s.height))
                throw new FormatException($"{prefix}: width and height must be at least {MinShojiSize:0.##} m.");
            float wallLength = side == WallSide.North || side == WallSide.South ? room.size.x : room.size.z;
            const float eps = 1e-3f;
            if (Mathf.Abs(s.offset) + s.width * 0.5f > wallLength * 0.5f + eps || s.elevation < -eps || s.elevation + s.height > room.size.y + eps)
                throw new FormatException($"{prefix}: the paper must lie inside the {side} wall of room '{room.roomId}'.");
            if (float.IsNaN(s.depth) || s.depth < MinShojiDepth || s.depth > MaxShojiDepth)
                throw new FormatException($"{prefix}: depth {s.depth.ToString(CultureInfo.InvariantCulture)} must be in [0.5, 12].");
            Bounds panel = s.WallCut(room);
            foreach (DoorLayout door in room.doors)
            {
                if (door == null || door.IsHatch || door.Side != side) continue;
                if (Overlaps(panel, GreyboxRoomSolver.DoorCut(room, door)))
                    throw new FormatException($"{prefix}: overlaps door '{door.socketId}' on the {side} wall.");
            }
            if (room.windows != null)
                foreach (WindowLayout w in room.windows)
                {
                    if (w == null || w.Side != side) continue;
                    float a0 = s.offset - s.width * 0.5f, a1 = s.offset + s.width * 0.5f;
                    if (a0 < w.Max - 1e-4f && w.Min < a1 - 1e-4f && s.elevation < w.Top - 1e-4f && w.Bottom < s.elevation + s.height - 1e-4f)
                        throw new FormatException($"{prefix}: overlaps a window on the {side} wall.");
                }
            foreach (ShojiLayout other in room.shoji)
            {
                if (other == null || ReferenceEquals(other, s) || !other.TryWall(out WallSide os) || os != side) continue;
                if (room.shoji.IndexOf(other) > room.shoji.IndexOf(s)) continue; // report once, on the later one
                if (Overlaps(panel, other.WallCut(room)))
                    throw new FormatException($"{prefix}: overlaps shoji '{other.id}' on the {side} wall.");
            }
            if (string.IsNullOrEmpty(s.behind))
                throw new FormatException($"{prefix}: is missing 'behind' (the room the shoji looks into).");
            RoomLayout behind = rooms.Find(r => r != null && r.roomId == s.behind);
            if (behind == null) throw new FormatException($"{prefix}: behind '{s.behind}' is not a room of this level.");
            if (ReferenceEquals(behind, room)) throw new FormatException($"{prefix}: behind must be another room, not '{room.roomId}' itself.");
            Bounds volume = s.LitVolumeWorld(room);
            var interior = new Bounds(behind.position + Vector3.up * (behind.size.y * 0.5f), behind.size);
            if (!Overlaps(volume, interior))
                throw new FormatException(
                    $"{prefix}: behind room '{s.behind}' is not within the lit depth ({s.depth.ToString("0.##", CultureInfo.InvariantCulture)} m behind the {side} wall).");
        }

        void ValidateLampSocket(RoomLayout room, LampSocketLayout s, string prefix)
        {
            if (room.IsScalable) throw new FormatException($"{prefix}: lamp sockets need a room that cannot scale.");
            if (room.GravityAxisDirection != Vector3.down)
                throw new FormatException($"{prefix}: lamp sockets need gravity -Y (room gravity {room.GravityAxisDirection}).");
            Vector3 p = s.position;
            if (Mathf.Abs(p.y) > 1e-3f)
                throw new FormatException($"{prefix}: position must be on the floor (y 0, got {p.y.ToString(CultureInfo.InvariantCulture)}).");
            float half = LampSocketSide * 0.5f + LampSocketWallClearance;
            if (Mathf.Abs(p.x) > room.size.x * 0.5f - half || Mathf.Abs(p.z) > room.size.z * 0.5f - half)
                throw new FormatException(
                    $"{prefix}: at {p} the stand must be at least {LampSocketWallClearance:0.##} m from the walls of room '{room.roomId}'.");
            CheckFloorClear(room, s.StandBounds, prefix);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in s.shoji ?? new List<string>())
            {
                if (!seen.Add(id ?? "")) throw new FormatException($"{prefix}: lists shoji '{id}' twice.");
                if (room.shoji == null || room.shoji.Find(x => x != null && x.id == id) == null)
                    throw new FormatException($"{prefix}: shoji '{id}' is not a shoji of room '{room.roomId}'.");
            }
        }

        void ValidateFloorLamp(RoomLayout room, LampLayout l, string prefix)
        {
            if (room.IsRotatable)
                throw new FormatException($"{prefix}: a lamp on the floor needs a room that cannot rotate (use a lamp socket there).");
            if (room.IsScalable) throw new FormatException($"{prefix}: a lamp on the floor needs a room that cannot scale.");
            if (room.GravityAxisDirection != Vector3.down)
                throw new FormatException($"{prefix}: a lamp on the floor needs gravity -Y (room gravity {room.GravityAxisDirection}).");
            Vector3 p = l.position;
            if (Mathf.Abs(p.y) > 1e-3f)
                throw new FormatException($"{prefix}: position must be on the floor (y 0, got {p.y.ToString(CultureInfo.InvariantCulture)}).");
            float half = LampSide * 0.5f + LampWallClearance;
            if (Mathf.Abs(p.x) > room.size.x * 0.5f - half || Mathf.Abs(p.z) > room.size.z * 0.5f - half)
                throw new FormatException(
                    $"{prefix}: at {p} the lamp must be at least {LampWallClearance:0.##} m from the walls of room '{room.roomId}'.");
            Bounds b = l.FloorBounds;
            CheckFloorClear(room, b, prefix);
            if (room.lampSockets != null)
                foreach (LampSocketLayout s in room.lampSockets)
                    if (s != null && Overlaps(b, s.StandBounds))
                        throw new FormatException($"{prefix}: overlaps lamp socket '{s.id}'.");
        }

        /// <summary>Fixtures, door trigger zones and stone lanterns (⑥) must not touch <paramref name="b"/> (room-local).</summary>
        static void CheckFloorClear(RoomLayout room, Bounds b, string prefix)
        {
            if (room.fixtures != null)
                foreach (FixtureLayout fx in room.fixtures)
                    if (fx != null && Overlaps(fx.GetBounds(room), b))
                        throw new FormatException($"{prefix}: overlaps fixture '{fx.id}'.");
            foreach (DoorLayout door in room.doors)
                if (door != null && Overlaps(GreyboxRoomSolver.DoorTriggerZone(room, door), b))
                    throw new FormatException($"{prefix}: overlaps door '{door.socketId}' or its trigger zone.");
            if (room.footprints != null)
                foreach (FootprintLayout f in room.footprints)
                    if (f != null && Overlaps(f.LanternBounds, b))
                        throw new FormatException($"{prefix}: overlaps the stone lantern of footprints '{f.id}'.");
        }

        /// <summary>Strict overlap (touching faces do not count).</summary>
        static bool Overlaps(Bounds a, Bounds b, float eps = 1e-4f) =>
            a.min.x < b.max.x - eps && b.min.x < a.max.x - eps
            && a.min.y < b.max.y - eps && b.min.y < a.max.y - eps
            && a.min.z < b.max.z - eps && b.min.z < a.max.z - eps;
    }

    /// <summary>Ch6 P2 §7.3 a portable paper lantern (<c>rooms[].lamps[]</c>): starts on a lamp socket or on the floor.</summary>
    [Serializable]
    public class LampLayout
    {
        public string id;
        /// <summary>Lamp socket id (any room) it starts on; or empty and <see cref="position"/> on this room's floor.</summary>
        public string socket;
        /// <summary>Room-local floor point (y 0) when it starts on the floor.</summary>
        public Vector3 position;
        /// <summary>Floor yaw in degrees (around +Y).</summary>
        public float yaw;
        /// <summary>
        /// The JSON writes <c>position</c> (set by <see cref="LevelLayout.FromJson"/> from the text: JsonUtility cannot tell an
        /// unwritten vector from (0, 0, 0)). Code that builds layouts by hand sets it directly.
        /// </summary>
        [NonSerialized] public bool positionWritten;

        public bool HasPosition => positionWritten;

        /// <summary>Room-local bounds of the lantern standing on the floor.</summary>
        public Bounds FloorBounds => new Bounds(position + Vector3.up * (LevelLayout.LampHeight * 0.5f),
            new Vector3(LevelLayout.LampSide, LevelLayout.LampHeight, LevelLayout.LampSide));
    }

    /// <summary>Ch6 P2 §7.3 a lamp stand (<c>rooms[].lampSockets[]</c>): a lantern on it lights its shoji.</summary>
    [Serializable]
    public class LampSocketLayout
    {
        public string id;
        /// <summary>Room-local floor point (y 0) of the stand.</summary>
        public Vector3 position;
        /// <summary>Shoji ids of the same room lit while a lantern stands here (empty = a plain holder).</summary>
        public List<string> shoji = new List<string>();

        /// <summary>Room-local bounds of the stand plus a lantern on it.</summary>
        public Bounds StandBounds
        {
            get
            {
                float h = LevelLayout.LampSocketHeight + LevelLayout.LampHeight;
                return new Bounds(position + Vector3.up * (h * 0.5f), new Vector3(LevelLayout.LampSocketSide, h, LevelLayout.LampSocketSide));
            }
        }
    }

    /// <summary>
    /// Ch6 P2 §7.3 a paper panel on a wall's interior face (<c>rooms[].shoji[]</c>). Lit by a lamp socket that lists it,
    /// it shows the outlines of door frames and boxes up to <see cref="depth"/> m behind the wall.
    /// </summary>
    [Serializable]
    public class ShojiLayout
    {
        public string id;
        /// <summary>"North" | "South" | "East" | "West".</summary>
        public string wall;
        /// <summary>Along the wall like a door: +X for North/South, +Z for East/West (panel centre).</summary>
        public float offset;
        /// <summary>Lower edge of the paper above the floor.</summary>
        public float elevation;
        public float width = LevelLayout.DefaultShojiWidth;
        public float height = LevelLayout.DefaultShojiHeight;
        /// <summary>How far behind the paper outlines are shown (m, measured outward from the paper).</summary>
        public float depth = LevelLayout.DefaultShojiDepth;
        /// <summary>The neighbouring room the panel looks into (validated: inside the lit volume).</summary>
        public string behind;

        public bool TryWall(out WallSide side) =>
            Enum.TryParse(wall, true, out side) && Enum.IsDefined(typeof(WallSide), side)
            && side != WallSide.Ceiling && side != WallSide.Floor;

        public WallSide Side => TryWall(out WallSide side) ? side
            : throw new FormatException($"Shoji '{id}' has invalid wall '{wall}' (North | South | East | West).");

        static void Axes(WallSide side, out Vector3 tangent, out Vector3 normal)
        {
            switch (side)
            {
                case WallSide.North: tangent = Vector3.right; normal = Vector3.forward; break;
                case WallSide.South: tangent = Vector3.right; normal = Vector3.back; break;
                case WallSide.East: tangent = Vector3.forward; normal = Vector3.right; break;
                default: tangent = Vector3.forward; normal = Vector3.left; break;
            }
        }

        static float Half(RoomLayout room, WallSide side) =>
            side == WallSide.North || side == WallSide.South ? room.size.z * 0.5f : room.size.x * 0.5f;

        /// <summary>
        /// Room-local paper frame: <paramref name="center"/> on the wall's interior face, <paramref name="normal"/> out of
        /// the room, <paramref name="right"/> = the viewer's right seen from inside, <paramref name="up"/> = +Y.
        /// </summary>
        public void LocalFrame(RoomLayout room, out Vector3 center, out Vector3 normal, out Vector3 right, out Vector3 up)
        {
            WallSide side = Side;
            Axes(side, out Vector3 tangent, out normal);
            up = Vector3.up;
            right = Vector3.Cross(up, normal);
            center = tangent * offset + normal * Half(room, side) + up * (elevation + height * 0.5f);
        }

        /// <summary>Room-local box of the panel through the wall (for overlap with doors / windows / other panels).</summary>
        public Bounds WallCut(RoomLayout room)
        {
            WallSide side = Side;
            Axes(side, out Vector3 tangent, out Vector3 normal);
            Vector3 c = tangent * offset + normal * (Half(room, side) + room.wallThickness * 0.5f) + Vector3.up * (elevation + height * 0.5f);
            Vector3 size = Abs(tangent) * width + Vector3.up * height + Abs(normal) * room.wallThickness;
            return new Bounds(c, size);
        }

        /// <summary>World box lit by the panel (non-rotated room): the paper rectangle pushed out <see cref="depth"/> m from the paper.</summary>
        public Bounds LitVolumeWorld(RoomLayout room)
        {
            LocalFrame(room, out Vector3 c, out Vector3 n, out Vector3 r, out Vector3 u);
            Vector3 center = room.position + c + n * (depth * 0.5f);
            Vector3 size = Abs(r) * width + Abs(u) * height + Abs(n) * depth;
            return new Bounds(center, size);
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
    }
}
