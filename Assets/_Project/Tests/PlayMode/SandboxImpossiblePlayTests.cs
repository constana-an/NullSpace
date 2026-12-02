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

        // StuckSolver judges one region per room: it cannot see that the self-joined door lands on the top ledge, so it
        // calls the goal unreachable (Issues #81). A real level needs the solver taught first.
        const string SolverBlind = "自连门：StuckSolver 尚不认识同房间互连（Issues #81）";

        [UnityTest, AllowStuck(SolverBlind)]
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

        [UnityTest, AllowStuck(SolverBlind)]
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
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SandboxImpossible03PlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Sandbox_Impossible_03";

        static MovableBody Box => System.Linq.Enumerable.First(MovableBody.All, b => b.Id == "Box_B");

        IEnumerator Load()
        {
            yield return LoadAndSettle();
            Motor.GetComponent<PlayerInputController>().enabled = false;
            Motor.ClearInput();
        }

        IEnumerator Drive(Vector3 feet)
        {
            Camera.SetPitch(0f);
            yield return ObjectPushRobot.WalkTo(Motor, Camera, feet, 0.05f, Time.time + 12f);
            Assert.Less(Vector3.ProjectOnPlane(feet - Motor.FeetPosition, Motor.Up).magnitude, 0.16f,
                $"walk to {feet}; actual {Motor.FeetPosition}");
        }

        /// <summary>Faces <paramref name="direction"/> and walks (optionally jumping) until one door is crossed.</summary>
        IEnumerator CrossDoor(Vector3 direction, bool jump = false, float timeout = 6f)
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

        IEnumerator JumpAt(Vector3 direction, float seconds)
        {
            int count = Traversal.TraversalCount;
            float end = Time.time + seconds, nextJump = 0f;
            try
            {
                while (Time.time < end)
                {
                    float angle = ObjectPushRobot.TurnToward(Motor, Camera, direction);
                    Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                    if (Time.time >= nextJump && Motor.IsGrounded) { Motor.RequestJump(); nextJump = Time.time + 0.5f; }
                    yield return null;
                }
            }
            finally { Motor.ClearInput(); }
            yield return WaitSeconds(0.4f);
            Assert.AreEqual(count, Traversal.TraversalCount, "no door crossed");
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
}
