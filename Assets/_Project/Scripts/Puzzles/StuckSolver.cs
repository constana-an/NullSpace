using System.Collections.Generic;
using NullSpace.Rooms;

namespace NullSpace.Puzzles
{
    /// <summary>One room as the stuck check sees it (no GameObjects; EditMode tests build these by hand).</summary>
    public sealed class StuckRoom
    {
        public string Id;
        /// <summary>The player can turn it (1 or 2 axes): any of its doors may face the floor in some pose.</summary>
        public bool Rotatable;
        /// <summary>A room the check cannot judge (exterior cell, open top, sideways gravity): never report stuck in it.</summary>
        public bool Unjudgeable;
        /// <summary>Skylights on the shell (a rotatable room in reach may turn one of them to the sun).</summary>
        public bool HasApertures;
        /// <summary>Skylights + windows: holes or glass a beam could leave the room through.</summary>
        public int ExteriorOpenings;
        /// <summary>
        /// Ch5 §1: the room scales. In reach, every door counts as departable (a ×½ ledge carried to ×1 reaches any
        /// height) and its size locks may be opened from inside.
        /// </summary>
        public bool Scalable;
        /// <summary>
        /// Ch5 §2.3: an anamorph bridge figure lies in the room. Upper estimate "every figure is real": in reach, every
        /// door counts as departable.
        /// </summary>
        public bool HasFigureBridge;
        /// <summary>
        /// Ch6 §1.4: ice that has not melted yet stands in the room. Upper estimate "every ice may melt": its seals never
        /// block a departure (doors are judged by their frame alone) and the room counts as volatile, since melting can
        /// open a light path.
        /// </summary>
        public bool HasFrozenIce;
    }

    public sealed class StuckSocket
    {
        public string Id, RoomId;
        public SocketKind Kind;
        public string Type;
        public bool Enabled = true;
        /// <summary>Known now; true by default so synthetic worlds retain the old upper estimate unless they say otherwise.</summary>
        public bool Discovered = true;
        /// <summary>Rooms whose window glass has a real sightline to this socket in the current physical state.</summary>
        public readonly HashSet<string> DiscoveryRooms = new HashSet<string>();
        /// <summary>Current partner (also set for an opened cut); null = sealed.</summary>
        public string Partner;
        /// <summary>Authored cut partner (Cut sockets only).</summary>
        public string CutPartner;
        public bool IsCut;
        public bool Powered = true;
        /// <summary>At least one pressure plate or light sensor powers it (otherwise its power never changes).</summary>
        public bool PowerControlled;
        /// <summary>
        /// Ch5 §1.1.5: the current link is closed by the size lock. It still counts as passable whenever either end's
        /// room is <see cref="StuckRoom.Scalable"/> and reachable (any scale is assumed achievable).
        /// </summary>
        public bool SizeLocked;
        /// <summary>
        /// Ch5 §2.3: concealed right now. The upper estimate treats every figure as real, so it is used like any other
        /// socket; its room and its partner's room count as volatile (revealing it changes where light goes).
        /// </summary>
        public bool Concealed;
        /// <summary>
        /// The player can leave through it in the room's current pose (low wall door or floor hatch, or a higher
        /// opening that the room's fixtures let them reach). Rotatable rooms and boxes are handled by the solver.
        /// </summary>
        public bool Departable;
        /// <summary>
        /// Ch4 (<see cref="LightOnlyHatch"/>): floor hatch sitting directly over another room's shell. Carries light and
        /// link-volatility, but the player can never depart through it even with a box or scale/rotation override.
        /// </summary>
        public bool LightOnly;
    }

    public sealed class StuckPowerSource
    {
        public string Id, RoomId;
        /// <summary>Pressure plate (the player or a box can press it) rather than a light sensor.</summary>
        public bool IsPlate;
        /// <summary>Active now (sensor: lit now, or hit by a current beam still inside its debounce).</summary>
        public bool Active;
        /// <summary>The layout declares a latch and the detector has no latch snapshot.</summary>
        public bool AssumeLatched;
        public IReadOnlyList<string> Powers = new string[0];
    }

