using System.Collections.Generic;
using NullSpace.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace NullSpace.Playtests
{
    /// <summary>
    /// V12 step 06 (Documentation/Handoff/Visual12/README.md): two restrained ambient effects in the
    /// campaign copy of the sanctuary, added at runtime by <see cref="ParadoxStreetArrival"/>.
    ///
    /// (a) Night street: slow warm dust motes in the pool under each wall lantern (Street_Lamp_*,
    ///     Street_East_Lamp_*). One small system per lantern, at most 36 particles each.
    /// (b) Water court: a low mist sheet at the foot of the waterfall, at most 64 large soft sprites,
    ///     drawn just before the authored "Waterfall impact spray", whose random seed is fixed here.
    ///
    /// Rules: fixed seeds + prewarm (same picture every run), no lights, no shadows, no extra cameras,
    /// colours below the bloom threshold (no flashing). Both draw only for the player's eye camera
    /// (never in PlanarMirror / capture cameras) and only while the eye is near them.
    /// Switches: -nov12fx, -nov12dust, -nov12mist; Performance detail halves, reduced motion removes the
    /// dust and halves and slows the mist (<see cref="V12FxOptions"/>).
    /// </summary>
    public sealed class V12AmbientFx : MonoBehaviour
    {
        public const uint DustSeed = 0x06D0057u;
        public const uint MistSeed = 0x06A1575u;
        public const uint SpraySeed = 0x0651A7u;
        public const int DustPerLamp = 36;
        public const float DustRatePerLamp = 4.2f;   // x ~8.5 s life ~= 36 alive
        public const int MistMax = 64;
        public const float MistRate = 6.5f;          // x ~8.5 s life ~= 55 alive

        // Authored lantern lights (Level_ParadoxSanctuary, root at origin); used only if none is found by name.
        static readonly Vector3[] FallbackLamps =
        {
            new Vector3(-2.18f, 2.54f, 17.44f), new Vector3(-2.18f, 2.54f, 22.99f),
            new Vector3(7.89f, 2.79f, 19.54f), new Vector3(7.89f, 2.79f, 25.09f),
        };
        static readonly Vector3 FallbackSpray = new Vector3(-3.925f, -4.96f, -8.26f);
        // The street between door 113 and the arch steps (bounds of OperaStreetLight's nearStreet test, padded).
        static readonly Bounds StreetArea = new Bounds(new Vector3(3f, 2.5f, 21f), new Vector3(18f, 11f, 22f));
        const float MistViewDistance = 40f;

        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int SoftFadeId = Shader.PropertyToID("_SoftFade");
        static readonly int FarStartId = Shader.PropertyToID("_FarStart");
        static readonly int FarFadeId = Shader.PropertyToID("_FarFade");

        sealed class Group
        {
            public readonly List<ParticleSystem> Systems = new();
            public readonly List<ParticleSystemRenderer> Renderers = new();
            public float Rate; public int Max;
            public float Density = -1f, Motion = -1f;
            public bool InView;
        }

        Group m_Dust, m_Mist;
        Vector3 m_MistCenter;
        readonly List<Object> m_Owned = new();
        Camera m_Eye;
        bool m_Subscribed;

        public bool DustActive => m_Dust != null && m_Dust.Density > 0f;
        public bool MistActive => m_Mist != null && m_Mist.Density > 0f;
        public int DustSystems => m_Dust?.Systems.Count ?? 0;

        void Start()
        {
            var options = V12FxOptions.Parse(System.Environment.GetCommandLineArgs());
            Scene scene = gameObject.scene;
            ParticleSystem spray = null;
            var lamps = new List<Vector3>();
            foreach (var root in scene.GetRootGameObjects())
            {
                if (options.Mist && !spray)
                    foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true))
                        if (ps.name == "Waterfall impact spray") { spray = ps; break; }
                if (options.Dust)
                    foreach (var light in root.GetComponentsInChildren<Light>(true))
                        if (light.name.StartsWith("Street_Lamp_", System.StringComparison.Ordinal)
                            || light.name.StartsWith("Street_East_Lamp_", System.StringComparison.Ordinal))
                            lamps.Add(light.transform.position);
            }
            if (options.Dust && lamps.Count == 0) lamps.AddRange(FallbackLamps);

            Material sprayMaterial = spray && spray.TryGetComponent(out ParticleSystemRenderer sprayRenderer) ? sprayRenderer.sharedMaterial : null;
            Shader shader = sprayMaterial ? sprayMaterial.shader : Shader.Find("NullSpace/SHD_SnowInn_Particle");
            if (!shader || !shader.isSupported)
            {
                Debug.LogWarning("[V12Fx] particle shader unavailable; ambient effects off");
                enabled = false;
                return;
            }

            var holder = new GameObject("V12 ambient fx");
            SceneManager.MoveGameObjectToScene(holder, scene);
            m_Owned.Add(holder);

            if (options.Dust) BuildDust(holder.transform, shader, lamps);
            if (options.Mist)
            {
                if (spray) FixSpraySeed(spray);
                m_MistCenter = (spray ? spray.transform.position : FallbackSpray) + new Vector3(0f, 0.12f, 0f);
                BuildMist(holder.transform, shader, sprayMaterial);
            }
            ApplySettings(true);
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
            RenderPipelineManager.endCameraRendering += OnEndCamera;
            m_Subscribed = true;
            Debug.Log($"[V12Fx] dust={(options.Dust ? "on" : "off")} lamps={DustSystems} " +
                      $"mist={(options.Mist ? "on" : "off")} spraySeed={(spray && options.Mist ? "fixed" : "authored")} " +
                      $"detail={DisplaySettings.Detail} comfort={ComfortSettings.Rotation}");
        }

        // ---- construction ---------------------------------------------------------------------------------

        void BuildDust(Transform parent, Shader shader, List<Vector3> lamps)
        {
            var dot = SoftDot(32);
            m_Owned.Add(dot);
            var material = new Material(shader) { name = "V12_LampDust", hideFlags = HideFlags.DontSave };
            m_Owned.Add(material);
            material.SetTexture(BaseMapId, dot);
            material.SetColor(BaseColorId, new Color(1f, .84f, .62f, .42f)); // rgb <= 1: under the 1.32 bloom threshold
            material.SetFloat(SoftFadeId, .05f);
            material.SetFloat(FarStartId, 4.5f);  // tiny points fade out before they go sub-pixel and twinkle
            material.SetFloat(FarFadeId, 4f);

            m_Dust = new Group { Rate = DustRatePerLamp, Max = DustPerLamp };
            float streetX = 0f;
            foreach (var p in lamps) streetX += p.x;
            streetX /= Mathf.Max(1, lamps.Count);
            for (int i = 0; i < lamps.Count; i++)
            {
                Vector3 lamp = lamps[i];
                // Into the street from the wall lantern, below its head: the brightest part of its light.
                float side = Mathf.Sign(streetX - lamp.x);
                Vector3 center = lamp + new Vector3(side * .55f, -.95f, 0f);
                var ps = NewSystem(parent, $"V12 lamp dust {i}", center, DustSeed + (uint)i * 7919u);
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 10f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(.018f, .034f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, .9f, .74f), new Color(1f, .78f, .56f));
                main.maxParticles = DustPerLamp;
                var shape = ps.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(1.0f, 1.5f, 1.3f);
                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.World;
                vel.x = new ParticleSystem.MinMaxCurve(-.05f, .05f);
                vel.y = new ParticleSystem.MinMaxCurve(-.035f, .015f); // settle slightly
                vel.z = new ParticleSystem.MinMaxCurve(-.05f, .05f);
                FadeInOut(ps, .25f, .7f, 1f);
                var r = ps.GetComponent<ParticleSystemRenderer>();
                SetupRenderer(r, material);
                r.sortMode = ParticleSystemSortMode.None; // small soft dots of one colour: order is invisible
                r.minParticleSize = .0016f;              // ~2 px at 1080p: never sub-pixel
                r.maxParticleSize = .02f;
                m_Dust.Systems.Add(ps);
                m_Dust.Renderers.Add(r);
            }
        }

        void BuildMist(Transform parent, Shader shader, Material sprayMaterial)
        {
            Material material;
            if (sprayMaterial) material = new Material(sprayMaterial); // same soft sprite and shader as the spray
            else
            {
                material = new Material(shader);
                var dot = SoftDot(64);
                m_Owned.Add(dot);
                material.SetTexture(BaseMapId, dot);
            }
            material.name = "V12_FallMist";
            material.hideFlags = HideFlags.DontSave;
            m_Owned.Add(material);
            // r7 check: at .11 alpha and a 24 m far fade the mist did not show from the bridge or the pool edge
            // (both ~20-30 m from the fall foot); start the fade past the court and lift the alpha a little.
            material.SetColor(BaseColorId, new Color(.60f, .78f, .84f, .15f));
            material.SetFloat(SoftFadeId, .7f);   // no hard line where a sprite meets the pool or the wall
            material.SetFloat(FarStartId, 38f);
            material.SetFloat(FarFadeId, 14f);
            // After the water (Transparent-12), before the spray (3000): the spray stays on top.
            material.renderQueue = 2999;

            m_Mist = new Group { Rate = MistRate, Max = MistMax };
            var ps = NewSystem(parent, "V12 waterfall mist", m_MistCenter, MistSeed);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 10f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(1.0f, 1.7f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 2f * Mathf.PI);
            main.maxParticles = MistMax;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(4.4f, .25f, 1.5f); // the spray box is 3.13 x 0.12 x 0.66
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-.10f, .10f);
            vel.y = new ParticleSystem.MinMaxCurve(.02f, .07f);
            vel.z = new ParticleSystem.MinMaxCurve(-.14f, .14f);
            var spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-.10f, .10f);
            var grow = ps.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .75f, 1f, 1.25f));
            FadeInOut(ps, .3f, .7f, .85f);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            SetupRenderer(r, material);
            r.sortMode = ParticleSystemSortMode.Distance;
            r.maxParticleSize = .2f;  // caps overdraw when the eye is right at the pool edge
            m_Mist.Systems.Add(ps);
            m_Mist.Renderers.Add(r);
        }

        static ParticleSystem NewSystem(Transform parent, string name, Vector3 position, uint seed)
        {
            var go = new GameObject(name);
            go.SetActive(false); // configure before it plays
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 10f;
            main.loop = true;
            main.prewarm = true;          // starts in its steady state, from the fixed seed
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.gravityModifier = 0f;
            main.useUnscaledTime = false; // freezes with the pause menu
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate; // same state whenever it comes into view
            ps.useAutoRandomSeed = false;
            ps.randomSeed = seed;
            return ps;
        }

        static void FadeInOut(ParticleSystem ps, float inEnd, float outStart, float peak)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(peak, inEnd), new GradientAlphaKey(peak, outStart), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
        }

        static void SetupRenderer(ParticleSystemRenderer r, Material material)
        {
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            r.allowOcclusionWhenDynamic = true;
        }

        // Deterministic soft round sprite (no asset): white, gaussian alpha, mipmapped so far dots average out.
        static Texture2D SoftDot(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "V12_SoftDot", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave,
            };
            var px = new Color32[size * size];
            float c = (size - 1) * .5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - c) / c, dy = (y - c) / c;
                float r2 = dx * dx + dy * dy;
                float a = r2 >= 1f ? 0f : Mathf.Exp(-4f * r2) * (1f - r2);
                px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        static void FixSpraySeed(ParticleSystem spray)
        {
            // Authored with autoRandomSeed: every run (and every capture) had a different spray.
            spray.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            spray.useAutoRandomSeed = false;
            spray.randomSeed = SpraySeed;
            spray.Play(true); // prewarm is on in the scene
        }

        // ---- runtime ------------------------------------------------------------------------------------

        void Update()
        {
            ApplySettings(false);
            if (!m_Eye || !m_Eye.isActiveAndEnabled)
            {
                var player = FindAnyObjectByType<NullSpace.Player.PlayerCamera>();
                m_Eye = player ? player.ViewCamera : null;
            }
            if (!m_Eye) return;
            Vector3 eye = m_Eye.transform.position;
            if (m_Dust != null) m_Dust.InView = StreetArea.Contains(eye);
            if (m_Mist != null) m_Mist.InView = (eye - m_MistCenter).sqrMagnitude < MistViewDistance * MistViewDistance;
        }

        void ApplySettings(bool force)
        {
            var detail = DisplaySettings.Detail;
            var comfort = ComfortSettings.Rotation;
            Apply(m_Dust, V12FxOptions.DustDensity(detail, comfort), V12FxOptions.MotionScale(comfort), force);
            Apply(m_Mist, V12FxOptions.MistDensity(detail, comfort), V12FxOptions.MotionScale(comfort), force);
        }

        static void Apply(Group group, float density, float motion, bool force)
        {
            if (group == null || (!force && density == group.Density && motion == group.Motion)) return;
            bool wasOn = group.Density > 0f;
            group.Density = density;
            group.Motion = motion;
            foreach (var ps in group.Systems)
            {
                if (!ps) continue;
                var emission = ps.emission;
                emission.rateOverTimeMultiplier = group.Rate * density;
                var main = ps.main;
                main.maxParticles = Mathf.Max(1, Mathf.RoundToInt(group.Max * Mathf.Min(1f, density)));
                var vel = ps.velocityOverLifetime;
                vel.speedModifierMultiplier = motion;
                var spin = ps.rotationOverLifetime;
                if (spin.enabled) spin.zMultiplier = motion;
                bool on = density > 0f;
                // Off -> on replays from the fixed seed with prewarm: the same picture as a fresh start.
                if (on != wasOn || force) ps.gameObject.SetActive(on);
            }
            if (!force) Debug.Log($"[V12Fx] density={density:F2} motion={motion:F2}");
        }

        static bool IsEye(Camera camera) =>
            camera.cameraType == CameraType.SceneView
            || (camera.cameraType == CameraType.Game && camera.targetTexture == null && camera.CompareTag("MainCamera"));

        // Mirror and capture cameras (PlanarMirror renders in LateUpdate, outside the eye's callbacks) never
        // see the effects: no doubled sprites in the wet street or the pool, no bright soft-fade edges from a
        // camera without a depth texture, no particles in a through-view of another room.
        void OnBeginCamera(ScriptableRenderContext _, Camera camera)
        {
            bool eye = camera && IsEye(camera);
            Show(m_Dust, eye);
            Show(m_Mist, eye);
        }

        void OnEndCamera(ScriptableRenderContext _, Camera camera)
        {
            if (camera && IsEye(camera)) return;
            Show(m_Dust, true); // restore for an eye camera whose culling may follow
            Show(m_Mist, true);
        }

        static void Show(Group group, bool eye)
        {
            if (group == null) return;
            bool off = !(eye && group.InView);
            foreach (var r in group.Renderers)
                if (r && r.forceRenderingOff != off) r.forceRenderingOff = off;
        }

        void OnDestroy()
        {
            if (m_Subscribed)
            {
                RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
                RenderPipelineManager.endCameraRendering -= OnEndCamera;
                m_Subscribed = false;
            }
            foreach (var o in m_Owned)
                if (o) Destroy(o);
            m_Owned.Clear();
        }
    }
}
