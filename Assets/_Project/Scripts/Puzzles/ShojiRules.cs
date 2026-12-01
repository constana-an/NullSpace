using System;
using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>Ch6 P2 §7 where a lantern is: in the player's hand, on a lamp socket, or on a room's floor.</summary>
    public enum LampPlace { Hand, Socket, Floor }

    /// <summary>Ch6 P2 §7 a lantern's location (floor: room-local feet point + yaw of that room).</summary>
    [Serializable]
    public struct LampLocation : IEquatable<LampLocation>
    {
        public LampPlace Place;
        public string SocketId;
        public string RoomId;
        public Vector3 Position;
        public float Yaw;

        public static LampLocation Hand => new LampLocation { Place = LampPlace.Hand };
        public static LampLocation OnSocket(string socketId) => new LampLocation { Place = LampPlace.Socket, SocketId = socketId };
        public static LampLocation OnFloor(string roomId, Vector3 local, float yaw) =>
            new LampLocation { Place = LampPlace.Floor, RoomId = roomId, Position = local, Yaw = yaw };

        /// <summary>Log form: <c>hand</c>, <c>socket:LS_A_E</c>, <c>floor:Room_A</c>.</summary>
        public override string ToString() =>
            Place == LampPlace.Hand ? "hand" : Place == LampPlace.Socket ? "socket:" + SocketId : "floor:" + RoomId;

        public bool Equals(LampLocation o) =>
            Place == o.Place && SocketId == o.SocketId && RoomId == o.RoomId
            && (Place != LampPlace.Floor || ((Position - o.Position).sqrMagnitude < 1e-8f && Mathf.Abs(Yaw - o.Yaw) < 1e-3f));

        public override bool Equals(object obj) => obj is LampLocation o && Equals(o);
        public override int GetHashCode() => ((int)Place * 397) ^ (SocketId?.GetHashCode() ?? 0) ^ (RoomId?.GetHashCode() ?? 0);
    }

    /// <summary>Ch6 P2 §7.4.2 what a shoji shows: a door frame (hollow) or a box (solid silhouette).</summary>
    public enum ShojiOutlineKind { Door, Box }

    /// <summary>
    /// Ch6 P2 §7.4.2 one outline on a paper panel: <see cref="Rect"/> in panel-local metres (origin = the paper's centre,
    /// x = the viewer's right seen from inside, y = up), already clipped to the paper; <see cref="Distance"/> = how far
    /// behind the paper its nearest point is.
    /// </summary>
    public readonly struct ShojiOutline : IEquatable<ShojiOutline>
    {
        public readonly ShojiOutlineKind Kind;
        public readonly string TargetId;
        public readonly Rect Rect;
        public readonly float Distance;

        public ShojiOutline(ShojiOutlineKind kind, string targetId, Rect rect, float distance)
        {
            Kind = kind;
            TargetId = targetId;
            Rect = rect;
            Distance = distance;
        }

        public bool Equals(ShojiOutline o) => Kind == o.Kind && TargetId == o.TargetId && Approximately(Rect, o.Rect, 0.005f);

        public static bool Approximately(Rect a, Rect b, float eps) =>
            Mathf.Abs(a.xMin - b.xMin) < eps && Mathf.Abs(a.xMax - b.xMax) < eps
            && Mathf.Abs(a.yMin - b.yMin) < eps && Mathf.Abs(a.yMax - b.yMax) < eps;
    }

    /// <summary>A paper panel in world space: centre on the paper, normal out of its room (into the wall), right / up.</summary>
    public readonly struct ShojiPanelFrame
    {
        public readonly Vector3 Center, Normal, Right, Up;
        public readonly float Width, Height, Depth;

        public ShojiPanelFrame(Vector3 center, Vector3 normal, Vector3 right, Vector3 up, float width, float height, float depth)
        {
            Center = center; Normal = normal; Right = right; Up = up;
            Width = width; Height = height; Depth = depth;
        }

        public Rect PaperRect => new Rect(-Width * 0.5f, -Height * 0.5f, Width, Height);
    }

    /// <summary>
    /// Ch6 P2 §7.1 the shoji outline rule (pure; mirrored by <c>Tools/LevelSolver/check_ch6_shoji.py</c>): a target's
    /// points are projected orthographically onto the paper along its normal; the target shows if the part of it beyond
    /// the paper reaches no deeper than <see cref="ShojiPanelFrame.Depth"/> at its nearest point and its projection meets
    /// the paper. No occlusion. Door rectangles seen edge-on get <see cref="MinThickness"/>.
    /// </summary>
    public static class ShojiOutlineMath
    {
        /// <summary>Thinnest outline drawn (an edge-on door) and the door frame's line width.</summary>
        public const float MinThickness = 0.08f;
        /// <summary>A target must reach at least this far behind the paper (excludes things on the room's own side).</summary>
        public const float BehindEpsilon = 0.01f;
        /// <summary>Aim margin around a door outline for gaze discovery.</summary>
        public const float AimMargin = 0.15f;

        /// <summary>The outline of the points <paramref name="corners"/>, or null when it does not show.</summary>
        public static Rect? Project(in ShojiPanelFrame panel, IReadOnlyList<Vector3> corners, out float distance)
        {
            distance = 0f;
            if (corners == null || corners.Count == 0) return null;
            float dMin = float.PositiveInfinity, dMax = float.NegativeInfinity;
            float uMin = float.PositiveInfinity, uMax = float.NegativeInfinity, vMin = float.PositiveInfinity, vMax = float.NegativeInfinity;
            foreach (Vector3 p in corners)
            {
                Vector3 d = p - panel.Center;
                float n = Vector3.Dot(d, panel.Normal), u = Vector3.Dot(d, panel.Right), v = Vector3.Dot(d, panel.Up);
                dMin = Mathf.Min(dMin, n); dMax = Mathf.Max(dMax, n);
                uMin = Mathf.Min(uMin, u); uMax = Mathf.Max(uMax, u);
                vMin = Mathf.Min(vMin, v); vMax = Mathf.Max(vMax, v);
            }
            if (dMax <= BehindEpsilon) return null;                    // all on the room's side of the paper
            float near = Mathf.Max(0f, dMin);
            if (near > panel.Depth + 1e-4f) return null;                  // too deep
            ExpandTo(ref uMin, ref uMax, MinThickness);
            ExpandTo(ref vMin, ref vMax, MinThickness);
            Rect paper = panel.PaperRect;
            float x0 = Mathf.Max(uMin, paper.xMin), x1 = Mathf.Min(uMax, paper.xMax);
            float y0 = Mathf.Max(vMin, paper.yMin), y1 = Mathf.Min(vMax, paper.yMax);
            if (x1 - x0 <= 1e-4f || y1 - y0 <= 1e-4f) return null;        // misses the paper
            distance = near;
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }

        static void ExpandTo(ref float min, ref float max, float thickness)
        {
            if (max - min >= thickness) return;
            float c = (min + max) * 0.5f;
            min = c - thickness * 0.5f;
            max = c + thickness * 0.5f;
        }

        /// <summary>Corners of a door opening (centre, right, up, width, height).</summary>
        public static Vector3[] DoorCorners(Vector3 center, Vector3 right, Vector3 up, float width, float height)
        {
            Vector3 r = right * (width * 0.5f), u = up * (height * 0.5f);
            return new[] { center - r - u, center + r - u, center + r + u, center - r + u };
        }

        /// <summary>The eight corners of an oriented box (centre, rotation, full size).</summary>
        public static Vector3[] BoxCorners(Vector3 center, Quaternion rotation, Vector3 size)
        {
            var corners = new Vector3[8];
            Vector3 h = size * 0.5f;
            int i = 0;
            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            for (int z = -1; z <= 1; z += 2)
                corners[i++] = center + rotation * new Vector3(h.x * x, h.y * y, h.z * z);
            return corners;
        }

        /// <summary>The door outline under the panel point <paramref name="local"/> (margin <see cref="AimMargin"/>), or null.</summary>
        public static string FindDoorAt(IReadOnlyList<ShojiOutline> outlines, Vector2 local, Func<string, bool> eligible = null)
        {
            if (outlines == null) return null;
            string best = null;
            float bestArea = float.PositiveInfinity;
            foreach (ShojiOutline o in outlines)
            {
                if (o.Kind != ShojiOutlineKind.Door) continue;
                Rect r = o.Rect;
                if (local.x < r.xMin - AimMargin || local.x > r.xMax + AimMargin || local.y < r.yMin - AimMargin || local.y > r.yMax + AimMargin)
                    continue;
                if (eligible != null && !eligible(o.TargetId)) continue;
                float area = r.width * r.height; // the smaller (nearer-looking) outline wins an overlap
                if (area < bestArea) { best = o.TargetId; bestArea = area; }
            }
            return best;
        }

        public static bool SameOutlines(IReadOnlyList<ShojiOutline> a, IReadOnlyList<ShojiOutline> b)
        {
            if (a == null || b == null) return a == b;
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++) if (!a[i].Equals(b[i])) return false;
            return true;
        }
    }

    /// <summary>Why a lantern was not put down on the floor (log / HUD).</summary>
    public enum LampPlaceRejection { None, NoFloor, OnBox, Blocked, RotatableRoom, OtherRoom }

    /// <summary>
    /// Ch6 P2 §7.1 "aim at the floor = put it down in front of your feet" (pure part): the surface must be standable
    /// (normal within <see cref="MaxSlopeDegrees"/> of the player's up); a point closer than <see cref="MinDistance"/> to
    /// the body axis is pushed out along the flat view direction. The overlap test is physics (runtime).
    /// </summary>
    public static class LampPlacementMath
    {
        public const float MaxSlopeDegrees = 30f;
        public const float MinDistance = 0.6f;

        public static bool IsStandable(Vector3 normal, Vector3 up) =>
            Vector3.Dot(normal.normalized, up.normalized) >= Mathf.Cos(MaxSlopeDegrees * Mathf.Deg2Rad) - 1e-5f;

        /// <summary>
        /// The drop point for an aim hit at <paramref name="hit"/>: the hit itself, or (when it is closer than
        /// <see cref="MinDistance"/> to the axis through <paramref name="feet"/>) <paramref name="feet"/> +
        /// <paramref name="flatForward"/> × MinDistance at the hit's height. <paramref name="pushed"/> = the second case.
        /// </summary>
        public static Vector3 DropPoint(Vector3 feet, Vector3 up, Vector3 flatForward, Vector3 hit, out bool pushed)
        {
            Vector3 offset = Vector3.ProjectOnPlane(hit - feet, up);
            pushed = offset.magnitude < MinDistance;
            if (!pushed) return hit;
            Vector3 forward = Vector3.ProjectOnPlane(flatForward, up);
            if (forward.sqrMagnitude < 1e-6f) forward = offset.sqrMagnitude > 1e-6f ? offset : Vector3.ProjectOnPlane(Vector3.forward, up);
            forward.Normalize();
            float height = Vector3.Dot(hit - feet, up);
            return feet + forward * MinDistance + up * height;
        }
    }
}
