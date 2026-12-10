using System.Collections;
using System.Linq;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Chapter 6 「雪宿」 robots (<c>Level_C6_SnowInn</c>, Documentation/GDD/c6/zones/Act{1,2,3}_*.md): the main line through
    /// the three acts, driven through the player's own components by <see cref="LevelC6SnowInnAutoplay"/> (also what
    /// -autoplay runs in a build). The act tests start on their act's start checkpoint through the act switch.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC6SnowInnPlayTests : LevelRobotFixture
    {
        protected override string SceneName => LevelC6SnowInnAutoplay.Id;

        LevelC6SnowInnAutoplay m_Runner;

        IEnumerator Run(string startAt, string stopAfter, float gameSeconds)
        {
            yield return LoadAndSettle();
            bool? verdict = null;
            string reason = $"no verdict before {gameSeconds} game seconds";
            void OnFinished(AutoplayRunner r) { if (r == m_Runner) { verdict = r.Passed; reason = r.FailReason; } }
            AutoplayRunner.Finished += OnFinished;
            var go = new GameObject("C6_Robot");
            m_Runner = go.AddComponent<LevelC6SnowInnAutoplay>();
            m_Runner.StartAt = startAt;
            m_Runner.StopAfter = stopAfter;
            try
            {
                yield return WaitUntil(() => verdict.HasValue, gameSeconds);
                foreach ((string segment, float seconds) in m_Runner.SegmentTimes)
                    Debug.Log($"[C6Robot] segment {segment} finished at {seconds:F1} s");
                Assert.AreEqual(true, verdict, $"{startAt ?? "spawn"} -> {stopAfter ?? "the goal"}: {reason}");
            }
            finally
            {
                AutoplayRunner.Finished -= OnFinished;
                if (go != null) Object.Destroy(go);
            }
        }

        [UnityTest]
        public IEnumerator YardFreight_SmallNorthOffset_ReachesLanePlate() => YardFreight(.22f, false);

        [UnityTest]
        public IEnumerator YardFreight_SmallSouthOffset_ReachesLanePlate() => YardFreight(-.22f, false);

        [UnityTest]
        public IEnumerator YardFreight_LargeNorthOffset_CorrectsWithoutUndo() => YardFreight(.40f, true);

        [UnityTest]
        public IEnumerator YardFreight_LargeSouthOffset_CorrectsWithoutUndo() => YardFreight(-.40f, true);

        IEnumerator YardFreight(float offset, bool realign)
        {
            yield return LoadAndSettle();
            const string source = "Socket_HALL_02", target = "Socket_YARD_W";
            Graph.DiscoverFrom(source, DiscoverySource.Visit);
            Graph.DiscoverFrom(target, DiscoverySource.Visit);
            Assert.IsTrue(Graph.TryConnect(source, target).Succeeded, "lobby to yard west");
            MovableBody box = MovableBody.All.Single(b => b.Id == LevelC6SnowInnAutoplay.Box);
            RoomShell hall = Graph.RoomOf(source);
            box.PlaceSaved(new Vector3(43.4f, .5f, -2f + offset), Quaternion.identity, hall);
            yield return WaitUntil(() => box.IsGrounded, 2f);

            float until = Time.time + 4f;
            if (realign)
            {
                while (box.Room == hall && box.Traversal.LastRejection == ObjectTraversalRejection.None && Time.time < until)
                {
                    box.TryPush(Vector3.right, Time.deltaTime);
                    yield return null;
                }
                Assert.AreEqual(hall, box.Room, "off-track crate stays on the recoverable side");
                Assert.AreEqual(ObjectTraversalRejection.Misaligned, box.Traversal.LastRejection);
                // Push from the side, with normal physics, not a teleport or a puzzle Undo.
                until = Time.time + 3f;
                while (Mathf.Abs(box.transform.position.z + 2f) > .035f && Time.time < until)
                {
                    box.TryPush(offset > 0f ? Vector3.back : Vector3.forward, Time.deltaTime);
                    yield return null;
                }
                Assert.Less(Mathf.Abs(box.transform.position.z + 2f), .035f, "side push realigns the crate");
            }

            until = Time.time + 4f;
            while (box.Room == hall && Time.time < until)
            {
                box.TryPush(Vector3.right, Time.deltaTime);
                yield return null;
            }
            Assert.AreNotEqual(hall, box.Room, "box crosses HALL-2");
            var glimpse = Object.FindAnyObjectByType<RemoteGlimpse>();
            Assert.IsNotNull(glimpse);
            yield return WaitUntil(() => RemoteGlimpse.History.Any(g => g.PlateId == "Plate_LANE"), 9f);
            Assert.AreEqual("Room_LANE", box.Room.RoomId);
            Assert.IsTrue(RemoteGlimpse.History.Any(g => g.PlateId == "Plate_LANE"), "box presses the lane plate");
            Assert.IsNull(glimpse.BlockedEntrance);
            Assert.AreEqual(0, Puzzle.UndoCount);
            Assert.AreEqual(0, Puzzle.ResetCount);
        }

        [UnityTest]
        public IEnumerator NightStaffPassage_OpensOnlyWhenTheFreightIsDelivered()
        {
            yield return LoadAndSettle();
            const string court = "Socket_COURT_STAFF", bath = "Socket_BATHG_STAFF", exit = "Socket_BATHG_X";
            Assert.IsNull(G.PartnerOf(court), "no staff passage at dusk");
            Assert.IsTrue(Puzzle.RequestActSwitch(1, "Socket_UP_01"));
            yield return WaitUntil(() => ActDirector.Active.CurrentId == "night" && Puzzle.State == PuzzleState.Playing
                                         && Puzzle.FadeAlpha <= 0f, 8f);
            Assert.AreEqual("night", ActDirector.Active.CurrentId);
            Assert.AreEqual(bath, G.PartnerOf(court));
            Assert.AreEqual(DoorPasses.PlayerOnly, G.Socket(court).Passes);
            Assert.AreEqual(DoorPasses.PlayerOnly, G.Socket(bath).Passes);
            Assert.IsTrue(G.IsTraversable("Socket_BATHG_02"), "the original route is still available to discover the freight intake");
            Assert.IsFalse(G.IsTraversable(court));
            Assert.IsFalse(G.IsTraversable(bath));

            var plate = Object.FindObjectsByType<PressurePlate>(FindObjectsSortMode.None).Single(p => p.Id == "Plate_BATHG");
            Motor.Teleport(plate.transform.position + Vector3.up * .025f, Quaternion.identity);
            yield return WaitSeconds(.65f);
            Assert.IsTrue(plate.IsFeetAbove(Motor.FeetPosition), "player reaches the sensing area by the pre-delivery route");
            Assert.IsFalse(plate.IsPressed, "player alone cannot unlock the shortcut or exit");
            Assert.IsFalse(G.IsTraversable(court));
            Assert.IsFalse(G.IsTraversable(bath));
            Assert.IsFalse(G.IsTraversable(exit));

            RoomShell courtyard = Graph.RoomOf(court);
            Motor.Teleport(courtyard.transform.TransformPoint(new Vector3(8.3f, .05f, -7.5f)), Quaternion.identity);
            var body = MovableBody.All.Single(b => b.Id == LevelC6SnowInnAutoplay.Box);
            body.PlaceSaved(plate.transform.position + Vector3.up * (body.Size * .5f + .025f),
                Quaternion.identity, Graph.RoomOf(bath));
            yield return WaitUntil(() => plate.IsPressed && G.IsTraversable(court) && G.IsTraversable(exit), 3f);
            Assert.IsTrue(plate.IsPressed, "the delivered freight presses the tray");
            Assert.IsTrue(G.IsTraversable(court));
            Assert.IsTrue(G.IsTraversable(bath));
            Assert.IsTrue(G.IsTraversable(exit));

            var frame = Graph.FrameOf(court);
            yield return WalkThrough(frame.Center + frame.Normal * 3f, Traversal.TraversalCount + 1);
            Assert.AreEqual("Room_BATHG", RoomName, "the return uses the staff passage, not the pond loop");
        }

        /// <summary>The whole main line, dusk → night → dawn → the walk down the back-mountain stairs.</summary>
        [UnityTest, Timeout(1500000)]
        public IEnumerator MainSolution_DuskNightDawn_WalkDown()
        {
            yield return Run(null, null, 900f);
            Assert.IsTrue(Puzzle.State == PuzzleState.Completing || Puzzle.IsComplete, "level complete");
            Assert.IsTrue(Puzzle.WalkOutro, "the walk-down outro");
            Assert.AreEqual(2, Puzzle.ActSwitchCount, "two act switches");
            Assert.AreEqual(2, Puzzle.Rotations, "act 2: +90 and back");
            Assert.AreEqual(4, Puzzle.Connects, "HALL_02, COURT_N, BATHG_01, LEDGE_01");
            // Review v1 §2-2: both out-of-sight deliveries are shown in the remote glimpse, down to the plate.
            string glimpses = string.Join(", ", RemoteGlimpse.History.Select(g => $"{g.RoomId}/{g.PlateId ?? "-"}"));
            Assert.IsTrue(RemoteGlimpse.History.Any(g => g.RoomId == "Room_LANE" && g.PlateId == "Plate_LANE"),
                $"act 1: the box onto the lane plate is glimpsed ({glimpses})");
            Assert.IsTrue(RemoteGlimpse.History.Any(g => g.RoomId == "Room_BATHG" && g.PlateId == "Plate_BATHG"),
                $"act 2: the box into the bath gate's tray is glimpsed ({glimpses})");
        }

        /// <summary>
        /// The act switch puts the player on the act's start checkpoint without a door. The gate steps are an exterior
        /// cell whose safety net (ExteriorBounds) used to keep "the player is here" and snap them straight back to the
        /// spawn (found by the main-solution robot, 2026-12-04).
        /// </summary>
        [UnityTest]
        public IEnumerator ActSwitch_FromTheGateSteps_StaysOnTheActStartCheckpoint()
        {
            yield return LoadAndSettle();
            ExteriorBounds gate = Graph.Rooms.Single(r => r.RoomId == "Room_GATE").GetComponent<ExteriorBounds>();
            Assert.IsTrue(gate.PlayerInside, "the level starts on the gate steps");
            Assert.IsTrue(Puzzle.RequestActSwitch(1, "Socket_UP_01"));
            yield return WaitUntil(() => Puzzle.ActSwitchCount == 1 && Puzzle.State == PuzzleState.Playing
                                         && Puzzle.FadeAlpha <= 0f, 8f);
            Assert.AreEqual(1, Puzzle.ActSwitchCount);
            yield return new WaitForSeconds(1f);
            Assert.AreEqual("Room_UP", RoomName, "still on the night checkpoint");
            Assert.IsFalse(gate.PlayerInside);
            Assert.AreEqual(0, gate.RespawnCount, "no snap back to the gate steps");
        }

        /// <summary>
        /// Ch6 phase 2 §3.3 in the last act (Act3_Dawn §5.2): the last act has no exit door, so the level's goal takes
        /// its place. In dawn with a discovered, unfinished side quest (stood in Room_BFRONT, A3S6), standing in
        /// Room_DESCENT far from the goal gives nothing; within <see cref="ActDirector.ExitHintDistance"/> of the goal
        /// (outside its box) the hint fires once, and leaving and coming back does not repeat it.
        /// </summary>
        [UnityTest]
        public IEnumerator ExitHint_LastAct_FiresOnceNearTheGoal()
        {
            yield return LoadAndSettle();
            ActDirector acts = ActDirector.Active;
            Assert.IsNotNull(acts, "acts director");
            Assert.IsTrue(Puzzle.RequestActSwitch(2, "Socket_BATH_01"), "straight to dawn");
            yield return WaitUntil(() => Puzzle.ActSwitchCount == 1 && Puzzle.State == PuzzleState.Playing
                                         && !Puzzle.ResetPending && Puzzle.FadeAlpha <= 0f, 8f);
            Assert.AreEqual("dawn", acts.CurrentId);

            RoomShell bfront = Graph.Rooms.Single(r => r.RoomId == "Room_BFRONT");
            Motor.Teleport(bfront.transform.position + new Vector3(0f, 0f, -3f), Quaternion.identity);
            yield return WaitUntil(() => RoomName == "Room_BFRONT", 2f);
            yield return WaitSeconds(0.3f); // the visit discovers the A3S6 side quest

            RoomShell descent = Graph.Rooms.Single(r => r.RoomId == "Room_DESCENT");
            Vector3 landing = descent.transform.TransformPoint(new Vector3(0f, 3.06f, 8.9f)); // top of the stairs
            Vector3 nearGoal = descent.transform.TransformPoint(new Vector3(0f, 0f, -4.5f)); // flat, outside the goal box
            Motor.Teleport(landing, Quaternion.identity);
            yield return WaitUntil(() => RoomName == "Room_DESCENT", 2f);
            yield return WaitSeconds(0.5f);
            Assert.AreEqual(0, acts.ExitHintCount, "same room, but far from the goal");

            Motor.Teleport(nearGoal, Quaternion.identity);
            yield return WaitUntil(() => acts.ExitHintCount > 0, 2f);
            Assert.AreEqual(1, acts.ExitHintCount);
            Assert.AreEqual(UiText.Get("hud.side.unfinished"), Hud.ToastText);
            Assert.IsFalse(Puzzle.IsComplete, "outside the goal box");

            Motor.Teleport(landing, Quaternion.identity);
            yield return WaitSeconds(0.4f);
            Motor.Teleport(nearGoal, Quaternion.identity);
            yield return WaitSeconds(0.5f);
            Assert.AreEqual(1, acts.ExitHintCount, "once per act");
        }
    }
}
