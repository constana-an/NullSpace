using System;
using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch5_Night_Amendment runtime owner of the level time (P2). Added at runtime by <see cref="PuzzleDirector"/> only in
    /// levels with <c>sun.night</c> (no scene data; levels without a night never have one). It owns:
    /// <list type="bullet">
    /// <item>the level's <see cref="LevelTime"/> (<see cref="Clock"/>, installed as <see cref="LevelTime.Level"/> so art
    /// reads <see cref="LevelTime.LevelCurrent"/> / subscribes to <see cref="LevelTime.LevelChanged"/>). The only switch
    /// (§1.2) is <see cref="DoorTraversalController.Arriving"/> in <c>timeSwitch.roomId</c>, seamless and veiled paths
    /// alike; teleports, respawns, pit returns, zone resets, rotation, scaling and Undo never touch it. A checkpoint load
    /// restores the saved time; the full restart sets Day.</item>
    /// <item>the gameplay that follows the time (before art hears <see cref="LevelTime.LevelChanged"/>): mirrors and their
    /// surfaces (<see cref="MirrorController.SetTime"/>: moon, no-light fog, time-gated surfaces), figures
    /// (<see cref="AnamorphSystem.SetTime"/>), beams and sensors (an immediate recompute, which never lights a star).</item>
    /// <item>the lit night stars (§4.3, trigger boxes judged each frame at night; sensor stars on a play-caused edge at
    /// night), toast + <c>[Playtest] night_star</c>; the latches live in <see cref="RoomGraphManager.Latch"/>.</item>
    /// <item>the night goal (§4.6): a runtime <see cref="GoalZone"/> that only counts at night.</item>
    /// </list>
    /// </summary>
    [DefaultExecutionOrder(65)] // after PuzzleDirector (60): its goal check runs first in a frame, stars after
    public sealed class NightDirector : MonoBehaviour
    {
        public const string NightGoalId = "NightGoal";

        /// <summary>The director of the loaded level, null in levels without a night.</summary>
        public static NightDirector Active { get; private set; }

        /// <summary>The time switched to Night through a door (HUD: the NightFall hint).</summary>
        public static event Action NightFell;
        /// <summary>A night star was lit: (id, lit count, total stars) (HUD toast).</summary>
        public static event Action<string, int, int> StarLit;
        /// <summary>
        /// The crypt door was used by day but rule C kept it day: (locks still unlatched, locks required) (HUD toast,
        /// so the player learns the door is the night door and what it waits for).
        /// </summary>
        public static event Action<int, int> NightRefused;

        public LevelLayout Layout { get; private set; }
        /// <summary>The level's time (also <see cref="LevelTime.Level"/>).</summary>
        public LevelTime Clock { get; private set; }
        public TimeOfDay Current => Clock != null ? Clock.Current : TimeOfDay.Day;
        public bool IsNight => Current == TimeOfDay.Night;
        public NightStarSet Stars { get; } = new NightStarSet();
        public int StarTotal => Layout != null && Layout.nightStars != null ? Layout.nightStars.Count : 0;
        /// <summary>The runtime night goal (null when the level has none).</summary>
        public GoalZone NightGoal { get; private set; }
        /// <summary>Door switches so far (tests).</summary>
        public int SwitchCount { get; private set; }
        /// <summary>Crypt-door arrivals that rule C kept day (each raised <see cref="NightRefused"/>; tests).</summary>
        public int RefusedCount { get; private set; }
        /// <summary>The socket of the last door switch ("" before any).</summary>
        public string LastSwitchVia { get; private set; } = "";

        PuzzleDirector m_Puzzle;
        RoomGraphManager m_Graph;
        PlayerMotor m_Player;
        DoorTraversalController m_Traversal;
        MirrorSystem m_Mirrors;
        AnamorphSystem m_Anamorph;
        LightBeamSystem m_Beams;
        readonly List<LightSensor> m_StarSensors = new List<LightSensor>();
        string m_LevelId = "";

        public static NightDirector Find() => Active;

        /// <summary>Called by <see cref="PuzzleDirector"/> in its Start, before it gathers the goals.</summary>
        internal void Init(PuzzleDirector puzzle, RoomGraphManager graph, PlayerMotor player, DoorTraversalController traversal)
        {
            m_Puzzle = puzzle;
            m_Graph = graph;
            m_Player = player;
            m_Traversal = traversal;
            Layout = graph.Layout;
            m_LevelId = Layout.levelId ?? "";
            m_Mirrors = MirrorSystem.Find();
            m_Anamorph = AnamorphSystem.Find();
            m_Beams = FindAnyObjectByType<LightBeamSystem>();

            Clock = new LevelTime();
            Clock.Changed += ApplyGameplay; // first subscriber: gameplay follows before art hears LevelChanged
            LevelTime.Install(Clock);
            Active = this;

            if (m_Traversal != null) m_Traversal.Arriving += OnArriving;
            var starSensors = new HashSet<string>(StringComparer.Ordinal);
            foreach (NightStarLayout star in Layout.nightStars)
                if (star != null && star.HasSensor) starSensors.Add(star.sensor);
            foreach (LightSensor sensor in FindObjectsByType<LightSensor>(FindObjectsSortMode.None))
                if (sensor != null && starSensors.Contains(sensor.Id))
                {
                    m_StarSensors.Add(sensor);
                    sensor.ActiveChanged += OnSensorChanged;
                }
            if (Layout.HasNightGoal) NightGoal = BuildNightGoal(Layout.nightGoal);
            SpawnDialForMonument();
            ApplyGameplay(Clock.Current);
        }

        void SpawnDialForMonument()
        {
            if (m_LevelId != "Level_C5_Monument" || m_Graph == null) return;
            foreach (RoomShell r in m_Graph.Rooms)
            {
                if (r != null && r.RoomId == "Room_H1")
                {
                    NightDialInteractable.CreateOnRoom(r.transform, this);
                    break;
                }
            }
        }

        /// <summary>
        /// The H1 dial works only after Night has fallen in this run (or a star is lit) AND rule C still holds (every
        /// timeSwitch.requires.latched source latched): a full restart clears both, so the dial never gives a fresh run
        /// a night the crypt door would refuse.
        /// </summary>
        public bool IsDialUnlocked => Clock != null && (m_NightReached || IsNight || Stars.Count >= 1) && AllRequiredLatched();

        bool m_NightReached;

        bool AllRequiredLatched()
        {
            TimeSwitchLayout ts = Layout != null ? Layout.timeSwitch : null;
            if (ts == null || !ts.IsPresent) return true;
            PowerLatch latch = m_Graph != null ? m_Graph.Latch : null;
            foreach (string id in ts.RequiredLatches)
                if (latch == null || !latch.IsLatched(id)) return false;
            return true;
        }

        /// <summary>Toggles Day &lt;-&gt; Night from H1_Island's dial once Night has already been unlocked in this run.</summary>
        public bool ToggleFromDial()
        {
            if (!IsDialUnlocked) return false;
            TimeOfDay next = Clock.Current == TimeOfDay.Day ? TimeOfDay.Night : TimeOfDay.Day;
            SwitchCount++;
            LastSwitchVia = "NightDial_H1";
            PlaytestLog.Emit($"{PlaytestLog.Prefix} time level={m_LevelId} to={(next == TimeOfDay.Night ? "night" : "day")} via=NightDial_H1");
            Clock.Set(next);
            if (next == TimeOfDay.Night) NightFell?.Invoke();
            return true;
        }

        GoalZone BuildNightGoal(RoomBoxLayout box)
        {
            RoomShell room = null;
            foreach (RoomShell r in m_Graph.Rooms) if (r != null && r.RoomId == box.roomId) room = r;
            if (room == null) throw new FormatException($"Level '{m_LevelId}': nightGoal names unknown room '{box.roomId}'.");
            Transform parent = room.transform.Find("InteractionPoints") ?? room.transform;
            var go = new GameObject("Goal_Night_" + box.roomId);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(room.transform.TransformPoint(box.center), room.transform.rotation);
            var goal = go.AddComponent<GoalZone>();
            goal.GoalId = NightGoalId;
            goal.Size = box.size;
            return goal;
        }

        void OnDestroy()
        {
            if (m_Traversal != null) m_Traversal.Arriving -= OnArriving;
            foreach (LightSensor sensor in m_StarSensors) if (sensor != null) sensor.ActiveChanged -= OnSensorChanged;
            if (Clock != null)
            {
                Clock.Changed -= ApplyGameplay;
                LevelTime.Uninstall(Clock);
            }
            if (Active == this) Active = null;
        }

        // ------------------------------------------------------------------ the time switch (§1.2)

        void OnArriving(string roomId, string socketId)
        {
            // §10 rule C: the night door gives Night only once every timeSwitch.requires.latched source is latched.
            PowerLatch latch = m_Graph != null ? m_Graph.Latch : null;
            TimeOfDay next = LevelTime.TimeAfterArrival(Clock.Current, roomId, socketId, Layout.timeSwitch,
                latch != null ? latch.IsLatched : (Func<string, bool>)null);
            if (next == Clock.Current)
            {
                if (next == TimeOfDay.Day) ReportRefusedNight(roomId, socketId, latch);
                return;
            }
            SwitchCount++;
            LastSwitchVia = socketId ?? "";
            PlaytestLog.Emit($"{PlaytestLog.Prefix} time level={m_LevelId} to={(next == TimeOfDay.Night ? "night" : "day")} via={socketId}");
            Clock.Set(next);
            if (next == TimeOfDay.Night) NightFell?.Invoke();
        }

        void ReportRefusedNight(string roomId, string socketId, PowerLatch latch)
        {
            TimeSwitchLayout ts = Layout.timeSwitch;
            if (ts == null || !ts.IsPresent || !string.Equals(roomId, ts.roomId, StringComparison.Ordinal)
                || !ts.IsNightDoor(socketId)) return;
            int total = ts.RequiredLatches.Count, missing = 0;
            foreach (string id in ts.RequiredLatches)
                if (latch == null || !latch.IsLatched(id)) missing++;
            if (missing == 0) return;
            RefusedCount++;
            PlaytestLog.Emit($"{PlaytestLog.Prefix} night_refused level={m_LevelId} via={socketId} missing={missing}/{total}");
            NightRefused?.Invoke(missing, total);
        }

        /// <summary>
        /// Everything time-dependent follows <paramref name="time"/> at once: mirrors (source, fog, surfaces), figures
        /// (presence, requires, the graph), then beams and sensors with an immediate recompute (not a player action, so
        /// it lights no sensor star) and power.
        /// </summary>
        void ApplyGameplay(TimeOfDay time)
        {
            if (time == TimeOfDay.Night) m_NightReached = true;
            if (m_Mirrors != null)
                foreach (MirrorController mirror in m_Mirrors.Mirrors)
                    if (mirror != null) mirror.SetTime(time);
            if (m_Anamorph != null) m_Anamorph.SetTime(time, Stars);
            Physics.SyncTransforms();
            if (m_Beams != null) m_Beams.Recompute(immediate: true);
            m_Graph.RecomputePowered();
        }

        // ------------------------------------------------------------------ stars (§4.3, §10 A)

        bool Judging => IsNight && m_Puzzle != null && m_Puzzle.State == PuzzleState.Playing && !m_Puzzle.ResetPending
                        && (m_Traversal == null || !m_Traversal.IsTransitioning) && m_Player != null && !m_Player.InStasis;

        void Update()
        {
            if (!Judging) return;
            string room = m_Graph.PlayerRoom != null ? m_Graph.PlayerRoom.RoomId : null;
            if (room == null) return;
            Vector3 feet = m_Player.FeetPosition;
            foreach (NightStarLayout star in Layout.nightStars)
            {
                if (star == null || !star.HasTrigger || star.trigger.roomId != room) continue;
                RoomLayout r = Layout.Room(star.trigger.roomId);
                if (r != null && NightStarRules.TriggerLights(star, TimeOfDay.Night, Stars.Contains(star.id), room, feet - r.position))
                    Light(star.id);
            }
        }

        void OnSensorChanged(IPowerSource source, bool active)
        {
            if (!(source is LightSensor sensor) || sensor.LastChangeImmediate || !Judging) return;
            foreach (NightStarLayout star in Layout.nightStars)
            {
                if (star == null || !star.HasSensor || star.sensor != sensor.Id || Stars.Contains(star.id)) continue;
                if (NightStarRules.SensorEdgeLights(!active, active, star.WantsLit, true, TimeOfDay.Night, TimeOfDay.Night))
                    Light(star.id);
            }
        }

        void Light(string id)
        {
            if (!Stars.Light(id)) return;
            PlaytestLog.Emit($"{PlaytestLog.Prefix} night_star level={m_LevelId} id={id} count={Stars.Count}");
            if (m_Anamorph != null) m_Anamorph.SetTime(Clock.Current, Stars); // a figure's requires may be met now
            StarLit?.Invoke(id, Stars.Count, StarTotal);
        }

        /// <summary>Tests / tools: lights a star as if the player had (no time or position check).</summary>
        public void LightStarForTest(string id) => Light(id);

        // ------------------------------------------------------------------ restart, snapshots

        /// <summary>
        /// §1.4 full restart (Reset Puzzle of the whole level), first half: Day and no stars. The latches are released by
        /// <see cref="FinishRestart"/> once the world is back at its start — releasing them here would let every lock
        /// source that is still active in the old world (a box still on its plate, a sensor still lit) latch again at
        /// once (§10 rule C: night on a fresh run before any wing is solved).
        /// </summary>
        internal void BeginRestart()
        {
            Stars.Clear();
            m_NightReached = false;
            if (!Clock.Set(TimeOfDay.Day)) ApplyGameplay(TimeOfDay.Day);
        }

        /// <summary>
        /// §1.4 full restart, second half: called after boxes, mirrors, the player, plates and beams have their initial
        /// state. Releases every latch; a source re-latches only if it is active in the start world.
        /// </summary>
        internal void FinishRestart() => m_Graph.ClearLatches();

        /// <summary>§4.8 checkpoint save: time, lit stars, latched sources.</summary>
        internal void Record(WorldSnapshot snapshot) =>
            snapshot.RecordNight(Clock.Current, Stars.Sorted(), m_Graph.Latch != null ? m_Graph.Latch.Sorted() : null);

        /// <summary>
        /// §4.8 checkpoint load: the saved stars and latches (older saves: none lit; latches from the current power), then
        /// the saved time — a restore, not a switch (no log, no hint, no star).
        /// </summary>
        internal void Apply(WorldSnapshot snapshot)
        {
            Stars.Restore(snapshot.nightStars);
            m_Graph.RestoreLatches(snapshot.latched);
            TimeOfDay time = snapshot.Time;
            if (!Clock.Set(time)) ApplyGameplay(time);
        }

        /// <summary>
        /// Tests / tools only: sets the time as a restore would (gameplay follows, art hears it; no log, hint or count).
        /// Gameplay never calls this — the only switch is a door arrival.
        /// </summary>
        public void SetTimeForTest(TimeOfDay time)
        {
            if (!Clock.Set(time)) ApplyGameplay(time);
        }

        // Domain reload may be off in the Editor.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Active = null;
            NightFell = null;
            StarLit = null;
            NightRefused = null;
        }
    }
}
