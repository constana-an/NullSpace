using System;
using System.Collections;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>Levels_v0.2 §5.4–5.7 and SYS-20–23/25/26 in the generated Level 05.</summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class Level05PlayTests : LevelRobotFixture
    {
        const string Floor = "Socket_T_02", Ceiling = "Socket_T_03", Side = "Socket_P_02";
        const float Skin = 0.01f;
        const float LedgeEdge = 1.8f;
        static readonly Vector3 HatchFeet = new Vector3(0f, 0f, 12f);
        protected override string SceneName => "Level_05_Recursion";

        // Focused system tests skip E/P sightseeing. Only arrange position/discovery; movement, gravity,
        // connection validation, traversal and landing still run on the shipped components and scene geometry.
        IEnumerator StandOnSealedHatch()
        {
            yield return LoadAndSettle();
            Assert.IsTrue(G.IsSealed(Floor));
            G.DiscoverRoom("Room_P");
            Motor.Teleport(HatchFeet, Quaternion.identity);
            Traversal.ResetState();
            yield return WaitSeconds(0.2f);
            Assert.IsTrue(Motor.IsGrounded, "standing on the sealed T_02");
            Assert.AreEqual("Room_T", RoomName);
            Assert.IsTrue(G.Socket(Floor).IsDiscovered && G.Socket(Ceiling).IsDiscovered);
        }

        IEnumerator StartLoop()
        {
            yield return StandOnSealedHatch();
            yield return ConnectByInput(Floor, Ceiling);
            Assert.IsFalse(Graph.IsMembraneSolid(Floor));
        }

        static void AssertSeamlessState()
        {
            Assert.AreEqual(TraversalState.Idle, Traversal.State);
            Assert.IsFalse(Traversal.IsTransitioning);
            Assert.AreEqual(0f, Traversal.FadeAlpha, "no black frame in the self-loop");
            Assert.IsFalse(Motor.InStasis);
            Assert.LessOrEqual(-Motor.Velocity.y, 20.05f, "terminal fall speed across each crossing");
        }

        static IEnumerator ObserveLoops(int loops)
        {
            int seamless = Traversal.SeamlessCount, traversals = Traversal.TraversalCount;
            float end = RobotTime + 25f;
            do
            {
                AssertSeamlessState();
                yield return null;
            } while (Traversal.SeamlessCount < seamless + loops && RobotTime < end);
            AssertSeamlessState();
            Assert.GreaterOrEqual(Traversal.SeamlessCount - seamless, loops, "seamless crossings before timeout");
            Assert.AreEqual(Traversal.SeamlessCount - seamless, Traversal.TraversalCount - traversals,
                "every crossing in the shaft is seamless");
            Assert.IsTrue(Traversal.LastTraversalSeamless);
            Assert.IsTrue(Traversal.LastResult.Compatible);
        }

        // Same aim window and controller steps as Level05Autoplay.ReconnectInFall. Waiting is in seconds,
        // and SelectTarget can remain open across an arbitrary number of seamless crossings.
        static IEnumerator SelectFloorSource(bool falling)
        {
            if (falling)
            {
                yield return WaitUntil(() => Motor.Velocity.y < -15f
                    && Motor.FeetPosition.y > 2f && Motor.FeetPosition.y < 8f, 8f);
                Assert.Less(Motor.Velocity.y, -15f);
                Assert.That(Motor.FeetPosition.y, Is.InRange(2f, 8f));
            }
            Camera.SetPitch(85f);
            Assert.IsTrue(Connect.Enter(), "CONNECT can open in the shaft");
            yield return WaitUntil(() => Connect.AimedSocket == Floor, 3f);
            Assert.AreEqual(Floor, Connect.AimedSocket, "floor hatch under the crosshair");
            Connect.Confirm();
            Assert.AreEqual(ConnectMode.SelectTarget, Connect.Mode);
            Assert.AreEqual(Floor, Connect.Source);
        }

        static void ConfirmSideTarget()
        {
            Assert.IsTrue(Connect.SelectTarget(Side), "P_02 was discovered");
            Connect.Confirm();
            Assert.IsTrue(Connect.LastResult.Succeeded);
            Assert.AreEqual(ConnectMode.Idle, Connect.Mode);
            Assert.AreEqual(Side, G.PartnerOf(Floor));
            Assert.IsTrue(G.IsSealed(Ceiling));
            Camera.SetPitch(0f);
        }

        static IEnumerator ExpectNextSideExit()
        {
            int before = Traversal.TraversalCount, seamless = Traversal.SeamlessCount;
            string source = null, target = null;
            Action<string, string, TraversalResult> crossed = (a, b, _) => { source = a; target = b; };
            Traversal.Traversed += crossed;
            try
            {
                yield return WaitUntil(() => Traversal.TraversalCount > before, 5f);
                Assert.AreEqual(before + 1, Traversal.TraversalCount, "very next traversal after relinking");
                Assert.AreEqual(seamless, Traversal.SeamlessCount, "no extra self-loop before P");
                Assert.AreEqual(Floor, source);
                Assert.AreEqual(Side, target);
                Assert.IsFalse(Traversal.LastTraversalSeamless);
                Assert.IsFalse(Traversal.LastResult.Compatible);
                Assert.AreEqual(DoorCategory.Wall, Traversal.LastResult.ExitCategory);
            }
            finally { Traversal.Traversed -= crossed; }
        }

        static void AssertLaunch(float speed, float tolerance)
        {
            Vector3 velocity = Traversal.LastResult.Velocity;
            Assert.AreEqual(speed, Vector3.ProjectOnPlane(velocity, Vector3.up).magnitude, tolerance,
                $"P_02 launch velocity {velocity}");
            Assert.AreEqual(speed, velocity.x, tolerance, "launch east");
            Assert.AreEqual(0f, velocity.y, Skin);
            Assert.AreEqual(0f, velocity.z, Skin);
        }

        static IEnumerator ExpectLanding(bool platform)
        {
            yield return WaitUntil(() => Motor.IsGrounded, 5f);
            Assert.IsTrue(Motor.IsGrounded, "landed before timeout");
            Assert.AreEqual("Room_P", Graph.FindRoomContaining(Motor.transform.position)?.RoomId);
            AssertLanding(Graph.RoomOf(Side).transform.InverseTransformPoint(Motor.FeetPosition), platform);
        }

        static void AssertLanding(Vector3 feet, bool platform)
        {
            Assert.AreEqual(platform ? 3f : 0f, feet.y, 3f * Skin, $"landed feet in P: {feet}");
            Assert.Less(Mathf.Abs(feet.z), 0.1f, "stayed on the launch axis");
            if (platform)
                Assert.Greater(feet.x, LedgeEdge, "on Ledge_P_01");
            else
                Assert.Less(feet.x, LedgeEdge - Motor.Tuning.radius + Skin, "in the pit beside the ledge");
        }

        static IEnumerator RequestResetAndAssertInitial()
        {
            int before = Puzzle.ResetCount;
            Puzzle.RequestReset();
            yield return WaitUntil(() => Puzzle.ResetCount > before && Puzzle.State == PuzzleState.Playing, 3f);
            Assert.AreEqual(before + 1, Puzzle.ResetCount);
            yield return WaitSeconds(0.2f);
            AssertAtSpawn(new Vector3(0f, 0f, -2f), Vector3.forward);
            Assert.AreEqual("Socket_T_01", G.PartnerOf("Socket_E_01"));
            Assert.AreEqual("Socket_P_01", G.PartnerOf("Socket_E_02"));
            foreach (string socket in new[] { Floor, Ceiling, Side })
            {
                Assert.IsTrue(G.IsSealed(socket));
                Assert.IsTrue(Graph.IsMembraneSolid(socket));
                Assert.IsFalse(G.Socket(socket).IsDiscovered, "reset restores discovery");
                Assert.IsTrue(Traversal.Arming.IsArmed(socket));
            }
            Assert.AreEqual(0, Puzzle.Connects);
            Assert.AreEqual(0, Puzzle.Traversals);
        }

        [UnityTest]
        public IEnumerator SelfLoop_TenCrossings_NoTransitionFadeOrStasis_TerminalSpeedAtMost20()
        {
            yield return StartLoop();
            yield return ObserveLoops(10);
            Assert.GreaterOrEqual(-Motor.Velocity.y, 19.95f, "reached terminal speed");
            yield return RequestResetAndAssertInitial();
        }

        [UnityTest]
        public IEnumerator Connect_BothSelectionStepsSurviveTwoSeamlessCrossings()
        {
            yield return StartLoop();
            yield return ObserveLoops(2);
            Assert.IsTrue(Connect.Enter());
            int before = Traversal.SeamlessCount;
            float end = RobotTime + 8f;
            while (Traversal.SeamlessCount < before + 2 && RobotTime < end)
            {
                AssertSeamlessState();
                Assert.AreEqual(ConnectMode.SelectSource, Connect.Mode);
                Assert.IsNull(Connect.Source);
                yield return null;
            }
            Assert.GreaterOrEqual(Traversal.SeamlessCount - before, 2);
            Assert.AreEqual(ConnectMode.SelectSource, Connect.Mode);
            Connect.Exit();
            yield return SelectFloorSource(falling: true);
            Assert.IsTrue(Connect.SelectTarget(Side));
            before = Traversal.SeamlessCount;
            end = RobotTime + 8f;
            while (Traversal.SeamlessCount < before + 2 && RobotTime < end)
            {
                AssertSeamlessState();
                Assert.AreEqual(ConnectMode.SelectTarget, Connect.Mode);
                Assert.AreEqual(Floor, Connect.Source);
                Assert.AreEqual(Side, Connect.Target);
                yield return null;
            }
            Assert.GreaterOrEqual(Traversal.SeamlessCount - before, 2);
            Assert.AreEqual(ConnectMode.SelectTarget, Connect.Mode);
            Assert.AreEqual(Floor, Connect.Source);
            Assert.AreEqual(Side, Connect.Target);
            yield return RequestResetAndAssertInitial();
        }

        [UnityTest]
        public IEnumerator MainSolution_VisitPAndT_Loop_RelinkInAir_LaunchAt8_LandOnLedge_SelectWingB()
        {
            yield return LoadAndSettle();
            foreach (string socket in new[] { Floor, Ceiling, Side })
            {
                Assert.IsTrue(G.IsSealed(socket));
                Assert.IsFalse(G.Socket(socket).IsDiscovered);
            }
            // Autoplay §5.6: see P first, return to E, enter T, then open the sealed hatch underfoot.
            yield return WalkThrough(new Vector3(9f, 0f, 0f), 1, 12f);
            Assert.AreEqual("Room_P", RoomName);
            Assert.IsTrue(G.Socket(Side).IsDiscovered);
            yield return WalkThrough(new Vector3(9f, 0f, -5f), 2, 12f);
            Assert.AreEqual("Room_E", RoomName);
            yield return WalkThrough(new Vector3(0f, 0f, 8f), 3, 12f);
            Assert.AreEqual("Room_T", RoomName);
            yield return WalkTo(HatchFeet, 0.15f);
            Assert.IsTrue(Motor.IsGrounded);
            yield return ConnectByInput(Floor, Ceiling);
            yield return ObserveLoops(10);
            yield return SelectFloorSource(falling: true);
            Assert.IsFalse(Motor.IsGrounded, "relink while falling");
            ConfirmSideTarget();
            yield return ExpectNextSideExit();
            AssertLaunch(8f, 0.05f);
            yield return ExpectLanding(platform: true);
            yield return WalkOntoGoal();
            yield return WaitUntil(() => Object.FindAnyObjectByType<WingSelectView>()?.Visible == true, 6f);
            var wings = Object.FindAnyObjectByType<WingSelectView>();
            Assert.IsNotNull(wings);
            Assert.IsTrue(wings.Visible, "teaching ends at wing selection");
            Assert.AreEqual(SceneName, ActiveScene, "05 stays loaded until a wing is chosen");
            Assert.IsFalse(Menu.CompleteScreenVisible);
            ChapterInfo chapter = Chapters.Of(SceneName);
            WingInfo wingB = chapter.Wings.Single(w => w.Id == "w_b");
            GameProgress.Reload();
            Assert.IsTrue(GameProgress.Current.IsCompleted(SceneName));
            Assert.AreEqual(SceneName, GameProgress.Current.CurrentLevel, "Continue waits for a wing choice");
            Assert.IsTrue(GameProgress.Current.IsUnlocked(wingB.Levels[0]));
            Assert.IsFalse(GameProgress.Current.IsUnlocked(chapter.Finale), "required wing is unfinished");
            Assert.IsTrue(wings.ChooseWing(wingB.Id));
            yield return ExpectAdvanceTo(wingB.Levels[0]);
            GameProgress.Reload();
            Assert.AreEqual(wingB.Levels[0], GameProgress.Current.CurrentLevel);
            Assert.IsFalse(GameProgress.Current.IsCompleted(wingB.Levels[0]));
        }

        [UnityTest]
        public IEnumerator SpeedTable_StandingOpen_About4Point5_LandsInPit_ThenReset()
        {
            yield return StandOnSealedHatch();
            yield return ConnectByInput(Floor, Side);
            yield return ExpectNextSideExit();
            AssertLaunch(4.5f, 0.35f); // Approximate table value; crossing is sampled after the physics sub-step.
            yield return ExpectLanding(platform: false);
            yield return RequestResetAndAssertInitial();
        }

        [UnityTest]
        public IEnumerator SpeedTable_GroundJump_About6Point46_LandsInPitWithin1Point5OfLedge_ThenReset()
        {
            yield return StandOnSealedHatch();
            // Jump vertically from real ground before opening it: no sideways launch energy or synthetic velocity.
            // This also exercises the airborne direct-link alternative noted in §5.6.
            yield return Tap(m_Keyboard.spaceKey);
            Assert.IsFalse(Motor.IsGrounded);
            Assert.Greater(Motor.Velocity.y, 0f, "real ground jump");
            Assert.IsTrue(Graph.TryConnect(Floor, Side).Succeeded);
            yield return ExpectNextSideExit();
            AssertLaunch(6.46f, 0.35f);
            yield return ExpectLanding(platform: false);
            float gap = LedgeEdge - Graph.RoomOf(Side).transform.InverseTransformPoint(Motor.FeetPosition).x;
            Assert.That(gap, Is.GreaterThan(0f).And.LessThan(1.5f), "pit landing almost reaches the platform");
            yield return RequestResetAndAssertInitial();
        }

        [UnityTest]
        public IEnumerator SpeedTable_RecursiveFall_CappedAt8_LandsOnLedge()
        {
            yield return StartLoop();
            yield return ObserveLoops(2);
            yield return SelectFloorSource(falling: true);
            ConfirmSideTarget();
            yield return ExpectNextSideExit();
            AssertLaunch(8f, 0.05f);
            yield return ExpectLanding(platform: true);
            yield return RequestResetAndAssertInitial();
        }

        [UnityTest]
        public IEnumerator AirControl_HoldingWEastForEntire8MetrePerSecondFlight_ChangesLandingByLessThanPoint1()
        {
            Vector3[] landings = new Vector3[2];
            for (int run = 0; run < 2; run++)
            {
                yield return StartLoop();
                yield return ObserveLoops(2);
                bool launched = false, landed = false;
                bool holdW = run == 1;
                int index = run;
                Action<string, string, TraversalResult> launch = (_, target, result) =>
                {
                    if (target != Side) return;
                    launched = true;
                    Camera.SetPitch(0f);
                    FaceToward(Motor.FeetPosition + Vector3.right);
                    if (holdW) Press(m_Keyboard.wKey);
                };
                Action<float> landing = _ =>
                {
                    if (!launched) return;
                    landings[index] = Graph.RoomOf(Side).transform.InverseTransformPoint(Motor.FeetPosition);
                    landed = true;
                };
                Traversal.Traversed += launch;
                Motor.Landed += landing;
                try
                {
                    yield return SelectFloorSource(falling: true);
                    ConfirmSideTarget();
                    yield return ExpectNextSideExit();
                    Assert.IsTrue(launched);
                    AssertLaunch(8f, 0.05f);
                    float end = RobotTime + 5f;
                    while (!landed && RobotTime < end)
                    {
                        Assert.AreEqual(8f, Motor.HorizontalSpeed, 0.05f, "air input preserves launch momentum");
                        if (holdW) Assert.Greater(Vector3.Dot(Motor.transform.forward, Vector3.right), 0.999f);
                        yield return null;
                    }
                    Assert.IsTrue(landed, "captured the first ground contact, before ground deceleration");
                    AssertLanding(landings[index], platform: true);
                }
                finally
                {
                    Release(m_Keyboard.wKey);
                    Traversal.Traversed -= launch;
                    Motor.Landed -= landing;
                }
                yield return RequestResetAndAssertInitial();
            }
            Assert.Less(Vector3.Distance(landings[0], landings[1]), 0.1f, "W versus no input: first landing in P");
        }

        [UnityTest]
        public IEnumerator RelinkWhileStandingOnDisarmedFloorExit_OpensMembraneImmediately()
        {
            yield return StandOnSealedHatch();
            Assert.IsTrue(Graph.TryConnect(Floor, Side).Succeeded);
            // Arrange an approach to the high wall from inside P, then really traverse P_02 -> T_02.
            DoorFrame side = Graph.FrameOf(Side);
            Motor.Place(side.Center - side.Normal * 0.6f, Quaternion.LookRotation(side.Normal, Vector3.up),
                side.Normal * 4f);
            Traversal.ResetState();
            int before = Traversal.TraversalCount;
            yield return WaitUntil(() => Traversal.TraversalCount > before, 3f);
            Assert.AreEqual(before + 1, Traversal.TraversalCount);
            Assert.AreEqual(DoorCategory.Floor, Traversal.LastResult.ExitCategory);
            yield return WaitUntil(() => Motor.IsGrounded && Traversal.FadeAlpha == 0f, 2f);
            Assert.IsTrue(Motor.IsGrounded);
            Assert.IsFalse(Traversal.Arming.IsArmed(Floor), "still standing on the just-used exit");
            Assert.IsTrue(Graph.IsMembraneSolid(Floor), "disarmed exit supports the body");
            yield return SelectFloorSource(falling: false);
            Assert.IsTrue(Connect.SelectTarget(Ceiling));
            Connect.Confirm();
            // Deliberately no yield: re-arm and collision refresh must be synchronous with Confirm/TryConnect.
            Assert.IsTrue(Connect.LastResult.Succeeded);
            Assert.IsTrue(Traversal.Arming.IsArmed(Floor));
            Assert.IsTrue(Traversal.Arming.IsArmed(Side), "removed partner is re-armed too");
            Assert.IsFalse(Graph.IsMembraneSolid(Floor), "SYS-23 opens the floor in the same call");
            yield return ObserveLoops(1);
            yield return RequestResetAndAssertInitial();
        }

        [UnityTest]
        public IEnumerator RecursiveMembranes_BothUseRecursiveMaterial_RelinkClearsBoth()
        {
            yield return StartLoop();
            Assert.IsNotNull(Graph.MembraneRecursive, "generated scene must reference the recursive material");
            foreach (string socket in new[] { Floor, Ceiling })
            {
                Assert.IsTrue(Graph.IsRecursiveMembrane(socket));
                Transform film = Graph.RoomOf(socket).transform.Find(
                    $"{GreyboxRoomBuilder.GeometryName}/{GreyboxRoomBuilder.MembranePrefix}{socket}");
                Assert.IsNotNull(film, socket);
                Assert.AreSame(Graph.MembraneRecursive, film.GetComponent<Renderer>().sharedMaterial, socket);
            }
            Assert.IsTrue(Graph.TryConnect(Floor, Side).Succeeded);
            foreach (string socket in new[] { Floor, Ceiling })
            {
                Assert.IsFalse(Graph.IsRecursiveMembrane(socket));
                Transform film = Graph.RoomOf(socket).transform.Find(
                    $"{GreyboxRoomBuilder.GeometryName}/{GreyboxRoomBuilder.MembranePrefix}{socket}");
                Assert.AreSame(socket == Floor ? Graph.MembraneOpen : Graph.MembraneSealed,
                    film.GetComponent<Renderer>().sharedMaterial, socket);
            }
            yield return RequestResetAndAssertInitial();
        }

        [UnityTest]
        public IEnumerator FallFeedback_FastFallHasWindAndSpeedLines_ReducedMotionSuppressesLines()
        {
            yield return StartLoop();
            var feedback = Object.FindAnyObjectByType<FallFeedback>();
            Assert.IsNotNull(feedback);
            yield return WaitUntil(() => -Motor.Velocity.y > 8f && feedback.SpeedLineIntensity > 0f
                && feedback.WindVolume > 0f, 5f);
            Assert.Greater(-Motor.Velocity.y, 8f);
            Assert.Greater(feedback.SpeedLineIntensity, 0f);
            Assert.Greater(feedback.WindVolume, 0f);
            RotationComfort saved = ComfortSettings.Rotation;
            try
            {
                ComfortSettings.Rotation = RotationComfort.ReducedMotion;
                yield return WaitSeconds(0.1f);
                Assert.Greater(-Motor.Velocity.y, 8f, "still falling fast");
                Assert.AreEqual(0f, feedback.SpeedLineIntensity);
                Assert.Greater(feedback.WindVolume, 0f, "reduced motion keeps wind feedback");
            }
            finally { ComfortSettings.Rotation = saved; }
            yield return RequestResetAndAssertInitial();
        }

        [UnityTest]
        public IEnumerator Trap3_RelinkCeilingToSide_SealsFloor_StopsLoopOnSolidHatch_ThenReset()
        {
            yield return StartLoop();
            yield return ObserveLoops(2);
            Assert.IsFalse(Motor.IsGrounded);
            Assert.IsTrue(Graph.TryConnect(Ceiling, Side).Succeeded);
            Assert.IsTrue(G.IsSealed(Floor));
            Assert.IsTrue(Graph.IsMembraneSolid(Floor));
            int before = Traversal.TraversalCount;
            yield return WaitUntil(() => Motor.IsGrounded, 4f);
            Assert.IsTrue(Motor.IsGrounded);
            Vector3 feet = Graph.RoomOf(Floor).transform.InverseTransformPoint(Motor.FeetPosition);
            Assert.AreEqual(0f, feet.x, Skin);
            Assert.AreEqual(0f, feet.z, Skin);
            Collider film = Graph.RoomOf(Floor).CollisionRoot.Find(GreyboxRoomBuilder.MembranePrefix + Floor)
                .GetComponent<Collider>();
            Assert.AreEqual(film.bounds.max.y, Motor.FeetPosition.y, 3f * Skin,
                "standing on the solid hatch film, allowing the motor's skin gap");
            yield return WaitSeconds(1.5f);
            Assert.IsTrue(Motor.IsGrounded);
            Assert.AreEqual(before, Traversal.TraversalCount, "loop stopped; T_03 cannot be reached from the floor");
            AssertSeamlessState();
            yield return RequestResetAndAssertInitial();
        }
    }
}
