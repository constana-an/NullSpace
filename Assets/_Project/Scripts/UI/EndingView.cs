using System.Collections.Generic;
using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.Puzzles;
using UnityEngine;
using UnityEngine.UIElements;

namespace NullSpace.UI
{
    /// <summary>
    /// SYS-33 ending UI (S10B), a layer added on top of the HUD document: the title (NULL SPACE + time / rotations /
    /// links), the ending's fade, and the <see cref="ExteriorBounds"/> respawn fade. While the ending runs, every other
    /// HUD layer is hidden (crosshair, hints, toasts) so the crane shot is clean. The key hint comes from the active
    /// bindings (B7).
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class EndingView : MonoBehaviour
    {
        const string ActiveClass = "ending-layer--active";
        const string TitleVisibleClass = "ending-title-block--visible";

        [SerializeField] VisualTreeAsset layout;
        [SerializeField] EndingDirector ending;

        public VisualTreeAsset Layout { get => layout; set => layout = value; }
        public EndingDirector Ending { get => ending; set => ending = value; }

        /// <summary>The title block is showing (Title / Done).</summary>
        public bool TitleVisible { get; private set; }
        public string TitleText => m_Title != null ? m_Title.text : "";
        public string StatsText => m_Stats != null ? m_Stats.text : "";
        /// <summary>The fade drawn this frame (ending or exterior respawn), 0..1.</summary>
        public float FadeAlpha { get; private set; }

        VisualElement m_Root, m_Layer, m_TitleBlock, m_Fade, m_Buttons;
        Label m_Title, m_Stats, m_Keys;
        Button m_NextChapter, m_MainMenu;
        bool m_ButtonsShown;

        /// <summary>The "continue to chapter N" / "main menu" row is on screen (title of an ending with a next chapter).</summary>
        public bool ChoiceVisible => m_ButtonsShown;
        public string NextChapterButtonText => m_NextChapter != null ? m_NextChapter.text : "";
        readonly List<ExteriorBounds> m_Bounds = new List<ExteriorBounds>();
        bool m_HudHidden;

        void OnEnable()
        {
            m_Root = GetComponent<UIDocument>().rootVisualElement;
            if (m_Root == null) return;
            VisualElement container;
            if (layout != null)
            {
                container = layout.Instantiate();
                container.name = "ending-root";
                container.pickingMode = PickingMode.Ignore;
                container.style.position = Position.Absolute;
                container.style.left = container.style.top = container.style.right = container.style.bottom = 0;
                m_Root.Add(container);
            }
            else container = BuildFallback(m_Root);
            m_Layer = container.Q("ending-layer");
            m_TitleBlock = container.Q("ending-title-block");
            m_Fade = container.Q("ending-fade");
            m_Title = container.Q<Label>("ending-title");
            m_Stats = container.Q<Label>("ending-stats");
            m_Keys = container.Q<Label>("ending-keys");
            if (m_Title != null) m_Title.text = UiText.Get("ending.title");
            BuildButtons();
            m_HudHidden = false;
            m_ButtonsShown = false;
            UiText.LanguageChanged += OnLanguageChanged;
        }

        void OnDisable()
        {
            UiText.LanguageChanged -= OnLanguageChanged;
            m_Layer?.parent?.RemoveFromHierarchy();
            m_Layer = null;
        }

        /// <summary>
        /// "CONTINUE TO CHAPTER N" (primary, focused) and "MAIN MENU" under the stats; hidden until the title of an
        /// ending that has a next chapter (<see cref="EndingDirector.OffersNextChapter"/>).
        /// </summary>
        void BuildButtons()
        {
            if (m_TitleBlock == null) return;
            m_Buttons = new VisualElement { name = "ending-buttons" };
            m_Buttons.AddToClassList("ending-buttons");
            m_Buttons.style.flexDirection = FlexDirection.Row;
            m_Buttons.style.justifyContent = Justify.Center;
            m_Buttons.style.marginTop = 18;
            m_Buttons.style.display = DisplayStyle.None;
            m_NextChapter = MakeButton("ending-next-chapter", () => ending?.ChooseNextChapter());
            m_NextChapter.AddToClassList("ending-button--primary");
            m_MainMenu = MakeButton("ending-main-menu", () => ending?.ChooseMainMenu());
            m_Buttons.Add(m_NextChapter);
            m_Buttons.Add(m_MainMenu);
            m_TitleBlock.Add(m_Buttons);
        }

        static Button MakeButton(string name, System.Action action)
        {
            var button = new Button(action) { name = name };
            button.AddToClassList("ending-button");
            button.style.minWidth = 260;
            button.style.marginLeft = button.style.marginRight = 8;
            UiSounds.Attach(button);
            return button;
        }

        void ShowButtons()
        {
            m_ButtonsShown = true;
            RenderButtonText();
            m_Buttons.style.display = DisplayStyle.Flex;
            m_TitleBlock.pickingMode = PickingMode.Position;
            m_Layer.pickingMode = PickingMode.Position;
            // The ending kept the mouse captured; the choice needs a pointer.
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;
            m_NextChapter.Focus();
        }

        void RenderButtonText()
        {
            if (m_NextChapter == null || ending == null) return;
            if (ending.NextChapter != null)
                m_NextChapter.text = UiText.Get("chapter.continueNext", Chapters.NumberOf(ending.NextChapter));
            m_MainMenu.text = UiText.Get("pause.mainMenu");
        }

        void OnLanguageChanged()
        {
            RenderButtonText();
            if (m_Title != null) m_Title.text = UiText.Get("ending.title");
            RenderTitleLines();
        }

        void Start()
        {
            if (ending == null) ending = FindAnyObjectByType<EndingDirector>();
            m_Bounds.AddRange(FindObjectsByType<ExteriorBounds>(FindObjectsSortMode.None));
        }

        /// <summary>No UXML assigned (hand-built test scenes): the same named elements with inline styles.</summary>
        static VisualElement BuildFallback(VisualElement root)
        {
            var container = new VisualElement { name = "ending-root", pickingMode = PickingMode.Ignore };
            Fill(container);
            var layer = new VisualElement { name = "ending-layer", pickingMode = PickingMode.Ignore };
            layer.AddToClassList("ending-layer");
            Fill(layer);
            layer.style.alignItems = Align.Center;
            layer.style.justifyContent = Justify.Center;
            var block = new VisualElement { name = "ending-title-block", pickingMode = PickingMode.Ignore };
            block.style.alignItems = Align.Center;
            block.Add(new Label(UiText.Get("ending.title")) { name = "ending-title", pickingMode = PickingMode.Ignore });
            block.Add(new Label { name = "ending-stats", pickingMode = PickingMode.Ignore });
            block.Add(new Label { name = "ending-keys", pickingMode = PickingMode.Ignore });
            layer.Add(block);
            var fade = new VisualElement { name = "ending-fade", pickingMode = PickingMode.Ignore };
            Fill(fade);
            fade.style.backgroundColor = new Color(0.047f, 0.051f, 0.086f);
            fade.style.opacity = 0f;
            layer.Add(fade);
            container.Add(layer);
            root.Add(container);
            return container;
        }

        static void Fill(VisualElement e)
        {
            e.style.position = Position.Absolute;
            e.style.left = e.style.top = e.style.right = e.style.bottom = 0;
        }

        void Update()
        {
            if (m_Layer == null) return;
            bool endingActive = ending != null && ending.IsActive;
            float boundsFade = 0f;
            foreach (ExteriorBounds bounds in m_Bounds)
                if (bounds != null) boundsFade = Mathf.Max(boundsFade, bounds.FadeAlpha);
            FadeAlpha = Mathf.Max(boundsFade, endingActive ? ending.FadeAlpha : 0f);

            bool active = endingActive || FadeAlpha > 0f;
            m_Layer.EnableInClassList(ActiveClass, active);
            m_Layer.style.display = active ? DisplayStyle.Flex : DisplayStyle.None; // also covers the fallback tree
            if (m_Fade != null) m_Fade.style.opacity = FadeAlpha;

            if (endingActive && !m_HudHidden) HideHud();

            TitleVisible = endingActive && (ending.State == EndingState.Title || ending.State == EndingState.Done);
            m_TitleBlock?.EnableInClassList(TitleVisibleClass, TitleVisible);
            if (layout == null && m_TitleBlock != null) m_TitleBlock.style.opacity = TitleVisible ? 1f : 0f;
            if (TitleVisible) RenderTitleLines();
            if (TitleVisible && ending.State == EndingState.Title && ending.OffersNextChapter && !m_ButtonsShown && m_Buttons != null)
                ShowButtons();
        }

        /// <summary>Stats and the confirm key hint, re-rendered on <see cref="UiText.LanguageChanged"/> too.</summary>
        void RenderTitleLines()
        {
            if (ending == null) return;
            if (m_Stats != null) m_Stats.text = ending.StatsText;
            if (m_Keys != null && ending.OffersNextChapter) m_Keys.text = ""; // the buttons say it
            else if (m_Keys != null)
            {
                string key = ending.ContinueKeyLabel;
                m_Keys.text = string.IsNullOrEmpty(key) ? "" : UiText.Get("ending.keys", key);
            }
        }

        /// <summary>Every other HUD layer (crosshair, hints, toasts, scanner) goes away for the cinematic.</summary>
        /// <summary>HUD children the ending leaves alone: the pause menu and settings stay usable over the ending.</summary>
        static readonly HashSet<string> KeptDuringEnding = new HashSet<string> { "pause-layer", "settings" };

        void HideHud()
        {
            m_HudHidden = true;
            VisualElement own = m_Layer.parent;
            foreach (VisualElement child in m_Root.Children())
                if (child != own && !KeptDuringEnding.Contains(child.name))
                {
                    // display as well as visibility: a child whose class sets `visibility: visible` (the
                    // tutorial hint, toasts) would otherwise still draw over the title.
                    child.style.visibility = Visibility.Hidden;
                    child.style.display = DisplayStyle.None;
                }
        }
    }
}
