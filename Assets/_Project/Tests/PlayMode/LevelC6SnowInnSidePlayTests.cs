using System.Collections;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Chapter 6 side quests in the real level (concept v0.2 §3.4; layouts and decisions in
    /// Tools/LevelSolver/gen_c6_snowinn.py): <see cref="LevelC6SnowInnAutoplay"/> with <c>Side</c> set starts on the side
    /// zone's checkpoint (after the act switch) and plays every puzzle of that side quest to its egg. The solver proves
    /// the room-level necessity (Tools/LevelSolver/tests/test_ch6_side_quests.py); these prove the geometry.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC6SnowInnSidePlayTests : LevelRobotFixture
    {
        protected override string SceneName => LevelC6SnowInnAutoplay.Id;

        IEnumerator Run(string zone, float gameSeconds)
        {
            yield return LoadAndSettle();
            bool? verdict = null;
            string reason = $"no verdict before {gameSeconds} game seconds";
            LevelC6SnowInnAutoplay runner = null;
            void OnFinished(AutoplayRunner r) { if (r == runner) { verdict = r.Passed; reason = r.FailReason; } }
            AutoplayRunner.Finished += OnFinished;
            var go = new GameObject("C6_SideRobot");
            runner = go.AddComponent<LevelC6SnowInnAutoplay>();
            runner.Side = zone;
            try
            {
                yield return WaitUntil(() => verdict.HasValue, gameSeconds);
                Assert.AreEqual(true, verdict, $"side {zone}: {reason}");
            }
            finally
            {
                AutoplayRunner.Finished -= OnFinished;
                if (go != null) Object.Destroy(go);
            }
        }

        /// <summary>石灯之铃（下）: ① round the ice in the front yard, ② two lanterns in the back yard.</summary>
        [UnityTest, Timeout(600000)]
        [Exhaustive] // side quest robot (2026-12-04)
        public IEnumerator SideQuest_A3S6_BellBelow() => Run("A3S6", 240f);

        /// <summary>汤之仓库: ① sealed entrance, ② the seat over the plate, ③ link the tunnel's end, then the seat, then the door.</summary>
        [UnityTest, Timeout(600000)]
        [Exhaustive] // side quest robot (2026-12-04)
        public IEnumerator SideQuest_A3S1_SteamStore() => Run("A3S1", 240f);

        /// <summary>无门之间: ① door through the paper, ② box vs door, ③ read the hidden lanes, re-link, send, find the door.</summary>
        [UnityTest, Timeout(600000)]
        [Exhaustive] // side quest robot (2026-12-04)
        public IEnumerator SideQuest_A2S7_RoomWithoutDoors() => Run("A2S7", 300f);

        /// <summary>屋根裏: three buckets on one snow mouth (LOFT, then ATTIC, then UPPER); the nook's door seen from the
        /// high shelf; lift A, still up, blocks the tunnel until its rope is pulled.</summary>
        [UnityTest, Timeout(600000)]
        [Exhaustive] // side quest robot (2026-12-04)
        public IEnumerator SideQuest_A2S4_Attic() => Run("A2S4", 300f);
    }
}
