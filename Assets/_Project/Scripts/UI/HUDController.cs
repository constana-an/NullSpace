using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;
using UnityEngine.UIElements;

namespace NullSpace.UI
{
    /// <summary>Exploration HUD (GDD 5.3 / C-16): centre crosshair and a "[key] VERB" prompt for the current target;
    /// ROTATE mode hint, rejection toasts (icon + text) and the reduced-motion fade (GDD v1.1 §1.5); first-minutes hints
    /// (move, then scan once a door has been spotted through a window, v1.1 §4.7 steps 1–2) and the reset / completion
    /// fades.
    /// Key labels come from the active input binding (GDD v1.1 amendments B7: never hard-code keys in UI).
    /// Text is ASCII until the CJK font is in.</summary>
    [RequireComponent(typeof(UIDocument))]
    public class HUDController : MonoBehaviour
    {
        const string VisibleClass = "prompt--visible";
        const string ToastVisibleClass = "toast--visible";
        const string ToastInfoClass = "toast--info";
        const string HintVisibleClass = "rotate-hint--visible";
        const float ToastSeconds = 2.2f;
        const string TutorialVisibleClass = "tutorial-hint--visible";
        const float MoveHintDistance = 1.5f;
        const float ScanHintSeconds = 12f;

        [SerializeField] InteractionController interaction;
        [SerializeField] PlayerInputController input;
        [SerializeField] RoomRotationController rotation;
        [SerializeField] ConnectController connect;
        [SerializeField] DoorTraversalController traversal;
        [SerializeField] PuzzleDirector puzzle;
        [SerializeField] SocketGazeDiscovery discovery;

        Label m_Prompt, m_Hint, m_ToastText, m_Tutorial;
        VisualElement m_Toast, m_Fade;
        float m_ToastUntil;
        bool m_MoveHintDone;
        Vector3 m_StartPosition;
        float m_ScanHintUntil;

        /// <summary>Current first-minutes hint, empty when hidden (for tests).</summary>
        public string TutorialText { get; private set; } = "";

        /// <summary>Current toast text, empty when hidden (for tests).</summary>
        public string ToastText => Time.time < m_ToastUntil && m_ToastText != null ? m_ToastText.text : "";

        void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            m_Prompt = root.Q<Label>("prompt");
            m_Hint = root.Q<Label>("rotate-hint");
            m_Toast = root.Q("toast");
            m_ToastText = root.Q<Label>("toast-text");
            m_Fade = root.Q("fade");
            m_Tutorial = root.Q<Label>("tutorial-hint");
            ComfortSettings.RotationComfortChanged += OnComfortChanged;
        }

        void OnDisable()
        {
            ComfortSettings.RotationComfortChanged -= OnComfortChanged;
            if (rotation != null) rotation.Rejected -= OnRejected;
            if (connect != null)
            {
                connect.Rejected -= OnConnectRejected;
                connect.Connected -= OnConnected;
            }
            if (traversal != null)
            {
                traversal.Blocked -= OnBlocked;
                traversal.Traversed -= OnTraversed;
            }
            if (discovery != null) discovery.Discovered -= OnSpotted;
            if (input != null) input.ScanToggled -= OnScan;
        }

        void Start()
        {
            if (interaction == null) interaction = FindAnyObjectByType<InteractionController>();
            if (input == null) input = FindAnyObjectByType<PlayerInputController>();
            if (rotation == null) rotation = FindAnyObjectByType<RoomRotationController>();
            if (rotation != null) rotation.Rejected += OnRejected;
            if (connect == null) connect = FindAnyObjectByType<ConnectController>();
            if (connect != null)
            {
                connect.Rejected += OnConnectRejected;
                connect.Connected += OnConnected;
            }
            if (traversal == null) traversal = FindAnyObjectByType<DoorTraversalController>();
            if (traversal != null)
            {
                traversal.Blocked += OnBlocked;
                traversal.Traversed += OnTraversed;
            }
            if (puzzle == null) puzzle = FindAnyObjectByType<PuzzleDirector>();
            if (discovery == null) discovery = FindAnyObjectByType<SocketGazeDiscovery>();
            if (discovery != null) discovery.Discovered += OnSpotted;
            if (input != null)
            {
                input.ScanToggled += OnScan;
                m_StartPosition = input.transform.position;
            }
        }

