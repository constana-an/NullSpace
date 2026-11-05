using System;
using System.Collections.Generic;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>
    /// Runtime owner of the level's <see cref="RoomGraph"/> (GDD 7.4 RoomGraphManager). Builds the graph from the same
    /// level JSON the scene was generated from, maps sockets to their shells, keeps each socket's membrane in step with
    /// the graph (connected = open Peach film, sealed = solid grey), and discovers the sockets of the room the player
    /// stands in (B2/B5). All connection changes go through <see cref="TryConnect"/>; UI never edits the graph.
    /// </summary>
    [DefaultExecutionOrder(-80)]
    public class RoomGraphManager : MonoBehaviour
    {
        [SerializeField] TextAsset levelJson;
        [SerializeField] Material membraneSealed;
        [SerializeField] Material membraneOpen;
        [SerializeField] Material membraneOffline;
        [SerializeField] PlayerMotor player;

        public TextAsset LevelJson { get => levelJson; set => levelJson = value; }
        public Material MembraneSealed { get => membraneSealed; set => membraneSealed = value; }
        public Material MembraneOpen { get => membraneOpen; set => membraneOpen = value; }
        /// <summary>SYS-14: dark Navy film of a connected but unpowered socket.</summary>
        public Material MembraneOffline { get => membraneOffline; set => membraneOffline = value; }
        public PlayerMotor Player { get => player; set => player = value; }

        public RoomGraph Graph { get; private set; }
        /// <summary>Room the player is standing in (null between rooms).</summary>
        public RoomShell PlayerRoom { get; private set; }

        /// <summary>Raised after every successful connect.</summary>
        public event Action<ConnectResult> Connected;

        class SocketView
        {
            public RoomShell Room;
            public Renderer Membrane;
            public GameObject MembraneCollider;
            public Renderer[] Frame;
            public bool ForcedSolid;
        }

        readonly Dictionary<string, SocketView> m_Sockets = new Dictionary<string, SocketView>();
        readonly List<RoomShell> m_Rooms = new List<RoomShell>();
        readonly List<PressurePlate> m_Plates = new List<PressurePlate>();

        /// <summary>SYS-14: every pressure plate wired to a socket powering it (OR), or null when no plate controls it.</summary>
        public string PoweredBy(string socketId)
        {
            foreach (PressurePlate plate in m_Plates)
                foreach (string target in plate.Powers)
                    if (target == socketId)
                        return plate.Id != null && plate.Id.StartsWith("Plate_", StringComparison.Ordinal)
                            ? plate.Id.Substring("Plate_".Length) : plate.Id;
            return null;
        }

        void Awake()
        {
            Graph = RoomGraph.FromLayout(LevelLayout.FromJson(levelJson.text));
            if (player == null) player = FindAnyObjectByType<PlayerMotor>();

            m_Rooms.AddRange(FindObjectsByType<RoomShell>(FindObjectsSortMode.None));
            foreach (RoomShell room in m_Rooms)
            {
                Transform geometry = room.transform.Find(GreyboxRoomBuilder.GeometryName);
                Transform collision = room.transform.Find(GreyboxRoomBuilder.CollisionName);
                foreach (DoorOpening door in room.Doors)
                {
                    string membraneName = GreyboxRoomBuilder.MembranePrefix + door.socketId;
                    var frames = new List<Renderer>();
                    foreach (Transform child in geometry)
                        if (child.name.StartsWith($"DoorFrame_{door.socketId}_")) frames.Add(child.GetComponent<Renderer>());
                    m_Sockets[door.socketId] = new SocketView
                    {
                        Room = room,
                        Membrane = geometry.Find(membraneName)?.GetComponent<Renderer>(),
                        MembraneCollider = collision.Find(membraneName)?.gameObject,
                        Frame = frames.ToArray(),
                    };
                }
            }
            RefreshMembranes();

            // SYS-14 wiring: plates found in the scene power their sockets (OR over every plate targeting one).
            m_Plates.AddRange(FindObjectsByType<PressurePlate>(FindObjectsSortMode.None));
            foreach (PressurePlate plate in m_Plates)
                plate.Changed += OnPlateChanged;
            Graph.PoweredChanged += OnPoweredChanged;
            RecomputePowered();
        }

        void OnDestroy()
        {
            foreach (PressurePlate plate in m_Plates)
                if (plate != null) plate.Changed -= OnPlateChanged;
            if (Graph != null) Graph.PoweredChanged -= OnPoweredChanged;
        }

        void OnPlateChanged(PressurePlate plate, bool pressed) => RecomputePowered();

        void OnPoweredChanged(string socketId, bool powered)
        {
            if (m_Sockets.TryGetValue(socketId, out SocketView view))
                ApplyMembrane(socketId, view);
        }

        void RecomputePowered()
        {
            foreach (DoorSocketInfo info in Graph.Sockets)
            {
                bool controlled = false, powered = false;
                foreach (PressurePlate plate in m_Plates)
                {
                    foreach (string target in plate.Powers)
                    {
                        if (target != info.SocketId) continue;
                        controlled = true;
                        powered |= plate.IsPressed;
                    }
                }
                // Sockets no plate controls keep the JSON-authored power value.
                if (controlled) Graph.SetPowered(info.SocketId, powered);
            }
        }

        void Update()
        {
            if (player == null) return;
            PlayerRoom = FindRoomContaining(player.transform.position);
            if (PlayerRoom != null) Graph.DiscoverRoom(PlayerRoom.RoomId);
        }

        public RoomShell FindRoomContaining(Vector3 point, float margin = 0f)
        {
            foreach (RoomShell room in m_Rooms)
                if (room != null && room.Contains(point, margin)) return room;
            return null;
        }

        public IReadOnlyList<RoomShell> Rooms => m_Rooms;

        public RoomShell RoomOf(string socketId) => m_Sockets.TryGetValue(socketId, out SocketView v) ? v.Room : null;

        public DoorFrame FrameOf(string socketId) => RoomOf(socketId).GetDoorFrame(socketId);

        public Renderer[] FrameRenderers(string socketId) =>
            m_Sockets.TryGetValue(socketId, out SocketView v) ? v.Frame : Array.Empty<Renderer>();

        /// <summary>Validate-then-apply connect (replace semantics) and update the membranes in the same frame.</summary>
        public ConnectResult TryConnect(string sourceId, string targetId)
        {
            ConnectResult result = Graph.Connect(sourceId, targetId);
            if (!result.Succeeded) return result;
            RefreshMembranes();
            Connected?.Invoke(result);
            return result;
        }

        /// <summary>
        /// Keeps a connected socket's membrane solid regardless of the graph: a floor hatch the player just came out of
        /// is ground until it re-arms (§2.3).
        /// </summary>
        public void SetForcedSolid(string socketId, bool solid)
        {
            if (!m_Sockets.TryGetValue(socketId, out SocketView view) || view.ForcedSolid == solid) return;
            view.ForcedSolid = solid;
            ApplyMembrane(socketId, view);
        }

        /// <summary>
        /// Reset Puzzle: connections and discovery back to <paramref name="snapshot"/>; forced-solid hatches released.
        /// </summary>
        public void RestoreSnapshot(RoomGraph.Snapshot snapshot)
        {
            Graph.Restore(snapshot);
            foreach (SocketView view in m_Sockets.Values) view.ForcedSolid = false;
            RefreshMembranes();
            PlayerRoom = player != null ? FindRoomContaining(player.transform.position) : null;
        }

        public bool IsMembraneSolid(string socketId) =>
            m_Sockets.TryGetValue(socketId, out SocketView v) && v.MembraneCollider != null && v.MembraneCollider.activeSelf;

        public void RefreshMembranes()
        {
            foreach (var pair in m_Sockets) ApplyMembrane(pair.Key, pair.Value);
            Physics.SyncTransforms();
        }

        void ApplyMembrane(string socketId, SocketView view)
        {
            // SYS-14/15: passable only when connected and both ends powered. A connected but unpowered socket stays a
            // solid dark film; force-solid (the floor hatch you just climbed out of) keeps the open look, just solid.
            bool traversable = !Graph.IsSealed(socketId) && Graph.IsTraversable(socketId);
            bool open = traversable && !view.ForcedSolid;
            Material material = Graph.IsSealed(socketId) ? membraneSealed
                : traversable ? membraneOpen
                : membraneOffline != null ? membraneOffline : membraneSealed;
            if (view.Membrane != null) view.Membrane.sharedMaterial = material;
            if (view.MembraneCollider != null) view.MembraneCollider.SetActive(!open);
        }

        /// <summary>"Socket_A_01" → "A_01" for UI.</summary>
        public static string ShortName(string socketId) =>
            socketId != null && socketId.StartsWith("Socket_") ? socketId.Substring("Socket_".Length) : socketId;
    }
}
