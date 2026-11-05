using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NullSpace.Player
{
    /// <summary>
    /// Reads the "Player" (and, in editor/dev builds, "Debug") action maps and forwards intents to the player
    /// components and the ROTATE verb (RoomRotationController). Never touches the room graph or geometry (GDD 7.4).
    /// While ROTATE is previewing or turning, movement, jump and interact are frozen; looking always works (§1.5).
    /// Esc (when no mode is open) toggles the pause menu; Reset Puzzle goes to the PuzzleDirector. While the puzzle is
    /// resetting or complete, or the game is paused, only Pause and Reset Puzzle are read.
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
        [Tooltip("Scene object; found at Start when left empty (the prefab cannot reference it).")]
        [SerializeField] RoomRotationController rotation;
        [SerializeField] ConnectController connect;
        [SerializeField] DoorTraversalController traversal;
        [SerializeField] PuzzleDirector puzzle;

        public InputActionAsset Actions { get => actions; set => actions = value; }
        public PlayerMotor Motor { get => motor; set => motor = value; }
        public PlayerCamera PlayerCamera { get => playerCamera; set => playerCamera = value; }
        public InteractionController Interaction { get => interaction; set => interaction = value; }
        public PlayerGravity Gravity { get => gravity; set => gravity = value; }
        public PlayerRespawn Respawn { get => respawn; set => respawn = value; }
        public RoomRotationController Rotation { get => rotation; set => rotation = value; }
        public ConnectController Connect { get => connect; set => connect = value; }
        public DoorTraversalController Traversal { get => traversal; set => traversal = value; }
        public PuzzleDirector Puzzle { get => puzzle; set => puzzle = value; }

        /// <summary>Scan (Tab) pressed: the scanner view toggles itself.</summary>
        public event System.Action ScanToggled;

        /// <summary>A verb this level disables (SYS-02 <c>abilities</c>) was pressed: the HUD shows a lock icon.</summary>
        public event System.Action<PlayerVerb> VerbLocked;

        /// <summary>The scene's level settings (abilities); null in scenes without one = everything allowed.</summary>
        public LevelInfo Level { get => m_Level; set => m_Level = value; }

        LevelInfo m_Level;

        /// <summary>When false the mouse is free (Esc); click in the game view to capture it again.</summary>
        public bool LookCaptured { get; private set; }

        /// <summary>Control scheme of the device used most recently; drives on-screen key labels.</summary>
        public string ActiveScheme { get; private set; } = KeyboardMouseScheme;

        /// <summary>Display name of the Interact binding for the active scheme, e.g. "E". UI must not hard-code keys.</summary>
        public string InteractLabel => m_Interact.GetBindingDisplayString(InputBinding.MaskByGroup(ActiveScheme));

        /// <summary>Display name of any Player action's binding for the active scheme ("" if unbound).</summary>
        public string BindingLabel(string actionName)
        {
            InputAction action = m_Runtime.FindActionMap("Player").FindAction(actionName);
            return action == null ? "" : action.GetBindingDisplayString(InputBinding.MaskByGroup(ActiveScheme));
        }

        /// <summary>The strafe keys of the Move binding, e.g. "A/D", for the ROTATE direction hint.</summary>
        public string StrafeLabel
        {
            get
            {
                string left = null, right = null;
                for (int i = 0; i < m_Move.bindings.Count; i++)
                {
                    InputBinding b = m_Move.bindings[i];
                    if (!b.isPartOfComposite || !InputBinding.MaskByGroup(ActiveScheme).Matches(b)) continue;
                    if (b.name == "left") left = m_Move.GetBindingDisplayString(i);
                    else if (b.name == "right") right = m_Move.GetBindingDisplayString(i);
                }
                return left != null && right != null ? $"{left}/{right}" : "";
            }
        }

        const float CycleRepeatDelay = 0.2f;
        const float StrafeThreshold = 0.5f;

        InputActionAsset m_Runtime;
        InputAction m_Move, m_Look, m_Jump, m_Interact, m_Confirm, m_Pause, m_CycleGravity, m_Respawn;
        InputAction m_RotateMode, m_RotateExecute, m_RotateCycle, m_Cancel, m_CycleComfort, m_Scan, m_ConnectMode, m_ResetPuzzle;
        float m_LastCycleTime = float.NegativeInfinity;
        float m_LastStrafe;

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
            m_RotateMode = player.FindAction("RotateMode", true);
            m_RotateExecute = player.FindAction("RotateExecute", true);
            m_RotateCycle = player.FindAction("RotateCycle", true);
            m_Cancel = player.FindAction("Cancel", true);
            m_CycleComfort = player.FindAction("CycleComfort", true);
            m_Scan = player.FindAction("Scan", true);
            m_ConnectMode = player.FindAction("ConnectMode", true);
            m_ResetPuzzle = player.FindAction("ResetPuzzle", true);

            InputActionMap debug = m_Runtime.FindActionMap("Debug");
            m_CycleGravity = debug?.FindAction("CycleGravity");
            m_Respawn = debug?.FindAction("Respawn");
        }

        void OnEnable()
        {
            m_Runtime.FindActionMap("Player").Enable();
            if (Debug.isDebugBuild) m_Runtime.FindActionMap("Debug")?.Enable();
            SetLookCaptured(!GamePause.IsPaused);
            GamePause.Changed += OnPauseChanged;
        }

        void OnDisable()
        {
            GamePause.Changed -= OnPauseChanged;
            m_Runtime.Disable();
            SetLookCaptured(false);
        }

        void OnPauseChanged(bool paused) => SetLookCaptured(!paused && (puzzle == null || !puzzle.IsComplete));

        void OnPuzzleStateChanged(PuzzleState state)
        {
            // The completion screen has buttons: free the mouse. Back to play: capture it again.
            if (state == PuzzleState.Complete) SetLookCaptured(false);
            else if (state == PuzzleState.Playing && !GamePause.IsPaused) SetLookCaptured(true);
        }

        void Start()
        {
            if (rotation == null) rotation = FindAnyObjectByType<RoomRotationController>();
            if (connect == null) connect = FindAnyObjectByType<ConnectController>();
            if (traversal == null) traversal = FindAnyObjectByType<DoorTraversalController>();
            if (puzzle == null) puzzle = FindAnyObjectByType<PuzzleDirector>();
            if (puzzle != null) puzzle.StateChanged += OnPuzzleStateChanged;
            if (m_Level == null) m_Level = LevelInfo.Find();
        }

        bool Allowed(PlayerVerb verb) => LevelInfo.IsAllowed(m_Level, verb);

        void RaiseLocked(PlayerVerb verb)
        {
            Debug.Log($"[Playtest] locked verb={verb}");
            VerbLocked?.Invoke(verb);
        }

        void OnDestroy()
        {
            if (puzzle != null) puzzle.StateChanged -= OnPuzzleStateChanged;
            if (m_Runtime != null) Destroy(m_Runtime);
        }

        /// <summary>
        /// Pause menu, completion screen and Reset Puzzle. Returns true when gameplay input is suspended this frame.
        /// </summary>
        bool UpdateMeta(bool modeOpen)
        {
            bool resetPressed = m_ResetPuzzle.WasPressedThisFrame();
            if (GamePause.IsPaused)
            {
                if (m_Pause.WasPressedThisFrame()) GamePause.Resume();
                else if (resetPressed && puzzle != null)
                {
                    GamePause.Resume();
                    puzzle.RequestReset();
                }
                return true;
            }
            if (resetPressed && puzzle != null) puzzle.RequestReset();
            if (puzzle != null && puzzle.BlocksInput)
            {
                // Completion screen: Jump also means "play again" (no mouse needed).
                if (puzzle.IsComplete && m_Jump.WasPressedThisFrame()) puzzle.RequestReset();
                return true;
            }
            if (!modeOpen && m_Pause.WasPressedThisFrame())
            {
                GamePause.Pause();
                return true;
            }
            return false;
        }

        // GDD 7.10 states, by priority: Transitioning (frozen) > Rotate preview/rotating > Connect select > Idle.
        void Update()
        {
            RotateMode mode = rotation != null ? rotation.Mode : RotateMode.Idle;
            ConnectMode connectMode = connect != null ? connect.Mode : ConnectMode.Idle;
            bool transitioning = traversal != null && traversal.IsTransitioning;
            bool previewing = mode == RotateMode.Preview;
            bool connecting = connectMode != ConnectMode.Idle;
            bool backPressed = m_Pause.WasPressedThisFrame() || m_Cancel.WasPressedThisFrame();

            if (UpdateMeta(previewing || connecting || mode == RotateMode.Rotating || transitioning))
            {
                motor.MoveInput = Vector2.zero;
                m_LastStrafe = 0f;
                return;
            }

            // In a mode, Esc backs out of it instead of releasing the mouse.
            if (previewing && (backPressed || m_RotateMode.WasPressedThisFrame()))
            {
                rotation.Cancel();
                previewing = false;
            }
            else if (connecting && (backPressed || m_ConnectMode.WasPressedThisFrame()))
            {
                if (m_ConnectMode.WasPressedThisFrame()) connect.Exit();
                else connect.Back();
                connecting = connect.Mode != ConnectMode.Idle;
            }
            else if (!LookCaptured && m_Confirm.WasPressedThisFrame()) SetLookCaptured(true);

            TrackScheme(m_Move);
            TrackScheme(m_Look);
            TrackScheme(m_Jump);
            TrackScheme(m_Interact);

            Vector2 move = m_Move.ReadValue<Vector2>();
            bool idle = mode == RotateMode.Idle && connectMode == ConnectMode.Idle && !transitioning;
            motor.MoveInput = idle ? move : Vector2.zero;
            if (idle && m_Jump.WasPressedThisFrame()) motor.RequestJump();
            if (LookCaptured)
            {
                Vector2 look = m_Look.ReadValue<Vector2>();
                // Mouse gives a per-frame delta; a stick gives a rate.
                if (m_Look.activeControl?.device is Gamepad)
                    playerCamera.AddLookDegrees(look * (motor.Tuning.gamepadLookSpeed * Time.deltaTime));
                else
                    playerCamera.AddLook(look);
            }
            if (idle && m_Interact.WasPressedThisFrame()) interaction.TryInteract();

            if (m_Scan.WasPressedThisFrame())
            {
                if (Allowed(PlayerVerb.Scan)) ScanToggled?.Invoke();
                else RaiseLocked(PlayerVerb.Scan);
            }

            bool rotatePressed = idle && m_RotateMode.WasPressedThisFrame();
            bool connectPressed = idle && m_ConnectMode.WasPressedThisFrame();
            if (rotatePressed && !Allowed(PlayerVerb.Rotate)) RaiseLocked(PlayerVerb.Rotate);
            else if (rotatePressed && rotation != null) rotation.ToggleMode();
            else if (connectPressed && !Allowed(PlayerVerb.Connect)) RaiseLocked(PlayerVerb.Connect);
            else if (connectPressed && connect != null) connect.Enter();
            else if (previewing) UpdateRotatePreview(move.x);
            else if (connecting && connectMode == connect.Mode) UpdateConnect(move.x);
            m_LastStrafe = move.x;

            if (m_CycleComfort.WasPressedThisFrame())
            {
                RotationComfort comfort = ComfortSettings.CycleRotation();
                Debug.Log($"[Comfort] Rotation = {comfort}");
            }

            if (m_CycleGravity != null && m_CycleGravity.WasPressedThisFrame())
            {
                gravity.SetDown(GravityAxis.Next(gravity.Down));
                Debug.Log($"[Debug] Gravity down = {gravity.Down}");
            }
            if (m_Respawn != null && m_Respawn.WasPressedThisFrame() && idle) respawn.Respawn();
        }

        void UpdateConnect(float strafe)
        {
            int step = ReadCycleStep(strafe);
            if (step != 0) connect.Cycle(step);
            bool confirm = m_RotateExecute.WasPressedThisFrame() || m_Interact.WasPressedThisFrame()
                           || (LookCaptured && m_Confirm.WasPressedThisFrame());
            if (confirm) connect.Confirm();
        }

        /// <summary>Scroll notch (with repeat delay for trackpads), D-pad, or a strafe key pressed this frame.</summary>
        int ReadCycleStep(float strafe)
        {
            if (Mathf.Abs(strafe) >= StrafeThreshold && Mathf.Abs(m_LastStrafe) < StrafeThreshold) return strafe > 0f ? 1 : -1;
            float cycle = m_RotateCycle.ReadValue<float>();
            if (Mathf.Abs(cycle) > 0.1f && Time.unscaledTime - m_LastCycleTime >= CycleRepeatDelay)
            {
                m_LastCycleTime = Time.unscaledTime;
                // Wheel down (negative) moves down the list.
                return cycle > 0f ? -1 : 1;
            }
            return 0;
        }

        void UpdateRotatePreview(float strafe)
        {
            // Scroll wheel (one notch → one switch; trackpads send streams, hence the repeat delay), D-pad, or the
            // strafe keys pressed this frame.
            if (ReadCycleStep(strafe) != 0) rotation.CycleDirection();

            bool confirm = m_RotateExecute.WasPressedThisFrame() || (LookCaptured && m_Confirm.WasPressedThisFrame());
            if (confirm) rotation.Confirm();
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
