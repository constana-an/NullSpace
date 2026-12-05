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
        /// <summary>SYS-13: a fixture fixed to the shell (a Block box or one bar of a Tray frame). Structure: BoxCollider.</summary>
        Fixture,
        /// <summary>SYS-14: pressure plate surface inside a tray, flush with the wall. Decor: no collider.</summary>
        PlateSurface,
        /// <summary>Rotation safety band paint on the four faces around the axis (§1.5.2). Decor: no collider.</summary>
        SafetyBand,
        /// <summary>Navy lines on the band edges and along the axis. Decor: no collider.</summary>
        BandLine,
        /// <summary>Signal Red disc where the axis meets the wall (§1.3.3). Decor: no collider, cylinder mesh.</summary>
        AxisDisc,
        /// <summary>Ceiling lamp fixed to the shell; becomes a wall lamp after a turn. Decor: no collider.</summary>
        Lamp,
        /// <summary>
        /// S10B SYS-30: solid greybox block behind an exterior room's door, outside the volume (3.2 × 3.2 door face,
        /// 3 m deep along the outward normal). Structure: BoxCollider.
        /// </summary>
        Gatehouse,
        /// <summary>S10B: one glowing tile of an exterior path (<see cref="PathLayout"/>). Decor: no collider.</summary>
        PathTile,
        FoldPanel,
        FoldFrame,
        ApertureFrame,
        SensorSurface,
        CutPanel,
        /// <summary>
        /// Ch5 §2.3: wall infill of a concealed doorway (wall material, wall thick). Structure: BoxCollider. Shown while
        /// the socket is concealed, hidden with its collider once its anamorph figure becomes real (RoomGraphManager
        /// drives both from the socket state). Appended last: the numeric values of the other parts never shift.
        /// </summary>
        ConcealPanel,
        /// <summary>
        /// Chapter 6: the gatehouse of a departable exterior door (<see cref="RoomLayout.departableDoors"/>): same box as
        /// <see cref="Gatehouse"/>, render-only, so the door can be left. Appended last (numeric values never shift).
        /// </summary>
        GatehouseFacade,
        /// <summary>
        /// Impossible spaces #11: the board covering one side of a cut panel (<see cref="DoorLayout.cutCover"/>), named
        /// <c>CutPanel_&lt;socketId&gt;_Cover</c> so it is hidden / restored with the panel. Structure: BoxCollider
        /// (it stops aiming at the panel from this side). Appended last.
        /// </summary>
        CutCover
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
        /// <summary>
        /// Size of the BoxCollider (same centre and rotation). Equals <see cref="Size"/> unless the visual piece is
        /// deliberately larger than what the player collides with: door frames stand proud of the wall for the look,
        /// but collide flush with it, so sliding along a wall into a doorway never catches on the frame's edge
        /// (Issues #33). Renderers always use <see cref="Size"/>.
        /// </summary>
        public readonly Vector3 CollisionSize;

        public BoxSpec(string name, GreyboxPart part, Vector3 center, Vector3 size)
            : this(name, part, center, size, Quaternion.identity) { }

        public BoxSpec(string name, GreyboxPart part, Vector3 center, Vector3 size, Quaternion rotation)
            : this(name, part, center, size, rotation, size) { }

        public BoxSpec(string name, GreyboxPart part, Vector3 center, Vector3 size, Quaternion rotation,
            Vector3 collisionSize)
        {
            Name = name;
            Part = part;
            Center = center;
            Size = size;
            Rotation = rotation;
            CollisionSize = collisionSize;
        }

        public Bounds Bounds => new Bounds(Center, Size);

        /// <summary>Structure gets a BoxCollider under Collision; paint, lamps and plate surfaces do not.</summary>
        public bool HasCollider => Part <= GreyboxPart.Membrane || Part == GreyboxPart.Fixture
                                   || Part == GreyboxPart.Gatehouse || Part == GreyboxPart.CutPanel
                                   || Part == GreyboxPart.ConcealPanel || Part == GreyboxPart.CutCover;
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

            if (room.IsExterior)
            {
                SolveExterior(room, boxes);
                foreach (ApertureLayout aperture in room.apertures) AddAperture(room, aperture, boxes);
                AddStandingDoors(room, boxes);
                return boxes;
            }

            AddSlab(room, WallSide.Floor, boxes);
            if (room.ceiling) AddSlab(room, WallSide.Ceiling, boxes);

            foreach (WallSide side in new[] { WallSide.North, WallSide.South, WallSide.East, WallSide.West })
                AddWall(room, side, boxes);

            foreach (var door in room.doors)
            {
                if (door.IsHatch) AddHatchFrame(room, door, boxes);
                if (door.IsOpenDoorway) AddOpenDoorwayFrame(room, door, boxes);
                else if (door.IsCut) AddCutParts(room, door, boxes);
                else AddMembrane(room, door, boxes);
                if (door.IsFold) AddFoldParts(room, door, boxes);
                if (door.concealed) AddConcealPanel(room, door, boxes); // Ch5 §2.3 (never in levels without figures)
            }

            foreach (var fixture in room.fixtures)
                AddFixture(room, fixture, boxes);

            if (room.IsRotatable) AddRotationMarkings(room, bandEyeHeight, boxes);
            foreach (ApertureLayout aperture in room.apertures) AddAperture(room, aperture, boxes);
            AddStandingDoors(room, boxes);
            return boxes;
        }

        /// <summary>
        /// Ch6 §3.4: per standing door, the frame split into a front and a back half along the panel's depth (each half
        /// named after its face's socket, coloured by that face's kind: <c>DoorFrame_&lt;socket&gt;_JambL / JambR / Head</c>,
        /// 0.1 m deep each, together the 0.2 m panel; solid) and the two back-to-back membranes
        /// (<c>Membrane_&lt;socket&gt;</c>, 0.02 m thick, offset 0.01 m to their own side). No sill bar.
        /// </summary>
        static void AddStandingDoors(RoomLayout room, List<BoxSpec> boxes)
        {
            if (room.standingDoors == null) return;
            foreach (StandingDoorLayout sd in room.standingDoors)
            {
                Vector3 f = sd.FacingVector, t = sd.Tangent, n = Abs(f), up = Vector3.up;
                float w = StandingDoorLayout.Opening, h = StandingDoorLayout.Opening, ft = StandingDoorLayout.FrameThickness;
                float halfDepth = StandingDoorLayout.PanelThickness * 0.5f;
                foreach (bool back in new[] { false, true })
                {
                    DoorLayout face = sd.FaceDoor(back);
                    Vector3 side = back ? -f : f; // the side this face is seen from
                    Vector3 c = sd.center + side * (halfDepth * 0.5f);
                    string prefix = $"DoorFrame_{face.socketId}";
                    GreyboxPart part = FramePart(face);
                    boxes.Add(new BoxSpec($"{prefix}_JambL", part, c - t * (w * 0.5f + ft * 0.5f) + up * ((h + ft) * 0.5f),
                        t * ft + up * (h + ft) + n * halfDepth));
                    boxes.Add(new BoxSpec($"{prefix}_JambR", part, c + t * (w * 0.5f + ft * 0.5f) + up * ((h + ft) * 0.5f),
                        t * ft + up * (h + ft) + n * halfDepth));
                    boxes.Add(new BoxSpec($"{prefix}_Head", part, c + up * (h + ft * 0.5f), t * w + up * ft + n * halfDepth));
                }
                foreach (bool back in new[] { false, true })
                {
                    DoorLayout face = sd.FaceDoor(back);
                    Vector3 side = back ? -f : f;
                    boxes.Add(new BoxSpec(MembranePrefixName + face.socketId, GreyboxPart.Membrane,
                        sd.center + up * (h * 0.5f) + side * (StandingMembraneThickness * 0.5f),
                        t * w + up * h + n * StandingMembraneThickness));
                }
            }
        }

        /// <summary>Ch6 §3.3: each standing-door membrane is 2 cm thick, on its own side of the centre plane.</summary>
        public const float StandingMembraneThickness = 0.02f;
        const string MembranePrefixName = "Membrane_";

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
                if (door.IsUprightFloorDoor)
                {
                    Vector3 sill = tangent * door.offset + wallNormal * normalDistance;
                    sockets.Add(new SocketSpec(door.socketId, sill, Quaternion.LookRotation(wallNormal, Vector3.up)));
                    continue;
                }
                // SYS-24: elevated / rotated wall doors. The opening centre C sits at elevation + half the opening
                // box's vertical extent; the socket origin is the sill edge midpoint (C − up·height/2), up = LocalUp.
                float verticalExtent = Mathf.Abs(door.LocalUp.y) > 0.5f ? door.height : door.width;
                Vector3 center = tangent * door.offset + wallNormal * normalDistance
                                 + Vector3.up * (door.elevation + verticalExtent * 0.5f);
                sockets.Add(new SocketSpec(door.socketId, center - door.LocalUp * (door.height * 0.5f),
                    Quaternion.LookRotation(wallNormal, door.LocalUp)));
            }
            if (room.standingDoors != null) // Ch6 §3.3: front then back, forward into the face
                foreach (StandingDoorLayout sd in room.standingDoors)
                    foreach (bool back in new[] { false, true })
                    {
                        (Vector3 position, Quaternion rotation) = sd.SocketPose(back);
                        sockets.Add(new SocketSpec(sd.FaceDoor(back).socketId, position, rotation));
                    }
            return sockets;
        }

        /// <summary>Gatehouse face (both in-wall axes) and depth along the door's outward normal (S10B SYS-30).</summary>
        public const float GatehouseFace = 3.2f, GatehouseDepth = 3f;
        const float PathTileThickness = 0.02f;
        const float PathTileLift = 0.002f;

        /// <summary>
        /// SYS-30 exterior cell: the slab on the gravity face only, then per door the usual frame and membrane plus a
        /// solid gatehouse outside the volume; fixtures as usual; glowing path tiles on the slab.
        /// Doors use the ordinary wall plane (face + t/2, as if a wall of thickness t stood on the face); the gatehouse
        /// starts where that wall's outer surface would be (face + t), so the film shows in front of it and the frame
        /// (t + 0.1 deep) is embedded 5 cm in it. Consequence: the capsule (r 0.35) cannot get its centre across the
        /// film plane, so an exterior door is arrival-only (06 never departs from O_01).
        /// </summary>
        static void SolveExterior(RoomLayout room, List<BoxSpec> boxes)
        {
            float t = room.wallThickness;
            Vector3 g = room.GravityAxisDirection;
            Vector3 ag = Abs(g);
            float extent = 0.5f * Vector3.Dot(room.size, ag);
            Vector3 slabSize = Vector3.Scale(Vector3.one - ag, room.size + Vector3.one * (2f * t)) + ag * t;
            boxes.Add(new BoxSpec("Floor", GreyboxPart.Floor, room.LocalPivot + g * (extent + t * 0.5f), slabSize));

            foreach (DoorLayout door in room.doors)
            {
                GetWallFrame(room, door.Side, out Vector3 tangent, out Vector3 normal, out float normalDistance, out _);
                AddDoorFrame(boxes, door, normal * normalDistance, tangent, normal, t);
                if (door.IsOpenDoorway) AddOpenDoorwayFrame(room, door, boxes);
                else if (door.IsCut) AddCutParts(room, door, boxes);
                else AddMembrane(room, door, boxes);
                if (door.IsFold) AddFoldParts(room, door, boxes);

                if (door.IsCut) continue; // physical openings have no exterior arrival gatehouse
                Vector3 opening = OpeningCenter(room, door);
                float face = 0.5f * Vector3.Dot(room.size, Abs(normal));
                Vector3 inPlane = opening - normal * Vector3.Dot(opening, normal);
                boxes.Add(new BoxSpec($"Gatehouse_{door.socketId}",
                    room.departableDoors ? GreyboxPart.GatehouseFacade : GreyboxPart.Gatehouse,
                    inPlane + normal * (face + t + GatehouseDepth * 0.5f),
                    Abs(tangent) * GatehouseFace + Vector3.up * GatehouseFace + Abs(normal) * GatehouseDepth));
            }

            foreach (var fixture in room.fixtures)
                AddFixture(room, fixture, boxes);

            foreach (PathLayout path in room.paths)
            {
                Vector3 d = path.to - path.from;
                float length = d.magnitude;
                Vector3 dir = d / length;
                int count = Mathf.Max(1, Mathf.FloorToInt((length + path.gap) / (path.width + path.gap) + 1e-4f));
                Vector3 across = Abs(Vector3.Cross(dir, g));
                Vector3 size = Abs(dir) * path.width + across * path.width + ag * PathTileThickness;
                Vector3 lift = -g * (PathTileLift + PathTileThickness * 0.5f);
                for (int i = 0; i < count; i++)
                    boxes.Add(new BoxSpec($"{path.id}_{i:00}", GreyboxPart.PathTile,
                        path.from + dir * (path.width * 0.5f + i * (path.width + path.gap)) + lift, size));
            }
        }

        /// <summary>Room-local centre of a wall door's opening on the wall's centre plane.</summary>
        public static Vector3 OpeningCenter(RoomLayout room, DoorLayout door)
        {
            if (door.IsHatch) return HatchCenter(room, door);
            GetWallFrame(room, door.Side, out Vector3 tangent, out Vector3 normal, out float normalDistance, out _);
            float verticalExtent = Mathf.Abs(door.LocalUp.y) > 0.5f ? door.height : door.width;
            return tangent * door.offset + normal * normalDistance + Vector3.up * (door.elevation + verticalExtent * 0.5f);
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
        /// The box a door cuts out of its wall or slab (opening plus frame), room-local. Used to keep paint off
        /// openings and to keep fixtures clear of doors.
        /// </summary>
        public static Bounds DoorCut(RoomLayout room, DoorLayout door)
        {
            float t = room.wallThickness;
            float f = door.IsFold || door.IsCut ? 0f : door.frameThickness;
            if (door.IsHatch)
            {
                Vector2 half = HatchHalfOpening(door);
                return new Bounds(HatchCenter(room, door), new Vector3(2f * (half.x + f), t, 2f * (half.y + f)));
            }
            GetWallFrame(room, door.Side, out Vector3 tangent, out Vector3 normal, out float normalDistance, out _);
            if (door.IsUprightFloorDoor)
            {
                float top = door.height + f;
                Vector3 center = tangent * door.offset + normal * normalDistance + Vector3.up * (top * 0.5f);
                return new Bounds(center, AxisSize(tangent, normal, door.width + 2f * f, top, t));
            }
            if (door.IsFold || door.IsCut)
            {
                Vector3 up = door.LocalUp;
                Vector3 across = Vector3.Cross(up, normal);
                return new Bounds(OpeningCenter(room, door), Abs(up) * door.height + Abs(across) * door.width + Abs(normal) * t);
            }
            var (minAlong, maxAlong, minVert, maxVert) = door.WallOpeningBox(room);
            Vector3 generalCenter = tangent * door.offset + normal * normalDistance
                                    + Vector3.up * ((minVert + maxVert) * 0.5f);
            return new Bounds(generalCenter, AxisSize(tangent, normal, maxAlong - minAlong, maxVert - minVert, t));
        }

        /// <summary>Depth of the pre-door trigger zone in front of an opening; fixtures must not overlap it.</summary>
        public const float DoorTriggerZoneDepth = 0.8f;

        /// <summary>
        /// <see cref="DoorCut"/> extended by <see cref="DoorTriggerZoneDepth"/> towards the room interior — the
        /// space a player stands in just before stepping through the door.
        /// </summary>
        public static Bounds DoorTriggerZone(RoomLayout room, DoorLayout door)
        {
            Bounds cut = DoorCut(room, door);
            Vector3 inward = -OutwardNormal(door);
            Vector3 min = cut.min, max = cut.max;
            if (inward.x > 0f) max.x += DoorTriggerZoneDepth; else if (inward.x < 0f) min.x -= DoorTriggerZoneDepth;
            if (inward.y > 0f) max.y += DoorTriggerZoneDepth; else if (inward.y < 0f) min.y -= DoorTriggerZoneDepth;
            if (inward.z > 0f) max.z += DoorTriggerZoneDepth; else if (inward.z < 0f) min.z -= DoorTriggerZoneDepth;
            return new Bounds((min + max) * 0.5f, max - min);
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
            if (door.IsFold || door.IsCut || f <= 0f) return;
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

        const float PlateSurfaceThickness = 0.02f;

        /// <summary>
        /// A tray's frame bars and plate anchor in room-local space. The frame hugs the wall's inner surface and
        /// reaches <see cref="FixtureLayout.depth"/> into the room; Top/Bottom bars span the full frame width
        /// (inner + 2·rim), Left/Right bars the inner height, at the −/+ tangent sides.
        /// </summary>
        public readonly struct TrayGeometry
        {
            public readonly WallSide Face;
            public readonly Vector3 Tangent;        // along-wall axis (+X on North/South, +Z on East/West; +X on Ceiling/Floor)
            public readonly Vector3 Vertical;       // in-face axis of the Top bar (+Y on walls, +Z on Ceiling/Floor)
            public readonly Vector3 InwardNormal;   // wall inner normal, into the room
            public readonly Vector3 InnerCenter;    // inner-frame centre, on the wall's inner surface plane
            public readonly Vector3 TopCenter, BottomCenter, LeftCenter, RightCenter;
            public readonly Vector3 HorizontalBarSize; // Top/Bottom: (inner + 2·rim) × rim × depth
            public readonly Vector3 VerticalBarSize;   // Left/Right: rim × inner × depth
            public readonly Vector3 PlateCenter;    // flush with the wall's inner surface, facing the room
            public readonly Vector3 PlateSize;      // inner × inner, thin along the normal
            public readonly Bounds TrayBounds;      // whole fixture AABB (frame reaching in from the wall)

            public TrayGeometry(WallSide face, Vector3 tangent, Vector3 inwardNormal, Vector3 innerCenter,
                float inner, float rim, float depth)
                : this(face, tangent, Vector3.up, inwardNormal, innerCenter, inner, rim, depth) { }

            public TrayGeometry(WallSide face, Vector3 tangent, Vector3 vertical, Vector3 inwardNormal, Vector3 innerCenter,
                float inner, float rim, float depth)
            {
                Face = face;
                Tangent = tangent;
                Vertical = vertical;
                InwardNormal = inwardNormal;
                InnerCenter = innerCenter;
                float halfOffset = inner * 0.5f + rim * 0.5f;
                Vector3 barBase = innerCenter + inwardNormal * (depth * 0.5f);
                TopCenter = barBase + vertical * halfOffset;
                BottomCenter = barBase - vertical * halfOffset;
                LeftCenter = barBase - tangent * halfOffset;
                RightCenter = barBase + tangent * halfOffset;
                float frameWidth = inner + 2f * rim;
                Vector3 v = Abs(vertical);
                HorizontalBarSize = Abs(tangent) * frameWidth + v * rim + Abs(inwardNormal) * depth;
                VerticalBarSize = Abs(tangent) * rim + v * inner + Abs(inwardNormal) * depth;
                PlateCenter = innerCenter - inwardNormal * (PlateSurfaceThickness * 0.5f);
                PlateSize = Abs(tangent) * inner + v * inner + Abs(inwardNormal) * PlateSurfaceThickness;
                TrayBounds = new Bounds(innerCenter + inwardNormal * (depth * 0.5f),
                    Abs(tangent) * frameWidth + v * frameWidth + Abs(inwardNormal) * depth);
            }
        }

        /// <summary>Room-local geometry of a tray fixture (frame bars + plate anchor).</summary>
        public static TrayGeometry GetTrayGeometry(RoomLayout room, FixtureLayout tray)
        {
            Vector3 s = room.size;
            switch (tray.FaceSide)
            {
                case WallSide.North:
                    return new TrayGeometry(WallSide.North, Vector3.right, Vector3.back,
                        new Vector3(tray.center.x, tray.center.y, s.z * 0.5f), tray.inner, tray.rim, tray.depth);
                case WallSide.South:
                    return new TrayGeometry(WallSide.South, Vector3.right, Vector3.forward,
                        new Vector3(tray.center.x, tray.center.y, -s.z * 0.5f), tray.inner, tray.rim, tray.depth);
                case WallSide.Ceiling:
                    return new TrayGeometry(WallSide.Ceiling, Vector3.right, Vector3.forward, Vector3.down,
                        new Vector3(tray.center.x, s.y, tray.center.z), tray.inner, tray.rim, tray.depth);
                case WallSide.Floor:
                    return new TrayGeometry(WallSide.Floor, Vector3.right, Vector3.forward, Vector3.up,
                        new Vector3(tray.center.x, 0f, tray.center.z), tray.inner, tray.rim, tray.depth);
                case WallSide.East:
                    return new TrayGeometry(WallSide.East, Vector3.forward, Vector3.left,
                        new Vector3(s.x * 0.5f, tray.center.y, tray.center.x), tray.inner, tray.rim, tray.depth);
                default:
                    return new TrayGeometry(WallSide.West, Vector3.forward, Vector3.right,
                        new Vector3(-s.x * 0.5f, tray.center.y, tray.center.x), tray.inner, tray.rim, tray.depth);
            }
        }

        /// <summary>SYS-13: a Block box, a Tray's four bars and (SYS-14) the tray's plate surface.</summary>
        static void AddFixture(RoomLayout room, FixtureLayout fixture, List<BoxSpec> boxes)
        {
            if (fixture.IsSensor)
            {
                Vector3 n = -FaceGeometry.Normal(fixture.FaceSide);
                boxes.Add(new BoxSpec($"Sensor_{fixture.id}", GreyboxPart.SensorSurface,
                    fixture.center + n * 0.003f,
                    (Vector3.one - Abs(n)) * FixtureLayout.SensorDiameter + Abs(n) * 0.006f));
                return;
            }
            if (fixture.IsBlock)
            {
                boxes.Add(new BoxSpec($"Fixture_{fixture.id}", GreyboxPart.Fixture, fixture.center, fixture.size));
                return;
            }
            var g = GetTrayGeometry(room, fixture);
            boxes.Add(new BoxSpec($"Fixture_{fixture.id}_Top", GreyboxPart.Fixture, g.TopCenter, g.HorizontalBarSize));
            boxes.Add(new BoxSpec($"Fixture_{fixture.id}_Bottom", GreyboxPart.Fixture, g.BottomCenter, g.HorizontalBarSize));
            boxes.Add(new BoxSpec($"Fixture_{fixture.id}_Left", GreyboxPart.Fixture, g.LeftCenter, g.VerticalBarSize));
            boxes.Add(new BoxSpec($"Fixture_{fixture.id}_Right", GreyboxPart.Fixture, g.RightCenter, g.VerticalBarSize));
            if (fixture.HasPlate)
                boxes.Add(new BoxSpec($"{fixture.plate.id}_Surface", GreyboxPart.PlateSurface, g.PlateCenter, g.PlateSize));
        }

        public static Vector3 ApertureCenter(RoomLayout room, ApertureLayout aperture)
        {
            Vector3 n = FaceGeometry.Normal(aperture.Side);
            Vector3 tangent = aperture.Side == WallSide.East || aperture.Side == WallSide.West ? Vector3.forward : Vector3.right;
            Vector3 vertical = Mathf.Abs(n.y) > 0.5f ? Vector3.forward : Vector3.up;
            return FaceGeometry.InnerCenter(room, aperture.Side) + n * (room.wallThickness * 0.5f)
                + tangent * aperture.offset + vertical * (Mathf.Abs(n.y) > 0.5f ? aperture.offsetZ : aperture.elevation - room.size.y * 0.5f);
        }

        // Subtract only on aperture-bearing faces. The legacy solver's order and float operations are untouched.
        static void AddAperture(RoomLayout room, ApertureLayout aperture, List<BoxSpec> boxes)
        {
            Vector3 n = FaceGeometry.Normal(aperture.Side), an = Abs(n);
            Vector3 a = Mathf.Abs(n.x) > 0.5f ? Vector3.forward : Vector3.right;
            Vector3 b = Mathf.Abs(n.y) > 0.5f ? Vector3.forward : Vector3.up;
            Vector3 c = ApertureCenter(room, aperture);
            var hole = new Bounds(c, (Vector3.one - an) * aperture.size + an * (room.wallThickness + 0.2f));
            var cut = new List<BoxSpec>();
            foreach (BoxSpec box in boxes)
            {
                bool facePart = box.Part == GreyboxPart.Floor || box.Part == GreyboxPart.Ceiling || box.Part == GreyboxPart.Wall
                    || box.Part == GreyboxPart.SafetyBand || box.Part == GreyboxPart.BandLine || box.Part == GreyboxPart.Lamp;
                if (!facePart || !box.Bounds.Intersects(hole)) { cut.Add(box); continue; }
                float a0 = Vector3.Dot(box.Bounds.min, a), a1 = Vector3.Dot(box.Bounds.max, a);
                float b0 = Vector3.Dot(box.Bounds.min, b), b1 = Vector3.Dot(box.Bounds.max, b);
                float x0 = Mathf.Max(a0, Vector3.Dot(hole.min, a)), x1 = Mathf.Min(a1, Vector3.Dot(hole.max, a));
                float y0 = Mathf.Max(b0, Vector3.Dot(hole.min, b)), y1 = Mathf.Min(b1, Vector3.Dot(hole.max, b));
                if (x1 - x0 < MinSegment || y1 - y0 < MinSegment) { cut.Add(box); continue; }
                void Piece(int i, float l, float r, float low, float high)
                {
                    if (r - l < MinSegment || high - low < MinSegment) return;
                    Vector3 center = an * Vector3.Dot(box.Center, an) + a * ((l + r) * 0.5f) + b * ((low + high) * 0.5f);
                    Vector3 size = an * Vector3.Dot(box.Size, an) + a * (r - l) + b * (high - low);
                    cut.Add(new BoxSpec($"Aperture_{aperture.id}_{box.Name}_{i}", box.Part, center, size));
                }
                Piece(0, a0, x0, b0, b1); Piece(1, x1, a1, b0, b1);
                Piece(2, x0, x1, b0, y0); Piece(3, x0, x1, y1, b1);
            }
            boxes.Clear(); boxes.AddRange(cut);
            const float rim = 0.04f;
            foreach (int sign in new[] { -1, 1 })
            {
                boxes.Add(new BoxSpec($"ApertureFrame_{aperture.id}_{(sign < 0 ? "Left" : "Right")}", GreyboxPart.ApertureFrame,
                    c + a * (sign * (aperture.size + rim) * 0.5f), a * rim + b * (aperture.size + 2f * rim) + an * room.wallThickness));
                boxes.Add(new BoxSpec($"ApertureFrame_{aperture.id}_{(sign < 0 ? "Bottom" : "Top")}", GreyboxPart.ApertureFrame,
                    c + b * (sign * (aperture.size + rim) * 0.5f), a * aperture.size + b * rim + an * room.wallThickness));
            }
        }

        /// <summary>
        /// Ch4 X1 always-open doorway: no panel, dashes or torn edges, just a Navy trim (BandLine paint, no collider)
        /// lining the opening on the wall's full depth, like a door frame. The hole is the Cut opening itself
        /// (<see cref="DoorCut"/> has no frame margin for Cut sockets), so collision is the same as a cut-open pair.
        /// </summary>
        static void AddOpenDoorwayFrame(RoomLayout room, DoorLayout door, List<BoxSpec> boxes)
        {
            Vector3 normal = OutwardNormal(door), up = door.LocalUp;
            Vector3 right = Vector3.Cross(up, normal), c = OpeningCenter(room, door);
            Vector3 n = Abs(normal), u = Abs(up), r = Abs(right);
            float t = room.wallThickness;
            const float bar = 0.06f;
            foreach (int sign in new[] { -1, 1 })
            {
                boxes.Add(new BoxSpec($"OpenFrame_{door.socketId}_{(sign < 0 ? "Left" : "Right")}", GreyboxPart.BandLine,
                    c + right * (sign * (door.width - bar) * 0.5f), r * bar + u * door.height + n * t));
                boxes.Add(new BoxSpec($"OpenFrame_{door.socketId}_{(sign < 0 ? "Bottom" : "Top")}", GreyboxPart.BandLine,
                    c + up * (sign * (door.height - bar) * 0.5f), r * (door.width - 2f * bar) + u * bar + n * t));
            }
        }

        /// <summary>Name prefix of a concealed doorway's wall infill (<see cref="GreyboxPart.ConcealPanel"/>).</summary>
        public const string ConcealPanelPrefix = "ConcealPanel_";

        /// <summary>
        /// Ch5 §2.3: a concealed doorway reads as wall: one wall-thick box filling the opening (wall or slab), with a
        /// collider, so there is no recess or gap to walk into. The membrane, frame and nameplate are still built (they
        /// appear when the socket is revealed); RoomGraphManager toggles all of them from the socket state.
        /// </summary>
        static void AddConcealPanel(RoomLayout room, DoorLayout door, List<BoxSpec> boxes)
        {
            // Fills the whole hole in the wall: the opening plus the frame around it (the frame is hidden while the
            // door is concealed). Wall doors have jambs and a head (no sill bar); hatches a ring on all four sides.
            Vector3 normal = OutwardNormal(door), up = door.LocalUp;
            Vector3 right = Vector3.Cross(up, normal);
            float f = door.IsFold || door.IsCut ? 0f : Mathf.Max(0f, door.frameThickness);
            float alongUp = door.height + (door.IsHatch ? 2f * f : f);
            Vector3 center = OpeningCenter(room, door) + (door.IsHatch ? Vector3.zero : up * (f * 0.5f));
            boxes.Add(new BoxSpec(ConcealPanelPrefix + door.socketId, GreyboxPart.ConcealPanel, center,
                Abs(right) * (door.width + 2f * f) + Abs(up) * alongUp + Abs(normal) * room.wallThickness));
        }

        /// <summary>The cover board of a cut panel (<see cref="DoorLayout.cutCover"/>): renderer and collider name.</summary>
        public static string CutCoverName(string socketId) => $"CutPanel_{socketId}_Cover";

        static void AddCutParts(RoomLayout room, DoorLayout door, List<BoxSpec> boxes)
        {
            Vector3 normal = OutwardNormal(door), up = door.LocalUp;
            Vector3 right = Vector3.Cross(up, normal), c = OpeningCenter(room, door);
            Vector3 n = Abs(normal), u = Abs(up), r = Abs(right);
            float t = room.wallThickness;
            string name = $"CutPanel_{door.socketId}";
            boxes.Add(new BoxSpec(name, GreyboxPart.CutPanel, c, r * door.width + u * door.height + n * t));
            if (door.cutCover)
            {
                // A board standing just inside the room in front of the panel: wider than the opening, from the sill
                // up, so the dashes (on both faces of the panel) are hidden and the aim ray hits the board first.
                // Its near face must be more than a wall's thickness + 0.05 m before the socket plane: SocketAim only
                // looks for occluders that far out (CONNECT's margin), so a thin board flush with the wall would not hide it.
                const float gap = 0.06f, margin = 0.15f;
                float thick = Mathf.Max(0.08f, t * 0.5f + 0.06f);
                float tall = door.height + margin;
                Vector3 centre = c - normal * (t * 0.5f + gap + thick * 0.5f) + up * ((tall - door.height) * 0.5f);
                boxes.Add(new BoxSpec(CutCoverName(door.socketId), GreyboxPart.CutCover, centre,
                    r * (door.width + 2f * margin) + u * tall + n * thick));
            }
            for (int face = -1; face <= 1; face += 2)
            {
                Vector3 surface = c + normal * (face * (t * 0.5f + 0.003f));
                for (int sign = -1; sign <= 1; sign += 2)
                    for (int i = 0; i < 8; i++)
                    {
                        float along = (i - 3.5f) * 0.25f;
                        boxes.Add(new BoxSpec($"{name}_DashH_{face}_{sign}_{i}", GreyboxPart.BandLine,
                            surface + up * (sign * (door.height * 0.5f - 0.035f)) + right * along,
                            r * 0.15f + u * 0.025f + n * 0.006f));
                        boxes.Add(new BoxSpec($"{name}_DashV_{face}_{sign}_{i}", GreyboxPart.BandLine,
                            surface + right * (sign * (door.width * 0.5f - 0.035f)) + up * along,
                            r * 0.025f + u * 0.15f + n * 0.006f));
                    }
                // A small pair of crossed blades and two square handle loops, built from Navy paint.
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    for (int step = 0; step < 6; step++)
                        boxes.Add(new BoxSpec($"{name}_ScissorsBlade_{face}_{sign}_{step}", GreyboxPart.BandLine,
                            surface + up * (step * 0.035f - 0.04f) + right * (sign * step * 0.018f),
                            r * 0.028f + u * 0.05f + n * 0.006f));
                    Vector3 handle = surface - up * 0.15f + right * (sign * 0.08f);
                    for (int edge = -1; edge <= 1; edge += 2)
                    {
                        boxes.Add(new BoxSpec($"{name}_ScissorsH_{face}_{sign}_{edge}", GreyboxPart.BandLine,
                            handle + up * (edge * 0.045f), r * 0.09f + u * 0.018f + n * 0.006f));
                        boxes.Add(new BoxSpec($"{name}_ScissorsV_{face}_{sign}_{edge}", GreyboxPart.BandLine,
                            handle + right * (edge * 0.045f), r * 0.018f + u * 0.09f + n * 0.006f));
                    }
                }
                for (int sign = -1; sign <= 1; sign += 2)
                    for (int i = 0; i < 8; i++)
                    {
                        float along = (i - 3.5f) * 0.27f;
                        float rag = i % 2 == 0 ? 0.015f : 0.035f;
                        boxes.Add(new BoxSpec($"CutEdge_{door.socketId}_H_{face}_{sign}_{i}", GreyboxPart.SensorSurface,
                            surface + up * (sign * (door.height * 0.5f + rag)) + right * along,
                            r * 0.18f + u * 0.03f + n * 0.012f));
                        boxes.Add(new BoxSpec($"CutEdge_{door.socketId}_V_{face}_{sign}_{i}", GreyboxPart.SensorSurface,
                            surface + right * (sign * (door.width * 0.5f + rag)) + up * along,
                            r * 0.03f + u * 0.18f + n * 0.012f));
                    }
            }
        }

        static void AddFoldParts(RoomLayout room, DoorLayout door, List<BoxSpec> boxes)
        {
            Vector3 normal = OutwardNormal(door), up = door.LocalUp;
            Vector3 right = Vector3.Cross(up, normal);
            Vector3 c = OpeningCenter(room, door);
            Vector3 n = Abs(normal), u = Abs(up), r = Abs(right);
            float t = room.wallThickness;
            boxes.Add(new BoxSpec($"FoldPanel_{door.socketId}", GreyboxPart.FoldPanel, c,
                r * door.width + u * door.height + n * t));
            // Dashed crease on both faces. Every piece is decor and shares the panel's visibility.
            for (int face = -1; face <= 1; face += 2)
                for (int i = 0; i < 7; i++)
                    boxes.Add(new BoxSpec($"FoldPanel_{door.socketId}_Crease_{face}_{i}", GreyboxPart.FoldPanel,
                        c + normal * (face * (t * 0.5f + 0.002f)) + up * ((i - 3) * 0.28f),
                        r * 0.035f + u * 0.16f + n * 0.004f));
            const float bar = 0.08f;
            foreach (int sign in new[] { -1, 1 })
            {
                boxes.Add(new BoxSpec($"FoldFrame_{door.socketId}_{(sign < 0 ? "Left" : "Right")}", GreyboxPart.FoldFrame,
                    c + right * (sign * (door.width - bar) * 0.5f), r * bar + u * door.height + n * t));
                boxes.Add(new BoxSpec($"FoldFrame_{door.socketId}_{(sign < 0 ? "Bottom" : "Top")}", GreyboxPart.FoldFrame,
                    c + up * (sign * (door.height - bar) * 0.5f), r * (door.width - 2f * bar) + u * bar + n * t));
            }
        }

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
            if (door.IsUprightFloorDoor)
            {
                Vector3 center = tangent * door.offset + normal * normalDistance + Vector3.up * (door.height * 0.5f);
                boxes.Add(new BoxSpec(name, GreyboxPart.Membrane, center,
                    AxisSize(tangent, normal, door.width, door.height, MembraneThickness)));
                return;
            }
            // SYS-24: the film sits at the opening centre, its height running along the door's own up axis.
            Vector3 u = door.LocalUp;
            Vector3 v = Mathf.Abs(u.y) > 0.5f ? tangent : Vector3.up;
            float verticalExtent = Mathf.Abs(u.y) > 0.5f ? door.height : door.width;
            Vector3 filmCenter = tangent * door.offset + normal * normalDistance
                                 + Vector3.up * (door.elevation + verticalExtent * 0.5f);
            boxes.Add(new BoxSpec(name, GreyboxPart.Membrane, filmCenter,
                Abs(u) * door.height + Abs(v) * door.width + Abs(normal) * MembraneThickness));
        }

        /// <summary>
        /// §1.3.3 / §1.5.2 cues: the safety band (Ivory, Navy edge lines and axis line) on the four faces around the
        /// axis, so whichever face becomes the floor carries it; Signal Red discs where the axis meets the two other
        /// faces; and a ceiling lamp that turns into a wall lamp. Paint is clipped around door openings.
        /// </summary>
        static void AddRotationMarkings(RoomLayout room, float eyeHeight, List<BoxSpec> boxes)
        {
            if (room.rotation.Axes.Count > 1)
            {
                AddDualAxisRotationMarkings(room, eyeHeight, boxes);
                return;
            }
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
                // Trays too: the band must not cover a tray's floor, or the pressure plate sits on top of the paint.
                foreach (FixtureLayout fixture in room.fixtures)
                {
                    if (fixture.IsSensor && Vector3.Dot(FaceGeometry.Normal(fixture.FaceSide), normal) > 0.5f)
                    {
                        holes.Add(FaceRect(fixture.GetBounds(room), pivot, axis, across));
                        continue;
                    }
                    if (!fixture.IsTray) continue;
                    TrayGeometry tray = GetTrayGeometry(room, fixture);
                    if (Vector3.Dot(-tray.InwardNormal, normal) < 0.5f) continue;
                    holes.Add(FaceRect(tray.TrayBounds, pivot, axis, across));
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
                if (AxisDiscBlocked(room, axis * sign)) continue;
                boxes.Add(new BoxSpec(sign > 0f ? "AxisDisc_Pos" : "AxisDisc_Neg", GreyboxPart.AxisDisc,
                    pivot + axis * (sign * (half - AxisDiscThickness * 0.5f)),
                    new Vector3(AxisDiscDiameter, AxisDiscThickness * 0.5f, AxisDiscDiameter), discRotation));
            }

            boxes.Add(new BoxSpec("Lamp", GreyboxPart.Lamp, new Vector3(0f, room.size.y - LampThickness * 0.5f, 0f),
                new Vector3(LampSize, LampThickness, LampSize)));
        }

        // Three centre great-circle bands leave two crossing strips on every face, in every cube pose.
        static void AddDualAxisRotationMarkings(RoomLayout room, float eyeHeight, List<BoxSpec> boxes)
        {
            float edge = room.size.x, half = edge * 0.5f;
            float bandHalf = Mathf.Max(0f,
                RoomRotationMath.BandHalfWidth(edge, room.rotation.safetyMargin, eyeHeight) - RoomRotationMath.BandPaintInset);
            Vector3 pivot = room.LocalPivot;
            foreach (Vector3 normal in new[] { Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
            {
                Vector3 a = Mathf.Abs(normal.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 d = Vector3.Cross(normal, a);
                string face = FaceName(normal);
                var holes = new List<Rect>();
                foreach (DoorLayout door in room.doors)
                    if (Vector3.Dot(OutwardNormal(door), normal) > 0.5f)
                        holes.Add(FaceRect(DoorCut(room, door), pivot, a, d));
                foreach (FixtureLayout fixture in room.fixtures)
                {
                    if (fixture.IsSensor && Vector3.Dot(FaceGeometry.Normal(fixture.FaceSide), normal) > 0.5f)
                    {
                        holes.Add(FaceRect(fixture.GetBounds(room), pivot, a, d));
                        continue;
                    }
                    if (!fixture.IsTray) continue;
                    TrayGeometry tray = GetTrayGeometry(room, fixture);
                    if (Vector3.Dot(-tray.InwardNormal, normal) > 0.5f)
                        holes.Add(FaceRect(tray.TrayBounds, pivot, a, d));
                }

                var along = new Rect(-half, -bandHalf, edge, 2f * bandHalf);
                var across = new Rect(-bandHalf, -half, 2f * bandHalf, edge);
                Vector3 faceCenter = pivot + normal * (half - PaintLift - PaintThickness * 0.5f);
                AddPaint(boxes, $"Band_{face}_A", GreyboxPart.SafetyBand, along, holes,
                    faceCenter, a, d, normal, PaintThickness);
                var crossHoles = new List<Rect>(holes) { along };
                AddPaint(boxes, $"Band_{face}_B", GreyboxPart.SafetyBand, across, crossHoles,
                    faceCenter, a, d, normal, PaintThickness);
                foreach (float offset in new[] { -bandHalf, 0f, bandHalf })
                {
                    string name = offset < 0f ? "Neg" : offset > 0f ? "Pos" : "Axis";
                    var aHoles = new List<Rect>(holes);
                    var dHoles = new List<Rect>(holes);
                    if (offset != 0f) { aHoles.Add(across); dHoles.Add(along); }
                    Vector3 lineCenter = faceCenter - normal * PaintThickness;
                    AddPaint(boxes, $"BandLine_{face}_A_{name}", GreyboxPart.BandLine,
                        new Rect(-half, offset - BandLineWidth * 0.5f, edge, BandLineWidth), aHoles,
                        lineCenter, a, d, normal, PaintThickness);
                    AddPaint(boxes, $"BandLine_{face}_B_{name}", GreyboxPart.BandLine,
                        new Rect(offset - BandLineWidth * 0.5f, -half, BandLineWidth, edge), dHoles,
                        lineCenter, a, d, normal, PaintThickness);
                }
            }
            foreach (RotationAxis rotationAxis in room.rotation.Axes)
            {
                Vector3 axis = RoomRotationMath.AxisVector(rotationAxis);
                Quaternion rotation = Quaternion.FromToRotation(Vector3.up, axis);
                foreach (float sign in new[] { 1f, -1f })
                    if (!AxisDiscBlocked(room, axis * sign))
                        boxes.Add(new BoxSpec($"AxisDisc_{rotationAxis}_{(sign > 0f ? "Pos" : "Neg")}", GreyboxPart.AxisDisc,
                        pivot + axis * (sign * (half - AxisDiscThickness * 0.5f)),
                        new Vector3(AxisDiscDiameter, AxisDiscThickness * 0.5f, AxisDiscDiameter), rotation));
            }
            boxes.Add(new BoxSpec("Lamp", GreyboxPart.Lamp, new Vector3(0f, room.size.y - LampThickness * 0.5f, 0f),
                new Vector3(LampSize, LampThickness, LampSize)));
        }

        /// <summary>
        /// A Signal Red axis disc is left out where it would overlap a door opening (or a sensor / tray) on that face:
        /// a red dot floating in a centred doorway reads as a door marking (2026-11-10 playtest). The rotation preview
        /// still draws the axis.
        /// </summary>
        static bool AxisDiscBlocked(RoomLayout room, Vector3 normal)
        {
            float half = room.size.x * 0.5f;
            Vector3 n = Abs(normal);
            var disc = new Bounds(room.LocalPivot + normal * half,
                (Vector3.one - n) * (AxisDiscDiameter + 0.1f) + n * (room.wallThickness * 2f + 0.2f));
            foreach (DoorLayout door in room.doors)
                if (Vector3.Dot(OutwardNormal(door), normal) > 0.5f && DoorCut(room, door).Intersects(disc)) return true;
            foreach (FixtureLayout fixture in room.fixtures)
            {
                if (fixture.IsSensor && Vector3.Dot(FaceGeometry.Normal(fixture.FaceSide), normal) > 0.5f
                    && fixture.GetBounds(room).Intersects(disc)) return true;
                if (fixture.IsTray)
                {
                    TrayGeometry tray = GetTrayGeometry(room, fixture);
                    if (Vector3.Dot(-tray.InwardNormal, normal) > 0.5f && tray.TrayBounds.Intersects(disc)) return true;
                }
            }
            return false;
        }

        /// <summary>Room-local outward normal of the wall or slab a door is in.</summary>
        public static Vector3 OutwardNormal(DoorLayout door)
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
                if (door.IsUprightFloorDoor)
                {
                    float frame = door.IsFold || door.IsCut ? 0f : door.frameThickness;
                    float half = door.width * 0.5f + frame;
                    openings.Add((door.offset - half, door.offset + half, 0f, door.height + frame, door, null));
                    continue;
                }
                // SYS-24: elevated / rotated doors cut their full wall-plane box (opening plus frame).
                var (minAlong, maxAlong, minVert, maxVert) = door.WallOpeningBox(room);
                if (door.IsFold || door.IsCut)
                {
                    float along = Mathf.Abs(door.LocalUp.y) > 0.5f ? door.width : door.height;
                    float vertical = Mathf.Abs(door.LocalUp.y) > 0.5f ? door.height : door.width;
                    minAlong = door.offset - along * 0.5f; maxAlong = door.offset + along * 0.5f;
                    minVert = door.elevation; maxVert = door.elevation + vertical;
                }
                openings.Add((minAlong, maxAlong, minVert, maxVert, door, null));
            }
            foreach (var window in room.windows)
            {
                if (window.Side != side) continue;
                openings.Add((window.Min, window.Max, window.Bottom, window.Top, null, window));
            }
            openings.Sort((a, b) =>
            {
                int byMin = a.min.CompareTo(b.min);
                return byMin != 0 ? byMin : a.bottom.CompareTo(b.bottom);
            });

            string prefix = $"Wall_{side}";
            int segment = 0;
            float cursor = -length * 0.5f;
            // Cut wall columns. Openings that share along-wall x (SYS-24 doors at the same offset with different
            // elevations) form ONE column with several vertical holes: each hole keeps its own frame, and the piece
            // above a hole runs to the next hole's bottom, so the wall between two doors stays closed. Columns with a
            // single opening emit exactly the pieces the pre-SYS-24 code did, in the same order.
            int index = 0;
            while (index < openings.Count)
            {
                float columnMax = openings[index].max;
                int end = index + 1;
                while (end < openings.Count && openings[end].min < columnMax)
                {
                    columnMax = Mathf.Max(columnMax, openings[end].max);
                    end++;
                }
                float columnMin = openings[index].min;

                AddSegment(boxes, $"{prefix}_{segment++:00}", wallCenter, tangent, normal, cursor, columnMin, 0f, h, t);

                // The holes of one column cannot overlap (door/window overlap validation); sort bottom-up.
                var holes = new List<(float bottom, float top, DoorLayout door, WindowLayout window)>(end - index);
                for (int i = index; i < end; i++)
                    holes.Add((openings[i].bottom, openings[i].top, openings[i].door, openings[i].window));
                holes.Sort((a, b) => a.bottom.CompareTo(b.bottom));

                for (int i = 0; i < holes.Count; i++)
                {
                    var hole = holes[i];
                    if (i == 0)
                        AddSegment(boxes, $"{prefix}_{segment++:00}_Sill", wallCenter, tangent, normal,
                            columnMin, columnMax, 0f, hole.bottom, t);
                    // Above the hole: up to the next hole's bottom (the wall between two stacked doors) or to the top.
                    float aboveTo = i + 1 < holes.Count ? holes[i + 1].bottom : h;
                    AddSegment(boxes, $"{prefix}_{segment++:00}_Lintel", wallCenter, tangent, normal,
                        columnMin, columnMax, hole.top, aboveTo, t);
                    if (hole.door != null) AddDoorFrame(boxes, hole.door, wallCenter, tangent, normal, t);
                    else AddWindow(boxes, hole.window, side, wallCenter, tangent, normal, t);
                }

                cursor = columnMax;
                index = end;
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
            if (door.IsFold || door.IsCut || f <= 0f) return;

            // Frame is slightly deeper than the wall so it reads as a separate piece — visually only. Its collider is
            // flush with the wall (same centre, wall-thick): a proud jamb edge wedges a capsule sliding along the wall
            // into the doorway at a shallow angle (< ~31° off the wall normal for a 5 cm lip; Issues #33).
            float depth = wallThickness + 0.1f;
            float collisionDepth = wallThickness;
            string prefix = $"DoorFrame_{door.socketId}";
            Vector3 Flush(Vector3 size) => size - Abs(normal) * (depth - collisionDepth);
            void AddFrame(string name, Vector3 center, Vector3 size) =>
                boxes.Add(new BoxSpec(name, FramePart(door), center, size, Quaternion.identity, Flush(size)));

            if (door.IsUprightFloorDoor)
            {
                float jambHeight = door.height + f;
                float halfClear = door.width * 0.5f;
                Vector3 Center(float along, float up) => wallCenter + tangent * along + Vector3.up * up;

                AddFrame($"{prefix}_JambL", Center(door.offset - halfClear - f * 0.5f, jambHeight * 0.5f),
                    AxisSize(tangent, normal, f, jambHeight, depth));
                AddFrame($"{prefix}_JambR", Center(door.offset + halfClear + f * 0.5f, jambHeight * 0.5f),
                    AxisSize(tangent, normal, f, jambHeight, depth));
                AddFrame($"{prefix}_Head", Center(door.offset, door.height + f * 0.5f),
                    AxisSize(tangent, normal, door.width, f, depth));
                return;
            }

            // SYS-24: the frame follows the door's own up axis — jambs run along up (nothing on the −up side, wall
            // doors have no sill bar), the head closes the +up end. v is the in-wall axis across up.
            Vector3 u = door.LocalUp;
            Vector3 v = Mathf.Abs(u.y) > 0.5f ? tangent : Vector3.up;
            float jambLength = door.height + f;
            float verticalExtent = Mathf.Abs(u.y) > 0.5f ? door.height : door.width;
            Vector3 openingCenter = wallCenter + tangent * door.offset
                                    + Vector3.up * (door.elevation + verticalExtent * 0.5f);
            Vector3 RotatedCenter(float du, float dv) => openingCenter + u * du + v * dv;

            AddFrame($"{prefix}_JambL", RotatedCenter(f * 0.5f, -(door.width * 0.5f + f * 0.5f)),
                Abs(u) * jambLength + Abs(v) * f + Abs(normal) * depth);
            AddFrame($"{prefix}_JambR", RotatedCenter(f * 0.5f, door.width * 0.5f + f * 0.5f),
                Abs(u) * jambLength + Abs(v) * f + Abs(normal) * depth);
            AddFrame($"{prefix}_Head", RotatedCenter(door.height * 0.5f + f * 0.5f, 0f),
                Abs(u) * f + Abs(v) * door.width + Abs(normal) * depth);
        }

        static Vector3 AxisSize(Vector3 tangent, Vector3 normal, float alongTangent, float height, float alongNormal)
        {
            Vector3 size = Abs(tangent) * alongTangent + Vector3.up * height + Abs(normal) * alongNormal;
            return size;
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
    }
}
