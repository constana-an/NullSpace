using System;
using System.Collections.Generic;

namespace NullSpace.Rooms
{
    /// <summary>A room node (GDD 7.6). Rotation state and gravity live on the RoomShell at runtime.</summary>
    public sealed class RoomNode
    {
        public string RoomId { get; }
        public IReadOnlyList<string> SocketIds => m_SocketIds;
        internal readonly List<string> m_SocketIds = new List<string>();

        public RoomNode(string roomId) => RoomId = roomId;
    }

    /// <summary>A door socket's logical data (GDD 7.6 DoorSocket; pose lives on the socket transform).</summary>
    public sealed class DoorSocketInfo
    {
        public string SocketId { get; }
        public string RoomId { get; }
        /// <summary>Only Reconfigurable sockets (Signal Red frame) may be rewired (B2).</summary>
        public bool IsReconfigurable { get; }
        /// <summary>SocketType: only equal types connect.</summary>
        public string SocketType { get; }
        public bool IsEnabled { get; }
        public bool IsDiscovered { get; internal set; }
        /// <summary>SYS-14: powered sockets can be traversed; an unpowered connected socket reads OFFLINE (film solid).</summary>
        public bool IsPowered { get; internal set; }

        public DoorSocketInfo(string socketId, string roomId, bool reconfigurable, string socketType, bool enabled,
            bool discovered, bool powered = true)
        {
            SocketId = socketId;
            RoomId = roomId;
            IsReconfigurable = reconfigurable;
            SocketType = socketType ?? "";
            IsEnabled = enabled;
            IsDiscovered = discovered;
            IsPowered = powered;
        }
    }

    /// <summary>An edge between two sockets. Prototype edges are always bidirectional and active (v1.1 §2.6).</summary>
    public readonly struct DoorConnection : IEquatable<DoorConnection>
    {
        public readonly string SourceSocketId;
        public readonly string TargetSocketId;
        public bool IsBidirectional => true;
        public bool IsActive => true;

        public DoorConnection(string source, string target)
        {
            SourceSocketId = source;
            TargetSocketId = target;
        }

        public bool Involves(string socketId) => SourceSocketId == socketId || TargetSocketId == socketId;

        public bool Equals(DoorConnection other) =>
            (SourceSocketId == other.SourceSocketId && TargetSocketId == other.TargetSocketId)
            || (SourceSocketId == other.TargetSocketId && TargetSocketId == other.SourceSocketId);

        public override bool Equals(object obj) => obj is DoorConnection other && Equals(other);

        public override int GetHashCode() =>
            (SourceSocketId?.GetHashCode() ?? 0) ^ (TargetSocketId?.GetHashCode() ?? 0);

        public override string ToString() => $"{SourceSocketId} <-> {TargetSocketId}";
    }

    public enum ConnectRejection
    {
        None,
        UnknownSocket,
        /// <summary>A door cannot connect to itself (two doors of the same room may).</summary>
        SameSocket,
        Disabled,
        /// <summary>Source or target is a Fixed (Navy) socket.</summary>
        NotReconfigurable,
        /// <summary>A current partner that would be cut off is Fixed: its connection may never change.</summary>
        PartnerFixed,
        IncompatibleType,
        NotDiscovered,
        AlreadyConnected
    }

    /// <summary>What a successful connect changed: the new edge and the edges it replaced.</summary>
    public sealed class ConnectResult
    {
        public ConnectRejection Rejection { get; }
        public DoorConnection Added { get; }
        public IReadOnlyList<DoorConnection> Removed { get; }
        /// <summary>Old partners left without a connection: now sealed.</summary>
        public IReadOnlyList<string> NewlySealed { get; }
        public bool Succeeded => Rejection == ConnectRejection.None;

        internal ConnectResult(ConnectRejection rejection, DoorConnection added = default,
            List<DoorConnection> removed = null, List<string> sealedSockets = null)
        {
            Rejection = rejection;
            Added = added;
            Removed = removed ?? new List<DoorConnection>();
            NewlySealed = sealedSockets ?? new List<string>();
        }
    }

