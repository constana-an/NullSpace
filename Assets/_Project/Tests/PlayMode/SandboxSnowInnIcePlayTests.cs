using System.Collections;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Ch6 §2 box sliding on ice on <c>Sandbox_SnowInn_Ice_01</c> (contract §2.2 / §2.7): the main solution (slide through
    /// a door and on along the far side's ice onto a plate), the wrong route (C: wooden floor, the box stops at the door
    /// and can be brought back — it then slides back and stops exactly one box length past the ice), a closed door, the
    /// player and another box as obstacles, re-routing and Reset mid-slide, and ROTATE refused while a box slides.
    /// World: A at the origin (ice strip z 2.5, x −1.5 … 6; red door A_01 east), B at x 24, C at (24, 0, 14), D at
    /// (0, 0, −14), rotatable R at (14, 0, −14), exit room E at x −16.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SandboxSnowInnIcePlayTests : LevelRobotFixture
    {
        protected override string SceneName => SandboxSnowInnIceAutoplay.Id;

        static MovableBody BoxA => GameObject.Find("Objects/Box_A").GetComponent<MovableBody>();
        static MovableBody BoxR => GameObject.Find("Objects/Box_R").GetComponent<MovableBody>();
        static float X(MovableBody box) => box.transform.position.x;

        /// <summary>Walks behind Box_A and pushes east until it slides; then lets go.</summary>
        IEnumerator PushBoxOntoIce()
        {
            yield return WalkTo(SandboxSnowInnIceAutoplay.BehindBox, 0.15f);
            FaceToward(new Vector3(6f, 0f, 2.5f));
            Press(m_Keyboard.wKey);
            yield return WaitUntil(() => BoxA.IsSliding, 4f);
            Release(m_Keyboard.wKey);
            Assert.IsTrue(BoxA.IsSliding, "Box_A slides once its footprint is on the ice");
            Assert.AreEqual(3f, BoxA.SlideVelocity.magnitude, 1e-3f, "at the level's slideSpeed");
            Assert.Greater(BoxA.SlideVelocity.x, 0f, "along the push axis (east)");
        }

        /// <summary>Starts Box_A sliding east with a scripted push (the robot can then stand anywhere).</summary>
        static void ScriptedPushOntoIce(MovableBody box)
        {
            for (int i = 0; i < 20 && !box.IsSliding; i++) box.TryPush(Vector3.right, 0.05f);
            Assert.IsTrue(box.IsSliding, "scripted push put the box on the ice");
        }

        static IEnumerator WaitStopped(MovableBody box, float timeout = 8f)
        {
            yield return WaitUntil(() => !box.IsSliding && box.IsGrounded, timeout);
            Assert.IsFalse(box.IsSliding, $"{box.Id} stopped (at {box.transform.position})");
        }

        [UnityTest]
        public IEnumerator MainSolution_SlidesThroughDoor_OnAlongB_OntoPlate_ToExit()
        {
            yield return LoadAndSettle();
            Assert.IsFalse(G.IsPowered("Socket_A_02"), "exit door unpowered at the start");
            yield return ConnectByInput("Socket_A_01", "Socket_B_01");
            yield return PushBoxOntoIce();
            Vector3 player = Motor.FeetPosition;
            yield return WaitUntil(() => BoxA.Room.RoomId == "Room_B" && !BoxA.IsSliding, 8f);
            Assert.AreEqual("Room_B", BoxA.Room.RoomId, "slid through A_01 into B");
            Assert.AreEqual(1, BoxA.Traversal.TraversalCount);
            Assert.IsFalse(BoxA.IsSliding);
            Assert.AreEqual(SandboxSnowInnIceAutoplay.PlateStopX, X(BoxA), 0.02f, "stopped one box length past B's ice (on the plate)");
            Assert.AreEqual(0f, BoxA.transform.position.z, 0.02f, "kept to the slide axis");
            Assert.Less(Vector3.Distance(player, Motor.FeetPosition), 1.5f, "the player let go; the box went on alone");
            yield return WaitUntil(() => G.IsPowered("Socket_A_02"), 2f);
            Assert.IsTrue(G.IsPowered("Socket_A_02") && G.IsPowered("Socket_E_01"), "Plate_B powers the exit door");

            yield return WalkThrough(SandboxSnowInnIceAutoplay.BeyondA02, Traversal.TraversalCount + 1, 12f);
            Assert.AreEqual("Room_E", RoomName);
            yield return WalkOntoGoal();
        }

        [UnityTest]
        public IEnumerator WrongRoute_C_StopsAtTheDoor_NotStuck_PushBack_StopsOneBoxPastTheIce()
        {
            yield return LoadAndSettle();
            yield return ConnectByInput("Socket_A_01", "Socket_C_01");
            yield return PushBoxOntoIce();
            yield return WaitUntil(() => BoxA.Room.RoomId == "Room_C", 6f);
            yield return WaitStopped(BoxA);
            Assert.AreEqual("Room_C", BoxA.Room.RoomId, "slid into C");
            Assert.AreEqual(21.51f, X(BoxA), 0.05f, "C's floor is wood: it stops right at the arrival point");
            yield return WaitSeconds(1f);
            Assert.IsFalse(StuckDetector.Active != null && StuckDetector.Active.IsStuck, "C has a door back: not stuck");

            // The box is flush with C's wall (and C_01 is disarmed for it), so nobody can get behind it. Following it through
            // A_01 nudges it 1 m inward; then walk round it and push it back west through C_01.
            yield return WalkTo(new Vector3(4f, 0f, 2.5f), 0.2f);
            yield return WalkThrough(new Vector3(8f, 0f, 2.5f), Traversal.TraversalCount + 1, 8f);
            Assert.AreEqual("Room_C", RoomName);
            Assert.AreEqual(1, BoxA.NudgeCount, "the player's arrival nudged the box");
            // The nudge itself is exactly the solver's C_arrival -> C_nudge; WalkThrough's last 0.3 s of W may push on.
            Assert.Less(Vector3.Distance(Vector3.right, BoxA.LastNudge), 0.01f, $"1 m inward (was {BoxA.LastNudge})");
            Assert.That(X(BoxA), Is.InRange(22.4f, 23.2f));
            yield return WalkTo(new Vector3(21.9f, 0f, 12.4f), 0.2f);
            yield return WalkTo(new Vector3(24.5f, 0f, 12.4f), 0.2f);
            yield return WalkTo(new Vector3(24.5f, 0f, 14f), 0.1f);
            FaceToward(new Vector3(18f, 0f, 14f));
            Press(m_Keyboard.wKey);
            yield return WaitUntil(() => BoxA.Room.RoomId == "Room_A", 5f);
            Release(m_Keyboard.wKey);
            Assert.AreEqual("Room_A", BoxA.Room.RoomId, "pushed back through C_01 into A");
            Assert.IsTrue(BoxA.IsSliding, "arrived on A's ice: slides on, west (rigid map of the push)");
            Assert.Less(BoxA.SlideVelocity.x, 0f);
            yield return WaitStopped(BoxA);
            Assert.AreEqual(-2f, X(BoxA), 0.01f, "stops when its whole footprint is off the ice: ice edge −1.5 + a box length");
        }

        [UnityTest]
        public IEnumerator ClosedDoor_StopsAtTheMembrane()
        {
            yield return LoadAndSettle();
            Assert.IsNull(G.PartnerOf("Socket_A_01"));
            yield return PushBoxOntoIce();
            yield return WaitStopped(BoxA);
            Assert.AreEqual("Room_A", BoxA.Room.RoomId);
            Assert.AreEqual(0, BoxA.Traversal.TraversalCount);
            Assert.AreEqual(5.5f, X(BoxA), 0.02f, "the closed door A_01 holds it at the room clamp (solver spot A_east_stop)");
        }

        [UnityTest]
        public IEnumerator PlayerInTheSlot_StopsTheBox_BoxDoesNotPushPeople()
        {
            yield return LoadAndSettle();
            Motor.Teleport(new Vector3(2.5f, 0f, 2.5f), Quaternion.LookRotation(Vector3.left));
            yield return WaitSeconds(0.3f);
            Vector3 player = Motor.FeetPosition;
            ScriptedPushOntoIce(BoxA);
            yield return WaitStopped(BoxA);
            Assert.Less(X(BoxA), player.x - 0.6f, "stopped in front of the player");
            Assert.Greater(X(BoxA), player.x - 1.0f, "right in front of the player");
            Assert.Less(Vector3.Distance(player, Motor.FeetPosition), 0.05f, "the box does not push the player");
        }

        [UnityTest]
        public IEnumerator SecondBoxInTheSlot_StopsTheBox_NoMomentumTransfer()
        {
            yield return LoadAndSettle();
            Motor.Teleport(new Vector3(-4.5f, 0f, -2f), Quaternion.identity);
            GameObject copy = Object.Instantiate(BoxA.gameObject, new Vector3(3f, BoxA.transform.position.y, 2.5f), Quaternion.identity);
            copy.name = "Box_Blocker";
            var blocker = copy.GetComponent<MovableBody>();
            yield return WaitSeconds(0.3f);
            Vector3 at = blocker.transform.position;
            ScriptedPushOntoIce(BoxA);
            yield return WaitStopped(BoxA);
            Assert.AreEqual(at.x - 1f, X(BoxA), 0.05f, "stopped against the other box");
            Assert.Less(Vector3.Distance(at, blocker.transform.position), 0.01f, "the other box did not move");
            Assert.IsFalse(blocker.IsSliding);
            Object.Destroy(copy);
        }

        [UnityTest]
        public IEnumerator RerouteMidSlide_GoesWhereTheDoorLeadsWhenItArrives()
        {
            yield return LoadAndSettle();
            yield return ConnectByInput("Socket_A_01", "Socket_B_01");
            Motor.Teleport(new Vector3(-4.5f, 0f, -2f), Quaternion.identity);
            ScriptedPushOntoIce(BoxA);
            yield return WaitSeconds(0.5f);
            Assert.IsTrue(BoxA.IsSliding && BoxA.Room.RoomId == "Room_A");
            ConnectResult result = Graph.TryConnect("Socket_A_01", "Socket_C_01");
            Assert.IsTrue(result.Succeeded, $"re-route accepted ({result.Rejection})");
            Assert.AreEqual("Socket_C_01", G.PartnerOf("Socket_A_01"), "re-routed while the box slides");
            yield return WaitUntil(() => BoxA.Room.RoomId != "Room_A", 6f);
            Assert.AreEqual("Room_C", BoxA.Room.RoomId, "judged by the graph at the moment it reaches the door");
            yield return WaitStopped(BoxA);
        }

        [UnityTest]
        public IEnumerator ResetMidSlide_BoxHome_AtRest()
        {
            yield return LoadAndSettle();
            Vector3 home = BoxA.InitialPosition;
            Motor.Teleport(new Vector3(-4.5f, 0f, -2f), Quaternion.identity);
            ScriptedPushOntoIce(BoxA);
            yield return WaitSeconds(0.4f);
            Assert.IsTrue(BoxA.IsSliding);
            int before = Puzzle.ResetCount;
            Puzzle.RequestReset();
            yield return WaitUntil(() => Puzzle.ResetCount > before && Puzzle.State == PuzzleState.Playing, 3f);
            Assert.IsFalse(BoxA.IsSliding, "Reset clears the slide");
            yield return WaitSeconds(1f);
            Assert.Less(Vector3.Distance(home, BoxA.transform.position), 0.02f, "back home and staying there");
        }

        [UnityTest]
        public IEnumerator RotateWhileABoxSlides_RefusedBodySliding_ThenAllowed()
        {
            yield return LoadAndSettle();
            Motor.Teleport(new Vector3(14f, 0f, -14f), Quaternion.LookRotation(Vector3.forward));
            yield return WaitSeconds(0.4f);
            Assert.AreEqual("Room_R", RoomName);
            for (int i = 0; i < 20 && !BoxR.IsSliding; i++) BoxR.TryPush(Vector3.forward, 0.05f);
            Assert.IsTrue(BoxR.IsSliding, "Box_R slides north on R's ice strip");
            Assert.IsFalse(Rotation.RotateNow(1), "ROTATE refused while a box in the room slides");
            Assert.AreEqual(RotationRejection.BodySliding, Rotation.LastRejection);
            yield return WaitStopped(BoxR);
            Assert.IsTrue(Rotation.RotateNow(1), $"allowed once it stopped ({Rotation.LastRejection})");
            yield return WaitUntil(() => Rotation.Mode == RotateMode.Idle, 5f);
        }

        [UnityTest]
        public IEnumerator BoxSlidingTowardsTheRoom_AlsoRefusesRotate()
        {
            yield return LoadAndSettle();
            Motor.Teleport(new Vector3(14f, 0f, -14f), Quaternion.LookRotation(Vector3.forward));
            GameObject copy = Object.Instantiate(BoxA.gameObject, new Vector3(-1.5f, BoxA.transform.position.y, -14f), Quaternion.identity);
            var box = copy.GetComponent<MovableBody>();
            yield return WaitSeconds(0.4f);
            Assert.AreEqual("Room_R", RoomName);
            ScriptedPushOntoIce(box);
            Assert.AreEqual("Room_D", box.Room.RoomId, "still in D, heading for D_02 -> R_01");
            Assert.IsFalse(Rotation.RotateNow(1));
            Assert.AreEqual(RotationRejection.BodySliding, Rotation.LastRejection);
            Object.Destroy(copy);
        }

        [UnityTest]
        public IEnumerator OffALedge_KeepsHorizontalSpeedInTheAir_StopsWhereItLandsOffIce()
        {
            yield return LoadAndSettle();
            // A 1 m platform in C (wooden floor) with ice on top, x 21.5 ... 23.5.
            GameObject platform = GameObject.CreatePrimitive(PrimitiveType.Cube);
            platform.transform.position = new Vector3(22.5f, 0.5f, 14f);
            platform.transform.localScale = new Vector3(2f, 1f, 2f);
            var ice = new GameObject("IceSurface_Test");
            ice.transform.position = new Vector3(22.5f, 1f, 14f);
            ice.AddComponent<IceSurface>().Configure("Test", new Vector2(2f, 2f));
            Physics.SyncTransforms();
            GameObject copy = Object.Instantiate(BoxA.gameObject, new Vector3(22.2f, 1.51f, 14f), Quaternion.identity);
            var box = copy.GetComponent<MovableBody>();
            yield return WaitSeconds(0.4f);
            Assert.IsTrue(box.IsGrounded && !box.IsSliding, "at rest on the platform: ice alone does not start a slide");
            ScriptedPushOntoIce(box);
            yield return WaitUntil(() => !box.IsGrounded, 3f);
            Assert.IsFalse(box.IsGrounded, "slid off the edge");
            Assert.AreEqual(3f, box.SlideVelocity.x, 1e-3f, "keeps its horizontal speed in the air");
            yield return WaitStopped(box);
            Assert.Less(box.transform.position.y, 0.6f, "on C's floor");
            Assert.That(X(box), Is.InRange(24.8f, 25.9f), "1 m fall (0.45 s) at 3 m/s past the edge, then no sliding on wood");
            Object.Destroy(copy);
            Object.Destroy(ice);
            Object.Destroy(platform);
        }

        [UnityTest]
        public IEnumerator Thresholds_AreIce_PlayerRegistry()
        {
            yield return LoadAndSettle();
            // The floor inside A_01's wall thickness (x 6 … 6.125) counts as ice; just past the wall centre plane it does not.
            Assert.IsTrue(IceSurfaces.IsIceAt(new Vector3(6.06f, 0f, 2.5f), Vector3.up), "A side of the A_01 sill");
            Assert.IsFalse(IceSurfaces.IsIceAt(new Vector3(6.06f, 0f, 3.3f), Vector3.up), "only where the strip meets the door");
            Assert.IsTrue(IceSurfaces.IsIceAt(new Vector3(0f, 0f, -5.06f), Vector3.up), "A_05 sill (player area)");
            Assert.IsTrue(IceSurfaces.IsIceAt(new Vector3(0f, 0f, -10.94f), Vector3.up), "D_01 sill (D side)");
            Assert.IsFalse(IceSurfaces.IsIceAt(new Vector3(-6.06f, 0f, 0f), Vector3.up), "A_02: wood on both sides");
        }
    }
}
