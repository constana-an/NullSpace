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
        [Tooltip("C5M: a room that scales / turns at run time: the box follows its shell (null = the fixed bounds)")]
        [SerializeField] NullSpace.Rooms.RoomShell follow;
        Volume m_Volume;
        Camera m_Camera;
        Vector3 m_LastEye;
        bool m_HasEye;

        /// <summary>A9: a camera jump longer than this in one frame (a seamless door crossing, a teleport) snaps the
        /// grade: the through-view film already showed the other room at its own exposure, so a fade after the swap
        /// would flash it too bright / too dark.</summary>
        public const float SnapDistance = 1f;

        /// <summary>The room this grade belongs to (world bounds; a followed shell's current box).</summary>
        public Bounds Room
        {
            get
            {
                if (follow == null) return room;
                Vector3 size = follow.transform.rotation * follow.Size;
                return new Bounds(follow.PivotWorld, new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)) + Vector3.one * Margin);
            }
        }

        /// <summary>The margin a followed shell's box gets (as the fixed bounds the style builds: room size + 0.4 m).</summary>
        public const float Margin = 0.4f;

        /// <summary>C5M: follow a shell that scales / rotates (its current box instead of the fixed bounds).</summary>
        public void Follow(NullSpace.Rooms.RoomShell shell) => follow = shell;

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
            return m_Camera != null && Room.Contains(m_Camera.transform.position);
        }

        void Update()
        {
            float target = Inside() ? 1f : 0f;
            float step = fadeSeconds > 0f ? Time.unscaledDeltaTime / fadeSeconds : 1f;
            if (m_Camera != null)
            {
                Vector3 eye = m_Camera.transform.position;
                if (m_HasEye && (eye - m_LastEye).sqrMagnitude > SnapDistance * SnapDistance) step = 1f;
                m_LastEye = eye;
                m_HasEye = true;
            }
            m_Volume.weight = Mathf.MoveTowards(m_Volume.weight, target, step);
        }
    }
}
