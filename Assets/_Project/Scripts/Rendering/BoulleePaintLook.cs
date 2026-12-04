using NullSpace.Puzzles;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// C5M P7 (Playtest_Ch5_ExpertReview_v1 §2: N5's night fragments): one anamorph figure's paint drawn with
    /// SHD_Boullee_AnamorphPaint (thin lines, dim away from the eye, full again at the correct spot) instead of the shared
    /// flat chalk. The style (Editor/BoulleeLevelStyle, Editor/BoulleeBridgeStateStyle) adds this next to the figure with
    /// a material made for it (the bridge's plane and strokes). Each frame it hands the shader the figure's brightness
    /// (<c>_Glow</c>: 1 when aligned). The paint meshes, the figure and every alignment test are untouched. Presentation
    /// only.
    /// <para>c5-bridge-flush (user playtest 2026-12-02: "once the bridge is real the blue lines should go or turn grey"):
    /// once the figure is real the paint keeps this material and settles (<c>_Settled</c> 0 → 1 over
    /// <see cref="SettleSeconds"/>, after the reveal flash) into a faint pale-grey (limestone) trace of the lines (the "made of lines"
    /// memory stays). A timed figure's closing blink flashes the live preview back (same 6 Hz phase as
    /// <see cref="AnamorphFigure"/>); gone = the preview at once. A state set without a reveal (Reset, Undo, checkpoint
    /// load: <see cref="AnamorphFigure.SetRealImmediate"/>, no <see cref="AnamorphFigure.RealCount"/> step) snaps.
    /// <see cref="SettleOnly"/> (door figures): the figure's own paint is kept until it is real, this material only for
    /// the settled trace (<c>_Plain</c>: no bridge lines).</para>
    /// </summary>
    [RequireComponent(typeof(AnamorphFigure))]
    public sealed class BoulleePaintLook : MonoBehaviour
    {
        public const float SettleSeconds = 1.0f, SettleDelay = 0.35f;
        [SerializeField] Material material;
        [SerializeField] bool settleOnly;
        static readonly int GlowId = Shader.PropertyToID("_Glow");
        static readonly int SettledId = Shader.PropertyToID("_Settled");
        AnamorphFigure m_Figure;
        Material m_Original;
        Material m_Instance;
        bool m_Applied;
        bool m_WasReal;
        int m_RealCount = -1;
        float m_Settle; // < 0 while waiting out the reveal flash

        public Material Material => material;
        public bool SettleOnly => settleOnly;
        /// <summary>0..1 the paint's settled amount as drawn this frame (tests).</summary>
        public float Settled { get; private set; }
        /// <summary>Whether the paint renderers draw with this look's material now (tests).</summary>
        public bool Applied => m_Applied;

        public void Configure(Material look, bool onlyWhenReal = false)
        {
            material = look;
            settleOnly = onlyWhenReal;
        }

        void Awake() => m_Figure = GetComponent<AnamorphFigure>();

        void LateUpdate()
        {
            if (m_Figure == null || material == null) return;
            if (m_Instance == null) m_Instance = new Material(material) { name = material.name + " (live)" };
            bool real = m_Figure.IsReal;
            if (m_RealCount < 0) { m_RealCount = m_Figure.RealCount; m_WasReal = real; m_Settle = real ? 1f : 0f; }
            if (real && !m_WasReal)
                m_Settle = m_Figure.RealCount != m_RealCount ? -SettleDelay / SettleSeconds : 1f; // a reveal fades, a set snaps
            if (!real) m_Settle = 0f;
            else m_Settle = Mathf.Min(1f, m_Settle + Time.deltaTime / SettleSeconds);
            m_WasReal = real;
            m_RealCount = m_Figure.RealCount;

            float s = Mathf.Clamp01(m_Settle);
            s = s * s * (3f - 2f * s);
            if (real && m_Figure.Blinking && Mathf.Repeat(Time.time * 6f, 1f) < 0.5f) s = 0f; // the closing blink
            Settled = real ? s : 0f;

            bool want = !settleOnly || real;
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
            if (!m_Applied) return;
            m_Instance.SetFloat(GlowId, real ? 0f : m_Figure.IsAligned ? 1f : Mathf.Clamp01(m_Figure.Brightness));
            m_Instance.SetFloat(SettledId, Settled);
        }

        void OnDestroy()
        {
            if (m_Instance != null) Destroy(m_Instance);
        }
    }
}