    /// <summary>A snapshot of everything the stuck check needs.</summary>
    public sealed class StuckWorld
    {
        public string PlayerRoom, GoalRoom, NightGoalRoom;
        /// <summary>The level has a second light direction that the current beam traces cannot rule out.</summary>
        public bool HasNight;
        /// <summary>Shoji outlines or water reflections may reveal doors outside the ordinary window sightline model.</summary>
        public bool DiscoveryUnbounded;
        /// <summary>Non-null: the situation cannot be judged safely (the verdict is "not stuck").</summary>
        public string Unjudgeable;
        public readonly Dictionary<string, StuckRoom> Rooms = new Dictionary<string, StuckRoom>();
        public readonly Dictionary<string, StuckSocket> Sockets = new Dictionary<string, StuckSocket>();
        public readonly List<StuckPowerSource> PowerSources = new List<StuckPowerSource>();
        /// <summary>
        /// Each current light beam as the rooms it passes through, in order (null = outside every room).
        /// </summary>
        public readonly List<IReadOnlyList<string>> Traces = new List<IReadOnlyList<string>>();
        /// <summary>Room of every movable box (null = not inside any room).</summary>
        public readonly List<string> BoxRooms = new List<string>();
        /// <summary>
        /// Issue #74: rooms holding a box that is circling an ice loop. A looping box is never lost: the player can
        /// re-route it out of the loop with CONNECT, so it counts as a usable box — its room is volatile.
        /// </summary>
        public readonly HashSet<string> LoopBoxRooms = new HashSet<string>();
        /// <summary>
        /// Issue #73: boxes at rest in an authored box trap (<c>boxTraps</c>), as "Box_1 in TRAP_ID". Any entry = stuck:
        /// the level's data says the box can never be pushed out, so nothing the player does finishes the level.
        /// </summary>
        public readonly List<string> LostBoxes = new List<string>();

        public StuckRoom AddRoom(string id, bool rotatable = false)
        {
            var room = new StuckRoom { Id = id, Rotatable = rotatable };
            Rooms[id] = room;
            return room;
        }

        public StuckSocket AddSocket(string id, string roomId, SocketKind kind = SocketKind.Fixed, bool departable = true)
        {
            var socket = new StuckSocket { Id = id, RoomId = roomId, Kind = kind, Type = "Standard", Departable = departable };
            Sockets[id] = socket;
            return socket;
        }

        public void Link(string a, string b)
        {
            Sockets[a].Partner = b;
            Sockets[b].Partner = a;
        }
    }

    public sealed class StuckVerdict
    {
        public bool Stuck;
        /// <summary>Rooms the player might still reach (an over-approximation).</summary>
        public HashSet<string> Reachable = new HashSet<string>();
        /// <summary>Why the verdict is "not stuck" without a full search, or a short summary.</summary>
        public string Reason = "";
        /// <summary>Light could reach any room (through an exterior opening or under the other light), so every sensor may light.</summary>
        public bool LightUnbounded;
        public HashSet<string> LitRooms = new HashSet<string>();
        public HashSet<string> VolatileRooms = new HashSet<string>();
    }

