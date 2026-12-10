using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Player;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>One print as the presenter draws it: world position (on the floor, already moved to its foot's side),
    /// rotation (forward = walking direction, up = floor normal), foot, sunk by the replay.</summary>
    public readonly struct FootprintMark
    {
        public readonly Vector3 Position;
        public readonly Quaternion Rotation;
        public readonly bool Left;
        public readonly bool Sunk;

        public FootprintMark(Vector3 position, Quaternion rotation, bool left, bool sunk)
        {
            Position = position;
            Rotation = rotation;
            Left = left;
            Sunk = sunk;
        }
    }

    /// <summary>Ch6 P2 §6.4 the footprint look (the art line replaces the greybox one through <see cref="FootprintSystem.Presenter"/>).</summary>
    public interface IFootprintPresenter
    {
        /// <summary>The whole trail again (cleared, Reset, Undo, load, new recording): exactly these marks.</summary>
        void Rebuild(string trailId, IReadOnlyList<FootprintMark> marks);
        /// <summary>Recording: a new shallow print at the end of the trail.</summary>
        void Added(string trailId, int index, FootprintMark mark);
        /// <summary>Replay: print <paramref name="index"/> sinks (the step's crunch).</summary>
        void Sunk(string trailId, int index, FootprintMark mark);
        /// <summary>The bell was pulled: <paramref name="replays"/> = a replay starts (clear ring), otherwise a dull clank.</summary>
        void Rang(string trailId, Vector3 bellPosition, bool replays);
    }

    /// <summary>Read-only counters every footprint presenter exposes (tests: the look is the art line's, the counts are
    /// the same whichever presenter draws them).</summary>
    public interface IFootprintPresenterStats
    {
        int PrintCount(string trailId);
        int SunkPrints(string trailId);
        int SinkCount { get; }
        int BellCount { get; }
        int ClankCount { get; }
    }

    /// <summary>
    /// Ch6 P2 §6 footprints in the snow (scene object <c>Footprints</c>, only in levels with <c>footprints</c>). One
    /// <see cref="FootprintRules"/> per trail; this component feeds them the player's feet (read only from
    /// <see cref="PlayerMotor"/>), advances replays, holds the end plate down through <see cref="PressurePlate.GhostPressed"/>
    /// when a complete replay arrives, and drives the <see cref="IFootprintPresenter"/>. The bell is
    /// <see cref="FootprintBell"/> → <see cref="Ring"/>. Reset / zone reset / Undo / checkpoint go through
    /// <see cref="ResetAll"/>, <see cref="ResetZone"/>, <see cref="RestoreState"/>, <see cref="ApplySaved"/>.
    /// Log: <c>[Playtest] footprints level= trail= event=…</c>.
    /// </summary>
    [DefaultExecutionOrder(45)] // after the motor (0) and the plates (40): a ghost press is read by the plate next frame
    public sealed class FootprintSystem : MonoBehaviour
    {
        public const string ObjectName = "Footprints";
        /// <summary>Feet higher than this above the floor stand on something that is not snow (a box, a block).</summary>
        public const float SnowLevelTolerance = 0.15f;

        /// <summary>Print material for the greybox presenter (generated, <c>MAT_Greybox_Ch6_Footprint</c>).</summary>
        public Material PrintMaterial;
        public RoomGraphManager Graph;

        sealed class Trail
        {
            public FootprintLayout Layout;
            public string RoomId;
            public Transform Room;
            public FootprintRules Rules;
            public PressurePlate Plate;
            public FootprintBell Bell;
        }

        readonly Dictionary<string, Trail> m_Trails = new Dictionary<string, Trail>(StringComparer.Ordinal);
        readonly List<FootprintEvent> m_Events = new List<FootprintEvent>();
        readonly List<int> m_Sunk = new List<int>();
        PlayerMotor m_Player;
        PuzzleDirector m_Puzzle;
        string m_LevelId;
        bool m_Ready;
        static FootprintSystem s_Active;

        public IFootprintPresenter Presenter { get; set; }

        /// <summary>A trail's phase changed (recording started / ended / broke, replay started / ended, cleared, restored).</summary>
        public event Action<string> Changed;
        /// <summary>Replay stepped onto a print: (trail id, print index, total prints in the trail).</summary>
        public event Action<string, int, int> PrintSunk;
        /// <summary>Review v2 §2-10: a recording broke where the player could not tell (stepped off the snow, too long):
        /// (trail id, reason). The HUD says so, the world audio clanks. Not raised for a walk back into the start circle
        /// (that is how a trail starts over), a door out of the room, or a Reset.</summary>
        public static event Action<string, FootprintBreak> TrailBroken;

        public static FootprintSystem Find() => s_Active != null ? s_Active : FindAnyObjectByType<FootprintSystem>();

        /// <summary>Some trail is recording or replaying (no checkpoint save, no stuck check).</summary>
        public static bool AnyActive => s_Active != null && s_Active.m_Trails.Values.Any(t => t.Rules.Active);

        public IEnumerable<string> TrailIds { get { EnsureReady(); return m_Trails.Keys; } }
        public FootprintRules Rules(string trailId) { EnsureReady(); return m_Trails.TryGetValue(trailId ?? "", out Trail t) ? t.Rules : null; }
        public FootprintPhase Phase(string trailId) => Rules(trailId)?.Phase ?? FootprintPhase.Empty;
        public PressurePlate PlateOf(string trailId) { EnsureReady(); return m_Trails.TryGetValue(trailId ?? "", out Trail t) ? t.Plate : null; }
        public FootprintBell BellOf(string trailId) { EnsureReady(); return m_Trails.TryGetValue(trailId ?? "", out Trail t) ? t.Bell : null; }
        public string RoomOf(string trailId) { EnsureReady(); return m_Trails.TryGetValue(trailId ?? "", out Trail t) ? t.RoomId : null; }
        public int RingCount { get; private set; }

        void Awake() => s_Active = this;

        void OnDestroy()
        {
            if (s_Active == this) s_Active = null;
        }

        void Start() => EnsureReady();

        void EnsureReady()
        {
            if (m_Ready) return;
            if (Graph == null) Graph = FindAnyObjectByType<RoomGraphManager>();
            if (Graph == null) return;
            LevelLayout layout = Graph.Layout ?? (Graph.LevelJson != null ? LevelLayout.FromJson(Graph.LevelJson.text) : null);
            if (layout == null) return;
            m_Ready = true;
            if (s_Active == null) s_Active = this;
            m_LevelId = layout.levelId;
            m_Player = FindAnyObjectByType<PlayerMotor>();
            m_Puzzle = FindAnyObjectByType<PuzzleDirector>();
            PressurePlate[] plates = FindObjectsByType<PressurePlate>(FindObjectsSortMode.None);
            FootprintBell[] bells = FindObjectsByType<FootprintBell>(FindObjectsSortMode.None);
            foreach (RoomLayout room in layout.rooms)
            {
                if (room.footprints == null) continue;
                RoomShell shell = Graph.Rooms.FirstOrDefault(r => r != null && r.RoomId == room.roomId);
                foreach (FootprintLayout f in room.footprints)
                {
                    FixtureLayout tray = room.fixtures.Find(fx => fx != null && fx.HasPlate && fx.plate.id == f.plate);
                    var trail = new Trail
                    {
                        Layout = f, RoomId = room.roomId, Room = shell != null ? shell.transform : null,
                        Rules = new FootprintRules(f.id, f.LanternXZ, f.SnowRect(room), FootprintLayout.PlateRect(tray),
                            layout.footprintSpeed, LevelLayout.FootprintStartRadius, FootprintLayout.IceRects(room)),
                        Plate = plates.FirstOrDefault(p => p != null && p.Id == f.plate),
                        Bell = bells.FirstOrDefault(b => b != null && b.Id == f.id),
                    };
                    if (trail.Room == null) Debug.LogWarning($"[Footprints] trail '{f.id}': room '{room.roomId}' has no RoomShell.");
                    if (trail.Plate == null) Debug.LogWarning($"[Footprints] trail '{f.id}': plate '{f.plate}' not in the scene.");
                    m_Trails[f.id] = trail;
                }
            }
            if (Presenter == null)
            {
                var presenter = GetComponent<GreyboxFootprintPresenter>();
                if (presenter == null) presenter = gameObject.AddComponent<GreyboxFootprintPresenter>();
                presenter.Init(PrintMaterial);
                Presenter = presenter;
            }
        }

        /// <summary>Recording and replays advance only while the puzzle is playing (not during a Reset / Undo fade).</summary>
        bool Paused => m_Puzzle != null && (m_Puzzle.State != PuzzleState.Playing || m_Puzzle.ResetPending);

        void Update()
        {
            if (!m_Ready) { EnsureReady(); if (!m_Ready) return; }
            if (Paused || m_Player == null) return;
            RoomShell playerRoom = Graph.PlayerRoom;
            foreach (Trail trail in m_Trails.Values)
            {
                if (trail.Room == null) continue;
                SampleRecording(trail, playerRoom);
                AdvanceReplay(trail);
            }
        }

        void SampleRecording(Trail trail, RoomShell playerRoom)
        {
            FootprintPhase before = trail.Rules.Phase;
            Vector3 local = trail.Room.InverseTransformPoint(m_Player.FeetPosition);
            bool inRoom = playerRoom != null && playerRoom.RoomId == trail.RoomId && !m_Player.InStasis;
            bool grounded = m_Player.IsGrounded;
            bool snowLevel = Mathf.Abs(local.y) <= SnowLevelTolerance;
            m_Events.Clear();
            trail.Rules.Sample(new Vector2(local.x, local.z), grounded, snowLevel, inRoom, m_Events);
            foreach (FootprintEvent e in m_Events)
            {
                switch (e.Kind)
                {
                    case FootprintEventKind.Started:
                        Presenter?.Rebuild(trail.Layout.id, Array.Empty<FootprintMark>());
                        Log(trail, "event=record_start");
                        break;
                    case FootprintEventKind.Printed:
                        Presenter?.Added(trail.Layout.id, e.Index, Mark(trail, e.Index));
                        break;
                    case FootprintEventKind.Completed:
                        Presenter?.Rebuild(trail.Layout.id, Marks(trail)); // the last print may have moved onto the plate
                        Log(trail, $"event=record_end prints={trail.Rules.Prints.Count}");
                        break;
                    case FootprintEventKind.Broken:
                        Log(trail, $"event=broken reason={e.Reason} prints={trail.Rules.Prints.Count}");
                        if (e.Reason == FootprintBreak.LeftSnow || e.Reason == FootprintBreak.TooLong)
                            TrailBroken?.Invoke(trail.Layout.id, e.Reason);
                        break;
                }
            }
            if (trail.Rules.Phase != before) Changed?.Invoke(trail.Layout.id);
        }

        void AdvanceReplay(Trail trail)
        {
            if (trail.Rules.Phase != FootprintPhase.Replaying) return;
            m_Sunk.Clear();
            bool ended = trail.Rules.Tick(Time.deltaTime, m_Sunk);
            foreach (int i in m_Sunk)
            {
                Presenter?.Sunk(trail.Layout.id, i, Mark(trail, i));
                PrintSunk?.Invoke(trail.Layout.id, i, trail.Rules.Prints.Count);
            }
            if (!ended) return;
            bool pressed = trail.Rules.Pressing;
            if (trail.Plate != null) trail.Plate.GhostPressed = pressed;
            Log(trail, $"event=replay_end pressed={(pressed ? 1 : 0)} prints={trail.Rules.Prints.Count}");
            Changed?.Invoke(trail.Layout.id);
        }

        // ---------------------------------------------------------------- bell

        /// <summary>The bell can be pulled: the player stands in the start circle and the trail is not replaying / held.</summary>
        public bool CanRing(string trailId)
        {
            EnsureReady();
            if (!m_Trails.TryGetValue(trailId ?? "", out Trail trail) || trail.Room == null || m_Player == null) return false;
            FootprintPhase phase = trail.Rules.Phase;
            if (phase == FootprintPhase.Replaying || phase == FootprintPhase.Held) return false;
            if (Graph.PlayerRoom == null || Graph.PlayerRoom.RoomId != trail.RoomId) return false;
            Vector3 local = trail.Room.InverseTransformPoint(m_Player.FeetPosition);
            return trail.Rules.InStartCircle(new Vector2(local.x, local.z));
        }

        /// <summary>
        /// Pulls the bell of <paramref name="trailId"/>. A replay pushes an Undo restore point ("ring", not a counted
        /// move) first. Refusals change nothing (a dull clank, logged).
        /// </summary>
        public FootprintRingResult Ring(string trailId)
        {
            EnsureReady();
            if (!m_Trails.TryGetValue(trailId ?? "", out Trail trail)) return FootprintRingResult.NoTrail;
            FootprintRingResult would = trail.Rules.WouldRing();
            if (would == FootprintRingResult.Replaying && m_Puzzle != null) m_Puzzle.PushRestorePoint("ring");
            FootprintRingResult result = trail.Rules.Ring();
            Vector3 bell = trail.Bell != null ? trail.Bell.transform.position
                : trail.Room != null ? trail.Room.TransformPoint(trail.Layout.lantern) : Vector3.zero;
            bool replays = result == FootprintRingResult.Replaying;
            Presenter?.Rang(trailId, bell, replays);
            if (replays)
            {
                RingCount++;
                Presenter?.Rebuild(trailId, Marks(trail)); // every print shallow again
                Log(trail, $"event=ring ok prints={trail.Rules.Prints.Count} complete={(trail.Rules.ReplayComplete ? 1 : 0)}");
                Changed?.Invoke(trailId);
            }
            else Log(trail, $"event=ring rejected reason={result}");
            return result;
        }

        // ---------------------------------------------------------------- reset / undo / checkpoints

        /// <summary>Reset Puzzle: every trail cleared, every ghost lets go.</summary>
        public void ResetAll() => ResetWhere(null);

        /// <summary>Ch4 zone reset: only the trails in rooms matching <paramref name="roomInZone"/>.</summary>
        public void ResetZone(Func<string, bool> roomInZone) => ResetWhere(t => roomInZone == null || roomInZone(t.RoomId));

        void ResetWhere(Func<Trail, bool> filter)
        {
            EnsureReady();
            foreach (Trail trail in m_Trails.Values)
                if (filter == null || filter(trail)) Apply(trail, null);
        }

        /// <summary>Every trail settled (replaying → its outcome, recording → incomplete), for an Undo restore point.</summary>
        public Dictionary<string, FootprintRules.State> CaptureState()
        {
            EnsureReady();
            return m_Trails.ToDictionary(p => p.Key, p => p.Value.Rules.Snapshot(), StringComparer.Ordinal);
        }

        /// <summary>Undo: the trails of the restore point (a trail missing from it, or null, is cleared).</summary>
        public void RestoreState(Dictionary<string, FootprintRules.State> state)
        {
            EnsureReady();
            foreach (KeyValuePair<string, Trail> pair in m_Trails)
                Apply(pair.Value, state != null && state.TryGetValue(pair.Key, out FootprintRules.State s) ? s : null);
        }

        /// <summary>Checkpoint save: the non-empty trails, settled, as room-local x / z pairs.</summary>
        public List<WorldSnapshot.FootprintData> CaptureSaved()
        {
            EnsureReady();
            var list = new List<WorldSnapshot.FootprintData>();
            foreach (KeyValuePair<string, Trail> pair in m_Trails.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                FootprintRules.State s = pair.Value.Rules.Snapshot();
                if (s.Phase == FootprintPhase.Empty || s.Prints.Count == 0) continue;
                var data = new WorldSnapshot.FootprintData { id = pair.Key, roomId = pair.Value.RoomId, phase = s.Phase.ToString() };
                foreach (FootprintPrint p in s.Prints) { data.points.Add(p.Position.x); data.points.Add(p.Position.y); }
                list.Add(data);
            }
            return list;
        }

        /// <summary>Checkpoint load: exactly these trails (held ones sunk and pressing), the rest cleared.</summary>
        public void ApplySaved(IEnumerable<WorldSnapshot.FootprintData> saved)
        {
            EnsureReady();
            var byId = new Dictionary<string, WorldSnapshot.FootprintData>(StringComparer.Ordinal);
            if (saved != null) foreach (WorldSnapshot.FootprintData d in saved) if (d?.id != null) byId[d.id] = d;
            foreach (KeyValuePair<string, Trail> pair in m_Trails)
            {
                if (!byId.TryGetValue(pair.Key, out WorldSnapshot.FootprintData d) || !Enum.TryParse(d.phase, out FootprintPhase phase))
                {
                    Apply(pair.Value, null);
                    continue;
                }
                var positions = new List<Vector2>();
                for (int i = 0; i + 1 < (d.points?.Count ?? 0); i += 2) positions.Add(new Vector2(d.points[i], d.points[i + 1]));
                bool sunk = phase == FootprintPhase.Held;
                Apply(pair.Value, new FootprintRules.State { Phase = phase, Prints = FootprintRules.FromPositions(positions, sunk) });
            }
        }

        void Apply(Trail trail, FootprintRules.State state)
        {
            trail.Rules.Restore(state);
            if (trail.Plate != null) trail.Plate.GhostPressed = trail.Rules.Pressing;
            Presenter?.Rebuild(trail.Layout.id, Marks(trail));
            Changed?.Invoke(trail.Layout.id);
        }

        // ---------------------------------------------------------------- looks

        FootprintMark Mark(Trail trail, int i)
        {
            FootprintPrint p = trail.Rules.Prints[i];
            Vector2 at = FootprintRules.DrawPosition(p);
            Vector3 world = trail.Room.TransformPoint(new Vector3(at.x, 0f, at.y));
            Vector3 forward = trail.Room.TransformDirection(new Vector3(p.Forward.x, 0f, p.Forward.y));
            Quaternion rotation = Quaternion.LookRotation(forward.sqrMagnitude > 1e-6f ? forward : trail.Room.forward, trail.Room.up);
            return new FootprintMark(world, rotation, p.Left, p.Sunk);
        }

        List<FootprintMark> Marks(Trail trail)
        {
            var marks = new List<FootprintMark>(trail.Rules.Prints.Count);
            if (trail.Room == null) return marks;
            for (int i = 0; i < trail.Rules.Prints.Count; i++) marks.Add(Mark(trail, i));
            return marks;
        }

        /// <summary>World position of print <paramref name="index"/> as drawn (tests / autoplay).</summary>
        public Vector3 PrintWorldPosition(string trailId, int index)
        {
            EnsureReady();
            Trail trail = m_Trails[trailId];
            return Mark(trail, index).Position;
        }

        void Log(Trail trail, string what) =>
            Debug.Log($"{PlaytestLog.Prefix} footprints level={m_LevelId} trail={trail.Layout.id} {what}");
    }
}
