using UnityEngine;

namespace NullSpace.Player
{
    /// <summary>
    /// Safety net until PuzzleDirector/checkpoints exist (GDD 7.11): remembers the spawn pose and
    /// returns the player there (with default gravity) after falling out of the level.
    /// </summary>
    [RequireComponent(typeof(PlayerMotor), typeof(PlayerGravity))]
    public class PlayerRespawn : MonoBehaviour
    {
        PlayerMotor m_Motor;
        PlayerGravity m_Gravity;
        Vector3 m_SpawnFeet;
        Quaternion m_SpawnRotation;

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

        public void Respawn()
        {
            m_Gravity.SetDown(Vector3.down);
            m_Motor.Teleport(m_SpawnFeet, m_SpawnRotation);
        }

        void Update()
        {
            if ((transform.position - m_SpawnFeet).sqrMagnitude > m_Motor.Tuning.respawnDistance * m_Motor.Tuning.respawnDistance)
            {
                Debug.Log("[PlayerRespawn] Fell out of the level; respawning.");
                Respawn();
            }
        }
    }
}
