using System;
using System.Collections.Generic;
using NullSpace.Player;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>Why a box did not go through a door (Ch2 §2). <see cref="None"/> = it went through.</summary>
    public enum ObjectTraversalRejection
    {
        None,
        /// <summary>The target's exit box is occupied (room geometry, another box or the player).</summary>
        ExitBlocked,
        /// <summary>The box is larger than min(maxObjectSize) of the two ends.</summary>
        TooLarge,
        /// <summary>One end is PlayerOnly.</summary>
        TypeBlocked,
        /// <summary>The incoming crate is too far off centre for a narrower ice chute.</summary>
        Misaligned
    }

    /// <summary>
    /// Chapter 2 object traversal (Documentation/Architecture/Ch2_ObjectTraversal_Design.md §2): one per
    /// <see cref="MovableBody"/> (<see cref="MovableBody.Traversal"/>).
    ///
    /// A door is <b>open for this box</b> (<see cref="IsOpen"/>) when it is connected and powered at both ends
    /// (<see cref="RoomGraph.IsTraversable"/>), <see cref="PassRules.CanPass"/> allows a box of this size, the door is
    /// armed for this box and not on hold after a blocked exit. For an open door the room clamp is relaxed into the
    /// door's tunnel (only while the whole box fits inside the opening rectangle, i.e. |lateral| ≤ half opening − half
    /// box; otherwise the frame stops it) and its membrane collider is ignored by the box's casts. When the box centre's
    /// step segment crosses the door's centre plane inside the opening, the box is mapped through the rigid door map
    /// (<see cref="DoorTraversalSolver.RigidPoint"/>), clamped into the target's exit box and handed to the target room;
    /// it then falls in that room's gravity. A blocked exit puts the door on hold for this box for
    /// <see cref="RetryInterval"/> s (it stays where it was, flashes red and plays Reject). The target door is disarmed
    /// for this box until its bounding box is more than <see cref="RearmMargin"/> outside the opening.
    /// </summary>
    public sealed class ObjectTraversal
    {
        /// <summary>Re-arm once the box's bounds are this far from the opening rectangle (§2).</summary>
        public const float RearmMargin = 0.5f;
        /// <summary>A blocked exit holds the door shut for this box this long; refusals flash at most this often.</summary>
        public const float RetryInterval = 1.0f;
        /// <summary>The exit box is shrunk by this on every side before the overlap test (as for the player).</summary>
        public const float ExitBoxShrink = 0.05f;
        /// <summary>Seconds the box renders "phased" after it comes out of a door.</summary>
        public const float ArrivalPhaseSeconds = 0.25f;
        /// <summary>Ch2 auto-nudge: shifts are multiples of this (grid-aligned).</summary>
        public const float NudgeStep = 0.25f;
        /// <summary>Ch2 auto-nudge: largest shift; a box that needs more blocks the player's exit as before.</summary>
        public const float MaxNudge = 1.5f;
        const float FitTolerance = 1e-3f;
        const float ExitSkin = 0.01f;

        /// <summary>(box, source socket, target socket) after a box went through.</summary>
        public static event Action<MovableBody, string, string> Traversed;
        /// <summary>(box, source socket, target socket or null, reason) when a box was refused.</summary>
        public static event Action<MovableBody, string, string, ObjectTraversalRejection> Rejected;

        static readonly Collider[] s_Overlaps = new Collider[32];

        readonly MovableBody m_Body;
        readonly HashSet<string> m_Disarmed = new HashSet<string>();
        readonly Dictionary<string, float> m_HeldUntil = new Dictionary<string, float>();
        readonly Dictionary<string, float> m_NextRefusal = new Dictionary<string, float>();
        readonly List<string> m_Scratch = new List<string>();
        SpatialFeedbackAudio m_Audio;
        bool m_AudioSearched;

        public ObjectTraversal(MovableBody body) => m_Body = body;

        /// <summary>Number of doors this box went through.</summary>
        public int TraversalCount { get; private set; }
        public string LastSource { get; private set; }
        public string LastTarget { get; private set; }
        /// <summary>Most recent refusal (<see cref="ObjectTraversalRejection.None"/> if never refused).</summary>
        public ObjectTraversalRejection LastRejection { get; private set; }
        /// <summary>Sockets this box just came out of (§2 per-box re-arming).</summary>
        public IReadOnlyCollection<string> Disarmed => m_Disarmed;
        public bool IsArmed(string socketId) => !m_Disarmed.Contains(socketId);
        /// <summary>A blocked exit keeps the door shut for this box until the hold expires.</summary>
        public bool IsHeld(string socketId) => m_HeldUntil.TryGetValue(socketId, out float until) && Time.time < until;

        RoomGraph Graph => m_Body.Graph != null ? m_Body.Graph.Graph : null;

        /// <summary>The level enables object traversal (<see cref="RoomGraphManager.ObjectTraversalEnabled"/>). When false
        /// nothing here changes how a box moves (SYS-15).</summary>
        public bool Enabled => m_Body.Graph != null && m_Body.Graph.Graph != null && m_Body.Graph.ObjectTraversalEnabled;

        /// <summary>
        /// The pass rule for this box at <paramref name="socketId"/> (both ends, §0.3). <see cref="PassBlock.None"/> for a
        /// sealed or unknown socket (those are closed for other reasons).
        /// </summary>
        public PassBlock PassBlockAt(string socketId)
        {
            RoomGraph g = Graph;
            return g == null ? PassBlock.None : g.PassBlockAt(socketId, BodyClass.Object, m_Body.Size);
        }

        /// <summary>Is <paramref name="socketId"/> a doorway for this box right now? (see the class summary)</summary>
        public bool IsOpen(string socketId)
        {
            RoomGraph g = Graph;
            if (g == null || socketId == null || !m_Body.Graph.IsTraversable(socketId)) return false;
            if (g.IsPhysical(socketId)) return true;
            if (!Enabled) return false;
            if (!IsArmed(socketId) || IsHeld(socketId)) return false;
            return g.PassBlockAt(socketId, BodyClass.Object, m_Body.Size) == PassBlock.None;
        }

        /// <summary>Reset Puzzle: forget arming, holds and refusal cooldowns.</summary>
        public void Clear()
        {
            m_Disarmed.Clear();
            m_HeldUntil.Clear();
            m_NextRefusal.Clear();
        }

        /// <summary>Door funnel (playtest 2026-12-07, ch5 E4 ×½): only doors whose side margin for this box is below this.</summary>
        public const float FunnelTightMargin = 0.35f;
        /// <summary>Door funnel: the box centre must be within this of the door plane (plus half the box).</summary>
        public const float FunnelReach = 1.0f;
        /// <summary>Door funnel: largest overlap with a post that is still steered (beyond it the push is plainly off line).</summary>
        public const float FunnelCapture = 0.3f;
        /// <summary>Door funnel: sideways steer per metre pushed (a soft chamfer, not a snap).</summary>
        public const float FunnelRate = 0.75f;
        /// <summary>Door funnel: the box is steered until it clears each post by this much.</summary>
        public const float FunnelClear = 0.05f;

        /// <summary>
        /// Door funnel, pure maths: the signed sideways shift (along the door's right) for one push step of
        /// <paramref name="distance"/> towards a door. <paramref name="lateral"/> = box centre along the door's right
        /// from the opening centre, <paramref name="depth"/> = along the door normal (negative = still inside),
        /// <paramref name="facing"/> = dot(push axis, door normal). Zero unless the push is straight at a tight door,
        /// the box is close, and it overlaps a post by at most <see cref="FunnelCapture"/>.
        /// </summary>
        public static float FunnelShift(float lateral, float depth, float facing, float width, float size, float distance)
        {
            float half = size * 0.5f;
            float margin = width * 0.5f - half;
            if (margin <= 0f || margin >= FunnelTightMargin) return 0f;
            if (facing < 0.95f || depth >= 0f || depth < -(FunnelReach + half)) return 0f;
            float off = Mathf.Abs(lateral);
            float goal = Mathf.Max(0f, margin - FunnelClear);
            if (off <= goal || off > margin + FunnelCapture) return 0f;
            return -Mathf.Sign(lateral) * Mathf.Min(off - goal, FunnelRate * distance);
        }

        /// <summary>Door funnel: the sideways shift for a push of <paramref name="distance"/> along <paramref name="axis"/>
        /// from <paramref name="from"/> (zero when no open tight door is just ahead).</summary>
        public Vector3 Funnel(RoomShell room, Vector3 from, Vector3 axis, float distance)
        {
            RoomGraph g = Graph;
            if (g == null || room == null) return Vector3.zero;
            foreach (DoorOpening door in room.Doors)
            {
                if (door.socket == null || !IsOpen(door.socketId)) continue;
                DoorFrame frame = room.GetDoorFrame(door.socketId);
                Vector3 d = from - frame.Center;
                if (Mathf.Abs(Vector3.Dot(d, frame.Up)) > frame.Height * 0.5f - m_Body.Size * 0.5f + FitTolerance) continue;
                float shift = FunnelShift(Vector3.Dot(d, frame.Right), Vector3.Dot(d, frame.Normal),
                    Vector3.Dot(axis, frame.Normal), frame.Width, m_Body.Size, distance);
                if (shift != 0f) return frame.Right * shift;
            }
            return Vector3.zero;
        }

        /// <summary>The whole box fits inside the opening rectangle of <paramref name="door"/> at <paramref name="center"/>.</summary>
        public static bool Fits(in DoorFrame door, Vector3 center, float size)
        {
            Vector3 d = center - door.Center;
            float half = size * 0.5f;
            return Mathf.Abs(Vector3.Dot(d, door.Right)) <= door.Width * 0.5f - half + FitTolerance
                   && Mathf.Abs(Vector3.Dot(d, door.Up)) <= door.Height * 0.5f - half + FitTolerance;
        }

        /// <summary>
        /// The room interior clamp (SYS-15) with door tunnels: along the axis of a door the box fits, an open door
        /// relaxes the limit through the wall; a closed one holds the box where it already is (never snapping a box that
        /// is part-way into a doorway back into the player pushing it). <paramref name="refused"/> is a traversable door
        /// whose pass rule stopped this step (for the flash), else null. Returns <paramref name="center"/> unchanged when
        /// nothing clamps.
        /// </summary>
        public Vector3 Clamp(RoomShell room, Vector3 center, Vector3 from, out string refused)
        {
            Vector3 inside = ClampInterior(room, center, from, out refused);
            return StandingDoor.All.Count == 0 ? inside : ClampStanding(room, inside, from, ref refused);
        }

        // ---- Ch6 §3.4 standing doors, box side (W3b) ----
        // A box centre passes a standing door's centre plane only by being traversed (TryCross), so its side is simply the
        // side its centre is on: nothing is stored, and an arrival, Reset, saved load, Undo or nudge needs no update. The film
        // colliders are no use here: they follow the player's side, and a connected film has none even when it is closed to
        // this box (pass rule, re-arming, blocked exit). Boxes ignore them (MovableBody.CastBox) and are held by geometry.

        /// <summary>Centre's closest distance to the plane while its side's face is closed: half a box + film + skin.</summary>
        const float StandingFilmGap = GreyboxRoomSolver.StandingMembraneThickness + ExitSkin;
        /// <summary>An uncrossed centre stays at least this far on its own side of the plane.</summary>
        const float StandingPlaneGap = 1e-3f;

        /// <summary>The side of <paramref name="door"/> a box centred at <paramref name="center"/> is on.</summary>
        public static StandingDoorFace SideOf(StandingDoor door, Vector3 center) =>
            StandingDoorSide.Of(door.Plane.SignedDistance(center));

        /// <summary>False only for the face of a standing door on the other side of it from <paramref name="center"/>.</summary>
        public static bool FacesBody(string socketId, Vector3 center) =>
            !StandingDoor.TryFind(socketId, out StandingDoor door, out StandingDoorFace face) || SideOf(door, center) == face;

        /// <summary>
        /// The face on the box's side (judged at <paramref name="from"/>) closed to it: the box stops at that film, whatever
        /// the far face is. A box already reaching into the opening stays where it is and may only move out. An open face:
        /// no limit here (<see cref="TryCross"/>, then <see cref="HoldSide"/>).
        /// </summary>
        Vector3 ClampStanding(RoomShell room, Vector3 center, Vector3 from, ref string refused)
        {
            float half = m_Body.Size * 0.5f;
            foreach (StandingDoor door in StandingDoor.All)
            {
                if (door == null || door.Room != room) continue;
                StandingDoorPlane plane = door.Plane;
                if (!plane.WithinOpening(center, half)) continue; // beside the posts or above the lintel
                float start = plane.SignedDistance(from);
                StandingDoorFace side = StandingDoorSide.Of(start);
                string near = door.SocketOf(side);
                if (IsOpen(near)) continue;
                float sign = side == StandingDoorFace.Front ? 1f : -1f;
                float limit = Mathf.Min(half + StandingFilmGap, Mathf.Max(sign * start, StandingPlaneGap));
                float depth = sign * plane.SignedDistance(center);
                if (depth >= limit - 1e-5f) continue;
                RoomGraph g = Graph;
                if (g != null && g.IsTraversable(near) && PassBlockAt(near) != PassBlock.None) refused = near;
                center += plane.FrontNormal * (sign * (limit - depth));
            }
            return center;
        }

        /// <summary>
        /// After <see cref="TryCross"/> did not take the step: the centre may not pass a standing door's plane through its
        /// opening (a frame in which crossings are not judged would otherwise let it out on the other side).
        /// </summary>
        public Vector3 HoldSide(RoomShell room, Vector3 from, Vector3 to)
        {
            if (StandingDoor.All.Count == 0) return to;
            float half = m_Body.Size * 0.5f;
            foreach (StandingDoor door in StandingDoor.All)
            {
                if (door == null || door.Room != room) continue;
                StandingDoorPlane plane = door.Plane;
                float start = plane.SignedDistance(from), end = plane.SignedDistance(to);
                float sign = start >= 0f ? 1f : -1f;
                if (sign * end >= StandingPlaneGap) continue;
                float t = Mathf.Abs(start - end) > 1e-6f ? Mathf.Clamp01(start / (start - end)) : 0f;
                if (!plane.WithinOpening(Vector3.Lerp(from, to, t), half)) continue;
                to += plane.FrontNormal * (sign * StandingPlaneGap - end);
            }
            return to;
        }

        /// <summary>A nudge from <paramref name="from"/> to <paramref name="to"/> would enter a closed face or pass a standing door.</summary>
        public bool StandingDoorBlocks(RoomShell room, Vector3 from, Vector3 to)
        {
            if (StandingDoor.All.Count == 0) return false;
            string refused = null;
            return (ClampStanding(room, to, from, ref refused) - to).sqrMagnitude > 1e-8f
                   || (HoldSide(room, from, to) - to).sqrMagnitude > 1e-8f;
        }

        Vector3 ClampInterior(RoomShell room, Vector3 center, Vector3 from, out string refused)
        {
            refused = null;
            float half = m_Body.Size * 0.5f;
            Vector3 interior = room.Size * 0.5f - Vector3.one * half;
            Vector3 max = interior, min = -interior;
            Transform shell = room.transform;
            // Ch5: InteriorOffset is in world metres along the shell's axes (a scaled room's local frame is not).
            Vector3 local = room.InteriorOffset(center);
            Vector3 fromLocal = room.InteriorOffset(from);
            RoomGraph g = Graph;

            if (g != null)
            {
                foreach (DoorOpening door in room.Doors)
                {
                    if (door.socket == null || (!Enabled && !g.IsPhysical(door.socketId))) continue;
                    // A standing door is not in a wall: it has no tunnel and must not relax the room's bounds.
                    if (StandingDoor.TryFind(door.socketId, out _, out _)) continue;
                    DoorFrame frame = room.GetDoorFrame(door.socketId);
                    if (!Fits(frame, center, m_Body.Size)) continue;
                    Vector3 n = shell.InverseTransformDirection(frame.Normal);
                    int k = Axis(n);
                    float sign = Mathf.Sign(n[k]);
                    float limit;
                    if (IsOpen(door.socketId))
                    {
                        limit = room.Size[k] * 0.5f + room.WallThickness + half;
                    }
                    else
                    {
                        limit = Mathf.Max(interior[k], sign * fromLocal[k]);
                        if (sign * local[k] > limit + 1e-5f && g.IsTraversable(door.socketId)
                            && PassBlockAt(door.socketId) != PassBlock.None)
                            refused = door.socketId;
                    }
                    if (sign > 0f) max[k] = Mathf.Max(max[k], limit);
                    else min[k] = Mathf.Min(min[k], -limit);
                }
            }

            Vector3 clamped = new Vector3(
                Mathf.Clamp(local.x, min.x, max.x),
                Mathf.Clamp(local.y, min.y, max.y),
                Mathf.Clamp(local.z, min.z, max.z));
            // Inside: the point untouched (the round trip through a rotated shell is not exact; Issues #29).
            if (clamped.x == local.x && clamped.y == local.y && clamped.z == local.z) return center;
            // Clamped: move only by the correction, so the untouched axes keep their world value (a full round trip
            // drifts a box resting on a boundary of a rotated room by ~1e-6 m per step, centimetres per minute).
            return center + room.InteriorVectorToWorld(clamped - local);
        }

        /// <summary>Flash + Reject + event for a door whose pass rule stopped the box (at most once per
        /// <see cref="RetryInterval"/> per door).</summary>
        public void ReportRefused(string socketId)
        {
            if (socketId == null) return;
            PassBlock why = PassBlockAt(socketId);
            if (why == PassBlock.None) return;
            if (m_NextRefusal.TryGetValue(socketId, out float next) && Time.time < next) return;
            m_NextRefusal[socketId] = Time.time + RetryInterval;
            Refuse(socketId, Graph?.PartnerOf(socketId),
                why == PassBlock.TooLarge ? ObjectTraversalRejection.TooLarge : ObjectTraversalRejection.TypeBlocked);
        }

        /// <summary>
        /// Checks the step <paramref name="from"/> → <paramref name="to"/> of the box centre against every open door of
        /// <paramref name="room"/>. Returns true when a door handled it: either the box went through (it has already
        /// been moved by <see cref="MovableBody.ArriveAt"/>) or the exit was blocked (<paramref name="heldAt"/> is
        /// where the box must stay). Returns false when no door was crossed.
        /// </summary>
        public bool TryCross(RoomShell room, Vector3 from, Vector3 to, out bool traversed, out Vector3 heldAt)
        {
            traversed = false;
            heldAt = to;
            RoomGraph g = Graph;
            if (!Enabled || room == null) return false;
            foreach (DoorOpening door in room.Doors)
            {
                if (door.socket == null || g.IsPhysical(door.socketId) || !IsOpen(door.socketId)) continue;
                if (!FacesBody(door.socketId, from)) continue; // Ch6 §3.4: only the face on the box's own side
                DoorFrame frame = room.GetDoorFrame(door.socketId);
                Vector3 n = frame.Normal;
                float before = Vector3.Dot(from - frame.Center, n);
                float after = Vector3.Dot(to - frame.Center, n);
                // Ch6 §3.4: HoldSide keeps an uncrossed centre StandingPlaneGap short of a standing door's plane, so a
                // step that ends inside that band (moving towards the plane) is a crossing too. Otherwise the hold
                // shortened the step and stopped a sliding box dead in the doorway (~2% of slides; robot, 2026-12-04).
                float slack = StandingDoor.TryFind(door.socketId, out _, out _) ? StandingPlaneGap : 0f;
                if (!(before < 0f && after >= -slack && after > before)) continue;
                float t = Mathf.Clamp01(before / (before - after));
                if (!Fits(frame, Vector3.Lerp(from, to, t), m_Body.Size)) continue;

                string partner = g.PartnerOf(door.socketId);
                RoomShell targetRoom = m_Body.Graph.RoomOf(partner);
                if (targetRoom == null) continue;
                DoorFrame target = targetRoom.GetDoorFrame(partner);

                if (IsExitBlocked(targetRoom, target))
                {
                    m_HeldUntil[door.socketId] = Time.time + RetryInterval;
                    Refuse(door.socketId, partner, ObjectTraversalRejection.ExitBlocked);
                    heldAt = from;
                    return true;
                }

                Vector3 arrival = ExitPosition(frame, target, to, m_Body.Size);
                // HALL-2 feeds a 1.2 m chute narrower than the doorway. Catch small errors at
                // the mouth; leave a badly aligned crate in the hall, where it can still be nudged
                // sideways. Never drop it past the door into the narrow pocket behind the traveller.
                if (m_Body.Graph.Layout?.levelId == "Level_C6_SnowInn"
                    && door.socketId == "Socket_HALL_02" && partner == "Socket_YARD_W")
                {
                    float lateral = Vector3.Dot(arrival - target.InnerCenter, target.Right);
                    if (Mathf.Abs(lateral) > .30f)
                    {
                        if (!m_NextRefusal.TryGetValue(door.socketId, out float next) || Time.time >= next)
                        {
                            m_NextRefusal[door.socketId] = Time.time + RetryInterval;
                            Refuse(door.socketId, partner, ObjectTraversalRejection.Misaligned);
                        }
                        heldAt = from;
                        return true;
                    }
                    arrival -= lateral * target.Right;
                }
                bool compatible = DoorTraversalSolver.IsCompatible(frame, target);
                m_Disarmed.Add(partner);
                // Ch6 §2.1.3: a sliding box keeps its slide, turned by the same rigid map as its position.
                m_Body.ArriveAt(targetRoom, arrival, compatible, DoorTraversalSolver.RigidRotation(frame, target));
                TraversalCount++;
                LastSource = door.socketId;
                LastTarget = partner;
                traversed = true;
                heldAt = arrival;
                Traversed?.Invoke(m_Body, door.socketId, partner);
                m_Body.NoteDoorCrossing(door.socketId, partner); // Issue #74: ice-loop watch
                return true;
            }
            return false;
        }

        // The ice rail only meters lateral correction after this specific doorway has refused the crate.
        // A sideways nudge can then stop at the centreline instead of skating across the whole chute.
        public bool IsFreightRealignment(RoomShell room, Vector3 center, Vector3 direction)
        {
            const string source = "Socket_HALL_02", target = "Socket_YARD_W";
            if (LastRejection != ObjectTraversalRejection.Misaligned || room == null
                || room.RoomId != "Room_HALL" || m_Body.Graph.Layout?.levelId != "Level_C6_SnowInn"
                || Graph?.PartnerOf(source) != target)
                return false;
            DoorFrame frame = room.GetDoorFrame(source);
            return Mathf.Abs(Vector3.Dot(center - frame.Center, frame.Normal)) <= 1.0f
                && Mathf.Abs(Vector3.Dot(direction, frame.Normal)) < .1f;
        }

        /// <summary>
        /// §2 landing point: the rigid map of the box centre, clamped into the target's exit box (2.2 × 2.2 × 1.0 m
        /// inside the target door) so the whole box is inside the opening laterally and inside the room in depth.
        /// Pure maths (EditMode-testable).
        /// </summary>
        public static Vector3 ExitPosition(in DoorFrame source, in DoorFrame target, Vector3 center, float size)
        {
            float half = size * 0.5f;
            Vector3 mapped = DoorTraversalSolver.RigidPoint(source, target, center);
            Vector3 inner = target.InnerCenter;
            Vector3 inward = -target.Normal;
            Vector3 d = mapped - inner;
            float a = Mathf.Clamp(Vector3.Dot(d, target.Right), -Mathf.Max(0f, target.Width * 0.5f - half),
                Mathf.Max(0f, target.Width * 0.5f - half));
            float b = Mathf.Clamp(Vector3.Dot(d, target.Up), -Mathf.Max(0f, target.Height * 0.5f - half),
                Mathf.Max(0f, target.Height * 0.5f - half));
            float minDepth = half + ExitSkin;
            float depth = Mathf.Clamp(Vector3.Dot(d, inward), minDepth,
                Mathf.Max(minDepth, DoorTraversalSolver.ExitBoxDepth - half));
            return inner + target.Right * a + target.Up * b + inward * depth;
        }

        /// <summary>Per-box re-arming (§2): call every step with the box centre.</summary>
        public void UpdateArming(Vector3 center)
        {
            if (m_Disarmed.Count == 0 || m_Body.Graph == null) return;
            float half = m_Body.Size * 0.5f;
            m_Scratch.Clear();
            foreach (string id in m_Disarmed)
            {
                RoomShell room = m_Body.Graph.RoomOf(id);
                if (room == null) { m_Scratch.Add(id); continue; }
                float distance = DoorTraversalSolver.DistanceToOpening(room.GetDoorFrame(id), center, center) - half;
                if (distance > RearmMargin) m_Scratch.Add(id);
            }
            foreach (string id in m_Scratch) m_Disarmed.Remove(id);
        }

        bool IsExitBlocked(RoomShell room, in DoorFrame target)
        {
            DoorTraversalSolver.GetExitBox(target, out Vector3 center, out Vector3 halfExtents, out Quaternion rotation);
            Vector3 half = Vector3.Max(halfExtents - Vector3.one * ExitBoxShrink, Vector3.one * 0.01f);
            int count = Physics.OverlapBoxNonAlloc(center, half, s_Overlaps, rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider c = s_Overlaps[i];
                if (c == null || c.transform.IsChildOf(m_Body.transform)) continue;
                if (room.OwnsCollider(c)) return true;
                if (c.GetComponentInParent<MovableBody>() != null) return true;
                if (c.GetComponentInParent<PlayerMotor>() != null) return true;
            }
            return false;
        }

        void Refuse(string socketId, string partner, ObjectTraversalRejection reason)
        {
            LastRejection = reason;
            m_Body.Visuals.FlashBlocked();
            if (!m_AudioSearched)
            {
                m_Audio = UnityEngine.Object.FindAnyObjectByType<SpatialFeedbackAudio>();
                m_AudioSearched = true;
            }
            if (m_Audio != null) m_Audio.Play(SpatialCue.Reject);
            Rejected?.Invoke(m_Body, socketId, partner, reason);
        }

        static int Axis(Vector3 v)
        {
            float x = Mathf.Abs(v.x), y = Mathf.Abs(v.y), z = Mathf.Abs(v.z);
            return x >= y && x >= z ? 0 : y >= z ? 1 : 2;
        }
    }
}
