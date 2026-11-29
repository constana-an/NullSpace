using NullSpace.Puzzles;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 5 look pass 2 (c5-look2, 2026-11-29; user item 5, trial on one W2 bridge): an anamorph figure's paint
    /// drawn as a mineral inlay in the stone (SHD_Boullee_AnamorphInlay) instead of the flat cyan chalk. The style
    /// (Editor/BoulleeLook2Style) adds this next to the figure with a material made for it (the bridge's plane and
    /// strokes). Each frame it hands the shader the figure's closeness (<c>_Glow</c>: brightness, 1 when aligned); the
    /// moment the figure becomes real it runs one bright band along the whole figure (<c>_Sweep</c> 0 -> 1 over
    /// <see cref="SweepSeconds"/>). Unlike <see cref="BoulleePaintLook"/> it keeps the inlay when real (the veins stay
    /// in the stone under the real bridge). The paint meshes, the figure and every alignment test are untouched.
    /// Presentation only.
    /// </summary>
    [RequireComponent(typeof(AnamorphFigure))]
    public sealed class BoulleeInlayLook : MonoBehaviour
    {
        public const float SweepSeconds = 1.1f;
        static readonly int GlowId = Shader.PropertyToID("_Glow");
        static readonly int SweepId = Shader.PropertyToID("_Sweep");

        [SerializeField] Material material;
        AnamorphFigure m_Figure;
        Material m_Instance;
        bool m_WasReal;
        float m_Sweep = -1f;
        float m_Glow;

        public Material Material => material;
        public float SweepValue => m_Sweep;

        public void Configure(Material look) => material = look;

        void Awake() => m_Figure = GetComponent<AnamorphFigure>();

        void LateUpdate()
        {
            if (m_Figure == null || material == null) return;
            if (m_Instance == null)
            {
                m_Instance = new Material(material) { name = material.name + " (live)" };
                m_WasReal = m_Figure.IsReal;
            }
            // the paint meshes are baked at run time (AnamorphSystem): take them whenever they (re)appear
            Renderer[] paint = m_Figure.Paint;
            if (paint != null)
                foreach (Renderer r in paint) if (r != null && r.sharedMaterial != m_Instance) r.sharedMaterial = m_Instance;
            bool real = m_Figure.IsReal;
            if (real && !m_WasReal) m_Sweep = 0f;
            m_WasReal = real;
            float target = real ? 0f : (m_Figure.IsAligned ? 1f : Mathf.Clamp01(m_Figure.Brightness));
            // the kindling eases (a light coming up in the stone, not a switch)
            m_Glow = Mathf.MoveTowards(m_Glow, target, Time.deltaTime / (target > m_Glow ? 0.35f : 0.8f));
            if (m_Sweep >= 0f)
            {
                m_Sweep += Time.deltaTime / SweepSeconds;
                if (m_Sweep > 1f) m_Sweep = -1f;
            }
            m_Instance.SetFloat(GlowId, m_Glow);
            m_Instance.SetFloat(SweepId, m_Sweep);
        }

        void OnDestroy()
        {
            if (m_Instance != null) Destroy(m_Instance);
        }
    }
}
