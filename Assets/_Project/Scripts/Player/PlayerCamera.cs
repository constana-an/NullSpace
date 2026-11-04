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

        /// <summary>Applies a mouse delta (in counts) using the tuning sensitivity.</summary>
        public void AddLook(Vector2 delta)
        {
            float sensitivity = tuning.mouseSensitivity;
            float yaw = delta.x * sensitivity;
            float pitchDelta = delta.y * sensitivity * (tuning.invertY ? 1f : -1f);

            if (Mathf.Abs(yaw) > 0f)
                body.rotation = Quaternion.AngleAxis(yaw, body.up) * body.rotation;
            SetPitch(m_Pitch + pitchDelta);
        }

        public void SetPitch(float degrees)
        {
            m_Pitch = Mathf.Clamp(degrees, -tuning.pitchLimit, tuning.pitchLimit);
            transform.localRotation = Quaternion.Euler(m_Pitch, 0f, 0f);
        }

        void LateUpdate()
        {
            if (viewCamera != null) viewCamera.fieldOfView = tuning.fieldOfView;
        }
    }
}
