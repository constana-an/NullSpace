using UnityEngine;
using NullSpace.Puzzles;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Step 2D: shows a power cable's travelling-dash overlay (SHD_CablePulse) while the plate at its start is pressed.
    /// Presentation only: reads the plate's state, changes nothing but its own renderer.
    /// </summary>
    [DefaultExecutionOrder(60)] // after the plates (40)
    public sealed class CablePulse : MonoBehaviour
    {
        public const string Prefix = "PowerCablePulse_";

        [SerializeField] string plateId;
        [SerializeField] Renderer overlay;

        IPowerSource m_Source;

        public string PlateId => plateId;
        /// <summary>True while the overlay is drawn (the plate is pressed).</summary>
        public bool Lit => overlay != null && overlay.enabled;

        /// <summary>Called by the level generator (edit mode).</summary>
        public void Configure(string plate, Renderer overlayRenderer)
        {
            plateId = plate;
            overlay = overlayRenderer;
            if (overlay != null) overlay.enabled = false;
        }

        void Start()
        {
            if (m_Source != null) return;
            foreach (PressurePlate p in FindObjectsByType<PressurePlate>(FindObjectsSortMode.None))
                if (p.Id == plateId) { Bind(p); return; }
            if (overlay != null) overlay.enabled = false;
        }

        /// <summary>Follows <paramref name="source"/> from now on (Start binds the plate with this cable's id).</summary>
        public void Bind(IPowerSource source)
        {
            if (m_Source != null) m_Source.ActiveChanged -= OnChanged;
            m_Source = source;
            if (m_Source != null) m_Source.ActiveChanged += OnChanged;
            if (overlay != null) overlay.enabled = m_Source != null && m_Source.IsActive;
        }

        void OnChanged(IPowerSource source, bool active)
        {
            if (overlay != null) overlay.enabled = active;
        }

        void OnDestroy()
        {
            if (m_Source != null) m_Source.ActiveChanged -= OnChanged;
        }
    }
}
