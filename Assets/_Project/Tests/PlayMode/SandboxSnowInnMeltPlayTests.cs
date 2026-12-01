using System.Collections;
using System.Linq;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Ch6 §1 steam melt on <c>Sandbox_SnowInn_Melt_01</c> (contract §1.2 / §1.7): the main solution, the decoy red
    /// door, an interrupted melt, Reset and Undo while / after melting, standing on the hatch seal while it melts, and the
    /// box on the melting pedestal. World: P at the origin, R at z 9 (hatch R_02 at (0, 0, 10)), L under R.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SandboxSnowInnMeltPlayTests : LevelRobotFixture
    {
        protected override string SceneName => SandboxSnowInnMeltAutoplay.Id;

        const string Seal = "Ice_R_1", Pedestal = "Ice_R_2";
        static readonly Vector3 IntoR = SandboxSnowInnMeltAutoplay.BeyondP02, Hatch = SandboxSnowInnMeltAutoplay.HatchR02;

        static SteamSystem Steam => SteamSystem.Find();
        static MovableBody BoxR => GameObject.Find("Objects/Box_R").GetComponent<MovableBody>();

        IEnumerator IntoGuestRoom()
        {
            yield return LoadAndSettle();
            Assert.IsNotNull(Steam, "Steam system in the scene");
            Assert.IsTrue(Steam.Block(Seal).IsSolid && Steam.Block(Pedestal).IsSolid, "ice solid at the start");
            yield return WalkThrough(IntoR, Traversal.TraversalCount + 1, 10f);
            Assert.AreEqual("Room_R", RoomName);
        }

        static IEnumerator WaitMelted(string ice, float timeout = 8f)
        {
            yield return WaitUntil(() => Steam.IsMelted(ice) && !Steam.Block(ice).IsSolid, timeout);
            Assert.IsTrue(Steam.IsMelted(ice), $"{ice} melted");
            Assert.IsFalse(Steam.Block(ice).IsSolid, $"{ice} collider off after the fade");
        }

        [UnityTest]
        public IEnumerator MainSolution_SteamMeltsSeal_DownTheHatch_ToExit()
        {
            yield return IntoGuestRoom();
            float boxTop = BoxR.transform.position.y;
            yield return ConnectByInput("Socket_R_01", "Socket_P_01");
            CollectionAssert.Contains(Steam.FlowingExits, "Socket_R_01", "steam out of R_01");
            yield return WaitSeconds(1.5f);
            Assert.IsFalse(Steam.IsMelted(Seal), "not melted after 1.5 s (meltSeconds 4)");
            Assert.Greater(Steam.Progress01(Seal), 0.2f, "melting under way");
            yield return WaitMelted(Seal);
            Assert.IsTrue(Steam.IsMelted(Pedestal), "pedestal melted by the same door");
            yield return WaitUntil(() => BoxR.IsGrounded && BoxR.transform.position.y < boxTop - 0.5f, 3f);
            Assert.Less(BoxR.transform.position.y, boxTop - 0.5f, "Box_R dropped off the melted pedestal");

            yield return WalkThrough(Hatch, Traversal.TraversalCount + 1, 10f);
            yield return WaitUntil(() => Motor.IsGrounded && !Traversal.IsTransitioning, 4f);
            Assert.AreEqual("Room_L", RoomName, "fell through the hatch into the stairwell");
            yield return WalkOntoGoal();
        }

        [UnityTest]
        public IEnumerator DecoyRedDoor_SteamComesOut_ButIceStays()
        {
            yield return IntoGuestRoom();
            yield return ConnectByInput("Socket_R_03", "Socket_P_01");
            CollectionAssert.Contains(Steam.FlowingExits, "Socket_R_03", "steam out of the decoy R_03");
            yield return WaitSeconds(5f);
            Assert.IsFalse(Steam.IsMelted(Seal), "R_03 is not in meltFrom");
            Assert.IsTrue(Steam.Block(Seal).IsSolid);
            Assert.AreEqual(0f, Steam.Progress01(Seal));
            // The seal holds the player: standing on the hatch goes nowhere.
            int traversals = Traversal.TraversalCount;
            yield return WalkTo(Hatch, 0.3f);
            yield return WaitSeconds(1f);
            Assert.AreEqual(traversals, Traversal.TraversalCount, "the frozen hatch is solid floor");
            Assert.AreEqual("Room_R", RoomName);
        }

        [UnityTest]
        public IEnumerator RerouteMidMelt_ClearsProgress_ThenFullTimeAgain()
        {
            yield return IntoGuestRoom();
            yield return ConnectByInput("Socket_R_01", "Socket_P_01");
            yield return WaitSeconds(0.6f);
            Assert.Greater(Steam.Progress01(Seal), 0f);
            yield return ConnectByInput("Socket_R_03", "Socket_P_01"); // replace: R_01 loses P_01
            Assert.IsFalse(Steam.FlowingExits.Contains("Socket_R_01"), "steam moved to R_03");
            Assert.AreEqual(0f, Steam.Progress01(Seal), "interrupted melting starts over");
            yield return WaitSeconds(4.5f);
            Assert.IsFalse(Steam.IsMelted(Seal));

            yield return ConnectByInput("Socket_R_01", "Socket_P_01");
            float start = RobotTime;
            yield return WaitMelted(Seal);
            Assert.GreaterOrEqual(RobotTime - start, 3.8f, "the full meltSeconds (4 s) again, not the remainder");
        }

        [UnityTest]
        public IEnumerator ResetMidMelt_IceFull_ProgressZero()
        {
            yield return IntoGuestRoom();
            yield return ConnectByInput("Socket_R_01", "Socket_P_01");
            yield return WaitSeconds(0.6f);
            Assert.Greater(Steam.Progress01(Seal), 0f);
            int before = Puzzle.ResetCount;
            Puzzle.RequestReset();
            yield return WaitUntil(() => Puzzle.ResetCount > before && Puzzle.State == PuzzleState.Playing, 3f);
            Assert.AreEqual("Room_P", RoomName, "back at the spawn");
            Assert.IsNull(G.PartnerOf("Socket_P_01"), "link undone by Reset");
            Assert.AreEqual(0, Steam.FlowingExits.Count, "no steam");
            Assert.AreEqual(0f, Steam.Progress01(Seal));
            yield return WaitSeconds(2f);
            Assert.IsFalse(Steam.IsMelted(Seal));
            Assert.IsTrue(Steam.Block(Seal).IsSolid);
        }

        [UnityTest]
        public IEnumerator ResetAfterMelt_Refreezes_BoxBackOnPedestal()
        {
            yield return IntoGuestRoom();
            float boxTop = BoxR.transform.position.y;
            yield return ConnectByInput("Socket_R_01", "Socket_P_01");
            yield return WaitMelted(Seal);
            yield return WaitMelted(Pedestal);
            yield return WaitUntil(() => BoxR.IsGrounded && BoxR.transform.position.y < boxTop - 0.5f, 3f);
            int before = Puzzle.ResetCount;
            Puzzle.RequestReset();
            yield return WaitUntil(() => Puzzle.ResetCount > before && Puzzle.State == PuzzleState.Playing, 3f);
            Assert.IsFalse(Steam.IsMelted(Seal));
            Assert.IsTrue(Steam.Block(Seal).IsSolid && Steam.Block(Pedestal).IsSolid, "every block solid again");
            yield return WaitSeconds(0.5f);
            Assert.AreEqual(boxTop, BoxR.transform.position.y, 0.02f, "box back on the refrozen pedestal (and stays)");
        }

        [UnityTest]
        public IEnumerator UndoTheConnect_RefreezesMeltedIce()
        {
            yield return IntoGuestRoom();
            float boxTop = BoxR.transform.position.y;
            yield return ConnectByInput("Socket_R_01", "Socket_P_01");
            yield return WaitMelted(Seal);
            yield return WaitUntil(() => BoxR.IsGrounded && BoxR.transform.position.y < boxTop - 0.5f, 3f);
            int before = Puzzle.UndoCount;
            Puzzle.RequestUndo();
            yield return WaitUntil(() => Puzzle.UndoCount == before + 1 && Puzzle.State == PuzzleState.Playing, 3f);
            Assert.AreEqual(before + 1, Puzzle.UndoCount);
            Assert.IsNull(G.PartnerOf("Socket_R_01"), "connect undone");
            Assert.IsFalse(Steam.IsMelted(Seal), "undo to before the melt = frozen again");
            Assert.IsTrue(Steam.Block(Seal).IsSolid && Steam.Block(Pedestal).IsSolid);
            yield return WaitSeconds(0.5f);
            Assert.AreEqual(boxTop, BoxR.transform.position.y, 0.02f, "box back on its pedestal");
            Assert.AreEqual("Room_R", RoomName);
        }

        /// <summary>The <c>-autoplay -level Sandbox_SnowInn_Melt_01</c> runner passes in the Editor and logs steam + melts.</summary>
        [UnityTest]
        public IEnumerator Autoplay_MainSolution_Passes_AndLogsSteamAndMelt()
        {
            yield return LoadAndSettle();
            var lines = new System.Collections.Generic.List<string>();
            bool? verdict = null;
            string failure = null;
            void Capture(string message, string stack, LogType type) => lines.Add(message);
            void Finished(AutoplayRunner runner)
            {
                if (runner.LevelId != SceneName) return;
                verdict = runner.Passed;
                failure = runner.FailReason;
            }
            Application.logMessageReceived += Capture;
            AutoplayRunner.Finished += Finished;
            try
            {
                AutoplayRunner runner = LevelAutoplays.Create(SceneName);
                Assert.IsNotNull(runner, "autoplay entry registered");
                yield return WaitUntil(() => verdict.HasValue, 60f);
                Assert.AreEqual(true, verdict, failure);
                CollectionAssert.Contains(lines, "[Playtest] steam level=Sandbox_SnowInn_Melt_01 from=Socket_P_01 to=Socket_R_01 on=1");
                CollectionAssert.Contains(lines, "[Playtest] melt level=Sandbox_SnowInn_Melt_01 ice=Ice_R_1");
                CollectionAssert.Contains(lines, "[Playtest] melt level=Sandbox_SnowInn_Melt_01 ice=Ice_R_2");
            }
            finally
            {
                Application.logMessageReceived -= Capture;
                AutoplayRunner.Finished -= Finished;
            }
        }

        [UnityTest]
        public IEnumerator StandingOnTheSeal_WhenItMelts_FallsThroughTheHatch()
        {
            yield return IntoGuestRoom();
            yield return WalkTo(Hatch, 0.3f);
            Assert.AreEqual("Room_R", RoomName, "standing on the frozen hatch");
            int traversals = Traversal.TraversalCount;
            yield return ConnectByInput("Socket_R_01", "Socket_P_01");
            yield return WaitUntil(() => Traversal.TraversalCount > traversals, 9f);
            Assert.AreEqual(traversals + 1, Traversal.TraversalCount, "dropped through R_02 once the ice went");
            yield return WaitUntil(() => Motor.IsGrounded && !Traversal.IsTransitioning, 4f);
            Assert.AreEqual("Room_L", RoomName);
        }
    }
}
