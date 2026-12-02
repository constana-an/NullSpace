using NullSpace.Puzzles;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// A hand-made part's light strip (ArtParts.json <c>plateLight</c>) that shows whether a pressure plate is pressed:
    /// dim at rest, its authored lens colour while pressed. Presentation only: reads the plate, writes its own renderer.
    /// </summary>
    [DefaultExecutionOrder(60)] // after the plates (40)
    public sealed class PartPlateLight : MonoBehaviour
    {
        public string plateId;
        public MeshRenderer strip;
        public Color onColor = new Color(1f, 0.55f, 0.18f, 1f);
        [Range(0f, 1f)] public float restLevel = 0.22f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        PressurePlate m_Plate;
        MaterialPropertyBlock m_Block;
        bool? m_Shown;

        public bool Lit => m_Shown == true;

        void Start()
        {
            foreach (PressurePlate p in FindObjectsByType<PressurePlate>(FindObjectsSortMode.None))
                if (p.Id == plateId) { m_Plate = p; break; }
            if (m_Plate == null) Debug.LogWarning($"[PartPlateLight] {name}: no plate '{plateId}'");
            Apply(false);
        }

        void Update()
        {
            bool pressed = m_Plate != null && m_Plate.IsPressed;
            if (pressed != m_Shown) Apply(pressed);
        }

        void Apply(bool on)
        {
            m_Shown = on;
            if (strip == null) return;
            m_Block ??= new MaterialPropertyBlock();
            Color c = on ? onColor : Color.Lerp(Color.black, onColor, restLevel);
            c.a = 1f;
            m_Block.SetColor(BaseColorId, c);
            strip.SetPropertyBlock(m_Block);
        }
    }
}
