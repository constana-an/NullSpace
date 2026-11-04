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
    /// </summary>
    [RequireComponent(typeof(CapsuleCollider), typeof(Rigidbody), typeof(PlayerGravity))]
    public class PlayerMotor : MonoBehaviour
    {
        const float MaxFrameDelta = 0.1f;
        const float MaxSubStep = 1f / 60f;
        const int MaxSlideIterations = 4;
        const int MaxDepenetrationIterations = 3;
        const float GroundProbeExtra = 0.05f;

        [SerializeField] PlayerTuning tuning;

        public PlayerTuning Tuning { get => tuning; set => tuning = value; }

        /// <summary>Planar move intent in body space: x = strafe, y = forward. Magnitude is clamped to 1.</summary>
        public Vector2 MoveInput { get; set; }

        public Vector3 Velocity { get; private set; }
        public bool IsGrounded { get; private set; }
        public Vector3 GroundNormal { get; private set; }
        public Vector3 Up => transform.up;
        public Vector3 FeetPosition => transform.position - transform.up * (Capsule.height * 0.5f);

        CapsuleCollider m_Capsule;
        PlayerGravity m_Gravity;
        readonly RaycastHit[] m_Hits = new RaycastHit[16];
        readonly Collider[] m_Overlaps = new Collider[16];

        float m_Clock;
        float m_LastGroundedTime = float.NegativeInfinity;
        float m_JumpRequestTime = float.NegativeInfinity;
        bool m_JumpConsumed;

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

        public void RequestJump() => m_JumpRequestTime = m_Clock;

        /// <summary>Places the feet at <paramref name="feetPosition"/> and clears all motion state.</summary>
        public void Teleport(Vector3 feetPosition, Quaternion rotation)
        {
            transform.SetPositionAndRotation(feetPosition + rotation * Vector3.up * (Capsule.height * 0.5f), rotation);
            Velocity = Vector3.zero;
            IsGrounded = false;
            m_JumpRequestTime = float.NegativeInfinity;
            Physics.SyncTransforms();
        }

        /// <summary>Advances the motor by <paramref name="dt"/> seconds. Called from Update in sub-steps.</summary>
        public void Simulate(float dt)
        {
            if (dt <= 0f || tuning == null) return;
            m_Clock += dt;

            transform.rotation = GravityAxis.RotateUpTowards(transform.rotation, m_Gravity.Up, tuning.upAlignSpeed * dt);
            Vector3 up = transform.up;
            Vector3 position = Depenetrate(transform.position);

            bool wasGrounded = ProbeGround(position, up, out Vector3 groundNormal);
            if (wasGrounded)
            {
                m_LastGroundedTime = m_Clock;
                if (Vector3.Dot(Velocity, up) <= 0f) m_JumpConsumed = false;
            }

            // --- Velocity -----------------------------------------------------------------------------------
            Vector3 velocity = Velocity;
            float verticalSpeed = Vector3.Dot(velocity, up);
            Vector3 horizontal = velocity - up * verticalSpeed;
            Vector3 wish = WishDirection();

            if (wasGrounded)
            {
                float accel = wish.sqrMagnitude > 0f ? tuning.groundAcceleration : tuning.groundDeceleration;
                horizontal = Vector3.MoveTowards(horizontal, wish * tuning.walkSpeed, accel * dt);
            }
            else if (wish.sqrMagnitude > 0f)
            {
                horizontal = Vector3.MoveTowards(horizontal, wish * tuning.walkSpeed, tuning.airAcceleration * dt);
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
            }

            // Walk along the ground plane so slopes don't launch or slow the player.
            Vector3 planar = horizontal;
            if (wasGrounded && !jumped && horizontal.sqrMagnitude > 0f)
                planar = Vector3.ProjectOnPlane(horizontal, groundNormal).normalized * horizontal.magnitude;
            velocity = planar + up * verticalSpeed;

            // --- Move ---------------------------------------------------------------------------------------
            position = CollideAndSlide(position, velocity * dt, up, wasGrounded && !jumped, ref velocity);

            if (wasGrounded && !jumped && Vector3.Dot(velocity, up) <= 0f
                && CastCapsule(position, -up, tuning.groundSnapDistance, out RaycastHit snapHit)
                && IsWalkable(snapHit.normal, up))
            {
                // May be negative: lifts the body back to the skin gap if it ended up touching the ground.
                position -= up * (snapHit.distance - tuning.skinWidth);
            }

            IsGrounded = !jumped && ProbeGround(position, up, out groundNormal);
            GroundNormal = IsGrounded ? groundNormal : up;
            if (IsGrounded)
            {
                m_LastGroundedTime = m_Clock;
                float into = Vector3.Dot(velocity, up);
                if (into < 0f) velocity -= up * into;
            }

            Velocity = velocity;
            transform.position = position;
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

        bool ProbeGround(Vector3 position, Vector3 up, out Vector3 normal)
        {
            normal = up;
            if (!CastCapsule(position, -up, tuning.skinWidth + GroundProbeExtra, out RaycastHit hit)) return false;
            if (!IsWalkable(hit.normal, up)) return false;
            normal = hit.normal;
            return true;
        }

        Vector3 CollideAndSlide(Vector3 position, Vector3 displacement, Vector3 up, bool grounded, ref Vector3 velocity)
        {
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

                Vector3 normal = hit.normal;
                // While grounded, treat steep surfaces as vertical walls so the player can't be pushed up them.
                if (grounded && !IsWalkable(normal, up))
                {
                    Vector3 flat = Vector3.ProjectOnPlane(normal, up);
                    if (flat.sqrMagnitude > 1e-6f) normal = flat.normalized;
                }

                displacement = Vector3.ProjectOnPlane(displacement, normal);
                if (Vector3.Dot(velocity, normal) < 0f)
                    velocity = Vector3.ProjectOnPlane(velocity, normal);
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
                        position += direction * (depth + 0.001f);
                        float into = Vector3.Dot(Velocity, direction);
                        if (into < 0f) Velocity -= direction * into;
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
