using System.Collections;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Issue #74 robot for <c>Level_C6_SnowInn</c>'s ice loop (Act2 §3.2): reuses the main-solution night route
    /// (<see cref="LevelC6SnowInnAutoplay.A2BoxToCourtyard"/>) and branches off where the direct delivery would start.
    /// </summary>
    public class IceLoopRobot : LevelC6SnowInnAutoplay
    {
        /// <summary>False: drive act 2 to the ice loop and park on cp_a2b with the box circling.
        /// True: from the loaded loop checkpoint, re-route the front to the bath gate and take the box out.</summary>
        public bool ExitLoop;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            if (!Check(ActDirector.Active != null, "level has the act director")) yield break;
            if (ExitLoop) yield return TakeBoxOut();
            else yield return SetUpLoop();
            if (!Passed.HasValue) Pass();
        }

        IEnumerator SetUpLoop()
        {
            Step("== ice loop: night act, box onto the courtyard lane");
            yield return SwitchTo(1);
            if (Passed == false) yield break;
            yield return A2BoxToCourtyard();
            if (Passed == false) yield break;
            MovableBody box = BoxBody;

            Step("L1. CONNECT the front -> COURT_W (the snow cave): the loop is armed");
            yield return Nav(W("Room_COURT", -2f, 0f, -7.5f), 0.2f);
            if (Passed == false) yield break;
            yield return ConnectFromAim("Socket_COURT_TFF", "Socket_COURT_W");
            if (Passed == false) yield break;

            Step("L2. Push the box east onto the lane, then step off south before it comes round");
            Vector3 boxAt = box.transform.position;
            yield return Nav(new Vector3(boxAt.x - 0.95f, 0f, boxAt.z), 0.4f); // ice spur under the feet: close enough
            if (Passed == false) yield break;
            yield return PushUntilSliding(box, Vector3.right, 5f);
            if (Passed == false) yield break;
            yield return IceWalk(W("Room_COURT", -9f, 0f, -7f), 0.25f);
            if (Passed == false) yield break;

            Step("L3. Two laps through the same doors at the same speed: the box is on the loop");
            yield return Until(() => box.OnLoop, 15f);
            if (!Check(box.OnLoop, $"box circling the ice loop (sliding {box.IsSliding}, at {box.transform.position})")) yield break;

            Step("L4. Park on cp_a2b: the checkpoint writes while the box loops");
            yield return Nav(W("Room_COURT", 4f, 0f, -8f), 0.3f);
        }

        IEnumerator TakeBoxOut()
        {
            MovableBody box = BoxBody;
            if (!Check(box != null, "box in the level")) yield break;
            Step("R1. Right after the load the box is back on the loop");
            if (!Check(box.IsSliding, $"box sliding right after the load (room {box.Room?.RoomId})")) yield break;
            if (!Check(box.OnLoop, "box recognised on the loop right after the load")) yield break;

            Step("R2. CONNECT the front -> BATHG_01 while the box is in the west half (clear aim)");
            yield return Nav(W("Room_COURT", -2f, 0f, -7.5f), 0.2f);
            if (Passed == false) yield break;
            yield return Until(() => box.transform.position.x < W("Room_COURT", -2f, 0f, 0f).x, 6f);
            if (!Check(box.transform.position.x < W("Room_COURT", -2f, 0f, 0f).x,
                    $"box in the west half (at {box.transform.position})")) yield break;
            yield return ConnectFromAim("Socket_COURT_TFF", "Socket_BATHG_01");
            if (Passed == false) yield break;

            Step("R3. The box leaves the loop through the receive slot");
            yield return Until(() => box.Room != null && box.Room.RoomId == "Room_BATHG" && !box.IsSliding && box.IsGrounded, 20f);
            if (!Check(box.Room != null && box.Room.RoomId == "Room_BATHG" && !box.IsSliding,
                    $"box at rest in the bath gate (room {box.Room?.RoomId}, at {box.transform.position})")) yield break;
            if (!Check(!box.OnLoop, "the loop state cleared on the way out")) yield break;
            yield return WaitForPower("Socket_BATHG_X", true);
        }
    }

    /// <summary>
    /// Issue #74: a box circling the atrium ice loop (<c>Level_C6_SnowInn</c>, Act2 §3.2 / §7.2) is a settled state —
    /// checkpoints write and the stuck detector keeps judging — and a checkpoint taken on the loop restores the box
    /// onto the loop. Reconnecting the standing door's front to the receive slot takes the box out of the loop.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class IceLoopBusyPlayTests : LevelRobotFixture
    {
        protected override string SceneName => LevelC6SnowInnAutoplay.Id;

        static CheckpointDirector Checkpoints => Object.FindAnyObjectByType<CheckpointDirector>();
        static MovableBody TheBox => MovableBody.All.FirstOrDefault(b => b != null && b.Id == LevelC6SnowInnAutoplay.Box);

        IceLoopRobot m_Robot;

        public override void TearDown()
        {
            if (m_Robot != null)
            {
                m_Robot.Abandon();
                Object.Destroy(m_Robot.gameObject);
                m_Robot = null;
            }
            base.TearDown();
        }

        IEnumerator RunRobot(bool exitLoop, float budget)
        {
            var go = new GameObject("IceLoopRobot");
            m_Robot = go.AddComponent<IceLoopRobot>();
            m_Robot.ExitLoop = exitLoop;
            yield return WaitUntil(() => m_Robot.Passed.HasValue, budget);
            Assert.IsTrue(m_Robot.Passed.HasValue, $"robot verdict within {budget} game seconds");
            Assert.AreEqual(true, m_Robot.Passed, "robot: " + m_Robot.FailReason);
            Object.Destroy(m_Robot.gameObject);
            m_Robot = null;
            Motor.GetComponent<PlayerInputController>().enabled = true; // the runner had taken the input over
            yield return null;
        }

        [UnityTest, Timeout(900000)]
        [Exhaustive] // ~200 s game time: act switch + act-2 box route + two laps + reload + loop exit (2026-12-05)
        public IEnumerator IceLoop_Settles_CheckpointResumesIt_ReconnectTakesTheBoxOut()
        {
            yield return LoadAndSettle();
            CheckpointDirector cp = Checkpoints;
            Assert.IsNotNull(cp, "the level has checkpoints");
            StuckDetector stuck = StuckDetector.Active;
            Assert.IsNotNull(stuck, "the level has a stuck detector");

            // Box into the loop (night act, front -> snow cave, push east); the robot parks on cp_a2b.
            yield return RunRobot(false, 300f);
            MovableBody box = TheBox;
            Assert.IsTrue(box.IsSliding, "box sliding");
            Assert.IsTrue(box.OnLoop, "two laps through the same doors at the same speed: OnLoop");
            Assert.IsTrue(MovableBody.AnySliding, "AnySliding unchanged: a looping box is still sliding");
            Assert.IsFalse(MovableBody.AnySlidingOffLoop, "a looping box is settled");

            // The stuck detector keeps judging while the box loops (its Busy is not pinned by the slide).
            int evaluations = stuck.EvaluationCount;
            yield return WaitUntil(() => stuck.EvaluationCount > evaluations, 8f); // a lap crossing marks it dirty
            Assert.Greater(stuck.EvaluationCount, evaluations, "stuck detector evaluates while the box loops");
            Assert.IsFalse(stuck.IsStuck, "a looping box can be re-routed out: not stuck");
            Assert.AreEqual(0, StuckDetector.EpisodeCount);

            // The checkpoint writes while the box circles (the robot parked on cp_a2b).
            yield return WaitUntil(() => cp.LastCheckpoint == "cp_a2b", 5f);
            Assert.AreEqual("cp_a2b", cp.LastCheckpoint, "checkpoint written while the box circles the loop");
            Assert.IsTrue(cp.LastSaved.boxes.Exists(b => b.id == LevelC6SnowInnAutoplay.Box
                                                         && b.loop == "Socket_COURT_TFF>Socket_COURT_W"),
                "the box is saved 'on loop L' (the lap's door sequence)");
            Assert.IsTrue(CheckpointStore.TryLoad(cp.LevelId, cp.LayoutHash, out string json));
            StringAssert.Contains("\"loop\": \"Socket_COURT_TFF>Socket_COURT_W\"", json);

            // Reload: the box is back at the loop's entry point, sliding, and keeps circling.
            yield return LoadAndSettle();
            cp = Checkpoints;
            Assert.AreEqual("cp_a2b", cp.LoadedCheckpoint, "the loop checkpoint loaded");
            box = TheBox;
            Assert.IsTrue(box.IsSliding, "box sliding right after the load");
            Assert.IsTrue(box.OnLoop, "box recognised on the loop right after the load");
            Assert.IsFalse(MovableBody.AnySlidingOffLoop);
            yield return WaitSeconds(10f); // more than two laps
            Assert.IsTrue(box.IsSliding && box.OnLoop, $"still circling after two more laps (at {box.transform.position})");
            Assert.AreEqual("Room_COURT", box.Room != null ? box.Room.RoomId : null);

            // Reconnect the front to the receive slot: the box leaves the loop.
            yield return RunRobot(true, 90f);
            Assert.AreEqual("Room_BATHG", box.Room != null ? box.Room.RoomId : null, "box delivered through the loop exit");
            Assert.IsFalse(box.IsSliding);
            Assert.IsFalse(box.OnLoop);
            Assert.AreEqual(0, StuckDetector.EpisodeCount, "no stuck episode in the whole scenario");
        }
    }
}
