using System.Collections;
using System.Linq;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Chapter 5 "To Newton" robots (Level_C5_Monument_v0.2_Master.md §6.4): the main solution segment by segment,
    /// driven through the player's own components by <see cref="LevelC5MonumentAutoplay"/> (also what -autoplay runs in
    /// a build). The wings start on their checkpoint (the hub mirror set to the hour their return needs); the finale
    /// needs all three locks, so its tests play the wings first.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC5MonumentPlayTests : LevelRobotFixture
    {
        protected override string SceneName => LevelC5MonumentAutoplay.Id;

        LevelC5MonumentAutoplay m_Runner;

        IEnumerator Run(string startAt, string stopAfter, float gameSeconds, System.Action<LevelC5MonumentAutoplay> configure = null,
            bool load = true)
        {
            if (load) yield return LoadAndSettle();
            bool? verdict = null;
            string reason = $"no verdict before {gameSeconds} game seconds";
            void OnFinished(AutoplayRunner r) { if (r == m_Runner) { verdict = r.Passed; reason = r.FailReason; } }
            AutoplayRunner.Finished += OnFinished;
            var go = new GameObject("C5_Robot");
            m_Runner = go.AddComponent<LevelC5MonumentAutoplay>();
            m_Runner.StartAt = startAt;
            m_Runner.StopAfter = stopAfter;
            configure?.Invoke(m_Runner);
            try
            {
                yield return WaitUntil(() => verdict.HasValue, gameSeconds);
                foreach ((string segment, float seconds) in m_Runner.SegmentTimes)
                    Debug.Log($"[C5Robot] segment {segment} finished at {seconds:F1} s");
                Assert.AreEqual(true, verdict, $"{startAt ?? "spawn"} -> {stopAfter ?? "the exit"}: {reason}");
            }
            finally
            {
                AutoplayRunner.Finished -= OnFinished;
                if (go != null) Object.Destroy(go);
            }
        }

        [UnityTest, Timeout(600000), AllowStuck("repeated same doorway on purpose")]
        public IEnumerator WellLanding_ThirtySixtyAndOneTwenty_StraightOffsetAndStop()
        {
            yield return LoadAndSettle();
            var go = new GameObject("Well entrance regression");
            try
            {
                var robot = go.AddComponent<WellEntranceRobot>();
                yield return WaitUntil(() => robot.Passed.HasValue, 460f);
                Assert.AreEqual(true, robot.Passed, robot.FailReason);
                Assert.AreEqual(90, robot.Successes);
            }
            finally
            {
                TestRunClock.Restore();
                Object.Destroy(go);
            }
        }

        static MirrorSystem Mirrors => MirrorSystem.Find();
        static AnamorphSystem Figures => AnamorphSystem.Find();
        static RoomShell Shell(string id) => Graph.Rooms.First(r => r.RoomId == id);

        /// <summary>Zone S + the hub's first hour: both alignments (and the wrong stand on the stair landing, Zone_S §4),
        /// one mirror turn, the west shadow bridge, into the west gallery.</summary>
        [UnityTest, Timeout(600000)]
        [Exhaustive] // 31 s (2026-12-03)
        public IEnumerator ZoneS_TwoAlignments_WrongStandFirst_HubWestBridge()
        {
            yield return Run(null, "HW", 120f, r => r.WrongStandInS3 = true);
            Assert.AreEqual("Room_W1", RoomName);
            Assert.AreEqual(LevelC5MonumentAutoplay.HubWest, Mirrors.Mirror("M_H").CommittedYaw, 0.01f, "the hub mirror in the west window");
            Assert.AreEqual(1, Puzzle.MirrorTurns, "one mirror turn so far");
            Assert.AreEqual(0, Mirrors.FallCount);
        }

        /// <summary>Zone W: three permanent bridges up the terraces, the timed one over the well, X− in the reading cube,
        /// the pose figure, down the hatch with the light, home by the shortcut and over the west bridge.</summary>
        [UnityTest, Timeout(600000)]
        [Exhaustive] // 31 s (2026-12-03)
        public IEnumerator ZoneW_Bridges_TimedBridge_PoseFigure_DownWithTheLight()
        {
            yield return Run("W", "W", 200f);
            Assert.AreEqual("Room_H1", RoomName);
            Assert.IsTrue(G.IsPowered("Socket_N1_N"), "the first lock is open");
            Assert.AreEqual(11, Shell("Room_W3").Pose.Index, "the cube stays south-wall-down");
            Assert.AreEqual(1, Puzzle.Rotations);
        }

        /// <summary>Zone E: ride up in pavilion 1 (scaling straight in front of the small door: refused inside the opening,
        /// accepted 1 m in front of it, the doorway zone scales with the room), enlarge pavilion 2, CONNECT the small red
        /// door, the box through it, the player too big for the 1.1 m door, the box onto the chamber's plate.</summary>
        [UnityTest, Timeout(600000)]
        [Exhaustive] // 32 s (2026-12-03)
        public IEnumerator ZoneE_RideUp_Enlarge_Connect_BoxThroughTheSmallDoors()
        {
            yield return Run("E", "E", 200f, r => { r.TrySmallDoorInE4 = true; r.NaturalStance = true; });
            Assert.AreEqual("Room_H1", RoomName);
            Assert.IsTrue(G.IsPowered("Socket_N2_N"), "the second lock is open");
            Assert.AreEqual(5, Puzzle.Scales, "five SCALEs");
            Assert.AreEqual(1, Puzzle.Connects);
        }

        /// <summary>Playtest 2026-12-07 (east wing: "the door is as wide, the box still catches on the frame"): the box
        /// lined up 0.7 m (×1; 0.35 m at ×½) off the 1.1 m door's line overlaps its post by 0.1 m; pushed straight east,
        /// the door funnel steers it through onto the chamber's plate.</summary>
        [UnityTest, Timeout(600000)]
        [Exhaustive] // ~35 s (2026-12-08), like the main zone E run
        public IEnumerator ZoneE_BoxOffLine_FunnelsThroughTheSmallDoor()
        {
            yield return Run("E", "E", 200f, r => { r.E4BoxOffLine = 0.7f; r.NaturalStance = true; });
            Assert.AreEqual("Room_H1", RoomName);
            Assert.IsTrue(G.IsPowered("Socket_N2_N"), "the box reached the chamber's plate");
        }

        /// <summary>Zone D: the slit hour lays the light strip, the stone down the object chute cuts it with its shadow,
        /// pushed aside behind the piers the strip comes back; out by climbing the 20 slabs of the well.</summary>
        [UnityTest, Timeout(600000)]
        [Exhaustive] // 40 s (2026-12-03)
        public IEnumerator ZoneD_LightStrip_StoneDownTheChute_PushedAside_ClimbTheWell()
        {
            yield return Run("D", "D", 220f);
            Assert.AreEqual("Room_H1", RoomName);
            Assert.IsTrue(G.IsPowered("Socket_N3_N"), "the third lock is open");
            MovableBody stone = MovableBody.All.Single(b => b.Id == "Box_D");
            Assert.AreEqual(-15.3f, stone.transform.position.y, 0.03f, "the stone stands on the bank, not on the kerb");
            Assert.AreEqual(1, Puzzle.MirrorTurns, "one grab straight into the slit window");
        }

        /// <summary>
        /// 2026-11-24 (user decision): F_N's paint is spread in depth on the lintel (z 9.5) and the cornice (z 8) over the
        /// north moat, nothing on the north wall's plane, so the star-hole door only assembles near the eye.
        /// </summary>
        [UnityTest]
        [Exhaustive] // 22 s under load (2026-12-03)
        public IEnumerator FN_PaintSitsOnTheLintelAndCornice_NotOnTheNorthWall()
        {
            yield return LoadAndSettle();
            AnamorphFigure fn = Figures.Figure("F_N");
            Assert.IsNotNull(fn);
            var names = fn.GetComponentsInChildren<Renderer>(true).Select(r => r.name)
                .Concat(Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Where(r => r.name.StartsWith("AnamorphPaint_F_N_")).Select(r => r.name)).Distinct().ToList();
            CollectionAssert.IsSupersetOf(names, new[] { "AnamorphPaint_F_N_Fixture_N5_Lintel", "AnamorphPaint_F_N_Fixture_N5_Cornice" });
            Assert.IsFalse(names.Any(n => n.StartsWith("AnamorphPaint_F_N_Wall") || n.Contains("ConcealPanel")),
                "no paint left on the north wall: " + string.Join(", ", names));
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                         .Where(r => r.name.StartsWith("AnamorphPaint_F_N_")))
                Assert.Less(r.bounds.max.z, 112f, $"{r.name} is within 6 m of the eye (z 106), not on the wall at z 120");
        }

        /// <summary>The whole level from the spawn to the exit (what the build's -autoplay runs): 14 counted moves
        /// (mirrors turn continuously since 2026-11-24: one grab per hour change instead of one per step).</summary>
        [UnityTest, Timeout(2400000)]
        public IEnumerator MainSolution_SpawnToExit_14Moves()
        {
            yield return Run(null, null, 1500f);
            Assert.IsTrue(Puzzle.State == PuzzleState.Completing || Puzzle.IsComplete, "level complete");
            Assert.AreEqual(14, Puzzle.Moves);
            Assert.AreEqual(1, Puzzle.Rotations);
            Assert.AreEqual(1, Puzzle.Connects);
            Assert.AreEqual(7, Puzzle.Scales);
            Assert.AreEqual(5, Puzzle.MirrorTurns);
        }

        /// <summary>
        /// Zone N (Zone_N §4): the wings (from W's checkpoint) open the three locks; in the sphere the teaching line (one
        /// turn, the straight strip, waiting on the cenotaph at the first hour is not reported stuck), back, second turn,
        /// the slanted strip, the star-hole door (N4 ×½ → ×2 straight in front of the small door, as in zone E). Then the reset key resets zone N only: back on cp_n1 in N1, N4 ×1, the
        /// mirror on its first hour, the door a wall again, the wings kept; and from there zone N plays out to the exit.
        /// </summary>
        [UnityTest, Timeout(2400000)]
        [Exhaustive] // 109 s (2026-12-03)
        public IEnumerator ZoneN_TeachingLine_ZoneResetToN1_ThenToTheExit()
        {
            yield return Run("W", "N5", 1200f, r => { r.TeachingLineInN = true; r.NaturalStance = true; });
            Assert.AreEqual("Room_N5", RoomName);
            Assert.AreEqual(ScaleLevel.Double, Shell("Room_N4").CurrentScale);
            Assert.AreEqual(LevelC5MonumentAutoplay.SphereNorthEast, Mirrors.Mirror("M_N").CommittedYaw, 0.01f);
            Assert.IsFalse(G.IsConcealed("Socket_N5_N"));
            float hub = Mirrors.Mirror("M_H").CommittedYaw, crypt = Mirrors.Mirror("M_D").CommittedYaw;

            Puzzle.RequestZoneReset();
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Resetting, 2f);
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Playing, 6f);
            yield return WaitUntil(() => Motor.IsGrounded, 3f);
            Assert.AreEqual("Room_N1", RoomName, "zone N's first checkpoint is in N1");
            Assert.Less(Vector3.Distance(Motor.FeetPosition, new Vector3(0f, 0f, 22f)), 0.5f, $"on cp_n1 (feet {Motor.FeetPosition})");
            Assert.AreEqual(ScaleLevel.One, Shell("Room_N4").CurrentScale, "N4 back to ×1");
            Assert.AreEqual(Mirrors.Mirror("M_N").InitialYaw, Mirrors.Mirror("M_N").CommittedYaw, 1e-4f, "the sphere's mirror back on its initial yaw");
            Assert.IsTrue(G.IsConcealed("Socket_N5_N"), "the star-hole door is a wall again");
            Assert.IsFalse(Figures.Figure("F_N").IsReal);
            Assert.AreEqual(hub, Mirrors.Mirror("M_H").CommittedYaw, 1e-4f, "the hub (zone H) is not reset");
            Assert.AreEqual(crypt, Mirrors.Mirror("M_D").CommittedYaw, 1e-4f, "the crypt (zone D) is not reset");
            foreach (string lockDoor in new[] { "Socket_N1_N", "Socket_N2_N", "Socket_N3_N" })
                Assert.IsTrue(G.IsPowered(lockDoor), lockDoor + " stays open: the wings are kept");

            yield return Run("N", null, 400f, load: false);
            Assert.IsTrue(Puzzle.State == PuzzleState.Completing || Puzzle.IsComplete, "level complete after the zone reset");
        }

        // ------------------------------------------------------------------ §10 rule C: the three locks and the crypt door

        static readonly string[] Locks = { "Sensor_W4", "Plate_E5", "D3_Sensor" };
        /// <summary>Top of D1's 20th slab, in front of the crypt door Socket_D1_N (LevelC5MonumentAutoplay.Slab(20)).</summary>
        static readonly Vector3 CryptDoorSlab = new Vector3(10f, 0f, -21f);

        static PowerLatch Latch => Graph.Latch;
        static PressurePlate PlateE5 => Object.FindObjectsByType<PressurePlate>(FindObjectsSortMode.None).Single(p => p.Id == "Plate_E5");
        static LightSensor Sensor(string id) => Object.FindObjectsByType<LightSensor>(FindObjectsSortMode.None).Single(x => x.Id == id);

        /// <summary>Box_E on Plate_E5 (as zone E leaves it), held until the plate's debounce latches it.</summary>
        IEnumerator BoxOnPlateE5()
        {
            MovableBody box = MovableBody.All.Single(b => b.Id == "Box_E");
            float lift = box.InitialPosition.y - Shell("Room_E3").transform.position.y;
            box.PlaceSaved(PlateE5.transform.position + Vector3.up * lift, box.InitialRotation, Shell("Room_E5"));
            yield return WaitUntil(() => Latch.IsLatched("Plate_E5"), 2f);
            Assert.IsTrue(PlateE5.IsPressed, "the box presses the plate");
            Assert.IsTrue(Latch.IsLatched("Plate_E5"), "Plate_E5 latched");
        }

        /// <summary>From the top slab of D1 through the crypt door into the hall.</summary>
        IEnumerator ThroughTheCryptDoor()
        {
            Motor.Teleport(CryptDoorSlab, Quaternion.identity);
            yield return WaitSeconds(0.5f);
            Assert.IsTrue(Motor.IsGrounded, $"standing on the top slab ({Motor.FeetPosition}, room {RoomName})");
            Assert.AreEqual("Room_D1", RoomName);
            DoorFrame frame = Graph.FrameOf("Socket_D1_N");
            yield return WalkThrough(frame.Center + frame.Normal * 3f, Traversal.TraversalCount + 1);
            Assert.AreEqual("Room_H1", RoomName, "through the crypt door into the hall");
        }

        /// <summary>
        /// Rule C review §3: through the crypt door with only two of the three locks latched — the hall stays day, no
        /// switch, no night hint (the wings are not skipped by walking up the crypt early).
        /// </summary>
        [UnityTest, Timeout(300000)]
        [Exhaustive] // 26 s under load (2026-12-03)
        public IEnumerator RuleC_CryptDoorWithTwoOfThreeLocks_StaysDay_NoNightHint()
        {
            yield return LoadAndSettle();
            Assert.AreEqual(0, Latch.LatchedCount, "a level starts with nothing latched");
            yield return BoxOnPlateE5();
            Sensor("D3_Sensor").Sample(true, 0f, immediate: true); // as if the crypt's light strip had reached it
            Assert.IsTrue(Latch.IsLatched("D3_Sensor"));
            Assert.IsFalse(Latch.IsLatched("Sensor_W4"));
            yield return ThroughTheCryptDoor();
            Assert.AreEqual(TimeOfDay.Day, LevelTime.LevelCurrent, "2 of 3 locks: the crypt door gives day");
            Assert.AreEqual(0, NightDirector.Active.SwitchCount, "no time switch");
            Assert.AreEqual(0, Hud.HintShowCount("hint.night"), "no night hint");
        }

        /// <summary>
        /// Rule C review §4.1: Restart Level with every lock source still active (box on Plate_E5, both sensors lit)
        /// releases all three latches and they stay released in the reset world, so the crypt door gives day again.
        /// </summary>
        [UnityTest, Timeout(300000)]
        [Exhaustive] // 21 s (2026-12-03)
        public IEnumerator RuleC_RestartLevel_ReleasesEveryLatch_CryptDoorIsDayAgain()
        {
            yield return LoadAndSettle();
            yield return BoxOnPlateE5();
            var go = new GameObject("KeepSensorsLit");
            var keep = go.AddComponent<KeepSensorsLit>();
            keep.Sensors = new[] { Sensor("D3_Sensor"), Sensor("Sensor_W4") };
            try
            {
                yield return WaitSeconds(0.2f);
                foreach (string id in Locks) Assert.IsTrue(Latch.IsLatched(id), id + " latched before the restart");
                Assert.IsTrue(Sensor("D3_Sensor").IsActive && Sensor("Sensor_W4").IsActive && PlateE5.IsPressed,
                    "every lock source still active when the restart is applied");
                int resets = Puzzle.ResetCount;
                Puzzle.PuzzleReset += keep.Stop; // the world is back at its start: the forced light goes with it
                Puzzle.RequestRestart();
                yield return WaitUntil(() => Puzzle.ResetCount > resets && Puzzle.State == PuzzleState.Playing, 6f);
                Assert.Greater(Puzzle.ResetCount, resets, "restart applied");
                Assert.IsFalse(keep.enabled, "the forcing stopped on the reset");
            }
            finally
            {
                Puzzle.PuzzleReset -= keep.Stop;
                Object.Destroy(go);
            }
            Assert.AreEqual(0, Latch.LatchedCount, "nothing latched right after the restart: " + string.Join(", ", Latch.Sorted()));
            Assert.IsFalse(PlateE5.IsPressed, "the plate is up at once (the box went home)");
            yield return WaitSeconds(0.5f); // past every debounce
            Assert.AreEqual(0, Latch.LatchedCount, "and it stays empty: " + string.Join(", ", Latch.Sorted()));
            foreach (string lockDoor in new[] { "Socket_N1_N", "Socket_N2_N", "Socket_N3_N" })
                Assert.IsFalse(G.IsPowered(lockDoor), lockDoor + " closed again");
            Assert.AreEqual(TimeOfDay.Day, LevelTime.LevelCurrent);

            yield return ThroughTheCryptDoor();
            Assert.AreEqual(TimeOfDay.Day, LevelTime.LevelCurrent, "0 of 3 locks after the restart: the crypt door gives day");
            Assert.AreEqual(0, NightDirector.Active.SwitchCount);
            Assert.AreEqual(0, Hud.HintShowCount("hint.night"));
        }

        /// <summary>Holds sensors lit after the beam system's own sampling until <see cref="Stop"/>.</summary>
        [DefaultExecutionOrder(1000)]
        sealed class KeepSensorsLit : MonoBehaviour
        {
            public LightSensor[] Sensors;
            public void Stop() => enabled = false;
            void Hold() { foreach (LightSensor s in Sensors) if (s != null) s.Sample(true, 0f, immediate: true); }
            void Start() => Hold();
            void FixedUpdate() => Hold();
            void Update() => Hold();
        }
    }

    // Start each approach in the hall. Never teleport through the threshold or onto either target slab.
    public sealed class WellEntranceRobot : LevelC5MonumentAutoplay
    {
        public int Successes { get; private set; }

        protected override IEnumerator Run()
        {
            foreach (int fps in new[] { 30, 60, 120 })
            {
                Time.captureFramerate = fps;
                for (int mode = 0; mode < 3; mode++)
                for (int attempt = 0; attempt < 10; attempt++)
                {
                    float side = mode == 1 ? (attempt % 2 == 0 ? 0.37f : -0.37f) : 0f;
                    m_Motor.Teleport(new Vector3(11f + side, 0f, -13.5f - 0.023f * attempt), Quaternion.Euler(0, 180, 0));
                    yield return Wait(0.3f);
                    if (!Check(m_Motor.IsGrounded && InRoom("Room_H1"), $"approach {fps}/{mode}/{attempt}")) yield break;
                    if (mode == 2)
                    {
                        int before = m_Traversal.TraversalCount;
                        m_Motor.MoveInput = Vector2.up;
                        yield return Until(() => m_Traversal.TraversalCount > before, 2f);
                        m_Motor.MoveInput = Vector2.zero;
                        yield return Wait(.4f);
                        if (!Check(InRoom("Room_D1") && m_Motor.IsGrounded && Mathf.Abs(m_Motor.FeetPosition.y) < .1f,
                            $"stopped on landing at {m_Motor.FeetPosition}")) yield break;
                        yield return WalkTo(Slab(20), .14f, 3f);
                    }
                    else yield return Through("Socket_H1_D", "Room_D1");
                    if (Passed == false) yield break;
                    yield return DropTo(Slab(19));
                    if (Passed == false) yield break;
                    Successes++;
                }
                Debug.Log($"[Well] step=1/{fps} cumulative={Successes}");
            }
            Pass();
        }
    }
}
