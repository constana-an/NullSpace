using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 P2 §9.1 the solid part of deep water (<c>InteractionPoints/Pool_&lt;id&gt;/Pool_&lt;id&gt;_Solid</c>): a box from the
    /// pool's bottom to just under the surface, active only while the water is deep. It stops only the player and boxes:
    /// every sight, light and aim ray skips it (<see cref="Is"/>). As an <see cref="IMovingSurface"/> on its own collider
    /// it shows up as the motor's / a box's <c>GroundSurface</c>, which is how <see cref="WaterSystem"/> sees who stands
    /// on the water.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class PoolWater : MonoBehaviour, IMovingSurface
    {
        static readonly List<PoolWater> s_Active = new List<PoolWater>();
        static readonly RaycastHit[] s_Hits = new RaycastHit[32];

        [SerializeField] string poolId;

        BoxCollider m_Box;
        Vector3 m_Travel;

        public string PoolId => poolId;
        /// <summary>Ch6 phase 2 §2: frozen for the act: the top is the surface itself and people stand (and slide) on it.</summary>
        public bool IsFrozen { get; set; }
        public BoxCollider Box => m_Box != null ? m_Box : m_Box = GetComponent<BoxCollider>();
        public Vector3 Travel => m_Travel;
        public Vector3 Velocity => Vector3.zero; // nobody stays on it, and a jump off it gains nothing

        /// <summary>Some water is solid right now.</summary>
        public static bool Any => s_Active.Count > 0;

        /// <summary>Is <paramref name="collider"/> deep water? (always false in levels without it)</summary>
        public static bool Is(Collider collider) =>
            s_Active.Count > 0 && collider != null && collider.TryGetComponent(out PoolWater _);

        /// <summary><c>Physics.Raycast</c> (no triggers) that looks through water; identical to it where none is solid.</summary>
        public static bool Raycast(Vector3 origin, Vector3 direction, out RaycastHit hit, float distance)
        {
            if (s_Active.Count == 0)
                return Physics.Raycast(origin, direction, out hit, distance, ~0, QueryTriggerInteraction.Ignore);
            hit = default;
            float best = float.PositiveInfinity;
            int count = Physics.RaycastNonAlloc(origin, direction, s_Hits, distance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (s_Hits[i].distance < best && !Is(s_Hits[i].collider))
                {
                    best = s_Hits[i].distance;
                    hit = s_Hits[i];
                }
            return best < float.PositiveInfinity;
        }

        /// <summary>Generator (edit mode).</summary>
        public void Configure(string id) => poolId = id;

        void OnEnable()
        {
            if (!s_Active.Contains(this)) s_Active.Add(this);
            MovingSurfaces.Register(this);
        }

        void OnDisable()
        {
            s_Active.Remove(this);
            MovingSurfaces.Unregister(this);
        }

        /// <summary>The solid spans 0–<paramref name="height"/> above the pool bottom (≤ 0 = off); a rider is carried along
        /// unless it <paramref name="snap"/>s. Returns whether anything changed (the caller syncs the physics scene).</summary>
        public bool SetHeight(float height, bool snap)
        {
            bool on = height > 0f;
            bool wasOn = gameObject.activeSelf;
            if (!on && !wasOn) return false;
            if (on && wasOn && Mathf.Approximately(Box.size.y, height)) return false;
            if (on)
            {
                if (wasOn && !snap) m_Travel += Vector3.up * (height - Box.size.y);
                Box.size = new Vector3(Box.size.x, height, Box.size.z);
                Box.center = new Vector3(0f, height * 0.5f, 0f);
            }
            if (on != wasOn) gameObject.SetActive(on);
            return true;
        }

        /// <summary>World height of the solid top.</summary>
        public float Top => transform.position.y + Box.size.y;
    }
}