    /// <summary>
    /// Is the player provably trapped, i.e. can no sequence of actions bring them to the goal room? Over-approximates
    /// what the player can still reach, so "stuck" is only reported when it is certain (a false "stuck" tells a player
    /// to give up on a solvable puzzle; a missed one only means no hint).
    ///
    /// Reachability follows departures through every door of a reachable room that the player can leave by
    /// (<see cref="StuckSocket.Departable"/>, or any door of a reachable rotatable room, or any door at all once a box can
    /// be used): the current link if it may be powered, an opened or not-yet-cut cut (physical, never needs power),
    /// any fold panel (FOLD), any compatible enabled red door (CONNECT). A new target must be discovered, in reach,
    /// discoverable through reachable window glass, or covered by the shoji/reflection upper estimate; current links
    /// remain usable without discovery. Ability switches and pass rules are ignored.
    ///
    /// Power: a socket that no plate or sensor controls keeps its power. A controlled one may become powered when one
    /// of its sources may become active: a plate in a reachable room (or anywhere once boxes can move), or a sensor in a
    /// room light may reach. Light is exact for beams that never touch a <i>volatile</i> room — a room whose state the
    /// player can still change (a rotatable room in reach, a room with a door whose link can change, a reachable room
    /// with a box). From the first volatile room on, light is treated as filling the room and flowing through every
    /// link that exists or could exist; any such room with a skylight or window means light could go anywhere.
    /// The three parts (reach, volatility, light) feed each other and are iterated to a fixed point.
    ///
    /// Chapter 5 (upper estimates, §1.3 / §2.3 / §3.3): a reachable scalable room has every door departable and can open
    /// the size locks of its links; every concealed socket is treated as revealed and every anamorph bridge as present
    /// (<see cref="StuckRoom.HasFigureBridge"/>); a shadow surface's walkable area is the union over all mirror steps —
    /// the world builder folds that into <see cref="StuckSocket.Departable"/> (<c>ShadowBridgeMath.UnionCells</c>; a box
    /// in reach fills any gap, which the solver's box rule already covers).
    ///
    /// Chapter 6 (Issue #74): a box circling an ice loop counts as a usable box — its room is volatile
    /// (<see cref="StuckWorld.LoopBoxRooms"/>), so the loop itself never makes the player "stuck".
    ///
    /// Lost boxes: only the authored ones (Issue #73, <see cref="StuckWorld.LostBoxes"/>): a box at rest in a level's
    /// <c>boxTraps</c> box is stuck wherever the player is (rooms that cannot be judged included: the trap is a proved
    /// fact, not an estimate). Other "a box is lost forever" dead states (chapter 2) are out of scope.
    /// </summary>
    public static class StuckSolver
    {
        public static StuckVerdict Evaluate(StuckWorld world)
        {
            var verdict = new StuckVerdict();
            if (world.Unjudgeable != null) return NotStuck(verdict, world.Unjudgeable);
            if (world.LostBoxes.Count > 0)
            {
                verdict.Stuck = true;
                verdict.Reason = "box lost: " + string.Join(", ", world.LostBoxes);
                if (world.PlayerRoom != null) verdict.Reachable.Add(world.PlayerRoom);
                return verdict;
            }
            if (string.IsNullOrEmpty(world.GoalRoom) && string.IsNullOrEmpty(world.NightGoalRoom))
                return NotStuck(verdict, "level has no goal");
            if (world.PlayerRoom == null || !world.Rooms.ContainsKey(world.PlayerRoom)) return NotStuck(verdict, "player outside every room");
            if (world.PlayerRoom == world.GoalRoom || world.PlayerRoom == world.NightGoalRoom)
                return NotStuck(verdict, "player in the goal room");
            bool GoalReachable(HashSet<string> rooms) => rooms.Contains(world.GoalRoom) || rooms.Contains(world.NightGoalRoom);

            var byRoom = new Dictionary<string, List<StuckSocket>>();
            foreach (StuckRoom room in world.Rooms.Values) byRoom[room.Id] = new List<StuckSocket>();
            foreach (StuckSocket s in world.Sockets.Values)
            {
                if (s.RoomId == null || !byRoom.ContainsKey(s.RoomId)) return NotStuck(verdict, $"socket {s.Id} has no known room");
                byRoom[s.RoomId].Add(s);
            }
            var sources = new Dictionary<string, List<StuckPowerSource>>();
            foreach (StuckPowerSource source in world.PowerSources)
                foreach (string target in source.Powers)
                {
                    if (!sources.TryGetValue(target, out List<StuckPowerSource> list)) sources[target] = list = new List<StuckPowerSource>();
                    list.Add(source);
                }

            var reach = new HashSet<string> { world.PlayerRoom };
            for (int iteration = 0; iteration < 64; iteration++)
            {
                foreach (string id in reach)
                    if (world.Rooms[id].Unjudgeable) return NotStuck(verdict, $"{id} cannot be judged", reach);
                if (GoalReachable(reach)) return NotStuck(verdict, "goal reachable", reach);

                // Boxes: a box in reach (or one that an action may move, i.e. in a volatile room) can be stacked under any
                // opening and dropped on any plate.
                bool boxInReach = false;
                foreach (string boxRoom in world.BoxRooms)
                    if (boxRoom == null || !world.Rooms.ContainsKey(boxRoom) || reach.Contains(boxRoom)) boxInReach = true;

                HashSet<string> volatileRooms = VolatileRooms(world, byRoom, reach, boxInReach);
                if (!boxInReach)
                    foreach (string boxRoom in world.BoxRooms)
                        if (volatileRooms.Contains(boxRoom)) boxInReach = true;
                if (boxInReach) volatileRooms.UnionWith(reach);

                HashSet<string> lit = LitRooms(world, byRoom, reach, volatileRooms, out bool lightUnbounded, out string why);
                if (why != null) return NotStuck(verdict, why, reach);
                // Only the current light is traced. In a night level the other light could reach a sensor.
                lightUnbounded |= world.HasNight;

                bool PossiblyActive(StuckPowerSource source) =>
                    source.Active || source.AssumeLatched
                    || (source.IsPlate ? boxInReach || reach.Contains(source.RoomId) : lightUnbounded || lit.Contains(source.RoomId));
                bool PossiblyPowered(StuckSocket s)
                {
                    if (s.Powered) return true;
                    if (!s.PowerControlled || !sources.TryGetValue(s.Id, out List<StuckPowerSource> list)) return false;
                    foreach (StuckPowerSource source in list)
                        if (PossiblyActive(source)) return true;
                    return false;
                }

                var next = new HashSet<string> { world.PlayerRoom };
                var queue = new Queue<string>();
                queue.Enqueue(world.PlayerRoom);
                while (queue.Count > 0)
                {
                    string roomId = queue.Dequeue();
                    StuckRoom room = world.Rooms[roomId];
                    foreach (StuckSocket s in byRoom[roomId])
                    {
                        if (s.LightOnly) continue;
                        if (!(s.Departable || room.Rotatable || room.Scalable || room.HasFigureBridge || boxInReach)) continue;
                        foreach (StuckSocket to in Exits(world, s, PossiblyPowered, reach))
                            if (next.Add(to.RoomId)) queue.Enqueue(to.RoomId);
                    }
                }
                next.UnionWith(reach);
                verdict.LitRooms = lit;
                verdict.VolatileRooms = volatileRooms;
                verdict.LightUnbounded = lightUnbounded;
                if (next.SetEquals(reach))
                {
                    verdict.Reachable = reach;
                    if (GoalReachable(reach)) return NotStuck(verdict, "goal reachable", reach);
                    verdict.Stuck = true;
                    verdict.Reason = "goal unreachable from " + string.Join(", ", Sorted(reach));
                    return verdict;
                }
                reach = next;
            }
            return NotStuck(verdict, "no fixed point", reach);
        }

