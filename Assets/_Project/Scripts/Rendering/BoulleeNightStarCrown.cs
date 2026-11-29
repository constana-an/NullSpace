using System;
using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Puzzles;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 5 I8: five fixed architectural star studs around H1's lower dome cornice, mapping 1:1 to the level's
    /// five night stars (<see cref="NightDirector.Stars"/>). Unlit at night = cool slate socket; lit at night = warm
    /// glowing starlight; by day = quiet bronze stud. Presentation only (zero colliders).
    /// </summary>
    public sealed class BoulleeNightStarCrown : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly Color DayBronze = new Color(0.28f, 0.22f, 0.14f, 1f);
        static readonly Color NightUnlit = new Color(0.16f, 0.20f, 0.30f, 1f);
        static readonly Color NightLit = new Color(2.2f, 1.95f, 1.35f, 1f);

        [SerializeField] string[] starIds = Array.Empty<string>();
        [SerializeField] Renderer[] beacons = Array.Empty<Renderer>();

        MaterialPropertyBlock m_Block;
        int m_LitMask = -1;
        bool? m_LastNight;

        public int BeaconCount => beacons != null ? beacons.Length : 0;

        public bool IsLit(string starId)
        {
            NightDirector night = NightDirector.Active;
            return night != null && night.Stars.Contains(starId);
        }

        public void Configure(string[] ids, Renderer[] renderers)
        {
            starIds = ids ?? Array.Empty<string>();
            beacons = renderers ?? Array.Empty<Renderer>();
        }

        void OnEnable()
        {
            NightDirector.StarLit += OnStarChanged;
            LevelTime.LevelChanged += OnTimeChanged;
            m_LitMask = -1;
            Refresh();
        }

        void OnDisable()
        {
            NightDirector.StarLit -= OnStarChanged;
            LevelTime.LevelChanged -= OnTimeChanged;
        }

        void Update() => Refresh();

        void OnStarChanged(string _, int __, int ___) => Refresh(force: true);
        void OnTimeChanged(TimeOfDay _) => Refresh(force: true);

        void Refresh(bool force = false)
        {
            if (beacons == null || starIds == null) return;
            bool night = LevelTime.LevelCurrent == TimeOfDay.Night;
            NightDirector director = NightDirector.Active;
            int mask = 0;
            for (int i = 0; i < starIds.Length && i < 30; i++)
                if (director != null && director.Stars.Contains(starIds[i]))
                    mask |= 1 << i;
            if (!force && m_LastNight == night && m_LitMask == mask) return;
            m_LastNight = night;
            m_LitMask = mask;
            m_Block ??= new MaterialPropertyBlock();

            int count = Mathf.Min(starIds.Length, beacons.Length);
            for (int i = 0; i < count; i++)
            {
                Renderer r = beacons[i];
                if (r == null) continue;
                bool lit = night && ((mask & (1 << i)) != 0);
                m_Block.SetColor(BaseColorId, night ? (lit ? NightLit : NightUnlit) : DayBronze);
                r.SetPropertyBlock(m_Block);
            }
        }
    }
}
