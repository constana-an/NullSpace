using System;
using System.Collections.Generic;
using System.Globalization;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch4 §1 checkpoints. Generated only for levels with <c>zones</c> (scene object <c>CheckpointDirector</c>).
    ///
    ///  - <b>Volumes are pure math</b>, not colliders: a checkpoint is an axis-aligned box (its room never rotates) tested
    ///    against the player's feet every frame. Nothing is added to the physics world, so a checkpoint can never block
    ///    the player, a box, a light beam, the CONNECT aim ray (<c>SocketAim</c>), gaze discovery or the interaction
    ///    ray — several of those raycast with the global "queries hit triggers" setting, so even a trigger collider
    ///    would have been in their way.
    ///  - <b>Save</b>: the feet are inside a checkpoint volume, the player is settled (the same conditions under which
    ///    <see cref="StuckDetector"/> judges: puzzle playing with nothing queued, no traversal transition, no rotation
    ///    running, not in stasis, grounded, not paused), and the checkpoint is not <see cref="LastCheckpoint"/>. The whole
    ///    level goes into a <see cref="WorldSnapshot"/> written by <see cref="CheckpointStore"/>.
    ///  - <b>Load</b>: in <c>Start</c> (after <see cref="PuzzleDirector"/> took the level-start snapshot, before the first
    ///    frame renders) a stored checkpoint of this level with the same layout hash is applied through
    ///    <see cref="PuzzleDirector.RestoreCheckpoint"/>. Anything wrong → one warning, level start.
    ///  - <b>Clear</b>: level completion; restart level (<see cref="PuzzleDirector.RequestRestart"/>); New Game
    ///    (<see cref="LevelFlow.NewGame"/>).
    ///  - After a zone reset the landing checkpoint saves the reset state (even if it was the last one saved).
    ///  - <see cref="CurrentZone"/>: zone of the player's room; the last known zone while in no room.
    /// </summary>
    [DefaultExecutionOrder(65)] // Start after PuzzleDirector (60) took the initial snapshot; Update after its reset step
    public class CheckpointDirector : MonoBehaviour
    {
        public const string ObjectName = "CheckpointDirector";
        /// <summary>Feet are tested this far above the sole (same as the goal check).</summary>
        const float FeetLift = 0.05f;

        sealed class Volume
        {
            public CheckpointLayout Layout;
            public string Zone;
            public Bounds Box;
        }

        /// <summary>Zone of the player's current room; the last known zone while the player is in no room.</summary>
        public string CurrentZone { get; private set; }
        /// <summary>
        /// The checkpoint the current state counts from: the last one saved or loaded, or the one around the level
        /// spawn after a level start / restart (standing there never writes a file that would equal the level start).
        /// </summary>
        public string LastCheckpoint { get; private set; }
        /// <summary>The checkpoint the feet are inside right now (null when none).</summary>
        public string InsideCheckpoint { get; private set; }
        /// <summary>Checkpoint id applied at level start, null when the level started fresh (tests).</summary>
        public string LoadedCheckpoint { get; private set; }
        public int SaveCount { get; private set; }
        /// <summary>The snapshot written by the last save (tests compare its <see cref="WorldSnapshot.StateText"/>).</summary>
        public WorldSnapshot LastSaved { get; private set; }

        /// <summary>A checkpoint was written (checkpoint id).</summary>
        public event Action<string> Saved;
        /// <summary>The player's zone changed (new zone id). Not raised for the zone the level starts in.</summary>
        public event Action<string> ZoneEntered;

        public string LevelId { get; private set; }
        public string LayoutHash { get; private set; }
        public LevelLayout Layout { get; private set; }

        RoomGraphManager m_Graph;
        PuzzleDirector m_Puzzle;
        PlayerMotor m_Player;
        DoorTraversalController m_Traversal;
        RoomRotationController m_Rotation;
        readonly List<Volume> m_Volumes = new List<Volume>();
        bool m_Ready;

        void Start()
        {
            m_Graph = FindAnyObjectByType<RoomGraphManager>();
            m_Puzzle = FindAnyObjectByType<PuzzleDirector>();
            m_Player = m_Graph != null && m_Graph.Player != null ? m_Graph.Player : FindAnyObjectByType<PlayerMotor>();
            if (m_Graph == null || m_Puzzle == null || m_Player == null || m_Graph.LevelJson == null) { enabled = false; return; }
            m_Traversal = FindAnyObjectByType<DoorTraversalController>();
            m_Rotation = FindAnyObjectByType<RoomRotationController>();
            string json = m_Graph.LevelJson.text;
            Layout = LevelLayout.FromJson(json);
            if (!Layout.HasZones) { enabled = false; return; }
            LayoutHash = WorldSnapshot.LayoutHash(json);
            LevelInfo info = LevelInfo.Find();
            LevelId = info != null && !string.IsNullOrEmpty(info.LevelId) ? info.LevelId : Layout.levelId;
            foreach (ZoneLayout zone in Layout.zones)
                foreach (CheckpointLayout checkpoint in zone.checkpoints)
                {
                    RoomLayout room = Layout.rooms.Find(r => r.roomId == checkpoint.roomId);
                    Vector3 bottom = room.position + checkpoint.center;
                    m_Volumes.Add(new Volume
                    {
                        Layout = checkpoint, Zone = zone.id,
                        Box = new Bounds(bottom + Vector3.up * (checkpoint.size.y * 0.5f), checkpoint.size)
                    });
                }

            m_Puzzle.Completed += OnCompleted;
            m_Puzzle.PuzzleReset += OnPuzzleReset;
            m_Puzzle.ZoneReset += OnZoneReset;
            m_Ready = true;

            if (!TryLoadStored()) ForgetSaved();
            CurrentZone = ZoneOfPlayer(fresh: true) ?? CurrentZone;
        }

        void OnDestroy()
        {
            if (!m_Ready || m_Puzzle == null) return;
            m_Puzzle.Completed -= OnCompleted;
            m_Puzzle.PuzzleReset -= OnPuzzleReset;
            m_Puzzle.ZoneReset -= OnZoneReset;
        }

        bool TryLoadStored()
        {
            if (!CheckpointStore.TryLoad(LevelId, LayoutHash, out string json)) return false;
            try
            {
                WorldSnapshot snapshot = WorldSnapshot.FromJson(json);
                Volume volume = m_Volumes.Find(v => v.Layout.id == snapshot.checkpointId);
                if (volume == null) throw new FormatException($"unknown checkpoint '{snapshot.checkpointId}'");
                m_Puzzle.RestoreCheckpoint(snapshot, volume.Layout);
                FindAnyObjectByType<RoomVisitLog>()?.Restore(snapshot.visited); // Ch4 §5.2 floor plan
                LastCheckpoint = LoadedCheckpoint = volume.Layout.id;
                CurrentZone = volume.Zone;
                snapshot.Bind(Layout);
                LastSaved = snapshot;
                Debug.Log($"{PlaytestLog.Prefix} checkpoint_load level={LevelId} id={volume.Layout.id} zone={volume.Zone} " +
                          $"time={snapshot.elapsedSeconds.ToString("F2", CultureInfo.InvariantCulture)}");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Checkpoint] Ignoring {CheckpointStore.FilePath}: {e.Message}. " +
                                 "Starting from the beginning of the level.");
                return false;
            }
        }

        /// <summary>
        /// Level start / restart: nothing saved yet; the checkpoint around the player (the level spawn) counts as the
        /// current one, so standing there does not write a file equal to the level start.
        /// </summary>
        internal void ForgetSaved()
        {
            LastSaved = null;
            LastCheckpoint = m_Ready ? VolumeAtFeet()?.Layout.id : null;
        }

        void OnPuzzleReset() => ForgetSaved();

        /// <summary>
        /// A zone reset lands the player on the zone's first checkpoint: that checkpoint saves the reset state once the
        /// player is settled, even when it was the last one saved (else Continue would bring the undone state back).
        /// </summary>
        void OnZoneReset(string zone)
        {
            LastCheckpoint = null;
            CurrentZone = ZoneOfPlayer(fresh: true) ?? CurrentZone;
        }

        void OnCompleted(GoalZone _)
        {
            CheckpointStore.Clear();
            LastSaved = null;
            Debug.Log($"[Checkpoint] Cleared on completion of {LevelId}");
        }

        Volume VolumeAtFeet()
        {
            Vector3 feet = m_Player.FeetPosition + m_Player.Up * FeetLift;
            foreach (Volume volume in m_Volumes)
                if (volume.Box.Contains(feet)) return volume;
            return null;
        }

        /// <summary><paramref name="fresh"/>: look the room up now (the graph's PlayerRoom is updated once per frame).</summary>
        string ZoneOfPlayer(bool fresh = false)
        {
            RoomShell room = !fresh && m_Graph.PlayerRoom != null ? m_Graph.PlayerRoom
                : m_Graph.FindRoomContaining(m_Player.transform.position, 0.6f);
            return room != null ? m_Graph.ZoneOfRoom(room.RoomId) : null;
        }

        /// <summary>Not a moment to save: the same conditions as <c>StuckDetector.Busy</c>.</summary>
        public bool Busy =>
            m_Puzzle.State != PuzzleState.Playing || m_Puzzle.ResetPending
            || (m_Traversal != null && m_Traversal.IsTransitioning)
            || (m_Rotation != null && m_Rotation.Mode == RotateMode.Rotating)
            || m_Player.InStasis || !m_Player.IsGrounded || GamePause.IsPaused;

        void Update()
        {
            if (!m_Ready) return;
            string zone = ZoneOfPlayer();
            if (zone != null && zone != CurrentZone)
            {
                CurrentZone = zone;
                ZoneEntered?.Invoke(zone);
            }
            Volume inside = VolumeAtFeet();
            InsideCheckpoint = inside?.Layout.id;
            if (inside == null || inside.Layout.id == LastCheckpoint || Busy) return;
            Save(inside);
        }

        void Save(Volume volume)
        {
            WorldSnapshot snapshot = WorldSnapshot.Capture(m_Graph, MovableBody.All, Layout, LevelId, LayoutHash,
                volume.Layout.id, volume.Zone, m_Puzzle.ElapsedSeconds, m_Puzzle.Counters);
            RoomVisitLog visits = FindAnyObjectByType<RoomVisitLog>();
            if (visits != null) snapshot.visited = visits.Export();
            CheckpointStore.Save(snapshot.ToJson());
            LastCheckpoint = volume.Layout.id;
            LastSaved = snapshot;
            SaveCount++;
            Debug.Log($"{PlaytestLog.Prefix} checkpoint level={LevelId} id={volume.Layout.id} zone={volume.Zone} " +
                      $"time={m_Puzzle.ElapsedSeconds.ToString("F2", CultureInfo.InvariantCulture)}");
            Saved?.Invoke(volume.Layout.id);
        }
    }
}
