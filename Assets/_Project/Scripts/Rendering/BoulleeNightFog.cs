using NullSpace.Puzzles;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 5 Boullée (expert review B2): the look of a shadow / light-rule surface while it is fog (its mirror catches no
    /// light at night, Ch5_Night_Amendment §2.3). <see cref="ShadowSurface"/> swaps its renderer to the shared greybox fog
    /// (<see cref="ShadowSurface.FogMaterial"/>, a flat pale sheet that read as a lit floor); after it, each frame, this puts
    /// the style's depth fog (SHD_Boullee_NightFog) in its place, and keeps a compiled pit's flat greybox fog sheets off (the
    /// surface re-enables them whenever it is present). The renderer's property block (the cell mask) is left as the
    /// surface wrote it. Presentation only: no collider, nothing gameplay reads; the swap back to the grid material is
    /// still the surface's own.
    /// </summary>
    [DefaultExecutionOrder(100)]   // after ShadowSurface (20), whose LateUpdate may swap the material this frame
    public sealed class BoulleeNightFog : MonoBehaviour
    {
        [SerializeField] Renderer surface;
        [SerializeField] Material fogLook;
        [SerializeField] Renderer[] hiddenSheets = new Renderer[0];

        public Material FogLook => fogLook;

        public void Configure(Renderer surfaceRenderer, Material look, Renderer[] sheetsToKeepOff)
        {
            surface = surfaceRenderer;
            fogLook = look;
            hiddenSheets = sheetsToKeepOff ?? new Renderer[0];
        }

        void LateUpdate()
        {
            if (surface != null && fogLook != null && surface.sharedMaterial == ShadowSurface.FogMaterial())
                surface.sharedMaterial = fogLook;
            foreach (Renderer r in hiddenSheets)
                if (r != null && r.enabled) r.enabled = false;
        }
    }
}
