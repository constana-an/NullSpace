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
        TypeBlocked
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
                DoorFrame frame = room.GetDoorFrame(door.socketId);
                Vector3 n = frame.Normal;
                float before = Vector3.Dot(from - frame.Center, n);
                float after = Vector3.Dot(to - frame.Center, n);
                if (!(before < 0f && after >= 0f)) continue;
                float t = before / (before - after);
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
                return true;
            }
            return false;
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
