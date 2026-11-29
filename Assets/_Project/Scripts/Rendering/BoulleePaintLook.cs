using NullSpace.Puzzles;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// C5M P7 (Playtest_Ch5_ExpertReview_v1 §2: N5's night fragments): one anamorph figure's paint drawn with
    /// SHD_Boullee_AnamorphPaint (thin lines, dim away from the eye, full again at the correct spot) instead of the shared
    /// flat chalk. The style (Editor/BoulleeLevelStyle) adds this next to the figure with a material made for it (the
    /// bridge's plane and strokes). Each frame it hands the shader the figure's brightness (<c>_Glow</c>: 1 when
    /// aligned); once the figure is real its paint goes back to the original material (the navy floor patch keeps its
    /// look). The paint meshes, the figure and every alignment test are untouched. Presentation only.
    /// </summary>
    [RequireComponent(typeof(AnamorphFigure))]
    public sealed class BoulleePaintLook : MonoBehaviour
    {
        [SerializeField] Material material;
        static readonly int GlowId = Shader.PropertyToID("_Glow");
        AnamorphFigure m_Figure;
        Material m_Original;
        Material m_Instance;
        bool m_Applied;

        public Material Material => material;

        public void Configure(Material look) => material = look;

        void Awake() => m_Figure = GetComponent<AnamorphFigure>();

        void LateUpdate()
        {
            if (m_Figure == null || material == null) return;
            bool want = !m_Figure.IsReal;
            if (m_Instance == null) m_Instance = new Material(material) { name = material.name + " (live)" };
            if (want != m_Applied)
            {
                foreach (Renderer r in m_Figure.Paint)
                {
                    if (r == null) continue;
                    if (m_Original == null && r.sharedMaterial != m_Instance) m_Original = r.sharedMaterial;
                    r.sharedMaterial = want ? m_Instance : m_Original;
                }
                m_Applied = want;
            }
            if (m_Applied) m_Instance.SetFloat(GlowId, m_Figure.IsAligned ? 1f : Mathf.Clamp01(m_Figure.Brightness));
        }

        void OnDestroy()
        {
            if (m_Instance != null) Destroy(m_Instance);
        }
    }
}
