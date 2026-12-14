using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NullSpace.Player
{
    public interface IFrameSession
    {
        void Cycle(int step);
        void Confirm();
        void Cancel();
    }

    /// <summary>
    /// Reads the "Player" (and, in editor/dev builds, "Debug") action maps and forwards intents to the player
    /// components and the ROTATE verb (RoomRotationController). Never touches the room graph or geometry (GDD 7.4).
    /// While ROTATE is previewing or turning, movement, jump and interact are frozen; looking always works (§1.5).
    /// Esc (when no mode is open) toggles the pause menu; Reset Puzzle goes to the PuzzleDirector. While the puzzle is
    /// resetting or complete, or the game is paused, only Pause and Reset Puzzle are read.
    /// Works on a private copy of the actions asset so tests and multiple players never share enable state.
    ///
    /// Input hygiene (S6C, Issues #24): whenever input is not being read (any <see cref="BlockReason"/>: pause,
    /// completion / reset, door transition, ROTATE / CONNECT modes, app focus lost, this component disabled) the motor
    /// gets <see cref="PlayerMotor.ClearInput"/> - zero move, no buffered jump - every frame, so a value read earlier
    /// can never keep driving the body. Focus changes also reset the keyboard and the actions (Input System docs:
    /// state that changed while unfocused is unknown). Every press / release of a Move key, every Move change and
    /// every forced stop is written to Player.log as <c>[Playtest] input ...</c>.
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
        [SerializeField] RoomScaleController scale;
        [SerializeField] ConnectController connect;
        FoldController fold;
        CutInteraction cut;
        [SerializeField] DoorTraversalController traversal;
        [SerializeField] PuzzleDirector puzzle;

        public InputActionAsset Actions { get => actions; set => actions = value; }
        public PlayerMotor Motor { get => motor; set => motor = value; }
        public PlayerCamera PlayerCamera { get => playerCamera; set => playerCamera = value; }
        public InteractionController Interaction { get => interaction; set => interaction = value; }
        public PlayerGravity Gravity { get => gravity; set => gravity = value; }
        public PlayerRespawn Respawn { get => respawn; set => respawn = value; }
        public RoomRotationController Rotation { get => rotation; set => rotation = value; }
        /// <summary>Ch5 §1 SCALE (optional: only levels with a scalable room have one).</summary>
        public RoomScaleController Scale { get => scale; set => scale = value; }
        public ConnectController Connect { get => connect; set => connect = value; }
        public FoldController Fold { get => fold; set => fold = value; }
        public DoorTraversalController Traversal { get => traversal; set => traversal = value; }
        public PuzzleDirector Puzzle { get => puzzle; set => puzzle = value; }

        /// <summary>Scan (Tab) pressed: the scanner view toggles itself.</summary>
        public event System.Action ScanToggled;

        /// <summary>Standalone scenes without a PuzzleDirector can opt into the same hold-to-reset action.</summary>
        public event System.Action LocalResetRequested;

        /// <summary>
        /// Ch4 §5.2: RotateCycle (wheel / D-pad left-right) while no verb mode reads it: +1 = wheel up / right. The
        /// scanner's floor plan steps storeys with it; nothing else listens, so idle play is unchanged.
        /// </summary>
        public event System.Action<int> ScanCycled;

        /// <summary>A verb this level disables (SYS-02 <c>abilities</c>) was pressed: the HUD shows a lock icon.</summary>
        public event System.Action<PlayerVerb> VerbLocked;

        /// <summary>The scene's level settings (abilities); null in scenes without one = everything allowed.</summary>
        public LevelInfo Level { get => m_Level; set => m_Level = value; }

        LevelInfo m_Level;

        /// <summary>When false the mouse is free (Esc); click in the game view to capture it again.</summary>
        public bool LookCaptured { get; private set; }

        /// <summary>Why move input is not reaching the motor this frame ("" = it is). For the F3 overlay and tests.</summary>
        public string BlockReason { get; private set; } = "";

        // A12 (Ch5 dome look-up): a presentation that takes the view (e.g. BoulleeDomeReveal turning the camera to the
        // sky). While any hold is active, nothing is read (Suspend "cinematic_<reason>": no move, jump, look, verbs);
        // pause and Reset still work. Release reads input again from the next frame, with nothing carried over.
        readonly System.Collections.Generic.List<string> m_Holds = new System.Collections.Generic.List<string>();

        bool m_ReportedReady;

        /// <summary>A presentation holds the view (cinematic).</summary>
        public bool IsHeld => m_Holds.Count > 0;

        public void Hold(string reason)
        {
            if (!m_Holds.Contains(reason)) m_Holds.Add(reason);
        }

        public void Release(string reason) => m_Holds.Remove(reason);

        /// <summary>C5M I1: a held presentation may be skipped with Jump / Interact / Confirm (the keys the ending's title
        /// takes, EndingDirector). Only meaningful while <see cref="IsHeld"/>: nothing else reads these presses then, and
        /// the press is not carried over (Suspend clears the jump buffer; the next frame is no longer a press).</summary>
        public bool CinematicSkipPressed =>
            (m_Jump != null && m_Jump.WasPressedThisFrame()) || (m_Interact != null && m_Interact.WasPressedThisFrame())
            || (m_Confirm != null && m_Confirm.WasPressedThisFrame());

        /// <summary>C5M I1: any of the skip keys is down (a skip needs a fresh press after they were all up).</summary>
        public bool CinematicSkipHeld =>
            (m_Jump != null && m_Jump.IsPressed()) || (m_Interact != null && m_Interact.IsPressed())
            || (m_Confirm != null && m_Confirm.IsPressed());

        /// <summary>Interact went down this frame with input free and neither a cut nor an interactable took it
        /// (chapter 4 props: "put the chalk back").</summary>
        public bool InteractUnclaimed { get; private set; }

        /// <summary>Ch7 carry §2.4: the Cancel binding (right mouse / gamepad B) is held in Idle; a held item is shown up
        /// close (in modes the same button means "cancel", so it never inspects there).</summary>
        public bool InspectHeld { get; private set; }

        /// <summary>Interact or the primary button (left mouse / right trigger) is held: props that draw read it.</summary>
        public bool UseHeld => m_Interact != null && (m_Interact.IsPressed() || (LookCaptured && m_Confirm.IsPressed()));

        /// <summary>The Move action's value this frame, whether or not it reached the motor.</summary>
        public Vector2 RawMove { get; private set; }

        /// <summary>Mouse delta read this frame (counts) and the turn it produced (degrees), for the F3 overlay.</summary>
        public Vector2 LastLookCounts { get; private set; }
        public Vector2 LastLookDegrees { get; private set; }

        /// <summary>The application has focus, as far as this reader knows (OnApplicationFocus and the keyboard state).</summary>
        public bool HasFocus => m_AppFocused && (Keyboard.current == null || Keyboard.current.enabled);

        /// <summary>F3 (dev / debug builds, or <c>-devtools</c>): the debug overlay toggles itself.</summary>
        public event System.Action DebugOverlayToggled;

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
        InputAction m_DebugOverlay, m_FoldMode, m_RotateAxis, m_Undo, m_ScaleMode;
        float m_LastCycleTime = float.NegativeInfinity;
        float m_LastScanCycleTime = float.NegativeInfinity;
        float m_LastStrafe;

        bool m_AppFocused = true;
        bool m_WasFocused = true;
        string m_LoggedBlock = "";
        Vector2 m_LoggedMove;
        float m_DriftTime;
        bool m_DriftLogged;
        bool m_IceSlideLogged;

        void Awake()
        {
            m_Runtime = Instantiate(actions);
            InputBindings.Load(m_Runtime); // step 5: the player's rebound keys
            InputBindings.Changed += ReloadBindings;
            InputActionMap player = m_Runtime.FindActionMap("Player", true);
            m_Move = player.FindAction("Move", true);
            m_Look = player.FindAction("Look", true);
            m_Jump = player.FindAction("Jump", true);
            m_Interact = player.FindAction("Interact", true);
            m_Confirm = player.FindAction("Confirm", true);
            m_Pause = player.FindAction("Pause", true);
            m_RotateMode = player.FindAction("RotateMode", true);
            m_RotateAxis = player.FindAction("RotateAxis", true);
            m_RotateExecute = player.FindAction("RotateExecute", true);
            m_RotateCycle = player.FindAction("RotateCycle", true);
            m_Cancel = player.FindAction("Cancel", true);
            m_CycleComfort = player.FindAction("CycleComfort", true);
            m_Scan = player.FindAction("Scan", true);
            m_ConnectMode = player.FindAction("ConnectMode", true);
            m_FoldMode = player.FindAction("FoldMode", true);
            m_ResetPuzzle = player.FindAction("ResetPuzzle", true);
            m_Undo = player.FindAction("Undo", true);
            m_ScaleMode = player.FindAction("ScaleMode", true);

            InputActionMap debug = m_Runtime.FindActionMap("Debug");
            m_CycleGravity = debug?.FindAction("CycleGravity");
            m_Respawn = debug?.FindAction("Respawn");
            m_DebugOverlay = debug?.FindAction("DebugOverlay");
        }

        /// <summary>Dev tools (Debug action map: F3 overlay, G gravity, F8 respawn): debug builds or <c>-devtools</c>.</summary>
        public static bool DevToolsEnabled =>
            Debug.isDebugBuild || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-devtools") >= 0;

        void OnEnable()
        {
            m_Runtime.FindActionMap("Player").Enable();
            if (DevToolsEnabled) m_Runtime.FindActionMap("Debug")?.Enable();
            SetLookCaptured(!GamePause.IsPaused);
            GamePause.Changed += OnPauseChanged;
            if (DisableIme) Keyboard.current?.SetIMEEnabled(false);
        }

        /// <summary>
        /// Gameplay never types text, so the OS input method (Chinese / Japanese IME, macOS press-and-hold accents) is
        /// switched off for key events. <c>-keepIME</c> leaves it on (diagnostics: Issues #24).
        /// </summary>
        static bool DisableIme => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-keepIME") < 0;

        public bool DisableDebugMovement { get; set; }

        IFrameSession m_Frame;
        bool m_WaitForRelease;
        int m_FrameAxis;

        public void BeginFrame(IFrameSession session)
        {
            m_Frame = session;
            m_WaitForRelease = true;
            m_FrameAxis = 0;
            InspectHeld = false;
            Suspend("framing");
        }

        public void EndFrame(IFrameSession session)
        {
            if (m_Frame == session) m_Frame = null;
        }

        void UpdateFrame(float strafe)
        {
            Suspend("framing");
            TrackScheme(m_Move);
            TrackScheme(m_RotateCycle);
            TrackScheme(m_Confirm);
            TrackScheme(m_RotateExecute);
            if (GamePause.IsPaused || m_Pause.WasPressedThisFrame() || m_Cancel.WasPressedThisFrame()
                || m_ResetPuzzle.WasPressedThisFrame() || (puzzle != null && puzzle.BlocksInput))
            {
                m_Frame.Cancel();
                return;
            }
            float cycle = m_RotateCycle.ReadValue<float>();
            float axis = Mathf.Abs(strafe) >= StrafeThreshold ? strafe : cycle;
            int direction = Mathf.Abs(axis) > .1f ? (int)Mathf.Sign(axis) : 0;
            bool edge = direction != 0 && direction != m_FrameAxis;
            m_FrameAxis = direction;
            if (m_WaitForRelease)
            {
                m_WaitForRelease = m_Interact.IsPressed() || m_Confirm.IsPressed() || m_RotateExecute.IsPressed();
                return;
            }
            if (m_RotateExecute.WasPressedThisFrame() || (LookCaptured && m_Confirm.WasPressedThisFrame()))
                m_Frame.Confirm();
            else if (edge) m_Frame.Cycle(direction);
        }

        void OnDisable()
        {
            m_Frame?.Cancel();
            GamePause.Changed -= OnPauseChanged;
            m_Runtime.Disable();
            SetLookCaptured(false);
            // Nobody reads input any more: the motor must not keep the last value (Issues #24).
            Suspend("disabled");
        }

        void OnApplicationFocus(bool focused)
        {
            // Players only. In the Editor the Input System already routes keyboard input by Game view focus, and a
            // live Editor driven by tests is rarely the frontmost app; tests call NotifyFocusChanged instead.
            if (Application.isEditor) return;
            NotifyFocusChanged(focused);
        }

        /// <summary>Application focus changed (OnApplicationFocus; tests call it directly).</summary>
        public void NotifyFocusChanged(bool focused)
        {
            if (m_AppFocused == focused) return;
            m_AppFocused = focused;
            Log($"focus={(focused ? "gained" : "lost")}");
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
            if (scale == null) scale = FindAnyObjectByType<RoomScaleController>();
            if (connect == null) connect = FindAnyObjectByType<ConnectController>();
            if (fold == null) fold = FindAnyObjectByType<FoldController>();
            cut = GetComponent<CutInteraction>();
            if (traversal == null) traversal = FindAnyObjectByType<DoorTraversalController>();
            if (puzzle == null) puzzle = FindAnyObjectByType<PuzzleDirector>();
            if (puzzle != null) puzzle.StateChanged += OnPuzzleStateChanged;
            if (m_Level == null) m_Level = LevelInfo.Find();
            PlayerTuning t = motor.Tuning;
            Log($"start screen={Screen.width}x{Screen.height} dpi={Screen.dpi:0} fullscreen={Screen.fullScreenMode} " +
                $"ime={(DisableIme ? "off" : "on")} devtools={DevToolsEnabled} " +
                GameSettings.Describe(t.mouseSensitivity, t.invertY, t.fieldOfView, t.viewBobScale));
        }

        bool Allowed(PlayerVerb verb) => LevelInfo.IsAllowed(m_Level, verb);

        void RaiseLocked(PlayerVerb verb)
        {
            Debug.Log($"[Playtest] locked verb={verb}");
            VerbLocked?.Invoke(verb);
        }

        void ReloadBindings()
        {
            if (m_Runtime != null) InputBindings.Load(m_Runtime);
        }

        void OnDestroy()
        {
            InputBindings.Changed -= ReloadBindings;
            if (puzzle != null) puzzle.StateChanged -= OnPuzzleStateChanged;
            if (m_Runtime != null) Destroy(m_Runtime);
        }

        /// <summary>
        /// Pause menu, completion screen and Reset Puzzle. Returns true when gameplay input is suspended this frame.
        /// </summary>
        bool UpdateMeta(bool modeOpen)
        {
            bool resetTapped = m_ResetPuzzle.WasPressedThisFrame();
            if (resetTapped) TrackScheme(m_ResetPuzzle);
            // The reset key must be held (a brush of Backspace / L3 used to throw the run away); the pause menu's
            // button and "play again" stay one press. Settings own Backspace while open.
            bool canReset = puzzle != null ? puzzle.State == PuzzleState.Playing : LocalResetRequested != null;
            bool resetPressed = UpdateResetHold(canReset && !(GamePause.IsPaused && GamePause.HasSubScreen));
            if (resetPressed && puzzle == null)
            {
                GamePause.Resume();
                LocalResetRequested?.Invoke();
                return true;
            }
            bool undoPressed = !modeOpen && m_Undo.WasPressedThisFrame();
            if (m_Undo.WasPressedThisFrame()) TrackScheme(m_Undo);
            if (GamePause.IsPaused)
            {
                if (m_Pause.WasPressedThisFrame()) GamePause.Back();
                else if (GamePause.HasSubScreen) { } // Settings open: Backspace / Z belong to it, not to the puzzle
                else if (resetPressed && puzzle != null)
                {
                    GamePause.Resume();
                    puzzle.RequestPlayerReset(); // Ch4: the current zone in levels with zones
                }
                else if (undoPressed && puzzle != null)
                {
                    GamePause.Resume();
                    puzzle.RequestUndo();
                }
                return true;
            }
            if (resetPressed && puzzle != null) puzzle.RequestPlayerReset();
            if (puzzle != null && puzzle.BlocksInput)
            {
                // Completion screen: Jump (or a press of the reset key) means "play again" (no mouse needed).
                if (puzzle.IsComplete && (m_Jump.WasPressedThisFrame() || resetTapped))
                {
                    m_ResetConsumed = resetTapped; // the same press does not go on to fill the hold in the new run
                    puzzle.RequestReset();
                }
                return true;
            }
            if (!modeOpen && m_Pause.WasPressedThisFrame())
            {
                GamePause.Pause();
                return true;
            }
            if (!resetPressed && undoPressed && puzzle != null)
            {
                puzzle.RequestUndo();
                if (puzzle.ResetPending) return true;
            }
            return false;
        }

        /// <summary>How long the reset key must be held before Reset Puzzle (or the zone reset) starts.</summary>
        public const float ResetHoldSeconds = 0.6f;
        float m_ResetHeldFor;
        bool m_ResetConsumed;
        int m_ResetHoldFrame = -10;

        /// <summary>0–1 while the reset key is being held towards a reset (HUD ring); 0 otherwise.</summary>
        public float ResetHoldProgress => m_ResetHoldFrame >= Time.frameCount - 1 && !m_ResetConsumed
            ? Mathf.Clamp01(m_ResetHeldFor / ResetHoldSeconds) : 0f;

        /// <summary>
        /// Advances the hold on the reset key; true on the frame it reaches <see cref="ResetHoldSeconds"/> (once per
        /// press). Not allowed, or not read last frame (focus loss, a cinematic return before this), starts it over.
        /// </summary>
        bool UpdateResetHold(bool allowed)
        {
            bool down = m_ResetPuzzle.IsPressed();
            bool continuous = m_ResetHoldFrame == Time.frameCount - 1;
            m_ResetHoldFrame = Time.frameCount;
            if (!down)
            {
                if (m_ResetHeldFor > 0f && !m_ResetConsumed) Log($"reset hold released after={m_ResetHeldFor:0.00}s (no reset)");
                m_ResetHeldFor = 0f;
                m_ResetConsumed = false;
                return false;
            }
            if (!allowed || !continuous || m_ResetPuzzle.WasPressedThisFrame()) m_ResetHeldFor = 0f;
            if (!allowed || m_ResetConsumed) return false;
            m_ResetHeldFor += GameClock.UnscaledDeltaTime;
            if (m_ResetHeldFor < ResetHoldSeconds) return false;
            m_ResetConsumed = true;
            m_ResetHeldFor = 0f;
            Log("reset hold complete");
            return true;
        }

        // GDD 7.10 states, by priority: Transitioning (frozen) > Rotate preview/rotating > Connect select > Idle.
        void Update()
        {
            LogMoveKeys();
            InteractUnclaimed = false;
            InspectHeld = false;
            Vector2 raw = m_Move.ReadValue<Vector2>();
            RawMove = raw;
            if ((raw - m_LoggedMove).sqrMagnitude > 1e-4f)
            {
                Log($"move=({raw.x:0.00},{raw.y:0.00}) control={m_Move.activeControl?.path ?? "none"}");
                m_LoggedMove = raw;
            }
            LastLookCounts = Vector2.zero;
            LastLookDegrees = Vector2.zero;

            // Focus: lost = read nothing; regained = forget everything the devices claimed while we were away.
            bool focused = HasFocus;
            if (focused != m_WasFocused)
            {
                m_WasFocused = focused;
                ResetInputState(focused ? "focus_regained" : "focus_lost");
            }
            if (!focused)
            {
                Suspend("unfocused");
                return;
            }
            if (m_Frame != null)
            {
                UpdateFrame(raw.x);
                return;
            }
            if (m_DebugOverlay != null && m_DebugOverlay.WasPressedThisFrame()) DebugOverlayToggled?.Invoke();

            RotateMode mode = rotation != null ? rotation.Mode : RotateMode.Idle;
            ConnectMode connectMode = connect != null ? connect.Mode : ConnectMode.Idle;
            FoldMode foldMode = fold != null ? fold.Mode : FoldMode.Idle;
            bool selectingFold = foldMode == FoldMode.SelectSource || foldMode == FoldMode.SelectTarget;
            bool folding = foldMode == FoldMode.Folding;
            bool transitioning = traversal != null && traversal.IsTransitioning;
            bool previewing = mode == RotateMode.Preview;
            bool connecting = connectMode != ConnectMode.Idle;
            RoomScaleMode scaleMode = scale != null ? scale.Mode : RoomScaleMode.Idle;
            bool scalePreviewing = scaleMode == RoomScaleMode.Preview;
            bool backPressed = m_Pause.WasPressedThisFrame() || m_Cancel.WasPressedThisFrame();
            if (m_Grab != null && !m_Grab.IsGrabbed) m_Grab = null; // let go elsewhere (Reset, Undo, checkpoint)
            bool cranking = m_Grab != null;

            if (puzzle != null && puzzle.FinaleWatch && !GamePause.IsPaused)
            {
                // Ch5 night finale: the show plays where the player stands; they may look round, not move.
                Suspend("finale_watch");
                if (LookCaptured) ApplyLook();
                return;
            }
            if (UpdateMeta(cranking || previewing || connecting || selectingFold || folding || mode == RotateMode.Rotating || scaleMode != RoomScaleMode.Idle || transitioning))
            {
                Suspend(GamePause.IsPaused ? "paused" : puzzle != null && puzzle.BlocksInput ? "puzzle_" + puzzle.State : "paused");
                return;
            }
            if (m_Holds.Count > 0)
            {
                Suspend("cinematic_" + m_Holds[m_Holds.Count - 1]);
                return;
            }

            // In a mode, Esc backs out of it instead of releasing the mouse.
            bool releasedCrank = false;
            if (cranking && (backPressed || m_Interact.WasPressedThisFrame()))
            {
                // Amendment §1.5: Interact / Esc / right mouse / B lets go of the crank.
                ReleaseGrab();
                cranking = false;
                releasedCrank = true;
            }
            else if (previewing && (backPressed || m_RotateMode.WasPressedThisFrame()))
            {
                rotation.Cancel();
                previewing = false;
            }
            else if (scalePreviewing && (backPressed || m_ScaleMode.WasPressedThisFrame()))
            {
                scale.Cancel();
                scalePreviewing = false;
            }
            else if (connecting && (backPressed || m_ConnectMode.WasPressedThisFrame()))
            {
                if (m_ConnectMode.WasPressedThisFrame()) connect.Exit();
                else connect.Back();
                connecting = connect.Mode != ConnectMode.Idle;
            }
            else if (selectingFold && !transitioning && mode == RotateMode.Idle
                     && (backPressed || m_FoldMode.WasPressedThisFrame()))
            {
                if (m_FoldMode.WasPressedThisFrame()) fold.Exit();
                else fold.Back();
                selectingFold = fold.Mode == FoldMode.SelectSource || fold.Mode == FoldMode.SelectTarget;
            }
            else if (!LookCaptured && m_Confirm.WasPressedThisFrame()) SetLookCaptured(true);

            TrackScheme(m_Move);
            TrackScheme(m_Look);
            TrackScheme(m_Jump);
            TrackScheme(m_Interact);
            TrackScheme(m_FoldMode);
            TrackScheme(m_ConnectMode);
            TrackScheme(m_RotateExecute);
            TrackScheme(m_RotateCycle);
            if (previewing) TrackScheme(m_RotateAxis);
            TrackScheme(m_ScaleMode);

            Vector2 move = raw;
            bool canMove = !cranking && mode == RotateMode.Idle && scaleMode == RoomScaleMode.Idle && connectMode == ConnectMode.Idle && !selectingFold && !transitioning;
            bool idle = canMove && !folding;
            if (cut != null)
            {
                bool cutAvailable = idle && (puzzle == null || !puzzle.ResetPending);
                cut.RefreshAim(cutAvailable);
                bool cutPressed = idle && m_Interact.WasPressedThisFrame() && cut.AimedCut != null;
                if (cutPressed && !Allowed(PlayerVerb.Cut)) RaiseLocked(PlayerVerb.Cut);
                if (cutAvailable && Allowed(PlayerVerb.Cut)) cut.Tick(cutPressed, m_Interact.IsPressed());
                else cut.CancelHold();
                if (cut.IsHolding) { canMove = false; idle = false; }
            }
            if (canMove)
            {
                if (!m_ReportedReady)
                {
                    Rendering.FrameTimeProbe.MovementReady(gameObject.scene);
                    m_ReportedReady = true;
                }
                motor.MoveInput = move;
                NoteReading();
                if (m_Jump.WasPressedThisFrame()) motor.RequestJump();
            }
            else
            {
                // Modes read the strafe keys themselves (direction / target cycling); the body stays put.
                if (cut != null && cut.IsHolding) Suspend("cut_hold");
                else if (cranking) Suspend(CrankReason, resetCycle: false);
                else if (selectingFold && !transitioning && mode == RotateMode.Idle)
                    Suspend("fold_" + foldMode, resetCycle: false);
                else ClearMotor(transitioning ? "transitioning" : mode != RotateMode.Idle ? "rotate_" + mode
                    : scaleMode != RoomScaleMode.Idle ? "scale_" + scaleMode : "connect_" + connectMode);
            }
            if (LookCaptured) ApplyLook();
            UpdateDriftWatch();
            InspectHeld = idle && !releasedCrank && m_Cancel.IsPressed();
            if (idle && !releasedCrank && m_Interact.WasPressedThisFrame() && (cut == null || cut.AimedCut == null))
            {
                // Ch5 §5: a hold-preview target (mirror crank) acts on release (tap) or previews while held;
                // a crank of a continuous mirror is grabbed instead (amendment §1.1).
                interaction.RefreshTarget();
                if (interaction.CurrentTarget is IGrabTurnInteractable grab && grab.GrabToTurn)
                {
                    if (grab.TryGrab())
                    {
                        m_Grab = grab;
                        Suspend(CrankReason, resetCycle: false);
                    }
                }
                else if (interaction.CurrentTarget is IHoldPreviewInteractable hold) BeginHold(hold);
                else InteractUnclaimed = !interaction.TryInteract();
                if (m_Frame != null) return;
            }
            else if (m_Hold != null) UpdateHold(idle);

            if (!folding && m_Scan.WasPressedThisFrame())
            {
                if (Allowed(PlayerVerb.Scan)) ScanToggled?.Invoke();
                else RaiseLocked(PlayerVerb.Scan);
            }

            bool rotatePressed = idle && m_RotateMode.WasPressedThisFrame();
            bool scalePressed = idle && m_ScaleMode.WasPressedThisFrame();
            if (rotatePressed && scalePressed)
            {
                // Ch5 §5: gamepad LB is contextual: SCALE in a scalable room, ROTATE everywhere else (O2: never both).
                bool inScalable = scale != null && scale.FindPlayerRoom() != null;
                rotatePressed = !inScalable;
                scalePressed = inScalable;
            }
            if (scalePressed && !Allowed(PlayerVerb.Scale)) { RaiseLocked(PlayerVerb.Scale); scalePressed = false; rotatePressed = false; }
            else if (scalePressed && scale != null) { scale.ToggleMode(); rotatePressed = false; }
            bool connectPressed = (idle || selectingFold) && !transitioning && mode == RotateMode.Idle
                && m_ConnectMode.WasPressedThisFrame();
            bool foldPressed = foldMode == FoldMode.Idle && (idle || connecting) && !folding && !transitioning && mode == RotateMode.Idle
                && m_FoldMode.WasPressedThisFrame();
            if (rotatePressed && !Allowed(PlayerVerb.Rotate)) RaiseLocked(PlayerVerb.Rotate);
            else if (rotatePressed && rotation != null) rotation.ToggleMode();
            else if (connectPressed && !Allowed(PlayerVerb.Connect)) RaiseLocked(PlayerVerb.Connect);
            else if (connectPressed && connect != null)
            {
                if (fold != null) fold.Exit();
                connect.Enter();
            }
            else if (foldPressed && !Allowed(PlayerVerb.Fold)) RaiseLocked(PlayerVerb.Fold);
            else if (foldPressed && fold != null)
            {
                if (connect != null) connect.Exit();
                if (fold.Enter()) Suspend("fold_" + fold.Mode);
            }
            else if (cranking) UpdateCrank(move.x);
            else if (previewing) UpdateRotatePreview(move.x);
            else if (scalePreviewing && scale.Mode == RoomScaleMode.Preview) UpdateScalePreview(move.x);
            else if (!transitioning && connecting && connectMode == connect.Mode) UpdateConnect(move.x);
            else if (!transitioning && selectingFold && foldMode == fold.Mode) UpdateFold(move.x);
            else if (idle && ScanCycled != null)
            {
                float cycle = m_RotateCycle.ReadValue<float>();
                if (Mathf.Abs(cycle) > 0.1f && NullSpace.Core.GameClock.UnscaledTime - m_LastScanCycleTime >= CycleRepeatDelay)
                {
                    m_LastScanCycleTime = NullSpace.Core.GameClock.UnscaledTime;
                    ScanCycled(cycle > 0f ? 1 : -1);
                }
            }
            m_LastStrafe = move.x;

            if (m_CycleComfort.WasPressedThisFrame())
            {
                RotationComfort comfort = ComfortSettings.CycleRotation();
                Debug.Log($"[Comfort] Rotation = {comfort}");
            }

            if (!DisableDebugMovement && m_CycleGravity != null && m_CycleGravity.WasPressedThisFrame())
            {
                gravity.SetDown(GravityAxis.Next(gravity.Down));
                Debug.Log($"[Debug] Gravity down = {gravity.Down}");
            }
            if (!DisableDebugMovement && m_Respawn != null && m_Respawn.WasPressedThisFrame() && idle) respawn.Respawn();
        }

        IHoldPreviewInteractable m_Hold;
        float m_HoldStart;

        /// <summary>Amendment §1.1: the <see cref="BlockReason"/> while a mirror crank is held.</summary>
        public const string CrankReason = "mirror_crank";
        IGrabTurnInteractable m_Grab;
        float m_LastCrankNotchTime = float.NegativeInfinity;

        /// <summary>A crank (continuous mirror) is held: movement is suspended, A / D turn the mirror.</summary>
        public bool Cranking => m_Grab != null && m_Grab.IsGrabbed;

        void ReleaseGrab()
        {
            IGrabTurnInteractable grab = m_Grab;
            m_Grab = null;
            grab?.Release();
        }

        /// <summary>
        /// Held crank: A / D (any strength past the dead zone), the left stick and a held D-pad turn continuously; a
        /// wheel notch turns <c>MirrorController.WheelNotchDegrees</c> (repeat delay as elsewhere, for trackpads).
        /// </summary>
        void UpdateCrank(float strafe)
        {
            float axis = Mathf.Abs(strafe) >= StrafeThreshold ? Mathf.Clamp(strafe, -1f, 1f) : 0f;
            float cycle = m_RotateCycle.ReadValue<float>();
            bool gamepadCycle = m_RotateCycle.activeControl?.device is Gamepad;
            if (gamepadCycle && Mathf.Abs(cycle) > 0.1f && axis == 0f) axis = Mathf.Sign(cycle);
            m_Grab.Turn(axis, Time.deltaTime);
            if (!gamepadCycle && Mathf.Abs(cycle) > 0.1f
                && NullSpace.Core.GameClock.UnscaledTime - m_LastCrankNotchTime >= CycleRepeatDelay)
            {
                m_LastCrankNotchTime = NullSpace.Core.GameClock.UnscaledTime;
                m_Grab.TurnNotches(cycle > 0f ? 1 : -1);
            }
        }

        /// <summary>Ch5 §5: Interact is held on a hold-preview target (pressed, not yet released or cancelled).</summary>
        public bool HoldingInteract => m_Hold != null;
        /// <summary>Ch5 §3.1.6: the held target is showing its preview.</summary>
        public bool HoldPreviewing { get; private set; }

        void BeginHold(IHoldPreviewInteractable target)
        {
            m_Hold = target;
            m_HoldStart = Time.time;
            HoldPreviewing = false;
        }

        /// <summary>Tap = interact on release; held past the target's threshold = preview until release (no interact).</summary>
        void UpdateHold(bool idle)
        {
            if (!idle) { CancelHold(); return; }
            interaction.RefreshTarget();
            if (!ReferenceEquals(interaction.CurrentTarget, m_Hold) || !m_Hold.CanInteract) { CancelHold(); return; }
            if (!m_Interact.IsPressed())
            {
                IHoldPreviewInteractable target = m_Hold;
                bool previewed = HoldPreviewing;
                CancelHold();
                if (!previewed) target.Interact();
                return;
            }
            if (!HoldPreviewing && Time.time - m_HoldStart >= m_Hold.PreviewHoldSeconds)
            {
                HoldPreviewing = true;
                m_Hold.BeginPreview();
            }
        }

        /// <summary>Turns the view by this frame's Look (mouse: a per-frame delta; stick: a rate).</summary>
        void ApplyLook()
        {
            Vector2 look = m_Look.ReadValue<Vector2>();
            if (m_Look.activeControl?.device is Gamepad)
            {
                Vector2 degrees = look * (motor.Tuning.gamepadLookSpeed * Time.deltaTime);
                playerCamera.AddLookDegrees(degrees);
                LastLookDegrees = degrees;
            }
            else
            {
                playerCamera.AddLook(look);
                LastLookCounts = look;
                LastLookDegrees = look * playerCamera.MouseSensitivity;
            }
        }

        /// <summary>Ends a hold without interacting (input suspended, target lost, released after a preview).</summary>
        void CancelHold()
        {
            if (m_Hold != null && HoldPreviewing) m_Hold.EndPreview();
            m_Hold = null;
            HoldPreviewing = false;
        }

        /// <summary>Input is not being read this frame: no move, no jump, no strafe edge; logged once per reason.</summary>
        void Suspend(string reason, bool resetCycle = true)
        {
            if (reason != CrankReason && m_Grab != null) ReleaseGrab(); // pause, focus loss, door, disable: let go
            CancelHold(); // Ch5: a held crank never keeps previewing (or fires on a later release) while input is blocked
            if (reason != "cut_hold" && cut != null) { cut.CancelHold(); cut.RefreshAim(false); }
            // Selection still reads strafe edges, so it keeps that edge while clearing movement and jump.
            if (resetCycle) m_LastStrafe = 0f;
            ClearMotor(reason);
        }

        void ClearMotor(string reason)
        {
            // A guided look (PlayerCamera.BeginGuide) only lives while nothing but the held crank suspends input.
            if (reason != CrankReason && playerCamera != null) playerCamera.CancelGuide();
            if (motor == null) return;
            Vector2 was = motor.MoveInput;
            bool hadJump = motor.JumpBuffered;
            motor.ClearInput();
            if (reason != m_LoggedBlock || was.sqrMagnitude > 1e-6f || hadJump)
            {
                Log($"force move=0 reason={reason} was=({was.x:0.00},{was.y:0.00}) jump={(hadJump ? "cleared" : "none")} " +
                    $"raw=({RawMove.x:0.00},{RawMove.y:0.00}) speed={motor.HorizontalSpeed:0.00}");
                m_LoggedBlock = reason;
            }
            BlockReason = reason;
        }

        void NoteReading()
        {
            if (m_LoggedBlock.Length > 0)
            {
                Log($"resume after={m_LoggedBlock} raw=({RawMove.x:0.00},{RawMove.y:0.00})");
                m_LoggedBlock = "";
            }
            BlockReason = "";
        }

        /// <summary>
        /// Forgets device and action state (focus changes): soft-resets the keyboard (and mouse buttons) so a key whose
        /// release happened in another app cannot stay down, and resets every action so no press is carried over.
        /// </summary>
        public void ResetInputState(string reason)
        {
            m_Frame?.Cancel();
            string held = DescribeHeldMoveKeys();
            if (Keyboard.current != null && Keyboard.current.enabled) InputSystem.ResetDevice(Keyboard.current);
            if (Mouse.current != null && Mouse.current.enabled) InputSystem.ResetDevice(Mouse.current);
            foreach (InputAction action in m_Runtime) action.Reset();
            Log($"reset reason={reason} held={held}");
            Suspend(reason);
            if (reason == "focus_regained" && DisableIme) Keyboard.current?.SetIMEEnabled(false);
        }

        /// <summary>The Move keys the keyboard reports as down, e.g. "S+D" ("-" for none).</summary>
        string DescribeHeldMoveKeys()
        {
            string held = "";
            foreach (InputControl control in m_Move.controls)
                if (control is UnityEngine.InputSystem.Controls.ButtonControl button && button.isPressed)
                    held += (held.Length > 0 ? "+" : "") + control.displayName;
            return held.Length > 0 ? held : "-";
        }

        /// <summary>Device-level truth for the playtest log: every press and release of a key bound to Move.</summary>
        void LogMoveKeys()
        {
            foreach (InputControl control in m_Move.controls)
            {
                if (!(control is UnityEngine.InputSystem.Controls.ButtonControl button)) continue;
                if (button.wasPressedThisFrame) Log($"key={control.displayName} press {Pose()}");
                if (button.wasReleasedThisFrame) Log($"key={control.displayName} release {Pose()}");
            }
        }

        /// <summary>
        /// Symptom detector: the body keeps sliding with no move input for 0.3 s (grounded deceleration stops it in
        /// ~0.1 s). Logged once per episode with everything needed to tell lost input from physics. Silent on ice
        /// (Ch6 §2.4b), where a glide logs <c>input slide speed=…</c> once instead.
        /// </summary>
        void UpdateDriftWatch()
        {
            bool sliding = motor.MoveInput.sqrMagnitude < 1e-6f && motor.HorizontalSpeed > 0.5f && !motor.InStasis;
            if (!sliding)
            {
                m_DriftTime = 0f;
                m_DriftLogged = false;
                m_IceSlideLogged = false;
                return;
            }
            // Ch6 §2.4b: gliding on ice with no input is the mechanic, not a lost key release. One line per glide.
            if (motor.OnIce)
            {
                m_DriftTime = 0f;
                if (!m_IceSlideLogged)
                {
                    m_IceSlideLogged = true;
                    Log($"slide speed={motor.HorizontalSpeed:0.00} {Pose()}");
                }
                return;
            }
            // Issue #80: in the air the body keeps its horizontal speed by design (air control only accelerates), so a
            // jump or a fall with no keys held is not a lost key release. Only ground time counts.
            if (!motor.IsGrounded)
            {
                m_DriftTime = 0f;
                return;
            }
            m_DriftTime += Time.deltaTime;
            if (m_DriftTime >= 0.3f && !m_DriftLogged)
            {
                m_DriftLogged = true;
                Log($"drift {Pose()} grounded={motor.IsGrounded} for={m_DriftTime:0.00}s " +
                    $"raw=({RawMove.x:0.00},{RawMove.y:0.00}) held={DescribeHeldMoveKeys()}");
            }
        }

        string Pose()
        {
            if (motor == null) return "";
            Vector3 feet = motor.FeetPosition;
            return $"pos=({feet.x:0.00},{feet.y:0.00},{feet.z:0.00}) yaw={motor.transform.eulerAngles.y:0.0} speed={motor.HorizontalSpeed:0.00}";
        }

        static void Log(string message) =>
            Debug.Log($"[Playtest] input {message} t={NullSpace.Core.GameClock.UnscaledTime:0.000}");

        void UpdateFold(float strafe)
        {
            int step = ReadCycleStep(strafe);
            if (step != 0) fold.Cycle(step);
            bool confirm = m_RotateExecute.WasPressedThisFrame() || m_Interact.WasPressedThisFrame()
                || (LookCaptured && m_Confirm.WasPressedThisFrame());
            if (confirm) fold.Confirm();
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
            if (Mathf.Abs(cycle) > 0.1f && NullSpace.Core.GameClock.UnscaledTime - m_LastCycleTime >= CycleRepeatDelay)
            {
                m_LastCycleTime = NullSpace.Core.GameClock.UnscaledTime;
                // Wheel down (negative) moves down the list.
                return cycle > 0f ? -1 : 1;
            }
            return 0;
        }

        void UpdateRotatePreview(float strafe)
        {
            if (m_RotateAxis.WasPressedThisFrame()) rotation.CycleAxis();
            // Scroll wheel (one notch → one switch; trackpads send streams, hence the repeat delay), D-pad, or the
            // strafe keys pressed this frame.
            if (ReadCycleStep(strafe) != 0) rotation.CycleDirection();

            bool confirm = m_RotateExecute.WasPressedThisFrame() || (LookCaptured && m_Confirm.WasPressedThisFrame());
            if (confirm) rotation.Confirm();
        }

        void UpdateScalePreview(float strafe)
        {
            int step = ReadCycleStep(strafe);
            if (step != 0) scale.Cycle(step);
            bool confirm = m_RotateExecute.WasPressedThisFrame() || (LookCaptured && m_Confirm.WasPressedThisFrame());
            if (confirm) scale.Confirm();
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
