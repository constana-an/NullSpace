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

        public PlayerTuning Tuning { get => tuning; set => tuning = value; }
        public Transform Body { get => body; set => body = value; }
        public Camera ViewCamera { get => viewCamera; set => viewCamera = value; }
        public float Pitch => m_Pitch;

        /// <summary>Degrees per mouse count: the Settings value, else <see cref="PlayerTuning.mouseSensitivity"/>.</summary>
        public float MouseSensitivity => GameSettings.MouseSensitivity(tuning.mouseSensitivity);
        public bool InvertY => GameSettings.InvertY(tuning.invertY);
        public float FieldOfView => GameSettings.FieldOfView(tuning.fieldOfView);

        /// <summary>Applies a mouse delta (in counts) using <see cref="MouseSensitivity"/>.</summary>
        public void AddLook(Vector2 delta) => AddLookDegrees(delta * MouseSensitivity);

        /// <summary>Turns by x degrees of yaw and y degrees of "look up" (inverted by <see cref="InvertY"/>).</summary>
        public void AddLookDegrees(Vector2 degrees)
        {
            if (Mathf.Abs(degrees.x) > 0f)
                body.rotation = Quaternion.AngleAxis(degrees.x, body.up) * body.rotation;
            SetPitch(m_Pitch + degrees.y * (InvertY ? 1f : -1f));
        }

        public void SetPitch(float degrees)
        {
            m_Pitch = Mathf.Clamp(degrees, -tuning.pitchLimit, tuning.pitchLimit);
            transform.localRotation = Quaternion.Euler(m_Pitch, 0f, 0f);
        }

        void LateUpdate()
        {
            if (viewCamera != null) viewCamera.fieldOfView = FieldOfView;
        }
    }
}
