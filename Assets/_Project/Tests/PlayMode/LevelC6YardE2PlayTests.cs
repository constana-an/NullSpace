using System.Collections;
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
    /// Issue #73 robot for <c>Level_C6_SnowInn</c> act 1, wrong route E2 (Act1 §4, §6.3 #1): CONNECT HALL_02 → YARD_E
    /// and push; the box slides out of the yard's east door and parks against the standing door's front (暖帘) at
    /// x ≈ 0.52, its west edge inside the door frame, held between the frame posts. No push frees it (robot
    /// 2026-12-06: pushed south it stops on the post at z ≈ 1.41), so E2 is a zone reset (user, 2026-12-06).
    /// </summary>
    public class YardE2ParkRobot : LevelC6SnowInnAutoplay
    {
        const string Yard = "Room_YARD";
        Vector3 YardLocal(Vector3 world) => world - W(Yard, 0f, 0f, 0f);

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            MovableBody box = BoxBody;
            if (!Check(box != null, "box in the level")) yield break;

            Step("E2.1 Gate → yard → standing door's front → hall");
            yield return Cross("Socket_GATE_01", Yard);
            if (Passed == false) yield break;
            yield return Nav(W(Yard, 3.5f, 0f, 0.3f), 0.3f);
            if (Passed == false) yield break;
            yield return IceWalk(W(Yard, 1.0f, 0f, 2f), 0.15f);
            yield return Through(W(Yard, -3f, 0f, 2f), "Room_HALL");
            if (Passed == false) yield break;

            Step("E2.2 Wrong choice: CONNECT HALL_02 -> YARD_E, push the box east");
            yield return Nav(W("Room_HALL", -1f, 0f, 1.5f), 0.2f);
            if (Passed == false) yield break;
            yield return ConnectFromAim("Socket_HALL_02", "Socket_YARD_E");
            if (Passed == false) yield break;
            yield return Nav(W("Room_HALL", -4.0f, 0f, -2f), 0.08f);
            if (Passed == false) yield break;
            yield return PushUntilSliding(box, Vector3.right, 5f);
            if (Passed == false) yield break;
            yield return Until(() => box.Room != null && box.Room.RoomId == Yard && !box.IsSliding && box.IsGrounded, 20f);
            Vector3 parked = YardLocal(box.transform.position);
            if (!Check(box.Room != null && box.Room.RoomId == Yard && !box.IsSliding && parked.x > 0f && parked.x < 1.2f,
                    $"box parked at the standing door's front (room {box.Room?.RoomId}, yard-local {parked})")) yield break;

            if (!Passed.HasValue) Pass();
        }
    }

    /// <summary>
    /// Issue #73 (user, 2026-12-06): wrong route E2 cannot be pushed back, the way out is the zone reset. The level's box
    /// trap makes the stuck hint say so; the reset must put the box back on its start in the hall with HALL_02 unlinked
    /// from YARD_E, so the main line runs again, and clear the hint.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC6YardE2PlayTests : LevelRobotFixture
    {
        protected override string SceneName => LevelC6SnowInnAutoplay.Id;

        YardE2ParkRobot m_Robot;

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

        [UnityTest, Timeout(300000)]
        [Exhaustive] // 14 s (2026-12-06); wrong route (CLAUDE.md 测试分级: wrong routes go to the slow tier)
        [AllowStuck("E2 is a box trap (boxTraps E2_TF_YARD_FRONT): the stuck hint is the expected outcome")]
        public IEnumerator WrongRouteE2_BoxTrapped_StuckHint_ZoneResetRestoresIt()
        {
            yield return LoadAndSettle();
            MovableBody box = null;
            foreach (MovableBody b in Object.FindObjectsByType<MovableBody>(FindObjectsSortMode.None)) if (b.Id == "Box_1") box = b;
            Assert.IsNotNull(box, "Box_1 in the level");
            Vector3 start = box.transform.position;
            string startRoom = box.Room != null ? box.Room.RoomId : null;
            Assert.AreEqual("Room_HALL", startRoom, "Box_1 starts in the hall");

            var go = new GameObject("YardE2ParkRobot");
            m_Robot = go.AddComponent<YardE2ParkRobot>();
            yield return WaitUntil(() => m_Robot.Passed.HasValue, 120f);
            Assert.IsTrue(m_Robot.Passed.HasValue, "robot verdict within 120 game seconds");
            Assert.AreEqual(true, m_Robot.Passed, "robot: " + m_Robot.FailReason);
            Object.Destroy(m_Robot.gameObject);
            m_Robot = null;
            Motor.GetComponent<PlayerInputController>().enabled = true;
            // Issue #73: the box at rest in the trap is a lost box -> stuck hint ("reset this area") within the
            // settle + prompt delay, naming the trap, wherever the player stands (the yard cannot be judged otherwise).
            yield return WaitUntil(() => Hud.StuckPromptVisible, StuckDetector.SettleSeconds + StuckDetector.PromptDelaySeconds + 2f);
            StuckDetector detector = StuckDetector.Active;
            Assert.IsTrue(Hud.StuckPromptVisible, $"stuck hint after E2 (stuck={detector.IsStuck}, verdict: {detector.LastVerdict?.Reason})");
            StringAssert.Contains("box lost: Box_1 in E2_TF_YARD_FRONT", detector.LastVerdict.Reason);
            string key = Motor.GetComponent<PlayerInputController>().BindingLabel("ResetPuzzle");
            Assert.AreEqual(UiText.Get("hud.stuckZone", key), Hud.StuckPromptText, "zoned level: reset this area");
            Assert.AreEqual(1, detector.PromptCount);

            int zoneResets = Puzzle.ZoneResetCount;
            yield return HoldReset();
            yield return WaitUntil(() => Puzzle.ZoneResetCount > zoneResets && Puzzle.State == PuzzleState.Playing && !Puzzle.ResetPending, 5f);
            Assert.Greater(Puzzle.ZoneResetCount, zoneResets, "Reset in act 1 is a zone reset");
            Assert.AreEqual("MAIN", Puzzle.LastZoneReset);
            yield return WaitSeconds(0.5f);
            Assert.AreEqual("Room_HALL", box.Room != null ? box.Room.RoomId : null, "box back in the hall");
            Assert.Less(Vector3.Distance(start, box.transform.position), 0.05f, $"box back on its start ({box.transform.position} vs {start})");
            Assert.IsFalse(box.IsSliding);
            Assert.IsNull(G.PartnerOf("Socket_HALL_02"), "the wrong link HALL_02 -> YARD_E is undone (HALL_02 starts unlinked)");
            Assert.IsFalse(Hud.StuckPromptVisible, "hint cleared by the zone reset");
            yield return WaitSeconds(StuckDetector.SettleSeconds + 0.5f);
            Assert.IsFalse(detector.IsStuck, $"not stuck after the reset ({detector.LastVerdict?.Reason})");
        }
    }
}
