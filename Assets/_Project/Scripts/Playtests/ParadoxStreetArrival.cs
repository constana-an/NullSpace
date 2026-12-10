using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using UnityEngine;
using UnityEngine.UIElements;

namespace NullSpace.Playtests
{
    public sealed class ParadoxStreetArrival : MonoBehaviour
    {
        [SerializeField] PlayerMotor player;
        [SerializeField] GoalZone summit;
        [SerializeField] UIDocument menu;

        VisualElement pauseLayer, summitLayer;
        Button explore, mainMenu;
        float remainingFade;
        float revealAt;
        bool atEnding;

        public bool ReachedSummit { get; private set; }
        public bool ChoicesVisible => atEnding && summitLayer.ClassListContains("menu-layer--visible");

        public void Configure(PlayerMotor motor, GoalZone goal, UIDocument document)
        {
            player = motor;
            summit = goal;
            menu = document;
        }

        void Awake() => remainingFade = LevelFlow.TakePendingFadeIn() ? LevelFlow.FadeInSeconds : 0f;

        void Start()
        {
#if NULLSPACE_OPERA_REVIEW
            if (OperaReviewProgress.Tracking) gameObject.AddComponent<OperaReviewLandings>().Begin(player);
#endif
            var root = menu.rootVisualElement;
            pauseLayer = root.Q("pause-layer");
            summitLayer = root.Q("summit");
            explore = root.Q<Button>("summit-explore");
            mainMenu = root.Q<Button>("summit-menu");
            explore.clicked += GamePause.Resume;
            mainMenu.clicked += LevelFlow.LoadMainMenu;
            UiSounds.Attach(explore);
            UiSounds.Attach(mainMenu);
            ApplyTexts();
            UiText.LanguageChanged += ApplyTexts;
            GamePause.Changed += OnPauseChanged;
        }

        void ApplyTexts()
        {
            summitLayer.Q<Label>("summit-title").text = UiText.Get("sanctuary.summit");
            explore.text = UiText.Get("sanctuary.explore");
            mainMenu.text = UiText.Get("pause.mainMenu");
        }

        void Update()
        {
            remainingFade = Mathf.Max(0f, remainingFade - Time.unscaledDeltaTime);
            if (!ReachedSummit && !GamePause.IsPaused && summit.Contains(player.FeetPosition))
            {
                ReachedSummit = true;
                atEnding = true;
                revealAt = Time.unscaledTime + 2f;
                pauseLayer.style.display = DisplayStyle.None;
                SoundPlayer.Play2D(SoundId.MonumentTubularBell, .55f, .78f);
                GamePause.Pause();
            }
            if (atEnding && !ChoicesVisible && Time.unscaledTime >= revealAt)
            {
                summitLayer.AddToClassList("menu-layer--visible");
                explore.Focus();
            }
        }

        void OnPauseChanged(bool paused)
        {
            if (paused && !atEnding)
                pauseLayer.schedule.Execute(() => pauseLayer.Q<Button>("pause-resume").Focus());
            if (paused || !atEnding) return;
            atEnding = false;
            summitLayer.RemoveFromClassList("menu-layer--visible");
            pauseLayer.style.display = StyleKeyword.Null;
        }

        void OnDestroy()
        {
            UiText.LanguageChanged -= ApplyTexts;
            GamePause.Changed -= OnPauseChanged;
            if (explore != null) explore.clicked -= GamePause.Resume;
            if (mainMenu != null) mainMenu.clicked -= LevelFlow.LoadMainMenu;
        }

        void OnGUI()
        {
            if (remainingFade <= 0f || Event.current.type != EventType.Repaint) return;
            int depth = GUI.depth;
            Color tint = GUI.color;
            GUI.depth = -1000;
            GUI.color = new Color(0f, 0f, 0f, remainingFade / LevelFlow.FadeInSeconds);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = tint;
            GUI.depth = depth;
        }
    }
}
