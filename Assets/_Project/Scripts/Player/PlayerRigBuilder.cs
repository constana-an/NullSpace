using UnityEngine;
using UnityEngine.InputSystem;

namespace NullSpace.Player
{
    /// <summary>
    /// Assembles the player rig in code so the prefab (PF_Player) is a generated artefact, never hand-edited:
    /// Player (CapsuleCollider, kinematic Rigidbody, PlayerGravity, PlayerMotor, PlayerRespawn, PlayerFootstepAudio,
    /// InteractionController, PlayerInputController)
    ///   / ViewRoot at eye height (PlayerViewMotion: bob, dip, step smoothing — body space)
    ///     / PlayerCamera (Camera, AudioListener, PlayerCamera: pitch). The interaction ray starts here, so it always
    ///       matches the crosshair.
    /// </summary>
    public static class PlayerRigBuilder
    {
        public const string RootName = "Player";
        public const string ViewRootName = "ViewRoot";
        public const string CameraName = "PlayerCamera";

        public static GameObject Build(PlayerTuning tuning, InputActionAsset actions)
        {
            var root = new GameObject(RootName);
            root.SetActive(false); // defer Awake until everything is wired

            var gravity = root.AddComponent<PlayerGravity>();
            gravity.Tuning = tuning;

            var motor = root.AddComponent<PlayerMotor>();
            motor.Tuning = tuning;
            motor.ApplyCapsuleDimensions();
            var capsule = root.GetComponent<CapsuleCollider>();

            var respawn = root.AddComponent<PlayerRespawn>();

            var viewRoot = new GameObject(ViewRootName);
            viewRoot.transform.SetParent(root.transform, false);
            viewRoot.transform.localPosition = Vector3.up * (tuning.eyeHeight - tuning.height * 0.5f);
            var viewMotion = viewRoot.AddComponent<PlayerViewMotion>();
            viewMotion.Tuning = tuning;
            viewMotion.Motor = motor;

            var cameraGo = new GameObject(CameraName) { tag = "MainCamera" };
            cameraGo.transform.SetParent(viewRoot.transform, false);
            var camera = cameraGo.AddComponent<Camera>();
            camera.nearClipPlane = 0.05f;
            camera.fieldOfView = tuning.fieldOfView;
            cameraGo.AddComponent<AudioListener>();
            var playerCamera = cameraGo.AddComponent<PlayerCamera>();
            playerCamera.Tuning = tuning;
            playerCamera.Body = root.transform;
            playerCamera.ViewCamera = camera;

            var footsteps = root.AddComponent<PlayerFootstepAudio>();
            footsteps.Tuning = tuning;
            footsteps.Motor = motor;
            footsteps.ViewMotion = viewMotion;

            var interaction = root.AddComponent<InteractionController>();
            interaction.Tuning = tuning;
            interaction.ViewOrigin = cameraGo.transform;
            interaction.OwnCollider = capsule;

            var input = root.AddComponent<PlayerInputController>();
            input.Actions = actions;
            input.Motor = motor;
            input.PlayerCamera = playerCamera;
            input.Interaction = interaction;
            input.Gravity = gravity;
            input.Respawn = respawn;

            root.SetActive(true);
            return root;
        }
    }
}
