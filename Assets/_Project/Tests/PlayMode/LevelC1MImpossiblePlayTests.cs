using System.Collections;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.UI;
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
    /// Chapter 1, 16 levels (Impossible_Spaces_v0.1 §6.1, 2026-12-04): the four impossible-space levels. Each fixture
    /// runs the registered main robot (LevelC1MImpossibleAutoplays.cs) to a real GoalZone completion, plus the sandbox
    /// checks (SandboxImpossiblePlayTests.cs) moved onto the formal level: the wrong routes and what the films show.
    /// </summary>
    public abstract class LevelC1MImpossiblePlayTests : ImpossibleRobotFixture
    {
        protected static MembraneThroughView View => Object.FindAnyObjectByType<MembraneThroughView>();

        protected bool m_Ok = true;
        protected string m_Why = "";
        protected void Check(bool ok, string why) { m_Ok &= ok; if (!ok) m_Why = why; }

        protected IEnumerator MainRun()
        {
            yield return LoadAndSettle();
            bool? verdict = null;
            string failure = "autoplay timeout in game time";
            bool goalReached = false;
            var puzzle = Puzzle;
            int resets = puzzle.ResetCount;
            void Done(AutoplayRunner runner) { if (runner.LevelId == SceneName) { verdict = runner.Passed; failure = runner.FailReason; } }
            void Complete(GoalZone goal) { goalReached = goal.Contains(Motor.FeetPosition); }
            AutoplayRunner.Finished += Done;
            puzzle.Completed += Complete;
            AutoplayRunner run = null;
            try
            {
                run = LevelAutoplays.Create(SceneName);
                Assert.IsNotNull(run, SceneName + " has a registered main robot");
                yield return WaitUntil(() => verdict.HasValue, 300f);
                Assert.AreEqual(true, verdict, failure);
                Assert.IsTrue(goalReached, "actual GoalZone containment at completion");
                Assert.AreEqual(resets, puzzle.ResetCount, "autoplay never resets");
            }
            finally
            {
                AutoplayRunner.Finished -= Done;
                if (puzzle != null) puzzle.Completed -= Complete;
                if (run != null) Object.Destroy(run.gameObject);
            }
        }
    }

    /// <summary>Level 2 BIGGER INSIDE: #1 (the shed is the hall) and #18 (the hall's pillar is the yard), walk only.</summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC1M02PlayTests : LevelC1MImpossiblePlayTests
    {
        protected override string SceneName => LevelC1M02Autoplay.Id;
        const float HallY = LevelC1M02Autoplay.HallY;

        [UnityTest, Timeout(900000)]
        public IEnumerator MainSolution_RoundTheShed_ThroughThePillar_GoalCompletes() { yield return MainRun(); }

        [UnityTest]
        public IEnumerator FilmsShowTheOtherPlace()
        {
            yield return Load();
            Assert.IsNotNull(View, "Art_v2 films show the partner room");
            yield return WaitUntil(() => View.HasViewFor("Socket_Y_01") && View.HasViewFor("Socket_HALL_03") && View.HasViewFor("Socket_Y_05"), 5f);
            Assert.IsTrue(View.HasViewFor("Socket_Y_01"), "the shed's front shows the hall");
            Assert.IsTrue(View.HasViewFor("Socket_Y_03"), "the shed's back shows the hall");
            Assert.IsTrue(View.HasViewFor("Socket_HALL_03"), "the pillar's door shows the yard");
            Assert.IsTrue(View.HasViewFor("Socket_Y_05"), "the garden gate shows the hall");
            Assert.IsTrue(Graph.IsMembraneSolid("Socket_Y_06"), "the gate's yard side is a closed door");
        }

        [UnityTest]
        public IEnumerator BarrierInside_PillarOnTheFarSide_ShortcutIsOutside()
        {
            yield return Load();
            int seamless = Traversal.SeamlessPassCount;
            yield return Drive(new Vector3(0f, 0f, -3.2f));
            yield return CrossDoor(Vector3.forward);
            Assert.AreEqual("Room_HALL", RoomName);
            Assert.Less(Motor.FeetPosition.z, -13f, "south end of the hall");
            Assert.AreEqual(seamless + 1, Traversal.SeamlessPassCount, "no veil: same gravity on both sides");
            // Off the dais; the barrier cannot be climbed, so the pillar (north half) is out of reach from here.
            yield return Drive(new Vector3(1f, HallY, -10f));
            yield return Drive(new Vector3(3f, HallY, 2.9f));
            yield return JumpAt(Vector3.forward, 2.5f);
            Assert.Less(Motor.FeetPosition.z, 3.7f, "still on the south side of the barrier");
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State);
            // Back out the way we came (up onto the dais, out of the shed's front, facing south).
            yield return Drive(new Vector3(0f, HallY, -12.5f));
            yield return AimAt(new Vector3(0f, HallY + 1.6f, -16f));
            yield return WaitSeconds(.1f);
            StringAssert.Contains("JUMP", Hud.TutorialText);
            yield return CrossDoor(Vector3.back, jump: true);
            StringAssert.DoesNotContain("JUMP", Hud.TutorialText);
            Assert.AreEqual("Room_Y", RoomName);
            Assert.Less(Motor.FeetPosition.z, -1.8f, "came out on the shed's south side");
        }

        [UnityTest]
        public IEnumerator TheGardenFenceKeepsYouOut_ButNotYourEyes()
        {
            yield return Load();
            const float fenceX = LevelC1M02Autoplay.FenceX;
            // Up to the garden's south fence (z = 0): 1.3 m, above the jump, so no way over it.
            yield return Drive(new Vector3(7.5f, 0f, -1.5f));
            yield return JumpAt(Vector3.forward, 2.5f);
            Assert.Less(Motor.FeetPosition.z, 0f, "still outside the garden (south fence)");
            Assert.Less(Motor.FeetPosition.y, 0.2f, "not standing on the fence");
            // The west fence the same.
            yield return Drive(new Vector3(3.4f, 0f, 1f));
            yield return Drive(new Vector3(3.4f, 0f, 5f));
            yield return JumpAt(Vector3.right, 2.5f);
            Assert.Less(Motor.FeetPosition.x, fenceX, "still outside the garden (west fence)");
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State);
            // Low enough to see over: from the eye, the line to the EXIT clears the fence top.
            Camera cam = Motor.GetComponentInChildren<Camera>();
            Assert.Greater(cam.transform.position.y, 1.3f + 0.2f, "the eye is well above the fence");
        }
    }

    /// <summary>Level 7 THE WAY BACK (#5, box version).</summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC1M07PlayTests : LevelC1MImpossiblePlayTests
    {
        protected override string SceneName => LevelC1M07Autoplay.Id;
        static MovableBody Box => BoxById("Box_K");

        [UnityTest, Timeout(900000)]
        public IEnumerator MainSolution_GapThenGate_BoxHome_GoalCompletes() { yield return MainRun(); }

        IEnumerator ThroughTheGate()
        {
            int seamless = Traversal.SeamlessPassCount;
            yield return Drive(new Vector3(1.75f, 0f, -1f));
            yield return CrossDoor(Vector3.forward);
            Assert.AreEqual("Room_K", RoomName);
            Assert.Less(Motor.transform.forward.z, -0.7f, "carrying on (world: walking south)");
            Assert.AreEqual(seamless + 1, Traversal.SeamlessPassCount);
        }

        [UnityTest]
        public IEnumerator HighExitNeedsTheBox_AndTheSameOpeningLeadsHome()
        {
            yield return Load();
            yield return Drive(new Vector3(1.75f, 0f, -6.8f));
            yield return JumpAt(Vector3.back, 2.5f);
            Assert.AreEqual("Room_C", RoomName, "1.5 m sill is out of reach from the floor");
            yield return ThroughTheGate();
            yield return Drive(new Vector3(31.75f, 0f, -1.5f));
            yield return CrossDoor(Vector3.forward);
            Assert.AreEqual("Room_C", RoomName, "the opening you came through leads back");
            Assert.Less(Motor.FeetPosition.z, 2f, "on the spawn side");
        }

        [UnityTest, Exhaustive] // sandbox twin ~25 s (2026-12-03)
        public IEnumerator BoxThroughTheGateBesideIt_LandsInTheCloset_AndComesBack()
        {
            yield return Load();
            yield return ThroughTheGate();
            yield return Drive(new Vector3(31.75f, 0f, -2f));
            yield return Drive(new Vector3(28.25f, 0f, 0f));
            yield return Drive(new Vector3(28.25f, 0f, 3.2f));
            MovableBody box = Box;
            yield return C2AAutoplay.PushTo(Motor, Camera, box, Vector3.right,
                new Vector3(31.75f, box.transform.position.y, box.transform.position.z), Check);
            Assert.IsTrue(m_Ok, m_Why);
            yield return C2AAutoplay.ApproachBox(Motor, Camera, box, Vector3.back, Check);
            Assert.IsTrue(m_Ok, m_Why);
            var outcome = ObjectPushRobot.Outcome.TimedOut;
            yield return ObjectPushRobot.PushThrough(Motor, Camera, Graph, box, "Socket_K_02", 15f, o => outcome = o);
            Assert.AreEqual(ObjectPushRobot.Outcome.Traversed, outcome, box.Traversal.LastRejection.ToString());
            Assert.AreEqual("Room_C", box.Room.RoomId);
            Assert.Greater(box.transform.position.z, 2f, "behind C's partition (the closet), not on the spawn side");
            yield return CrossDoor(Vector3.back);
            Assert.AreEqual("Room_C", RoomName);
            yield return C2AAutoplay.ApproachBox(Motor, Camera, box, Vector3.back, Check);
            Assert.IsTrue(m_Ok, m_Why);
            outcome = ObjectPushRobot.Outcome.TimedOut;
            yield return ObjectPushRobot.PushThrough(Motor, Camera, Graph, box, "Socket_C_02", 15f, o => outcome = o);
            Assert.AreEqual(ObjectPushRobot.Outcome.Traversed, outcome, box.Traversal.LastRejection.ToString());
            Assert.AreEqual("Room_K", box.Room.RoomId, "not a trap: back in K's far half");
        }
    }

    /// <summary>Level 9 PENROSE STAIRS (#2).</summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC1M09PlayTests : LevelC1MImpossiblePlayTests
    {
        protected override string SceneName => LevelC1M09Autoplay.Id;

        [UnityTest, Timeout(900000)]
        public IEnumerator MainSolution_DownAndOutIsUp_GoalCompletes() { yield return MainRun(); }

        /// <summary>1-09 is the teaching end of the 16-level chapter: finishing it opens wing selection (was 05's job).</summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator TeachingEnd_OpensWingSelection_ChooseWingB()
        {
            yield return MainRun();
            yield return WaitUntil(() => Object.FindAnyObjectByType<WingSelectView>()?.Visible == true, 6f);
            var wings = Object.FindAnyObjectByType<WingSelectView>();
            Assert.IsNotNull(wings);
            Assert.IsTrue(wings.Visible, "teaching ends at wing selection");
            Assert.AreEqual(SceneName, ActiveScene, "1-09 stays loaded until a wing is chosen");
            ChapterInfo chapter = Chapters.Of(SceneName);
            WingInfo wingB = System.Linq.Enumerable.Single(chapter.Wings, w => w.Id == "w_b");
            GameProgress.Reload();
            Assert.IsTrue(GameProgress.Current.IsCompleted(SceneName));
            Assert.AreEqual(SceneName, GameProgress.Current.CurrentLevel, "Continue waits for a wing choice");
            Assert.IsTrue(GameProgress.Current.IsUnlocked(wingB.Levels[0]));
            Assert.IsFalse(GameProgress.Current.IsUnlocked(chapter.Finale), "required wing is unfinished");
            Assert.IsTrue(wings.ChooseWing(wingB.Id));
            yield return ExpectAdvanceTo(wingB.Levels[0]);
        }

        [UnityTest]
        public IEnumerator SelfJoinedFilmsShowTheirOwnCorridor_LayersDeep()
        {
            yield return Load();
            Assert.IsNotNull(View);
            Assert.IsTrue(View.AllowSameRoom, "Data/Styles/ArtSameRoomFilms.json opts the level in");
            Assert.GreaterOrEqual(View.SameRoomDepth, 6, "§6 Q4: deep enough not to see the end");
            yield return WaitUntil(() => View.HasViewFor("Socket_S_01") && View.SameRoomRecaptures >= View.SameRoomDepth, 8f);
            Assert.IsTrue(View.HasViewFor("Socket_S_01"), "bottom film shows the corridor from the top");
            Assert.IsTrue(View.HasViewFor("Socket_S_02"), "top film shows the corridor from the bottom");
            int captures = View.CaptureCount;
            yield return WaitSeconds(0.5f);
            Assert.AreEqual(captures, View.CaptureCount, "no re-capture while nothing changes");
        }

        /// <summary>Ch1 playtest v1 I1: the exit is in sight from the start (a door standing on 3F facing the spawn) but
        /// out of reach, so the goal is "get up there", and its film shows the exit room.</summary>
        [UnityTest]
        public IEnumerator TheExitIsInSightFromTheStart_OnAFloorYouCannotClimbTo()
        {
            yield return Load();
            Camera cam = Object.FindAnyObjectByType<NullSpace.Player.PlayerCamera>().GetComponent<Camera>();
            DoorFrame exit = Graph.FrameOf("Socket_S_03");
            Vector3 v = cam.WorldToViewportPoint(exit.Center);
            Assert.IsTrue(v.z > 0f && v.x > 0.2f && v.x < 0.8f && v.y > 0.5f && v.y < 0.98f, $"exit door ahead and up in the opening view ({v})");
            Assert.AreEqual("Room_G", Graph.Graph.Socket(Graph.Graph.PartnerOf("Socket_S_03")).RoomId, "the standing door leads to the exit room");
            Assert.IsTrue(Graph.IsMembraneSolid("Socket_S_04"), "its back is shut");
            Assert.AreEqual(3f, exit.LowestPoint.y, 0.05f, "it stands on 3F (3 m up: two 1.5 m drops above the floor)");
        }

        [UnityTest]
        public IEnumerator StepsTooHigh_EveryLapReturnsToTheTop()
        {
            yield return LoadAndSettle(); // keyboard-driven (WalkThrough / PushAgainst): input stays on
            int n = Traversal.TraversalCount;
            yield return PushAgainst(new Vector3(-12f, 0f, 0f), 2.5f, jump: true);
            Assert.Less(Motor.FeetPosition.y, 0.3f, "1.5 m drops cannot be climbed");
            yield return WalkThrough(new Vector3(14f, 0f, 0f), n + 1, 14f);
            Assert.Greater(Motor.FeetPosition.y, 4.3f, "on the top ledge");
            // Down again by the south lane (the exit door stands on 3F against the north wall).
            yield return WalkTo(new Vector3(-7f, 4.5f, -1.3f));
            yield return WalkTo(new Vector3(-0.8f, 3f, -1.3f));
            // Past the exit door, back to the middle: the self-connected door at the bottom is 2.2 m wide round z = 0.
            yield return WalkThrough(new Vector3(14f, 0f, 0f), n + 2, 12f);
            Assert.Greater(Motor.FeetPosition.y, 4.3f, "the loop returns to the top every time");
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State);
        }
    }

    /// <summary>Wing C2 THREE CORNERS (#4).</summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC1MC2PlayTests : LevelC1MImpossiblePlayTests
    {
        protected override string SceneName => LevelC1MC2Autoplay.Id;

        [UnityTest, Timeout(900000)]
        public IEnumerator MainSolution_BoxRoundTheMissingSide_GoalCompletes() { yield return MainRun(); }

        [UnityTest]
        public IEnumerator ThreeRightAnglesBackToTheStart()
        {
            yield return Load();
            int seamless = Traversal.SeamlessPassCount;
            Assert.IsTrue(CentreOnRight(), "N, walking east: the yard is on the right");
            yield return Drive(new Vector3(4.6f, 0f, 8f));
            yield return CrossDoor(Vector3.right);
            Assert.AreEqual("Room_E", RoomName);
            yield return Drive(new Vector3(9.3f, 0f, 1.5f));
            yield return Drive(new Vector3(9.3f, 0f, -3f));
            yield return Drive(new Vector3(8f, 0f, -4.6f));
            yield return CrossDoor(Vector3.back);
            Assert.AreEqual("Room_W", RoomName, "E's south end opens into W: S is skipped");
            Assert.IsTrue(CentreOnRight(), "W, walking north: the yard is still on the right");
            yield return Drive(new Vector3(-8f, 0f, 4.6f));
            yield return CrossDoor(Vector3.forward);
            Assert.AreEqual("Room_N", RoomName, "three corners and back in the first corridor");
            Assert.Greater(Motor.transform.forward.x, 0.7f, "facing east again");
            Assert.AreEqual(seamless + 3, Traversal.SeamlessPassCount, "every corner is seamless");
        }

        [UnityTest]
        public IEnumerator TheBoxCannotClimbTheLanding()
        {
            yield return Load();
            yield return Drive(new Vector3(4.6f, 0f, 8f));
            yield return CrossDoor(Vector3.right);
            yield return Drive(new Vector3(9.3f, 0f, 1.5f));
            yield return Drive(new Vector3(9.3f, 0f, -3f));
            MovableBody box = BoxById("Box_E");
            yield return C2AAutoplay.ApproachBox(Motor, Camera, box, Vector3.forward, Check);
            Assert.IsTrue(m_Ok, m_Why);
            yield return JumpAt(Vector3.forward, 3f, jump: false);
            Assert.Less(box.transform.position.z, 3.0f, $"the landing (z 3.5) stops the box ({box.transform.position})");
            Assert.AreEqual(0.5f, box.transform.position.y, 0.05f, "still on the floor");
        }
    }
}
