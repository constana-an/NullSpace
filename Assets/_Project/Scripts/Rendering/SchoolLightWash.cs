using NullSpace.Puzzles;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 4 state-driven sunlight bounce wash (mirroring chapter 5's <see cref="BoulleeLightWash"/>): when sunlight
    /// reaches <see cref="requiredZone"/> (e.g. "L" for the 1F Lobby climax), smoothly fades in <c>_Wash</c> on the
    /// wash quads (<c>NullSpace/SHD_Boullee_LightWash</c>) and an optional warm fill light. Presentation only.
    /// </summary>
    public sealed class SchoolLightWash : MonoBehaviour
    {
        static readonly int WashId = Shader.PropertyToID("_Wash");

        [SerializeField] string requiredZone = "L";
        [SerializeField] float fadeInSeconds = 1.6f;
        [SerializeField] float fadeOutSeconds = 0.6f;
        [SerializeField] Renderer[] targets = new Renderer[0];
        [SerializeField] Light fillLight;
        [SerializeField] float fillMaxIntensity = 1.8f;

        ZoneProgress m_Progress;
        MaterialPropertyBlock m_Block;
        float m_Wash;

        public float Wash => m_Wash;

        public void Configure(string zone, Renderer[] quads, Light fill = null, float maxIntensity = 1.8f)
        {
            requiredZone = zone;
            targets = quads ?? new Renderer[0];
            fillLight = fill;
            fillMaxIntensity = maxIntensity;
        }

        void Start()
        {
            m_Progress = FindAnyObjectByType<ZoneProgress>();
            if (m_Progress != null && m_Progress.LightReached(requiredZone)) m_Wash = 1f;
            Apply();
        }

        void Update()
        {
            bool lit = m_Progress != null && m_Progress.LightReached(requiredZone);
            float goal = lit ? 1f : 0f;
            if (Mathf.Approximately(m_Wash, goal)) return;
            float rate = goal > m_Wash ? 1f / Mathf.Max(0.05f, fadeInSeconds) : 1f / Mathf.Max(0.05f, fadeOutSeconds);
            m_Wash = Mathf.MoveTowards(m_Wash, goal, rate * Time.deltaTime);
            Apply();
        }

        /// <summary>Art captures (ArtCapture <c>zonesLit</c>): show the lit state in a scene that is not playing.</summary>
        public void ApplyForCapture(float amount)
        {
            m_Wash = Mathf.Clamp01(amount);
            Apply();
        }

        void Apply()
        {
            if (m_Block == null) m_Block = new MaterialPropertyBlock();
            foreach (Renderer r in targets)
            {
                if (r == null) continue;
                r.enabled = m_Wash > 0.005f;
                r.GetPropertyBlock(m_Block);
                m_Block.SetFloat(WashId, m_Wash);
                r.SetPropertyBlock(m_Block);
            }
            if (fillLight != null)
            {
                fillLight.enabled = m_Wash > 0.005f;
                fillLight.intensity = fillMaxIntensity * m_Wash;
            }
        }
    }
}
