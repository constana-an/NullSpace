using System;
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
    public abstract class LevelC2CPlayTests : LevelRobotFixture
    {
        protected bool IsC1 => SceneName == LevelC2C1Autoplay.Id;
        protected string Home => IsC1 ? "Room_L" : "Room_H";
        protected float FloorY => IsC1 ? 0f : 4f;
        protected string East => IsC1 ? "Socket_L_E" : "Socket_H_r";
        protected string West => IsC1 ? "Socket_L_W" : "Socket_H_r2";
        protected MovableBody Box => MovableBody.All.Single(b => b.Id == (IsC1 ? "Box_L" : "Box_H"));
        protected PressurePlate Plate => Object.FindObjectsByType<PressurePlate>(FindObjectsSortMode.None).Single();
        protected static PlayerInputController Input => Motor.GetComponent<PlayerInputController>();
        protected static SocketGazeDiscovery Gaze => Object.FindAnyObjectByType<SocketGazeDiscovery>();
        protected static string RoomNear => Graph.FindRoomContaining(Motor.transform.position, 0.6f)?.RoomId;
        protected Vector3 PlatePoint => new Vector3(-5.49f, FloorY + 0.52f, IsC1 ? 2.6f : 0f);

        protected IEnumerator LoadRobot()
        {
            yield return LoadAndSettle();
            LevelLayout layout = LevelLayout.FromJson(Graph.LevelJson.text);
            Assert.DoesNotThrow(() => layout.Validate(), "authored doors, windows, ridge and trays must validate");
            Assert.IsTrue(Graph.ObjectTraversalEnabled && Box.Traversal.Enabled);
            Assert.IsFalse(Plate.IsPressed);
            Assert.AreEqual(Home, RoomName);
            Assert.AreEqual(Home, Box.Room.RoomId);
            Assert.Less(Vector3.Distance(new Vector3(3f, FloorY + 0.5f, 0f), Box.transform.position), 0.02f);
            Assert.IsEmpty(Box.Traversal.Disarmed);
        }

        protected IEnumerator Walk(Vector3 feet, float tolerance = 0.06f, bool land = false)
        {
            bool enabled = Input.enabled;
            Input.enabled = false;
            try
            {
                Camera.SetPitch(0f);
                yield return ObjectPushRobot.WalkTo(Motor, Camera, feet, tolerance, Time.time + 12f);
                if (land)
                {
                    // Reaching x/z in mid-air cannot brake the arrival velocity; assert only after a ground approach.
                    yield return WaitUntil(() => Motor.IsGrounded && Motor.HorizontalSpeed < 0.05f, 4f);
                    Assert.IsTrue(Motor.IsGrounded && Motor.HorizontalSpeed < 0.05f, "arrival landed and stopped before correcting position");
                    yield return ObjectPushRobot.WalkTo(Motor, Camera, feet, tolerance, Time.time + 12f);
                }
            }
            finally { Motor.ClearInput(); Input.enabled = enabled; }
            Assert.Less(Vector3.ProjectOnPlane(feet - Motor.FeetPosition, Motor.Up).magnitude, tolerance + 0.12f,
                $"walk to {feet}; actual {Motor.FeetPosition}");
        }

        protected IEnumerator Drive(Vector3 axis, float seconds, bool jump = false)
        {
            bool enabled = Input.enabled;
            Input.enabled = false;
            Camera.SetPitch(0f);
            FaceToward(Motor.FeetPosition + axis);
            float end = RobotTime + seconds, nextJump = 0f;
            try
            {
                while (RobotTime < end)
                {
                    Motor.MoveInput = Vector2.up;
                    if (jump && Motor.IsGrounded && RobotTime >= nextJump)
                    { Motor.RequestJump(); nextJump = RobotTime + 0.8f; }
                    yield return null;
                }
            }
            finally { Motor.ClearInput(); Input.enabled = enabled; }
            yield return WaitSeconds(0.35f);
        }

        protected IEnumerator PushTo(Vector3 axis, Vector3 target)
        {
            yield return Walk(ObjectPushRobot.PushStance(Motor, Box, axis), 0.035f);
            bool enabled = Input.enabled;
            Input.enabled = false;
            Camera.SetPitch(0f);
            float end = RobotTime + 12f;
            try
            {
                while (Vector3.Dot(target - Box.transform.position, axis) > 0.065f && RobotTime < end)
                {
                    float angle = ObjectPushRobot.TurnToward(Motor, Camera, axis);
                    Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                    yield return null;
                }
                Motor.ClearInput();
                Vector3 released = Box.transform.position;
                yield return WaitSeconds(0.4f); // includes transient loss of grounding at the thin rim
                Assert.LessOrEqual(Vector3.Distance(released, Box.transform.position), 0.07f, "release drift <= 0.07 m");
            }
            finally { Motor.ClearInput(); Input.enabled = enabled; }
            Assert.IsTrue(Box.IsGrounded, "judge grounding after settling, not on the lip-crossing frame");
            Assert.Less(Mathf.Abs(Vector3.Dot(target - Box.transform.position, axis)), 0.12f, "push reached target");
            Assert.Less(Vector3.ProjectOnPlane(target - Box.transform.position, axis).magnitude, 0.04f, "push stayed on its axis");
        }

        protected IEnumerator Send(string source, string target, Vector3 expectedArrival)
        {
            int count = Box.Traversal.TraversalCount, events = 0, playerCount = Traversal.TraversalCount;
            Vector3 arrival = Vector3.zero;
            bool disarmed = false;
            void Observe(MovableBody body, string from, string to)
            {
                if (body != Box) return;
                Assert.AreEqual(source, from);
                Assert.AreEqual(target, to);
                events++;
                arrival = body.transform.position;
                disarmed = !body.Traversal.IsArmed(target);
            }
            bool enabled = Input.enabled;
            Input.enabled = false;
            ObjectPushRobot.Outcome outcome = ObjectPushRobot.Outcome.TimedOut;
            ObjectTraversal.Traversed += Observe;
            try { yield return ObjectPushRobot.PushThrough(Motor, Camera, Graph, Box, source, 15f, o => outcome = o); }
            finally { Motor.ClearInput(); Input.enabled = enabled; ObjectTraversal.Traversed -= Observe; }
            Assert.AreEqual(ObjectPushRobot.Outcome.Traversed, outcome, "push result: " + Box.Traversal.LastRejection);
            Assert.AreEqual(1, events, "exactly one mapping event");
            Assert.IsTrue(disarmed, "destination disarmed at the actual mapping");
            Assert.Less(Vector3.Distance(expectedArrival, arrival), 0.04f, $"mapping arrival {arrival}");
            AssertExitArrival(target, arrival);
            Assert.AreEqual(count + 1, Box.Traversal.TraversalCount);
            Assert.AreEqual(playerCount, Traversal.TraversalCount, "box delivery does not take the player through");
            Assert.AreEqual(Home, RoomName);
            yield return WaitUntil(() => Box.IsGrounded, 5f);
            yield return WaitSeconds(0.4f);
            Assert.IsTrue(Box.IsGrounded);
            Assert.AreEqual(Home, Box.Room.RoomId);
            Assert.AreEqual(count + 1, Box.Traversal.TraversalCount, "settling must not self-loop again");
        }

        protected static void AssertExitArrival(string target, Vector3 arrival)
        {
            DoorFrame frame = Graph.FrameOf(target);
            Assert.IsTrue(ObjectTraversal.Fits(frame, arrival, 1f), "box fits the opening laterally and vertically");
            float depth = Vector3.Dot(arrival - frame.InnerCenter, -frame.Normal);
            Assert.AreEqual(0.51f, depth, 0.011f, "one-metre box uses half-size + exit skin");
            Assert.LessOrEqual(depth + 0.5f, DoorTraversalSolver.ExitBoxDepth + 0.011f,
                "allow the contract's 0.01 m skin protrusion beyond the one-metre exit box");
        }

        protected IEnumerator Power(bool expected)
        {
            yield return WaitUntil(() => Plate.IsPressed == expected && Plate.Powers.All(s => G.IsPowered(s) == expected), 3f);
            yield return WaitSeconds(0.25f);
            Assert.AreEqual(expected, Plate.IsPressed);
            foreach (string s in Plate.Powers) Assert.AreEqual(expected, G.IsPowered(s), s + " power");
        }

        protected IEnumerator SustainedPlate()
        {
            yield return Power(true);
            Bounds bounds = Box.GetComponent<BoxCollider>().bounds;
            Vector3 p = Plate.transform.position;
            Assert.LessOrEqual(bounds.min.x, p.x - 0.4f + 0.01f);
            Assert.GreaterOrEqual(bounds.max.x, p.x + 0.4f - 0.01f);
            Assert.LessOrEqual(bounds.min.z, p.z - 0.4f + 0.01f);
            Assert.GreaterOrEqual(bounds.max.z, p.z + 0.4f - 0.01f);
            Assert.Greater(Vector3.ProjectOnPlane(Motor.FeetPosition - p, Vector3.up).magnitude, 0.9f,
                "player is off the sensing square");
            Vector3 settled = Box.transform.position;
            float end = RobotTime + 1f;
            while (RobotTime < end)
            {
                Assert.IsTrue(Plate.IsPressed && Box.IsGrounded);
                foreach (string s in Plate.Powers) Assert.IsTrue(G.IsPowered(s), s + " sustained power");
                Assert.AreEqual(Home, Box.Room.RoomId, "support changes must not change membership");
                Assert.LessOrEqual(Vector3.Distance(settled, Box.transform.position), 0.011f, "no tray jitter");
                yield return null;
            }
            Assert.Less(Vector3.Distance(PlatePoint, Box.transform.position), 0.12f, "box rests on the 0.02 m tray rim");
            Assert.AreEqual(PlatePoint.y, Box.transform.position.y, 0.02f);
            Assert.IsTrue(Box.Traversal.IsArmed(West), "sideways clearance / high-door fall rearmed the destination");
        }

        protected IEnumerator Cross(string source, string destination, Vector3? clearFeet = null, bool land = true)
        {
            int before = Traversal.TraversalCount;
            DoorFrame f = Graph.FrameOf(source);
            if (f.Category == DoorCategory.Wall) yield return Walk(f.Center - f.Normal * 1.8f);
            bool enabled = Input.enabled;
            Input.enabled = false;
            float end = RobotTime + 10f;
            try
            {
                while (Traversal.TraversalCount == before && RobotTime < end)
                {
                    if (Traversal.IsTransitioning) Motor.ClearInput();
                    else
                    {
                        Vector3 to = f.Category == DoorCategory.Floor ? f.Center - Motor.FeetPosition : f.Normal;
                        float angle = ObjectPushRobot.TurnToward(Motor, Camera, to);
                        Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up * (f.Category == DoorCategory.Floor ? 0.25f : 1f) : Vector2.zero;
                    }
                    yield return null;
                }
                Motor.ClearInput();
                yield return WaitUntil(() => !Traversal.IsTransitioning && RoomName == destination, 4f);
            }
            finally { Motor.ClearInput(); Input.enabled = enabled; }
            Assert.AreEqual(before + 1, Traversal.TraversalCount, source + " crossed exactly once");
            Assert.AreEqual(destination, RoomName);
            if (clearFeet.HasValue) yield return Walk(clearFeet.Value, land: land);
            if (land)
            {
                yield return WaitUntil(() => Motor.IsGrounded, 4f);
                Assert.IsTrue(Motor.IsGrounded);
            }
        }

        protected IEnumerator SeeExit()
        {
            yield return Walk(new Vector3(-4f, 4f, -1.6f));
            yield return Walk(new Vector3(-5.64f, 4f, -5.14f), 0.04f);
            Assert.AreEqual(4.01f, Motor.FeetPosition.y, 0.04f, "CLAIM is on the walkable floor");
            yield return WaitSeconds(0.2f);
            for (int attempt = 0; attempt < 3 && !G.Socket("Socket_X_r").IsDiscovered; attempt++)
            {
                Vector3? point = C3CAutoplay.BestGazePoint(Gaze, Graph.FrameOf("Socket_X_r"), Camera.transform.position, "Socket_X_r");
                Assert.IsTrue(point.HasValue, "standing CLAIM ray must cross the sealed rooms' glass");
                GlassLine(Camera.transform.position, point.Value, 2);
                yield return AimAt(point.Value);
                yield return WaitUntil(() => G.Socket("Socket_X_r").IsDiscovered, 1.5f);
            }
            Assert.IsTrue(G.Socket("Socket_X_r").IsDiscovered);
            Camera.SetPitch(0f);
        }

        protected static void GlassLine(Vector3 eye, Vector3 point, int panes)
        {
            Vector3 d = point - eye;
            var hits = Physics.RaycastAll(eye, d.normalized, d.magnitude - 0.3f, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => h.collider.GetComponentInParent<PlayerMotor>() == null).ToArray();
            Assert.AreEqual(panes, hits.Count(h => WindowGlass.Is(h.collider)), "real glass panes crossed");
            Assert.IsFalse(hits.Any(h => !WindowGlass.Is(h.collider)),
                "blocked sightline: " + string.Join(", ", hits.Where(h => !WindowGlass.Is(h.collider)).Select(h => h.collider.name)));
        }

        protected IEnumerator ResetInitial()
        {
            LevelLayout layout = LevelLayout.FromJson(Graph.LevelJson.text);
            bool gazeEnabled = Gaze.enabled, observed = false;
            Gaze.enabled = false;
            void OnReset()
            {
                observed = true;
                foreach (var room in layout.rooms)
                {
                    RoomShell shell = Graph.Rooms.Single(r => r.RoomId == room.roomId);
                    Assert.AreEqual(shell.InitialPose, shell.Pose, "shells reset before checking the box");
                    Assert.Less(Vector3.Distance(room.position, shell.transform.position), 0.0001f);
                    foreach (var door in room.doors)
                        Assert.AreEqual(door.discovered, G.Socket(door.socketId).IsDiscovered, door.socketId + " black-frame discovery snapshot");
                }
                Assert.AreEqual(Home, Box.Room.RoomId, "foreign-room membership resets on the black frame");
                Assert.Less(Vector3.Distance(new Vector3(3f, FloorY + 0.5f, 0f), Box.transform.position), 0.02f);
                Assert.IsEmpty(Box.Traversal.Disarmed);
                foreach (var s in G.Sockets) Assert.IsFalse(Box.Traversal.IsHeld(s.SocketId), s.SocketId + " hold cleared");
            }
            Puzzle.PuzzleReset += OnReset;
            int before = Puzzle.ResetCount;
            try
            {
                yield return ResetByKey();
                Assert.IsTrue(observed);
                Assert.AreEqual(before + 1, Puzzle.ResetCount);
                Assert.AreEqual(layout.connections.Count, G.Connections.Count());
                foreach (var room in layout.rooms)
                foreach (var door in room.doors)
                {
                    string id = door.socketId;
                    string partner = layout.connections.Where(c => c.a == id || c.b == id).Select(c => c.a == id ? c.b : c.a).SingleOrDefault();
                    Assert.AreEqual(partner, G.PartnerOf(id), id + " initial link");
                    Assert.AreEqual(door.powered, G.IsPowered(id), id + " initial power");
                    Assert.AreEqual(door.discovered || room.roomId == Home, G.Socket(id).IsDiscovered, id + " snapshot plus spawn-room discovery");
                    Assert.IsFalse(Graph.IsHeldClosed(id) || Box.Traversal.IsHeld(id));
                    Assert.AreEqual(!G.IsTraversable(id), Graph.IsMembraneSolid(id));
                }
                Assert.IsFalse(Plate.IsPressed || Box.InStasis || Box.IsBeingPushed || Box.Visuals.IsPhased);
                Assert.IsTrue(Box.IsGrounded);
                Assert.Less(Vector3.Distance(new Vector3(3f, FloorY + 0.5f, 0f), Box.transform.position), 0.02f);
                Assert.Less(Quaternion.Angle(Quaternion.identity, Box.transform.rotation), 0.01f);
                Assert.IsEmpty(Traversal.Arming.Disarmed);
                Assert.AreEqual(0, Puzzle.Connects + Puzzle.Rotations + Puzzle.Traversals + Puzzle.Cuts + Puzzle.Folds);
                AssertAtSpawn(layout.playerSpawn.position, Vector3.right);
                Assert.AreEqual(0f, Traversal.FadeAlpha);
            }
            finally { Puzzle.PuzzleReset -= OnReset; Gaze.enabled = gazeEnabled; }
        }

        protected IEnumerator MainRun()
        {
            bool? verdict = null;
            string failure = null;
            bool complete = false, onGoal = false;
            int maps = 0;
            var lines = new List<string>();
            int connects = Puzzle.Connects, traversals = Puzzle.Traversals;
            void Finished(AutoplayRunner runner)
            {
                if (runner.LevelId != SceneName) return;
                verdict = runner.Passed; failure = runner.FailReason;
            }
            void Completed(GoalZone goal)
            {
                complete = Puzzle.State == PuzzleState.Completing;
                onGoal = goal.Contains(Motor.FeetPosition + Motor.Up * 0.05f);
            }
            void Mapped(MovableBody body, string from, string to)
            {
                if (body != Box) return;
                maps++;
                Assert.AreEqual(East, from); Assert.AreEqual(West, to);
                AssertExitArrival(to, body.transform.position);
                Assert.Less(Vector3.Distance(new Vector3(-5.49f, IsC1 ? 0.5f : 7.5f, 0f), body.transform.position), 0.04f);
                Assert.AreEqual(Home, RoomName);
                Assert.Greater(Motor.FeetPosition.x, 0f, "player stays east during the independent box delivery");
            }
            void Capture(string line, string stack, LogType type) { lines.Add(line); }
            AutoplayRunner.Finished += Finished;
            Puzzle.Completed += Completed;
            ObjectTraversal.Traversed += Mapped;
            Application.logMessageReceived += Capture;
            var go = new GameObject("C2C test autoplay");
            try
            {
                if (IsC1) go.AddComponent<LevelC2C1Autoplay>(); else go.AddComponent<LevelC2C2Autoplay>();
                yield return WaitUntil(() => verdict.HasValue, 180f);
                Assert.AreEqual(true, verdict, failure ?? "autoplay timed out in game time");
                Assert.IsTrue(complete && onGoal, "PASS requires the real GoalZone and PuzzleComplete");
                Assert.IsTrue(lines.Any(l => l.Contains("[PuzzleDirector] PuzzleComplete")));
                Assert.AreEqual(1, maps);
                Assert.AreEqual(IsC1 ? 0 : 2, Puzzle.Connects - connects);
                Assert.AreEqual(1, Puzzle.Traversals - traversals);
                Assert.AreEqual(1, lines.Count(l => l.StartsWith("[Playtest] object_traverse ") && l.Contains("result=ok")));
                Assert.IsFalse(lines.Any(l => l.StartsWith("[Playtest] reset ")));
                Assert.AreEqual(Home, Box.Room.RoomId);
                yield return SustainedPlate();
            }
            finally
            {
                AutoplayRunner.Finished -= Finished;
                Puzzle.Completed -= Completed;
                ObjectTraversal.Traversed -= Mapped;
                Application.logMessageReceived -= Capture;
                Object.Destroy(go);
                Input.enabled = true;
            }
        }

        // Isolated state setup only. Main solutions and fatal routes never place or teleport a body.
        protected static void StageBox(Vector3 center)
        {
            MovableBody box = MovableBody.All.Single();
            box.EnterStasis(); box.transform.position = center; box.ExitStasis(); Physics.SyncTransforms();
        }

        protected static IEnumerator StagePlayer(Vector3 feet)
        {
            Motor.ClearInput(); Motor.Teleport(feet, Quaternion.identity); Traversal.ResetState();
            yield return WaitSeconds(0.25f);
            Assert.IsTrue(Motor.IsGrounded);
        }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC2C1PlayTests : LevelC2CPlayTests
    {
        protected override string SceneName => LevelC2C1Autoplay.Id;

        IEnumerator Loop()
        {
            yield return Send(East, West, new Vector3(-5.49f, 0.5f, 0f));
            Assert.Less(Vector3.Distance(new Vector3(-5.49f, 0.5f, 0f), Box.transform.position), 0.03f);
            Assert.IsFalse(Box.Traversal.IsArmed(West));
            yield return Power(false);
        }

        IEnumerator PlateBox()
        {
            yield return Walk(new Vector3(2f, 0f, -2f));
            yield return Walk(new Vector3(-4f, 0f, -2f));
            yield return Walk(new Vector3(-5.49f, 0f, -1.1f), 0.04f);
            yield return PushTo(Vector3.forward, PlatePoint);
            yield return Walk(new Vector3(-4f, 0f, 1.4f));
            yield return SustainedPlate();
        }

        IEnumerator BoxBackToWest()
        {
            yield return Walk(new Vector3(-4f, 0f, 4f));
            yield return Walk(new Vector3(-5.49f, 0f, 4f));
            yield return PushTo(Vector3.back, new Vector3(-5.49f, 0.5f, 0f));
            yield return Walk(new Vector3(-4f, 0f, 1.4f));
            yield return Power(false);
        }

        IEnumerator ApproachNorthExit()
        {
            yield return Walk(new Vector3(1f, 0f, 1.4f));
            yield return Walk(new Vector3(1f, 0f, 4.3f));
            yield return Walk(new Vector3(3f, 0f, 4.3f));
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator MainSolution_SelfLoopSidePushAndGoal_Completes()
        { yield return LoadRobot(); yield return MainRun(); }

        // The detailed design's death_frontier is empty. These refusals must remain recoverable.
        [UnityTest, Timeout(900000)]
        public IEnumerator Loop_DisarmedReverseBlocked_SidePushRearms_ReturnAndRedeliver_Reset()
        {
            yield return LoadRobot();
            Scanner.Open = true;
            yield return WaitSeconds(0.25f);
            StringAssert.Contains("L-1 <-> L-2", Scanner.Text);
            Assert.IsFalse(Graph.Rooms.SelectMany(r => r.GetComponentsInChildren<WindowGlass>()).Any(), "C1 has no window discovery shortcut");
            yield return Loop();
            yield return Walk(new Vector3(-4.44f, 0f, 0f));
            yield return Drive(Vector3.left, 2f);
            Assert.AreEqual(1, Box.Traversal.TraversalCount, "immediate reverse push cannot loop a disarmed box");
            Assert.IsFalse(Box.Traversal.IsArmed(West));
            Assert.AreEqual(-5.49f, Box.transform.position.x, 0.02f);
            yield return Walk(new Vector3(-4f, 0f, -2f));
            yield return Walk(new Vector3(-5.49f, 0f, -1.1f));
            yield return PushTo(Vector3.forward, new Vector3(-5.49f, 0.5f, 1.3f));
            Assert.IsFalse(Box.Traversal.IsArmed(West), "leaving the door centre is insufficient: measure from the opening rectangle");
            yield return PushTo(Vector3.forward, PlatePoint);
            yield return Walk(new Vector3(-4f, 0f, 1.4f));
            yield return SustainedPlate();
            yield return BoxBackToWest();
            yield return Walk(new Vector3(-4f, 0f, 0f));
            yield return Send(West, East, new Vector3(5.49f, 0.5f, 0f));
            Assert.IsFalse(Box.Traversal.IsArmed(East));
            yield return Walk(new Vector3(4f, 0f, 1.5f));
            yield return Walk(new Vector3(5.49f, 0f, 1.1f));
            yield return PushTo(Vector3.back, new Vector3(5.49f, 0.5f, -2.6f));
            Assert.IsTrue(Box.Traversal.IsArmed(East), "east_clear also rearms its destination");
            yield return Walk(new Vector3(4f, 0f, -1.4f));
            yield return Walk(new Vector3(4f, 0f, -4f));
            yield return Walk(new Vector3(5.49f, 0f, -4f));
            yield return PushTo(Vector3.forward, new Vector3(5.49f, 0.5f, 0f));
            yield return Walk(new Vector3(4f, 0f, -1.4f));
            yield return Walk(new Vector3(4.3f, 0f, 0f));
            yield return Send(East, West, new Vector3(-5.49f, 0.5f, 0f));
            Assert.AreEqual(3, Box.Traversal.TraversalCount, "outbound, reverse, and redelivery without Reset");
            yield return ResetInitial();
            yield return Loop();
            yield return PlateBox();
            yield return ResetInitial(); // reset while the original self-loop destination is now rearmed
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator FollowThrough_NudgesWestAndEastInwardOneMetre_Reset()
        {
            yield return LoadRobot();
            yield return Loop();
            int nudges = Box.NudgeCount;
            yield return Cross(East, Home);
            Assert.AreEqual(nudges + 1, Box.NudgeCount, "player really followed the box through the same door");
            Assert.Less(Vector3.Distance(Vector3.right, Box.LastNudge), 0.011f);
            Assert.AreEqual(-4.49f, Box.transform.position.x, 0.02f);
            yield return ResetInitial();
            yield return Loop();
            yield return Walk(new Vector3(-4f, 0f, -2f));
            yield return Walk(new Vector3(-4f, 0f, 0f));
            // Leave/re-enter the opening laterally before the reverse push.
            yield return Walk(new Vector3(-5.49f, 0f, -1.1f));
            yield return PushTo(Vector3.forward, PlatePoint);
            yield return Walk(new Vector3(-4f, 0f, 1.4f));
            yield return BoxBackToWest();
            yield return Walk(new Vector3(-4f, 0f, 0f));
            yield return Send(West, East, new Vector3(5.49f, 0.5f, 0f));
            nudges = Box.NudgeCount;
            yield return Cross(West, Home);
            Assert.AreEqual(nudges + 1, Box.NudgeCount);
            Assert.Less(Vector3.Distance(Vector3.left, Box.LastNudge), 0.011f);
            Assert.AreEqual(4.49f, Box.transform.position.x, 0.02f);
            yield return ResetInitial();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Ridge_BlocksBoxAcrossCentreAndBothEnds_PlayerStepsBothWays_Reset()
        {
            yield return LoadRobot();
            yield return Walk(new Vector3(4.3f, 0f, -1.5f));
            yield return Walk(ObjectPushRobot.PushStance(Motor, Box, Vector3.left));
            yield return Drive(Vector3.left, 3f);
            Assert.That(Box.transform.position.x, Is.InRange(0.64f, 0.72f), "one-metre box stops east of the 0.25 m ridge");
            Assert.AreEqual(0, Box.Traversal.TraversalCount);
            yield return Walk(new Vector3(1.5f, 0f, -2f));
            yield return Walk(new Vector3(-1.5f, 0f, -2f));
            Assert.AreEqual(0.01f, Motor.FeetPosition.y, 0.04f);
            yield return Walk(new Vector3(1.5f, 0f, -2f));
            Assert.AreEqual(0.01f, Motor.FeetPosition.y, 0.04f);
            yield return ResetInitial();
            foreach (float z in new[] { -5.45f, 5.45f })
            {
                // Probe the two continuous-space ends; the solver has no spots here.
                StageBox(new Vector3(2f, 0.5f, z));
                yield return StagePlayer(new Vector3(3.1f, 0f, z));
                yield return Drive(Vector3.left, 2f);
                Assert.GreaterOrEqual(Box.transform.position.x, 0.64f, "no gap around the ridge at z=" + z);
                Assert.AreEqual(Home, Box.Room.RoomId);
                yield return ResetInitial();
            }
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator PlayerPlate_LeavingCutsBothExitEnds_OfflineDoorBlocks_ResetThenMain()
        {
            yield return LoadRobot();
            yield return Walk(new Vector3(-4f, 0f, -2f));
            yield return Walk(new Vector3(-5.45f, 0f, 2.6f));
            yield return Power(true);
            Assert.AreEqual(3f, Box.transform.position.x, 0.02f, "only the player is on the plate");
            yield return Walk(new Vector3(-4f, 0f, 1.4f));
            yield return Power(false);
            yield return ApproachNorthExit();
            int count = Traversal.TraversalCount;
            yield return Drive(Vector3.forward, 2f);
            Assert.AreEqual(count, Traversal.TraversalCount);
            Assert.AreEqual(Home, RoomNear);
            Assert.Greater(Motor.FeetPosition.z, 5.3f, "actually reached the offline exit");
            Assert.IsTrue(Graph.IsMembraneSolid("Socket_L_exit") && Graph.IsMembraneSolid("Socket_X_entry"));
            yield return ResetInitial();
            yield return MainRun();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator OccupiedWestExit_RejectsHoldsRetries_AndResetClearsLiveHold()
        {
            yield return LoadRobot();
            // One player cannot push from the east and stand in the west exit simultaneously.
            // Keep the real player in the exit and exercise the body's collision push API for this isolated check.
            yield return StagePlayer(new Vector3(-5.5f, 0f, 0f));
            yield return PushWithOccupiedExit();
            Assert.IsTrue(Box.Traversal.IsHeld(East));
            yield return ResetInitial(); // black frame must clear the hold before its normal one-second expiry
            yield return StagePlayer(new Vector3(-5.5f, 0f, 0f));
            yield return PushWithOccupiedExit();
            float refusedAt = Time.time;
            yield return StagePlayer(new Vector3(2f, 0f, -2f));
            float end = RobotTime + 4f;
            while (Box.Traversal.TraversalCount == 0 && RobotTime < end)
            {
                Box.TryPush(Vector3.right, Time.deltaTime);
                if (Time.time < refusedAt + ObjectTraversal.RetryInterval - 0.02f)
                    Assert.AreEqual(0, Box.Traversal.TraversalCount, "no retry before the exit hold expires");
                yield return null;
            }
            Assert.AreEqual(1, Box.Traversal.TraversalCount, "moving the player away permits delivery");
            Assert.GreaterOrEqual(Time.time - refusedAt, ObjectTraversal.RetryInterval - 0.02f);
            Assert.AreEqual(West, Box.Traversal.LastTarget);
            yield return ResetInitial();
        }

        IEnumerator PushWithOccupiedExit()
        {
            float end = RobotTime + 5f;
            while (Box.Traversal.LastRejection != ObjectTraversalRejection.ExitBlocked && RobotTime < end)
            {
                Box.TryPush(Vector3.right, Time.deltaTime);
                yield return null;
            }
            // LastRejection is historical across Reset; the live hold proves this attempt actually reached the exit.
            while (!Box.Traversal.IsHeld(East) && RobotTime < end)
            {
                Box.TryPush(Vector3.right, Time.deltaTime);
                yield return null;
            }
            Assert.IsTrue(Box.Traversal.IsHeld(East));
            Assert.AreEqual(ObjectTraversalRejection.ExitBlocked, Box.Traversal.LastRejection);
            StringAssert.Contains("reason=blocked", Log.LastLine);
            Assert.AreEqual(Home, Box.Room.RoomId);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Reset_ForeignRoomBoxAndDiscoveredX_ReturnToAuthoredState()
        {
            yield return LoadRobot();
            // C1's only box cannot sustain the plate and travel to X. This is Reset isolation, not a claimed route.
            StageBox(new Vector3(1.5f, 0.5f, 16f));
            yield return StagePlayer(new Vector3(0f, 0f, 13.5f));
            Assert.AreEqual("Room_X", Box.Room.RoomId);
            Assert.IsTrue(G.Socket("Socket_X_entry").IsDiscovered);
            yield return ResetInitial();
            Assert.IsFalse(G.Socket("Socket_X_entry").IsDiscovered);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator ContinuousWallAndCornerPush_ResetRestoresWedgedBox()
        {
            yield return LoadRobot();
            yield return Walk(new Vector3(1.5f, 0f, 1.3f));
            yield return Walk(new Vector3(3f, 0f, 1.3f));
            yield return Walk(ObjectPushRobot.PushStance(Motor, Box, Vector3.back));
            yield return Drive(Vector3.back, 3.5f);
            Assert.That(Box.transform.position.z, Is.InRange(-5.51f, -5.4f));
            yield return Walk(new Vector3(1.8f, 0f, -4.4f));
            yield return Walk(ObjectPushRobot.PushStance(Motor, Box, Vector3.right));
            yield return Drive(Vector3.right, 2f);
            Assert.That(Box.transform.position.x, Is.InRange(5.4f, 5.51f));
            Assert.That(Box.transform.position.z, Is.InRange(-5.51f, -5.4f));
            foreach (Vector3 axis in new[] { Vector3.left, Vector3.forward })
                Assert.IsFalse(Box.Room.Contains(ObjectPushRobot.PushStance(Motor, Box, axis)),
                    "a normal push out of this corner would require standing outside the room");
            yield return ResetInitial();
        }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC2C2PlayTests : LevelC2CPlayTests
    {
        protected override string SceneName => LevelC2C2Autoplay.Id;

        IEnumerator ReturnEast()
        {
            yield return Walk(new Vector3(-4f, 4f, -1.6f));
            yield return Walk(new Vector3(2f, 4f, -1f));
        }

        IEnumerator PreparePlate()
        {
            yield return SeeExit();
            yield return ReturnEast();
            yield return ConnectByInput(East, West);
            yield return Send(East, West, new Vector3(-5.49f, 7.5f, 0f));
            Assert.Less(Vector3.Distance(PlatePoint, Box.transform.position), 0.04f);
            Assert.Greater(Box.LastLandingSpeed, 6f, "actual three-metre gravity fall after mapping");
            yield return SustainedPlate();
        }

        IEnumerator DropPlayer()
        {
            yield return Walk(new Vector3(3f, 4f, -1.4f));
            yield return Cross("Socket_H_bad", "Room_D", new Vector3(15.6f, 0f, -1.4f));
            Assert.AreEqual(0.01f, Motor.FeetPosition.y, 0.04f, "D_clear is reachable on the floor, beside any central box");
        }

        IEnumerator NoReturnFromD()
        {
            RoomShell d = Graph.Rooms.Single(r => r.RoomId == "Room_D");
            Assert.AreEqual("Room_D", RoomName);
            Assert.AreEqual(1, d.Doors.Count);
            Assert.IsFalse(d.Doors.Any(s => G.Socket(s.socketId).IsReconfigurable), "no local red CONNECT source");
            Assert.IsEmpty(d.GetComponentsInChildren<PressurePlate>(), "D has no plate to replace H's missing supply");
            DoorFrame ceiling = Graph.FrameOf("Socket_D_c");
            Assert.AreEqual(DoorClass.CeilingHatch, ceiling.Class);
            Assert.AreEqual(3.625f, ceiling.Center.y, 0.001f);
            int count = Traversal.TraversalCount;
            yield return AimAt(ceiling.Center);
            yield return Tap(m_Keyboard.cKey);
            yield return Tap(m_Keyboard.rKey);
            Assert.IsNull(Connect.Source, "a discovered remote red door cannot become D's local source");
            Assert.AreEqual(ConnectMode.SelectSource, Connect.Mode);
            Connect.Exit();
            Camera.SetPitch(0f);
            float highestCentre = Motor.transform.position.y, highestFeet = Motor.FeetPosition.y;
            for (int i = 0; i < 3; i++)
            {
                yield return Tap(m_Keyboard.spaceKey);
                float end = RobotTime + 0.95f;
                while (RobotTime < end)
                {
                    highestCentre = Mathf.Max(highestCentre, Motor.transform.position.y);
                    highestFeet = Mathf.Max(highestFeet, Motor.FeetPosition.y);
                    yield return null;
                }
            }
            Assert.Greater(highestFeet, 0.7f, "exercised actual jumps");
            Assert.Less(highestCentre, ceiling.Center.y - 0.1f, "capsule centre cannot reach the ceiling traversal plane");
            if (Box.Room.RoomId == "Room_D")
                Assert.Less(Box.Size + Motor.Tuning.jumpHeight + Motor.Tuning.height * 0.5f + 0.02f, ceiling.Center.y,
                    "even a jump from the one-metre crate cannot put the capsule centre through D_c");
            Assert.AreEqual(count, Traversal.TraversalCount);
            Assert.AreEqual("Room_D", RoomName);
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State, "being trapped did not complete the puzzle");
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator MainSolution_HighDoorDropRewireAndGoal_Completes()
        { yield return LoadRobot(); yield return MainRun(); }

        [UnityTest, Timeout(900000), AllowStuck("D: a 3.5 m room whose only door is in the ceiling")]
        public IEnumerator Fatal_PlayerFallsIntoD_NoLocalSourceOrReturn_ResetThenMain()
        { yield return FatalPlayer(false); }

        [UnityTest, Timeout(900000), AllowStuck("D: a 3.5 m room whose only door is in the ceiling")]
        public IEnumerator Fatal_PlayerFallsIntoD_EvenWithBoxPower_ResetThenMain()
        { yield return FatalPlayer(true); }

        IEnumerator FatalPlayer(bool powered)
        {
            yield return LoadRobot();
            if (powered) yield return PreparePlate();
            yield return DropPlayer();
            Assert.AreEqual(Home, Box.Room.RoomId);
            yield return Power(powered);
            yield return NoReturnFromD();
            yield return ResetInitial();
            yield return MainRun();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Fatal_BoxPushedIntoD_ReconnectCannotSupplyExit_PlayerFollows_ResetThenMain()
        {
            yield return LoadRobot();
            yield return Walk(new Vector3(1.5f, 4f, 1.3f));
            yield return Walk(new Vector3(3f, 4f, 1.3f));
            yield return Walk(ObjectPushRobot.PushStance(Motor, Box, Vector3.back));
            int count = Box.Traversal.TraversalCount;
            Vector3 arrival = Vector3.zero;
            int maps = 0;
            void Observe(MovableBody body, string source, string target)
            {
                if (body != Box) return;
                maps++;
                Assert.AreEqual("Socket_H_bad", source);
                Assert.AreEqual("Socket_D_c", target);
                arrival = body.transform.position;
                Assert.IsFalse(body.Traversal.IsArmed(target));
                AssertExitArrival(target, arrival);
            }
            ObjectTraversal.Traversed += Observe;
            bool enabled = Input.enabled;
            Input.enabled = false;
            float end = RobotTime + 12f;
            try
            {
                FaceToward(Motor.FeetPosition + Vector3.back);
                while (Box.IsGrounded && Box.Traversal.TraversalCount == count && RobotTime < end)
                {
                    Motor.MoveInput = Vector2.up;
                    yield return null;
                }
                // Stop on the solid north rim when the crate loses support; keep observing its gravity-driven crossing.
                Motor.ClearInput();
                yield return WaitUntil(() => Box.Traversal.TraversalCount > count, 4f);
            }
            finally { Motor.ClearInput(); Input.enabled = enabled; ObjectTraversal.Traversed -= Observe; }
            Assert.AreEqual(1, maps, "real push into H_bad automatically traversed D_c once");
            Assert.AreEqual(count + 1, Box.Traversal.TraversalCount);
            Assert.AreEqual(14f, arrival.x, 0.03f);
            Assert.AreEqual(2.99f, arrival.y, 0.02f);
            // A continuous push can start falling as soon as the whole box fits the hole, before its centre reaches z=-3.
            Assert.AreEqual(-3f, arrival.z, 0.61f, "preserve the actual hatch offset instead of inventing a centred fall");
            yield return WaitUntil(() => Box.Room.RoomId == "Room_D" && Box.IsGrounded, 5f);
            Assert.AreEqual("Room_D", Box.Room.RoomId);
            Assert.IsTrue(Box.IsGrounded && Box.Traversal.IsArmed("Socket_D_c"));
            Assert.AreEqual(0.5f, Box.transform.position.y, 0.02f);
            Debug.Log($"[C2C robot] bad-hatch box arrival={arrival}; settled={Box.transform.position}");
            Assert.AreEqual(Home, RoomName, "box drops first; player stays by the marked rim");
            yield return Power(false);
            yield return Walk(new Vector3(2f, 4f, -1f));
            yield return SeeExit();
            yield return ReturnEast();
            yield return ConnectByInput(East, West);
            yield return ConnectByInput(East, "Socket_X_r");
            Assert.IsFalse(G.IsPowered("Socket_X_r") || Graph.IsTraversable(East));
            Assert.AreEqual("Room_D", Box.Room.RoomId, "rewiring cannot recover the crate from the fixed ceiling-only room");
            Assert.IsFalse(Graph.Rooms.Single(r => r.RoomId == "Room_D").Doors.Any(s => G.Socket(s.socketId).IsReconfigurable));
            yield return DropPlayer();
            Assert.Less(Vector3.ProjectOnPlane(Motor.FeetPosition - new Vector3(15.6f, 0f, -1.4f), Vector3.up).magnitude, 0.2f);
            yield return NoReturnFromD();
            yield return ResetInitial(); // box really was in another room, not just at a staged coordinate
            yield return MainRun();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Sightlines_StandingClaimAndDangerPreview_CrossTwoGlassPanes()
        {
            yield return LoadRobot();
            Assert.IsFalse(G.Socket("Socket_X_r").IsDiscovered);
            Assert.IsTrue(Graph.IsMembraneSolid(East) && Graph.IsMembraneSolid(West));
            Assert.AreEqual(3f, Graph.FrameOf(West).Threshold, 0.001f);
            yield return SeeExit();
            yield return ReturnEast();
            yield return Walk(new Vector3(5f, 4f, -1.3f));
            yield return Walk(new Vector3(5f, 4f, -3.5f));
            Assert.IsTrue(Motor.IsGrounded);
            Assert.AreEqual(4.01f, Motor.FeetPosition.y, 0.04f, "danger preview stands on solid H floor east of the hatch");
            GlassLine(Camera.transform.position, new Vector3(15f, 0.05f, -3f), 2);
            Assert.IsEmpty(Graph.Rooms.Single(r => r.RoomId == "Room_D").GetComponentsInChildren<PressurePlate>());
            yield return ResetInitial();
            Assert.IsFalse(G.Socket("Socket_X_r").IsDiscovered);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator ExitFirst_ConnectSucceeds_PlayerAndBoxBlocked_SelfLoopRecovers_Reset()
        {
            yield return LoadRobot();
            yield return SeeExit();
            yield return Walk(new Vector3(-5.45f, 4f, 0f));
            yield return Power(true); // player alone can light X_r, but cannot carry that supply to the low door
            yield return ReturnEast();
            yield return Power(false);
            yield return ConnectByInput(East, "Socket_X_r");
            Assert.IsTrue(Connect.LastResult.Succeeded, "power gates traversal, not CONNECT");
            yield return Walk(new Vector3(4.3f, 4f, -1.5f));
            yield return Walk(new Vector3(4.3f, 4f, 0f));
            int playerCount = Traversal.TraversalCount;
            yield return Drive(Vector3.right, 2f);
            Assert.AreEqual(playerCount, Traversal.TraversalCount);
            Assert.AreEqual(Home, RoomNear);
            Assert.Greater(Motor.FeetPosition.x, 5.3f, "player reached the offline door without the box in front");
            yield return Walk(new Vector3(4f, 4f, -1.6f));
            yield return Walk(new Vector3(2f, 4f, -1.6f));
            yield return Walk(ObjectPushRobot.PushStance(Motor, Box, Vector3.right));
            int boxCount = Box.Traversal.TraversalCount;
            yield return Drive(Vector3.right, 3f);
            Assert.AreEqual(boxCount, Box.Traversal.TraversalCount);
            Assert.That(Box.transform.position.x, Is.InRange(5.4f, 5.51f), "unpowered membrane physically stopped the box");
            yield return Power(false);
            yield return ConnectByInput(East, West);
            yield return Send(East, West, new Vector3(-5.49f, 7.5f, 0f));
            yield return SustainedPlate();
            yield return ResetInitial();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Plate_SidePushOffAndBack_ThinRimRestoresPower_RewireLeavesBox_Reset()
        {
            yield return LoadRobot();
            yield return PreparePlate();
            yield return Walk(new Vector3(2f, 4f, -1.6f));
            yield return Walk(new Vector3(-4f, 4f, -1.6f));
            yield return Walk(new Vector3(-5.49f, 4f, -1.1f));
            yield return PushTo(Vector3.forward, new Vector3(-5.49f, 4.5f, 2.6f));
            yield return Walk(new Vector3(-4f, 4f, 1.4f));
            yield return Power(false);
            yield return Walk(new Vector3(-4f, 4f, 4f));
            yield return Walk(new Vector3(-5.49f, 4f, 4f));
            yield return PushTo(Vector3.back, PlatePoint);
            yield return Walk(new Vector3(-4f, 4f, 1.4f));
            yield return SustainedPlate();
            Vector3 resting = Box.transform.position;
            yield return ConnectByInput(East, "Socket_X_r");
            Assert.IsNull(G.PartnerOf(West));
            Assert.IsTrue(Graph.IsMembraneSolid(West));
            yield return SustainedPlate();
            Assert.LessOrEqual(Vector3.Distance(resting, Box.transform.position), 0.011f);
            yield return ResetInitial();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Reset_AfterLoopAndAfterRewire_RestoresBoxLinksAndDiscovery()
        {
            yield return LoadRobot();
            yield return PreparePlate();
            yield return ResetInitial();
            Assert.IsFalse(G.Socket("Socket_X_r").IsDiscovered);
            yield return PreparePlate(); // discovery must happen again through glass after Reset
            yield return ConnectByInput(East, "Socket_X_r");
            yield return ResetInitial();
            Assert.IsFalse(G.Socket("Socket_X_r").IsDiscovered);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator HighPlayerArrival_RecordsSill_StepsToClear_ProbesRearmedHighExit()
        {
            yield return LoadRobot();
            // Either local panel can originate the same self-loop connection.
            yield return Walk(new Vector3(-4f, 4f, -1.6f));
            yield return ConnectByInput(West, East);
            Scanner.Open = true;
            yield return WaitSeconds(0.25f);
            Assert.IsTrue(Scanner.Text.Contains("H-1 <-> H-2") || Scanner.Text.Contains("H-2 <-> H-1"));
            yield return Walk(new Vector3(4.3f, 4f, -1.6f));
            yield return Walk(new Vector3(4.3f, 4f, 0f));
            Vector3 arrivalFeet = Vector3.zero;
            void Record(string source, string target, TraversalResult result)
            { if (source == East && target == West) arrivalFeet = Motor.FeetPosition; }
            Traversal.Traversed += Record;
            try { yield return Cross(East, Home, new Vector3(-4f, 4f, -1.6f)); }
            finally { Traversal.Traversed -= Record; }
            Debug.Log($"[C2C robot] high-door arrival feet={arrivalFeet}; clear feet={Motor.FeetPosition}");
            Assert.Greater(arrivalFeet.y, 6.8f, "record mapping height before treating the current support as a floor");
            Assert.AreEqual(4.01f, Motor.FeetPosition.y, 0.05f, "walked inward / south off the three-metre sill to H_W_clear");
            Assert.IsTrue(Traversal.Arming.IsArmed(West));
            yield return ResetInitial();
            yield return PreparePlate();
            yield return Walk(new Vector3(4.3f, 4f, 0f));
            yield return Cross(East, Home, land: false);
            yield return ConnectByInput(West, "Socket_X_r");
            yield return ProbeHighReturn();
        }

        IEnumerator ProbeHighReturn()
        {
            bool enabled = Input.enabled;
            Input.enabled = false;
            int before = Traversal.TraversalCount;
            float initialY = Motor.FeetPosition.y;
            bool rearmed = Traversal.Arming.IsArmed(West);
            float end = RobotTime + 2.5f;
            try
            {
                // Jump from any actual sill support, leave the opening rectangle, then try to turn back while high.
                if (Motor.IsGrounded && initialY > 4.3f) Motor.RequestJump();
                while (!rearmed && RobotTime < end && Motor.FeetPosition.y > 5.8f)
                {
                    FaceToward(new Vector3(-4.3f, Motor.FeetPosition.y, 0f));
                    Motor.MoveInput = Vector2.up;
                    yield return null;
                    rearmed = Traversal.Arming.IsArmed(West);
                }
                FaceToward(Graph.FrameOf(West).Center + Graph.FrameOf(West).Normal * 2f);
                while (rearmed && Traversal.TraversalCount == before && RobotTime < end)
                {
                    Motor.MoveInput = Vector2.up;
                    yield return null;
                }
            }
            finally { Motor.ClearInput(); Input.enabled = enabled; }
            yield return WaitUntil(() => !Traversal.IsTransitioning, 3f);
            bool crossed = Traversal.TraversalCount == before + 1;
            Debug.Log($"[C2C robot] high return probe: initialFeetY={initialY:F3} rearmed={rearmed} crossed={crossed} room={RoomName}");
            Assert.IsTrue(Plate.IsPressed && G.IsPowered("Socket_X_r"));
            Assert.AreEqual(Home, Box.Room.RoomId, "the crate still needs its self-loop delivery");
            if (crossed)
            {
                yield return WaitUntil(() => RoomName == "Room_X", 2f);
                Assert.AreEqual("Room_X", RoomName, "successful high return is an additional physical route");
                yield return WalkOntoGoal();
                Assert.Greater(Puzzle.CompletionCount, 0);
            }
            else
            {
                Assert.AreEqual(before, Traversal.TraversalCount);
                yield return Walk(new Vector3(-4f, 4f, -1.6f), land: true);
                yield return WaitUntil(() => Motor.IsGrounded, 3f);
                Assert.AreEqual(4.01f, Motor.FeetPosition.y, 0.05f);
                yield return ResetInitial();
            }
        }
    }
}
