using NullSpace.Core;
using NullSpace.Player;
using UnityEngine;
using UnityEngine.UIElements;

namespace NullSpace.UI
{
    /// <summary>
    /// F3 debug overlay (S6C): raw Move vector, what the motor receives, horizontal speed, grounded, the current
    /// input-blocking reason, focus, and the mouse: counts per frame, degrees per frame and degrees per second.
    /// Only in development / debug builds or with <c>-devtools</c> (the Debug action map carries F3); off by default.
    /// The panel is the <c>debug-overlay</c> label in HUD.uxml; this view only fills it in.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class DebugOverlayView : MonoBehaviour
    {
        [SerializeField] PlayerInputController input;

        Label m_Label;
        float m_DegreesPerSecond;
        float m_PeakDegreesPerSecond;
        float m_CountsPerSecond;

        public bool Visible { get; private set; }
        public string Text => m_Label != null ? m_Label.text : "";

        void OnEnable()
        {
            m_Label = GetComponent<UIDocument>().rootVisualElement.Q<Label>("debug-overlay");
            Apply();
        }

        void Start()
        {
            if (input == null) input = FindAnyObjectByType<PlayerInputController>();
            if (input != null) input.DebugOverlayToggled += Toggle;
        }

        void OnDestroy()
        {
            if (input != null) input.DebugOverlayToggled -= Toggle;
        }

        public void Toggle()
        {
            Visible = !Visible;
            Apply();
            Debug.Log($"[Playtest] input overlay={(Visible ? "on" : "off")} t={Time.unscaledTime:0.000}");
        }

        void Apply()
        {
            if (m_Label != null) m_Label.style.display = Visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        void Update()
        {
            if (!Visible || m_Label == null || input == null || input.Motor == null) return;
            PlayerMotor motor = input.Motor;
            float dt = Mathf.Max(1e-4f, Time.unscaledDeltaTime);
            float degrees = input.LastLookDegrees.magnitude;
            float counts = input.LastLookCounts.magnitude;
            // ~0.25 s smoothing: readable while turning, still reaches the peak of a flick.
            float k = 1f - Mathf.Exp(-dt / 0.25f);
            m_DegreesPerSecond = Mathf.Lerp(m_DegreesPerSecond, degrees / dt, k);
            m_CountsPerSecond = Mathf.Lerp(m_CountsPerSecond, counts / dt, k);
            m_PeakDegreesPerSecond = Mathf.Max(m_PeakDegreesPerSecond * Mathf.Exp(-dt / 2f), m_DegreesPerSecond);

            Vector2 raw = input.RawMove, fed = motor.MoveInput;
            PlayerTuning t = motor.Tuning;
            m_Label.text =
                $"F3 INPUT  {1f / dt:0} fps\n" +
                $"move raw    ({raw.x:+0.00;-0.00}, {raw.y:+0.00;-0.00})\n" +
                $"move motor  ({fed.x:+0.00;-0.00}, {fed.y:+0.00;-0.00})\n" +
                $"blocked     {(input.BlockReason.Length > 0 ? input.BlockReason : "-")}\n" +
                $"focus       {input.HasFocus}   captured {input.LookCaptured}\n" +
                $"speed       {motor.HorizontalSpeed:0.00} m/s   grounded {motor.IsGrounded}\n" +
                $"mouse       {input.LastLookCounts.x:+0.0;-0.0},{input.LastLookCounts.y:+0.0;-0.0} counts/frame   {m_CountsPerSecond:0} counts/s\n" +
                $"look        {degrees:0.00} deg/frame   {m_DegreesPerSecond:0} deg/s   peak {m_PeakDegreesPerSecond:0}\n" +
                $"sensitivity {input.PlayerCamera.MouseSensitivity:0.###} deg/count\n" +
                GameSettings.Describe(t.mouseSensitivity, t.invertY, t.fieldOfView, t.viewBobScale);
        }
    }
}