        void Update()
        {
            RotateMode mode = rotation != null ? rotation.Mode : RotateMode.Idle;

            if (m_Prompt != null)
            {
                bool connecting = connect != null && connect.Mode != ConnectMode.Idle;
                var target = interaction != null && mode == RotateMode.Idle && !connecting ? interaction.CurrentTarget : null;
                bool visible = target != null;
                m_Prompt.EnableInClassList(VisibleClass, visible);
                if (visible) m_Prompt.text = $"[{Key("Interact")}]  {target.Verb}";
            }

            if (m_Hint != null)
            {
                bool previewing = mode == RotateMode.Preview;
                ConnectMode connectMode = connect != null ? connect.Mode : ConnectMode.Idle;
                m_Hint.EnableInClassList(HintVisibleClass, previewing || connectMode != ConnectMode.Idle);
                if (connectMode == ConnectMode.SelectSource)
                {
                    string aimed = connect.AimedSocket != null ? RoomGraphManager.ShortName(connect.AimedSocket) : "--";
                    m_Hint.text = $"CONNECT  aim at a red door: {aimed}   [{Key("RotateExecute")}] select   [{Key("Cancel")}] cancel";
                }
                else if (connectMode == ConnectMode.SelectTarget)
                {
                    m_Hint.text = $"CONNECT  {RoomGraphManager.ShortName(connect.Source)} -> {RoomGraphManager.ShortName(connect.Target)}   " +
                                  $"[{Key("RotateCycle")}] choose   [{Key("RotateExecute")}] link   [{Key("Cancel")}] back";
                }
                else if (previewing)
                {
                    string strafe = input != null ? input.StrafeLabel : "";
                    string cycle = Key("RotateCycle") + (strafe.Length > 0 ? $" / {strafe}" : "");
                    string direction = rotation.Direction > 0 ? "+90" : "-90";
                    m_Hint.text = $"ROTATE {direction}   [{cycle}] switch   [{Key("RotateExecute")}] rotate   " +
                                  $"[{Key("Cancel")}] cancel   ({ComfortSettings.Label(ComfortSettings.Rotation)}, [{Key("CycleComfort")}])";
                }
            }

            if (m_Toast != null) m_Toast.EnableInClassList(ToastVisibleClass, Time.time < m_ToastUntil);
            if (m_Fade != null)
                m_Fade.style.opacity = Mathf.Max(rotation != null ? rotation.FadeAlpha : 0f,
                    Mathf.Max(traversal != null ? traversal.FadeAlpha : 0f, puzzle != null ? puzzle.FadeAlpha : 0f));
            UpdateTutorial(mode);
        }

        void UpdateTutorial(RotateMode mode)
        {
            if (input == null) return;
            if (!m_MoveHintDone && (input.transform.position - m_StartPosition).sqrMagnitude > MoveHintDistance * MoveHintDistance)
                m_MoveHintDone = true;

            bool busy = mode != RotateMode.Idle || (connect != null && connect.Mode != ConnectMode.Idle)
                        || (puzzle != null && puzzle.BlocksInput);
            string text = "";
            if (!busy && Time.time < m_ScanHintUntil)
                text = $"DOOR SPOTTED   [{Key("Scan")}] SCAN";
            else if (!busy && !m_MoveHintDone)
            {
                string look = input.ActiveScheme == PlayerInputController.GamepadScheme ? Key("Look") : "MOUSE";
                text = $"[{Key("Move")}] MOVE   [{look}] LOOK";
            }
            TutorialText = text;
            if (m_Tutorial == null) return;
            m_Tutorial.EnableInClassList(TutorialVisibleClass, text.Length > 0);
            if (text.Length > 0) m_Tutorial.text = text;
        }

        void OnSpotted(string socketId)
        {
            ShowToast($"DISCOVERED {RoomGraphManager.ShortName(socketId)}", info: true);
            m_ScanHintUntil = Time.time + ScanHintSeconds;
        }

        void OnScan() => m_ScanHintUntil = 0f;

        // The scan hint belongs to the window it was spotted from.
        void OnTraversed(string source, string target, TraversalResult result) => m_ScanHintUntil = 0f;

        string Key(string action) => input != null ? input.BindingLabel(action) : "?";

        void OnRejected(RotationRejection rejection)
        {
            string text = RejectionText(rejection);
            if (!string.IsNullOrEmpty(text)) ShowToast(text, info: false);
        }

        void OnConnectRejected(string message) => ShowToast(message, info: false);

        void OnConnected(ConnectResult result)
        {
            string sealedNote = result.NewlySealed.Count > 0
                ? $"   SEALED {string.Join(", ", result.NewlySealed.Select(RoomGraphManager.ShortName))}" : "";
            ShowToast($"LINKED {RoomGraphManager.ShortName(result.Added.SourceSocketId)} <-> " +
                      $"{RoomGraphManager.ShortName(result.Added.TargetSocketId)}{sealedNote}", info: true);
        }

        void OnBlocked(string socketId) => ShowToast($"EXIT BLOCKED AT {RoomGraphManager.ShortName(socketId)}", info: false);

        void OnComfortChanged(RotationComfort comfort) => ShowToast($"ROTATION: {ComfortSettings.Label(comfort)}", info: true);

        void ShowToast(string text, bool info)
        {
            if (m_ToastText == null) return;
            m_ToastText.text = text;
            m_Toast.EnableInClassList(ToastInfoClass, info);
            m_ToastUntil = Time.time + ToastSeconds;
        }

        public static string RejectionText(RotationRejection rejection)
        {
            switch (rejection)
            {
                case RotationRejection.OutsideSafetyBand: return "MOVE CLOSER TO THE AXIS";
                case RotationRejection.InDoorway: return "STEP OUT OF THE DOORWAY";
                case RotationRejection.TargetPoseBlocked: return "BLOCKED: THE ROOM WOULD HIT YOU";
                case RotationRejection.NotRotatable:
                case RotationRejection.OccupantOutsideRoom: return "NOT IN A ROTATION CHAMBER";
                default: return null;
            }
        }
    }
}
