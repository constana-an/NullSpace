using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Chapter 1 + 2 merge (Ch1_Redo_Proposal §1.2, 2026-12-02): the four merged levels. Each fixture runs the
    /// registered main robot (LevelC1MAutoplays.cs) to a real GoalZone completion, plus the wrong route the merge
    /// added or that the solver sidecar flags.
    /// </summary>
    public abstract class LevelC1MPlayTests : LevelRobotFixture
    {
        protected static MovableBody Body(string id) => MovableBody.All.Single(b => b.Id == id);
        protected static PressurePlate PlateOf(string id) =>
            Object.FindObjectsByType<PressurePlate>(FindObjectsSortMode.None).Single(p => p.Id == id);

        protected IEnumerator MainRun()
        {
            yield return LoadAndSettle();
            bool? verdict = null;
            string failure = "autoplay timeout in game time";
            bool goalReached = false;
            var puzzle = Puzzle;
            int resets = puzzle.ResetCount;
            void Done(AutoplayRunner runner) { if (runner.LevelId == SceneName) { verdict = runner.Passed; failure = runner.FailReason; } }
            void Complete(GoalZone goal) { goalReached = goal.Contains(Motor.FeetPosition); }
            AutoplayRunner.Finished += Done;
            puzzle.Completed += Complete;
            AutoplayRunner run = null;
            try
            {
                run = LevelAutoplays.Create(SceneName);
                Assert.IsNotNull(run, SceneName + " has a registered main robot");
                yield return WaitUntil(() => verdict.HasValue, 300f);
                Assert.AreEqual(true, verdict, failure);
                Assert.IsTrue(goalReached, "actual GoalZone containment at completion");
                Assert.IsTrue(puzzle.State == PuzzleState.Completing || puzzle.IsComplete);
                Assert.AreEqual(resets, puzzle.ResetCount, "autoplay never resets");
            }
            finally
            {
                AutoplayRunner.Finished -= Done;
                if (puzzle != null) puzzle.Completed -= Complete;
                if (run != null) Object.Destroy(run.gameObject);
            }
        }

        protected IEnumerator See(Vector3 feet, string socket)
        {
            yield return WalkTo(feet, 0.1f, 12f);
            var gaze = Object.FindAnyObjectByType<SocketGazeDiscovery>();
            for (int i = 0; i < 3 && !G.Socket(socket).IsDiscovered; i++)
            {
                Vector3? point = C3TAutoplay.GazePoint(gaze, Graph.FrameOf(socket), Camera.transform.position, socket);
                Assert.IsTrue(point.HasValue, $"standing gaze {socket}; eye={Camera.transform.position}");
                yield return AimAt(point.Value);
                yield return WaitUntil(() => G.Socket(socket).IsDiscovered, 1.5f);
            }
            Camera.SetPitch(0f);
            Assert.IsTrue(G.Socket(socket).IsDiscovered, "real glass / gaze dwell: " + socket);
        }

        /// <summary>Walk up to <paramref name="socket"/> and through it; asserts one traversal into <paramref name="room"/>.</summary>
        protected IEnumerator Cross(string socket, string room)
        {
            DoorFrame frame = Graph.FrameOf(socket);
            yield return WalkTo(frame.Center - frame.Normal * 1.8f, 0.15f, 12f);
            int count = Traversal.TraversalCount;
            yield return WalkThrough(frame.Center + frame.Normal * 3f, count + 1, 10f);
            yield return WaitUntil(() => !Traversal.IsTransitioning && Motor.IsGrounded, 4f);
            Assert.AreEqual(room, RoomName, socket + " leads into " + room);
        }

        protected IEnumerator OfflineDoor(string socket)
        {
            Assert.IsFalse(G.IsTraversable(socket), socket + " offline");
            Assert.IsTrue(Graph.IsMembraneSolid(socket), socket + " membrane solid");
            DoorFrame frame = Graph.FrameOf(socket);
            yield return WalkTo(frame.Center - frame.Normal * 1.8f, 0.15f, 12f);
            yield return PushAgainst(frame.Center + frame.Normal * 3f, 1.5f, jump: false);
        }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC1M05PlayTests : LevelC1MPlayTests
    {
        protected override string SceneName => LevelC1M05Autoplay.Id;

        [UnityTest, Timeout(900000)]
        public IEnumerator Main_StoreToHub_KPlate_ReplaceWithX_GoalCompletes() { yield return MainRun(); }

        /// <summary>Impossible space #3 (Impossible_Spaces_v0.1 §3, §6.1): S lies on its side behind H's south window.</summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator SidewaysStore_BoxRestsOnTheGlass_TheRoomIsLevelInside()
        {
            yield return LoadAndSettle();
            MovableBody box = Body("Box_01");
            yield return WaitUntil(() => box.IsGrounded, 3f);
            Assert.IsTrue(box.IsGrounded, $"the box rests on S's floor = the glass facing H ({box.transform.position})");
            Assert.AreEqual(-6.0f, box.transform.position.z, 0.15f, "on the glass (S's north wall, z = -5.5)");
            Assert.Greater(box.transform.position.y, 1.2f, "seen from H it hangs in mid-air");
            int seamless = Traversal.SeamlessPassCount;
            yield return Cross("Socket_H_store", "Room_S");
            Assert.AreEqual(seamless + 1, Traversal.SeamlessPassCount, "gravity-compatible door: no veil");
            Assert.Greater(Vector3.Dot(Motor.Up, Vector3.back), 0.99f, "in S 'up' is world -Z");
            Assert.AreEqual(-5.5f, Motor.FeetPosition.z, 0.05f, "standing on the glass floor");
        }

        /// <summary>
        /// Ch1 playtest v1 B2: #3's first beat has to be in the opening picture. From the spawn, H's south window shows
        /// the box side-on against S's glass (only window glass on the line of sight) and the door, whose film shows the
        /// same box on a floor, is in the same view.
        /// </summary>
        /// <summary>
        /// Ch1 playtest v2 §4 #2 (2026-12-10): seen from H the box shows the faces turned away from S's lights and read as
        /// a dark panel in a dark room. A presentation fill light (WayLights.json, off at generation so no bake input)
        /// is switched on at runtime on the spawn's side of the box, close enough to light the face the spawn sees.
        /// </summary>
        [UnityTest]
        public IEnumerator SpawnView_TheBoxFaceTurnedToTheSpawnIsLit()
        {
            yield return LoadAndSettle();
            MovableBody box = Body("Box_01");
            yield return WaitUntil(() => box.IsGrounded, 3f);
            var fill = Object.FindObjectsByType<NullSpace.Rendering.WayFillLight>(FindObjectsSortMode.None)
                .SingleOrDefault(f => f.name == NullSpace.Rendering.WayFillLight.Prefix + "S_BoxFace");
            Assert.IsNotNull(fill, "the box-face fill light is generated");
            Assert.IsNotNull(fill.Fill);
            Assert.IsTrue(fill.Fill.enabled, "switched on at runtime");
            Vector3 face = box.transform.position + Vector3.left * 0.5f; // the west face, turned to the spawn
            Vector3 lamp = fill.Fill.transform.position;
            Assert.Less(lamp.x, face.x - 0.5f, "the lamp is on the spawn's side of the face");
            Assert.Less(Vector3.Distance(lamp, face), fill.Fill.range * 0.6f, "the face is well inside the lamp's range");
            Vector3 hWallInside = new Vector3(lamp.x, lamp.y, -3.9f);
            Assert.Greater(Vector3.Distance(lamp, hWallInside), fill.Fill.range, "the lamp does not reach H's south wall");
            // Most of what H's window shows is the face lying on the glass: a second lamp in the gap between the walls.
            var gap = Object.FindObjectsByType<NullSpace.Rendering.WayFillLight>(FindObjectsSortMode.None)
                .SingleOrDefault(f => f.name == NullSpace.Rendering.WayFillLight.Prefix + "Gap_BoxGlassFace");
            Assert.IsNotNull(gap, "the glass-face fill light is generated");
            Assert.IsTrue(gap.Fill.enabled, "switched on at runtime");
            Vector3 glassFace = box.transform.position + Vector3.forward * 0.5f;
            Vector3 g = gap.Fill.transform.position;
            Assert.That(g.z, Is.InRange(-5.4f, -4.1f), "between H's wall and S's glass");
            Assert.Less(Vector3.Distance(g, glassFace), gap.Fill.range * 0.6f, "the face on the glass is well inside its range");
        }

        [UnityTest]
        public IEnumerator SpawnView_BoxOnTheGlassAndTheDoorInOnePicture()
        {
            yield return LoadAndSettle();
            MovableBody box = Body("Box_01");
            yield return WaitUntil(() => box.IsGrounded, 3f);
            UnityEngine.Camera cam = Camera.GetComponent<UnityEngine.Camera>();
            Vector3 eye = cam.transform.position;
            Vector3 boxSide = box.transform.position + Vector3.left * 0.45f; // the box's west face, turned to the spawn
            Vector3 v = cam.WorldToViewportPoint(boxSide);
            Assert.IsTrue(v.z > 0f && v.x > 0.05f && v.x < 0.95f && v.y > 0.05f && v.y < 0.95f, $"box in the opening view ({v})");
            Vector3 door = Graph.FrameOf("Socket_H_store").Center;
            Vector3 d = cam.WorldToViewportPoint(door);
            Assert.IsTrue(d.z > 0f && d.x > 0.05f && d.x < 0.95f, $"the door in the same view ({d})");
            Vector3 to = boxSide - eye;
            foreach (RaycastHit hit in Physics.RaycastAll(eye, to.normalized, to.magnitude - 0.1f, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.collider.transform.IsChildOf(box.transform)) // reaching the box's near face first is fine
                    Assert.IsNotNull(hit.collider.GetComponentInParent<WindowGlass>(), $"only window glass between the eye and the box, hit {hit.collider.name}");
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator WrongRoute_ConnectHubToExitBeforePlate_ExitOffline_ResetRestoresBoxInStore()
        {
            yield return LoadAndSettle();
            MovableBody box = Body("Box_01");
            Vector3 boxStart = box.transform.position;
            Assert.AreEqual("Room_S", box.Room.RoomId, "the box starts in the storeroom");
            Assert.AreEqual("Socket_S_store", G.PartnerOf("Socket_H_store"));
            yield return See(new Vector3(-3.14f, 0f, -3.64f), "Socket_X_r");
            yield return WalkTo(new Vector3(0f, 0f, 2f), 0.15f);
            yield return ConnectByInput("Socket_H_r", "Socket_X_r");
            yield return OfflineDoor("Socket_H_r");
            Assert.AreEqual("Room_H", RoomName);
            yield return ResetByKey();
            Assert.IsNull(G.PartnerOf("Socket_H_r"));
            Assert.AreEqual("Room_S", box.Room.RoomId);
            Assert.Less(Vector3.Distance(boxStart, box.transform.position), 0.02f);
        }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC1MA2PlayTests : LevelC1MPlayTests
    {
        protected override string SceneName => LevelC1MA2Autoplay.Id;

        [UnityTest, Timeout(900000)]
        public IEnumerator Main_BoxRidesTheStairLoop_PlayerGoesRoundByM_GoalCompletes() { yield return MainRun(); }

        [UnityTest]
        public IEnumerator BoxOnlyKeepsThePlayerOut_StepsTooHigh_TheTopIsReachedOnlyThroughM()
        {
            yield return LoadAndSettle();
            int n = Traversal.TraversalCount;
            yield return WalkTo(new Vector3(10.5f, 0f, -2f), 0.15f);
            yield return PushAgainst(new Vector3(14f, 0f, -2f), 1.5f, jump: false);
            Assert.Less(Motor.FeetPosition.x, 11.9f, "BOX ONLY: the player cannot take the loop");
            yield return PushAgainst(new Vector3(-10f, 0f, 0f), 2.5f, jump: true);
            Assert.Less(Motor.FeetPosition.y, 0.3f, "1.5 m steps cannot be climbed");
            Assert.AreEqual(n, Traversal.TraversalCount);
            yield return Cross("Socket_S_walk", "Room_M");
            yield return Cross("Socket_M_up", "Room_S");
            Assert.Greater(Motor.FeetPosition.y, LevelC1MA2Autoplay.TopY - 0.2f, "M's far door opens at the top of the stairs");
            Assert.AreEqual("Room_S", Body("Box_A").Room.RoomId);
            Assert.Less(Body("Box_A").transform.position.y, 1f, "the box is still on 1F: it needs its own way up");
        }

        IEnumerator PushBoxTo4FAndArrive()
        {
            yield return LoadAndSettle();
            PlayerInputController input = Motor.GetComponent<PlayerInputController>();
            input.enabled = false;
            Motor.ClearInput();
            MovableBody box = Body("Box_A");
            yield return C2AAutoplay.ApproachBox(Motor, Camera, box, Graph.FrameOf("Socket_S_box").Normal,
                (ok, why) => Assert.IsTrue(ok, why));
            var outcome = ObjectPushRobot.Outcome.TimedOut;
            yield return ObjectPushRobot.PushThrough(Motor, Camera, Graph, box, "Socket_S_box", 15f, o => outcome = o);
            Assert.AreEqual(ObjectPushRobot.Outcome.Traversed, outcome, box.Traversal.LastRejection.ToString());
            yield return WaitUntil(() => box.IsGrounded && !box.IsBeingPushed, 5f);
            Assert.Greater(box.transform.position.y, LevelC1MA2Autoplay.TopY + 0.4f, "box arrived on 4F");

            input.enabled = true;
            yield return Cross("Socket_S_walk", "Room_M");
            yield return Cross("Socket_M_up", "Room_S");
            Assert.Greater(Motor.FeetPosition.y, LevelC1MA2Autoplay.TopY - 0.2f, "arrived on 4F ledge");
            input.enabled = false;
            Motor.ClearInput();
        }

        IEnumerator HoldPushAlong(Vector3 axis, float seconds)
        {
            float end = RobotTime + seconds;
            try
            {
                while (RobotTime < end)
                {
                    float angle = ObjectPushRobot.TurnToward(Motor, Camera, axis);
                    Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                    yield return null;
                }
            }
            finally { Motor.ClearInput(); }
            yield return WaitSeconds(0.4f);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator OverPushNorthOn4F_StopsAtCurbAlignedWithExitDoor_NoStuck_AndSendsToP()
        {
            yield return PushBoxTo4FAndArrive();
            MovableBody box = Body("Box_A");
            yield return C2AAutoplay.ApproachBox(Motor, Camera, box, Vector3.forward, (ok, why) => Assert.IsTrue(ok, why));
            yield return HoldPushAlong(Vector3.forward, 2.5f);
            Assert.Less(box.transform.position.z, 2.65f, $"Curb_4F prevents reaching the NW corner; box={box.transform.position}");
            yield return WaitSeconds(StuckDetector.SettleSeconds + StuckDetector.PromptDelaySeconds + 0.5f);
            Assert.IsFalse(StuckDetector.Active.IsStuck, $"not stuck behind Curb_4F ({StuckDetector.Active.LastVerdict?.Reason})");
            Assert.IsFalse(Hud.StuckPromptVisible);

            var outcome = ObjectPushRobot.Outcome.TimedOut;
            yield return C2AAutoplay.ApproachBox(Motor, Camera, box, Vector3.left, (ok, why) => Assert.IsTrue(ok, why));
            yield return ObjectPushRobot.PushThrough(Motor, Camera, Graph, box, "Socket_S_p", 15f, o => outcome = o);
            Assert.AreEqual(ObjectPushRobot.Outcome.Traversed, outcome, box.Traversal.LastRejection.ToString());
            Assert.AreEqual("Room_P", box.Room.RoomId);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator OverPushWestInP_StopsAtCurbOnPlate_PowersExit_NoStuck_AndCompletes()
        {
            yield return PushBoxTo4FAndArrive();
            MovableBody box = Body("Box_A");
            Vector3 b = box.transform.position;
            yield return C2AAutoplay.PushTo(Motor, Camera, box, Vector3.forward, new Vector3(b.x, b.y, 2f),
                (ok, why) => Assert.IsTrue(ok, why));
            var outcome = ObjectPushRobot.Outcome.TimedOut;
            yield return C2AAutoplay.ApproachBox(Motor, Camera, box, Vector3.left, (ok, why) => Assert.IsTrue(ok, why));
            yield return ObjectPushRobot.PushThrough(Motor, Camera, Graph, box, "Socket_S_p", 15f, o => outcome = o);
            Assert.AreEqual(ObjectPushRobot.Outcome.Traversed, outcome, box.Traversal.LastRejection.ToString());
            yield return WaitUntil(() => box.IsGrounded && !box.IsBeingPushed, 5f);

            PlayerInputController input = Motor.GetComponent<PlayerInputController>();
            input.enabled = true;
            yield return Cross("Socket_S_p", "Room_P");
            input.enabled = false;
            Motor.ClearInput();

            yield return HoldPushAlong(Vector3.left, 2.5f);
            Assert.Greater(box.transform.position.x, LevelC1MA2Autoplay.PlateCenter.x - 0.85f,
                $"Curb_P prevents pushing past Plate_P onto the dead exit door; box={box.transform.position}");
            yield return WaitUntil(() => PlateOf("Plate_P").IsPressed && G.IsPowered("Socket_P_exit"), 2f);
            Assert.IsTrue(PlateOf("Plate_P").IsPressed && G.IsPowered("Socket_P_exit"));
            yield return WaitSeconds(StuckDetector.SettleSeconds + StuckDetector.PromptDelaySeconds + 0.5f);
            Assert.IsFalse(StuckDetector.Active.IsStuck, $"not stuck behind Curb_P ({StuckDetector.Active.LastVerdict?.Reason})");
            Assert.IsFalse(Hud.StuckPromptVisible);

            input.enabled = true;
            yield return WalkTo(new Vector3(Motor.FeetPosition.x, 0f, 0.2f), 0.15f, 12f);
            yield return Cross("Socket_P_exit", "Room_X");
            yield return WalkOntoGoal();
        }

        // ------------------------------------------------------------------ box traps (decision 2026-12-11)
        // The corners where Box_A can be pushed and never moved again (no door lined up with either wall, a 1.5 m riser
        // or P's curb on one side): the level JSON's boxTraps mark them, so StuckDetector prompts a reset. Each test
        // pushes the box there with the motor, as a player would.

        static void Drive(bool robot)
        {
            Motor.GetComponent<PlayerInputController>().enabled = !robot;
            Motor.ClearInput();
        }

        /// <summary>Walk to the face opposite <paramref name="axis"/> and keep walking into the box (into a wall).</summary>
        IEnumerator ShoveInto(MovableBody box, Vector3 axis)
        {
            yield return C2AAutoplay.ApproachBox(Motor, Camera, box, axis, (ok, why) => Assert.IsTrue(ok, why));
            // keep walking into it until it has not moved for half a second (a wall, a riser, a curb stops it)
            float end = RobotTime + 15f, still = RobotTime + 1f;
            Vector3 last = box.transform.position;
            try
            {
                while (RobotTime < end && RobotTime < still)
                {
                    float angle = ObjectPushRobot.TurnToward(Motor, Camera, axis);
                    Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                    yield return null;
                    if (Vector3.Distance(box.transform.position, last) > 0.01f)
                    {
                        last = box.transform.position;
                        still = RobotTime + 0.5f;
                    }
                }
            }
            finally { Motor.ClearInput(); }
            yield return WaitSeconds(0.4f);
            yield return WaitUntil(() => box.IsGrounded && !box.IsSliding && !box.IsBeingPushed, 3f);
        }

        static IEnumerator ExpectTrap(MovableBody box, string trapId)
        {
            StuckDetector detector = StuckDetector.Active;
            // no forced re-judge: a box moved from one trap into the next (a wall strip into its corner) must update the
            // reason by itself (StuckDetector keys its events on the set of "box in trap" pairs, 2026-12-11)
            yield return WaitUntil(() => Hud.StuckPromptVisible && (detector.LastVerdict?.Reason ?? "").Contains(trapId),
                StuckDetector.SettleSeconds + StuckDetector.PromptDelaySeconds + 4f);
            Assert.IsTrue(detector.IsStuck, $"{trapId}: stuck ({detector.LastVerdict?.Reason}); box={box.transform.position}");
            StringAssert.Contains($"{box.Id} in {trapId}", detector.LastVerdict?.Reason ?? "", $"box={box.transform.position}");
            Assert.IsTrue(Hud.StuckPromptVisible, $"{trapId}: the reset prompt is shown");
        }

        /// <summary>The box stays where it was wedged.</summary>
        static IEnumerator AssertWedged(MovableBody box)
        {
            Vector3 at = box.transform.position;
            yield return WaitSeconds(0.3f);
            Assert.Less(Vector3.Distance(at, box.transform.position), 0.02f, "the box stays in the corner");
        }

        // Box_A starts at (8, 0, -2), in line with BOX ONLY (east wall) and next to M's door (south wall, x 7.9..10.1):
        // the routes keep clear of both doors, as the corners themselves are.
        [UnityTest, Timeout(300000), AllowStuck("the box is wedged in a box trap on purpose")]
        public IEnumerator BoxTrap_1F_NorthEastCorner_PromptsReset()
        {
            yield return Corner1F("A2_1F_NE", new Vector3(11.5f, 0f, 3.5f), (Vector3.forward, null), (Vector3.right, null));
        }

        [UnityTest, Timeout(300000), AllowStuck("the box is wedged in a box trap on purpose")]
        public IEnumerator BoxTrap_1F_SouthEastCorner_PromptsReset()
        {
            yield return Corner1F("A2_1F_SE", new Vector3(11.5f, 0f, -3.5f),
                (Vector3.forward, new Vector3(8f, 0f, 0.5f)), (Vector3.right, new Vector3(11f, 0f, 0.5f)),
                (Vector3.back, null), (Vector3.right, null));
        }

        [UnityTest, Timeout(300000), AllowStuck("the box is wedged in a box trap on purpose")]
        public IEnumerator BoxTrap_1F_NorthWestCorner_AtTheRiser_PromptsReset()
        {
            yield return Corner1F("A2_1F_NW", new Vector3(6.5f, 0f, 3.5f), (Vector3.left, null), (Vector3.forward, null));
        }

        [UnityTest, Timeout(300000), AllowStuck("the box is wedged in a box trap on purpose")]
        public IEnumerator BoxTrap_1F_SouthWestCorner_AtTheRiser_PromptsReset()
        {
            // strip first, prompt shown, then along the riser into the corner: the reason follows the box by itself
            yield return LoadAndSettle();
            Drive(robot: true);
            MovableBody box = Body("Box_A");
            yield return ShoveInto(box, Vector3.left);
            Assert.AreEqual(6.5f, box.transform.position.x, 0.12f, $"against the riser; box={box.transform.position}");
            yield return ExpectTrap(box, "A2_1F_RISER");
            yield return ShoveInto(box, Vector3.back);
            Vector3 b = box.transform.position;
            Assert.AreEqual(6.5f, b.x, 0.12f, $"in the corner; box={b}");
            Assert.AreEqual(-3.5f, b.z, 0.12f, $"in the corner; box={b}");
            yield return ExpectTrap(box, "A2_1F_SW");
            yield return AssertWedged(box);
            Drive(robot: false);
        }

        // Wall strips (decision 2026-12-11): a box against a wall with no door in it, or against a 1.5 m riser, can only
        // slide along it. One quick test per kind; the corner tests cross the strips too.
        [UnityTest, Timeout(300000), AllowStuck("the box is wedged in a box trap on purpose")]
        public IEnumerator BoxTrap_1F_NorthWallStrip_PromptsReset()
        {
            yield return Strip1F("A2_1F_N", Vector3.forward, b => Assert.AreEqual(3.5f, b.z, 0.12f, $"against the north wall; box={b}"));
        }

        [UnityTest, Timeout(300000), AllowStuck("the box is wedged in a box trap on purpose")]
        public IEnumerator BoxTrap_1F_RiserStrip_PromptsReset()
        {
            yield return Strip1F("A2_1F_RISER", Vector3.left, b => Assert.AreEqual(6.5f, b.x, 0.12f, $"against the 2F riser; box={b}"));
        }

        IEnumerator Strip1F(string trapId, Vector3 axis, System.Action<Vector3> where)
        {
            yield return LoadAndSettle();
            Drive(robot: true);
            MovableBody box = Body("Box_A");
            yield return WaitSeconds(StuckDetector.SettleSeconds + StuckDetector.PromptDelaySeconds + 0.5f);
            Assert.IsFalse(Hud.StuckPromptVisible, "the start is not a trap");
            yield return ShoveInto(box, axis);
            where(box.transform.position);
            yield return ExpectTrap(box, trapId);
            Drive(robot: false);
        }

        /// <summary>Each step pushes along its axis: to the given point (<see cref="C2AAutoplay.PushTo"/>), or with no
        /// point until something stops the box (a wall, the 4F riser).</summary>
        IEnumerator Corner1F(string trapId, Vector3 corner, params (Vector3 axis, Vector3? to)[] steps)
        {
            yield return LoadAndSettle();
            Drive(robot: true);
            MovableBody box = Body("Box_A");
            foreach ((Vector3 axis, Vector3? to) in steps)
            {
                if (to is Vector3 t)
                    yield return C2AAutoplay.PushTo(Motor, Camera, box, axis, new Vector3(t.x, box.transform.position.y, t.z),
                        (ok, why) => Assert.IsTrue(ok, why));
                else
                    yield return ShoveInto(box, axis);
                Assert.AreEqual("Room_S", box.Room.RoomId, "the box went through no door");
            }
            Vector3 b = box.transform.position;
            Assert.AreEqual(corner.x, b.x, 0.12f, $"in the corner; box={b}");
            Assert.AreEqual(corner.z, b.z, 0.12f, $"in the corner; box={b}");
            Assert.Less(b.y, 1f, "still on 1F");
            yield return ExpectTrap(box, trapId);
            yield return AssertWedged(box);
            Drive(robot: false);
        }

        [UnityTest, Timeout(900000), AllowStuck("the box is wedged in a box trap on purpose")] // ~10 s (2026-12-11)
        public IEnumerator BoxTrap_4F_SouthWestCorner_PromptsReset()
        {
            yield return PushBoxTo4FAndArrive();
            MovableBody box = Body("Box_A");
            yield return WaitSeconds(StuckDetector.SettleSeconds + StuckDetector.PromptDelaySeconds + 0.5f);
            Assert.IsFalse(Hud.StuckPromptVisible, "on 4F in front of BOX ONLY's top door: not lost");
            yield return ShoveInto(box, Vector3.back);
            yield return ShoveInto(box, Vector3.left);
            Vector3 b = box.transform.position;
            Assert.AreEqual(-11.5f, b.x, 0.12f, $"against the west wall, south of the BOX ONLY door; box={b}");
            Assert.AreEqual(-3.5f, b.z, 0.12f, $"against the south wall, west of the M door; box={b}");
            Assert.Greater(b.y, LevelC1MA2Autoplay.TopY, "on 4F");
            yield return ExpectTrap(box, "A2_4F_SW");
            yield return AssertWedged(box);
            Drive(robot: false);
        }

        IEnumerator BoxOntoPlateInP()
        {
            yield return PushBoxTo4FAndArrive();
            MovableBody box = Body("Box_A");
            Vector3 b = box.transform.position;
            yield return C2AAutoplay.PushTo(Motor, Camera, box, Vector3.forward, new Vector3(b.x, b.y, 2f),
                (ok, why) => Assert.IsTrue(ok, why));
            var outcome = ObjectPushRobot.Outcome.TimedOut;
            yield return C2AAutoplay.ApproachBox(Motor, Camera, box, Vector3.left, (ok, why) => Assert.IsTrue(ok, why));
            yield return ObjectPushRobot.PushThrough(Motor, Camera, Graph, box, "Socket_S_p", 15f, o => outcome = o);
            Assert.AreEqual(ObjectPushRobot.Outcome.Traversed, outcome, box.Traversal.LastRejection.ToString());
            yield return WaitUntil(() => box.IsGrounded && !box.IsBeingPushed, 5f);
            Drive(robot: false);
            yield return Cross("Socket_S_p", "Room_P");
            Drive(robot: true);
            yield return HoldPushAlong(Vector3.left, 2.5f); // onto the plate, against Curb_P
            yield return WaitUntil(() => PlateOf("Plate_P").IsPressed, 2f);
            Assert.IsTrue(PlateOf("Plate_P").IsPressed, "the box is on Plate_P");
            Assert.IsFalse(Hud.StuckPromptVisible, "on the plate: not lost");
        }

        /// <summary>From the plate along Curb_P into the north / south wall (P's west corner on the box's side of the curb),
        /// then along that wall into the east wall (P_in is in the middle of it, not in the corner).</summary>
        [UnityTest, Timeout(900000), AllowStuck("the box is wedged in a box trap on purpose")] // ~10 s (2026-12-11)
        public IEnumerator BoxTrap_P_NorthWestThenNorthEastCorner_PromptsReset() { yield return CornersP(1f, "A2_P_NW", "A2_P_NE"); }

        [UnityTest, Timeout(900000), AllowStuck("the box is wedged in a box trap on purpose")] // ~10 s (2026-12-11)
        public IEnumerator BoxTrap_P_SouthWestThenSouthEastCorner_PromptsReset() { yield return CornersP(-1f, "A2_P_SW", "A2_P_SE"); }

        IEnumerator CornersP(float north, string curbTrap, string eastTrap)
        {
            yield return BoxOntoPlateInP();
            MovableBody box = Body("Box_A");
            Vector3 p = new Vector3(-18f, 0f, 2f); // Room_P
            yield return ShoveInto(box, north > 0f ? Vector3.forward : Vector3.back);
            Vector3 local = box.transform.position - p;
            Assert.AreEqual(1.05f, local.x, 0.15f, $"still against Curb_P; box local={local}");
            Assert.AreEqual(3.5f * north, local.z, 0.12f, $"against P's {(north > 0f ? "north" : "south")} wall; box local={local}");
            Assert.IsFalse(PlateOf("Plate_P").IsPressed, "off the plate");
            yield return ExpectTrap(box, curbTrap);

            // along the wall to its middle: the wall strip (P's north / south wall has no door)
            yield return C2AAutoplay.PushTo(Motor, Camera, box, Vector3.right, new Vector3(p.x + 2.3f, box.transform.position.y,
                box.transform.position.z), (ok, why) => Assert.IsTrue(ok, why));
            yield return ExpectTrap(box, north > 0f ? "A2_P_N" : "A2_P_S");

            yield return ShoveInto(box, Vector3.right);
            local = box.transform.position - p;
            Assert.AreEqual(3.5f, local.x, 0.12f, $"against P's east wall, clear of P_in; box local={local}");
            Assert.AreEqual(3.5f * north, local.z, 0.12f, $"box local={local}");
            Assert.AreEqual("Room_P", box.Room.RoomId, "the box did not go back through P_in");
            yield return ExpectTrap(box, eastTrap);
            yield return AssertWedged(box);
            Drive(robot: false);
        }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC1MB1PlayTests : LevelC1MPlayTests
    {
        protected override string SceneName => LevelC1MB1Autoplay.Id;

        [UnityTest, Timeout(900000)]
        public IEnumerator Main_ChuteDropsBoxOntoPlateE_ThenTumbler_GoalCompletes() { yield return MainRun(); }

        [UnityTest]
        public IEnumerator BoxWaitsOnTheClosedHatch_UntilPlateUIsHeld()
        {
            yield return LoadAndSettle();
            MovableBody box = Body("Box_01");
            Vector3 start = box.transform.position;
            Assert.IsFalse(G.IsPowered("Socket_U_h1"), "U's floor hatch starts closed");
            yield return WaitSeconds(1.5f);
            Assert.AreEqual("Room_U", box.Room.RoomId);
            Assert.Less(Vector3.Distance(start, box.transform.position), 0.02f, "a closed hatch holds the box");
            // The plate is right in front of U's north window: whoever opens the hatch is looking at the chute.
            yield return WalkTo(LevelC1MB1Autoplay.PlateU, 0.2f);
            yield return WaitUntil(() => box.Room.RoomId == "Room_E" && box.IsGrounded, 6f);
            Assert.AreEqual("Room_E", box.Room.RoomId, "through the chute into E");
            yield return WaitUntil(() => PlateOf("Plate_E").IsPressed, 1.5f);
            Assert.IsTrue(PlateOf("Plate_E").IsPressed, $"onto Plate_E ({box.transform.position})");
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator PlayerWalksDownFirst_E01Offline_ReturnDoorLeadsBackToU_BoxStillThere()
        {
            yield return LoadAndSettle();
            MovableBody box = Body("Box_01");
            Vector3 boxStart = box.transform.position;
            Assert.AreEqual("Room_U", box.Room.RoomId);
            Assert.IsFalse(G.IsPowered("Socket_E_01"));
            yield return Cross("Socket_U_return", "Room_E");
            yield return WalkTo(new Vector3(6.5f, 0f, -8.5f), 0.3f);
            yield return WaitSeconds(0.3f);
            Assert.IsFalse(PlateOf("Plate_E").IsPressed);
            Assert.IsFalse(G.IsTraversable("Socket_E_01"), "no box on Plate_E: the next door stays offline");
            yield return Cross("Socket_E_up", "Room_U");
            Assert.AreEqual("Room_U", box.Room.RoomId);
            Assert.Less(Vector3.Distance(boxStart, box.transform.position), 0.05f, "the box is still waiting in U");
        }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC1MC1PlayTests : LevelC1MPlayTests
    {
        protected override string SceneName => LevelC1MC1Autoplay.Id;

        [UnityTest, Timeout(900000)]
        public IEnumerator Main_FixedLoopPowersHubEntry_RedLoopPowersExit_GoalCompletes() { yield return MainRun(); }

        [UnityTest, Timeout(900000)]
        public IEnumerator HubEntryStaysOfflineUntilPlateL_ResetRestoresBothBoxes()
        {
            yield return LoadAndSettle();
            var start = MovableBody.All.ToDictionary(b => b.Id, b => b.transform.position);
            CollectionAssert.AreEquivalent(new[] { "Box_L", "Box_H" }, start.Keys.ToList());
            Assert.AreEqual("Socket_H_in", G.PartnerOf("Socket_L_exit"));
            Assert.IsFalse(G.IsPowered("Socket_H_in"));
            yield return OfflineDoor("Socket_L_exit");
            Assert.AreEqual("Room_L", RoomName);
            yield return ResetByKey();
            foreach (MovableBody body in MovableBody.All)
                Assert.Less(Vector3.Distance(start[body.Id], body.transform.position), 0.02f, body.Id);
        }
    }
}
