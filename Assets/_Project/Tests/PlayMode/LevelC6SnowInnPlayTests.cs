using System.Collections;
using System.Linq;
using NullSpace.Puzzles;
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
    }
}
