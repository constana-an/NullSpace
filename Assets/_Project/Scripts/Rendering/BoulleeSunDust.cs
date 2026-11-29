using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 5 look pass 2 (c5-look2, 2026-11-29; user batch 2 item 5): the faint dust in one W2 skylight's sunbeam
    /// (SHD_Boullee_SunDust on a mote mesh the style built along the beam). Shown by day only (the night look has no
    /// sunbeam): follows <see cref="LevelTime.LevelChanged"/>. Renderer only. Presentation only.
    /// </summary>
    public sealed class BoulleeSunDust : MonoBehaviour
    {
        [SerializeField] Renderer target;

        public void Configure(Renderer dust) => target = dust;

        void OnEnable()
        {
            LevelTime.LevelChanged += OnLevelChanged;
            Apply();
        }

        void OnDisable() => LevelTime.LevelChanged -= OnLevelChanged;

        void OnLevelChanged(TimeOfDay _) => Apply();

        void Apply()
        {
            if (target != null) target.enabled = LevelTime.LevelCurrent != TimeOfDay.Night;
        }
    }
}
