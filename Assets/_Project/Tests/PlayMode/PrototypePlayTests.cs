using System;
using System.Collections;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Prototype_01 (GDD v1.1 §4) played by a "robot player": keyboard input through the Input System for every verb
    /// (W, C, R, Q, Tab, Backspace, Esc, Space), steering by turning the camera like a mouse would.
    /// Main solution (§4.7), the 180° alternative, and every wrong route of §4.8 — each must fail without trapping the
    /// player and come back to the start state with Reset Puzzle.
    ///
    /// Layout: A 6×4×12 at the origin (spawn feet (0,0,−4.5) facing +Z, A_01 north wall z = 6.125, window in the east
    /// wall). B 8 m cube at z = 20 (pivot (0,4,20); B_01 south wall z = 15.875; B_02 ceiling hatch centred z = 22.75,
    /// u = South). C 8×4×8 at x = 9 (C_01 east wall x = 13.125, window west, EXIT pad at (9,0,0)).
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class PrototypePlayTests : InputTestFixture
    {
        const string SceneName = "Prototype_01";
        const float PosTolerance = 0.05f;
        static readonly Vector3 SpawnFeet = new Vector3(0f, 0f, -4.5f);
        static readonly Vector3 C01Center = new Vector3(13.125f, 1.1f, 0f);

        Keyboard m_Keyboard;
        Mouse m_Mouse;
        RotationComfort m_SavedComfort;

        public override void Setup()
        {
            base.Setup();
            m_Keyboard = InputSystem.AddDevice<Keyboard>();
            m_Mouse = InputSystem.AddDevice<Mouse>();
            m_SavedComfort = ComfortSettings.Rotation;
            ComfortSettings.Rotation = RotationComfort.Fast;
        }

        public override void TearDown()
        {
            // Issue #42: silence any live AutoplayRunners so destroying them or unloading
            // the scene cannot log a FAIL error that the test runner blames on the next test.
            foreach (AutoplayRunner runner in Object.FindObjectsByType<AutoplayRunner>(FindObjectsSortMode.None))
            {
                runner.Abandon();
                Object.DestroyImmediate(runner.gameObject);
            }

            GamePause.Resume();
            ComfortSettings.Rotation = m_SavedComfort;
            base.TearDown();
        }

        static PlayerMotor Motor => Object.FindAnyObjectByType<PlayerMotor>();
        static PlayerCamera Camera => Motor.GetComponentInChildren<PlayerCamera>();
        static RoomGraphManager Graph => Object.FindAnyObjectByType<RoomGraphManager>();
        static DoorTraversalController Traversal => Object.FindAnyObjectByType<DoorTraversalController>();
        static ConnectController Connect => Object.FindAnyObjectByType<ConnectController>();
        static RoomRotationController Rotation => Object.FindAnyObjectByType<RoomRotationController>();
        static PuzzleDirector Puzzle => Object.FindAnyObjectByType<PuzzleDirector>();
        static HUDController Hud => Object.FindAnyObjectByType<HUDController>();
        static RoomShell RoomB => Graph.RoomOf("Socket_B_02");

        // ---------------------------------------------------------------- robot helpers

        IEnumerator LoadAndSettle()
        {
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
            yield return WaitSeconds(0.3f);
            Assert.IsTrue(Motor.IsGrounded, "Player should start grounded");
        }

        static IEnumerator WaitSeconds(float seconds)
        {
            float end = RobotClock.Now + seconds;
            while (RobotClock.Now < end) yield return null;
        }

        static IEnumerator WaitUntil(Func<bool> condition, float timeout)
        {
            float end = RobotClock.Now + timeout;
            while (!condition() && RobotClock.Now < end) yield return null;
        }

        IEnumerator Tap(ButtonControl key)
        {
            Press(key);
            yield return null;
            Release(key);
            yield return null;
        }

        /// <summary>Yaws the body (as a mouse would) so it faces the horizontal direction to <paramref name="point"/>.</summary>
        static void FaceToward(Vector3 point)
        {
            PlayerMotor motor = Motor;
            Vector3 to = Vector3.ProjectOnPlane(point - motor.FeetPosition, motor.Up);
            if (to.sqrMagnitude < 1e-6f) return;
            Camera.AddLookDegrees(new Vector2(Vector3.SignedAngle(motor.transform.forward, to, motor.Up), 0f));
        }

        /// <summary>Puts the crosshair on <paramref name="point"/> (yaw and pitch).</summary>
        static IEnumerator AimAt(Vector3 point)
        {
            FaceToward(point);
            yield return null;
            PlayerCamera cam = Camera;
            Vector3 d = point - cam.transform.position;
            float horizontal = Vector3.ProjectOnPlane(d, Motor.Up).magnitude;
            cam.SetPitch(-Mathf.Atan2(Vector3.Dot(d, Motor.Up), horizontal) * Mathf.Rad2Deg);
            yield return null;
        }

        /// <summary>Holds W, steering toward <paramref name="target"/>, until the feet are within <paramref name="tolerance"/>.</summary>
        IEnumerator WalkTo(Vector3 target, float tolerance = 0.35f, float timeout = 8f)
        {
            Camera.SetPitch(0f);
            Press(m_Keyboard.wKey);
            float end = RobotClock.Now + timeout;
            while (RobotClock.Now < end)
            {
                Vector3 to = Vector3.ProjectOnPlane(target - Motor.FeetPosition, Motor.Up);
                if (to.magnitude < tolerance) break;
                FaceToward(target);
                yield return null;
            }
            Release(m_Keyboard.wKey);
            yield return WaitSeconds(0.4f);
            Assert.Less(Vector3.ProjectOnPlane(target - Motor.FeetPosition, Motor.Up).magnitude, tolerance + 0.4f,
                $"reached {target} (at {Motor.FeetPosition})");
        }

        /// <summary>Holds W toward <paramref name="target"/> until <paramref name="count"/> traversals have happened.</summary>
        IEnumerator WalkThrough(Vector3 target, int count, float timeout = 8f)
        {
            Camera.SetPitch(0f);
            Press(m_Keyboard.wKey);
            float end = RobotClock.Now + timeout;
            while (Traversal.TraversalCount < count && RobotClock.Now < end)
            {
                if (!Traversal.IsTransitioning) FaceToward(target);
                yield return null;
            }
            yield return WaitSeconds(0.3f); // a few steps out of the doorway
            Release(m_Keyboard.wKey);
            yield return WaitSeconds(0.5f);
            Assert.AreEqual(count, Traversal.TraversalCount, $"went through a door toward {target}");
        }

        string RoomName => Graph.PlayerRoom != null ? Graph.PlayerRoom.RoomId : "(none)";

        /// <summary>A → B through A_01, the way a player would.</summary>
        IEnumerator EnterB()
        {
            yield return WalkThrough(new Vector3(0f, 0f, 8f), Traversal.TraversalCount + 1);
            Assert.AreEqual("Room_B", RoomName);
        }

        IEnumerator ConnectByInput(string source, string target)
        {
            yield return AimAt(Graph.FrameOf(source).Center);
            yield return Tap(m_Keyboard.cKey);
            Assert.AreEqual(ConnectMode.SelectSource, Connect.Mode);
            Assert.AreEqual(source, Connect.AimedSocket, "crosshair on the source");
            yield return Tap(m_Keyboard.rKey);
            Assert.AreEqual(ConnectMode.SelectTarget, Connect.Mode);
            for (int i = 0; i < Connect.Targets.Count && Connect.Target != target; i++) yield return Tap(m_Keyboard.dKey);
            Assert.AreEqual(target, Connect.Target);
            yield return Tap(m_Keyboard.rKey);
            Assert.AreEqual(ConnectMode.Idle, Connect.Mode);
            Assert.AreEqual(target, Graph.Graph.PartnerOf(source), $"{source} linked to {target}");
            Camera.SetPitch(0f);
        }

        IEnumerator RotateByInput(int direction)
        {
            Camera.SetPitch(0f);
            yield return Tap(m_Keyboard.qKey);
            Assert.AreEqual(RotateMode.Preview, Rotation.Mode, $"preview opened ({Rotation.LastRejection})");
            if (Rotation.Direction != direction) yield return Tap(m_Keyboard.dKey);
            Assert.AreEqual(direction, Rotation.Direction);
            int before = Rotation.CompletedRotations;
            yield return Tap(m_Keyboard.rKey);
            yield return WaitUntil(() => Rotation.Mode == RotateMode.Idle, 4f);
            Assert.AreEqual(before + 1, Rotation.CompletedRotations, "rotation committed");
            yield return WaitSeconds(0.3f);
        }

        IEnumerator WalkOntoGoalAndComplete()
        {
            Vector3 goal = Puzzle.Goals[0].transform.position;
            Camera.SetPitch(0f);
            Press(m_Keyboard.wKey);
            float end = RobotClock.Now + 6f;
            while (Puzzle.State == PuzzleState.Playing && RobotClock.Now < end)
            {
                FaceToward(goal);
                yield return null;
            }
            Release(m_Keyboard.wKey);
            Assert.AreNotEqual(PuzzleState.Playing, Puzzle.State, "stepping on the EXIT pad completes the puzzle");
            yield return WaitUntil(() => Puzzle.IsComplete, 4f);
            Assert.IsTrue(Puzzle.IsComplete, "PROTOTYPE COMPLETE");
            Assert.IsTrue(Object.FindAnyObjectByType<GameMenuView>().CompleteScreenVisible);
        }

        IEnumerator ResetByKey()
        {
            int before = Puzzle.ResetCount;
            Press(m_Keyboard.backspaceKey); // the reset key must be held (PlayerInputController.ResetHoldSeconds)
            yield return WaitUntil(() => Puzzle.ResetPending || Puzzle.State != PuzzleState.Playing,
                PlayerInputController.ResetHoldSeconds + 1f);
            Release(m_Keyboard.backspaceKey);
            yield return WaitUntil(() => Puzzle.ResetCount > before && Puzzle.State == PuzzleState.Playing, 3f);
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State);
            yield return WaitSeconds(0.3f);
        }

        /// <summary>v1.1 §4.6 + §4.10 "Reset Puzzle": B at 0°, initial links and discovery, player at spawn.</summary>
        static void AssertStartState()
        {
            RoomGraph g = Graph.Graph;
            Assert.AreEqual(0, RoomB.QuarterTurns, "B back at 0°");
            Assert.AreEqual(Quaternion.identity, RoomB.transform.rotation, "B shell unrotated");
            Assert.AreEqual(new Vector3(0f, 0f, 20f), RoomB.transform.position, "B shell in its cell");
            Assert.AreEqual("Socket_B_01", g.PartnerOf("Socket_A_01"), "A_01 <-> B_01");
            Assert.IsTrue(g.IsSealed("Socket_B_02"));
            Assert.IsTrue(g.IsSealed("Socket_C_01"));
            Assert.IsTrue(Graph.IsMembraneSolid("Socket_B_02") && Graph.IsMembraneSolid("Socket_C_01"), "sealed membranes solid");
            Assert.IsFalse(Graph.IsMembraneSolid("Socket_A_01"), "A_01 open");
            Assert.IsFalse(g.Socket("Socket_C_01").IsDiscovered, "discovery reset");
            Assert.IsFalse(g.Socket("Socket_B_02").IsDiscovered);
            Assert.IsTrue(g.Socket("Socket_A_01").IsDiscovered, "A_01 known again (standing in A)");

            PlayerMotor motor = Motor;
            Assert.AreEqual(SpawnFeet.x, motor.FeetPosition.x, PosTolerance);
            Assert.AreEqual(SpawnFeet.y, motor.FeetPosition.y, PosTolerance);
            Assert.AreEqual(SpawnFeet.z, motor.FeetPosition.z, PosTolerance);
            Assert.Greater(Vector3.Dot(motor.transform.forward, Vector3.forward), 0.999f, "facing north");
            Assert.AreEqual(Vector3.down, motor.GetComponent<PlayerGravity>().Down);
            Assert.AreEqual(0f, Camera.Pitch, 0.01f);
            Assert.IsFalse(motor.InStasis);
            Assert.IsTrue(motor.IsGrounded);
            Assert.AreEqual(RotateMode.Idle, Rotation.Mode);
            Assert.AreEqual(ConnectMode.Idle, Connect.Mode);
        }

        /// <summary>Not stuck: W moves the player.</summary>
        IEnumerator AssertCanMove()
        {
            Camera.SetPitch(0f);
            Vector3 start = Motor.FeetPosition;
            Press(m_Keyboard.wKey);
            yield return WaitSeconds(0.4f);
            Release(m_Keyboard.wKey);
            Assert.Greater((Motor.FeetPosition - start).magnitude, 0.3f, "player can still move");
            yield return WaitSeconds(0.3f);
        }

        // ---------------------------------------------------------------- §4.7 main solution

        [UnityTest]
        public IEnumerator MainSolution_ByInput_CompletesThePuzzle_ThenPlayAgainRestoresTheStart()
        {
            yield return LoadAndSettle();
            RoomGraph g = Graph.Graph;
            Assert.IsTrue(g.Socket("Socket_A_01").IsDiscovered, "§4.6: A_01 known at the start");
            Assert.IsFalse(g.Socket("Socket_C_01").IsDiscovered);
            StringAssert.Contains("MOVE", Hud.TutorialText, "step 1: move hint");

            // Spawn faces A_01, whose open film shows the void toward B: that is not "seeing" B_01.
            yield return WaitSeconds(0.6f);
            Assert.IsFalse(g.Socket("Socket_B_01").IsDiscovered, "no discovery through an open doorway");

            // Step 2: look at C_01 through the window.
            yield return WalkTo(new Vector3(1.8f, 0f, -0.8f));
            yield return AimAt(C01Center);
            yield return WaitSeconds(0.5f);
            Assert.IsTrue(g.Socket("Socket_C_01").IsDiscovered, "C_01 discovered through the window");
            StringAssert.Contains("SCAN", Hud.TutorialText, "window hint: scan");
            yield return Tap(m_Keyboard.tabKey);
            yield return WaitSeconds(0.3f);
            var scanner = Object.FindAnyObjectByType<ScannerView>();
            Assert.IsTrue(scanner.IsVisible);
            StringAssert.Contains("C-1", scanner.Text);
            StringAssert.Contains("SEALED", scanner.Text);
            Assert.AreEqual("", Hud.TutorialText, "scan hint gone once used");
            yield return Tap(m_Keyboard.tabKey);

            // Step 3: A → B (upright wall to upright wall: compatible, rigid mapping).
            yield return EnterB();
            Assert.IsTrue(Traversal.LastResult.Compatible);
            Assert.Greater(Vector3.Dot(Motor.transform.forward, Vector3.forward), 0.95f, "facing north into B");

            // Steps 4–5: onto the band, CONNECT the ceiling door to C_01.
            yield return WalkTo(new Vector3(0f, 0f, 20.5f));
            yield return ConnectByInput("Socket_B_02", "Socket_C_01");
            Assert.IsFalse(Graph.IsMembraneSolid("Socket_B_02"), "B_02 open (Peach film)");

            // Step 6: ROTATE +90° (ceiling rolls north). World and player stay put.
            Vector3 feet = Motor.FeetPosition;
            yield return RotateByInput(+1);
            Assert.AreEqual(DoorClass.LowWall, Graph.FrameOf("Socket_B_02").Class, "B_02 at the foot of the north wall");
            Assert.AreEqual(DoorClass.CeilingHatch, Graph.FrameOf("Socket_B_01").Class, "way back now in the ceiling");
            Assert.Less((Motor.FeetPosition - feet).magnitude, PosTolerance, "player did not move");
            Assert.IsTrue(Motor.IsGrounded, "still standing on the (same) floor plane");

            // Step 7: B → C, upright and compatible; arrive facing west.
            yield return WalkThrough(new Vector3(0f, 0f, 27f), 2);
            Assert.AreEqual("Room_C", RoomName);
            Assert.IsTrue(Traversal.LastResult.Compatible);

            // Step 8: EXIT pad.
            yield return WalkOntoGoalAndComplete();
            Assert.AreEqual(1, Puzzle.Rotations);
            Assert.AreEqual(1, Puzzle.Connects);
            Assert.AreEqual(SpatialCue.Complete, Object.FindAnyObjectByType<SpatialFeedbackAudio>().LastCue);
            StringAssert.Contains("ROTATIONS 1", Object.FindAnyObjectByType<GameMenuView>().StatsText);
            Assert.AreEqual(Vector2.zero, Motor.MoveInput, "input frozen on the completion screen");

            // Play again (Space on the completion screen).
            int resets = Puzzle.ResetCount;
            yield return Tap(m_Keyboard.spaceKey);
            yield return WaitUntil(() => Puzzle.ResetCount > resets && Puzzle.State == PuzzleState.Playing, 3f);
            yield return WaitSeconds(0.3f);
            AssertStartState();
            Assert.IsFalse(Object.FindAnyObjectByType<GameMenuView>().CompleteScreenVisible);
            yield return AssertCanMove();
        }

        // ---------------------------------------------------------------- §4.7 alternative

        [UnityTest]
        public IEnumerator Alternative_TwoTurnsTo180_DropThroughFloorHatchIntoC()
        {
            yield return LoadAndSettle();
            Graph.Graph.Discover("Socket_C_01"); // as if seen through the window
            yield return EnterB();
            yield return WalkTo(new Vector3(0f, 0f, 20.5f));
            yield return ConnectByInput("Socket_B_02", "Socket_C_01");
            yield return RotateByInput(+1);
            yield return RotateByInput(+1);
            Assert.AreEqual(DoorClass.FloorHatch, Graph.FrameOf("Socket_B_02").Class, "180°: B_02 is a floor hatch near the south wall");

            // Walk onto it: fall, come out of C_01 upright (floor hatch → wall: incompatible, speed capped at 8 m/s).
            Camera.SetPitch(0f);
            Press(m_Keyboard.wKey);
            float end = RobotClock.Now + 5f;
            while (Traversal.TraversalCount < 2 && RobotClock.Now < end)
            {
                if (!Traversal.IsTransitioning) FaceToward(new Vector3(0f, 0f, 17.25f));
                yield return null;
            }
            Release(m_Keyboard.wKey);
            Assert.AreEqual(2, Traversal.TraversalCount);
            Assert.IsFalse(Traversal.LastResult.Compatible);
            Assert.LessOrEqual(Motor.Velocity.magnitude, 8.01f);
            yield return WaitSeconds(0.6f);
            Assert.AreEqual("Room_C", RoomName);

            yield return WalkOntoGoalAndComplete();
            Assert.AreEqual(2, Puzzle.Rotations);
            yield return ResetByKey();
            AssertStartState();
        }

        // ---------------------------------------------------------------- §4.8 wrong routes

        [UnityTest]
        public IEnumerator Trap1_WrongDirection_DoorGoesHigh_HatchLeadsBackToA_RecoverableAndResettable()
        {
            LogAssert.ignoreFailingMessages = true;
            yield return LoadAndSettle();
            Graph.Graph.Discover("Socket_C_01");
            yield return EnterB();
            yield return WalkTo(new Vector3(0f, 0f, 20f));
            yield return ConnectByInput("Socket_B_02", "Socket_C_01");
            yield return RotateByInput(-1);

            DoorFrame b02 = Graph.FrameOf("Socket_B_02");
            Assert.AreEqual(DoorClass.HighWall, b02.Class, "−90°: B_02 high on the south wall");
            Assert.AreEqual(5.65f, b02.Threshold, 0.01f, "out of jumping reach (≤ 1 m)");
            Assert.AreEqual(DoorClass.FloorHatch, Graph.FrameOf("Socket_B_01").Class, "the entrance is now a floor hatch");

            // Try to reach the high door: walk and jump against the south wall. Nothing happens.
            int traversals = Traversal.TraversalCount;
            Camera.SetPitch(0f);
            FaceToward(new Vector3(0f, 0f, 10f));
            Press(m_Keyboard.wKey);
            for (int i = 0; i < 4; i++)
            {
                yield return Tap(m_Keyboard.spaceKey);
                yield return WaitSeconds(0.45f);
            }
            Release(m_Keyboard.wKey);
            yield return WaitSeconds(0.5f);
            Assert.AreEqual(traversals, Traversal.TraversalCount, "the 5.65 m door cannot be reached");
            Assert.AreEqual("Room_B", RoomName);

            // Second-layer bait: the "new" hatch is B_01, still linked to A_01. Dropping in leads back to A.
            yield return WalkThrough(new Vector3(0f, 0f, 22.9f), traversals + 1);
            Assert.AreEqual("Room_A", RoomName, "back where you started");
            Assert.AreEqual(DoorCategory.Wall, Traversal.LastResult.ExitCategory, "walked out of A_01");

            // Recovery: A_01 again (arrive standing on the B_01 hatch), off the hatch, two turns forward to +90°.
            yield return WalkThrough(new Vector3(0f, 0f, 8f), traversals + 2);
            Assert.AreEqual("Room_B", RoomName);
            Assert.AreEqual(DoorCategory.Floor, Traversal.LastResult.ExitCategory, "rising out of the floor hatch");
            yield return WalkTo(new Vector3(0f, 0f, 20f));
            yield return RotateByInput(+1);
            yield return RotateByInput(+1);
            Assert.AreEqual(1, RoomB.QuarterTurns, "+90° reached from −90°");
            yield return WalkThrough(new Vector3(0f, 0f, 27f), traversals + 3);
            Assert.AreEqual("Room_C", RoomName);
            yield return WalkOntoGoalAndComplete();

            yield return ResetByKey();
            AssertStartState();
        }

        [UnityTest]
        public IEnumerator Trap2_LinkingTheFixedEntranceToC_IsRefused()
        {
            yield return LoadAndSettle();
            Graph.Graph.Discover("Socket_C_01");
            yield return EnterB();
            yield return WalkTo(new Vector3(0f, 0f, 20f));

            // B_01 as the source: refused with the Fixed text (icon + words).
            yield return AimAt(Graph.FrameOf("Socket_B_01").Center);
            yield return Tap(m_Keyboard.cKey);
            Assert.AreEqual("Socket_B_01", Connect.AimedSocket);
            yield return Tap(m_Keyboard.rKey);
            Assert.AreEqual(ConnectMode.SelectSource, Connect.Mode, "still choosing a source");
            Assert.AreEqual("FIXED DOOR: CANNOT BE RECONFIGURED", Hud.ToastText);
            Assert.AreEqual("Socket_A_01", Graph.Graph.PartnerOf("Socket_B_01"), "graph unchanged");
            Assert.IsTrue(Graph.Graph.IsSealed("Socket_C_01"));
            yield return Tap(m_Keyboard.cKey);

            // And B_01 is never offered as a target either.
            yield return AimAt(Graph.FrameOf("Socket_B_02").Center);
            yield return Tap(m_Keyboard.cKey);
            yield return Tap(m_Keyboard.rKey);
            CollectionAssert.AreEqual(new[] { "Socket_C_01" }, Connect.Targets, "only red, discovered doors");
            yield return Tap(m_Keyboard.cKey);
            Assert.AreEqual(ConnectMode.Idle, Connect.Mode);

            yield return AssertCanMove();
            yield return ResetByKey();
            AssertStartState();
        }

        [UnityTest]
        public IEnumerator Trap3_RotateWithoutLinking_HitsTheSealedFilm_ThenLinkingAfterwardsAlsoSolves()
        {
            yield return LoadAndSettle();
            Graph.Graph.Discover("Socket_C_01");
            yield return EnterB();
            yield return WalkTo(new Vector3(0f, 0f, 20f));
            yield return RotateByInput(+1);
            Assert.AreEqual(DoorClass.LowWall, Graph.FrameOf("Socket_B_02").Class);

            // Walk into the sealed door: blocked by the grey film, no traversal.
            int traversals = Traversal.TraversalCount;
            Camera.SetPitch(0f);
            FaceToward(new Vector3(0f, 0f, 30f));
            Press(m_Keyboard.wKey);
            yield return WaitSeconds(2.5f);
            Release(m_Keyboard.wKey);
            yield return WaitSeconds(0.3f);
            Assert.AreEqual(traversals, Traversal.TraversalCount, "sealed door is a wall");
            Assert.AreEqual("Room_B", RoomName);
            Assert.Less(Motor.FeetPosition.z, 24.2f, "stopped at the film");
            yield return Tap(m_Keyboard.tabKey);
            yield return WaitSeconds(0.3f);
            StringAssert.Contains("B-2   RED   WALL", Object.FindAnyObjectByType<ScannerView>().Text);
            StringAssert.Contains("SEALED", Object.FindAnyObjectByType<ScannerView>().Text);
            yield return Tap(m_Keyboard.tabKey);

            // GDD 3.7: order does not matter — link now, after rotating, and the same door works.
            yield return WalkTo(new Vector3(0f, 0f, 20f));
            yield return ConnectByInput("Socket_B_02", "Socket_C_01");
            yield return WalkThrough(new Vector3(0f, 0f, 27f), traversals + 1);
            Assert.AreEqual("Room_C", RoomName);
            yield return WalkOntoGoalAndComplete();

            yield return ResetByKey();
            AssertStartState();
        }

        [UnityTest]
        public IEnumerator Trap4_RotatingOutsideTheBand_IsRefusedWithBandFlashAndText()
        {
            yield return LoadAndSettle();
            yield return EnterB();
            yield return WalkTo(new Vector3(0f, 0f, 23.3f));
            yield return Tap(m_Keyboard.qKey);
            Assert.AreEqual(RotateMode.Idle, Rotation.Mode);
            Assert.AreEqual(RotationRejection.OutsideSafetyBand, Rotation.LastRejection);
            Assert.AreEqual("MOVE CLOSER TO THE AXIS", Hud.ToastText);
            Assert.IsTrue(Rotation.IsBandFlashing);
            Assert.AreEqual(0, RoomB.QuarterTurns);
            yield return AssertCanMove();
            yield return ResetByKey();
            AssertStartState();
        }

        // ---------------------------------------------------------------- Reset Puzzle / pause menu

        [UnityTest]
        public IEnumerator PauseMenu_StopsTime_AndItsResetRestoresRotationLinksAndSpawn()
        {
            LogAssert.ignoreFailingMessages = true; // Esc in InputTestFixture: UI Toolkit provider noise
            yield return LoadAndSettle();
            Graph.Graph.Discover("Socket_C_01");
            yield return EnterB();
            yield return WalkTo(new Vector3(0f, 0f, 20f));
            yield return ConnectByInput("Socket_B_02", "Socket_C_01");
            yield return RotateByInput(+1);

            yield return Tap(m_Keyboard.escapeKey);
            Assert.IsTrue(GamePause.IsPaused);
            Assert.AreEqual(0f, Time.timeScale);
            var menu = Object.FindAnyObjectByType<GameMenuView>();
            Assert.IsTrue(menu.PauseMenuVisible);
            Vector3 feet = Motor.FeetPosition;
            Press(m_Keyboard.wKey);
            yield return WaitSeconds(0.3f);
            Release(m_Keyboard.wKey);
            Assert.Less((Motor.FeetPosition - feet).magnitude, 0.01f, "nothing moves while paused");

            menu.ChooseReset(); // the RESET PUZZLE button
            Assert.IsFalse(GamePause.IsPaused);
            yield return WaitUntil(() => Puzzle.ResetCount == 1 && Puzzle.State == PuzzleState.Playing, 3f);
            yield return WaitSeconds(0.3f);
            AssertStartState();
            yield return AssertCanMove();
        }

        [UnityTest]
        public IEnumerator Reset_RequestedMidRotation_WaitsForTheTurnToFinish()
        {
            yield return LoadAndSettle();
            yield return EnterB();
            yield return WalkTo(new Vector3(0f, 0f, 20f));
            Assert.IsTrue(Rotation.RotateNow(+1));
            yield return null;
            Assert.AreEqual(RotateMode.Rotating, Rotation.Mode);
            Puzzle.RequestReset();
            yield return null;
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State, "deferred while turning");
            yield return WaitUntil(() => Puzzle.ResetCount == 1 && Puzzle.State == PuzzleState.Playing, 4f);
            yield return WaitSeconds(0.3f);
            AssertStartState();
        }

        // ---------------------------------------------------------------- build autoplay

        [UnityTest]
        public IEnumerator Autoplay_PlaysTheMainSolutionAndPasses()
        {
            yield return LoadAndSettle();
            var autoplay = new GameObject("Autoplay").AddComponent<PrototypeAutoplay>();
            yield return WaitUntil(() => autoplay.Passed.HasValue, 90f);
            Assert.IsTrue(autoplay.Passed == true, $"autoplay failed: {autoplay.FailReason}");
        }
    }
}
