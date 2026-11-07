using System.Collections;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>SYS-12 and Levels_v0.2 §4.8–4.9 in the generated objects sandbox.</summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class ObjectsRotationPlayTests : ObjectsRotationRobotFixture
    {
        protected override string SceneName => "Sandbox_Objects_01";

        public override void TearDown()
        {
            Time.captureDeltaTime = 0f;
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator Trap2_MisalignedBox_RejectsPlus90_FlashesAndToasts_ThenReset()
        {
            yield return RunTrap2();
        }

        [UnityTest]
        public IEnumerator AlignedBox_AnimationHoldsWorldPoseAndPhase_CommitReleasesAndLands()
        {
            yield return LoadAndSettle();
            yield return PlacePlayer(new Vector3(-1.5f, 0f, 14.5f));
            PlaceBox(TrayTarget);
            yield return WaitSeconds(0.2f);
            Vector3 position = Box.transform.position;
            Quaternion orientation = Box.transform.rotation;
            yield return Tap(m_Keyboard.qKey);
            Assert.AreEqual(RotateMode.Preview, Rotation.Mode);
            yield return Tap(m_Keyboard.rKey);
            Assert.AreEqual(RotateMode.Rotating, Rotation.Mode);
            var transaction = RoomR.ActiveTransaction;
            Assert.IsNotNull(transaction);
            CollectionAssert.Contains(transaction.Passengers, Box);
            int samples = 0;
            float biggestAngle = 0f, end = RobotClock.Now + 3f;
            while (Rotation.Mode == RotateMode.Rotating && RobotClock.Now < end)
            {
                Assert.IsTrue(Box.InStasis);
                Assert.IsTrue(Box.Visuals.IsPhased);
                Assert.IsTrue(Box.Visuals.IsTinted);
                AssertBoxPose(position, orientation);
                biggestAngle = Mathf.Max(biggestAngle, Quaternion.Angle(Quaternion.identity, RoomR.transform.rotation));
                samples++;
                yield return null;
            }
            Assert.Greater(samples, 1, "sampled the animation on multiple frames");
            Assert.Greater(biggestAngle, 10f, "shell actually swept past the stationary box");
            Assert.AreEqual(RotationTransactionState.Committed, transaction.State);
            Assert.AreEqual(RotateMode.Idle, Rotation.Mode);
            Assert.IsFalse(Box.InStasis);
            Assert.IsFalse(Box.Visuals.IsPhased);
            Assert.IsFalse(Box.Visuals.IsTinted, "original appearance restored");
            yield return WaitUntil(() => Box.IsGrounded && Plate.IsPressed, 2f);
            Assert.IsTrue(Box.IsGrounded);
            AssertPower(true);
            AssertBoxPose(position, orientation);
        }

        [UnityTest]
        public IEnumerator DisableControllerDuringAnimation_RollsBackAndReleasesBox_ThenReset()
        {
            yield return LoadAndSettle();
            yield return PlacePlayer(new Vector3(-1.5f, 0f, 14.5f));
            PlaceBox(TrayTarget);
            yield return WaitSeconds(0.2f);
            Vector3 boxPosition = Box.transform.position, shellPosition = RoomR.transform.position;
            Quaternion boxRotation = Box.transform.rotation, shellRotation = RoomR.transform.rotation;
            int completed = Rotation.CompletedRotations;
            Time.captureDeltaTime = 1f / 60f;
            yield return Tap(m_Keyboard.qKey);
            yield return Tap(m_Keyboard.rKey);
            var transaction = RoomR.ActiveTransaction;
            Assert.IsNotNull(transaction);
            yield return WaitUntil(() => transaction.Progress > 0.15f, 1f);
            Assert.AreEqual(RotateMode.Rotating, Rotation.Mode);
            Assert.IsTrue(Box.InStasis);
            Assert.Greater(Quaternion.Angle(shellRotation, RoomR.transform.rotation), 5f);
            Rotation.enabled = false;
            try
            {
                Assert.AreEqual(RotationTransactionState.RolledBack, transaction.State);
                Assert.AreEqual(RotateMode.Idle, Rotation.Mode);
                Assert.AreEqual(completed, Rotation.CompletedRotations);
                Assert.IsNull(RoomR.ActiveTransaction);
                Assert.AreEqual(0, RoomR.QuarterTurns);
                Assert.AreEqual(shellPosition, RoomR.transform.position);
                Assert.AreEqual(shellRotation, RoomR.transform.rotation);
                AssertBoxPose(boxPosition, boxRotation);
                Assert.IsFalse(Box.InStasis);
                Assert.IsFalse(Motor.InStasis);
                Assert.IsFalse(Box.Visuals.IsPhased);
                Assert.IsFalse(Box.Visuals.IsTinted);
            }
            finally { Rotation.enabled = true; }
            yield return WaitUntil(() => Box.IsGrounded, 1f);
            Assert.IsTrue(Box.IsGrounded);
            yield return ResetAndAssertInitial();
        }

        [UnityTest]
        public IEnumerator RotatedShell_GroundedBox_DoesNotDriftForTenSeconds()
        {
            yield return LoadAndSettle();
            yield return PlacePlayer(new Vector3(-1.5f, 0f, 14.5f));
            yield return RotateByInput(+1);
            Assert.AreEqual(1, RoomR.QuarterTurns);
            Assert.Greater(Quaternion.Angle(Quaternion.identity, RoomR.transform.rotation), 89f);
            yield return WaitUntil(() => Box.IsGrounded && !Box.InStasis, 2f);
            Assert.IsTrue(Box.IsGrounded, "box settled before measuring drift");
            Assert.IsFalse(Box.InStasis);
            Assert.IsFalse(Box.IsBeingPushed);
            Assert.AreSame(RoomR, Box.Room);

            Vector3 position = Box.transform.position;
            float end = RobotTime + 10f;
            while (RobotTime < end)
            {
                yield return null;
                Assert.IsTrue(Box.IsGrounded, "box stays resting during the observation");
                Assert.IsFalse(Box.InStasis, "stasis must not hide drift");
                Assert.IsFalse(Box.IsBeingPushed);
                Assert.Less(Vector3.Distance(position, Box.transform.position), 1e-4f,
                    $"resting box drifted in a rotated shell: start={position:F7}, now={Box.transform.position:F7}");
            }
        }

        [UnityTest]
        public IEnumerator Preview_TwoFeasibleDirections_DrawTenFixtureOutlines_ThenReset()
        {
            yield return LoadAndSettle();
            yield return PlacePlayer(new Vector3(-1.5f, 0f, 14.5f));
            foreach (int direction in new[] { -1, +1 })
                Assert.AreEqual(RotationRejection.None, RoomRotationTransaction.Check(RoomR, RotationAxis.X,
                    direction, new[] { Rotation.PlayerOccupant() }));
            yield return Tap(m_Keyboard.qKey);
            Assert.AreEqual(RotateMode.Preview, Rotation.Mode);
            Assert.AreEqual(10, Rotation.Preview.FixtureOutlineCount, "(Ridge 1 + Tray 4) x 2 feasible directions");
            Assert.IsFalse(Box.InStasis, "preview alone does not phase the box");
            yield return Tap(m_Keyboard.qKey);
            Assert.AreEqual(0, Rotation.Preview.FixtureOutlineCount, "cancel clears outlines");
            yield return ResetAndAssertInitial();
        }

        [UnityTest]
        public IEnumerator MainSolution_Minus90_PushSouthThenEast_Plus90Twice_ReachGoalByInput()
        {
            yield return RunMainSolution();
        }

        [UnityTest]
        public IEnumerator Alternative_Plus90Twice_PushAt180_Minus90_ReachGoalByInput()
        {
            yield return RunAlternativeSolution();
        }

        [UnityTest]
        public IEnumerator Trap1_DirectPlus90_RealPlayerCannotPushBoxIntoTray_ThenReset()
        {
            yield return RunTrap1();
        }

        [UnityTest]
        public IEnumerator Trap3_PlayerLeavesPoweredTray_WalksIntoOfflineDoorWithoutCrossing_ThenReset()
        {
            yield return RunTrap3();
        }

        [UnityTest]
        public IEnumerator Trap4_At180_OfflineHatchSupportsStandingAndJumpLanding_ThenReset()
        {
            yield return RunTrap4();
        }
    }
}
