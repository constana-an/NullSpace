using System;
using System.Collections.Generic;
using NullSpace.Spatial;
using NullSpace.Puzzles;
using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>
    /// A capsule that must stay safe while a shell turns around it (the player; later movable objects).
    /// Plain data so the transaction can be validated without any player components.
    /// </summary>
    public readonly struct RotationOccupant
    {
        public readonly Vector3 Center;
        public readonly Vector3 Up;
        public readonly float Height;
        public readonly float Radius;
        /// <summary>Eye height above the feet; the safety band is judged at the eye (§1.5.2).</summary>
        public readonly float EyeHeight;
        /// <summary>
        /// Ch6 §2.5: horizontal speed (m/s) while standing on ice, else 0. Above
        /// <see cref="RoomRotationTransaction.PlayerSlideThreshold"/> the turn is refused (<see cref="RotationRejection.PlayerSliding"/>).
        /// </summary>
        public readonly float IceSlideSpeed;

        public RotationOccupant(Vector3 center, Vector3 up, float height, float radius, float eyeHeight, float iceSlideSpeed = 0f)
        {
            Center = center;
            Up = up.normalized;
            Height = height;
            Radius = radius;
            EyeHeight = eyeHeight;
            IceSlideSpeed = iceSlideSpeed;
        }

        public Vector3 Eye => Center + Up * (EyeHeight - Height * 0.5f);

        public void GetSegment(out Vector3 top, out Vector3 bottom)
        {
            float half = Mathf.Max(0f, Height * 0.5f - Radius);
            top = Center + Up * half;
            bottom = Center - Up * half;
        }
    }

    public enum RotationRejection
    {
        None,
        NotRotatable,
        AxisNotAllowed,
        InvalidDirection,
        /// <summary>The shell already has a transaction in flight.</summary>
        Busy,
        /// <summary>Scheme B: the occupant must be inside the room it turns.</summary>
        OccupantOutsideRoom,
        /// <summary>§1.5.2: eye farther than edge/2 − margin from the axis.</summary>
        OutsideSafetyBand,
        /// <summary>§1.5.1: standing in a door's trigger zone or on a hatch.</summary>
        InDoorway,
        /// <summary>§1.5.3: the shell's fixtures would overlap the occupant in the target pose.</summary>
        TargetPoseBlocked,
        /// <summary>SYS-12: the shell's fixtures would land inside a movable object (passenger) in the target pose.</summary>
        ObjectBlocked,
        /// <summary>Ch6 §2.5: a box in (or sliding towards) this room is still sliding on ice (check filled by W2).</summary>
        BodySliding,
        /// <summary>Ch6 §2.5: the occupant is sliding on ice faster than 0.2 m/s (check filled by W2p).</summary>
        PlayerSliding,
        /// <summary>Ch6 P2 §8.0.6: a moving platform of this room is not standing on its stop (moving or waiting halfway).</summary>
        PlatformMoving
    }

    public enum RotationTransactionState
    {
        Rejected,
        /// <summary>Validated; the shell is locked and still in its original pose.</summary>
        Validated,
        /// <summary>Shown at a partial angle; can still roll back.</summary>
        Animating,
        Committed,
        RolledBack
    }

    /// <summary>
    /// One ±90° ROTATE of a shell (GDD v1.1 §1.5 / §1.6), validate-then-commit:
    ///
    ///  1. <see cref="Begin"/> checks every rule against the current world (nothing moves). On failure it returns a
    ///     Rejected transaction and the shell is untouched.
    ///  2. On success the shell is locked (<see cref="RoomShell.ActiveTransaction"/>). <see cref="SetProgress"/> may
    ///     show intermediate angles for the animation.
    ///  3. <see cref="Commit"/> snaps to the exact target pose, updates the turn count and syncs physics in one step;
    ///     <see cref="Rollback"/> restores the exact original pose instead. If applying the target throws, the
    ///     original pose is restored before the exception propagates — the shell is never left half-updated.
    ///
    /// Occupants are never moved: the player and gravity keep their world pose (scheme B).
    ///
    /// SYS-12: every <see cref="IRotationPassenger"/> whose room is the shell is checked after the occupant rules
    /// (<see cref="RotationRejection.ObjectBlocked"/>, <see cref="BlockingPassenger"/>). A validated transaction puts
    /// those passengers in stasis at <see cref="Begin"/> and releases them on <see cref="Commit"/> or
    /// <see cref="Rollback"/> (including Commit's failure path), so they never feel the shell sweep past.
    /// </summary>
    public sealed class RoomRotationTransaction
    {
        /// <summary>Occupant capsules are shrunk by this for the target-pose check: a body resting on a surface
        /// (half a skin away) must not count as overlapping it.</summary>
        public const float OverlapTolerance = 0.015f;
        /// <summary>Door trigger zone reaches this far into the room from the opening (§1.5.1).</summary>
        public const float DoorwayInnerDepth = 0.8f;
        public const float DoorwayOuterDepth = 0.5f;

        static readonly Collider[] s_Overlaps = new Collider[32];
        static readonly List<IRotationPassenger> s_Passengers = new List<IRotationPassenger>();

        public RoomShell Room { get; }
        public RotationAxis Axis { get; }
        public int Direction { get; }
        public RotationTransactionState State { get; private set; }
        public RotationRejection Rejection { get; }

        public Vector3 FromPosition { get; }
        public Quaternion FromRotation { get; }
        public Vector3 TargetPosition { get; }
        public Quaternion TargetRotation { get; }
        public RoomPose TargetPose { get; }
        public int TargetQuarterTurns { get; }
        public float Progress { get; private set; }
        /// <summary>The passenger that caused <see cref="RotationRejection.ObjectBlocked"/>, else null.</summary>
        public IRotationPassenger BlockingPassenger { get; }
        /// <summary>Passengers this transaction put in stasis (empty once released).</summary>
        public IReadOnlyList<IRotationPassenger> Passengers => m_Passengers;

        readonly int m_FromTurns;
        readonly List<IRotationPassenger> m_Passengers = new List<IRotationPassenger>();

        public bool IsOpen => State == RotationTransactionState.Validated || State == RotationTransactionState.Animating;

        RoomRotationTransaction(RoomShell room, RotationAxis axis, int direction, RotationRejection rejection,
            IRotationPassenger blocker)
        {
            Room = room;
            Axis = axis;
            Direction = direction;
            Rejection = rejection;
            BlockingPassenger = blocker;
            State = rejection == RotationRejection.None ? RotationTransactionState.Validated : RotationTransactionState.Rejected;

            Transform t = room.transform;
            FromPosition = t.position;
            FromRotation = t.rotation;
            m_FromTurns = room.QuarterTurns;
            TargetPose = room.Pose.Turn(axis, direction);
            Predict(room, axis, direction, out Vector3 position, out Quaternion rotation);
            TargetPosition = position;
            TargetRotation = rotation;
            TargetQuarterTurns = room.Axes.Count > 1 ? -1
                : RoomRotationMath.WrapQuarterTurns(m_FromTurns + (direction > 0 ? 1 : -1));
        }

        /// <summary>The exact shell pose one quarter turn from now. Pure; used by the preview too.</summary>
        public static void Predict(RoomShell room, RotationAxis axis, int direction, out Vector3 position, out Quaternion rotation)
        {
            rotation = room.Axes.Count > 1 ? room.Pose.Turn(axis, direction).Rotation
                : RoomRotationMath.SnapToAxisAligned(RoomRotationMath.QuarterTurn(axis, direction) * room.transform.rotation);
            position = RoomRotationMath.RootPositionFor(room.PivotWorld, room.LocalPivot, rotation);
        }

        /// <summary>Validates without starting anything (for HUD hints). Same rules as <see cref="Begin"/>.</summary>
        public static RotationRejection Check(RoomShell room, RotationAxis axis, int direction,
            IReadOnlyList<RotationOccupant> occupants)
            => Check(room, axis, direction, occupants, out _);

        /// <summary>
        /// As <see cref="Check(RoomShell, RotationAxis, int, IReadOnlyList{RotationOccupant})"/>; on
        /// <see cref="RotationRejection.ObjectBlocked"/> <paramref name="blocker"/> is the first blocking passenger.
        /// Occupant rules come first (§1.5 order), then every passenger in the room (SYS-12).
        /// </summary>
        public static RotationRejection Check(RoomShell room, RotationAxis axis, int direction,
            IReadOnlyList<RotationOccupant> occupants, out IRotationPassenger blocker)
        {
            blocker = null;
            if (room == null || !room.IsRotatable) return RotationRejection.NotRotatable;
            bool allowed = false;
            foreach (RotationAxis candidate in room.Axes) if (candidate == axis) allowed = true;
            if (!allowed) return RotationRejection.AxisNotAllowed;
            if (direction != 1 && direction != -1) return RotationRejection.InvalidDirection;
            if (room.ActiveTransaction != null) return RotationRejection.Busy;

            Physics.SyncTransforms();
            Quaternion delta = RoomRotationMath.QuarterTurn(axis, direction);
            foreach (RotationOccupant occupant in occupants ?? Array.Empty<RotationOccupant>())
            {
                // Same order as §1.5's list, so the HUD names the first rule the player broke.
                if (!room.Contains(occupant.Center)) return RotationRejection.OccupantOutsideRoom;
                if (IsInDoorway(room, occupant)) return RotationRejection.InDoorway;
                if (!RoomRotationMath.IsInSafetyBand(occupant.Eye, room.PivotWorld, RoomRotationMath.AxisVector(axis), room.Edge, room.SafetyMargin))
                    return RotationRejection.OutsideSafetyBand;
                // Ch6 §2.5: after the safety band, before the target pose (P0: both hooks always pass).
                if (IsPlayerSliding(room, occupant)) return RotationRejection.PlayerSliding;
                if (IsBodySliding(room)) return RotationRejection.BodySliding;
                if (IsPlatformMoving(room)) return RotationRejection.PlatformMoving;
                if (IsTargetPoseBlocked(room, delta, occupant)) return RotationRejection.TargetPoseBlocked;
            }
            if ((occupants == null || occupants.Count == 0) && IsPlatformMoving(room)) return RotationRejection.PlatformMoving;

            s_Passengers.Clear();
            RotationPassengers.CollectIn(room, s_Passengers);
            foreach (IRotationPassenger passenger in s_Passengers)
            {
                if (!IsPassengerBlocked(room, delta, passenger)) continue;
                blocker = passenger;
                s_Passengers.Clear();
                return RotationRejection.ObjectBlocked;
            }
            s_Passengers.Clear();
            return RotationRejection.None;
        }

        /// <summary>
        /// Validates and, if allowed, locks the shell. Always returns a transaction; check <see cref="State"/> /
        /// <see cref="Rejection"/>. A rejected transaction holds no lock and changed nothing.
        /// </summary>
        public static RoomRotationTransaction Begin(RoomShell room, RotationAxis axis, int direction,
            IReadOnlyList<RotationOccupant> occupants = null)
        {
            if (room == null) throw new ArgumentNullException(nameof(room));
            RotationRejection rejection = Check(room, axis, direction, occupants, out IRotationPassenger blocker);
            var transaction = new RoomRotationTransaction(room, axis, direction, rejection, blocker);
            if (transaction.State == RotationTransactionState.Validated)
            {
                room.RaiseRotationStarting();
                room.ActiveTransaction = transaction;
                transaction.HoldPassengers();
            }
            return transaction;
        }

        /// <summary>Shows the shell at <paramref name="t"/> (0..1, already eased) of the turn. Visual only.</summary>
        public void SetProgress(float t)
        {
            RequireOpen(nameof(SetProgress));
            Progress = Mathf.Clamp01(t);
            RoomRotationMath.RotateAboutPivot(Room.PivotWorld, RoomRotationMath.PartialTurn(Axis, Direction, Progress),
                FromPosition, FromRotation, out Vector3 position, out Quaternion rotation);
            Room.transform.SetPositionAndRotation(position, rotation);
            State = RotationTransactionState.Animating;
        }

        public void Commit()
        {
            RequireOpen(nameof(Commit));
            try
            {
                Room.ApplyPose(TargetPosition, TargetRotation, TargetQuarterTurns);
                Physics.SyncTransforms();
            }
            catch
            {
                Restore();
                State = RotationTransactionState.RolledBack;
                Room.ActiveTransaction = null;
                ReleasePassengers();
                throw;
            }
            Progress = 1f;
            State = RotationTransactionState.Committed;
            Room.ActiveTransaction = null;
            ReleasePassengers();

            try
            {
                Room.RaiseRotated();
            }
            catch (Exception e)
            {
                // The rotation is complete and consistent; a broken listener must not undo it.
                Debug.LogException(e);
            }
        }

        public void Rollback()
        {
            RequireOpen(nameof(Rollback));
            Restore();
            Progress = 0f;
            State = RotationTransactionState.RolledBack;
            Room.ActiveTransaction = null;
            ReleasePassengers();
        }

        /// <summary>SYS-12: phase stasis for every passenger in the room (ones already in stasis are left alone).</summary>
        void HoldPassengers()
        {
            var inRoom = new List<IRotationPassenger>();
            RotationPassengers.CollectIn(Room, inRoom);
            foreach (IRotationPassenger passenger in inRoom)
            {
                if (passenger.InStasis) continue;
                try
                {
                    passenger.EnterStasis();
                    m_Passengers.Add(passenger);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            }
        }

        /// <summary>Gravity resumes after the shell is back in an exact pose; each passenger re-probes its ground.</summary>
        void ReleasePassengers()
        {
            foreach (IRotationPassenger passenger in m_Passengers)
            {
                if (passenger is UnityEngine.Object o && o == null) continue;
                try
                {
                    passenger.ExitStasis();
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            }
            m_Passengers.Clear();
        }

        void Restore()
        {
            Room.ApplyPose(FromPosition, FromRotation, m_FromTurns);
            Physics.SyncTransforms();
        }

        void RequireOpen(string operation)
        {
            if (!IsOpen)
                throw new InvalidOperationException($"Cannot {operation} a rotation transaction in state {State}.");
        }

        /// <summary>
        /// §1.5.1. Each opening's trigger zone is a box over the opening (grown by the capsule radius) from
        /// <see cref="DoorwayInnerDepth"/> inside the room to <see cref="DoorwayOuterDepth"/> outside. Sealed doors
        /// count too: a hatch you stand on is still a hatch. Ch5 (2026-11-24, user decision): both depths scale with the
        /// room's <see cref="RoomShell.ScaleFactor"/> like the opening and the wall do (1 for every room that does not
        /// scale): at ×½ the unscaled 0.8 m reached over the whole ledge in front of E2's / N4's small door.
        /// </summary>
        public static bool IsInDoorway(RoomShell room, RotationOccupant occupant)
        {
            occupant.GetSegment(out Vector3 top, out Vector3 bottom);
            foreach (DoorOpening door in room.Doors)
            {
                if (door.socket == null) continue;
                Transform s = door.socket;
                Vector3 center = door.Center;
                Vector3 half = new Vector3(door.width * 0.5f, door.height * 0.5f, 0f);
                // Socket origin is on the wall centre plane, forward points out: the inner face is at −t/2.
                float zMin = -0.5f * room.WallThickness - DoorwayInnerDepth * room.ScaleFactor;
                float zMax = DoorwayOuterDepth * room.ScaleFactor;

                for (int i = 0; i <= 4; i++)
                {
                    Vector3 p = Vector3.Lerp(bottom, top, i / 4f);
                    Vector3 local = new Vector3(
                        Vector3.Dot(p - center, s.right),
                        Vector3.Dot(p - center, s.up),
                        Vector3.Dot(p - center, s.forward));
                    float dx = Mathf.Max(0f, Mathf.Abs(local.x) - half.x);
                    float dy = Mathf.Max(0f, Mathf.Abs(local.y) - half.y);
                    float dz = Mathf.Max(0f, local.z - zMax, zMin - local.z);
                    if (dx * dx + dy * dy + dz * dz <= occupant.Radius * occupant.Radius) return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Ch6 §2.5 <see cref="RotationRejection.BodySliding"/>: a box in this room has a non-zero
        /// <c>MovableBody.SlideVelocity</c>, or is sliding towards an open door (in its own room, ahead of it, the box fitting the
        /// opening) whose other end is in this room.
        /// </summary>
        static bool IsBodySliding(RoomShell room)
        {
            foreach (MovableBody body in MovableBody.All)
            {
                if (body == null || !body.IsSliding) continue;
                if (body.Room == room) return true;
                if (body.Room == null || body.Graph == null) continue;
                // Sliding towards an open door of its room whose other end is in this room.
                Vector3 dir = body.SlideVelocity.normalized;
                foreach (DoorOpening door in body.Room.Doors)
                {
                    if (door.socket == null || !body.Traversal.IsOpen(door.socketId)) continue;
                    if (!ObjectTraversal.FacesBody(door.socketId, body.transform.position)) continue; // §3.4: its side's face
                    if (body.Graph.RoomOf(body.Graph.Graph.PartnerOf(door.socketId)) != room) continue;
                    DoorFrame frame = body.Room.GetDoorFrame(door.socketId);
                    if (Vector3.Dot(dir, frame.Normal) > 0.5f && Vector3.Dot(frame.Center - body.transform.position, frame.Normal) > 0f
                        && ObjectTraversal.Fits(frame, body.transform.position + frame.Normal * Vector3.Dot(frame.Center - body.transform.position, frame.Normal), body.Size))
                        return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Ch6 §2.5 <see cref="RotationRejection.PlayerSliding"/>: the occupant stands on ice with a horizontal speed
        /// above <see cref="PlayerSlideThreshold"/> (the motor's state, carried in <see cref="RotationOccupant.IceSlideSpeed"/>).
        /// </summary>
        /// <summary>Ch6 P2 §8.0.6 <see cref="RotationRejection.PlatformMoving"/>: a platform of this shell is off its stop.</summary>
        static bool IsPlatformMoving(RoomShell room)
        {
            foreach (MovingPlatform platform in MovingPlatform.All)
                if (platform != null && platform.IsMoving && platform.transform.IsChildOf(room.transform)) return true;
            return false;
        }

        static bool IsPlayerSliding(RoomShell room, RotationOccupant occupant)
        {
            return occupant.IceSlideSpeed > PlayerSlideThreshold;
        }

        /// <summary>Ch6 §2.5: an occupant on ice faster than this (m/s) blocks ROTATE.</summary>
        public const float PlayerSlideThreshold = 0.2f;

        /// <summary>
        /// §1.5.3. Turning the shell by Δ about the pivot is equivalent, for overlap, to turning the occupant by Δ⁻¹:
        /// so test the counter-rotated capsule against the shell's colliders where they are now. Nothing moves.
        /// </summary>
        static bool IsTargetPoseBlocked(RoomShell room, Quaternion delta, RotationOccupant occupant)
        {
            Quaternion inverse = Quaternion.Inverse(delta);
            occupant.GetSegment(out Vector3 top, out Vector3 bottom);
            Vector3 pivot = room.PivotWorld;
            Vector3 p1 = pivot + inverse * (top - pivot);
            Vector3 p2 = pivot + inverse * (bottom - pivot);
            float radius = Mathf.Max(0.01f, occupant.Radius - OverlapTolerance);

            int count = Physics.OverlapCapsuleNonAlloc(p1, p2, radius, s_Overlaps, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (room.OwnsCollider(s_Overlaps[i])) return true;
            }
            return false;
        }

        /// <summary>
        /// SYS-12, same Δ⁻¹ trick as <see cref="IsTargetPoseBlocked"/>: the passenger's box (shrunk by
        /// <see cref="OverlapTolerance"/> so a box resting on or against a surface does not count) is turned by Δ⁻¹
        /// about the pivot and tested against all of the shell's current collision.
        ///
        /// Which colliders can actually hit: rotatable rooms are cubes turning by 90° about their centre on an
        /// axis-aligned axis, which maps the interior cube onto itself and the slab region outside it onto itself.
        /// A passenger is clamped inside the interior, so floor/wall/ceiling slabs, membranes (wall centre plane)
        /// and hatch frames (flush with the slab) can never land in it. Only colliders reaching into the interior
        /// can: fixtures (tray bars, blocks — the design case) and the 5 cm inner lip of wall door frames, which
        /// would otherwise end up inside the box after the turn. Counting every shell collider (like the player
        /// rule) is therefore exact, and needs no name filter.
        /// </summary>
        static bool IsPassengerBlocked(RoomShell room, Quaternion delta, IRotationPassenger passenger)
        {
            Quaternion inverse = Quaternion.Inverse(delta);
            Vector3 pivot = room.PivotWorld;
            Vector3 center = pivot + inverse * (passenger.Center - pivot);
            Quaternion orientation = inverse * passenger.Orientation;
            Vector3 half = passenger.HalfExtents - Vector3.one * OverlapTolerance;
            half = Vector3.Max(half, Vector3.one * 0.005f);

            int count = Physics.OverlapBoxNonAlloc(center, half, s_Overlaps, orientation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (room.OwnsCollider(s_Overlaps[i])) return true;
            }
            return false;
        }
    }
}
