using NullSpace.Player;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// S10B safety net for an exterior room (SYS-30, Levels_v0.2 §6.8 "安全"), on the room root next to its
    /// <see cref="RoomShell"/>. Exterior rooms have no walls, so a player can walk off the facade. While the player is in
    /// this room (arrived through one of its doors, or spawned in it) and the capsule centre is more than
    /// <see cref="Margin"/> outside the room volume — except while the ending runs — the view fades to black and the
    /// player is put back at the pose of the last arrival in this room with the room's gravity, at rest.
    /// </summary>
    [DefaultExecutionOrder(55)] // after the motor (0) and door traversal (50), before the PuzzleDirector (60)
    [RequireComponent(typeof(RoomShell))]
    public class ExteriorBounds : MonoBehaviour
    {
        /// <summary>How far outside the volume the capsule centre may go before the respawn.</summary>
        public const float Margin = 1f;
        public const float FadeSeconds = 0.25f;

        [SerializeField] PlayerMotor player;
        [SerializeField] DoorTraversalController traversal;
        [SerializeField] RoomGraphManager graph;
        [SerializeField] PuzzleDirector puzzle;
        [SerializeField] EndingDirector ending;

        public PlayerMotor Player { get => player; set => player = value; }
        public RoomShell Room => m_Shell != null ? m_Shell : m_Shell = GetComponent<RoomShell>();

        /// <summary>Times the player was put back.</summary>
        public int RespawnCount { get; private set; }
        /// <summary>The player is in this room (since the last arrival, until leaving through a door or a reset).</summary>
        public bool PlayerInside { get; private set; }
        /// <summary>Fading out / in around a respawn.</summary>
        public bool Respawning => m_Phase != Phase.None;
        /// <summary>0 = clear, 1 = black (drawn by <c>EndingView</c>).</summary>
        public float FadeAlpha { get; private set; }
        /// <summary>Feet position and body rotation of the last arrival (where a respawn puts the player).</summary>
        public Vector3 ArrivalFeet { get; private set; }
        public Quaternion ArrivalRotation { get; private set; }
        public float ArrivalPitch { get; private set; }

        enum Phase { None, FadingOut, FadingIn }

        RoomShell m_Shell;
        PlayerGravity m_Gravity;
        PlayerCamera m_Camera;
        Phase m_Phase;
        float m_Elapsed;

        void Start()
        {
            if (player == null) player = FindAnyObjectByType<PlayerMotor>();
            if (traversal == null) traversal = FindAnyObjectByType<DoorTraversalController>();
            if (graph == null) graph = FindAnyObjectByType<RoomGraphManager>();
            if (puzzle == null) puzzle = FindAnyObjectByType<PuzzleDirector>();
            if (ending == null) ending = FindAnyObjectByType<EndingDirector>();
            if (player == null) return;
            m_Gravity = player.GetComponent<PlayerGravity>();
            m_Camera = player.GetComponentInChildren<PlayerCamera>();
            if (traversal != null) traversal.Traversed += OnTraversed;
            if (puzzle != null)
            {
                puzzle.PuzzleReset += OnPuzzleReset;
                puzzle.ZoneReset += OnZoneReset;
                puzzle.ReturnedToExplore += OnZoneReset; // post-game return: the player jumped
                puzzle.PlayerPlaced += OnPuzzleReset;    // ch6 act switch / checkpoint load: put elsewhere, not by a door
                puzzle.Undone += OnPuzzleReset;          // undo restores the player's pose (maybe out of this room)
            }
            // A level that starts outside: the spawn is the first arrival.
            if (Room.Contains(player.transform.position)) RecordArrival();
        }

        void OnDestroy()
        {
            if (traversal != null) traversal.Traversed -= OnTraversed;
            if (puzzle != null)
            {
                puzzle.PuzzleReset -= OnPuzzleReset;
                puzzle.ZoneReset -= OnZoneReset;
                puzzle.ReturnedToExplore -= OnZoneReset; // post-game return: the player jumped
                puzzle.PlayerPlaced -= OnPuzzleReset;
                puzzle.Undone -= OnPuzzleReset;
            }
        }

        void OnTraversed(string source, string target, TraversalResult result)
        {
            RoomShell arrived = graph != null ? graph.RoomOf(target) : null;
            if (arrived == Room) RecordArrival();          // Traversed fires after the body is placed
            else if (arrived != null) PlayerInside = false; // left through a door
        }

        void OnZoneReset(string _) => OnPuzzleReset();

        void OnPuzzleReset()
        {
            m_Phase = Phase.None;
            FadeAlpha = 0f;
            PlayerInside = false;
            if (player != null && Room.Contains(player.transform.position)) RecordArrival();
        }

        void RecordArrival()
        {
            PlayerInside = true;
            ArrivalFeet = player.FeetPosition;
            ArrivalRotation = player.transform.rotation;
            ArrivalPitch = m_Camera != null ? m_Camera.Pitch : 0f;
        }

        void Update()
        {
            if (player == null) return;
            switch (m_Phase)
            {
                case Phase.None:
                    if (ShouldRespawn()) BeginRespawn();
                    break;
                case Phase.FadingOut:
                    m_Elapsed += Time.deltaTime;
                    FadeAlpha = Mathf.Clamp01(m_Elapsed / FadeSeconds);
                    if (m_Elapsed >= FadeSeconds) ApplyRespawn();
                    break;
                case Phase.FadingIn:
                    m_Elapsed += Time.deltaTime;
                    FadeAlpha = 1f - Mathf.Clamp01(m_Elapsed / FadeSeconds);
                    if (m_Elapsed >= FadeSeconds)
                    {
                        FadeAlpha = 0f;
                        m_Phase = Phase.None;
                    }
                    break;
            }
        }

        bool ShouldRespawn()
        {
            if (!PlayerInside || player.InStasis) return false;
            if (ending != null && ending.IsActive) return false;
            if (puzzle != null && puzzle.BlocksInput) return false;
            if (traversal != null && traversal.IsTransitioning) return false;
            return !Room.Contains(player.transform.position, Margin);
        }

        void BeginRespawn()
        {
            Debug.Log($"[ExteriorBounds] {Room.RoomId}: left the volume at {player.transform.position}; back to the arrival point.");
            player.ClearInput();
            player.EnterStasis();
            m_Phase = Phase.FadingOut;
            m_Elapsed = 0f;
        }

        /// <summary>On the black frame: gravity = the room's, pose = the last arrival, velocity zero.</summary>
        void ApplyRespawn()
        {
            if (m_Gravity != null) m_Gravity.SetDown(GravityAxis.Snap(Room.CellGravity));
            player.ExitStasis();
            player.Teleport(ArrivalFeet, ArrivalRotation);
            if (m_Camera != null) m_Camera.SetPitch(ArrivalPitch);
            RespawnCount++;
            m_Phase = Phase.FadingIn;
            m_Elapsed = 0f;
            FadeAlpha = 1f;
        }
    }
}
