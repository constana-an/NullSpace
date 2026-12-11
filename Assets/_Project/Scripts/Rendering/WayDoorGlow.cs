using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// A presentation glow over a sealed door's film from <c>Data/Styles/WayLights.json</c> (<c>glows</c>): a box just
    /// around the film drawn as a warm-lit room behind the door (SHD_DoorGlow) and a soft warm spill on the ground in front of it. The
    /// generator adds both disabled, so neither is an Art bake input (no baked room goes stale); this switches them on at
    /// runtime. No collider: the film keeps its own collision and state (RoomGraph).
    /// Decision 2026-12-11 (ch1 finale review v2): 06's shed doors read as the lit hall of 1-02 behind them.
    /// </summary>
    public sealed class WayDoorGlow : MonoBehaviour
    {
        public const string Prefix = "WayGlow_";

        [SerializeField] Renderer glow;
        [SerializeField] Light spill;
        [SerializeField] Renderer pool;

        public Renderer Glow => glow;
        public Light Spill => spill;
        /// <summary>The light wash on the ground in front (sunlit paving shows no spot light).</summary>
        public Renderer Pool => pool;

        /// <summary>Called by the level generator (edit mode).</summary>
        public void Configure(Renderer renderer, Light light, Renderer groundPool = null)
        {
            glow = renderer;
            spill = light;
            pool = groundPool;
            if (glow != null) glow.enabled = false;
            if (spill != null) spill.enabled = false;
            if (pool != null) pool.enabled = false;
        }

        void Start()
        {
            if (glow != null) glow.enabled = true;
            if (spill != null) spill.enabled = true;
            if (pool != null) pool.enabled = true;
        }
    }
}
