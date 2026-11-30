using NullSpace.Core;
using NullSpace.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 5 look pass 2 (c5-look2, 2026-11-29; Ch5_Study_v1 §3 option A, user decision): the far stand-in seen over
    /// S1's facade, three masses on the axis (long plinth, thick wall = the apse, sphere), nearer and larger than the real
    /// N5 so it can be recognised. Renderers only (no colliders, no shadows); they are drawn only for the player camera
    /// while the player's body is inside S1's bounds, so no other room, window, through-view capture or bake ever sees
    /// them. Day / night: per-renderer colours and light direction (SHD_Boullee_FarMass) follow
    /// <see cref="LevelTime.LevelChanged"/>. Presentation only.
    /// </summary>
    public sealed class BoulleeFarSilhouette : MonoBehaviour
    {
        [System.Serializable]
        public struct Part
        {
            public Renderer renderer;
            public Color day, night;
            public float shadeDay, shadeNight;
            /// <summary>Night moon rim on the top edge (0 = none) and whether the side ends get it too (user 2026-11-29).</summary>
            public float rimNight;
            public bool rimSides;
        }

        static readonly int ColourId = Shader.PropertyToID("_Colour"), LightId = Shader.PropertyToID("_LightDir"),
            ShadeId = Shader.PropertyToID("_Shade"), LitId = Shader.PropertyToID("_Lit"), EdgeColourId = Shader.PropertyToID("_EdgeColour"),
            RimColourId = Shader.PropertyToID("_RimColour"), RimSidesId = Shader.PropertyToID("_RimSides");
        /// <summary>The faint night moon rim (linear, scaled per part by <see cref="Part.rimNight"/>).</summary>
        public static readonly Color MoonRim = new Color(0.10f, 0.12f, 0.17f);

        [SerializeField] Part[] parts = new Part[0];
        [SerializeField] Bounds room;
        // lateral lights (west sun by day, the east moon by night) so the visible cap shows a left-right terminator
        [SerializeField] Vector3 dayLight = new Vector3(-0.85f, 0.35f, 0.15f), nightLight = new Vector3(0.85f, 0.3f, 0.15f);
        [SerializeField] Color daySky = new Color(0.62f, 0.72f, 0.72f), nightSky = new Color(0.004f, 0.005f, 0.012f);
        [SerializeField] float nightLit = 1f;

        Camera m_Player;
        PlayerMotor m_Body;
        MaterialPropertyBlock m_Block;

        public int PartCount => parts.Length;
        /// <summary>True when the last player camera render drew the masses (tests).</summary>
        public bool ShownLastFrame { get; private set; }

        public void Configure(Part[] masses, Bounds s1)
        {
            parts = masses;
            room = s1;
        }

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBegin;
            RenderPipelineManager.endCameraRendering += OnEnd;
            LevelTime.LevelChanged += OnLevelChanged;
            Apply();
            SetShown(false);
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBegin;
            RenderPipelineManager.endCameraRendering -= OnEnd;
            LevelTime.LevelChanged -= OnLevelChanged;
        }

        void OnLevelChanged(TimeOfDay _) => Apply();

        void Apply()
        {
            bool night = LevelTime.LevelCurrent == TimeOfDay.Night;
            m_Block ??= new MaterialPropertyBlock();
            foreach (Part p in parts)
            {
                if (p.renderer == null) continue;
                m_Block.SetColor(ColourId, night ? p.night : p.day);
                m_Block.SetVector(LightId, night ? nightLight : dayLight);
                m_Block.SetFloat(ShadeId, night ? p.shadeNight : p.shadeDay);
                m_Block.SetFloat(LitId, night ? nightLit : 1f);
                m_Block.SetColor(EdgeColourId, night ? nightSky : daySky);
                m_Block.SetColor(RimColourId, night ? MoonRim * p.rimNight : Color.black);
                m_Block.SetFloat(RimSidesId, p.rimSides ? 1f : 0f);
                p.renderer.SetPropertyBlock(m_Block);
            }
        }

        bool PlayerInRoom()
        {
            if (m_Body == null) m_Body = FindAnyObjectByType<PlayerMotor>();
            return m_Body != null && room.Contains(m_Body.transform.position);
        }

        void OnBegin(ScriptableRenderContext _, Camera cam)
        {
            if (m_Player == null)
            {
                PlayerCamera pc = FindAnyObjectByType<PlayerCamera>();
                if (pc != null) m_Player = pc.GetComponent<Camera>();
            }
            bool show = cam != null && cam == m_Player && PlayerInRoom();
            SetShown(show);
            if (cam == m_Player) ShownLastFrame = show;
        }

        void OnEnd(ScriptableRenderContext _, Camera cam) => SetShown(false);

        void SetShown(bool on)
        {
            foreach (Part p in parts) if (p.renderer != null) p.renderer.enabled = on;
        }
    }
}
