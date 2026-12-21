using System;
using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Player
{
    /// <summary>
    /// Makes the first-person view feel carried by a walking body instead of a sliding camera:
    /// stride bob (footfall dip, sway over the planted foot, matching roll), strafe roll, a take-off crouch,
    /// a spring landing dip with a slight nod, and smoothing of the step-up/step-down pop (both the rise and the small
    /// forward push the motor needs to get over a ledge corner).
    ///
    /// Lives on "ViewRoot" between the body and the pitch pivot, so every offset is in body space and therefore
    /// follows any gravity up. It only moves the camera: collision, the interaction ray's aim (camera centre) and
    /// the motor's state are unaffected. All amplitudes scale with <see cref="PlayerTuning.viewBobScale"/>.
    /// Also the clock for footsteps: raises <see cref="Footstep"/> at every footfall.
    /// </summary>
    // Update with a late order (after input at -100 and the motor at 0) rather than LateUpdate, so anything that runs
    // after Update — coroutines, the interaction ray next frame — already sees the final eye pose.
    [DefaultExecutionOrder(100)]
    public class PlayerViewMotion : MonoBehaviour
    {
        const float MaxSpringStep = 1f / 120f;
        const float WeightFadeSpeed = 4f;     // bob fades in/out over ~0.25 s
        const float RollSmoothing = 8f;
        const float MinWalkSpeed = 0.1f;

        [SerializeField] PlayerTuning tuning;
        [SerializeField] PlayerMotor motor;

        public PlayerTuning Tuning { get => tuning; set => tuning = value; }
        public PlayerMotor Motor { get => motor; set => motor = value; }

        /// <summary>Raised at each footfall while walking on the ground.</summary>
        public event Action Footstep;

        public int FootstepCount { get; private set; }

        /// <summary>Current eye offset from the rest position, in body space.</summary>
        public Vector3 Offset { get; private set; }

        public float DipOffset => m_Dip;
        public float Roll { get; private set; }

        Vector3 m_RestPosition;
        float m_StepPhase;
        int m_StepIndex;
        float m_BobWeight;
        float m_Dip, m_DipVelocity;
        float m_StrafeRoll;
        float m_SmoothedHeight, m_HeightVelocity;
        Vector3 m_LastUp;
        Vector3 m_LastBody;
        Vector3 m_StepLag; // world: how far the eye trails the body after a step-up's forward push
        bool m_HasHeight;
        bool m_WasGrounded;

        void Awake() => m_RestPosition = transform.localPosition;

        void OnEnable()
        {
            motor.Jumped += OnJumped;
            motor.Landed += OnLanded;
            motor.SteppedUp += OnSteppedUp;
        }

        void OnDisable()
        {
            motor.Jumped -= OnJumped;
            motor.Landed -= OnLanded;
            motor.SteppedUp -= OnSteppedUp;
        }

        // The eye stays where it was and catches up over stepSmoothTime, like the step height.
        void OnSteppedUp(Vector3 extra)
        {
            if (tuning.stepSmoothTime > 0f) m_StepLag -= extra;
        }

        void OnJumped() => Kick(tuning.jumpTakeoffDip);

        void OnLanded(float impactSpeed) =>
            Kick(Mathf.Min(impactSpeed * tuning.landingDipPerSpeed, tuning.maxLandingDip));

        void Kick(float depth) => m_DipVelocity -= ViewMotionMath.KickForDepth(depth, tuning.viewSpringStiffness);

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            Transform body = motor.transform;
            Vector3 up = body.up;
            Vector3 horizontal = Vector3.ProjectOnPlane(motor.Velocity, up);
            float speed = horizontal.magnitude;
            // Ch6 §2.4b: gliding on ice with no input is a slide, not steps: no stride clock, no bob, no footsteps.
            bool gliding = motor.OnIce && motor.MoveInput.sqrMagnitude < 1e-6f;
            bool walking = motor.IsGrounded && speed > MinWalkSpeed && !gliding;

            // Stride clock: advances with distance walked on the ground, so cadence follows speed.
            if (walking)
            {
                m_StepPhase += speed * dt / tuning.stepLength;
                while (m_StepPhase >= 1f)
                {
                    m_StepPhase -= 1f;
                    m_StepIndex++;
                    FootstepCount++;
                    Footstep?.Invoke();
                }
            }
            float targetWeight = walking ? Mathf.Clamp01(speed / Mathf.Max(0.01f, tuning.walkSpeed)) : 0f;
            m_BobWeight = Mathf.MoveTowards(m_BobWeight, targetWeight, WeightFadeSpeed * dt);

            Vector3 stride = ViewMotionMath.Stride(m_StepPhase, m_StepIndex, tuning.bobVerticalAmplitude,
                tuning.bobLateralAmplitude, tuning.bobRollDegrees) * m_BobWeight;

            float strafe = Vector3.Dot(horizontal, body.right) / Mathf.Max(0.01f, tuning.walkSpeed);
            float strafeTarget = motor.IsGrounded ? -Mathf.Clamp(strafe, -1f, 1f) * tuning.strafeRollDegrees : 0f;
            m_StrafeRoll = Mathf.Lerp(m_StrafeRoll, strafeTarget, 1f - Mathf.Exp(-RollSmoothing * dt));

            for (float remaining = dt; remaining > 0f; remaining -= MaxSpringStep)
            {
                ViewMotionMath.SpringStep(ref m_Dip, ref m_DipVelocity, tuning.viewSpringStiffness,
                    tuning.viewSpringDamping, Mathf.Min(remaining, MaxSpringStep));
            }

            float stepOffset = SmoothStepHeight(body.position, up, dt);
            if (!motor.IsGrounded) m_StepLag = Vector3.zero;
            m_StepLag *= tuning.stepSmoothTime > 0f ? Mathf.Exp(-dt / tuning.stepSmoothTime) : 0f;
            Vector3 lag = body.InverseTransformDirection(m_StepLag);

            float scale = GameSettings.ViewBobScale(tuning.viewBobScale);
            Offset = new Vector3(stride.x * scale, (stride.y + m_Dip) * scale + stepOffset, 0f) + lag;
            Roll = (stride.z + m_StrafeRoll) * scale;
            float nod = -m_Dip * tuning.landingPitchPerMetre * scale;

            transform.localPosition = m_RestPosition + Offset;
            transform.localRotation = Quaternion.Euler(nod, 0f, Roll);
        }

        /// <summary>
        /// While grounded on consecutive frames, the eye eases toward the body's height instead of jumping with it, which hides the
        /// step-up/step-down pop. Airborne motion and gravity changes are followed exactly.
        /// Returns the eye's offset along up relative to the body.
        /// </summary>
        float SmoothStepHeight(Vector3 bodyPosition, Vector3 up, float dt)
        {
            float height = Vector3.Dot(bodyPosition, up);
            // Up turning a little each frame (a curved floor) is not a step: measure the last frame against the new up.
            if (m_HasHeight) m_SmoothedHeight += Vector3.Dot(m_LastBody, up) - Vector3.Dot(m_LastBody, m_LastUp);
            m_LastBody = bodyPosition;
            // Only between consecutive grounded frames: a landing must stay crisp (the dip spring handles it).
            bool reset = !m_HasHeight || !motor.IsGrounded || !m_WasGrounded || tuning.stepSmoothTime <= 0f
                         || Vector3.Angle(up, m_LastUp) > 1f;
            m_LastUp = up;
            m_HasHeight = true;
            m_WasGrounded = motor.IsGrounded;

            if (reset)
            {
                m_SmoothedHeight = height;
                m_HeightVelocity = 0f;
                return 0f;
            }

            m_SmoothedHeight = Mathf.SmoothDamp(m_SmoothedHeight, height, ref m_HeightVelocity, tuning.stepSmoothTime,
                Mathf.Infinity, dt);
            float limit = tuning.stepHeight + 0.05f;
            m_SmoothedHeight = Mathf.Clamp(m_SmoothedHeight, height - limit, height + limit);
            return m_SmoothedHeight - height;
        }
    }
}
