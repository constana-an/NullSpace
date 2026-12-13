using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Chapter 5 night line robots on <c>Level_C5_Monument</c> (Ch5_Night_Amendment §6 / §10):
    /// (a) the time switch — the crypt door gives night only once the three locks are latched (rule C), every other hall
    /// door gives day, and a pit return / respawn / zone reset / checkpoint load never switch (the load restores);
    /// (b) the W / E / D night tasks through <see cref="LevelC5NightAutoplay"/>, each with its wrong route first;
    /// plus contract T1 (the slit's moon strip off-centre with a sideways nudge) and T3 (the E4 ×2 eclipse of
    /// Moon_E1 measured against the real colliders).
    /// The robots restore the three latches as a checkpoint load would (the day line that earns them is
    /// <c>LevelC5MonumentPlayTests</c>' job); the night itself always comes by play, through the crypt door.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC5NightPlayTests : LevelRobotFixture
    {
        protected override string SceneName => LevelC5MonumentAutoplay.Id;

        static readonly List<string> s_Lines = new List<string>();
        static void OnLog(string message, string stack, LogType type)
        {
            if (message != null && message.StartsWith(PlaytestLog.Prefix)) s_Lines.Add(message);
        }

        public override void Setup()
        {
            base.Setup();
            s_Lines.Clear();
            Application.logMessageReceived += OnLog;
        }

        public override void TearDown()
        {
            Application.logMessageReceived -= OnLog;
            base.TearDown();
        }

        static NightDirector Night => NightDirector.Active;
        static MirrorSystem Mirrors => MirrorSystem.Find();
        static AnamorphSystem Figures => AnamorphSystem.Find();
        static TimeOfDay Now => LevelTime.LevelCurrent;
        static string LogTail() => string.Join("\n", s_Lines);
        static RoomShell Shell(string id) => Graph.Rooms.First(r => r.RoomId == id);

        /// <summary>D1's top slab (k = 20) by the crypt door Socket_D1_N.</summary>
        static readonly Vector3 WellTop = new Vector3(10f, 0f, -21f);

        static void Latch(params string[] ids)
        {
            Graph.RestoreLatches(ids);
            Assert.AreEqual(ids.Length, Graph.Latch.LatchedCount);
        }

        /// <summary>Walks to 1.2 m in front of a door (on the player's level) and through it.</summary>
        IEnumerator CrossDoor(string socket, string room)
        {
            DoorFrame f = Graph.FrameOf(socket);
            Vector3 front = f.Center - f.Normal * 1.2f;
            front += Motor.Up * Vector3.Dot(Motor.FeetPosition - front, Motor.Up);
            yield return WalkTo(front, 0.25f);
            int n = Traversal.TraversalCount;
            yield return WalkThrough(f.Center + f.Normal * 3f, n + 1, 10f);
            Assert.AreEqual(room, RoomName, $"through {socket}");
        }

        /// <summary>From the top of the well through the crypt door into the hall.</summary>
        IEnumerator UpTheCryptDoor()
        {
            Motor.Teleport(WellTop, Quaternion.identity);
            yield return WaitSeconds(0.5f);
            Assert.AreEqual("Room_D1", RoomName);
            yield return CrossDoor("Socket_D1_N", "Room_H1");
        }

        // ------------------------------------------------------------------------------------ (a) time switch

        [UnityTest, Timeout(300000)]
        public IEnumerator NightHall_DayDoorCaptureRestoresSkyInTheSameFrame()
        {
            yield return LoadAndSettle();
            Latch(LevelC5NightAutoplay.Locks);
            yield return UpTheCryptDoor();
            Assert.AreEqual(TimeOfDay.Night, Now);
            var dome = Object.FindAnyObjectByType<BoulleeDomeReveal>();
            var rig = Object.FindAnyObjectByType<BoulleeThroughViewRig>();
            RoomShell hall = Shell("Room_H1");
            Vector3 dayDoor = Graph.FrameOf("Socket_H1_S").Center;

            void CheckCapture()
            {
                Assert.IsTrue(dome.NightLook);
                Vector4 sky = dome.SkyValue;
                Assert.Greater(sky.x, 0f);
                rig.BeginCapture(hall, dayDoor);
                try { Assert.IsFalse(dome.NightLook, "the south door previews day"); }
                finally { rig.EndCapture(hall); }
                // No yield here. LateUpdate on the next frame would mask the flash.
                Assert.IsTrue(dome.NightLook);
                Assert.AreEqual(sky, dome.SkyValue);
            }

            Assert.AreEqual(BoulleeDomeReveal.Phase.Waiting, dome.State);
            CheckCapture();
            Motor.Teleport(new Vector3(0f, 0f, -6f), Quaternion.identity);
            yield return WaitUntil(() => dome.State == BoulleeDomeReveal.Phase.Playing, 3f);
            CheckCapture();
        }

        [UnityTest, Timeout(300000)]
        [Exhaustive] // 30 s (2026-12-03)
        public IEnumerator TimeSwitch_CryptDoorNeedsAllThreeLatches_OtherHallDoorsAreDay()
        {
            yield return LoadAndSettle();
            Assert.AreEqual(TimeOfDay.Day, Now, "the level starts by day");
            Assert.AreEqual(0, Graph.Latch.LatchedCount);

            // rule C: nothing latched → the crypt door is a day door
            yield return UpTheCryptDoor();
            Assert.AreEqual(TimeOfDay.Day, Now, "crypt door, no lock latched: day");
            Assert.AreEqual(0, Night.SwitchCount);
            Assert.AreEqual(1, Night.RefusedCount, "the refused crypt door says why");
            StringAssert.Contains("night_refused level=Level_C5_Monument via=Socket_H1_D missing=3/3", LogTail());

            // two of three is still day
            Latch("Sensor_W4", "Plate_E5");
            yield return CrossDoor("Socket_H1_D", "Room_D1");
            yield return CrossDoor("Socket_D1_N", "Room_H1");
            Assert.AreEqual(TimeOfDay.Day, Now, "crypt door, two locks latched: day");
            Assert.AreEqual(0, Night.SwitchCount);
            Assert.AreEqual(2, Night.RefusedCount);
            StringAssert.Contains("missing=1/3", LogTail());

            // all three: night
            Latch(LevelC5NightAutoplay.Locks);
            yield return CrossDoor("Socket_H1_D", "Room_D1");
            Assert.AreEqual(TimeOfDay.Day, Now, "D1 is not the hall: no switch on the way down");
            yield return CrossDoor("Socket_D1_N", "Room_H1");
            Assert.AreEqual(TimeOfDay.Night, Now, "crypt door, all three latched: night");
            Assert.AreEqual(1, Night.SwitchCount);
            Assert.AreEqual(2, Night.RefusedCount, "a granted night is not a refusal");
            StringAssert.Contains("time level=Level_C5_Monument to=night via=Socket_H1_D", LogTail());

            // out through the south door: S4 is not the hall (still night); back in = day
            yield return WalkTo(new Vector3(0f, 0f, -13.5f), 0.3f, 12f);
            yield return CrossDoor("Socket_H1_S", "Room_S4");
            Assert.AreEqual(TimeOfDay.Night, Now, "S4: still night");
            yield return CrossDoor("Socket_S4_2", "Room_H1");
            Assert.AreEqual(TimeOfDay.Day, Now, "into the hall by the south door: day");
            Assert.AreEqual(2, Night.SwitchCount);
            StringAssert.Contains("time level=Level_C5_Monument to=day via=Socket_H1_S", LogTail());

            // and the crypt door again: night again
            yield return WalkTo(new Vector3(11f, 0f, -13.5f), 0.3f, 12f);
            yield return CrossDoor("Socket_H1_D", "Room_D1");
            yield return CrossDoor("Socket_D1_N", "Room_H1");
            Assert.AreEqual(TimeOfDay.Night, Now);
            Assert.AreEqual(3, Night.SwitchCount);
        }

        [UnityTest, Timeout(300000)]
        [Exhaustive] // 25 s (2026-12-03)
        public IEnumerator NightOpen_BackInTheHallByDay_RemindsOnce_AndTheDoorMarksSaySo()
        {
            // playtest 2026-12-02: every lock latched, yet the tester kept walking into the hall by day
            yield return LoadAndSettle();
            var glyphs = Object.FindAnyObjectByType<TimeDoorGlyphs>();
            Assert.IsNotNull(glyphs, "the hall's doors get sun / moon marks");
            Assert.IsTrue(glyphs.Marks.Any(m => m.mark.Night && m.mark.SocketId == "Socket_D1_N"), "a moon on the crypt side");
            Assert.IsTrue(glyphs.Marks.Any(m => !m.mark.Night && m.mark.SocketId == "Socket_S4_2"), "a sun on the south side");
            foreach (var (mark, r) in glyphs.Marks)
            {
                Assert.IsNotNull(r, mark.SocketId);
                Assert.IsNull(r.GetComponent<Collider>(), "marks are renderers only");
            }
            var moon = glyphs.Marks.First(m => m.mark.Night).renderer;
            Assert.AreEqual(0f, MonumentGlyphs.GlowOf(moon), 1e-3f, "carved while night is shut");

            // out and back by the south door, night still shut: no reminder
            Motor.Teleport(new Vector3(0f, 0f, -10f), Quaternion.identity);
            yield return WaitSeconds(0.5f);
            Assert.AreEqual("Room_H1", RoomName);
            var verbs = Object.FindAnyObjectByType<NullSpace.UI.VerbRowView>();
            Assert.IsNotNull(verbs, "the HUD has the verb row");
            StringAssert.Contains("Scale:Dim", verbs.Text, "the hall does not scale: the chip is dim");
            yield return WalkTo(new Vector3(0f, 0f, -13.5f), 0.3f, 12f);
            yield return CrossDoor("Socket_H1_S", "Room_S4");
            yield return CrossDoor("Socket_S4_2", "Room_H1");
            Assert.AreEqual(0, Night.NightWaitingCount);

            Latch(LevelC5NightAutoplay.Locks);
            yield return null;
            Assert.IsTrue(glyphs.NightOpen);
            Assert.AreEqual(1f, MonumentGlyphs.GlowOf(moon), 1e-3f, "moon white once every lock is latched");

            yield return WalkTo(new Vector3(0f, 0f, -13.5f), 0.3f, 12f);
            yield return CrossDoor("Socket_H1_S", "Room_S4");
            yield return CrossDoor("Socket_S4_2", "Room_H1");
            Assert.AreEqual(TimeOfDay.Day, Now);
            Assert.AreEqual(1, Night.NightWaitingCount, "back by day with night open: one reminder");
            StringAssert.Contains("night_waiting level=Level_C5_Monument via=Socket_H1_S", LogTail());
            yield return WalkTo(new Vector3(0f, 0f, -13.5f), 0.3f, 12f);
            yield return CrossDoor("Socket_H1_S", "Room_S4");
            yield return CrossDoor("Socket_S4_2", "Room_H1");
            Assert.AreEqual(1, Night.NightWaitingCount, "only once");
        }

        [UnityTest, Timeout(300000)]
        [Exhaustive] // 23 s (2026-12-03)
        public IEnumerator I6_D1ReturnLift_DormantUntilD3Latched_RidesToTheCryptDoor()
        {
            yield return LoadAndSettle();
            var lift = Object.FindAnyObjectByType<D1ReturnLift>();
            Assert.IsNotNull(lift, "Room_D1 has the return plinth");
            Motor.Teleport(new Vector3(11f, -19.96f, -23.7f), Quaternion.identity); // on the slab at the well floor
            yield return WaitSeconds(0.5f);
            Assert.AreEqual("Room_D1", RoomName);
            Assert.IsFalse(lift.CanInteract, "dormant before D3's sensor latched");

            Latch("D3_Sensor");
            yield return null;
            Assert.IsTrue(lift.CanInteract, "unlocked once D3 latched, player on the slab");
            lift.Interact();
            Assert.IsTrue(lift.IsMoving);
            yield return WaitSeconds(D1ReturnLift.TravelSeconds + 0.8f);
            Assert.IsFalse(lift.IsMoving);
            Assert.IsTrue(lift.IsAtTop);
            Assert.IsFalse(Motor.InStasis, "the ride ends out of stasis");
            Assert.AreEqual(0f, Motor.FeetPosition.y, 0.15f, "feet at the crypt-door landing height");
            Assert.AreEqual("Room_D1", RoomName);
            yield return CrossDoor("Socket_D1_N", "Room_H1");
            yield return WaitSeconds(0.3f);
            Assert.IsFalse(lift.IsAtTop, "out of D1 the slab goes back down");
        }

        /// <summary>
        /// c5-p0 P0-3: with reduced motion the lift never shows the 20 m ride: the feet stay at the start while the screen
        /// is not yet black and are at the end once it clears again; it arrives where the normal ride does, out of stasis,
        /// same room and time of day; a second Interact during the ride does nothing; a pause holds it; going back down is
        /// the same; Reset Puzzle mid-ride leaves no ride, stasis or black screen behind.
        /// </summary>
        [UnityTest, Timeout(300000)]
        [Exhaustive] // 22 s (2026-12-03)
        public IEnumerator I6_D1ReturnLift_ReducedMotion_FadesInsteadOfRiding()
        {
            yield return LoadAndSettle();
            RotationComfort comfort = ComfortSettings.Rotation;
            ComfortSettings.Rotation = RotationComfort.ReducedMotion;
            try
            {
                var lift = Object.FindAnyObjectByType<D1ReturnLift>();
                Vector3 slab = new Vector3(11f, -19.96f, -23.7f);
                Motor.Teleport(slab, Quaternion.identity);
                yield return WaitSeconds(0.5f);
                Latch("D3_Sensor");
                yield return null;
                TimeOfDay before = Now;
                float pitch = Camera.Pitch;

                IEnumerator Ride(float fromY, float toY, string step, bool pauseMidway)
                {
                    Assert.IsTrue(lift.CanInteract, $"{step}: can ride");
                    int rides = lift.RideCount;
                    lift.Interact();
                    lift.Interact(); // a second press during the ride does nothing
                    Assert.AreEqual(rides + 1, lift.RideCount, $"{step}: one ride");
                    Assert.IsTrue(lift.IsMoving && lift.LastRideReduced, $"{step}: the reduced path");
                    float t = 0f;
                    bool paused = false;
                    while (lift.IsMoving && t < 3f)
                    {
                        float y = Motor.FeetPosition.y;
                        bool atStart = Mathf.Abs(y - fromY) < 0.2f, atEnd = Mathf.Abs(y - toY) < 0.2f;
                        Assert.IsTrue(atStart || atEnd, $"{step}: never in between (feet y {y:F2} at {t:F2} s)");
                        if (atEnd) Assert.Greater(Puzzle.FadeAlpha, 0.8f, $"{step}: placed in the black (at most a frame or two into the fade-in)");
                        if (pauseMidway && !paused && t > 0.1f)
                        {
                            paused = true;
                            GamePause.Pause();
                            yield return WaitSeconds(0.6f); // real time; the game clock stands still
                            Assert.IsTrue(lift.IsMoving, $"{step}: a pause holds the ride");
                            Assert.AreEqual(fromY, Motor.FeetPosition.y, 0.2f, $"{step}: still at the start while paused");
                            GamePause.Resume();
                        }
                        yield return null;
                        t += Time.deltaTime;
                    }
                    Assert.IsFalse(lift.IsMoving, $"{step}: arrived");
                    Assert.Less(t, 0.6f, $"{step}: a short fade, not the {D1ReturnLift.TravelSeconds} s ride");
                    Assert.IsFalse(Motor.InStasis, $"{step}: out of stasis");
                    Assert.AreEqual(toY, Motor.FeetPosition.y, 0.15f, $"{step}: feet at the other end");
                    yield return WaitUntil(() => Puzzle.FadeAlpha <= 0f, 2f);
                    yield return WaitSeconds(0.4f);
                    Assert.AreEqual(toY, Motor.FeetPosition.y, 0.15f, $"{step}: stands there (no fall)");
                    Assert.AreEqual("Room_D1", RoomName, $"{step}: still in D1");
                    Assert.AreEqual(before, Now, $"{step}: the ride does not change the time of day");
                    Assert.AreEqual(pitch, Camera.Pitch, 0.5f, $"{step}: no pitch change");
                }

                yield return Ride(-19.96f, 0f, "up", pauseMidway: true);
                Assert.IsTrue(lift.IsAtTop);
                yield return Ride(0f, -19.96f, "down", pauseMidway: false);
                Assert.IsFalse(lift.IsAtTop);

                // Reset Puzzle in the middle of a ride
                lift.Interact();
                yield return null;
                Assert.IsTrue(lift.IsMoving);
                Puzzle.RequestReset();
                yield return WaitUntil(() => !Puzzle.ResetPending && Puzzle.State == PuzzleState.Playing, 4f);
                yield return WaitSeconds(0.8f);
                Assert.IsFalse(lift.IsMoving, "reset: no ride left");
                Assert.IsFalse(lift.IsAtTop, "reset: the slab is at the bottom");
                Assert.IsFalse(Motor.InStasis, "reset: out of stasis");
                Assert.AreEqual(0f, Puzzle.FadeAlpha, 1e-3f, "reset: no black screen left");
            }
            finally
            {
                if (GamePause.IsPaused) GamePause.Resume();
                ComfortSettings.Rotation = comfort;
            }
        }

        /// <summary>
        /// c5-p0 P0-1 (user 2026-11-30): the west and east wing doors keep the time. At night, home from W1 / E1 = still
        /// night (no switch, no crypt dip), the lit stars untouched (a missed star is still missing); a zone reset and a
        /// reload from the saved night keep it; the north door (N1 → H1) and the south door still give Day; by day the wing
        /// doors keep the day; the full restart is Day and a wing door does not bring the night back.
        /// </summary>
        [UnityTest, Timeout(300000)]
        [Exhaustive] // 48 s (2026-12-03)
        public IEnumerator WingDoors_KeepTheNight_NorthAndSouthGiveDay_RestartIsDay()
        {
            yield return LoadAndSettle();
            Latch(LevelC5NightAutoplay.Locks);
            yield return UpTheCryptDoor();
            Assert.AreEqual(TimeOfDay.Night, Now);
            Night.Stars.Restore(new[] { "Star_W" }); // one star lit, Star_E still missing
            int switches = Night.SwitchCount, refused = Night.RefusedCount;

            foreach ((Vector3 inside, string door) in new[]
                     { (new Vector3(-21f, 0f, 0f), "Socket_W1_E"), (new Vector3(21f, 0f, 0f), "Socket_E1_W") })
            {
                Motor.Teleport(inside, Quaternion.identity);
                yield return WaitSeconds(0.5f);
                Assert.AreEqual(TimeOfDay.Night, Now, $"{door}: the wing at night");
                yield return CrossDoor(door, "Room_H1");
                Assert.AreEqual(TimeOfDay.Night, Now, $"{door}: home at night");
                Assert.AreEqual(switches, Night.SwitchCount, $"{door}: no switch");
                Assert.AreEqual(refused, Night.RefusedCount, $"{door}: no refusal");
                CollectionAssert.AreEquivalent(new[] { "Star_W" }, Night.Stars.Sorted().ToArray(), $"{door}: stars untouched");
                Assert.IsTrue(Mirrors.Mirror("M_H").CurrentTime == TimeOfDay.Night, $"{door}: the gameplay is still night");
            }
            StringAssert.DoesNotContain("to=day via=Socket_H1_W", LogTail());
            StringAssert.DoesNotContain("to=day via=Socket_H1_E", LogTail());

            // a zone reset keeps it, and a reload restores it from cp_h
            CheckpointDirector checkpoints = Object.FindAnyObjectByType<CheckpointDirector>();
            int saves = checkpoints.SaveCount, resets = Puzzle.ZoneResetCount;
            Puzzle.RequestZoneReset();
            yield return WaitUntil(() => Puzzle.ZoneResetCount > resets && Puzzle.State == PuzzleState.Playing && !Puzzle.ResetPending, 4f);
            Assert.AreEqual(TimeOfDay.Night, Now, "zone reset after a night wing return: night");
            yield return WaitUntil(() => checkpoints.SaveCount > saves, 4f);
            Assert.AreEqual("Night", checkpoints.LastSaved.time);
            yield return LoadAndSettle();
            Assert.AreEqual(TimeOfDay.Night, Now, "reload: the saved night");
            CollectionAssert.AreEquivalent(new[] { "Star_W" }, Night.Stars.Sorted().ToArray(), "reload: the same stars");
            switches = Night.SwitchCount;

            // zone N: N1 is not the hall (still night); the north door home gives Day
            Motor.Teleport(new Vector3(0f, 0f, 22f), Quaternion.identity);
            yield return WaitSeconds(0.5f);
            Assert.AreEqual("Room_N1", RoomName);
            Assert.AreEqual(TimeOfDay.Night, Now, "N1 at night");
            yield return CrossDoor("Socket_N1_S", "Room_H1");
            Assert.AreEqual(TimeOfDay.Day, Now, "the north door is not a keep door: day");
            Assert.AreEqual(switches + 1, Night.SwitchCount);

            // by day the wing doors keep the day
            Motor.Teleport(new Vector3(-21f, 0f, 0f), Quaternion.identity);
            yield return WaitSeconds(0.5f);
            yield return CrossDoor("Socket_W1_E", "Room_H1");
            Assert.AreEqual(TimeOfDay.Day, Now, "by day the west door keeps the day");
            Assert.AreEqual(switches + 1, Night.SwitchCount);

            // night again by the crypt door, then the full restart: Day, and a wing door keeps that Day
            yield return UpTheCryptDoor();
            Assert.AreEqual(TimeOfDay.Night, Now);
            Puzzle.RequestRestart();
            yield return WaitUntil(() => !Puzzle.ResetPending && Puzzle.State == PuzzleState.Playing, 4f);
            yield return WaitSeconds(0.3f);
            Assert.AreEqual(TimeOfDay.Day, Now, "full restart: day");
            Assert.AreEqual(0, Graph.Latch.LatchedCount, "full restart: no latches");
            Motor.Teleport(new Vector3(21f, 0f, 0f), Quaternion.identity);
            yield return WaitSeconds(0.5f);
            yield return CrossDoor("Socket_E1_W", "Room_H1");
            Assert.AreEqual(TimeOfDay.Day, Now, "after the restart the east door keeps the day");
        }

        [UnityTest, Timeout(300000)]
        [Exhaustive] // 40 s (2026-12-03)
        public IEnumerator TimeKeeps_PitReturn_Respawn_ZoneReset_CheckpointLoadRestoresNight()
        {
            yield return LoadAndSettle();
            Latch(LevelC5NightAutoplay.Locks);
            yield return UpTheCryptDoor();
            Assert.AreEqual(TimeOfDay.Night, Now);
            int switches = Night.SwitchCount;

            // pit: at night the hub's shadow trenches are fog; the moat takes the player and Pit_H puts them back
            int falls = Mirrors.FallCount;
            Motor.Teleport(new Vector3(7f, 0.3f, -8f), Quaternion.identity);
            yield return WaitUntil(() => Mirrors.FallCount > falls, 8f);
            yield return WaitSeconds(0.6f);
            Assert.Greater(Mirrors.FallCount, falls, $"fell into the moat (feet {Motor.FeetPosition})");
            Assert.AreEqual(TimeOfDay.Night, Now, "a pit return keeps the night");
            Assert.AreEqual(switches, Night.SwitchCount);

            // respawn: out of the level → PlayerRespawn's fall-out handler puts the player on the zone's checkpoint
            Motor.Teleport(new Vector3(0f, -400f, 0f), Quaternion.identity);
            yield return WaitUntil(() => RoomName == "Room_H1" && Motor.IsGrounded, 6f);
            yield return WaitSeconds(0.6f);
            Assert.AreEqual("Room_H1", RoomName, $"respawned in the hall (feet {Motor.FeetPosition})");
            Assert.AreEqual(TimeOfDay.Night, Now, "a respawn keeps the night");
            Assert.AreEqual(switches, Night.SwitchCount);

            // zone reset in H: lands on cp_h, keeps time and latches; cp_h saves the night
            CheckpointDirector checkpoints = Object.FindAnyObjectByType<CheckpointDirector>();
            int saves = checkpoints.SaveCount, resets = Puzzle.ZoneResetCount;
            Puzzle.RequestZoneReset();
            yield return WaitUntil(() => Puzzle.ZoneResetCount > resets && Puzzle.State == PuzzleState.Playing && !Puzzle.ResetPending, 4f);
            Assert.AreEqual(resets + 1, Puzzle.ZoneResetCount);
            Assert.AreEqual("Room_H1", RoomName);
            Assert.AreEqual(TimeOfDay.Night, Now, "a zone reset keeps the night");
            Assert.AreEqual(switches, Night.SwitchCount);
            Assert.AreEqual(3, Graph.Latch.LatchedCount, "and the latches");
            yield return WaitUntil(() => checkpoints.SaveCount > saves, 4f);
            Assert.Greater(checkpoints.SaveCount, saves, "cp_h saved");
            Assert.AreEqual("cp_h", checkpoints.LastCheckpoint);
            Assert.AreEqual("Night", checkpoints.LastSaved.time);

            // a reload starts by day, then the checkpoint load restores night without a switch
            yield return LoadAndSettle();
            Assert.AreEqual("cp_h", Object.FindAnyObjectByType<CheckpointDirector>().LoadedCheckpoint);
            Assert.AreEqual(TimeOfDay.Night, Now, "the load restores the saved night");
            Assert.AreEqual(0, Night.SwitchCount, "a restore is no switch");
            Assert.AreEqual(3, Graph.Latch.LatchedCount, "the latches come back with it");
            Assert.IsTrue(Mirrors.Mirror("M_H").CurrentTime == TimeOfDay.Night, "the gameplay follows the restored night");
        }

        // ------------------------------------------------------------------------------- (b) night tasks

        LevelC5NightAutoplay m_Runner;

        IEnumerator RunNight(string segment, float gameSeconds, Action<LevelC5NightAutoplay> configure, string[] latches = null)
        {
            yield return LoadAndSettle();
            Latch(latches ?? LevelC5NightAutoplay.Locks);
            bool? verdict = null;
            string reason = $"no verdict before {gameSeconds} game seconds";
            void OnFinished(AutoplayRunner r) { if (r == m_Runner) { verdict = r.Passed; reason = r.FailReason; } }
            AutoplayRunner.Finished += OnFinished;
            var go = new GameObject("C5_NightRobot");
            m_Runner = go.AddComponent<LevelC5NightAutoplay>();
            m_Runner.StartAt = segment;
            m_Runner.StopAfter = segment;
            configure?.Invoke(m_Runner);
            try
            {
                yield return WaitUntil(() => verdict.HasValue, gameSeconds);
                foreach (string line in m_Runner.SlitReport) Debug.Log("[C5NightRobot] " + line);
                Assert.AreEqual(true, verdict, $"night {segment}: {reason}");
            }
            finally
            {
                AutoplayRunner.Finished -= OnFinished;
                if (go != null) Object.Destroy(go);
            }
        }

        /// <summary>H: the island crank to −114 (NW moon window), over the obelisk's shadow on S_HNW onto H1_LandingNW =
        /// Star_H, back the same way. The lead's Unity check: the solver connects this window only under its support +
        /// 2 m jump model; this walks it with the real body (running jumps over the 1 m corner gaps) and logs it.</summary>
        [UnityTest, Timeout(900000)]
        [Exhaustive] // 31 s (2026-12-03)
        public IEnumerator NightH_MoonNorthWest_ShadowToLandingNW_StarH()
        {
            try { yield return RunNight("NH", 300f, null); }
            finally { foreach (string line in m_Runner.NightHReport) Debug.Log("[C5NightRobot] " + line); }
            CollectionAssert.AreEqual(new[] { "Star_H" }, Night.Stars.Sorted());
            Assert.AreEqual(TimeOfDay.Night, Now);
            Assert.AreEqual(LevelC5NightAutoplay.MoonNorthWest, Mirrors.Mirror("M_H").CommittedYaw, 0.01f);
        }

        /// <summary>S: the day's S segment by play first (F_S1 / F_S2 revealed), night by the crypt door; out the south door
        /// (still night), down through S3 / S2 into the yard, F_S3 from just inside the north door, up the 40.6° ramp (across the view) onto
        /// S1_MoonLedge = Star_S, back down, home (= day) and the crypt dip (= night). Logs the ramp walk.</summary>
        [UnityTest, Timeout(1200000)]
        [Exhaustive] // 38 s (2026-12-03)
        public IEnumerator NightS_RampFromInsideTheNorthDoor_StarS()
        {
            try { yield return RunNight("NS", 600f, r => r.PlayDaySFirst = true); }
            finally { foreach (string line in m_Runner.RampReport) Debug.Log("[C5NightRobot] " + line); }
            CollectionAssert.AreEqual(new[] { "Star_S" }, Night.Stars.Sorted());
            Assert.AreEqual(TimeOfDay.Night, Now);
            Assert.AreEqual("Room_H1", RoomName);
        }

        /// <summary>The night route north: M_H to 56, the shadow over S_HN_N, into N1 (still night, the locks latched).</summary>
        [UnityTest, Timeout(900000)]
        [Exhaustive] // 31 s (2026-12-03)
        public IEnumerator NightN_RouteNorth_MoonWindow56_IntoN1()
        {
            try { yield return RunNight("NN", 300f, null); }
            finally { foreach (string line in m_Runner.NightHReport) Debug.Log("[C5NightRobot] " + line); }
            Assert.AreEqual("Room_N1", RoomName);
            Assert.AreEqual(TimeOfDay.Night, Now);
        }

        static void LightStars(IEnumerable<string> ids)
        {
            foreach (string id in ids) Night.LightStarForTest(id);
        }

        /// <summary>
        /// Zone N at night (zone_n.py, solver NIGHT solution): the five stars lit (given, as a checkpoint load would),
        /// the route north into N1, N4 ×½ → ×2, the sphere's mirror into the moon window (46.5), over the moon strip and
        /// up the cenotaph, F_N_N from the top's north-east corner, up the bridge onto the star disc = nightGoal; the
        /// night ending (NightEnding, save flag, chapter-complete screen). Logs the F_N_N alignment and the bridge walk.
        /// </summary>
        [UnityTest, Timeout(1200000)]
        [Exhaustive] // 38 s (2026-12-03)
        public IEnumerator NightN_FiveStars_MoonStripCenotaphBridge_StarDisc_NightEnding()
        {
            Assert.IsFalse(GameProgress.Current.C5NightEnding);
            try
            {
                yield return RunNight("N", 600f, r =>
                {
                    LightStars(LevelC5NightAutoplay.NightStarIds);
                    r.StopAfter = "NEnd";
                });
            }
            finally
            {
                foreach (string line in m_Runner.NightNReport) Debug.Log("[C5NightRobot] " + line);
                foreach (string line in m_Runner.RampReport) Debug.Log("[C5NightRobot] " + line);
            }
            Assert.IsTrue(Puzzle.NightEnding, "the night goal ends the level the night way");
            Assert.IsTrue(GameProgress.Current.C5NightEnding, "save flag c5NightEnding");
            Assert.AreEqual("Room_N5", RoomName);
        }

        /// <summary>Wrong route: four stars only. Everything else as the main line; at F_N_N's eye spot the bridge never
        /// appears, walking its line stays on the cenotaph top, no ending.</summary>
        [UnityTest, Timeout(1200000)]
        [Exhaustive] // 36 s (2026-12-03)
        public IEnumerator NightN_FourStars_NoBridge_DiscOutOfReach()
        {
            try
            {
                yield return RunNight("N", 600f, r =>
                {
                    LightStars(LevelC5NightAutoplay.NightStarIds.Where(id => id != "Star_D"));
                    r.WrongMissingStar = true;
                });
            }
            finally { foreach (string line in m_Runner.NightNReport) Debug.Log("[C5NightRobot] " + line); }
            Assert.IsFalse(Figures.Figure("F_N_N").IsSolid);
            Assert.IsFalse(Puzzle.NightEnding);
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State);
            Assert.IsFalse(GameProgress.Current.C5NightEnding);
        }

        /// <summary>
        /// The whole night line from the spawn (what the build's <c>-autoplay -night</c> runs): the day line through D
        /// (the three locks latched by play), night by the crypt door, D / H / W / E / S night stars, the route north,
        /// zone N to the star disc and the night ending. Logs each segment's end time.
        /// </summary>
        [UnityTest, Timeout(5400000)]
        [Exhaustive] // 177 s (2026-12-03)
        public IEnumerator NightLine_SpawnToNightEnding()
        {
            yield return LoadAndSettle();
            bool? verdict = null;
            string reason = "no verdict before 3600 game seconds";
            void OnFinished(AutoplayRunner r) { if (r == m_Runner) { verdict = r.Passed; reason = r.FailReason; } }
            AutoplayRunner.Finished += OnFinished;
            var go = new GameObject("C5_NightRobot");
            m_Runner = go.AddComponent<LevelC5NightAutoplay>();
            try
            {
                yield return WaitUntil(() => verdict.HasValue, 3600f);
                foreach ((string segment, float seconds) in m_Runner.SegmentTimes)
                    Debug.Log($"[C5NightRobot] chain: segment {segment} done at {seconds:F1} s");
                foreach (string line in m_Runner.NightNReport) Debug.Log("[C5NightRobot] " + line);
                foreach (string line in m_Runner.RampReport) Debug.Log("[C5NightRobot] " + line);
                Debug.Log($"[C5NightRobot] chain: moves {Puzzle.Moves} (rotations {Puzzle.Rotations}, connects {Puzzle.Connects}, " +
                          $"scales {Puzzle.Scales}, mirror turns {Puzzle.MirrorTurns}), falls {Mirrors.FallCount}, " +
                          $"completion {Puzzle.CompletionSeconds:F1} s, stars {string.Join(",", Night.Stars.Sorted())}");
                Assert.AreEqual(true, verdict, "night line: " + reason);
            }
            finally
            {
                AutoplayRunner.Finished -= OnFinished;
                if (go != null) Object.Destroy(go);
            }
            CollectionAssert.AreEquivalent(LevelC5NightAutoplay.NightStarIds, Night.Stars.Sorted());
            Assert.IsTrue(Puzzle.NightEnding);
            Assert.IsTrue(GameProgress.Current.C5NightEnding);
            Assert.AreEqual(0, Mirrors.FallCount, "no fall on the night main line");
        }

        /// <summary>W: over F_HW_N from the island, zone reset, one X− (the day's answer) leaves Moon_W3 dark; the second X− (W3 upside down) lights it = Star_W;
        /// home by the hatch and W1 (= day), night again by the crypt door.</summary>
        [UnityTest, Timeout(900000)]
        [Exhaustive] // 36 s (2026-12-03)
        public IEnumerator NightW_XMinusAloneNoStar_UpsideDownLightsMoonW3()
        {
            yield return RunNight("NW", 400f, r => r.WrongXMinusOnlyInW3 = true);
            CollectionAssert.AreEqual(new[] { "Star_W" }, Night.Stars.Sorted());
            Assert.AreEqual(TimeOfDay.Night, Now);
            Assert.AreEqual("Room_H1", RoomName);
            StringAssert.Contains("night_star level=Level_C5_Monument id=Star_W count=1", LogTail());
        }

        /// <summary>
        /// W from the real post-day state (the lead's solver route, 2026-11-26): the day's W segment by play first (W3 left
        /// south-wall-down, W3_S open, Sensor_W4 latched by play; the other two locks restored), night by the crypt door,
        /// over F_HW_N, then W1_S → W4, W4_N → up out of W3's floor hatch, one X− (pose 11 alone gives no star) = Star_W.
        /// No zone reset.
        /// </summary>
        [UnityTest, Timeout(1200000)]
        [Exhaustive] // 45 s (2026-12-03)
        public IEnumerator NightW_AfterTheDayLine_UpThroughW4_NoZoneReset()
        {
            yield return RunNight("NW", 700f, r => { r.PlayDayWFirst = true; r.WrongXMinusOnlyInW3 = true; },
                new[] { "Plate_E5", "D3_Sensor" });
            CollectionAssert.AreEqual(new[] { "Star_W" }, Night.Stars.Sorted());
            Assert.AreEqual(0, Puzzle.ZoneResetCount, "no zone reset");
            Assert.AreEqual(TimeOfDay.Night, Now);
            Assert.AreEqual("Room_H1", RoomName);
        }

        /// <summary>E: over F_HE_N from the island; E4 ×1 and ×½ leave the moon disc lit (no star); ×2 eclipses Moon_E1 = Star_E; back to ×1, home.
        /// T3: the ray from Moon_E1's centre toward the moon against E4's real colliders, at each scale.</summary>
        [UnityTest, Timeout(900000)]
        [Exhaustive] // 36 s (2026-12-03)
        public IEnumerator NightE_HalfAndOneNoStar_DoubleEclipses_T3Margins()
        {
            var probes = new Dictionary<ScaleLevel, (bool blocked, float margin, float modelMargin, string first)>();
            yield return RunNight("NE", 400f, r =>
            {
                r.WrongScalesInE4 = true;
                r.OnE4Scale = (_, level) => probes[level] = Eclipse();
            });
            CollectionAssert.AreEqual(new[] { "Star_E" }, Night.Stars.Sorted());
            Assert.AreEqual(1, Object.FindAnyObjectByType<EclipseGlyphs>().FlashCount, "E4's crescent flashed for ×2 only, scaled by real input");
            Assert.AreEqual(TimeOfDay.Night, Now);
            foreach (var p in probes)
                Debug.Log($"[C5NightRobot] T3 E4 x{p.Key}: real collider box {(p.Value.blocked ? "BLOCKS" : "misses")} the Moon_E1 ray, " +
                          $"margin {p.Value.margin:0.000} m (model box {p.Value.modelMargin:+0.000;-0.000} m), first hit beyond E1: {p.Value.first}");
            Assert.IsTrue(probes.ContainsKey(ScaleLevel.One) && probes.ContainsKey(ScaleLevel.Half) && probes.ContainsKey(ScaleLevel.Double));
            Assert.IsFalse(probes[ScaleLevel.One].blocked, "×1 does not block the moon");
            Assert.IsFalse(probes[ScaleLevel.Half].blocked, "×½ does not block the moon");
            Assert.IsTrue(probes[ScaleLevel.Double].blocked, "×2 blocks the moon");
            Assert.GreaterOrEqual(probes[ScaleLevel.One].margin, 1f, "T3: ×1 misses by ≥ 1 m");
            Assert.GreaterOrEqual(probes[ScaleLevel.Double].margin, 1f, "T3: ×2 blocks with ≥ 1 m to spare");
        }

        /// <summary>
        /// D "moon in the mirror" (Zone_D_Night_MoonRelay_v0.1.md §3.4): first down the crypt with the well dark — M_D has
        /// no light at either hour, S_D stays fog, the no-moon hint after the second release, a step into the chasm is a
        /// fall (night kept); back in the hall M_H at 50 (north bridge, obelisk shadow on the grate) leaves the well dark;
        /// −114 lights it; down again, M_D at 213.75 lays the strip, over it to Star_D, back into the hall (still night).
        /// </summary>
        [UnityTest, Timeout(900000)]
        [Exhaustive] // new 2026-12-07 (the old F_D_N version was 48 s; this one climbs the crypt twice)
        public IEnumerator NightD_MoonWell_DarkMirrorFirst_ShadowedGrate_ThenStripToStarD()
        {
            yield return RunNight("ND", 600f, r => { r.WrongCryptBeforeWell = true; r.WrongShadowOnGrate = true; });
            CollectionAssert.AreEqual(new[] { "Star_D" }, Night.Stars.Sorted());
            Assert.AreEqual(TimeOfDay.Night, Now);
            Assert.AreEqual("Room_H1", RoomName);
            Assert.AreEqual(1, Mirrors.FallCount, "the one fall of the wrong route");
            Assert.IsTrue(Mirrors.NoMoonHintShown, "the no-moon hint showed once");
            Assert.IsTrue(Mirrors.WellLit(LevelC5NightAutoplay.WellId), "the well stays lit (nobody turned M_H back)");
        }

        /// <summary>The ND route alone: M_H −114, M_D 213.75, Star_D, no wrong turn.</summary>
        [UnityTest, Timeout(900000)]
        [Exhaustive] // new 2026-12-07 (night line, like every other night segment)
        public IEnumerator NightD_MoonWell_MainRoute()
        {
            yield return RunNight("ND", 400f, null);
            CollectionAssert.AreEqual(new[] { "Star_D" }, Night.Stars.Sorted());
            Assert.AreEqual(0, Mirrors.FallCount);
            Assert.IsFalse(Mirrors.NoMoonHintShown, "the hint never shows when the well was lit first");
        }

        /// <summary>
        /// T1: the moon strip off-centre both ways (±0.2 m) with a 0.1 s sideways pulse outwards on the open stretch: no fall,
        /// the piers keep the body in the slit. Logs the lateral extremes against the pier faces (x −5.0 / −4.2).
        /// </summary>
        [UnityTest, Timeout(900000)]
        [Exhaustive] // 43 s (2026-12-03)
        public IEnumerator T1_SlitPlank_OffCentreWithNudge_NoFall()
        {
            yield return RunNight("ND", 400f, r =>
            {
                r.SlitOffsets = new[] { -0.2f, 0.2f };
                r.SlitNudges = new[] { -0.1f, 0.1f };
            });
            Assert.AreEqual(0, Mirrors.FallCount, "nobody fell off the slit's moon strip");
            Assert.AreEqual(2, m_Runner.SlitReport.Count);
            float r0 = m_Runner.CapsuleRadius;
            Debug.Log($"[C5NightRobot] T1 capsule r {r0:0.000}; open plank x {m_Runner.OpenMinX:0.000}..{m_Runner.OpenMaxX:0.000}; " +
                      $"between piers x {m_Runner.PierMinX:0.000}..{m_Runner.PierMaxX:0.000}");
            Assert.GreaterOrEqual(m_Runner.PierMinX - r0, -5.0f - 0.03f, "the body stays out of the west pier");
            Assert.LessOrEqual(m_Runner.PierMaxX + r0, -4.2f + 0.03f, "the body stays out of the east pier");
        }

        // ---------------------------------------------------------------------------------------------- T3

        /// <summary>
        /// The line from Moon_E1's centre toward the moon against E4's real shell: the union of its Collision colliders'
        /// world bounds. Margin = how far that box can shrink (blocked) or grow (missing) on every side before the answer
        /// flips. Also the model's margin (LevelLayout.OuterBounds × the scale factor about the room position, what
        /// SunOcclusion uses) and the first collider beyond E1 the physics ray hits.
        /// </summary>
        static (bool blocked, float margin, float modelMargin, string first) Eclipse()
        {
            RoomShell e1 = Shell("Room_E1"), e4 = Shell("Room_E4");
            RoomAperture aperture = e1.Apertures.First(a => a.Id == "Moon_E1");
            Vector3 origin = e1.transform.TransformPoint(aperture.LocalCenter);
            Vector3 toward = -Graph.Layout.LightDirection(TimeOfDay.Night).normalized;
            Physics.SyncTransforms();
            Collider[] colliders = e4.CollisionRoot.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger).ToArray();
            Bounds real = colliders[0].bounds;
            foreach (Collider c in colliders) real.Encapsulate(c.bounds);
            bool blocked = Hits(real, origin, toward, 0f);
            float margin = Margin(real, origin, toward, blocked);

            RoomLayout layout = Graph.Layout.Room("Room_E4");
            Bounds outer = LevelLayout.OuterBounds(layout);
            float f = e4.ScaleFactor;
            var model = new Bounds(layout.position + (outer.center - layout.position) * f, outer.size * f);
            bool modelBlocked = Hits(model, origin, toward, 0f);
            float modelMargin = Margin(model, origin, toward, modelBlocked) * (modelBlocked == blocked ? 1f : -1f);

            string first = "nothing";
            foreach (RaycastHit hit in Physics.RaycastAll(origin, toward, 200f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
            {
                RoomShell owner = hit.collider.GetComponentInParent<RoomShell>();
                if (owner == e1 || hit.collider.GetComponentInParent<PlayerMotor>() != null) continue;
                first = $"{hit.collider.name} ({owner?.RoomId ?? "-"}) at {hit.distance:0.00} m";
                break;
            }
            return (blocked, margin, modelMargin, first);
        }

        /// <summary>The ray (t ≥ 0) meets the box grown by <paramref name="grow"/> (negative = shrunk) on every side.</summary>
        static bool Hits(Bounds box, Vector3 origin, Vector3 dir, float grow)
        {
            var b = new Bounds(box.center, box.size + Vector3.one * (2f * grow));
            if (b.size.x <= 0f || b.size.y <= 0f || b.size.z <= 0f) return false;
            return SunOcclusion.Clip(b, origin, dir, out float t0, out float t1) && t1 > Mathf.Max(t0, 0f);
        }

        static float Margin(Bounds box, Vector3 origin, Vector3 dir, bool blocked)
        {
            float lo = 0f, hi = 20f;
            for (int i = 0; i < 40; i++)
            {
                float mid = (lo + hi) * 0.5f;
                bool stillSame = blocked ? Hits(box, origin, dir, -mid) : !Hits(box, origin, dir, mid);
                if (stillSame) lo = mid; else hi = mid;
            }
            return lo;
        }
    }
}
