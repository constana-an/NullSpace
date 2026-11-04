using UnityEngine;

namespace NullSpace.Player
{
    /// <summary>
    /// Defaults follow the prototype baseline in GDD v1.1 amendments §4.1 (level sizes are checked against them).
    /// All player feel parameters in one asset (SO_Player_Default). Edit it in the Inspector while in Play mode:
    /// values are read every frame, and ScriptableObject edits made in Play mode persist after stopping.
    /// </summary>
    [CreateAssetMenu(menuName = "NULL SPACE/Player Tuning", fileName = "SO_Player_Tuning")]
    public class PlayerTuning : ScriptableObject
    {
        [Header("Capsule (applied when the rig is built)")]
        [Min(0.5f)] public float height = 1.8f;
        [Min(0.1f)] public float radius = 0.35f;
        [Tooltip("Eye height above the feet.")]
        [Min(0.1f)] public float eyeHeight = 1.65f;
        [Tooltip("Gap kept between the capsule and geometry to avoid snagging.")]
        [Range(0.001f, 0.1f)] public float skinWidth = 0.02f;

        [Header("Ground movement")]
        [Min(0f)] public float walkSpeed = 4f;
        [Tooltip("m/s² while input is held.")]
        [Min(0f)] public float groundAcceleration = 40f;
        [Tooltip("m/s² when input is released (higher = stops faster).")]
        [Min(0f)] public float groundDeceleration = 50f;
        [Range(0f, 89f)] public float maxSlopeAngle = 45f;
        [Tooltip("Ledges up to this height are climbed automatically while walking.")]
        [Range(0f, 0.6f)] public float stepHeight = 0.3f;
        [Tooltip("How far below the feet the motor looks for ground to stay attached on steps down and slopes.")]
        [Min(0f)] public float groundSnapDistance = 0.3f;

        [Header("Air")]
        [Tooltip("m/s² of steering while airborne.")]
        [Min(0f)] public float airAcceleration = 12f;
        [Min(0f)] public float jumpHeight = 1.1f;
        [Tooltip("Seconds after leaving ground during which jump still works.")]
        [Min(0f)] public float coyoteTime = 0.1f;
        [Tooltip("Seconds a jump press is remembered before landing.")]
        [Min(0f)] public float jumpBufferTime = 0.12f;

        [Header("Gravity")]
        [Tooltip("m/s². Raise it (with jumpHeight fixed) for snappier, shorter jumps.")]
        [Min(0.1f)] public float gravity = 9.81f;
        [Min(1f)] public float maxFallSpeed = 20f;
        [Tooltip("Degrees per second the body re-aligns to a new up. 0 = instant.")]
        [Min(0f)] public float upAlignSpeed = 360f;
        [Tooltip("Respawn when farther than this from the spawn point (fell out of the level).")]
        [Min(5f)] public float respawnDistance = 60f;

        [Header("Camera")]
        [Tooltip("Degrees per mouse count.")]
        [Min(0f)] public float mouseSensitivity = 0.08f;
        [Tooltip("Degrees per second at full right-stick deflection.")]
        [Min(0f)] public float gamepadLookSpeed = 180f;
        public bool invertY;
        [Range(10f, 89f)] public float pitchLimit = 85f;
        [Range(50f, 110f)] public float fieldOfView = 75f;

        [Header("Interaction")]
        [Min(0.5f)] public float interactDistance = 2.5f;

        public float JumpSpeed => Mathf.Sqrt(2f * gravity * jumpHeight);
    }
}
