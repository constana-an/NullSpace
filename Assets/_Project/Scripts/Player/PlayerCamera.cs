using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Player
{
    /// <summary>
    /// First-person view. Yaw turns the body around its own up (so it works under any gravity);
    /// pitch tilts this camera pivot locally. Lives on the camera GameObject, a child of the player body.
    /// </summary>
    public class PlayerCamera : MonoBehaviour
    {
        [SerializeField] PlayerTuning tuning;
        [SerializeField] Transform body;
        [SerializeField] Camera viewCamera;

        float m_Pitch;

        // Guided look (c5-look3 r3): a one-off, eased turn of the view that any look input cancels for good.
        bool m_Guiding;
        PlayerMotor m_Motor;
        float m_GuideT, m_GuideSeconds, m_GuideYaw, m_GuideYawDone, m_GuidePitchFrom, m_GuidePitchTo;

        public PlayerTuning Tuning { get => tuning; set => tuning = value; }
        public Transform Body { get => body; set => body = value; }
        public Camera ViewCamera { get => viewCamera; set => viewCamera = value; }
        public float Pitch => m_Pitch;

        /// <summary>A guided look (<see cref="BeginGuide"/>) is running.</summary>
        public bool Guiding => m_Guiding;
        /// <summary>The last guided look ended by itself (not cancelled).</summary>
        public bool GuideCompleted { get; private set; }
        /// <summary>Peak angular speed of a guided look, degrees per second (smoother-step peak = 1.875 x mean).</summary>
        public const float GuideMaxDegreesPerSecond = 90f, GuideMinSeconds = 0.6f;

        /// <summary>Degrees per mouse count: the Settings value, else <see cref="PlayerTuning.mouseSensitivity"/>.</summary>
        public float MouseSensitivity => GameSettings.MouseSensitivity(tuning.mouseSensitivity);
        public bool InvertY => GameSettings.InvertY(tuning.invertY);
        public float FieldOfView => GameSettings.FieldOfView(tuning.fieldOfView);

        /// <summary>Applies a mouse delta (in counts) using <see cref="MouseSensitivity"/>.</summary>
        public void AddLook(Vector2 delta) => AddLookDegrees(delta * MouseSensitivity);

        /// <summary>Turns by x degrees of yaw and y degrees of "look up" (inverted by <see cref="InvertY"/>).</summary>
        public void AddLookDegrees(Vector2 degrees)
        {
            if (m_Guiding && degrees.sqrMagnitude > 1e-8f) CancelGuide(); // the player looks: theirs from now on
            if (Mathf.Abs(degrees.x) > 0f)
                body.rotation = Quaternion.AngleAxis(degrees.x, body.up) * body.rotation;
            ApplyPitch(m_Pitch + degrees.y * (InvertY ? 1f : -1f));
        }

        /// <summary>Sets the pitch from outside (door traversal, reset / undo, a cinematic, a robot): ends a guided look.</summary>
        public void SetPitch(float degrees)
        {
            m_Guiding = false;
            ApplyPitch(degrees);
        }

        void ApplyPitch(float degrees)
        {
            m_Pitch = Mathf.Clamp(degrees, -tuning.pitchLimit, tuning.pitchLimit);
            transform.localRotation = Quaternion.Euler(m_Pitch, 0f, 0f);
        }

        /// <summary>
        /// Turns the view once, smoothly (smoother-step in and out, peak speed at most <see cref="GuideMaxDegreesPerSecond"/>,
        /// at least <see cref="GuideMinSeconds"/>): <paramref name="yawDegrees"/> about the body's up from where it faces
        /// now, pitch to <paramref name="pitchDegrees"/> (positive = down, clamped to the pitch limit). Only the view moves:
        /// no FOV change, no body movement. Any look input (<see cref="AddLookDegrees"/>), an outside <see cref="SetPitch"/>
        /// (door traversal, reset, cinematics), the body entering stasis, <see cref="CancelGuide"/> (the input reader calls
        /// it whenever input is suspended for any reason but the held crank) or disabling this component stops it where it
        /// is; nothing ever turns the view back.
        /// </summary>
        public void BeginGuide(float yawDegrees, float pitchDegrees)
        {
            m_GuidePitchFrom = m_Pitch;
            m_GuidePitchTo = Mathf.Clamp(pitchDegrees, -tuning.pitchLimit, tuning.pitchLimit);
            m_GuideYaw = yawDegrees;
            m_GuideYawDone = 0f;
            float angle = Mathf.Max(Mathf.Abs(yawDegrees), Mathf.Abs(m_GuidePitchTo - m_GuidePitchFrom));
            m_GuideSeconds = Mathf.Max(GuideMinSeconds, angle * 1.875f / GuideMaxDegreesPerSecond);
            m_GuideT = 0f;
            GuideCompleted = false;
            m_Guiding = angle > 0.01f;
        }

        public void CancelGuide() => m_Guiding = false;

        static float SmootherStep(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);

        void Update()
        {
            if (!m_Guiding || body == null) return;
            if (m_Motor == null) m_Motor = body.GetComponent<PlayerMotor>();
            if (m_Motor != null && m_Motor.InStasis) { m_Guiding = false; return; }
            m_GuideT = Mathf.Min(1f, m_GuideT + Time.deltaTime / m_GuideSeconds);
            float e = SmootherStep(m_GuideT);
            float yaw = m_GuideYaw * e - m_GuideYawDone;
            m_GuideYawDone += yaw;
            if (Mathf.Abs(yaw) > 0f) body.rotation = Quaternion.AngleAxis(yaw, body.up) * body.rotation;
            ApplyPitch(Mathf.Lerp(m_GuidePitchFrom, m_GuidePitchTo, e));
            if (m_GuideT >= 1f) { m_Guiding = false; GuideCompleted = true; }
        }

        void OnDisable() => m_Guiding = false;

        void LateUpdate()
        {
            if (viewCamera != null) viewCamera.fieldOfView = FieldOfView;
        }
    }
}
