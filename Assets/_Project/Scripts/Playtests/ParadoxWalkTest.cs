using NullSpace.Player;
using NullSpace.Puzzles;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NullSpace.Playtests
{
    public sealed class ParadoxWalkTest : MonoBehaviour
    {
        [SerializeField] PlayerMotor player;
        [SerializeField] PlayerRespawn respawn;
        [SerializeField] GoalZone exit;

        public bool Completed { get; private set; }

        public void Configure(PlayerMotor motor, PlayerRespawn reset, GoalZone goal)
        {
            player = motor;
            respawn = reset;
            exit = goal;
        }

        void Start()
        {
            Debug.Log("[Paradox Walk] Ready at the Opera Night Street.");
        }

        void Update()
        {
            if (Keyboard.current?.rKey.wasPressedThisFrame == true)
            {
                Completed = false;
                respawn.Respawn();
            }

            CheckExit();
        }

        public bool CheckExit()
        {
            if (!Completed && exit.Contains(player.FeetPosition))
            {
                Completed = true;
                Debug.Log($"[Paradox Walk] Tower exit reached at {player.FeetPosition}.");
            }
            return Completed;
        }

        void OnGUI()
        {
            if (Completed)
                GUI.Box(new Rect(18, 18, 240, 55), "Tower exit reached\nR  Restart walk");
            else if (Time.timeSinceLevelLoad < 12f)
                GUI.Box(new Rect(18, 18, 278, 55), "Paradox Sanctuary  /  Walk test\nWASD  Move     Mouse  Look     R  Restart");
        }
    }
}
