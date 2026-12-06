using NullSpace.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace NullSpace.UI
{
    /// <summary>
    /// Level card (global front, 2026-11-18): every level in a chapter opens with a small lower-left card,
    /// "3-T1 | FIRST CREASE / CHAPTER 3 · CREASES", in the chapter's accent colour. It waits for the level fade-in
    /// (<see cref="DelaySeconds"/>) and for the chapter title card, slides in, holds, fades. Visual only (picking
    /// disabled), never blocks input, needs no skip. Levels outside the chapters (prototype, sandboxes) show nothing.
    /// Added at runtime by <see cref="GameMenuView"/>, like <see cref="ChapterView"/>, so generated scenes stay unchanged.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class LevelCardView : MonoBehaviour
    {
        public const float DelaySeconds = 0.9f, InSeconds = 0.5f, HoldSeconds = 3.2f, OutSeconds = 0.8f;
        const float AfterChapterCardSeconds = 0.3f, SlidePixels = 24f;
        const string VisibleClass = "level-card--visible";

        VisualElement m_Card;
        ChapterView m_Chapter;
        float m_Wait, m_Time;
        bool m_Active;

        /// <summary>The card is on screen or about to be (tests).</summary>
        public bool IsShowing => m_Active;
        /// <summary>"3-T1  FIRST CREASE  -  CHAPTER 3 · CREASES" (tests and screenshots); empty when the level has no card.</summary>
        public string CardText { get; private set; } = "";

        string m_Number = "", m_ChapterLine = "";

        void Awake() => NullSpace.Puzzles.ActDirector.Changed += OnActChanged;
        void OnDestroy() => NullSpace.Puzzles.ActDirector.Changed -= OnActChanged;

        /// <summary>
        /// Ch6 phase 2 §1.3: the act card. A door switch into an act shows this card again with the act's name (under the
        /// fade-in), in levels outside the chapters too (sandboxes). Loads and restarts show nothing.
        /// </summary>
        void OnActChanged(string actId, string nameKey, bool switched)
        {
            if (!switched || string.IsNullOrEmpty(nameKey)) return;
            if (m_Card == null) m_Card = GetComponent<UIDocument>().rootVisualElement?.Q("level-card");
            if (m_Card == null) return;
            string name = UiText.Get(nameKey);
            SetText("level-card-number", m_Number);
            SetText("level-card-name", name);
            SetText("level-card-chapter", m_ChapterLine);
            CardText = string.IsNullOrEmpty(m_Number) ? name : $"{m_Number}  {name}  -  {m_ChapterLine}";
            ActCardCount++;
            m_Wait = ActCardDelaySeconds;
            m_Time = 0f;
            m_Active = true;
            enabled = true;
            m_Card.style.opacity = 0f;
            m_Card.AddToClassList(VisibleClass);
            Apply(0f);
        }

        /// <summary>Act cards shown so far (tests).</summary>
        public int ActCardCount { get; private set; }
        /// <summary>The act card waits this long after the switch's black frame (it comes up as the picture fades in).</summary>
        public const float ActCardDelaySeconds = 0.4f;

        void Start()
        {
            m_Card = GetComponent<UIDocument>().rootVisualElement?.Q("level-card");
            m_Chapter = GetComponent<ChapterView>();
            LevelInfo info = LevelInfo.Find();
            ChapterInfo chapter = info != null && info.InSequence ? Chapters.Of(info.LevelId) : null;
            string number = chapter != null ? LevelSequence.DisplayNumber(info.LevelId) : "";
            if (m_Card == null || chapter == null || string.IsNullOrEmpty(number))
            {
                enabled = false;
                return;
            }
            string name = LevelSequence.DisplayName(info.LevelId);
            string chapterLine = ChapterLine(chapter, info.LevelId);
            m_Number = number;
            m_ChapterLine = chapterLine;
            SetText("level-card-number", number);
            SetText("level-card-name", name);
            SetText("level-card-chapter", chapterLine);
            Color accent = ChapterView.Accent(Chapters.LookNumberOf(chapter));
            m_Card.Q<Label>("level-card-number").style.color = accent;
            VisualElement bar = m_Card.Q("level-card-bar");
            if (bar != null) bar.style.backgroundColor = accent;
            CardText = $"{number}  {name}  -  {chapterLine}";
            m_Wait = DelaySeconds;
            m_Time = 0f;
            m_Active = true;
            m_Card.style.opacity = 0f;
            m_Card.AddToClassList(VisibleClass);
            Apply(0f);
        }

        /// <summary>
        /// The card's second line. Teaching levels: "CHAPTER 1 · THE TUTORIAL". In a structured chapter a wing level
        /// names its wing ("CHAPTER 1 · WING A · DOOR RULES") and the finale says so ("CHAPTER 1 · FINALE"), so the
        /// wings and the finale no longer read as tutorial levels (ch1 playtest review v1, I3).
        /// </summary>
        public static string ChapterLine(ChapterInfo chapter, string levelId)
        {
            string kicker = UiText.Get("chapter.cardKicker", Chapters.NumberOf(chapter));
            switch (Chapters.RoleOf(levelId))
            {
                case LevelRole.Wing:
                    WingInfo wing = Chapters.WingOf(levelId);
                    if (wing != null)
                        return $"{kicker}  ·  {UiText.Get("levelcard.wing", wing.Letter, UiText.Get(wing.TitleKey))}";
                    break;
                case LevelRole.Finale:
                    return $"{kicker}  ·  {UiText.Get("wingselect.finale")}";
            }
            return $"{kicker}  ·  {UiText.Get(chapter.TitleKey)}";
        }

        void SetText(string name, string text)
        {
            var label = m_Card.Q<Label>(name);
            if (label != null) label.text = text;
        }

        void Update()
        {
            if (!m_Active) return;
            if (m_Chapter != null && m_Chapter.IsShowing)
            {
                m_Wait = Mathf.Max(m_Wait, AfterChapterCardSeconds);
                return;
            }
            if (m_Wait > 0f)
            {
                m_Wait -= Time.deltaTime;
                return;
            }
            m_Time += Time.deltaTime;
            float alpha;
            if (m_Time < InSeconds) alpha = m_Time / InSeconds;
            else if (m_Time < InSeconds + HoldSeconds) alpha = 1f;
            else alpha = 1f - (m_Time - InSeconds - HoldSeconds) / OutSeconds;
            Apply(alpha);
            if (m_Time >= InSeconds + HoldSeconds + OutSeconds) Hide();
        }

        void Apply(float alpha)
        {
            alpha = Mathf.Clamp01(alpha);
            m_Card.style.opacity = alpha;
            // slides in from the left while it fades in; fades out in place
            float slide = m_Time < InSeconds ? (1f - alpha) * (1f - alpha) * SlidePixels : 0f;
            m_Card.style.translate = new Translate(-slide, 0f);
        }

        /// <summary>Removes the card at once (tests, and a level that ends before it finishes).</summary>
        public void Hide()
        {
            m_Active = false;
            if (m_Card == null) return;
            m_Card.RemoveFromClassList(VisibleClass);
            m_Card.style.opacity = 0f;
        }
    }
}
