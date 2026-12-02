using System;
using NullSpace.Puzzles;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Player
{
    /// <summary>
    /// Custom kinematic first-person motor (GDD 7.8). Every query is made relative to the body's current up,
    /// so the same code walks on floors, walls or ceilings once PlayerGravity changes.
    ///
    /// Conventions:
    ///  - The transform origin is the capsule centre; the capsule axis is transform.up.
    ///  - The body re-aligns its up toward PlayerGravity.Up at <see cref="PlayerTuning.upAlignSpeed"/>.
    ///  - Movement is collide-and-slide with CapsuleCasts; our own collider is skipped by reference, so no layer setup
    ///    is required. The kinematic Rigidbody only exists so trigger volumes (door traversal, Sprint 5) can fire.
    ///
    /// Does not read input (PlayerInputController sets <see cref="MoveInput"/>) and does not decide door rules.
    ///
    /// Stasis (GDD v1.1 §1.5, while a room rotates around the player): no velocity, gravity or collision, the body
    /// keeps its world pose. Looking around still works (PlayerCamera turns the body). On exit the motor re-probes
    /// the ground, so the player stands on, or falls to, whatever surface the room put under them.
    /// </summary>
    [RequireComponent(typeof(CapsuleCollider), typeof(Rigidbody), typeof(PlayerGravity))]
    public class PlayerMotor : MonoBehaviour
    {
        const float MaxFrameDelta = 0.1f;
        const float MaxSubStep = 1f / 60f;
        const int MaxSlideIterations = 4;
        const int MaxDepenetrationIterations = 3;
        const float GroundProbeExtra = 0.05f;
        const float RisingSpeedThreshold = 0.01f;
        const float EdgeProbeHeight = 0.05f;
        const float EdgeProbeInset = 0.02f;

        [SerializeField] PlayerTuning tuning;

        public PlayerTuning Tuning { get => tuning; set => tuning = value; }

        /// <summary>Planar move intent in body space: x = strafe, y = forward. Magnitude is clamped to 1.</summary>
        public Vector2 MoveInput { get; set; }

        /// <summary>Raised on the step the player leaves the ground by jumping.</summary>
        public event Action Jumped;

        /// <summary>Raised when the player touches ground after being airborne, with the impact speed (m/s, along -up).</summary>
        public event Action<float> Landed;

        /// <summary>
        /// Raised when a step-up moved the body farther forward than this step's own motion, with that extra (world).
        /// The view layer eases it out so climbing a step does not look like a forward jump.
        /// </summary>
        public event Action<Vector3> SteppedUp;

        public Vector3 Velocity { get; private set; }
        public bool IsGrounded { get; private set; }
        /// <summary>The collider under the feet after the last step (null when airborne); footstep surface lookup.</summary>
        public Collider GroundCollider { get; private set; }
        /// <summary>
        /// Ch6 §2.4b: grounded on a registered ice floor (<see cref="IceSurfaces.IsIceAt"/> at the ground contact) after the
        /// last step. Always false in levels without ice.
        /// </summary>
        public bool OnIce { get; private set; }
        public Vector3 GroundNormal { get; private set; }
        public Vector3 Up => transform.up;
        public Vector3 FeetPosition => transform.position - transform.up * (Capsule.height * 0.5f);
        public bool InStasis { get; private set; }
        /// <summary>
        /// Ch6 P2 §8.0.4: the moving surface (platform) the body stood on after the last step; it carries the body by its
        /// <see cref="IMovingSurface.Travel"/> before each step. Null when airborne, on still ground, in stasis, or in
        /// levels without moving surfaces.
        /// </summary>
        public IMovingSurface GroundSurface => m_Surface;

        CapsuleCollider m_Capsule;
        PlayerGravity m_Gravity;
        readonly RaycastHit[] m_Hits = new RaycastHit[16];
        readonly Collider[] m_Overlaps = new Collider[16];

        float m_Clock;
        float m_LastGroundedTime = float.NegativeInfinity;
        float m_JumpRequestTime = float.NegativeInfinity;
        bool m_JumpConsumed;
        IMovingSurface m_Surface;
        Vector3 m_SurfaceMark;

        CapsuleCollider Capsule => m_Capsule != null ? m_Capsule : m_Capsule = GetComponent<CapsuleCollider>();

        void Awake()
        {
            m_Gravity = GetComponent<PlayerGravity>();
            var body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.None;
            if (tuning != null) ApplyCapsuleDimensions();
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, MaxFrameDelta);
            int steps = Mathf.Max(1, Mathf.CeilToInt(dt / MaxSubStep));
            for (int i = 0; i < steps; i++)
                Simulate(dt / steps);
        }

        public void ApplyCapsuleDimensions()
        {
            Capsule.direction = 1;
            Capsule.center = Vector3.zero;
            Capsule.height = tuning.height;
            Capsule.radius = tuning.radius;
        }

        public void RequestJump()
        {
            if (!InStasis) m_JumpRequestTime = m_Clock;
        }

        /// <summary>A jump press is waiting in the buffer (<see cref="PlayerTuning.jumpBufferTime"/>).</summary>
        public bool JumpBuffered => tuning != null && m_Clock - m_JumpRequestTime <= tuning.jumpBufferTime;

        /// <summary>
        /// No intent: zero move input and no buffered jump. Called whenever input is not being read (pause, menus,
        /// focus loss, transitions, a disabled input reader), so the last value read can never keep driving the body.
        /// Velocity is untouched: the body decelerates normally (ground; slowly on ice, Ch6 §2.4b) or keeps its momentum (air).
        /// </summary>
        public void ClearInput()
        {
            MoveInput = Vector2.zero;
            m_JumpRequestTime = float.NegativeInfinity;
        }

        /// <summary>Speed in the plane perpendicular to the body up (m/s).</summary>
        public float HorizontalSpeed => Vector3.ProjectOnPlane(Velocity, transform.up).magnitude;

        public void EnterStasis()
        {
            InStasis = true;
            Velocity = Vector3.zero;
            OnIce = false;
            m_Surface = null;
            m_JumpRequestTime = float.NegativeInfinity;
        }

        /// <summary>Leaves stasis at rest and ungrounded: the next step finds the (possibly new) ground.</summary>
        public void ExitStasis()
        {
            if (!InStasis) return;
            InStasis = false;
            Velocity = Vector3.zero;
            IsGrounded = false;
            GroundCollider = null;
            OnIce = false;
            m_Surface = null;
        }

        /// <summary>Places the feet at <paramref name="feetPosition"/> and clears all motion state.</summary>
        public void Teleport(Vector3 feetPosition, Quaternion rotation)
        {
            transform.SetPositionAndRotation(feetPosition + rotation * Vector3.up * (Capsule.height * 0.5f), rotation);
            Velocity = Vector3.zero;
            IsGrounded = false;
            GroundCollider = null;
            OnIce = false;
            m_Surface = null;
            m_JumpRequestTime = float.NegativeInfinity;
            Physics.SyncTransforms();
        }

        /// <summary>
        /// Door traversal (v1.1 §2.4): puts the capsule centre at <paramref name="center"/> with the given orientation and
        /// velocity, ungrounded, so the next step probes the ground at the destination. Keeps the speed (shafts, arcs).
        /// </summary>
        public void Place(Vector3 center, Quaternion rotation, Vector3 velocity)
        {
            transform.SetPositionAndRotation(center, rotation);
            Velocity = velocity;
            IsGrounded = false;
            GroundCollider = null;
            OnIce = false;
            m_Surface = null;
            m_JumpRequestTime = float.NegativeInfinity;
            Physics.SyncTransforms();
        }

        /// <summary>Advances the motor by <paramref name="dt"/> seconds. Called from Update in sub-steps.</summary>
        public void Simulate(float dt)
        {
            if (dt <= 0f || tuning == null) return;
            m_Clock += dt;
            if (InStasis) return;

            transform.rotation = GravityAxis.RotateUpTowards(transform.rotation, m_Gravity.Up, tuning.upAlignSpeed * dt);
            Vector3 up = transform.up;
            // Ch6 P2 §8.0.4: ride the platform stood on last step (position only; the stored velocity stays relative to it).
            Vector3 start = transform.position;
            if (m_Surface != null)
            {
                Vector3 travel = m_Surface.Travel;
                start += travel - m_SurfaceMark;
                m_SurfaceMark = travel;
            }
            Vector3 position = Depenetrate(start);

            // A body moving away from the ground (just jumped) is never grounded, even while the probe still touches.
            Vector3 groundNormal = up;
            Vector3 groundPoint = position;
            bool wasGrounded = Vector3.Dot(Velocity, up) <= RisingSpeedThreshold
                && ProbeGround(position, up, out groundNormal, out groundPoint, out _);
            // Ch6 §2.4b: ice swaps only the two ground accelerations below; nothing else reads it.
            bool onIce = wasGrounded && IsIce(groundPoint, up);
            if (wasGrounded)
            {
                m_LastGroundedTime = m_Clock;
                m_JumpConsumed = false;
            }

            // --- Velocity -----------------------------------------------------------------------------------
            Vector3 velocity = Velocity;
            float verticalSpeed = Vector3.Dot(velocity, up);
            Vector3 horizontal = velocity - up * verticalSpeed;
            Vector3 wish = WishDirection();

            if (wasGrounded)
            {
                float accel = onIce
                    ? (wish.sqrMagnitude > 0f ? tuning.IceAcceleration : tuning.IceDeceleration)
                    : (wish.sqrMagnitude > 0f ? tuning.groundAcceleration : tuning.groundDeceleration);
                horizontal = Vector3.MoveTowards(horizontal, wish * tuning.walkSpeed, accel * dt);
            }
            else
            {
                // SYS-20: airborne steering accelerates only, never brakes (AirControl handles the zero-wish case).
                horizontal = AirControl.Step(horizontal, wish, tuning.walkSpeed, tuning.airAcceleration, dt);
            }

            if (wasGrounded && verticalSpeed <= 0f) verticalSpeed = 0f;
            else verticalSpeed -= tuning.gravity * dt;
            verticalSpeed = Mathf.Max(verticalSpeed, -tuning.maxFallSpeed);

            bool jumped = false;
            bool jumpBuffered = m_Clock - m_JumpRequestTime <= tuning.jumpBufferTime;
            bool inCoyote = m_Clock - m_LastGroundedTime <= tuning.coyoteTime;
            if (jumpBuffered && inCoyote && !m_JumpConsumed)
            {
                verticalSpeed = tuning.JumpSpeed;
                m_JumpConsumed = true;
                m_JumpRequestTime = float.NegativeInfinity;
                jumped = true;
                // Ch6 P2 §8.0.4: a jump off a moving platform keeps its horizontal speed and any upward speed (never its
                // downward speed: a jump off a sinking platform is a normal jump).
                if (m_Surface != null)
                {
                    Vector3 carried = m_Surface.Velocity;
                    float carriedUp = Vector3.Dot(carried, up);
                    horizontal += carried - up * carriedUp;
                    verticalSpeed += Mathf.Max(0f, carriedUp);
                }
            }

            // Walk along the ground plane so slopes don't launch or slow the player. Only the displacement follows
            // the slope; the stored velocity stays horizontal, otherwise walking up a slope reads as "rising".
            Vector3 planar = horizontal;
            if (wasGrounded && !jumped && horizontal.sqrMagnitude > 0f)
                planar = Vector3.ProjectOnPlane(horizontal, groundNormal).normalized * horizontal.magnitude;
            velocity = horizontal + up * verticalSpeed;

            // --- Move ---------------------------------------------------------------------------------------
            bool wasGroundedLastStep = IsGrounded;
            float impactSpeed = Mathf.Max(0f, -verticalSpeed);
            Vector3 displacement = (planar + up * verticalSpeed) * dt;
            bool pushedBox = false;
            position = CollideAndSlide(position, displacement, up, wasGrounded && !jumped, dt, ref velocity, ref pushedBox);

            if (wasGrounded && !jumped && Vector3.Dot(velocity, up) <= 0f
                && CastCapsule(position, -up, tuning.groundSnapDistance, out RaycastHit snapHit)
                && TryGetWalkableNormal(snapHit, position, up, out _))
            {
                // May be negative: lifts the body back to the skin gap if it ended up touching the ground.
                position -= up * (snapHit.distance - tuning.skinWidth);
            }

            Collider groundCollider = null;
            IsGrounded = !jumped && Vector3.Dot(velocity, up) <= RisingSpeedThreshold
                && ProbeGround(position, up, out groundNormal, out groundPoint, out groundCollider);
            GroundNormal = IsGrounded ? groundNormal : up;
            GroundCollider = IsGrounded ? groundCollider : null;
            OnIce = IsGrounded && IsIce(groundPoint, up);
            if (IsGrounded)
            {
                m_LastGroundedTime = m_Clock;
                velocity = Vector3.ProjectOnPlane(velocity, up);
                // The probe reaches a few cm below the feet, so a falling body can count as grounded while still
                // hovering. Settle onto the ground now, so landing (and the Landed event) happens at floor height.
                if (CastCapsule(position, -up, tuning.skinWidth + GroundProbeExtra, out RaycastHit settleHit))
                    position -= up * (settleHit.distance - tuning.skinWidth);
            }

            Velocity = velocity;
            transform.position = position;
            // Ch6 P2 §8.0.4: what carries the body next step (only looked up while any moving surface exists).
            IMovingSurface surface = IsGrounded ? MovingSurfaces.Of(groundCollider) : null;
            if (!ReferenceEquals(surface, m_Surface))
            {
                m_Surface = surface;
                m_SurfaceMark = surface != null ? surface.Travel : Vector3.zero;
            }

            if (jumped) Jumped?.Invoke();
            else if (IsGrounded && !wasGroundedLastStep) Landed?.Invoke(impactSpeed);
        }

        Vector3 WishDirection()
        {
            Vector2 input = Vector2.ClampMagnitude(MoveInput, 1f);
            if (input.sqrMagnitude < 1e-6f) return Vector3.zero;
            // transform.right/forward are perpendicular to the body up by construction.
            Vector3 wish = transform.right * input.x + transform.forward * input.y;
            return wish.magnitude > 1f ? wish.normalized : wish;
        }

        bool IsWalkable(Vector3 normal, Vector3 up) => Vector3.Angle(normal, up) <= tuning.maxSlopeAngle;

        bool ProbeGround(Vector3 position, Vector3 up, out Vector3 normal, out Vector3 point, out Collider collider)
        {
            normal = up;
            point = position - up * (Capsule.height * 0.5f);
            collider = null;
            if (!CastCapsule(position, -up, tuning.skinWidth + GroundProbeExtra, out RaycastHit hit)) return false;
            collider = hit.collider;
            // An initial overlap has no reliable contact point: keep the feet.
            if (hit.distance > 0f) point = hit.point;
            return TryGetWalkableNormal(hit, position, up, out normal);
        }

        /// <summary>Ch6 §2.4b: the ground contact lies on an ice floor facing <paramref name="up"/>. No ice registered → false.</summary>
        static bool IsIce(Vector3 groundPoint, Vector3 up) =>
            IceSurfaces.All.Count > 0 && IceSurfaces.IsIceAt(groundPoint, up);

        /// <summary>
        /// A capsule resting on a box edge gets a diagonal "edge" normal from the cast, which would read as too steep.
        /// In that case raycast the real faces just beside the contact point (toward and away from the body axis)
        /// and accept a walkable one. This is what lets the player stand on, and walk onto, step edges.
        /// </summary>
        bool TryGetWalkableNormal(RaycastHit hit, Vector3 position, Vector3 up, out Vector3 normal)
        {
            normal = up;
            if (IsWalkable(hit.normal, up))
            {
                normal = hit.normal;
                return true;
            }
            if (hit.distance <= 0f) return false; // initial overlap: no reliable contact point

            Vector3 towardAxis = Vector3.ProjectOnPlane(position - hit.point, up);
            if (towardAxis.sqrMagnitude < 1e-8f) return false;
            towardAxis.Normalize();

            for (int side = 1; side >= -1; side -= 2)
            {
                Vector3 origin = hit.point + up * EdgeProbeHeight + towardAxis * (EdgeProbeInset * side);
                if (hit.collider.Raycast(new Ray(origin, -up), out RaycastHit face, EdgeProbeHeight * 2f)
                    && IsWalkable(face.normal, up))
                {
                    normal = face.normal;
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Up, forward, down: climbs a ledge no higher than <see cref="PlayerTuning.stepHeight"/> with a walkable top.
        /// Returns false (and leaves the caller to slide along the obstacle) for walls, high ledges or no headroom.
        /// </summary>
        bool TryStepUp(Vector3 position, Vector3 displacement, Vector3 moveDirection, Vector3 up, out Vector3 result)
        {
            result = position;
            if (tuning.stepHeight <= 0f) return false;
            float remaining = Vector3.ProjectOnPlane(displacement, up).magnitude;
            // Direction from this iteration's move, not from what is left of it after reaching the contact: the slide loop
            // only casts moves of at least 1e-5 m, but the leftover past the contact can be anything down to zero. At
            // batch-mode frame rates (~0.8 mm per step) about 1 approach in 70 ended with a leftover under 1e-5 m; the
            // step-up was refused, the ledge edge was treated as a wall and the walk speed dropped to 0 (Issues #31).
            Vector3 direction = Vector3.ProjectOnPlane(moveDirection, up);
            if (direction.sqrMagnitude < 1e-6f) return false;
            direction.Normalize();

            // The rounded bottom meets the ledge corner off to the side; advance far enough that the corner ends up
            // under the capsule, otherwise it would "land" lower than it started (or hang on the corner at high frame
            // rates). That costs a forward pop of up to radius/2; SteppedUp reports it so the view can hide it.
            float forward = Mathf.Max(remaining, Capsule.radius * 0.5f);
            if (!TryStepUpBy(position, direction, forward, up, out result)) return false;
            float extra = Vector3.Dot(Vector3.ProjectOnPlane(result - position, up), direction) - remaining;
            if (extra > 1e-4f) SteppedUp?.Invoke(direction * extra);
            return true;
        }

        /// <summary>Up by the step height, <paramref name="forward"/> along the move, then down onto a walkable top.</summary>
        bool TryStepUpBy(Vector3 position, Vector3 direction, float forward, Vector3 up, out Vector3 result)
        {
            result = position;
            float rise = tuning.stepHeight;
            if (CastCapsule(position, up, rise, out RaycastHit ceilingHit))
                rise = Mathf.Max(0f, ceilingHit.distance - tuning.skinWidth);
            if (rise < 1e-3f) return false;
            Vector3 raised = position + up * rise;

            if (CastCapsule(raised, direction, forward, out RaycastHit frontHit))
            {
                float travel = Mathf.Max(0f, frontHit.distance - tuning.skinWidth);
                if (travel < 1e-4f) return false; // still blocked at step height: a wall or a high ledge
                raised += direction * travel;
            }
            else
            {
                raised += direction * forward;
            }

            if (!CastCapsule(raised, -up, rise, out RaycastHit downHit) || downHit.distance <= 0f) return false;
            if (!TryGetWalkableNormal(downHit, raised, up, out _)) return false;

            // Judge the ledge by where we touch it, not by how far the body rose: a rounded bottom can rest on the
            // corner of a ledge that is much taller than the body's rise.
            Vector3 feet = position - up * (Capsule.height * 0.5f);
            if (Vector3.Dot(downHit.point - feet, up) > tuning.stepHeight + tuning.skinWidth) return false;

            Vector3 landed = raised - up * (downHit.distance - tuning.skinWidth);
            if (Vector3.Dot(landed - position, up) <= 1e-3f) return false;

            result = landed;
            return true;
        }

        Vector3 CollideAndSlide(Vector3 position, Vector3 displacement, Vector3 up, bool grounded, float dt,
            ref Vector3 velocity, ref bool pushedBox)
        {
            MovableBody pushedBody = null; // the box this step pushed and actually moved (SYS-11)
            for (int i = 0; i < MaxSlideIterations; i++)
            {
                float distance = displacement.magnitude;
                if (distance < 1e-5f) break;
                Vector3 direction = displacement / distance;

                if (!CastCapsule(position, direction, distance, out RaycastHit hit))
                {
                    position += displacement;
                    break;
                }

                float travel = Mathf.Max(0f, hit.distance - tuning.skinWidth);
                position += direction * travel;
                displacement = direction * (distance - travel);

                // SYS-11 push: walking into a resting movable box slides it ahead of the player. Once per step, so a
                // box can never outrun PushSpeed; without the flag the slide loop would push it once per iteration.
                var movable = hit.collider.GetComponent<MovableBody>();
                if (movable != null && !pushedBox && grounded && movable.IsGrounded && !movable.InStasis
                    && Vector3.Dot(direction, hit.normal) < 0f)
                {
                    // Axis from the direction, not the remaining length: at tiny frame times the remainder is below PushAxis's
                    // zero threshold even though the player is clearly walking into the box.
                    Vector3 pushAxis = MovableBodyMath.PushAxis(direction, -m_Gravity.Up);
                    // Only push the face we are walking into: sliding along a side face (axis ⟂ the face normal) must
                    // not drag the box along with us.
                    if (pushAxis != Vector3.zero && Vector3.Dot(pushAxis, -hit.normal) > 0.9f) // 0.9: corner contacts (~0.71) don't push
                    {
                        pushedBox = true;
                        float moved = movable.TryPush(pushAxis, dt);
                        if (moved > 0f) pushedBody = movable;
                        float along = Vector3.Dot(velocity, pushAxis);
                        if (Mathf.Abs(along) > MovableBodyMath.PushSpeed)
                            velocity -= pushAxis * (along - Mathf.Sign(along) * MovableBodyMath.PushSpeed);
                        // The player may not advance along the push axis farther than the box just did.
                        float axisAmount = Vector3.Dot(displacement, pushAxis);
                        if (axisAmount > 0f)
                        {
                            displacement -= pushAxis * axisAmount;
                            displacement += pushAxis * Mathf.Min(axisAmount, moved);
                        }
                        continue;
                    }
                }

                if (grounded && !IsWalkable(hit.normal, up) && TryStepUp(position, displacement, direction, up, out Vector3 stepped))
                {
                    position = stepped;
                    break;
                }

                Vector3 normal = hit.normal;
                // While grounded, treat steep surfaces as vertical walls so the player can't be pushed up them.
                if (grounded && !IsWalkable(normal, up))
                {
                    Vector3 flat = Vector3.ProjectOnPlane(normal, up);
                    if (flat.sqrMagnitude > 1e-6f) normal = flat.normalized;
                }

                displacement = Vector3.ProjectOnPlane(displacement, normal);
                // Catching up with a box we just pushed is not a wall: keep the walking speed (already capped to the
                // push speed above), or the next step starts from ~0 and the push stalls.
                if (pushedBody != null && movable == pushedBody) continue;
                // Grounded contacts may redirect the displacement (up a ramp or a ledge corner) but must never turn
                // into vertical velocity, or the player gets launched off the top like a ski jump.
                if (Vector3.Dot(velocity, normal) < 0f)
                {
                    float rising = Vector3.Dot(velocity, up);
                    velocity = Vector3.ProjectOnPlane(velocity, normal);
                    if (grounded) velocity = Vector3.ProjectOnPlane(velocity, up);
                    else
                    {
                        // Airborne, the same rule: a contact may take speed away but never add upward speed. A box or
                        // ledge edge below the capsule's lower sphere centre has an up-tilted normal, and projecting
                        // onto it turned forward air speed into lift — a ski jump off the edge, or with forward held
                        // against it, a climb up a face taller than the jump (#34: onto a 0.5 m box stacked on a 1 m
                        // one). The lift grew with the step length, so 60 fps climbed where ~1000 fps did not.
                        float limit = Mathf.Max(rising, 0f), after = Vector3.Dot(velocity, up);
                        if (after > limit) velocity -= up * (after - limit);
                    }
                }
            }
            return position;
        }

        Vector3 Depenetrate(Vector3 position)
        {
            Quaternion rotation = transform.rotation;
            for (int iteration = 0; iteration < MaxDepenetrationIterations; iteration++)
            {
                GetCapsulePoints(position, rotation * Vector3.up, out Vector3 p1, out Vector3 p2);
                int count = Physics.OverlapCapsuleNonAlloc(p1, p2, Capsule.radius, m_Overlaps, ~0, QueryTriggerInteraction.Ignore);
                bool moved = false;
                for (int i = 0; i < count; i++)
                {
                    Collider other = m_Overlaps[i];
                    if (other == Capsule) continue;
                    if (Physics.ComputePenetration(Capsule, position, rotation, other, other.transform.position,
                            other.transform.rotation, out Vector3 direction, out float depth))
                    {
                        // Position only: projecting velocity here turns forward speed into a diagonal kick
                        // (e.g. out of a step corner). CollideAndSlide already handles velocity at contacts.
                        position += direction * (depth + 0.001f);
                        moved = true;
                    }
                }
                if (!moved) break;
            }
            return position;
        }

        /// <summary>
        /// Casts a capsule shrunk by half the skin width. A body merely touching a surface is therefore never an
        /// "initial overlap" (which Unity reports in every direction and would block all movement); hit distances
        /// minus <see cref="PlayerTuning.skinWidth"/> leave a real gap of half a skin.
        /// </summary>
        bool CastCapsule(Vector3 position, Vector3 direction, float distance, out RaycastHit closest)
        {
            GetCapsulePoints(position, transform.up, out Vector3 p1, out Vector3 p2);
            float radius = Capsule.radius - tuning.skinWidth * 0.5f;
            int count = Physics.CapsuleCastNonAlloc(p1, p2, radius, direction, m_Hits,
                distance + tuning.skinWidth, ~0, QueryTriggerInteraction.Ignore);

            closest = default;
            float best = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = m_Hits[i];
                if (hit.collider == Capsule || hit.distance >= best) continue;
                // Zero-distance hits are initial overlaps; Unity reports them with normal = -direction, which is what we want.
                best = hit.distance;
                closest = hit;
            }
            return best < float.PositiveInfinity;
        }

        void GetCapsulePoints(Vector3 position, Vector3 up, out Vector3 p1, out Vector3 p2)
        {
            float half = Mathf.Max(0f, Capsule.height * 0.5f - Capsule.radius);
            p1 = position + up * half;
            p2 = position - up * half;
        }
    }
}
