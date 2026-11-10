using System.Collections;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>Issue #33: an 18 degree approach must slide past either jamb instead of wedging against its lip.</summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class DoorFrameSlidePlayTests : LevelRobotFixture
    {
        string m_SceneName;
        protected override string SceneName => m_SceneName;

        public override void Setup()
        {
            base.Setup();
            Time.captureDeltaTime = 1f / 60f;
        }

        public override void TearDown()
        {
            TestRunClock.Restore();
            base.TearDown();
        }

        IEnumerator Slide(string scene, string id, string partner, int side, bool rotateB = false)
        {
            m_SceneName = scene;
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
            yield return WaitSeconds(0.3f);
            var motor = Motor;
            var graph = Graph;
            var traversal = Traversal;
            var puzzle = Puzzle;
            string Context() => $"{scene}/{id}, side={side}, feet={motor?.FeetPosition:F5}, "
                                + $"velocity={motor?.Velocity:F5}, state={puzzle?.State}, "
                                + $"traversals={traversal?.TraversalCount}, fade={traversal?.FadeAlpha:F3}";
            Assert.IsNotNull(motor, Context() + ": player motor exists");
            Assert.IsNotNull(graph, Context() + ": room graph exists");
            Assert.IsNotNull(traversal, Context() + ": traversal controller exists");
            Assert.IsNotNull(puzzle, Context() + ": puzzle state must be observable");
            Assert.IsTrue(motor.IsGrounded, Context() + ": player starts grounded");
            yield return WaitUntil(() => !puzzle.FadingIn && !puzzle.BlocksInput, 3f);
            Assert.AreEqual(PuzzleState.Playing, puzzle.State, Context());
            Assert.IsFalse(puzzle.FadingIn || puzzle.ResetPending, Context());
            Assert.AreEqual(0, puzzle.ResetCount, Context());
            int resets = puzzle.ResetCount;

            var input = motor.GetComponent<PlayerInputController>();
            Assert.IsNotNull(input, Context());
            bool inputEnabled = input.enabled;
            input.enabled = false;
            motor.ClearInput();
            try
            {
                if (rotateB)
                {
                    // Same safety-band placement and connection as ConnectTraversalPlayTests.
                    motor.Teleport(new Vector3(0f, 0f, 23f), Quaternion.identity);
                    traversal.ResetState();
                    yield return WaitSeconds(0.3f);
                    Assert.AreSame(graph.RoomOf(id), graph.PlayerRoom, Context());
                    graph.Graph.Discover(id);
                    graph.Graph.Discover(partner);
                    Assert.IsTrue(graph.TryConnect(id, partner).Succeeded, Context());
                    var rotation = Rotation;
                    Assert.IsNotNull(rotation, Context());
                    int rotations = rotation.CompletedRotations;
                    Assert.IsTrue(rotation.RotateNow(+1), Context() + $", rejection={rotation.LastRejection}");
                    yield return WaitUntil(() => rotation.Mode == RotateMode.Idle, 4f);
                    Assert.AreEqual(RotateMode.Idle, rotation.Mode, Context());
                    Assert.AreEqual(rotations + 1, rotation.CompletedRotations, Context());
                    Assert.AreEqual(1, graph.RoomOf(id).QuarterTurns, Context());
                    yield return WaitSeconds(0.3f);
                }

                RoomShell room = graph.RoomOf(id);
                Assert.IsNotNull(room, Context());
                DoorFrame fr = graph.FrameOf(id);
                Assert.AreEqual(DoorClass.LowWall, fr.Class, Context());
                Assert.AreEqual(rotateB ? 0.15f : 0f, fr.Threshold, 0.001f, Context());
                Assert.Greater(Vector3.Dot(fr.Up, Vector3.up), 0.999f, Context());
                Assert.AreEqual(0f, fr.Normal.y, 0.001f, Context());
                Assert.AreEqual(0f, room.FloorPoint.y, 0.001f, Context());
                float radius = motor.Tuning.radius;
                Assert.Greater(2f, fr.Width * 0.5f + radius, Context() + ": start outside the jamb");
                Vector3 innerFacePoint = fr.Center - fr.Normal * (room.WallThickness * 0.5f);
                Vector3 feet = innerFacePoint - fr.Normal * (radius + 0.02f) + fr.Right * (side * 2f);
                feet.y = room.FloorPoint.y;
                float angle = 18f * Mathf.Deg2Rad;
                Vector3 fwd = fr.Normal * Mathf.Cos(angle) - fr.Right * (side * Mathf.Sin(angle));
                motor.Teleport(feet, Quaternion.LookRotation(fwd, Vector3.up));
                Camera.SetPitch(0f);
                // Forget the synthetic teleport segment; real motor updates drive every measured step below.
                int before = traversal.TraversalCount;
                traversal.ResetState();
                yield return WaitSeconds(0.2f);
                Assert.AreEqual(before, traversal.TraversalCount, Context() + ": no teleport traversal");
                Assert.AreSame(room, graph.PlayerRoom, Context());
                Assert.IsTrue(motor.enabled && motor.IsGrounded && !motor.InStasis, Context());
                Assert.IsTrue(traversal.enabled && traversal.Arming.IsArmed(id), Context());
                Assert.IsFalse(traversal.IsTransitioning, Context());
                Assert.AreEqual(0f, traversal.FadeAlpha, 0.001f, Context());
                Assert.AreEqual(partner, graph.Graph.PartnerOf(id), Context());
                Assert.AreEqual(id, graph.Graph.PartnerOf(partner), Context());
                Assert.IsTrue(graph.Graph.Socket(id).IsDiscovered, Context());
                Assert.IsTrue(graph.Graph.IsTraversable(id), Context());
                Assert.IsFalse(graph.IsMembraneSolid(id) || graph.IsMembraneSolid(partner), Context());
                Assert.AreEqual(ConnectMode.Idle, Connect.Mode, Context());
                Assert.IsFalse(GamePause.IsPaused || puzzle.BlocksInput || puzzle.ResetPending, Context());
                Assert.AreEqual(resets, puzzle.ResetCount, Context());
                Assert.AreEqual(18f, Vector3.Angle(fr.Normal, motor.transform.forward), 0.01f, Context());

                string crossedSource = null, crossedTarget = null;
                void OnTraversed(string source, string target, TraversalResult result)
                {
                    crossedSource = source;
                    crossedTarget = target;
                }
                traversal.Traversed += OnTraversed;
                try
                {
                    motor.MoveInput = Vector2.up;
                    float end = RobotClock.Now + 3f;
                    while (RobotClock.Now < end && (traversal.TraversalCount == before
                               || traversal.IsTransitioning || traversal.FadeAlpha > 0f))
                    {
                        Assert.AreEqual(PuzzleState.Playing, puzzle.State, Context());
                        Assert.IsFalse(puzzle.ResetPending, Context());
                        Assert.AreEqual(resets, puzzle.ResetCount, Context());
                        yield return null;
                    }
                    motor.ClearInput();
                    Assert.AreEqual(before + 1, traversal.TraversalCount, Context() + ": slide traverses within 3 game seconds");
                    Assert.AreEqual(id, crossedSource, Context());
                    Assert.AreEqual(partner, crossedTarget, Context());
                    Assert.IsFalse(traversal.IsTransitioning || motor.InStasis, Context());
                    Assert.AreEqual(0f, traversal.FadeAlpha, 0.001f, Context() + ": both fades finished within budget");
                    // Step 1: a compatible crossing is applied in the frame it happens (no fade), with the body centre on
                    // the target's wall centre plane, so the room lookup sees it once the centre clears the wall slab.
                    float roomBy = RobotClock.Now + 0.5f;
                    while (graph.PlayerRoom != graph.RoomOf(partner) && RobotClock.Now < roomBy) yield return null;
                    Assert.AreSame(graph.RoomOf(partner), graph.PlayerRoom, Context());
                    Assert.AreEqual(resets, puzzle.ResetCount, Context());
                    Assert.IsFalse(puzzle.ResetPending || puzzle.BlocksInput, Context());
                }
                finally { traversal.Traversed -= OnTraversed; }
            }
            finally
            {
                motor.ClearInput();
                input.enabled = inputEnabled;
            }
        }

        [UnityTest] public IEnumerator Level05_E01_PositiveSide() =>
            Slide("Level_05_Recursion", "Socket_E_01", "Socket_T_01", +1);
        [UnityTest] public IEnumerator Level05_E01_NegativeSide() =>
            Slide("Level_05_Recursion", "Socket_E_01", "Socket_T_01", -1);
        [UnityTest] public IEnumerator Level05_E02_PositiveSide() =>
            Slide("Level_05_Recursion", "Socket_E_02", "Socket_P_01", +1);
        [UnityTest] public IEnumerator Level05_E02_NegativeSide() =>
            Slide("Level_05_Recursion", "Socket_E_02", "Socket_P_01", -1);
        [UnityTest] public IEnumerator Connect_A01_PositiveSide() =>
            Slide("Sandbox_Connect_01", "Socket_A_01", "Socket_C_01", +1);
        [UnityTest] public IEnumerator Connect_A01_NegativeSide() =>
            Slide("Sandbox_Connect_01", "Socket_A_01", "Socket_C_01", -1);
        [UnityTest] public IEnumerator Connect_A03_Fixed_PositiveSide() =>
            Slide("Sandbox_Connect_01", "Socket_A_03", "Socket_B_01", +1);
        [UnityTest] public IEnumerator Connect_A03_Fixed_NegativeSide() =>
            Slide("Sandbox_Connect_01", "Socket_A_03", "Socket_B_01", -1);
        [UnityTest] public IEnumerator Connect_B02_RotatedLowWall_PositiveSide() =>
            Slide("Sandbox_Connect_01", "Socket_B_02", "Socket_C_01", +1, rotateB: true);
        [UnityTest] public IEnumerator Connect_B02_RotatedLowWall_NegativeSide() =>
            Slide("Sandbox_Connect_01", "Socket_B_02", "Socket_C_01", -1, rotateB: true);
    }
}
