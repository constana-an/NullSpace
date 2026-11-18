using NullSpace.Puzzles;
using UnityEngine;
using UnityEngine.UIElements;

namespace NullSpace.UI
{
    /// <summary>
    /// Letterbox for the chapter outro (<see cref="ChapterOutroDirector"/>, global front 2026-11-18): two Navy bars
    /// slide in from the top and bottom while the camera leaves the eye, the crosshair goes, and the bars slide back out
    /// when the chapter-complete band appears. Built in code on the HUD root (no UXML), picking disabled. Added at
    /// runtime by <see cref="GameMenuView"/>.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class ChapterOutroView : MonoBehaviour
    {
        /// <summary>Each bar's height at full letterbox, as a fraction of the screen height.</summary>
        public const float BarFraction = 0.11f;
        const float OutSeconds = 0.5f;

        VisualElement m_Top, m_Bottom, m_Crosshair;
        bool m_HidCrosshair;
        PuzzleDirector m_Puzzle;
        GameMenuView m_Menu;
        float m_Out;

        /// <summary>Current bar height fraction (tests).</summary>
        public float Amount { get; private set; }

        void Start()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            m_Puzzle = FindAnyObjectByType<PuzzleDirector>();
            m_Menu = GetComponent<GameMenuView>();
            if (root == null || m_Puzzle == null)
            {
                enabled = false;
                return;
            }
            m_Crosshair = root.Q("crosshair-layer");
            m_Top = Bar(root, top: true);
            m_Bottom = Bar(root, top: false);
            Apply(0f);
        }

        static VisualElement Bar(VisualElement root, bool top)
        {
            var bar = new VisualElement { name = top ? "outro-bar-top" : "outro-bar-bottom", pickingMode = PickingMode.Ignore };
            bar.style.position = Position.Absolute;
            bar.style.left = 0;
            bar.style.right = 0;
            if (top) bar.style.top = 0;
            else bar.style.bottom = 0;
            bar.style.backgroundColor = new Color(0.047f, 0.051f, 0.086f, 1f);
            bar.style.display = DisplayStyle.None;
            root.Insert(0, bar); // under the menu layers: the chapter-complete band draws over it
            return bar;
        }

        void Update()
        {
            ChapterOutroDirector outro = m_Puzzle != null ? m_Puzzle.Outro : null;
            float amount = outro != null ? outro.Letterbox : 0f;
            bool complete = m_Menu != null && m_Menu.ChapterCompleteVisible;
            m_Out = complete ? Mathf.Min(1f, m_Out + Time.unscaledDeltaTime / OutSeconds) : 0f;
            float k = 1f - m_Out;
            Apply(amount * k * k * (3f - 2f * k));
        }

        void Apply(float amount)
        {
            Amount = amount;
            bool on = amount > 0.001f;
            foreach (VisualElement bar in new[] { m_Top, m_Bottom })
            {
                if (bar == null) continue;
                bar.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                bar.style.height = Length.Percent(BarFraction * 100f * amount);
            }
            bool playing = m_Puzzle != null && m_Puzzle.Outro != null && m_Puzzle.Outro.IsPlaying;
            // Only on a change: other views (the 06 ending's HideHud) also hide this layer, and a per-frame reset to
            // the default made the crosshair reappear over the ending title.
            if (m_Crosshair != null && playing != m_HidCrosshair)
            {
                m_HidCrosshair = playing;
                m_Crosshair.style.visibility = playing ? Visibility.Hidden : StyleKeyword.Null;
            }
        }
    }
}
