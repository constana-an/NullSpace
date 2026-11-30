using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 5 look pass 2 (c5-look2, 2026-11-29; user: "the timed bridge blinks before it vanishes"): a timed bridge
    /// figure (W2's F_W4) shows its remaining time as short copper inlays down both edges of its slab instead of the
    /// blink. All lit while the figure is real and aligned; once the view leaves the alignment they go out one pair at a
    /// time from the near end (behind a player crossing it) towards the far end, the last pair exactly when the figure's
    /// linger runs out, i.e. when the bridge used to vanish. Reads <see cref="AnamorphFigure.LingerLeft"/> /
    /// <see cref="AnamorphFigure.IsReal"/> / <see cref="AnamorphFigure.IsAligned"/> only (the timing is
    /// <see cref="AnamorphFigureState"/>'s, untouched) and, after <see cref="AnamorphFigure"/> wrote its blink colour this
    /// frame, puts the slab and paint back to their steady colour. The inlays are children of the plank (shown with it),
    /// renderers only. Presentation only.
    /// </summary>
    [DefaultExecutionOrder(150)]
    public sealed class BoulleeTimedBridgeLook : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        /// <summary>Copper inlay, lit (linear HDR) and spent.</summary>
        public static readonly Color Lit = new Color(1.7f, 0.62f, 0.2f), Spent = new Color(0.16f, 0.085f, 0.05f);

        [SerializeField] AnamorphFigure figure;
        [SerializeField] Renderer plank;
        /// <summary>Pairs of inlays, index 0 = the near (from) end.</summary>
        [SerializeField] Renderer[] near = new Renderer[0];
        [SerializeField] Renderer[] far = new Renderer[0];

        MaterialPropertyBlock m_Block;
        int m_LastLitCount = -1;

        /// <summary>Inlay pairs lit now (tests and shots).</summary>
        public int LitCount { get; private set; }
        public int Count => near.Length;

        public void Configure(AnamorphFigure fig, Renderer plankVisual, Renderer[] sideA, Renderer[] sideB)
        {
            figure = fig;
            plank = plankVisual;
            near = sideA;
            far = sideB;
        }

        /// <summary>How many of <paramref name="count"/> pairs are lit with <paramref name="lingerLeft"/> of
        /// <paramref name="linger"/> seconds left (all while aligned): the last pair goes out at 0.</summary>
        public static int LitPairs(int count, bool aligned, float lingerLeft, float linger)
        {
            if (aligned || linger <= 0f) return count;
            return Mathf.Clamp(Mathf.CeilToInt(count * Mathf.Clamp01(lingerLeft / linger) - 1e-4f), 0, count);
        }

        // a late Update (order 150, after AnamorphFigure 100 wrote its blink colour) rather than LateUpdate, so the
        // steady colour is in place in the same frame for every reader (project rule for presentation read by tests)
        void Update()
        {
            if (figure == null) return;
            m_Block ??= new MaterialPropertyBlock();
            bool real = figure.IsReal;
            LitCount = real ? LitPairs(near.Length, figure.IsAligned, figure.LingerLeft, AnamorphMath.TimedLinger) : 0;
            if (real && !figure.IsAligned && m_LastLitCount > 0 && LitCount < m_LastLitCount && LitCount > 0)
            {
                Vector3 pos = plank != null ? plank.transform.position : transform.position;
                float vol = LitCount == 1 ? 0.34f : 0.22f;
                float pitch = Mathf.Lerp(0.76f, 1.04f, (LitCount - 1f) / Mathf.Max(1f, near.Length - 1f));
                SoundPlayer.PlayAt(SoundId.MonumentBrass, pos, vol, pitch, AudioBusId.Sfx);
            }
            m_LastLitCount = LitCount;
            for (int i = 0; i < near.Length; i++)
            {
                bool on = i >= near.Length - LitCount;
                m_Block.SetColor(BaseColorId, on ? Lit : Spent);
                if (near[i] != null) near[i].SetPropertyBlock(m_Block);
                if (i < far.Length && far[i] != null) far[i].SetPropertyBlock(m_Block);
            }
            // no blink: the slab and the paint keep their steady colour while the inlays count down
            if (real && figure.Blinking)
            {
                m_Block.SetColor(BaseColorId, NullSpacePalette.Navy);
                if (plank != null) plank.SetPropertyBlock(m_Block);
                if (figure.Paint != null)
                    foreach (Renderer r in figure.Paint) if (r != null) r.SetPropertyBlock(m_Block);
            }
        }
    }
}
