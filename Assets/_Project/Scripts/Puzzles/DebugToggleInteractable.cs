using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>Sandbox device for testing the interaction ray: flips between Ivory and Signal Red.</summary>
    [RequireComponent(typeof(Renderer))]
    public class DebugToggleInteractable : MonoBehaviour, IInteractable
    {
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        [SerializeField] bool isOn;

        MaterialPropertyBlock m_Block;

        public bool IsOn => isOn;
        public string Verb => UiText.Get(isOn ? "verb.switchOff" : "verb.switchOn");
        public bool CanInteract => enabled;

        void Awake() => Apply();

        public void Interact()
        {
            isOn = !isOn;
            Apply();
        }

        void Apply()
        {
            m_Block ??= new MaterialPropertyBlock();
            m_Block.SetColor(BaseColor, isOn ? NullSpacePalette.SignalRed : NullSpacePalette.Ivory);
            GetComponent<Renderer>().SetPropertyBlock(m_Block);
        }
    }
}
