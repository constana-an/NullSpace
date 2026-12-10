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
    /// a door and on along the far side's ice onto a plate), the wrong route (C: a slot with ice; every push brings the box back), a closed door, the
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
            // A 1 m platform in E (plain floor, no fixtures) with ice on top, x -18.5 ... -16.5.
            GameObject platform = GameObject.CreatePrimitive(PrimitiveType.Cube);
            platform.transform.position = new Vector3(-17.5f, 0.5f, 0f);
            platform.transform.localScale = new Vector3(2f, 1f, 2f);
            var ice = new GameObject("IceSurface_Test");
            ice.transform.position = new Vector3(-17.5f, 1f, 0f);
            ice.AddComponent<IceSurface>().Configure("Test", new Vector2(2f, 2f));
            Physics.SyncTransforms();
            GameObject copy = Object.Instantiate(BoxA.gameObject, new Vector3(-17.8f, 1.51f, 0f), Quaternion.identity);
            var box = copy.GetComponent<MovableBody>();
            yield return WaitSeconds(0.4f);
            Assert.IsTrue(box.IsGrounded && !box.IsSliding, "at rest on the platform: ice alone does not start a slide");
            ScriptedPushOntoIce(box);
            yield return WaitUntil(() => !box.IsGrounded, 3f);
            Assert.IsFalse(box.IsGrounded, "slid off the edge");
            Assert.AreEqual(3f, box.SlideVelocity.x, 1e-3f, "keeps its horizontal speed in the air");
            yield return WaitStopped(box);
            Assert.Less(box.transform.position.y, 0.6f, "on E's floor");
            Assert.That(X(box), Is.InRange(-15.2f, -14.1f), "1 m fall (0.45 s) at 3 m/s past the edge, then no sliding on wood");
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
        public IEnumerator PlayerGlide_AcrossTheSillIce_IsNotBraked([Values(60, 30, 20)] int fps)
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

        /// <summary>
        /// Ice on one side only: D is iced up to D_02 (so its sill is ice), R's floor at R_01 is plain. A glide east from
        /// D through D_02 into R is braked at groundDeceleration as soon as the feet are off the ice, the same at every
        /// frame rate.
        /// </summary>
        [UnityTest]
        public IEnumerator PlayerGlide_FromIceOntoPlainFloor_BrakesAtGroundRate([Values(60, 30, 20)] int fps)
        {
            yield return LoadAndSettle();
            Motor.Teleport(new Vector3(0f, 0f, -14f), Quaternion.LookRotation(Vector3.right));
            Traversal.ResetState();
            yield return WaitSeconds(0.3f);
            Assert.AreEqual("Room_D", RoomName);
            float capture = Time.captureDeltaTime;
            Time.captureDeltaTime = 1f / fps;
            try
            {
                yield return null;
                int seamless = Traversal.SeamlessPassCount;
                Motor.Place(Motor.transform.position, Motor.transform.rotation, Vector3.right * 6f);
                float last = 6f, atDoor = 0f, worstInR = 0f;
                float end = RobotTime + 6f;
                while (RobotTime < end)
                {
                    yield return null;
                    float v = Motor.HorizontalSpeed;
                    if (atDoor == 0f && Traversal.SeamlessPassCount > seamless) atDoor = v;
                    else if (atDoor > 0f && last > 0f) worstInR = Mathf.Max(worstInR, (last - v) / Time.deltaTime);
                    last = v;
                    if (v == 0f) break;
                }
                Assert.AreEqual(seamless + 1, Traversal.SeamlessPassCount, $"one pass (at {Motor.FeetPosition})");
                Assert.AreEqual("Room_R", RoomName, $"at {Motor.FeetPosition}");
                // 3 m of D's ice at iceDeceleration: sqrt(36 - 2 * 1.5 * 3) = 5.2 m/s; a ground brake would leave nothing.
                Assert.Greater(atDoor, 4.5f, "the glide on D's ice and sill is not braked");
                Assert.Greater(worstInR, Motor.Tuning.groundDeceleration * 0.75f, $"braked at the ground rate in R (fps {fps})");
                float past = Motor.FeetPosition.x - 11f; // R_01's centre plane
                float glide = atDoor * atDoor / (2f * Motor.Tuning.groundDeceleration);
                Assert.Less(past, glide + 0.6f, $"stopped one ground stop past the door, not a glide ({past:F2} m, fps {fps})");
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

        // ---- the wrong route C (slot + ice, contract §2.2 sandbox fix 2026-11-28) ----
        // C (24, 0, 14): a 1.2 m slot on the door's line (walls 0.25 m, the player steps over them) with ice on it
        // (x 22 ... 23.5), a cap at x 25.5 with a 0.9 m gap (the player passes, the box does not) and low posts beside the
        // doorway pocket. The pocket in front of C_01 is not iced, so a box held there can be pushed sideways. C_02 is
        // PlayerOnly. Every push the player can make in C keeps the box recoverable (Tools/LevelSolver/ch6_room_pushes.py).

        static readonly Vector3 CGapEast = new Vector3(26.4f, 0f, 14f);
        const float CSlotStopX = 24f, CCapStopX = 25f, CPocketX = 21.5f;

        IEnumerator SlideBoxIntoC(bool byHand)
        {
            if (byHand)
            {
                yield return ConnectByInput("Socket_A_01", "Socket_C_01");
                yield return PushBoxOntoIce();
            }
            else
            {
                Assert.IsTrue(Graph.TryConnect("Socket_A_01", "Socket_C_01").Succeeded);
                ScriptedPushOntoIce(BoxA);
            }
            yield return WaitUntil(() => BoxA.Room.RoomId == "Room_C", 8f);
            yield return WaitStopped(BoxA);
            Assert.AreEqual("Room_C", BoxA.Room.RoomId);
            Assert.AreEqual(CSlotStopX, X(BoxA), 0.02f, "slid along C's slot to the end of its ice");
            Assert.AreEqual(14f, BoxA.transform.position.z, 0.11f, "on the door's line");
        }

        IEnumerator EnterCThroughA03()
        {
            yield return WalkTo(new Vector3(-3.5f, 0f, 0f), 0.3f);
            yield return WalkTo(new Vector3(-3.5f, 0f, 3.9f), 0.2f);
            yield return WalkThrough(new Vector3(-3.5f, 0f, 8f), Traversal.TraversalCount + 1, 8f);
            Assert.AreEqual("Room_C", RoomName, "through A_03 / C_02");
            yield return WalkTo(new Vector3(25.5f, 0f, 12.2f), 0.3f);
        }

        /// <summary>Through A_01 into the doorway pocket, then out of it north over its low post (the box is east of us).</summary>
        IEnumerator EnterCThroughA01()
        {
            yield return WalkTo(SandboxSnowInnIceAutoplay.BehindBox, 0.2f);
            yield return WalkThrough(new Vector3(8f, 0f, 2.5f), Traversal.TraversalCount + 1, 8f);
            Assert.AreEqual("Room_C", RoomName, "through A_01 / C_01");
            Assert.AreEqual(0, BoxA.NudgeCount, "the box is far from the doorway: nothing to nudge");
            yield return WalkTo(new Vector3(21.6f, 0f, 14f), 0.15f); // the pocket is not iced
            yield return WalkTo(new Vector3(21.6f, 0f, 16.2f), 0.3f);
            yield return WalkTo(new Vector3(26.4f, 0f, 16.2f), 0.3f);
        }

        /// <summary>Into the cap's gap from the east and push west: the box slides back to the end of the ice, in front of C_01
        /// (the doorway pocket is not iced).</summary>
        IEnumerator SlideBackToThePocket()
        {
            yield return WalkTo(CGapEast, 0.12f);
            FaceToward(new Vector3(18f, 0f, Motor.FeetPosition.z));
            Press(m_Keyboard.wKey);
            yield return WaitUntil(() => BoxA.IsSliding, 6f);
            Release(m_Keyboard.wKey);
            Assert.IsTrue(BoxA.IsSliding, "pushed onto the ice, it slides");
            yield return WaitStopped(BoxA);
            Assert.AreEqual("Room_C", BoxA.Room.RoomId);
            Assert.AreEqual(CPocketX, X(BoxA), 0.02f, $"stopped at the end of the ice, in front of C_01 ({BoxA.transform.position})");
        }

        /// <summary>A push by hand from the slot (along world z <paramref name="z"/>) sends the pocket's box out through C_01 and on
        /// along A's strip to its west stop; the player stays in C.</summary>
        IEnumerator PushOutThroughC01(float z)
        {
            // From the slot east of the ice (the robot cannot stop on ice), walking west onto it and into the box.
            yield return WalkTo(new Vector3(Mathf.Max(Motor.FeetPosition.x, 24.2f), 0f, 12.2f), 0.3f);
            yield return WalkTo(new Vector3(24.2f, 0f, 12.2f), 0.3f);
            yield return WalkTo(new Vector3(24.2f, 0f, z), 0.12f);
            FaceToward(new Vector3(18f, 0f, z));
            Press(m_Keyboard.wKey);
            yield return WaitUntil(() => BoxA.Room.RoomId != "Room_C", 6f);
            Release(m_Keyboard.wKey); // the player must not follow it through C_01
            Assert.AreEqual("Room_A", BoxA.Room.RoomId, $"pushed out through C_01 (box at {BoxA.transform.position})");
            yield return WaitStopped(BoxA);
            Assert.AreEqual(-2f, X(BoxA), 0.02f, "and on along A's strip to its west stop");
            yield return WaitSeconds(0.3f);
            Assert.AreEqual("Room_C", RoomName);
        }

        IEnumerator PushBackWestFromTheGap()
        {
            yield return SlideBackToThePocket();
            yield return PushOutThroughC01(14f);
        }

        /// <summary>From A's west stop: back to A through C_02 / A_03, then the main solution (connect B, slide onto the plate).</summary>
        IEnumerator BackToTheMainSolution()
        {
            yield return WalkTo(new Vector3(Mathf.Max(Motor.FeetPosition.x, 24.2f), 0f, 16.2f), 0.3f);
            yield return WalkTo(new Vector3(26.4f, 0f, 16.2f), 0.3f);
            yield return WalkTo(new Vector3(25.5f, 0f, 11.6f), 0.2f);
            yield return WalkThrough(new Vector3(25.5f, 0f, 8f), Traversal.TraversalCount + 1, 8f);
            Assert.AreEqual("Room_A", RoomName);
            yield return ConnectByInput("Socket_A_01", "Socket_B_01");
            yield return PushBoxOntoIce();
            yield return WaitUntil(() => BoxA.Room.RoomId == "Room_B" && !BoxA.IsSliding, 8f);
            Assert.AreEqual(SandboxSnowInnIceAutoplay.PlateStopX, X(BoxA), 0.02f, "on Plate_B");
            yield return WaitUntil(() => G.IsPowered("Socket_A_02"), 2f);
            Assert.IsTrue(G.IsPowered("Socket_A_02"), "the main solution goes on from here");
        }

        [UnityTest]
        public IEnumerator C_FollowedThroughA01_PushedBackFromTheSlotEnd_ThenMainSolution()
        {
            yield return LoadAndSettle();
            yield return SlideBoxIntoC(byHand: true);
            yield return WaitSeconds(1f);
            Assert.IsFalse(StuckDetector.Active != null && StuckDetector.Active.IsStuck);
            yield return EnterCThroughA01();
            yield return PushBackWestFromTheGap();
            yield return BackToTheMainSolution();
        }

        [UnityTest]
        public IEnumerator C_OnlyThroughA03_PushedBack_ThenMainSolution()
        {
            yield return LoadAndSettle();
            Assert.AreNotEqual(PassBlock.None, BoxA.Traversal.PassBlockAt("Socket_A_03"), "boxes never come in through C_02");
            yield return SlideBoxIntoC(byHand: false);
            yield return EnterCThroughA03();
            yield return PushBackWestFromTheGap();
            yield return BackToTheMainSolution();
        }

        /// <summary>From on top of a slot wall (the only place beside the box): it moves 0.1 m at most and stays on the line.</summary>
        [UnityTest, Exhaustive] // 43 s (audit 2026-12-08)
        public IEnumerator C_PushedNorthOrSouthToTheEnd_StaysInTheSlot_PushedBack_ThenMainSolution([Values(1f, -1f)] float north)
        {
            yield return LoadAndSettle();
            yield return SlideBoxIntoC(byHand: false);
            yield return EnterCThroughA03();
            if (north < 0f)
            {
                yield return WalkTo(new Vector3(26.4f, 0f, 16.2f), 0.3f);
                yield return WalkTo(new Vector3(24f, 0f, 16.2f), 0.3f);
            }
            yield return WalkTo(new Vector3(24f, 0f, 14f - north * 0.87f), 0.12f);
            FaceToward(new Vector3(24f, 0f, 14f + north * 6f));
            Press(m_Keyboard.wKey);
            yield return WaitSeconds(1.5f);
            Release(m_Keyboard.wKey);
            yield return WaitSeconds(0.4f);
            Vector3 box = BoxA.transform.position;
            Assert.AreEqual("Room_C", BoxA.Room.RoomId);
            Assert.That(north * (box.z - 14f), Is.InRange(-0.11f, 0.11f), $"held by the slot ({box})");
            Assert.AreEqual(CSlotStopX, box.x, 0.02f);
            yield return WalkTo(new Vector3(26.4f, 0f, Motor.FeetPosition.z), 0.3f);
            yield return PushBackWestFromTheGap();
            yield return BackToTheMainSolution();
        }

        [UnityTest, Exhaustive] // 30 s (audit 2026-12-08)
        public IEnumerator C_PushedEastToTheCap_PushedBackThroughTheGap_ThenMainSolution()
        {
            yield return LoadAndSettle();
            yield return SlideBoxIntoC(byHand: false);
            yield return EnterCThroughA03();
            yield return WalkTo(new Vector3(21.6f, 0f, 12.2f), 0.3f);
            yield return WalkTo(new Vector3(21.6f, 0f, 14f), 0.15f); // into the doorway pocket (not iced), west of the box
            FaceToward(new Vector3(30f, 0f, 14f));
            Press(m_Keyboard.wKey);
            yield return WaitUntil(() => X(BoxA) > CCapStopX - 0.01f, 5f);
            yield return WaitSeconds(0.5f);
            Release(m_Keyboard.wKey);
            yield return WaitSeconds(0.4f);
            Assert.AreEqual(CCapStopX, X(BoxA), 0.02f, "stopped by the cap: it does not leave the slot");
            Assert.AreEqual("Room_C", BoxA.Room.RoomId);
            yield return WalkTo(new Vector3(Motor.FeetPosition.x, 0f, 16.2f), 0.3f);
            yield return WalkTo(new Vector3(26.4f, 0f, 16.2f), 0.3f);
            yield return PushBackWestFromTheGap();
            yield return BackToTheMainSolution();
        }

        /// <summary>
        /// The old dead end (the box pushed into C's north-west corner) is gone: from the pocket the box is pushed north as
        /// far as it goes and the pocket's posts hold it on the door's span, short of the corner; from there it still goes
        /// out through C_01 and the main solution goes on.
        /// </summary>
        [UnityTest]
        public IEnumerator C_PushedTowardTheNorthWestCorner_HeldByThePocket_PushedBackToA_ThenMainSolution()
        {
            yield return LoadAndSettle();
            yield return SlideBoxIntoC(byHand: false);
            yield return EnterCThroughA03();
            yield return SlideBackToThePocket();
            yield return WalkTo(new Vector3(26.4f, 0f, 12.2f), 0.3f);
            yield return WalkTo(new Vector3(CPocketX, 0f, 12.2f), 0.3f);
            yield return WalkTo(new Vector3(CPocketX, 0f, 13.1f), 0.12f);
            FaceToward(new Vector3(CPocketX, 0f, 20f));
            Press(m_Keyboard.wKey); // north, toward the corner (a push west would take it out through C_01)
            yield return WaitSeconds(2.5f);
            Release(m_Keyboard.wKey);
            yield return WaitSeconds(0.4f);
            Vector3 box = BoxA.transform.position;
            Assert.AreEqual("Room_C", BoxA.Room.RoomId);
            Assert.LessOrEqual(box.z, 14.61f, $"the pocket's north post holds it on the door's span ({box})");
            Assert.GreaterOrEqual(box.x, CPocketX - 0.01f, "the doorway clamp holds it off the wall");
            Assert.IsFalse(StuckDetector.Active != null && StuckDetector.Active.IsStuck);
            // The pocket is not iced, so the box can be pushed back south onto the door's line from its north side.
            yield return WalkTo(new Vector3(CPocketX, 0f, 12.2f), 0.3f);
            yield return WalkTo(new Vector3(26.4f, 0f, 12.2f), 0.3f);
            yield return WalkTo(new Vector3(26.4f, 0f, 16.2f), 0.3f);
            yield return WalkTo(new Vector3(CPocketX, 0f, 16.2f), 0.3f);
            yield return WalkTo(new Vector3(CPocketX, 0f, 15.65f), 0.12f);
            FaceToward(new Vector3(CPocketX, 0f, 10f));
            Press(m_Keyboard.wKey);
            yield return WaitUntil(() => BoxA.transform.position.z < 14.03f, 4f);
            Release(m_Keyboard.wKey);
            yield return WaitSeconds(0.3f);
            Assert.AreEqual(14f, BoxA.transform.position.z, 0.06f, "recentred on the door's line");
            Assert.IsFalse(BoxA.IsSliding, "the pocket is not iced");
            yield return WalkTo(new Vector3(CPocketX, 0f, 16.2f), 0.3f); // around the north side, not across the box
            yield return WalkTo(new Vector3(26.4f, 0f, 16.2f), 0.3f);
            yield return PushOutThroughC01(14f);
            yield return BackToTheMainSolution();
        }

        /// <summary>Undo after the box has slid into C takes the level back to before the CONNECT A_01 → C_01.</summary>
        [UnityTest]
        public IEnumerator C_UndoAfterTheSlide_BackToBeforeTheConnect_ThenMainSolution()
        {
            yield return LoadAndSettle();
            Vector3 home = BoxA.transform.position;
            yield return SlideBoxIntoC(byHand: true);
            yield return Undo();
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Playing, 3f);
            Assert.IsNull(G.PartnerOf("Socket_A_01"), "the CONNECT was undone");
            yield return WaitSeconds(0.5f);
            Assert.AreEqual("Room_A", BoxA.Room.RoomId);
            Assert.IsFalse(BoxA.IsSliding);
            Assert.Less(Vector3.Distance(home, BoxA.transform.position), 0.02f, "Box_A back at its start");
            Assert.AreEqual("Room_A", RoomName);
            yield return ConnectByInput("Socket_A_01", "Socket_B_01");
            yield return PushBoxOntoIce();
            yield return WaitUntil(() => BoxA.Room.RoomId == "Room_B" && !BoxA.IsSliding, 8f);
            Assert.AreEqual(SandboxSnowInnIceAutoplay.PlateStopX, X(BoxA), 0.02f, "on Plate_B");
        }

        /// <summary>
        /// The solver's sure push: a box held in the doorway pocket against its north wall (C_01 was closed) is pushed out
        /// from the slot, the player 0.35 m off the box's middle.
        /// </summary>
        [UnityTest]
        public IEnumerator C_BoxInThePocketOffCentre_PushedFromTheSlot_GoesOut()
        {
            yield return LoadAndSettle();
            Assert.IsTrue(Graph.TryConnect("Socket_A_01", "Socket_C_01").Succeeded);
            RoomShell roomC = Graph.RoomOf("Socket_C_01");
            BoxA.PlaceSaved(new Vector3(21.5f, BoxA.transform.position.y, 14.6f), Quaternion.identity, roomC);
            yield return WaitSeconds(0.3f);
            Assert.AreEqual(14.6f, BoxA.transform.position.z, 0.01f, "against the pocket's north wall");
            yield return EnterCThroughA03();
            yield return WalkTo(new Vector3(24.2f, 0f, 12.2f), 0.3f); // east of the ice: walk west onto it and into the box
            yield return WalkTo(new Vector3(24.2f, 0f, 14.2f), 0.12f);
            FaceToward(new Vector3(18f, 0f, Motor.FeetPosition.z));
            Press(m_Keyboard.wKey);
            yield return WaitUntil(() => BoxA.Room.RoomId != "Room_C" || BoxA.IsSliding, 5f);
            Release(m_Keyboard.wKey);
            yield return WaitUntil(() => BoxA.Room.RoomId == "Room_A", 5f);
            Assert.AreEqual("Room_A", BoxA.Room.RoomId, $"out through C_01 (box at {BoxA.transform.position})");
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
