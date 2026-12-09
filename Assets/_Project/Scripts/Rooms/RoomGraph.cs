using System;
using System.Collections.Generic;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Rooms
{
    public enum SocketKind { Fixed, Reconfigurable, Fold, Cut, Stage }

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
        public bool IsReconfigurable => Kind == SocketKind.Reconfigurable;
        public SocketKind Kind { get; }
        /// <summary>SocketType: only equal types connect.</summary>
        public string SocketType { get; }
        /// <summary>Ch6 phase 2 §1.1: an act may seal (or reopen) a door; see <see cref="RoomGraph.SetEnabled"/>.</summary>
        public bool IsEnabled { get; internal set; }
        public bool IsDiscovered { get; internal set; }
        /// <summary>SYS-14: powered sockets can be traversed; an unpowered connected socket reads OFFLINE (film solid).</summary>
        public bool IsPowered { get; internal set; }
        /// <summary>Ch2 §1: which bodies may pass (<see cref="DoorPasses.Both"/> for every pre-chapter-2 door).</summary>
        public DoorPasses Passes { get; }
        /// <summary>Ch2 §1: largest object edge (m) allowed through; 0 = no limit.</summary>
        public float MaxObjectSize { get; }
        /// <summary>Ch5 §1.1.5: the authored (×1) clear opening, width × height; the world size is this × the room's scale.</summary>
        public Vector2 OpeningSize { get; internal set; } = new Vector2(DoorLayout.StandardOpening, DoorLayout.StandardOpening);
        /// <summary>
        /// Ch5 §2.3: concealed (reads as wall until its anamorph figure becomes real): not traversable, not connectable,
        /// not discoverable. <see cref="RoomGraph.Reveal"/> clears it.
        /// </summary>
        public bool IsConcealed { get; internal set; }

        public DoorSocketInfo(string socketId, string roomId, bool reconfigurable, string socketType, bool enabled,
            bool discovered, bool powered = true, DoorPasses passes = DoorPasses.Both, float maxObjectSize = 0f)
            : this(socketId, roomId, reconfigurable ? SocketKind.Reconfigurable : SocketKind.Fixed,
                socketType, enabled, discovered, powered, passes, maxObjectSize) { }

        public DoorSocketInfo(string socketId, string roomId, SocketKind kind, string socketType, bool enabled,
            bool discovered, bool powered = true, DoorPasses passes = DoorPasses.Both, float maxObjectSize = 0f)
        {
            Passes = passes;
            MaxObjectSize = maxObjectSize;
            SocketId = socketId;
            RoomId = roomId;
            Kind = kind;
            SocketType = socketType ?? "";
            IsEnabled = enabled;
            IsDiscovered = discovered;
            IsPowered = powered;
        }
    }

    /// <summary>Why a fold was refused. Ch4: <see cref="OtherZone"/> = the two panels are in different zones (appended last
    /// so existing numeric values never shift).</summary>
    public enum FoldRejection { None, UnknownSocket, SameSocket, NotFoldPanel, NotDiscovered, AlreadyFolded, Occupied, OtherZone }
    public enum CutRejection { None, UnknownSocket, NotCutPanel, AlreadyCut }

    public sealed class FoldResult
    {
        public FoldRejection Rejection { get; }
        public DoorConnection Added { get; }
        public IReadOnlyList<DoorConnection> Unfolded { get; }
        public bool Succeeded => Rejection == FoldRejection.None;

        internal FoldResult(FoldRejection rejection, DoorConnection added = default, List<DoorConnection> unfolded = null)
        {
            Rejection = rejection;
            Added = added;
            Unfolded = (unfolded ?? new List<DoorConnection>()).AsReadOnly();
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
        AlreadyConnected,
        /// <summary>Ch4 §0.2: red doors only link within one zone (appended last: numeric values never shift).</summary>
        OtherZone,
        /// <summary>Ch5 §2.3: an end is still concealed (its anamorph figure is not real yet).</summary>
        Concealed,
        /// <summary>Ch6 §3.3: the two ends are the front and back face of one standing door.</summary>
        SameStandingDoor,
        /// <summary>Ch7 stage machinery §2: an end is a Stage door (only the prompt book links those).</summary>
        StageOnly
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
        readonly Dictionary<string, string> m_CutPartners = new Dictionary<string, string>();
        readonly HashSet<string> m_Cut = new HashSet<string>();
        // Ch4 X1: sockets of "open": true cuts pairs. Always cut and linked; no restore / reset / import un-cuts them.
        readonly HashSet<string> m_Open = new HashSet<string>();
        readonly List<DoorConnection> m_ActiveFolds = new List<DoorConnection>();
        // Ch4 §0: zone of every socket (cut sockets: their pair's zone) and per-zone fold caps; empty without zones.
        readonly Dictionary<string, string> m_SocketZone = new Dictionary<string, string>();
        readonly Dictionary<string, int> m_ZoneMaxFolds = new Dictionary<string, int>();
        // Ch5 §1.1.5: scale factor of every scalable room (absent = not scalable, factor 1) and rooms mid-scale.
        readonly Dictionary<string, float> m_RoomScale = new Dictionary<string, float>();
        readonly HashSet<string> m_Scaling = new HashSet<string>();
        // Ch5 §2.3: sockets authored "concealed": true (the ones Reset / snapshots may conceal again).
        readonly HashSet<string> m_Concealable = new HashSet<string>();

        /// <summary>Level-wide fold cap. With zones the per-zone cap (<see cref="MaxActiveFoldsIn"/>) applies instead.</summary>
        public int MaxActiveFolds { get; private set; } = 1;

        /// <summary>Ch4 §0: the level has zones (sockets know their zone; links / folds stay inside one).</summary>
        public bool HasZones => m_ZoneMaxFolds.Count > 0;

        /// <summary>
        /// Ch4 §0: the zone a socket belongs to; null without zones or for an unknown id. A cut socket belongs to its
        /// pair's zone (<see cref="LevelLayout.CutZoneOf"/>), which for a pair between two zones may differ from its
        /// room's zone.
        /// </summary>
        public string ZoneOf(string socketId) =>
            socketId != null && m_SocketZone.TryGetValue(socketId, out string zone) ? zone : null;

        /// <summary>Ch4: the fold cap of <paramref name="zoneId"/>; the level-wide cap without zones / unknown zone.</summary>
        public int MaxActiveFoldsIn(string zoneId) =>
            zoneId != null && m_ZoneMaxFolds.TryGetValue(zoneId, out int cap) ? cap : MaxActiveFolds;

        /// <summary>Ch4: every socket whose <see cref="ZoneOf"/> is <paramref name="zoneId"/> (ordinal order).</summary>
        public List<string> SocketsInZone(string zoneId)
        {
            var ids = new List<string>();
            foreach (var pair in m_SocketZone)
                if (pair.Value == zoneId) ids.Add(pair.Key);
            ids.Sort(StringComparer.Ordinal);
            return ids;
        }
        public IReadOnlyList<DoorConnection> ActiveFolds => m_ActiveFolds.AsReadOnly();
        public event Action<FoldResult> FoldsChanged;
        public event Action<string, string> CutsChanged;

        /// <summary>Validated action, immediately before mutation; rejected requests never raise this.</summary>
        public event Action<string> ActionApplying;

        public IReadOnlyCollection<RoomNode> Rooms => m_Rooms.Values;
        public IReadOnlyCollection<DoorSocketInfo> Sockets => m_Sockets.Values;

        /// <summary>Raised after a successful connect, with what changed.</summary>
        public event Action<ConnectResult> ConnectionsChanged;
        /// <summary>Raised when a socket enters the discovered list.</summary>
        public event Action<DoorSocketInfo> SocketDiscovered;
        /// <summary>SYS-14: raised when a socket's power state changes (id, new value).</summary>
        public event Action<string, bool> PoweredChanged;
        /// <summary>
        /// Ch5 §1.3: a scalable room's factor or mid-scale flag changed (room id). Its sockets' size locks
        /// (<see cref="IsSizeLocked"/>) may have changed; connections did not.
        /// </summary>
        public event Action<string> SizeLocksChanged;
        /// <summary>Ch5 §2.3: a socket was revealed (false) or concealed again by a restore / reset (true).</summary>
        public event Action<string, bool> ConcealedChanged;

        public static RoomGraph FromLayout(LevelLayout level)
        {
            var graph = new RoomGraph { MaxActiveFolds = level.maxActiveFolds };
            foreach (RoomLayout room in level.rooms)
            {
                var node = new RoomNode(room.roomId);
                graph.m_Rooms.Add(room.roomId, node);
                foreach (DoorLayout door in room.DoorsAndFaces()) // Ch6 §3.3: standing-door faces are ordinary sockets
                {
                    if (door.IsStandingFace) graph.m_StandingDoorOf[door.socketId] = door.StandingDoor.id;
                    node.m_SocketIds.Add(door.socketId);
                    graph.m_Sockets.Add(door.socketId, new DoorSocketInfo(door.socketId, room.roomId,
                        door.IsFold ? SocketKind.Fold : door.IsCut ? SocketKind.Cut : door.IsStage ? SocketKind.Stage
                            : door.IsReconfigurable ? SocketKind.Reconfigurable : SocketKind.Fixed,
                        door.type, door.enabled, door.discovered && !door.concealed, door.powered,
                        door.PassRule, door.maxObjectSize)
                    {
                        OpeningSize = new Vector2(door.width, door.height),
                        IsConcealed = door.concealed
                    });
                    if (door.concealed) graph.m_Concealable.Add(door.socketId);
                }
                if (room.IsScalable) graph.m_RoomScale[room.roomId] = RoomScaleMath.Factor(room.scale.Initial);
            }
            // Initial edges are authored and already validated by LevelLayout; Fixed sockets may be connected here.
            foreach (ConnectionLayout c in level.connections)
            {
                graph.m_Partner[c.a] = c.b;
                graph.m_Partner[c.b] = c.a;
                if (graph.Socket(c.a).Kind == SocketKind.Fold)
                    graph.m_ActiveFolds.Add(new DoorConnection(c.a, c.b));
            }
            if (level.cuts != null)
                foreach (ConnectionLayout pair in level.cuts)
                {
                    graph.m_CutPartners.Add(pair.a, pair.b);
                    graph.m_CutPartners.Add(pair.b, pair.a);
                    if (!pair.open) continue;
                    graph.m_Open.Add(pair.a);
                    graph.m_Open.Add(pair.b);
                }
            graph.KeepOpenDoorways();
            if (level.HasZones)
            {
                foreach (ZoneLayout zone in level.zones)
                    graph.m_ZoneMaxFolds[zone.id] = zone.maxActiveFolds;
                foreach (RoomLayout room in level.rooms)
                {
                    string zone = level.ZoneOf(room.roomId);
                    foreach (DoorLayout door in room.DoorsAndFaces()) graph.m_SocketZone[door.socketId] = zone;
                }
                if (level.cuts != null)
                    foreach (ConnectionLayout pair in level.cuts)
                    {
                        string zone = level.CutZoneOf(pair);
                        graph.m_SocketZone[pair.a] = zone;
                        graph.m_SocketZone[pair.b] = zone;
                    }
            }
            return graph;
        }

        readonly Dictionary<string, string> m_StandingDoorOf = new Dictionary<string, string>();

        /// <summary>Ch6 §3.3: the id of the standing door <paramref name="socketId"/> is a face of, or null.</summary>
        public string StandingDoorOf(string socketId) =>
            socketId != null && m_StandingDoorOf.TryGetValue(socketId, out string id) ? id : null;

        public RoomNode Room(string roomId) => m_Rooms.TryGetValue(roomId, out RoomNode node) ? node : null;
        public DoorSocketInfo Socket(string socketId) =>
            socketId != null && m_Sockets.TryGetValue(socketId, out DoorSocketInfo info) ? info : null;

        /// <summary>The socket connected to <paramref name="socketId"/>, or null if it is sealed.</summary>
        public string PartnerOf(string socketId) =>
            socketId != null && m_Partner.TryGetValue(socketId, out string partner) ? partner : null;

        public bool IsSealed(string socketId) => PartnerOf(socketId) == null;

        /// <summary>Whether the authored Cut pair has been opened (not merely whether its kind is Cut).</summary>
        public bool IsCut(string socketId) => socketId != null && m_Cut.Contains(socketId);
        public bool IsPhysical(string socketId) => IsCut(socketId);
        /// <summary>Ch4 X1: one side of an always-open doorway (a <c>cuts</c> pair with <c>"open": true</c>).</summary>
        public bool IsOpenDoorway(string socketId) => socketId != null && m_Open.Contains(socketId);

        /// <summary>Open doorways are cut and linked in every state, whatever a snapshot or reset says.</summary>
        void KeepOpenDoorways()
        {
            foreach (string id in m_Open)
            {
                string partner = m_CutPartners[id];
                m_Cut.Add(id);
                m_Partner[id] = partner;
            }
        }
        public string CutPartnerOf(string socketId) => socketId != null && m_CutPartners.TryGetValue(socketId, out string id) ? id : null;

        public CutRejection Cut(string socketId)
        {
            DoorSocketInfo socket = Socket(socketId);
            if (socket == null) return CutRejection.UnknownSocket;
            string partner = CutPartnerOf(socketId);
            if (socket.Kind != SocketKind.Cut || partner == null) return CutRejection.NotCutPanel;
            if (IsCut(socketId)) return CutRejection.AlreadyCut;
            ActionApplying?.Invoke("cut");
            m_Cut.Add(socketId);
            m_Cut.Add(partner);
            m_Partner[socketId] = partner;
            m_Partner[partner] = socketId;
            CutsChanged?.Invoke(socketId, partner);
            ConnectionsChanged?.Invoke(new ConnectResult(ConnectRejection.None, new DoorConnection(socketId, partner)));
            return CutRejection.None;
        }

        /// <summary>Old folds to remove, in replacement order then oldest-first eviction order. Does not mutate.</summary>
        public IReadOnlyList<DoorConnection> PlanFold(string a, string b)
        {
            var removed = new List<DoorConnection>();
            foreach (DoorConnection edge in m_ActiveFolds)
                if (edge.Involves(a) || edge.Involves(b)) removed.Add(edge);
            if (HasZones)
            {
                // Ch4: the cap and the oldest-first eviction count only the folds of a's zone.
                string zone = ZoneOf(a);
                int cap = MaxActiveFoldsIn(zone), active = 0, removedHere = 0;
                foreach (DoorConnection edge in m_ActiveFolds)
                    if (ZoneOf(edge.SourceSocketId) == zone)
                    {
                        active++;
                        if (removed.Contains(edge)) removedHere++;
                    }
                foreach (DoorConnection edge in m_ActiveFolds)
                {
                    if (active - removedHere + 1 <= cap) break;
                    if (ZoneOf(edge.SourceSocketId) != zone || removed.Contains(edge)) continue;
                    removed.Add(edge);
                    removedHere++;
                }
                return removed.AsReadOnly();
            }
            foreach (DoorConnection edge in m_ActiveFolds)
            {
                if (m_ActiveFolds.Count - removed.Count + 1 <= MaxActiveFolds) break;
                if (!removed.Contains(edge)) removed.Add(edge);
            }
            return removed.AsReadOnly();
        }

        public FoldRejection CheckFold(string a, string b, Func<string, bool> isOccupied = null)
        {
            DoorSocketInfo source = Socket(a), target = Socket(b);
            if (source == null || target == null) return FoldRejection.UnknownSocket;
            if (a == b) return FoldRejection.SameSocket;
            if (source.Kind != SocketKind.Fold || target.Kind != SocketKind.Fold) return FoldRejection.NotFoldPanel;
            if (ZoneOf(a) != ZoneOf(b)) return FoldRejection.OtherZone;
            if (!source.IsDiscovered || !target.IsDiscovered) return FoldRejection.NotDiscovered;
            if (PartnerOf(a) == b) return FoldRejection.AlreadyFolded;
            if (isOccupied != null)
                foreach (DoorConnection edge in PlanFold(a, b))
                    foreach (string id in new[] { edge.SourceSocketId, edge.TargetSocketId })
                        if (id != a && id != b && isOccupied(id)) return FoldRejection.Occupied;
            return FoldRejection.None;
        }

        public FoldResult Fold(string a, string b, Func<string, bool> isOccupied = null)
        {
            FoldRejection rejection = CheckFold(a, b, isOccupied);
            if (rejection != FoldRejection.None) return new FoldResult(rejection);
            ActionApplying?.Invoke("fold");
            var removed = new List<DoorConnection>(PlanFold(a, b));
            var sealedSockets = new List<string>();
            foreach (DoorConnection edge in removed)
            {
                m_Partner.Remove(edge.SourceSocketId);
                m_Partner.Remove(edge.TargetSocketId);
                m_ActiveFolds.Remove(edge);
                foreach (string id in new[] { edge.SourceSocketId, edge.TargetSocketId })
                    if (id != a && id != b) sealedSockets.Add(id);
            }
            var added = new DoorConnection(a, b);
            m_Partner[a] = b;
            m_Partner[b] = a;
            m_ActiveFolds.Add(added);
            var result = new FoldResult(FoldRejection.None, added, removed);
            FoldsChanged?.Invoke(result);
            ConnectionsChanged?.Invoke(new ConnectResult(ConnectRejection.None, added, removed, sealedSockets));
            return result;
        }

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

        /// <summary>
        /// SYS-14/15: a socket can be walked through only when connected and both ends are powered. Ch5: and neither end
        /// is concealed (§2.3), and the link is not size-locked (§1.1.5). Levels without chapter 5 data never have either,
        /// so for them this is exactly the old rule.
        /// </summary>
        bool IsEnabledSocket(string socketId) => Socket(socketId)?.IsEnabled ?? false;

        public bool IsTraversable(string socketId)
        {
            string partner = PartnerOf(socketId);
            // Ch7 stage machinery (2026-12-08): a disabled end seals the doorway too, as SetEnabled always documented —
            // before this a cue `disable` only stopped CONNECT, so a linked, powered, disabled door stayed walkable.
            return partner != null && IsPowered(socketId) && IsPowered(partner)
                   && IsEnabledSocket(socketId) && IsEnabledSocket(partner)
                   && !IsConcealed(socketId) && !IsConcealed(partner) && !IsSizeLocked(socketId);
        }

        /// <summary>
        /// Ch5 §1.3: a connection is open (lit film, passable, lets light through) when it exists right now, both ends
        /// are enabled and powered, neither is concealed and the two openings have the same world size.
        /// </summary>
        public bool IsOpen(DoorConnection connection)
        {
            DoorSocketInfo a = Socket(connection.SourceSocketId), b = Socket(connection.TargetSocketId);
            return a != null && b != null && PartnerOf(a.SocketId) == b.SocketId && a.IsEnabled && b.IsEnabled
                   && IsTraversable(a.SocketId);
        }

        /// <summary>
        /// Ch5: a linked socket that light may not pass although it is linked (power never gates light): an end is
        /// concealed (§2.3) or the link is size-locked (§1.1.5). Always false in levels without chapter 5 data.
        /// </summary>
        public bool BlocksLight(string socketId)
        {
            string partner = PartnerOf(socketId);
            return partner != null && (IsConcealed(socketId) || IsConcealed(partner) || IsSizeLocked(socketId));
        }

        // ---------------------------------------------------------------- Ch5 §1.1.5 size lock (derived state)

        /// <summary>Ch5: the room scales (it lists scale levels). Unknown / fixed-size rooms: false.</summary>
        public bool IsScalable(string roomId) => roomId != null && m_RoomScale.ContainsKey(roomId);

        /// <summary>Ch5: the room's current scale factor (1 for rooms that do not scale).</summary>
        public float ScaleFactorOf(string roomId) =>
            roomId != null && m_RoomScale.TryGetValue(roomId, out float factor) ? factor : 1f;

        /// <summary>Ch5: the room is mid-scale; all its connections are closed until <see cref="SetScaling"/>(false).</summary>
        public bool IsScaling(string roomId) => roomId != null && m_Scaling.Contains(roomId);

        /// <summary>
        /// Ch5 §1.3: the runtime reports a committed scale (also after Reset / checkpoint load). Only scalable rooms
        /// accept it (ArgumentException otherwise). Connections are not touched; raises <see cref="SizeLocksChanged"/>
        /// and returns true when the factor actually changed.
        /// </summary>
        public bool SetRoomScale(string roomId, ScaleLevel level)
        {
            if (!IsScalable(roomId)) throw new ArgumentException($"Room '{roomId}' does not scale.", nameof(roomId));
            float factor = RoomScaleMath.Factor(level);
            if (Mathf.Approximately(m_RoomScale[roomId], factor)) return false;
            m_RoomScale[roomId] = factor;
            SizeLocksChanged?.Invoke(roomId);
            return true;
        }

        /// <summary>Ch5 §1.1.5: while a room's scale animates, every connection of it is closed.</summary>
        public bool SetScaling(string roomId, bool scaling)
        {
            if (!IsScalable(roomId)) throw new ArgumentException($"Room '{roomId}' does not scale.", nameof(roomId));
            if (scaling ? !m_Scaling.Add(roomId) : !m_Scaling.Remove(roomId)) return false;
            SizeLocksChanged?.Invoke(roomId);
            return true;
        }

        /// <summary>Ch5: the socket's opening in the world right now (authored width × height × its room's factor).</summary>
        public Vector2 WorldOpeningSize(string socketId)
        {
            DoorSocketInfo info = Socket(socketId);
            return info == null ? Vector2.zero : info.OpeningSize * ScaleFactorOf(info.RoomId);
        }

        /// <summary>
        /// Ch5 §1.1.5: the socket's current link is closed by the size lock: one end is in a scalable room and that room
        /// is mid-scale, or the two openings differ in world size. False for a sealed socket and for links between two
        /// fixed-size rooms (whatever their authored sizes), so levels without scalable rooms are unaffected.
        /// </summary>
        public bool IsSizeLocked(string socketId)
        {
            DoorSocketInfo self = Socket(socketId), partner = Socket(PartnerOf(socketId));
            if (self == null || partner == null) return false;
            if (!IsScalable(self.RoomId) && !IsScalable(partner.RoomId)) return false;
            if (IsScaling(self.RoomId) || IsScaling(partner.RoomId)) return true;
            return !RoomScaleMath.OpeningsMatch(WorldOpeningSize(self.SocketId), WorldOpeningSize(partner.SocketId));
        }

        // ---------------------------------------------------------------- Issue #78 rooms stranded by their scale

        /// <summary>
        /// Rooms reachable on foot from <paramref name="fromRoomId"/> through links that are traversable right now
        /// (<see cref="IsTraversable"/>), the start included. Graph level only: walking inside a room is assumed.
        /// Unknown start: empty.
        /// </summary>
        public HashSet<string> ReachableRooms(string fromRoomId)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            if (fromRoomId == null || Room(fromRoomId) == null) return seen;
            var queue = new Queue<string>();
            seen.Add(fromRoomId);
            queue.Enqueue(fromRoomId);
            while (queue.Count > 0)
            {
                foreach (string socketId in Room(queue.Dequeue()).SocketIds)
                {
                    if (!IsTraversable(socketId)) continue;
                    string other = Socket(PartnerOf(socketId))?.RoomId;
                    if (other != null && seen.Add(other)) queue.Enqueue(other);
                }
            }
            return seen;
        }

        /// <summary>
        /// Issue #78: a scalable room the player cannot get back into and cannot fix from outside. True when the room is
        /// not in <paramref name="reachable"/>, is not at <paramref name="initialFactor"/>, every size-locked link from a
        /// reachable room to it ends in a room that does not scale (from a scalable neighbour the player can match the
        /// opening themselves, e.g. ch5 E2 → E3), and at least one such link would open at the initial factor (powered,
        /// not concealed, openings equal). Ch5 N4 left at ×2 behind the fixed-size N3 is the case this exists for.
        /// </summary>
        public bool IsStrandedByScale(string roomId, ISet<string> reachable, float initialFactor)
        {
            if (!IsScalable(roomId) || IsScaling(roomId) || reachable == null || reachable.Contains(roomId)) return false;
            if (Mathf.Approximately(ScaleFactorOf(roomId), initialFactor)) return false;
            bool opensAtInitial = false;
            foreach (string socketId in Room(roomId).SocketIds)
            {
                string partnerId = PartnerOf(socketId);
                DoorSocketInfo partner = Socket(partnerId);
                if (partner == null || !reachable.Contains(partner.RoomId) || !IsSizeLocked(socketId)) continue;
                if (IsScalable(partner.RoomId)) return false;
                if (IsPowered(socketId) && IsPowered(partnerId) && !IsConcealed(socketId) && !IsConcealed(partnerId)
                    && RoomScaleMath.OpeningsMatch(Socket(socketId).OpeningSize * initialFactor, WorldOpeningSize(partnerId)))
                    opensAtInitial = true;
            }
            return opensAtInitial;
        }

        // ---------------------------------------------------------------- Ch5 §2.3 concealed sockets

        /// <summary>Ch5: the socket is concealed right now (unknown id: false).</summary>
        public bool IsConcealed(string socketId) => Socket(socketId)?.IsConcealed ?? false;

        /// <summary>
        /// Ch5 §2.3: the anamorph figure became real: the socket stops being concealed and, since the player is looking
        /// at it, is discovered. Returns false (nothing raised) for unknown or already revealed sockets.
        /// </summary>
        public bool Reveal(string socketId)
        {
            DoorSocketInfo info = Socket(socketId);
            if (info == null || !info.IsConcealed) return false;
            info.IsConcealed = false;
            ConcealedChanged?.Invoke(socketId, false);
            Discover(socketId);
            return true;
        }

        /// <summary>
        /// Ch5 §2.1.3 (O3 "timed" figures, and the anamorph runtime keeping the graph in step with its figures after an
        /// Undo / checkpoint load): conceals a socket authored <c>"concealed": true</c> again. It reads as wall once more,
        /// so it also stops being discovered (a concealed socket is never discovered, see <see cref="Import"/>); its link
        /// is kept but closed (<see cref="IsTraversable"/>). Returns false for unknown, never-concealed or already
        /// concealed sockets.
        /// </summary>
        public bool Conceal(string socketId)
        {
            DoorSocketInfo info = Socket(socketId);
            if (info == null || info.IsConcealed || !m_Concealable.Contains(socketId)) return false;
            info.IsDiscovered = false;
            SetConcealed(info, true);
            return true;
        }

        /// <summary>Ch5 §2.3: the sockets authored concealed (revealed or not), ordinal order.</summary>
        public List<string> ConcealableSockets
        {
            get
            {
                var ids = new List<string>(m_Concealable);
                ids.Sort(StringComparer.Ordinal);
                return ids;
            }
        }

        void SetConcealed(DoorSocketInfo info, bool concealed)
        {
            if (info.IsConcealed == concealed) return;
            info.IsConcealed = concealed;
            ConcealedChanged?.Invoke(info.SocketId, concealed);
        }

        /// <summary>
        /// Ch2 §0.3: the pass rule for <paramref name="body"/> going through <paramref name="socketId"/> to its current
        /// partner (both ends, strictest wins). <see cref="PassBlock.None"/> for a sealed or unknown socket.
        /// </summary>
        public PassBlock PassBlockAt(string socketId, BodyClass body, float objectSize)
        {
            DoorSocketInfo self = Socket(socketId), partner = Socket(PartnerOf(socketId));
            return self == null || partner == null ? PassBlock.None : PassRules.Why(self, partner, body, objectSize);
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
            if (info == null || info.IsDiscovered || info.IsConcealed) return false; // Ch5: a concealed socket reads as wall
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
            if (StandingDoorOf(sourceId) is string standing && StandingDoorOf(targetId) == standing)
                return ConnectRejection.SameStandingDoor;
            if (source.Kind == SocketKind.Stage || target.Kind == SocketKind.Stage) return ConnectRejection.StageOnly;
            if (!source.IsEnabled || !target.IsEnabled) return ConnectRejection.Disabled;
            if (!source.IsReconfigurable || !target.IsReconfigurable) return ConnectRejection.NotReconfigurable;
            if (source.SocketType != target.SocketType) return ConnectRejection.IncompatibleType;
            if (ZoneOf(sourceId) != ZoneOf(targetId)) return ConnectRejection.OtherZone;
            if (source.IsConcealed || target.IsConcealed) return ConnectRejection.Concealed;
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

            ActionApplying?.Invoke("connect");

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

        /// <summary>
        /// Ch7 stage machinery §2: the prompt book links two Stage doors (replace semantics as CONNECT: their old links go,
        /// old partners become sealed), or with <paramref name="b"/> null only cuts <paramref name="a"/>'s link. No discovery,
        /// type or zone rule (validated in the data). Raises <see cref="ConnectionsChanged"/> like CONNECT, but not
        /// <see cref="ActionApplying"/>: the cue system records one restore point for the whole GO. Returns false (and
        /// changes nothing) when an end is not a Stage door or the link is already so.
        /// </summary>
        public bool SetStageLink(string a, string b)
        {
            DoorSocketInfo sa = Socket(a), sb = b != null ? Socket(b) : null;
            if (sa == null || sa.Kind != SocketKind.Stage || (b != null && (sb == null || sb.Kind != SocketKind.Stage || a == b))) return false;
            if (PartnerOf(a) == b) return false;
            var removed = new List<DoorConnection>();
            var sealedSockets = new List<string>();
            foreach (string id in b != null ? new[] { a, b } : new[] { a })
            {
                string old = PartnerOf(id);
                if (old == null) continue;
                var edge = new DoorConnection(id, old);
                if (!removed.Contains(edge)) removed.Add(edge);
                if (old != a && old != b && !sealedSockets.Contains(old)) sealedSockets.Add(old);
            }
            foreach (DoorConnection edge in removed)
            {
                m_Partner.Remove(edge.SourceSocketId);
                m_Partner.Remove(edge.TargetSocketId);
            }
            if (b == null && !sealedSockets.Contains(a)) sealedSockets.Add(a);
            DoorConnection added = default;
            if (b != null)
            {
                m_Partner[a] = b;
                m_Partner[b] = a;
                added = new DoorConnection(a, b);
            }
            ConnectionsChanged?.Invoke(new ConnectResult(ConnectRejection.None, added, removed, sealedSockets));
            return true;
        }

        /// <summary>
        /// Connections, discovery and power, for Reset Puzzle / checkpoints (GDD 7.11, SYS-16); Ch5: and which concealed
        /// sockets are concealed. Room scale is not part of it: shells own it and report it with <see cref="SetRoomScale"/>.
        /// </summary>
        /// <summary>
        /// Ch6 phase 2 §1.3.1: an act seals or reopens a door. Connections are untouched (the act's table sets them);
        /// a disabled socket is not traversable and cannot be connected. Returns true when the flag changed.
        /// </summary>
        public bool SetEnabled(string socketId, bool enabled)
        {
            DoorSocketInfo info = Socket(socketId);
            if (info == null || info.IsEnabled == enabled) return false;
            info.IsEnabled = enabled;
            return true;
        }

        /// <summary>
        /// Ch6 phase 2 §1.3.1: a snapshot of the act start: <paramref name="links"/> as the only connections (no folds,
        /// nothing cut), discovery = the current one minus <paramref name="undiscover"/>, power and concealment as in
        /// <paramref name="levelStart"/> (callers recompute power after restoring it). Ch7 stage machinery §5:
        /// <paramref name="concealed"/> overrides the concealment of concealable sockets (true = concealed); a socket
        /// concealed at the act start is never discovered.
        /// </summary>
        public Snapshot ActStartSnapshot(Snapshot levelStart, IEnumerable<(string a, string b)> links, ICollection<string> undiscover,
            IReadOnlyDictionary<string, bool> concealed = null)
        {
            var partners = new Dictionary<string, string>();
            foreach ((string a, string b) in links)
            {
                partners[a] = b;
                partners[b] = a;
            }
            var hidden = new HashSet<string>(levelStart.Concealed);
            if (concealed != null)
                foreach (var pair in concealed)
                {
                    if (!m_Concealable.Contains(pair.Key)) continue;
                    if (pair.Value) hidden.Add(pair.Key);
                    else hidden.Remove(pair.Key);
                }
            var discovered = new List<string>();
            foreach (DoorSocketInfo info in m_Sockets.Values)
                if (info.IsDiscovered && (undiscover == null || !undiscover.Contains(info.SocketId))
                    && (concealed == null || !hidden.Contains(info.SocketId)))
                    discovered.Add(info.SocketId);
            return new Snapshot(partners, discovered, new List<string>(levelStart.Powered), new List<DoorConnection>(),
                new HashSet<string>(), hidden);
        }

        public Snapshot TakeSnapshot()
        {
            var discovered = new List<string>();
            var powered = new List<string>();
            var concealed = new HashSet<string>();
            foreach (DoorSocketInfo info in m_Sockets.Values)
            {
                if (info.IsDiscovered) discovered.Add(info.SocketId);
                if (info.IsPowered) powered.Add(info.SocketId);
                if (info.IsConcealed) concealed.Add(info.SocketId);
            }
            var disabled = new HashSet<string>();
            foreach (DoorSocketInfo info in m_Sockets.Values)
                if (!info.IsEnabled) disabled.Add(info.SocketId);
            return new Snapshot(new Dictionary<string, string>(m_Partner), discovered, powered,
                new List<DoorConnection>(m_ActiveFolds), new HashSet<string>(m_Cut), concealed) { Disabled = disabled };
        }

        public void Restore(Snapshot snapshot)
        {
            m_Partner.Clear();
            foreach (var pair in snapshot.Partners) m_Partner[pair.Key] = pair.Value;
            m_ActiveFolds.Clear();
            m_ActiveFolds.AddRange(snapshot.Folds);
            m_Cut.Clear();
            m_Cut.UnionWith(snapshot.Cut);
            KeepOpenDoorways();
            foreach (DoorSocketInfo info in m_Sockets.Values)
            {
                SetConcealed(info, snapshot.Concealed.Contains(info.SocketId));
                info.IsDiscovered = snapshot.Discovered.Contains(info.SocketId);
                if (snapshot.Disabled != null) info.IsEnabled = !snapshot.Disabled.Contains(info.SocketId); // Ch7: cues set it
                bool wantPowered = snapshot.Powered.Contains(info.SocketId);
                if (info.IsPowered != wantPowered)
                {
                    info.IsPowered = wantPowered;
                    PoweredChanged?.Invoke(info.SocketId, wantPowered);
                }
            }
            ConnectionsChanged?.Invoke(new ConnectResult(ConnectRejection.None));
        }

        /// <summary>
        /// Ch4 §2 zone reset: restores the links, fold order, cut state and power of the given sockets to
        /// <paramref name="initial"/>; every other socket and ALL discovery are left as they are. A cut pair is restored
        /// when either of its sockets is listed. Restored folds keep their initial relative order and count as older
        /// than the folds left alone. Pass a zone-closed set (<see cref="SocketsInZone"/>): links and folds never cross
        /// zones, so no socket outside the set changes. (For an open set, an initial partner outside the set is
        /// re-linked too and its current partner sealed.) Raises the same events as <see cref="Restore"/>:
        /// <see cref="PoweredChanged"/> per socket whose power changed, then one empty <see cref="ConnectionsChanged"/>.
        /// </summary>
        public void ResetSockets(IEnumerable<string> socketIds, Snapshot initial)
        {
            if (socketIds == null) throw new ArgumentNullException(nameof(socketIds));
            if (initial == null) throw new ArgumentNullException(nameof(initial));
            var set = new HashSet<string>();
            foreach (string id in socketIds)
                if (id != null && m_Sockets.ContainsKey(id)) set.Add(id);
            foreach (string id in new List<string>(set))
            {
                string cutPartner = CutPartnerOf(id);
                if (cutPartner != null) set.Add(cutPartner);
            }

            // Links: drop every current link touching the set, then re-add the initial ones.
            foreach (string id in set)
                if (m_Partner.TryGetValue(id, out string partner))
                {
                    m_Partner.Remove(id);
                    if (m_Partner.TryGetValue(partner, out string back) && back == id) m_Partner.Remove(partner);
                }
            foreach (string id in set)
            {
                if (!initial.Partners.TryGetValue(id, out string partner)) continue;
                if (m_Partner.TryGetValue(partner, out string current) && current != id)
                {
                    m_Partner.Remove(current);
                    m_Partner.Remove(partner);
                }
                m_Partner[id] = partner;
                m_Partner[partner] = id;
            }

            // Folds: restored ones first (initial order), then the untouched ones in their current order.
            var folds = new List<DoorConnection>();
            foreach (DoorConnection edge in initial.Folds)
                if (set.Contains(edge.SourceSocketId) || set.Contains(edge.TargetSocketId)) folds.Add(edge);
            foreach (DoorConnection edge in m_ActiveFolds)
                if (!set.Contains(edge.SourceSocketId) && !set.Contains(edge.TargetSocketId)
                    && m_Partner.TryGetValue(edge.SourceSocketId, out string p) && p == edge.TargetSocketId)
                    folds.Add(edge);
            m_ActiveFolds.Clear();
            m_ActiveFolds.AddRange(folds);

            // Cuts, concealment and power of the set; discovery untouched.
            foreach (string id in set)
            {
                if (initial.Cut.Contains(id)) m_Cut.Add(id); else m_Cut.Remove(id);
            }
            var concealOrder = new List<string>(set);
            concealOrder.Sort(StringComparer.Ordinal);
            foreach (string id in concealOrder) SetConcealed(m_Sockets[id], initial.Concealed.Contains(id));
            KeepOpenDoorways();
            var ordered = new List<string>(set);
            ordered.Sort(StringComparer.Ordinal);
            foreach (string id in ordered)
            {
                DoorSocketInfo info = m_Sockets[id];
                bool wantPowered = initial.Powered.Contains(id);
                if (info.IsPowered == wantPowered) continue;
                info.IsPowered = wantPowered;
                PoweredChanged?.Invoke(id, wantPowered);
            }
            ConnectionsChanged?.Invoke(new ConnectResult(ConnectRejection.None));
        }

        /// <summary>Ch4 §1: a snapshot as plain, stably ordered id lists (JsonUtility round-trips it).</summary>
        public SnapshotData Export(Snapshot snapshot)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            var data = new SnapshotData();
            foreach (var pair in snapshot.Partners)
                if (string.CompareOrdinal(pair.Key, pair.Value) < 0)
                    data.links.Add(new SnapshotLink { a = pair.Key, b = pair.Value });
            data.links.Sort((x, y) => string.CompareOrdinal(x.a, y.a));
            foreach (DoorConnection edge in snapshot.Folds)
                data.folds.Add(new SnapshotLink { a = edge.SourceSocketId, b = edge.TargetSocketId });
            data.cut.AddRange(snapshot.Cut);
            data.cut.Sort(StringComparer.Ordinal);
            data.discovered.AddRange(snapshot.Discovered);
            data.discovered.Sort(StringComparer.Ordinal);
            data.powered.AddRange(snapshot.Powered);
            data.powered.Sort(StringComparer.Ordinal);
            foreach (string id in m_Concealable)
                if (!snapshot.Concealed.Contains(id)) data.revealed.Add(id);
            data.revealed.Sort(StringComparer.Ordinal);
            if (snapshot.Disabled != null) // Ch7 stage machinery: cues enable / disable doors
            {
                data.hasEnabled = true;
                data.disabled.AddRange(snapshot.Disabled);
                data.disabled.Sort(StringComparer.Ordinal);
            }
            return data;
        }

        /// <summary>
        /// Ch4 §1: the inverse of <see cref="Export"/>, checked against this graph. Unknown socket ids, a socket in two
        /// links, a fold that is not a link, or a cut socket whose pair partner is not cut throw
        /// <see cref="FormatException"/> (callers treat that like a corrupt checkpoint).
        /// </summary>
        public Snapshot Import(SnapshotData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            void Known(string id, string what)
            {
                if (id == null || !m_Sockets.ContainsKey(id))
                    throw new FormatException($"Snapshot {what} names unknown socket '{id}'.");
            }
            var partners = new Dictionary<string, string>();
            foreach (SnapshotLink link in data.links ?? new List<SnapshotLink>())
            {
                Known(link.a, "link"); Known(link.b, "link");
                if (link.a == link.b || partners.ContainsKey(link.a) || partners.ContainsKey(link.b))
                    throw new FormatException($"Snapshot link {link.a} <-> {link.b} reuses a socket.");
                partners[link.a] = link.b;
                partners[link.b] = link.a;
            }
            var folds = new List<DoorConnection>();
            foreach (SnapshotLink fold in data.folds ?? new List<SnapshotLink>())
            {
                if (fold.a == null || !partners.TryGetValue(fold.a, out string p) || p != fold.b)
                    throw new FormatException($"Snapshot fold {fold.a} <-> {fold.b} is not a link.");
                folds.Add(new DoorConnection(fold.a, fold.b));
            }
            var cut = new HashSet<string>();
            foreach (string id in data.cut ?? new List<string>()) { Known(id, "cut"); cut.Add(id); }
            foreach (string id in cut)
                if (!cut.Contains(CutPartnerOf(id) ?? ""))
                    throw new FormatException($"Snapshot cuts '{id}' but not its pair partner.");
            foreach (string id in m_Open) // X1: an open doorway is open in every state
            {
                string partner = m_CutPartners[id];
                if (partners.TryGetValue(id, out string linked) && linked != partner)
                    throw new FormatException($"Snapshot links open doorway '{id}' to '{linked}'.");
                cut.Add(id);
                partners[id] = partner;
            }
            var discovered = new List<string>();
            foreach (string id in data.discovered ?? new List<string>()) { Known(id, "discovered"); discovered.Add(id); }
            var powered = new List<string>();
            foreach (string id in data.powered ?? new List<string>()) { Known(id, "powered"); powered.Add(id); }
            // Ch5: absent / empty "revealed" (checkpoint v1) = nothing revealed.
            var concealed = new HashSet<string>(m_Concealable);
            foreach (string id in data.revealed ?? new List<string>())
            {
                Known(id, "revealed");
                if (!m_Concealable.Contains(id)) throw new FormatException($"Snapshot reveals '{id}', which is not a concealed socket.");
                concealed.Remove(id);
            }
            foreach (string id in concealed)
                if (discovered.Contains(id)) throw new FormatException($"Snapshot discovers concealed socket '{id}'.");
            HashSet<string> disabled = null;
            if (data.hasEnabled)
            {
                disabled = new HashSet<string>();
                foreach (string id in data.disabled ?? new List<string>()) { Known(id, "disabled"); disabled.Add(id); }
            }
            return new Snapshot(partners, discovered, powered, folds, cut, concealed) { Disabled = disabled };
        }

        /// <summary>One link of <see cref="SnapshotData"/>.</summary>
        [Serializable]
        public sealed class SnapshotLink
        {
            public string a;
            public string b;
        }

        /// <summary>
        /// Ch4 §1: serializable form of a <see cref="Snapshot"/>: links (each a &lt; b ordinal, sorted), folds in their
        /// eviction order (oldest first), cut sockets, discovered and powered sockets (sorted). Callers recompute power
        /// from plates / light after applying, as after a Reset.
        /// </summary>
        [Serializable]
        public sealed class SnapshotData
        {
            public List<SnapshotLink> links = new List<SnapshotLink>();
            public List<SnapshotLink> folds = new List<SnapshotLink>();
            public List<string> cut = new List<string>();
            public List<string> discovered = new List<string>();
            public List<string> powered = new List<string>();
            /// <summary>Ch5 §2.3: concealed sockets already revealed (sorted). Absent in older files = none.</summary>
            public List<string> revealed = new List<string>();
            /// <summary>Ch7: <see cref="disabled"/> is recorded (older files: false = enabled flags left as they are).</summary>
            public bool hasEnabled;
            /// <summary>Ch7: disabled sockets (sorted), when <see cref="hasEnabled"/>.</summary>
            public List<string> disabled = new List<string>();
        }

        public sealed class Snapshot
        {
            internal readonly Dictionary<string, string> Partners;
            internal readonly HashSet<string> Discovered;
            internal readonly HashSet<string> Powered;
            internal readonly List<DoorConnection> Folds;
            internal readonly HashSet<string> Cut;
            /// <summary>Ch5: sockets concealed at the time of the snapshot.</summary>
            internal readonly HashSet<string> Concealed;
            /// <summary>Ch7: disabled sockets at the time of the snapshot; null = restoring leaves enabled flags alone.</summary>
            internal HashSet<string> Disabled { get; set; }

            internal Snapshot(Dictionary<string, string> partners, List<string> discovered, List<string> powered,
                List<DoorConnection> folds, HashSet<string> cut, HashSet<string> concealed = null)
            {
                Partners = partners;
                Discovered = new HashSet<string>(discovered);
                Powered = new HashSet<string>(powered);
                Folds = folds;
                Cut = cut;
                Concealed = concealed ?? new HashSet<string>();
            }
        }
    }

    /// <summary>Ch2 §1 <c>passes</c>: which bodies a door lets through. Independent of SocketType (which decides links).</summary>
    public enum DoorPasses
    {
        Both,
        /// <summary>A narrow door: the player passes, objects are stopped.</summary>
        PlayerOnly,
        /// <summary>A gate: objects pass, the player meets a solid membrane.</summary>
        ObjectOnly
    }

    /// <summary>What is trying to go through a door (Ch2 §1).</summary>
    public enum BodyClass
    {
        Player,
        Object
    }

    /// <summary>Why <see cref="PassRules.CanPass"/> said no (the scanner and the logs read it).</summary>
    public enum PassBlock
    {
        None,
        /// <summary>One end is PlayerOnly (for an object) or ObjectOnly (for the player).</summary>
        TypeBlocked,
        /// <summary>The object is larger than min(maxObjectSize) of the two ends.</summary>
        TooLarge
    }

    /// <summary>
    /// Ch2 §0.3 door pass rules, pure: a body goes from door <c>a</c> to door <c>b</c> only if <b>both</b> ends allow
    /// its class, and an object's edge must be ≤ min(maxA, maxB) (0 = no limit). The type rule is checked first.
    /// A null end counts as an unrestricted door.
    /// </summary>
    public static class PassRules
    {
        /// <summary>Slack on the size comparison (an authored 0.5 m box passes a 0.5 m door).</summary>
        public const float SizeTolerance = 1e-4f;

        public static bool CanPass(DoorSocketInfo a, DoorSocketInfo b, BodyClass body, float objectSize) =>
            Why(a, b, body, objectSize) == PassBlock.None;

        public static PassBlock Why(DoorSocketInfo a, DoorSocketInfo b, BodyClass body, float objectSize)
        {
            if (!Allows(a, body) || !Allows(b, body)) return PassBlock.TypeBlocked;
            if (body == BodyClass.Object)
            {
                float limit = Limit(a, b);
                if (limit > 0f && objectSize > limit + SizeTolerance) return PassBlock.TooLarge;
            }
            return PassBlock.None;
        }

        /// <summary>min(maxA, maxB) over the ends that set a limit; 0 = no limit.</summary>
        public static float Limit(DoorSocketInfo a, DoorSocketInfo b)
        {
            float la = a != null ? a.MaxObjectSize : 0f, lb = b != null ? b.MaxObjectSize : 0f;
            if (la <= 0f) return Mathf.Max(0f, lb);
            if (lb <= 0f) return la;
            return Mathf.Min(la, lb);
        }

        static bool Allows(DoorSocketInfo door, BodyClass body)
        {
            if (door == null) return true;
            switch (door.Passes)
            {
                case DoorPasses.PlayerOnly: return body == BodyClass.Player;
                case DoorPasses.ObjectOnly: return body == BodyClass.Object;
                default: return true;
            }
        }
    }
}
