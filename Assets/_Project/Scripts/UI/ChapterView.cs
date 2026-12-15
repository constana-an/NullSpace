using NullSpace.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace NullSpace.UI
{
    /// <summary>
    /// Chapter title card (Chapters_Design §4): when a chapter's first level starts, a "CHAPTER 1 / &lt;title&gt;" card
    /// fades in over the level fade-in, holds for <see cref="HoldSeconds"/>, fades out, and any key skips it straight
    /// to the fade-out. Reduced motion: no card at all (the plain level fade-in carries it). The card is visual only
    /// (picking disabled): gameplay input is never blocked. Added at runtime by <see cref="GameMenuView"/> so the
    /// generated level scenes stay byte-identical.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class ChapterView : MonoBehaviour
    {
        public const float HoldSeconds = 2f;
        public const float FadeSeconds = 0.4f;
        const float SkipFadeSeconds = 0.15f;
        const string VisibleClass = "chapter-card--visible";
        /// <summary>Chapter 5 (user 2026-11-29): a small panel in the lower-left corner instead of the band across the
        /// middle, which covered the façade the player has to read.</summary>
        public const string CornerClass = "chapter-card--corner";

        enum Phase { Hidden, FadingIn, Holding, FadingOut }

        VisualElement m_Card, m_Rule;
        Label m_Kicker, m_Title, m_Subtitle, m_Skip;
        LogoMark m_Mark;
        float m_Shown;
        Phase m_Phase = Phase.Hidden;
        float m_Alpha;
        float m_HoldLeft;
        float m_FadeOutSeconds = SkipFadeSeconds;

        /// <summary>The card is on screen (tests wait for it, then <see cref="Skip"/>).</summary>
        public bool IsShowing => m_Phase != Phase.Hidden;

        /// <summary>The card's copy, "CHAPTER 1 - THE TUTORIAL" (tests and screenshots).</summary>
        public string CardText { get; private set; } = "";

        void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            m_Card = root.Q("chapter-card");
            if (m_Card == null) return;
            m_Kicker = m_Card.Q<Label>("chapter-card-kicker");
            m_Title = m_Card.Q<Label>("chapter-card-title");
            m_Subtitle = m_Card.Q<Label>("chapter-card-subtitle");
            m_Skip = m_Card.Q<Label>("chapter-card-skip");
            m_Rule = m_Card.Q("chapter-card-rule");
            m_Mark = m_Card.Q<LogoMark>("chapter-card-mark");
            m_Card.style.opacity = 0f;
        }

        void Start()
        {
            LevelInfo info = LevelInfo.Find();
            ChapterInfo chapter = info != null && info.InSequence ? Chapters.Of(info.LevelId) : null;
            if (chapter == null || Chapters.IndexInChapter(info.LevelId) != 0)
            {
                Hide();
                return;
            }
            // Reduced motion: straight into the level, no card.
            if (ComfortSettings.Rotation == RotationComfort.ReducedMotion)
            {
                Hide();
                return;
            }
            Show(chapter);
        }

        void Show(ChapterInfo chapter)
        {
            if (m_Card == null) return;
            string kicker = UiText.Get("chapter.cardKicker", Chapters.NumberOf(chapter));
            if (m_Kicker != null) m_Kicker.text = kicker;
            if (m_Title != null) m_Title.text = UiText.Get(chapter.TitleKey);
            if (m_Subtitle != null) m_Subtitle.text = UiText.Get(chapter.SubtitleKey);
            if (m_Skip != null) m_Skip.text = UiText.Get("chapter.cardSkip");
            Color accent = Accent(Chapters.LookNumberOf(chapter));
            m_Card.EnableInClassList(CornerClass, Chapters.LookNumberOf(chapter) == 5);
            if (m_Kicker != null) m_Kicker.style.color = accent;
            if (m_Rule != null) m_Rule.style.backgroundColor = accent;
            if (m_Mark != null)
            {
                m_Mark.Accent = accent;
                m_Mark.Reveal = 0f;
            }
            m_Shown = 0f;
            Animate();
            CardText = $"{kicker}  -  {UiText.Get(chapter.TitleKey)}";
            m_Alpha = 0f;
            m_HoldLeft = HoldSeconds;
            m_FadeOutSeconds = FadeSeconds;
            m_Card.style.opacity = 0f;
            m_Card.AddToClassList(VisibleClass);
            m_Phase = Phase.FadingIn;
        }

        /// <summary>Skips the card (any key; autoplay and tests call this directly).</summary>
        public void Skip()
        {
            if (m_Phase == Phase.FadingIn || m_Phase == Phase.Holding)
            {
                m_FadeOutSeconds = SkipFadeSeconds;
                m_Phase = Phase.FadingOut;
            }
        }

        void Hide()
        {
            m_Phase = Phase.Hidden;
            if (m_Card != null)
            {
                m_Card.RemoveFromClassList(VisibleClass);
                m_Card.style.opacity = 0f;
            }
        }

        void Update()
        {
            if (m_Phase == Phase.Hidden || m_Card == null) return;
            if (m_Phase != Phase.FadingOut && SkippableInput()) Skip();

            switch (m_Phase)
            {
                case Phase.FadingIn:
                    m_Alpha = Mathf.MoveTowards(m_Alpha, 1f, Time.deltaTime / FadeSeconds);
                    if (m_Alpha >= 1f) m_Phase = Phase.Holding;
                    break;
                case Phase.Holding:
                    m_HoldLeft -= Time.deltaTime;
                    if (m_HoldLeft <= 0f) m_Phase = Phase.FadingOut;
                    break;
                case Phase.FadingOut:
                    m_Alpha = Mathf.MoveTowards(m_Alpha, 0f, Time.deltaTime / m_FadeOutSeconds);
                    if (m_Alpha <= 0f) Hide();
                    break;
            }
            m_Card.style.opacity = Mathf.Clamp01(m_Alpha);
            m_Shown += Time.deltaTime;
            Animate();
        }

        /// <summary>The mark draws itself on and the rule under the title grows while the card is up.</summary>
        void Animate()
        {
            float t = Mathf.Clamp01(m_Shown / RevealSeconds);
            float ease = 1f - (1f - t) * (1f - t) * (1f - t);
            if (m_Mark != null) m_Mark.Reveal = t;
            if (m_Rule != null) m_Rule.style.width = RuleWidth * ease;
        }

        const float RevealSeconds = 1.1f, RuleWidth = 260f;

        /// <summary>Each chapter's accent (kicker, rule, the mark's second room): chapters 1–2 share Art_v2's Peach /
        /// Signal Red, chapter 3 the comic beam yellow, chapter 4 the school's leaf green.</summary>
        public static Color Accent(int chapterNumber)
        {
            switch (chapterNumber)
            {
                case 1: return NullSpacePalette.Peach;
                case 2: return NullSpacePalette.SignalRed;
                case 3: return new Color(1f, 0.788f, 0.235f);    // #FFC93C, ComicBeamDecor.BeamTint
                case 4: return new Color(0.498f, 0.722f, 0.459f); // #7FB875
                case 5: return new Color(0.784f, 0.608f, 0.329f); // #C89B54, Monument gilt-bronze
                case 6: return new Color(0.57f, 0.84f, 0.89f);
                case 9: return new Color(0.25f, 0.82f, 0.76f);
                case 7: return new Color(0.94f, 0.42f, 0.45f);
                default: return NullSpacePalette.Peach;
            }
        }

        bool SkippableInput()
        {
            if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) return true;
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;
            Gamepad pad = Gamepad.current;
            if (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame
                                || pad.buttonNorth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame)) return true;
            return false;
        }
    }
}
