using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// c5-look3 (user 2026-11-29): the few brightest stars of the real sky the player has just looked up at, set into the
    /// coffers on the same lines of sight (Editor/BoulleeHallLook picks them). In the night moment they light first
    /// (star clock 0); the ceiling's other stars wait for <see cref="BoulleeDomeTimeline.AnchorLead"/>. Night look only.
    /// </summary>
    public sealed class BoulleeStarAnchors : MonoBehaviour
    {
        [SerializeField] BoulleeDomeReveal reveal;
        [SerializeField] Renderer stars;
        [SerializeField] int count;

        public int Count => count;
        public Renderer Stars => stars;

        public void Configure(BoulleeDomeReveal domeReveal, Renderer starRenderer, int starCount)
        {
            reveal = domeReveal;
            stars = starRenderer;
            count = starCount;
        }

        void LateUpdate()
        {
            if (reveal != null && stars != null) stars.enabled = reveal.NightLook;
        }
    }
}
