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
    public abstract class LevelC3BPlayTests : LevelRobotFixture
    {
        protected static FoldController Fold => Object.FindAnyObjectByType<FoldController>();
        protected static LightBeamSystem Beams => Object.FindAnyObjectByType<LightBeamSystem>();
        protected static SocketGazeDiscovery Gaze => Object.FindAnyObjectByType<SocketGazeDiscovery>();
        protected abstract string SensorId { get; }
        protected abstract string PoweredExit { get; }
        protected abstract Vector3 Spawn { get; }
        protected abstract Vector3 SpawnForward { get; }
        protected abstract string[] InitiallyKnown { get; }
        protected abstract string[] InitialPairs { get; }

        Dictionary<string, (Vector3 position, Quaternion rotation)> m_Rooms;
        Dictionary<string, (string partner, bool known, bool powered, bool solid)> m_Sockets;
        DoorConnection[] m_Folds;
        string m_SpawnRoomId;

        protected static LightSensor Sensor(string id) => Object.FindObjectsByType<LightSensor>(FindObjectsSortMode.None).Single(s => s.Id == id);

        protected IEnumerator StartLevel()
        {
            yield return LoadAndSettle();
            AssertAtSpawn(Spawn, SpawnForward);
            Assert.AreEqual(InitialPairs.Length / 2, G.Connections.Count());
            for (int i = 0; i < InitialPairs.Length; i += 2)
                Assert.AreEqual(InitialPairs[i + 1], G.PartnerOf(InitialPairs[i]), "authored initial link");
            foreach (DoorSocketInfo s in G.Sockets)
            {
                Assert.AreEqual(InitiallyKnown.Contains(s.SocketId), s.IsDiscovered, s.SocketId + " initial discovery");
                Assert.AreEqual(s.SocketId != PoweredExit, s.IsPowered, s.SocketId + " initial power");
            }
            Assert.IsFalse(Sensor(SensorId).IsActive);
            Assert.IsTrue(Graph.IsMembraneSolid(PoweredExit));
            Assert.IsFalse(Graph.IsTraversable(PoweredExit));
            Assert.AreEqual(0, Object.FindObjectsByType<MovableBody>(FindObjectsSortMode.None).Length, "B levels have no boxes");
            Assert.IsFalse(G.Sockets.Any(s => s.Kind == SocketKind.Cut || G.IsCut(s.SocketId)), "B levels have no cuts");
            Assert.IsNotNull(Beams);
            Assert.AreEqual(0, Beams.GetComponentsInChildren<Collider>(true).Length, "beam visuals cannot obstruct movement");
            // PuzzleDirector.Start snapshots authored discovery before RoomGraphManager.Update discovers the spawn room.
            var authoredDiscovery = new HashSet<string>(LevelLayout.FromJson(Graph.LevelJson.text).rooms
                .SelectMany(r => r.doors).Where(d => d.discovered).Select(d => d.socketId));
            m_SpawnRoomId = RoomName;
            m_Rooms = Graph.Rooms.ToDictionary(r => r.RoomId, r => (r.transform.position, r.transform.rotation));
            m_Sockets = G.Sockets.ToDictionary(s => s.SocketId,
                s => (G.PartnerOf(s.SocketId), authoredDiscovery.Contains(s.SocketId), s.IsPowered, Graph.IsMembraneSolid(s.SocketId)));
            m_Folds = G.ActiveFolds.ToArray();
            Assert.AreEqual(0, Puzzle.Rotations, "no rotations at level start");
            Assert.AreEqual(0, Puzzle.Connects, "no connects at level start");
            Assert.AreEqual(0, Puzzle.Folds, "no folds at level start");
            Assert.AreEqual(0, Puzzle.Cuts, "no cuts at level start");
            Assert.AreEqual(0, Puzzle.Traversals, "no puzzle traversals at level start");
            Assert.AreEqual(0, Traversal.TraversalCount, "no controller traversals at level start");
            AssertInitialState();
        }

        void AssertInitialState(bool blackFrame = false)
        {
            foreach (RoomShell room in Graph.Rooms)
            {
                Assert.AreEqual(room.InitialPose, room.Pose, room.RoomId + " reset pose");
                Assert.Less(Vector3.Distance(m_Rooms[room.RoomId].position, room.transform.position), 1e-4f, room.RoomId + " reset position");
                Assert.Less(Quaternion.Angle(m_Rooms[room.RoomId].rotation, room.transform.rotation), 0.01f, room.RoomId + " reset orientation");
                Assert.IsNull(room.ActiveTransaction);
            }
            Assert.AreEqual(InitialPairs.Length / 2, G.Connections.Count(), "initial connection count restored");
            foreach (DoorSocketInfo s in G.Sockets)
            {
                var initial = m_Sockets[s.SocketId];
                Assert.AreEqual(initial.partner, G.PartnerOf(s.SocketId), s.SocketId + " reset partner");
                bool known = initial.known || (!blackFrame && s.RoomId == m_SpawnRoomId);
                Assert.AreEqual(known, s.IsDiscovered,
                    s.SocketId + (blackFrame ? " reset discovery at Start snapshot" : " reset discovery after spawn-room Update"));
                Assert.AreEqual(initial.powered, s.IsPowered, s.SocketId + " reset power");
                Assert.AreEqual(initial.solid, Graph.IsMembraneSolid(s.SocketId), s.SocketId + " reset membrane");
                Assert.IsFalse(Graph.IsHeldClosed(s.SocketId), s.SocketId + " released fold hold");
                Assert.IsFalse(G.IsCut(s.SocketId));
            }
            CollectionAssert.AreEqual(m_Folds, G.ActiveFolds, "initial fold order restored");
            Assert.AreEqual(0, Object.FindObjectsByType<MovableBody>(FindObjectsSortMode.None).Length, "B levels still have no boxes after reset");
            Assert.IsFalse(Sensor(SensorId).IsActive, "reset recomputes the dark sensor on the black frame");
            Assert.AreEqual(ConnectMode.Idle, Connect.Mode, "CONNECT mode idle after reset");
            if (Fold != null) Assert.AreEqual(FoldMode.Idle, Fold.Mode, "FOLD mode idle after reset");
        }

        protected IEnumerator ResetAndAssertInitial()
        {
            PuzzleDirector puzzle = Puzzle;
            bool observed = false;
            void OnReset() { observed = true; AssertInitialState(blackFrame: true); }
            puzzle.PuzzleReset += OnReset;
            try { yield return ResetByKey(); }
            finally { puzzle.PuzzleReset -= OnReset; }
            Assert.IsTrue(observed, "checked the actual Reset Puzzle black frame");
            AssertInitialState();
            AssertAtSpawn(Spawn, SpawnForward);
        }

        protected IEnumerator LightIs(bool lit)
        {
            yield return WaitSeconds(0.2f);
            yield return WaitUntil(() => Sensor(SensorId).IsActive == lit && G.IsPowered(PoweredExit) == lit, 2f);
            Assert.AreEqual(lit, Sensor(SensorId).IsActive, SensorId);
            Assert.AreEqual(lit, G.IsPowered(PoweredExit), PoweredExit);
            Assert.AreEqual(lit, Graph.IsTraversable(PoweredExit), PoweredExit + " traversability");
            Assert.AreEqual(!lit, Graph.IsMembraneSolid(PoweredExit), PoweredExit + " physical membrane");
            Assert.AreEqual(lit, Beams.Traces.Any(t => t.LitSensor == SensorId), "stable centre-ray trace agrees with the sensor");
            if (lit)
            {
                BeamTrace trace = Beams.Traces.Single(t => t.LitSensor == SensorId);
                Assert.AreEqual(2, trace.Segments.Count, "one door hop delivers sunlight");
                Assert.Less(Vector3.Distance(trace.Segments[1].To, Sensor(SensorId).WorldCenter), 0.03f,
                    "beam hits near the disc centre, not just its edge");
            }
        }

        protected IEnumerator ConnectFromAim(string source, string target)
        {
            yield return AimAt(Graph.FrameOf(source).Center);
            Assert.IsTrue(Connect.Enter());
            yield return null; // CONNECT updates its crosshair target in Update after Enter.
            Assert.AreEqual(source, Connect.AimedSocket);
            Connect.Confirm();
            Assert.IsTrue(Connect.SelectTarget(target), target + " must be discovered and selectable");
            Connect.Confirm();
            Assert.AreEqual(ConnectMode.Idle, Connect.Mode);
            Assert.AreEqual(target, G.PartnerOf(source));
            Camera.SetPitch(0f);
        }

        protected IEnumerator FoldFromAim(string source, string target)
        {
            yield return AimAt(Graph.FrameOf(source).Center);
            Assert.IsTrue(Fold.Enter());
            Assert.AreEqual(source, Fold.AimedPanel);
            Fold.Confirm();
            Assert.IsTrue(Fold.SelectTarget(target), target + " must be discovered and selectable");
            Fold.Confirm();
            Assert.IsNotNull(Fold.LastResult);
            Assert.IsTrue(Fold.LastResult.Succeeded, "fold rejected: " + Fold.LastResult.Rejection);
            yield return WaitUntil(() => Fold.Mode == FoldMode.Idle, FoldController.FoldSeconds + 2f);
            Assert.AreEqual(FoldMode.Idle, Fold.Mode);
            Assert.AreEqual(target, G.PartnerOf(source));
            Assert.IsFalse(Graph.IsHeldClosed(source) || Graph.IsHeldClosed(target));
            Camera.SetPitch(0f);
        }

        protected IEnumerator DiscoverFrom(Vector3 feet, string socket)
        {
            yield return WalkTo(feet, 0.08f, 10f);
            for (int attempt = 0; attempt < 3 && !G.Socket(socket).IsDiscovered; attempt++)
            {
                Vector3? point = C3BAutoplay.GazePoint(Graph, Gaze, Camera.transform.position, socket);
                Assert.IsTrue(point.HasValue, socket + " has a real standing gaze ray from " + feet);
                yield return AimAt(point.Value);
                yield return WaitUntil(() => G.Socket(socket).IsDiscovered, 1.5f);
            }
            Assert.IsTrue(G.Socket(socket).IsDiscovered, socket + " discovered by the real gaze dwell");
            Camera.SetPitch(0f);
        }

        protected IEnumerator Cross(string source, string room, string highArrival = null)
        {
            DoorFrame f = Graph.FrameOf(source);
            Assert.AreEqual(DoorClass.LowWall, f.Class, source);
            Assert.IsTrue(Graph.IsTraversable(source), source);
            yield return WalkTo(f.Center - f.Normal * 1.3f, 0.15f);
            float arrivalFeet = float.NaN;
            bool compatible = false;
            string arrivedThrough = null;
            bool watchLight = Sensor(SensorId).IsActive, lostLight = false;
            LightBeamSystem beams = Beams;
            void OnBeam() { if (watchLight && !Sensor(SensorId).IsActive) lostLight = true; }
            void OnCross(string a, string b, TraversalResult result)
            {
                Assert.AreEqual(source, a);
                arrivedThrough = b;
                arrivalFeet = Motor.FeetPosition.y;
                compatible = result.Compatible;
            }
            Traversal.Traversed += OnCross;
            beams.Recomputed += OnBeam;
            try { yield return WalkThrough(f.Center + f.Normal * 2f, Traversal.TraversalCount + 1, 10f); }
            finally { Traversal.Traversed -= OnCross; beams.Recomputed -= OnBeam; }
            Assert.IsFalse(lostLight, "player and traversal black frames must not interrupt sunlight");
            Assert.AreEqual(room, RoomName);
            Assert.IsTrue(compatible, "all B-level arrivals preserve world gravity");
            if (highArrival != null)
            {
                Assert.AreEqual(highArrival, arrivedThrough);
                Assert.Greater(arrivalFeet, 1.3f, highArrival + " actually arrived above the floor before dropping");
            }
            DoorFrame arrival = Graph.FrameOf(arrivedThrough);
            // Compatible wall arrivals keep their mapped position; walk inside before testing the floor, not the sill.
            yield return WalkTo(arrival.InnerCenter - arrival.Normal * 1.3f, 0.15f, 4f);
            yield return WaitUntil(() => Motor.IsGrounded, 3f);
            Assert.AreEqual(room, RoomName, source + " stayed in the landing room after leaving the sill");
            Assert.IsTrue(Motor.IsGrounded, $"{arrivedThrough} must land after walking inside (feet={Motor.FeetPosition})");
            Assert.AreEqual(0.01f, Vector3.Dot(Motor.FeetPosition - arrival.FloorPoint, -arrival.Gravity), 0.05f,
                $"{arrivedThrough} landed on the room floor after leaving the sill (feet={Motor.FeetPosition}, floor={arrival.FloorPoint})");
        }

        protected IEnumerator HighDoorCannotDepart(string socket)
        {
            DoorFrame f = Graph.FrameOf(socket);
            Assert.AreEqual(DoorClass.HighWall, f.Class, socket);
            Assert.AreEqual(1.6f, f.Threshold, 0.001f, socket);
            Vector3 under = f.Center - f.Normal * 0.85f;
            under.y = 0f;
            yield return WalkTo(under, 0.2f);
            int before = Traversal.TraversalCount;
            string room = RoomName;
            float maxFeet = Motor.FeetPosition.y;
            Press(m_Keyboard.wKey);
            yield return null; // keyboard events are whole-device snapshots: only one per frame
            try
            {
                float end = RobotTime + 3f;
                while (RobotTime < end)
                {
                    FaceToward(f.Center);
                    if (Motor.IsGrounded) yield return Tap(m_Keyboard.spaceKey);
                    maxFeet = Mathf.Max(maxFeet, Motor.FeetPosition.y);
                    Assert.LessOrEqual(Vector3.Dot(Motor.transform.position - f.Center, f.Normal), 0.01f,
                        socket + " capsule centre cannot cross the high door plane");
                    Assert.AreEqual(before, Traversal.TraversalCount);
                    yield return null;
                }
            }
            finally { Release(m_Keyboard.wKey); }
            yield return WaitSeconds(0.4f);
            Assert.That(maxFeet, Is.InRange(0.8f, 1.2f), socket + " exercised full jumps below the 1.6 m sill");
            Assert.AreEqual(room, RoomName);
            Assert.AreEqual(before, Traversal.TraversalCount);
        }

        protected IEnumerator RunMain()
        {
            bool? verdict = null;
            string reason = "no verdict before 150 game seconds";
            var crossed = new List<string>();
            bool everLit = false, lostLight = false;
            int rotations = -1, connects = -1, folds = -1, cuts = -1;
            bool completed = false;
            PuzzleDirector puzzle = Puzzle;
            int rotationsBefore = puzzle.Rotations, connectsBefore = puzzle.Connects,
                foldsBefore = puzzle.Folds, cutsBefore = puzzle.Cuts;
            int resets = puzzle.ResetCount;
            void OnCross(string a, string b, TraversalResult result) { crossed.Add(a + ">" + b); Assert.IsTrue(result.Compatible); }
            void OnBeam()
            {
                bool on = Sensor(SensorId).IsActive;
                if (everLit && !on) lostLight = true;
                everLit |= on;
            }
            void OnFinished(AutoplayRunner runner)
            {
                if (runner.LevelId != SceneName) return;
                verdict = runner.Passed;
                reason = runner.FailReason;
                completed = puzzle.CompletionCount > 0 && puzzle.State != PuzzleState.Playing;
                rotations = puzzle.Rotations - rotationsBefore; connects = puzzle.Connects - connectsBefore;
                folds = puzzle.Folds - foldsBefore; cuts = puzzle.Cuts - cutsBefore;
                Assert.AreEqual(resets, puzzle.ResetCount, "main solution does not Reset");
            }
            DoorTraversalController traversal = Traversal;
            LightBeamSystem beams = Beams;
            traversal.Traversed += OnCross;
            beams.Recomputed += OnBeam;
            AutoplayRunner.Finished += OnFinished;
            var go = new GameObject("C3B_Robot");
            try
            {
                // Deliberately independent of LevelAutoplays.Create: the lead owns that dispatch file.
                if (SceneName == LevelC3B1Autoplay.Id) go.AddComponent<LevelC3B1Autoplay>();
                else go.AddComponent<LevelC3B2Autoplay>();
                yield return WaitUntil(() => verdict.HasValue, 150f);
                Assert.AreEqual(true, verdict, reason);
                Assert.IsTrue(completed, "PASS requires PuzzleDirector to register the actual goal");
                Assert.AreEqual(1, connects);
                Assert.AreEqual(SceneName == LevelC3B1Autoplay.Id ? 1 : 0, rotations);
                Assert.AreEqual(SceneName == LevelC3B2Autoplay.Id ? 1 : 0, folds);
                Assert.AreEqual(0, cuts);
                string[] expected = SceneName == LevelC3B1Autoplay.Id
                    ? new[] { "Socket_D_01>Socket_S_01", "Socket_S_02>Socket_D_02", "Socket_D_03>Socket_X_01" }
                    : new[] { "Socket_H_f1>Socket_T_f1", "Socket_T_01>Socket_H_01", "Socket_H_01>Socket_T_01", "Socket_T_02>Socket_X_01" };
                CollectionAssert.AreEqual(expected, crossed, "documented main solution traversals");
                Assert.IsTrue(everLit);
                Assert.IsFalse(lostLight, "walking through the beam and door black frames must not extinguish its sensor");
            }
            finally
            {
                traversal.Traversed -= OnCross;
                beams.Recomputed -= OnBeam;
                AutoplayRunner.Finished -= OnFinished;
                if (go != null) Object.Destroy(go);
            }
        }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC3B1PlayTests : LevelC3BPlayTests
    {
        protected override string SceneName => LevelC3B1Autoplay.Id;
        protected override string SensorId => "Sensor_D";
        protected override string PoweredExit => "Socket_D_03";
        protected override Vector3 Spawn => new Vector3(0f, 0f, -14f);
        protected override Vector3 SpawnForward => Vector3.left;
        protected override string[] InitiallyKnown => new[] { "Socket_D_01", "Socket_D_02", "Socket_D_03" };
        protected override string[] InitialPairs => new[] { "Socket_D_01", "Socket_S_01", "Socket_D_03", "Socket_X_01" };
        static RoomShell Cube => Graph.RoomOf("Socket_S_02");

        IEnumerator Turn(int direction)
        {
            yield return WalkTo(Vector3.zero, 0.15f);
            Vector3 player = Motor.transform.position, forward = Motor.transform.forward;
            RoomPose expected = Cube.Pose.Turn(RotationAxis.X, direction);
            Assert.IsTrue(Rotation.TryEnterPreview(), "central X preview rejected: " + Rotation.LastRejection);
            Assert.AreEqual(RotationAxis.X, Rotation.SelectedAxis);
            Rotation.SelectDirection(direction);
            Assert.AreEqual(direction, Rotation.Direction);
            int before = Rotation.CompletedRotations;
            Assert.IsTrue(Rotation.Confirm(), "central X turn rejected: " + Rotation.LastRejection);
            yield return WaitUntil(() => Rotation.Mode == RotateMode.Idle, 5f);
            Assert.AreEqual(RotateMode.Idle, Rotation.Mode);
            Assert.AreEqual(before + 1, Rotation.CompletedRotations);
            Assert.AreEqual(expected, Cube.Pose);
            Assert.Less(Vector3.Distance(player, Motor.transform.position), 0.04f, "the room rotates around the stationary player");
            Assert.Greater(Vector3.Dot(forward, Motor.transform.forward), 0.999f);
            Assert.AreEqual(Vector3.up, Motor.Up);
            yield return WaitSeconds(0.3f);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Main_OneRotationOneConnectThreeTraversals_Completes()
        {
            yield return StartLevel();
            Assert.AreEqual(0, G.ActiveFolds.Count);
            yield return RunMain();
        }

        // The fatal list is empty (§1.7). Exercise all four poses, their recoveries and Reset instead.
        [UnityTest, Timeout(900000)]
        public IEnumerator AllFourPoses_BeamTable_HoleEdges_Recovery_ResetThenMain()
        {
            yield return StartLevel();
            DoorClass[] classes = { DoorClass.CeilingHatch, DoorClass.LowWall, DoorClass.FloorHatch, DoorClass.HighWall };
            float[] thresholds = { 8.125f, 0.15f, -0.125f, 5.65f };
            for (int q = 0; q < 4; q++)
            {
                if (q > 0) yield return ResetAndAssertInitial();
                yield return Cross("Socket_D_01", "Room_S");
                for (int i = 0; i < q; i++) yield return Turn(1);
                yield return LightIs(false);
                Assert.IsFalse(C3BAutoplay.GazePoint(Graph, Gaze, Camera.transform.position, "Socket_X_01").HasValue,
                    "S's unglazed apertures cannot discover remote sockets in any pose");
                Assert.AreEqual(classes[q], Graph.FrameOf("Socket_S_02").Class);
                Assert.AreEqual(thresholds[q], Graph.FrameOf("Socket_S_02").Threshold, 0.002f);
                yield return WalkTo(Vector3.zero, 0.15f);
                yield return ConnectFromAim("Socket_S_02", "Socket_D_02");
                yield return LightIs(q == 1);
                yield return WalkAcrossFloorAperture();
                // Every wrong pose remains recoverable by a real central rotation, with the red link intact.
                for (int i = 0; Cube.QuarterTurns != 1 && i < 4; i++) yield return Turn(1);
                Assert.AreEqual(1, Cube.QuarterTurns);
                yield return LightIs(true);
            }
            yield return ResetAndAssertInitial();
            yield return RunMain();
        }

        IEnumerator WalkAcrossFloorAperture()
        {
            RoomAperture hole = Cube.Apertures.Single(a => Vector3.Dot(Cube.transform.TransformDirection(a.LocalOutwardNormal), Vector3.down) > 0.99f);
            Assert.AreEqual(0.6f, hole.Size, 0.001f);
            Assert.Greater(Motor.GetComponent<CapsuleCollider>().radius * 2f, hole.Size, "aperture is narrower than the capsule");
            Vector3 centre = Cube.transform.TransformPoint(hole.LocalCenter);
            centre.y = 0f;
            yield return WalkTo(centre + Vector3.right * 0.9f, 0.15f);
            // Stop over the hole, then leave it: a successful run must neither leak out nor trap the feet.
            foreach (Vector3 target in new[] { centre, centre + Vector3.left * 0.9f })
            {
                Press(m_Keyboard.wKey);
                yield return null;
                float end = RobotTime + 6f;
                try
                {
                    while (Vector3.ProjectOnPlane(target - Motor.FeetPosition, Vector3.up).magnitude > 0.12f && RobotTime < end)
                    {
                        FaceToward(target);
                        Assert.AreEqual("Room_S", RoomName, hole.Id + " must not drop/respawn the player");
                        Assert.Greater(Motor.FeetPosition.y, -0.25f, hole.Id + " capsule must stay above the bottom of the floor slab");
                        yield return null;
                    }
                }
                finally { Release(m_Keyboard.wKey); }
                yield return WaitSeconds(0.4f);
                Assert.Less(Vector3.ProjectOnPlane(target - Motor.FeetPosition, Vector3.up).magnitude, 0.4f, hole.Id + " feet can leave the rim");
                Assert.AreEqual("Room_S", RoomName);
                Assert.Greater(Motor.FeetPosition.y, -0.25f);
            }
            Assert.IsTrue(Motor.IsGrounded);
            Assert.AreEqual(0.01f, Motor.FeetPosition.y, 0.05f, "feet recovered onto the solid floor");
            if (Cube.QuarterTurns == 1)
            {
                Transform beam = Beams.transform.Find("LightBeam_Sky_S_South_0");
                Assert.IsNotNull(beam, "rotated 0.6 m aperture must admit the 0.3 m beam");
                Assert.IsTrue(beam.gameObject.activeSelf);
                Assert.AreEqual(0.3f, beam.localScale.x, 0.001f);
            }
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator D02_LowSillArrivalAndJumpDeparture_ResetThenMain()
        {
            yield return StartLevel();
            // The connected, unpowered initial exit must physically reject an attempted departure.
            yield return WalkTo(new Vector3(2.5f, 0f, -14f));
            yield return PushAgainst(new Vector3(6f, 0f, -14f), 0.5f, false);
            Assert.AreEqual("Room_D", RoomName);
            yield return Cross("Socket_D_01", "Room_S");
            yield return Turn(1);
            yield return ConnectFromAim("Socket_S_02", "Socket_D_02");
            yield return LightIs(true);
            yield return Cross("Socket_S_02", "Room_D");
            DoorFrame f = Graph.FrameOf("Socket_D_02");
            Assert.AreEqual(0.6f, f.Threshold, 0.001f);
            yield return WalkTo(f.Center - f.Normal * 1.1f, 0.15f);
            int count = Traversal.TraversalCount + 1;
            FaceToward(f.Center + f.Normal);
            Press(m_Keyboard.wKey);
            yield return null;
            try
            {
                float end = RobotTime + 6f;
                while (Traversal.TraversalCount < count && RobotTime < end)
                {
                    if (Motor.IsGrounded) yield return Tap(m_Keyboard.spaceKey);
                    yield return null;
                }
            }
            finally { Release(m_Keyboard.wKey); }
            yield return WaitSeconds(0.8f);
            Assert.AreEqual(count, Traversal.TraversalCount, "D_02's 0.6 m sill must be reachable by a normal jump");
            Assert.AreEqual("Room_S", RoomName);
            yield return ResetAndAssertInitial();
            yield return RunMain();
        }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC3B2PlayTests : LevelC3BPlayTests
    {
        protected override string SceneName => LevelC3B2Autoplay.Id;
        protected override string SensorId => "Sensor_B";
        protected override string PoweredExit => "Socket_T_02";
        protected override Vector3 Spawn => new Vector3(0f, 0f, -1.5f);
        protected override Vector3 SpawnForward => Vector3.forward;
        protected override string[] InitiallyKnown => new[] { "Socket_H_f1", "Socket_H_01", "Socket_H_02" };
        protected override string[] InitialPairs => new[] { "Socket_H_f1", "Socket_T_f1", "Socket_B_01", "Socket_H_02", "Socket_T_02", "Socket_X_01" };
        static readonly Vector3 FoldWitness = new Vector3(-3.64f, 0f, -3.64f);

        [UnityTest, Timeout(900000)]
        public IEnumerator Main_InitialFoldThenConnectThenLightFold_FourTraversals_Completes()
        {
            yield return StartLevel();
            Assert.AreEqual(1, G.MaxActiveFolds);
            CollectionAssert.AreEqual(new[] { new DoorConnection("Socket_H_f1", "Socket_T_f1") }, G.ActiveFolds);
            yield return RunMain();
        }

        IEnumerator ExpectStuckPrompt(string room)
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

        [UnityTest, Timeout(900000), AllowStuck("T is undiscovered and no reachable window or link can reveal it")]
        public IEnumerator Fatal_PrematureLightFold_DeadInH_B_AndReturnedH_ResetThenMain()
        {
            yield return StartLevel();
            yield return DiscoverFrom(FoldWitness, "Socket_B_f1");
            yield return WalkTo(Spawn, 0.15f);
            yield return FoldFromAim("Socket_H_f1", "Socket_B_f1");
            yield return LightIs(true);
            Assert.AreEqual("Room_H", RoomName);
            yield return ExpectStuckPrompt("Room_H");
            yield return AssertDiscoveryBridgeLost(); // dead state 2: power is on but T is unreachable
            yield return Cross("Socket_H_f1", "Room_B", "Socket_B_f1");
            yield return HighDoorCannotDepart("Socket_B_f1");
            yield return AssertDiscoveryBridgeLost(); // dead state 5: entering B cannot rescue discovery
            yield return Cross("Socket_B_01", "Room_H", "Socket_H_02");
            yield return HighDoorCannotDepart("Socket_H_02");
            yield return AssertDiscoveryBridgeLost(); // dead state 8: the fixed return does not rescue it either
            Assert.AreEqual(1, Puzzle.Folds);
            Assert.AreEqual(0, Puzzle.Connects);
            Assert.AreEqual(0, Puzzle.ResetCount);
            yield return ResetAndAssertInitial();
            Assert.IsFalse(Hud.StuckPromptVisible, "stuck prompt hidden after Reset");
            Assert.IsFalse(StuckDetector.Active.IsStuck, "not stuck at the start");
            Assert.IsFalse(StuckDetector.Active.PromptVisible, "detector prompt cleared after Reset");
            yield return RunMain();
        }

        IEnumerator AssertDiscoveryBridgeLost()
        {
            Assert.IsFalse(G.Socket("Socket_T_f1").IsDiscovered);
            Assert.IsFalse(G.Socket("Socket_T_01").IsDiscovered);
            Assert.IsNull(G.PartnerOf("Socket_T_f1"), "the only initial discovery bridge was spent");
            Assert.IsTrue(Graph.IsMembraneSolid("Socket_T_f1"));
            Assert.IsNull(G.PartnerOf("Socket_H_01"));
            Assert.IsNull(G.PartnerOf("Socket_T_01"));
            CollectionAssert.AreEqual(new[] { new DoorConnection("Socket_H_f1", "Socket_B_f1") }, G.ActiveFolds);
            Assert.IsTrue(G.IsPowered("Socket_T_02"), "fatal symptom: the exit has power, but no player route reaches T");
            string[] reachable = { "Room_H", "Room_B" };
            Assert.IsFalse(G.Connections.Any(e => reachable.Contains(Graph.RoomOf(e.SourceSocketId).RoomId)
                != reachable.Contains(Graph.RoomOf(e.TargetSocketId).RoomId)),
                "T/X component is disconnected from the player's H/B component");
            yield return AssertTInvisibleFromCurrentRoom();
            yield return AimAt(Graph.FrameOf(RoomName == "Room_H" ? "Socket_H_01" : "Socket_B_f1").Center);
            if (RoomName == "Room_H")
            {
                Assert.IsTrue(Connect.Enter());
                yield return null;
                Assert.AreEqual("Socket_H_01", Connect.AimedSocket);
                Connect.Confirm();
                Assert.IsFalse(Connect.SelectTarget("Socket_T_01"), "undiscovered T return cannot be connected");
                Connect.Exit();
            }
            Assert.IsTrue(Fold.Enter());
            yield return AimAt(Graph.FrameOf(RoomName == "Room_H" ? "Socket_H_f1" : "Socket_B_f1").Center);
            Fold.Confirm();
            Assert.AreEqual(FoldMode.SelectTarget, Fold.Mode);
            CollectionAssert.DoesNotContain(Fold.Targets, "Socket_T_f1");
            Assert.IsFalse(Fold.SelectTarget("Socket_T_f1"), "undiscovered T panel cannot be folded back");
            Fold.Exit();
            Camera.SetPitch(0f);
        }

        // Read-only standing/jump/arrival-height rays through both live membranes and glass; no graph edits or teleports.
        IEnumerator AssertTInvisibleFromCurrentRoom()
        {
            Assert.That(RoomName, Is.EqualTo("Room_H").Or.EqualTo("Room_B"));
            Vector3 origin = Graph.PlayerRoom.transform.position;
            foreach (float x in new[] { -3.6f, -2.4f, -1.2f, 0f, 1.2f, 2.4f, 3.6f })
            {
                foreach (float z in new[] { -3.6f, -2.4f, -1.2f, 0f, 1.2f, 2.4f, 3.6f })
                foreach (float h in new[] { 1.65f, 2.75f, 3.3f })
                foreach (string socket in new[] { "Socket_T_f1", "Socket_T_01" })
                    Assert.IsFalse(C3BAutoplay.GazePoint(Graph, Gaze, origin + new Vector3(x, h, z), socket).HasValue,
                        $"fatal bridge must stay hidden: {RoomName} -> {socket}, eye={origin + new Vector3(x, h, z)}");
                yield return null;
            }
            Assert.IsFalse(G.Socket("Socket_T_f1").IsDiscovered || G.Socket("Socket_T_01").IsDiscovered);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator TArrival_HighDoorIsOneWay_WrongFoldCanRecover_WithFixedReturnFromB()
        {
            yield return StartLevel();
            yield return DiscoverFrom(FoldWitness, "Socket_B_f1");
            yield return Cross("Socket_H_f1", "Room_T", "Socket_T_f1");
            Assert.IsTrue(G.Socket("Socket_T_f1").IsDiscovered && G.Socket("Socket_T_01").IsDiscovered);
            yield return HighDoorCannotDepart("Socket_T_f1");
            yield return WalkTo(new Vector3(0f, 0f, -14f));
            // §2.8: even before leaving a CONNECT return, T_f1 <-> B_f1 is recoverable.
            yield return FoldFromAim("Socket_T_f1", "Socket_B_f1");
            yield return LightIs(false); // third pairing: H_f1 sealed, no sunlight on the sensor
            Assert.IsTrue(G.IsSealed("Socket_H_f1"));
            yield return ConnectFromAim("Socket_T_01", "Socket_H_01");
            yield return Cross("Socket_T_01", "Room_H");
            yield return WalkTo(Vector3.zero, 0.15f);
            Assert.IsFalse(Fold.IsOccupied("Socket_T_f1") || Fold.IsOccupied("Socket_B_f1"), "old panels are clear after leaving T");
            yield return FoldFromAim("Socket_H_f1", "Socket_B_f1");
            yield return LightIs(true);
            yield return Cross("Socket_H_f1", "Room_B", "Socket_B_f1");
            yield return LightIs(true); // the player's capsule just crossed the lit fold
            yield return Cross("Socket_B_01", "Room_H", "Socket_H_02");
            Assert.AreEqual("Socket_T_01", G.PartnerOf("Socket_H_01"), "CONNECT return survives all fold replacements");
            yield return Cross("Socket_H_01", "Room_T");
            yield return Cross("Socket_T_02", "Room_X");
            yield return WalkOntoGoal();
            Assert.Greater(Puzzle.CompletionCount, 0);
            Assert.AreEqual(0, Puzzle.ResetCount, "miswalking into B has a real recovery without Reset");
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator StandingWitness_SeesFoldAndFloorSensorThroughTwoPanes_TDiscoveryStaysHidden()
        {
            yield return StartLevel();
            yield return AssertTInvisibleFromCurrentRoom();
            yield return DiscoverFrom(FoldWitness, "Socket_B_f1");
            yield return WalkTo(new Vector3(3.2f, 0f, -2.3f), 0.1f);
            Vector3 eye = Camera.transform.position;
            Vector3 to = Sensor(SensorId).WorldCenter - eye;
            RaycastHit[] hits = Physics.RaycastAll(eye, to.normalized, to.magnitude - 0.02f, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => h.collider.GetComponentInParent<PlayerMotor>() == null).ToArray();
            Assert.GreaterOrEqual(hits.Count(h => WindowGlass.Is(h.collider)), 2, "standing eye sees the paper flower through both windows");
            Assert.IsTrue(hits.All(h => WindowGlass.Is(h.collider)), "no wall, frame or membrane can hide the floor sensor at the authored witness");
            Assert.IsFalse(G.Socket("Socket_T_f1").IsDiscovered || G.Socket("Socket_T_01").IsDiscovered);
        }
    }
}
