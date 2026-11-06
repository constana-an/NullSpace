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
            float biggestAngle = 0f, end = Time.realtimeSinceStartup + 3f;
            while (Rotation.Mode == RotateMode.Rotating && Time.realtimeSinceStartup < end)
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
