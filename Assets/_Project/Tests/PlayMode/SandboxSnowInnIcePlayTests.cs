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
            // From the wood west of the strip straight along the slot: nothing can stop precisely on the ice (§2.4b).
            yield return WalkTo(SandboxSnowInnIceAutoplay.BehindBox, 0.2f);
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

        // ---- integration gaps (W2 + W2p) ----

        /// <summary>
        /// The player glides (no input) from A's check area through A_05 into D. Nothing may brake at groundDeceleration
        /// (40 m/s²) on the generated sill ice, so the glide ends where one uninterrupted glide would. At 20 fps the motor
        /// runs several sub-steps per frame and can be past the wall's centre plane before the door takes it.
        /// </summary>
        [UnityTest]
        public IEnumerator PlayerGlide_AcrossTheSillIce_IsNotBraked([Values(60, 20)] int fps)
        {
            yield return LoadAndSettle();
            Motor.Teleport(new Vector3(0f, 0f, -3f), Quaternion.LookRotation(Vector3.back));
            Traversal.ResetState();
            yield return WaitSeconds(0.3f);
            float capture = Time.captureDeltaTime;
            Time.captureDeltaTime = 1f / fps;
            try
            {
                yield return null;
                int seamless = Traversal.SeamlessPassCount;
                Motor.Place(Motor.transform.position, Motor.transform.rotation, Vector3.back * 4f);
                float last = 4f, worst = 0f, worstZ = 0f, atDoor = 0f;
                float end = RobotTime + 6f;
                while (RobotTime < end)
                {
                    yield return null;
                    float v = Motor.HorizontalSpeed;
                    float rate = (last - v) / Time.deltaTime;
                    if (v > 0f && rate > worst) { worst = rate; worstZ = Motor.FeetPosition.z; }
                    if (atDoor == 0f && Traversal.SeamlessPassCount > seamless) atDoor = v;
                    last = v;
                    if (v == 0f) break;
                }
                Assert.AreEqual(seamless + 1, Traversal.SeamlessPassCount, $"one pass (at {Motor.FeetPosition})");
                Assert.AreEqual("Room_D", RoomName);
                Assert.Less(worst, Motor.Tuning.iceDeceleration + 0.5f, $"braked hard at z {worstZ:F3} (fps {fps})");
                Assert.Greater(atDoor, 2.5f, "speed carried over the sill");
            }
            finally
            {
                Time.captureDeltaTime = capture;
            }
        }

        static IEnumerator Undo()
        {
            int before = Puzzle.UndoCount;
            Puzzle.RequestUndo();
            yield return WaitUntil(() => Puzzle.UndoCount == before + 1, 3f);
            Assert.AreEqual(before + 1, Puzzle.UndoCount);
        }

        [UnityTest]
        public IEnumerator UndoMidSlide_ToARestingPoint_BoxBackAtRest()
        {
            yield return LoadAndSettle();
            Vector3 home = BoxA.transform.position;
            Motor.Teleport(new Vector3(-4.5f, 0f, -2f), Quaternion.identity);
            Assert.IsTrue(Graph.TryConnect("Socket_A_01", "Socket_B_01").Succeeded);
            ScriptedPushOntoIce(BoxA);
            yield return WaitSeconds(0.4f);
            Assert.IsTrue(BoxA.IsSliding);
            yield return Undo();
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Playing, 3f);
            Assert.IsNull(G.PartnerOf("Socket_A_01"), "the CONNECT was undone");
            yield return WaitSeconds(1f);
            Assert.IsFalse(BoxA.IsSliding, "the point was recorded before the push: no slide");
            Assert.Less(Vector3.Distance(home, BoxA.transform.position), 0.02f, "back at rest and staying there");
        }

        [UnityTest]
        public IEnumerator UndoMidSlide_ToASlidingPoint_SlidesOnFromThere_ThroughTheRestoredLink()
        {
            yield return LoadAndSettle();
            Motor.Teleport(new Vector3(-4.5f, 0f, -2f), Quaternion.identity);
            Assert.IsTrue(Graph.TryConnect("Socket_A_01", "Socket_B_01").Succeeded);
            ScriptedPushOntoIce(BoxA);
            yield return WaitSeconds(0.4f);
            Vector3 at = BoxA.transform.position, velocity = BoxA.SlideVelocity;
            Assert.IsTrue(Graph.TryConnect("Socket_A_01", "Socket_C_01").Succeeded); // recorded while the box slides
            yield return WaitSeconds(0.4f);
            Assert.IsTrue(BoxA.IsSliding && X(BoxA) > at.x + 0.5f, "slid on after the re-route");
            Vector3 restored = Vector3.zero, restoredVelocity = Vector3.zero;
            Puzzle.Undone += () => { restored = BoxA.transform.position; restoredVelocity = BoxA.SlideVelocity; };
            yield return Undo();
            Assert.Less(Vector3.Distance(at, restored), 0.01f, "back where the box was at the CONNECT");
            Assert.Less(Vector3.Distance(velocity, restoredVelocity), 1e-4f, "with its slide");
            Assert.AreEqual("Socket_B_01", G.PartnerOf("Socket_A_01"));
            yield return WaitUntil(() => BoxA.Room.RoomId != "Room_A", 8f);
            yield return WaitStopped(BoxA);
            Assert.AreEqual("Room_B", BoxA.Room.RoomId, "the restored link decides");
            Assert.AreEqual(SandboxSnowInnIceAutoplay.PlateStopX, X(BoxA), 0.02f);
        }

        /// <summary>
        /// C reached only through A_03: C_01 is still disarmed for the box (it lies against that wall), so pushing it west does
        /// nothing. Leaving it there costs nothing: following it through A_01 still nudges it.
        /// </summary>
        [UnityTest]
        public IEnumerator BoxInC_ReachedOnlyThroughA03_PushWestIsRefused_A01StillRecoversIt()
        {
            yield return LoadAndSettle();
            yield return SlideBoxIntoC_AndEnterThroughA03();
            yield return PushBoxInC(new Vector3(23.2f, 0f, 14f), Vector3.left, () => false, 1.5f);
            Assert.AreEqual("Room_C", BoxA.Room.RoomId);
            Assert.IsFalse(BoxA.Traversal.IsArmed("Socket_C_01"), "the box never left the doorway");
            Assert.AreEqual(21.5f, X(BoxA), 0.05f, "still against the wall");

            // Back to A through C_02, then in through A_01.
            yield return WalkTo(new Vector3(25.5f, 0f, 12.4f), 0.2f);
            yield return WalkThrough(new Vector3(25.5f, 0f, 8f), Traversal.TraversalCount + 1, 8f);
            yield return WalkTo(new Vector3(-3.5f, 0f, 0f), 0.3f);
            yield return WalkTo(SandboxSnowInnIceAutoplay.BehindBox, 0.2f);
            yield return WalkThrough(new Vector3(8f, 0f, 2.5f), Traversal.TraversalCount + 1, 8f);
            Assert.AreEqual("Room_C", RoomName);
            Assert.AreEqual(1, BoxA.NudgeCount, "the arrival through A_01 moves it off the wall");
        }

        /// <summary>
        /// KNOWN LIMITATION, recorded for the level design (not a wanted rule): pushed sideways along C's west wall, the box
        /// re-arms C_01 only when it is too close to the corner for the player to get behind it, and it is then outside the
        /// A_01 exit box, so nothing nudges it any more. Only Undo / Reset bring it back. Change this test with the sandbox.
        /// </summary>
        [UnityTest]
        public IEnumerator BoxInC_PushedSidewaysAlongTheWall_IsLostUntilReset_KnownLimitation()
        {
            yield return LoadAndSettle();
            yield return SlideBoxIntoC_AndEnterThroughA03();
            yield return PushBoxInC(new Vector3(21.5f, 0f, 12.3f), Vector3.forward,
                () => BoxA.Traversal.IsArmed("Socket_C_01"), 5f);
            Vector3 box = BoxA.transform.position;
            Assert.IsTrue(BoxA.Traversal.IsArmed("Socket_C_01"), $"left the doorway (box {box})");
            float gap = 17f - (box.z + 0.5f);
            Assert.Less(gap, 2f * Motor.Tuning.radius, $"the player does not fit behind it (box {box})");

            // Try anyway: along the north wall into the gap.
            yield return PushBoxInC(new Vector3(23.2f, 0f, 16.5f), Vector3.left, () => false, 2f);
            Assert.Greater(Motor.FeetPosition.x, 21.9f, "cannot get between the box and the wall");
            Assert.Less(Vector3.Distance(box, BoxA.transform.position), 0.1f, "the box is still there");

            // The A_01 arrival does not nudge it either: it is outside the exit box.
            Motor.Teleport(new Vector3(4.5f, 0f, 2.5f), Quaternion.LookRotation(Vector3.right));
            Traversal.ResetState();
            yield return WaitSeconds(0.3f);
            yield return WalkThrough(new Vector3(8f, 0f, 2.5f), Traversal.TraversalCount + 1, 8f);
            Assert.AreEqual("Room_C", RoomName);
            Assert.AreEqual(0, BoxA.NudgeCount, "no nudge");

            int resets = Puzzle.ResetCount;
            Puzzle.RequestReset();
            yield return WaitUntil(() => Puzzle.ResetCount > resets && Puzzle.State == PuzzleState.Playing, 3f);
            Assert.AreEqual("Room_A", BoxA.Room.RoomId, "Reset brings it back");
        }

        IEnumerator SlideBoxIntoC_AndEnterThroughA03()
        {
            Assert.IsTrue(Graph.TryConnect("Socket_A_01", "Socket_C_01").Succeeded);
            ScriptedPushOntoIce(BoxA);
            yield return WaitUntil(() => BoxA.Room.RoomId == "Room_C", 8f);
            yield return WaitStopped(BoxA);
            Assert.AreEqual("Room_C", BoxA.Room.RoomId);
            yield return WalkTo(new Vector3(-3.5f, 0f, 0f), 0.3f);
            yield return WalkTo(new Vector3(-3.5f, 0f, 3.9f), 0.2f);
            yield return WalkThrough(new Vector3(-3.5f, 0f, 8f), Traversal.TraversalCount + 1, 8f);
            Assert.AreEqual("Room_C", RoomName, "through A_03 / C_02");
            Assert.AreEqual(0, BoxA.NudgeCount);
        }

        /// <summary>Walks (along C's free east and south sides) to <paramref name="from"/> and holds W along
        /// <paramref name="dir"/> until <paramref name="done"/> or the time is up.</summary>
        IEnumerator PushBoxInC(Vector3 from, Vector3 dir, System.Func<bool> done, float seconds)
        {
            yield return WalkTo(new Vector3(23.2f, 0f, 12.3f), 0.2f);
            yield return WalkTo(from, 0.12f);
            FaceToward(Motor.FeetPosition + dir * 5f);
            Press(m_Keyboard.wKey);
            yield return WaitUntil(done, seconds);
            Release(m_Keyboard.wKey);
            yield return WaitSeconds(0.4f);
        }

        [UnityTest]
        public IEnumerator Thresholds_AreIce_PlayerRegistry()
        {
            yield return LoadAndSettle();
            // The floor inside A_01's wall thickness (x 6 … 6.25) counts as ice, past the wall's centre plane too.
            Assert.IsTrue(IceSurfaces.IsIceAt(new Vector3(6.06f, 0f, 2.5f), Vector3.up), "inner half of the A_01 sill");
            Assert.IsTrue(IceSurfaces.IsIceAt(new Vector3(6.2f, 0f, 2.5f), Vector3.up), "outer half of the A_01 sill");
            Assert.IsFalse(IceSurfaces.IsIceAt(new Vector3(6.06f, 0f, 3.3f), Vector3.up), "only where the strip meets the door");
            Assert.IsTrue(IceSurfaces.IsIceAt(new Vector3(0f, 0f, -5.06f), Vector3.up), "A_05 sill (player area)");
            Assert.IsTrue(IceSurfaces.IsIceAt(new Vector3(0f, 0f, -10.94f), Vector3.up), "D_01 sill (D side)");
            Assert.IsFalse(IceSurfaces.IsIceAt(new Vector3(-6.06f, 0f, 0f), Vector3.up), "A_02: wood on both sides");
        }
    }
}
