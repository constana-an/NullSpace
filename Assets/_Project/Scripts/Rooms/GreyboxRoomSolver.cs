using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Rooms
{
    public enum GreyboxPart
    {
        Floor,
        Ceiling,
        Wall,
        DoorFrame
    }

    /// <summary>An axis-aligned box in room-local space (origin = room pivot, centre of the floor's top surface).</summary>
    public readonly struct BoxSpec
    {
        public readonly string Name;
        public readonly GreyboxPart Part;
        public readonly Vector3 Center;
        public readonly Vector3 Size;

        public BoxSpec(string name, GreyboxPart part, Vector3 center, Vector3 size)
        {
            Name = name;
            Part = part;
            Center = center;
            Size = size;
        }

        public Bounds Bounds => new Bounds(Center, Size);
    }

    /// <summary>A door socket pose in room-local space. Forward points out of the room through the door.</summary>
    public readonly struct SocketSpec
    {
        public readonly string SocketId;
        public readonly Vector3 Position;
        public readonly Quaternion Rotation;

        public SocketSpec(string socketId, Vector3 position, Quaternion rotation)
        {
            SocketId = socketId;
            Position = position;
            Rotation = rotation;
        }
    }

    /// <summary>
    /// Pure geometry: turns a <see cref="RoomLayout"/> into greybox boxes and socket poses.
    /// No GameObjects are touched here so the maths stays unit-testable.
    /// </summary>
    public static class GreyboxRoomSolver
    {
        const float MinSegment = 0.001f;

        public static List<BoxSpec> SolveBoxes(RoomLayout room)
        {
            room.Validate();
            var boxes = new List<BoxSpec>();
            float t = room.wallThickness;
            Vector3 s = room.size;

            boxes.Add(new BoxSpec("Floor", GreyboxPart.Floor,
                new Vector3(0f, -t * 0.5f, 0f),
                new Vector3(s.x + 2f * t, t, s.z + 2f * t)));
            if (room.ceiling)
            {
                boxes.Add(new BoxSpec("Ceiling", GreyboxPart.Ceiling,
                    new Vector3(0f, s.y + t * 0.5f, 0f),
                    new Vector3(s.x + 2f * t, t, s.z + 2f * t)));
            }

            foreach (WallSide side in new[] { WallSide.North, WallSide.South, WallSide.East, WallSide.West })
                AddWall(room, side, boxes);

            return boxes;
        }

        public static List<SocketSpec> SolveSockets(RoomLayout room)
        {
            var sockets = new List<SocketSpec>();
            foreach (var door in room.doors)
            {
                GetWallFrame(room, door.Side, out Vector3 tangent, out Vector3 normal, out float normalDistance, out _);
                Vector3 position = tangent * door.offset + normal * normalDistance;
                sockets.Add(new SocketSpec(door.socketId, position, Quaternion.LookRotation(normal, Vector3.up)));
            }
            return sockets;
        }

        // tangent: axis offsets are measured along; normal: outward; normalDistance: wall centre-line distance from pivot;
        // length: full wall length along tangent (North/South walls also cover the corners).
        static void GetWallFrame(RoomLayout room, WallSide side, out Vector3 tangent, out Vector3 normal,
            out float normalDistance, out float length)
        {
            float t = room.wallThickness;
            Vector3 s = room.size;
            switch (side)
            {
                case WallSide.North:
                    tangent = Vector3.right; normal = Vector3.forward;
                    normalDistance = s.z * 0.5f + t * 0.5f; length = s.x + 2f * t;
                    break;
                case WallSide.South:
                    tangent = Vector3.right; normal = Vector3.back;
                    normalDistance = s.z * 0.5f + t * 0.5f; length = s.x + 2f * t;
                    break;
                case WallSide.East:
                    tangent = Vector3.forward; normal = Vector3.right;
                    normalDistance = s.x * 0.5f + t * 0.5f; length = s.z;
                    break;
                default:
                    tangent = Vector3.forward; normal = Vector3.left;
                    normalDistance = s.x * 0.5f + t * 0.5f; length = s.z;
                    break;
            }
        }

        static void AddWall(RoomLayout room, WallSide side, List<BoxSpec> boxes)
        {
            GetWallFrame(room, side, out Vector3 tangent, out Vector3 normal, out float normalDistance, out float length);
            float t = room.wallThickness;
            float h = room.size.y;
            Vector3 wallCenter = normal * normalDistance;

            // Openings along the tangent, sorted, each with its top height.
            var openings = new List<(float min, float max, float top, DoorLayout door)>();
            foreach (var door in room.doors)
            {
                if (door.Side != side) continue;
                float half = door.width * 0.5f + door.frameThickness;
                openings.Add((door.offset - half, door.offset + half, door.height + door.frameThickness, door));
            }
            openings.Sort((a, b) => a.min.CompareTo(b.min));

            string prefix = $"Wall_{side}";
            int segment = 0;
            float cursor = -length * 0.5f;
            foreach (var o in openings)
            {
                AddSegment(boxes, $"{prefix}_{segment++:00}", wallCenter, tangent, normal, cursor, o.min, 0f, h, t);
                AddSegment(boxes, $"{prefix}_{segment++:00}_Lintel", wallCenter, tangent, normal, o.min, o.max, o.top, h, t);
                AddDoorFrame(boxes, o.door, wallCenter, tangent, normal, t);
                cursor = o.max;
            }
            AddSegment(boxes, $"{prefix}_{segment:00}", wallCenter, tangent, normal, cursor, length * 0.5f, 0f, h, t);
        }

        static void AddSegment(List<BoxSpec> boxes, string name, Vector3 wallCenter, Vector3 tangent, Vector3 normal,
            float from, float to, float bottom, float top, float thickness)
        {
            float len = to - from;
            float height = top - bottom;
            if (len < MinSegment || height < MinSegment) return;

            Vector3 center = wallCenter + tangent * ((from + to) * 0.5f) + Vector3.up * ((bottom + top) * 0.5f);
            boxes.Add(new BoxSpec(name, GreyboxPart.Wall, center, AxisSize(tangent, normal, len, height, thickness)));
        }

        static void AddDoorFrame(List<BoxSpec> boxes, DoorLayout door, Vector3 wallCenter, Vector3 tangent,
            Vector3 normal, float wallThickness)
        {
            float f = door.frameThickness;
            if (f <= 0f) return;

            // Frame is slightly deeper than the wall so it reads as a separate piece.
            float depth = wallThickness + 0.1f;
            float jambHeight = door.height + f;
            float halfClear = door.width * 0.5f;
            string prefix = $"DoorFrame_{door.socketId}";

            Vector3 Center(float along, float up) => wallCenter + tangent * along + Vector3.up * up;

            boxes.Add(new BoxSpec($"{prefix}_JambL", GreyboxPart.DoorFrame,
                Center(door.offset - halfClear - f * 0.5f, jambHeight * 0.5f), AxisSize(tangent, normal, f, jambHeight, depth)));
            boxes.Add(new BoxSpec($"{prefix}_JambR", GreyboxPart.DoorFrame,
                Center(door.offset + halfClear + f * 0.5f, jambHeight * 0.5f), AxisSize(tangent, normal, f, jambHeight, depth)));
            boxes.Add(new BoxSpec($"{prefix}_Head", GreyboxPart.DoorFrame,
                Center(door.offset, door.height + f * 0.5f), AxisSize(tangent, normal, door.width, f, depth)));
        }

        static Vector3 AxisSize(Vector3 tangent, Vector3 normal, float alongTangent, float height, float alongNormal)
        {
            Vector3 size = Abs(tangent) * alongTangent + Vector3.up * height + Abs(normal) * alongNormal;
            return size;
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
    }
}
