using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using UnityEngine;
using UnityEngine.UIElements;

namespace NullSpace.UI
{
    /// <summary>
    /// Pause menu (Esc: resume / Reset Puzzle / quit) and the completion screen ("PROTOTYPE COMPLETE": time, play
    /// again, quit). Both sit above the HUD fade. The buttons only call <see cref="GamePause"/> and
    /// <see cref="PuzzleDirector.RequestReset"/>; key hints come from the active bindings (B7).
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class GameMenuView : MonoBehaviour
    {
        const string VisibleClass = "menu-layer--visible";

        [SerializeField] PuzzleDirector puzzle;
        [SerializeField] PlayerInputController input;

        VisualElement m_Pause, m_Complete;
        Label m_PauseKeys, m_CompleteKeys, m_Stats;

        public bool PauseMenuVisible => GamePause.IsPaused;
        public bool CompleteScreenVisible => puzzle != null && puzzle.IsComplete && !GamePause.IsPaused;
        /// <summary>The completion screen's stats line.</summary>
        public string StatsText
        {
            get
            {
                if (puzzle == null) return "";
                float t = puzzle.CompletionSeconds;
                return $"TIME {(int)(t / 60f)}:{(int)(t % 60f):00}    ROTATIONS {puzzle.Rotations}    LINKS {puzzle.Connects}";
            }
        }

        void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            m_Pause = root.Q("pause-layer");
            m_Complete = root.Q("complete-layer");
            m_PauseKeys = root.Q<Label>("pause-keys");
            m_CompleteKeys = root.Q<Label>("complete-keys");
            m_Stats = root.Q<Label>("complete-stats");
            Bind(root, "pause-resume", ChooseResume);
            Bind(root, "pause-reset", ChooseReset);
            Bind(root, "pause-quit", ChooseQuit);
            Bind(root, "complete-replay", ChoosePlayAgain);
            Bind(root, "complete-quit", ChooseQuit);
        }

        void Start()
        {
            if (puzzle == null) puzzle = FindAnyObjectByType<PuzzleDirector>();
            if (input == null) input = FindAnyObjectByType<PlayerInputController>();
        }

        void OnDestroy()
        {
            // Never leave the next scene (or the next test) with time stopped.
            GamePause.Resume();
        }

        static void Bind(VisualElement root, string name, System.Action action)
        {
            var button = root.Q<Button>(name);
            if (button != null) button.clicked += action;
        }

        public void ChooseResume() => GamePause.Resume();

        public void ChooseReset()
        {
            GamePause.Resume();
            if (puzzle != null) puzzle.RequestReset();
        }

        public void ChoosePlayAgain()
        {
            if (puzzle != null) puzzle.RequestReset();
        }

        public void ChooseQuit()
        {
            GamePause.Resume();
            Debug.Log("[GameMenu] Quit");
            Application.Quit();
        }

        void Update()
        {
            m_Pause?.EnableInClassList(VisibleClass, PauseMenuVisible);
            m_Complete?.EnableInClassList(VisibleClass, CompleteScreenVisible);

            if (PauseMenuVisible && m_PauseKeys != null)
                m_PauseKeys.text = $"[{Key("Pause")}] resume    [{Key("ResetPuzzle")}] reset puzzle";
            if (CompleteScreenVisible)
            {
                if (m_Stats != null) m_Stats.text = StatsText;
                if (m_CompleteKeys != null)
                    m_CompleteKeys.text = $"[{Key("ResetPuzzle")}] or [{Key("Jump")}] play again";
            }
        }

        string Key(string action) => input != null ? input.BindingLabel(action) : "?";
    }
}