    /// <summary>
    /// The building's topology (GDD 7.6): rooms, sockets and socket-to-socket connections. Pure C#, no GameObjects.
    ///
    /// CONNECT uses <b>replace</b> semantics (v1.1 Q4): connecting A to B first cuts A's and B's existing edges; their
    /// old partners become sealed. <see cref="Connect"/> validates everything before changing anything, so an illegal
    /// request leaves the graph exactly as it was. Every change goes through this class (GDD 3.3: UI never edits it).
    /// </summary>
    public sealed class RoomGraph
    {
        readonly Dictionary<string, RoomNode> m_Rooms = new Dictionary<string, RoomNode>();
        readonly Dictionary<string, DoorSocketInfo> m_Sockets = new Dictionary<string, DoorSocketInfo>();
        // Partner map, stored both ways.
        readonly Dictionary<string, string> m_Partner = new Dictionary<string, string>();

        public IReadOnlyCollection<RoomNode> Rooms => m_Rooms.Values;
        public IReadOnlyCollection<DoorSocketInfo> Sockets => m_Sockets.Values;

        /// <summary>Raised after a successful connect, with what changed.</summary>
        public event Action<ConnectResult> ConnectionsChanged;
        /// <summary>Raised when a socket enters the discovered list.</summary>
        public event Action<DoorSocketInfo> SocketDiscovered;
        /// <summary>SYS-14: raised when a socket's power state changes (id, new value).</summary>
        public event Action<string, bool> PoweredChanged;

        public static RoomGraph FromLayout(LevelLayout level)
        {
            var graph = new RoomGraph();
            foreach (RoomLayout room in level.rooms)
            {
                var node = new RoomNode(room.roomId);
                graph.m_Rooms.Add(room.roomId, node);
                foreach (DoorLayout door in room.doors)
                {
                    node.m_SocketIds.Add(door.socketId);
                    graph.m_Sockets.Add(door.socketId, new DoorSocketInfo(door.socketId, room.roomId,
                        door.IsReconfigurable, door.type, door.enabled, door.discovered, door.powered));
                }
            }
            // Initial edges are authored and already validated by LevelLayout; Fixed sockets may be connected here.
            foreach (ConnectionLayout c in level.connections)
            {
                graph.m_Partner[c.a] = c.b;
                graph.m_Partner[c.b] = c.a;
            }
            return graph;
        }

        public RoomNode Room(string roomId) => m_Rooms.TryGetValue(roomId, out RoomNode node) ? node : null;
        public DoorSocketInfo Socket(string socketId) =>
            socketId != null && m_Sockets.TryGetValue(socketId, out DoorSocketInfo info) ? info : null;

        /// <summary>The socket connected to <paramref name="socketId"/>, or null if it is sealed.</summary>
        public string PartnerOf(string socketId) =>
            socketId != null && m_Partner.TryGetValue(socketId, out string partner) ? partner : null;

        public bool IsSealed(string socketId) => PartnerOf(socketId) == null;

        /// <summary>SYS-14: current power state; unknown id → false.</summary>
        public bool IsPowered(string socketId) => Socket(socketId)?.IsPowered ?? false;

        /// <summary>SYS-14: sets a socket's power state. Unknown id → ArgumentException; only an actual change returns
        /// true and raises <see cref="PoweredChanged"/>. Connections are unaffected by power.</summary>
        public bool SetPowered(string socketId, bool powered)
        {
            DoorSocketInfo info = Socket(socketId);
            if (info == null) throw new ArgumentException($"RoomGraph has no socket '{socketId}'.", nameof(socketId));
            if (info.IsPowered == powered) return false;
            info.IsPowered = powered;
            PoweredChanged?.Invoke(socketId, powered);
            return true;
        }

        /// <summary>SYS-14/15: a socket can be walked through only when connected and both ends are powered.</summary>
        public bool IsTraversable(string socketId)
        {
            string partner = PartnerOf(socketId);
            return partner != null && IsPowered(socketId) && IsPowered(partner);
        }

        public IEnumerable<DoorConnection> Connections
        {
            get
            {
                foreach (var pair in m_Partner)
                    if (string.CompareOrdinal(pair.Key, pair.Value) < 0)
                        yield return new DoorConnection(pair.Key, pair.Value);
            }
        }

        public bool Discover(string socketId)
        {
            DoorSocketInfo info = Socket(socketId);
            if (info == null || info.IsDiscovered) return false;
            info.IsDiscovered = true;
            SocketDiscovered?.Invoke(info);
            return true;
        }

