using System;
using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>
    /// Ch6 phase 2 (<c>Ch6_Phase2_Systems_Contract.md</c>): level-level <c>acts</c> (§1, the time of the night as acts
    /// with a start table each), <c>sideQuests</c> (§3, eggs) and the goal's <c>outro</c> (§4, walk down). Missing = none,
    /// so every older level parses, validates and generates as before.
    /// </summary>
    public partial class LevelLayout
    {
        /// <summary>§1.1: the acts in order; act 0 is the level JSON itself.</summary>
        public List<ActLayout> acts = new List<ActLayout>();
        /// <summary>§3.1: side quests, each with an egg (a stable save id).</summary>
        public List<SideQuestLayout> sideQuests = new List<SideQuestLayout>();
        /// <summary>
        /// Issue #73: authored box dead ends. A box at rest inside one can never be pushed out (proved by a robot test),
        /// so the stuck hint fires (<c>StuckSolver</c>, <see cref="StuckWorld.LostBoxes"/>).
        /// </summary>
        public List<BoxTrapLayout> boxTraps = new List<BoxTrapLayout>();

        public bool HasActs => acts != null && acts.Count > 0;
        public bool HasSideQuests => sideQuests != null && sideQuests.Count > 0;
        public bool HasBoxTraps => boxTraps != null && boxTraps.Count > 0;

        /// <summary>Index of act <paramref name="id"/>; empty / null = 0 (older saves); -1 = unknown.</summary>
        public int ActIndex(string id)
        {
            if (string.IsNullOrEmpty(id)) return 0;
            if (acts == null) return -1;
            return acts.FindIndex(a => a != null && a.id == id);
        }

        /// <summary>The act a checkpoint is valid in: its <c>act</c>, or every act when it has none.</summary>
        public static bool CheckpointInAct(CheckpointLayout checkpoint, string actId) =>
            checkpoint != null && (string.IsNullOrEmpty(checkpoint.act) || checkpoint.act == actId);

        /// <summary>
        /// §1.2: the first checkpoint of <paramref name="zoneId"/> valid in <paramref name="actId"/> (the zone-reset
        /// landing spot in that act), or null.
        /// </summary>
        public CheckpointLayout FirstCheckpoint(string zoneId, string actId)
        {
            ZoneLayout zone = Zone(zoneId);
            if (zone?.checkpoints == null) return null;
            foreach (CheckpointLayout c in zone.checkpoints)
                if (CheckpointInAct(c, actId)) return c;
            return null;
        }

        /// <summary>§1.2: the act's start checkpoint (its first checkpoint, any zone, in zone order), or null.</summary>
        public CheckpointLayout ActStartCheckpoint(string actId)
        {
            if (zones == null) return null;
            foreach (ZoneLayout zone in zones)
                if (zone?.checkpoints != null)
                    foreach (CheckpointLayout c in zone.checkpoints)
                        if (c != null && c.act == actId) return c;
            return null;
        }

        /// <summary>
        /// §1.1: the connections act <paramref name="index"/> starts with: the act's own list, or the level's
        /// <see cref="connections"/> for act 0 and acts that do not write one.
        /// </summary>
        public List<ConnectionLayout> ActConnections(int index)
        {
            ActLayout act = HasActs && index > 0 && index < acts.Count ? acts[index] : null;
            return act != null && act.HasConnections ? act.connections : connections;
        }

        /// <summary>§3.1: the side quest <paramref name="id"/>, or null.</summary>
        public SideQuestLayout SideQuest(string id) => sideQuests?.Find(q => q != null && q.id == id);

        /// <summary>§1.2 / §3.1 / §4: acts, side quests and the walk-down outro.</summary>
        void ValidateActs(Dictionary<string, (RoomLayout room, DoorLayout door)> sockets)
        {
            if (goal != null && !string.IsNullOrEmpty(goal.outro) && !GoalLayout.IsKnownOutro(goal.outro))
                throw new FormatException($"Goal '{goal.id}' has unknown outro '{goal.outro}' (walk).");
            if (HasActs) ValidateActIds();
            if (zones != null)
                foreach (ZoneLayout zone in zones)
                    if (zone?.checkpoints != null)
                        foreach (CheckpointLayout c in zone.checkpoints)
                            if (c != null && !string.IsNullOrEmpty(c.act) && ActIndex(c.act) < 0)
                                throw new FormatException($"Checkpoint '{c.id}' in zone '{zone.id}' names unknown act '{c.act}'.");
            if (HasActs) ValidateActList(sockets);
            if (HasSideQuests) ValidateSideQuests();
            if (HasBoxTraps) ValidateBoxTraps();
        }

        /// <summary>Issue #73: ids unique, each box inside a fixed room (the same rule as a side quest's egg).</summary>
        void ValidateBoxTraps()
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (BoxTrapLayout trap in boxTraps)
            {
                if (trap == null || string.IsNullOrEmpty(trap.id))
                    throw new FormatException("A box trap is missing 'id'.");
                if (!ids.Add(trap.id))
                    throw new FormatException($"Duplicate box trap id '{trap.id}'.");
                ValidateQuestBox(trap, $"Box trap '{trap.id}'", requireSize: true);
            }
        }

        /// <summary>Act ids first (checkpoints and side quests name them).</summary>
        void ValidateActIds()
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < acts.Count; i++)
            {
                ActLayout act = acts[i];
                if (act == null || string.IsNullOrEmpty(act.id))
                    throw new FormatException($"Act #{i} is missing 'id'.");
                if (!IsActId(act.id))
                    throw new FormatException($"Act '{act.id}': id must be lowercase letters and digits.");
                if (!ids.Add(act.id))
                    throw new FormatException($"Duplicate act id '{act.id}'.");
            }
        }

        void ValidateActList(Dictionary<string, (RoomLayout room, DoorLayout door)> sockets)
        {
            if (!HasZones)
                throw new FormatException("Level has 'acts' but no 'zones'; acts need checkpoints.");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var vias = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < acts.Count; i++)
            {
                ActLayout act = acts[i];
                if (act == null || string.IsNullOrEmpty(act.id))
                    throw new FormatException($"Act #{i} is missing 'id'.");
                string label = $"Act '{act.id}'";
                if (!IsActId(act.id))
                    throw new FormatException($"{label}: id must be lowercase letters and digits.");
                if (!ids.Add(act.id))
                    throw new FormatException($"Duplicate act id '{act.id}'.");
                if (string.IsNullOrEmpty(act.nameKey))
                    throw new FormatException($"{label} is missing 'nameKey'.");
                if (i == 0)
                {
                    if (!string.IsNullOrEmpty(act.startVia) || act.HasTable)
                        throw new FormatException($"{label} is the first act: it starts with the level itself, so it takes no " +
                                                  "'startVia', 'connections', 'sockets', 'bodies', 'valves', 'inlets', 'frozen', " +
                                                  "'items', 'platforms' or 'spots'.");
                }
                else
                {
                    if (string.IsNullOrEmpty(act.startVia))
                        throw new FormatException($"{label} is missing 'startVia'.");
                    if (!sockets.ContainsKey(act.startVia))
                        throw new FormatException($"{label}: startVia names unknown socket '{act.startVia}'.");
                    if (!vias.Add(act.startVia))
                        throw new FormatException($"{label}: socket '{act.startVia}' already starts another act.");
                    ValidateActTable(act, label, sockets);
                }

                CheckpointLayout start = ActStartCheckpoint(act.id);
                if (start == null)
                    throw new FormatException($"{label} has no checkpoint with \"act\": \"{act.id}\"; every act needs a start checkpoint.");
                if (i > 0 && sockets[act.startVia].room.roomId != start.roomId)
                    throw new FormatException(
                        $"{label}: its start checkpoint '{start.id}' is in room '{start.roomId}', not in room " +
                        $"'{sockets[act.startVia].room.roomId}' of startVia '{act.startVia}'.");
            }
        }

        void ValidateActTable(ActLayout act, string label, Dictionary<string, (RoomLayout room, DoorLayout door)> sockets)
        {
            if (act.HasConnections)
            {
                var linked = new HashSet<string>(StringComparer.Ordinal);
                foreach (ConnectionLayout c in act.connections)
                {
                    if (c == null || string.IsNullOrEmpty(c.a) || string.IsNullOrEmpty(c.b))
                        throw new FormatException($"{label} has a connection without 'a' / 'b'.");
                    foreach (string s in new[] { c.a, c.b })
                    {
                        if (!sockets.ContainsKey(s))
                            throw new FormatException($"{label}: connection {c.a}↔{c.b} names unknown socket '{s}'.");
                        if (!linked.Add(s))
                            throw new FormatException($"{label}: socket '{s}' is in more than one connection.");
                    }
                    if (c.a == c.b)
                        throw new FormatException($"{label}: connection {c.a}↔{c.b} joins a socket to itself.");
                }
            }
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (ActSocketLayout s in act.sockets ?? new List<ActSocketLayout>())
            {
                if (s == null || string.IsNullOrEmpty(s.id))
                    throw new FormatException($"{label} has a socket entry without 'id'.");
                if (!sockets.ContainsKey(s.id))
                    throw new FormatException($"{label}: sockets names unknown socket '{s.id}'.");
                if (!seen.Add(s.id))
                    throw new FormatException($"{label}: socket '{s.id}' is listed twice.");
                if (s.enabled == null && s.powered == null && s.discovered == null && s.revealed == null)
                    throw new FormatException($"{label}: socket '{s.id}' sets none of enabled / powered / discovered / revealed.");
                if (s.discovered == true)
                    throw new FormatException($"{label}: socket '{s.id}' may only set discovered to false.");
                if (s.revealed != null)
                {
                    // Ch7 stage machinery §5: a concealed door (cue-revealed); an anamorph figure owns its own door's look
                    if (!sockets[s.id].door.concealed)
                        throw new FormatException($"{label}: socket '{s.id}' sets revealed but is not a concealed door (\"concealed\": true).");
                    if (figures != null && figures.Exists(f => f != null && f.IsDoor && f.socket == s.id))
                        throw new FormatException($"{label}: socket '{s.id}' is revealed by an anamorph figure; an act cannot set its revealed.");
                }
            }
            ValidateActStage(act, label);
            seen.Clear();
            foreach (ActBodyLayout b in act.bodies ?? new List<ActBodyLayout>())
            {
                if (b == null || string.IsNullOrEmpty(b.id))
                    throw new FormatException($"{label} has a body entry without 'id'.");
                ObjectLayout obj = objects?.Find(o => o != null && o.id == b.id);
                if (obj == null)
                    throw new FormatException($"{label}: bodies names unknown object '{b.id}'.");
                if (!seen.Add(b.id))
                    throw new FormatException($"{label}: body '{b.id}' is listed twice.");
                var moved = new ObjectLayout { id = obj.id, type = obj.type, roomId = b.roomId, position = b.position, size = obj.size };
                try { moved.Validate(this); }
                catch (FormatException e) { throw new FormatException($"{label}: {e.Message}", e); }
            }
            seen.Clear();
            var frozen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string pool in act.frozen ?? new List<string>())
            {
                if (FindPool(pool).pool == null)
                    throw new FormatException($"{label}: frozen names unknown pool '{pool}'.");
                if (!frozen.Add(pool))
                    throw new FormatException($"{label}: pool '{pool}' is frozen twice.");
            }
            foreach (ActValveLayout v in act.valves ?? new List<ActValveLayout>())
            {
                if (v == null || string.IsNullOrEmpty(v.id))
                    throw new FormatException($"{label} has a valve entry without 'id'.");
                PoolValveLayout valve = FindPoolValve(v.id).valve;
                if (valve == null)
                    throw new FormatException($"{label}: valves names unknown valve '{v.id}'.");
                if (!seen.Add(v.id))
                    throw new FormatException($"{label}: valve '{v.id}' is listed twice.");
                if (!string.IsNullOrEmpty(v.full) && (valve.pools == null || !valve.pools.Contains(v.full)))
                    throw new FormatException($"{label}: valve '{v.id}' full names '{v.full}', which is not one of its pools.");
            }
            // §2: a frozen pool's valve cannot turn in that act.
            foreach (string pool in frozen)
                foreach (RoomLayout room in rooms)
                    foreach (PoolValveLayout valve in room.poolValves ?? new List<PoolValveLayout>())
                        if (valve.pools != null && valve.pools.Contains(pool)
                            && !(act.valves ?? new List<ActValveLayout>()).Exists(v => v.id == valve.id && v.locked))
                            throw new FormatException(
                                $"{label}: pool '{pool}' is frozen, so its valve '{valve.id}' must be \"locked\": true in this act.");
            seen.Clear();
            foreach (ActInletLayout n in act.inlets ?? new List<ActInletLayout>())
            {
                if (n == null || string.IsNullOrEmpty(n.id))
                    throw new FormatException($"{label} has an inlet entry without 'id'.");
                if (FindPoolInlet(n.id).inlet == null)
                    throw new FormatException($"{label}: inlets names unknown inlet '{n.id}'.");
                if (!seen.Add(n.id))
                    throw new FormatException($"{label}: inlet '{n.id}' is listed twice.");
            }
        }

        /// <summary>
        /// Ch7 stage machinery §5: the act's <c>items</c> (each names an item and a slot that takes it; with the level's
        /// slots for the items it does not name, no slot holds two), <c>platforms</c> (a stop of a platform nothing else
        /// drives) and <c>spots</c> (an aim id of the spot).
        /// </summary>
        void ValidateActStage(ActLayout act, string label)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var slotOf = new Dictionary<string, string>(StringComparer.Ordinal); // item → its slot at this act's start
            foreach (RoomLayout room in rooms)
                foreach (ItemLayout i in room?.items ?? new List<ItemLayout>())
                    if (!string.IsNullOrEmpty(i?.id)) slotOf[i.id] = i.slot ?? "";
            foreach (ActItemLayout a in act.items ?? new List<ActItemLayout>())
            {
                if (a == null || string.IsNullOrEmpty(a.id))
                    throw new FormatException($"{label} has an item entry without 'id'.");
                ItemLayout item = FindItem(a.id).item;
                if (item == null)
                    throw new FormatException($"{label}: items names unknown item '{a.id}'.");
                if (item.keep)
                    throw new FormatException($"{label}: item '{a.id}' keeps its place across acts (\"keep\": true); an act cannot place it.");
                if (!seen.Add(a.id))
                    throw new FormatException($"{label}: item '{a.id}' is listed twice.");
                if (string.IsNullOrEmpty(a.slot))
                    throw new FormatException($"{label}: item '{a.id}' is missing 'slot' (an act item always starts in a slot).");
                ItemSlotLayout slot = FindItemSlot(a.slot).slot;
                if (slot == null)
                    throw new FormatException($"{label}: item '{a.id}' names unknown item slot '{a.slot}'.");
                if (!slot.Accepts(item.kind, item.code))
                    throw new FormatException($"{label}: item '{a.id}': slot '{a.slot}' does not take it ({slot.AcceptsText}).");
                slotOf[a.id] = a.slot;
            }
            var holder = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var pair in slotOf)
            {
                if (string.IsNullOrEmpty(pair.Value)) continue;
                if (holder.TryGetValue(pair.Value, out string other))
                {
                    string named = act.Item(pair.Key) != null ? pair.Key : other, kept = named == pair.Key ? other : pair.Key;
                    throw new FormatException($"{label}: item '{named}' starts in slot '{pair.Value}', which item '{kept}' also starts in this act.");
                }
                holder[pair.Value] = pair.Key;
            }
            // a kept item must always have its spare free at an act start
            foreach (RoomLayout room in rooms)
                foreach (ItemLayout i in room?.items ?? new List<ItemLayout>())
                {
                    if (i == null || !i.keep || string.IsNullOrEmpty(i.spare) || i.spare == i.slot) continue;
                    foreach (ActItemLayout a in act.items ?? new List<ActItemLayout>())
                        if (a?.slot == i.spare)
                            throw new FormatException($"{label}: item '{a.id}' starts in slot '{a.slot}', the spare of kept item '{i.id}'.");
                }
            seen.Clear();
            foreach (ActPlatformLayout a in act.platforms ?? new List<ActPlatformLayout>())
            {
                if (a == null || string.IsNullOrEmpty(a.id))
                    throw new FormatException($"{label} has a platform entry without 'id'.");
                (RoomLayout room, PlatformLayout p) = FindPlatform(a.id);
                if (p == null)
                    throw new FormatException($"{label}: platforms names unknown platform '{a.id}'.");
                if (!seen.Add(a.id))
                    throw new FormatException($"{label}: platform '{a.id}' is listed twice.");
                int stops = p.stops?.Count ?? 0;
                if (a.stop < 0 || a.stop >= stops)
                    throw new FormatException($"{label}: platform '{a.id}' stop {a.stop} (it has {stops} stops).");
                // a driven platform goes where its driver says every frame: an act start there would not hold
                if (!string.IsNullOrEmpty(p.drivenBy))
                    throw new FormatException($"{label}: platform '{a.id}' is drivenBy '{p.drivenBy}'; an act cannot set its stop.");
                foreach (SnowBucketLayout bucket in room.snowBuckets ?? new List<SnowBucketLayout>())
                    if (bucket != null && bucket.platform == a.id)
                        throw new FormatException($"{label}: platform '{a.id}' hangs on bucket '{bucket.id}'; an act cannot set its stop.");
                foreach (PoolLayout pool in room.pools ?? new List<PoolLayout>())
                    if (pool?.floats != null && pool.floats.Contains(a.id))
                        throw new FormatException($"{label}: platform '{a.id}' floats in pool '{pool.id}'; an act cannot set its stop (use valves).");
            }
            seen.Clear();
            foreach (ActSpotLayout a in act.spots ?? new List<ActSpotLayout>())
            {
                if (a == null || string.IsNullOrEmpty(a.id))
                    throw new FormatException($"{label} has a spot entry without 'id'.");
                FollowSpotLayout spot = FindFollowSpot(a.id).spot;
                if (spot == null)
                    throw new FormatException($"{label}: spots names unknown follow spot '{a.id}'.");
                if (!seen.Add(a.id))
                    throw new FormatException($"{label}: spot '{a.id}' is listed twice.");
                if (string.IsNullOrEmpty(a.aim))
                    throw new FormatException($"{label}: spot '{a.id}' is missing 'aim'.");
                if (ActSpotAimIndex(a) < 0)
                    throw new FormatException($"{label}: spot '{a.id}' names unknown aim '{a.aim}'.");
            }
        }

        /// <summary>Ch7 §5: the index of an act spot entry's aim in its follow spot (-1 = unknown spot or aim).</summary>
        public int ActSpotAimIndex(ActSpotLayout entry)
        {
            FollowSpotLayout spot = entry != null ? FindFollowSpot(entry.id).spot : null;
            return spot?.aims == null ? -1 : spot.aims.FindIndex(x => x != null && x.id == entry.aim);
        }

        void ValidateSideQuests()
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var zonesUsed = new HashSet<string>(StringComparer.Ordinal);
            foreach (SideQuestLayout q in sideQuests)
            {
                if (q == null || string.IsNullOrEmpty(q.id))
                    throw new FormatException("A side quest is missing 'id'.");
                string label = $"Side quest '{q.id}'";
                if (!ids.Add(q.id))
                    throw new FormatException($"Duplicate side quest id '{q.id}'.");
                if (!SideQuestLayout.IsEggId(q.id))
                    throw new FormatException($"{label}: id must look like 'c<chapter>.side.<name>' (dot-separated names using lowercase letters and digits).");
                if (string.IsNullOrEmpty(q.nameKey))
                    throw new FormatException($"{label} is missing 'nameKey'.");
                if (HasActs ? ActIndex(q.act) < 0 || string.IsNullOrEmpty(q.act) : !string.IsNullOrEmpty(q.act))
                    throw new FormatException(HasActs ? $"{label} names unknown act '{q.act}'." : $"{label} names act '{q.act}' but the level has no acts.");
                bool zoned = !string.IsNullOrEmpty(q.zone);
                if (zoned && Zone(q.zone) == null)
                    throw new FormatException($"{label} names unknown zone '{q.zone}'.");
                if (zoned && !zonesUsed.Add(q.zone))
                    throw new FormatException($"{label}: zone '{q.zone}' already belongs to another side quest.");
                int forms = (q.HasEggBox ? 1 : 0) + (string.IsNullOrEmpty(q.eggSlot) ? 0 : 1) + (string.IsNullOrEmpty(q.eggItem) ? 0 : 1);
                if (forms == 0)
                    throw new FormatException($"{label} is missing 'egg' (or 'eggSlot' / 'eggItem').");
                if (forms > 1)
                    throw new FormatException($"{label} has more than one of 'egg', 'eggSlot' and 'eggItem'.");
                if (q.HasEggBox)
                {
                    ValidateQuestBox(q.egg, $"{label} egg", requireSize: true);
                    if (zoned && ZoneOf(q.egg.roomId) != q.zone)
                        throw new FormatException($"{label}: its egg is in room '{q.egg.roomId}', outside zone '{q.zone}'.");
                }
                if (!string.IsNullOrEmpty(q.eggSlot) && FindItemSlot(q.eggSlot).slot == null)
                    throw new FormatException($"{label}: eggSlot names unknown item slot '{q.eggSlot}'.");
                if (!string.IsNullOrEmpty(q.eggItem) && FindItem(q.eggItem).item == null)
                    throw new FormatException($"{label}: eggItem names unknown item '{q.eggItem}'.");
                foreach (string item in q.items ??= new List<string>())
                    if (FindItem(item).item == null)
                        throw new FormatException($"{label}: items names unknown item '{item}'.");
                foreach (string code in q.cues ??= new List<string>())
                    if (Cue(code) == null)
                        throw new FormatException($"{label}: cues names unknown cue '{code}'.");
                if (q.display != null && q.display.IsPresent) ValidateQuestBox(q.display, $"{label} display", requireSize: false);
            }
        }

        void ValidateQuestBox(RoomBoxLayout box, string label, bool requireSize)
        {
            RoomLayout room = Room(box.roomId);
            if (room == null)
                throw new FormatException($"{label} names unknown room '{box.roomId}'.");
            if (room.IsRotatable)
                throw new FormatException($"{label} is in rotatable room '{box.roomId}'; it needs a fixed room.");
            Vector3 c = box.center, sz = requireSize ? box.size : Vector3.zero;
            if (requireSize && (sz.x <= 0f || sz.y <= 0f || sz.z <= 0f))
                throw new FormatException($"{label} has non-positive size {sz}.");
            if (!InsideInterior(room, c.x - sz.x * 0.5f, c.x + sz.x * 0.5f, c.y, c.y + sz.y, c.z - sz.z * 0.5f, c.z + sz.z * 0.5f))
                throw new FormatException($"{label} must be inside room '{box.roomId}'.");
        }

        static bool IsActId(string id)
        {
            foreach (char ch in id)
                if (!(ch >= 'a' && ch <= 'z') && !(ch >= '0' && ch <= '9')) return false;
            return id.Length > 0;
        }
    }

    /// <summary>
    /// Issue #73: a box dead end, <c>{id, roomId, center, size}</c>; <c>center</c> is room-local, the bottom centre of the
    /// box (like the goal). A box whose centre rests inside it is lost.
    /// </summary>
    [Serializable]
    public class BoxTrapLayout : RoomBoxLayout
    {
        public string id;

        /// <summary>Is the room-local point <paramref name="local"/> inside?</summary>
        public bool Contains(Vector3 local) =>
            Mathf.Abs(local.x - center.x) <= size.x * 0.5f && Mathf.Abs(local.z - center.z) <= size.z * 0.5f
            && local.y >= center.y && local.y <= center.y + size.y;
    }

    /// <summary>Ch6 phase 2 §1.1: one act and (from the second act on) the table it starts with.</summary>
    [Serializable]
    public class ActLayout
    {
        public string id;
        /// <summary>UiText key of the act card title.</summary>
        public string nameKey;
        /// <summary>Arriving through this socket while the previous act is current starts this act.</summary>
        public string startVia;
        /// <summary>Every connection the act starts with (replaces the level's); empty = the level's.</summary>
        public List<ConnectionLayout> connections = new List<ConnectionLayout>();
        public List<ActSocketLayout> sockets = new List<ActSocketLayout>();
        public List<ActBodyLayout> bodies = new List<ActBodyLayout>();
        public List<ActValveLayout> valves = new List<ActValveLayout>();
        public List<ActInletLayout> inlets = new List<ActInletLayout>();
        /// <summary>§2: pools frozen at their current level for this act.</summary>
        public List<string> frozen = new List<string>();
        /// <summary>Ch7 stage machinery §5: the slot each named item starts the act in (the others: their level slot).</summary>
        public List<ActItemLayout> items = new List<ActItemLayout>();
        /// <summary>Ch7 §5: the stop each named platform starts the act on (the others: their <c>initialStop</c>).</summary>
        public List<ActPlatformLayout> platforms = new List<ActPlatformLayout>();
        /// <summary>Ch7 §5: the aim (an aim id) each named follow spot starts the act at (the others: their <c>initialAim</c>).</summary>
        public List<ActSpotLayout> spots = new List<ActSpotLayout>();

        public bool HasConnections => connections != null && connections.Count > 0;

        public bool HasTable => HasConnections || sockets?.Count > 0 || bodies?.Count > 0 || valves?.Count > 0
                                || inlets?.Count > 0 || frozen?.Count > 0
                                || items?.Count > 0 || platforms?.Count > 0 || spots?.Count > 0;

        public ActSocketLayout Socket(string id) => sockets?.Find(s => s != null && s.id == id);
        public ActBodyLayout Body(string id) => bodies?.Find(b => b != null && b.id == id);
        public ActValveLayout Valve(string id) => valves?.Find(v => v != null && v.id == id);
        public ActInletLayout Inlet(string id) => inlets?.Find(n => n != null && n.id == id);
        public bool IsFrozen(string poolId) => frozen != null && frozen.Contains(poolId);
        public ActItemLayout Item(string id) => items?.Find(i => i != null && i.id == id);
        public ActPlatformLayout Platform(string id) => platforms?.Find(p => p != null && p.id == id);
        public ActSpotLayout Spot(string id) => spots?.Find(s => s != null && s.id == id);
    }

    /// <summary>Ch7 stage machinery §5: an item's slot at the act start.</summary>
    [Serializable]
    public class ActItemLayout
    {
        public string id;
        public string slot;
    }

    /// <summary>Ch7 §5: a platform's stop (index into its <c>stops</c>) at the act start.</summary>
    [Serializable]
    public class ActPlatformLayout
    {
        public string id;
        public int stop;
    }

    /// <summary>Ch7 §5: a follow spot's aim (one of its aim ids) at the act start.</summary>
    [Serializable]
    public class ActSpotLayout
    {
        public string id;
        public string aim;
    }

    /// <summary>
    /// §1.1 a door override. JsonUtility has no nullable fields, so the optional flags are parsed by
    /// <see cref="LevelJsonKeys.ReadActSocketFlags"/> after <see cref="JsonUtility"/>: null = not written.
    /// </summary>
    [Serializable]
    public class ActSocketLayout
    {
        public string id;
        [NonSerialized] public bool? enabled;
        [NonSerialized] public bool? powered;
        [NonSerialized] public bool? discovered;
        /// <summary>Ch7 stage machinery §5: a concealed door revealed (true) or concealed (false) at the act start.</summary>
        [NonSerialized] public bool? revealed;
    }

    [Serializable]
    public class ActBodyLayout
    {
        public string id;
        public string roomId;
        /// <summary>Room-local bottom centre, like <see cref="ObjectLayout.position"/>.</summary>
        public Vector3 position;
        public float yaw;
    }

    [Serializable]
    public class ActValveLayout
    {
        public string id;
        /// <summary>The pool that is full when the act starts; empty = the valve's own <c>full</c>.</summary>
        public string full;
        /// <summary>The valve cannot be turned in this act.</summary>
        public bool locked;
    }

    [Serializable]
    public class ActInletLayout
    {
        public string id;
        public bool open;
    }

    /// <summary>§3.1: a side quest and its egg (a stable save id; never in the completion stats).</summary>
    [Serializable]
    public class SideQuestLayout
    {
        public string id;
        public string nameKey;
        /// <summary>The act it belongs to (required when the level has acts).</summary>
        public string act;
        /// <summary>Its own zone: entering any room of it = discovered. Optional (Ch7): no zone = never "discovered", no exit hint.</summary>
        public string zone;
        /// <summary>The pick-up box (room-local bottom centre + size). Exactly one of egg / eggSlot / eggItem.</summary>
        public RoomBoxLayout egg = new RoomBoxLayout();
        /// <summary>Ch7: found when this item slot holds an item (one it accepts).</summary>
        public string eggSlot;
        /// <summary>Ch7: found when this item is first in the player's hand.</summary>
        public string eggItem;
        /// <summary>Ch7: the items that belong to this quest only (solver <c>--forbid side</c>: the main line never needs them).</summary>
        public List<string> items = new List<string>();
        /// <summary>Ch7: the cue codes that belong to this quest only (same use).</summary>
        public List<string> cues = new List<string>();

        public bool HasEggBox => egg != null && egg.IsPresent;
        /// <summary>Optional: where the egg is shown at the ending once found (size unused).</summary>
        public RoomBoxLayout display = new RoomBoxLayout();

        /// <summary>A chapter prefix, <c>.side.</c>, and one or more lowercase alphanumeric name segments.</summary>
        public static bool IsEggId(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            string[] parts = id.Split('.');
            if (parts.Length < 3 || parts[1] != "side" || parts[0].Length < 2 || parts[0][0] != 'c') return false;
            for (int i = 1; i < parts[0].Length; i++) if (parts[0][i] < '0' || parts[0][i] > '9') return false;
            for (int i = 2; i < parts.Length; i++)
            {
                if (parts[i].Length == 0) return false;
                foreach (char ch in parts[i])
                    if (!(ch >= 'a' && ch <= 'z') && !(ch >= '0' && ch <= '9')) return false;
            }
            return true;
        }
    }
}
