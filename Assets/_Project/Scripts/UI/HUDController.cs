using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Rooms;
using UnityEngine;
using UnityEngine.UIElements;

namespace NullSpace.UI
{
    /// <summary>Exploration HUD (GDD 5.3 / C-16): centre crosshair and a "[key] VERB" prompt for the current target;
    /// ROTATE mode hint, rejection toasts (icon + text) and the reduced-motion fade (GDD v1.1 §1.5).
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

        [SerializeField] InteractionController interaction;
        [SerializeField] PlayerInputController input;
        [SerializeField] RoomRotationController rotation;
        [SerializeField] ConnectController connect;
        [SerializeField] DoorTraversalController traversal;

        Label m_Prompt, m_Hint, m_ToastText;
        VisualElement m_Toast, m_Fade;
        float m_ToastUntil;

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
            if (traversal != null) traversal.Blocked -= OnBlocked;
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
            if (traversal != null) traversal.Blocked += OnBlocked;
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
                m_Fade.style.opacity = Mathf.Max(rotation != null ? rotation.FadeAlpha : 0f, traversal != null ? traversal.FadeAlpha : 0f);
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
                case RotationRejection.NotRotatable:
                case RotationRejection.OccupantOutsideRoom: return "NOT IN A ROTATION CHAMBER";
                default: return null;
            }
        }
    }
}
