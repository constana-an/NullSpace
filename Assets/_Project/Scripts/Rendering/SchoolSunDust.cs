using NullSpace.Puzzles;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 4 sunbeam dust motes (mirroring chapter 5's <see cref="BoulleeSunDust"/>): drives <c>_Visible</c> on a
    /// <c>NullSpace/SHD_Boullee_SunDust</c> mote mesh. If <see cref="requiredZone"/> is non-empty, motes fade in once
    /// sunlight reaches that zone (<see cref="ZoneProgress"/>); otherwise always visible (502's initial skylight).
    /// Presentation only, no colliders.
    /// </summary>
    public sealed class SchoolSunDust : MonoBehaviour
    {
        static readonly int VisibleId = Shader.PropertyToID("_Visible");

        [SerializeField] Renderer target;
        [SerializeField] string requiredZone;

        ZoneProgress m_Progress;
        MaterialPropertyBlock m_Block;
        float m_Visible;

        public float CurrentVisible => m_Visible;

        public void Configure(Renderer dustRenderer, string zone = null)
        {
            target = dustRenderer;
            requiredZone = zone;
        }

        void Start()
        {
            m_Progress = FindAnyObjectByType<ZoneProgress>();
            m_Visible = string.IsNullOrEmpty(requiredZone) || (m_Progress != null && m_Progress.LightReached(requiredZone)) ? 1f : 0f;
            Apply();
        }

        void Update()
        {
            if (target == null) return;
            float goal = string.IsNullOrEmpty(requiredZone) || (m_Progress != null && m_Progress.LightReached(requiredZone)) ? 1f : 0f;
            if (Mathf.Approximately(m_Visible, goal)) return;
            m_Visible = Mathf.MoveTowards(m_Visible, goal, Time.deltaTime * 1.1f);
            Apply();
        }

        /// <summary>Art captures (ArtCapture <c>zonesLit</c>): show the lit state in a scene that is not playing.</summary>
        public void ApplyForCapture(float amount)
        {
            m_Visible = Mathf.Clamp01(amount);
            Apply();
        }

        void Apply()
        {
            if (target == null) return;
            if (m_Block == null) m_Block = new MaterialPropertyBlock();
            target.enabled = m_Visible > 0.005f;
            target.GetPropertyBlock(m_Block);
            m_Block.SetFloat(VisibleId, m_Visible);
            target.SetPropertyBlock(m_Block);
        }
    }
}
