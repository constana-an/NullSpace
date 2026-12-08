using NullSpace.Puzzles;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 5 zone D night "moon in the mirror" (Zone_D_Night_MoonRelay_v0.1.md §1.3, user 2026-12-02): the look of
    /// one moon well, reading <see cref="MirrorSystem"/> only. The grate in the hall's moat glows while the hall mirror
    /// would light it (live while its crank turns, so the obelisk's shadow visibly dims it); the well's mouth in the
    /// crypt ceiling, the cold shaft down to the fed mirror and the moon disc on that mirror light once the well is
    /// committed lit; the night star on the far bank hangs there from nightfall. Presentation only, no collider.
    /// </summary>
    public sealed class BoulleeMoonWell : MonoBehaviour
    {
        public const string ObjectName = "BoulleeMoonWell";
        public const float FadeSeconds = 0.5f;
        /// <summary>The dark grate / mouth / disc keep this much (a frosted pane you can find at night, not a lamp).</summary>
        public const float DarkLevel = 0.12f;
        static readonly int LevelId = Shader.PropertyToID("_Level");
        static readonly int IntensityId = Shader.PropertyToID("_Intensity");

        [SerializeField] string wellId;
        [SerializeField] string starId;
        [SerializeField] Renderer[] grate = System.Array.Empty<Renderer>();
        [SerializeField] Renderer[] mouth = System.Array.Empty<Renderer>();
        [SerializeField] Renderer[] disc = System.Array.Empty<Renderer>();
        [SerializeField] Renderer shaft;
        [SerializeField] float shaftIntensity = 1f;
        [SerializeField] Renderer star;

        MaterialPropertyBlock m_Block;
        float m_Grate = -1f, m_Fed = -1f, m_Star = -1f;

        public string WellId => wellId;
        /// <summary>0..1 now (tests, probes).</summary>
        public float GrateLevel => Mathf.Max(0f, m_Grate);
        public float FedLevel => Mathf.Max(0f, m_Fed);
        public float StarLevel => Mathf.Max(0f, m_Star);
        public bool ShaftVisible => shaft != null && shaft.enabled;

        public void Configure(string well, Renderer[] grateGlow, Renderer[] mouthGlow, Renderer[] moonDisc, Renderer wellShaft,
            float wellShaftIntensity, string nightStar, Renderer starGlow)
        {
            wellId = well;
            grate = grateGlow;
            mouth = mouthGlow;
            disc = moonDisc;
            shaft = wellShaft;
            shaftIntensity = wellShaftIntensity;
            starId = nightStar;
            star = starGlow;
        }

        void Update()
        {
            MirrorSystem system = MirrorSystem.Find();
            NightDirector night = NightDirector.Find();
            bool isNight = night != null && night.IsNight;
            bool grateOn = system != null && system.WellShownLit(wellId);
            bool fedOn = system != null && system.WellLit(wellId);
            Step(ref m_Grate, grateOn ? 1f : isNight ? DarkLevel : 0f, grate);
            float fed = Step(ref m_Fed, fedOn ? 1f : isNight ? DarkLevel : 0f, mouth);
            Apply(disc, Mathf.SmoothStep(0f, 1f, fed));
            if (shaft != null)
            {
                float k = Mathf.InverseLerp(DarkLevel, 1f, fed);
                shaft.enabled = k > 0.01f;
                if (shaft.enabled)
                {
                    m_Block ??= new MaterialPropertyBlock();
                    shaft.GetPropertyBlock(m_Block);
                    m_Block.SetFloat(IntensityId, shaftIntensity * k);
                    shaft.SetPropertyBlock(m_Block);
                }
            }
            if (star != null)
            {
                bool lit = night != null && !string.IsNullOrEmpty(starId) && night.Stars.Contains(starId);
                float s = Step(ref m_Star, isNight ? (lit ? 0.45f : 1f) : 0f, null);
                star.enabled = s > 0.01f;
                if (star.enabled) Apply(new[] { star }, s * (1f + 0.12f * Mathf.Sin(Time.time * 2.1f)));
            }
        }

        float Step(ref float level, float target, Renderer[] renderers)
        {
            float next = level < 0f ? target : Mathf.MoveTowards(level, target, Time.deltaTime / FadeSeconds);
            if (renderers != null && !Mathf.Approximately(next, level)) Apply(renderers, Mathf.SmoothStep(0f, 1f, next));
            level = next;
            return next;
        }

        void Apply(Renderer[] renderers, float level)
        {
            m_Block ??= new MaterialPropertyBlock();
            foreach (Renderer r in renderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(m_Block);
                m_Block.SetFloat(LevelId, level);
                r.SetPropertyBlock(m_Block);
                r.enabled = level > 0.001f;
            }
        }
    }
}
