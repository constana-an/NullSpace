using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Core;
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
    public abstract class LevelC3CPlayTests : LevelRobotFixture
    {
        protected bool IsC1 => SceneName == LevelC3C1Autoplay.Id;
        protected MovableBody Box => MovableBody.All.Single(b => b.Id == (IsC1 ? "Box_U" : "Box_A"));
        protected string Exit => IsC1 ? "Socket_T_exit" : "Socket_P_exit";
        protected PressurePlate Plate => Object.FindObjectsByType<PressurePlate>(FindObjectsSortMode.None)
            .Single(p => p.Id == (IsC1 ? "Plate_U" : "Plate_P"));
        protected static FoldController Fold => Object.FindAnyObjectByType<FoldController>();
        protected static CutInteraction Cut => Motor.GetComponent<CutInteraction>();
        static PlayerInputController Input => Motor.GetComponent<PlayerInputController>();

        // Real motor steering, with device input suspended only while this helper owns movement.
        protected IEnumerator Walk(Vector3 feet, float tolerance = 0.08f)
        {
            bool enabled = Input.enabled;
            Input.enabled = false;
            try
            {
                Camera.SetPitch(0f);
                yield return ObjectPushRobot.WalkTo(Motor, Camera, feet, tolerance, Time.time + 12f);
            }
            finally { Motor.ClearInput(); Input.enabled = enabled; }
            Assert.Less(Vector3.ProjectOnPlane(feet - Motor.FeetPosition, Motor.Up).magnitude, tolerance + 0.12f,
                $"walk to {feet}; actual {Motor.FeetPosition}");
        }

        protected IEnumerator DiscoverFrom(Vector3 feet, string socket)
        {
            yield return Walk(feet);
            var gaze = Object.FindAnyObjectByType<SocketGazeDiscovery>();
            for (int attempt = 0; attempt < 3 && !G.Socket(socket).IsDiscovered; attempt++)
            {
                Vector3? point = C3CAutoplay.BestGazePoint(gaze, Graph.FrameOf(socket), Camera.transform.position, socket);
                Assert.IsTrue(point.HasValue, $"{socket}: no real ray through glass from {Camera.transform.position}");
                yield return AimAt(point.Value);
                yield return WaitUntil(() => G.Socket(socket).IsDiscovered, 1.5f);
            }
            Assert.IsTrue(G.Socket(socket).IsDiscovered, socket + " discovered by gaze dwell");
            Camera.SetPitch(0f);
        }

        protected IEnumerator MakeFold(string source, string target)
        {
            yield return AimAt(Graph.FrameOf(source).Center);
            Assert.IsTrue(Fold.Enter(), "enter FOLD");
            Fold.Confirm();
            Assert.AreEqual(source, Fold.Source);
            Assert.IsTrue(Fold.SelectTarget(target), target + " offered after real discovery");
            Fold.Confirm();
            Assert.IsNotNull(Fold.LastResult);
            Assert.IsTrue(Fold.LastResult.Succeeded, Fold.LastResult.Rejection.ToString());
            yield return WaitUntil(() => Fold.Mode == FoldMode.Idle, 3f);
            Assert.AreEqual(FoldMode.Idle, Fold.Mode);
            Assert.AreEqual(target, G.PartnerOf(source));
            Assert.IsFalse(Graph.IsHeldClosed(source) || Graph.IsHeldClosed(target));
            Camera.SetPitch(0f);
        }

        protected IEnumerator Cross(string socket, string room)
        {
            DoorFrame frame = Graph.FrameOf(socket);
            int before = Traversal.TraversalCount;
            yield return WalkThrough(frame.Center + frame.Normal * 3f, before + 1, 12f);
            Assert.AreEqual(room, RoomName, socket + " destination");
            Assert.AreEqual(before + 1, Traversal.TraversalCount);
            yield return WaitUntil(() => Motor.IsGrounded, 3f);
            Assert.IsTrue(Motor.IsGrounded, "grounded after Fold arrival");
        }

        protected IEnumerator OpenCut(string socket, Vector3 aim)
        {
            yield return AimAt(aim);
            Cut.RefreshAim(true);
            Assert.AreEqual(socket, Cut.AimedCut, "exposed paper can be aimed within 3 m, beside any box");
            Assert.Less(Vector3.Distance(Camera.transform.position, aim), CutInteraction.MaxDistance);
            float started = Time.time;
            Press(m_Keyboard.eKey);
            try
            {
                yield return null;
                yield return WaitUntil(() => G.IsCut(socket), 2f);
            }
            finally { Release(m_Keyboard.eKey); }
            yield return null;
            Assert.IsTrue(G.IsCut(socket), socket + " opened by held interact");
            Assert.GreaterOrEqual(Time.time - started, CutInteraction.HoldSeconds - 0.05f);
            string other = G.CutPartnerOf(socket);
            Assert.IsTrue(G.IsCut(other) && G.IsPhysical(socket) && G.IsPhysical(other));
            foreach (string id in new[] { socket, other })
            {
                Collider panel = Panel(id);
                Assert.IsFalse(panel.enabled || panel.gameObject.activeSelf, id + " collision released on cut commit");
            }
            yield return WaitSeconds(RoomGraphManager.CutAnimationSeconds + 0.1f);
            Camera.SetPitch(0f);
        }

        protected static Collider Panel(string id) => Graph.RoomOf(id).transform.Find("Collision/CutPanel_" + id).GetComponent<Collider>();

        protected IEnumerator FloorCut(string socket, Vector3 stance)
        {
            yield return Walk(stance);
            Vector3 c = Graph.FrameOf(socket).Center;
            yield return OpenCut(socket, c + new Vector3(0.85f, 0f, -0.85f));
            Assert.AreEqual(4.01f, Motor.FeetPosition.y, 0.05f, "player remains safely beside the newly opened hole");
        }

        protected IEnumerator PhysicalWalk(IEnumerator movement, string room)
        {
            int count = Traversal.TraversalCount;
            bool fade = false;
            bool enabled = Input.enabled;
            Input.enabled = false;
            void Observe(string a, string b, TraversalResult r) { fade = true; }
            Traversal.Traversed += Observe;
            try
            {
                yield return movement;
                float end = RobotTime + 5f;
                while ((!Motor.IsGrounded || RoomName != room || Motor.HorizontalSpeed >= 0.05f) && RobotTime < end)
                {
                    fade |= Traversal.IsTransitioning || Traversal.FadeAlpha > 0f;
                    yield return null;
                }
            }
            finally { Motor.ClearInput(); Input.enabled = enabled; Traversal.Traversed -= Observe; }
            string landing = $"expected {room}; actual room={RoomName}, feet={Motor.FeetPosition}, "
                + $"grounded={Motor.IsGrounded}, velocity={Motor.Velocity}";
            Assert.AreEqual(room, RoomName, "membership follows physical position through the cut; " + landing);
            Assert.IsTrue(Motor.IsGrounded, "landed without falling through the lower floor; " + landing);
            Assert.Less(Motor.HorizontalSpeed, 0.05f, "stopped after landing; " + landing);
            Assert.That(Motor.FeetPosition.y, Is.InRange(-0.04f, 1.15f), "floor or box-top landing");
            Assert.AreEqual(count, Traversal.TraversalCount, "cut is not a teleport");
            Assert.IsFalse(fade || Traversal.IsTransitioning || Traversal.FadeAlpha > 0f, "no cut traversal/fade");
        }

        protected IEnumerator Drop(string socket, string room)
        {
            yield return PhysicalWalk(C3CAutoplay.WalkIntoCut(Motor, Camera, Graph, socket, room), room);
        }

        protected IEnumerator PushTo(Vector3 axis, Vector3 target)
        {
            bool enabled = Input.enabled;
            Input.enabled = false;
            try
            {
                Camera.SetPitch(0f);
                float end = Time.time + 12f;
                while (Vector3.Dot(target - Box.transform.position, axis) > 0.08f && Time.time < end)
                {
                    Assert.IsTrue(Box.IsGrounded, "box grounded while pushing to a named upper-floor point");
                    float angle = ObjectPushRobot.TurnToward(Motor, Camera, axis);
                    Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                    yield return null;
                }
                Motor.ClearInput();
                yield return WaitSeconds(0.3f);
            }
            finally { Motor.ClearInput(); Input.enabled = enabled; }
            Vector3 d = target - Box.transform.position;
            Assert.Less(Mathf.Abs(Vector3.Dot(d, axis)), 0.22f, "box reached push target: " + Box.transform.position);
            Assert.Less(Vector3.ProjectOnPlane(d, axis).magnitude, 0.16f, "axis push did not drift sideways");
        }

        protected IEnumerator SendBox(string socket, string destination)
        {
            int before = Box.Traversal.TraversalCount;
            bool enabled = Input.enabled;
            Input.enabled = false;
            ObjectPushRobot.Outcome result = ObjectPushRobot.Outcome.TimedOut;
            try { yield return ObjectPushRobot.PushThrough(Motor, Camera, Graph, Box, socket, 15f, o => result = o); }
            finally { Motor.ClearInput(); Input.enabled = enabled; }
            Assert.AreEqual(ObjectPushRobot.Outcome.Traversed, result, "box Fold push: " + Box.Traversal.LastRejection);
            Assert.AreEqual(destination, Box.Room.RoomId);
            Assert.AreEqual(before + 1, Box.Traversal.TraversalCount);
            Assert.AreEqual(socket, Box.Traversal.LastSource);
            Assert.Less(Mathf.Abs(Box.transform.position.x - (destination == "Room_B" ? 14f : 0f)), 0.15f,
                "box Fold arrival preserves centreline");
            yield return Cross(socket, destination);
            yield return WaitUntil(() => Box.IsGrounded, 3f);
            Assert.IsTrue(Box.IsGrounded, "player can follow box through the exit, including any automatic nudge");
        }

        protected IEnumerator Power(bool expected)
        {
            yield return WaitUntil(() => G.IsPowered(Exit) == expected && Plate.IsPressed == expected, 3f);
            yield return WaitSeconds(0.25f);
            Assert.AreEqual(expected, Plate.IsPressed);
            Assert.AreEqual(expected, G.IsPowered(Exit));
            Assert.AreEqual(expected, G.IsPowered("Socket_X_entry"), "both ends use the same source");
            Assert.AreEqual(expected, Graph.IsTraversable(Exit));
        }

        protected IEnumerator PushFor(Vector3 toward, float seconds, bool jump = false)
        {
            int count = Traversal.TraversalCount;
            Camera.SetPitch(0f);
            FaceToward(toward);
            Press(m_Keyboard.wKey);
            yield return null; // one keyboard state event per frame, before the first jump press
            try
            {
                float end = RobotTime + seconds;
                while (RobotTime < end)
                {
                    if (jump)
                    {
                        yield return Tap(m_Keyboard.spaceKey);
                        yield return WaitSeconds(0.45f);
                    }
                    else yield return null;
                }
            }
            finally { Release(m_Keyboard.wKey); }
            yield return null;
            yield return WaitSeconds(0.4f);
            Assert.AreEqual(count, Traversal.TraversalCount, "no door crossed during the blocked push");
        }

        protected IEnumerator BoxLands(string room, Vector3 expected, int teleportCount)
        {
            yield return WaitUntil(() => Box.Room.RoomId == room && Box.IsGrounded, 5f);
            Assert.AreEqual(room, Box.Room.RoomId, "box must fall through BOTH touching cut slabs; actual " + Box.transform.position);
            Assert.IsTrue(Box.IsGrounded, "box landed on lower floor");
            Assert.Less(Vector3.ProjectOnPlane(expected - Box.transform.position, Vector3.up).magnitude, 0.35f,
                $"box stayed near fall point {expected}; actual {Box.transform.position}");
            Assert.AreEqual(expected.y, Box.transform.position.y, 0.05f, "box landed at the lower floor height");
            Assert.Greater(Box.LastLandingSpeed, 6f, "real four-metre gravity fall");
            Assert.AreEqual(teleportCount, Box.Traversal.TraversalCount, "physical cut adds no box teleport");
            if (room == "Room_P")
            {
                yield return WaitUntil(() => Plate.IsPressed, 3f);
                Assert.IsTrue(Plate.IsPressed, "fallen box must press Plate_P; actual " + Box.transform.position);
            }
        }

        protected void NoDepartableSocket(string room)
        {
            Assert.AreEqual(room, RoomName);
            RoomShell shell = Graph.Rooms.Single(r => r.RoomId == room);
            Assert.IsFalse(shell.Doors.Any(d => G.Socket(d.socketId).Kind == SocketKind.Fold), "no local Fold source");
            Assert.IsFalse(shell.Doors.Any(d => Graph.IsTraversable(d.socketId)
                && (Graph.FrameOf(d.socketId).Class == DoorClass.LowWall || Graph.FrameOf(d.socketId).Class == DoorClass.FloorHatch)),
                room + " has no departable socket");
        }

        protected IEnumerator CeilingCannotEscape(string socket, string room)
        {
            Assert.AreEqual(DoorClass.CeilingHatch, Graph.FrameOf(socket).Class);
            Assert.Greater(Graph.FrameOf(socket).Threshold, 3.5f);
            int traversals = Traversal.TraversalCount;
            float highest = Motor.FeetPosition.y;
            for (int jump = 0; jump < 3; jump++)
            {
                yield return Tap(m_Keyboard.spaceKey);
                float end = RobotTime + 0.85f;
                while (RobotTime < end)
                {
                    highest = Mathf.Max(highest, Motor.FeetPosition.y);
                    Assert.AreEqual(room, RoomName, "jump cannot reach the upper floor");
                    yield return null;
                }
            }
            Assert.That(highest, Is.InRange(0.7f, 1.25f), "exercised full jumps from the lower floor");
            Assert.Less(highest, 4f);
            Assert.AreEqual(traversals, Traversal.TraversalCount);
            yield return WaitUntil(() => Motor.IsGrounded, 2f);
            NoDepartableSocket(room);
        }

        protected IEnumerator ResetAndAssertInitial()
        {
            LevelLayout layout = LevelLayout.FromJson(Graph.LevelJson.text);
            Dictionary<string, bool> restoredDiscovery = null;
            void OnReset() { restoredDiscovery = G.Sockets.ToDictionary(s => s.SocketId, s => s.IsDiscovered); }
            Puzzle.PuzzleReset += OnReset;
            try { yield return ResetByKey(); }
            finally { Puzzle.PuzzleReset -= OnReset; }
            Assert.IsNotNull(restoredDiscovery, "observed the actual Reset Puzzle restore event");
            foreach (RoomLayout room in layout.rooms)
            {
                RoomShell shell = Graph.Rooms.Single(r => r.RoomId == room.roomId);
                Assert.AreEqual(shell.InitialPose, shell.Pose, room.roomId + " pose");
                Assert.Less(Vector3.Distance(room.position, shell.transform.position), 1e-4f, room.roomId + " origin");
                Assert.Less(Quaternion.Angle(Quaternion.identity, shell.transform.rotation), 0.001f, room.roomId + " rotation");
                foreach (DoorLayout door in room.doors)
                {
                    string id = door.socketId;
                    Assert.AreEqual(door.discovered, restoredDiscovery[id], id + " authored discovery at restore");
                    Assert.AreEqual(restoredDiscovery[id] || room.roomId == (IsC1 ? "Room_H" : "Room_A"),
                        G.Socket(id).IsDiscovered, id + " snapshot discovery plus the rediscovered spawn room");
                    string partner = layout.connections.Where(c => c.a == id || c.b == id)
                        .Select(c => c.a == id ? c.b : c.a).SingleOrDefault();
                    Assert.AreEqual(partner, G.PartnerOf(id), id + " link");
                    Assert.AreEqual(door.powered, G.IsPowered(id), id + " authored power");
                    Assert.IsFalse(G.IsCut(id) || G.IsPhysical(id) || Graph.IsHeldClosed(id), id + " reset flags");
                    if (door.IsCut)
                    {
                        Assert.IsTrue(Panel(id).enabled && Panel(id).gameObject.activeSelf, id + " paper collision restored");
                        Renderer[] paper = shell.transform.Find("Geometry").GetComponentsInChildren<Renderer>(true)
                            .Where(r => r.name == "CutPanel_" + id || r.name.StartsWith("CutPanel_" + id + "_", StringComparison.Ordinal)).ToArray();
                        Assert.IsNotEmpty(paper, id + " has visible paper");
                        Assert.IsTrue(paper.All(r => r.enabled), id + " paper visible after animation cancellation");
                    }
                }
            }
            Assert.AreEqual(1, G.Connections.Count());
            Assert.IsEmpty(G.ActiveFolds);
            Assert.AreEqual(FoldMode.Idle, Fold.Mode);
            Assert.IsFalse(Cut.IsHolding);
            Assert.AreEqual(0f, Cut.HoldProgress);
            Assert.AreEqual(0, Puzzle.Folds + Puzzle.Cuts + Puzzle.Rotations + Puzzle.Connects + Puzzle.Traversals);
            Vector3 start = IsC1 ? new Vector3(6.5f, 4.51f, 1.5f) : new Vector3(0f, 4.51f, 0f);
            Assert.Less(Vector3.Distance(start, Box.transform.position), 0.03f, "box initial pose");
            Assert.Less(Quaternion.Angle(Quaternion.identity, Box.transform.rotation), 0.001f);
            Assert.AreEqual(IsC1 ? "Room_U" : "Room_A", Box.Room.RoomId);
            Assert.IsTrue(Box.IsGrounded && !Box.InStasis && !Box.IsBeingPushed);
            Assert.IsEmpty(Box.Traversal.Disarmed);
            Assert.IsFalse(Plate.IsPressed);
            Assert.AreEqual(IsC1 ? "Room_H" : "Room_A", RoomName);
            AssertAtSpawn(layout.playerSpawn.position, Vector3.right);
            Assert.AreEqual(0f, Traversal.FadeAlpha);
        }

        protected IEnumerator ExpectStuckPrompt(string room)
        {
            yield return WaitUntil(() => Hud.StuckPromptVisible, 4f);
            StuckDetector detector = StuckDetector.Active;
            Assert.IsNotNull(detector, "level has a stuck detector");
            Assert.IsTrue(detector.IsStuck, $"StuckDetector judged {room} stuck within 4 s");
            Assert.IsTrue(Hud.StuckPromptVisible, $"stuck prompt within 4 s in {room} (stuck={detector.IsStuck}, " +
                $"verdict: {detector.LastVerdict?.Reason}, reach {string.Join(",", detector.LastVerdict?.Reachable ?? new HashSet<string>())})");
            Assert.AreEqual(room, detector.StuckRoom);
            Assert.AreEqual(1, detector.PromptCount, "[Playtest] stuck logged once");
        }

        protected static void AssertNoStuckAfterReset()
        {
            Assert.IsFalse(Hud.StuckPromptVisible, "stuck prompt hidden after Reset");
            Assert.IsFalse(StuckDetector.Active.IsStuck, "not stuck at the start");
            Assert.IsFalse(StuckDetector.Active.PromptVisible);
        }

        protected IEnumerator MainRun()
        {
            bool? verdict = null;
            string failure = "no runner verdict in 180 game seconds";
            bool completed = false;
            int cuts = -1, folds = -1, traversals = -1;
            void Finished(AutoplayRunner runner)
            {
                if (runner.LevelId != SceneName) return;
                verdict = runner.Passed;
                failure = runner.FailReason;
                completed = Puzzle.State == PuzzleState.Completing || Puzzle.IsComplete;
                cuts = Puzzle.Cuts; folds = Puzzle.Folds; traversals = Puzzle.Traversals;
            }
            AutoplayRunner.Finished += Finished;
            GameObject go = new GameObject("C3C test autoplay");
            try
            {
                // Direct construction also tests this patch before the lead adds LevelAutoplays.Create cases.
                if (IsC1) go.AddComponent<LevelC3C1Autoplay>();
                else go.AddComponent<LevelC3C2Autoplay>();
                yield return WaitUntil(() => verdict.HasValue, 180f);
                Assert.AreEqual(true, verdict, failure);
                Assert.IsTrue(completed, "PASS requires PuzzleDirector completion, not just arriving in X");
                Assert.AreEqual(IsC1 ? 2 : 1, cuts);
                Assert.AreEqual(1, folds);
                Assert.AreEqual(2, traversals, "one Fold crossing and one Fixed exit; cuts add no traversals");
            }
            finally
            {
                AutoplayRunner.Finished -= Finished;
                if (go != null) Object.Destroy(go);
            }
        }

        protected static void GlazedSightline(Vector3 eye, Vector3 target)
        {
            Vector3 delta = target - eye;
            RaycastHit[] hits = Physics.RaycastAll(eye, delta.normalized, delta.magnitude - 0.04f, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => h.collider.GetComponentInParent<PlayerMotor>() == null).ToArray();
            Assert.IsTrue(hits.Any(h => WindowGlass.Is(h.collider)), "sightline crosses real window glass");
            Assert.IsFalse(hits.Any(h => !WindowGlass.Is(h.collider)),
                "sightline blocked by: " + string.Join(", ", hits.Where(h => !WindowGlass.Is(h.collider)).Select(h => h.collider.name)));
        }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC3C1PlayTests : LevelC3CPlayTests
    {
        protected override string SceneName => LevelC3C1Autoplay.Id;

        IEnumerator EnterU()
        {
            yield return DiscoverFrom(new Vector3(-3.64f, 4f, -3.64f), "Socket_U_f");
            yield return MakeFold("Socket_H_f", "Socket_U_f");
            yield return Walk(new Vector3(0f, 4f, 2f));
            yield return Cross("Socket_H_f", "Room_U");
        }

        IEnumerator PlateBox()
        {
            yield return Walk(new Vector3(8.5f, 4f, 2.9f));
            yield return Walk(new Vector3(5.45f, 4f, 2.9f));
            yield return Walk(new Vector3(5.45f, 4f, 1.5f), 0.05f);
            yield return PushTo(Vector3.right, new Vector3(10.5f, 4.51f, 1.5f));
            yield return Walk(new Vector3(8.5f, 4f, 1.5f));
            yield return Power(true); // the player is off the plate; only Box_U can sustain it
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator MainSolution_Completes() { yield return LoadAndSettle(); yield return MainRun(); }

        [UnityTest, Timeout(900000), AllowStuck("D: the only return is an overhead cut that cannot be climbed")]
        public IEnumerator Fatal_HCut_DropsIntoSealedD_ResetThenMain() { yield return Decoy(false); }

        [UnityTest, Timeout(900000), AllowStuck("D: the only return is an overhead cut that cannot be climbed")]
        public IEnumerator Fatal_HCut_EvenWithPlatePrepared_ResetThenMain() { yield return Decoy(true); }

        IEnumerator Decoy(bool prepared)
        {
            yield return LoadAndSettle();
            if (prepared)
            {
                yield return EnterU();
                yield return PlateBox();
                yield return Walk(new Vector3(8.5f, 4f, 2f));
                yield return Cross("Socket_U_f", "Room_H");
                yield return Power(true);
            }
            yield return FloorCut("Socket_H_c", new Vector3(2f, 4f, -3f));
            yield return Drop("Socket_H_c", "Room_D");
            yield return ExpectStuckPrompt("Room_D");
            Assert.AreEqual(0.01f, Motor.FeetPosition.y, 0.05f);
            Assert.AreEqual(prepared, Plate.IsPressed, "D is fatal independently of upper power");
            Assert.AreEqual("Room_U", Box.Room.RoomId);
            yield return CeilingCannotEscape("Socket_D_c", "Room_D");
            yield return ResetAndAssertInitial();
            AssertNoStuckAfterReset();
            yield return MainRun();
        }

        [UnityTest, Timeout(900000), AllowStuck("L/T: ceiling cut overhead, T's exit stays unpowered")]
        public IEnumerator Fatal_UnpreparedUDrop_TExitOffline_ResetThenMain()
        {
            yield return LoadAndSettle();
            yield return EnterU();
            yield return Walk(new Vector3(10.5f, 4f, 2f));
            yield return FloorCut("Socket_U_c", new Vector3(10.5f, 4f, -3f));
            yield return Drop("Socket_U_c", "Room_L");
            Assert.AreEqual(DoorClass.CeilingHatch, Graph.FrameOf("Socket_L_c").Class);
            Assert.Greater(Graph.FrameOf("Socket_L_c").Threshold, 3.5f);
            yield return Walk(new Vector3(8.5f, 0f, 2.2f));
            yield return OpenCut("Socket_L_wall", Graph.FrameOf("Socket_L_wall").Center);
            yield return PhysicalWalk(Walk(new Vector3(8.5f, 0f, 8.5f)), "Room_T");
            yield return Power(false);
            Assert.AreEqual("Room_U", Box.Room.RoomId);
            Assert.Less(Vector3.Distance(new Vector3(6.5f, 4.51f, 1.5f), Box.transform.position), 0.04f);
            Assert.IsFalse(Graph.Rooms.Where(r => r.RoomId == "Room_L" || r.RoomId == "Room_T")
                .SelectMany(r => r.Doors).Any(d => G.Socket(d.socketId).Kind == SocketKind.Fold),
                "L/T has no Fold source; only the ceiling cut leads back toward the abandoned box");
            yield return PushFor(Graph.FrameOf(Exit).Center + Vector3.right * 2f, 1.5f, true);
            Assert.AreEqual("Room_T", RoomName, "offline Fixed exit really blocks the player");
            yield return ResetAndAssertInitial();
            yield return MainRun();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Ridge_BlocksBox_PlayerStepsBothWays_AndFoldDoesNotPassBox_Reset()
        {
            yield return LoadAndSettle();
            yield return EnterU();
            yield return Walk(new Vector3(6.5f, 4f, 2.7f));
            yield return PushFor(new Vector3(6.5f, 4f, -2f), 2f);
            Assert.That(Box.transform.position.z, Is.InRange(0.64f, 0.85f), "0.25 m ridge blocks a one-metre box");
            Assert.AreEqual("Room_U", Box.Room.RoomId);
            yield return Walk(new Vector3(8.5f, 4f, 1.2f));
            yield return Walk(new Vector3(8.5f, 4f, -1.2f));
            Assert.IsTrue(Motor.IsGrounded, "landed on the clear floor south of the ridge");
            Assert.AreEqual(4.01f, Motor.FeetPosition.y, 0.05f, "player stepped over the ridge");
            yield return Walk(new Vector3(8.5f, 4f, 1.2f));
            Assert.AreEqual(4.01f, Motor.FeetPosition.y, 0.05f, "player stepped back without a jump");
            yield return ResetAndAssertInitial();
            yield return EnterU();
            yield return Walk(new Vector3(8.5f, 4f, 2.9f));
            yield return Walk(new Vector3(5.45f, 4f, 2.9f));
            yield return Walk(new Vector3(5.45f, 4f, 1.5f));
            yield return PushTo(Vector3.right, new Vector3(8.5f, 4.51f, 1.5f));
            yield return Walk(new Vector3(7f, 4f, 2.8f));
            yield return Walk(new Vector3(7f, 4f, 0.5f));
            yield return Walk(new Vector3(8.5f, 4f, 0.5f));
            int crossed = Box.Traversal.TraversalCount;
            yield return PushFor(new Vector3(8.5f, 4f, 6f), 3f);
            Assert.IsFalse(Graph.ObjectTraversalEnabled || Box.Traversal.IsOpen("Socket_U_f"));
            Assert.AreEqual("Room_U", Box.Room.RoomId);
            Assert.AreEqual(crossed, Box.Traversal.TraversalCount);
            Assert.That(Box.transform.position.z, Is.InRange(3.4f, 3.51f), "box held at the open Fold boundary");
            yield return ResetAndAssertInitial();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator PlayerOnlyPlate_ReleasesPowerAfterLeaving_AndResetRestoresWallWedgedBox()
        {
            yield return LoadAndSettle();
            yield return EnterU();
            yield return Walk(new Vector3(10.5f, 4f, 1.5f));
            yield return Power(true);
            yield return Walk(new Vector3(10.5f, 4f, 2.8f));
            yield return Power(false);
            yield return Walk(new Vector3(5.45f, 4f, 2.8f));
            yield return Walk(new Vector3(5.45f, 4f, 1.5f));
            yield return PushFor(new Vector3(13f, 4f, 1.5f), 4f);
            Assert.Greater(Box.transform.position.x, 11.8f, "deliberately pushed past tray into the east wall");
            yield return ResetAndAssertInitial();
        }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC3C2PlayTests : LevelC3CPlayTests
    {
        protected override string SceneName => LevelC3C2Autoplay.Id;

        IEnumerator FoldAB()
        {
            yield return DiscoverFrom(new Vector3(-1.14f, 4f, -3.64f), "Socket_B_f");
            yield return MakeFold("Socket_A_f", "Socket_B_f");
        }

        IEnumerator BoxToB()
        {
            yield return FoldAB();
            yield return SendBox("Socket_A_f", "Room_B");
            yield return PushTo(Vector3.back, new Vector3(14f, 4.51f, 0f));
        }

        IEnumerator ReturnA()
        {
            yield return Walk(new Vector3(16f, 4f, 2f));
            yield return Walk(new Vector3(14f, 4f, 2f));
            yield return Cross("Socket_B_f", "Room_A");
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator MainSolution_BoxFoldsFallsPowers_PlayerFollows_Completes()
        { yield return LoadAndSettle(); yield return MainRun(); }

        [UnityTest, Timeout(900000), AllowStuck("Box_A is trapped in S and can no longer power the exit")]
        public IEnumerator Fatal_F1_CutUnderInitialBox_BoxLostInStore_ResetThenMain()
        {
            yield return LoadAndSettle();
            yield return FloorCut("Socket_A_bad", new Vector3(2f, 4f, -2f));
            yield return BoxLands("Room_S", new Vector3(0f, 0.51f, 0f), 0);
            yield return ExpectStuckPrompt("Room_A");
            Assert.AreEqual("Room_A", RoomName, "box falls before the player");
            yield return Power(false);
            yield return ResetAndAssertInitial();
            AssertNoStuckAfterReset();
            yield return MainRun();
        }

        [UnityTest, Timeout(900000), AllowStuck("Box_A is trapped in S and can no longer power the exit")]
        public IEnumerator Fatal_F2_OpenEmptyBadCut_ReturnBoxThroughFold_BoxLost_ResetThenMain()
        {
            yield return LoadAndSettle();
            yield return BoxToB();
            yield return ReturnA();
            yield return FloorCut("Socket_A_bad", new Vector3(2f, 4f, -2f));
            Assert.AreEqual("Room_B", Box.Room.RoomId, "opening empty bad cut is still recoverable");
            yield return Walk(new Vector3(2f, 4f, 2f));
            yield return Walk(new Vector3(0f, 4f, 2f));
            yield return Cross("Socket_A_f", "Room_B");
            yield return Walk(new Vector3(16f, 4f, 2f));
            yield return Walk(new Vector3(16f, 4f, -1.2f));
            yield return Walk(new Vector3(14f, 4f, -1.2f));
            yield return SendBox("Socket_B_f", "Room_A");
            bool enabled = Motor.GetComponent<PlayerInputController>().enabled;
            Motor.GetComponent<PlayerInputController>().enabled = false;
            try
            {
                float end = Time.time + 8f;
                while (Box.transform.position.y > 4.3f && Time.time < end)
                {
                    float angle = ObjectPushRobot.TurnToward(Motor, Camera, Vector3.back);
                    Motor.MoveInput = Mathf.Abs(angle) < 10f && Box.IsGrounded ? Vector2.up : Vector2.zero;
                    yield return null;
                }
            }
            finally { Motor.ClearInput(); Motor.GetComponent<PlayerInputController>().enabled = enabled; }
            yield return WaitUntil(() => Box.Room.RoomId == "Room_S" && Box.IsGrounded, 5f);
            Assert.AreEqual("Room_S", Box.Room.RoomId, "returning the box to an already-cut floor must lose it");
            Assert.IsTrue(Box.IsGrounded);
            Assert.That(Box.transform.position.y, Is.InRange(0.48f, 0.55f));
            Assert.Less(Mathf.Abs(Box.transform.position.x), 0.15f);
            Assert.Less(Mathf.Abs(Box.transform.position.z), 0.7f, "box falls as soon as it fits the open hole");
            Assert.AreEqual(2, Box.Traversal.TraversalCount, "only the two Fold transfers teleport the box");
            Assert.AreEqual("Room_A", RoomName);
            yield return ExpectStuckPrompt("Room_A");
            yield return Power(false);
            yield return ResetAndAssertInitial();
            AssertNoStuckAfterReset();
            yield return MainRun();
        }

        [UnityTest, Timeout(900000), AllowStuck("store S: only a ceiling cut, blocks too tall to climb")]
        public IEnumerator Fatal_F3_BoxSafeInB_PlayerDropsIntoStore_NoLocalFold_ResetThenMain()
        {
            yield return LoadAndSettle();
            yield return BoxToB();
            yield return ReturnA();
            yield return FloorCut("Socket_A_bad", new Vector3(2f, 4f, -2f));
            yield return Drop("Socket_A_bad", "Room_S");
            Assert.AreEqual("Room_B", Box.Room.RoomId);
            yield return CeilingCannotEscape("Socket_S_bad", "Room_S");
            Assert.IsTrue(Fold.Enter());
            Fold.Confirm();
            Assert.IsNull(Fold.Source, "seeing a remote Fold from S does not create a local source panel");
            Assert.AreEqual(FoldMode.SelectSource, Fold.Mode);
            Fold.Exit();
            yield return ResetAndAssertInitial();
            yield return MainRun();
        }

        [UnityTest, Timeout(900000), AllowStuck("Box_A remains in A while the player is trapped below the unpowered exit")]
        public IEnumerator Fatal_F4_BoxLeftInA_PlayerDropsP_SelfPlateCannotSustainExit_ResetThenMain()
        {
            yield return LoadAndSettle();
            yield return FoldAB();
            // Go around Box_A to the north Fold without touching it.
            yield return Walk(new Vector3(2f, 4f, -2f));
            yield return Walk(new Vector3(2f, 4f, 2f));
            yield return Walk(new Vector3(0f, 4f, 2f));
            yield return Cross("Socket_A_f", "Room_B");
            yield return FloorCut("Socket_B_good", new Vector3(16f, 4f, -2f));
            yield return Drop("Socket_B_good", "Room_P");
            Assert.AreEqual("Room_A", Box.Room.RoomId);
            yield return Power(true); // player temporarily presses Plate_P after landing
            yield return Walk(new Vector3(16f, 0f, 0f));
            yield return Power(false);
            NoDepartableSocket("Room_P");
            yield return PushFor(new Vector3(20f, 0f, 0f), 2f, true);
            Assert.AreEqual("Room_P", RoomName, "leaving Plate_P cannot race the offline door");
            yield return ResetAndAssertInitial();
            yield return MainRun();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Sightlines_FoldAndExitDiscovery_PlateAndStoreThroughGlass()
        {
            yield return LoadAndSettle();
            yield return Walk(new Vector3(3.36f, 4f, 0f));
            GlazedSightline(Camera.transform.position, new Vector3(14f, 0.025f, 0f));
            yield return DiscoverFrom(new Vector3(-1.14f, 4f, -2.64f), "Socket_P_exit");
            yield return FoldAB();
            yield return Walk(new Vector3(2f, 4f, -2f));
            yield return Walk(new Vector3(2f, 4f, 2f));
            yield return Walk(new Vector3(0f, 4f, 2f));
            yield return Cross("Socket_A_f", "Room_B");
            yield return Walk(new Vector3(10.36f, 4f, 0f));
            GlazedSightline(Camera.transform.position, new Vector3(0f, 0.025f, 0f));
            Assert.IsFalse(G.IsCut("Socket_B_good"), "P is inferred through windows, not through intact paper");
            Assert.IsTrue(Panel("Socket_B_good").enabled);
            yield return ResetAndAssertInitial();
        }

        [UnityTest, Timeout(900000), AllowStuck("off-centre coverage deliberately drops Box_A into the S trap before Reset")]
        public IEnumerator HoleEdgeSupportsPlayer_BoxFallsOntoPlate_OffCentreFallAndWallPushReset()
        {
            yield return LoadAndSettle();
            yield return BoxToB();
            // Round the box to the cut stance: BoxToB leaves the player against its north face, and the straight line to
            // (16, -2) walks SSE into that face, which pushes the box south (0.7 m at 60 fps; it then rests on the hole's
            // rim). Walking east along the face first never pushes it (side contact).
            yield return Walk(new Vector3(15.5f, 4f, 0.9f));
            Assert.AreEqual(0f, Box.transform.position.z, 0.1f, "box still on the centreline before the cut");
            yield return FloorCut("Socket_B_good", new Vector3(16f, 4f, -2f));
            yield return BoxLands("Room_P", new Vector3(14f, 0.51f, 0f), 1);
            yield return Power(true);
            yield return Walk(new Vector3(15.65f, 4f, 0f));
            Assert.AreEqual("Room_B", RoomName);
            Assert.IsTrue(Motor.IsGrounded);
            Assert.AreEqual(4.01f, Motor.FeetPosition.y, 0.05f, "solid rim beside 2.2 m hole supports capsule");
            yield return Drop("Socket_B_good", "Room_P");
            // Reach this target after landing from the box top, rather than while still airborne.
            yield return Walk(new Vector3(17f, 0f, 0f));
            Assert.AreEqual(0.01f, Motor.FeetPosition.y, 0.05f, "walked off the box top safely");
            yield return Power(true); // sustained by box after player walks away
            yield return ResetAndAssertInitial();
            // A box offset by 0.45 m still fits the hole (0.6 m centre allowance), with no teleport correction.
            yield return Walk(new Vector3(-1.05f, 4f, -1.4f));
            yield return Walk(new Vector3(-1.05f, 4f, 0f));
            yield return PushTo(Vector3.right, new Vector3(0.45f, 4.51f, 0f));
            yield return Walk(new Vector3(-1.2f, 4f, -2f));
            yield return FloorCut("Socket_A_bad", new Vector3(2f, 4f, -2f));
            yield return BoxLands("Room_S", new Vector3(0.45f, 0.51f, 0f), 1);
            yield return ResetAndAssertInitial();
            // Move the box off the named centreline, cut the empty bad floor, then push the offset box north into a wall.
            yield return Walk(new Vector3(0f, 4f, -1.05f));
            yield return PushTo(Vector3.forward, new Vector3(0f, 4.51f, 2f));
            yield return FloorCut("Socket_A_bad", new Vector3(2f, 4f, -2f));
            yield return Walk(new Vector3(2f, 4f, 2f));
            yield return Walk(new Vector3(2f, 4f, 1.2f));
            yield return Walk(new Vector3(0f, 4f, 1.2f));
            yield return PushFor(new Vector3(0f, 4f, 6f), 2f);
            Assert.That(Box.transform.position.z, Is.InRange(3.4f, 3.51f), "continuous push outside named points reaches north wall");
            yield return ResetAndAssertInitial();
        }
    }
}
