using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>S7B Phase 2A: generated objects sandbox, real motor/input, plate wiring and traversal.</summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class ObjectsPlayTests : LevelRobotFixture
    {
        const string PoweredDoor = "Socket_R_02";
        static readonly Vector3 InitialBox = new Vector3(-2.5f, 0.5f, 16f);
        // §4.5 is room-local x/z; Room_R's world origin is (0, 0, 14).
        static readonly Vector3 TrayTarget = new Vector3(1.5f, 0.5f, 12f);
        protected override string SceneName => "Sandbox_Objects_01";
        static MovableBody Box => GameObject.Find("Objects/Box_01").GetComponent<MovableBody>();
        static RoomShell RoomR => Graph.RoomOf(PoweredDoor);
        static PressurePlate Plate => RoomR.transform.Find("InteractionPoints/Plate_R_01").GetComponent<PressurePlate>();

        IEnumerator LoadObjects()
        {
            yield return LoadAndSettle();
            Assert.AreEqual("Box_01", Box.Id);
            Assert.AreEqual(1f, Box.Size);
            Assert.AreSame(RoomR, Box.Room);
            CollectionAssert.Contains(MovableBody.All, Box);
            Assert.Less(Vector3.Distance(InitialBox, Box.transform.position), PosTolerance);
            Assert.IsTrue(Box.IsGrounded);
            Assert.AreEqual("Socket_X_01", G.PartnerOf(PoweredDoor));
            AssertPower(false);
        }

        static void PlaceBox(Vector3 center)
        {
            // Clear the previous fall/ground state through the public API before releasing at the test pose.
            Box.EnterStasis();
            Box.transform.position = center;
            Box.ExitStasis();
            Physics.SyncTransforms();
        }

        static IEnumerator PlacePlayer(Vector3 feet)
        {
            Motor.Teleport(feet, Quaternion.identity);
            Traversal.ResetState(); // A fixture teleport is not a crossing.
            yield return WaitSeconds(0.2f);
            Assert.IsTrue(Motor.IsGrounded, $"grounded at {Motor.FeetPosition}");
        }

        static void TurnR(int direction)
        {
            var transaction = RoomRotationTransaction.Begin(RoomR, RotationAxis.X, direction,
                new[] { Rotation.PlayerOccupant() });
            Assert.AreEqual(RotationTransactionState.Validated, transaction.State, $"turn rejected: {transaction.Rejection}");
            try
            {
                transaction.SetProgress(0.5f);
                transaction.Commit();
            }
            finally
            {
                if (transaction.IsOpen) transaction.Rollback();
            }
        }

        static void AssertPower(bool powered)
        {
            Assert.AreEqual(powered, Plate.IsPressed, "plate state");
            Assert.AreEqual(powered, G.IsPowered(PoweredDoor), "R_02 power");
            Assert.AreEqual(powered, G.IsTraversable(PoweredDoor), "connected R_02 traversability");
            Assert.AreEqual(!powered, Graph.IsMembraneSolid(PoweredDoor), "R_02 membrane");
            var membrane = RoomR.transform.Find("Collision/Membrane_" + PoweredDoor).GetComponent<Collider>();
            Assert.AreEqual(!powered, membrane.gameObject.activeInHierarchy && membrane.enabled, "physical membrane collider");
        }

        IEnumerator PutBoxOnPlate()
        {
            yield return PlacePlayer(new Vector3(-1.5f, 0f, 14.5f));
            PlaceBox(TrayTarget);
            yield return WaitSeconds(0.2f);
            TurnR(+1);
            yield return WaitUntil(() => Box.IsGrounded && Plate.IsPressed, 2f);
            Assert.AreEqual(1, RoomR.QuarterTurns);
            Assert.IsTrue(Box.IsGrounded, "box landed in the tray");
            Assert.AreEqual(TrayTarget.x, Box.transform.position.x, 0.02f);
            Assert.AreEqual(TrayTarget.z, Box.transform.position.z, 0.02f);
            AssertPower(true);
        }

        [UnityTest]
        public IEnumerator RaisedBox_FallsAlongCellGravity_LandsWithoutRotating()
        {
            yield return LoadObjects();
            Vector3 start = new Vector3(-2.5f, 6.5f, 16f);
            Quaternion rotation = Box.transform.rotation;
            int landings = 0;
            Box.Landed += _ => landings++;
            PlaceBox(start);
            float end = Time.time + 2f;
            float distance = 0f;
            while (!Box.IsGrounded && Time.time < end)
            {
                Vector3 before = Box.transform.position;
                double sampledAt = Time.timeAsDouble;
                yield return null;
                float elapsed = (float)(Time.timeAsDouble - sampledAt);
                Vector3 delta = Box.transform.position - before;
                float along = Vector3.Dot(delta, RoomR.CellGravity);
                Assert.GreaterOrEqual(along, -0.0001f, "falls along CellGravity");
                Assert.Less(Vector3.ProjectOnPlane(delta, RoomR.CellGravity).magnitude, 0.001f);
                // The landing probe can snap the final skin gap closed; that correction is not fall velocity.
                if (!Box.IsGrounded)
                    Assert.LessOrEqual(along, 20f * elapsed + 0.001f, "airborne fall speed <= 20 m/s");
                Assert.Less(Quaternion.Angle(rotation, Box.transform.rotation), 0.01f, "no tipping");
                distance += along;
            }
            Assert.Greater(distance, 5.9f, "released box actually fell");
            Assert.IsTrue(Box.IsGrounded);
            Assert.AreEqual(1, landings);
            Assert.AreEqual(0.5f, Box.transform.position.y, PosTolerance);
            Vector3 resting = Box.transform.position;
            yield return WaitSeconds(0.2f);
            Assert.Less(Vector3.Distance(resting, Box.transform.position), 0.001f);
        }

        [UnityTest]
        public IEnumerator LongFall_ReachesButNeverExceedsTerminalSpeed()
        {
            yield return LoadObjects();
            // The 8 m chamber is too short to reach 20 m/s. Extend the open-topped exit room only for this test.
            RoomShell exit = Graph.RoomOf("Socket_X_01");
            var layout = new RoomLayout
            {
                roomId = exit.RoomId, size = new Vector3(8f, 80f, 8f),
                wallThickness = exit.WallThickness, gravity = exit.CellGravity
            };
            exit.Configure(layout, new Vector3(14f, 40f, 14f), exit.CollisionRoot, new List<DoorOpening>(exit.Doors));
            PlaceBox(new Vector3(14f, 65f, 16f));
            float fastest = 0f;
            float end = Time.time + 6f;
            while (!Box.IsGrounded && Time.time < end)
            {
                Vector3 before = Box.transform.position;
                double sampledAt = Time.timeAsDouble;
                yield return null;
                float elapsed = (float)(Time.timeAsDouble - sampledAt);
                Assert.Greater(elapsed, 0f, "sample interval advanced");
                if (!Box.IsGrounded)
                {
                    float speed = Vector3.Dot(Box.transform.position - before, exit.CellGravity) / elapsed;
                    fastest = Mathf.Max(fastest, speed);
                    Assert.LessOrEqual(speed, 20.05f, "airborne speed, including terminal portion");
                }
                Assert.Less(Quaternion.Angle(Quaternion.identity, Box.transform.rotation), 0.01f);
            }
            Assert.Greater(fastest, 19.5f, "test exercised terminal speed");
            Assert.IsTrue(Box.IsGrounded);
            Assert.AreSame(exit, Box.Room);
            Assert.AreEqual(0.5f, Box.transform.position.y, PosTolerance);
        }

        IEnumerator PushEast(float seconds, bool diagonal = false)
        {
            yield return PlacePlayer(new Vector3(-3.6f, 0f, 16f));
            FaceToward(Motor.FeetPosition + new Vector3(1f, 0f, diagonal ? 0.25f : 0f));
            Vector3 start = Box.transform.position;
            Press(m_Keyboard.wKey);
            float end = Time.time + seconds;
            while (Time.time < end)
            {
                Vector3 before = Box.transform.position;
                double sampledAt = Time.timeAsDouble;
                yield return null;
                float elapsed = (float)(Time.timeAsDouble - sampledAt);
                Vector3 delta = Box.transform.position - before;
                Assert.GreaterOrEqual(delta.x, -0.001f);
                Assert.LessOrEqual(delta.x, 2f * elapsed + 0.001f, "push speed <= 2 m/s over the sampled interval");
                Assert.AreEqual(start.z, Box.transform.position.z, 0.002f, "only the dominant X axis moves");
                Assert.AreEqual(start.y, Box.transform.position.y, 0.02f);
            }
            Release(m_Keyboard.wKey);
            Assert.Greater(Box.transform.position.x - start.x, 0.3f,
                $"grounded walking actually pushed the box; player={Motor.FeetPosition:F4}, " +
                $"grounded={Motor.IsGrounded}, velocity={Motor.Velocity:F4}, box={Box.transform.position:F4}");
        }

        static IEnumerator PushBox(Vector3 axis, float seconds)
        {
            // Exercise the body's collision API independently of the motor's push hook (covered above).
            double end = Time.timeAsDouble + seconds;
            while (Time.timeAsDouble < end)
            {
                double sampledAt = Time.timeAsDouble;
                yield return null;
                Box.TryPush(axis, (float)(Time.timeAsDouble - sampledAt));
                Physics.SyncTransforms();
            }
        }

        [UnityTest]
        public IEnumerator GroundedWalking_PushesAtTwoMetresPerSecond_AndCannotPull()
        {
            yield return LoadObjects();
            yield return PushEast(0.8f);
            yield return WaitSeconds(0.3f);
            Vector3 stopped = Box.transform.position;
            Press(m_Keyboard.sKey);
            yield return WaitSeconds(0.5f);
            Release(m_Keyboard.sKey);
            Assert.Less(Vector3.Distance(stopped, Box.transform.position), 0.002f, "walking backwards cannot pull");
            Assert.Less(Motor.FeetPosition.x, stopped.x - 1f, "player actually backed away");
        }

        [UnityTest]
        public IEnumerator DiagonalWalking_PushesOnlyAlongDominantRoomAxis()
        {
            yield return LoadObjects();
            yield return PushEast(0.6f, diagonal: true);
        }

        [UnityTest]
        public IEnumerator ReleasingMoveIntent_StopsBoxImmediately()
        {
            yield return LoadObjects();
            yield return PushEast(0.8f);
            Vector3 released = Box.transform.position;
            yield return WaitSeconds(0.2f);
            Assert.AreEqual(Vector2.zero, Motor.MoveInput, "move intent released");
            // The player decelerates from the push speed instead of stopping dead, and keeps the box moving over that
            // stopping distance: v^2 / (2 * deceleration) = 2^2 / (2 * 40) = 0.05 m. It must not coast beyond it.
            Assert.Less(Vector3.Distance(released, Box.transform.position), 0.07f,
                $"box moved after release: {released:F4} -> {Box.transform.position:F4}");
        }

        [UnityTest]
        public IEnumerator Ridge_StopsBoxAtPoseZero_ButPlayerCanJumpOver()
        {
            yield return LoadObjects();
            yield return PushBox(Vector3.back, 2f);
            Vector3 blocked = Box.transform.position;
            Assert.AreEqual(0, RoomR.QuarterTurns);
            Assert.AreEqual(14f - 0.35f + 0.5f, blocked.z, 0.03f, "north face of Ridge + half box");
            yield return PushBox(Vector3.back, 0.4f);
            Assert.Less(Vector3.Distance(blocked, Box.transform.position), 0.002f, "blocked box stays still");
            Assert.AreEqual(0.5f, blocked.y, PosTolerance, "box did not climb the ridge");

            yield return PlacePlayer(new Vector3(2.5f, 0f, 14.4f));
            FaceToward(new Vector3(2.5f, 0f, 11.5f));
            Assert.GreaterOrEqual(Motor.Tuning.jumpHeight, 1f, "1 m jump baseline exceeds 0.6 m ridge");
            Press(m_Keyboard.wKey);
            yield return Tap(m_Keyboard.spaceKey);
            float peak = 0f;
            float end = Time.time + 0.8f;
            while (Time.time < end)
            {
                yield return null;
                peak = Mathf.Max(peak, Motor.FeetPosition.y);
            }
            Release(m_Keyboard.wKey);
            yield return WaitSeconds(0.5f);
            Assert.Greater(peak, 0.9f);
            Assert.Less(Motor.FeetPosition.z, 13.35f - Motor.Tuning.radius, "landed south of the ridge");
            Assert.IsTrue(Motor.IsGrounded);
        }

        [UnityTest]
        public IEnumerator ConnectedSouthDoor_IsAlwaysSolidToBox()
        {
            yield return LoadObjects();
            PlaceBox(new Vector3(0f, 0.5f, 11.5f));
            yield return WaitSeconds(0.2f);
            Assert.IsTrue(Box.IsGrounded);
            Assert.IsTrue(G.IsTraversable("Socket_R_01"));
            Assert.IsFalse(Graph.IsMembraneSolid("Socket_R_01"), "door is open for players");
            yield return PushBox(Vector3.back, 1.6f);
            Vector3 stopped = Box.transform.position;
            yield return PushBox(Vector3.back, 0.3f);
            Assert.AreEqual(10.5f, stopped.z, 0.03f, "box front stops at Room_R's inner south face z=10");
            Assert.Less(Vector3.Distance(stopped, Box.transform.position), 0.002f);
            Assert.AreSame(RoomR, Box.Room);
            Assert.IsTrue(RoomR.Contains(Box.transform.position));
            Assert.AreEqual(0, Traversal.TraversalCount);
        }

        [UnityTest]
        public IEnumerator AlignedTrayRotation_BoxPressesPlate_AfterDebounce_PowersDoor_ThenRemovalCutsPower()
        {
            yield return LoadObjects();
            int pressed = 0, released = 0, powerOn = 0, powerOff = 0;
            float pressedAt = -1f;
            Plate.Changed += (_, state) => { if (state) { pressed++; pressedAt = Time.time; } else released++; };
            G.PoweredChanged += (id, state) => { if (id == PoweredDoor) { if (state) powerOn++; else powerOff++; } };
            yield return PlacePlayer(new Vector3(-1.5f, 0f, 14.5f));
            PlaceBox(TrayTarget);
            yield return WaitSeconds(0.2f);
            AssertPower(false);
            float committedAt = Time.time;
            TurnR(+1);
            AssertPower(false); // Immediately after commit: debounce has not elapsed.
            yield return WaitUntil(() => Plate.IsPressed, 2f);
            AssertPower(true);
            Assert.IsTrue(Box.IsGrounded);
            Assert.GreaterOrEqual(pressedAt - committedAt, PressurePlateMath.Debounce - 0.01f, "not before 0.1 s debounce");
            Assert.AreEqual(1, pressed);
            Assert.AreEqual(1, powerOn);
            yield return WaitSeconds(0.2f);
            Assert.AreEqual(1, pressed, "held plate does not repeat Changed");
            PlaceBox(InitialBox);
            AssertPower(true);
            yield return WaitUntil(() => !Plate.IsPressed, 1f);
            AssertPower(false);
            Assert.AreEqual(1, released);
            Assert.AreEqual(1, powerOff);
            Assert.AreEqual("Socket_X_01", G.PartnerOf(PoweredDoor), "power loss preserves connection");
        }

        [UnityTest]
        public IEnumerator PlayerStandingInTray_PowersDoor_LeavingTrayCutsPower()
        {
            yield return LoadObjects();
            yield return PlacePlayer(new Vector3(-1.5f, 0f, 14.5f));
            TurnR(+1);
            yield return WaitSeconds(0.2f);
            AssertPower(false);
            yield return PlacePlayer(new Vector3(1.5f, 0f, 12f));
            yield return WaitUntil(() => Plate.IsPressed, 1f);
            AssertPower(true);
            Assert.Greater(Vector3.Distance(Box.transform.position, TrayTarget), 2f, "box is outside the tray");
            yield return PlacePlayer(new Vector3(-1.5f, 0f, 14.5f));
            yield return WaitUntil(() => !Plate.IsPressed, 1f);
            AssertPower(false);
        }

        [UnityTest]
        public IEnumerator OfflineR02_WallApproachAndFloorDrop_NeverEnterTransitioning()
        {
            yield return LoadObjects();
            yield return PlacePlayer(new Vector3(-1.5f, 0f, 14.5f));
            TurnR(+1);
            Assert.AreEqual(DoorClass.LowWall, Graph.FrameOf(PoweredDoor).Class);
            yield return PlacePlayer(new Vector3(0f, 0f, 16f));
            FaceToward(new Vector3(0f, 0f, 20f));
            Press(m_Keyboard.wKey);
            float end = Time.time + 1f;
            while (Time.time < end)
            {
                yield return null;
                Assert.IsFalse(Traversal.IsTransitioning, "offline wall door cannot begin a transition");
                AssertPower(false);
            }
            Release(m_Keyboard.wKey);
            Assert.Greater(Motor.FeetPosition.z, 17f, "player reached the offline wall door");
            Assert.Less(Motor.FeetPosition.z, 18f);
            yield return PlacePlayer(new Vector3(-1.5f, 0f, 14.5f));
            TurnR(+1);
            DoorFrame hatch = Graph.FrameOf(PoweredDoor);
            Assert.AreEqual(DoorClass.FloorHatch, hatch.Class);
            Motor.Teleport(hatch.InnerCenter + Vector3.up * 1.5f, Quaternion.identity);
            Traversal.ResetState();
            float startY = Motor.FeetPosition.y;
            end = Time.time + 1f;
            while (Time.time < end)
            {
                yield return null;
                Assert.IsFalse(Traversal.IsTransitioning, "offline floor hatch cannot begin a transition");
                AssertPower(false);
            }
            Assert.Less(Motor.FeetPosition.y, startY - 1f, "player actually dropped onto the hatch");
            Assert.IsTrue(Motor.IsGrounded);
            Assert.Greater(Motor.FeetPosition.y, -0.2f, "solid offline membrane caught the player");
            Assert.AreEqual(0, Traversal.TraversalCount);
            Assert.AreSame(RoomR, Graph.PlayerRoom);
        }

        [UnityTest]
        public IEnumerator BoxInExitVolume_RejectsTraversalWithExitBlocked_ClearVolumeAllowsRetry()
        {
            yield return LoadObjects();
            PlaceBox(new Vector3(0f, 0.5f, 10.6f));
            yield return PlacePlayer(new Vector3(0f, 0f, 2.5f));
            int blocked = 0;
            string target = null;
            Traversal.Blocked += id => { blocked++; target = id; };
            FaceToward(new Vector3(0f, 0f, 6f));
            Press(m_Keyboard.wKey);
            float end = Time.time + 2f;
            while (blocked == 0 && Time.time < end)
            {
                yield return null;
                Assert.IsFalse(Traversal.IsTransitioning);
            }
            Release(m_Keyboard.wKey);
            Assert.Greater(blocked, 0, "exit box occupied by MovableBody rejects the crossing");
            Assert.AreEqual("Socket_R_01", target);
            Assert.AreEqual(0, Traversal.TraversalCount);
            StringAssert.Contains("EXIT BLOCKED BY A BOX AT R-1", Hud.ToastText); // a box, not a wall (2026-11-19)
            StringAssert.Contains("target=R_01 result=blocked", Log.LastLine);
            PlaceBox(InitialBox);
            yield return WalkThrough(new Vector3(0f, 0f, 12f), 1);
            Assert.AreSame(RoomR, Graph.PlayerRoom, "same link works after clearing the exit");
        }

        [UnityTest]
        public IEnumerator RequestReset_RestoresPushedBox_InitialPose_OfflinePowerAndSolidMembrane()
        {
            yield return LoadObjects();
            Assert.Greater(Box.TryPush(Vector3.right, 0.25f), 0.4f, "box pushed away from its initial pose");
            yield return PutBoxOnPlate();
            Assert.Greater(Vector3.Distance(InitialBox, Box.transform.position), 1f);
            int before = Puzzle.ResetCount;
            Puzzle.RequestReset();
            yield return WaitUntil(() => Puzzle.ResetCount > before && Puzzle.State == PuzzleState.Playing, 3f);
            yield return WaitSeconds(0.2f);
            Assert.AreEqual(before + 1, Puzzle.ResetCount);
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State);
            Assert.Less(Vector3.Distance(InitialBox, Box.transform.position), PosTolerance);
            Assert.Less(Quaternion.Angle(Quaternion.identity, Box.transform.rotation), 0.01f);
            Assert.IsTrue(Box.IsGrounded);
            Assert.IsFalse(Box.InStasis);
            Assert.AreEqual(0, RoomR.QuarterTurns);
            AssertPower(false);
            Assert.AreEqual("Socket_X_01", G.PartnerOf(PoweredDoor));
            Assert.AreEqual("Room_E", RoomName);
        }

        static string ScannerDoorLine() => Scanner.Text.Split('\n').FirstOrDefault(line => line.TrimStart().StartsWith("R-2 "));

        [UnityTest]
        public IEnumerator Scanner_R02ShowsOfflineAndPlateSource_PoweredRowRemovesOffline()
        {
            yield return LoadObjects();
            yield return PlacePlayer(new Vector3(-1.5f, 0f, 14.5f));
            Scanner.Open = true;
            yield return WaitUntil(() => ScannerDoorLine() != null, 1f);
            string offline = ScannerDoorLine();
            Assert.IsNotNull(offline, Scanner.Text);
            StringAssert.Contains("OFFLINE", offline);
            StringAssert.Contains("(PLATE R_01)", offline);
            Assert.AreEqual("R_01", Graph.PoweredBy(PoweredDoor));
            yield return PutBoxOnPlate();
            yield return WaitUntil(() => ScannerDoorLine() != null && !ScannerDoorLine().Contains("OFFLINE"), 1f);
            string powered = ScannerDoorLine();
            Assert.IsNotNull(powered, Scanner.Text);
            StringAssert.DoesNotContain("OFFLINE", powered);
            StringAssert.Contains("(PLATE R_01)", powered);
        }
    }
}
