using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch4 §1.1: the whole level's puzzle state in a serializable form (the checkpoint file). Holds the graph as
    /// <see cref="RoomGraph.SnapshotData"/> (links, folds in eviction order, cut and discovered sockets), the pose of
    /// every rotatable room (<see cref="RoomPose.Index"/>, plus <c>quarterTurns</c> for single-axis rooms), every box
    /// (id, world position and rotation, current room) and metadata: level id, hash of the level JSON
    /// (<see cref="LayoutHash"/>), checkpoint id, zone id, puzzle time and the action counters.
    /// Power is not stored: <see cref="Apply"/> takes the level's authored power and the caller recomputes plates and
    /// light afterwards, as Reset does. The player is not stored either: loading puts the player on the checkpoint spawn.
    /// <see cref="StateText"/> is a stable, sorted, line-per-fact dump for tests and debugging.
    /// </summary>
    [Serializable]
    public sealed class WorldSnapshot
    {
        public const int CurrentVersion = 1;

        [Serializable]
        public sealed class RoomPoseData
        {
            public string roomId;
            public int pose;
            /// <summary>Single-axis rooms: net +90° turns (0–3); dual-axis rooms: -1.</summary>
            public int quarterTurns;
        }

        [Serializable]
        public sealed class BoxData
        {
            public string id;
            public Vector3 position;
            public Quaternion rotation;
            /// <summary>The room the box is in now; empty when it is in none.</summary>
            public string roomId;
        }

        public int version = CurrentVersion;
        public string levelId;
        public string layoutHash;
        public string checkpointId;
        public string zoneId;
        public float elapsedSeconds;
        public int rotations, connects, folds, cuts, traversals;
        public RoomGraph.SnapshotData graph = new RoomGraph.SnapshotData();
        public List<RoomPoseData> rooms = new List<RoomPoseData>();
        public List<BoxData> boxes = new List<BoxData>();
        /// <summary>
        /// Ch4 §5.2: rooms the player has stood in (the scanner's floor plan draws them). Not puzzle state: not in
        /// <see cref="StateText"/>, not touched by <see cref="Apply"/>; <see cref="RoomVisitLog"/> restores it.
        /// </summary>
        public List<string> visited = new List<string>();

        // Zone lookup for StateText(zoneId): filled by Capture / Bind from the level layout; never serialized.
        [NonSerialized] Dictionary<string, string> m_SocketZone;
        [NonSerialized] Dictionary<string, string> m_RoomZone;
        [NonSerialized] Dictionary<string, string> m_BoxHomeZone;

        /// <summary>Hex SHA-256 of the level JSON text (UTF-8): a checkpoint only loads into the same level data.</summary>
        public static string LayoutHash(string levelJson)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(levelJson ?? ""));
                var text = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) text.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                return text.ToString();
            }
        }

        /// <summary>
        /// The live level: graph (power left out), rotatable rooms (sorted by id), boxes (sorted by id), metadata.
        /// <paramref name="layout"/> enables <see cref="StateText"/> with a zone filter.
        /// </summary>
        public static WorldSnapshot Capture(RoomGraphManager graph, IEnumerable<MovableBody> bodies, LevelLayout layout,
            string levelId, string layoutHash, string checkpointId, string zoneId, float elapsedSeconds,
            UndoHistory.ActionCounters counters)
        {
            if (graph == null) throw new ArgumentNullException(nameof(graph));
            var snapshot = new WorldSnapshot
            {
                levelId = levelId, layoutHash = layoutHash, checkpointId = checkpointId, zoneId = zoneId,
                elapsedSeconds = elapsedSeconds,
                rotations = counters.Rotations, connects = counters.Connects, folds = counters.Folds,
                cuts = counters.Cuts, traversals = counters.Traversals,
                graph = graph.Graph.Export(graph.Graph.TakeSnapshot())
            };
            snapshot.graph.powered.Clear(); // recomputed from plates and light on load
            foreach (RoomShell room in graph.Rooms)
                if (room != null && room.IsRotatable)
                    snapshot.rooms.Add(new RoomPoseData { roomId = room.RoomId, pose = room.Pose.Index, quarterTurns = room.QuarterTurns });
            snapshot.rooms.Sort((a, b) => string.CompareOrdinal(a.roomId, b.roomId));
            if (bodies != null)
                foreach (MovableBody body in bodies)
                {
                    if (body == null) continue;
                    RoomShell room = body.Room != null ? body.Room : graph.FindRoomContaining(body.transform.position);
                    snapshot.boxes.Add(new BoxData
                    {
                        id = body.Id, position = body.transform.position, rotation = body.transform.rotation,
                        roomId = room != null ? room.RoomId : ""
                    });
                }
            snapshot.boxes.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
            if (layout != null) snapshot.Bind(layout);
            return snapshot;
        }

        /// <summary>Zone membership for <see cref="StateText"/>: sockets (cut pairs by their pair's zone), rooms, box homes.</summary>
        public void Bind(LevelLayout layout)
        {
            if (layout == null) throw new ArgumentNullException(nameof(layout));
            m_SocketZone = new Dictionary<string, string>();
            m_RoomZone = new Dictionary<string, string>();
            m_BoxHomeZone = new Dictionary<string, string>();
            foreach (RoomLayout room in layout.rooms)
            {
                string zone = layout.ZoneOf(room.roomId);
                m_RoomZone[room.roomId] = zone;
                foreach (DoorLayout door in room.doors) m_SocketZone[door.socketId] = zone;
            }
            if (layout.cuts != null)
                foreach (ConnectionLayout pair in layout.cuts)
                {
                    string zone = layout.CutZoneOf(pair);
                    m_SocketZone[pair.a] = zone;
                    m_SocketZone[pair.b] = zone;
                }
            foreach (ObjectLayout obj in layout.objects)
                m_BoxHomeZone[obj.id] = layout.ZoneOf(obj.roomId);
        }

        public string ToJson() => JsonUtility.ToJson(this, prettyPrint: true);

        /// <summary>Parses a checkpoint file. Throws <see cref="FormatException"/> for anything that is not one.</summary>
        public static WorldSnapshot FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) throw new FormatException("Empty world snapshot.");
            WorldSnapshot snapshot;
            try { snapshot = JsonUtility.FromJson<WorldSnapshot>(json); }
            catch (Exception e) { throw new FormatException("World snapshot is not valid JSON: " + e.Message, e); }
            if (snapshot == null) throw new FormatException("World snapshot is empty.");
            if (snapshot.version != CurrentVersion)
                throw new FormatException($"World snapshot version {snapshot.version} is not {CurrentVersion}.");
            if (string.IsNullOrEmpty(snapshot.levelId)) throw new FormatException("World snapshot has no level id.");
            snapshot.graph ??= new RoomGraph.SnapshotData();
            snapshot.graph.links ??= new List<RoomGraph.SnapshotLink>();
            snapshot.graph.folds ??= new List<RoomGraph.SnapshotLink>();
            snapshot.graph.cut ??= new List<string>();
            snapshot.graph.discovered ??= new List<string>();
            snapshot.graph.powered ??= new List<string>();
            snapshot.rooms ??= new List<RoomPoseData>();
            snapshot.boxes ??= new List<BoxData>();
            snapshot.visited ??= new List<string>();
            return snapshot;
        }

        /// <summary>
        /// Puts shells, graph and boxes into the saved state, in Reset's order (shells → graph → boxes). Everything is
        /// checked first (unknown room / box / socket, inconsistent graph, bad pose → <see cref="FormatException"/>) and
        /// nothing changes unless all of it is valid. Power starts from <paramref name="authoredPower"/> (the level-start
        /// graph snapshot); the caller then resets traversal, places the player, syncs physics and recomputes the beams.
        /// Every rotatable room not listed goes back to its initial pose; every box not listed to its authored pose.
        /// </summary>
        public void Apply(RoomGraphManager graph, IEnumerable<MovableBody> bodies, RoomGraph.Snapshot authoredPower)
        {
            if (graph == null) throw new ArgumentNullException(nameof(graph));
            var data = new RoomGraph.SnapshotData
            {
                links = this.graph.links, folds = this.graph.folds, cut = this.graph.cut,
                discovered = this.graph.discovered,
                powered = authoredPower != null ? graph.Graph.Export(authoredPower).powered : new List<string>()
            };
            RoomGraph.Snapshot target = graph.Graph.Import(data); // throws FormatException, changes nothing

            var shells = new Dictionary<string, RoomShell>();
            foreach (RoomShell room in graph.Rooms) if (room != null) shells[room.RoomId] = room;
            var poses = new Dictionary<RoomShell, RoomPoseData>();
            foreach (RoomPoseData pose in rooms)
            {
                if (pose == null || pose.roomId == null || !shells.TryGetValue(pose.roomId, out RoomShell shell))
                    throw new FormatException($"World snapshot names unknown room '{pose?.roomId}'.");
                if (!shell.IsRotatable) throw new FormatException($"World snapshot rotates fixed room '{pose.roomId}'.");
                if (pose.pose < 0 || pose.pose >= RoomPose.All24.Count)
                    throw new FormatException($"World snapshot pose {pose.pose} of '{pose.roomId}' is out of range.");
                if (shell.ActiveTransaction != null && shell.ActiveTransaction.IsOpen)
                    throw new InvalidOperationException($"Room '{pose.roomId}' is mid-rotation.");
                poses[shell] = pose;
            }
            var byId = new Dictionary<string, MovableBody>();
            if (bodies != null) foreach (MovableBody body in bodies) if (body != null) byId[body.Id] = body;
            var placed = new Dictionary<MovableBody, (BoxData box, RoomShell room)>();
            foreach (BoxData box in boxes)
            {
                if (box == null || box.id == null || !byId.TryGetValue(box.id, out MovableBody body))
                    throw new FormatException($"World snapshot names unknown box '{box?.id}'.");
                RoomShell room = null;
                if (!string.IsNullOrEmpty(box.roomId) && !shells.TryGetValue(box.roomId, out room))
                    throw new FormatException($"World snapshot puts box '{box.id}' in unknown room '{box.roomId}'.");
                if (!IsFinite(box.position) || !IsFinite(box.rotation))
                    throw new FormatException($"World snapshot box '{box.id}' has a non-finite pose.");
                placed[body] = (box, room);
            }

            foreach (RoomShell shell in shells.Values)
            {
                if (!shell.IsRotatable) continue;
                if (poses.TryGetValue(shell, out RoomPoseData pose)) shell.PlaceSavedPose(pose.pose, pose.quarterTurns);
                else shell.ResetPose();
            }
            graph.RestoreSnapshot(target);
            foreach (MovableBody body in byId.Values)
            {
                if (placed.TryGetValue(body, out var entry))
                    body.PlaceSaved(entry.box.position, Quaternion.Normalize(entry.box.rotation), entry.room);
                else body.ResetToInitial();
            }
        }

        static bool IsFinite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
        static bool IsFinite(Quaternion q) => float.IsFinite(q.x) && float.IsFinite(q.y) && float.IsFinite(q.z)
                                              && float.IsFinite(q.w) && (q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w) > 1e-6f;

        /// <summary>
        /// One line per fact, sorted: <c>link</c>, <c>fold</c> (with its index in eviction order), <c>cut</c>,
        /// <c>discovered</c>, <c>room</c> pose, <c>box</c> (room, position rounded to 1 mm, rotation in whole degrees).
        /// With <paramref name="zoneId"/>: only that zone's facts — links / folds with an end in the zone (fold
        /// indices counted among those), sockets of the zone, rotatable rooms of the zone, boxes whose home is the zone.
        /// The metadata and the player are not part of it. A zone filter needs <see cref="Bind"/> (or <see cref="Capture"/>
        /// with a layout).
        /// </summary>
        public string StateText(string zoneId = null)
        {
            if (zoneId != null && m_SocketZone == null)
                throw new InvalidOperationException("StateText(zone) needs the level layout: call Bind first.");
            bool Socket(string id) => zoneId == null || (m_SocketZone.TryGetValue(id ?? "", out string z) && z == zoneId);
            bool Room(string id) => zoneId == null || (m_RoomZone.TryGetValue(id ?? "", out string z) && z == zoneId);
            bool Box(string id) => zoneId == null || (m_BoxHomeZone.TryGetValue(id ?? "", out string z) && z == zoneId);

            var lines = new List<string>();
            foreach (RoomGraph.SnapshotLink link in graph.links)
                if (Socket(link.a) || Socket(link.b)) lines.Add($"link {Ordered(link.a, link.b)}");
            int index = 0;
            foreach (RoomGraph.SnapshotLink fold in graph.folds)
                if (Socket(fold.a) || Socket(fold.b)) lines.Add($"fold {index++} {Ordered(fold.a, fold.b)}");
            foreach (string id in graph.cut) if (Socket(id)) lines.Add($"cut {id}");
            foreach (string id in graph.discovered) if (Socket(id)) lines.Add($"discovered {id}");
            foreach (RoomPoseData pose in rooms)
                if (Room(pose.roomId)) lines.Add($"room {pose.roomId} pose={pose.pose} turns={pose.quarterTurns}");
            foreach (BoxData box in boxes)
                if (Box(box.id))
                {
                    Vector3 e = box.rotation.eulerAngles;
                    lines.Add($"box {box.id} room={(string.IsNullOrEmpty(box.roomId) ? "-" : box.roomId)} " +
                              $"pos={Mm(box.position.x)},{Mm(box.position.y)},{Mm(box.position.z)} " +
                              $"rot={Deg(e.x)},{Deg(e.y)},{Deg(e.z)}");
                }
            lines.Sort(StringComparer.Ordinal);
            return string.Join("\n", lines);
        }

        static string Ordered(string a, string b) =>
            string.CompareOrdinal(a, b) <= 0 ? $"{a} <-> {b}" : $"{b} <-> {a}";

        static string Mm(float metres)
        {
            double mm = Math.Round(metres * 1000.0, MidpointRounding.AwayFromZero);
            if (mm == 0) mm = 0; // no "-0.000"
            return (mm / 1000.0).ToString("F3", CultureInfo.InvariantCulture);
        }

        static string Deg(float degrees)
        {
            double d = Math.Round(degrees, MidpointRounding.AwayFromZero) % 360.0;
            if (d < 0) d += 360.0;
            if (d == 0) d = 0;
            return d.ToString("F0", CultureInfo.InvariantCulture);
        }
    }
}
