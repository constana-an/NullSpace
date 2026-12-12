using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rooms;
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
            public readonly float Stars, Weight;
            public readonly bool On;

            public Sky(string horizon, string low, string zenith, Color band, float stars)
                : this(Hex(horizon), Hex(low), Hex(zenith), band, stars, 1f) { }

            public Sky(Color horizon, Color low, Color zenith, Color band, float stars, float weight)
            {
                Horizon = horizon; Low = low; Zenith = zenith; Band = band; Stars = stars; Weight = weight; On = true;
            }

            /// <summary><paramref name="s"/> shown over the authored ramp at <paramref name="weight"/> (0..1).</summary>
            public Sky(Sky s, float weight) : this(s.Horizon, s.Low, s.Zenith, s.Band, s.Stars, weight) { }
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
            /// <summary>C6-L2 layered rooms: the linear colour each baked layer (sun / sky / lamp luminance) is lit with;
            /// lamp / glass emission gains; the light-shaft colour; the room point lights (gains on the built colour, a = on the intensity) and
            /// the night accent lights on interactables (intensity).</summary>
            public readonly Color SunLayer, SkyLayer, LampLayer, GlassEmit, Shaft, RoomLight;
            public readonly float LampEmit, Accent;

            public Look(Color cool, Color neutral, Color warm, Color lift, Color skyGain, Color skyAdd, Color ambient, Color fog,
                        Color moon, float moonGain, Color snowTint)
                : this(cool, neutral, warm, lift, skyGain, skyAdd, ambient, fog, moon, moonGain, snowTint,
                       DuskSun, DuskSky, DuskLamp, Color.white, 1f, DuskShaft, Color.white, 0f) { }

            public Look(Color cool, Color neutral, Color warm, Color lift, Color skyGain, Color skyAdd, Color ambient, Color fog,
                        Color moon, float moonGain, Color snowTint, Color sun, Color sky, Color lamp, Color glassEmit,
                        float lampEmit, Color shaft, Color roomLight, float accent)
            {
                CoolGain = cool; NeutralGain = neutral; WarmGain = warm; Lift = lift; SkyGain = skyGain; SkyAdd = skyAdd; AmbientGain = ambient;
                Fog = fog; MoonColour = moon; MoonGain = moonGain;
                SnowTint = snowTint;
                SunLayer = sun; SkyLayer = sky; LampLayer = lamp; GlassEmit = glassEmit; LampEmit = lampEmit; Shaft = shaft;
                RoomLight = roomLight; Accent = accent;
            }

            /// <summary>a + (b - a) t, field by field; <paramref name="tLamp"/> drives the lamps (emission, lamp layer,
            /// room lights, accents) so a switch can let the window light go first and the lamps come up after.</summary>
            public static Look Lerp(Look a, Look b, float t, float tLamp)
            {
                Color L(Color x, Color y) => Color.LerpUnclamped(x, y, t);
                Color Lw(Color x, Color y) => Color.LerpUnclamped(x, y, tLamp);
                Color fogA = a.Fog.a > 0f ? a.Fog : b.Fog, fogB = b.Fog.a > 0f ? b.Fog : a.Fog;
                Color moonA = a.MoonColour.a > 0f ? a.MoonColour : b.MoonColour, moonB = b.MoonColour.a > 0f ? b.MoonColour : a.MoonColour;
                return new Look(L(a.CoolGain, b.CoolGain), L(a.NeutralGain, b.NeutralGain), Lw(a.WarmGain, b.WarmGain), L(a.Lift, b.Lift),
                    L(a.SkyGain, b.SkyGain), L(a.SkyAdd, b.SkyAdd), L(a.AmbientGain, b.AmbientGain),
                    fogA.a > 0f ? L(fogA, fogB) : Color.clear, moonA.a > 0f ? L(moonA, moonB) : Color.clear,
                    Mathf.LerpUnclamped(a.MoonGain, b.MoonGain, t), L(a.SnowTint, b.SnowTint),
                    L(a.SunLayer, b.SunLayer), L(a.SkyLayer, b.SkyLayer), Lw(a.LampLayer, b.LampLayer), L(a.GlassEmit, b.GlassEmit),
                    Mathf.LerpUnclamped(a.LampEmit, b.LampEmit, tLamp), L(a.Shaft, b.Shaft),
                    Lw(a.RoomLight, b.RoomLight), Mathf.LerpUnclamped(a.Accent, b.Accent, tLamp));
            }
        }

        /// <summary>Dusk layer colours (linear) = the shader's fallbacks (SHD_SnowInn_Compiled / SHD_SnowInn_Shaft): low warm
        /// sun beams, a mauve-neutral sky, the lamps only just lit.</summary>
        public static readonly Color DuskSun = G(1.55f, 0.92f, 0.52f), DuskSky = G(0.80f, 0.74f, 0.80f), DuskLamp = G(0.13f, 0.08f, 0.04f),
            DuskShaft = G(0.060f, 0.034f, 0.017f);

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
                // C6-L2 (layered rooms): night = no sun at all, the sky layer is a dim blue moon, the lamp layer is the
                // main light (warm, local pools); window glass goes a faint cold blue; interactables get warm accents.
                // Dawn = a bright, flat, cool-white sky (the window wall brightest), a trace of soft sun, lamps out.
                case Night:
                    return new Look(cool: G(0.50f, 0.48f, 0.40f), neutral: G(0.42f, 0.47f, 0.66f), warm: G(0.90f, 0.82f, 0.74f), lift: G(0.005f, 0.007f, 0.015f),
                        skyGain: Color.white, skyAdd: Color.black, ambient: G(0.34f, 0.44f, 0.62f),
                        fog: Hex("#25303D"), moon: Hex("#A5BACF"), moonGain: 0.45f, snowTint: G(0.82f, 1.025f, 1.27f),
                        sun: Color.black, sky: G(0.040f, 0.058f, 0.130f), lamp: G(0.46f, 0.27f, 0.12f),
                        glassEmit: G(0.16f, 0.24f, 0.42f), lampEmit: 1.25f, shaft: G(0.0035f, 0.0055f, 0.011f),
                        roomLight: new Color(1.00f, 0.78f, 0.56f, 0.85f), accent: 1.6f);
                case Dawn:
                    return new Look(cool: G(1.30f, 1.10f, 1.26f), neutral: G(1.12f, 1.04f, 1.14f), warm: G(0.62f, 0.58f, 0.64f), lift: G(0.050f, 0.054f, 0.062f),
                        skyGain: Color.white, skyAdd: Color.black, ambient: G(1.16f, 1.30f, 1.46f),
                        fog: Hex("#B9C6D2"), moon: Hex("#F4F8FF"), moonGain: 0.85f, snowTint: G(0.97f, 1.004f, 1.045f),
                        sun: G(0.28f, 0.31f, 0.36f), sky: G(1.62f, 1.76f, 1.98f), lamp: G(0.06f, 0.05f, 0.04f),
                        glassEmit: G(1.45f, 1.42f, 1.30f), lampEmit: 0.15f, shaft: G(0.020f, 0.024f, 0.030f),
                        roomLight: new Color(0.90f, 0.98f, 1.14f, 1.15f), accent: 0f);
                default:
                    return new Look(Color.white, Color.white, Color.white, Color.black, Color.white, Color.black, Color.white,
                        Color.clear, Color.clear, 1f, G(.835f, 1.024f, 1.247f));
            }
        }

        /// <summary>The live look (null outside SnowInn levels) and the act it shows (tests, logs). During a switch's
        /// transition <see cref="AppliedAct"/> is already the new act; <see cref="Transitioning"/> says the blend still runs.</summary>
        public static SnowInnActLook Active { get; private set; }
        public string AppliedAct { get; private set; }
        public int ApplyCount { get; private set; }

        /// <summary>C6-L2: an act switch through a door blends the light over this long (window light first, lamps after);
        /// it starts once the switch's fade-in is under way. Reduced motion (rotation comfort) cuts instantly.</summary>
        public const float TransitionSeconds = 2.8f, TransitionDelay = 0.35f;
        public bool Transitioning => m_T < 1f;
        public float TransitionProgress => m_T;
        public int TransitionCount { get; private set; }
        /// <summary>The accent lights placed on interactables (night readability) and their current intensity.</summary>
        public int AccentCount => m_Accents.Count;
        public float AccentIntensity { get; private set; }
        /// <summary>Review v2 §2-4 / §2-11: the stone lanterns of the courtyards burn at night (count, current intensity).</summary>
        public int LanternCount => m_Lanterns.Count;
        public float LanternIntensity { get; private set; }

        static readonly int SunId = Shader.PropertyToID("_SnowInnLayerSun");
        static readonly int SkyLayerId = Shader.PropertyToID("_SnowInnLayerSky");
        static readonly int LampId = Shader.PropertyToID("_SnowInnLayerLamp");
        static readonly int GlassEmitId = Shader.PropertyToID("_SnowInnGlassEmit");
        static readonly int LampEmitId = Shader.PropertyToID("_SnowInnLampEmit");
        static readonly int ShaftId = Shader.PropertyToID("_SnowInnShaftColour");

        const float AccentRange = 2.8f;
        static readonly Color AccentColour = new Color(1f, 0.78f, 0.52f);

        /// <summary>Review v2 §2-4 (中庭 at night: snow walls, ice runnel and ground in one dark blue): the courtyards'
        /// stone lanterns (art parts named <c>ArtPart_E1_*Lantern_*</c>, SM_E1_YukiIshi) are the night's key light - a
        /// warm point light in each fire box (no shadows), at full strength at night, off at dusk / dawn (it follows the
        /// accent ramp, so it comes up with the lamps in the act blend). Lit art parts are URP Lit: the snow field, walls
        /// and kerbs take it; the baked shells do not.</summary>
        public const string LanternPrefix = "ArtPart_E1_";
        public const float LanternNight = 5.5f, LanternRange = 9f;
        static readonly Color LanternColour = new Color(1f, 0.72f, 0.42f);
        /// <summary>The ice runnel's edge glints (review v2 §2-4): a faint cold light low over each courtyard ice strip.</summary>
        public const float IceGlintNight = 1.1f;
        static readonly Color IceGlintColour = new Color(0.62f, 0.78f, 1f);

        Light m_Moon;
        Color m_Sky, m_Equator, m_Ground, m_Fog, m_MoonColour;
        float m_FogStart, m_FogEnd;
        Vector2 m_FogFrom, m_FogTo;

        /// <summary>Linear fog start / end (m) for night and dawn. Dusk keeps the built (nearer) fog: the 2026-12-08 review
        /// asked for the far ridges at dusk to recede a step; night (the chapter's benchmark) and dawn stay as they were.</summary>
        public static readonly Vector2 NightDawnFog = new Vector2(45f, 420f);
        float m_MoonIntensity;
        bool m_Captured;
        readonly System.Collections.Generic.List<(Light light, Color colour, float intensity)> m_RoomLights =
            new System.Collections.Generic.List<(Light, Color, float)>();
        readonly System.Collections.Generic.List<Light> m_Accents = new System.Collections.Generic.List<Light>();
        readonly System.Collections.Generic.List<(Light light, float night)> m_Lanterns =
            new System.Collections.Generic.List<(Light, float)>();
        GameObject m_AccentRoot;
        Look m_From, m_To;
        Sky m_SkyFrom, m_SkyTo;
        float m_T = 1f, m_Delay;

        // Only root-level scenery emitters. Snow from sockets and steam at doors communicate puzzle state.
        readonly System.Collections.Generic.List<(ParticleSystem system, float rate, int limit)> m_Weather = new();
        DisplaySettings.DetailMode m_WeatherDetail = DisplaySettings.DetailMode.Default;

        public static float WeatherDensity(DisplaySettings.DetailMode detail) => detail switch
        {
            DisplaySettings.DetailMode.Performance => 0.60f,
            DisplaySettings.DetailMode.High => 1.25f,
            _ => 1f
        };

        void ApplyWeatherDetail(DisplaySettings.DetailMode detail)
        {
            if (detail == m_WeatherDetail) return;
            m_WeatherDetail = detail;
            float density = WeatherDensity(detail);
            foreach (var (system, rate, limit) in m_Weather)
            {
                if (!system) continue;
                var emission = system.emission;
                emission.rateOverTimeMultiplier = rate * density;
                // Bound particles already alive when switching down. Never grow the authored pool.
                var main = system.main;
                int cap = Mathf.Max(1, Mathf.RoundToInt(limit * Mathf.Min(1f, density)));
                if (main.maxParticles != cap) main.maxParticles = cap;
            }
        }

        void Start()
        {
            // Start runs after the scene has finished loading. Cache both the emitters and
            // their authored values once so repeated changes never compound the scale.
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                if (!root.TryGetComponent(out ParticleSystem ps)) continue;
                if (root.name == "SnowInn_Snowfall" || root.name.StartsWith("SnowInn_Steam_", System.StringComparison.Ordinal))
                    m_Weather.Add((ps, ps.emission.rateOverTimeMultiplier, ps.main.maxParticles));
            }
            ApplyWeatherDetail(DisplaySettings.Detail);
        }

        void OnEnable()
        {
            Active = this;
            ActDirector.Changed += OnChanged;
            Capture();
            AppliedAct = null;
            Apply(ActDirector.CurrentActId, false);
        }

        void OnDisable()
        {
            ActDirector.Changed -= OnChanged;
            ApplyWeatherDetail(DisplaySettings.DetailMode.Default);
            Restore();
            if (Active == this) Active = null;
        }

        void Update()
        {
            ApplyWeatherDetail(DisplaySettings.Detail);
            string act = ActDirector.CurrentActId;
            if (Normalise(act) != AppliedAct) Apply(act, false);
            if (m_T < 1f)
            {
                float dt = GameClock.UnscaledDeltaTime;
                if (m_Delay > 0f) m_Delay -= dt;
                else m_T = Mathf.Min(1f, m_T + dt / TransitionSeconds);
                Push();
            }
        }

        void OnChanged(string act, string nameKey, bool switched) => Apply(act, switched);

        static string Normalise(string act) => act == Night || act == Dawn ? act : Dusk;

        void Capture()
        {
            if (m_Captured) return;
            m_Sky = RenderSettings.ambientSkyColor;
            m_Equator = RenderSettings.ambientEquatorColor;
            m_Ground = RenderSettings.ambientGroundColor;
            m_Fog = RenderSettings.fogColor;
            m_FogStart = RenderSettings.fogStartDistance;
            m_FogEnd = RenderSettings.fogEndDistance;
            m_Moon = FindMoon();
            if (m_Moon != null)
            {
                m_MoonColour = m_Moon.color;
                m_MoonIntensity = m_Moon.intensity;
            }
            m_RoomLights.Clear();
            foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.name == "RoomLight" && l.type == LightType.Point) m_RoomLights.Add((l, l.color, l.intensity));
            m_Captured = true;
        }

        static Light FindMoon()
        {
            foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional && l.name == "Moon") return l;
            return RenderSettings.sun;
        }

        /// <summary>Show <paramref name="act"/>: at once, or (a door switch, motion allowed) blended from what is on screen.</summary>
        void Apply(string act, bool animate)
        {
            string a = Normalise(act);
            Look target = For(a);
            Sky sky = SkyFor(a);
            bool blend = animate && AppliedAct != null && AppliedAct != a && ComfortSettings.Rotation != RotationComfort.ReducedMotion;
            if (blend)
            {
                m_From = Current();
                m_SkyFrom = CurrentSky();
                m_FogFrom = new Vector2(RenderSettings.fogStartDistance, RenderSettings.fogEndDistance);
                m_T = 0f;
                m_Delay = TransitionDelay;
                TransitionCount++;
            }
            else m_T = 1f;
            m_To = target;
            m_SkyTo = sky;
            m_FogTo = a == Dusk ? new Vector2(m_FogStart, m_FogEnd) : NightDawnFog;
            if (AppliedAct != a) Debug.Log($"[SnowInnActLook] act={a}{(blend ? $" blend={TransitionSeconds:F1}s" : "")}");
            AppliedAct = a;
            ApplyCount++;
            EnsureAccents();
            Push();
        }

        /// <summary>Window light leaves over the first two thirds, the lamps come up over the last two thirds.</summary>
        float TWindow => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(m_T / 0.65f));
        float TLamp => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((m_T - 0.3f) / 0.7f));

        Look Current() => m_T >= 1f ? m_To : Look.Lerp(m_From, m_To, TWindow, TLamp);

        Sky CurrentSky() => m_T >= 1f ? m_SkyTo : m_SkyBlend;
        Sky m_SkyBlend;

        void Push()
        {
            Look look = Current();
            Shader.SetGlobalVector(CoolId, (Vector4)(look.CoolGain - Color.white));
            Shader.SetGlobalVector(NeutralId, (Vector4)(look.NeutralGain - Color.white));
            Shader.SetGlobalVector(WarmId, (Vector4)(look.WarmGain - Color.white));
            Shader.SetGlobalVector(LiftId, (Vector4)look.Lift);
            Shader.SetGlobalVector(SnowTintId, (Vector4)look.SnowTint);
            Shader.SetGlobalVector(SkyTintId, (Vector4)(look.SkyGain - Color.white));
            Shader.SetGlobalVector(SkyAddId, (Vector4)look.SkyAdd);
            Shader.SetGlobalVector(SunId, Layer(look.SunLayer));
            Shader.SetGlobalVector(SkyLayerId, Layer(look.SkyLayer));
            Shader.SetGlobalVector(LampId, Layer(look.LampLayer));
            Shader.SetGlobalVector(GlassEmitId, (Vector4)(look.GlassEmit - Color.white));
            Shader.SetGlobalFloat(LampEmitId, look.LampEmit - 1f);
            Shader.SetGlobalVector(ShaftId, Layer(look.Shaft));
            m_SkyBlend = m_T >= 1f ? m_SkyTo : BlendSky(m_SkyFrom, m_SkyTo, TWindow);
            SetSky(m_SkyBlend);
            if (m_Captured)
            {
                RenderSettings.ambientSkyColor = m_Sky * look.AmbientGain;
                RenderSettings.ambientEquatorColor = m_Equator * look.AmbientGain;
                RenderSettings.ambientGroundColor = m_Ground * look.AmbientGain;
                RenderSettings.fogColor = look.Fog.a > 0f ? look.Fog : m_Fog;
                Vector2 fog = m_T >= 1f ? m_FogTo : Vector2.Lerp(m_FogFrom, m_FogTo, TWindow);
                RenderSettings.fogStartDistance = fog.x;
                RenderSettings.fogEndDistance = fog.y;
                if (m_Moon != null)
                {
                    m_Moon.color = look.MoonColour.a > 0f ? look.MoonColour : m_MoonColour;
                    m_Moon.intensity = m_MoonIntensity * look.MoonGain;
                }
                foreach (var (l, colour, intensity) in m_RoomLights)
                {
                    if (l == null) continue;
                    l.color = new Color(colour.r * look.RoomLight.r, colour.g * look.RoomLight.g, colour.b * look.RoomLight.b, colour.a);
                    l.intensity = intensity * look.RoomLight.a;
                }
            }
            AccentIntensity = look.Accent;
            foreach (Light l in m_Accents)
                if (l != null)
                {
                    l.intensity = look.Accent;
                    l.enabled = look.Accent > 0.01f;
                }
            float lantern = Mathf.Clamp01(look.Accent / NightAccent);
            LanternIntensity = lantern * LanternNight;
            foreach (var (l, night) in m_Lanterns)
                if (l != null)
                {
                    l.intensity = lantern * night;
                    l.enabled = lantern > 0.01f;
                }
        }

        static Vector4 Layer(Color c) => new Vector4(c.r, c.g, c.b, 1f);

        /// <summary>Sky ramps blend through the shader's own weight (w of the zenith): authored dusk (off) to an act's ramp
        /// fades it in; two act ramps blend colour by colour.</summary>
        static Sky BlendSky(Sky a, Sky b, float t)
        {
            if (!a.On && !b.On) return default;
            if (!a.On) return new Sky(b, t);
            if (!b.On) return new Sky(a, 1f - t);
            return new Sky(Color.Lerp(a.Horizon, b.Horizon, t), Color.Lerp(a.Low, b.Low, t), Color.Lerp(a.Zenith, b.Zenith, t),
                Color.Lerp(a.Band, b.Band, t), Mathf.Lerp(a.Stars, b.Stars, t), 1f);
        }

        /// <summary>Night readability (review v1 §2.6): a small warm point light (no shadows) over each interactable - lamp
        /// seats, shoji, pressure plates, valves and inlets, lifts and their levers. The compiled rooms are baked (they ignore
        /// real-time lights), so these light only the gameplay objects: they stand out of a dark room. Children of the
        /// object, so they ride a lift or a turning shell; presentation only.</summary>
        void EnsureAccents()
        {
            if (m_AccentRoot != null || m_Accents.Count > 0) return;
            void Add(Component c, Vector3 offset, float range)
            {
                if (c == null) return;
                var go = new GameObject("SnowInnNightAccent") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(c.transform, false);
                go.transform.position = c.transform.position + offset;
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = AccentColour;
                l.range = range;
                l.intensity = 0f;
                l.shadows = LightShadows.None;
                l.renderMode = LightRenderMode.ForcePixel;
                l.enabled = false;
                m_Accents.Add(l);
            }
            foreach (LampSocket c in FindObjectsByType<LampSocket>(FindObjectsSortMode.None)) Add(c, Vector3.up * 1.1f, AccentRange);
            foreach (ShojiPanel c in FindObjectsByType<ShojiPanel>(FindObjectsSortMode.None))
                Add(c, Vector3.up * 0.3f - c.transform.forward * 1.1f, AccentRange + 0.6f);
            foreach (PressurePlate c in FindObjectsByType<PressurePlate>(FindObjectsSortMode.None)) Add(c, Vector3.up * 1.2f, AccentRange);
            foreach (PoolValve c in FindObjectsByType<PoolValve>(FindObjectsSortMode.None)) Add(c, Vector3.up * 0.6f, AccentRange);
            foreach (PoolInlet c in FindObjectsByType<PoolInlet>(FindObjectsSortMode.None)) Add(c, Vector3.down * 0.5f, AccentRange);
            foreach (MovingPlatform c in FindObjectsByType<MovingPlatform>(FindObjectsSortMode.None)) Add(c, Vector3.up * 1.3f, AccentRange + 0.4f);
            foreach (SnowLever c in FindObjectsByType<SnowLever>(FindObjectsSortMode.None)) Add(c, Vector3.up * 0.5f, AccentRange - 0.6f);
            AddLanterns();
            m_AccentRoot = gameObject;
        }

        /// <summary>The night is the night act's accent level (the lanterns' full strength).</summary>
        static readonly float NightAccent = For(Night).Accent;

        Light NightLight(Transform parent, Vector3 position, Color colour, float range)
        {
            var go = new GameObject("SnowInnNightLantern") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = colour;
            l.range = range;
            l.intensity = 0f;
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.ForcePixel;
            l.enabled = false;
            return l;
        }

        /// <summary>A light in each courtyard stone lantern's fire box (upper third of its bounds) and a cold glint low
        /// over each exterior ice strip (<see cref="IceSurface"/> renderers in an exterior room's shell).</summary>
        void AddLanterns()
        {
            foreach (Transform t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (!t.name.StartsWith(LanternPrefix, System.StringComparison.Ordinal) || !t.name.Contains("Lantern_")) continue;
                Renderer[] rs = t.GetComponentsInChildren<Renderer>(true);
                if (rs.Length == 0) continue;
                Bounds b = rs[0].bounds;
                foreach (Renderer r in rs) b.Encapsulate(r.bounds);
                Vector3 fire = new Vector3(b.center.x, b.min.y + b.size.y * 0.62f, b.center.z);
                m_Lanterns.Add((NightLight(t, fire, LanternColour, LanternRange), LanternNight));
            }
            foreach (IceSurface ice in FindObjectsByType<IceSurface>(FindObjectsSortMode.None))
            {
                RoomShell shell = ice.GetComponentInParent<RoomShell>();
                ExteriorBounds open = shell != null ? shell.GetComponent<ExteriorBounds>() : null;
                if (open == null) continue;
                IceRect r = ice.WorldRect;
                Vector3 axis = r.Rotation * (r.HalfSize.x >= r.HalfSize.y ? Vector3.right : Vector3.forward);
                float half = Mathf.Max(r.HalfSize.x, r.HalfSize.y);
                // one glint every ~4 m along the strip, 0.6 m above it
                int n = Mathf.Max(1, Mathf.RoundToInt(half * 2f / 4f));
                for (int i = 0; i < n; i++)
                {
                    float u = n == 1 ? 0f : Mathf.Lerp(-half + 2f, half - 2f, i / (float)(n - 1));
                    m_Lanterns.Add((NightLight(ice.transform, r.Center + axis * u + r.Normal * 0.6f, IceGlintColour, 3.2f),
                        IceGlintNight));
                }
            }
        }

        void DestroyAccents()
        {
            foreach (var (l, _) in m_Lanterns)
                if (l != null)
                {
                    if (Application.isPlaying) Destroy(l.gameObject);
                    else DestroyImmediate(l.gameObject);
                }
            m_Lanterns.Clear();
            foreach (Light l in m_Accents)
                if (l != null)
                {
                    if (Application.isPlaying) Destroy(l.gameObject);
                    else DestroyImmediate(l.gameObject);
                }
            m_Accents.Clear();
            m_AccentRoot = null;
        }

        static void SetSky(Sky sky)
        {
            Color z = sky.On ? sky.Zenith.linear : Color.black;
            Shader.SetGlobalVector(SkyHorizonId, sky.On ? (Vector4)sky.Horizon.linear : Vector4.zero);
            Shader.SetGlobalVector(SkyLowId, sky.On ? (Vector4)sky.Low.linear : Vector4.zero);
            Shader.SetGlobalVector(SkyZenithId, new Vector4(z.r, z.g, z.b, sky.On ? sky.Weight : 0f));
            Shader.SetGlobalVector(SkyBandId, sky.On ? (Vector4)sky.Band : Vector4.zero);
            Shader.SetGlobalFloat(SkyStarsId, sky.On ? sky.Stars : 0f);
        }

        void Restore()
        {
            m_T = 1f;
            Shader.SetGlobalVector(CoolId, Vector4.zero);
            Shader.SetGlobalVector(NeutralId, Vector4.zero);
            Shader.SetGlobalVector(WarmId, Vector4.zero);
            Shader.SetGlobalVector(LiftId, Vector4.zero);
            Shader.SetGlobalVector(SnowTintId, Vector4.zero);
            Shader.SetGlobalVector(SkyTintId, Vector4.zero);
            Shader.SetGlobalVector(SkyAddId, Vector4.zero);
            Shader.SetGlobalVector(SunId, Vector4.zero);
            Shader.SetGlobalVector(SkyLayerId, Vector4.zero);
            Shader.SetGlobalVector(LampId, Vector4.zero);
            Shader.SetGlobalVector(GlassEmitId, Vector4.zero);
            Shader.SetGlobalFloat(LampEmitId, 0f);
            Shader.SetGlobalVector(ShaftId, Vector4.zero);
            SetSky(default);
            DestroyAccents();
            if (!m_Captured) return;
            RenderSettings.ambientSkyColor = m_Sky;
            RenderSettings.ambientEquatorColor = m_Equator;
            RenderSettings.ambientGroundColor = m_Ground;
            RenderSettings.fogColor = m_Fog;
            RenderSettings.fogStartDistance = m_FogStart;
            RenderSettings.fogEndDistance = m_FogEnd;
            if (m_Moon != null)
            {
                m_Moon.color = m_MoonColour;
                m_Moon.intensity = m_MoonIntensity;
            }
            foreach (var (l, colour, intensity) in m_RoomLights)
                if (l != null)
                {
                    l.color = colour;
                    l.intensity = intensity;
                }
        }

        /// <summary>Editor captures (ArtCapture "act"): show an act's look on a scene that is not playing, then put it back.</summary>
        public void ApplyForCapture(string act)
        {
            m_Captured = false;
            Capture();
            Apply(act, false);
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
        public static Vector4 GlobalSunLayer => Shader.GetGlobalVector(SunId);
        public static Vector4 GlobalLampLayer => Shader.GetGlobalVector(LampId);
    }
}
