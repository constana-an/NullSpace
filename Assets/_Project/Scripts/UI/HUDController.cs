using NullSpace.Player;
using UnityEngine;
using UnityEngine.UIElements;

namespace NullSpace.UI
{
    /// <summary>Exploration HUD (GDD 5.3 / C-16): centre crosshair and a "[E] VERB" prompt for the current target.</summary>
    [RequireComponent(typeof(UIDocument))]
    public class HUDController : MonoBehaviour
    {
        const string VisibleClass = "prompt--visible";

        [SerializeField] InteractionController interaction;

        Label m_Prompt;

        void OnEnable()
        {
            m_Prompt = GetComponent<UIDocument>().rootVisualElement.Q<Label>("prompt");
        }

        void Start()
        {
            if (interaction == null) interaction = FindAnyObjectByType<InteractionController>();
        }

        void Update()
        {
            if (m_Prompt == null) return;
            var target = interaction != null ? interaction.CurrentTarget : null;
            bool visible = target != null;
            m_Prompt.EnableInClassList(VisibleClass, visible);
            if (visible) m_Prompt.text = $"[E]  {target.Verb}";
        }
    }
}
