using System.Collections.Generic;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Rooms
{
    public enum GreyboxPart
    {
        Floor,
        Ceiling,
        Wall,
        /// <summary>Frame of a Reconfigurable socket (Signal Red).</summary>
        DoorFrame,
        /// <summary>Frame of a Fixed socket (Navy).</summary>
        DoorFrameFixed,
        /// <summary>Navy frame around a window (v1.1 Q7).</summary>
        WindowFrame,
        /// <summary>Window pane: solid for the player, see-through for the eye (and for gaze discovery).</summary>
        Glass,
        /// <summary>
        /// Film in every opening, toggled at runtime from the RoomGraph (§2.3): sealed = solid grey; connected =
        /// Peach, no collision, crossing it is the traversal trigger.
        /// </summary>
        Membrane,
        /// <summary>Rotation safety band paint on the four faces around the axis (§1.5.2). Decor: no collider.</summary>
        SafetyBand,
        /// <summary>Navy lines on the band edges and along the axis. Decor: no collider.</summary>
        BandLine,
        /// <summary>Signal Red disc where the axis meets the wall (§1.3.3). Decor: no collider, cylinder mesh.</summary>
        AxisDisc,
        /// <summary>Ceiling lamp fixed to the shell; becomes a wall lamp after a turn. Decor: no collider.</summary>
        Lamp
    }

    /// <summary>
    /// A box in room-local space (origin = room pivot, centre of the floor's top surface). Axis-aligned except
    /// <see cref="GreyboxPart.AxisDisc"/>, whose <see cref="Size"/> is the local scale of a cylinder mesh.
    /// </summary>
    public readonly struct BoxSpec
    {
        public readonly string Name;
        public readonly GreyboxPart Part;
        public readonly Vector3 Center;
        public readonly Vector3 Size;
        public readonly Quaternion Rotation;

        public BoxSpec(string name, GreyboxPart part, Vector3 center, Vector3 size)
            : this(name, part, center, size, Quaternion.identity) { }

        public BoxSpec(string name, GreyboxPart part, Vector3 center, Vector3 size, Quaternion rotation)
        {
            Name = name;
            Part = part;
            Center = center;
            Size = size;
            Rotation = rotation;
        }

        public Bounds Bounds => new Bounds(Center, Size);

        /// <summary>Structure gets a BoxCollider under Collision; paint and fixtures without volume do not.</summary>
        public bool HasCollider => Part <= GreyboxPart.Membrane;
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

        /// <summary>Eye height used to size the painted safety band (GDD v1.1 §4.1).</summary>
        public const float DefaultBandEyeHeight = 1.65f;
        const float MembraneThickness = 0.05f;
        const float GlassThickness = 0.03f;
        const float PaintThickness = 0.006f;
        const float PaintLift = 0.002f;
        const float BandLineWidth = 0.06f;
        const float AxisDiscDiameter = 1.2f;
        const float AxisDiscThickness = 0.02f;
        const float LampSize = 1.2f;
        const float LampThickness = 0.06f;

        public static List<BoxSpec> SolveBoxes(RoomLayout room, float bandEyeHeight = DefaultBandEyeHeight)
        {
            room.Validate();
            var boxes = new List<BoxSpec>();

            AddSlab(room, WallSide.Floor, boxes);
            if (room.ceiling) AddSlab(room, WallSide.Ceiling, boxes);

            foreach (WallSide side in new[] { WallSide.North, WallSide.South, WallSide.East, WallSide.West })
                AddWall(room, side, boxes);

            foreach (var door in room.doors)
            {
                if (door.IsHatch) AddHatchFrame(room, door, boxes);
                AddMembrane(room, door, boxes);
            }

            if (room.IsRotatable) AddRotationMarkings(room, bandEyeHeight, boxes);
            return boxes;
        }

        /// <summary>
        /// Socket origin = centre of the opening's sill edge on the wall/slab centre plane; forward points out of the
        /// room, up runs from sill to lintel. So the opening centre is always origin + up·height/2.
        /// </summary>
        public static List<SocketSpec> SolveSockets(RoomLayout room)
        {
            var sockets = new List<SocketSpec>();
            foreach (var door in room.doors)
            {
                if (door.IsHatch)
                {
                    Vector3 normal = door.Side == WallSide.Ceiling ? Vector3.up : Vector3.down;
                    Vector3 up = door.LocalUp;
                    Vector3 position = HatchCenter(room, door) - up * (door.height * 0.5f);
                    sockets.Add(new SocketSpec(door.socketId, position, Quaternion.LookRotation(normal, up)));
                    continue;
                }
                GetWallFrame(room, door.Side, out Vector3 tangent, out Vector3 wallNormal, out float normalDistance, out _);
                Vector3 sill = tangent * door.offset + wallNormal * normalDistance;
                sockets.Add(new SocketSpec(door.socketId, sill, Quaternion.LookRotation(wallNormal, Vector3.up)));
            }
            return sockets;
        }

        /// <summary>Centre of a hatch opening on the slab's centre plane, room-local.</summary>
        static Vector3 HatchCenter(RoomLayout room, DoorLayout door)
        {
            float t = room.wallThickness;
            float y = door.Side == WallSide.Ceiling ? room.size.y + t * 0.5f : -t * 0.5f;
            return new Vector3(door.offset, y, door.offsetZ);
        }

        /// <summary>Hatch opening half-extents in x and z (excluding the frame).</summary>
        static Vector2 HatchHalfOpening(DoorLayout door)
        {
            Vector3 u = door.LocalUp;
            float alongX = Mathf.Abs(u.x) > 0.5f ? door.height : door.width;
            float alongZ = Mathf.Abs(u.z) > 0.5f ? door.height : door.width;
            return new Vector2(alongX, alongZ) * 0.5f;
        }

        /// <summary>
        /// The box a door cuts out of its wall or slab (opening plus frame), room-local. Used to keep paint off openings.
        /// </summary>
        static Bounds DoorCut(RoomLayout room, DoorLayout door)
        {
            float t = room.wallThickness;
            float f = door.frameThickness;
            if (door.IsHatch)
            {
                Vector2 half = HatchHalfOpening(door);
                return new Bounds(HatchCenter(room, door), new Vector3(2f * (half.x + f), t, 2f * (half.y + f)));
            }
            GetWallFrame(room, door.Side, out Vector3 tangent, out Vector3 normal, out float normalDistance, out _);
            float top = door.height + f;
            Vector3 center = tangent * door.offset + normal * normalDistance + Vector3.up * (top * 0.5f);
            return new Bounds(center, AxisSize(tangent, normal, door.width + 2f * f, top, t));
        }

        static void AddSlab(RoomLayout room, WallSide side, List<BoxSpec> boxes)
        {
            float t = room.wallThickness;
            Vector3 s = room.size;
            GreyboxPart part = side == WallSide.Floor ? GreyboxPart.Floor : GreyboxPart.Ceiling;
            float y = side == WallSide.Floor ? -t * 0.5f : s.y + t * 0.5f;
            float halfX = s.x * 0.5f + t, halfZ = s.z * 0.5f + t;

            DoorLayout hatch = null;
            foreach (var door in room.doors)
                if (door.Side == side) hatch = door;

            string name = side.ToString();
            if (hatch == null)
            {
                boxes.Add(new BoxSpec(name, part, new Vector3(0f, y, 0f), new Vector3(2f * halfX, t, 2f * halfZ)));
                return;
            }

            // Four pieces around one rectangular hole: south and north strips span the full width.
            Bounds cut = DoorCut(room, hatch);
            float x0 = cut.min.x, x1 = cut.max.x, z0 = cut.min.z, z1 = cut.max.z;
            void Piece(int index, float minX, float maxX, float minZ, float maxZ)
            {
                if (maxX - minX < MinSegment || maxZ - minZ < MinSegment) return;
                boxes.Add(new BoxSpec($"{name}_{index:00}", part,
                    new Vector3((minX + maxX) * 0.5f, y, (minZ + maxZ) * 0.5f),
                    new Vector3(maxX - minX, t, maxZ - minZ)));
            }
            Piece(0, -halfX, halfX, -halfZ, z0);
            Piece(1, -halfX, halfX, z1, halfZ);
            Piece(2, -halfX, x0, z0, z1);
            Piece(3, x1, halfX, z0, z1);
        }

        /// <summary>
        /// A ring frame on all four sides (any side can end up as the sill after a turn). Exactly as deep as the slab:
        /// flush inside so it never sticks up out of a floor, flush outside so a rotatable cube keeps its outer bounds.
        /// </summary>
        static void AddHatchFrame(RoomLayout room, DoorLayout door, List<BoxSpec> boxes)
        {
            float f = door.frameThickness;
            if (f <= 0f) return;
            float depth = room.wallThickness;
            Vector3 c = HatchCenter(room, door);
            float y = c.y;
            Vector2 half = HatchHalfOpening(door);
            string prefix = $"DoorFrame_{door.socketId}";

            boxes.Add(new BoxSpec($"{prefix}_South", FramePart(door),
                new Vector3(c.x, y, c.z - half.y - f * 0.5f), new Vector3(2f * (half.x + f), depth, f)));
            boxes.Add(new BoxSpec($"{prefix}_North", FramePart(door),
                new Vector3(c.x, y, c.z + half.y + f * 0.5f), new Vector3(2f * (half.x + f), depth, f)));
            boxes.Add(new BoxSpec($"{prefix}_West", FramePart(door),
                new Vector3(c.x - half.x - f * 0.5f, y, c.z), new Vector3(f, depth, 2f * half.y)));
            boxes.Add(new BoxSpec($"{prefix}_East", FramePart(door),
                new Vector3(c.x + half.x + f * 0.5f, y, c.z), new Vector3(f, depth, 2f * half.y)));
        }

        static GreyboxPart FramePart(DoorLayout door) =>
            door.IsReconfigurable ? GreyboxPart.DoorFrame : GreyboxPart.DoorFrameFixed;

        static void AddMembrane(RoomLayout room, DoorLayout door, List<BoxSpec> boxes)
        {
            string name = $"Membrane_{door.socketId}";
            if (door.IsHatch)
            {
                Vector2 half = HatchHalfOpening(door);
                boxes.Add(new BoxSpec(name, GreyboxPart.Membrane, HatchCenter(room, door),
                    new Vector3(2f * half.x, MembraneThickness, 2f * half.y)));
                return;
            }
            GetWallFrame(room, door.Side, out Vector3 tangent, out Vector3 normal, out float normalDistance, out _);
            Vector3 center = tangent * door.offset + normal * normalDistance + Vector3.up * (door.height * 0.5f);
            boxes.Add(new BoxSpec(name, GreyboxPart.Membrane, center,
                AxisSize(tangent, normal, door.width, door.height, MembraneThickness)));
        }

        /// <summary>
        /// §1.3.3 / §1.5.2 cues: the safety band (Ivory, Navy edge lines and axis line) on the four faces around the
        /// axis, so whichever face becomes the floor carries it; Signal Red discs where the axis meets the two other
        /// faces; and a ceiling lamp that turns into a wall lamp. Paint is clipped around door openings.
        /// </summary>
        static void AddRotationMarkings(RoomLayout room, float eyeHeight, List<BoxSpec> boxes)
        {
            float edge = room.size.x;
            float half = edge * 0.5f;
            Vector3 pivot = room.LocalPivot;
            Vector3 axis = RoomRotationMath.AxisVector(room.rotation.Axis);
            float bandHalf = Mathf.Max(0f,
                RoomRotationMath.BandHalfWidth(edge, room.rotation.safetyMargin, eyeHeight) - RoomRotationMath.BandPaintInset);

            foreach (Vector3 normal in new[] { Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
            {
                if (Mathf.Abs(Vector3.Dot(normal, axis)) > 0.5f) continue;
                Vector3 across = Vector3.Cross(normal, axis); // in the face, perpendicular to the axis
                string face = FaceName(normal);

                // Rectangles in face coordinates (a = along axis, d = across).
                var holes = new List<Rect>();
                foreach (var door in room.doors)
                {
                    if (Vector3.Dot(OutwardNormal(door), normal) < 0.5f) continue;
                    Bounds cut = DoorCut(room, door);
                    holes.Add(FaceRect(cut, pivot, axis, across));
                }

                float paintDepth = half - PaintLift - PaintThickness * 0.5f;
                AddPaint(boxes, $"Band_{face}", GreyboxPart.SafetyBand, new Rect(-half, -bandHalf, edge, 2f * bandHalf),
                    holes, pivot + normal * paintDepth, axis, across, normal, PaintThickness);
                float lineDepth = paintDepth - PaintThickness;
                foreach (float d in new[] { -bandHalf, 0f, bandHalf })
                {
                    string lineName = d < 0f ? "Neg" : d > 0f ? "Pos" : "Axis";
                    AddPaint(boxes, $"BandLine_{face}_{lineName}", GreyboxPart.BandLine,
                        new Rect(-half, d - BandLineWidth * 0.5f, edge, BandLineWidth),
                        holes, pivot + normal * lineDepth, axis, across, normal, PaintThickness);
                }
            }

            Quaternion discRotation = Quaternion.FromToRotation(Vector3.up, axis);
            foreach (float sign in new[] { 1f, -1f })
            {
                boxes.Add(new BoxSpec(sign > 0f ? "AxisDisc_Pos" : "AxisDisc_Neg", GreyboxPart.AxisDisc,
                    pivot + axis * (sign * (half - AxisDiscThickness * 0.5f)),
                    new Vector3(AxisDiscDiameter, AxisDiscThickness * 0.5f, AxisDiscDiameter), discRotation));
            }

            boxes.Add(new BoxSpec("Lamp", GreyboxPart.Lamp, new Vector3(0f, room.size.y - LampThickness * 0.5f, 0f),
                new Vector3(LampSize, LampThickness, LampSize)));
        }

        static Vector3 OutwardNormal(DoorLayout door)
        {
            switch (door.Side)
            {
                case WallSide.North: return Vector3.forward;
                case WallSide.South: return Vector3.back;
                case WallSide.East: return Vector3.right;
                case WallSide.West: return Vector3.left;
                case WallSide.Ceiling: return Vector3.up;
                default: return Vector3.down;
            }
        }

        static string FaceName(Vector3 normal)
        {
            if (normal == Vector3.up) return "Ceiling";
            if (normal == Vector3.down) return "Floor";
            if (normal == Vector3.right) return "East";
            if (normal == Vector3.left) return "West";
            if (normal == Vector3.forward) return "North";
            return "South";
        }

        static Rect FaceRect(Bounds box, Vector3 pivot, Vector3 a, Vector3 d)
        {
            Vector3 c = box.center - pivot;
            float halfA = Vector3.Dot(Abs(a), box.extents), halfD = Vector3.Dot(Abs(d), box.extents);
            float ca = Vector3.Dot(c, a), cd = Vector3.Dot(c, d);
            return Rect.MinMaxRect(ca - halfA, cd - halfD, ca + halfA, cd + halfD);
        }

        /// <summary>Adds <paramref name="rect"/> minus <paramref name="holes"/> as thin boxes on a face.</summary>
        static void AddPaint(List<BoxSpec> boxes, string name, GreyboxPart part, Rect rect, List<Rect> holes,
            Vector3 faceCenter, Vector3 a, Vector3 d, Vector3 normal, float thickness)
        {
            var pieces = new List<Rect> { rect };
            foreach (Rect hole in holes)
            {
                var next = new List<Rect>();
                foreach (Rect p in pieces) Subtract(p, hole, next);
                pieces = next;
            }
            for (int i = 0; i < pieces.Count; i++)
            {
                Rect p = pieces[i];
                if (p.width < MinSegment || p.height < MinSegment) continue;
                Vector3 center = faceCenter + a * p.center.x + d * p.center.y;
                Vector3 size = Abs(a) * p.width + Abs(d) * p.height + Abs(normal) * thickness;
                boxes.Add(new BoxSpec(pieces.Count == 1 ? name : $"{name}_{i:00}", part, center, size));
            }
        }

        static void Subtract(Rect r, Rect hole, List<Rect> result)
        {
            if (!r.Overlaps(hole))
            {
                result.Add(r);
                return;
            }
            float yMin = Mathf.Max(r.yMin, hole.yMin), yMax = Mathf.Min(r.yMax, hole.yMax);
            if (hole.yMin > r.yMin) result.Add(Rect.MinMaxRect(r.xMin, r.yMin, r.xMax, hole.yMin));
            if (hole.yMax < r.yMax) result.Add(Rect.MinMaxRect(r.xMin, hole.yMax, r.xMax, r.yMax));
            if (hole.xMin > r.xMin) result.Add(Rect.MinMaxRect(r.xMin, yMin, hole.xMin, yMax));
            if (hole.xMax < r.xMax) result.Add(Rect.MinMaxRect(hole.xMax, yMin, r.xMax, yMax));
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

            // Openings along the tangent, sorted, each with its bottom (door: floor, window: below the sill) and top.
            var openings = new List<(float min, float max, float bottom, float top, DoorLayout door, WindowLayout window)>();
            foreach (var door in room.doors)
            {
                if (door.Side != side) continue; // hatches never match a wall side
                float half = door.width * 0.5f + door.frameThickness;
                openings.Add((door.offset - half, door.offset + half, 0f, door.height + door.frameThickness, door, null));
            }
            foreach (var window in room.windows)
            {
                if (window.Side != side) continue;
                openings.Add((window.Min, window.Max, window.Bottom, window.Top, null, window));
            }
            openings.Sort((a, b) => a.min.CompareTo(b.min));

            string prefix = $"Wall_{side}";
            int segment = 0;
            float cursor = -length * 0.5f;
            foreach (var o in openings)
            {
                AddSegment(boxes, $"{prefix}_{segment++:00}", wallCenter, tangent, normal, cursor, o.min, 0f, h, t);
                AddSegment(boxes, $"{prefix}_{segment++:00}_Sill", wallCenter, tangent, normal, o.min, o.max, 0f, o.bottom, t);
                AddSegment(boxes, $"{prefix}_{segment++:00}_Lintel", wallCenter, tangent, normal, o.min, o.max, o.top, h, t);
                if (o.door != null) AddDoorFrame(boxes, o.door, wallCenter, tangent, normal, t);
                else AddWindow(boxes, o.window, side, wallCenter, tangent, normal, t);
                cursor = o.max;
            }
            AddSegment(boxes, $"{prefix}_{segment:00}", wallCenter, tangent, normal, cursor, length * 0.5f, 0f, h, t);
        }

        /// <summary>Navy frame (slightly deeper than the wall, like door frames) and a thin pane in the wall's centre plane.</summary>
        static void AddWindow(List<BoxSpec> boxes, WindowLayout window, WallSide side, Vector3 wallCenter, Vector3 tangent,
            Vector3 normal, float wallThickness)
        {
            float f = window.frameThickness;
            float depth = wallThickness + 0.1f;
            float w = window.width, hgt = window.height;
            float midUp = window.elevation + hgt * 0.5f;
            string prefix = $"Window_{side}_{window.offset:0.##}";
            Vector3 Center(float along, float up) => wallCenter + tangent * along + Vector3.up * up;

            if (f > 0f)
            {
                boxes.Add(new BoxSpec($"{prefix}_FrameL", GreyboxPart.WindowFrame,
                    Center(window.offset - w * 0.5f - f * 0.5f, midUp), AxisSize(tangent, normal, f, hgt + 2f * f, depth)));
                boxes.Add(new BoxSpec($"{prefix}_FrameR", GreyboxPart.WindowFrame,
                    Center(window.offset + w * 0.5f + f * 0.5f, midUp), AxisSize(tangent, normal, f, hgt + 2f * f, depth)));
                boxes.Add(new BoxSpec($"{prefix}_FrameBottom", GreyboxPart.WindowFrame,
                    Center(window.offset, window.elevation - f * 0.5f), AxisSize(tangent, normal, w, f, depth)));
                boxes.Add(new BoxSpec($"{prefix}_FrameTop", GreyboxPart.WindowFrame,
                    Center(window.offset, window.elevation + hgt + f * 0.5f), AxisSize(tangent, normal, w, f, depth)));
            }
            boxes.Add(new BoxSpec($"{prefix}_Glass", GreyboxPart.Glass, Center(window.offset, midUp),
                AxisSize(tangent, normal, w, hgt, GlassThickness)));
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

            boxes.Add(new BoxSpec($"{prefix}_JambL", FramePart(door),
                Center(door.offset - halfClear - f * 0.5f, jambHeight * 0.5f), AxisSize(tangent, normal, f, jambHeight, depth)));
            boxes.Add(new BoxSpec($"{prefix}_JambR", FramePart(door),
                Center(door.offset + halfClear + f * 0.5f, jambHeight * 0.5f), AxisSize(tangent, normal, f, jambHeight, depth)));
            boxes.Add(new BoxSpec($"{prefix}_Head", FramePart(door),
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
