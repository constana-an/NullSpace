using UnityEngine;
using UnityEngine.InputSystem;

namespace NullSpace.Player
{
    /// <summary>
    /// Assembles the player rig in code so the prefab (PF_Player) is a generated artefact, never hand-edited:
    /// Player (CapsuleCollider, kinematic Rigidbody, PlayerGravity, PlayerMotor, PlayerRespawn, PlayerInputController,
    /// InteractionController) / PlayerCamera (Camera, AudioListener, PlayerCamera) at eye height.
    /// </summary>
    public static class PlayerRigBuilder
    {
        public const string RootName = "Player";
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

            var cameraGo = new GameObject(CameraName) { tag = "MainCamera" };
            cameraGo.transform.SetParent(root.transform, false);
            cameraGo.transform.localPosition = Vector3.up * (tuning.eyeHeight - tuning.height * 0.5f);
            var camera = cameraGo.AddComponent<Camera>();
            camera.nearClipPlane = 0.05f;
            camera.fieldOfView = tuning.fieldOfView;
            cameraGo.AddComponent<AudioListener>();
            var playerCamera = cameraGo.AddComponent<PlayerCamera>();
            playerCamera.Tuning = tuning;
            playerCamera.Body = root.transform;
            playerCamera.ViewCamera = camera;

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
