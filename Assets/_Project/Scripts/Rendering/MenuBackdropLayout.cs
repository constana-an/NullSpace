using UnityEngine;
using UnityEngine.UIElements;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Step 1 main-menu backdrop: fits the menu's UI to the live 3D backdrop. The root panel's opaque Navy and its centred
    /// layout come from <c>LevelFlow.uss</c>, a sheet attached in <c>MainMenu.uxml</c> that outranks every theme sheet
    /// whatever the selector specificity, so this component sets inline styles on the root instead:
    /// a light Navy veil (the backdrop shows through), and an off-centre column (title + buttons / chapter list / level
    /// list) starting at <see cref="columnStart"/> of the width, left-aligned, over the hall's shadowed east wall, so the
    /// tumbling cube and the glowing door stay free in the left part of the frame (camera path: <c>ArtMenuBackdrop</c>).
    /// Lives on the menu camera next to <see cref="MenuCameraDrift"/>: a menu without the backdrop keeps its opaque,
    /// centred root. Re-applies if the visual tree is rebuilt (e.g. a language switch reloading the document).
    /// </summary>
    public sealed class MenuBackdropLayout : MonoBehaviour
    {
        public const string RootClass = "main-menu-root";
        public const string TitleName = "menu-logo"; // the logo block (mark + wordmark), hidden while settings are open
        public const string SettingsLayerClass = "settings-layer";
        public const string SettingsVisibleClass = "settings-layer--visible";

        [Tooltip("Colour over the whole frame (Navy, low alpha).")]
        public Color veil = new Color(0.125f, 0.141f, 0.227f, 0.16f);
        [Tooltip("Left edge of the menu column, percent of the panel width.")]
        public float columnStart = 63f;
        [Tooltip("Navy scrim behind the menu column, 0..1 (0 for the hall's dark feature wall; bright chapter backdrops set it).")]
        [Range(0f, 1f)] public float scrim;

        public const string ScrimName = "menu-scrim";
        const int ScrimSteps = 32;
        const float ScrimFeather = 14f;   // percent of the width the scrim fades in over, left of the column

        VisualElement m_Root, m_Title, m_Settings, m_Scrim;
        float m_AppliedScrim = -1f;

        void LateUpdate() => Apply();

        /// <summary>Finds the menu root (if any) and applies veil and column; true when a root was found.</summary>
        public bool Apply()
        {
            if (m_Root == null || m_Root.panel == null)
            {
                m_Root = null;
                foreach (UIDocument document in FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
                {
                    m_Root = document.rootVisualElement?.Q(className: RootClass);
                    if (m_Root != null) break;
                }
                if (m_Root == null) return false;
                ApplyLayout(m_Root);
            }
            if (m_Root.style.backgroundColor != veil) m_Root.style.backgroundColor = veil;
            if (!Mathf.Approximately(m_AppliedScrim, scrim)) ApplyScrim();
            // The settings screen is a centred overlay; with the column off-centre the title would peek out beside it.
            if (m_Title != null)
            {
                bool settingsOpen = m_Settings != null && m_Settings.ClassListContains(SettingsVisibleClass);
                Visibility v = settingsOpen ? Visibility.Hidden : Visibility.Visible;
                if (m_Title.style.visibility != v) m_Title.style.visibility = v;
            }
            return true;
        }

        void ApplyLayout(VisualElement root)
        {
            root.style.alignItems = Align.FlexStart;
            root.style.justifyContent = Justify.Center;
            root.UnregisterCallback<GeometryChangedEvent>(OnResize);
            root.RegisterCallback<GeometryChangedEvent>(OnResize);
            m_Title = root.Q(TitleName);
            if (m_Title != null) m_Title.style.unityTextAlign = TextAnchor.MiddleLeft;
            VisualElement top = root;
            while (top.parent != null) top = top.parent;
            m_Settings = top.Q(className: SettingsLayerClass);
            BuildScrim(root);
            FitColumn(root, root.layout.width, root.layout.height);
        }

        void OnResize(GeometryChangedEvent evt) =>
            FitColumn((VisualElement)evt.currentTarget, evt.newRect.width, evt.newRect.height);

        void FitColumn(VisualElement root, float width, float height)
        {
            // Keep the right margin even at 150% UI scale. The left side stays clear for the door.
            if (!(width > 0f) || !(height > 0f)) return;
            float inset = Mathf.Clamp(width - 706f, 12f, width * columnStart * .01f);
            root.style.paddingLeft = inset;
            float left = Mathf.Max(0f, inset - width * (4f + ScrimFeather) * .01f);
            m_Scrim.style.left = left;
            for (int i = 0; i < ScrimSteps; i++)
                m_Scrim[i].style.width = width * ScrimFeather * .01f / ScrimSteps;
            root.EnableInClassList("main-menu-compact", height < 850f || width < 1150f);
        }

        /// <summary>An absolute band from just left of the column to the right edge: <see cref="ScrimSteps"/> strips
        /// ramping up over <see cref="ScrimFeather"/> percent, then solid (USS has no gradients).</summary>
        void BuildScrim(VisualElement root)
        {
            root.Q(ScrimName)?.RemoveFromHierarchy();
            m_Scrim = new VisualElement { name = ScrimName, pickingMode = PickingMode.Ignore };
            m_Scrim.style.position = Position.Absolute;
            m_Scrim.style.top = 0;
            m_Scrim.style.bottom = 0;
            m_Scrim.style.right = 0;
            m_Scrim.style.flexDirection = FlexDirection.Row;
            for (int i = 0; i <= ScrimSteps; i++)
            {
                var strip = new VisualElement { pickingMode = PickingMode.Ignore };
                if (i == ScrimSteps) strip.style.flexGrow = 1f;
                m_Scrim.Add(strip);
            }
            root.Insert(0, m_Scrim);
            m_AppliedScrim = -1f;
        }

        void ApplyScrim()
        {
            m_AppliedScrim = scrim;
            if (m_Scrim == null) return;
            m_Scrim.style.display = scrim > 0f ? DisplayStyle.Flex : DisplayStyle.None;
            for (int i = 0; i < m_Scrim.childCount; i++)
            {
                float a = scrim * Mathf.Min(1f, (i + 1f) / (ScrimSteps + 1f));
                m_Scrim[i].style.backgroundColor = new Color(veil.r, veil.g, veil.b, a);
            }
        }
    }
}
