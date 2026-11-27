using NullSpace.Core;
using NullSpace.Puzzles;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// C5M (Ch5_Night_Amendment §1.7): the gameplay light beams (<see cref="LightBeamSystem"/>'s prisms and landing
    /// spots) follow the level's time: the day keeps the beam material's warm tint, the night draws the moon's cool
    /// white. A per-renderer property block, so the shared beam material is never written. Re-applied after every
    /// recompute (the pool can grow) and on <see cref="LevelTime.LevelChanged"/>. Presentation only.
    /// </summary>
    [RequireComponent(typeof(LightBeamSystem))]
    public sealed class BoulleeBeamTime : MonoBehaviour
    {
        [SerializeField] Color nightColour = new Color(0.66f, 0.76f, 1f, 0.2f);

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        LightBeamSystem m_System;
        MaterialPropertyBlock m_Block;

        public Color NightColour => nightColour;

        public void Configure(Color night) => nightColour = night;

        void OnEnable()
        {
            m_System = GetComponent<LightBeamSystem>();
            m_Block ??= new MaterialPropertyBlock();
            m_System.Recomputed += Apply;
            LevelTime.LevelChanged += OnLevelChanged;
            Apply();
        }

        void OnDisable()
        {
            if (m_System != null) m_System.Recomputed -= Apply;
            LevelTime.LevelChanged -= OnLevelChanged;
        }

        void OnLevelChanged(TimeOfDay _) => Apply();

        void Apply()
        {
            bool night = LevelTime.LevelCurrent == TimeOfDay.Night;
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                if (!night) { r.SetPropertyBlock(null); continue; }
                r.GetPropertyBlock(m_Block);
                m_Block.SetColor(BaseColorId, nightColour);
                r.SetPropertyBlock(m_Block);
            }
        }
    }
}
