using System;
using System.Collections.Generic;
using NullSpace.Rooms;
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
    public class MovableBody : MonoBehaviour, IRotationPassenger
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

        void Start()
        {
            if (Graph == null) Graph = FindAnyObjectByType<RoomGraphManager>();
            m_InitialPosition = transform.position;
            m_InitialRotation = transform.rotation;
            UpdateRoom();
        }

        void Update()
        {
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
            Vector3 center = transform.position;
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
                }
            }

            transform.position = ClampToRoom(center);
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

            target = ClampToRoom(target);
            float moved = Vector3.Dot(target - from, axis);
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
            Visuals.SetPhased(false);
            UpdateRoom();
            Physics.SyncTransforms();
        }

        void UpdateRoom()
        {
            if (Graph == null) return;
            RoomShell room = Graph.FindRoomContaining(transform.position);
            if (room != null) Room = room;
        }

        /// <summary>SYS-15: the body's box may never leave its room's interior (membranes are always solid to it).</summary>
        Vector3 ClampToRoom(Vector3 center)
        {
            if (Room == null) return center;
            float half = size * 0.5f;
            Vector3 halfExtents = Room.Size * 0.5f - Vector3.one * half;
            Vector3 local = Room.transform.InverseTransformPoint(center) - Room.LocalPivot;
            Vector3 clamped = new Vector3(
                Mathf.Clamp(local.x, -halfExtents.x, halfExtents.x),
                Mathf.Clamp(local.y, -halfExtents.y, halfExtents.y),
                Mathf.Clamp(local.z, -halfExtents.z, halfExtents.z));
            return Room.transform.TransformPoint(clamped + Room.LocalPivot);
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
                best = hit.distance;
                closest = hit;
            }
            return best < float.PositiveInfinity;
        }
    }
}
