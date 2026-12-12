using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Spatial
{
    /// <summary>
    /// Ch4 §4 room culling: for every room, the set of rooms that could be visible from anywhere inside it. Pure
    /// geometry on the level layout (no GameObjects), so it is EditMode-testable and runs at scene-generation time.
    ///
    /// The set is <b>static and conservative</b>: it does not depend on the current connections, folds, cuts or room
    /// poses, so the runtime only has to switch sets when the player changes room. It is the union of
    /// <list type="number">
    /// <item>the room itself;</item>
    /// <item><see cref="GeometricVisible"/>: rooms whose outer box can be reached by a straight sight line leaving
    /// the room through a real opening (window, aperture, cut panel, fold panel, open top, any face of an exterior room;
    /// a rotatable room's openings in every pose its allowed axes reach) and passing every other room's box only through openings on both sides. Any part of a room's
    /// box counts (its outer walls show through a window), not only its openings;</item>
    /// <item>for every room <c>B</c> that a door of this room could ever be linked to (<see cref="DoorPartners"/>:
    /// authored connections, every same-type red door of the zone, every fold panel of the zone, cut pairs), <c>B</c>
    /// itself plus <see cref="GeometricVisible"/>(B). One door link deep: membranes are opaque in greybox and show a
    /// cubemap of the far room in Art (<c>MembraneThroughView</c>), which is captured from the far room's side, so
    /// the far room and what it sees through its own windows must already be rendering when it is captured, and on
    /// the frame of a seamless traversal before the runtime switches sets.</item>
    /// </list>
    /// Sight lines are sampled (opening grid → target-box grid) with occluders shrunk by <see cref="OccluderShrink"/>
    /// and openings grown by <see cref="OpeningGrow"/>, so sampling errs on the visible side; the EditMode tests shoot
    /// random rays through the same box model (<see cref="TraceRay"/>) and require zero misses. If in doubt: visible.
    /// </summary>
    public static class RoomVisibilitySolver
    {
        /// <summary>Door links followed from the player's room (see class summary).</summary>
        public const int DoorLinkDepth = 1;
        /// <summary>Occluding boxes are shrunk by this much on every side (conservative against sampling gaps).</summary>
        public const float OccluderShrink = 0.1f;
        /// <summary>Openings are grown by this much when a sight line passes through a room (frames, thick walls).</summary>
        public const float OpeningGrow = 0.1f;
        /// <summary>Target boxes are grown by this much (frames stand 5 cm proud of the wall).</summary>
        public const float TargetGrow = 0.1f;
        /// <summary>Largest gap between sample points on an opening.</summary>
        public const float OpeningSpacing = 0.5f;
        /// <summary>Largest gap between sample points on a target box face.</summary>
        public const float TargetSpacing = 1f;
        const int MaxSamplesPerAxis = 33;

        /// <summary>A rectangle on one face of a room's outer box: axis-aligned, normal along <see cref="Axis"/>.</summary>
        public struct Opening
        {
            /// <summary>0 = X, 1 = Y, 2 = Z.</summary>
            public int Axis;
            /// <summary>+1 or −1: the outward direction along <see cref="Axis"/>.</summary>
            public int Sign;
            /// <summary>World coordinate of the face plane along <see cref="Axis"/>.</summary>
            public float Plane;
            /// <summary>World min / max on the other two axes (in X, Y, Z order, skipping <see cref="Axis"/>).</summary>
            public Vector2 Min, Max;
            /// <summary>Wall thickness behind the rectangle: a sight line from inside the room must also cross the
            /// same rectangle on the inner face, <see cref="Depth"/> further in (0 = no wall: open top, open rooms).</summary>
            public float Depth;

            public Vector3 Normal
            {
                get { var n = Vector3.zero; n[Axis] = Sign; return n; }
            }
        }

        /// <summary>One room of the box model.</summary>
        public sealed class Room
        {
            public string Id;
            /// <summary>World outer box (walls and slabs included). Pose-independent for rotatable cubes.</summary>
            public Bounds Box;
            /// <summary>Every face is open: exterior rooms (only the gravity slab is built).</summary>
            public bool AllOpen;
            public readonly List<Opening> Openings = new List<Opening>();

            // sampling caches (Prepare)
            internal Vector3 Min, Max, ShrunkMin, ShrunkMax;
            internal Vector3[][] FaceSamples; // index axis * 2 + (sign > 0 ? 1 : 0), on the target-grown box
            internal Vector3[][] OpeningSamples;

            internal void Prepare()
            {
                Min = Box.min; Max = Box.max;
                Vector3 shrink = Vector3.one * OccluderShrink;
                ShrunkMin = Vector3.Min(Min + shrink, Box.center);
                ShrunkMax = Vector3.Max(Max - shrink, Box.center);
                Bounds target = Box;
                target.Expand(TargetGrow * 2f);
                FaceSamples = new Vector3[6][];
                for (int axis = 0; axis < 3; axis++)
                    for (int sign = -1; sign <= 1; sign += 2)
                        FaceSamples[axis * 2 + (sign > 0 ? 1 : 0)] = SampleFace(target, axis, sign).ToArray();
                OpeningSamples = new Vector3[Openings.Count][];
                for (int i = 0; i < Openings.Count; i++) OpeningSamples[i] = SampleOpening(Openings[i]).ToArray();
            }
        }

        // ---------------------------------------------------------------- public entry points

        /// <summary>Room id → sorted ids of the rooms that may be visible from it (always contains the room itself).</summary>
        public static SortedDictionary<string, List<string>> Solve(LevelLayout level)
        {
            if (level == null) throw new ArgumentNullException(nameof(level));
            List<Room> model = BuildModel(level);
            Dictionary<string, HashSet<string>> geometric = GeometricVisible(model);
            Dictionary<string, HashSet<string>> partners = DoorPartners(level);
            var result = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (Room room in model)
            {
                var set = new HashSet<string>(geometric[room.Id]) { room.Id };
                var frontier = new HashSet<string> { room.Id };
                for (int depth = 0; depth < DoorLinkDepth; depth++)
                {
                    var next = new HashSet<string>();
                    foreach (string id in frontier)
                        if (partners.TryGetValue(id, out HashSet<string> linked))
                            foreach (string b in linked)
                            {
                                set.Add(b);
                                set.UnionWith(geometric[b]);
                                next.Add(b);
                            }
                    frontier = next;
                }
                var list = new List<string>(set);
                list.Sort(StringComparer.Ordinal);
                result[room.Id] = list;
            }
            return result;
        }

        /// <summary>The box model: outer boxes and openings of every room, in world space.</summary>
        public static List<Room> BuildModel(LevelLayout level)
        {
            var model = new List<Room>();
            foreach (RoomLayout layout in level.rooms)
            {
                var room = new Room
                {
                    Id = layout.roomId,
                    Box = LevelLayout.OuterBounds(layout),
                    AllOpen = layout.IsExterior,
                };
                if (room.AllOpen)
                {
                    for (int axis = 0; axis < 3; axis++)
                        for (int sign = -1; sign <= 1; sign += 2)
                            room.Openings.Add(WholeFace(room.Box, axis, sign));
                }
                else if (layout.IsRotatable)
                {
                    // every opening in every pose the allowed axes can reach (union: conservative)
                    List<Opening> authored = AuthoredOpenings(layout, room.Box);
                    var seen = new HashSet<(int, int, float, Vector2, Vector2)>();
                    foreach (Quaternion q in ReachableRotations(layout))
                        foreach (Opening o in authored)
                        {
                            Opening turned = Rotate(o, q, layout.CellCenter);
                            if (seen.Add((turned.Axis, turned.Sign, Round(turned.Plane), RoundV(turned.Min), RoundV(turned.Max))))
                                room.Openings.Add(turned);
                        }
                }
                else room.Openings.AddRange(AuthoredOpenings(layout, room.Box));
                model.Add(room);
            }
            return model;
        }

        /// <summary>Openings in the authored (unrotated) pose: open top, windows, apertures, cut and fold panels.
        /// Doors and hatches are membranes and not see-through.</summary>
        static List<Opening> AuthoredOpenings(RoomLayout layout, Bounds box)
        {
            var openings = new List<Opening>();
            if (!layout.ceiling) openings.Add(WholeFace(box, 1, +1));
            foreach (WindowLayout window in layout.windows)
                openings.Add(Deep(WallRect(layout, box, window.Side,
                    window.Min, window.Max, window.Bottom, window.Top), layout.wallThickness));
            foreach (ApertureLayout aperture in layout.apertures)
            {
                Rect r = aperture.FaceRect;
                openings.Add(Deep(FaceRect(layout, box, aperture.Side, r.xMin, r.xMax, r.yMin, r.yMax), layout.wallThickness));
            }
            foreach (DoorLayout door in layout.doors)
            {
                if (!door.IsCut && !door.IsFold) continue;
                Bounds cut = GreyboxRoomSolver.DoorCut(layout, door);
                Rect r = FaceGeometry.Project(door.Side, cut);
                openings.Add(Deep(FaceRect(layout, box, door.Side, r.xMin, r.xMax, r.yMin, r.yMax), layout.wallThickness));
            }
            return openings;
        }

        /// <summary>
        /// Every orientation a rotatable room can take: the group generated by quarter turns about its allowed axes (and
        /// about any axis its initial turns name), identity included. One axis = 4 poses, two axes = all 24.
        /// </summary>
        public static List<Quaternion> ReachableRotations(RoomLayout layout)
        {
            var axes = new List<Vector3>();
            void AddAxis(string name)
            {
                if (string.IsNullOrEmpty(name)) return;
                if (Enum.TryParse(name.Substring(0, 1), true, out RotationAxis axis))
                {
                    Vector3 v = RoomRotationMath.AxisVector(axis);
                    if (!axes.Contains(v)) axes.Add(v);
                }
                else { axes.Clear(); axes.AddRange(new[] { Vector3.right, Vector3.up, Vector3.forward }); }
            }
            foreach (string name in layout.rotation.allowedAxes) AddAxis(name);
            if (layout.rotation.initialTurns != null) foreach (string step in layout.rotation.initialTurns) AddAxis(step);
            var result = new List<Quaternion> { Quaternion.identity };
            var keys = new HashSet<int> { RoomPose.FromRotation(Quaternion.identity).Index };
            for (int i = 0; i < result.Count; i++)
                foreach (Vector3 axis in axes)
                {
                    Quaternion q = Quaternion.AngleAxis(90f, axis) * result[i];
                    if (keys.Add(RoomPose.FromRotation(q).Index)) result.Add(q);
                }
            return result;
        }

        /// <summary>An opening of the authored pose after rotating the room by <paramref name="q"/> about its cell centre.</summary>
        static Opening Rotate(Opening o, Quaternion q, Vector3 pivot)
        {
            Bounds rect = OpeningBounds(o);
            Vector3 a = pivot + q * (rect.min - pivot), b = pivot + q * (rect.max - pivot);
            Vector3 n = q * o.Normal;
            int axis = Mathf.Abs(n.x) > 0.5f ? 0 : Mathf.Abs(n.y) > 0.5f ? 1 : 2;
            Vector3 min = Vector3.Min(a, b), max = Vector3.Max(a, b);
            int u = axis == 0 ? 1 : 0, v = axis == 2 ? 1 : 2;
            return new Opening
            {
                Axis = axis, Sign = n[axis] > 0f ? 1 : -1, Plane = (a[axis] + b[axis]) * 0.5f,
                Min = new Vector2(min[u], min[v]), Max = new Vector2(max[u], max[v]), Depth = o.Depth,
            };
        }

        static float Round(float f) => Mathf.Round(f * 1000f) / 1000f;
        static Vector2 RoundV(Vector2 v) => new Vector2(Round(v.x), Round(v.y));

        /// <summary>
        /// Room → rooms one door link away under any reachable puzzle state: base, act and cue links, cut pairs, red
        /// doors to every red door of the same type and zone, fold panels to every fold panel of the zone. Symmetric.
        /// </summary>
        public static Dictionary<string, HashSet<string>> DoorPartners(LevelLayout level)
        {
            var roomOf = new Dictionary<string, string>();
            var doors = new List<(string room, DoorLayout door, string zone)>();
            foreach (RoomLayout room in level.rooms)
                foreach (DoorLayout door in room.doors)
                {
                    roomOf[door.socketId] = room.roomId;
                    doors.Add((room.roomId, door, level.ZoneOf(room.roomId)));
                }
            var partners = new Dictionary<string, HashSet<string>>();
            foreach (RoomLayout room in level.rooms) partners[room.roomId] = new HashSet<string>();
            void Link(string a, string b)
            {
                if (a == null || b == null) return;
                partners[a].Add(b);
                partners[b].Add(a);
            }
            string RoomOfSocket(string id) => id != null && roomOf.TryGetValue(id, out string r) ? r : null;
            if (level.connections != null)
                foreach (ConnectionLayout c in level.connections) Link(RoomOfSocket(c?.a), RoomOfSocket(c?.b));
            // Cue-driven levels share one table for every stage-door pairing. Do not retain other
            // acts' rooms in the snow inn: its ordinary door films lift culling during capture.
            if (level.HasCues && level.acts != null)
                foreach (ActLayout act in level.acts)
                    if (act?.connections != null)
                        foreach (ConnectionLayout c in act.connections) Link(RoomOfSocket(c?.a), RoomOfSocket(c?.b));
            // The cue desk can also re-route a stage door without an act change (the finale street).
            if (level.cues != null)
                foreach (CueLayout cue in level.cues)
                    if (cue?.effects != null)
                        foreach (CueEffectLayout effect in cue.effects)
                            if (effect?.connect?.Count == 2) Link(RoomOfSocket(effect.connect[0]), RoomOfSocket(effect.connect[1]));
            if (level.cuts != null)
                foreach (ConnectionLayout c in level.cuts) Link(RoomOfSocket(c?.a), RoomOfSocket(c?.b));
            for (int i = 0; i < doors.Count; i++)
                for (int j = i + 1; j < doors.Count; j++)
                {
                    DoorLayout a = doors[i].door, b = doors[j].door;
                    if (doors[i].zone != doors[j].zone) continue;
                    bool red = a.IsReconfigurable && b.IsReconfigurable && a.type == b.type;
                    bool fold = a.IsFold && b.IsFold;
                    if (red || fold) Link(doors[i].room, doors[j].room);
                }
            return partners;
        }

        /// <summary>Room → rooms reachable by a straight sight line through openings (not including itself).</summary>
        public static Dictionary<string, HashSet<string>> GeometricVisible(List<Room> model)
        {
            foreach (Room room in model) room.Prepare();
            var sets = new HashSet<string>[model.Count];
            // rooms are independent: solve them in parallel (pure math, no Unity API)
            System.Threading.Tasks.Parallel.For(0, model.Count, i =>
            {
                var set = new HashSet<string>();
                for (int j = 0; j < model.Count; j++)
                    if (i != j && CanSee(model, model[i], model[j])) set.Add(model[j].Id);
                sets[i] = set; // not symmetric: a blind wall can be seen from a window but sees nothing back
            });
            var result = new Dictionary<string, HashSet<string>>();
            for (int i = 0; i < model.Count; i++) result[model[i].Id] = sets[i];
            return result;
        }

        // ---------------------------------------------------------------- reference ray tracer (tests)

        /// <summary>
        /// Reference for the tests: follow one ray from <paramref name="eye"/> (inside <paramref name="start"/>)
        /// through the box model and add every room whose box it touches until a solid face stops it. A ray leaves a
        /// room only through an opening and passes another room only if it enters and leaves through openings.
        /// </summary>
        public static void TraceRay(List<Room> model, Room start, Vector3 eye, Vector3 dir, ISet<string> hits,
            float maxDistance = 1000f)
        {
            dir.Normalize();
            hits.Add(start.Id);
            if (!ExitPoint(start.Box, eye, dir, out float tExit, out int exitAxis, out int exitSign)) return;
            Vector3 exit = eye + dir * tExit;
            if (!LeavesThroughHole(start, exit, dir, exitAxis, exitSign)) return;
            Vector3 origin = exit;
            Room current = start;
            float travelled = tExit;
            while (travelled < maxDistance)
            {
                Room next = null;
                float best = float.PositiveInfinity;
                foreach (Room room in model)
                {
                    if (room == current) continue;
                    if (!SegmentBox(room.Box, origin, dir * (maxDistance - travelled), out float t0, out _)) continue;
                    // a room touching the exit face (t0 ≈ 0) counts as hit
                    float d = t0 * (maxDistance - travelled);
                    if (d < best) { best = d; next = room; }
                }
                if (next == null) return;
                hits.Add(next.Id);
                Vector3 entry = origin + dir * best;
                if (!EntryFace(next.Box, entry, dir, out int inAxis, out int inSign)) return;
                if (!InAnyOpening(next, entry, inAxis, inSign, 0f)) return;
                if (!ExitPoint(next.Box, entry + dir * 1e-4f, dir, out float t1, out int outAxis, out int outSign)) return;
                Vector3 leave = entry + dir * (1e-4f + t1);
                if (!InAnyOpening(next, leave, outAxis, outSign, 0f)) return;
                travelled += best + t1;
                origin = leave;
                current = next;
            }
        }

        // ---------------------------------------------------------------- sampling

        static bool CanSee(List<Room> model, Room from, Room to)
        {
            Bounds target = to.Box;
            target.Expand(TargetGrow * 2f);
            for (int oi = 0; oi < from.Openings.Count; oi++)
            {
                Opening opening = from.Openings[oi];
                Vector3 n = opening.Normal;
                // the target must reach the outward half-space of the opening
                float reach = opening.Sign > 0 ? target.max[opening.Axis] - opening.Plane : opening.Plane - target.min[opening.Axis];
                if (reach < 0f) continue;
                if (Touches(opening, target)) return true;

                // occluders that can matter: rooms overlapping the box spanned by the opening and the target
                Bounds span = OpeningBounds(opening);
                span.Encapsulate(target);
                var occluders = new List<Room>();
                foreach (Room room in model)
                    if (room != from && room != to && room.Box.Intersects(span)) occluders.Add(room);

                Room[] blockers = occluders.Where(r => !r.AllOpen).ToArray();
                foreach (Vector3 p in from.OpeningSamples[oi])
                    for (int axis = 0; axis < 3; axis++)
                        for (int sign = -1; sign <= 1; sign += 2)
                        {
                            float plane = sign > 0 ? target.max[axis] : target.min[axis];
                            // the face must face the source point
                            if ((p[axis] - plane) * sign <= 0f) continue;
                            foreach (Vector3 q in to.FaceSamples[axis * 2 + (sign > 0 ? 1 : 0)])
                            {
                                Vector3 d = q - p;
                                if (Vector3.Dot(d, n) <= 0f) continue; // must leave through the opening outward
                                if (!ThroughHole(opening, p, d, OpeningGrow)) continue; // the eye is inside the room
                                if (Clear(blockers, p, q)) return true;
                            }
                        }
            }
            return false;
        }

        static bool Clear(Room[] occluders, Vector3 p, Vector3 q)
        {
            Vector3 d = q - p;
            foreach (Room room in occluders)
            {
                if (!SegmentHits(room.ShrunkMin, room.ShrunkMax, p, d)) continue;
                // passes through the room: transparent only via an opening on the way in and on the way out
                if (!SegmentBox(room.Box, p, d, out float t0, out float t1)) continue;
                Vector3 entry = p + d * t0, exit = p + d * t1;
                if (!EntryFace(room.Box, entry, d, out int inAxis, out int inSign)) return false;
                if (!InAnyOpening(room, entry, inAxis, inSign, OpeningGrow)) return false;
                if (!ExitFace(room.Box, exit, d, out int outAxis, out int outSign)) return false;
                if (!InAnyOpening(room, exit, outAxis, outSign, OpeningGrow)) return false;
            }
            return true;
        }

        static List<Vector3> SampleOpening(Opening o)
        {
            var points = new List<Vector3>();
            int a = (o.Axis + 1) % 3, b = (o.Axis + 2) % 3;
            int ia = a < b ? 0 : 1, ib = a < b ? 1 : 0; // Min/Max store the two axes in X, Y, Z order
            int na = Count(o.Max[ia] - o.Min[ia], OpeningSpacing), nb = Count(o.Max[ib] - o.Min[ib], OpeningSpacing);
            for (int i = 0; i < na; i++)
                for (int j = 0; j < nb; j++)
                {
                    var p = Vector3.zero;
                    p[o.Axis] = o.Plane;
                    p[a] = Lerp(o.Min[ia], o.Max[ia], i, na);
                    p[b] = Lerp(o.Min[ib], o.Max[ib], j, nb);
                    points.Add(p);
                }
            return points;
        }

        static IEnumerable<Vector3> SampleFace(Bounds box, int axis, int sign)
        {
            int a = (axis + 1) % 3, b = (axis + 2) % 3;
            int na = Count(box.size[a], TargetSpacing), nb = Count(box.size[b], TargetSpacing);
            for (int i = 0; i < na; i++)
                for (int j = 0; j < nb; j++)
                {
                    var q = Vector3.zero;
                    q[axis] = sign > 0 ? box.max[axis] : box.min[axis];
                    q[a] = Lerp(box.min[a], box.max[a], i, na);
                    q[b] = Lerp(box.min[b], box.max[b], j, nb);
                    yield return q;
                }
        }

        static int Count(float length, float spacing) =>
            Mathf.Clamp(Mathf.CeilToInt(length / spacing) + 1, 2, MaxSamplesPerAxis);

        static float Lerp(float min, float max, int i, int n) => min + (max - min) * i / (n - 1);

        // ---------------------------------------------------------------- openings

        static Opening WholeFace(Bounds box, int axis, int sign)
        {
            var o = new Opening { Axis = axis, Sign = sign, Plane = sign > 0 ? box.max[axis] : box.min[axis] };
            int a = axis == 0 ? 1 : 0, b = axis == 2 ? 1 : 2;
            o.Min = new Vector2(box.min[a], box.min[b]);
            o.Max = new Vector2(box.max[a], box.max[b]);
            return o;
        }

        /// <summary>A wall rectangle given along-wall (door offset convention) and height above the floor.</summary>
        static Opening WallRect(RoomLayout room, Bounds box, WallSide side, float minAlong, float maxAlong, float bottom, float top) =>
            FaceRect(room, box, side, minAlong, maxAlong, bottom, top);

        /// <summary>
        /// A face rectangle in <see cref="FaceGeometry"/> coordinates (walls: along-wall × room-local height; slabs:
        /// local X × local Z) on the room's outer face. Non-rotatable rooms are never rotated, so local axes = world.
        /// </summary>
        static Opening FaceRect(RoomLayout room, Bounds box, WallSide side, float u0, float u1, float v0, float v1)
        {
            Vector3 p = room.position;
            switch (side)
            {
                case WallSide.North: return Make(2, +1, box.max.z, p.x + u0, p.x + u1, p.y + v0, p.y + v1);
                case WallSide.South: return Make(2, -1, box.min.z, p.x + u0, p.x + u1, p.y + v0, p.y + v1);
                case WallSide.East: return Make(0, +1, box.max.x, p.y + v0, p.y + v1, p.z + u0, p.z + u1);
                case WallSide.West: return Make(0, -1, box.min.x, p.y + v0, p.y + v1, p.z + u0, p.z + u1);
                case WallSide.Ceiling: return Make(1, +1, box.max.y, p.x + u0, p.x + u1, p.z + v0, p.z + v1);
                default: return Make(1, -1, box.min.y, p.x + u0, p.x + u1, p.z + v0, p.z + v1);
            }
        }

        /// <summary>For axis Z the two other axes are (X, Y); for X they are (Y, Z); for Y (X, Z).</summary>
        static Opening Make(int axis, int sign, float plane, float a0, float a1, float b0, float b1) => new Opening
        {
            Axis = axis, Sign = sign, Plane = plane,
            Min = new Vector2(Mathf.Min(a0, a1), Mathf.Min(b0, b1)),
            Max = new Vector2(Mathf.Max(a0, a1), Mathf.Max(b0, b1)),
        };

        static Opening Deep(Opening o, float depth)
        {
            o.Depth = depth;
            return o;
        }

        /// <summary>
        /// A line through <paramref name="outer"/> (on the outer face of <paramref name="o"/>) with direction
        /// <paramref name="d"/> (pointing out) also crosses the inner face of the hole inside the rectangle.
        /// </summary>
        static bool ThroughHole(Opening o, Vector3 outer, Vector3 d, float grow)
        {
            if (o.Depth <= 0f) return true;
            float along = Mathf.Abs(d[o.Axis]);
            if (along < 1e-9f) return false;
            Vector3 inner = outer - d * (o.Depth / along);
            return InRect(o, inner, grow);
        }

        static bool InRect(Opening o, Vector3 point, float grow)
        {
            int a = o.Axis == 0 ? 1 : 0, b = o.Axis == 2 ? 1 : 2;
            return point[a] >= o.Min.x - grow && point[a] <= o.Max.x + grow
                && point[b] >= o.Min.y - grow && point[b] <= o.Max.y + grow;
        }

        static Bounds OpeningBounds(Opening o)
        {
            var min = Vector3.zero; var max = Vector3.zero;
            int a = o.Axis == 0 ? 1 : 0, b = o.Axis == 2 ? 1 : 2;
            min[o.Axis] = max[o.Axis] = o.Plane;
            min[a] = o.Min.x; max[a] = o.Max.x;
            min[b] = o.Min.y; max[b] = o.Max.y;
            var bounds = new Bounds();
            bounds.SetMinMax(min, max);
            return bounds;
        }

        /// <summary>The opening rectangle (grown a little) touches the target box: rooms flush against a window.</summary>
        static bool Touches(Opening o, Bounds target)
        {
            Bounds slab = OpeningBounds(o);
            slab.Expand(0.1f);
            return slab.Intersects(target);
        }

        static bool LeavesThroughHole(Room room, Vector3 exit, Vector3 dir, int axis, int sign)
        {
            if (room.AllOpen) return true;
            foreach (Opening o in room.Openings)
                if (o.Axis == axis && o.Sign == sign && InRect(o, exit, 0f) && ThroughHole(o, exit, dir, 0f)) return true;
            return false;
        }

        static bool InAnyOpening(Room room, Vector3 point, int axis, int sign, float grow)
        {
            if (room.AllOpen) return true;
            int a = axis == 0 ? 1 : 0, b = axis == 2 ? 1 : 2;
            foreach (Opening o in room.Openings)
            {
                if (o.Axis != axis || o.Sign != sign) continue;
                if (point[a] >= o.Min.x - grow && point[a] <= o.Max.x + grow
                    && point[b] >= o.Min.y - grow && point[b] <= o.Max.y + grow) return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- box math

        /// <summary>Fast hit-only slab test of segment p + d·t, t ∈ [0, 1] against [min, max].</summary>
        static bool SegmentHits(Vector3 min, Vector3 max, Vector3 p, Vector3 d)
        {
            float t0 = 0f, t1 = 1f;
            if (!Slab(min.x, max.x, p.x, d.x, ref t0, ref t1)) return false;
            if (!Slab(min.y, max.y, p.y, d.y, ref t0, ref t1)) return false;
            return Slab(min.z, max.z, p.z, d.z, ref t0, ref t1);
        }

        static bool Slab(float min, float max, float p, float d, ref float t0, ref float t1)
        {
            if (d > -1e-9f && d < 1e-9f) return p >= min && p <= max;
            float inv = 1f / d;
            float a = (min - p) * inv, b = (max - p) * inv;
            if (a > b) { float tmp = a; a = b; b = tmp; }
            if (a > t0) t0 = a;
            if (b < t1) t1 = b;
            return t0 <= t1;
        }

        /// <summary>Segment p + d·t, t ∈ [0, 1] against a box: entry / exit parameters (slab method).</summary>
        static bool SegmentBox(Bounds box, Vector3 p, Vector3 d, out float t0, out float t1)
        {
            t0 = 0f; t1 = 1f;
            for (int i = 0; i < 3; i++)
            {
                if (Mathf.Abs(d[i]) < 1e-9f)
                {
                    if (p[i] < box.min[i] || p[i] > box.max[i]) return false;
                    continue;
                }
                float inv = 1f / d[i];
                float a = (box.min[i] - p[i]) * inv, b = (box.max[i] - p[i]) * inv;
                if (a > b) (a, b) = (b, a);
                t0 = Mathf.Max(t0, a);
                t1 = Mathf.Min(t1, b);
                if (t0 > t1) return false;
            }
            return true;
        }

        /// <summary>Where a ray from a point inside (or on) the box leaves it, and through which face.</summary>
        static bool ExitPoint(Bounds box, Vector3 p, Vector3 dir, out float t, out int axis, out int sign)
        {
            t = float.PositiveInfinity; axis = -1; sign = 0;
            for (int i = 0; i < 3; i++)
            {
                if (Mathf.Abs(dir[i]) < 1e-9f) continue;
                float plane = dir[i] > 0f ? box.max[i] : box.min[i];
                float ti = (plane - p[i]) / dir[i];
                if (ti < t) { t = Mathf.Max(ti, 0f); axis = i; sign = dir[i] > 0f ? 1 : -1; }
            }
            return axis >= 0;
        }

        /// <summary>The face a segment enters the box through: the face whose plane the entry point lies on, facing −d.</summary>
        static bool EntryFace(Bounds box, Vector3 entry, Vector3 d, out int axis, out int sign)
        {
            axis = -1; sign = 0;
            float best = float.PositiveInfinity;
            for (int i = 0; i < 3; i++)
            {
                if (Mathf.Abs(d[i]) < 1e-9f) continue;
                int s = d[i] > 0f ? -1 : 1; // entering against the direction
                float plane = s > 0 ? box.max[i] : box.min[i];
                float err = Mathf.Abs(entry[i] - plane);
                if (err < best) { best = err; axis = i; sign = s; }
            }
            return axis >= 0 && best < 1e-2f;
        }

        static bool ExitFace(Bounds box, Vector3 exit, Vector3 d, out int axis, out int sign)
        {
            axis = -1; sign = 0;
            float best = float.PositiveInfinity;
            for (int i = 0; i < 3; i++)
            {
                if (Mathf.Abs(d[i]) < 1e-9f) continue;
                int s = d[i] > 0f ? 1 : -1;
                float plane = s > 0 ? box.max[i] : box.min[i];
                float err = Mathf.Abs(exit[i] - plane);
                if (err < best) { best = err; axis = i; sign = s; }
            }
            return axis >= 0 && best < 1e-2f;
        }
    }
}
