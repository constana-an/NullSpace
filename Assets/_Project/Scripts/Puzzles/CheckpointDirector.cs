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
    ///  - <b>Clear</b>: level completion (except either ending of a level with a <see cref="PostGameReturn"/> point,
    ///    which saves the completed world on that checkpoint instead, and saves it again when the player returns there);
    ///    "play again" from that completion screen; restart level (<see cref="PuzzleDirector.RequestRestart"/>); New Game
    ///    (<see cref="LevelFlow.NewGame"/>).
    ///  - After a zone reset the landing checkpoint saves the reset state (even if it was the last one saved).
    ///  - <see cref="CurrentZone"/>: zone of the player's room; the last known zone while in no room.
    ///  - <b>Fall-out respawn</b> (Ch4 S6): falling more than <see cref="FallOutMargin"/> outside the level's outer box
    ///    puts the player on the last checkpoint reached (stood on while settled, or loaded) in <see cref="CurrentZone"/>,
    ///    else that zone's first checkpoint. Only the player moves: no world state is reset and nothing is saved there
    ///    and then (a save can follow once the player stands settled on a checkpoint that is not the last saved one).
    /// </summary>
    [DefaultExecutionOrder(65)] // Start after PuzzleDirector (60) took the initial snapshot; Update after its reset step
    public class CheckpointDirector : MonoBehaviour
    {
        public const string ObjectName = "CheckpointDirector";
        /// <summary>Feet are tested this far above the sole (same as the goal check).</summary>
        const float FeetLift = 0.05f;
        /// <summary>Fall-out distance outside the union of all rooms' outer boxes, metres (about 2 s of falling).</summary>
        public const float FallOutMargin = 20f;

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
        /// <summary>Fall-out respawns so far (tests).</summary>
        public int FallOutCount { get; private set; }
        /// <summary>The checkpoint the last fall-out respawn used.</summary>
        public string LastFallOutCheckpoint { get; private set; }
        /// <summary>Last checkpoint reached in a zone (stood on while settled, or loaded); null if none yet.</summary>
        public string ReachedIn(string zone) => zone != null && m_Reached.TryGetValue(zone, out string id) ? id : null;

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
        readonly Dictionary<string, string> m_Reached = new Dictionary<string, string>();
        PlayerRespawn m_Respawn;
        bool m_Ready;
        /// <summary>The completed world was saved and the player has not chosen yet (hall, replay, menu).</summary>
        bool m_KeptOnCompletion;

        void Start()
        {
            m_Graph = FindAnyObjectByType<RoomGraphManager>();
            m_Puzzle = FindAnyObjectByType<PuzzleDirector>();
            m_Player = m_Graph != null && m_Graph.Player != null ? m_Graph.Player : FindAnyObjectByType<PlayerMotor>();
            if (m_Graph == null || m_Puzzle == null || m_Player == null || m_Graph.LevelJson == null) { enabled = false; return; }
            m_Traversal = FindAnyObjectByType<DoorTraversalController>();
            m_Rotation = FindAnyObjectByType<RoomRotationController>();
            string json = m_Graph.LevelJson.text;
            Layout = m_Graph.Layout ?? LevelLayout.FromJson(json);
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
            m_Puzzle.Undone += OnUndone;
            m_Puzzle.ReturnedToExplore += OnReturnedToExplore;
            m_Respawn = m_Player.GetComponent<PlayerRespawn>();
            if (m_Respawn != null)
            {
                var area = new Bounds();
                for (int i = 0; i < Layout.rooms.Count; i++)
                {
                    Bounds outer = LevelLayout.OuterBounds(Layout.rooms[i]);
                    if (i == 0) area = outer; else area.Encapsulate(outer);
                }
                m_Respawn.SetLevelArea(area, FallOutMargin);
                m_Respawn.FellOutHandler = OnFellOut;
            }
            m_Ready = true;

            if (!TryLoadStored()) ForgetSaved();
            CurrentZone = ZoneOfPlayer(fresh: true) ?? CurrentZone;
        }

        void OnDestroy()
        {
            if (!m_Ready || m_Puzzle == null) return;
            if (m_Respawn != null && m_Respawn.FellOutHandler == (Func<bool>)OnFellOut) m_Respawn.FellOutHandler = null;
            m_Puzzle.Completed -= OnCompleted;
            m_Puzzle.PuzzleReset -= OnPuzzleReset;
            m_Puzzle.ZoneReset -= OnZoneReset;
            m_Puzzle.Undone -= OnUndone;
            m_Puzzle.ReturnedToExplore -= OnReturnedToExplore;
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
                m_Reached[volume.Zone] = volume.Layout.id;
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

        /// <summary>Ch6 phase 2 §1.4: the current act (null without acts) — checkpoints of other acts do not count.</summary>
        string ActId => ActDirector.Active != null ? ActDirector.Active.CurrentId : null;

        bool InAct(Volume volume) => ActId == null || LevelLayout.CheckpointInAct(volume.Layout, ActId);

        /// <summary>
        /// Ch6 phase 2 §1.3: an act just started on <paramref name="checkpoint"/> (the player stands on it, the world is
        /// the act start): written at once, so quitting during the act card still continues in this act.
        /// </summary>
        internal void SaveActStart(CheckpointLayout checkpoint)
        {
            if (!m_Ready || checkpoint == null) return;
            Volume volume = m_Volumes.Find(v => v.Layout.id == checkpoint.id);
            if (volume == null) return;
            m_KeptOnCompletion = false;
            m_Reached.Clear();
            CurrentZone = volume.Zone;
            m_Reached[volume.Zone] = volume.Layout.id;
            SaveForced(volume, "act start");
        }

        void OnPuzzleReset()
        {
            // "Play again" from the day ending: the completed world kept for the hall must not come back on Continue.
            // Only this session's own post-game save (other levels and resets keep the old behaviour).
            if (m_KeptOnCompletion) CheckpointStore.Clear();
            m_KeptOnCompletion = false;
            m_Reached.Clear();
            ForgetSaved();
            // Ch6 phase 2 §1.3: restarting a later act lands on its start, and Continue must come back there (the
            // restart cleared the file), so that start is written now.
            if (ActDirector.Active != null && ActDirector.Active.Current > 0)
                SaveActStart(Layout.ActStartCheckpoint(ActDirector.Active.CurrentId));
        }

        /// <summary>
        /// A zone reset lands the player on the zone's first checkpoint: that checkpoint saves the reset state once the
        /// player is settled, even when it was the last one saved (else Continue would bring the undone state back).
        /// </summary>
        void OnZoneReset(string zone)
        {
            LastCheckpoint = null;
            CurrentZone = ZoneOfPlayer(fresh: true) ?? CurrentZone;
        }

        /// <summary>
        /// Undoing a Reset brings back the pre-reset world, but the file may hold the reset state (a zone reset saves its
        /// first checkpoint): the next settled checkpoint saves again, even the one last saved.
        /// </summary>
        void OnUndone()
        {
            if (m_Puzzle.LastUndoKind is "reset" or "resetZone") LastCheckpoint = null;
        }

        void OnCompleted(GoalZone goal)
        {
            // Post-game (user 2026-11-29): the day ending of a level with a return point keeps the completed world, on
            // the return checkpoint, so Continue lands in the hall with every mechanism kept.
            Volume hall = ReturnVolume(goal);
            if (hall != null)
            {
                m_KeptOnCompletion = true;
                SaveForced(hall, "completion");
                return;
            }
            CheckpointStore.Clear();
            LastSaved = null;
            Debug.Log($"[Checkpoint] Cleared on completion of {LevelId}");
        }

        /// <summary>The return point's volume for a completion through <paramref name="goal"/> (either ending, user
        /// 2026-11-29); null = clear as before.</summary>
        Volume ReturnVolume(GoalZone goal)
        {
            if (goal == null) return null;
            string id = PostGameReturn.CheckpointFor(Layout.levelId);
            return id != null ? m_Volumes.Find(v => v.Layout.id == id) : null;
        }

        /// <summary>
        /// "Return to the hall": the player stands on the return checkpoint with the world as it was. Saved at once
        /// (not on the next settled frame), so quitting right away still continues here.
        /// </summary>
        void OnReturnedToExplore(string checkpointId)
        {
            Volume volume = m_Volumes.Find(v => v.Layout.id == checkpointId);
            if (volume == null) return;
            m_KeptOnCompletion = false;
            CurrentZone = volume.Zone;
            m_Reached[volume.Zone] = volume.Layout.id;
            SaveForced(volume, "return");
        }

        void SaveForced(Volume volume, string reason)
        {
            Save(volume);
            Debug.Log($"[Checkpoint] Saved on {reason} of {LevelId} at {volume.Layout.id}");
        }

        /// <summary>
        /// Updates only the optional chapter 4 extras (campus stars, lobby bell) in the last written checkpoint. The world
        /// in it stays the one captured when the player stood on that checkpoint: recapturing it here would pair a
        /// half-done world with an old checkpoint, and skip <see cref="Busy"/>. Nothing written yet = nothing to update;
        /// the extras go in with the next checkpoint save.
        /// </summary>
        internal void ResaveCurrentIfAny()
        {
            if (LastSaved == null) return;
            SchoolCampusStarsDirector stars = FindAnyObjectByType<SchoolCampusStarsDirector>();
            SchoolDismissalBell bell = FindAnyObjectByType<SchoolDismissalBell>();
            LastSaved.RecordSchoolExtras(stars != null ? stars.CaptureEarned() : null, bell != null && bell.HasRung);
            if (!CheckpointStore.Save(LastSaved.ToJson()))
                Debug.LogWarning($"[Checkpoint] Could not update the school extras of {LevelId}");
        }

        Volume VolumeAtFeet()
        {
            Vector3 feet = m_Player.FeetPosition + m_Player.Up * FeetLift;
            foreach (Volume volume in m_Volumes)
                if (volume.Box.Contains(feet) && InAct(volume)) return volume;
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
            || m_Player.InStasis || !m_Player.IsGrounded || GamePause.IsPaused
            || MovableBody.AnySlidingOffLoop // Ch6 §2.4 / Issue #74: an off-loop slide is not settled; a looping box is
            || FootprintSystem.AnyActive // Ch6 P2 §6.5: recording / replaying footprints
            || PlatformSystem.AnyMoving // Ch6 P2 §8.0.8: a platform off its stop is not a settled state
            || WaterSystem.AnyBusy; // Ch6 P2 §9.6: water moving, or the player being set back on dry ground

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
            if (inside == null || Busy) return;
            m_Reached[inside.Zone] = inside.Layout.id;
            if (inside.Layout.id == LastCheckpoint || Time.unscaledTime < m_RetryAt) return;
            Save(inside);
        }

        /// <summary>
        /// <see cref="PlayerRespawn.FellOutHandler"/>: back onto the current zone's last reached checkpoint (else its first
        /// one). Deferred (true, nothing done) while a reset or traversal transition is running; those place the player.
        /// </summary>
        bool OnFellOut()
        {
            if (!m_Ready || !enabled) return false;
            if (m_Puzzle.ResetPending || (m_Traversal != null && m_Traversal.IsTransitioning) || m_Player.InStasis) return true;
            string zone = CurrentZone;
            ZoneLayout zoneLayout = zone != null ? Layout.Zone(zone) : null;
            if (zoneLayout == null || zoneLayout.checkpoints.Count == 0) return false;
            string reached = ReachedIn(zone);
            CheckpointLayout checkpoint = zoneLayout.checkpoints.Find(c => c.id == reached)
                                          ?? m_Puzzle.ZoneLanding(zone) ?? zoneLayout.checkpoints[0];
            m_Puzzle.PlaceAtCheckpoint(checkpoint);
            Physics.SyncTransforms();
            FallOutCount++;
            LastFallOutCheckpoint = checkpoint.id;
            Debug.Log($"{PlaytestLog.Prefix} respawn level={LevelId} zone={zone} checkpoint={checkpoint.id} reason=fell_out");
            return true;
        }

        const float RetrySeconds = 1f;
        float m_RetryAt;

        /// <summary>Checkpoint writes that failed (tests).</summary>
        public int SaveFailCount { get; private set; }

        // Only update the pause location after the exact pending snapshot has made it to disk.
        internal bool RetryCheckpoint()
        {
            if (!CheckpointStore.Retry()) return false;
            if (CheckpointStore.TryLoad(LevelId, LayoutHash, out string json, quietOtherLevel: true))
            {
                LastSaved = WorldSnapshot.FromJson(json);
                LastCheckpoint = LastSaved.checkpointId;
                SaveCount++;
                Saved?.Invoke(LastCheckpoint);
            }
            return true;
        }

        void Save(Volume volume)
        {
            WorldSnapshot snapshot = WorldSnapshot.Capture(m_Graph, MovableBody.All, Layout, LevelId, LayoutHash,
                volume.Layout.id, volume.Zone, m_Puzzle.ElapsedSeconds, m_Puzzle.Counters);
            RoomVisitLog visits = FindAnyObjectByType<RoomVisitLog>();
            if (visits != null) snapshot.visited = visits.Export();
            snapshot.act = ActId ?? ""; // Ch6 phase 2 §1.5
            MirrorSystem mirrors = MirrorSystem.Find(); // Ch5 §3.3 (v2)
            if (mirrors != null) snapshot.RecordMirrorYaws(mirrors.CaptureYaws());
            AnamorphSystem anamorph = AnamorphSystem.Find(); // Ch5 §2.3 (v2): permanent real figures
            if (anamorph != null) snapshot.RecordRealFigures(anamorph.CaptureRealFigures());
            NightDirector.Active?.Record(snapshot); // Ch5 night §4.8: time, lit stars, latched sources
            if (NightDirector.Active == null && m_Graph.Latch != null) snapshot.RecordLatched(m_Graph.Latch.Sorted()); // Ch7 §8
            SteamSystem steam = SteamSystem.Find(); // Ch6 §1.4 (v4): melted ice (melting in progress is not saved)
            if (steam != null) snapshot.RecordMelted(steam.CaptureMelted());
            FootprintSystem footprints = FootprintSystem.Find(); // Ch6 P2 §6.5: settled trails (Busy while active)
            if (footprints != null) snapshot.RecordFootprints(footprints.CaptureSaved());
            ShojiSystem shoji = ShojiSystem.Find(); // Ch6 P2 §7.5: lanterns (in hand too: not Busy)
            if (shoji != null) snapshot.RecordLamps(shoji.CaptureSaved());
            CarrySystem carry = CarrySystem.Find(); // Ch7 carry §4: items (in hand too: not Busy)
            if (carry != null) snapshot.RecordItems(carry.CaptureSaved());
            if (FollowSpot.All.Count > 0) snapshot.RecordSpots(FollowSpot.CaptureAll()); // Ch7 stage machinery §3
            PlatformSystem platforms = PlatformSystem.Find(); // Ch6 P2 §8.0.8: stops (Busy while one moves)
            if (platforms != null) snapshot.RecordPlatforms(platforms.CaptureSaved());
            SnowSystem snow = SnowSystem.Find(); // Ch6 P2 §8.6: snow in the buckets
            if (snow != null) snapshot.RecordSnowBuckets(snow.CaptureSaved());
            SchoolCampusStarsDirector schoolStars = FindAnyObjectByType<SchoolCampusStarsDirector>();
            SchoolDismissalBell schoolBell = FindAnyObjectByType<SchoolDismissalBell>();
            if (schoolStars != null || schoolBell != null)
                snapshot.RecordSchoolExtras(schoolStars != null ? schoolStars.CaptureEarned() : null, schoolBell != null && schoolBell.HasRung);
            WaterSystem water = WaterSystem.Find(); // Ch6 P2 §9.6: valves and inlets (Busy while water moves)
            if (water != null) snapshot.RecordWater(water.CaptureSavedValves(), water.CaptureSavedInlets());
            if (!CheckpointStore.Save(snapshot.ToJson()))
            {
                // Not saved: keep the previous checkpoint as the last one, so standing here (or coming back) retries.
                m_RetryAt = Time.unscaledTime + RetrySeconds;
                SaveFailCount++;
                Debug.Log($"{PlaytestLog.Prefix} checkpoint_failed level={LevelId} id={volume.Layout.id} zone={volume.Zone}");
                return;
            }
            LastCheckpoint = volume.Layout.id;
            LastSaved = snapshot;
            SaveCount++;
            Debug.Log($"{PlaytestLog.Prefix} checkpoint level={LevelId} id={volume.Layout.id} zone={volume.Zone} " +
                      $"time={m_Puzzle.ElapsedSeconds.ToString("F2", CultureInfo.InvariantCulture)}");
            Saved?.Invoke(volume.Layout.id);
        }
    }
}
