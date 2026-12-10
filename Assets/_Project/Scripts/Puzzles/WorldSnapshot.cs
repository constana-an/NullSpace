using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using NullSpace.Core;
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
    ///
    /// Version 2 (Ch5 §1.3 / §2.3 / §3.3) adds the room scale of every scalable room (<see cref="scales"/>), the step of
    /// every mirror (<see cref="mirrors"/>), the anamorph figures that are real (<see cref="figures"/>) and, in the graph,
    /// the concealed sockets already revealed. Version 1 files still load: no scales (every room at its initial ×1
    /// default), mirrors at their initial step, nothing revealed.
    ///
    /// Version 3 (Ch5_Mirror_Continuous_Amendment §2, 2026-11-24): a mirror is stored by its yaw (<c>yaw</c>, degrees).
    /// Version 2 files still load without crashing: their legacy <c>step</c> can no longer be converted, so
    /// <see cref="MirrorYaws"/> puts those mirrors at <c>initialYaw</c> with one warning.
    ///
    /// Ch5_Night_Amendment §4.8 adds <see cref="time"/>, the lit <see cref="nightStars"/> and the <see cref="latched"/>
    /// power sources (still version 3: the fields are additive). Files without them load as Day, no stars, nothing
    /// latched (the runtime then latches whatever is powered now). Zone resets never touch them.
    ///
    /// Version 4 (Ch6_Mechanics_Contract §1.4, P0): <see cref="melted"/>, the ids of the ice blocks already melted
    /// (melting in progress is not saved). Version 1–3 files load with nothing melted.
    /// </summary>
    [Serializable]
    public sealed class WorldSnapshot
    {
        public const int CurrentVersion = 4;
        /// <summary>The oldest checkpoint format <see cref="FromJson"/> still reads.</summary>
        public const int OldestVersion = 1;

        [Serializable]
        public sealed class RoomPoseData
        {
            public string roomId;
            public int pose;
            /// <summary>Single-axis rooms: net +90° turns (0–3); dual-axis rooms: -1.</summary>
            public int quarterTurns;
        }

        /// <summary>Ch5 §1.3: one scalable room's level (<see cref="ScaleLevel"/> name: Half | One | Double).</summary>
        [Serializable]
        public sealed class RoomScaleData
        {
            public string roomId;
            public string level;
        }

        /// <summary>Ch5 §3.3: one mirror's state: its yaw (v3); <c>step</c> is what v2 files hold.</summary>
        [Serializable]
        public sealed class MirrorStepData
        {
            public string id;
            /// <summary>v2 only: the step index (v3 writes -1).</summary>
            public int step = -1;
            /// <summary>v3: the committed yaw, degrees.</summary>
            public float yaw;
        }

        [Serializable]
        public sealed class BoxData
        {
            public string id;
            public Vector3 position;
            public Quaternion rotation;
            /// <summary>The room the box is in now; empty when it is in none.</summary>
            public string roomId;
            /// <summary>
            /// Issue #74 (additive, still v4): the box was circling an ice loop when saved — the lap's door pairs
            /// ("A&gt;B,A&gt;B"). position / rotation / roomId above are then the loop's entry point, not the box's
            /// mid-lap pose. Empty = not looping.
            /// </summary>
            public string loop = "";
            /// <summary>Issue #74: the slide velocity that puts the box back on the loop on load.</summary>
            public Vector3 loopVelocity;
        }

        /// <summary>
        /// Ch6 P2 §6.4 a settled footprint trail (additive, still version 4): phase "Recorded" | "Held" | "Broken" and
        /// the print path centres as room-local x, z pairs. Trails not listed are empty.
        /// </summary>
        [Serializable]
        public sealed class FootprintData
        {
            public string id;
            public string roomId;
            public string phase;
            public List<float> points = new List<float>();
        }

        /// <summary>
        /// Ch6 P2 §7.4 where a shoji lantern is (additive, still version 4): <c>at</c> = "hand" | "socket" | "floor";
        /// <c>socket</c> for a stand, <c>roomId</c> (the stand's room / the floor's room; empty in hand), room-local
        /// <c>position</c> and <c>yaw</c> on the floor. Lanterns not listed are at their level-start place.
        /// </summary>
        [Serializable]
        public sealed class LampData
        {
            public string id;
            public string at;
            public string socket;
            public string roomId;
            public Vector3 position;
            public float yaw;
        }

        /// <summary>
        /// Ch7 carry §4 where an item is (additive, still version 4): <c>at</c> = "hand" | "slot"; <c>slot</c> and its
        /// <c>roomId</c> for a slot (empty in hand). Items not listed are in their level-start slot. Locks are not stored:
        /// a locking slot is locked exactly while it holds an item.
        /// </summary>
        /// <summary>Ch7 stage machinery §3 a follow spot's aim index (additive, still v4). Not listed = initial aim.</summary>
        [Serializable]
        public sealed class SpotData
        {
            public string id;
            public int aim;
        }

        [Serializable]
        public sealed class ItemData
        {
            public string id;
            public string at;
            public string slot;
            public string roomId;
        }

        /// <summary>
        /// Ch6 P2 §8.0.8 the stop a moving platform stands on (additive, still version 4). Saves never happen while a
        /// platform moves. Platforms not listed are on their initial stop.
        /// </summary>
        [Serializable]
        public sealed class PlatformData
        {
            public string id;
            public string roomId;
            public int stop;
        }

        /// <summary>Ch6 P2 §9.6 a pool valve (additive, still version 4): where its water is (or heads), and how far it got.</summary>
        [Serializable]
        public sealed class PoolValveData
        {
            public string id;
            public string roomId;
            /// <summary>The pool the water is in, or is moving into.</summary>
            public string full;
            /// <summary>The transfer was not finished (a checkpoint is never written then; a restore finishes it).</summary>
            public bool moving;
            /// <summary>0 = all in the valve's first pool, 1 = all in its second.</summary>
            public float progress;
        }

        /// <summary>Ch6 P2 §9.6 a pool inlet (additive, still version 4).</summary>
        [Serializable]
        public sealed class PoolInletData
        {
            public string id;
            public string roomId;
            public bool open;
        }

        /// <summary>Ch6 P2 §8.6 the snow in a hanging bucket (additive, still version 4): fill 0–1. Buckets not listed are empty.</summary>
        [Serializable]
        public sealed class SnowBucketData
        {
            public string id;
            public string roomId;
            public float fill;
        }

        public int version = CurrentVersion;
        public string levelId;
        public string layoutHash;
        public string checkpointId;
        public string zoneId;
        public float elapsedSeconds;
        public int rotations, connects, folds, cuts, traversals;
        /// <summary>Ch5 (M4); absent in older saves = 0.</summary>
        public int scaleMoves, mirrorTurns;
        public RoomGraph.SnapshotData graph = new RoomGraph.SnapshotData();
        public List<RoomPoseData> rooms = new List<RoomPoseData>();
        public List<BoxData> boxes = new List<BoxData>();
        /// <summary>Ch5 §1.3 (v2): the level of every scalable room, sorted by room id. A room not listed is at its initial level.</summary>
        public List<RoomScaleData> scales = new List<RoomScaleData>();
        /// <summary>Ch5 §3.3 (v2): every mirror's step, sorted by id. A mirror not listed is at its initial step.</summary>
        public List<MirrorStepData> mirrors = new List<MirrorStepData>();
        /// <summary>Ch5 §2.3 (v2): ids of the anamorph figures that are real (doors and bridges), sorted.</summary>
        public List<string> figures = new List<string>();
        /// <summary>
        /// Ch4 §5.2: rooms the player has stood in (the scanner's floor plan draws them). Not puzzle state: not in
        /// <see cref="StateText"/>, not touched by <see cref="Apply"/>; <see cref="RoomVisitLog"/> restores it.
        /// </summary>
        public List<string> visited = new List<string>();
        /// <summary>Ch5_Night_Amendment §4.8: "Day" | "Night"; empty (older files) = Day.</summary>
        public string time = "";
        /// <summary>Ch6 phase 2 §1.5: the act id; empty (older files, levels without acts) = the first act.</summary>
        public string act = "";
        /// <summary>Ch5_Night_Amendment §4.8: lit night star ids, sorted.</summary>
        public List<string> nightStars = new List<string>();
        /// <summary>Ch5_Night_Amendment §4.8: latched power source ids (sensors / plates with latch), sorted.</summary>
        public List<string> latched = new List<string>();
        /// <summary>Ch6 §1.4 (v4): ids of the melted ice blocks, sorted. Older files = none melted.</summary>
        public List<string> melted = new List<string>();
        /// <summary>Ch6 P2 §6.4 (additive, still v4): settled footprint trails, sorted by id. Older files = none.</summary>
        public List<FootprintData> footprints = new List<FootprintData>();
        /// <summary>Ch6 P2 §7.4 (additive, still v4): every shoji lantern's place, sorted by id. Older files = level start.</summary>
        public List<LampData> lamps = new List<LampData>();
        /// <summary>Ch7 carry §4 (additive, still v4): every item's place, sorted by id. Older files = level start.</summary>
        public List<ItemData> items = new List<ItemData>();
        /// <summary>Ch7 stage machinery §3 (additive, still v4): follow-spot aims, sorted by id. Older files = initial aims.</summary>
        public List<SpotData> spots = new List<SpotData>();
        /// <summary>Ch6 P2 §8.0.8 (additive, still v4): every moving platform's stop, sorted by id. Older files = initial stops.</summary>
        public List<PlatformData> platforms = new List<PlatformData>();
        /// <summary>Ch6 P2 §8.6 (additive, still v4): snow buckets that hold snow, sorted by id. Older files = all empty.</summary>
        public List<SnowBucketData> snowBuckets = new List<SnowBucketData>();
        /// <summary>Ch4 campus stars (additive, still v4): earned optional star ids, sorted. Older files = none.</summary>
        public List<string> schoolStars = new List<string>();
        /// <summary>Ch4 lobby dismissal bell (additive, still v4): true if rung. Older files = false.</summary>
        public bool schoolBellRung;
        /// <summary>Ch6 P2 §9.6 (additive, still v4): every pool valve / inlet, sorted by id. Not listed (older files) = level start.</summary>
        public List<PoolValveData> poolValves = new List<PoolValveData>();
        public List<PoolInletData> poolInlets = new List<PoolInletData>();

        /// <summary>The saved time (an unreadable value reads as Day; <see cref="ValidateMechanics"/> rejects it).</summary>
        public TimeOfDay Time => LevelTime.TryParse(time, out TimeOfDay t) ? t : TimeOfDay.Day;

        // Zone lookup for StateText(zoneId): filled by Capture / Bind from the level layout; never serialized.
        [NonSerialized] Dictionary<string, string> m_SocketZone;
        [NonSerialized] Dictionary<string, string> m_RoomZone;
        [NonSerialized] Dictionary<string, string> m_BoxHomeZone;
        [NonSerialized] Dictionary<string, string> m_MirrorZone;
        [NonSerialized] Dictionary<string, string> m_IceZone;
        [NonSerialized] Dictionary<string, string> m_FigureZone;
        [NonSerialized] Dictionary<string, string> m_StarZone;
        [NonSerialized] Dictionary<string, string> m_SourceZone;
        /// <summary>Loaded from a v2 file: <see cref="mirrors"/> hold steps, not yaws.</summary>
        [NonSerialized] bool m_MirrorStepsOnly;
        [NonSerialized] HashSet<string> m_WarnedV2Mirrors;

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
                scaleMoves = counters.Scales, mirrorTurns = counters.MirrorTurns,
                graph = graph.Graph.Export(graph.Graph.TakeSnapshot())
            };
            snapshot.graph.powered.Clear(); // recomputed from plates and light on load
            foreach (RoomShell room in graph.Rooms)
                if (room != null && room.IsRotatable)
                    snapshot.rooms.Add(new RoomPoseData { roomId = room.RoomId, pose = room.Pose.Index, quarterTurns = room.QuarterTurns });
            snapshot.rooms.Sort((a, b) => string.CompareOrdinal(a.roomId, b.roomId));
            foreach (RoomShell room in graph.Rooms)
                if (room != null && room.IsScalable)
                    snapshot.scales.Add(new RoomScaleData { roomId = room.RoomId, level = room.CurrentScale.ToString() });
            snapshot.scales.Sort((a, b) => string.CompareOrdinal(a.roomId, b.roomId));
            if (bodies != null)
                foreach (MovableBody body in bodies)
                {
                    if (body == null) continue;
                    // Issue #74: a box circling an ice loop is saved "on loop L" (the lap's doors + its entry point);
                    // the mid-lap pose is not settled state — the load resumes the loop from the entry point.
                    if (body.TryGetLoopState(out MovableBody.LoopState loopState))
                    {
                        snapshot.boxes.Add(new BoxData
                        {
                            id = body.Id, position = loopState.EntryPosition, rotation = loopState.EntryRotation,
                            roomId = loopState.EntryRoomId ?? "", loop = loopState.Doors, loopVelocity = loopState.EntryVelocity
                        });
                        continue;
                    }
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
                foreach (DoorLayout door in room.DoorsAndFaces()) m_SocketZone[door.socketId] = zone;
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
            m_MirrorZone = new Dictionary<string, string>();
            m_FigureZone = new Dictionary<string, string>();
            if (layout.mirrors != null)
                foreach (MirrorLayout mirror in layout.mirrors) m_MirrorZone[mirror.id] = layout.ZoneOf(mirror.roomId);
            if (layout.figures != null)
                foreach (FigureLayout figure in layout.figures) m_FigureZone[figure.id] = layout.ZoneOf(layout.FigureRoomId(figure));
            m_IceZone = new Dictionary<string, string>();
            foreach (RoomLayout room in layout.rooms)
                if (room.ice != null)
                    foreach (IceLayout ice in room.ice)
                        if (ice?.id != null) m_IceZone[ice.id] = layout.ZoneOf(room.roomId);
            m_StarZone = new Dictionary<string, string>();
            if (layout.nightStars != null)
                foreach (NightStarLayout star in layout.nightStars)
                    if (star?.id != null) m_StarZone[star.id] = star.zone;
            m_SourceZone = new Dictionary<string, string>();
            foreach (RoomLayout room in layout.rooms)
                foreach (FixtureLayout fixture in room.fixtures)
                {
                    if (fixture.IsSensor && fixture.id != null) m_SourceZone[fixture.id] = layout.ZoneOf(room.roomId);
                    else if (fixture.HasPlate) m_SourceZone[fixture.plate.id] = layout.ZoneOf(room.roomId);
                }
        }

        /// <summary>
        /// Ch5 (v2): records the chapter 5 mechanism state the runtime owns (the graph part — revealed sockets — comes
        /// from <see cref="Capture"/>). Replaces the lists and sorts them by id; null = none.
        /// </summary>
        public void RecordMechanics(IEnumerable<(string roomId, ScaleLevel level)> roomScales,
            IEnumerable<(string mirrorId, float yaw)> mirrorYaws, IEnumerable<string> realFigures)
        {
            scales = new List<RoomScaleData>();
            if (roomScales != null)
                foreach (var (roomId, level) in roomScales) scales.Add(new RoomScaleData { roomId = roomId, level = level.ToString() });
            scales.Sort((a, b) => string.CompareOrdinal(a.roomId, b.roomId));
            RecordMirrorYaws(mirrorYaws?.Select(m => new KeyValuePair<string, float>(m.mirrorId, m.yaw)));
            figures = realFigures != null ? new List<string>(realFigures) : new List<string>();
            figures.Sort(StringComparer.Ordinal);
        }

        /// <summary>Ch6 §1.4 (v4): replaces only <see cref="melted"/> (sorted, distinct); null = nothing melted.</summary>
        public void RecordMelted(IEnumerable<string> ids)
        {
            melted = ids != null ? ids.Where(id => !string.IsNullOrEmpty(id)).Distinct(StringComparer.Ordinal).ToList() : new List<string>();
            melted.Sort(StringComparer.Ordinal);
        }

        /// <summary>Ch6 P2 §6.4: replaces only <see cref="footprints"/> (sorted by id); null = no trails.</summary>
        public void RecordFootprints(IEnumerable<FootprintData> trails)
        {
            footprints = trails != null ? trails.Where(t => t != null && !string.IsNullOrEmpty(t.id)).ToList() : new List<FootprintData>();
            footprints.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
        }

        /// <summary>Ch6 P2 §8.0.8: replaces only <see cref="platforms"/> (sorted by id); null = none.</summary>
        public void RecordPlatforms(IEnumerable<PlatformData> list)
        {
            platforms = list != null ? list.Where(p => p != null && !string.IsNullOrEmpty(p.id)).ToList() : new List<PlatformData>();
            platforms.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
        }

        /// <summary>Ch6 P2 §8.6: replaces only <see cref="snowBuckets"/> (sorted by id); null = none.</summary>
        public void RecordSnowBuckets(IEnumerable<SnowBucketData> list)
        {
            snowBuckets = list != null ? list.Where(b => b != null && !string.IsNullOrEmpty(b.id)).ToList() : new List<SnowBucketData>();
            snowBuckets.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
        }

        /// <summary>Ch4 optional campus stars + lobby dismissal bell state.</summary>
        public void RecordSchoolExtras(IEnumerable<string> stars, bool bellRung)
        {
            schoolStars = stars != null ? stars.Where(s => !string.IsNullOrEmpty(s)).Distinct(StringComparer.Ordinal).OrderBy(s => s, StringComparer.Ordinal).ToList() : new List<string>();
            schoolBellRung = bellRung;
        }

        /// <summary>Ch6 P2 §9.6: replaces only <see cref="poolValves"/> and <see cref="poolInlets"/> (sorted by id); null = none.</summary>
        public void RecordWater(IEnumerable<PoolValveData> valves, IEnumerable<PoolInletData> inlets)
        {
            poolValves = valves != null ? valves.Where(v => v != null && !string.IsNullOrEmpty(v.id)).ToList() : new List<PoolValveData>();
            poolValves.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
            poolInlets = inlets != null ? inlets.Where(n => n != null && !string.IsNullOrEmpty(n.id)).ToList() : new List<PoolInletData>();
            poolInlets.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
        }

        /// <summary>Ch7 stage machinery §3: replaces only <see cref="spots"/> (sorted by id).</summary>
        public void RecordSpots(IReadOnlyDictionary<string, int> aims)
        {
            spots = aims != null ? aims.Select(p => new SpotData { id = p.Key, aim = p.Value }).ToList() : new List<SpotData>();
            spots.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
        }

        public Dictionary<string, int> SpotAims()
        {
            var d = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (SpotData s in spots ?? new List<SpotData>()) if (s?.id != null) d[s.id] = s.aim;
            return d;
        }

        /// <summary>Ch7 carry §4: replaces only <see cref="items"/> (sorted by id); null = none.</summary>
        public void RecordItems(IEnumerable<ItemData> list)
        {
            items = list != null ? list.Where(i => i != null && !string.IsNullOrEmpty(i.id)).ToList() : new List<ItemData>();
            items.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
        }

        /// <summary>Ch6 P2 §7.4: replaces only <see cref="lamps"/> (sorted by id); null = none.</summary>
        public void RecordLamps(IEnumerable<LampData> list)
        {
            lamps = list != null ? list.Where(l => l != null && !string.IsNullOrEmpty(l.id)).ToList() : new List<LampData>();
            lamps.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
        }

        /// <summary>
        /// Ch5 §3.3 (v2): replaces only <see cref="mirrors"/> (sorted by id), leaving scales and figures as they are, so
        /// each mechanism's runtime records its own part. Null = none.
        /// </summary>
        public void RecordMirrorYaws(IEnumerable<KeyValuePair<string, float>> yaws)
        {
            mirrors = new List<MirrorStepData>();
            if (yaws != null)
                foreach (KeyValuePair<string, float> m in yaws) mirrors.Add(new MirrorStepData { id = m.Key, step = -1, yaw = m.Value });
            mirrors.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
            m_MirrorStepsOnly = false;
        }

        /// <summary>
        /// Ch5 §2.3 (v2): replaces only <see cref="figures"/> (sorted), leaving scales and mirrors as they are — the anamorph
        /// runtime records its own part (<see cref="AnamorphSystem.CaptureRealFigures"/>). Null = none.
        /// </summary>
        public void RecordRealFigures(IEnumerable<string> realFigures)
        {
            figures = realFigures != null ? new List<string>(realFigures) : new List<string>();
            figures.Sort(StringComparer.Ordinal);
        }

        /// <summary>
        /// Ch5_Night_Amendment §4.8: records the night state the runtime owns (time, lit stars, latched sources). Lists are
        /// sorted; null = none.
        /// </summary>
        public void RecordNight(TimeOfDay timeOfDay, IEnumerable<string> litStars, IEnumerable<string> latchedSources)
        {
            time = LevelTime.ToText(timeOfDay);
            nightStars = litStars != null ? new List<string>(litStars) : new List<string>();
            nightStars.Sort(StringComparer.Ordinal);
            latched = latchedSources != null ? new List<string>(latchedSources) : new List<string>();
            latched.Sort(StringComparer.Ordinal);
        }

        /// <summary>Ch7 §8: the latched sources of a level that latches without a night (sorted; null = none).</summary>
        public void RecordLatched(IEnumerable<string> latchedSources)
        {
            latched = latchedSources != null ? new List<string>(latchedSources) : new List<string>();
            latched.Sort(StringComparer.Ordinal);
        }

        /// <summary>
        /// Ch5 §3.3: the saved mirror yaws by id (a mirror not listed is at its initial yaw). A v2 file's <c>step</c>
        /// can no longer be converted: that mirror goes to its <see cref="MirrorLayout.initialYaw"/> with one warning.
        /// </summary>
        public Dictionary<string, float> MirrorYaws(LevelLayout layout)
        {
            var yaws = new Dictionary<string, float>(StringComparer.Ordinal);
            if (mirrors == null) return yaws;
            foreach (MirrorStepData m in mirrors)
            {
                if (m == null || m.id == null) continue;
                if (!m_MirrorStepsOnly) { yaws[m.id] = m.yaw; continue; }
                MirrorLayout mirror = layout?.mirrors?.Find(x => x.id == m.id);
                if (mirror == null) continue;
                yaws[m.id] = mirror.initialYaw;
                if ((m_WarnedV2Mirrors ??= new HashSet<string>(StringComparer.Ordinal)).Add(mirror.id))
                    Debug.LogWarning($"World snapshot v2 mirror '{mirror.id}' step {m.step} can no longer be converted; using initialYaw {mirror.initialYaw}.");
            }
            return yaws;
        }

        /// <summary>
        /// Ch5 (v2): checks the chapter 5 lists against the level: known scalable rooms at an allowed level, known
        /// mirrors within yawRange (v2 step entries are reset to initialYaw when applied), known figures, each id once.
        /// Throws <see cref="FormatException"/> (treated like a corrupt checkpoint). The runtime calls this before applying them.
        /// </summary>
        public void ValidateMechanics(LevelLayout layout)
        {
            if (layout == null) throw new ArgumentNullException(nameof(layout));
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (RoomScaleData scale in scales)
            {
                RoomLayout room = scale != null ? layout.Room(scale.roomId) : null;
                if (room == null) throw new FormatException($"World snapshot scales unknown room '{scale?.roomId}'.");
                if (!room.IsScalable) throw new FormatException($"World snapshot scales fixed-size room '{room.roomId}'.");
                if (!seen.Add("room " + room.roomId)) throw new FormatException($"World snapshot scales room '{room.roomId}' twice.");
                if (!RoomScaleMath.TryParse(scale.level, out ScaleLevel level) || !room.scale.Levels.Contains(level))
                    throw new FormatException($"World snapshot puts room '{room.roomId}' at level '{scale.level}', which it does not allow.");
            }
            foreach (MirrorStepData step in mirrors)
            {
                MirrorLayout mirror = step != null && layout.mirrors != null ? layout.mirrors.Find(m => m.id == step.id) : null;
                if (mirror == null) throw new FormatException($"World snapshot names unknown mirror '{step?.id}'.");
                if (!seen.Add("mirror " + mirror.id)) throw new FormatException($"World snapshot lists mirror '{mirror.id}' twice.");
                if (!m_MirrorStepsOnly && (float.IsNaN(step.yaw) || step.yaw < mirror.YawMin - 1e-3f || step.yaw > mirror.YawMax + 1e-3f))
                    throw new FormatException($"World snapshot yaw {step.yaw} of mirror '{mirror.id}' is outside its yawRange.");
            }
            foreach (string id in figures)
            {
                if (id == null || layout.figures == null || layout.figures.Find(f => f.id == id) == null)
                    throw new FormatException($"World snapshot names unknown figure '{id}'.");
                if (!seen.Add("figure " + id)) throw new FormatException($"World snapshot lists figure '{id}' twice.");
            }
            // Ch6 §1.4 (v4): every melted id is an ice block of the level, listed once.
            foreach (string id in melted ?? new List<string>())
            {
                bool known = id != null && layout.rooms.Exists(r => r.ice != null && r.ice.Exists(i => i != null && i.id == id));
                if (!known) throw new FormatException($"World snapshot names unknown ice '{id}'.");
                if (!seen.Add("ice " + id)) throw new FormatException($"World snapshot lists ice '{id}' twice.");
            }
            // Ch6 P2 §6.4: known trails in their own room, a settled phase, whole x / z pairs, each id once.
            foreach (FootprintData trail in footprints ?? new List<FootprintData>())
            {
                (RoomLayout trailRoom, FootprintLayout trailLayout) = layout.FindFootprints(trail?.id);
                if (trailLayout == null) throw new FormatException($"World snapshot names unknown footprints '{trail?.id}'.");
                if (trailRoom.roomId != trail.roomId)
                    throw new FormatException($"World snapshot puts footprints '{trail.id}' in room '{trail.roomId}' (it is in '{trailRoom.roomId}').");
                if (trail.phase != nameof(FootprintPhase.Recorded) && trail.phase != nameof(FootprintPhase.Held) && trail.phase != nameof(FootprintPhase.Broken))
                    throw new FormatException($"World snapshot footprints '{trail.id}' has phase '{trail.phase}' (Recorded | Held | Broken).");
                int n = trail.points?.Count ?? 0;
                if (n == 0 || n % 2 != 0 || n > 2 * FootprintRules.MaxPrints)
                    throw new FormatException($"World snapshot footprints '{trail.id}' has {n} coordinates (x, z pairs, 1–{FootprintRules.MaxPrints} prints).");
                if (!seen.Add("footprints " + trail.id)) throw new FormatException($"World snapshot lists footprints '{trail.id}' twice.");
            }
            // Ch6 P2 §7.4: known lanterns, a known place, a known stand in its own room / a non-rotating floor room, each id once,
            // each stand at most one lantern, at most one lantern in hand.
            var heldStands = new HashSet<string>(StringComparer.Ordinal);
            int inHand = 0;
            foreach (LampData lamp in lamps ?? new List<LampData>())
            {
                if (layout.FindLamp(lamp?.id).lamp == null) throw new FormatException($"World snapshot names unknown lamp '{lamp?.id}'.");
                if (!seen.Add("lamp " + lamp.id)) throw new FormatException($"World snapshot lists lamp '{lamp.id}' twice.");
                switch (lamp.at)
                {
                    case "hand":
                        if (++inHand > 1) throw new FormatException($"World snapshot has more than one lamp in hand ('{lamp.id}').");
                        break;
                    case "socket":
                        (RoomLayout standRoom, LampSocketLayout stand) = layout.FindLampSocket(lamp.socket);
                        if (stand == null) throw new FormatException($"World snapshot puts lamp '{lamp.id}' on unknown lamp socket '{lamp.socket}'.");
                        if (standRoom.roomId != lamp.roomId)
                            throw new FormatException($"World snapshot puts lamp socket '{lamp.socket}' in room '{lamp.roomId}' (it is in '{standRoom.roomId}').");
                        if (!heldStands.Add(lamp.socket)) throw new FormatException($"World snapshot puts two lamps on lamp socket '{lamp.socket}'.");
                        break;
                    case "floor":
                        RoomLayout floorRoom = layout.rooms.Find(r => r != null && r.roomId == lamp.roomId);
                        if (floorRoom == null) throw new FormatException($"World snapshot puts lamp '{lamp.id}' in unknown room '{lamp.roomId}'.");
                        if (floorRoom.IsRotatable || floorRoom.IsScalable)
                            throw new FormatException($"World snapshot puts lamp '{lamp.id}' on the floor of room '{lamp.roomId}', which rotates or scales.");
                        break;
                    default:
                        throw new FormatException($"World snapshot lamp '{lamp.id}' is at '{lamp.at}' (hand | socket | floor).");
                }
            }
            // Ch7 carry §4: known items, a known slot in its own room that takes the item, each id once, each slot at most
            // one item, at most one item in hand (and not together with a lantern in hand).
            var heldSlots = new HashSet<string>(StringComparer.Ordinal);
            int itemsInHand = 0;
            foreach (ItemData item in items ?? new List<ItemData>())
            {
                ItemLayout itemLayout = layout.FindItem(item?.id).item;
                if (itemLayout == null) throw new FormatException($"World snapshot names unknown item '{item?.id}'.");
                if (!seen.Add("item " + item.id)) throw new FormatException($"World snapshot lists item '{item.id}' twice.");
                switch (item.at)
                {
                    case "hand":
                        if (++itemsInHand + inHand > 1) throw new FormatException($"World snapshot has more than one thing in hand ('{item.id}').");
                        break;
                    case "slot":
                        (RoomLayout slotRoom, ItemSlotLayout slot) = layout.FindItemSlot(item.slot);
                        if (slot == null) throw new FormatException($"World snapshot puts item '{item.id}' in unknown item slot '{item.slot}'.");
                        if (slotRoom.roomId != item.roomId)
                            throw new FormatException($"World snapshot puts item slot '{item.slot}' in room '{item.roomId}' (it is in '{slotRoom.roomId}').");
                        if (!slot.Accepts(itemLayout.kind, itemLayout.code))
                            throw new FormatException($"World snapshot puts item '{item.id}' in item slot '{item.slot}', which does not take it.");
                        if (!heldSlots.Add(item.slot)) throw new FormatException($"World snapshot puts two items in item slot '{item.slot}'.");
                        break;
                    default:
                        throw new FormatException($"World snapshot item '{item.id}' is at '{item.at}' (hand | slot).");
                }
            }
            // Ch7 stage machinery §3: known spots, an aim they have, each id once.
            foreach (SpotData spot in spots ?? new List<SpotData>())
            {
                FollowSpotLayout spotLayout = layout.FindFollowSpot(spot?.id).spot;
                if (spotLayout == null) throw new FormatException($"World snapshot names unknown follow spot '{spot?.id}'.");
                if (!seen.Add("spot " + spot.id)) throw new FormatException($"World snapshot lists follow spot '{spot.id}' twice.");
                if (spot.aim < 0 || spot.aim >= spotLayout.aims.Count)
                    throw new FormatException($"World snapshot turns follow spot '{spot.id}' to aim {spot.aim} (it has {spotLayout.aims.Count}).");
            }
            // Ch6 P2 §8.0.8: known platforms in their own room, a stop it has, each id once.
            foreach (PlatformData platform in platforms ?? new List<PlatformData>())
            {
                (RoomLayout platformRoom, PlatformLayout platformLayout) = layout.FindPlatform(platform?.id);
                if (platformLayout == null) throw new FormatException($"World snapshot names unknown platform '{platform?.id}'.");
                if (platformRoom.roomId != platform.roomId)
                    throw new FormatException($"World snapshot puts platform '{platform.id}' in room '{platform.roomId}' (it is in '{platformRoom.roomId}').");
                if (platform.stop < 0 || platform.stop >= platformLayout.stops.Count)
                    throw new FormatException($"World snapshot puts platform '{platform.id}' on stop {platform.stop} (it has {platformLayout.stops.Count}).");
                if (!seen.Add("platform " + platform.id)) throw new FormatException($"World snapshot lists platform '{platform.id}' twice.");
            }
            // Ch6 P2 §8.6: known buckets in their own room, fill in [0, 1], each id once.
            foreach (SnowBucketData bucket in snowBuckets ?? new List<SnowBucketData>())
            {
                (RoomLayout bucketRoom, SnowBucketLayout bucketLayout) = layout.FindSnowBucket(bucket?.id);
                if (bucketLayout == null) throw new FormatException($"World snapshot names unknown snow bucket '{bucket?.id}'.");
                if (bucketRoom.roomId != bucket.roomId)
                    throw new FormatException($"World snapshot puts snow bucket '{bucket.id}' in room '{bucket.roomId}' (it is in '{bucketRoom.roomId}').");
                if (float.IsNaN(bucket.fill) || bucket.fill < 0f || bucket.fill > 1f)
                    throw new FormatException($"World snapshot snow bucket '{bucket.id}' has fill {bucket.fill} (0–1).");
                if (!seen.Add("snow bucket " + bucket.id)) throw new FormatException($"World snapshot lists snow bucket '{bucket.id}' twice.");
            }
            // Ch6 P2 §9.6: known valves / inlets in their own room, a pool of the valve, progress at its end unless moving.
            foreach (PoolValveData valve in poolValves ?? new List<PoolValveData>())
            {
                (RoomLayout valveRoom, PoolValveLayout valveLayout) = layout.FindPoolValve(valve?.id);
                if (valveLayout == null) throw new FormatException($"World snapshot names unknown pool valve '{valve?.id}'.");
                if (valveRoom.roomId != valve.roomId)
                    throw new FormatException($"World snapshot puts pool valve '{valve.id}' in room '{valve.roomId}' (it is in '{valveRoom.roomId}').");
                int fullPool = valveLayout.pools.IndexOf(valve.full);
                if (fullPool < 0) throw new FormatException($"World snapshot fills '{valve.full}', which is not a pool of valve '{valve.id}'.");
                if (float.IsNaN(valve.progress) || valve.progress < 0f || valve.progress > 1f
                    || (!valve.moving && valve.progress != fullPool))
                    throw new FormatException($"World snapshot pool valve '{valve.id}' has progress {valve.progress} (moving: {valve.moving}).");
                if (!seen.Add("pool valve " + valve.id)) throw new FormatException($"World snapshot lists pool valve '{valve.id}' twice.");
            }
            foreach (PoolInletData inlet in poolInlets ?? new List<PoolInletData>())
            {
                (RoomLayout inletRoom, PoolInletLayout inletLayout) = layout.FindPoolInlet(inlet?.id);
                if (inletLayout == null) throw new FormatException($"World snapshot names unknown pool inlet '{inlet?.id}'.");
                if (inletRoom.roomId != inlet.roomId)
                    throw new FormatException($"World snapshot puts pool inlet '{inlet.id}' in room '{inlet.roomId}' (it is in '{inletRoom.roomId}').");
                if (!seen.Add("pool inlet " + inlet.id)) throw new FormatException($"World snapshot lists pool inlet '{inlet.id}' twice.");
            }
            // Ch5_Night_Amendment §4.8
            if (!LevelTime.TryParse(time, out TimeOfDay saved))
                throw new FormatException($"World snapshot has unknown time '{time}' (Day | Night).");
            if (saved == TimeOfDay.Night && !layout.HasNight)
                throw new FormatException("World snapshot is at night, but the level has no sun.night.");
            foreach (string id in nightStars ?? new List<string>())
            {
                if (id == null || layout.NightStar(id) == null) throw new FormatException($"World snapshot names unknown night star '{id}'.");
                if (!seen.Add("star " + id)) throw new FormatException($"World snapshot lists night star '{id}' twice.");
            }
            List<string> latchable = layout.LatchSourceIds();
            foreach (string id in latched ?? new List<string>())
            {
                if (id == null || !latchable.Contains(id))
                    throw new FormatException($"World snapshot latches '{id}', which is not a latch power source.");
                if (!seen.Add("latch " + id)) throw new FormatException($"World snapshot latches '{id}' twice.");
            }
            // §10 rule C: night only once every timeSwitch.requires source is latched; a save cannot skip the locks.
            if (saved == TimeOfDay.Night && layout.timeSwitch != null)
                foreach (string id in layout.timeSwitch.RequiredLatches)
                    if (latched == null || !latched.Contains(id))
                        throw new FormatException($"World snapshot is at night, but timeSwitch requires '{id}', which it does not latch.");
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
            if (snapshot.version < OldestVersion || snapshot.version > CurrentVersion)
                throw new FormatException($"World snapshot version {snapshot.version} is not in {OldestVersion}-{CurrentVersion}.");
            if (string.IsNullOrEmpty(snapshot.levelId)) throw new FormatException("World snapshot has no level id.");
            snapshot.graph ??= new RoomGraph.SnapshotData();
            snapshot.graph.links ??= new List<RoomGraph.SnapshotLink>();
            snapshot.graph.folds ??= new List<RoomGraph.SnapshotLink>();
            snapshot.graph.cut ??= new List<string>();
            snapshot.graph.discovered ??= new List<string>();
            snapshot.graph.powered ??= new List<string>();
            snapshot.graph.revealed ??= new List<string>();
            if (snapshot.version < 2)
            {
                // v1: no chapter 5 state (every room at its initial scale, mirrors at their initial step, nothing revealed).
                snapshot.graph.revealed.Clear();
                snapshot.scales = new List<RoomScaleData>();
                snapshot.mirrors = new List<MirrorStepData>();
                snapshot.figures = new List<string>();
                snapshot.version = CurrentVersion;
            }
            if (snapshot.version < 3)
            {
                // v2: mirrors by step index; MirrorYaws / ValidateMechanics read them with the level.
                snapshot.m_MirrorStepsOnly = true;
                snapshot.version = CurrentVersion;
            }
            if (snapshot.version < 4)
            {
                // v3: no chapter 6 state (no ice melted).
                snapshot.melted = new List<string>();
                snapshot.version = CurrentVersion;
            }
            snapshot.scales ??= new List<RoomScaleData>();
            snapshot.mirrors ??= new List<MirrorStepData>();
            snapshot.figures ??= new List<string>();
            snapshot.rooms ??= new List<RoomPoseData>();
            snapshot.boxes ??= new List<BoxData>();
            foreach (BoxData box in snapshot.boxes) if (box != null) box.loop ??= ""; // Issue #74 (additive)
            snapshot.visited ??= new List<string>();
            snapshot.time ??= "";
            snapshot.nightStars ??= new List<string>();
            snapshot.latched ??= new List<string>();
            snapshot.melted ??= new List<string>();
            snapshot.footprints ??= new List<FootprintData>();
            snapshot.lamps ??= new List<LampData>();
            snapshot.items ??= new List<ItemData>(); // Ch7 carry §4 (additive)
            snapshot.spots ??= new List<SpotData>(); // Ch7 stage machinery §3 (additive)
            snapshot.platforms ??= new List<PlatformData>();
            snapshot.snowBuckets ??= new List<SnowBucketData>();
            snapshot.schoolStars ??= new List<string>();
            snapshot.poolValves ??= new List<PoolValveData>();
            snapshot.poolInlets ??= new List<PoolInletData>();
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
                discovered = this.graph.discovered, revealed = this.graph.revealed,
                hasEnabled = this.graph.hasEnabled, disabled = this.graph.disabled, // Ch7 (older files: left alone)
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
            var levels = new Dictionary<RoomShell, ScaleLevel>();
            if (scales != null)
                foreach (RoomScaleData scale in scales)
                {
                    if (scale == null || scale.roomId == null || !shells.TryGetValue(scale.roomId, out RoomShell shell))
                        throw new FormatException($"World snapshot scales unknown room '{scale?.roomId}'.");
                    if (!shell.IsScalable) throw new FormatException($"World snapshot scales fixed-size room '{scale.roomId}'.");
                    if (!RoomScaleMath.TryParse(scale.level, out ScaleLevel level) || !shell.ScaleLevels.Contains(level))
                        throw new FormatException($"World snapshot puts room '{scale.roomId}' at level '{scale.level}', which it does not allow.");
                    if (shell.IsBusy) throw new InvalidOperationException($"Room '{scale.roomId}' is mid-scale.");
                    levels[shell] = level;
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
                // Issue #74: "on loop L" — the lap must parse, the velocity must slide, and the saved graph must
                // connect every pair (the loop was recognised on exactly that graph).
                if (!string.IsNullOrEmpty(box.loop))
                {
                    if (!MovableBodyMath.TryParseLoopDoors(box.loop, out (string source, string target)[] pairs)
                        || pairs.Length == 0)
                        throw new FormatException($"World snapshot box '{box.id}' has a malformed loop '{box.loop}'.");
                    if (!IsFinite(box.loopVelocity) || box.loopVelocity.magnitude < 0.1f)
                        throw new FormatException($"World snapshot box '{box.id}' has an invalid loop velocity.");
                    foreach ((string loopFrom, string loopTo) in pairs)
                    {
                        if (graph.Graph.Socket(loopFrom) == null || graph.Graph.Socket(loopTo) == null)
                            throw new FormatException($"World snapshot box '{box.id}' loops through unknown doors '{box.loop}'.");
                        bool linked = false;
                        foreach (RoomGraph.SnapshotLink link in data.links)
                            if ((link.a == loopFrom && link.b == loopTo) || (link.a == loopTo && link.b == loopFrom))
                            { linked = true; break; }
                        if (!linked)
                            throw new FormatException(
                                $"World snapshot box '{box.id}' loops through '{loopFrom} > {loopTo}', which the saved graph does not connect.");
                    }
                }
                placed[body] = (box, room);
            }

            foreach (RoomShell shell in shells.Values)
            {
                if (!shell.IsRotatable) continue;
                if (poses.TryGetValue(shell, out RoomPoseData pose)) shell.PlaceSavedPose(pose.pose, pose.quarterTurns);
                else shell.ResetPose();
            }
            // Ch5 §1.3: saved size (v1 files / missing rooms: the authored initial size), before the boxes' world poses.
            foreach (RoomShell shell in shells.Values)
                if (shell.IsScalable) shell.PlaceSavedScale(levels.TryGetValue(shell, out ScaleLevel level) ? level : shell.InitialScale);
            graph.RestoreSnapshot(target);
            foreach (MovableBody body in byId.Values)
            {
                if (placed.TryGetValue(body, out var entry))
                {
                    body.PlaceSaved(entry.box.position, Quaternion.Normalize(entry.box.rotation), entry.room);
                    // Issue #74: back at the loop's entry point — resume the lap (PlaceSaved cleared the slide first).
                    if (!string.IsNullOrEmpty(entry.box.loop)) body.ResumeLoop(entry.box.loop, entry.box.loopVelocity);
                }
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
            bool Mirror(string id) => zoneId == null || (m_MirrorZone.TryGetValue(id ?? "", out string z) && z == zoneId);
            bool Figure(string id) => zoneId == null || (m_FigureZone.TryGetValue(id ?? "", out string z) && z == zoneId);
            bool Star(string id) => zoneId == null || (m_StarZone != null && m_StarZone.TryGetValue(id ?? "", out string z) && z == zoneId);
            bool Ice(string id) => zoneId == null || (m_IceZone != null && m_IceZone.TryGetValue(id ?? "", out string z) && z == zoneId);
            bool Latch(string id) => zoneId == null || (m_SourceZone != null && m_SourceZone.TryGetValue(id ?? "", out string z) && z == zoneId);

            var lines = new List<string>();
            foreach (RoomGraph.SnapshotLink link in graph.links)
                if (Socket(link.a) || Socket(link.b)) lines.Add($"link {Ordered(link.a, link.b)}");
            int index = 0;
            foreach (RoomGraph.SnapshotLink fold in graph.folds)
                if (Socket(fold.a) || Socket(fold.b)) lines.Add($"fold {index++} {Ordered(fold.a, fold.b)}");
            foreach (string id in graph.cut) if (Socket(id)) lines.Add($"cut {id}");
            foreach (string id in graph.discovered) if (Socket(id)) lines.Add($"discovered {id}");
            if (graph.revealed != null)
                foreach (string id in graph.revealed) if (Socket(id)) lines.Add($"revealed {id}");
            if (scales != null)
                foreach (RoomScaleData scale in scales) if (Room(scale.roomId)) lines.Add($"scale {scale.roomId} level={scale.level}");
            if (mirrors != null)
                foreach (MirrorStepData mirror in mirrors)
                    if (Mirror(mirror.id))
                        lines.Add(m_MirrorStepsOnly ? $"mirror {mirror.id} step={mirror.step}"
                            : $"mirror {mirror.id} yaw={mirror.yaw.ToString("0.###", CultureInfo.InvariantCulture)}");
            if (figures != null)
                foreach (string id in figures) if (Figure(id)) lines.Add($"figure {id}");
            foreach (RoomPoseData pose in rooms)
                if (Room(pose.roomId)) lines.Add($"room {pose.roomId} pose={pose.pose} turns={pose.quarterTurns}");
            // Ch5_Night_Amendment §4.8: the time is level-wide (whole-level text only, and only when it is night, so
            // day snapshots read exactly as before); stars by their zone, latches by their source's room.
            if (zoneId == null && Time == TimeOfDay.Night) lines.Add("time night");
            if (nightStars != null)
                foreach (string id in nightStars) if (Star(id)) lines.Add($"star {id}");
            if (latched != null)
                foreach (string id in latched) if (Latch(id)) lines.Add($"latched {id}");
            if (melted != null)
                foreach (string id in melted) if (Ice(id)) lines.Add($"melted {id}"); // Ch6 §1.4 (v4)
            if (footprints != null) // Ch6 P2 §6.4 (only levels with footprints write any)
                foreach (FootprintData trail in footprints)
                    if (trail != null && Room(trail.roomId))
                        lines.Add($"footprints {trail.id} {trail.phase} prints={(trail.points?.Count ?? 0) / 2}");
            if (lamps != null) // Ch6 P2 §7.4 (only levels with lamps write any); in hand = whole-level text only
                foreach (LampData lamp in lamps)
                    if (lamp != null && (lamp.at == "hand" ? zoneId == null : Room(lamp.roomId)))
                        lines.Add(lamp.at == "floor"
                            ? $"lamp {lamp.id} floor room={lamp.roomId} pos={Mm(lamp.position.x)},{Mm(lamp.position.y)},{Mm(lamp.position.z)}"
                            : lamp.at == "socket" ? $"lamp {lamp.id} socket {lamp.socket}" : $"lamp {lamp.id} hand");
            if (items != null) // Ch7 carry §4 (only levels with items write any); in hand = whole-level text only
                foreach (ItemData item in items)
                    if (item != null && (item.at == "hand" ? zoneId == null : Room(item.roomId)))
                        lines.Add(item.at == "slot" ? $"item {item.id} slot {item.slot}" : $"item {item.id} hand");
            if (spots != null) // Ch7 stage machinery §3 (only levels with follow spots write any; whole-level text)
                foreach (SpotData spot in spots)
                    if (spot != null && zoneId == null) lines.Add($"spot {spot.id} aim={spot.aim}");
            if (platforms != null) // Ch6 P2 §8.0.8 (only levels with platforms write any)
                foreach (PlatformData platform in platforms)
                    if (platform != null && Room(platform.roomId)) lines.Add($"platform {platform.id} stop={platform.stop}");
            if (snowBuckets != null) // Ch6 P2 §8.6 (only buckets holding snow)
                foreach (SnowBucketData bucket in snowBuckets)
                    if (bucket != null && Room(bucket.roomId)) lines.Add($"snow {bucket.id} fill={Mm(bucket.fill)}");
            if (poolValves != null) // Ch6 P2 §9.6 (only levels with pools write any)
                foreach (PoolValveData valve in poolValves)
                    if (valve != null && Room(valve.roomId)) lines.Add($"valve {valve.id} full={valve.full} progress={Mm(valve.progress)}");
            if (poolInlets != null)
                foreach (PoolInletData inlet in poolInlets)
                    if (inlet != null && Room(inlet.roomId)) lines.Add($"inlet {inlet.id} open={(inlet.open ? 1 : 0)}");
            foreach (BoxData box in boxes)
                if (Box(box.id))
                {
                    Vector3 e = box.rotation.eulerAngles;
                    lines.Add($"box {box.id} room={(string.IsNullOrEmpty(box.roomId) ? "-" : box.roomId)} " +
                              $"pos={Mm(box.position.x)},{Mm(box.position.y)},{Mm(box.position.z)} " +
                              $"rot={Deg(e.x)},{Deg(e.y)},{Deg(e.z)}" +
                              (string.IsNullOrEmpty(box.loop) ? "" : $" loop={box.loop}")); // Issue #74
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
