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

        VisualElement m_Root, m_Title, m_Settings;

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
            root.style.paddingLeft = Length.Percent(columnStart);
            m_Title = root.Q(TitleName);
            if (m_Title != null) m_Title.style.unityTextAlign = TextAnchor.MiddleLeft;
            VisualElement top = root;
            while (top.parent != null) top = top.parent;
            m_Settings = top.Q(className: SettingsLayerClass);
        }
    }
}
