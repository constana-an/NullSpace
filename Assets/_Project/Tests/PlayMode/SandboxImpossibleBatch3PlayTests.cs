using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>Helpers of the batch-3 impossible-space sandboxes (Impossible_Spaces_v0.1.md §8): checked pushes, FOLD and
    /// CUT by aim, a high-sill climb and the EXIT.</summary>
    public abstract class ImpossibleBatch3Fixture : ImpossibleRobotFixture
    {
        protected static MembraneThroughView View => Object.FindAnyObjectByType<MembraneThroughView>();

        bool m_Ok = true;
        string m_Why = "";
        protected void Check(bool ok, string why) { m_Ok &= ok; if (!ok) m_Why = why; }
        protected void AssertChecks() => Assert.IsTrue(m_Ok, m_Why);

        protected IEnumerator PushTo(MovableBody box, Vector3 axis, Vector3 target)
        {
            yield return C2AAutoplay.PushTo(Motor, Camera, box, axis, target, Check);
            AssertChecks();
        }

        /// <summary>Walk behind the box and push it through <paramref name="socket"/>.</summary>
        protected IEnumerator Send(MovableBody box, string socket, string toRoom)
        {
            Vector3 axis = Vector3.ProjectOnPlane(Graph.FrameOf(socket).Normal, Motor.Up).normalized;
            yield return C2AAutoplay.ApproachBox(Motor, Camera, box, axis, Check);
            AssertChecks();
            var outcome = ObjectPushRobot.Outcome.TimedOut;
            yield return ObjectPushRobot.PushThrough(Motor, Camera, Graph, box, socket, 15f, o => outcome = o);
            Assert.AreEqual(ObjectPushRobot.Outcome.Traversed, outcome,
                $"{box.Id} through {socket}: {box.Traversal.LastRejection}, box at {box.transform.position} in {box.Room.RoomId}, player at {Motor.FeetPosition}");
            Assert.AreEqual(toRoom, box.Room.RoomId, $"{box.Id} came out in {toRoom}");
        }

        /// <summary>The box is against the wall under a 1.5 m sill: step back, then walk at the door jumping.</summary>
        protected IEnumerator ClimbOut(MovableBody box, Vector3 direction, string exitRoom)
        {
            Vector3 b = box.transform.position;
            yield return Drive(new Vector3(b.x, Motor.FeetPosition.y, b.z) - direction * 1.5f);
            yield return CrossDoor(direction, jump: true);
            Assert.AreEqual(exitRoom, RoomName, "up onto the box and through the high door");
        }

        /// <summary>Already right behind the box: walk along <paramref name="axis"/> until its centre reaches <paramref name="along"/>.</summary>
        protected IEnumerator PushStraight(MovableBody box, Vector3 axis, float along)
        {
            float end = Time.time + 12f;
            try
            {
                while (Vector3.Dot(box.transform.position, axis) < along - 0.045f && Time.time < end)
                {
                    float angle = ObjectPushRobot.TurnToward(Motor, Camera, axis);
                    float remaining = along - Vector3.Dot(box.transform.position, axis);
                    Motor.MoveInput = Mathf.Abs(angle) < 5f ? Vector2.up * Mathf.Clamp(remaining / 0.5f, 0.25f, 1f) : Vector2.zero;
                    yield return null;
                }
            }
            finally { Motor.ClearInput(); }
            yield return WaitSeconds(0.4f);
            Assert.AreEqual(along, Vector3.Dot(box.transform.position, axis), 0.15f, $"{box.Id} pushed to {along} ({box.transform.position})");
        }

        protected IEnumerator OntoGoal(Vector3 feet)
        {
            yield return Drive(feet);
            yield return WaitUntil(() => Puzzle.State != PuzzleState.Playing, 2f);
            Assert.AreNotEqual(PuzzleState.Playing, Puzzle.State, "EXIT reached");
        }

        protected IEnumerator FoldByAim(string source, Vector3 aimAt, string target)
        {
            var fold = Object.FindAnyObjectByType<FoldController>();
            Assert.IsNotNull(fold, "the level has fold panels");
            yield return AimAt(aimAt);
            Assert.IsTrue(fold.Enter(), "entered FOLD");
            yield return null;
            Assert.AreEqual(source, fold.AimedPanel, $"aiming at {source}");
            fold.Confirm();
            Assert.IsTrue(fold.Source == source && fold.SelectTarget(target), $"{target} offered as a fold target");
            fold.Confirm();
            Assert.IsTrue(fold.LastResult != null && fold.LastResult.Succeeded, $"fold accepted ({fold.LastResult?.Rejection})");
            yield return WaitUntil(() => fold.Mode == FoldMode.Idle, FoldController.FoldSeconds + 2f);
            Camera.SetPitch(0f);
            Assert.AreEqual(target, G.PartnerOf(source));
        }

        /// <summary>Aims at <paramref name="aimAt"/> and holds Interact; returns whether <paramref name="socket"/> got cut.</summary>
        protected IEnumerator HoldCut(string socket, Vector3 aimAt, System.Action<string> aimed)
        {
            yield return AimAt(aimAt);
            var cut = Motor.GetComponent<CutInteraction>();
            Assert.IsNotNull(cut, "player has CutInteraction");
            float end = Time.time + CutInteraction.HoldSeconds + 1.5f;
            bool first = true;
            string seen = null;
            while (!G.IsCut(socket) && Time.time < end)
            {
                cut.RefreshAim(true);
                seen ??= cut.AimedCut;
                cut.Tick(first, true);
                first = false;
                yield return null;
            }
            cut.Tick(false, false);
            aimed?.Invoke(seen);
            yield return WaitSeconds(RoomGraphManager.CutAnimationSeconds + 0.2f);
            Camera.SetPitch(0f);
        }

        protected static LightSensor Sensor(string id) =>
            Object.FindObjectsByType<LightSensor>(FindObjectsSortMode.None).Single(s => s.Id == id);

        protected static IEnumerable<BeamSegment> BeamSegments() =>
            Object.FindAnyObjectByType<LightBeamSystem>().Traces.SelectMany(t => t.Segments);
    }

    /// <summary>
    /// #9 Between the Panels (Impossible_Spaces_v0.1.md §8.1) on <c>Sandbox_Impossible_08</c>: three "comic panels" side
    /// by side on the gallery wall are three fixed doors onto three identical rooms (empty / a box / a hole). The box is
    /// in panel 2, the hole (a 1.5 m-sill exit) in panel 3: take the box out of "before" and into "after".
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SandboxImpossible08PlayTests : ImpossibleBatch3Fixture
    {
        protected override string SceneName => "Sandbox_Impossible_08";
        static MovableBody Box => BoxById("Box_P2");

        [UnityTest]
        public IEnumerator ThreePanels_ThreeRooms_EachFilmShowsItsOwn()
        {
            yield return Load();
            Assert.IsNotNull(View, "opted in to greybox see-through films");
            yield return WaitUntil(() => View.HasViewFor("Socket_W_01") && View.HasViewFor("Socket_W_02")
                && View.HasViewFor("Socket_W_03"), 3f);
            var rooms = new[] { "Socket_W_01", "Socket_W_02", "Socket_W_03" }
                .Select(s => Graph.RoomOf(G.PartnerOf(s)).RoomId).ToArray();
            CollectionAssert.AreEqual(new[] { "Room_P1", "Room_P2", "Room_P3" }, rooms, "each panel is a different room");
            foreach (string s in new[] { "Socket_W_01", "Socket_W_02", "Socket_W_03" })
                Assert.IsTrue(View.HasViewFor(s), s + " shows its room");
            Assert.AreEqual("Room_P2", Box.Room.RoomId, "only the second panel has the box");

            // Into panel 2: seamless, the same room as the film, facing on.
            int seamless = Traversal.SeamlessPassCount;
            yield return Drive(new Vector3(0f, 0f, 2.6f));
            yield return CrossDoor(Vector3.forward);
            Assert.AreEqual("Room_P2", RoomName);
            Assert.AreEqual(seamless + 1, Traversal.SeamlessPassCount, "no veil");
        }

        [UnityTest]
        public IEnumerator TheHoleInPanelThree_NeedsTheBox()
        {
            yield return Load();
            yield return Drive(new Vector3(3.6f, 0f, 2.6f));
            yield return CrossDoor(Vector3.forward);
            Assert.AreEqual("Room_P3", RoomName);
            yield return Drive(new Vector3(21.75f, 0f, 26.8f));
            yield return JumpAt(Vector3.forward, 2.5f);
            Assert.AreEqual("Room_P3", RoomName, "1.5 m sill is out of reach from the floor");
        }

        [UnityTest]
        public IEnumerator MainSolution_TheBoxOutOfPanelTwo_IntoPanelThree()
        {
            yield return Load();
            MovableBody box = Box;
            yield return Drive(new Vector3(0f, 0f, 2.6f));
            yield return CrossDoor(Vector3.forward);

            // "Before": push the box back out of panel 2 into the gallery.
            yield return Send(box, "Socket_P2_01", "Room_W");
            yield return CrossDoor(Vector3.back);
            Assert.AreEqual("Room_W", RoomName);
            yield return WaitUntil(() => box.IsGrounded && !box.IsBeingPushed, 3f);

            // Out from the wall (it stands just inside panel 2), along it to panel 3, then in.
            yield return PushStraight(box, Vector3.back, -1f);
            Vector3 b = box.transform.position;
            yield return PushTo(box, Vector3.right, new Vector3(3.6f, b.y, b.z));
            yield return Send(box, "Socket_W_03", "Room_P3");
            yield return CrossDoor(Vector3.forward);
            Assert.AreEqual("Room_P3", RoomName);

            // "After": the box under the hole, up and out.
            b = box.transform.position;
            yield return PushTo(box, Vector3.forward, new Vector3(21.75f, b.y, 27.45f));
            yield return ClimbOut(box, Vector3.forward, "Room_G");
            yield return OntoGoal(new Vector3(0f, 0f, 46f));
        }
    }

    /// <summary>
    /// #10 The Sun Comes Up Through the Floor (§8.2) on <c>Sandbox_Impossible_09</c>: A sits on the basement B, which
    /// has no sky. FOLD A's floor to B's floor and the skylight's beam goes down into A's floor and comes up out of B's,
    /// onto the paper flower on B's ceiling, which powers B's exit. A box on A's panel shades it in plain sight.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SandboxImpossible09PlayTests : ImpossibleBatch3Fixture
    {
        protected override string SceneName => "Sandbox_Impossible_09";
        static MovableBody Box => BoxById("Box_A");

        IEnumerator DownToB()
        {
            yield return Drive(new Vector3(2.8f, 4.5f, 2f));
            yield return CrossDoor(Vector3.right);
            Assert.AreEqual("Room_B", RoomName);
        }

        IEnumerator BackToA()
        {
            yield return Drive(new Vector3(-2f, 0f, -3.1f));
            yield return CrossDoor(Vector3.back);
            Assert.AreEqual("Room_A", RoomName);
        }

        [UnityTest]
        public IEnumerator BothFloorPanelsAreLightOnly_AndTheBasementIsDark()
        {
            yield return Load();
            var plates = Object.FindObjectsByType<LightOnlyHatch>(FindObjectsSortMode.None).Select(h => h.SocketId).ToList();
            CollectionAssert.IsSupersetOf(plates, new[] { "Socket_A_F", "Socket_B_F" }, "nobody drops through either floor");
            yield return DownToB();
            yield return WaitSeconds(0.5f);
            Assert.IsFalse(Sensor("Sensor_B").IsActive, "no sun in the basement");
            Assert.IsFalse(G.IsPowered("Socket_B_02"));
        }

        [UnityTest]
        public IEnumerator MainSolution_FoldFloorToFloor_TheSunRisesOutOfTheFloor()
        {
            yield return Load();
            yield return DownToB();
            yield return BackToA();
            Assert.IsTrue(G.Socket("Socket_B_F").IsDiscovered && G.Socket("Socket_B_W").IsDiscovered);

            // The box on A's floor panel is in the beam you can see: it shades the panel.
            MovableBody box = Box;
            yield return Drive(new Vector3(-1.6f, 4.5f, -2.2f));
            yield return FoldByAim("Socket_A_F", new Vector3(-0.8f, 4.5f, -0.8f), "Socket_B_F");
            yield return WaitSeconds(0.6f);
            Assert.IsFalse(Sensor("Sensor_B").IsActive, "the box on the glass still shades the hatch");

            int capturesOfB = 0;
            void OnCapture(RoomShell room, Vector3 at)
            {
                if (room != null && room.RoomId == "Room_B" && Sensor("Sensor_B").IsActive) capturesOfB++;
            }
            MembraneThroughView.CaptureStarting += OnCapture;
            try
            {
                yield return PushTo(box, Vector3.right, new Vector3(2.2f, box.transform.position.y, 0f));
                yield return WaitUntil(() => Sensor("Sensor_B").IsActive, 2f);
                Assert.IsTrue(Sensor("Sensor_B").IsActive, "the flower on B's ceiling is lit");
                Assert.IsTrue(G.IsPowered("Socket_B_02"), "and powers B's exit");
                BeamSegment rising = BeamSegments().FirstOrDefault(s => s.RoomId == "Room_B");
                Assert.AreEqual("Room_B", rising.RoomId, "the beam reaches B");
                Assert.Greater(rising.To.y - rising.From.y, 3f, "in B it travels UP, out of the floor");
                yield return WaitSeconds(1.5f);
                Assert.Greater(capturesOfB, 0, "B is re-captured once lit: A's hatch film shows the lit flower");
            }
            finally { MembraneThroughView.CaptureStarting -= OnCapture; }

            yield return Drive(new Vector3(2.8f, 4.5f, 2f));
            yield return CrossDoor(Vector3.right);
            yield return Drive(new Vector3(-2f, 0f, 3.1f));
            yield return CrossDoor(Vector3.forward);
            Assert.AreEqual("Room_G", RoomName);
            yield return OntoGoal(new Vector3(0f, 0f, 46f));
        }

        [UnityTest]
        public IEnumerator FloorToWall_TheSunGoesFlatAcrossTheBasement()
        {
            yield return Load();
            yield return DownToB();
            yield return BackToA();
            MovableBody box = Box;
            yield return PushTo(box, Vector3.right, new Vector3(2.2f, box.transform.position.y, 0f));
            yield return Drive(new Vector3(-1.6f, 4.5f, -2.2f));
            yield return FoldByAim("Socket_A_F", new Vector3(-0.8f, 4.5f, -0.8f), "Socket_B_W");
            yield return WaitSeconds(0.6f);
            BeamSegment flat = BeamSegments().FirstOrDefault(s => s.RoomId == "Room_B");
            Assert.AreEqual("Room_B", flat.RoomId, "the beam reaches B through its wall panel");
            Assert.Less(Mathf.Abs(flat.To.y - flat.From.y), 0.05f, "and runs level across the room");
            Assert.IsFalse(Sensor("Sensor_B").IsActive, "the flower on the ceiling stays dark");
        }
    }

    /// <summary>
    /// #11 Next Door All Along (§8.3) on <c>Sandbox_Impossible_10</c>: four seamless doors take you from S to D; D's
    /// west wall is a cut panel whose other side is S itself, under a blackboard (cutCover). The box cannot go back the
    /// long way (D's door is on a dais); cutting straight through is the way home.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SandboxImpossible10PlayTests : ImpossibleBatch3Fixture
    {
        protected override string SceneName => "Sandbox_Impossible_10";
        static MovableBody Box => BoxById("Box_D");

        static Transform CollisionOf(string roomId, string name) =>
            Object.FindObjectsByType<RoomShell>(FindObjectsSortMode.None).Single(r => r.RoomId == roomId)
                .transform.Find(GreyboxRoomBuilder.CollisionName + "/" + name);

        static Transform GeometryOf(string roomId, string name) =>
            Object.FindObjectsByType<RoomShell>(FindObjectsSortMode.None).Single(r => r.RoomId == roomId)
                .transform.Find(GreyboxRoomBuilder.GeometryName + "/" + name);

        [UnityTest]
        [Exhaustive] // 73 s under load (2026-12-07 audit)
        public IEnumerator FromS_TheBlackboardHidesTheCut_AndCannotBeCut()
        {
            yield return Load();
            string cover = GreyboxRoomSolver.CutCoverName("Socket_S_C");
            Assert.IsTrue(GeometryOf("Room_S", cover).GetComponent<Renderer>().enabled, "S's side starts under a board");
            Assert.IsTrue(CollisionOf("Room_S", cover).gameObject.activeSelf);
            Assert.IsNull(GeometryOf("Room_D", GreyboxRoomSolver.CutCoverName("Socket_D_C")), "D's side is a plain panel");
            yield return Drive(new Vector3(1.8f, 0f, 0.6f));
            string aimed = "unset";
            yield return HoldCut("Socket_S_C", new Vector3(3.8f, 1.1f, 0f), a => aimed = a);
            Assert.IsNull(aimed, "the board stops the aim: no cut from S");
            Assert.IsFalse(G.IsCut("Socket_S_C"));
        }

        [UnityTest]
        public IEnumerator MainSolution_TheLongWayRound_ThenCutStraightBackIntoS()
        {
            yield return Load();
            int seamless = Traversal.SeamlessPassCount;
            // S → R1 → R2 → R3 → D: four seamless doors, two of them turning you round.
            yield return Drive(new Vector3(0f, 0f, -3.2f));
            yield return CrossDoor(Vector3.back);
            Assert.AreEqual("Room_R1", RoomName);
            yield return Drive(new Vector3(-30f, 0f, 5.2f));
            yield return CrossDoor(Vector3.forward);
            Assert.AreEqual("Room_R2", RoomName);
            yield return Drive(new Vector3(-35.2f, 0f, 30f));
            yield return CrossDoor(Vector3.left);
            Assert.AreEqual("Room_R3", RoomName);
            yield return Drive(new Vector3(-39.8f, 0f, 0f));
            yield return CrossDoor(Vector3.right);
            Assert.AreEqual("Room_D", RoomName);
            Assert.AreEqual(seamless + 4, Traversal.SeamlessPassCount, "every door on the way is seamless");

            // Off the dais (the box can never get up it), to the west wall's dashed line.
            yield return Drive(new Vector3(Motor.FeetPosition.x, Motor.FeetPosition.y, 1.4f));
            yield return Drive(new Vector3(6.2f, 0f, 1.4f));
            string aimed = null;
            yield return HoldCut("Socket_D_C", new Vector3(4.6f, 1.1f, 0f), a => aimed = a);
            Assert.AreEqual("Socket_D_C", aimed);
            Assert.IsTrue(G.IsCut("Socket_S_C"), "cut through to S");
            string cover = GreyboxRoomSolver.CutCoverName("Socket_S_C");
            Assert.IsFalse(CollisionOf("Room_S", cover).gameObject.activeSelf, "the blackboard fell");
            Assert.IsFalse(GeometryOf("Room_S", cover).GetComponent<Renderer>().enabled);

            // The box goes straight through into S (a real opening: no traversal) and on to the high exit.
            MovableBody box = Box;
            int traversals = Traversal.TraversalCount;
            yield return PushTo(box, Vector3.left, new Vector3(-3.45f, box.transform.position.y, 0f));
            Assert.AreEqual("Room_S", box.Room.RoomId, "next door all along");
            Assert.AreEqual("Room_S", RoomName);
            Assert.AreEqual(traversals, Traversal.TraversalCount, "walked, not traversed");
            yield return ClimbOut(box, Vector3.left, "Room_G");
            yield return OntoGoal(new Vector3(0f, 0f, 51f));
        }
    }

    /// <summary>
    /// #12 The Sixth Floor + #8 the map slips (§8.4) on <c>Sandbox_Impossible_11</c>: a five-storey block (count the
    /// windows from the yard); the stairwell goes on to a door "onto the roof" that opens into classroom 601, really far
    /// away. The scanner plan draws 601 over 501 (room planOffset) and reads "level 6 / 5".
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SandboxImpossible11PlayTests : ImpossibleBatch3Fixture
    {
        protected override string SceneName => "Sandbox_Impossible_11";

        IEnumerator ClimbTo(int storeys)
        {
            for (int k = 0; k < storeys; k++)
            {
                float y0 = 4f * k;
                yield return Drive(new Vector3(8f, y0, -2.7f));
                yield return Drive(new Vector3(8f, y0 + 2f, 3.3f));
                yield return Drive(new Vector3(11f, y0 + 2f, 3.3f));
                yield return Drive(new Vector3(11f, y0 + 4f, -3.2f));
                Assert.AreEqual(y0 + 4f, Motor.FeetPosition.y, 0.1f, $"up storey {k + 1}");
            }
        }

        IEnumerator ShowMap()
        {
            Scanner.Toggle();
            yield return null;
            Scanner.Toggle();
            yield return WaitSeconds(0.3f);
            Assert.IsTrue(Scanner.ShowingMap, "scanner on its plan page");
        }

        [UnityTest]
        public IEnumerator MainSolution_UpOntoTheRoof_IsTheSixthFloor()
        {
            yield return Load();
            yield return Drive(new Vector3(9.5f, 0f, -6.4f));
            yield return CrossDoor(Vector3.forward);
            Assert.AreEqual("Room_ST", RoomName);
            yield return ClimbTo(5);
            Assert.AreEqual("Room_ST", RoomName);

            int seamless = Traversal.SeamlessPassCount;
            yield return Drive(new Vector3(7.3f, 20f, -3.6f));
            yield return CrossDoor(Vector3.left);
            Assert.AreEqual("Room_601", RoomName, "the door onto the roof is a sixth-floor classroom");
            Assert.AreEqual(seamless + 1, Traversal.SeamlessPassCount, "no veil");
            Assert.Less(Motor.FeetPosition.y, 0.5f, "601 is really at ground level, far away");
            yield return WaitSeconds(1f);
            Assert.AreEqual("Room_601", RoomName, "not treated as falling out of the level");

            // #8: the plan says sixth floor of five, drawn right over 501.
            yield return ShowMap();
            StringAssert.Contains("storey 6/5", Scanner.MapText);
            FloorPlanModel.MapRoom here = Scanner.Plan.Rooms.Single(r => r.RoomId == "Room_601");
            Assert.IsTrue(here.Current);
            Assert.AreEqual(-6f, here.Rect.xMin, 0.01f, "drawn where 501 is (x)");
            Assert.AreEqual(-5f, here.Rect.yMin, 0.01f, "drawn where 501 is (z)");
            Scanner.Toggle();

            yield return OntoGoal(new Vector3(57f, 0f, 2f));
        }

        [UnityTest]
        public IEnumerator FifthFloor_ThePlanCountsFive()
        {
            yield return Load();
            yield return Drive(new Vector3(9.5f, 0f, -6.4f));
            yield return CrossDoor(Vector3.forward);
            yield return ClimbTo(4);
            yield return Drive(new Vector3(7.3f, 16f, -3.6f));
            yield return CrossDoor(Vector3.left);
            Assert.AreEqual("Room_501", RoomName);
            yield return ShowMap();
            StringAssert.Contains("storey 5/5", Scanner.MapText, "501 is the top of a five-storey block");
        }
    }

    /// <summary>
    /// #13 Every Door Faces North (§8.5) on <c>Sandbox_Impossible_12</c>: whichever door of the cross-shaped hall you
    /// take, you come into the yard through one of four doors side by side in its south wall, facing north. The box is
    /// in the wrong lane; the hall turns it.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SandboxImpossible12PlayTests : ImpossibleBatch3Fixture
    {
        protected override string SceneName => "Sandbox_Impossible_12";
        static MovableBody Box => BoxById("Box_Y");
        static readonly float[] Lanes = { -4.2f, -1.4f, 1.4f, 4.2f };

        [UnityTest]
        public IEnumerator EveryDoorOfTheHall_ComesOutFacingNorth()
        {
            yield return Load();
            Vector3[] dirs = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };
            for (int i = 0; i < 4; i++)
            {
                yield return Drive(dirs[i] * 2.6f);
                yield return CrossDoor(dirs[i]);
                Assert.AreEqual("Room_Y", RoomName);
                Assert.Greater(Motor.transform.forward.z, 0.7f, $"door {i + 1}: facing north in the yard");
                Assert.AreEqual(Lanes[i], Motor.FeetPosition.x, 0.8f, $"hall door {i + 1} is yard door {i + 1}");
                yield return CrossDoor(Vector3.back);
                Assert.AreEqual("Room_X", RoomName);
                yield return Drive(Vector3.zero);
            }
        }

        [UnityTest]
        public IEnumerator MainSolution_TheHallTurnsTheBoxNorth()
        {
            yield return Load();
            // East out of the hall: north into the yard (lane 2).
            yield return Drive(new Vector3(2.6f, 0f, 0f));
            yield return CrossDoor(Vector3.right);
            Assert.AreEqual("Room_Y", RoomName);
            Assert.Greater(Motor.transform.forward.z, 0.7f, "went out east, came in facing north");

            // Over the curbs to lane 4, behind the box, and push it south out of the yard...
            MovableBody box = Box;
            yield return Drive(new Vector3(Lanes[1], 0f, 27f));
            yield return JumpAt(Vector3.right, 1.6f);
            yield return JumpAt(Vector3.right, 1.6f);
            yield return Send(box, "Socket_Y_4", "Room_X");
            Assert.Less(box.transform.position.x, -2f, "...it comes into the hall at the west door");
            Assert.AreEqual(0f, box.transform.position.z, 0.3f, "on the hall's east-west line");
            yield return CrossDoor(Vector3.back);
            Assert.AreEqual("Room_X", RoomName);

            // ...on across the hall and out of the east door: into lane 2, heading north.
            yield return WaitUntil(() => box.IsGrounded && !box.IsBeingPushed, 3f);
            yield return Send(box, "Socket_X_E", "Room_Y");
            Assert.AreEqual(Lanes[1], box.transform.position.x, 0.3f, "lane 2, the plate's lane");
            // The box stands just inside the yard's door: follow it through and push on from behind (no room to walk round).
            yield return CrossDoor(Vector3.right);
            Assert.AreEqual("Room_Y", RoomName);
            yield return PushStraight(box, Vector3.forward, 28.6f);
            yield return WaitUntil(() => G.IsPowered("Socket_Y_X"), 2f);
            Assert.IsTrue(G.IsPowered("Socket_Y_X"), "the box on the plate opens the exit");

            // Hop into lane 3 and out.
            yield return Drive(new Vector3(-0.6f, 0f, 26.5f));
            yield return JumpAt(Vector3.right, 0.5f);
            Assert.Greater(Motor.FeetPosition.x, 0.4f, "over the middle curb");
            yield return Drive(new Vector3(Lanes[2], 0f, 28.8f));
            yield return CrossDoor(Vector3.forward);
            Assert.AreEqual("Room_G", RoomName);
            yield return OntoGoal(new Vector3(0f, 0f, 46f));
        }
    }

    /// <summary>
    /// #14 The Sideways Chute (§8.6) on <c>Sandbox_Impossible_13</c>: room B, behind A's window, lies on its side
    /// (gravity −X). A box pushed into B's high door falls "down" B, which from A's window is a box flying west, level,
    /// over the curb it could never be pushed across.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SandboxImpossible13PlayTests : ImpossibleBatch3Fixture
    {
        protected override string SceneName => "Sandbox_Impossible_13";
        static MovableBody Box => BoxById("Box_A");

        [UnityTest]
        public IEnumerator TheCurbStopsTheBox_NotThePlayer()
        {
            yield return Load();
            MovableBody box = Box;
            yield return C2AAutoplay.ApproachBox(Motor, Camera, box, Vector3.left, Check);
            AssertChecks();
            yield return JumpAt(Vector3.left, 4f, jump: false);
            Assert.Greater(box.transform.position.x, 0.6f, $"the 0.6 m curb stops the box ({box.transform.position})");
            yield return JumpAt(Vector3.left, 1.5f);
            Assert.Less(Motor.FeetPosition.x, -0.3f, "the player hops it");
        }

        [UnityTest]
        public IEnumerator MainSolution_TheBoxFliesWestPastTheWindow()
        {
            yield return Load();
            MovableBody box = Box;
            var path = new List<Vector3>();
            yield return Send(box, "Socket_A_N", "Room_B");
            float end = Time.time + 4f;
            while (Time.time < end && !(box.IsGrounded && box.transform.position.x < -6f))
            {
                path.Add(box.transform.position);
                yield return null;
            }
            Assert.IsTrue(box.IsGrounded, $"the box landed ({box.transform.position})");
            Assert.AreEqual(-7f, box.transform.position.x, 0.1f, "on B's floor = its west end");
            float minY = path.Min(p => p.y), maxY = path.Max(p => p.y);
            Assert.Less(maxY - minY, 0.3f, "seen from A it flew level, not down");
            Assert.IsTrue(path.Any(p => p.x > 3f) && path.Any(p => Mathf.Abs(p.x) < 0.5f),
                "it crossed the line of the curb, behind A's window");

            // Follow it (a sideways fall: seamless, B's up is +X), push it back out of B's other door.
            int seamless = Traversal.SeamlessPassCount;
            yield return Drive(new Vector3(5.1f, 0f, 2.2f));
            yield return CrossDoor(Vector3.forward);
            Assert.AreEqual("Room_B", RoomName);
            Assert.AreEqual(seamless + 1, Traversal.SeamlessPassCount);
            yield return WaitUntil(() => Motor.IsGrounded && Motor.FeetPosition.x < -7f, 4f);
            Assert.Greater(Vector3.Dot(Motor.Up, Vector3.right), 0.99f, "in B up is +X");
            yield return Send(box, "Socket_B_2", "Room_A");
            yield return CrossDoor(Graph.FrameOf("Socket_B_2").Normal);
            Assert.AreEqual("Room_A", RoomName);
            Assert.Less(Motor.FeetPosition.x, -4.5f, "west of the curb");

            // Under the high exit in A's west wall, up and out.
            yield return WaitUntil(() => box.IsGrounded && !box.IsBeingPushed, 3f);
            yield return PushStraight(box, Vector3.back, 0f);
            Vector3 b = box.transform.position;
            yield return PushTo(box, Vector3.left, new Vector3(-7.45f, b.y, 0f));
            yield return ClimbOut(box, Vector3.left, "Room_G");
            yield return OntoGoal(new Vector3(0f, 0f, 51f));
        }
    }
}
