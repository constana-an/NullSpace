using NullSpace.Puzzles;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 6 act look (C6-L1): dusk / night / dawn for the SnowInn_v1 style, presentation only (no colliders, no
    /// gameplay state). Installed by <c>SnowInnLevelStyle</c> next to the moon; follows <see cref="ActDirector"/>: its
    /// <see cref="ActDirector.Changed"/> event (door switch, level start, checkpoint continue, restart) and, every frame,
    /// <see cref="ActDirector.CurrentActId"/> (so a look installed after the event still lands right).
    /// <list type="bullet">
    /// <item>Compiled rooms and the exterior (<c>SHD_SnowInn_Compiled</c>): the bake is split by warmth - cool = moon
    /// through windows and clerestories, neutral = room fills, warm = lamp pools - and each band gets its own gain, plus a
    /// lift (globals <c>_SnowInnActCool / _SnowInnActNeutral / _SnowInnActWarm / _SnowInnActLift</c>, stored as gain - 1: unset = no change).</item>
    /// <item>Sky (<c>SHD_SnowInn_Sky</c>: <c>_SnowInnSkyTint / _SnowInnSkyAdd</c>), ambient, fog colour and the moon
    /// light (ArtParts and gameplay objects are lit by these).</item>
    /// </list>
    /// Dusk keeps the scene lighting as built; levels without acts stay dusk. Everything is restored on disable, so the
    /// menu backdrop and other levels never inherit a night.
    /// </summary>
    [DefaultExecutionOrder(70)]
    public sealed class SnowInnActLook : MonoBehaviour
    {
        public const string Dusk = "dusk", Night = "night", Dawn = "dawn";

        static readonly int CoolId = Shader.PropertyToID("_SnowInnActCool");
        static readonly int NeutralId = Shader.PropertyToID("_SnowInnActNeutral");
        static readonly int WarmId = Shader.PropertyToID("_SnowInnActWarm");
        static readonly int LiftId = Shader.PropertyToID("_SnowInnActLift");
        static readonly int SnowTintId = Shader.PropertyToID("_SnowInnActSnowTint");
        static readonly int SkyTintId = Shader.PropertyToID("_SnowInnSkyTint");
        static readonly int SkyAddId = Shader.PropertyToID("_SnowInnSkyAdd");
        static readonly int SkyHorizonId = Shader.PropertyToID("_SnowInnSkyActHorizon");
        static readonly int SkyLowId = Shader.PropertyToID("_SnowInnSkyActLow");
        static readonly int SkyZenithId = Shader.PropertyToID("_SnowInnSkyActZenith");
        static readonly int SkyBandId = Shader.PropertyToID("_SnowInnSkyActBand");
        static readonly int SkyStarsId = Shader.PropertyToID("_SnowInnSkyStars");

        /// <summary>An act's own sky ramp (SHD_SnowInn_Sky), replacing the authored dusk ramp: colours sRGB, band = a thin
        /// glow hugging the horizon (stronger toward the sunset side), stars = HDR strength of the point stars. Dusk = none.</summary>
        public readonly struct Sky
        {
            public readonly Color Horizon, Low, Zenith, Band;
            public readonly float Stars;
            public readonly bool On;

            public Sky(string horizon, string low, string zenith, Color band, float stars)
            {
                Horizon = Hex(horizon); Low = Hex(low); Zenith = Hex(zenith); Band = band; Stars = stars; On = true;
            }
        }

        /// <summary>Night = deep blue going to near black overhead, with stars (no red / violet left); dawn = pale blue-white,
        /// a little warmth only on the horizon. Dusk keeps the authored rose / mauve ramp.</summary>
        public static Sky SkyFor(string act)
        {
            switch (act)
            {
                case Night: return new Sky("#1B2A40", "#0E1A2E", "#03060E", G(0.010f, 0.016f, 0.030f), 1.6f);
                case Dawn: return new Sky("#E4EAEE", "#BFD3E4", "#7FA6CC", G(0.80f, 0.44f, 0.22f), 0f);
                default: return default;
            }
        }

        /// <summary>One act's grade. Gains multiply (1 = as built); lift / sky add are linear additions.</summary>
        public readonly struct Look
        {
            public readonly Color CoolGain, NeutralGain, WarmGain, Lift, SkyGain, SkyAdd, AmbientGain, Fog, MoonColour, SnowTint;
            public readonly float MoonGain;

            public Look(Color cool, Color neutral, Color warm, Color lift, Color skyGain, Color skyAdd, Color ambient, Color fog,
                        Color moon, float moonGain, Color snowTint)
            {
                CoolGain = cool; NeutralGain = neutral; WarmGain = warm; Lift = lift; SkyGain = skyGain; SkyAdd = skyAdd; AmbientGain = ambient;
                Fog = fog; MoonColour = moon; MoonGain = moonGain;
                SnowTint = snowTint;
            }
        }

        static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out Color c) ? c : Color.magenta;
        static Color G(float r, float g, float b) => new Color(r, g, b, 1f);

        /// <summary>The act grades (Documentation/ArtBible/Chapter6_SnowInn_Direction.md §3): night = cold and dark - the
        /// neutral room fill drops to under half and goes blue, plus a blue lift so paper doors, frames and props stay readable
        /// (playtest review v1 §2.6), the moon patch goes a dim moonlight grey-blue (about half), the warm lamp pools and the
        /// self-lit lamps, shoji and lanterns (emission, untouched) dominate;
        /// dawn = pale cool snow and softer shadows (lamps pale out).</summary>
        public static Look For(string act)
        {
            switch (act)
            {
                case Night:
                    return new Look(cool: G(0.50f, 0.48f, 0.40f), neutral: G(0.42f, 0.47f, 0.66f), warm: G(0.90f, 0.82f, 0.74f), lift: G(0.012f, 0.015f, 0.028f),
                        skyGain: Color.white, skyAdd: Color.black, ambient: G(0.38f, 0.50f, 0.65f),
                        fog: Hex("#25303D"), moon: Hex("#A5BACF"), moonGain: 0.55f, snowTint: G(0.82f, 1.025f, 1.27f));
                case Dawn:
                    return new Look(cool: G(1.30f, 1.10f, 1.26f), neutral: G(1.12f, 1.04f, 1.14f), warm: G(0.62f, 0.58f, 0.64f), lift: G(0.060f, 0.050f, 0.068f),
                        skyGain: Color.white, skyAdd: Color.black, ambient: G(1.14f, 1.27f, 1.41f),
                        fog: Hex("#B9C6D2"), moon: Hex("#EDF4FF"), moonGain: 0.85f, snowTint: G(0.97f, 1.004f, 1.045f));
                default:
                    return new Look(Color.white, Color.white, Color.white, Color.black, Color.white, Color.black, Color.white,
                        Color.clear, Color.clear, 1f, G(1.13f, 0.975f, 0.87f));
            }
        }

        /// <summary>The live look (null outside SnowInn levels) and the act it shows (tests, logs).</summary>
        public static SnowInnActLook Active { get; private set; }
        public string AppliedAct { get; private set; }
        public int ApplyCount { get; private set; }

        Light m_Moon;
        Color m_Sky, m_Equator, m_Ground, m_Fog, m_MoonColour;
        float m_MoonIntensity;
        bool m_Captured;

        void OnEnable()
        {
            Active = this;
            ActDirector.Changed += OnChanged;
            Capture();
            AppliedAct = null;
            Apply(ActDirector.CurrentActId);
        }

        void OnDisable()
        {
            ActDirector.Changed -= OnChanged;
            Restore();
            if (Active == this) Active = null;
        }

        void Update()
        {
            string act = ActDirector.CurrentActId;
            if (Normalise(act) != AppliedAct) Apply(act);
        }

        void OnChanged(string act, string nameKey, bool switched) => Apply(act);

        static string Normalise(string act) => act == Night || act == Dawn ? act : Dusk;

        void Capture()
        {
            if (m_Captured) return;
            m_Sky = RenderSettings.ambientSkyColor;
            m_Equator = RenderSettings.ambientEquatorColor;
            m_Ground = RenderSettings.ambientGroundColor;
            m_Fog = RenderSettings.fogColor;
            m_Moon = FindMoon();
            if (m_Moon != null)
            {
                m_MoonColour = m_Moon.color;
                m_MoonIntensity = m_Moon.intensity;
            }
            m_Captured = true;
        }

        static Light FindMoon()
        {
            foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional && l.name == "Moon") return l;
            return RenderSettings.sun;
        }

        void Apply(string act)
        {
            string a = Normalise(act);
            Look look = For(a);
            Shader.SetGlobalVector(CoolId, (Vector4)(look.CoolGain - Color.white));
            Shader.SetGlobalVector(NeutralId, (Vector4)(look.NeutralGain - Color.white));
            Shader.SetGlobalVector(WarmId, (Vector4)(look.WarmGain - Color.white));
            Shader.SetGlobalVector(LiftId, (Vector4)look.Lift);
            Shader.SetGlobalVector(SnowTintId, (Vector4)look.SnowTint);
            Shader.SetGlobalVector(SkyTintId, (Vector4)(look.SkyGain - Color.white));
            Shader.SetGlobalVector(SkyAddId, (Vector4)look.SkyAdd);
            SetSky(SkyFor(a));
            if (m_Captured)
            {
                RenderSettings.ambientSkyColor = m_Sky * look.AmbientGain;
                RenderSettings.ambientEquatorColor = m_Equator * look.AmbientGain;
                RenderSettings.ambientGroundColor = m_Ground * look.AmbientGain;
                RenderSettings.fogColor = look.Fog.a > 0f ? look.Fog : m_Fog;
                if (m_Moon != null)
                {
                    m_Moon.color = look.MoonColour.a > 0f ? look.MoonColour : m_MoonColour;
                    m_Moon.intensity = m_MoonIntensity * look.MoonGain;
                }
            }
            if (AppliedAct != a) Debug.Log($"[SnowInnActLook] act={a}");
            AppliedAct = a;
            ApplyCount++;
        }

        static void SetSky(Sky sky)
        {
            Color z = sky.On ? sky.Zenith.linear : Color.black;
            Shader.SetGlobalVector(SkyHorizonId, sky.On ? (Vector4)sky.Horizon.linear : Vector4.zero);
            Shader.SetGlobalVector(SkyLowId, sky.On ? (Vector4)sky.Low.linear : Vector4.zero);
            Shader.SetGlobalVector(SkyZenithId, new Vector4(z.r, z.g, z.b, sky.On ? 1f : 0f));
            Shader.SetGlobalVector(SkyBandId, sky.On ? (Vector4)sky.Band : Vector4.zero);
            Shader.SetGlobalFloat(SkyStarsId, sky.On ? sky.Stars : 0f);
        }

        void Restore()
        {
            Shader.SetGlobalVector(CoolId, Vector4.zero);
            Shader.SetGlobalVector(NeutralId, Vector4.zero);
            Shader.SetGlobalVector(WarmId, Vector4.zero);
            Shader.SetGlobalVector(LiftId, Vector4.zero);
            Shader.SetGlobalVector(SnowTintId, Vector4.zero);
            Shader.SetGlobalVector(SkyTintId, Vector4.zero);
            Shader.SetGlobalVector(SkyAddId, Vector4.zero);
            SetSky(default);
            if (!m_Captured) return;
            RenderSettings.ambientSkyColor = m_Sky;
            RenderSettings.ambientEquatorColor = m_Equator;
            RenderSettings.ambientGroundColor = m_Ground;
            RenderSettings.fogColor = m_Fog;
            if (m_Moon != null)
            {
                m_Moon.color = m_MoonColour;
                m_Moon.intensity = m_MoonIntensity;
            }
        }

        /// <summary>Editor captures (ArtCapture "act"): show an act's look on a scene that is not playing, then put it back.</summary>
        public void ApplyForCapture(string act)
        {
            m_Captured = false;
            Capture();
            Apply(act);
        }

        public void RestoreAfterCapture()
        {
            Restore();
            AppliedAct = null;
        }

        /// <summary>The global gains as the shaders read them (tests).</summary>
        public static Vector4 GlobalCoolGain => Shader.GetGlobalVector(CoolId) + Vector4.one;
        public static Vector4 GlobalWarmGain => Shader.GetGlobalVector(WarmId) + Vector4.one;
        public static Vector4 GlobalSkyGain => Shader.GetGlobalVector(SkyTintId) + Vector4.one;
    }
}
