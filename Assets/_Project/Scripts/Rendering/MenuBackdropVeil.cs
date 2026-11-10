using UnityEngine;
using UnityEngine.UIElements;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Step 1 main-menu backdrop: lets the live 3D backdrop show through the menu's root panel. The root's opaque Navy
    /// comes from <c>LevelFlow.uss</c>, a sheet attached in <c>MainMenu.uxml</c>, which outranks every theme sheet
    /// whatever the selector specificity, so the veil is set as an inline style on the root instead (the soft scrim behind
    /// the title and buttons is the root's background image, from <c>ThemeMenu.uss</c>). Lives on the menu camera next
    /// to <see cref="MenuCameraDrift"/>: a menu without the backdrop keeps its opaque Navy root.
    /// Re-applies if the menu's visual tree is rebuilt (e.g. a language switch reloading the document).
    /// </summary>
    public sealed class MenuBackdropVeil : MonoBehaviour
    {
        public const string RootClass = "main-menu-root";

        [Tooltip("Colour over the whole frame (Navy, low alpha); the scrim image darkens the centre further.")]
        public Color veil = new Color(0.125f, 0.141f, 0.227f, 0.16f);

        VisualElement m_Root;

        void LateUpdate() => Apply();

        /// <summary>Finds the menu root (if any) and gives it the veil colour; true when a root was found.</summary>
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
            }
            if (m_Root.style.backgroundColor != veil) m_Root.style.backgroundColor = veil;
            return true;
        }
    }
}
