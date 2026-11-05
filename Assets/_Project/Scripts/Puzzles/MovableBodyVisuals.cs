using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// SYS-12 presentation for a <see cref="MovableBody"/>, via a MaterialPropertyBlock on its renderers (no material
    /// instances, works with URP Lit / Unlit and SHD_Stylized_Flat, which all read <c>_BaseColor</c>):
    ///  - <b>Blocked flash</b>: alternates Signal Red for <see cref="FlashDuration"/> s when the box blocks a ROTATE.
    ///  - <b>Phase</b>: while in rotation stasis the box flickers between Navy and a washed-out Navy/Ivory, so it reads
    ///    as "not part of the turning room" while the walls sweep past it.
    /// Flash wins over phase. When neither is active the renderers get back exactly the property blocks they had
    /// before (normally none).
    /// </summary>
    [DisallowMultipleComponent]
    public class MovableBodyVisuals : MonoBehaviour
    {
        public const float FlashDuration = 0.9f;
        const float FlashHz = 6f;
        const float PhaseFlickerHz = 14f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        Renderer[] m_Renderers;
        MaterialPropertyBlock[] m_Saved;
        bool[] m_SavedEmpty;
        MaterialPropertyBlock m_Block;
        bool m_Applied;
        bool m_Phased;
        float m_FlashUntil = float.NegativeInfinity;

        /// <summary>Phase rendering is on (body in rotation stasis).</summary>
        public bool IsPhased => m_Phased;
        /// <summary>The blocked flash is running.</summary>
        public bool IsFlashing => Time.time < m_FlashUntil;
        /// <summary>A tint is applied to the renderers right now.</summary>
        public bool IsTinted => m_Applied;
        /// <summary>Last applied tint (meaningful while <see cref="IsTinted"/>).</summary>
        public Color CurrentTint { get; private set; }

        public void SetPhased(bool phased)
        {
            m_Phased = phased;
            Refresh();
        }

        /// <summary>ObjectBlocked feedback: flash Signal Red.</summary>
        public void FlashBlocked()
        {
            m_FlashUntil = Time.time + FlashDuration;
            Refresh();
        }

        void Update() => Refresh();

        void OnDisable()
        {
            m_Phased = false;
            m_FlashUntil = float.NegativeInfinity;
            Restore();
        }

        void Refresh()
        {
            bool flashing = IsFlashing;
            if (!flashing && !m_Phased)
            {
                Restore();
                return;
            }

            Color tint;
            if (flashing)
            {
                bool on = Mathf.Repeat((m_FlashUntil - Time.time) * FlashHz, 1f) > 0.35f;
                tint = on ? NullSpacePalette.SignalRed : NullSpacePalette.Navy;
            }
            else
            {
                // Jittery wash: a stepped noise so it reads as interference rather than a smooth pulse.
                float step = Mathf.Floor(Time.time * PhaseFlickerHz);
                float noise = Mathf.PerlinNoise(step * 0.37f, GetInstanceID() * 0.011f);
                tint = Color.Lerp(NullSpacePalette.Navy, NullSpacePalette.Ivory, 0.25f + 0.35f * noise);
            }
            Apply(tint);
        }

        void Apply(Color tint)
        {
            if (!m_Applied)
            {
                m_Renderers = GetComponentsInChildren<Renderer>();
                m_Saved = new MaterialPropertyBlock[m_Renderers.Length];
                m_SavedEmpty = new bool[m_Renderers.Length];
                for (int i = 0; i < m_Renderers.Length; i++)
                {
                    m_Saved[i] = new MaterialPropertyBlock();
                    m_Renderers[i].GetPropertyBlock(m_Saved[i]);
                    m_SavedEmpty[i] = m_Saved[i].isEmpty;
                }
                m_Block ??= new MaterialPropertyBlock();
                m_Applied = true;
            }

            CurrentTint = tint;
            for (int i = 0; i < m_Renderers.Length; i++)
            {
                Renderer r = m_Renderers[i];
                if (r == null) continue;
                m_Block.Clear();
                if (!m_SavedEmpty[i]) r.GetPropertyBlock(m_Block); // keep other overrides, replace only the colour
                m_Block.SetColor(BaseColorId, tint);
                r.SetPropertyBlock(m_Block);
            }
        }

        void Restore()
        {
            if (!m_Applied) return;
            for (int i = 0; i < m_Renderers.Length; i++)
            {
                Renderer r = m_Renderers[i];
                if (r == null) continue;
                r.SetPropertyBlock(m_SavedEmpty[i] ? null : m_Saved[i]);
            }
            m_Renderers = null;
            m_Saved = null;
            m_SavedEmpty = null;
            m_Applied = false;
        }
    }
}
