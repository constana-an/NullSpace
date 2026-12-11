using NullSpace.Puzzles;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Review v2 §2-3 (Snow Inn, third act D1), presentation only: the brass water plate on a pool inlet's stop lever
    /// glows when <see cref="WaterSystem.Hint"/> fires for its inlet (water sent into the pool the open inlet feeds, the
    /// other pool's float sank): a strong pulse while the subtitle is up, then a gentle glow, until the inlet is closed.
    /// Also cleared by a puzzle / zone reset, an undo and an act change (the water state is restored there).
    /// Installed by <c>SnowInnLevelStyle</c> on every <c>InletPlaque_*_Valve</c>; the halo renderer and the light start
    /// disabled. No colliders, no gameplay state.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class InletPlaqueGlow : MonoBehaviour
    {
        /// <summary>Seconds of the strong pulse after the hint (about the subtitle's time on screen).</summary>
        public const float PulseSeconds = 6.6f;

        [SerializeField] string m_InletId;
        [SerializeField] string m_PoolId;
        [SerializeField] Renderer m_Halo;
        [SerializeField] Light m_Light;
        [SerializeField] Color m_Colour = new Color(1f, 0.74f, 0.38f);
        [SerializeField] float m_LightIntensity = 1.6f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock m_Block;
        PuzzleDirector m_Puzzle;
        float m_ArmedAt = -1f;

        public string InletId => m_InletId;
        /// <summary>The plate is glowing (armed by the hint, inlet still open).</summary>
        public bool Glowing => m_ArmedAt >= 0f;
        /// <summary>The glow's current strength, 0 (off) .. about 1 (tests, screenshots).</summary>
        public float Level { get; private set; }

        public void Configure(string inletId, string poolId, Renderer halo, Light light)
        {
            m_InletId = inletId;
            m_PoolId = poolId;
            m_Halo = halo;
            m_Light = light;
        }

        void OnEnable()
        {
            WaterSystem.Hint += OnHint;
            ActDirector.Changed += OnActChanged;
            Apply(0f);
        }

        void OnDisable()
        {
            WaterSystem.Hint -= OnHint;
            ActDirector.Changed -= OnActChanged;
            Unhook();
            m_ArmedAt = -1f;
            Apply(0f);
        }

        void Start()
        {
            m_Puzzle = FindAnyObjectByType<PuzzleDirector>();
            if (m_Puzzle == null) return;
            m_Puzzle.PuzzleReset += Clear;
            m_Puzzle.ZoneReset += OnZoneReset;
            m_Puzzle.Undone += Clear;
        }

        void Unhook()
        {
            if (m_Puzzle == null) return;
            m_Puzzle.PuzzleReset -= Clear;
            m_Puzzle.ZoneReset -= OnZoneReset;
            m_Puzzle.Undone -= Clear;
            m_Puzzle = null;
        }

        void OnHint(string key)
        {
            WaterSystem water = WaterSystem.Find();
            if (water == null || water.Rules == null) return;
            if (!water.Rules.IsOpen(m_InletId) || !water.Rules.IsFed(m_PoolId)) return;
            m_ArmedAt = Time.time;
        }

        void OnActChanged(string from, string to, bool instant) => Clear();
        void OnZoneReset(string zone) => Clear();
        void Clear() => m_ArmedAt = -1f;

        void Update()
        {
            if (m_ArmedAt >= 0f)
            {
                WaterSystem water = WaterSystem.Find();
                if (water == null || water.Rules == null || !water.Rules.IsOpen(m_InletId)) m_ArmedAt = -1f;
            }
            if (m_ArmedAt < 0f) { Apply(0f); return; }
            float since = Time.time - m_ArmedAt;
            float level = since < PulseSeconds
                ? 0.6f + 0.4f * Mathf.Sin(since * Mathf.PI * 2f / 0.9f)              // pulse with the subtitle
                : 0.42f + 0.08f * Mathf.Sin((since - PulseSeconds) * Mathf.PI * 2f / 3f); // then a gentle glow
            Apply(level);
        }

        void Apply(float level)
        {
            Level = level;
            bool on = level > 0f;
            if (m_Halo != null)
            {
                m_Halo.enabled = on;
                if (on)
                {
                    m_Block ??= new MaterialPropertyBlock();
                    m_Halo.GetPropertyBlock(m_Block);
                    m_Block.SetColor(BaseColorId, m_Colour * (0.6f + 1.8f * level));
                    m_Halo.SetPropertyBlock(m_Block);
                }
            }
            if (m_Light != null)
            {
                m_Light.enabled = on;
                m_Light.intensity = m_LightIntensity * level;
            }
        }
    }
}
