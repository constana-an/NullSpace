using System;
using NullSpace.Player;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>
    /// "Seen it" discovery (v1.1 B2/B5, §4.7 step 2): a door in another room that stays under the crosshair for
    /// <see cref="DwellSeconds"/>, seen <b>through a window</b> with nothing else in the way, enters the scanner's
    /// discovered list. Looking out through an open doorway does not count: the door leads somewhere else, and what
    /// happens to be physically behind it is not what you would reach (§4.2 keeps such rooms out of sight anyway). Doors of the room you stand in are discovered by <see cref="RoomGraphManager"/> already.
    /// Read-only towards space; only marks discovery in the graph.
    /// </summary>
    public class SocketGazeDiscovery : MonoBehaviour
    {
        const float AimMargin = 0.2f;

        [SerializeField] RoomGraphManager graph;
        [SerializeField] PlayerCamera playerCamera;
        [SerializeField, Min(0f)] float dwellSeconds = 0.3f;
        [SerializeField, Min(1f)] float range = 40f;

        public RoomGraphManager Graph { get => graph; set => graph = value; }
        public float DwellSeconds => dwellSeconds;

        /// <summary>Undiscovered socket currently being looked at, or null.</summary>
        public string Gazed { get; private set; }
        /// <summary>Raised when a socket is discovered by looking at it.</summary>
        public event Action<string> Discovered;

        static readonly RaycastHit[] s_Hits = new RaycastHit[16];
        float m_GazeTime;

        void Start()
        {
            if (graph == null) graph = FindAnyObjectByType<RoomGraphManager>();
            if (playerCamera == null) playerCamera = FindAnyObjectByType<PlayerCamera>();
        }

        void Update()
        {
            if (graph == null || graph.Graph == null || playerCamera == null) return;
            string aimed = FindGazedSocket(playerCamera.transform.position, playerCamera.transform.forward);
            if (aimed != Gazed)
            {
                Gazed = aimed;
                m_GazeTime = 0f;
            }
            if (Gazed == null) return;
            m_GazeTime += Time.deltaTime;
            if (m_GazeTime < dwellSeconds) return;
            if (graph.DiscoverFrom(Gazed, DiscoverySource.Window)) // Ch6 P2 §7.8: same as Graph.Discover + the source
            {
                Debug.Log($"[Discovery] Saw {Gazed}");
                Discovered?.Invoke(Gazed);
            }
            Gazed = null;
        }

        /// <summary>The nearest undiscovered door whose opening is under the ray and in plain (or glazed) sight.</summary>
        public string FindGazedSocket(Vector3 origin, Vector3 direction)
        {
            string best = null;
            float bestDistance = range;
            foreach (RoomShell room in graph.Rooms)
            {
                if (room == null || room == graph.PlayerRoom) continue;
                foreach (DoorOpening door in room.Doors)
                {
                    DoorSocketInfo info = graph.Graph.Socket(door.socketId);
                    if (info == null || info.IsDiscovered || info.IsConcealed) continue; // Ch5 §2.3: concealed = wall
                    DoorFrame frame = room.GetDoorFrame(door.socketId);
                    float denom = Vector3.Dot(direction, frame.Normal);
                    if (Mathf.Abs(denom) < 1e-3f) continue;
                    // Ch6 §3.4: a standing door's face counts only seen from its own side (its far face shares the plane).
                    // Wall doors keep the old rule: seen from outside their room (through glass) they still count.
                    if (denom < 0f && graph.Graph.StandingDoorOf(door.socketId) != null) continue;
                    float t = Vector3.Dot(frame.Center - origin, frame.Normal) / denom;
                    if (t <= 0f || t >= bestDistance) continue;
                    Vector3 local = origin + direction * t - frame.Center;
                    if (Mathf.Abs(Vector3.Dot(local, frame.Right)) > frame.Width * 0.5f + AimMargin
                        || Mathf.Abs(Vector3.Dot(local, frame.Up)) > frame.Height * 0.5f + AimMargin) continue;
                    if (!SeenThroughWindow(origin, direction, t - frame.Thickness - 0.05f)) continue;
                    best = door.socketId;
                    bestDistance = t;
                }
            }
            return best;
        }

        /// <summary>True if the ray crosses at least one window pane and nothing else solid.</summary>
        static bool SeenThroughWindow(Vector3 origin, Vector3 direction, float distance)
        {
            if (distance <= 0f) return false;
            int count = Physics.RaycastNonAlloc(origin, direction, s_Hits, distance, ~0, QueryTriggerInteraction.Ignore);
            bool glass = false;
            for (int i = 0; i < count; i++)
            {
                Collider c = s_Hits[i].collider;
                if (c.GetComponentInParent<PlayerMotor>() != null) continue;
                // A player-only plate in a narrow light hole (#46) is an opening for sight as well as light
                // (chapter 3 A2's documented view from O crosses two of them).
                if (ApertureGrate.Is(c)) continue;
                if (!WindowGlass.Is(c)) return false;
                glass = true;
            }
            return glass;
        }
    }
}
