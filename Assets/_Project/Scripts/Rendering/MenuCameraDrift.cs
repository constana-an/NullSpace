using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Step 1 main-menu backdrop: a slow, calm camera drift past the Art_v2 composition built by
    /// <c>ArtMenuBackdrop</c> (editor). The pose is a pure function of time (<see cref="Evaluate"/>): a gentle dolly
    /// along <see cref="dolly"/> eased back and forth, plus small incommensurate sways of position, yaw and pitch, so it
    /// never visibly loops. Unscaled time (the menu may sit under a paused timeScale). The "camera sway" comfort setting
    /// (<see cref="GameSettings.ViewBobScale"/>, 0 = off) scales the motion; at 0 the camera holds its base pose.
    /// Optionally turns one transform (the backdrop's cube) slowly about its axis through a pivot.
    /// Presentation only: nothing in gameplay reads it.
    /// </summary>
    public sealed class MenuCameraDrift : MonoBehaviour
    {
        [Tooltip("Base eye position (world).")]
        public Vector3 basePosition;
        [Tooltip("Base yaw / pitch in degrees (pitch > 0 looks up).")]
        public float baseYaw, basePitch;
        [Tooltip("Half-length of the slow dolly (world offset at the ends of the move).")]
        public Vector3 dolly = new Vector3(0.6f, 0f, 0.4f);
        [Tooltip("Seconds for one dolly out-and-back.")]
        public float dollyPeriod = 48f;
        [Tooltip("Small sway amplitudes: position (m), yaw (deg), pitch (deg).")]
        public float swayPosition = 0.05f, swayYaw = 2.5f, swayPitch = 0.8f;

        [Header("Turning cube")]
        public Transform turning;
        public Vector3 turningPivot;
        public Vector3 turningAxis = Vector3.right;
        [Tooltip("Degrees per second (about 1 turn of 90° every 30 s at 3).")]
        public float turningSpeed = 3f;

        Vector3 m_TurnBasePosition;
        Quaternion m_TurnBaseRotation;
        bool m_HaveTurnBase;

        public static readonly float[] SwayPeriods = { 23f, 31f, 37f, 29f };

        void Awake() => CaptureTurnBase();

        void CaptureTurnBase()
        {
            if (turning == null || m_HaveTurnBase) return;
            m_TurnBasePosition = turning.position;
            m_TurnBaseRotation = turning.rotation;
            m_HaveTurnBase = true;
        }

        void LateUpdate()
        {
            if (ComfortSettings.Rotation == RotationComfort.ReducedMotion) ApplyPose(0f, 0f);
            else ApplyPose(GameClock.UnscaledTime, GameSettings.ViewBobScale(1f));
        }

        /// <summary>Applies the pose at time <paramref name="t"/> (seconds) with full motion (captures, tests).</summary>
        public void ApplyPose(float t) => ApplyPose(t, 1f);

        public void ApplyPose(float t, float motion)
        {
            Evaluate(t, motion, out Vector3 position, out Quaternion rotation);
            transform.SetPositionAndRotation(position, rotation);
            if (turning == null) return;
            CaptureTurnBase();
            // The cube keeps turning even with sway off: it is the scene, not camera motion.
            Quaternion spin = Quaternion.AngleAxis(t * turningSpeed, turningAxis.normalized);
            turning.SetPositionAndRotation(turningPivot + spin * (m_TurnBasePosition - turningPivot), spin * m_TurnBaseRotation);
        }

        /// <summary>The camera pose at time <paramref name="t"/>; <paramref name="motion"/> 0 = base pose, 1 = full drift.</summary>
        public void Evaluate(float t, float motion, out Vector3 position, out Quaternion rotation)
        {
            float TwoPi(float period) => t * 2f * Mathf.PI / period;
            // Dolly: cosine ease, starts at one end so t = 0 is a composed frame, not mid-move.
            float d = -Mathf.Cos(TwoPi(Mathf.Max(1f, dollyPeriod))) * motion;
            Vector3 sway = new Vector3(Mathf.Sin(TwoPi(SwayPeriods[0])), Mathf.Sin(TwoPi(SwayPeriods[1])) * 0.5f, 0f) * swayPosition * motion;
            float yaw = baseYaw + Mathf.Sin(TwoPi(SwayPeriods[2])) * swayYaw * motion;
            float pitch = basePitch + Mathf.Sin(TwoPi(SwayPeriods[3])) * swayPitch * motion;
            rotation = Quaternion.Euler(-pitch, yaw, 0f);
            position = basePosition + dolly * d + rotation * sway;
        }
    }
}
