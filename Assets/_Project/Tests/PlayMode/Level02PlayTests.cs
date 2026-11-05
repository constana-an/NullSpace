using System.Collections;
using NullSpace.Core;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Level 02 THE ROTATION (Levels_v0.2 §2). A 6×4×8 at the origin (spawn (0,0,−2), A_01 north z = 4.125);
    /// R 8 m cube at z = 16 (pivot (0,4,16), axis X; R_01 south wall, R_02 ceiling hatch centred z = 18.75, up South,
    /// Fixed, already linked to X_01); X 8×4×8 at (14,0,16). Abilities: scan + rotate.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class Level02PlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_02_Rotation";
        static readonly Vector3 SpawnFeet = new Vector3(0f, 0f, -2f);
        static RoomShell RoomR => Graph.RoomOf("Socket_R_02");

        static void AssertStartState()
        {
            Assert.AreEqual(0, RoomR.QuarterTurns, "R back at 0°");
            Assert.AreEqual(Quaternion.identity, RoomR.transform.rotation);
            Assert.AreEqual(new Vector3(0f, 0f, 16f), RoomR.transform.position);
            Assert.AreEqual("Socket_R_01", G.PartnerOf("Socket_A_01"));
            Assert.AreEqual("Socket_X_01", G.PartnerOf("Socket_R_02"));
            Assert.AreEqual(DoorClass.CeilingHatch, Graph.FrameOf("Socket_R_02").Class);
            Assert.AreEqual("Room_A", RoomName);
            AssertAtSpawn(SpawnFeet, Vector3.forward);
        }

        IEnumerator EnterR()
        {
            yield return WalkThrough(new Vector3(0f, 0f, 13f), Traversal.TraversalCount + 1);
            Assert.AreEqual("Room_R", RoomName);
        }

        [UnityTest]
        public IEnumerator MainSolution_ByInput_RotatePlus90_ThroughR02_ToExit_ThenFadesIntoLevel03()
        {
            yield return LoadAndSettle();
            AssertStartState();
            StringAssert.DoesNotContain("ROTATE", Hud.TutorialText, "no rotate hint before the chamber");

            yield return EnterR();
            yield return WaitSeconds(0.2f);
            StringAssert.Contains("ROTATE", Hud.TutorialText, "§2.6 step 2: rotate hint on entering R");
            yield return AssertLocked(m_Keyboard.cKey, PlayerVerb.Connect);

            yield return WalkTo(new Vector3(0f, 0f, 16f));
            Vector3 feet = Motor.FeetPosition;
            yield return RotateByInput(+1);
            Assert.AreEqual("", Hud.TutorialText, "rotate hint gone once used");
            StringAssert.Contains("rotate level=Level_02_Rotation room=Room_R dir=+90 comfort=Fast turns=1 result=ok", Log.LastLine);
            Assert.AreEqual(DoorClass.LowWall, Graph.FrameOf("Socket_R_02").Class, "§2.4: +90° puts R_02 at the foot of the north wall");
            Assert.AreEqual(0.15f, Graph.FrameOf("Socket_R_02").Threshold, 0.02f);
            Assert.AreEqual(DoorClass.CeilingHatch, Graph.FrameOf("Socket_R_01").Class);
            Assert.Less((Motor.FeetPosition - feet).magnitude, PosTolerance, "the room turned, not the player");

            yield return WalkThrough(new Vector3(0f, 0f, 22f), 2);
            Assert.AreEqual("Room_X", RoomName);
            Assert.IsTrue(Traversal.LastResult.Compatible);

            yield return WalkOntoGoal();
            Assert.AreEqual(1, Puzzle.Rotations);
            yield return ExpectAdvanceTo("Level_03_Connection");
            GameProgress.Reload();
            Assert.IsTrue(GameProgress.Current.IsCompleted("Level_02_Rotation"));
            Assert.AreEqual("Level_03_Connection", GameProgress.Current.CurrentLevel);
        }

        [UnityTest]
        public IEnumerator Alternative_TwoTurnsTo180_DropThroughR02IntoX_ThenReset()
        {
            yield return LoadAndSettle();
            yield return EnterR();
            yield return WalkTo(new Vector3(0f, 0f, 16f));
            yield return RotateByInput(+1);
            yield return RotateByInput(+1);
            Assert.AreEqual(DoorClass.FloorHatch, Graph.FrameOf("Socket_R_02").Class, "180°: R_02 is a floor hatch near the south wall");

            int before = Traversal.TraversalCount;
            Camera.SetPitch(0f);
            Press(m_Keyboard.wKey);
            float end = Time.realtimeSinceStartup + 5f;
            while (Traversal.TraversalCount == before && Time.realtimeSinceStartup < end)
            {
                if (!Traversal.IsTransitioning) FaceToward(new Vector3(0f, 0f, 13.25f));
                yield return null;
            }
            Release(m_Keyboard.wKey);
            Assert.AreEqual(before + 1, Traversal.TraversalCount);
            Assert.IsFalse(Traversal.LastResult.Compatible, "floor hatch -> wall: gravity first");
            StringAssert.Contains("compatible=false", Log.LastLine);
            yield return WaitSeconds(0.6f);
            Assert.AreEqual("Room_X", RoomName);
            yield return AssertCanMove();

            yield return ResetByKey();
            AssertStartState();
        }

        [UnityTest]
        public IEnumerator Trap_WrongDirectionMinus90_DoorGoesHigh_HatchLeadsBackToA_RecoverableAndResettable()
        {
            LogAssert.ignoreFailingMessages = true;
            yield return LoadAndSettle();
            yield return EnterR();
            yield return WalkTo(new Vector3(0f, 0f, 16f));
            yield return RotateByInput(-1);
            DoorFrame r02 = Graph.FrameOf("Socket_R_02");
            Assert.AreEqual(DoorClass.HighWall, r02.Class, "−90°: R_02 high on the south wall");
            Assert.AreEqual(5.65f, r02.Threshold, 0.01f);
            Assert.AreEqual(DoorClass.FloorHatch, Graph.FrameOf("Socket_R_01").Class, "the entrance is now a floor hatch near north");

            // Jumping at the high door does nothing.
            yield return PushAgainst(new Vector3(0f, 0f, 6f), 2f, jump: true);
            Assert.AreEqual("Room_R", RoomName);

            // The hatch is R_01: drop in, walk out of A_01 into A.
            int t = Traversal.TraversalCount;
            yield return WalkThrough(new Vector3(0f, 0f, 18.9f), t + 1);
            Assert.AreEqual("Room_A", RoomName, "back where you started");

            // Recovery: A_01 again (rise out of the R_01 hatch), off the hatch, two turns forward to +90°, out to X.
            yield return WalkThrough(new Vector3(0f, 0f, 6f), t + 2);
            Assert.AreEqual("Room_R", RoomName);
            yield return WalkTo(new Vector3(0f, 0f, 16f));
            yield return RotateByInput(+1);
            yield return RotateByInput(+1);
            Assert.AreEqual(1, RoomR.QuarterTurns, "+90° reached from −90°");
            yield return WalkThrough(new Vector3(0f, 0f, 22f), t + 3);
            Assert.AreEqual("Room_X", RoomName, "recovered: in the exit room");

            yield return ResetByKey();
            AssertStartState();
        }

        [UnityTest]
        public IEnumerator RotatingOutsideTheBand_IsRefused_LoggedWithReason_ThenReset()
        {
            yield return LoadAndSettle();
            yield return EnterR();
            yield return WalkTo(new Vector3(0f, 0f, 19.3f));
            yield return Tap(m_Keyboard.qKey);
            Assert.AreEqual(RotateMode.Idle, Rotation.Mode);
            Assert.AreEqual(RotationRejection.OutsideSafetyBand, Rotation.LastRejection);
            Assert.AreEqual("MOVE CLOSER TO THE AXIS", Hud.ToastText);
            Assert.IsTrue(Rotation.IsBandFlashing);
            StringAssert.Contains("result=rejected reason=OutsideSafetyBand", Log.LastLine);
            Assert.AreEqual(0, RoomR.QuarterTurns);
            yield return AssertCanMove();
            yield return ResetByKey();
            AssertStartState();
        }
    }
}
