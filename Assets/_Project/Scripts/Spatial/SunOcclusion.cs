using System;
using System.Collections.Generic;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Spatial
{
    /// <summary>How light treats a door opening right now (Ch4 X2).</summary>
    public enum SunOpeningState
    {
        /// <summary>Unconnected (solid membrane / uncut panel): blocks.</summary>
        Closed,
        /// <summary>A real hole: a cut-open pair or an always-open doorway. Light passes both ways.</summary>
        Open,
        /// <summary>
        /// A connected (teleporting) door. Under the beam rules (Ch3 §3.1.5) light coming in from outside the room passes
        /// the hole, but light leaving the room through it is mapped to the partner door. So it is an opening only where
        /// the occlusion ray (aperture → sun, the reverse of the light) <b>leaves</b> the room through it.
        /// </summary>
        LightInOnly
    }

    /// <summary>
    /// Ch4 X2 (<c>sun.occlusion: true</c>): a skylight lets the sun in only if the straight line from its centre toward
    /// the sun leaves the level without passing through another room's solid shell. Pure geometry from the level
    /// layout (no physics), so <c>Tools/LevelSolver/beam_model.py</c> mirrors it exactly.
    ///
    /// Each room is its outer box (<see cref="LevelLayout.OuterBounds"/>) minus its interior, in the room's own frame
    /// (origin = floor-top centre; a rotatable room is tested in its current pose by transforming the ray). Where the
    /// line runs inside that shell (from an outer face to the interior or straight through a slab or corner), the whole
    /// stretch must lie inside one opening's prism — the clear opening rectangle through the full wall/slab depth:
    /// skylights / apertures, windows (glass never blocks light), and doors by <see cref="SunOpeningState"/>. A room
    /// without a ceiling is open on top. Door frames, fixtures, boxes and the player are ignored (they are not shell).
    /// The skylight's own room is skipped (the line leaves it outward). Exterior rooms (gravity -Y only) are skipped: their
    /// only solid part is the ground slab under every skylight.
    /// </summary>
    public sealed class SunOcclusion
    {
        /// <summary>Containment / degenerate-length tolerance, metres.</summary>
        public const float Epsilon = 1e-4f;

        public sealed class Opening
        {
            /// <summary>Door socket id, or null for an aperture / window (always open).</summary>
            public string SocketId;
            /// <summary>What the opening is, for messages and tests ("aperture Sky_A", "window", "door Socket_A_01").</summary>
            public string Label;
            /// <summary>Room-local prism: the clear opening × the full wall / slab depth.</summary>
            public Bounds Box;
            /// <summary>Room-local outward normal of its face.</summary>
            public Vector3 Normal;
        }

        public sealed class Room
        {
            public string Id;
            /// <summary>
            /// World position of the room (floor-top centre, <see cref="RoomLayout.position"/>): the point a scalable shell
            /// scales about (Ch5_Night_Amendment §4.5).
            /// </summary>
            public Vector3 Position;
            /// <summary>Room-local outer box of the solid shell and interior volume.</summary>
            public Bounds Outer, Inner;
            public readonly List<Opening> Openings = new List<Opening>();
        }

        readonly List<Room> m_Rooms = new List<Room>();
        public IReadOnlyList<Room> Rooms => m_Rooms;

        public static SunOcclusion FromLayout(LevelLayout level)
        {
            if (level == null) throw new ArgumentNullException(nameof(level));
            var occlusion = new SunOcclusion();
            foreach (RoomLayout layout in level.rooms)
            {
                // Exterior (gravity -Y, validated): only a ground slab, which never blocks a line rising to the sun.
                if (layout.IsExterior) continue;
                Bounds outer = LevelLayout.OuterBounds(layout);
                outer.center -= layout.position;
                Vector3 s = layout.size;
                var inner = new Bounds();
                // No ceiling: the outer box ends at the wall tops (= the interior top), so the top is open.
                inner.SetMinMax(new Vector3(-s.x * 0.5f, 0f, -s.z * 0.5f), new Vector3(s.x * 0.5f, s.y, s.z * 0.5f));
                var room = new Room { Id = layout.roomId, Position = layout.position, Outer = outer, Inner = inner };
                float t = layout.wallThickness;
                foreach (ApertureLayout aperture in layout.apertures)
                {
                    Vector3 n = FaceGeometry.Normal(aperture.Side), an = FaceGeometry.Abs(n);
                    room.Openings.Add(new Opening
                    {
                        Label = "aperture " + aperture.id, Normal = n,
                        Box = new Bounds(GreyboxRoomSolver.ApertureCenter(layout, aperture),
                            (Vector3.one - an) * aperture.size + an * t)
                    });
                }
                foreach (WindowLayout window in layout.windows)
                {
                    WallSide side = window.Side;
                    Vector3 n = FaceGeometry.Normal(side);
                    Vector3 tangent = side == WallSide.East || side == WallSide.West ? Vector3.forward : Vector3.right;
                    float distance = Vector3.Dot(FaceGeometry.Abs(n), s) * 0.5f + t * 0.5f;
                    Vector3 c = tangent * window.offset + n * distance + Vector3.up * (window.elevation + window.height * 0.5f);
                    room.Openings.Add(new Opening
                    {
                        Label = $"window {side} {window.offset:0.##}", Normal = n,
                        Box = new Bounds(c, tangent * window.width + Vector3.up * window.height + FaceGeometry.Abs(n) * t)
                    });
                }
                foreach (DoorLayout door in layout.doors)
                {
                    Vector3 n = GreyboxRoomSolver.OutwardNormal(door), up = door.LocalUp;
                    Vector3 right = Vector3.Cross(up, n);
                    room.Openings.Add(new Opening
                    {
                        SocketId = door.socketId, Label = "door " + door.socketId, Normal = n,
                        Box = new Bounds(GreyboxRoomSolver.OpeningCenter(layout, door),
                            FaceGeometry.Abs(right) * door.width + FaceGeometry.Abs(up) * door.height + FaceGeometry.Abs(n) * t)
                    });
                }
                occlusion.m_Rooms.Add(room);
            }
            return occlusion;
        }

        /// <summary>
        /// True if the line from <paramref name="origin"/> toward the sun (−<paramref name="sunDirection"/>) runs through
        /// the solid shell of any room other than <paramref name="apertureRoom"/>. <paramref name="worldToLocal"/> maps world
        /// space into a room's own frame (its current pose); <paramref name="doorState"/> gives each door's state now.
        /// <paramref name="blocker"/> names the first blocking room (JSON order).
        /// </summary>
        public bool IsOccluded(string apertureRoom, Vector3 origin, Vector3 sunDirection,
            Func<string, Matrix4x4> worldToLocal, Func<string, SunOpeningState> doorState, out string blocker)
        {
            Vector3 toward = -sunDirection.normalized;
            foreach (Room room in m_Rooms)
            {
                if (room.Id == apertureRoom) continue;
                Matrix4x4 m = worldToLocal(room.Id);
                if (Blocks(room, m.MultiplyPoint3x4(origin), m.MultiplyVector(toward).normalized, doorState))
                {
                    blocker = room.Id;
                    return true;
                }
            }
            blocker = null;
            return false;
        }

        /// <summary>
        /// Ch5_Night_Amendment §4.5 (beam_model.sun_occluded with factors): as the other overload, with each room's current
        /// scale factor. A scaled room's whole shell, openings included, is scaled about its <see cref="Room.Position"/>,
        /// so the line is tested in the ×1 frame: the origin becomes <c>position + (origin − position) / factor</c> and
        /// then goes through <paramref name="worldToLocal"/> (the room's ×1 pose; the direction is unchanged by a uniform
        /// scale). A factor of exactly 1 (or a null <paramref name="scaleFactor"/>) is the unscaled query, bit for bit.
        /// <paramref name="lightDirection"/> is the current light (sun by day, moon at night).
        /// </summary>
        public bool IsOccluded(string apertureRoom, Vector3 origin, Vector3 lightDirection,
            Func<string, Matrix4x4> worldToLocal, Func<string, float> scaleFactor, Func<string, SunOpeningState> doorState,
            out string blocker)
        {
            if (scaleFactor == null) return IsOccluded(apertureRoom, origin, lightDirection, worldToLocal, doorState, out blocker);
            Vector3 toward = -lightDirection.normalized;
            foreach (Room room in m_Rooms)
            {
                if (room.Id == apertureRoom) continue;
                Matrix4x4 m = worldToLocal(room.Id);
                float f = scaleFactor(room.Id);
                Vector3 p = f == 1f ? origin : room.Position + (origin - room.Position) / f;
                if (Blocks(room, m.MultiplyPoint3x4(p), m.MultiplyVector(toward).normalized, doorState))
                {
                    blocker = room.Id;
                    return true;
                }
            }
            blocker = null;
            return false;
        }

        /// <summary>One room, ray already in its local frame (direction unit, toward the sun).</summary>
        public static bool Blocks(Room room, Vector3 origin, Vector3 dir, Func<string, SunOpeningState> doorState)
        {
            if (!Clip(room.Outer, origin, dir, out float t0, out float t1)) return false;
            t0 = Mathf.Max(t0, 0f);
            if (t1 - t0 <= Epsilon) return false; // behind the origin, or only touching the shell
            bool throughInterior = Clip(room.Inner, origin, dir, out float s0, out float s1) && s1 - s0 > Epsilon;
            if (!throughInterior) return !Covered(room, origin, dir, t0, t1, doorState);
            s0 = Mathf.Max(s0, t0);
            if (s0 - t0 > Epsilon && !Covered(room, origin, dir, t0, s0, doorState)) return true;
            s1 = Mathf.Max(s1, t0);
            return t1 - s1 > Epsilon && !Covered(room, origin, dir, s1, t1, doorState);
        }

        /// <summary>The solid stretch [a, b] lies inside one opening's prism that admits light in this direction.</summary>
        static bool Covered(Room room, Vector3 origin, Vector3 dir, float a, float b, Func<string, SunOpeningState> doorState)
        {
            Vector3 pa = origin + dir * a, pb = origin + dir * b;
            foreach (Opening opening in room.Openings)
            {
                if (!Inside(opening.Box, pa) || !Inside(opening.Box, pb)) continue;
                if (opening.SocketId == null) return true;
                switch (doorState(opening.SocketId))
                {
                    case SunOpeningState.Open: return true;
                    case SunOpeningState.LightInOnly:
                        if (Vector3.Dot(dir, opening.Normal) > 0f) return true;
                        break;
                }
            }
            return false;
        }

        static bool Inside(Bounds box, Vector3 p) =>
            p.x >= box.min.x - Epsilon && p.x <= box.max.x + Epsilon && p.y >= box.min.y - Epsilon
            && p.y <= box.max.y + Epsilon && p.z >= box.min.z - Epsilon && p.z <= box.max.z + Epsilon;

        /// <summary>Slab clip of the infinite line origin + t·dir against a box: the parameter interval inside it.</summary>
        public static bool Clip(Bounds box, Vector3 origin, Vector3 dir, out float t0, out float t1)
        {
            t0 = float.NegativeInfinity;
            t1 = float.PositiveInfinity;
            for (int axis = 0; axis < 3; axis++)
            {
                float o = origin[axis], d = dir[axis], lo = box.min[axis], hi = box.max[axis];
                if (Mathf.Abs(d) < 1e-9f)
                {
                    if (o < lo || o > hi) return false;
                    continue;
                }
                float a = (lo - o) / d, b = (hi - o) / d;
                if (a > b) (a, b) = (b, a);
                t0 = Mathf.Max(t0, a);
                t1 = Mathf.Min(t1, b);
                if (t0 > t1) return false;
            }
            return true;
        }
    }
}
