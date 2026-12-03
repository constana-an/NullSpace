using System.Collections;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Impossible-space moment 1 (Documentation/GDD/Impossible_Spaces_v0.1.md §1) on <c>Sandbox_Impossible_01</c>:
    /// a 3.6 m shed in an exterior yard whose south and north doors (two standing doors) are the south and north doors of
    /// a 24 × 10 × 32 m hall (x = 38). A 3.5 m barrier splits the hall; the EXIT is behind it. The way past the barrier is
    /// outside: out of the hall, round the shed, in through the shed's back.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SandboxImpossible01PlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Sandbox_Impossible_01";

        static MembraneThroughView View => Object.FindAnyObjectByType<MembraneThroughView>();

        [UnityTest]
        public IEnumerator ShedFilmShowsTheHall()
        {
            yield return LoadAndSettle();
            Assert.IsNotNull(View, "greybox impossible sandboxes get see-through films (GreyboxThroughView.json)");
            yield return WaitUntil(() => View.HasViewFor("Socket_Y_01"), 3f);
            Assert.IsTrue(View.HasViewFor("Socket_Y_01"), "the shed's south film shows the hall");
            Assert.IsTrue(View.HasViewFor("Socket_Y_03"), "the shed's north film shows the hall");
        }

        [UnityTest]
        public IEnumerator BarrierInside_ShortcutOutside_ReachesExit()
        {
            yield return LoadAndSettle();
            int n = Traversal.TraversalCount, seamless = Traversal.SeamlessPassCount;

            // In through the shed's front: the hall's south end, walking north (seamless).
            yield return WalkThrough(new Vector3(0f, 0f, 3f), n + 1);
            Assert.AreEqual("Room_HALL", RoomName);
            Assert.Less(Motor.FeetPosition.z, -10f, "south end of the hall");
            Assert.Greater(Motor.transform.forward.z, 0.5f, "still walking north");
            Assert.AreEqual(seamless + 1, Traversal.SeamlessPassCount, "no veil: same gravity on both sides");

            // The barrier cannot be climbed.
            yield return WalkTo(new Vector3(38f, 0f, 2.6f), 0.35f, 10f);
            yield return PushAgainst(new Vector3(38f, 0f, 9f), 2.5f, jump: true);
            Assert.Less(Motor.FeetPosition.z, 3.7f, "still on the south side of the barrier");
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State);

            // Back out the way we came: out of the shed's front, facing south.
            yield return WalkThrough(new Vector3(38f, 0f, -20f), n + 2, 12f);
            Assert.AreEqual("Room_Y", RoomName);
            Assert.Less(Motor.FeetPosition.z, -1.8f, "came out on the shed's south side");
            Assert.Less(Motor.transform.forward.z, -0.5f, "walking away from the shed");

            // Round the shed (a few metres outside) and in through its back: the hall's north end, past the barrier.
            yield return WalkTo(new Vector3(3.2f, 0f, -3.6f), 0.3f);
            yield return WalkTo(new Vector3(3.2f, 0f, 3.6f), 0.3f);
            yield return WalkTo(new Vector3(0f, 0f, 3.6f), 0.3f);
            yield return WalkThrough(new Vector3(0f, 0f, -3f), n + 3);
            Assert.AreEqual("Room_HALL", RoomName);
            Assert.Greater(Motor.FeetPosition.z, 10f, "north end of the hall, beyond the barrier");
            Assert.Less(Motor.transform.forward.z, -0.5f, "walking south into the hall");
            yield return WalkOntoGoal();
        }
    }

    /// <summary>
    /// Impossible-space moment 2 (§2) on <c>Sandbox_Impossible_02</c>: a corridor of 1.5 m drops (too high to climb)
    /// whose east door (floor level) is joined to its own west door (4.65 m up, on the top ledge): walking down and out
    /// of the bottom brings you back in at the top. The exit (S_03 → G) is on the top ledge.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SandboxImpossible02PlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Sandbox_Impossible_02";

        static MembraneThroughView View => Object.FindAnyObjectByType<MembraneThroughView>();

        [UnityTest]
        public IEnumerator SelfJoinedFilmsShowTheirOwnCorridor()
        {
            yield return LoadAndSettle();
            Assert.IsNotNull(View);
            Assert.IsTrue(View.AllowSameRoom, "opted-in sandbox");
            yield return WaitUntil(() => View.HasViewFor("Socket_S_01") && View.SameRoomRecaptures >= View.SameRoomDepth, 4f);
            Assert.IsTrue(View.HasViewFor("Socket_S_01"), "bottom film shows the corridor from the top");
            Assert.IsTrue(View.HasViewFor("Socket_S_02"), "top film shows the corridor from the bottom");
            Assert.AreEqual(View.SameRoomDepth, View.SameRoomRecaptures, "the film is re-captured inside itself, then stops");
            int captures = View.CaptureCount;
            yield return WaitSeconds(0.5f);
            Assert.AreEqual(captures, View.CaptureCount, "no re-capture while nothing changes");
        }

        [UnityTest]
        public IEnumerator GoingDownIsGoingUp()
        {
            yield return LoadAndSettle();
            int n = Traversal.TraversalCount;

            // The drops face the player: 1.5 m is too high to jump (1.2 m was climbable: apex 1.1 + step).
            yield return PushAgainst(new Vector3(-12f, 0f, 0f), 2.5f, jump: true);
            Assert.Less(Motor.FeetPosition.y, 0.3f, "still on the ground floor");
            Assert.Greater(Motor.FeetPosition.x, 5.5f);

            // Away from the exit, down and out: back in at the top.
            yield return WalkThrough(new Vector3(14f, 0f, 0f), n + 1);
            Assert.AreEqual("Room_S", RoomName);
            Assert.Greater(Motor.FeetPosition.y, 4.3f, "on the top ledge");
            Assert.Less(Motor.FeetPosition.x, -9f, "at the west end");
            Assert.Greater(Motor.transform.forward.x, 0.5f, "still walking east");

            // A second lap: down every drop, out of the bottom, in at the top again.
            yield return WalkThrough(new Vector3(14f, 0f, 0f), n + 2, 12f);
            Assert.Greater(Motor.FeetPosition.y, 4.3f, "the loop returns to the top every time");

            // The exit door is beside the top ledge.
            yield return WalkTo(new Vector3(-9f, 4.5f, 0.6f), 0.3f);
            yield return WalkThrough(new Vector3(-9f, 4.5f, 6f), n + 3);
            Assert.AreEqual("Room_G", RoomName);
            yield return WalkOntoGoal();
        }
    }

    /// <summary>
    /// Impossible-space moment 3 (§3) on <c>Sandbox_Impossible_03</c>: room B lies on its side (gravity −X, its floor a
    /// glass "window" facing room A's window). Seen from A it is a shaft with a box stuck to the glass; through A's
    /// north door (a seamless, gravity-compatible crossing onto B's sideways door) it is a level corridor with the box
    /// on the floor. The box, pushed back through the door, lands upright in A and is the step to A's high exit.
    /// </summary>
    /// <summary>Robot helpers shared by the impossible-space sandboxes that drive the motor directly (box pushing).</summary>
    public abstract class ImpossibleRobotFixture : LevelRobotFixture
    {
        protected static MovableBody BoxById(string id) => System.Linq.Enumerable.First(MovableBody.All, b => b.Id == id);

        protected IEnumerator Load()
        {
            yield return LoadAndSettle();
            Motor.GetComponent<PlayerInputController>().enabled = false;
            Motor.ClearInput();
        }

        protected IEnumerator Drive(Vector3 feet)
        {
            Camera.SetPitch(0f);
            yield return ObjectPushRobot.WalkTo(Motor, Camera, feet, 0.05f, Time.time + 12f);
            Assert.Less(Vector3.ProjectOnPlane(feet - Motor.FeetPosition, Motor.Up).magnitude, 0.16f,
                $"walk to {feet}; actual {Motor.FeetPosition}");
        }

        /// <summary>Faces <paramref name="direction"/> and walks (optionally jumping) until one door is crossed.</summary>
        protected IEnumerator CrossDoor(Vector3 direction, bool jump = false, float timeout = 6f)
        {
            int count = Traversal.TraversalCount;
            float end = Time.time + timeout, nextJump = 0f;
            try
            {
                while (Traversal.TraversalCount == count && Time.time < end)
                {
                    if (!Traversal.IsTransitioning)
                    {
                        float angle = ObjectPushRobot.TurnToward(Motor, Camera, direction);
                        Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                        if (jump && Time.time >= nextJump && Motor.IsGrounded) { Motor.RequestJump(); nextJump = Time.time + 0.5f; }
                    }
                    yield return null;
                }
                float more = Time.time + 0.35f;
                while (Time.time < more) yield return null;
            }
            finally { Motor.ClearInput(); }
            yield return WaitSeconds(0.4f);
            Assert.AreEqual(count + 1, Traversal.TraversalCount, $"crossed a door toward {direction} (feet {Motor.FeetPosition})");
        }

        protected IEnumerator JumpAt(Vector3 direction, float seconds, bool jump = true)
        {
            int count = Traversal.TraversalCount;
            float end = Time.time + seconds, nextJump = 0f;
            try
            {
                while (Time.time < end)
                {
                    float angle = ObjectPushRobot.TurnToward(Motor, Camera, direction);
                    Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                    if (jump && Time.time >= nextJump && Motor.IsGrounded) { Motor.RequestJump(); nextJump = Time.time + 0.5f; }
                    yield return null;
                }
            }
            finally { Motor.ClearInput(); }
            yield return WaitSeconds(0.4f);
            Assert.AreEqual(count, Traversal.TraversalCount, "no door crossed");
        }

        /// <summary>The player's right hand points at the yard (world origin) of the ring in Sandbox_Impossible_04.</summary>
        protected static bool CentreOnRight()
        {
            Vector3 toCentre = Vector3.ProjectOnPlane(-Motor.transform.position, Vector3.up).normalized;
            return Vector3.Dot(toCentre, Motor.transform.right) > 0.7f;
        }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SandboxImpossible03PlayTests : ImpossibleRobotFixture
    {
        protected override string SceneName => "Sandbox_Impossible_03";

        static MovableBody Box => BoxById("Box_B");

        [UnityTest]
        public IEnumerator BoxRestsOnTheGlassWall_AndTheRoomIsLevelInside()
        {
            yield return Load();
            MovableBody box = Box;
            Assert.AreEqual("Room_B", box.Room.RoomId);
            yield return WaitUntil(() => box.IsGrounded, 3f);
            Assert.IsTrue(box.IsGrounded, $"the box rests on B's floor = the glass wall facing A ({box.transform.position})");
            Assert.AreEqual(5.75f, box.transform.position.x, 0.15f, "on the glass (B's west wall, x = 5.25; the pane sits in the wall)");

            int seamless = Traversal.SeamlessPassCount;
            yield return Drive(new Vector3(-2.4f, 0f, 2.2f));
            yield return CrossDoor(Vector3.forward);
            Assert.AreEqual("Room_B", RoomName);
            Assert.AreEqual(seamless + 1, Traversal.SeamlessPassCount, "rigid map is gravity compatible: no veil");
            Assert.Greater(Vector3.Dot(Motor.Up, Vector3.right), 0.99f, "in B 'up' is world +X");
            yield return WaitSeconds(0.3f);
            Assert.IsTrue(Motor.IsGrounded, "standing on B's floor (world: a wall)");
            Assert.AreEqual(5.25f, Motor.FeetPosition.x, 0.05f);
        }

        [UnityTest]
        public IEnumerator HighExitNeedsTheBox()
        {
            yield return Load();
            // Without the box: A_02's sill is 1.5 m up.
            yield return Drive(new Vector3(2.2f, 0f, 2.8f));
            yield return JumpAt(Vector3.forward, 2.5f);
            Assert.AreEqual("Room_A", RoomName, "1.5 m sill is out of reach from the floor");
        }

        [UnityTest]
        public IEnumerator FetchTheSidewaysBox_ClimbOut()
        {
            yield return Load();
            MovableBody box = Box;

            // A → B (seamless), then push the box "south" along B's level floor, back through the door.
            yield return Drive(new Vector3(-2.4f, 0f, 2.2f));
            yield return CrossDoor(Vector3.forward);
            Assert.AreEqual("Room_B", RoomName);
            Vector3 axis = Graph.FrameOf("Socket_B_01").Normal;
            bool ok = true;
            string why = "";
            yield return C2AAutoplay.ApproachBox(Motor, Camera, box, axis, (o, w) => { ok &= o; if (!o) why = w; });
            Assert.IsTrue(ok, why);
            var outcome = ObjectPushRobot.Outcome.TimedOut;
            yield return ObjectPushRobot.PushThrough(Motor, Camera, Graph, box, "Socket_B_01", 15f, o => outcome = o);
            Assert.AreEqual(ObjectPushRobot.Outcome.Traversed, outcome, box.Traversal.LastRejection.ToString());
            Assert.AreEqual("Room_A", box.Room.RoomId, "the box came out of A's north door");
            yield return WaitUntil(() => box.IsGrounded, 4f);
            Assert.IsTrue(box.IsGrounded);
            Assert.AreEqual(0.5f, box.transform.position.y, 0.03f, "upright on A's floor: B's floor was a floor all along");

            // Follow it (seamless, B's up +X becomes A's up +Y).
            yield return CrossDoor(axis);
            Assert.AreEqual("Room_A", RoomName);
            Assert.Greater(Motor.Up.y, 0.99f);

            // Under the high exit, against the wall, then jump onto the box and on into the door.
            Vector3 target = new Vector3(2.2f, box.transform.position.y, box.transform.position.z);
            yield return C2AAutoplay.PushTo(Motor, Camera, box, Vector3.right, target, (o, w) => { ok &= o; if (!o) why = w; });
            Assert.IsTrue(ok, why);
            target = new Vector3(box.transform.position.x, box.transform.position.y, 3.45f);
            yield return C2AAutoplay.PushTo(Motor, Camera, box, Vector3.forward, target, (o, w) => { ok &= o; if (!o) why = w; });
            Assert.IsTrue(ok, why);
            Vector3 b = box.transform.position;
            yield return Drive(new Vector3(b.x, 0f, b.z - 1.5f));
            Debug.Log($"[ImpossibleTest] climb: feet {Motor.FeetPosition} box {b}");
            yield return CrossDoor(Vector3.forward, jump: true);
            Assert.AreEqual("Room_G", RoomName);
            yield return Drive(new Vector3(0f, 0f, 41f));
            yield return WaitUntil(() => Puzzle.State != PuzzleState.Playing, 2f);
            Assert.AreNotEqual(PuzzleState.Playing, Puzzle.State, "EXIT reached");
        }
    }

    /// <summary>
    /// Impossible-space moment 4 (Documentation/GDD/Impossible_Spaces_v0.1.md §7.1) on <c>Sandbox_Impossible_04</c>: four
    /// corridors round a walled yard with a tower, but E's south door is joined to W's south door, so going round with the
    /// tower always on your right takes three corners, not four (S, seen through the yard, is never walked). The box in E
    /// cannot climb E's 0.5 m landing back to N; the only way to the high exit in N is round the missing side.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SandboxImpossible04PlayTests : ImpossibleRobotFixture
    {
        protected override string SceneName => "Sandbox_Impossible_04";

        static MovableBody Box => BoxById("Box_E");

        [UnityTest]
        public IEnumerator ThreeRightAnglesBackToTheStart()
        {
            yield return Load();
            int seamless = Traversal.SeamlessPassCount;
            Assert.AreEqual("Room_N", RoomName);
            Assert.IsTrue(CentreOnRight(), "N, walking east: the yard is on the right");

            yield return Drive(new Vector3(4.6f, 0f, 8f));
            yield return CrossDoor(Vector3.right);
            Assert.AreEqual("Room_E", RoomName);
            Assert.IsTrue(CentreOnRight(), "E, walking south: the yard is on the right");

            // Round the box, down the corridor and out of the south end.
            yield return Drive(new Vector3(9.3f, 0f, 1.5f));
            yield return Drive(new Vector3(9.3f, 0f, -3f));
            yield return Drive(new Vector3(8f, 0f, -4.6f));
            yield return CrossDoor(Vector3.back);
            Assert.AreEqual("Room_W", RoomName, "E's south end opens into W: S is skipped");
            Assert.Greater(Motor.transform.forward.z, 0.7f, "walking north in W");
            Assert.IsTrue(CentreOnRight(), "W, walking north: the yard is still on the right");

            yield return Drive(new Vector3(-8f, 0f, 4.6f));
            yield return CrossDoor(Vector3.forward);
            Assert.AreEqual("Room_N", RoomName, "three corners and back in the first corridor");
            Assert.Less(Motor.FeetPosition.x, -3f, "at its west end, where we started");
            Assert.Greater(Motor.transform.forward.x, 0.7f, "facing east again");
            Assert.IsTrue(CentreOnRight());
            Assert.AreEqual(seamless + 3, Traversal.SeamlessPassCount, "every corner is seamless");
        }

        [UnityTest]
        public IEnumerator HighExitNeedsTheBox_AndTheBoxCannotClimbTheLanding()
        {
            yield return Load();
            yield return Drive(new Vector3(-2f, 0f, 9.2f));
            yield return JumpAt(Vector3.forward, 2.5f);
            Assert.AreEqual("Room_N", RoomName, "1.5 m sill is out of reach from the floor");

            // Into E; push the box north against the landing: it stops at the 0.5 m step.
            yield return Drive(new Vector3(4.6f, 0f, 8f));
            yield return CrossDoor(Vector3.right);
            yield return Drive(new Vector3(9.3f, 0f, 1.5f));
            yield return Drive(new Vector3(9.3f, 0f, -3f));
            MovableBody box = Box;
            bool ok = true;
            string why = "";
            yield return C2AAutoplay.ApproachBox(Motor, Camera, box, Vector3.forward, (o, w) => { ok &= o; if (!o) why = w; });
            Assert.IsTrue(ok, why);
            yield return JumpAt(Vector3.forward, 3f, jump: false);
            Assert.AreEqual("Room_E", box.Room.RoomId);
            Assert.Less(box.transform.position.z, 3.0f, $"the landing (z 3.5) stops the box ({box.transform.position})");
            Assert.AreEqual(0.5f, box.transform.position.y, 0.05f, "still on the floor");

            // The player can climb back up and leave the way they came.
            yield return Drive(new Vector3(9.4f, 0f, 2.8f));
            yield return JumpAt(Vector3.forward, 1.2f);
            Assert.Greater(Motor.FeetPosition.y, 0.4f, "jumped up onto the landing beside the box");
            yield return Drive(new Vector3(8f, 0.5f, 4.4f));
            yield return CrossDoor(Vector3.forward);
            Assert.AreEqual("Room_N", RoomName, "the landing is a jump, not a trap");
        }

        [UnityTest]
        public IEnumerator TheBoxGoesRoundTheMissingSide()
        {
            yield return Load();
            MovableBody box = Box;
            bool ok = true;
            string why = "";
            System.Action<bool, string> check = (o, w) => { ok &= o; if (!o) why = w; };

            yield return Drive(new Vector3(4.6f, 0f, 8f));
            yield return CrossDoor(Vector3.right);
            yield return Drive(new Vector3(8f, 0f, 2.2f));

            // E → W: out of E's south end, the box comes in at W's south end, travelling north.
            Vector3 axis = Graph.FrameOf("Socket_E_02").Normal;
            yield return C2AAutoplay.ApproachBox(Motor, Camera, box, axis, check);
            Assert.IsTrue(ok, why);
            var outcome = ObjectPushRobot.Outcome.TimedOut;
            yield return ObjectPushRobot.PushThrough(Motor, Camera, Graph, box, "Socket_E_02", 15f, o => outcome = o);
            Assert.AreEqual(ObjectPushRobot.Outcome.Traversed, outcome, box.Traversal.LastRejection.ToString());
            Assert.AreEqual("Room_W", box.Room.RoomId, "the box skipped S too");
            yield return CrossDoor(axis);
            Assert.AreEqual("Room_W", RoomName);

            // W → N: out of W's north end, in at N's west end, travelling east.
            axis = Graph.FrameOf("Socket_W_01").Normal;
            yield return C2AAutoplay.ApproachBox(Motor, Camera, box, axis, check);
            Assert.IsTrue(ok, why);
            outcome = ObjectPushRobot.Outcome.TimedOut;
            yield return ObjectPushRobot.PushThrough(Motor, Camera, Graph, box, "Socket_W_01", 15f, o => outcome = o);
            Assert.AreEqual(ObjectPushRobot.Outcome.Traversed, outcome, box.Traversal.LastRejection.ToString());
            Assert.AreEqual("Room_N", box.Room.RoomId);
            yield return CrossDoor(axis);
            Assert.AreEqual("Room_N", RoomName);

            // Under the high exit, against the north wall, then up.
            Vector3 target = new Vector3(-2f, box.transform.position.y, box.transform.position.z);
            yield return C2AAutoplay.PushTo(Motor, Camera, box, Vector3.right, target, check);
            Assert.IsTrue(ok, why);
            target = new Vector3(box.transform.position.x, box.transform.position.y, 9.45f);
            yield return C2AAutoplay.PushTo(Motor, Camera, box, Vector3.forward, target, check);
            Assert.IsTrue(ok, why);
            Vector3 b = box.transform.position;
            yield return Drive(new Vector3(b.x, 0f, b.z - 1.5f));
            yield return CrossDoor(Vector3.forward, jump: true);
            Assert.AreEqual("Room_G", RoomName);
            yield return Drive(new Vector3(0f, 0f, 31f));
            yield return WaitUntil(() => Puzzle.State != PuzzleState.Playing, 2f);
            Assert.AreNotEqual(PuzzleState.Playing, Puzzle.State, "EXIT reached");
        }
    }

    /// <summary>
    /// Impossible-space moment 5, box version (Documentation/GDD/Impossible_Spaces_v0.1.md §6.1, §7.2) on
    /// <c>Sandbox_Impossible_05</c>: a partition across corridor C has one opening, a standing door joined face-to-face
    /// to a standing door in twin corridor K. Through it you seem to carry on; turn round and K's partition has a second,
    /// plain opening that leads into K's far half, where the box is. The exit is high on C's south wall, so the box must
    /// go home. Pushed through the gate beside it, it lands in the closet behind C's partition (recoverable); only the
    /// way you came (the gap, then the gate) takes it to C.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SandboxImpossible05PlayTests : ImpossibleRobotFixture
    {
        protected override string SceneName => "Sandbox_Impossible_05";

        static MembraneThroughView View => Object.FindAnyObjectByType<MembraneThroughView>();
        static MovableBody Box => BoxById("Box_K");

        bool m_Ok = true;
        string m_Why = "";
        void Check(bool ok, string why) { m_Ok &= ok; if (!ok) m_Why = why; }

        [UnityTest]
        public IEnumerator GateFilmsShowTheTwin()
        {
            yield return Load();
            Assert.IsNotNull(View, "opted in to greybox see-through films");
            yield return WaitUntil(() => View.HasViewFor("Socket_C_01") && View.HasViewFor("Socket_K_01"), 3f);
            Assert.IsTrue(View.HasViewFor("Socket_C_01"), "C's opening shows K");
            Assert.IsTrue(View.HasViewFor("Socket_K_01"), "K's gate shows C behind you");
        }

        IEnumerator ThroughTheGate()
        {
            int seamless = Traversal.SeamlessPassCount;
            yield return Drive(new Vector3(1.75f, 0f, -1f));
            yield return CrossDoor(Vector3.forward);
            Assert.AreEqual("Room_K", RoomName);
            Assert.Less(Motor.FeetPosition.z, 2f, "in K's south half");
            Assert.Less(Motor.transform.forward.z, -0.7f, "carrying on (world: walking south)");
            Assert.AreEqual(seamless + 1, Traversal.SeamlessPassCount);
        }

        /// <summary>Through the gate, turn round, back through the plain gap: K's far half, beside the box.</summary>
        IEnumerator ToTheBox()
        {
            yield return ThroughTheGate();
            int n = Traversal.TraversalCount;
            yield return Drive(new Vector3(31.75f, 0f, -2f));
            yield return Drive(new Vector3(28.25f, 0f, 0f));
            yield return Drive(new Vector3(28.25f, 0f, 3.2f));
            Assert.AreEqual(n, Traversal.TraversalCount, "a plain gap, no door crossed");
            Assert.AreEqual("Room_K", RoomName);
            Assert.Greater(Motor.FeetPosition.z, 2f, "past the partition, in K's far half");
        }

        [UnityTest]
        public IEnumerator TheWayBackLeadsSomewhereElse()
        {
            yield return Load();
            yield return ToTheBox();
            Assert.AreEqual("Room_K", Box.Room.RoomId, "the box is in K's far half: you could not see it from home");
        }

        [UnityTest]
        public IEnumerator BackThroughTheSameOpeningIsHome()
        {
            yield return Load();
            yield return ThroughTheGate();
            yield return Drive(new Vector3(31.75f, 0f, -1.5f));
            yield return CrossDoor(Vector3.forward);
            Assert.AreEqual("Room_C", RoomName, "the opening you came through leads back");
            Assert.Less(Motor.FeetPosition.z, 2f, "on the spawn side");
            Assert.Less(Motor.transform.forward.z, -0.7f);
        }

        [UnityTest]
        public IEnumerator HighExitNeedsTheBox()
        {
            yield return Load();
            yield return Drive(new Vector3(1.75f, 0f, -6.8f));
            yield return JumpAt(Vector3.back, 2.5f);
            Assert.AreEqual("Room_C", RoomName, "1.5 m sill is out of reach from the floor");
        }

        [UnityTest]
        public IEnumerator BoxThroughTheGateBesideIt_LandsInTheCloset()
        {
            yield return Load();
            yield return ToTheBox();
            MovableBody box = Box;

            // East to the gate's line, then south through its back face (K_02): out of C's back face, into C's closet.
            yield return C2AAutoplay.PushTo(Motor, Camera, box, Vector3.right,
                new Vector3(31.75f, box.transform.position.y, box.transform.position.z), Check);
            Assert.IsTrue(m_Ok, m_Why);
            yield return C2AAutoplay.ApproachBox(Motor, Camera, box, Vector3.back, Check);
            Assert.IsTrue(m_Ok, m_Why);
            var outcome = ObjectPushRobot.Outcome.TimedOut;
            yield return ObjectPushRobot.PushThrough(Motor, Camera, Graph, box, "Socket_K_02", 15f, o => outcome = o);
            Assert.AreEqual(ObjectPushRobot.Outcome.Traversed, outcome, box.Traversal.LastRejection.ToString());
            Assert.AreEqual("Room_C", box.Room.RoomId);
            Assert.Greater(box.transform.position.z, 2f, "behind C's partition, not on the spawn side");

            // Not a trap: follow it, get behind it, push it back through the same gate (into K's far half again).
            yield return CrossDoor(Vector3.back);
            Assert.AreEqual("Room_C", RoomName);
            yield return C2AAutoplay.ApproachBox(Motor, Camera, box, Vector3.back, Check);
            Assert.IsTrue(m_Ok, m_Why);
            outcome = ObjectPushRobot.Outcome.TimedOut;
            yield return ObjectPushRobot.PushThrough(Motor, Camera, Graph, box, "Socket_C_02", 15f, o => outcome = o);
            Assert.AreEqual(ObjectPushRobot.Outcome.Traversed, outcome, box.Traversal.LastRejection.ToString());
            Assert.AreEqual("Room_K", box.Room.RoomId);
            Assert.Greater(box.transform.position.z, 2f, "back in K's far half");
        }

        [UnityTest]
        public IEnumerator BoxHome_ThroughTheGapThenTheGate()
        {
            yield return Load();
            yield return ToTheBox();
            MovableBody box = Box;

            // South through the plain gap (no door), east to the gate's line, north through the gate: C, heading south.
            yield return C2AAutoplay.PushTo(Motor, Camera, box, Vector3.back,
                new Vector3(box.transform.position.x, box.transform.position.y, -1.5f), Check);
            Assert.IsTrue(m_Ok, m_Why);
            Assert.AreEqual("Room_K", box.Room.RoomId, "the gap is not a door");
            yield return C2AAutoplay.PushTo(Motor, Camera, box, Vector3.right,
                new Vector3(31.75f, box.transform.position.y, box.transform.position.z), Check);
            Assert.IsTrue(m_Ok, m_Why);
            yield return C2AAutoplay.ApproachBox(Motor, Camera, box, Vector3.forward, Check);
            Assert.IsTrue(m_Ok, m_Why);
            var outcome = ObjectPushRobot.Outcome.TimedOut;
            yield return ObjectPushRobot.PushThrough(Motor, Camera, Graph, box, "Socket_K_01", 15f, o => outcome = o);
            Assert.AreEqual(ObjectPushRobot.Outcome.Traversed, outcome, box.Traversal.LastRejection.ToString());
            Assert.AreEqual("Room_C", box.Room.RoomId);
            Assert.Less(box.transform.position.z, 2f, "on the spawn side");
            yield return CrossDoor(Vector3.forward);
            Assert.AreEqual("Room_C", RoomName);

            // Against the south wall under the exit, then up.
            yield return C2AAutoplay.PushTo(Motor, Camera, box, Vector3.back,
                new Vector3(box.transform.position.x, box.transform.position.y, -7.45f), Check);
            Assert.IsTrue(m_Ok, m_Why);
            Vector3 b = box.transform.position;
            Assert.AreEqual(1.75f, b.x, 0.3f, "lined up with the exit");
            yield return Drive(new Vector3(b.x, 0f, b.z + 1.5f));
            yield return CrossDoor(Vector3.back, jump: true);
            Assert.AreEqual("Room_G", RoomName);
            yield return Drive(new Vector3(0f, 0f, -31f));
            yield return WaitUntil(() => Puzzle.State != PuzzleState.Playing, 2f);
            Assert.AreNotEqual(PuzzleState.Playing, Puzzle.State, "EXIT reached");
        }
    }

    /// <summary>
    /// Impossible-space moment 18 (Documentation/GDD/Impossible_Spaces_v0.1.md §9.2) on <c>Sandbox_Impossible_06</c>:
    /// #1's yard and hall, plus a fat pillar in the hall whose door (a standing door, front facing west) is the front of
    /// a gate standing in the yard. The shed is inside the yard and the hall is inside the shed; the yard is inside the
    /// hall's pillar. The box starts in the hall; the shed's front lands on a dais it cannot climb, so the only way out
    /// for it is the pillar. The EXIT is on a 1.5 m pedestal beside the gate.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SandboxImpossible06PlayTests : ImpossibleRobotFixture
    {
        protected override string SceneName => "Sandbox_Impossible_06";

        const float HallX = 38f;
        static MembraneThroughView View => Object.FindAnyObjectByType<MembraneThroughView>();
        static MovableBody Box => BoxById("Box_HALL");

        bool m_Ok = true;
        string m_Why = "";
        void Check(bool ok, string why) { m_Ok &= ok; if (!ok) m_Why = why; }

        [UnityTest]
        public IEnumerator PillarFilmShowsTheYard_GateFilmShowsTheHall()
        {
            yield return Load();
            Assert.IsNotNull(View, "opted in to greybox see-through films");
            yield return WaitUntil(() => View.HasViewFor("Socket_HALL_03") && View.HasViewFor("Socket_Y_05"), 3f);
            Assert.IsTrue(View.HasViewFor("Socket_HALL_03"), "the pillar's door shows the yard");
            Assert.IsTrue(View.HasViewFor("Socket_Y_05"), "the yard gate shows the hall");
        }

        /// <summary>Into the shed's front: the hall's south end, on the dais, walking north.</summary>
        IEnumerator IntoTheHall()
        {
            int seamless = Traversal.SeamlessPassCount;
            yield return Drive(new Vector3(0f, 0f, -3.2f));
            yield return CrossDoor(Vector3.forward);
            Assert.AreEqual("Room_HALL", RoomName);
            Assert.Less(Motor.FeetPosition.z, -13f, "south end of the hall");
            Assert.AreEqual(seamless + 1, Traversal.SeamlessPassCount);
            yield return Drive(new Vector3(HallX + 1f, 0f, -10f));
            Assert.Less(Motor.FeetPosition.y, 0.1f, "stepped down off the dais");
        }

        [UnityTest]
        public IEnumerator ThePillarOpensOntoTheYard()
        {
            yield return Load();
            yield return IntoTheHall();
            int seamless = Traversal.SeamlessPassCount;
            // Round the box to the pillar's front face, then east into the pillar.
            yield return Drive(new Vector3(HallX + 4.6f, 0f, -8f));
            yield return Drive(new Vector3(HallX + 4.6f, 0f, -6f));
            yield return CrossDoor(Vector3.right);
            Assert.AreEqual("Room_Y", RoomName, "inside the pillar is the yard");
            Assert.Greater(Motor.FeetPosition.x, 5.6f, "out of the gate's front, east of it");
            Assert.AreEqual(6f, Motor.FeetPosition.z, 1.2f);
            Assert.Greater(Motor.transform.forward.x, 0.7f, "still walking east");
            Assert.AreEqual(seamless + 1, Traversal.SeamlessPassCount, "no veil");
        }

        [UnityTest]
        public IEnumerator PedestalNeedsTheBox()
        {
            yield return Load();
            yield return Drive(new Vector3(3.5f, 0f, -7f));
            yield return Drive(new Vector3(3.5f, 0f, 1f));
            yield return Drive(new Vector3(7.2f, 0f, 1f));
            yield return Drive(new Vector3(7.2f, 0f, 6f));
            yield return JumpAt(Vector3.right, 2.5f);
            Assert.Less(Motor.FeetPosition.y, 1f, "1.5 m pedestal is out of reach from the ground");
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State);
        }

        [UnityTest]
        public IEnumerator BoxOutThroughThePillar_UpOntoThePedestal()
        {
            yield return Load();
            yield return IntoTheHall();
            MovableBody box = Box;

            yield return C2AAutoplay.ApproachBox(Motor, Camera, box, Vector3.right, Check);
            Assert.IsTrue(m_Ok, m_Why);
            var outcome = ObjectPushRobot.Outcome.TimedOut;
            yield return ObjectPushRobot.PushThrough(Motor, Camera, Graph, box, "Socket_HALL_03", 15f, o => outcome = o);
            Assert.AreEqual(ObjectPushRobot.Outcome.Traversed, outcome, box.Traversal.LastRejection.ToString());
            Assert.AreEqual("Room_Y", box.Room.RoomId, "the box came out of the yard gate");
            yield return CrossDoor(Vector3.right);
            Assert.AreEqual("Room_Y", RoomName);

            // Against the pedestal, then up: ground → box (1.0) → pedestal (1.5).
            // It usually slides out of the gate and stops against the pedestal by itself; push only if it fell short.
            if (box.transform.position.x < 7.25f)
            {
                yield return C2AAutoplay.PushTo(Motor, Camera, box, Vector3.right,
                    new Vector3(7.39f, box.transform.position.y, box.transform.position.z), Check);
                Assert.IsTrue(m_Ok, m_Why);
            }
            Vector3 b = box.transform.position;
            Assert.AreEqual(7.39f, b.x, 0.12f, "against the pedestal");
            Assert.AreEqual(6f, b.z, 0.3f, "lined up with the pedestal");
            yield return Drive(new Vector3(b.x - 1.5f, 0f, b.z));
            float end = Time.time + 5f, nextJump = 0f;
            try
            {
                while (Puzzle.State == PuzzleState.Playing && Time.time < end)
                {
                    float angle = ObjectPushRobot.TurnToward(Motor, Camera, Vector3.right);
                    Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                    if (Time.time >= nextJump && Motor.IsGrounded) { Motor.RequestJump(); nextJump = Time.time + 0.5f; }
                    yield return null;
                }
            }
            finally { Motor.ClearInput(); }
            Debug.Log($"[ImpossibleTest] climb: feet {Motor.FeetPosition} box {box.transform.position}");
            Assert.AreNotEqual(PuzzleState.Playing, Puzzle.State, "EXIT on the pedestal reached");
        }
    }

    /// <summary>
    /// Impossible-space moment 17 (Documentation/GDD/Impossible_Spaces_v0.1.md §9.1) on <c>Sandbox_Impossible_07</c>:
    /// the hall's two north doors open seamlessly onto twin rooms L and R that look the same from the door, but R is
    /// turned 180°. Doors can turn you round; the sun cannot: in L the skylight's shaft leans away from you, in R it leans
    /// back toward you. Each twin has a box on a sensor by its door; only in R does moving it let the sun in.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SandboxImpossible07PlayTests : ImpossibleRobotFixture
    {
        protected override string SceneName => "Sandbox_Impossible_07";

        static MembraneThroughView View => Object.FindAnyObjectByType<MembraneThroughView>();
        static LightSensor Sensor(string id) => System.Linq.Enumerable.Single(
            Object.FindObjectsByType<LightSensor>(FindObjectsSortMode.None), s => s.Id == id);

        bool m_Ok = true;
        string m_Why = "";
        void Check(bool ok, string why) { m_Ok &= ok; if (!ok) m_Why = why; }

        [UnityTest]
        public IEnumerator TwinFilmsShowTheirRooms_AndNothingIsLitYet()
        {
            yield return Load();
            Assert.IsNotNull(View, "opted in to greybox see-through films");
            yield return WaitUntil(() => View.HasViewFor("Socket_H_01") && View.HasViewFor("Socket_H_02"), 3f);
            Assert.IsTrue(View.HasViewFor("Socket_H_01"), "left door shows L");
            Assert.IsTrue(View.HasViewFor("Socket_H_02"), "right door shows R");
            yield return WaitSeconds(0.5f);
            Assert.IsFalse(Sensor("Sensor_L").IsActive);
            Assert.IsFalse(Sensor("Sensor_R").IsActive, "R's box shades its sensor");
            Assert.IsFalse(Graph.Graph.IsPowered("Socket_L_02"));
            Assert.IsFalse(Graph.Graph.IsPowered("Socket_R_02"));
        }

        IEnumerator Into(string door, float x, string room)
        {
            int seamless = Traversal.SeamlessPassCount;
            yield return Drive(new Vector3(x, 0f, 2.6f));
            yield return CrossDoor(Vector3.forward);
            Assert.AreEqual(room, RoomName);
            Assert.AreEqual(seamless + 1, Traversal.SeamlessPassCount, $"{door}: no veil");
        }

        IEnumerator BoxOffItsSensor(MovableBody box)
        {
            Vector3 p = box.transform.position;
            yield return C2AAutoplay.PushTo(Motor, Camera, box, Vector3.right, new Vector3(p.x + 1.6f, p.y, p.z), Check);
            Assert.IsTrue(m_Ok, m_Why);
            yield return WaitSeconds(0.6f);
        }

        [UnityTest]
        public IEnumerator LeftTwin_TheSunFallsAwayFromTheSensor()
        {
            yield return Load();
            yield return Into("Socket_H_01", -2.5f, "Room_L");
            Assert.Greater(Motor.transform.forward.z, 0.7f, "L is not turned: still facing world north");
            yield return BoxOffItsSensor(BoxById("Box_L"));
            Assert.IsFalse(Sensor("Sensor_L").IsActive, "the shaft lands by the far wall, not by the door");
            Assert.IsFalse(Graph.Graph.IsPowered("Socket_L_02"));
        }

        [UnityTest]
        public IEnumerator RightTwin_TheSunComesBackTowardYou_ThroughToTheExit()
        {
            yield return Load();
            yield return Into("Socket_H_02", 2.5f, "Room_R");
            Assert.Less(Motor.transform.forward.z, -0.7f, "R is turned: walking 'on' is world south, so the sun is behind you");
            MovableBody box = BoxById("Box_R");
            yield return BoxOffItsSensor(box);
            Assert.IsTrue(Sensor("Sensor_R").IsActive, "the shaft leans back toward the door, onto the sensor");
            Assert.IsTrue(Graph.Graph.IsPowered("Socket_R_02"));

            // R's far door (world: its south wall) to the exit room.
            yield return Drive(new Vector3(14f, 0f, -2.6f));
            yield return CrossDoor(Vector3.back);
            Assert.AreEqual("Room_G", RoomName);
            yield return Drive(new Vector3(0f, 0f, 41f));
            yield return WaitUntil(() => Puzzle.State != PuzzleState.Playing, 2f);
            Assert.AreNotEqual(PuzzleState.Playing, Puzzle.State, "EXIT reached");
        }
    }
}
