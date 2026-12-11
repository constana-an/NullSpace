using System;
using UnityEngine;

namespace NullSpace.Player
{
    /// <summary>
    /// Safety net (GDD 7.11): remembers the spawn pose and returns the player there (with default gravity) after
    /// falling out of the level — farther than <see cref="PlayerTuning.respawnDistance"/> from the spawn.
    /// Ch4 zoned levels (<see cref="SetLevelArea"/>, set by <c>CheckpointDirector</c>): "out of the level" means farther
    /// than the area margin outside the level's outer box, and <see cref="FellOutHandler"/> decides where to go.
    /// </summary>
    [RequireComponent(typeof(PlayerMotor), typeof(PlayerGravity))]
    public class PlayerRespawn : MonoBehaviour
    {
        PlayerMotor m_Motor;
        PlayerGravity m_Gravity;
        Vector3 m_SpawnFeet;
        Quaternion m_SpawnRotation;
        [SerializeField, HideInInspector] Bounds m_Area;
        [SerializeField, HideInInspector] float m_AreaMargin;
        [SerializeField, HideInInspector] bool m_HasArea;

        /// <summary>
        /// Called instead of <see cref="Respawn"/> when the player fell out. Return true when handled (or deliberately
        /// deferred to a later frame); false falls back to the level spawn.
        /// </summary>
        public Func<bool> FellOutHandler { get; set; }

        void Awake()
        {
            m_Motor = GetComponent<PlayerMotor>();
            m_Gravity = GetComponent<PlayerGravity>();
        }

        void Start() => SetSpawn(m_Motor.FeetPosition, transform.rotation);

        public void SetSpawn(Vector3 feetPosition, Quaternion rotation)
        {
            m_SpawnFeet = feetPosition;
            m_SpawnRotation = rotation;
        }

        /// <summary>
        /// Ch4: measure falling out against the level's outer box instead of the spawn (a large building is wider than
        /// <see cref="PlayerTuning.respawnDistance"/>): out = more than <paramref name="margin"/> outside <paramref name="area"/>.
        /// </summary>
        public void SetLevelArea(Bounds area, float margin)
        {
            m_Area = area;
            m_AreaMargin = margin;
            m_HasArea = true;
        }

        /// <summary>The fall-out rule (pure): spawn distance, or distance outside the level area when one is set.</summary>
        public static bool IsOutOfLevel(Vector3 position, Vector3 spawnFeet, float respawnDistance,
            bool hasArea, Bounds area, float areaMargin) =>
            hasArea ? area.SqrDistance(position) > areaMargin * areaMargin
                : (position - spawnFeet).sqrMagnitude > respawnDistance * respawnDistance;

        public void Respawn()
        {
            m_Gravity.SetDown(Vector3.down);
            m_Motor.Teleport(m_SpawnFeet, m_SpawnRotation);
        }

        void Update()
        {
            if (!IsOutOfLevel(transform.position, m_SpawnFeet, m_Motor.Tuning.respawnDistance, m_HasArea, m_Area, m_AreaMargin))
                return;
            if (FellOutHandler != null && FellOutHandler()) return;
            Debug.Log("[PlayerRespawn] Fell out of the level; respawning.");
            Respawn();
        }
    }
}
