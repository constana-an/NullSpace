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
        [Tooltip("m/s² while input is held. 20 ≈ 0.2 s to full speed: a body getting going, not a camera sliding.")]
        [Min(0f)] public float groundAcceleration = 20f;
        [Tooltip("m/s² when input is released (higher = stops faster). 40 = 0.1 s / 0.2 m from walking speed (S6C: 26 read as sliding).")]
        [Min(0f)] public float groundDeceleration = 40f;
        [Range(0f, 89f)] public float maxSlopeAngle = 45f;
        [Tooltip("Ledges up to this height are climbed automatically while walking.")]
        [Range(0f, 0.6f)] public float stepHeight = 0.3f;
        [Tooltip("How far below the feet the motor looks for ground to stay attached on steps down and slopes.")]
        [Min(0f)] public float groundSnapDistance = 0.3f;

        [Header("Ice (Ch6 §2.4b; replaces only the two ground accelerations while standing on an ice floor)")]
        [Tooltip("m/s² on ice while input is held (start, steer, brake against the slide). 4 ≈ 1 s to full speed. " +
                 "Never below MinIceAcceleration, so the player can always stop on ice.")]
        [Min(MinIceAcceleration)] public float iceAcceleration = 4f;
        [Tooltip("m/s² on ice with no input. 1.5 = about 2.7 s / 5.3 m to stop from walking speed.")]
        [Min(0f)] public float iceDeceleration = 1.5f;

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
        [Tooltip("Degrees per mouse count (macOS: per point of pointer motion). The Settings screen overrides it per player; " +
                 "keep equal to GameSettings.DefaultMouseSensitivity. S6C: 0.11 -> 0.22.")]
        [Min(0f)] public float mouseSensitivity = 0.22f;
        [Tooltip("Degrees per second at full right-stick deflection.")]
        [Min(0f)] public float gamepadLookSpeed = 240f;
        public bool invertY;
        [Range(10f, 89f)] public float pitchLimit = 85f;
        [Range(50f, 110f)] public float fieldOfView = 75f;

        [Header("View motion (camera only; never affects collision)")]
        [Tooltip("Master scale for bob, sway, roll and landing dip. 0 turns them off (comfort setting, GDD 6.2).")]
        [Range(0f, 1.5f)] public float viewBobScale = 1f;
        [Tooltip("Metres walked per footfall.")]
        [Min(0.2f)] public float stepLength = 0.75f;
        [Tooltip("How far the eye drops at each footfall (m).")]
        [Range(0f, 0.15f)] public float bobVerticalAmplitude = 0.035f;
        [Tooltip("Side-to-side head sway over the planted foot (m).")]
        [Range(0f, 0.1f)] public float bobLateralAmplitude = 0.022f;
        [Tooltip("Roll that follows the sway (degrees).")]
        [Range(0f, 3f)] public float bobRollDegrees = 0.45f;
        [Tooltip("Roll into a strafe at full speed (degrees).")]
        [Range(0f, 5f)] public float strafeRollDegrees = 1.2f;
        [Tooltip("Small crouch on take-off (m).")]
        [Range(0f, 0.1f)] public float jumpTakeoffDip = 0.035f;
        [Tooltip("Landing dip per m/s of impact speed (m).")]
        [Range(0f, 0.05f)] public float landingDipPerSpeed = 0.022f;
        [Range(0f, 0.4f)] public float maxLandingDip = 0.2f;
        [Tooltip("Nod down while the landing dip is compressed (degrees per metre of dip).")]
        [Range(0f, 40f)] public float landingPitchPerMetre = 18f;
        [Tooltip("Spring that pulls the eye back after a dip. Higher = snappier.")]
        [Range(20f, 400f)] public float viewSpringStiffness = 140f;
        [Tooltip("Spring damping. Around 2*sqrt(stiffness) = no bounce; lower = slight bounce.")]
        [Range(1f, 60f)] public float viewSpringDamping = 19f;
        [Tooltip("Seconds the eye takes to follow a step up/down (hides the step pop). 0 = no smoothing.")]
        [Range(0f, 0.3f)] public float stepSmoothTime = 0.08f;

        [Header("Footstep audio (procedural placeholder until real recordings)")]
        [Range(0f, 1f)] public float footstepVolume = 0.35f;
        [Range(0f, 1f)] public float landingVolume = 0.6f;

        [Header("Interaction")]
        [Min(0.5f)] public float interactDistance = 2.5f;

        public float JumpSpeed => Mathf.Sqrt(2f * gravity * jumpHeight);

        /// <summary>Ch6 §2.4b N5: the lowest ice acceleration allowed (the player must always be able to stop on ice).</summary>
        public const float MinIceAcceleration = 0.5f;

        /// <summary>Ice acceleration with input, validated (≥ <see cref="MinIceAcceleration"/>).</summary>
        public float IceAcceleration => Mathf.Max(MinIceAcceleration, iceAcceleration);

        /// <summary>Ice deceleration without input, validated (≥ 0).</summary>
        public float IceDeceleration => Mathf.Max(0f, iceDeceleration);
    }
}
