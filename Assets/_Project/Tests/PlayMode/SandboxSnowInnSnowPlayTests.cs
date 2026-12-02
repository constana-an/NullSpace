using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Ch6 P2 §8 snow counterweights on <c>Sandbox_SnowInn_Snow_01</c> (contract §8.9): the main solution by input, the
    /// wrong link (snow falls into the store D, nothing happens), the raised platform staying up after the snow is cut off,
    /// the pull handle lowering a rider (grounded every step), Undo of a dump, Reset, checkpoint, and the autoplay.
    /// World: A at the origin (ledge z 4–6 top 2.0, lift Plat_A_1 x −3.75…−1.25 z 1.5…4 top 0.2 → 2.0, bucket under the
    /// ceiling hatch A_01 at (−2.5, 5, −2.5), pull handle (−4.4, 2.9, 2.75)); eave E at (−16, 0, 0) through the west door,
    /// floor hatch E_01 (snow source); store D at (16, 0, −3) through the east door, ceiling hatch D_01.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SandboxSnowInnSnowPlayTests : LevelRobotFixture
    {
        protected override string SceneName => SandboxSnowInnSnowAutoplay.Id;

        const string Bucket = SandboxSnowInnSnowAutoplay.Bucket, Hatch = SandboxSnowInnSnowAutoplay.Hatch,
            Eave = SandboxSnowInnSnowAutoplay.Eave, Decoy = SandboxSnowInnSnowAutoplay.Decoy;
        static readonly Vector3 OnLift = SandboxSnowInnSnowAutoplay.OnLift, Lever = SandboxSnowInnSnowAutoplay.Lever,
            OnLedge = SandboxSnowInnSnowAutoplay.OnLedge;

        static SnowSystem Snow => SnowSystem.Find();
        static MovingPlatform Lift => Snow.PlatformOf(Bucket);
        static GreyboxSnowPresenter Looks => Snow.Presenter as GreyboxSnowPresenter;
        static float Top => Lift.Box.bounds.max.y;

        IEnumerator Begin()
        {
            yield return LoadAndSettle();
            Assert.IsNotNull(Snow, "Snow system in the scene");
            Assert.IsNotNull(Lift, "the bucket's lift");
            Assert.IsNotNull(Looks, "greybox presenter");
            Assert.IsNotNull(Snow.LeverOf(Bucket), "the pull handle");
            Assert.AreEqual(0f, Snow.Fill(Bucket));
            Assert.AreEqual(0.2f, Top, 0.005f);
            Assert.IsFalse(G.Socket(Eave).IsDiscovered);
        }

        IEnumerator VisitStore()
        {
            yield return WalkTo(new Vector3(3.6f, 0f, -3f), 0.3f, 10f);
            yield return WalkThrough(new Vector3(17f, 0f, -3f), Traversal.TraversalCount + 1, 10f);
            Assert.AreEqual("Room_D", RoomName);
            yield return WalkTo(new Vector3(14.6f, 0f, -3f), 0.3f, 8f);
            yield return WalkThrough(new Vector3(2f, 0f, -3f), Traversal.TraversalCount + 1, 10f);
            Assert.AreEqual("Room_A", RoomName);
        }

        IEnumerator VisitEave(bool comeBack = true)
        {
            yield return WalkTo(new Vector3(-3.6f, 0f, 0f), 0.3f, 12f);
            yield return WalkThrough(new Vector3(-17f, 0f, 1.5f), Traversal.TraversalCount + 1, 10f);
            Assert.AreEqual("Room_E", RoomName);
            Assert.IsTrue(G.Socket(Eave).IsDiscovered, "E_01 discovered by being in E");
            if (!comeBack) yield break;
            yield return WalkTo(new Vector3(-14.2f, 0f, 0f), 0.3f, 8f);
            yield return WalkThrough(new Vector3(-2f, 0f, 0f), Traversal.TraversalCount + 1, 10f);
            Assert.AreEqual("Room_A", RoomName);
        }

        /// <summary>From the lift, links A_01 to E_01 and waits for the full bucket and the lift at the top.</summary>
        IEnumerator FillAndRide()
        {
            yield return WalkTo(OnLift, 0.25f, 10f);
            Assert.AreSame(Lift, Motor.GroundSurface, "on the lift");
            yield return ConnectByInput(Hatch, Eave);
            yield return WaitUntil(() => Snow.FallingExits.Contains(Hatch), 1f);
            Assert.IsTrue(Snow.Rules.IsFed(Bucket), "snow falls out of A_01 into the bucket");
            Assert.IsNotNull(Looks.FallEmitter(Hatch));
            Assert.IsTrue(Looks.FallEmitter(Hatch).isPlaying, "flakes pour out of the hatch");
            yield return WaitSeconds(1.5f);
            Assert.That(Snow.Fill(Bucket), Is.InRange(0.3f, 0.7f), "fills at a constant rate (3 s to the mark)");
            Assert.Greater(Looks.SnowHeight(Bucket), 0.1f, "snow visible in the bucket");
            Assert.AreEqual(0.2f, Top, 0.005f, "the lift waits for the mark");
            yield return WaitUntil(() => Snow.IsFull(Bucket), 2.5f);
            Assert.IsTrue(Snow.IsFull(Bucket));
            yield return WaitUntil(() => Lift.IsMoving, 1f);
            yield return WaitUntil(() => !Lift.IsMoving, 5f);
            Assert.AreEqual(2.0f, Top, 1e-3f, "full bucket: the lift on its top stop");
            Assert.AreEqual(2.0f, Motor.FeetPosition.y, 0.03f, "riding at the top");
            Assert.Greater(Looks.BodyDrop(Bucket), NullSpace.Rooms.LevelLayout.BucketDrop - 0.01f, "the bucket hangs lower");
        }

        [UnityTest]
        public IEnumerator MainSolution_LinkEave_BucketFills_LiftRaisesToLedge_Exit()
        {
            yield return Begin();
            yield return VisitEave();
            yield return FillAndRide();
            yield return WalkOntoGoal(); // the EXIT on the ledge: stops as soon as the level completes
            Assert.Greater(Motor.FeetPosition.y, 1.95f, "completed up on the ledge");
        }

        [UnityTest]
        public IEnumerator LedgeOutOfJumpReach_WithoutTheLift()
        {
            yield return Begin();
            yield return WalkTo(new Vector3(2f, 0f, 3.4f), 0.3f, 10f);
            yield return PushAgainst(new Vector3(2f, 0f, 6f), 3f, jump: true);
            Assert.Less(Motor.FeetPosition.y, 1.0f, "a 2.0 m ledge is out of reach from the floor");
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State);
        }

        /// <summary>
        /// The lowered lift is no step onto the ledge either (Issue #69: 1.0 m is what a player surely climbs, not where
        /// climbing stops; 1.4 m was climbed). From four distances on the lowered lift, forward held and a jump asked for
        /// every frame for 3 s: never standing on the ledge, never complete.
        /// </summary>
        [UnityTest]
        public IEnumerator LedgeOutOfJumpReach_FromTheLoweredLift()
        {
            yield return Begin();
            float ledge = Physics.OverlapBox(new Vector3(0f, 1f, 5f), new Vector3(4f, 1f, 0.5f))
                .Where(c => !c.isTrigger && c.name.Contains("Ledge_A")).Select(c => c.bounds.max.y).DefaultIfEmpty(-1f).Max();
            Assert.Greater(ledge, 1f, "found the ledge collider");
            foreach (float z in new[] { 1.9f, 2.6f, 3.2f, 3.7f })
            {
                Motor.Teleport(new Vector3(-2.5f, Top + 0.01f, z), Quaternion.identity);
                yield return WaitSeconds(0.4f);
                Assert.AreSame(Lift, Motor.GroundSurface, $"on the lowered lift at z {z}");
                Camera.SetPitch(0f);
                FaceToward(new Vector3(-2.5f, 0f, 6f));
                Press(m_Keyboard.wKey);
                float highest = 0f, end = RobotTime + 3f;
                while (RobotTime < end)
                {
                    Motor.RequestJump();
                    yield return null;
                    if (Motor.IsGrounded) highest = Mathf.Max(highest, Motor.FeetPosition.y);
                }
                Release(m_Keyboard.wKey);
                yield return WaitSeconds(0.5f);
                Assert.Less(highest, ledge - 0.1f, $"from z {z}: never stood on the {ledge:F1} m ledge (lift top {Top:F1})");
                Assert.AreEqual(PuzzleState.Playing, Puzzle.State, $"from z {z}: not completed");
            }
        }

        [UnityTest]
        public IEnumerator WrongLink_SnowFallsIntoTheStore_NothingHappens()
        {
            yield return Begin();
            yield return VisitStore();
            Assert.IsTrue(G.Socket(Decoy).IsDiscovered);
            yield return VisitEave(comeBack: false);
            yield return ConnectByInput(Eave, Decoy);
            yield return WaitUntil(() => Snow.FallingExits.Contains(Decoy), 1f);
            CollectionAssert.AreEquivalent(new[] { Decoy }, new List<string>(Snow.FallingExits), "snow falls into D (floor hatch → ceiling hatch)");
            yield return WaitSeconds(4f);
            Assert.AreEqual(0f, Snow.Fill(Bucket), "no bucket in D: nothing fills");
            Assert.AreEqual(0.2f, Top, 0.005f, "the lift does not move");
        }

        [UnityTest]
        public IEnumerator SnowCutOff_LiftStaysUp_ThenPullHandleLowersTheRider()
        {
            yield return Begin();
            yield return VisitStore();
            yield return VisitEave();
            yield return FillAndRide();

            // Cut the snow off: A_01 → D_01 replaces the A_01 ↔ E_01 link.
            yield return ConnectByInput(Hatch, Decoy);
            yield return WaitSeconds(0.5f);
            Assert.IsFalse(Snow.FallingExits.Contains(Hatch), "no more snow into A");
            yield return WaitSeconds(1.5f);
            Assert.IsTrue(Snow.IsFull(Bucket), "the snow stays in the bucket");
            Assert.AreEqual(2.0f, Top, 1e-3f, "the lift stays up");

            // Pull the handle from the raised lift: the bucket empties, the lift goes down with the rider.
            yield return WalkTo(new Vector3(-3.35f, 2.0f, 2.75f), 0.15f, 6f);
            Assert.AreSame(Lift, Motor.GroundSurface);
            yield return AimAt(Lever);
            int depth = Puzzle.UndoDepth;
            yield return Tap(m_Keyboard.eKey);
            Assert.AreEqual(0f, Snow.Fill(Bucket), "dumped");
            Assert.AreEqual(1, Snow.DumpCount);
            Assert.AreEqual(1, Looks.DumpCount);
            Assert.AreEqual(depth + 1, Puzzle.UndoDepth, "a dump is an Undo step");
            Camera.SetPitch(0f);
            yield return WaitUntil(() => Lift.IsMoving, 1f);
            Vector3 start = Motor.FeetPosition;
            while (Lift.IsMoving)
            {
                yield return null;
                Assert.IsTrue(Motor.IsGrounded, $"grounded every step down (lift {Lift.Motion.Offset:F3})");
                Assert.AreEqual(Top, Motor.FeetPosition.y, 0.03f);
                Assert.Less(Vector3.ProjectOnPlane(Motor.FeetPosition - start, Vector3.up).magnitude, 0.02f, "no slip");
            }
            Assert.AreEqual(0.2f, Top, 1e-3f, "down on stop 0");
            yield return WaitSeconds(1f);
            Assert.AreEqual(0.2f, Top, 1e-3f, "and stays down (no snow)");

            // Undo the dump: the snow is back, the lift rises again.
            int undos = Puzzle.UndoCount;
            Puzzle.RequestUndo();
            yield return WaitUntil(() => Puzzle.UndoCount > undos && Puzzle.State == PuzzleState.Playing, 3f);
            Assert.IsTrue(Snow.IsFull(Bucket), "Undo: the bucket is full again");
            yield return WaitUntil(() => !Lift.IsMoving && Top > 1.99f, 6f);
            Assert.AreEqual(2.0f, Top, 1e-3f, "Undo: the lift goes back up");
        }

        [UnityTest]
        public IEnumerator PullHandle_OnlyWithSnow_AndReachableFromTheFloor()
        {
            yield return Begin();
            yield return WalkTo(new Vector3(-4.3f, 0f, 1.8f), 0.2f, 10f);
            yield return AimAt(Lever);
            var interaction = Motor.GetComponent<NullSpace.Player.InteractionController>();
            interaction.RefreshTarget();
            Assert.IsNull(interaction.CurrentTarget, "empty bucket: the handle is not offered");
            Snow.RestoreState(new SnowRules.State(new Dictionary<string, float> { [Bucket] = 0.5f }));
            interaction.RefreshTarget();
            Assert.IsInstanceOf<SnowLever>(interaction.CurrentTarget, "half full: the handle under the crosshair is offered");
            yield return Tap(m_Keyboard.eKey);
            Assert.AreEqual(0f, Snow.Fill(Bucket), "pulled from the floor");
            Assert.AreEqual(1, Snow.LeverOf(Bucket).PullCount);
            interaction.RefreshTarget();
            Assert.IsNull(interaction.CurrentTarget, "emptied: not offered any more");
            Camera.SetPitch(0f);
        }

        [UnityTest]
        public IEnumerator Reset_And_Checkpoint_RestoreBucketAndLift()
        {
            yield return Begin();
            Snow.RestoreState(new SnowRules.State(new Dictionary<string, float> { [Bucket] = 1f }));
            yield return WaitUntil(() => !Lift.IsMoving && Top > 1.99f, 6f);
            List<WorldSnapshot.SnowBucketData> saved = Snow.CaptureSaved();
            Assert.AreEqual(1, saved.Count);
            Assert.AreEqual(1f, saved[0].fill);
            List<WorldSnapshot.PlatformData> platforms = PlatformSystem.Find().CaptureSaved();

            int resets = Puzzle.ResetCount;
            Puzzle.RequestReset();
            yield return WaitUntil(() => Puzzle.ResetCount > resets && Puzzle.State == PuzzleState.Playing, 3f);
            yield return WaitSeconds(0.3f);
            Assert.AreEqual(0f, Snow.Fill(Bucket), "Reset: empty bucket");
            Assert.AreEqual(0.2f, Top, 1e-3f, "Reset: lift down");
            Assert.AreEqual(0f, Looks.BodyDrop(Bucket), 0.01f, "bucket hangs up again");

            PlatformSystem.Find().ApplySaved(platforms);
            Snow.ApplySaved(saved);
            yield return WaitSeconds(0.3f);
            Assert.IsTrue(Snow.IsFull(Bucket), "checkpoint: full");
            Assert.AreEqual(2.0f, Top, 1e-3f, "checkpoint: lift up, no motion");
            Assert.IsFalse(PlatformSystem.AnyMoving);
        }

        [UnityTest]
        public IEnumerator Autoplay_MainSolution_Passes()
        {
            yield return LoadAndSettle();
            AutoplayRunner run = LevelAutoplays.Create(SandboxSnowInnSnowAutoplay.Id);
            Assert.IsNotNull(run);
            yield return WaitUntil(() => run.Passed.HasValue, 90f);
            Assert.IsTrue(run.Passed == true, run.FailReason);
        }
    }
}
