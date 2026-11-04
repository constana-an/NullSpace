using NullSpace.Player;
using UnityEngine;
using UnityEngine.UIElements;

namespace NullSpace.UI
{
    /// <summary>Exploration HUD (GDD 5.3 / C-16): centre crosshair and a "[key] VERB" prompt for the current target.
    /// The key label comes from the active input binding (GDD v1.1 amendments B7: never hard-code keys in UI).</summary>
    [RequireComponent(typeof(UIDocument))]
    public class HUDController : MonoBehaviour
    {
        const string VisibleClass = "prompt--visible";

        [SerializeField] InteractionController interaction;
        [SerializeField] PlayerInputController input;

        Label m_Prompt;

        void OnEnable()
        {
            m_Prompt = GetComponent<UIDocument>().rootVisualElement.Q<Label>("prompt");
        }

        void Start()
        {
            if (interaction == null) interaction = FindAnyObjectByType<InteractionController>();
            if (input == null) input = FindAnyObjectByType<PlayerInputController>();
        }

        void Update()
        {
            if (m_Prompt == null) return;
            var target = interaction != null ? interaction.CurrentTarget : null;
            bool visible = target != null;
            m_Prompt.EnableInClassList(VisibleClass, visible);
            if (visible) m_Prompt.text = $"[{(input != null ? input.InteractLabel : "?")}]  {target.Verb}";
        }
    }
}