        static StuckVerdict NotStuck(StuckVerdict verdict, string reason, HashSet<string> reach = null)
        {
            verdict.Stuck = false;
            verdict.Reason = reason;
            if (reach != null) verdict.Reachable = reach;
            return verdict;
        }

        static List<string> Sorted(IEnumerable<string> ids)
        {
            var list = new List<string>(ids);
            list.Sort(System.StringComparer.Ordinal);
            return list;
        }

        /// <summary>Ch5: the socket's room scales and is reachable, so the player may resize it to open a size lock.</summary>
        static bool CanRescale(StuckWorld world, StuckSocket s, HashSet<string> reach) =>
            s.RoomId != null && reach.Contains(s.RoomId) && world.Rooms.TryGetValue(s.RoomId, out StuckRoom room) && room.Scalable;

        static bool Compatible(StuckSocket a, StuckSocket b) =>
            a != b && a.Kind == SocketKind.Reconfigurable && b.Kind == SocketKind.Reconfigurable
            && a.Enabled && b.Enabled && a.Type == b.Type;

        static bool Discoverable(StuckWorld world, StuckSocket target, HashSet<string> reach)
        {
            if (target.Discovered || target.Concealed || world.DiscoveryUnbounded || reach.Contains(target.RoomId)) return true;
            return target.DiscoveryRooms.Overlaps(reach);
        }

