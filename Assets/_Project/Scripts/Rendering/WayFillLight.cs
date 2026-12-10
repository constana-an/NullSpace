using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// A presentation fill light from <c>Data/Styles/WayLights.json</c> (<c>fills</c>). The generator adds the light
    /// disabled, so it is never an Art bake input (no baked room goes stale); this switches it on at runtime.
    /// Ch1 playtest v2 §4 #2 (2026-12-10): lights the face of 1-06's box that H's south window shows.
    /// </summary>
    public sealed class WayFillLight : MonoBehaviour
    {
        public const string Prefix = "WayFill_";

        [SerializeField] Light fill;

        public Light Fill => fill;

        /// <summary>Called by the level generator (edit mode).</summary>
        public void Configure(Light light)
        {
            fill = light;
            if (fill != null) fill.enabled = false;
        }

        void Start()
        {
            if (fill != null) fill.enabled = true;
        }
    }
}
