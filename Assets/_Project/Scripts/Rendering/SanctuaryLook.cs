using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Cinematic v2 colour script for the Paradox Sanctuary: one low sun that sets as the player climbs,
    /// with per-zone ambient, fog, sky glow and grade. Data: Resources/Sanctuary/Look.json, or a file given
    /// with <c>-sanctuaryLook &lt;path&gt;</c> (iteration without a rebuild); <c>-sanctuaryLook off</c> keeps the old look
    /// for A/B in the same player. Every value is an array so a zone may leave it out (inherit).
    /// Changes only lights, render settings, sky uniforms and a post volume: no geometry, collision or bake.
    /// </summary>
    public sealed class SanctuaryLook : MonoBehaviour
    {
        public const string Argument = "-sanctuaryLook";
        const string DataPath = "Sanctuary/Look";
        static readonly int s_MasonryWeather = Shader.PropertyToID("_SanctuaryV2Masonry");
        static readonly int s_MasonryHaze = Shader.PropertyToID("_SanctuaryV2Haze");
        static readonly int s_MasonryDetail = Shader.PropertyToID("_SanctuaryV2Detail");
        static readonly int s_Scuppers = Shader.PropertyToID("_SanctuaryV2Scuppers");
        static readonly int s_Rain = Shader.PropertyToID("_SanctuaryV2Rain");
        static readonly int s_MasonryDetailMap = Shader.PropertyToID("_SanctuaryV2DetailMap");
        public const string DetailMapPath = "Sanctuary/T_SanctuaryStoneDetail";
        Texture2D m_DetailMap;
        // Masonry role tags written into the unused _Parallax slot of the runtime CourtMasonry copies.
        public static readonly Dictionary<string, float> PavingRoles = new Dictionary<string, float>
        {
            { "M_PS_DarkSubstructure", 2f },            // substructure laid as court paving
            { "CourtHoned_M_PS_WetPavingSlate", 3f },   // dark slate flags
        };
        public const string MasonryShader = "NullSpace/Opera/CourtMasonry";
        static readonly int s_Parallax = Shader.PropertyToID("_Parallax");

        [Serializable]
        public sealed class Values
        {
            public float[] masonryWeather, masonryHazeOff, masonryDetail, masonryRain;
            public float[] sunYaw, sunPitch, sunColor, sunIntensity, sunShadow;
            public float[] ambientSky, ambientEquator, ambientGround, reflection;
            public float[] fogColor, fogDensity;
            public float[] skyGlow, skyMist, stoneGlow;
            public float[] exposure, contrast, saturation, temperature, tint, colorFilter;
            public float[] shadows, midtones, highlights, vignette, bloom, bloomThreshold;
            public float[] lampScale;
            public float[] atmoCool, atmoWarm, atmoStart, atmoDensity, atmoMax, atmoHeight, atmoFalloff, atmoSunPower, atmoShaft, atmoShaftDist, atmoShaftPower, atmoShaftSky;
        }

        [Serializable]
        public sealed class Zone
        {
            public string name;
            public float[] min, max;
            public float blend = 6f;
            public Values look;
        }

        [Serializable]
        public sealed class Data
        {
            public Values look;
            public Zone[] zones;
        }

        // Resolved, fully specified values.
        struct State
        {
            public float sunYaw, sunPitch, sunIntensity, sunShadow, reflection, fogDensity, skyGlow, skyMist, stoneGlow;
            public Color sunColor, ambientSky, ambientEquator, ambientGround, fogColor, colorFilter;
            public float exposure, contrast, saturation, temperature, tint, vignette, bloom, bloomThreshold, lampScale;
            public Vector4 shadows, midtones, highlights;
            public Color atmoCool, atmoWarm;
            public float atmoStart, atmoDensity, atmoMax, atmoHeight, atmoFalloff, atmoSunPower, atmoShaft, atmoShaftDist, atmoShaftPower, atmoShaftSky;
            public float masonryWeather, masonryHazeOff, masonryDetail, masonryRain;
        }

        Data m_Data;
        Transform m_Eye;
        Light m_Sun;
        SanctuaryTerraces m_Terraces;
        Volume m_Volume;
        VolumeProfile m_Profile;
        ColorAdjustments m_Color;
        WhiteBalance m_White;
        ShadowsMidtonesHighlights m_Smh;
        Vignette m_Vignette;
        Bloom m_Bloom;
        SanctuaryAtmosphere m_Atmosphere;
        readonly List<(Light light, float intensity)> m_Lamps = new();
        Vector4 m_SkySun0, m_SkyMist0;
        // The campaign's ambient SH is baked into its LightingData; changing the trilight colours at run time
        // does not rebuild it. Add the difference between the zone's trilight and the scene's own instead.
        SphericalHarmonicsL2 m_Probe0;
        Color m_Sky0, m_Equator0, m_Ground0;
        bool m_ProbeBound;
        static Vector3[] s_ShDirs;
        static float s_ShScale;

        public static SphericalHarmonicsL2 Trilight(Color sky, Color equator, Color ground)
        {
            if (s_ShDirs == null)
            {
                const int n = 128;
                s_ShDirs = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    float y = 1 - 2 * (i + .5f) / n, r = Mathf.Sqrt(1 - y * y), a = i * 2.39996323f;
                    s_ShDirs[i] = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                }
                var white = new SphericalHarmonicsL2();
                foreach (var d in s_ShDirs) white.AddDirectionalLight(d, Color.white, 1);
                var probe = new Color[1];
                white.Evaluate(new[] { Vector3.up }, probe);
                s_ShScale = 1f / probe[0].r;
            }
            var sh = new SphericalHarmonicsL2();
            foreach (var d in s_ShDirs)
                sh.AddDirectionalLight(d, d.y >= 0 ? Color.Lerp(equator, sky, d.y) : Color.Lerp(equator, ground, -d.y), 1);
            return sh * s_ShScale;
        }
        string m_Report;
        float m_NextReport;

        public static bool Disabled
        {
            get
            {
                var args = Environment.GetCommandLineArgs();
                int i = Array.IndexOf(args, Argument);
                return i >= 0 && i + 1 < args.Length && args[i + 1] == "off";
            }
        }

        public static SanctuaryLook Install(Scene scene, Transform eye, SanctuaryTerraces terraces)
        {
            if (Disabled) { Debug.Log("[SanctuaryLook] off"); return null; }
            string json = null, source = DataPath;
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, Argument);
            if (i >= 0 && i + 1 < args.Length && File.Exists(args[i + 1]))
            {
                source = args[i + 1];
                json = File.ReadAllText(source);
            }
            else
            {
                var asset = Resources.Load<TextAsset>(DataPath);
                if (asset) json = asset.text;
            }
            if (string.IsNullOrEmpty(json)) { Debug.LogWarning("[SanctuaryLook] no data"); return null; }
            var go = new GameObject("Sanctuary look");
            SceneManager.MoveGameObjectToScene(go, scene);
            var look = go.AddComponent<SanctuaryLook>();
            look.m_Data = JsonUtility.FromJson<Data>(json);
            look.m_Eye = eye;
            look.m_Terraces = terraces;
            look.Bind(scene);
            look.m_DetailMap = Resources.Load<Texture2D>(DetailMapPath);
            if (look.m_DetailMap) Shader.SetGlobalTexture(s_MasonryDetailMap, look.m_DetailMap);
            else Debug.LogWarning("[SanctuaryLook] missing " + DetailMapPath);
            Debug.Log($"[SanctuaryLook] installed from {source} zones={look.m_Data.zones?.Length ?? 0}");
            return look;
        }

        void Bind(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            foreach (var light in root.GetComponentsInChildren<Light>(true))
            {
                if (light.type == LightType.Directional) { if (!m_Sun || light.name == "Open sky") m_Sun = light; }
                else if (!light.bakingOutput.isBaked) m_Lamps.Add((light, light.intensity));
            }
            // Tag the runtime masonry copy of the dark substructure so the court weathering can treat its
            // horizontal faces as paving (see Weather() in SHD_OperaMasonry). Only runtime copies are touched.
            var tagged = new HashSet<Material>();
            foreach (var root in scene.GetRootGameObjects())
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            foreach (var m in r.sharedMaterials)
                if (m && m.shader.name == MasonryShader && PavingRoles.TryGetValue(m.name, out float role) && tagged.Add(m))
                    m.SetFloat(s_Parallax, role);
            Debug.Log($"[SanctuaryLook] paving role on {tagged.Count} material(s)");
            // Review aid: -sanctuaryLookProbe x,y,z[;x,y,z] lists the renderers whose bounds hold each point.
            var cli = Environment.GetCommandLineArgs();
            int probe = Array.IndexOf(cli, "-sanctuaryLookProbe");
            if (probe >= 0 && probe + 1 < cli.Length)
                foreach (var spec in cli[probe + 1].Split(';'))
                {
                    var c = spec.Split(',');
                    if (c.Length != 3) continue;
                    var at = new Vector3(float.Parse(c[0], System.Globalization.CultureInfo.InvariantCulture),
                                         float.Parse(c[1], System.Globalization.CultureInfo.InvariantCulture),
                                         float.Parse(c[2], System.Globalization.CultureInfo.InvariantCulture));
                    foreach (var root in scene.GetRootGameObjects())
                    foreach (var r in root.GetComponentsInChildren<Renderer>(false))
                        if (r.enabled && r.bounds.Contains(at))
                            foreach (var m in r.sharedMaterials)
                                if (m) Debug.Log($"[SanctuaryLook] probe {at} {r.name} | {m.name} | {m.shader.name}");
                }
            if (m_Terraces && m_Terraces.Sky)
            {
                m_SkySun0 = m_Terraces.Sky.GetVector("_Sun");
                m_SkyMist0 = m_Terraces.Sky.GetVector("_Mist");
                Debug.Log($"[SanctuaryLook] terraces sun={m_SkySun0} mist={m_SkyMist0}");
            }
            m_Probe0 = RenderSettings.ambientProbe; m_ProbeBound = true;
            m_Sky0 = RenderSettings.ambientSkyColor; m_Equator0 = RenderSettings.ambientEquatorColor; m_Ground0 = RenderSettings.ambientGroundColor;
            if (m_Sun) Debug.Log($"[SanctuaryLook] sun was {m_Sun.name} rot={m_Sun.transform.eulerAngles} color={m_Sun.color} i={m_Sun.intensity}");
            m_Profile = ScriptableObject.CreateInstance<VolumeProfile>();
            m_Profile.name = "Sanctuary look (runtime)";
            m_Color = m_Profile.Add<ColorAdjustments>(false);
            m_White = m_Profile.Add<WhiteBalance>(false);
            m_Smh = m_Profile.Add<ShadowsMidtonesHighlights>(false);
            m_Vignette = m_Profile.Add<Vignette>(false);
            m_Bloom = m_Profile.Add<Bloom>(false);
            var vgo = new GameObject("Sanctuary look volume") { layer = 2 };
            vgo.transform.SetParent(transform, false);
            m_Volume = vgo.AddComponent<Volume>();
            m_Volume.isGlobal = true;
            m_Volume.priority = 5.5f; // above the base grade (5), below local interior exposure volumes (cistern 6)
            m_Volume.sharedProfile = m_Profile;
            m_Atmosphere = gameObject.AddComponent<SanctuaryAtmosphere>();
            m_Atmosphere.Bind(m_Eye ? m_Eye.GetComponent<Camera>() : Camera.main);
            Apply(true);
        }

        void OnDestroy()
        {
            Shader.SetGlobalFloat(s_MasonryWeather, 0);
            Shader.SetGlobalFloat(s_MasonryHaze, 0);
            Shader.SetGlobalFloat(s_MasonryDetail, 0);
            Shader.SetGlobalVector(s_Scuppers, Vector4.zero);
            if (m_ProbeBound) RenderSettings.ambientProbe = m_Probe0;
            if (m_Profile) Destroy(m_Profile);
        }

        void LateUpdate() => Apply(false);

        // Review aid for frame-time pairs (look on or off): -sanctuaryLookUncapped holds vSync off every frame
        // without touching the saved display settings.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Uncap()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-sanctuaryLookUncapped") < 0) return;
            RenderPipelineManager.beginContextRendering += (_, __) =>
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
            };
            Debug.Log("[SanctuaryLook] uncapped frame timing");
        }

        static bool Has(float[] a, int n = 1) => a != null && a.Length >= n;
        static float F(float[] a, float fallback) => Has(a) ? a[0] : fallback;
        static Color C(float[] a, Color fallback) => Has(a, 3) ? new Color(a[0], a[1], a[2], 1) : fallback;
        static Vector4 V(float[] a, Vector4 fallback) => Has(a, 4) ? new Vector4(a[0], a[1], a[2], a[3]) : fallback;

        State Resolve(Values v, State s)
        {
            if (v == null) return s;
            s.sunYaw = F(v.sunYaw, s.sunYaw); s.sunPitch = F(v.sunPitch, s.sunPitch);
            s.sunColor = C(v.sunColor, s.sunColor); s.sunIntensity = F(v.sunIntensity, s.sunIntensity);
            s.sunShadow = F(v.sunShadow, s.sunShadow);
            s.ambientSky = C(v.ambientSky, s.ambientSky); s.ambientEquator = C(v.ambientEquator, s.ambientEquator);
            s.ambientGround = C(v.ambientGround, s.ambientGround); s.reflection = F(v.reflection, s.reflection);
            s.fogColor = C(v.fogColor, s.fogColor); s.fogDensity = F(v.fogDensity, s.fogDensity);
            s.skyGlow = F(v.skyGlow, s.skyGlow); s.skyMist = F(v.skyMist, s.skyMist); s.stoneGlow = F(v.stoneGlow, s.stoneGlow);
            s.exposure = F(v.exposure, s.exposure); s.contrast = F(v.contrast, s.contrast);
            s.saturation = F(v.saturation, s.saturation); s.temperature = F(v.temperature, s.temperature);
            s.tint = F(v.tint, s.tint); s.colorFilter = C(v.colorFilter, s.colorFilter);
            s.shadows = V(v.shadows, s.shadows); s.midtones = V(v.midtones, s.midtones); s.highlights = V(v.highlights, s.highlights);
            s.vignette = F(v.vignette, s.vignette); s.bloom = F(v.bloom, s.bloom);
            s.bloomThreshold = F(v.bloomThreshold, s.bloomThreshold); s.lampScale = F(v.lampScale, s.lampScale);
            s.atmoCool = C(v.atmoCool, s.atmoCool); s.atmoWarm = C(v.atmoWarm, s.atmoWarm);
            s.atmoStart = F(v.atmoStart, s.atmoStart); s.atmoDensity = F(v.atmoDensity, s.atmoDensity);
            s.atmoMax = F(v.atmoMax, s.atmoMax); s.atmoHeight = F(v.atmoHeight, s.atmoHeight);
            s.atmoFalloff = F(v.atmoFalloff, s.atmoFalloff); s.atmoSunPower = F(v.atmoSunPower, s.atmoSunPower);
            s.atmoShaft = F(v.atmoShaft, s.atmoShaft); s.atmoShaftDist = F(v.atmoShaftDist, s.atmoShaftDist); s.atmoShaftPower = F(v.atmoShaftPower, s.atmoShaftPower); s.atmoShaftSky = F(v.atmoShaftSky, s.atmoShaftSky);
            s.masonryWeather = F(v.masonryWeather, s.masonryWeather); s.masonryHazeOff = F(v.masonryHazeOff, s.masonryHazeOff); s.masonryDetail = F(v.masonryDetail, s.masonryDetail); s.masonryRain = F(v.masonryRain, s.masonryRain);
            return s;
        }

        static State Lerp(State a, State b, float t)
        {
            if (t <= 0) return a;
            if (t >= 1) return b;
            State s = a;
            s.sunYaw = Mathf.LerpAngle(a.sunYaw, b.sunYaw, t); s.sunPitch = Mathf.Lerp(a.sunPitch, b.sunPitch, t);
            s.sunColor = Color.Lerp(a.sunColor, b.sunColor, t); s.sunIntensity = Mathf.Lerp(a.sunIntensity, b.sunIntensity, t);
            s.sunShadow = Mathf.Lerp(a.sunShadow, b.sunShadow, t);
            s.ambientSky = Color.Lerp(a.ambientSky, b.ambientSky, t); s.ambientEquator = Color.Lerp(a.ambientEquator, b.ambientEquator, t);
            s.ambientGround = Color.Lerp(a.ambientGround, b.ambientGround, t); s.reflection = Mathf.Lerp(a.reflection, b.reflection, t);
            s.fogColor = Color.Lerp(a.fogColor, b.fogColor, t); s.fogDensity = Mathf.Lerp(a.fogDensity, b.fogDensity, t);
            s.skyGlow = Mathf.Lerp(a.skyGlow, b.skyGlow, t); s.skyMist = Mathf.Lerp(a.skyMist, b.skyMist, t);
            s.stoneGlow = Mathf.Lerp(a.stoneGlow, b.stoneGlow, t);
            s.exposure = Mathf.Lerp(a.exposure, b.exposure, t); s.contrast = Mathf.Lerp(a.contrast, b.contrast, t);
            s.saturation = Mathf.Lerp(a.saturation, b.saturation, t); s.temperature = Mathf.Lerp(a.temperature, b.temperature, t);
            s.tint = Mathf.Lerp(a.tint, b.tint, t); s.colorFilter = Color.Lerp(a.colorFilter, b.colorFilter, t);
            s.shadows = Vector4.Lerp(a.shadows, b.shadows, t); s.midtones = Vector4.Lerp(a.midtones, b.midtones, t);
            s.highlights = Vector4.Lerp(a.highlights, b.highlights, t);
            s.vignette = Mathf.Lerp(a.vignette, b.vignette, t); s.bloom = Mathf.Lerp(a.bloom, b.bloom, t);
            s.bloomThreshold = Mathf.Lerp(a.bloomThreshold, b.bloomThreshold, t); s.lampScale = Mathf.Lerp(a.lampScale, b.lampScale, t);
            s.atmoCool = Color.Lerp(a.atmoCool, b.atmoCool, t); s.atmoWarm = Color.Lerp(a.atmoWarm, b.atmoWarm, t);
            s.atmoStart = Mathf.Lerp(a.atmoStart, b.atmoStart, t); s.atmoDensity = Mathf.Lerp(a.atmoDensity, b.atmoDensity, t);
            s.atmoMax = Mathf.Lerp(a.atmoMax, b.atmoMax, t); s.atmoHeight = Mathf.Lerp(a.atmoHeight, b.atmoHeight, t);
            s.atmoFalloff = Mathf.Lerp(a.atmoFalloff, b.atmoFalloff, t); s.atmoSunPower = Mathf.Lerp(a.atmoSunPower, b.atmoSunPower, t);
            s.atmoShaft = Mathf.Lerp(a.atmoShaft, b.atmoShaft, t); s.atmoShaftDist = Mathf.Lerp(a.atmoShaftDist, b.atmoShaftDist, t); s.atmoShaftPower = Mathf.Lerp(a.atmoShaftPower, b.atmoShaftPower, t); s.atmoShaftSky = Mathf.Lerp(a.atmoShaftSky, b.atmoShaftSky, t);
            s.masonryWeather = Mathf.Lerp(a.masonryWeather, b.masonryWeather, t); s.masonryHazeOff = Mathf.Lerp(a.masonryHazeOff, b.masonryHazeOff, t); s.masonryDetail = Mathf.Lerp(a.masonryDetail, b.masonryDetail, t); s.masonryRain = Mathf.Lerp(a.masonryRain, b.masonryRain, t);
            return s;
        }

        State Defaults()
        {
            var e = m_Sun ? m_Sun.transform.eulerAngles : new Vector3(45, -39, 0);
            return new State {
                sunYaw = e.y, sunPitch = e.x, sunColor = m_Sun ? m_Sun.color : Color.white,
                sunIntensity = m_Sun ? m_Sun.intensity : 1, sunShadow = m_Sun ? m_Sun.shadowStrength : 1,
                ambientSky = RenderSettings.ambientSkyColor, ambientEquator = RenderSettings.ambientEquatorColor,
                ambientGround = RenderSettings.ambientGroundColor, reflection = RenderSettings.reflectionIntensity,
                fogColor = RenderSettings.fogColor, fogDensity = RenderSettings.fogDensity,
                skyGlow = m_SkySun0.w, skyMist = m_SkyMist0.w, stoneGlow = m_SkySun0.w,
                exposure = 0, contrast = 0, saturation = 0, temperature = 0, tint = 0, colorFilter = Color.white,
                shadows = new Vector4(1, 1, 1, 0), midtones = new Vector4(1, 1, 1, 0), highlights = new Vector4(1, 1, 1, 0),
                vignette = 0, bloom = -1, bloomThreshold = -1, lampScale = 1,
                atmoCool = new Color(.30f, .36f, .46f), atmoWarm = new Color(.9f, .62f, .40f),
                atmoStart = 18, atmoDensity = 0, atmoMax = 0, atmoHeight = 0, atmoFalloff = .05f, atmoSunPower = 6, atmoShaft = 0, atmoShaftDist = 40, atmoShaftPower = 6, atmoShaftSky = 40
            };
        }

        static float Distance(Vector3 p, Zone z)
        {
            var min = new Vector3(z.min[0], z.min[1], z.min[2]);
            var max = new Vector3(z.max[0], z.max[1], z.max[2]);
            var d = Vector3.Max(Vector3.Max(min - p, p - max), Vector3.zero);
            return d.magnitude;
        }

        State m_Base;
        bool m_HasBase;

        void Apply(bool first)
        {
            if (!m_HasBase) { m_Base = Resolve(m_Data.look, Defaults()); m_HasBase = true; }
            var eye = m_Eye ? m_Eye.position : (Camera.main ? Camera.main.transform.position : Vector3.zero);
            State s = m_Base;
            string report = null;
            if (m_Data.zones != null)
                foreach (var z in m_Data.zones)
                {
                    if (z == null || !Has(z.min, 3) || !Has(z.max, 3)) continue;
                    float w = 1f - Mathf.SmoothStep(0, 1, Mathf.Clamp01(Distance(eye, z) / Mathf.Max(.01f, z.blend)));
                    if (w <= 0) continue;
                    s = Lerp(s, Resolve(z.look, s), w);
                    report = (report == null ? "" : report + " ") + $"{z.name}={w:F2}";
                }
            if (m_Sun)
            {
                m_Sun.transform.rotation = Quaternion.Euler(s.sunPitch, s.sunYaw, 0);
                m_Sun.color = s.sunColor;
                m_Sun.intensity = s.sunIntensity;
                m_Sun.shadowStrength = s.sunShadow;
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = s.ambientSky;
            RenderSettings.ambientEquatorColor = s.ambientEquator;
            RenderSettings.ambientGroundColor = s.ambientGround;
            RenderSettings.ambientProbe = m_Probe0 + Trilight(s.ambientSky, s.ambientEquator, s.ambientGround)
                                          + Trilight(m_Sky0, m_Equator0, m_Ground0) * -1f;
            RenderSettings.reflectionIntensity = s.reflection;
            RenderSettings.fogColor = s.fogColor;
            RenderSettings.fogDensity = s.fogDensity;
            Vector3 toSun = -(Quaternion.Euler(s.sunPitch, s.sunYaw, 0) * Vector3.forward);
            if (m_Terraces && m_Terraces.Sky)
            {
                m_Terraces.Sky.SetVector("_Sun", new Vector4(toSun.x, toSun.y, toSun.z, s.skyGlow));
                var mist = m_SkyMist0; mist.w = s.skyMist;
                m_Terraces.Sky.SetVector("_Mist", mist);
                if (m_Terraces.Stone) m_Terraces.Stone.SetVector("_Sun", new Vector4(toSun.x, toSun.y, toSun.z, s.stoneGlow));
            }
            if (!Mathf.Approximately(s.lampScale, 1) || first)
                foreach (var (light, intensity) in m_Lamps)
                    if (light) light.intensity = intensity * s.lampScale;
            m_Color.postExposure.Override(s.exposure);
            m_Color.contrast.Override(s.contrast);
            m_Color.saturation.Override(s.saturation);
            m_Color.colorFilter.Override(s.colorFilter);
            m_White.temperature.Override(s.temperature);
            m_White.tint.Override(s.tint);
            m_Smh.shadows.Override(s.shadows);
            m_Smh.midtones.Override(s.midtones);
            m_Smh.highlights.Override(s.highlights);
            m_Vignette.intensity.Override(s.vignette);
            m_Vignette.smoothness.Override(.45f);
            if (m_Atmosphere) m_Atmosphere.Set(s.atmoCool, s.atmoWarm, toSun,
                new Vector4(s.atmoStart, s.atmoDensity, s.atmoMax, s.atmoHeight), new Vector4(s.atmoFalloff, s.atmoSunPower, 0, 0),
                new Vector4(s.atmoShaft, Mathf.Max(1, s.atmoShaftDist), s.atmoShaftPower, Mathf.Max(0, s.atmoShaftSky)), s.sunColor * s.sunIntensity);
            Shader.SetGlobalFloat(s_MasonryWeather, s.masonryWeather);
            Shader.SetGlobalFloat(s_MasonryHaze, s.masonryHazeOff);
            Shader.SetGlobalFloat(s_MasonryDetail, m_DetailMap ? s.masonryDetail : 0);
            Shader.SetGlobalVector(s_Scuppers, SanctuaryCourtWall.Installed ? SanctuaryCourtWall.Scuppers : Vector4.zero);
            Shader.SetGlobalFloat(s_Rain, s.masonryRain);
            if (s.bloom >= 0) m_Bloom.intensity.Override(s.bloom);
            if (s.bloomThreshold >= 0) m_Bloom.threshold.Override(s.bloomThreshold);
            if (report != m_Report && GameClockSafe() >= m_NextReport)
            {
                m_Report = report;
                m_NextReport = GameClockSafe() + 1f;
                Debug.Log($"[SanctuaryLook] eye={eye:F1} zones {report ?? "none"} sun={s.sunPitch:F1}/{s.sunYaw:F1}");
            }
        }

        static float GameClockSafe() => (float)NullSpace.Core.GameClock.UnscaledTime;
    }
}
