using System;
using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Rooms
{
    // Serializable level description loaded from Assets/_Project/Data/Levels/*.json via JsonUtility.
    // Field names are the JSON keys; keep them camelCase and stable.

    [Serializable]
    public partial class LevelLayout
    {
        public string levelId;
        public SpawnPoint playerSpawn = new SpawnPoint();
        public List<RoomLayout> rooms = new List<RoomLayout>();
        public List<InteractableLayout> interactables = new List<InteractableLayout>();
        /// <summary>Initial DoorConnections (GDD 7.6). Sockets not listed start sealed.</summary>
        public List<ConnectionLayout> connections = new List<ConnectionLayout>();
        public int maxActiveFolds = 1;
        public List<ConnectionLayout> cuts = new List<ConnectionLayout>();
        public SunLayout sun = new SunLayout();
        /// <summary>Completion trigger (GDD 3.7: the puzzle checks the goal state, not the steps). Optional.</summary>
        public GoalLayout goal = new GoalLayout();
        /// <summary>Flat greybox signs (environment cues, GDD 4.2).</summary>
        public List<SignLayout> signs = new List<SignLayout>();
        /// <summary>
        /// SYS-02: which verbs this level allows. Missing = all enabled (existing levels unchanged). Disabled verbs
        /// show a lock icon when pressed.
        /// </summary>
        public LevelAbilities abilities = new LevelAbilities();
        /// <summary>SYS-02 first-time HUD hints. Empty / missing = <see cref="LevelHint.Defaults"/>.</summary>
        public List<LevelHint> hints = new List<LevelHint>();
        /// <summary>SYS-10 movable objects (S7B Phase 1: data + validation only; Phase 2 spawns them).</summary>
        public List<ObjectLayout> objects = new List<ObjectLayout>();
        /// <summary>
        /// Ch2 §1: boxes may go through connected doors (and doors may use <see cref="DoorLayout.passes"/> /
        /// <see cref="DoorLayout.maxObjectSize"/>). Default false = SYS-15: membranes are always solid to objects.
        /// </summary>
        public bool objectTraversal;
        /// <summary>
        /// Impossible_Spaces_v0.1 Q5 (user 2026-12-02): fixed doors' nameplates show only the door name, no "→ target"
        /// line, so the moment is not given away. Red / fold / cut doors keep their link line. Default false = every
        /// nameplate shows its link (unchanged).
        /// </summary>
        public bool hideFixedDoorLinks;
        /// <summary>
        /// Ch4 §0: puzzle-state zones. Missing / empty = one implicit zone, exactly the pre-chapter-4 behaviour (no
        /// zone validation, level-wide <see cref="maxActiveFolds"/>).
        /// </summary>
        public List<ZoneLayout> zones = new List<ZoneLayout>();
        /// <summary>Ch4 §4: bake the room visibility table for this level (data only until the culling step).</summary>
        public bool culling;
        /// <summary>
        /// Ch4 §5.1 progress lamps: a row of lamps (one per zone, JSON order) lit while the sunlight reaches that zone.
        /// Missing / empty = none. Requires <see cref="zones"/>.
        /// </summary>
        public List<ProgressLampLayout> progressLamps = new List<ProgressLampLayout>();

        public bool HasGoal => goal != null && !string.IsNullOrEmpty(goal.roomId);

        public static LevelLayout FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new ArgumentException("Level JSON is empty.");

            var layout = JsonUtility.FromJson<LevelLayout>(json);
            LevelJsonKeys.Check(json); // Ch5: unknown / duplicate keys in chapter 5 data (no-op for older levels)
            // Ch6 §3.3: standing doors forbid a sun in P1 (only parsed again for levels that have standing doors)
            layout.m_WritesSun = json.IndexOf("\"standingDoors\"", StringComparison.Ordinal) >= 0 && LevelJsonKeys.WritesRootKey(json, "sun");
            // Ch5 night §10 rule C: JsonUtility cannot tell an unwritten timeSwitch.requires from an empty one.
            if (layout.timeSwitch != null && LevelJsonKeys.TimeSwitchWritesRequires(json))
                (layout.timeSwitch.requires ??= new TimeSwitchRequiresLayout()).written = true;
            LevelJsonKeys.MarkLampPositions(json, layout); // Ch6 P2 §7.3: a lamp's position written or not
            LevelJsonKeys.ReadActSocketFlags(json, layout); // Ch6 phase 2 §1.1: unwritten door overrides stay null
            layout.Validate();
            return layout;
        }

        public void Validate()
        {
            try { ValidateContents(); }
            catch (FormatException e)
            {
                // name the level once: chapter 5 night / aperture messages already start with it (as check_ch5 prints them)
                string prefix = $"Level '{levelId}'";
                if (e.Message.StartsWith(prefix, StringComparison.Ordinal)) throw;
                throw new FormatException($"{prefix}: {e.Message}", e);
            }
        }

        void ValidateContents()
        {
            if (string.IsNullOrEmpty(levelId))
                throw new FormatException("Level is missing 'levelId'.");
            if (rooms == null || rooms.Count == 0)
                throw new FormatException($"Level '{levelId}' has no rooms.");

            var roomIds = new HashSet<string>();
            var socketIds = new HashSet<string>();
            var sockets = new Dictionary<string, (RoomLayout room, DoorLayout door)>();
            var apertureIds = new HashSet<string>();
            var standingIds = new HashSet<string>();
            foreach (var room in rooms)
            {
                try { room.Validate(); }
                catch (FormatException e) { throw new FormatException($"Room '{room.roomId}': {e.Message}", e); }
                if (!roomIds.Add(room.roomId))
                    throw new FormatException($"Duplicate roomId '{room.roomId}'.");
                foreach (var door in room.doors)
                {
                    if (!socketIds.Add(door.socketId))
                        throw new FormatException($"Duplicate socketId '{door.socketId}'.");
                    sockets.Add(door.socketId, (room, door));
                    if (!objectTraversal && (door.PassRule != DoorPasses.Both || door.maxObjectSize != 0f))
                        throw new FormatException(
                            $"Door '{door.socketId}' sets passes / maxObjectSize, which need \"objectTraversal\": true on the level.");
                }
                RegisterStandingFaces(room, socketIds, sockets, standingIds); // Ch6 §3.3: faces are ordinary sockets
                foreach (ApertureLayout aperture in room.apertures)
                    if (!apertureIds.Add(aperture.id))
                        throw new FormatException($"Duplicate aperture id '{aperture.id}'.");
            }

            if (maxActiveFolds < 1 || maxActiveFolds > 4)
                throw new FormatException($"maxActiveFolds {maxActiveFolds} must be in [1, 4].");
            sun ??= new SunLayout();
            if (sun.direction.sqrMagnitude == 0f) sun.direction = Vector3.down;
            if (Mathf.Abs(Vector3.Dot(sun.direction.normalized, Vector3.up)) < 0.2f)
                throw new FormatException("Sun direction must not be horizontal (|dot(direction, up)| must be >= 0.2).");
            // An exterior cell's only solid part is its ground slab: with gravity -Y it lies under every skylight and
            // cannot cut a line rising toward the sun, so SunOcclusion skips it. Other gravities are not supported.
            if (sun.occlusion)
                foreach (RoomLayout room in rooms)
                    if (room.IsExterior && room.GravityAxisDirection != Vector3.down)
                        throw new FormatException($"sun.occlusion supports exterior rooms only with gravity -Y ('{room.roomId}').");
            connections ??= new List<ConnectionLayout>();
            var connected = new HashSet<string>();
            int initialFolds = 0;
            foreach (var c in connections)
            {
                if (!socketIds.Contains(c.a) || !socketIds.Contains(c.b))
                    throw new FormatException($"Connection {c.a} <-> {c.b} names an unknown socket.");
                if (c.a == c.b)
                    throw new FormatException($"Connection {c.a} <-> {c.b} connects a socket to itself.");
                if (!connected.Add(c.a) || !connected.Add(c.b))
                    throw new FormatException($"Connection {c.a} <-> {c.b}: a socket can only have one connection.");
                DoorLayout a = sockets[c.a].door, b = sockets[c.b].door;
                if (a.IsCut || b.IsCut)
                    throw new FormatException($"Connection '{c.a}' <-> '{c.b}': Cut sockets cannot appear in connections.");
                if (c.open)
                    throw new FormatException($"Connection '{c.a}' <-> '{c.b}' sets 'open', which only cuts pairs use.");
                if (a.IsFold != b.IsFold)
                    throw new FormatException($"Connection '{c.a}' <-> '{c.b}': Fold sockets can only connect to Fold sockets.");
                if (a.IsStage != b.IsStage)
                    throw new FormatException($"Connection '{c.a}' <-> '{c.b}': Stage sockets can only connect to Stage sockets.");
                if (a.IsFold && !HasZones && ++initialFolds > maxActiveFolds)
                    throw new FormatException($"Connection '{c.a}' <-> '{c.b}': initial folds exceed maxActiveFolds {maxActiveFolds}.");
            }
            ValidateCuts(sockets);
            if (!HasZones)
                foreach (ConnectionLayout c in connections)
                    if (!string.IsNullOrEmpty(c.zone))
                        throw new FormatException($"Connection '{c.a}' <-> '{c.b}' sets 'zone', which only cuts pairs use.");

            // SYS-14: plates power sockets (cross-room allowed, SYS-35); ids must be unique — they name scene objects.
            var plateIds = new HashSet<string>();
            foreach (var room in rooms)
            {
                foreach (var fixture in room.fixtures)
                {
                    if (fixture.IsSensor)
                    {
                        fixture.powers ??= new List<string>();
                        ValidatePowerTargets(fixture.id, fixture.powers, sockets);
                    }
                    if (!fixture.HasPlate) continue;
                    if (!plateIds.Add(fixture.plate.id))
                        throw new FormatException($"Level '{levelId}' has duplicate plate id '{fixture.plate.id}'.");
                    fixture.plate.powers ??= new List<string>();
                    ValidatePowerTargets(fixture.plate.id, fixture.plate.powers, sockets);
                }
            }

            objects ??= new List<ObjectLayout>();
            var objectIds = new HashSet<string>();
            foreach (var obj in objects)
            {
                obj.Validate(this);
                if (!objectIds.Add(obj.id))
                    throw new FormatException($"Level '{levelId}' has duplicate object id '{obj.id}'.");
            }

            interactables ??= new List<InteractableLayout>();
            foreach (var item in interactables)
            {
                if (string.IsNullOrEmpty(item.id))
                    throw new FormatException("Interactable is missing 'id'.");
                if (item.type != InteractableLayout.DebugToggleType)
                    throw new FormatException($"Interactable '{item.id}' has unknown type '{item.type}'.");
            }

            if (HasGoal)
            {
                RoomLayout goalRoom = rooms.Find(r => r.roomId == goal.roomId);
                if (goalRoom == null)
                    throw new FormatException($"Goal names unknown room '{goal.roomId}'.");
                if (goalRoom.IsRotatable)
                    throw new FormatException($"Goal room '{goal.roomId}' must not be rotatable.");
                if (goal.size.x <= 0f || goal.size.y <= 0f || goal.size.z <= 0f)
                    throw new FormatException("Goal has non-positive size.");
            }

            if (HasZones) ValidateZones(sockets);
            ValidateProgressLamps();
            ValidateCh5(sockets);
            ValidateCh6(sockets); // Ch6 P0: hooks only (LevelLayoutCh6.cs)
            ValidateActs(sockets); // Ch6 phase 2 §1-§4 (LevelLayoutCh6Acts.cs)
            ValidateCarry(sockets); // Ch7 carry §3 (LevelLayoutCh7Carry.cs)
            ValidateCues(sockets); // Ch7 stage machinery §1 (LevelLayoutCh7Cue.cs)
            ValidateSpots(sockets); // Ch7 stage machinery §3 (LevelLayoutCh7Spot.cs)

            WarnObjectOnlySpawnExit();

            signs ??= new List<SignLayout>();
            foreach (SignLayout sign in signs)
                if (string.IsNullOrEmpty(sign.text))
                    throw new FormatException("Sign is missing 'text'.");

            abilities ??= new LevelAbilities();
            hints ??= new List<LevelHint>();
            foreach (LevelHint hint in hints)
            {
                _ = hint.Trigger; // throws on unknown values
                if (hint.Verb == HintVerb.Rotate && !abilities.rotate || hint.Verb == HintVerb.Scan && !abilities.scan
                    || hint.Verb == HintVerb.Connect && !abilities.connect
                    || hint.Verb == HintVerb.Fold && !abilities.fold || hint.Verb == HintVerb.Cut && !abilities.cut
                    || hint.Verb == HintVerb.Scale && !abilities.scale)
                    throw new FormatException($"Level '{levelId}' hints {hint.show}, which its abilities disable.");
            }
        }

        static void ValidatePowerTargets(string id, List<string> targets,
            Dictionary<string, (RoomLayout room, DoorLayout door)> sockets)
        {
            foreach (string target in targets)
            {
                if (target == null || !sockets.TryGetValue(target, out var socket))
                    throw new FormatException($"Power source '{id}' powers unknown socket '{target}'.");
                if (socket.door.IsFold || socket.door.IsCut)
                    throw new FormatException($"Power source '{id}' cannot power Fold / Cut socket '{target}'.");
            }
        }

        void ValidateCuts(Dictionary<string, (RoomLayout room, DoorLayout door)> sockets)
        {
            cuts ??= new List<ConnectionLayout>();
            var paired = new HashSet<string>();
            foreach (ConnectionLayout pair in cuts)
            {
                string label = pair != null && pair.open
                    ? $"Open doorway (cuts pair, open) '{pair.a}' <-> '{pair.b}'" : $"Cut pair '{pair?.a}' <-> '{pair?.b}'";
                if (pair == null || pair.a == null || pair.b == null || !sockets.TryGetValue(pair.a, out var a)
                    || !sockets.TryGetValue(pair.b, out var b))
                    throw new FormatException($"{label} names an unknown socket.");
                if (!a.door.IsCut || !b.door.IsCut)
                    throw new FormatException($"{label} must contain two Cut sockets.");
                if (pair.a == pair.b || !paired.Add(pair.a) || !paired.Add(pair.b))
                    throw new FormatException($"{label}: every Cut socket must occur in exactly one pair.");
                if (a.room.IsRotatable || b.room.IsRotatable)
                    throw new FormatException($"{label}: both rooms must be non-rotatable.");
                if (a.room.GravityAxisDirection != b.room.GravityAxisDirection)
                    throw new FormatException($"{label}: both rooms must have the same gravity.");
                Vector3 na = GreyboxRoomSolver.OutwardNormal(a.door), nb = GreyboxRoomSolver.OutwardNormal(b.door);
                Vector3 ca = a.room.position + GreyboxRoomSolver.OpeningCenter(a.room, a.door);
                Vector3 cb = b.room.position + GreyboxRoomSolver.OpeningCenter(b.room, b.door);
                const float tolerance = 1e-3f;
                if ((na + nb).magnitude > tolerance || (a.door.LocalUp - b.door.LocalUp).magnitude > tolerance)
                    throw new FormatException($"{label}: outward normals must be opposite and door up directions identical.");
                float distance = (a.room.wallThickness + b.room.wallThickness) * 0.5f;
                if ((cb - ca - na * distance).magnitude > tolerance)
                    throw new FormatException($"{label}: opening centres must align, separated along the normal by {distance} m.");
                Vector3 outerA = ca + na * (a.room.wallThickness * 0.5f);
                Vector3 outerB = cb + nb * (b.room.wallThickness * 0.5f);
                if ((outerA - outerB).magnitude > tolerance)
                    throw new FormatException($"{label}: outer wall surfaces must touch.");
                if (a.door.cutCover && b.door.cutCover)
                    throw new FormatException($"{label}: at most one side can start behind a cover (cutCover).");
                if (pair.open && (a.door.cutCover || b.door.cutCover))
                    throw new FormatException($"{label}: an open doorway has no cover (cutCover).");
                a.door.m_OpenDoorway = pair.open;
                b.door.m_OpenDoorway = pair.open;
            }
            if (!HasZones)
                foreach (ConnectionLayout pair in cuts)
                    if (!string.IsNullOrEmpty(pair.zone))
                        throw new FormatException(
                            $"Cut pair '{pair.a}' <-> '{pair.b}' sets zone '{pair.zone}' but the level has no zones.");
            foreach (var socket in sockets)
                if (socket.Value.door.IsCut && !paired.Contains(socket.Key))
                    throw new FormatException($"Cut socket '{socket.Key}' must occur in exactly one cuts pair.");
        }
    }

    public partial class LevelLayout
    {
        /// <summary>
        /// Ch2 §1 (Editor warning, not an error): an ObjectOnly door must not be the only way out of the player's
        /// spawn room. Returns the warning text, or null.
        /// </summary>
        public string ObjectOnlySpawnExitWarning()
        {
            RoomLayout spawn = rooms?.Find(r => r != null && !r.IsRotatable && IsInside(r, playerSpawn.position))
                               ?? rooms?.Find(r => r != null && IsInside(r, playerSpawn.position));
            if (spawn == null || spawn.doors == null || spawn.doors.Count == 0) return null;
            bool anyObjectOnly = false;
            foreach (DoorLayout door in spawn.doors)
            {
                if (door.PassRule == DoorPasses.ObjectOnly) anyObjectOnly = true;
                else return null; // another door can take the player out
            }
            return anyObjectOnly
                ? $"Level '{levelId}': every door of spawn room '{spawn.roomId}' is ObjectOnly - the player cannot leave it."
                : null;
        }

        static bool IsInside(RoomLayout room, Vector3 world)
        {
            Vector3 local = world - room.position;
            return Mathf.Abs(local.x) <= room.size.x * 0.5f && local.y >= -0.01f && local.y <= room.size.y
                   && Mathf.Abs(local.z) <= room.size.z * 0.5f;
        }

        void WarnObjectOnlySpawnExit()
        {
#if UNITY_EDITOR
            string warning = ObjectOnlySpawnExitWarning();
            if (warning != null) Debug.LogWarning(warning);
#endif
        }
    }

    /// <summary>
    /// Ch4 §0: zones. A level that lists <see cref="zones"/> partitions its rooms; puzzle state (red-door links, folds,
    /// cuts) never crosses a zone, so one zone can be reset alone. Only power and light flow between zones, and the
    /// zone power graph must be acyclic. Levels without zones skip all of this.
    /// </summary>
    public partial class LevelLayout
    {
        /// <summary>Slack for the room overlap check (X3): boxes may touch.</summary>
        public const float RoomOverlapTolerance = 1e-3f;

        /// <summary>The level lists at least one zone.</summary>
        public bool HasZones => zones != null && zones.Count > 0;

        /// <summary>Zone id of <paramref name="roomId"/>; null without zones or for an unknown room.</summary>
        public string ZoneOf(string roomId)
        {
            if (!HasZones || roomId == null) return null;
            foreach (ZoneLayout zone in zones)
                if (zone?.rooms != null && zone.rooms.Contains(roomId)) return zone.id;
            return null;
        }

        /// <summary>The zone with id <paramref name="zoneId"/>, or null.</summary>
        public ZoneLayout Zone(string zoneId)
        {
            if (!HasZones || zoneId == null) return null;
            foreach (ZoneLayout zone in zones)
                if (zone != null && zone.id == zoneId) return zone;
            return null;
        }

        /// <summary>The room with id <paramref name="roomId"/>, or null.</summary>
        public RoomLayout Room(string roomId) => roomId == null ? null : rooms?.Find(r => r != null && r.roomId == roomId);

        /// <summary>
        /// Ch4 §5.1: every lamp names a fixed room and a wall, sits inside the room, and needs zones; its optional zone list
        /// names known zones, each once.
        /// </summary>
        void ValidateProgressLamps()
        {
            progressLamps ??= new List<ProgressLampLayout>();
            if (progressLamps.Count == 0) return;
            if (!HasZones)
                throw new FormatException($"Level '{levelId}': progressLamps need zones.");
            var zoneIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (ZoneLayout zone in zones) if (zone != null) zoneIds.Add(zone.id);
            for (int i = 0; i < progressLamps.Count; i++)
            {
                ProgressLampLayout lamp = progressLamps[i];
                if (lamp?.zones != null && lamp.zones.Count > 0)
                {
                    var seen = new HashSet<string>(StringComparer.Ordinal);
                    foreach (string zone in lamp.zones)
                    {
                        if (zone == null || !zoneIds.Contains(zone))
                            throw new FormatException($"Level '{levelId}': progress lamp {i} (room '{lamp.roomId}') names unknown zone '{zone}'.");
                        if (!seen.Add(zone))
                            throw new FormatException($"Level '{levelId}': progress lamp {i} (room '{lamp.roomId}') lists zone '{zone}' twice.");
                    }
                }
                RoomLayout room = lamp != null ? Room(lamp.roomId) : null;
                if (room == null)
                    throw new FormatException($"Level '{levelId}': progress lamp names unknown room '{lamp?.roomId}'.");
                if (room.IsRotatable || room.IsExterior)
                    throw new FormatException($"Level '{levelId}': progress lamp in room '{room.roomId}' needs a fixed indoor room.");
                WallSide side = lamp.Side;
                if (side == WallSide.Ceiling || side == WallSide.Floor || !Enum.IsDefined(typeof(WallSide), side))
                    throw new FormatException($"Level '{levelId}': progress lamp in room '{room.roomId}' has face '{lamp.face}' (North | South | East | West).");
                Vector3 c = lamp.center, s = room.size;
                if (Mathf.Abs(c.x) > s.x * 0.5f || Mathf.Abs(c.z) > s.z * 0.5f || c.y < 0f || c.y > s.y)
                    throw new FormatException($"Level '{levelId}': progress lamp in room '{room.roomId}' is outside the room ({c}).");
            }
        }

        /// <summary>
        /// The zone a cuts pair belongs to: its explicit <see cref="ConnectionLayout.zone"/>, else the zone of the room
        /// of <see cref="ConnectionLayout.a"/>. Null without zones.
        /// </summary>
        public string CutZoneOf(ConnectionLayout pair)
        {
            if (!HasZones || pair == null) return null;
            if (!string.IsNullOrEmpty(pair.zone)) return pair.zone;
            foreach (RoomLayout room in rooms)
                foreach (DoorLayout door in room.doors)
                    if (door.socketId == pair.a) return ZoneOf(room.roomId);
            return null;
        }

        /// <summary>
        /// World-space outer box of a room's solid shell in its authored pose (X3): the interior grown by the wall
        /// thickness on the four walls, the floor slab below and the ceiling slab above (if any), exactly as
        /// <see cref="GreyboxRoomSolver"/> lays them out. A rotatable room is a cube with a ceiling, so this box is its
        /// pose-independent outer cube. Exterior rooms: the open volume plus the gravity slab (which overhangs by the
        /// wall thickness on the other axes); their gatehouses are not included. Door / window frames' renderers
        /// stand 5 cm proud of the wall (their colliders are flush) and are not included either.
        /// </summary>
        public static Bounds OuterBounds(RoomLayout room)
        {
            float t = room.wallThickness;
            Vector3 s = room.size;
            Vector3 min, max;
            if (room.IsExterior)
            {
                Vector3 g = room.GravityAxisDirection;
                Vector3 ag = FaceGeometry.Abs(g);
                Vector3 grow = Vector3.Scale(Vector3.one - ag, Vector3.one * t);
                min = new Vector3(-s.x * 0.5f, 0f, -s.z * 0.5f) - grow;
                max = new Vector3(s.x * 0.5f, s.y, s.z * 0.5f) + grow;
                Vector3 slab = g * t;
                min = Vector3.Min(min, min + slab);
                max = Vector3.Max(max, max + slab);
            }
            else
            {
                min = new Vector3(-s.x * 0.5f - t, -t, -s.z * 0.5f - t);
                max = new Vector3(s.x * 0.5f + t, s.y + (room.ceiling ? t : 0f), s.z * 0.5f + t);
            }
            var bounds = new Bounds();
            bounds.SetMinMax(room.position + min, room.position + max);
            return bounds;
        }

        void ValidateZones(Dictionary<string, (RoomLayout room, DoorLayout door)> sockets)
        {
            var roomById = new Dictionary<string, RoomLayout>();
            foreach (RoomLayout room in rooms) roomById[room.roomId] = room;

            // Zone ids, caps, membership: every room in exactly one zone.
            var zoneIds = new HashSet<string>();
            var zoneOfRoom = new Dictionary<string, string>();
            var checkpointIds = new HashSet<string>();
            foreach (ZoneLayout zone in zones)
            {
                if (zone == null || string.IsNullOrEmpty(zone.id))
                    throw new FormatException("A zone is missing 'id'.");
                if (!zoneIds.Add(zone.id))
                    throw new FormatException($"Duplicate zone id '{zone.id}'.");
                if (zone.maxActiveFolds < 1 || zone.maxActiveFolds > 4)
                    throw new FormatException($"Zone '{zone.id}': maxActiveFolds {zone.maxActiveFolds} must be in [1, 4].");
                zone.rooms ??= new List<string>();
                zone.checkpoints ??= new List<CheckpointLayout>();
                foreach (string roomId in zone.rooms)
                {
                    if (roomId == null || !roomById.ContainsKey(roomId))
                        throw new FormatException($"Zone '{zone.id}' names unknown room '{roomId}'.");
                    if (zoneOfRoom.TryGetValue(roomId, out string other))
                        throw new FormatException(other == zone.id
                            ? $"Zone '{zone.id}' lists room '{roomId}' twice."
                            : $"Room '{roomId}' is in zone '{other}' and zone '{zone.id}'; every room must be in exactly one zone.");
                    zoneOfRoom.Add(roomId, zone.id);
                }
            }
            foreach (RoomLayout room in rooms)
                if (!zoneOfRoom.ContainsKey(room.roomId))
                    throw new FormatException($"Room '{room.roomId}' is in no zone; every room must be in exactly one zone.");

            // Checkpoints: unique ids, in a room of their own zone, volume and spawn inside that room. Every zone has
            // one (its first is the zone-reset landing spot); a checkpoint room is fixed and has gravity −Y.
            foreach (ZoneLayout zone in zones)
                if (zone.checkpoints.Count == 0)
                    throw new FormatException($"Zone '{zone.id}' has no checkpoint; every zone needs at least one.");
            foreach (ZoneLayout zone in zones)
                foreach (CheckpointLayout checkpoint in zone.checkpoints)
                {
                    if (checkpoint == null || string.IsNullOrEmpty(checkpoint.id))
                        throw new FormatException($"Zone '{zone.id}' has a checkpoint without 'id'.");
                    string label = $"Checkpoint '{checkpoint.id}' in zone '{zone.id}'";
                    if (!checkpointIds.Add(checkpoint.id))
                        throw new FormatException($"Duplicate checkpoint id '{checkpoint.id}' (zone '{zone.id}').");
                    if (checkpoint.roomId == null || !roomById.TryGetValue(checkpoint.roomId, out RoomLayout room))
                        throw new FormatException($"{label} names unknown room '{checkpoint.roomId}'.");
                    if (zoneOfRoom[checkpoint.roomId] != zone.id)
                        throw new FormatException(
                            $"{label} is in room '{checkpoint.roomId}', which belongs to zone '{zoneOfRoom[checkpoint.roomId]}'.");
                    if (room.IsRotatable)
                        throw new FormatException($"{label} is in rotatable room '{checkpoint.roomId}'; checkpoints need a fixed room.");
                    if (room.GravityAxisDirection != Vector3.down)
                        throw new FormatException(
                            $"{label} is in room '{checkpoint.roomId}' with gravity {room.GravityAxisDirection}; checkpoints need gravity -Y.");
                    Vector3 c = checkpoint.center, sz = checkpoint.size;
                    if (sz.x <= 0f || sz.y <= 0f || sz.z <= 0f)
                        throw new FormatException($"{label} has non-positive size {sz}.");
                    if (!InsideInterior(room, c.x - sz.x * 0.5f, c.x + sz.x * 0.5f, c.y, c.y + sz.y,
                            c.z - sz.z * 0.5f, c.z + sz.z * 0.5f))
                        throw new FormatException($"{label}: its volume must be inside room '{room.roomId}'.");
                    Vector3 p = checkpoint.spawn;
                    if (!InsideInterior(room, p.x, p.x, p.y, p.y, p.z, p.z))
                        throw new FormatException($"{label}: its spawn {p} must be inside room '{room.roomId}'.");
                }

            // Initial links: red-red and fold-fold stay inside a zone; a fixed link may cross zones, but with
            // objectTraversal only as a player-only door (boxes belong to the zone they start in).
            var initialFolds = new Dictionary<string, int>();
            foreach (ConnectionLayout c in connections)
            {
                var a = sockets[c.a];
                var b = sockets[c.b];
                string za = zoneOfRoom[a.room.roomId], zb = zoneOfRoom[b.room.roomId];
                string label = $"Connection '{c.a}' (zone '{za}') <-> '{c.b}' (zone '{zb}')";
                if (!string.IsNullOrEmpty(c.zone))
                    throw new FormatException($"{label} sets 'zone', which only cuts pairs use.");
                if (a.door.IsFold)
                {
                    if (za != zb) throw new FormatException($"{label}: Fold sockets can only fold within one zone.");
                    initialFolds.TryGetValue(za, out int count);
                    initialFolds[za] = ++count;
                    int cap = Zone(za).maxActiveFolds;
                    if (count > cap)
                        throw new FormatException($"{label}: initial folds in zone '{za}' exceed its maxActiveFolds {cap}.");
                }
                else if (a.door.IsReconfigurable && b.door.IsReconfigurable)
                {
                    if (za != zb) throw new FormatException($"{label}: Reconfigurable sockets can only link within one zone.");
                }
                else if (a.door.IsStage)
                {
                    if (za != zb) throw new FormatException($"{label}: Stage sockets can only link within one zone.");
                }
                else if (za != zb && objectTraversal
                         && (a.door.PassRule != DoorPasses.PlayerOnly || b.door.PassRule != DoorPasses.PlayerOnly))
                    throw new FormatException(
                        $"{label}: a fixed link between zones must be passes PlayerOnly at both ends (objectTraversal is on).");
            }

            // Cut pairs belong to one zone; a pair between two zones names which.
            foreach (ConnectionLayout pair in cuts)
            {
                string za = zoneOfRoom[sockets[pair.a].room.roomId], zb = zoneOfRoom[sockets[pair.b].room.roomId];
                string label = $"{(pair.open ? "Open doorway" : "Cut pair")} '{pair.a}' (zone '{za}') <-> '{pair.b}' (zone '{zb}')";
                if (pair.open && za != zb)
                    throw new FormatException($"{label} crosses zones; an open doorway must join two rooms of one zone.");
                if (za != zb)
                {
                    if (string.IsNullOrEmpty(pair.zone))
                        throw new FormatException($"{label} crosses zones and must set \"zone\" to '{za}' or '{zb}'.");
                    if (pair.zone != za && pair.zone != zb)
                        throw new FormatException($"{label} sets zone '{pair.zone}', which must be '{za}' or '{zb}'.");
                }
                else if (!string.IsNullOrEmpty(pair.zone) && pair.zone != za)
                    throw new FormatException($"{label} sets zone '{pair.zone}', but both rooms are in zone '{za}'.");
            }

            // Power flows one way between zones: plate / sensor in zone X powering a socket in zone Y = edge X -> Y.
            var edges = new Dictionary<string, SortedSet<string>>();
            foreach (ZoneLayout zone in zones) edges[zone.id] = new SortedSet<string>(StringComparer.Ordinal);
            foreach (RoomLayout room in rooms)
                foreach (FixtureLayout fixture in room.fixtures)
                {
                    List<string> targets = fixture.IsSensor ? fixture.powers : fixture.HasPlate ? fixture.plate.powers : null;
                    if (targets == null) continue;
                    string from = zoneOfRoom[room.roomId];
                    foreach (string target in targets)
                    {
                        string to = zoneOfRoom[sockets[target].room.roomId];
                        if (to != from) edges[from].Add(to);
                    }
                }
            string cycle = FindCycle(edges);
            if (cycle != null)
                throw new FormatException($"Power between zones forms a cycle: {cycle}.");

            // X3: no two rooms' outer boxes may intersect (touching is fine).
            for (int i = 0; i < rooms.Count; i++)
            {
                Bounds a = OuterBounds(rooms[i]);
                for (int j = i + 1; j < rooms.Count; j++)
                {
                    Bounds b = OuterBounds(rooms[j]);
                    const float tol = RoomOverlapTolerance;
                    if (a.min.x < b.max.x - tol && b.min.x < a.max.x - tol
                        && a.min.y < b.max.y - tol && b.min.y < a.max.y - tol
                        && a.min.z < b.max.z - tol && b.min.z < a.max.z - tol)
                        throw new FormatException(
                            $"Rooms '{rooms[i].roomId}' (zone '{zoneOfRoom[rooms[i].roomId]}') and '{rooms[j].roomId}' " +
                            $"(zone '{zoneOfRoom[rooms[j].roomId]}') overlap: outer boxes {a.min}-{a.max} and {b.min}-{b.max}.");
                }
            }
        }

        static bool InsideInterior(RoomLayout room, float minX, float maxX, float minY, float maxY, float minZ, float maxZ)
        {
            const float eps = 1e-4f;
            Vector3 h = room.size * 0.5f;
            return minX >= -h.x - eps && maxX <= h.x + eps && minY >= -eps && maxY <= room.size.y + eps
                   && minZ >= -h.z - eps && maxZ <= h.z + eps;
        }

        /// <summary>A cycle in the zone power graph as "A -> B -> A", or null. Deterministic (ordinal order).</summary>
        static string FindCycle(Dictionary<string, SortedSet<string>> edges)
        {
            var state = new Dictionary<string, int>(); // 0 new, 1 on stack, 2 done
            var stack = new List<string>();
            var keys = new List<string>(edges.Keys);
            keys.Sort(StringComparer.Ordinal);
            string Visit(string node)
            {
                state[node] = 1;
                stack.Add(node);
                foreach (string next in edges[node])
                {
                    state.TryGetValue(next, out int s);
                    if (s == 1)
                    {
                        var path = stack.GetRange(stack.IndexOf(next), stack.Count - stack.IndexOf(next));
                        path.Add(next);
                        return string.Join(" -> ", path);
                    }
                    if (s == 0)
                    {
                        string found = Visit(next);
                        if (found != null) return found;
                    }
                }
                stack.RemoveAt(stack.Count - 1);
                state[node] = 2;
                return null;
            }
            foreach (string key in keys)
            {
                state.TryGetValue(key, out int s);
                if (s != 0) continue;
                string found = Visit(key);
                if (found != null) return found;
            }
            return null;
        }
    }

    /// <summary>Ch4 §0.1: a zone of rooms. Its first checkpoint is also its reset landing spot.</summary>
    [Serializable]
    public class ZoneLayout
    {
        public string id;
        /// <summary>UiText key of the zone's display name (scanner / zone banner). Optional.</summary>
        public string nameKey;
        public List<string> rooms = new List<string>();
        /// <summary>Fold cap of this zone (the level-wide <see cref="LevelLayout.maxActiveFolds"/> is unused with zones).</summary>
        public int maxActiveFolds = 1;
        public List<CheckpointLayout> checkpoints = new List<CheckpointLayout>();
    }

    /// <summary>Ch4 §1: a checkpoint: a trigger volume plus the spawn pose used when loading / zone-resetting.</summary>
    [Serializable]
    public class CheckpointLayout
    {
        public string id;
        public string roomId;
        /// <summary>Room-local bottom centre of the trigger volume (same convention as <see cref="GoalLayout.center"/>).</summary>
        public Vector3 center;
        public Vector3 size;
        /// <summary>Room-local feet position of the spawn pose.</summary>
        public Vector3 spawn;
        /// <summary>Spawn yaw in degrees (0 = looking toward +Z), like <see cref="SpawnPoint.yawDegrees"/>.</summary>
        public float yaw;
        /// <summary>Ch6 phase 2 §1.4: the act this checkpoint is valid in; empty = every act.</summary>
        public string act;
    }

    /// <summary>
    /// Ch4 §5.1: a progress lamp row on the inside of a wall. <see cref="center"/> is room-local (origin = floor top
    /// centre); the row runs along the wall and its lamps face into the room. One lamp per zone, in JSON order.
    /// </summary>
    [Serializable]
    public class ProgressLampLayout
    {
        public string roomId;
        /// <summary>The wall the row hangs on: North | South | East | West.</summary>
        public string face;
        public Vector3 center;
        /// <summary>
        /// Optional: the zones this row shows (ids of <see cref="LevelLayout.zones"/>), in the level's zone order whatever
        /// the order here. Empty / absent = every zone (e.g. a level can leave out a zone the light never reaches).
        /// </summary>
        public List<string> zones = new List<string>();

        public WallSide Side => Enum.TryParse(face, true, out WallSide side) && Enum.IsDefined(typeof(WallSide), side)
            ? side : (WallSide)(-1);
    }

    /// <summary>The level's completion trigger: a box in a (non-rotatable) room. Stepping into it completes the puzzle.</summary>
    [Serializable]
    public class GoalLayout
    {
        public const string DefaultId = "Goal";

        public string id = DefaultId;
        public string roomId;
        /// <summary>Bottom centre of the box in room-local space (origin = floor centre).</summary>
        public Vector3 center;
        public Vector3 size = new Vector3(2f, 2f, 2f);
        /// <summary>
        /// S10B / SYS-33: completing this goal starts the ending sequence (EndingDirector) instead of the completion
        /// screen. Default false. An exterior room may be the goal room.
        /// </summary>
        public bool ending;
        /// <summary>
        /// Ch6 phase 2 §4: how a chapter-last level leaves its goal. Empty = the overview outro (unchanged);
        /// "walk" = no camera move, a slow fade to the chapter-complete screen (the player walked down on foot).
        /// </summary>
        public string outro;

        /// <summary>Optional authored scene loaded after walking into this goal and fading out.</summary>
        public string nextScene;

        public const string WalkOutro = "walk";
        public bool IsWalkOutro => string.Equals(outro, WalkOutro, StringComparison.Ordinal);
        public static bool IsKnownOutro(string value) => string.IsNullOrEmpty(value) || value == WalkOutro;
    }

    /// <summary>A flat text sign (greybox placeholder for environment signage).</summary>
    [Serializable]
    public class SignLayout
    {
        public string text;
        /// <summary>World position of the sign's centre.</summary>
        public Vector3 position;
        /// <summary>Yaw of the reader's view direction: 0 = read by someone looking toward +Z.</summary>
        public float yawDegrees;
        /// <summary>Approximate letter height in metres.</summary>
        public float letterHeight = 0.18f;
    }

    [Serializable]
    public class ConnectionLayout
    {
        public string a;
        public string b;
        /// <summary>
        /// Ch4 §0.2, <c>cuts</c> pairs only: the zone the pair belongs to. Required when its two rooms are in different
        /// zones (a cut through a floor between zones); optional otherwise (then it must name the rooms' zone).
        /// </summary>
        public string zone;
        /// <summary>
        /// Ch4 X1, <c>cuts</c> pairs only: an always-open doorway. The pair is open from the start (no panel, no cut
        /// interaction, no <c>abilities.cut</c> needed) and no reset closes it. Same adjacency rules as a cut pair; with
        /// zones both rooms must be in one zone. Default false = an ordinary cut pair.
        /// </summary>
        public bool open;
    }

    [Serializable]
    public class InteractableLayout
    {
        public const string DebugToggleType = "DebugToggle";

        public string id;
        /// <summary>Currently only "DebugToggle".</summary>
        public string type;
        /// <summary>World position of the bottom-centre of the box.</summary>
        public Vector3 position;
        public Vector3 size = Vector3.one;
    }

    [Serializable]
    public class SpawnPoint
    {
        public Vector3 position;
        public float yawDegrees;
    }

    /// <summary>Values of <see cref="RoomLayout.type"/>.</summary>
    public static class RoomTypes
    {
        public const string Room = "Room";
        /// <summary>SYS-30: an outdoor cell — only the slab on the gravity side, a gatehouse behind every door.</summary>
        public const string Exterior = "Exterior";
    }

    [Serializable]
    public class RoomLayout
    {
        public string roomId;
        /// <summary>
        /// Ch4 §3.1: optional UiText key of the room's display name (scanner location line). Missing = the short id
        /// (<c>Room_</c> prefix removed). Door labels keep using the short id.
        /// </summary>
        public string nameKey;
        /// <summary>
        /// "Room" (default: six surfaces, walls with doors / windows) | "Exterior" (SYS-30: described in world axes like
        /// any room, but only the slab on the face <see cref="gravity"/> points at is built; every door gets a gatehouse
        /// outside the volume). Exterior rooms have no ceiling, rotation or windows.
        /// </summary>
        public string type = RoomTypes.Room;
        /// <summary>World position of the room pivot (centre of the floor's top surface) in its unrotated pose.</summary>
        public Vector3 position;
        /// <summary>Interior dimensions in metres: x = width, y = wall height, z = depth.</summary>
        public Vector3 size;
        public float wallThickness = 0.25f;
        /// <summary>Close the top of the room. Needed for walking on any surface once gravity can change.</summary>
        public bool ceiling;
        /// <summary>
        /// Exterior rooms only (chapter 6): the doors can be left as well as arrived at. Each door's gatehouse is then
        /// render-only (<see cref="GreyboxPart.GatehouseFacade"/>, no collider), so the capsule centre can cross the film
        /// plane of a connected door. Default false = SYS-30 arrival-only doors (06, chapter 4's playground).
        /// </summary>
        public bool departableDoors;
        /// <summary>CellGravity (GDD v1.1 §1.1): world-space gravity of the cell the room sits in. Never rotates.</summary>
        public Vector3 gravity = Vector3.down;
        /// <summary>ROTATE settings. The room is rotatable when <see cref="RotationLayout.allowedAxes"/> is non-empty.</summary>
        public RotationLayout rotation = new RotationLayout();
        public List<DoorLayout> doors = new List<DoorLayout>();
        /// <summary>Glazed wall openings (v1.1 Q7): block the player, not the view. Never in rotatable rooms (§1.3.4).</summary>
        public List<WindowLayout> windows = new List<WindowLayout>();
        public List<ApertureLayout> apertures = new List<ApertureLayout>();
        /// <summary>Fixtures fixed to the shell (Block | Tray | Sensor). Empty / missing = no fixtures.</summary>
        public List<FixtureLayout> fixtures = new List<FixtureLayout>();
        /// <summary>
        /// Exterior rooms only: glowing tile paths on the gravity slab (decor, no collision). Empty / missing = none.
        /// </summary>
        public List<PathLayout> paths = new List<PathLayout>();
        /// <summary>
        /// Ch5 §1.2 room scale. Missing (an all-default instance: no levels) = the room never scales, exactly as before.
        /// </summary>
        public RoomScaleLayout scale = new RoomScaleLayout();
        /// <summary>Ch6 §1.3 ice blocks (seals and boxes) melted by steam. Empty / missing = none.</summary>
        public List<IceLayout> ice = new List<IceLayout>();
        /// <summary>Ch6 §2.3 ice floors (slide rectangles on a face; visual + registry only). Empty / missing = none.</summary>
        public List<IceFloorLayout> iceFloors = new List<IceFloorLayout>();
        /// <summary>Ch6 §3.3 free-standing two-faced doors. Empty / missing = none.</summary>
        public List<StandingDoorLayout> standingDoors = new List<StandingDoorLayout>();
        /// <summary>Ch6 P2 §6.3 footprint trails (stone lantern + end plate + snow). Empty / missing = none.</summary>
        public List<FootprintLayout> footprints = new List<FootprintLayout>();
        /// <summary>Ch6 P2 §7.3 portable paper lanterns starting in this room (floor) or on a socket. Empty / missing = none.</summary>
        public List<LampLayout> lamps = new List<LampLayout>();
        /// <summary>Ch6 P2 §7.3 lamp stands (a lantern on one lights its shoji). Empty / missing = none.</summary>
        public List<LampSocketLayout> lampSockets = new List<LampSocketLayout>();
        /// <summary>Ch6 P2 §7.3 paper panels on the walls' interior faces. Empty / missing = none.</summary>
        public List<ShojiLayout> shoji = new List<ShojiLayout>();
        /// <summary>Ch6 P2 §8.0.3 moving platforms (solid boxes moving between stops along a room axis). Empty / missing = none.</summary>
        public List<PlatformLayout> platforms = new List<PlatformLayout>();
        /// <summary>Ch6 P2 §8.3 eave snow collectors on doors of this room. Empty / missing = none.</summary>
        public List<SnowSourceLayout> snowSources = new List<SnowSourceLayout>();
        /// <summary>Ch6 P2 §8.3 hanging snow buckets (each lifts a platform of this room). Empty / missing = none.</summary>
        public List<SnowBucketLayout> snowBuckets = new List<SnowBucketLayout>();
        /// <summary>Ch6 P2 §9.3 pools water can fill. Empty / missing = none.</summary>
        public List<PoolLayout> pools = new List<PoolLayout>();
        /// <summary>Ch6 P2 §9.3 valves (each moves one body of water between two pools of this room). Empty / missing = none.</summary>
        public List<PoolValveLayout> poolValves = new List<PoolValveLayout>();
        /// <summary>Ch6 P2 §9.3 inlet switches of this room's pools. Empty / missing = none.</summary>
        public List<PoolInletLayout> poolInlets = new List<PoolInletLayout>();
        /// <summary>Ch7 carry §3.1 hand-held items starting in an item slot (of any room). Empty / missing = none.</summary>
        public List<ItemLayout> items = new List<ItemLayout>();
        /// <summary>Ch7 carry §3.2 item slots (place points that take items; an occupied slot is a power source). Empty / missing = none.</summary>
        public List<ItemSlotLayout> itemSlots = new List<ItemSlotLayout>();
        /// <summary>Ch7 stage machinery §3 follow spots. Empty / missing = none.</summary>
        public List<FollowSpotLayout> followSpots = new List<FollowSpotLayout>();
        /// <summary>
        /// Impossible spaces #8 / #12 (Impossible_Spaces_v0.1.md §8.4): where the scanner's floor plan draws this room,
        /// as an offset from its real position (world metres). Missing / zero = drawn where it is (every level before
        /// 2026-12-04). A room drawn elsewhere is placed on the plan's storeys by its drawn floor height but does not
        /// count toward the building's storeys ("6 / 5": the sixth floor of a five-storey school). Plan only: the room,
        /// its doors and the player are never moved.
        /// </summary>
        public Vector3 planOffset;
        /// <summary>The scanner plan draws the room away from where it is (<see cref="planOffset"/> is not zero).</summary>
        public bool HasPlanOffset => planOffset != Vector3.zero;

        /// <summary>Ch5 §1: the room lists scale levels (SCALE mode works in it).</summary>
        public bool IsScalable => scale != null && scale.IsPresent;

        /// <summary>SYS-30: <see cref="type"/> is "Exterior".</summary>
        public bool IsExterior => string.Equals(type, RoomTypes.Exterior, StringComparison.OrdinalIgnoreCase);

        /// <summary>Unit gravity snapped to its axis (validated to be one of the six axis directions).</summary>
        public Vector3 GravityAxisDirection => GravityAxis.Snap(gravity);

        public bool IsRotatable => rotation != null && rotation.allowedAxes != null && rotation.allowedAxes.Count > 0;

        /// <summary>Volume centre in room-local space: where RotationPivot sits (§1.3.2).</summary>
        public Vector3 LocalPivot => new Vector3(0f, size.y * 0.5f, 0f);

        /// <summary>World position of the cell centre, i.e. the rotation pivot. Fixed for the lifetime of the room.</summary>
        public Vector3 CellCenter => position + LocalPivot;

        public void Validate()
        {
            if (string.IsNullOrEmpty(roomId))
                throw new FormatException("Room is missing 'roomId'.");
            if (size.x <= 0f || size.y <= 0f || size.z <= 0f)
                throw new FormatException($"Room '{roomId}' has non-positive size {size}.");
            if (wallThickness <= 0f)
                throw new FormatException($"Room '{roomId}' has non-positive wallThickness.");
            if (gravity.sqrMagnitude < 1e-6f || GravityAxis.Snap(gravity) != gravity.normalized)
                throw new FormatException($"Room '{roomId}' gravity {gravity} must be one of the six axis directions.");

            if (!string.IsNullOrEmpty(type) && !IsExterior
                && !string.Equals(type, RoomTypes.Room, StringComparison.OrdinalIgnoreCase))
                throw new FormatException($"Room '{roomId}' has unknown type '{type}' (Room | Exterior).");

            rotation ??= new RotationLayout();
            rotation.initialTurns ??= new List<string>();
            windows ??= new List<WindowLayout>();
            apertures ??= new List<ApertureLayout>();
            doors ??= new List<DoorLayout>();
            paths ??= new List<PathLayout>();
            if (IsExterior) ValidateExterior();
            else if (departableDoors)
                throw new FormatException($"Room '{roomId}': departableDoors is only for exterior rooms.");
            else if (paths.Count > 0)
                throw new FormatException($"Room '{roomId}': paths are only supported in exterior rooms.");
            if (IsRotatable) ValidateRotation();
            else if (rotation.initialTurns != null && rotation.initialTurns.Count > 0)
                throw new FormatException($"Room '{roomId}': initialTurns requires an allowed rotation axis.");
            scale ??= new RoomScaleLayout();
            scale.Validate(this);

            foreach (var door in doors)
                door.Validate(this);

            if (windows.Count > 0 && IsRotatable)
                throw new FormatException($"Room '{roomId}': a rotatable room cannot have windows (§1.3.4).");
            foreach (var window in windows)
                window.Validate(this);
            foreach (var aperture in apertures)
                aperture.Validate(this);

            // SYS-24: two doors on the same wall must not overlap (same offset at different elevations is fine).
            for (int i = 0; i < doors.Count; i++)
            {
                if (doors[i].IsHatch) continue;
                for (int j = i + 1; j < doors.Count; j++)
                {
                    if (doors[j].IsHatch || doors[j].Side != doors[i].Side) continue;
                    var a = doors[i].WallOpeningBox(this);
                    var b = doors[j].WallOpeningBox(this);
                    if (a.minAlong < b.maxAlong && a.maxAlong > b.minAlong
                        && a.minVert < b.maxVert && a.maxVert > b.minVert)
                        throw new FormatException(
                            $"Room '{roomId}': doors '{doors[i].socketId}' and '{doors[j].socketId}' overlap on the {doors[i].Side} wall.");
                }
            }

            fixtures ??= new List<FixtureLayout>();
            var fixtureIds = new HashSet<string>();
            foreach (var fixture in fixtures)
            {
                fixture.Validate(this);
                if (!fixtureIds.Add(fixture.id))
                    throw new FormatException($"Room '{roomId}' has duplicate fixture id '{fixture.id}'.");
            }

            foreach (WallSide side in new[] { WallSide.Floor, WallSide.Ceiling })
            {
                int count = 0;
                foreach (var door in doors)
                    if (door.Side == side) count++;
                if (count > 1)
                    throw new FormatException($"Room '{roomId}' has {count} hatches in its {side}; at most one is supported.");
            }
        }

        // S10B SYS-30: an exterior cell is a slab on the gravity face plus gatehouses; doors sit on the faces beside it.
        void ValidateExterior()
        {
            if (ceiling)
                throw new FormatException($"Exterior room '{roomId}' cannot have a ceiling.");
            if (IsRotatable)
                throw new FormatException($"Exterior room '{roomId}' cannot be rotatable.");
            if (windows.Count > 0)
                throw new FormatException($"Exterior room '{roomId}' cannot have windows.");
            Vector3 g = GravityAxisDirection;
            foreach (DoorLayout door in doors)
            {
                if (door.IsHatch)
                    throw new FormatException(
                        $"Door '{door.socketId}' in exterior room '{roomId}': only wall doors (North | South | East | West) are allowed.");
                if (Mathf.Abs(Vector3.Dot(GreyboxRoomSolver.OutwardNormal(door), g)) > 0.5f)
                    throw new FormatException(
                        $"Door '{door.socketId}' in exterior room '{roomId}' is on the gravity face or the face opposite it.");
            }
            foreach (PathLayout path in paths)
                path.Validate(this);
        }

        // GDD v1.1 §1.3 hard constraints for rotatable rooms.
        void ValidateRotation()
        {
            if (rotation.allowedAxes.Count > 2)
                throw new FormatException($"Room '{roomId}': one or two distinct rotation axes are allowed.");
            var axes = rotation.Axes;
            foreach (RotationAxis axis in axes)
                if (!RoomRotationMath.IsPerpendicularToGravity(axis, gravity))
                    throw new FormatException($"Room '{roomId}': rotation axis {axis} must be perpendicular to gravity {gravity} (§1.3.1).");
            if (axes.Count == 2 && (axes[0] == axes[1] || Mathf.Abs(Vector3.Dot(
                    RoomRotationMath.AxisVector(axes[0]), RoomRotationMath.AxisVector(axes[1]))) > 1e-3f))
                throw new FormatException($"Room '{roomId}': rotation axes must be distinct and perpendicular.");
            _ = rotation.InitialPose;
            if (!Mathf.Approximately(size.x, size.y) || !Mathf.Approximately(size.y, size.z))
                throw new FormatException($"Room '{roomId}': a rotatable room must be a cube, got {size} (§1.3.2).");
            if (!ceiling)
                throw new FormatException($"Room '{roomId}': a rotatable room needs a ceiling.");
            if (rotation.safetyMargin < 0f || rotation.safetyMargin >= size.x * 0.5f)
                throw new FormatException($"Room '{roomId}': safetyMargin {rotation.safetyMargin} is out of range.");
        }
    }

    [Serializable]
    public class RotationLayout
    {
        /// <summary>One or two world (cell) axes: "X" | "Y" | "Z". Empty = non-rotatable.</summary>
        public List<string> allowedAxes = new List<string>();
        /// <summary>Starting pose: this many +90° turns about the allowed axis.</summary>
        public int initialQuarterTurns;
        public List<string> initialTurns = new List<string>();
        /// <summary>
        /// Rotation safety band (§1.5.2): the eye must be within <c>edge/2 − safetyMargin</c> of the axis.
        /// 0.4 m keeps the swept walls clear of the camera.
        /// </summary>
        public float safetyMargin = RoomRotationMath.DefaultSafetyMargin;

        public IReadOnlyList<RotationAxis> Axes
        {
            get
            {
                var axes = new List<RotationAxis>();
                if (allowedAxes != null)
                    foreach (string value in allowedAxes)
                    {
                        if (!Enum.TryParse(value, true, out RotationAxis axis)
                            || !string.Equals(value, axis.ToString(), StringComparison.OrdinalIgnoreCase))
                            throw new FormatException($"Unknown rotation axis '{value}'.");
                        axes.Add(axis);
                    }
                return axes.AsReadOnly();
            }
        }

        public RotationAxis Axis
        {
            get
            {
                var axes = Axes;
                return axes.Count > 0 ? axes[0] : throw new FormatException("Room has no rotation axis.");
            }
        }

        public RoomPose InitialPose
        {
            get
            {
                RoomPose pose = RoomPose.Identity;
                if (initialTurns != null && initialTurns.Count > 0)
                {
                    if (initialQuarterTurns != 0)
                        throw new FormatException("initialTurns and non-zero initialQuarterTurns are mutually exclusive.");
                    var axes = Axes;
                    foreach (string step in initialTurns)
                    {
                        if (step == null || step.Length != 2 || (step[1] != '+' && step[1] != '-')
                            || !Enum.TryParse(step.Substring(0, 1), true, out RotationAxis axis)
                            || !string.Equals(step.Substring(0, 1), axis.ToString(), StringComparison.OrdinalIgnoreCase)
                            || !ContainsAxis(axes, axis))
                            throw new FormatException($"Invalid initialTurns step '{step}': use an allowed axis followed by + or -.");
                        pose = pose.Turn(axis, step[1] == '+' ? 1 : -1);
                    }
                }
                else if (initialQuarterTurns != 0)
                    for (int i = 0; i < RoomRotationMath.WrapQuarterTurns(initialQuarterTurns); i++)
                        pose = pose.Turn(Axis, 1);
                return pose;
            }
        }

        static bool ContainsAxis(IReadOnlyList<RotationAxis> axes, RotationAxis axis)
        {
            foreach (RotationAxis value in axes) if (value == axis) return true;
            return false;
        }
    }

    public enum WallSide
    {
        North, // +Z
        South, // -Z
        East,  // +X
        West,  // -X
        Ceiling, // +Y, hatch in the ceiling slab
        Floor    // -Y, hatch in the floor slab
    }

    [Serializable]
    public class DoorLayout
    {
        public const float StandardOpening = 2.2f;

        public string socketId;
        /// <summary>"North" | "South" | "East" | "West" | "Ceiling" | "Floor".</summary>
        public string wall;
        /// <summary>
        /// Offset of the door centre along the wall: along +X for North/South, along +Z for East/West.
        /// For Ceiling/Floor hatches: along +X.
        /// </summary>
        public float offset;
        /// <summary>Ceiling/Floor hatches only: offset of the hatch centre along +Z.</summary>
        public float offsetZ;
        /// <summary>
        /// SYS-24, wall doors only: height of the opening bounding box's lower edge above the floor (for an upright
        /// door, the sill height). Default 0, the only pose existing levels use.
        /// </summary>
        public float elevation;
        /// <summary>
        /// The door's "up" (from sill to lintel) as a wall name, e.g. "South" = −Z. Hatches (Ceiling/Floor) require a
        /// horizontal up (§2.1). Wall doors (SYS-24) may also use "Ceiling" (upright, default), "Floor" (inverted) or
        /// an in-wall horizontal direction (side-lying): North/South walls use East/West, East/West walls use
        /// North/South. Missing / empty = upright, exactly as before this field applied to wall doors.
        /// </summary>
        public string up;
        /// <summary>
        /// "Fixed" (Navy frame, its connection never changes) or "Reconfigurable" (Signal Red frame, CONNECT may
        /// rewire it). GDD v1.1 B2.
        /// </summary>
        public string kind = DoorKinds.Fixed;
        /// <summary>
        /// Ch7 slice: optional player-facing name of this door (nameplate, scanner, HUD), replacing the automatic
        /// "&lt;room&gt;-&lt;n&gt;" (<see cref="DoorLabels"/>), so a room id that is a secret (the second-lap corridor
        /// <c>LCORRX</c>) is never shown. Several doors may share a label on purpose (both faces of a seamless seam).
        /// Missing / empty = the automatic name, exactly as before.
        /// </summary>
        public string label;
        /// <summary>SocketType (GDD 7.6): only equal types can be connected. All prototype doors are "Standard".</summary>
        public string type = "Standard";
        /// <summary>IsEnabled (GDD 7.6): a disabled socket cannot be connected.</summary>
        public bool enabled = true;
        /// <summary>Starts in the scanner's "discovered" list (B2/B5). Otherwise discovered on entering its room.</summary>
        public bool discovered;
        /// <summary>
        /// SYS-14 initial power state. Phase 2 (RoomGraph.SetPowered) consumes it; Phase 1 only parses and validates
        /// it. Default true = every existing door stays powered.
        /// </summary>
        public bool powered = true;
        /// <summary>
        /// Ch2 §1: which bodies may pass — "Both" (default), "PlayerOnly" or "ObjectOnly". Independent of
        /// <see cref="type"/> (which decides what can be linked).
        /// </summary>
        public string passes = nameof(DoorPasses.Both);
        /// <summary>Ch2 §1: largest object edge in metres that may pass; 0 (default) = no limit. Valid range (0, 2.2].</summary>
        public float maxObjectSize;
        /// <summary>
        /// Impossible spaces #11 (Impossible_Spaces_v0.1.md §8.3), Cut panels only: this side starts behind a cover
        /// board (<c>CutPanel_&lt;socketId&gt;_Cover</c>: a renderer plus a collider standing just inside the room), so
        /// the dashed line cannot be seen and the panel cannot be aimed at from here. Cutting from the other side
        /// knocks the board down with the panel; Reset puts it back. The cut rules are unchanged. Default false.
        /// </summary>
        public bool cutCover;
        /// <summary>
        /// Ch5 §2.2: the socket starts concealed (reads as wall: not traversable, not connectable, not discovered by gaze,
        /// not listed) until its anamorph door figure becomes real. Default false. Fixed / Reconfigurable doors only;
        /// exactly one Door figure must name it.
        /// </summary>
        public bool concealed;
        /// <summary>
        /// Ch6 §1.3: the door is a steam vent: while it is linked and open (<c>RoomGraph.IsOpen</c>) steam comes out of
        /// its partner door. Default false.
        /// </summary>
        public bool steam;

        /// <summary><see cref="passes"/> parsed; missing / empty = Both. Unknown values throw.</summary>
        public DoorPasses PassRule
        {
            get
            {
                if (string.IsNullOrEmpty(passes)) return DoorPasses.Both;
                if (Enum.TryParse(passes, true, out DoorPasses rule) && Enum.IsDefined(typeof(DoorPasses), rule)) return rule;
                throw new FormatException($"Door '{socketId}' has unknown passes '{passes}' (Both | PlayerOnly | ObjectOnly).");
            }
        }

        public bool IsReconfigurable => string.Equals(kind, DoorKinds.Reconfigurable, StringComparison.OrdinalIgnoreCase);
        /// <summary>Kind Fixed (also the default when <c>kind</c> is missing).</summary>
        public bool IsFixed => string.IsNullOrEmpty(kind) || string.Equals(kind, DoorKinds.Fixed, StringComparison.OrdinalIgnoreCase);
        public bool IsFold => string.Equals(kind, DoorKinds.Fold, StringComparison.OrdinalIgnoreCase);
        public bool IsCut => string.Equals(kind, DoorKinds.Cut, StringComparison.OrdinalIgnoreCase);
        /// <summary>Ch7 stage machinery §2: linked only by cues (brass frame); CONNECT cannot pick it.</summary>
        public bool IsStage => string.Equals(kind, DoorKinds.Stage, StringComparison.OrdinalIgnoreCase);
        /// <summary>
        /// Ch4 X1: a Cut socket whose <c>cuts</c> pair has <c>"open": true</c> — a real opening from the start (no panel,
        /// never cut, never closed). Set by <see cref="LevelLayout.Validate"/>; not a JSON key.
        /// </summary>
        public bool IsOpenDoorway => IsCut && m_OpenDoorway;
        [NonSerialized] internal bool m_OpenDoorway;
        /// <summary>
        /// Ch6 §3.3: this door is one face of a standing door (built by <see cref="StandingDoorLayout.FaceDoor"/>; not a
        /// JSON key). Its <see cref="wall"/> only names its forward; it stands inside the room, not on that wall.
        /// </summary>
        public bool IsStandingFace => m_StandingDoor != null;
        /// <summary>Ch6 §3.3: the standing door this face belongs to, or null.</summary>
        public StandingDoorLayout StandingDoor => m_StandingDoor;
        /// <summary>Ch6 §3.3: this is the back face of its standing door.</summary>
        public bool IsStandingBack => m_StandingDoor != null && m_StandingBack;
        [NonSerialized] internal StandingDoorLayout m_StandingDoor;
        [NonSerialized] internal bool m_StandingBack;
        /// <summary>Clear opening width inside the frame. GDD v1.1 Q3: doors are a 2.2 m square so they stay passable in any 90° pose.</summary>
        public float width = StandardOpening;
        /// <summary>Clear opening height inside the frame.</summary>
        public float height = StandardOpening;
        public float frameThickness = 0.15f;

        public WallSide Side
        {
            get
            {
                if (Enum.TryParse(wall, true, out WallSide side))
                    return side;
                throw new FormatException($"Door '{socketId}' has unknown wall '{wall}'.");
            }
        }

        public bool IsHatch => Side == WallSide.Ceiling || Side == WallSide.Floor;

        /// <summary>
        /// A wall door standing upright on the floor: elevation 0 and up +Y. Every door in levels that predate SYS-24
        /// is one; the solver keeps them on the legacy path so their scenes stay byte-identical.
        /// </summary>
        public bool IsUprightFloorDoor => !IsHatch && elevation == 0f && LocalUp == Vector3.up;

        /// <summary>
        /// Door "up" in room-local space (sill → lintel). Upright wall doors return +Y (the default when
        /// <see cref="up"/> is missing); rotated wall doors (SYS-24) return their named direction; hatches return
        /// their required horizontal direction.
        /// </summary>
        public Vector3 LocalUp
        {
            get
            {
                if (IsHatch)
                {
                    if (Enum.TryParse(up, true, out WallSide hatchSide))
                    {
                        switch (hatchSide)
                        {
                            case WallSide.North: return Vector3.forward;
                            case WallSide.South: return Vector3.back;
                            case WallSide.East: return Vector3.right;
                            case WallSide.West: return Vector3.left;
                        }
                    }
                    throw new FormatException($"Hatch '{socketId}' needs 'up' = North | South | East | West, got '{up}'.");
                }
                if (string.IsNullOrEmpty(up)) return Vector3.up;
                if (Enum.TryParse(up, true, out WallSide side))
                {
                    switch (side)
                    {
                        case WallSide.North: return Vector3.forward;
                        case WallSide.South: return Vector3.back;
                        case WallSide.East: return Vector3.right;
                        case WallSide.West: return Vector3.left;
                        case WallSide.Ceiling: return Vector3.up;
                        case WallSide.Floor: return Vector3.down;
                    }
                }
                throw new FormatException(
                    $"Door '{socketId}' has invalid up '{up}' (North | South | East | West | Ceiling | Floor).");
            }
        }

        /// <summary>
        /// Wall doors only: the opening's bounding box in the wall plane, including the frame — the box the wall cuts
        /// away and paint avoids. Along = the offset axis (+X on North/South, +Z on East/West); vert = height above
        /// the floor. Wall doors have no sill bar, so the frame does not extend to the −<see cref="LocalUp"/> side.
        /// </summary>
        public (float minAlong, float maxAlong, float minVert, float maxVert) WallOpeningBox(RoomLayout room)
        {
            if (IsHatch)
                throw new FormatException($"Hatch '{socketId}' has no wall opening box; use the slab cut instead.");
            Vector3 u = LocalUp;
            Vector3 tangent = Side == WallSide.North || Side == WallSide.South ? Vector3.right : Vector3.forward;
            bool verticalUp = Mathf.Abs(u.y) > 0.5f;
            float along = verticalUp ? width : height;
            float vert = verticalUp ? height : width;
            float f = frameThickness;
            float minAlong = offset - along * 0.5f - f;
            float maxAlong = offset + along * 0.5f + f;
            float minVert = elevation - f;
            float maxVert = elevation + vert + f;
            if (u.y > 0.5f) minVert += f;                            // upright: no bar below the sill
            else if (u.y < -0.5f) maxVert -= f;                      // inverted: no bar above the top edge
            else if (Vector3.Dot(u, tangent) > 0.5f) minAlong += f;  // side-lying: no bar on the −up side
            else maxAlong -= f;
            return (minAlong, maxAlong, minVert, maxVert);
        }

        public void Validate(RoomLayout room)
        {
            if (string.IsNullOrEmpty(socketId))
                throw new FormatException($"A door in room '{room.roomId}' is missing 'socketId'.");
            if (width <= 0f || height <= 0f || frameThickness < 0f)
                throw new FormatException($"Door '{socketId}' has invalid dimensions.");

            if (!string.Equals(kind, DoorKinds.Fixed, StringComparison.OrdinalIgnoreCase) && !IsReconfigurable && !IsFold && !IsCut && !IsStage)
                throw new FormatException($"Door '{socketId}' has unknown kind '{kind}' (Fixed | Reconfigurable | Fold | Cut | Stage).");
            _ = PassRule; // Ch2: throws on unknown values
            if ((IsFold || IsCut) && (!Mathf.Approximately(width, StandardOpening)
                || !Mathf.Approximately(height, StandardOpening) || !powered || PassRule != DoorPasses.Both || maxObjectSize != 0f))
                throw new FormatException($"Door '{socketId}': Fold / Cut panels must be 2.2 m square, powered, passes Both, maxObjectSize 0.");
            if (cutCover && !IsCut)
                throw new FormatException($"Door '{socketId}' in room '{room.roomId}': cutCover is only for Cut panels.");
            if (cutCover && IsHatch)
                throw new FormatException($"Door '{socketId}' in room '{room.roomId}': cutCover is only for wall cut panels.");
            if (concealed && (IsFold || IsCut))
                throw new FormatException($"Door '{socketId}': only Fixed / Reconfigurable doors can be concealed.");
            if (maxObjectSize < 0f || maxObjectSize > StandardOpening)
                throw new FormatException(
                    $"Door '{socketId}' has maxObjectSize {maxObjectSize} (0 = no limit, otherwise (0, {StandardOpening}]).");

            var side = Side;
            if (side == WallSide.Ceiling && !room.ceiling)
                throw new FormatException($"Door '{socketId}' is in the ceiling of '{room.roomId}', which has none.");

            if (IsHatch)
            {
                // The hatch "width" runs across up, "height" along it.
                Vector3 u = LocalUp;
                float halfAlongX = (Mathf.Abs(u.x) > 0.5f ? height : width) * 0.5f + frameThickness;
                float halfAlongZ = (Mathf.Abs(u.z) > 0.5f ? height : width) * 0.5f + frameThickness;
                if (Mathf.Abs(offset) + halfAlongX > room.size.x * 0.5f || Mathf.Abs(offsetZ) + halfAlongZ > room.size.z * 0.5f)
                    throw new FormatException($"Hatch '{socketId}' does not fit in the {side} of '{room.roomId}'.");
                return;
            }

            // SYS-24: a wall door's up must lie in the wall plane (vertical, or along the wall).
            if (!string.IsNullOrEmpty(up) && Enum.TryParse(up, true, out WallSide upSide))
            {
                bool inPlane = side == WallSide.North || side == WallSide.South
                    ? upSide == WallSide.East || upSide == WallSide.West
                      || upSide == WallSide.Ceiling || upSide == WallSide.Floor
                    : upSide == WallSide.North || upSide == WallSide.South
                      || upSide == WallSide.Ceiling || upSide == WallSide.Floor;
                if (!inPlane)
                    throw new FormatException(
                        $"Door '{socketId}' on the {side} wall has up '{up}', which is not in the wall plane.");
            }

            if (IsUprightFloorDoor)
            {
                float interiorLength = side == WallSide.North || side == WallSide.South ? room.size.x : room.size.z;
                float halfOpening = width * 0.5f + frameThickness;
                if (Mathf.Abs(offset) + halfOpening > interiorLength * 0.5f)
                    throw new FormatException($"Door '{socketId}' does not fit on the {side} wall of '{room.roomId}'.");
                if (height + frameThickness > room.size.y)
                    throw new FormatException($"Door '{socketId}' is taller than the walls of '{room.roomId}'.");
                return;
            }

            var (minAlong, maxAlong, minVert, maxVert) = WallOpeningBox(room);
            float wallLength = side == WallSide.North || side == WallSide.South ? room.size.x : room.size.z;
            if (minAlong < -wallLength * 0.5f || maxAlong > wallLength * 0.5f)
                throw new FormatException($"Door '{socketId}' does not fit on the {side} wall of '{room.roomId}'.");
            if (minVert < 0f || maxVert > room.size.y)
                throw new FormatException(
                    $"Door '{socketId}' (elevation {elevation}) does not fit between floor and ceiling of '{room.roomId}'.");
        }
    }

    [Serializable]
    public class SunLayout
    {
        public Vector3 direction = Vector3.down;
        /// <summary>
        /// Ch4 X2: a skylight lets the sun in only if the line from its centre toward the sun is not blocked by another
        /// room's shell (<see cref="NullSpace.Spatial.SunOcclusion"/>). Default false = every sun-facing skylight shines (Ch3).
        /// </summary>
        public bool occlusion;
        /// <summary>
        /// Ch5_Night_Amendment §3: <c>"night": { "direction": {…} }</c>, the moon. JsonUtility gives a missing
        /// <c>night</c> as an all-default instance, so presence is a non-zero direction (<see cref="HasNight"/>).
        /// </summary>
        public NightSunLayout night = new NightSunLayout();
        public bool HasNight => night != null && night.direction != Vector3.zero;
    }

    /// <summary>Ch5_Night_Amendment §3: the moon's direction of travel (unit, pointing down).</summary>
    [Serializable]
    public class NightSunLayout
    {
        public Vector3 direction;
    }

    /// <summary>An unglazed square opening. Wall elevation is its centre, unlike a door/window sill.</summary>
    [Serializable]
    public class ApertureLayout
    {
        public string id;
        public string wall;
        public float offset;
        public float offsetZ;
        public float elevation;
        public float size = 1.2f;
        /// <summary>
        /// Ch5_Night_Amendment §3 / §4.5: this aperture alone gets the <see cref="NullSpace.Spatial.SunOcclusion"/> query
        /// (scaled rooms at their current factor). Cannot be combined with the level's <see cref="SunLayout.occlusion"/>.
        /// </summary>
        public bool occlusion;

        public WallSide Side => Enum.TryParse(wall, true, out WallSide side) && Enum.IsDefined(typeof(WallSide), side)
            ? side : throw new FormatException($"Aperture '{id}' has invalid wall '{wall}'.");

        internal Rect FaceRect => new Rect(offset - size * 0.5f,
            (Side == WallSide.Ceiling || Side == WallSide.Floor ? offsetZ : elevation) - size * 0.5f, size, size);

        public void Validate(RoomLayout room)
        {
            if (string.IsNullOrEmpty(id)) throw new FormatException($"Aperture in room '{room.roomId}' is missing 'id'.");
            WallSide side = Side;
            if (size < 0.6f || size > 2.2f)
                throw new FormatException($"Aperture '{id}' size must be in [0.6, 2.2].");
            if (side == WallSide.Ceiling && !room.ceiling)
                throw new FormatException($"Aperture '{id}' is in the ceiling of '{room.roomId}', which has none.");
            Rect rect = FaceRect;
            if (!FaceGeometry.Fits(room, side, rect))
                throw new FormatException($"Aperture '{id}' must fit inside the {side} face of '{room.roomId}'.");
            foreach (DoorLayout door in room.doors)
                if (door.Side == side && rect.Overlaps(FaceGeometry.Project(side, GreyboxRoomSolver.DoorCut(room, door))))
                    throw new FormatException($"Aperture '{id}' overlaps door '{door.socketId}'.");
            foreach (WindowLayout window in room.windows)
                if (window.Side == side && rect.Overlaps(Rect.MinMaxRect(window.Min, window.Bottom, window.Max, window.Top)))
                    throw new FormatException($"Aperture '{id}' overlaps a window in room '{room.roomId}'.");
            foreach (ApertureLayout other in room.apertures)
                if (other != this && other.Side == side && rect.Overlaps(other.FaceRect))
                    throw new FormatException($"Apertures '{id}' and '{other.id}' overlap.");
        }
    }

    /// <summary>Shared face-plane coordinates: walls use along-wall/height, slabs use X/Z.</summary>
    internal static class FaceGeometry
    {
        internal static Vector3 Normal(WallSide side)
        {
            switch (side)
            {
                case WallSide.North: return Vector3.forward;
                case WallSide.South: return Vector3.back;
                case WallSide.East: return Vector3.right;
                case WallSide.West: return Vector3.left;
                case WallSide.Ceiling: return Vector3.up;
                default: return Vector3.down;
            }
        }

        internal static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        internal static Vector3 InnerCenter(RoomLayout room, WallSide side)
        {
            Vector3 n = Normal(side);
            return room.LocalPivot + Vector3.Scale(n, room.size) * 0.5f;
        }

        internal static Rect Project(WallSide side, Bounds bounds)
        {
            if (side == WallSide.Ceiling || side == WallSide.Floor)
                return Rect.MinMaxRect(bounds.min.x, bounds.min.z, bounds.max.x, bounds.max.z);
            bool alongX = side == WallSide.North || side == WallSide.South;
            return Rect.MinMaxRect(alongX ? bounds.min.x : bounds.min.z, bounds.min.y,
                alongX ? bounds.max.x : bounds.max.z, bounds.max.y);
        }

        internal static bool Fits(RoomLayout room, WallSide side, Rect rect)
        {
            Rect face = Project(side, new Bounds(room.LocalPivot, room.size));
            return rect.xMin >= face.xMin && rect.xMax <= face.xMax && rect.yMin >= face.yMin && rect.yMax <= face.yMax;
        }
    }

    /// <summary>A glazed opening in one of the four walls. Offsets follow the door convention.</summary>
    [Serializable]
    public class WindowLayout
    {
        /// <summary>"North" | "South" | "East" | "West".</summary>
        public string wall;
        /// <summary>Offset of the window centre along the wall (+X for North/South, +Z for East/West).</summary>
        public float offset;
        /// <summary>Sill height above the floor.</summary>
        public float elevation = 1f;
        /// <summary>Clear glass size inside the frame.</summary>
        public float width = 3f;
        public float height = 1.6f;
        public float frameThickness = 0.1f;

        public WallSide Side
        {
            get
            {
                if (Enum.TryParse(wall, true, out WallSide side) && side != WallSide.Ceiling && side != WallSide.Floor)
                    return side;
                throw new FormatException($"Window has invalid wall '{wall}' (North | South | East | West).");
            }
        }

        /// <summary>Along-wall extent including the frame.</summary>
        public float Min => offset - width * 0.5f - frameThickness;
        public float Max => offset + width * 0.5f + frameThickness;
        public float Bottom => elevation - frameThickness;
        public float Top => elevation + height + frameThickness;

        public void Validate(RoomLayout room)
        {
            WallSide side = Side;
            if (width <= 0f || height <= 0f || frameThickness < 0f)
                throw new FormatException($"Window on the {side} wall of '{room.roomId}' has invalid dimensions.");
            float interiorLength = side == WallSide.North || side == WallSide.South ? room.size.x : room.size.z;
            if (Mathf.Abs(offset) + width * 0.5f + frameThickness > interiorLength * 0.5f)
                throw new FormatException($"Window on the {side} wall of '{room.roomId}' does not fit along the wall.");
            if (Bottom < 0f || Top > room.size.y)
                throw new FormatException($"Window on the {side} wall of '{room.roomId}' does not fit between floor and ceiling.");
            foreach (DoorLayout door in room.doors)
            {
                if (door.IsHatch || door.Side != side) continue;
                if (door.IsUprightFloorDoor)
                {
                    float half = door.width * 0.5f + door.frameThickness;
                    if (door.offset + half > Min && door.offset - half < Max)
                        throw new FormatException($"Window on the {side} wall of '{room.roomId}' overlaps door '{door.socketId}'.");
                    continue;
                }
                // SYS-24: elevated / rotated doors check the full wall-plane box (opening plus frame, both axes).
                var (minAlong, maxAlong, minVert, maxVert) = door.WallOpeningBox(room);
                if (maxAlong > Min && minAlong < Max && maxVert > Bottom && minVert < Top)
                    throw new FormatException($"Window on the {side} wall of '{room.roomId}' overlaps door '{door.socketId}'.");
            }
            foreach (WindowLayout other in room.windows)
            {
                if (other == this || other.Side != side) continue;
                if (other.Min < Max && other.Max > Min)
                    throw new FormatException($"Two windows overlap on the {side} wall of '{room.roomId}'.");
            }
        }
    }

    /// <summary>
    /// SYS-13: a fixture fixed to the room shell (turns with it). "Block" is a solid box (a ridge, a platform);
    /// "Tray" is a square frame mounted on a wall's inner surface that can hold a pressure plate. Geometry lives in
    /// <see cref="GreyboxRoomSolver"/>; this class is the JSON-facing data plus validation.
    /// </summary>
    [Serializable]
    public class FixtureLayout
    {
        public const string BlockType = "Block";
        public const string TrayType = "Tray";
        public const string SensorType = "Sensor";
        public const float SensorDiameter = 0.8f;

        public string id;
        /// <summary>"Block" | "Tray".</summary>
        public string type;
        /// <summary>Block: box centre in room-local space (origin = floor top surface centre).</summary>
        public Vector3 center;
        /// <summary>Block: full extents in metres.</summary>
        public Vector3 size;
        /// <summary>
        /// Block only, optional: what a compiled art style draws inside the block's box (<see cref="Looks"/>: bench,
        /// crates, plant, shelf). Visual only: gameplay always keeps the plain box collider. Missing / empty = a plain block.
        /// </summary>
        public string look;
        /// <summary>The allowed <see cref="look"/> values.</summary>
        public static readonly string[] Looks = { "bench", "crates", "plant", "shelf" };
        public bool HasLook => !string.IsNullOrEmpty(look);
        /// <summary>
        /// Tray only: the surface the tray is mounted on, "North" | "South" | "East" | "West" | "Ceiling" | "Floor".
        /// Walls: <see cref="center"/>.x is the offset along the wall (North/South: +X, East/West: +Z), center.y the
        /// inner frame's centre height above the floor (center.z ignored). Ceiling / Floor (S10B): center.x and
        /// center.z are the inner frame centre (center.y ignored); Top/Bottom bars are on the +Z/−Z sides.
        /// </summary>
        public string face;
        /// <summary>Tray only: inner frame side length (square).</summary>
        public float inner = 1.6f;
        /// <summary>Tray only: frame bar thickness.</summary>
        public float rim = 0.2f;
        /// <summary>Tray only: how far the frame reaches into the room from the wall's inner surface.</summary>
        public float depth = 0.6f;
        /// <summary>Tray only, optional: pressure plate at the tray's inner bottom, flush with the wall (SYS-14).</summary>
        public PlateLayout plate;
        /// <summary>Sensor only: socket ids powered while lit.</summary>
        public List<string> powers = new List<string>();
        /// <summary>Sensor only, Ch5_Night_Amendment §4.4: once lit it stays powered until a full restart (night levels only).</summary>
        public bool latch;
        /// <summary>Sensor only, Ch7 stage machinery §3: "" = any light; "amber" / "moonblue" = only that follow-spot gel.</summary>
        public string color;
        /// <summary>True for a Tray that really has a plate. JsonUtility instantiates a missing <see cref="plate"/> as a non-null empty object, so test this, not null.</summary>
        public bool HasPlate => IsTray && plate != null && !string.IsNullOrEmpty(plate.id);

        public bool IsTray => string.Equals(type, TrayType, StringComparison.OrdinalIgnoreCase);
        public bool IsBlock => string.Equals(type, BlockType, StringComparison.OrdinalIgnoreCase);
        public bool IsSensor => string.Equals(type, SensorType, StringComparison.OrdinalIgnoreCase);

        /// <summary>The tray's mounting surface; throws for blocks and unknown faces.</summary>
        public WallSide FaceSide
        {
            get
            {
                if (!IsTray && !IsSensor)
                    throw new FormatException($"Fixture '{id}' is a Block and has no face.");
                if (Enum.TryParse(face, true, out WallSide side) && Enum.IsDefined(typeof(WallSide), side))
                    return side;
                throw new FormatException(
                    $"Fixture '{id}' has invalid face '{face}' (North | South | East | West | Ceiling | Floor).");
            }
        }

        /// <summary>S10B: mounted on the ceiling or the floor slab rather than a wall.</summary>
        public bool IsHorizontalTray => IsTray && (FaceSide == WallSide.Ceiling || FaceSide == WallSide.Floor);

        /// <summary>Room-local AABB of the whole fixture (block box / tray frame).</summary>
        public Bounds GetBounds(RoomLayout room)
            => IsSensor ? new Bounds(center, (Vector3.one - FaceGeometry.Abs(FaceGeometry.Normal(FaceSide))) * SensorDiameter)
                : IsBlock ? new Bounds(center, size) : GreyboxRoomSolver.GetTrayGeometry(room, this).TrayBounds;

        public void Validate(RoomLayout room)
        {
            if (string.IsNullOrEmpty(id))
                throw new FormatException($"A fixture in room '{room.roomId}' is missing 'id'.");
            if (!IsBlock && !IsTray && !IsSensor)
                throw new FormatException($"Fixture '{id}' has unknown type '{type}' (Block | Tray | Sensor).");
            if (HasLook)
            {
                if (!IsBlock)
                    throw new FormatException($"Fixture '{id}' in room '{room.roomId}' has a 'look' but only Block fixtures can have one.");
                if (Array.IndexOf(Looks, look) < 0)
                    throw new FormatException(
                        $"Fixture '{id}' in room '{room.roomId}' has unknown look '{look}' ({string.Join(" | ", Looks)}).");
                if (room.IsRotatable)
                    throw new FormatException(
                        $"Fixture '{id}' in room '{room.roomId}' has a look, but furniture is not allowed in a rotatable room (it turns).");
            }
            if (!IsSensor && !string.IsNullOrEmpty(color))
                throw new FormatException($"Fixture '{id}' in room '{room.roomId}' sets color, which only sensors use.");
            if (IsSensor)
            {
                ValidateSensor(room);
                return;
            }
            if (IsTray)
            {
                if (FaceSide == WallSide.Ceiling && !room.ceiling)
                    throw new FormatException($"Tray '{id}' is on the ceiling of '{room.roomId}', which has none.");
                if (inner <= 0f || rim <= 0f || depth <= 0f)
                    throw new FormatException($"Tray '{id}' has invalid dimensions (inner {inner}, rim {rim}, depth {depth}).");
                // plate presence is judged by HasPlate: a missing plate may arrive as an empty object (clarification 5).
            }
            else if (size.x <= 0f || size.y <= 0f || size.z <= 0f)
            {
                throw new FormatException($"Fixture '{id}' has non-positive size {size}.");
            }

            // Must be entirely inside the interior, so a rotatable cube's outer bounds never change.
            Bounds bounds = GetBounds(room);
            if (bounds.min.x < -room.size.x * 0.5f || bounds.max.x > room.size.x * 0.5f
                || bounds.min.y < 0f || bounds.max.y > room.size.y
                || bounds.min.z < -room.size.z * 0.5f || bounds.max.z > room.size.z * 0.5f)
                throw new FormatException($"Fixture '{id}' must be entirely inside room '{room.roomId}'.");

            foreach (DoorLayout door in room.doors)
            {
                Bounds zone = GreyboxRoomSolver.DoorTriggerZone(room, door);
                if (bounds.min.x < zone.max.x && bounds.max.x > zone.min.x
                    && bounds.min.y < zone.max.y && bounds.max.y > zone.min.y
                    && bounds.min.z < zone.max.z && bounds.max.z > zone.min.z)
                    throw new FormatException(
                        $"Fixture '{id}' overlaps door '{door.socketId}' or its " +
                        $"{GreyboxRoomSolver.DoorTriggerZoneDepth:0.##} m trigger zone in room '{room.roomId}'.");
            }
        }

        void ValidateSensor(RoomLayout room)
        {
            if (!string.IsNullOrEmpty(color) && color != "amber" && color != "moonblue")
                throw new FormatException($"Sensor fixture '{id}' in room '{room.roomId}' has color '{color}' (amber | moonblue, or none).");
            WallSide side = FaceSide;
            Vector3 normal = FaceGeometry.Normal(side);
            if (side == WallSide.Ceiling && !room.ceiling)
                throw new FormatException($"Sensor fixture '{id}' is on the ceiling of '{room.roomId}', which has none.");
            if (Mathf.Abs(Vector3.Dot(center - FaceGeometry.InnerCenter(room, side), normal)) > 1e-3f)
                throw new FormatException($"Sensor fixture '{id}' must lie on the {side} inner surface of '{room.roomId}'.");
            Rect rect = FaceGeometry.Project(side, GetBounds(room));
            if (!FaceGeometry.Fits(room, side, rect))
                throw new FormatException($"Sensor fixture '{id}' must fit inside the {side} face of '{room.roomId}'.");
            foreach (DoorLayout door in room.doors)
                if (door.Side == side && rect.Overlaps(FaceGeometry.Project(side, GreyboxRoomSolver.DoorCut(room, door))))
                    throw new FormatException($"Sensor fixture '{id}' overlaps door '{door.socketId}'.");
            foreach (ApertureLayout aperture in room.apertures)
                if (aperture.Side == side && rect.Overlaps(aperture.FaceRect))
                    throw new FormatException($"Sensor fixture '{id}' overlaps aperture '{aperture.id}'.");
        }
    }

    /// <summary>SYS-14: a pressure plate in a tray; powers one or more sockets (cross-room allowed, SYS-35).</summary>
    [Serializable]
    public class PlateLayout
    {
        public string id;
        /// <summary>Socket ids powered by this plate. Targets are validated against the whole level.</summary>
        public List<string> powers = new List<string>();
        /// <summary>Ch5_Night_Amendment §4.4: once pressed it stays powered until a full restart (night levels only).</summary>
        public bool latch;
        /// <summary>Only a physical movable body can press this plate (e.g. a freight delivery tray).</summary>
        public bool objectOnly;
    }

    /// <summary>
    /// SYS-10 movable object (S7B Phase 1: data + validation only; Phase 2 spawns the MovableBody).
    /// Currently only the cube "Box".
    /// </summary>
    [Serializable]
    public class ObjectLayout
    {
        public const string BoxType = "Box";

        public string id;
        /// <summary>Currently only "Box".</summary>
        public string type;
        /// <summary>Room the object starts in.</summary>
        public string roomId;
        /// <summary>Room-local bottom centre (same convention as <see cref="GoalLayout.center"/>).</summary>
        public Vector3 position;
        /// <summary>Cube edge length in metres.</summary>
        public float size = 1f;

        public void Validate(LevelLayout level)
        {
            if (string.IsNullOrEmpty(id))
                throw new FormatException("An object is missing 'id'.");
            if (!string.Equals(type, BoxType, StringComparison.OrdinalIgnoreCase))
                throw new FormatException($"Object '{id}' has unknown type '{type}' (Box).");
            RoomLayout room = level.rooms.Find(r => r.roomId == roomId);
            if (room == null)
                throw new FormatException($"Object '{id}' names unknown room '{roomId}'.");
            if (size <= 0f)
                throw new FormatException($"Object '{id}' has non-positive size {size}.");

            // Box must sit inside the interior (touching walls is fine) and clear of every fixture.
            if (position.x - size * 0.5f < -room.size.x * 0.5f || position.x + size * 0.5f > room.size.x * 0.5f
                || position.y < 0f || position.y + size > room.size.y
                || position.z - size * 0.5f < -room.size.z * 0.5f || position.z + size * 0.5f > room.size.z * 0.5f)
                throw new FormatException($"Object '{id}' must be entirely inside room '{roomId}'.");

            var box = new Bounds(position + Vector3.up * (size * 0.5f), Vector3.one * size);
            foreach (FixtureLayout fixture in room.fixtures)
            {
                Bounds fb = fixture.GetBounds(room);
                if (box.min.x < fb.max.x && box.max.x > fb.min.x
                    && box.min.y < fb.max.y && box.max.y > fb.min.y
                    && box.min.z < fb.max.z && box.max.z > fb.min.z)
                    throw new FormatException($"Object '{id}' overlaps fixture '{fixture.id}' in room '{roomId}'.");
            }
        }
    }

    /// <summary>
    /// S10B: a straight path of glowing square tiles on an exterior room's gravity slab (decor: no collider).
    /// <see cref="from"/> / <see cref="to"/> are room-local points on the slab's inner surface; the path runs along
    /// one room axis.
    /// </summary>
    [Serializable]
    public class PathLayout
    {
        public string id;
        public Vector3 from;
        public Vector3 to;
        /// <summary>Tile edge (and path width) in metres.</summary>
        public float width = 1.2f;
        /// <summary>Gap between tiles along the path.</summary>
        public float gap = 0.3f;

        public void Validate(RoomLayout room)
        {
            if (string.IsNullOrEmpty(id))
                throw new FormatException($"A path in room '{room.roomId}' is missing 'id'.");
            if (width <= 0f || gap < 0f)
                throw new FormatException($"Path '{id}' has invalid width {width} / gap {gap}.");
            Vector3 g = room.GravityAxisDirection;
            Vector3 d = to - from;
            if (d.magnitude < width)
                throw new FormatException($"Path '{id}' is shorter than one tile.");
            if (Mathf.Abs(Vector3.Dot(d.normalized, g)) > 1e-4f || GravityAxis.Snap(d) != d.normalized)
                throw new FormatException($"Path '{id}' must run along one room axis on the gravity face.");
            float surface = Vector3.Dot(room.LocalPivot, g) + 0.5f * Vector3.Dot(room.size, new Vector3(
                Mathf.Abs(g.x), Mathf.Abs(g.y), Mathf.Abs(g.z)));
            Vector3 half = room.size * 0.5f;
            foreach (Vector3 p in new[] { from, to })
            {
                if (Mathf.Abs(Vector3.Dot(p, g) - surface) > 1e-3f)
                    throw new FormatException($"Path '{id}': point {p} is not on the gravity face of '{room.roomId}'.");
                Vector3 q = p - room.LocalPivot;
                if (Mathf.Abs(q.x) > half.x + 1e-3f || Mathf.Abs(q.y) > half.y + 1e-3f || Mathf.Abs(q.z) > half.z + 1e-3f)
                    throw new FormatException($"Path '{id}': point {p} is outside room '{room.roomId}'.");
            }
        }
    }

    public static class DoorKinds
    {
        public const string Fixed = "Fixed";
        public const string Reconfigurable = "Reconfigurable";
        public const string Fold = "Fold";
        public const string Cut = "Cut";
        /// <summary>Ch7 stage machinery §2: a scene-change door; only the prompt book (cues) changes its link.</summary>
        public const string Stage = "Stage";
    }
}
