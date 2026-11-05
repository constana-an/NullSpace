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
        [SerializeField] LevelInfo level;

        const string LockVisibleClass = "lock-icon--visible";
        const float LockSeconds = 1.2f;
        const float VerbHintSeconds = 15f;

        Label m_Prompt, m_Hint, m_ToastText, m_Tutorial;
        VisualElement m_Toast, m_Fade, m_Lock;
        float m_ToastUntil;
        float m_LockUntil;
        bool m_MoveHintDone;
        Vector3 m_StartPosition;

        // SYS-02 first-time hints: each trigger fires once; the most recent one shows until used, superseded or timed out.
        readonly System.Collections.Generic.List<LevelHint> m_Hints = new System.Collections.Generic.List<LevelHint>();
        readonly System.Collections.Generic.HashSet<HintTrigger> m_Fired = new System.Collections.Generic.HashSet<HintTrigger>();
        HintVerb? m_ActiveHint;
        string m_ActiveKey;
        float m_ActiveUntil;
        bool m_ActiveClearsOnTraversal;
        bool m_TraversalPending;
        bool m_MoveHintEnabled;

        /// <summary>Current first-minutes hint, empty when hidden (for tests).</summary>
        public string TutorialText { get; private set; } = "";

        /// <summary>Lock icon for a disabled verb is showing (SYS-02; icon only, no text).</summary>
        public bool LockIconVisible => Time.time < m_LockUntil;
        public PlayerVerb? LastLockedVerb { get; private set; }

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
            m_Lock = root.Q("lock-icon");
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
            if (input != null)
            {
                input.ScanToggled -= OnScan;
                input.VerbLocked -= OnVerbLocked;
            }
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
                input.VerbLocked += OnVerbLocked;
                m_StartPosition = input.transform.position;
            }
            if (level == null) level = LevelInfo.Find();
            m_Hints.AddRange(level != null ? level.Hints : LevelHint.Defaults());
            m_MoveHintEnabled = m_Hints.Exists(h => h.Trigger == HintTrigger.LevelStart && h.Verb == HintVerb.Move);
            if (rotation != null) rotation.ModeChanged += OnRotateModeChanged;
            if (connect != null) connect.ModeChanged += OnConnectModeChanged;
        }

        void OnDestroy()
        {
            if (rotation != null) rotation.ModeChanged -= OnRotateModeChanged;
            if (connect != null) connect.ModeChanged -= OnConnectModeChanged;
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
            if (m_Lock != null) m_Lock.EnableInClassList(LockVisibleClass, LockIconVisible);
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

            if (m_TraversalPending && (traversal == null || !traversal.IsTransitioning))
            {
                m_TraversalPending = false;
                Fire(HintTrigger.FirstTraversal);
            }
            if (rotation != null && !m_Fired.Contains(HintTrigger.EnterRotatableRoom) && rotation.FindPlayerRoom() != null)
                Fire(HintTrigger.EnterRotatableRoom);
            if (m_ActiveHint.HasValue && Time.time >= m_ActiveUntil) m_ActiveHint = null;

            bool busy = mode != RotateMode.Idle || (connect != null && connect.Mode != ConnectMode.Idle)
                        || (puzzle != null && puzzle.BlocksInput);
            string text = "";
            if (!busy && m_ActiveHint.HasValue)
                text = HintText(m_ActiveHint.Value, m_ActiveKey);
            else if (!busy && m_MoveHintEnabled && !m_MoveHintDone)
                text = HintText(HintVerb.Move, "hint.move");
            TutorialText = text;
            if (m_Tutorial == null) return;
            m_Tutorial.EnableInClassList(TutorialVisibleClass, text.Length > 0);
            if (text.Length > 0) m_Tutorial.text = text;
        }

        string HintText(HintVerb verb, string key)
        {
            switch (verb)
            {
                case HintVerb.Move:
                    string look = input.ActiveScheme == PlayerInputController.GamepadScheme ? Key("Look") : UiText.Get("hint.mouse");
                    return UiText.Get("hint.move", Key("Move"), look);
                case HintVerb.Scan: return UiText.Get(key, Key("Scan"));
                case HintVerb.Rotate: return UiText.Get(key, Key("RotateMode"));
                case HintVerb.Connect: return UiText.Get(key, Key("ConnectMode"));
                default: return "";
            }
        }

        /// <summary>Shows every hint listed for <paramref name="trigger"/> (once per level; disabled verbs never).</summary>
        void Fire(HintTrigger trigger)
        {
            if (!m_Fired.Add(trigger)) return;
            foreach (LevelHint hint in m_Hints)
            {
                if (hint.Trigger != trigger || hint.Verb == HintVerb.Move) continue;
                if (!LevelInfo.IsAllowed(level, VerbOf(hint.Verb))) continue;
                m_ActiveHint = hint.Verb;
                m_ActiveKey = hint.Verb == HintVerb.Scan && trigger == HintTrigger.DoorSpotted ? "hint.scanSpotted"
                    : hint.Verb == HintVerb.Scan ? "hint.scan"
                    : hint.Verb == HintVerb.Rotate ? "hint.rotate" : "hint.connect";
                m_ActiveUntil = Time.time + (hint.Verb == HintVerb.Scan ? ScanHintSeconds : VerbHintSeconds);
                // A "door spotted" hint belongs to the window it was spotted from.
                m_ActiveClearsOnTraversal = trigger == HintTrigger.DoorSpotted;
            }
        }

        static PlayerVerb VerbOf(HintVerb verb) =>
            verb == HintVerb.Rotate ? PlayerVerb.Rotate : verb == HintVerb.Connect ? PlayerVerb.Connect : PlayerVerb.Scan;

        void ClearHint(HintVerb verb)
        {
            if (m_ActiveHint == verb) m_ActiveHint = null;
        }

        void OnSpotted(string socketId)
        {
            ShowToast($"DISCOVERED {RoomGraphManager.ShortName(socketId)}", info: true);
            // Re-fires each time for the default scan hint (the prototype showed it on every sighting).
            m_Fired.Remove(HintTrigger.DoorSpotted);
            Fire(HintTrigger.DoorSpotted);
            RoomGraphManager graph = connect != null ? connect.Graph : FindAnyObjectByType<RoomGraphManager>();
            DoorSocketInfo info = graph != null ? graph.Graph.Socket(socketId) : null;
            if (info != null && info.IsReconfigurable) Fire(HintTrigger.RedDoorSpotted);
        }

        void OnScan() => ClearHint(HintVerb.Scan);

        void OnTraversed(string source, string target, TraversalResult result)
        {
            if (m_ActiveClearsOnTraversal && m_ActiveHint.HasValue) m_ActiveHint = null;
            if (!m_Fired.Contains(HintTrigger.FirstTraversal)) m_TraversalPending = true;
        }

        void OnRotateModeChanged(RotateMode mode)
        {
            if (mode != RotateMode.Idle) ClearHint(HintVerb.Rotate);
        }

        void OnConnectModeChanged(ConnectMode mode)
        {
            if (mode != ConnectMode.Idle) ClearHint(HintVerb.Connect);
        }

        void OnVerbLocked(PlayerVerb verb)
        {
            LastLockedVerb = verb;
            m_LockUntil = Time.time + LockSeconds;
        }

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
                case RotationRejection.ObjectBlocked: return "BOX IN THE WAY";
                case RotationRejection.NotRotatable:
                case RotationRejection.OccupantOutsideRoom: return "NOT IN A ROTATION CHAMBER";
                default: return null;
            }
        }
    }
}
