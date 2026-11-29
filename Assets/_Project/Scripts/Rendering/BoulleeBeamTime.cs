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
    /// C5M P2 (Playtest_Ch5_ExpertReview_v1 §2: "the translucent pink prism reads as a UI marker, not sunlight"): when the
    /// style hands it the Boullée beam materials (SHD_Boullee_GameplayBeam: a thin shaft with a soft core, and a landing
    /// spot with a hot centre), every prism / spot renderer draws with them instead of the greybox peach box, in a warm
    /// white by day and the moon's white at night. The beam path, its mesh and its 0.3 m size are unchanged.
    /// </summary>
    [RequireComponent(typeof(LightBeamSystem))]
    public sealed class BoulleeBeamTime : MonoBehaviour
    {
        [SerializeField] Color nightColour = new Color(0.66f, 0.76f, 1f, 0.2f);
        [SerializeField] Color dayColour = new Color(1f, 0.94f, 0.84f, 0f);   // a = 0: keep the material's own (greybox)
        [SerializeField] Material shaftMaterial;   // C5M P2: SHD_Boullee_GameplayBeam (prism)
        [SerializeField] Material spotMaterial;    // C5M P2: SHD_Boullee_GameplayBeam (_Spot 1)

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        LightBeamSystem m_System;
        MaterialPropertyBlock m_Block;

        public Color NightColour => nightColour;
        public Color DayColour => dayColour;
        public Material ShaftMaterial => shaftMaterial;

        public void Configure(Color night) => nightColour = night;

        /// <summary>C5M P2: the Boullée beam look (day colour, thin shaft and spot materials).</summary>
        public void ConfigureLook(Color day, Material shaft, Material spot)
        {
            dayColour = day;
            shaftMaterial = shaft;
            spotMaterial = spot;
        }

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
                if (shaftMaterial != null && spotMaterial != null && r.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null)
                    r.sharedMaterial = mf.sharedMesh.vertexCount == 4 ? spotMaterial : shaftMaterial;   // a spot is one quad
                if (!night && dayColour.a <= 0f) { r.SetPropertyBlock(null); continue; }
                r.GetPropertyBlock(m_Block);
                m_Block.SetColor(BaseColorId, night ? nightColour : dayColour);
                r.SetPropertyBlock(m_Block);
            }
        }
    }
}