        /// <summary>Where the player may arrive by leaving through <paramref name="s"/> (its room is reachable).</summary>
        static IEnumerable<StuckSocket> Exits(StuckWorld world, StuckSocket s, System.Func<StuckSocket, bool> powered,
            HashSet<string> reach)
        {
            if (s.Kind == SocketKind.Cut)
            {
                // Opened or not: the player stands in its room and can cut it (from either side). A real opening.
                if (s.CutPartner != null && world.Sockets.TryGetValue(s.CutPartner, out StuckSocket other)) yield return other;
                yield break;
            }
            if (s.Partner != null && world.Sockets.TryGetValue(s.Partner, out StuckSocket partner) && powered(s) && powered(partner)
                && (!s.SizeLocked || CanRescale(world, s, reach) || CanRescale(world, partner, reach)))
                yield return partner;
            if (s.Kind == SocketKind.Reconfigurable)
            {
                if (!s.Enabled || !powered(s)) yield break;
                foreach (StuckSocket t in world.Sockets.Values)
                    if (Compatible(s, t) && powered(t) && Discoverable(world, t, reach)) yield return t;
            }
            else if (s.Kind == SocketKind.Fold)
            {
                foreach (StuckSocket t in world.Sockets.Values)
                    if (t != s && t.Kind == SocketKind.Fold && Discoverable(world, t, reach)) yield return t;
            }
            else if (s.Kind == SocketKind.Stage) // Ch7: the prompt book may link it to any Stage door (upper estimate)
            {
                if (!powered(s)) yield break;
                foreach (StuckSocket t in world.Sockets.Values)
                    if (t != s && t.Kind == SocketKind.Stage && powered(t)) yield return t;
            }
        }

        /// <summary>Links <paramref name="s"/> may have now or after an action taken from a reachable room (power aside).</summary>
        static IEnumerable<StuckSocket> PossiblePartners(StuckWorld world, StuckSocket s, HashSet<string> reach, bool foldInReach)
        {
            if (s.Partner != null && world.Sockets.TryGetValue(s.Partner, out StuckSocket partner)) yield return partner;
            bool here = reach.Contains(s.RoomId);
            switch (s.Kind)
            {
                case SocketKind.Cut:
                    if (!s.IsCut && s.CutPartner != null && world.Sockets.TryGetValue(s.CutPartner, out StuckSocket other)
                        && (here || reach.Contains(other.RoomId))) yield return other;
                    break;
                case SocketKind.Reconfigurable:
                    foreach (StuckSocket t in world.Sockets.Values)
                        if (Compatible(s, t) && (here || reach.Contains(t.RoomId))) yield return t;
                    break;
                case SocketKind.Stage: // Ch7: any Stage door, whatever the prompt book holds now (upper estimate)
                    foreach (StuckSocket t in world.Sockets.Values)
                        if (t != s && t.Kind == SocketKind.Stage) yield return t;
                    break;
                case SocketKind.Fold:
                    if (!foldInReach) break;
                    foreach (StuckSocket t in world.Sockets.Values)
                        if (t != s && t.Kind == SocketKind.Fold && (here || reach.Contains(t.RoomId))) yield return t;
                    break;
            }
        }

        static bool FoldInReach(StuckWorld world, Dictionary<string, List<StuckSocket>> byRoom, HashSet<string> reach)
        {
            foreach (string id in reach)
                foreach (StuckSocket s in byRoom[id])
                    if (s.Kind == SocketKind.Fold) return true;
            return false;
        }

