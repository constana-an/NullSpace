using NullSpace.Spatial;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NullSpace.Player
{
    /// <summary>
    /// Reads the "Player" (and, in editor/dev builds, "Debug") action maps and forwards intents to the player
    /// components. Never touches the room graph or geometry (GDD 7.4).
    /// Works on a private copy of the actions asset so tests and multiple players never share enable state.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class PlayerInputController : MonoBehaviour
    {
        public const string KeyboardMouseScheme = "Keyboard&Mouse";
        public const string GamepadScheme = "Gamepad";

        [SerializeField] InputActionAsset actions;
        [SerializeField] PlayerMotor motor;
        [SerializeField] PlayerCamera playerCamera;
        [SerializeField] InteractionController interaction;
        [SerializeField] PlayerGravity gravity;
        [SerializeField] PlayerRespawn respawn;

        public InputActionAsset Actions { get => actions; set => actions = value; }
        public PlayerMotor Motor { get => motor; set => motor = value; }
        public PlayerCamera PlayerCamera { get => playerCamera; set => playerCamera = value; }
        public InteractionController Interaction { get => interaction; set => interaction = value; }
        public PlayerGravity Gravity { get => gravity; set => gravity = value; }
        public PlayerRespawn Respawn { get => respawn; set => respawn = value; }

        /// <summary>When false the mouse is free (Esc); click in the game view to capture it again.</summary>
        public bool LookCaptured { get; private set; }

        /// <summary>Control scheme of the device used most recently; drives on-screen key labels.</summary>
        public string ActiveScheme { get; private set; } = KeyboardMouseScheme;

        /// <summary>Display name of the Interact binding for the active scheme, e.g. "E". UI must not hard-code keys.</summary>
        public string InteractLabel => m_Interact.GetBindingDisplayString(InputBinding.MaskByGroup(ActiveScheme));

        InputActionAsset m_Runtime;
        InputAction m_Move, m_Look, m_Jump, m_Interact, m_Confirm, m_Pause, m_CycleGravity, m_Respawn;

        void Awake()
        {
            m_Runtime = Instantiate(actions);
            InputActionMap player = m_Runtime.FindActionMap("Player", true);
            m_Move = player.FindAction("Move", true);
            m_Look = player.FindAction("Look", true);
            m_Jump = player.FindAction("Jump", true);
            m_Interact = player.FindAction("Interact", true);
            m_Confirm = player.FindAction("Confirm", true);
            m_Pause = player.FindAction("Pause", true);

            InputActionMap debug = m_Runtime.FindActionMap("Debug");
            m_CycleGravity = debug?.FindAction("CycleGravity");
            m_Respawn = debug?.FindAction("Respawn");
        }

        void OnEnable()
        {
            m_Runtime.FindActionMap("Player").Enable();
            if (Debug.isDebugBuild) m_Runtime.FindActionMap("Debug")?.Enable();
            SetLookCaptured(true);
        }

        void OnDisable()
        {
            m_Runtime.Disable();
            SetLookCaptured(false);
        }

        void OnDestroy()
        {
            if (m_Runtime != null) Destroy(m_Runtime);
        }

        void Update()
        {
            if (m_Pause.WasPressedThisFrame()) SetLookCaptured(false);
            else if (!LookCaptured && m_Confirm.WasPressedThisFrame()) SetLookCaptured(true);

            TrackScheme(m_Move);
            TrackScheme(m_Look);
            TrackScheme(m_Jump);
            TrackScheme(m_Interact);

            motor.MoveInput = m_Move.ReadValue<Vector2>();
            if (m_Jump.WasPressedThisFrame()) motor.RequestJump();
            if (LookCaptured)
            {
                Vector2 look = m_Look.ReadValue<Vector2>();
                // Mouse gives a per-frame delta; a stick gives a rate.
                if (m_Look.activeControl?.device is Gamepad)
                    playerCamera.AddLookDegrees(look * (motor.Tuning.gamepadLookSpeed * Time.deltaTime));
                else
                    playerCamera.AddLook(look);
            }
            if (m_Interact.WasPressedThisFrame()) interaction.TryInteract();

            if (m_CycleGravity != null && m_CycleGravity.WasPressedThisFrame())
            {
                gravity.SetDown(GravityAxis.Next(gravity.Down));
                Debug.Log($"[Debug] Gravity down = {gravity.Down}");
            }
            if (m_Respawn != null && m_Respawn.WasPressedThisFrame()) respawn.Respawn();
        }

        void TrackScheme(InputAction action)
        {
            InputDevice device = action.activeControl?.device;
            if (device == null) return;
            ActiveScheme = device is Gamepad ? GamepadScheme : KeyboardMouseScheme;
        }

        void SetLookCaptured(bool captured)
        {
            LookCaptured = captured;
            Cursor.lockState = captured ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !captured;
        }
    }
}
