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

        /// <summary>
        /// Ch6 P2 §7.1: the player's hands are full (the shoji lantern): <see cref="TryPush"/> moves nothing, so the box
        /// stops the player like a wall. Static, default false; whoever sets it clears it (<c>ShojiSystem</c>).
        /// </summary>
        public static bool PlayerPushBlocked { get; set; }
        /// <summary>Ch6 P2 §7.1: a push was refused because of <see cref="PlayerPushBlocked"/> (raised every refused step).</summary>
        public static event Action<MovableBody> PlayerPushRefused;

        [SerializeField] string id;
        [SerializeField] float size = 1f;
        [SerializeField] float slideSpeed = LevelLayout.DefaultSlideSpeed;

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
        /// Ch6 §2.4: horizontal slide velocity on ice (world, m/s; zero = not sliding). Set when a push ends with the
        /// footprint on ice (<see cref="TryPush"/>); cleared when the box hits anything, leaves the ice, lands off ice,
        /// enters stasis, is reset / nudged / loaded; carried through doors by the rigid map (<see cref="ArriveAt"/>).
        /// Undo snapshots carry it.
        /// </summary>
        public Vector3 SlideVelocity { get; private set; }
        /// <summary>Ch6 §2.4: the box is sliding on ice right now.</summary>
        public bool IsSliding => SlideVelocity != Vector3.zero;
        /// <summary>Ch6 §2.3 level <c>slideSpeed</c> (m/s), written by the generator on levels with ice floors.</summary>
        public float SlideSpeed => slideSpeed;
        /// <summary>Ch6 §2.4: any live box is sliding (stuck detection and checkpoints wait for it).</summary>
        public static bool AnySliding
        {
            get
            {
                foreach (MovableBody body in s_All)
                    if (body != null && body.IsSliding) return true;
                return false;
            }
        }
        /// <summary>
        /// Issue #74: any live box is sliding and <b>not</b> circling an ice loop. A box on a loop
        /// (<see cref="OnLoop"/>) is a settled state — the player can re-route it out with CONNECT — so checkpoints
        /// and the stuck hint wait only for off-loop slides.
        /// </summary>
        public static bool AnySlidingOffLoop
        {
            get
            {
                foreach (MovableBody body in s_All)
                    if (body != null && body.IsSliding && !body.OnLoop) return true;
                return false;
            }
        }
        /// <summary>
        /// Issue #74: the box is circling an ice loop — it crossed the same door sequence twice in a row at the same
        /// speed (<see cref="MovableBodyMath.FindLoopPeriod"/>), so it keeps going until something changes. Cleared by
        /// any connection change (the loop may be re-routed or sealed), a push, an obstacle, or the slide stopping.
        /// </summary>
        public bool OnLoop { get; private set; }
        /// <summary>The graph is only needed to find the containing room; the generator wires it.</summary>
        public RoomGraphManager Graph { get; set; }
        /// <summary>
        /// Ch6 P2 §8.0.4: the moving surface (platform) the box rests on after its last step; it carries the box by its
        /// <see cref="IMovingSurface.Travel"/> before each step. Null when airborne, on still ground, in stasis, or in
        /// levels without moving surfaces.
        /// </summary>
        public IMovingSurface GroundSurface => m_Surface;
        IMovingSurface m_Surface;
        Vector3 m_SurfaceMark;

        /// <summary>Raised on the step the body lands after being airborne.</summary>
        public event Action<MovableBody> Landed;
        /// <summary>SYS-06: raised on the first step the player's push actually moves the body.</summary>
        public event Action<MovableBody> PushStarted;
        /// <summary>SYS-06: raised when a push stops moving the body (the player let go or the box jammed).</summary>
        public event Action<MovableBody> PushStopped;
        /// <summary>Ch6 §2.4: raised when the box starts sliding on ice.</summary>
        public event Action<MovableBody> SlideStarted;
        /// <summary>Ch6 §2.4: raised when a slide ends (obstacle, off the ice, stasis, reset).</summary>
        public event Action<MovableBody> SlideStopped;

        BoxCollider m_Box;
        MovableBodyVisuals m_Visuals;
        ObjectTraversal m_Traversal;
        int m_NoCrossingFrame = -1;
        float m_PhaseUntil;
        float m_FallSpeed;
        int m_PushedFrame = -1;
        /// <summary>Ch6 §2.6: the push axis while <see cref="TryPush"/> tests door crossings (zero otherwise).</summary>
        Vector3 m_PushAxis;
        // Issue #74: ice-loop detection. Crossings of the current slide, the recognised lap and its entry state.
        const int MaxLoopHistory = 32;
        readonly List<MovableBodyMath.LoopCrossing> m_LoopHistory = new List<MovableBodyMath.LoopCrossing>();
        string m_LoopDoors;
        Vector3 m_LoopEntryPosition, m_LoopEntryVelocity;
        Quaternion m_LoopEntryRotation;
        RoomShell m_LoopEntryRoom;
        Vector3 m_InitialPosition;
        Quaternion m_InitialRotation;
        readonly RaycastHit[] m_Hits = new RaycastHit[16];
        static readonly List<IceSlideMath.Rect2> s_IceRects = new List<IceSlideMath.Rect2>();

        BoxCollider Box => m_Box != null ? m_Box : m_Box = GetComponent<BoxCollider>();

        /// <summary>Called by the level generator (edit mode): identity, size and the room graph.</summary>
        public void Configure(string objectId, float objectSize, RoomGraphManager graph)
        {
            id = objectId;
            size = objectSize;
            Graph = graph;
        }

        /// <summary>Ch6 §2.3: the level's slide speed (generator, edit mode; levels with ice floors only).</summary>
        public void ConfigureSlideSpeed(float speed) => slideSpeed = speed;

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
            if (Graph != null && Graph.Graph != null) Graph.Graph.ConnectionsChanged -= OnConnectionsChanged;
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
            CaptureAuthored();
            UpdateRoom();
            if (HomeRoom == null) HomeRoom = Room;
            // Issue #74: replace semantics can re-route or seal a loop door from anywhere; any link change ends OnLoop
            // (a loop that survives is recognised again at its next crossings).
            if (Graph != null && Graph.Graph != null) Graph.Graph.ConnectionsChanged += OnConnectionsChanged;
        }

        void OnConnectionsChanged(ConnectResult _)
        {
            if (OnLoop) SetOnLoop(false, "connect");
        }

        bool m_HasAuthored;
        Vector3 m_AuthoredPosition;
        Quaternion m_AuthoredRotation;

        void CaptureAuthored()
        {
            if (m_HasAuthored) return;
            m_HasAuthored = true;
            m_AuthoredPosition = m_InitialPosition = transform.position;
            m_AuthoredRotation = m_InitialRotation = transform.rotation;
        }

        /// <summary>
        /// Ch6 phase 2 §1.3.1 step 4: where Reset (and a zone reset of its new home zone) puts the body in this act:
        /// <paramref name="position"/> / <paramref name="rotation"/> (world), or the authored pose when
        /// <paramref name="useAuthored"/>. The home room follows. Call <see cref="ResetToInitial"/> to move it there.
        /// </summary>
        public void SetActInitialPose(bool useAuthored, Vector3 position, Quaternion rotation)
        {
            CaptureAuthored();
            if (Graph == null) Graph = FindAnyObjectByType<RoomGraphManager>();
            m_InitialPosition = useAuthored ? m_AuthoredPosition : position;
            m_InitialRotation = useAuthored ? m_AuthoredRotation : rotation;
            RoomShell home = Graph != null ? Graph.FindRoomContaining(m_InitialPosition) : null;
            if (home != null) HomeRoom = home;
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
            m_Surface = null;
            m_FallSpeed = 0f;
            IsGrounded = false;
            InStasis = false;
            StopSlide();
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
            if (m_Surface != null)
            {
                // Ch6 P2 §8.0.4: ride the platform rested on last step (the platform already checked the move is clear).
                Vector3 travel = m_Surface.Travel;
                Vector3 carried = travel - m_SurfaceMark;
                m_SurfaceMark = travel;
                if (carried != Vector3.zero)
                {
                    transform.position += carried;
                    Physics.SyncTransforms();
                }
            }
            UpdateRoom();
            if (Room == null) return;

            Vector3 down = Room.CellGravity.normalized;
            Vector3 start = transform.position;
            Vector3 center = start;
            bool wasGrounded = IsGrounded;
            Collider ground = null;

            if (wasGrounded)
            {
                // Stay grounded only while the floor is still within probe range; otherwise start falling from rest.
                IsGrounded = CastBox(center, down, SkinWidth + GroundProbeExtra, out RaycastHit stay)
                             && Mathf.Abs(Vector3.Dot(stay.normal, -down)) > 0.5f;
                if (IsGrounded)
                {
                    ground = stay.collider;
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
                    ground = hit.collider;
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

            // Ch6 P2 §8.0.4: what carries the box next step (only looked up while any moving surface exists).
            IMovingSurface surface = IsGrounded ? MovingSurfaces.Of(ground) : null;
            if (!ReferenceEquals(surface, m_Surface))
            {
                m_Surface = surface;
                m_SurfaceMark = surface != null ? surface.Travel : Vector3.zero;
            }

            // Ch6 §2.1: slide on ice (grounded) or keep the slide's horizontal speed while airborne.
            Vector3 slideFrom = center, slideDir = Vector3.zero;
            float slideWanted = 0f;
            bool slideEnds = false;
            if (IsSliding) center = SlideStep(center, down, dt, out slideDir, out slideWanted, out slideEnds);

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
                StopSlide();
            }
            else next = Traversal.HoldSide(Room, start, next); // Ch6 §3.4: never past a standing door untraversed
            // §2.1.1: anything that shortened the slide (wall, box, player, solid membrane, room clamp) stops it dead.
            if (IsSliding && slideWanted > 0f && (slideEnds || Vector3.Dot(next - slideFrom, slideDir) < slideWanted - 1e-4f))
                StopSlide();
            transform.position = next;
            Traversal.UpdateArming(next);
            if (IsGrounded && !wasGrounded) Landed?.Invoke(this);
            if (next != start && IsSliding) Physics.SyncTransforms();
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
            if (PlayerPushBlocked) { PlayerPushRefused?.Invoke(this); return 0f; } // Ch6 P2 §7.1: hands full
            if (IsSliding) return 0f; // Ch6 §2.1: a sliding box runs ahead on its own; the push does not add to it
            Vector3 origin = transform.position;
            Vector3 from = origin;
            float distance = MovableBodyMath.PushSpeed * dt;
            // Sweep from slightly above the resting pose: the body rests within PhysX's contact offset of the floor,
            // so a sweep from the resting pose reports the floor as an initial overlap and never moves. The lift is far
            // below any obstacle worth stopping at (the step-free rule still holds: a 0.02 m lip is not a step).
            Vector3 up = Room != null ? -Room.CellGravity.normalized : Vector3.up;
            // Door funnel (playtest 2026-12-07): a box pushed straight at a tight door (ch5 E4 ×½, 0.25 m a side) a
            // little off line is steered onto it instead of catching on the post.
            if (CrossingAllowed && Room != null)
            {
                Vector3 side = Traversal.Funnel(Room, from, axis, distance);
                float sideLength = side.magnitude;
                if (sideLength > 1e-5f && !CastBox(from + up * PushSweepLift, side / sideLength, sideLength, out _))
                    from += side;
            }
            float flat = distance;
            if (CastBox(from + up * PushSweepLift, axis, distance, out RaycastHit hit))
                flat = Mathf.Max(0f, hit.distance - SkinWidth);
            Vector3 target = from + axis * flat;
            if (flat < distance - 1e-4f && TryStepOver(from, up, axis, distance, flat, out Vector3 stepped))
                target = stepped;

            target = ClampToRoom(target, from, out string refused);
            if (refused != null) Traversal.ReportRefused(refused);
            float moved = Vector3.Dot(target - from, axis);
            bool traversed = false;
            Vector3 heldAt = target;
            m_PushAxis = axis; // ArriveAt: a push that ends on the far side's ice slides on there (§2.6)
            bool handled = CrossingAllowed && Traversal.TryCross(Room, from, target, out traversed, out heldAt);
            m_PushAxis = Vector3.zero;
            if (handled)
            {
                if (traversed) return Mathf.Max(0f, moved); // gone through the door (ArriveAt ended the push)
                target = heldAt;
                moved = Vector3.Dot(target - from, axis);
            }
            else
            {
                Vector3 held = Traversal.HoldSide(Room, from, target); // Ch6 §3.4
                if (held != target)
                {
                    target = held;
                    moved = Vector3.Dot(target - from, axis);
                }
            }
            if (moved <= 1e-5f)
            {
                if (from == origin) return 0f;
                target = from; // steered sideways only (door funnel): keep it, the next step goes through
                moved = 0f;
            }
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
            // Ch6 §2.1: a push that ends with the footprint on ice sets the box sliding along the push axis.
            if (slideSpeed > 0f && IceSurfaces.All.Count > 0 && Room != null)
            {
                Vector3 dir = IceSlideMath.SnapAxis(axis, Room.transform.rotation, up);
                if (dir != Vector3.zero && !Traversal.IsFreightRealignment(Room, target, dir)
                    && IceDistance(target, dir, up, float.PositiveInfinity) > 1e-4f)
                    StartSlide(dir * slideSpeed);
            }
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
            m_Surface = null;
            m_FallSpeed = 0f;
            StopSlide();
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
            m_Surface = null;
            m_FallSpeed = 0f;
            IsGrounded = false;
            InStasis = false;
            StopSlide();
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
            m_Surface = null; // re-found by the next step's ground probe (a restored platform may have snapped)
            m_FallSpeed = snapshot.FallSpeed;
            IsGrounded = snapshot.Grounded;
            LastLandingSpeed = snapshot.LandingSpeed;
            NudgeCount = snapshot.Nudges;
            LastNudge = snapshot.LastNudge;
            // Ch6 §2.5: Undo to "just pushed onto the ice" slides on from there.
            bool was = IsSliding;
            SlideVelocity = snapshot.SlideVelocity;
            ClearLoop("restore"); // Issue #74: loop detection starts over from the restored slide
            if (was && !IsSliding) SlideStopped?.Invoke(this);
            else if (!was && IsSliding) SlideStarted?.Invoke(this);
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
        internal void ArriveAt(RoomShell room, Vector3 position, bool keepFallSpeed, Quaternion map)
        {
            Room = room;
            transform.position = position;
            m_Surface = null;
            if (!keepFallSpeed) m_FallSpeed = 0f;
            // Ch6 §2.1.3 / §2.6: the slide (or the push that sent the box through) turns with the door's rigid map. A slide's
            // landing step decides whether it goes on; a push only starts one when the box arrives on ice.
            Vector3 carried = IsSliding ? SlideVelocity : m_PushAxis * slideSpeed;
            if (carried != Vector3.zero && (IsSliding || IceSurfaces.All.Count > 0))
            {
                Vector3 up = -room.CellGravity.normalized;
                Vector3 mapped = map * carried;
                Vector3 dir = IceSlideMath.SnapAxis(mapped, room.transform.rotation, up);
                if (dir == Vector3.zero) StopSlide();
                else if (IsSliding) SlideVelocity = dir * Vector3.ProjectOnPlane(mapped, up).magnitude;
                else if (IceDistance(position, dir, up, float.PositiveInfinity) > 1e-4f) StartSlide(dir * slideSpeed);
            }
            IsGrounded = false;
            if (IsBeingPushed) EndPush();
            Physics.SyncTransforms();
            Visuals.SetPhased(true);
            m_PhaseUntil = Time.time + ObjectTraversal.ArrivalPhaseSeconds;
        }

        void StartSlide(Vector3 velocity)
        {
            bool was = IsSliding;
            SlideVelocity = velocity;
            if (was) return;
            m_LoopHistory.Clear(); // Issue #74: a fresh slide starts the loop watch over
            Debug.Log($"{PlaytestLog.Prefix} slide box={id} on=1 room={(Room != null ? Room.RoomId : "-")} speed={velocity.magnitude:F2}");
            SlideStarted?.Invoke(this);
        }

        void StopSlide()
        {
            ClearLoop("stop"); // Issue #74: blocked, off the ice, stasis, reset, nudge, load — the loop ends here
            if (!IsSliding) return;
            SlideVelocity = Vector3.zero;
            Debug.Log($"{PlaytestLog.Prefix} slide box={id} on=0 room={(Room != null ? Room.RoomId : "-")}");
            SlideStopped?.Invoke(this);
        }

        // ------------------------------------------------------------------ Issue #74: ice loop

        /// <summary>
        /// ObjectTraversal reports every door the box goes through. While the box keeps sliding, the same lap of
        /// crossings twice in a row puts it <see cref="OnLoop"/>; a crossing that breaks the pattern ends it.
        /// </summary>
        internal void NoteDoorCrossing(string source, string target)
        {
            if (!IsSliding)
            {
                m_LoopHistory.Clear();
                return;
            }
            m_LoopHistory.Add(new MovableBodyMath.LoopCrossing(source, target, SlideVelocity.magnitude));
            if (m_LoopHistory.Count > MaxLoopHistory) m_LoopHistory.RemoveRange(0, m_LoopHistory.Count - MaxLoopHistory);
            int period = MovableBodyMath.FindLoopPeriod(m_LoopHistory);
            if (period <= 0)
            {
                if (OnLoop) SetOnLoop(false, "pattern");
                return;
            }
            // (Re)confirmed: the box just came out of the lap's last door — that is the loop's entry state.
            var lap = new MovableBodyMath.LoopCrossing[period];
            m_LoopHistory.CopyTo(m_LoopHistory.Count - period, lap, 0, period);
            m_LoopDoors = MovableBodyMath.FormatLoopDoors(lap);
            m_LoopEntryPosition = transform.position;
            m_LoopEntryRotation = transform.rotation;
            m_LoopEntryVelocity = SlideVelocity;
            m_LoopEntryRoom = Room;
            if (!OnLoop) SetOnLoop(true, null);
        }

        void SetOnLoop(bool value, string reason)
        {
            if (OnLoop == value) return;
            OnLoop = value;
            if (!value) m_LoopDoors = null;
            Debug.Log($"{PlaytestLog.Prefix} loop box={id} on={(value ? 1 : 0)}" +
                      (value ? $" doors={m_LoopDoors}" : $" reason={reason}"));
        }

        void ClearLoop(string reason)
        {
            m_LoopHistory.Clear();
            SetOnLoop(false, reason);
        }

        /// <summary>Issue #74: where a looping box re-enters its lap, for a checkpoint ("on loop L").</summary>
        public readonly struct LoopState
        {
            /// <summary>The lap's door pairs, "source&gt;target,source&gt;target".</summary>
            public readonly string Doors;
            public readonly Vector3 EntryPosition;
            public readonly Quaternion EntryRotation;
            /// <summary>The slide velocity that keeps the box on the loop.</summary>
            public readonly Vector3 EntryVelocity;
            public readonly string EntryRoomId;

            internal LoopState(string doors, Vector3 position, Quaternion rotation, Vector3 velocity, string roomId)
            {
                Doors = doors;
                EntryPosition = position;
                EntryRotation = rotation;
                EntryVelocity = velocity;
                EntryRoomId = roomId;
            }
        }

        /// <summary>The loop the box is circling (false when <see cref="OnLoop"/> is false).</summary>
        public bool TryGetLoopState(out LoopState state)
        {
            state = default;
            if (!OnLoop) return false;
            state = new LoopState(m_LoopDoors, m_LoopEntryPosition, m_LoopEntryRotation, m_LoopEntryVelocity,
                m_LoopEntryRoom != null ? m_LoopEntryRoom.RoomId : "");
            return true;
        }

        /// <summary>
        /// Issue #74 checkpoint load (<see cref="WorldSnapshot.Apply"/>): the box was saved circling a loop and
        /// <see cref="PlaceSaved"/> put it back at the loop's entry point. Resume the lap at the saved velocity and
        /// recognise the loop at once (the saved door pairs were validated against the restored graph).
        /// </summary>
        public void ResumeLoop(string doors, Vector3 velocity)
        {
            if (!MovableBodyMath.TryParseLoopDoors(doors, out (string source, string target)[] pairs) || pairs.Length == 0)
                return; // the snapshot validated them; defensive
            StartSlide(velocity);
            m_LoopHistory.Clear();
            for (int lap = 0; lap < 2; lap++) // two whole laps in order, as FindLoopPeriod expects
                foreach ((string source, string target) in pairs)
                    m_LoopHistory.Add(new MovableBodyMath.LoopCrossing(source, target, velocity.magnitude));
            m_LoopDoors = doors;
            m_LoopEntryPosition = transform.position;
            m_LoopEntryRotation = transform.rotation;
            m_LoopEntryVelocity = velocity;
            m_LoopEntryRoom = Room;
            SetOnLoop(true, null);
        }

        /// <summary>
        /// Ch6 §2.1 one slide step from <paramref name="center"/>. Grounded: along the slide axis up to the end of the ice
        /// (exactly "ice edge + box length", <see cref="IceSlideMath.DistanceOnIce"/>), stopped by the first obstacle
        /// (same lifted sweep and lip step-over as a push). Airborne: the horizontal speed is kept (§2.1.4) and only
        /// obstacles stop it. Returns the new centre; <paramref name="wanted"/> is the distance the step tried to cover
        /// (the caller stops the slide when the clamp / door shortened it) and <paramref name="ends"/> says the box
        /// reaches the end of the ice this step (and is supported there).
        /// </summary>
        Vector3 SlideStep(Vector3 center, Vector3 down, float dt, out Vector3 dir, out float wanted, out bool ends)
        {
            Vector3 up = -down;
            Vector3 v = Vector3.ProjectOnPlane(SlideVelocity, up);
            dir = Vector3.zero;
            wanted = 0f;
            ends = false;
            if (v.sqrMagnitude < 1e-8f)
            {
                StopSlide();
                return center;
            }
            float speed = v.magnitude;
            dir = v / speed;
            float distance = speed * dt;
            if (IsGrounded)
            {
                float onIce = IceDistance(center, dir, up, distance);
                if (onIce <= 1e-5f)
                {
                    StopSlide(); // §2.1.2 (also: landed off the ice)
                    return center;
                }
                // Off the end of the ice over a drop (no support there): keep the speed and fall (§2.1.4).
                if (onIce < distance - 1e-6f) ends = Supported(center + dir * onIce, down);
                distance = onIce;
            }
            wanted = distance;
            Vector3 lift = IsGrounded ? up * PushSweepLift : Vector3.zero;
            float flat = distance;
            if (CastBox(center + lift, dir, distance, out RaycastHit hit))
                flat = Mathf.Max(0f, hit.distance - SkinWidth);
            Vector3 target = center + dir * flat;
            if (IsGrounded && flat < distance - 1e-4f && TryStepOver(center, up, dir, distance, flat, out Vector3 stepped))
                target = stepped;
            return target;
        }

        /// <summary>
        /// Ch6 §2.1: how far (m, up to <paramref name="max"/>) the box at <paramref name="center"/> can slide along the
        /// slide-plane axis <paramref name="dir"/> with its footprint still on ice (live <see cref="IceSurfaces"/> lying
        /// in the plane of the box bottom and facing <paramref name="up"/>). 0 = not on ice.
        /// </summary>
        float IceDistance(Vector3 center, Vector3 dir, Vector3 up, float max)
        {
            float half = size * 0.5f;
            Vector3 bottom = center - up * half;
            Vector3 w = Vector3.Cross(up, dir);
            s_IceRects.Clear();
            foreach (IceSurface surface in IceSurfaces.All)
            {
                if (surface == null) continue;
                IceRect rect = surface.WorldRect;
                if (!rect.FacesUp(up) || Mathf.Abs(Vector3.Dot(bottom - rect.Center, rect.Normal)) > IceRect.PlaneTolerance) continue;
                s_IceRects.Add(IceSlideMath.Project(rect.Center, rect.Rotation, rect.HalfSize, bottom, dir, w));
            }
            return IceSlideMath.DistanceOnIce(Vector2.zero, new Vector2(half, half), Vector2.right, s_IceRects, max);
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
                    if (!InsideInterior(candidate) || Traversal.StandingDoorBlocks(Room, c, candidate)) break;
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
            StopSlide();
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
                if (StandingDoor.IsFilm(hit.collider)) continue; // Ch6 §3.4: ObjectTraversal holds boxes there, by side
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
