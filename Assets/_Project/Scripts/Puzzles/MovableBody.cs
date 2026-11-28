using System;
using System.Collections.Generic;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// A movable object (SYS-10, S7B Phase 2A): a kinematic box the player can push (SYS-11) and stand on. It falls
    /// along its room's CellGravity — never rotating or tipping — slides on the push axis at <see cref="MovableBodyMath.PushSpeed"/>,
    /// stops at any obstacle (no step-up) and is clamped to its room's interior, which is also what keeps it from
    /// ever crossing a door membrane (SYS-15: membranes are always solid to objects).
    ///
    /// SYS-12: the body is an <see cref="IRotationPassenger"/>. The rotation transaction checks it against the shell in
    /// the target pose (ObjectBlocked) and drives EnterStasis/ExitStasis: while the shell turns the body holds its
    /// world pose with no gravity or collision steps and renders "phased" (<see cref="MovableBodyVisuals"/>).
    /// Reset Puzzle returns it to its authored pose via <see cref="ResetToInitial"/>.
    /// </summary>
    [RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
    [DefaultExecutionOrder(10)] // after the player's motor (0): pushes land before this body's own fall step
    public class MovableBody : MonoBehaviour, IScalePassenger
    {
        const float MaxFrameDelta = 0.1f;
        const float MaxSubStep = 1f / 60f;
        const float SkinWidth = 0.01f;
        const float GroundProbeExtra = 0.05f;
        const float PushSweepLift = 0.02f;
        /// <summary>Tallest lip a pushed box slides over (door-frame edges, 0.05 m). Steps (0.3 m) still block.</summary>
        public const float MaxStepOver = 0.1f;

        static readonly List<MovableBody> s_All = new List<MovableBody>();
        /// <summary>Every live MovableBody (SYS-16 Reset iterates this).</summary>
        public static IReadOnlyList<MovableBody> All => s_All;

        [SerializeField] string id;
        [SerializeField] float size = 1f;

        public string Id => id;
        /// <summary>Cube edge length in metres (world).</summary>
        public float Size => size;
        /// <summary>The room the body's centre is currently inside (re-probed every step).</summary>
        public RoomShell Room { get; private set; }
        public bool IsGrounded { get; private set; }
        public bool InStasis { get; private set; }
        /// <summary>SYS-06: the player's push is moving the body right now (audio feedback).</summary>
        public bool IsBeingPushed { get; private set; }
        /// <summary>SYS-06: the body's speed from the most recent pushed step (m/s).</summary>
        public float PushSpeed { get; private set; }
        /// <summary>SYS-06: the fall speed the body landed with last (m/s; 0 if it never fell).</summary>
        public float LastLandingSpeed { get; private set; }
        /// <summary>
        /// Ch6 §2.4: horizontal slide velocity on ice (world, m/s). P0: read-only slot, always zero; W2 sets and clears it
        /// (push onto ice, stop on obstacle / off ice, stasis, reset). Undo snapshots carry it.
        /// </summary>
        public Vector3 SlideVelocity { get; private set; }
        /// <summary>The graph is only needed to find the containing room; the generator wires it.</summary>
        public RoomGraphManager Graph { get; set; }

        /// <summary>Raised on the step the body lands after being airborne.</summary>
        public event Action<MovableBody> Landed;
        /// <summary>SYS-06: raised on the first step the player's push actually moves the body.</summary>
        public event Action<MovableBody> PushStarted;
        /// <summary>SYS-06: raised when a push stops moving the body (the player let go or the box jammed).</summary>
        public event Action<MovableBody> PushStopped;

        BoxCollider m_Box;
        MovableBodyVisuals m_Visuals;
        ObjectTraversal m_Traversal;
        int m_NoCrossingFrame = -1;
        float m_PhaseUntil;
        float m_FallSpeed;
        int m_PushedFrame = -1;
        Vector3 m_InitialPosition;
        Quaternion m_InitialRotation;
        readonly RaycastHit[] m_Hits = new RaycastHit[16];

        BoxCollider Box => m_Box != null ? m_Box : m_Box = GetComponent<BoxCollider>();

        /// <summary>Called by the level generator (edit mode): identity, size and the room graph.</summary>
        public void Configure(string objectId, float objectSize, RoomGraphManager graph)
        {
            id = objectId;
            size = objectSize;
            Graph = graph;
        }

        /// <summary>SYS-12 flash / phase rendering (added at runtime if the scene object has none).</summary>
        public MovableBodyVisuals Visuals
        {
            get
            {
                if (m_Visuals == null && !TryGetComponent(out m_Visuals))
                    m_Visuals = gameObject.AddComponent<MovableBodyVisuals>();
                return m_Visuals;
            }
        }

        /// <summary>Ch2 auto-nudge: times this body was moved out of a player's exit box.</summary>
        public int NudgeCount { get; private set; }
        /// <summary>Ch2 auto-nudge: world displacement of the last nudge (zero if never nudged).</summary>
        public Vector3 LastNudge { get; private set; }

        /// <summary>Ch2: door traversal state of this body (per-box arming, holds, counts).</summary>
        public ObjectTraversal Traversal => m_Traversal ??= new ObjectTraversal(this);

        /// <summary>Ch2: the last step may test door crossings (not in the frame a rotation released the body).</summary>
        bool CrossingAllowed => Time.frameCount > m_NoCrossingFrame;

        void Awake()
        {
            var body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.None;
            _ = Visuals;
        }

        void OnEnable()
        {
            s_All.Add(this);
            RotationPassengers.Register(this);
        }

        void OnDisable()
        {
            s_All.Remove(this);
            RotationPassengers.Unregister(this);
        }

        // IRotationPassenger (SYS-12): the box in world space.
        Vector3 IRotationPassenger.Center => transform.position;
        Quaternion IRotationPassenger.Orientation => transform.rotation;
        Vector3 IRotationPassenger.HalfExtents => Vector3.one * (size * 0.5f);
        void IRotationPassenger.ShowRotationBlocked() => Visuals.FlashBlocked();
        // IScalePassenger (Ch5 §1.1.6): carried by its base point while a room scales.
        void IScalePassenger.PlaceCarried(Vector3 center) => transform.position = center;
        bool IScalePassenger.OwnsCollider(Collider collider) => collider != null && collider.transform.IsChildOf(transform);
        void IScalePassenger.ShowScaleBlocked() => Visuals.FlashBlocked();

        void Start()
        {
            if (Graph == null) Graph = FindAnyObjectByType<RoomGraphManager>();
            m_InitialPosition = transform.position;
            m_InitialRotation = transform.rotation;
            UpdateRoom();
            HomeRoom = Room;
        }

        /// <summary>Ch4 §0.2: the room the body started in; its zone is the body's "home" zone (zone reset sends it back).</summary>
        public RoomShell HomeRoom { get; private set; }
        /// <summary>Authored pose (world), where <see cref="ResetToInitial"/> puts the body.</summary>
        public Vector3 InitialPosition => m_InitialPosition;
        public Quaternion InitialRotation => m_InitialRotation;

        /// <summary>
        /// Ch4 §1 checkpoint load: puts the body at a saved world pose inside <paramref name="room"/>, at rest; the next
        /// step re-probes the ground. Like <see cref="ResetToInitial"/> otherwise (stasis, push, traversal holds cleared).
        /// </summary>
        public void PlaceSaved(Vector3 position, Quaternion rotation, RoomShell room)
        {
            transform.SetPositionAndRotation(position, rotation);
            if (room != null) Room = room;
            m_FallSpeed = 0f;
            IsGrounded = false;
            InStasis = false;
            if (IsBeingPushed) EndPush();
            m_PhaseUntil = 0f;
            m_NoCrossingFrame = Time.frameCount;
            Visuals.SetPhased(false);
            Traversal.Clear();
            Physics.SyncTransforms();
        }

        void Update()
        {
            if (m_PhaseUntil > 0f && Time.time >= m_PhaseUntil)
            {
                m_PhaseUntil = 0f;
                if (!InStasis) Visuals.SetPhased(false);
            }
            if (InStasis) return;
            float dt = Mathf.Min(Time.deltaTime, MaxFrameDelta);
            int steps = Mathf.Max(1, Mathf.CeilToInt(dt / MaxSubStep));
            for (int i = 0; i < steps; i++)
                Simulate(dt / steps);
        }

        public void Simulate(float dt)
        {
            if (dt <= 0f || InStasis) return;
            UpdateRoom();
            if (Room == null) return;

            Vector3 down = Room.CellGravity.normalized;
            Vector3 start = transform.position;
            Vector3 center = start;
            bool wasGrounded = IsGrounded;

            if (wasGrounded)
            {
                // Stay grounded only while the floor is still within probe range; otherwise start falling from rest.
                IsGrounded = CastBox(center, down, SkinWidth + GroundProbeExtra, out RaycastHit stay)
                             && Mathf.Abs(Vector3.Dot(stay.normal, -down)) > 0.5f;
                if (IsGrounded)
                {
                    m_FallSpeed = 0f;
                    center += down * Mathf.Max(0f, stay.distance - SkinWidth);
                }
                else if (Traversal.Enabled && RestsOnBoundary(center, down, start))
                {
                    // Ch2: nothing below but a membrane that is closed to this box (open hatch it may not pass).
                    IsGrounded = true;
                    m_FallSpeed = 0f;
                }
            }
            else
            {
                m_FallSpeed = MovableBodyMath.StepFallSpeed(m_FallSpeed, dt);
                float distance = m_FallSpeed * dt;
                if (CastBox(center, down, distance + SkinWidth, out RaycastHit hit))
                {
                    LastLandingSpeed = m_FallSpeed;
                    center += down * Mathf.Max(0f, hit.distance - SkinWidth);
                    m_FallSpeed = 0f;
                    IsGrounded = true;
                }
                else
                {
                    center += down * distance;
                    // Ch2: the clamp stopped the fall (a hatch closed to this box): landed on its membrane.
                    Vector3 held = ClampToRoom(center, start, out _);
                    if (Traversal.Enabled && Vector3.Dot(center - held, down) > 1e-4f)
                    {
                        LastLandingSpeed = m_FallSpeed;
                        m_FallSpeed = 0f;
                        IsGrounded = true;
                    }
                }
            }

            Vector3 next = ClampToRoom(center, start, out _);
            if (CrossingAllowed && Traversal.TryCross(Room, start, next, out bool traversed, out Vector3 heldAt))
            {
                if (traversed)
                {
                    // ArriveAt moved the body into the target room; it falls there from the next step on.
                    Traversal.UpdateArming(transform.position);
                    if (IsBeingPushed && Time.frameCount > m_PushedFrame) EndPush();
                    return;
                }
                next = heldAt; // exit blocked: stay in front of the door
                m_FallSpeed = 0f;
            }
            transform.position = next;
            Traversal.UpdateArming(next);
            if (IsGrounded && !wasGrounded) Landed?.Invoke(this);
            // SYS-06: the motor pushes before this body's Update each frame; a frame without a push ends the push.
            if (IsBeingPushed && Time.frameCount > m_PushedFrame) EndPush();
        }

        /// <summary>
        /// SYS-11: slides the body along <paramref name="axis"/> (unit, perpendicular to gravity) at
        /// <see cref="MovableBodyMath.PushSpeed"/> for <paramref name="dt"/> seconds, stopping at the first obstacle
        /// and at the room's interior bounds (no step-up, no pulling). Returns the distance actually moved.
        /// </summary>
        public float TryPush(Vector3 axis, float dt)
        {
            if (InStasis || !IsGrounded || dt <= 0f || axis.sqrMagnitude < 1e-6f) return 0f;
            Vector3 from = transform.position;
            float distance = MovableBodyMath.PushSpeed * dt;
            // Sweep from slightly above the resting pose: the body rests within PhysX's contact offset of the floor,
            // so a sweep from the resting pose reports the floor as an initial overlap and never moves. The lift is far
            // below any obstacle worth stopping at (the step-free rule still holds: a 0.02 m lip is not a step).
            Vector3 up = Room != null ? -Room.CellGravity.normalized : Vector3.up;
            float flat = distance;
            if (CastBox(from + up * PushSweepLift, axis, distance, out RaycastHit hit))
                flat = Mathf.Max(0f, hit.distance - SkinWidth);
            Vector3 target = from + axis * flat;
            if (flat < distance - 1e-4f && TryStepOver(from, up, axis, distance, flat, out Vector3 stepped))
                target = stepped;

            target = ClampToRoom(target, from, out string refused);
            if (refused != null) Traversal.ReportRefused(refused);
            float moved = Vector3.Dot(target - from, axis);
            if (CrossingAllowed && Traversal.TryCross(Room, from, target, out bool traversed, out Vector3 heldAt))
            {
                if (traversed) return Mathf.Max(0f, moved); // gone through the door (ArriveAt ended the push)
                target = heldAt;
                moved = Vector3.Dot(target - from, axis);
            }
            if (moved <= 1e-5f) return 0f;
            transform.position = target;
            // autoSyncTransforms is off: without this the collider lags the transform until the next physics step.
            Physics.SyncTransforms();
            if (!IsBeingPushed)
            {
                IsBeingPushed = true;
                PushStarted?.Invoke(this);
            }
            PushSpeed = moved / dt;
            m_PushedFrame = Time.frameCount;
            return moved;
        }

        void EndPush()
        {
            IsBeingPushed = false;
            PushSpeed = 0f;
            PushStopped?.Invoke(this);
        }

        /// <summary>
        /// Lips up to <see cref="MaxStepOver"/> (door-frame edges that become floor after a ROTATE) do not stop a box;
        /// real steps (0.3 m) and the 0.6 m ridge still do (SYS-11). Sweeps again from above the lip and settles the
        /// box onto whatever is below.
        /// </summary>
        bool TryStepOver(Vector3 from, Vector3 up, Vector3 axis, float distance, float flat, out Vector3 result)
        {
            result = default;
            float rise = MaxStepOver + PushSweepLift;
            if (CastBox(from, up, rise, out _)) return false; // no headroom
            Vector3 high = from + up * rise;
            float ahead = distance;
            if (CastBox(high, axis, distance, out RaycastHit block))
                ahead = Mathf.Max(0f, block.distance - SkinWidth);
            if (ahead <= flat + 1e-4f) return false; // blocked just as much up there: a real obstacle
            Vector3 over = high + axis * ahead;
            if (!CastBox(over, -up, rise + SkinWidth, out RaycastHit ground) || Vector3.Dot(ground.normal, up) < 0.7f)
                return false;
            result = over - up * Mathf.Max(0f, ground.distance - SkinWidth);
            return true;
        }

        /// <summary>Phase stasis (SYS-12): no gravity, no collision, world pose unchanged.</summary>
        public void EnterStasis()
        {
            InStasis = true;
            m_FallSpeed = 0f;
            if (IsBeingPushed) EndPush();
            Visuals.SetPhased(true);
        }

        /// <summary>Leaves stasis and re-probes the ground under the (possibly rotated) room.</summary>
        public void ExitStasis()
        {
            if (!InStasis) return;
            InStasis = false;
            m_NoCrossingFrame = Time.frameCount; // Ch2 §2: door crossings are judged again from the next frame
            m_PhaseUntil = 0f;
            m_FallSpeed = 0f;
            IsGrounded = false;
            Visuals.SetPhased(false);
        }

        /// <summary>SYS-16 Reset Puzzle: authored pose, at rest; the next step re-probes the ground.</summary>
        public void ResetToInitial()
        {
            transform.SetPositionAndRotation(m_InitialPosition, m_InitialRotation);
            m_FallSpeed = 0f;
            IsGrounded = false;
            InStasis = false;
            if (IsBeingPushed) EndPush();
            m_PhaseUntil = 0f;
            Visuals.SetPhased(false);
            Traversal.Clear();
            // Ch2 §2: the box may be in another room now; Reset runs after the shells are back in pose, so the
            // authored position is inside its initial room again.
            RoomShell initialRoom = Graph != null ? Graph.FindRoomContaining(transform.position) : null;
            if (initialRoom != null) Room = initialRoom;
            Physics.SyncTransforms();
        }

        /// <summary>Undo preserves the kinematic fall velocity and containing room; traversal holds are cleared.</summary>
        public readonly struct Snapshot
        {
            internal readonly Vector3 Position, LastNudge, SlideVelocity;
            internal readonly Quaternion Rotation;
            internal readonly RoomShell Room;
            internal readonly float FallSpeed, LandingSpeed;
            internal readonly bool Grounded;
            internal readonly int Nudges;
            internal Snapshot(MovableBody body)
            {
                Position = body.transform.position; Rotation = body.transform.rotation; Room = body.Room;
                FallSpeed = body.m_FallSpeed; Grounded = body.IsGrounded; LandingSpeed = body.LastLandingSpeed;
                Nudges = body.NudgeCount; LastNudge = body.LastNudge;
                SlideVelocity = body.SlideVelocity;
            }
        }

        public Snapshot TakeSnapshot() => new Snapshot(this);

        public void RestoreSnapshot(Snapshot snapshot)
        {
            transform.SetPositionAndRotation(snapshot.Position, snapshot.Rotation);
            Room = snapshot.Room;
            m_FallSpeed = snapshot.FallSpeed;
            IsGrounded = snapshot.Grounded;
            LastLandingSpeed = snapshot.LandingSpeed;
            NudgeCount = snapshot.Nudges;
            LastNudge = snapshot.LastNudge;
            SlideVelocity = snapshot.SlideVelocity; // Ch6 §2.5 (P0: always zero)
            InStasis = false;
            if (IsBeingPushed) EndPush();
            m_PhaseUntil = 0f;
            m_NoCrossingFrame = Time.frameCount;
            Visuals.SetPhased(false);
            Traversal.Clear();
        }

        /// <summary>
        /// Ch2 §2: called by <see cref="ObjectTraversal"/> when the box comes out of a door: placed in the target
        /// room's exit box, at rest (or still falling when the map kept gravity), shown phased for a moment.
        /// </summary>
        internal void ArriveAt(RoomShell room, Vector3 position, bool keepFallSpeed)
        {
            Room = room;
            transform.position = position;
            if (!keepFallSpeed) m_FallSpeed = 0f;
            IsGrounded = false;
            if (IsBeingPushed) EndPush();
            Physics.SyncTransforms();
            Visuals.SetPhased(true);
            m_PhaseUntil = Time.time + ObjectTraversal.ArrivalPhaseSeconds;
        }

        void UpdateRoom()
        {
            if (Graph == null) return;
            RoomShell room = Graph.FindRoomContaining(transform.position);
            // A shell in the middle of a turn is tilted: its box sweeps through the rooms around it (Level_C4_School:
            // the lecture cube under 304). A body outside it must not be claimed by it and clamped into it.
            if (room != null && room != Room && (room.ActiveTransaction != null || room.ActiveScale != null)) return; // Ch5: or mid-scale
            if (room != null) Room = room;
        }

        /// <summary>
        /// SYS-15: the body's box stays inside its room's interior, except into the tunnel of a door that is open for it
        /// (Ch2, <see cref="ObjectTraversal.Clamp"/>). <paramref name="from"/> is where the step started.
        /// </summary>
        Vector3 ClampToRoom(Vector3 center, Vector3 from, out string refused)
        {
            refused = null;
            if (Room == null) return center;
            return Traversal.Clamp(Room, center, from, out refused);
        }

        /// <summary>Ch2: the room clamp (not a collider) is what holds the box up — e.g. over a hatch closed to it.</summary>
        bool RestsOnBoundary(Vector3 center, Vector3 down, Vector3 from)
        {
            Vector3 probe = center + down * (SkinWidth + GroundProbeExtra);
            Vector3 held = ClampToRoom(probe, from, out _);
            return Vector3.Dot(probe - held, down) > 1e-4f;
        }

        /// <summary>
        /// Ch2 auto-nudge (lead ruling 2026-11-07): where this body would go to clear the player's exit box of
        /// <paramref name="exitDoor"/> (box <paramref name="exitCenter"/> / <paramref name="exitHalfExtents"/> /
        /// <paramref name="exitRotation"/>, before the 0.05 m shrink). Direction: the door's inward normal in the plane
        /// ⟂ gravity (wall doors); for hatches (no horizontal inward) the door's up, −up, right, −right in that order.
        /// Shift: the smallest multiple of <see cref="ObjectTraversal.NudgeStep"/> that clears the shrunk exit box, up to
        /// <see cref="ObjectTraversal.MaxNudge"/>. A candidate needs a free swept path (walls, other boxes, the player,
        /// fixtures — the same casts as a push), must stay inside the room interior, and a grounded body must still be
        /// supported there (so never over an open hatch); an airborne body keeps falling. Nothing moves.
        /// </summary>
        public bool TryPlanNudge(in DoorFrame exitDoor, Vector3 exitCenter, Vector3 exitHalfExtents, Quaternion exitRotation,
            out Vector3 target)
        {
            target = transform.position;
            if (Room == null || InStasis) return false;
            Vector3 down = Room.CellGravity.normalized;
            Vector3 up = -down;
            Vector3 c = transform.position;
            float half = size * 0.5f;

            Vector3 inward = Vector3.ProjectOnPlane(-exitDoor.Normal, down);
            Vector3 u = Vector3.ProjectOnPlane(exitDoor.Up, down), r = Vector3.ProjectOnPlane(exitDoor.Right, down);
            Vector3[] directions = inward.sqrMagnitude > 0.25f
                ? new[] { inward.normalized }
                : new[] { u.normalized, -u.normalized, r.normalized, -r.normalized };

            foreach (Vector3 dir in directions)
            {
                if (dir.sqrMagnitude < 0.5f) continue;
                float reach = Vector3.Dot(exitCenter - c, dir);
                for (int i = 0; i < 3; i++)
                {
                    Vector3 axis = exitRotation * (i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward);
                    reach += Mathf.Abs(Vector3.Dot(axis, dir))
                             * Mathf.Max(0.01f, exitHalfExtents[i] - ObjectTraversal.ExitBoxShrink);
                }
                float minShift = reach + half + 0.01f;
                if (minShift <= 0f) return true; // already clear along this direction
                for (float d = Mathf.Ceil(minShift / ObjectTraversal.NudgeStep - 1e-4f) * ObjectTraversal.NudgeStep;
                     d <= ObjectTraversal.MaxNudge + 1e-4f; d += ObjectTraversal.NudgeStep)
                {
                    // Lifted like a push sweep: a resting box is within contact offset of the floor.
                    Vector3 lift = IsGrounded ? up * PushSweepLift : Vector3.zero;
                    if (CastBox(c + lift, dir, d, out _)) break; // the path is blocked; farther is blocked too
                    Vector3 candidate = c + dir * d;
                    if (!InsideInterior(candidate)) break;
                    if (IsGrounded && !Supported(candidate, down)) continue;
                    target = candidate;
                    return true;
                }
            }
            return false;
        }

        /// <summary>Ch2 auto-nudge: move to a target from <see cref="TryPlanNudge"/> (shown phased for a moment).</summary>
        public void ApplyNudge(Vector3 target)
        {
            LastNudge = target - transform.position;
            transform.position = target;
            if (IsBeingPushed) EndPush();
            Physics.SyncTransforms();
            NudgeCount++;
            Visuals.SetPhased(true);
            m_PhaseUntil = Time.time + ObjectTraversal.ArrivalPhaseSeconds;
            Traversal.UpdateArming(target);
        }

        /// <summary>Ch2 auto-nudge: undo <see cref="ApplyNudge"/> when a later box of the same exit could not move.</summary>
        internal void UndoNudge(Vector3 previous)
        {
            transform.position = previous;
            Physics.SyncTransforms();
            NudgeCount--;
            LastNudge = Vector3.zero;
        }

        bool InsideInterior(Vector3 center)
        {
            Vector3 limit = Room.Size * 0.5f - Vector3.one * (size * 0.5f) + Vector3.one * 1e-4f;
            Vector3 local = Room.InteriorOffset(center);
            return Mathf.Abs(local.x) <= limit.x && Mathf.Abs(local.y) <= limit.y && Mathf.Abs(local.z) <= limit.z;
        }

        bool Supported(Vector3 center, Vector3 down)
        {
            if (CastBox(center, down, SkinWidth + GroundProbeExtra, out RaycastHit hit) && Mathf.Abs(Vector3.Dot(hit.normal, -down)) > 0.5f)
                return true;
            return Traversal.Enabled && RestsOnBoundary(center, down, center);
        }

        /// <summary>
        /// Casts the box shrunk by half the skin width (mirrors PlayerMotor.CastCapsule: a merely touching surface
        /// is never an initial overlap, which Unity would report in every direction).
        /// </summary>
        bool CastBox(Vector3 center, Vector3 direction, float distance, out RaycastHit closest)
        {
            Vector3 half = Vector3.one * (size * 0.5f - SkinWidth * 0.5f);
            int count = Physics.BoxCastNonAlloc(center, half, direction, m_Hits, transform.rotation,
                distance + SkinWidth, ~0, QueryTriggerInteraction.Ignore);

            closest = default;
            float best = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = m_Hits[i];
                if (hit.collider == Box || hit.distance >= best) continue;
                if (IsOpenMembrane(hit.collider)) continue; // Ch2: a door open for this box is not a wall
                best = hit.distance;
                closest = hit;
            }
            return best < float.PositiveInfinity;
        }

        bool IsOpenMembrane(Collider collider)
        {
            if (Graph == null) return false;
            string socketId = Graph.MembraneSocketOf(collider);
            return socketId != null && Traversal.IsOpen(socketId);
        }
    }
}