        /// <summary>Rooms whose state an action taken from <paramref name="reach"/> may change.</summary>
        static HashSet<string> VolatileRooms(StuckWorld world, Dictionary<string, List<StuckSocket>> byRoom,
            HashSet<string> reach, bool boxInReach)
        {
            var rooms = new HashSet<string>();
            bool foldInReach = FoldInReach(world, byRoom, reach);
            void Changeable(StuckSocket s)
            {
                if (s == null) return;
                rooms.Add(s.RoomId);
                // Its old partner loses the link (replace semantics, fold eviction).
                if (s.Partner != null && world.Sockets.TryGetValue(s.Partner, out StuckSocket old)) rooms.Add(old.RoomId);
            }
            // Ch6 §1.4: ice may melt at any time (upper estimate) and opens whatever it blocked.
            foreach (StuckRoom room in world.Rooms.Values)
                if (room.HasFrozenIce) rooms.Add(room.Id);
            // Issue #74: a box circling an ice loop can always be re-routed out of it, so its room is volatile
            // (which in turn makes the box usable, like any box in a volatile room).
            foreach (string id in world.LoopBoxRooms)
                if (world.Rooms.ContainsKey(id)) rooms.Add(id);
            // Ch5: revealing a concealed socket may happen at any time (upper estimate), and changes where light goes.
            foreach (StuckSocket s in world.Sockets.Values)
                if (s.Concealed) Changeable(s);
            foreach (string id in reach)
            {
                if (world.Rooms[id].Rotatable) rooms.Add(id);
                if (boxInReach) rooms.Add(id);
                if (world.Rooms[id].Scalable)
                {
                    // Ch5: resizing opens / closes the size locks of every link of the room.
                    rooms.Add(id);
                    foreach (StuckSocket s in byRoom[id]) Changeable(s);
                }
                foreach (StuckSocket s in byRoom[id])
                {
                    if (s.Kind == SocketKind.Reconfigurable && s.Enabled)
                    {
                        Changeable(s);
                        foreach (StuckSocket t in world.Sockets.Values)
                            if (Compatible(s, t)) Changeable(t);
                    }
                    else if (s.Kind == SocketKind.Cut && !s.IsCut)
                    {
                        Changeable(s);
                        if (s.CutPartner != null && world.Sockets.TryGetValue(s.CutPartner, out StuckSocket other)) Changeable(other);
                    }
                }
            }
            if (foldInReach)
                foreach (StuckSocket s in world.Sockets.Values)
                    if (s.Kind == SocketKind.Fold) Changeable(s);
            foreach (StuckSocket s in world.Sockets.Values) // Ch7: a cue may relink any Stage door at any time
                if (s.Kind == SocketKind.Stage) Changeable(s);
            return rooms;
        }

        /// <summary>
        /// Rooms that light may fill once the player acts. <paramref name="unbounded"/>: a lit room has a skylight or
        /// window, so light may leave into the world and reach anything. <paramref name="why"/> non-null = cannot judge.
        /// </summary>
        static HashSet<string> LitRooms(StuckWorld world, Dictionary<string, List<StuckSocket>> byRoom, HashSet<string> reach,
            HashSet<string> volatileRooms, out bool unbounded, out string why)
        {
            unbounded = false;
            why = null;
            var lit = new HashSet<string>();
            foreach (string id in reach)
                if (world.Rooms[id].Rotatable && world.Rooms[id].HasApertures) lit.Add(id);
            foreach (IReadOnlyList<string> trace in world.Traces)
                foreach (string roomId in trace)
                {
                    if (roomId == null) continue;
                    if (!world.Rooms.ContainsKey(roomId)) { why = $"beam through unknown room {roomId}"; return lit; }
                    if (!volatileRooms.Contains(roomId)) continue;
                    lit.Add(roomId); // from here on the beam may go anywhere the room's links take it
                    break;
                }
            bool foldInReach = FoldInReach(world, byRoom, reach);
            var queue = new Queue<string>(lit);
            while (queue.Count > 0)
            {
                string roomId = queue.Dequeue();
                if (world.Rooms[roomId].ExteriorOpenings > 0) unbounded = true;
                foreach (StuckSocket s in byRoom[roomId])
                    foreach (StuckSocket to in PossiblePartners(world, s, reach, foldInReach))
                        if (lit.Add(to.RoomId)) queue.Enqueue(to.RoomId);
            }
            return lit;
        }
    }
}