        /// <summary>Marks every socket of a room discovered (the player is standing in it).</summary>
        public void DiscoverRoom(string roomId)
        {
            RoomNode node = Room(roomId);
            if (node == null) return;
            foreach (string id in node.SocketIds) Discover(id);
        }

        /// <summary>All the rules of <see cref="Connect"/>, without changing anything.</summary>
        public ConnectRejection CheckConnect(string sourceId, string targetId)
        {
            DoorSocketInfo source = Socket(sourceId), target = Socket(targetId);
            if (source == null || target == null) return ConnectRejection.UnknownSocket;
            if (sourceId == targetId) return ConnectRejection.SameSocket;
            if (!source.IsEnabled || !target.IsEnabled) return ConnectRejection.Disabled;
            if (!source.IsReconfigurable || !target.IsReconfigurable) return ConnectRejection.NotReconfigurable;
            if (source.SocketType != target.SocketType) return ConnectRejection.IncompatibleType;
            if (!source.IsDiscovered || !target.IsDiscovered) return ConnectRejection.NotDiscovered;
            if (PartnerOf(sourceId) == targetId) return ConnectRejection.AlreadyConnected;
            foreach (string id in new[] { sourceId, targetId })
            {
                DoorSocketInfo oldPartner = Socket(PartnerOf(id));
                if (oldPartner != null && !oldPartner.IsReconfigurable) return ConnectRejection.PartnerFixed;
            }
            return ConnectRejection.None;
        }

        /// <summary>
        /// Validate-then-apply: connects source and target, cutting their previous edges (old partners become sealed).
        /// On rejection nothing changes.
        /// </summary>
        public ConnectResult Connect(string sourceId, string targetId)
        {
            ConnectRejection rejection = CheckConnect(sourceId, targetId);
            if (rejection != ConnectRejection.None) return new ConnectResult(rejection);

            // Work out the whole change first, then apply it in one go.
            var removed = new List<DoorConnection>();
            var sealedSockets = new List<string>();
            foreach (string id in new[] { sourceId, targetId })
            {
                string old = PartnerOf(id);
                if (old == null) continue;
                var edge = new DoorConnection(id, old);
                if (!removed.Contains(edge)) removed.Add(edge);
                if (old != sourceId && old != targetId && !sealedSockets.Contains(old)) sealedSockets.Add(old);
            }

            foreach (DoorConnection edge in removed)
            {
                m_Partner.Remove(edge.SourceSocketId);
                m_Partner.Remove(edge.TargetSocketId);
            }
            m_Partner[sourceId] = targetId;
            m_Partner[targetId] = sourceId;

            var result = new ConnectResult(ConnectRejection.None, new DoorConnection(sourceId, targetId), removed, sealedSockets);
            ConnectionsChanged?.Invoke(result);
            return result;
        }

        /// <summary>Connections, discovery and power, for Reset Puzzle / checkpoints (GDD 7.11, SYS-16).</summary>
        public Snapshot TakeSnapshot()
        {
            var discovered = new List<string>();
            var powered = new List<string>();
            foreach (DoorSocketInfo info in m_Sockets.Values)
            {
                if (info.IsDiscovered) discovered.Add(info.SocketId);
                if (info.IsPowered) powered.Add(info.SocketId);
            }
            return new Snapshot(new Dictionary<string, string>(m_Partner), discovered, powered);
        }

        public void Restore(Snapshot snapshot)
        {
            m_Partner.Clear();
            foreach (var pair in snapshot.Partners) m_Partner[pair.Key] = pair.Value;
            foreach (DoorSocketInfo info in m_Sockets.Values)
            {
                info.IsDiscovered = snapshot.Discovered.Contains(info.SocketId);
                bool wantPowered = snapshot.Powered.Contains(info.SocketId);
                if (info.IsPowered != wantPowered)
                {
                    info.IsPowered = wantPowered;
                    PoweredChanged?.Invoke(info.SocketId, wantPowered);
                }
            }
            ConnectionsChanged?.Invoke(new ConnectResult(ConnectRejection.None));
        }

        public sealed class Snapshot
        {
            internal readonly Dictionary<string, string> Partners;
            internal readonly HashSet<string> Discovered;
            internal readonly HashSet<string> Powered;

            internal Snapshot(Dictionary<string, string> partners, List<string> discovered, List<string> powered)
            {
                Partners = partners;
                Discovered = new HashSet<string>(discovered);
                Powered = new HashSet<string>(powered);
            }
        }
    }
}
