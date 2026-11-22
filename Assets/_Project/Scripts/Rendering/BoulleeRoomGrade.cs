using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 5 Boullée (A5): a room's own colour grade. The dome hall wants a hard, high-contrast master shot (dark
    /// lower walls and tiers, a clipped sun pool); the same grade burns out the pale shadow hall. So the style adds this
    /// global <see cref="Volume"/> on top of the level grade and fades its weight in while the camera is inside
    /// <see cref="room"/> (and out when it leaves). Presentation only: no collider, nothing gameplay reads.
    /// </summary>
    [RequireComponent(typeof(Volume))]
    [DefaultExecutionOrder(80)]
    public sealed class BoulleeRoomGrade : MonoBehaviour
    {
        [SerializeField] Bounds room;
        [SerializeField] float fadeSeconds = 0.5f;
        Volume m_Volume;
        Camera m_Camera;

        public void Configure(Bounds bounds, float fade)
        {
            room = bounds;
            fadeSeconds = fade;
        }

        void Awake()
        {
            m_Volume = GetComponent<Volume>();
            m_Volume.weight = Inside() ? 1f : 0f;
        }

        bool Inside()
        {
            if (m_Camera == null) m_Camera = Camera.main;
            return m_Camera != null && room.Contains(m_Camera.transform.position);
        }

        void Update()
        {
            float target = Inside() ? 1f : 0f;
            float step = fadeSeconds > 0f ? Time.unscaledDeltaTime / fadeSeconds : 1f;
            m_Volume.weight = Mathf.MoveTowards(m_Volume.weight, target, step);
        }
    }
}
