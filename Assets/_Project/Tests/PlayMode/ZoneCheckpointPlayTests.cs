using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Robot for <c>Sandbox_Zones_01</c> (Documentation/GDD/c4/Sandbox_Zones_01_notes.md): the same verb controllers,
    /// motor and box pushes a player uses (via <see cref="C3CAutoplay"/>). The test drives its steps one by one; the
    /// run itself only waits until the test releases it.
    /// </summary>
    public class ZoneRobot : C3CAutoplay
    {
        public const string Level = "Sandbox_Zones_01";
        public static readonly Vector3 CubeCenterFeet = new Vector3(0f, 0f, 26f);
        public override string LevelId => Level;
        public bool Ready { get; private set; }
        public bool Released { get; set; }
        public bool Failed => Passed == false;

        protected override IEnumerator Run()
        {
            Ready = true;
            while (!Released) yield return null;
            Pass();
        }

        public MovableBody TheBox => Box("Box_Annex");

        public IEnumerator Go(Vector3 feet, float tolerance = 0.12f) => MoveTo(feet, tolerance);

        public IEnumerator DiscoverThroughGlass(Vector3 feet, string socket) => DiscoverFrom(feet, socket);

        /// <summary>Walks through a door and stops right behind it (no settle walk into the room).</summary>
        public IEnumerator CrossAndStop(string socket, string room)
        {
            DoorFrame frame = m_Graph.FrameOf(socket);
            Vector3 target = frame.Center + frame.Normal * 3f;
            int count = m_Traversal.TraversalCount;
            m_Camera.SetPitch(0f);
            float end = Time.time + 12f;
            while (m_Traversal.TraversalCount == count && Time.time < end)
            {
                float angle = TurnToward(Vector3.ProjectOnPlane(target - m_Motor.FeetPosition, m_Motor.Up));
                m_Motor.MoveInput = Mathf.Abs(angle) < 30f ? Vector2.up : Vector2.zero;
                yield return null;
            }
            m_Motor.MoveInput = Vector2.zero;
            yield return Until(() => m_Motor.Velocity.magnitude < 0.05f, 1f);
            Check(InRoom(room) && m_Traversal.TraversalCount == count + 1, $"crossed {socket} into {room} (in {PlayerRoomId})");
        }

        public IEnumerator CrossInto(string socket, string room) => Cross(socket, room);
        public IEnumerator CutOpen(string socket) => CutPanel(socket, m_Graph.FrameOf(socket).Center);
        public IEnumerator FoldPair(string source, string target) => FoldPanels(source, target);
        public IEnumerator Push(MovableBody box, Vector3 axis, Vector3 target) => PushBoxTo(box, axis, target);
        public IEnumerator Turn(RotationAxis axis, int direction) => RotateOnAxis(CubeCenterFeet, axis, direction);
        public IEnumerator Link(string source, string target) => ConnectFromAim(source, target);
        public IEnumerator Drop(string socket, string room, float floorY) => DropThrough(socket, room, floorY);
        public IEnumerator Power(string socket, bool powered) => WaitForPower(socket, powered);
        public IEnumerator Complete() => CompleteOnGoal();

        /// <summary>Starts a rotation at the cube centre and returns while it runs.</summary>
        public IEnumerator BeginTurn(RotationAxis axis, int direction)
        {
            yield return MoveTo(CubeCenterFeet);
            if (Failed) yield break;
            if (!Check(m_Rotation.TryEnterPreview(), $"preview at the cube centre ({m_Rotation.LastRejection})")) yield break;
            if (m_Rotation.SelectedAxis != axis) m_Rotation.CycleAxis();
            m_Rotation.SelectDirection(direction);
            Check(m_Rotation.Confirm(), $"rotation accepted ({m_Rotation.LastRejection})");
            yield return Until(() => m_Rotation.Mode == RotateMode.Rotating, 1f);
            Check(m_Rotation.Mode == RotateMode.Rotating, "rotation running");
        }

        /// <summary>Pushes the box along <paramref name="axis"/> until it drops off its floor, then waits for it to land.</summary>
        public IEnumerator PushIntoHole(MovableBody box, Vector3 axis, float stopAlong, string room)
        {
            float end = Time.time + 12f;
            m_Camera.SetPitch(0f);
            while (box.IsGrounded && Vector3.Dot(box.transform.position, axis) < stopAlong && Time.time < end)
            {
                float angle = TurnToward(axis);
                m_Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                yield return null;
            }
            m_Motor.MoveInput = Vector2.zero;
            yield return Until(() => box.Room != null && box.Room.RoomId == room && box.IsGrounded, 6f);
            Check(box.Room != null && box.Room.RoomId == room && box.IsGrounded,
                $"box fell into {room} (room {box.Room?.RoomId}, at {box.transform.position})");
        }

        // ---- routes (world coordinates from the sandbox notes) ----

        /// <summary>Hub → Gate (Z2). With <paramref name="avoidCheckpoint"/> the robot walks around cp_z2.</summary>
        public IEnumerator HubToGate(bool avoidCheckpoint)
        {
            yield return CrossAndStop("Socket_Hub_z2", "Room_GATE");
            if (Failed || !avoidCheckpoint) yield break;
            yield return Go(new Vector3(-11.5f, 0f, 11.2f));
            if (Failed) yield break;
            yield return Go(new Vector3(-6f, 0f, 11.2f));
        }

        public IEnumerator GateToLab()
        {
            yield return Go(new Vector3(-6f, 0f, 14f));
            if (Failed) yield break;
            yield return Cross("Socket_Gate_out", "Room_LAB");
        }

        public IEnumerator LabCutToAnnex()
        {
            yield return Go(new Vector3(3f, 0f, 12f));
            if (Failed) yield break;
            yield return CutOpen("Socket_Lab_c");
            if (Failed) yield break;
            yield return Go(new Vector3(6f, 0f, 12f));
            Check(InRoom("Room_ANNEX"), "walked through the cut into the Annex");
        }

        public IEnumerator BoxOntoPlate()
        {
            MovableBody box = TheBox;
            yield return Go(new Vector3(9.5f, 0f, 14f));
            if (Failed) yield break;
            yield return Go(new Vector3(11.9f, 0f, 13.4f));
            if (Failed) yield break;
            yield return Go(new Vector3(12.05f, 0f, 12f), 0.08f);
            if (Failed) yield break;
            yield return Push(box, Vector3.left, new Vector3(7f, box.transform.position.y, 12f));
            if (Failed) yield break;
            yield return Power("Socket_Annex_p", true);
        }

        public IEnumerator FoldAnnexToLab()
        {
            yield return Go(new Vector3(8.5f, 0f, 12.8f));
            if (Failed) yield break;
            yield return FoldPair("Socket_Annex_f", "Socket_Lab_f");
        }

        /// <summary>From the plate: cut the floor, push the box north then east into the hole; it lands in the Pit (Z3).</summary>
        public IEnumerator BoxIntoPit()
        {
            MovableBody box = TheBox;
            yield return Go(new Vector3(8.85f, 0f, 15f));
            if (Failed) yield break;
            yield return CutOpen("Socket_Annex_fc");
            if (Failed) yield break;
            yield return Go(new Vector3(8.3f, 0f, 10.7f));
            if (Failed) yield break;
            yield return Go(new Vector3(7f, 0f, 10.6f), 0.08f);
            if (Failed) yield break;
            yield return Push(box, Vector3.forward, new Vector3(7f, box.transform.position.y, 16.75f));
            if (Failed) yield break;
            yield return Go(new Vector3(6.1f, 0f, 15.2f));
            if (Failed) yield break;
            yield return Go(new Vector3(5.9f, 0f, 16.75f), 0.08f);
            if (Failed) yield break;
            yield return PushIntoHole(box, Vector3.right, 9.2f, "Room_PIT");
            if (Failed) yield break;
            yield return Go(new Vector3(5.5f, 0f, 16.75f));
        }

        public IEnumerator AnnexToCube()
        {
            yield return Go(new Vector3(6f, 0f, 13.4f)); // north of the plate: never through the box
            if (Failed) yield break;
            yield return Go(new Vector3(5.5f, 0f, 12f));
            if (Failed) yield break;
            yield return Go(new Vector3(3f, 0f, 12f));
            if (Failed) yield break;
            yield return Go(new Vector3(0f, 0f, 15f));
            if (Failed) yield break;
            yield return Cross("Socket_Lab_r1", "Room_CUBE");
        }

        /// <summary>
        /// X+, Z+, X−: a quarter turn about Y built from both axes. The door stays at floor level (on the west wall), so
        /// the robot can walk out again (the notes' X+, Z− leaves Cube_r1 on the east wall with its sill 2.9 m up).
        /// </summary>
        public IEnumerator TurnCube()
        {
            yield return Turn(RotationAxis.X, +1);
            if (Failed) yield break;
            yield return Turn(RotationAxis.Z, +1);
            if (Failed) yield break;
            yield return Turn(RotationAxis.X, -1);
        }

        public IEnumerator CubeToLabAndRelink()
        {
            yield return Cross("Socket_Cube_r1", "Room_LAB");
            if (Failed) yield break;
            yield return Go(new Vector3(0f, 0f, 15.5f));
            if (Failed) yield break;
            yield return Link("Socket_Lab_r1", "Socket_Annex_r1");
        }

        public IEnumerator LabToGateCheckpoint(CheckpointDirector checkpoints)
        {
            yield return Go(new Vector3(-2f, 0f, 14f));
            if (Failed) yield break;
            // Baseline before the crossing: the checkpoint volume can sit just inside the door, so cp_z2 may be saved
            // while Cross is still settling (Issue #41).
            int saves = checkpoints.SaveCount;
            yield return Cross("Socket_Lab_in", "Room_GATE");
            if (Failed) yield break;
            yield return Go(new Vector3(-8.5f, 0f, 14f));
            yield return Until(() => checkpoints.SaveCount > saves, 2f);
            Check(checkpoints.SaveCount == saves + 1 && checkpoints.LastCheckpoint == "cp_z2", "saved at cp_z2");
        }

        /// <summary>
        /// The notes' "scramble Z2" (all inside Z2): discover Lab_r1 through two windows, cut Lab_c, box onto the plate,
        /// fold Annex_f ↔ Lab_f, optionally cut the Annex floor and drop the box into the Pit (Z3), turn the cube,
        /// re-link Lab_r1 → Annex_r1, and end on cp_z2 (saved). Gate is crossed around cp_z2 on the way in.
        /// </summary>
        public IEnumerator ScrambleZ2(bool boxToPit, CheckpointDirector checkpoints)
        {
            yield return DiscoverThroughGlass(new Vector3(0f, 0f, 1.5f), "Socket_Lab_r1");
            if (Failed) yield break;
            yield return HubToGate(avoidCheckpoint: true);
            if (Failed) yield break;
            yield return GateToLab();
            if (Failed) yield break;
            yield return LabCutToAnnex();
            if (Failed) yield break;
            yield return BoxOntoPlate();
            if (Failed) yield break;
            yield return FoldAnnexToLab();
            if (Failed) yield break;
            if (boxToPit)
            {
                yield return BoxIntoPit();
                if (Failed) yield break;
            }
            yield return AnnexToCube();
            if (Failed) yield break;
            yield return TurnCube();
            if (Failed) yield break;
            yield return CubeToLabAndRelink();
            if (Failed) yield break;
            yield return LabToGateCheckpoint(checkpoints);
        }
    }

    /// <summary>
    /// Ch4 §1 / §2 (Big-level systems design, S3) on <c>Sandbox_Zones_01</c>: checkpoint save / load, zone reset,
    /// restart level, Continue / New Game / completion clearing the checkpoint, and the zone wording of the stuck hint.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class ZoneCheckpointPlayTests : LevelRobotFixture
    {
        protected override string SceneName => ZoneRobot.Level;

        static readonly Vector3 HubSpawn = new Vector3(0f, 0f, -3f);
        static readonly Vector3 GateSpawn = new Vector3(-8.5f, 0f, 14f);
        static readonly Vector3 EntrySpawn = new Vector3(18f, 0f, 0f);

        ZoneRobot m_Robot;

        static CheckpointDirector Checkpoints => Object.FindAnyObjectByType<CheckpointDirector>();
        static MovableBody TheBox => MovableBody.All.Single(b => b.Id == "Box_Annex");

        public override void TearDown()
        {
            if (m_Robot != null) Object.Destroy(m_Robot.gameObject);
            base.TearDown();
        }

        IEnumerator StartRobot(bool allowStuck = false)
        {
            var go = new GameObject("ZoneRobot");
            m_Robot = go.AddComponent<ZoneRobot>();
            m_Robot.AllowStuck = allowStuck;
            yield return WaitUntil(() => m_Robot.Ready || m_Robot.Passed.HasValue, 3f);
            Assert.IsTrue(m_Robot.Ready, "robot started");
        }

        /// <summary>Runs one robot step and fails the test with the robot's reason.</summary>
        IEnumerator Do(IEnumerator step)
        {
            yield return step;
            Assert.IsFalse(m_Robot.Failed, "robot: " + m_Robot.FailReason);
        }

        /// <summary>Ends the robot's run (PASS) and hands the controls back to the keyboard.</summary>
        IEnumerator ReleaseRobot()
        {
            if (m_Robot == null) yield break;
            m_Robot.Released = true;
            yield return WaitUntil(() => m_Robot.Passed.HasValue, 2f);
            Assert.AreEqual(true, m_Robot.Passed, "robot: " + m_Robot.FailReason);
            Object.Destroy(m_Robot.gameObject);
            m_Robot = null;
            Motor.GetComponent<PlayerInputController>().enabled = true;
            yield return null;
        }

        static WorldSnapshot Live()
        {
            CheckpointDirector cp = Checkpoints;
            return WorldSnapshot.Capture(Graph, MovableBody.All, cp.Layout, cp.LevelId, cp.LayoutHash, null, null,
                Puzzle.ElapsedSeconds, default);
        }

        static string WithoutDiscovery(string text) =>
            string.Join("\n", text.Split('\n').Where(l => !l.StartsWith("discovered ", StringComparison.Ordinal)));

        static void AssertSameLines(string expected, string actual, string what)
        {
            string[] e = expected.Split('\n'), a = actual.Split('\n');
            string missing = string.Join(" | ", e.Except(a)), extra = string.Join(" | ", a.Except(e));
            Assert.AreEqual(expected, actual, $"{what}: missing [{missing}] extra [{extra}]");
        }

        static HashSet<string> Discovered() => new HashSet<string>(G.Sockets.Where(s => s.IsDiscovered).Select(s => s.SocketId));
        static Dictionary<string, bool> Power() => G.Sockets.ToDictionary(s => s.SocketId, s => s.IsPowered);
        static Dictionary<string, bool> Lit() =>
            Object.FindObjectsByType<LightSensor>(FindObjectsSortMode.None).ToDictionary(s => s.Id, s => s.IsActive);

        static void AssertDictionary(Dictionary<string, bool> expected, Dictionary<string, bool> actual, string what)
        {
            foreach (var pair in expected) Assert.AreEqual(pair.Value, actual[pair.Key], $"{what} {pair.Key}");
            Assert.AreEqual(expected.Count, actual.Count, what);
        }

        // ---- (1) save → reload → identical world ----

        [UnityTest]
        public IEnumerator Checkpoint_SaveThenReload_RestoresTheWholeLevelLineForLine()
        {
            yield return LoadAndSettle();
            CheckpointDirector cp = Checkpoints;
            Assert.IsNotNull(cp, "a level with zones has a CheckpointDirector");
            Assert.AreEqual("cp_z1", cp.LastCheckpoint, "the spawn checkpoint counts as current");
            Assert.IsNull(cp.LoadedCheckpoint);
            Assert.AreEqual("Z1", cp.CurrentZone);
            Assert.IsFalse(File.Exists(CheckpointStore.FilePath), "standing on the spawn checkpoint writes nothing");

            yield return StartRobot();
            yield return Do(m_Robot.ScrambleZ2(boxToPit: false, cp));
            Assert.AreEqual(1, cp.SaveCount, "only cp_z2 saved");
            Assert.IsTrue(File.Exists(CheckpointStore.FilePath));
            Assert.AreEqual("Z2", cp.CurrentZone);
            yield return ReleaseRobot();
            yield return WaitSeconds(0.3f);

            // The scramble really changed every kind of state.
            Assert.AreEqual("Socket_Annex_r1", G.PartnerOf("Socket_Lab_r1"));
            Assert.IsNull(G.PartnerOf("Socket_Cube_r1"));
            Assert.IsTrue(G.IsCut("Socket_Lab_c"));
            Assert.AreEqual("Socket_Lab_f", G.PartnerOf("Socket_Annex_f"));
            RoomShell cube = Graph.Rooms.Single(r => r.RoomId == "Room_CUBE");
            Assert.AreNotEqual(cube.InitialPose, cube.Pose);
            Assert.IsTrue(G.Socket("Socket_Lab_r1").IsDiscovered);
            Assert.IsTrue(G.IsPowered("Socket_Annex_p") && G.IsPowered("Socket_Pit_out"),
                $"box on the plate (box at {TheBox.transform.position})");

            string saved = cp.LastSaved.StateText();
            AssertSameLines(saved, Live().StateText(), "live state equals the saved state before reloading");
            Dictionary<string, bool> power = Power(), lit = Lit();
            int rotations = Puzzle.Rotations, connects = Puzzle.Connects, folds = Puzzle.Folds, cuts = Puzzle.Cuts;
            float elapsed = cp.LastSaved.elapsedSeconds;

            yield return LoadAndSettle();
            cp = Checkpoints;
            Assert.AreEqual("cp_z2", cp.LoadedCheckpoint, "checkpoint applied at level start");
            AssertAtSpawn(GateSpawn, Vector3.right);
            AssertSameLines(saved, Live().StateText(), "reloaded state");
            AssertDictionary(power, Power(), "power");
            AssertDictionary(lit, Lit(), "lit sensor");
            Assert.AreEqual(0, Puzzle.UndoDepth, "no Undo after loading");
            Assert.AreEqual(rotations, Puzzle.Rotations);
            Assert.AreEqual(connects, Puzzle.Connects);
            Assert.AreEqual(folds, Puzzle.Folds);
            Assert.AreEqual(cuts, Puzzle.Cuts);
            Assert.GreaterOrEqual(Puzzle.ElapsedSeconds, elapsed);
            Assert.Less(Puzzle.ElapsedSeconds, elapsed + 3f, "puzzle time continues from the save");
            Assert.AreEqual("Z2", cp.CurrentZone);
            Assert.AreEqual("cp_z2", cp.LastCheckpoint, "standing on the loaded checkpoint does not save again");
            yield return WaitSeconds(0.5f);
            Assert.AreEqual(0, cp.SaveCount);
            yield return AssertCanMove();
        }

        // ---- Ch6 §2.4: a box sliding on ice is not settled ----

        [UnityTest]
        public IEnumerator Checkpoint_WaitsForASlidingBox_ReloadPutsItAtItsStop_AtRest()
        {
            yield return LoadAndSettle();
            CheckpointDirector cp = Checkpoints;
            MovableBody box = TheBox;
            // Runtime ice under the box's row in ANNEX, x 6.5 ... 10.4: pushed west, it stops at 6.5 − 0.5.
            var ice = new GameObject("IceSurface_Test");
            ice.transform.position = new Vector3(8.45f, box.transform.position.y - 0.5f, box.transform.position.z);
            ice.AddComponent<IceSurface>().Configure("Test", new Vector2(3.9f, 1.2f));
            yield return WaitSeconds(0.2f);
            for (int i = 0; i < 20 && !box.IsSliding; i++) box.TryPush(Vector3.left, 0.05f);
            Assert.IsTrue(box.IsSliding, $"box slides (at {box.transform.position})");

            Motor.Teleport(GateSpawn, Quaternion.Euler(0f, 90f, 0f));
            yield return WaitUntil(() => cp.InsideCheckpoint == "cp_z2" && Motor.IsGrounded, 1f);
            yield return null;
            yield return null;
            Assert.IsTrue(box.IsSliding, "still sliding while the player stands on cp_z2");
            Assert.AreEqual("cp_z2", cp.InsideCheckpoint);
            Assert.IsTrue(cp.Busy);
            Assert.AreEqual(0, cp.SaveCount, "no save while the box slides");

            yield return WaitUntil(() => cp.SaveCount == 1, 5f);
            Assert.AreEqual(1, cp.SaveCount, "saved once the box stopped");
            Assert.IsFalse(box.IsSliding);
            Vector3 stop = box.transform.position;
            Assert.AreEqual(6f, stop.x, 0.02f, "ice edge + half a box");

            yield return LoadAndSettle(); // the runtime ice is gone; the box must simply be where it was saved
            Assert.AreEqual("cp_z2", Checkpoints.LoadedCheckpoint);
            Assert.IsFalse(TheBox.IsSliding, "loaded at rest");
            yield return WaitSeconds(0.5f);
            Assert.Less(Vector3.Distance(stop, TheBox.transform.position), 0.02f, "at its saved stop");
        }

        // ---- (2) only settled, only once per checkpoint ----

        [UnityTest]
        public IEnumerator Checkpoint_SavesOnlyWhenSettled_AndNeverTwiceInARow()
        {
            yield return LoadAndSettle();
            CheckpointDirector cp = Checkpoints;
            yield return StartRobot();
            // Out of the spawn checkpoint and back: it is the current one, nothing is written.
            yield return Do(m_Robot.Go(new Vector3(0f, 0f, 0.5f)));
            yield return Do(m_Robot.Go(HubSpawn));
            Assert.AreEqual("cp_z1", cp.InsideCheckpoint);
            Assert.AreEqual(0, cp.SaveCount);
            Assert.IsFalse(File.Exists(CheckpointStore.FilePath));

            // Mid-air inside cp_z2: no save until the feet land.
            yield return Do(m_Robot.HubToGate(avoidCheckpoint: true));
            Assert.AreEqual(0, cp.SaveCount);
            Motor.Teleport(GateSpawn + Vector3.up * 1.4f, Quaternion.Euler(0f, 90f, 0f));
            bool sawAirborneInside = false;
            float end = RobotTime + 3f;
            while (!Motor.IsGrounded && RobotTime < end)
            {
                if (cp.InsideCheckpoint == "cp_z2") sawAirborneInside = true;
                Assert.AreEqual(0, cp.SaveCount, "no save while airborne");
                yield return null;
            }
            Assert.IsTrue(sawAirborneInside, "the fall passed through the volume");
            yield return WaitUntil(() => cp.SaveCount == 1, 1f);
            Assert.AreEqual(1, cp.SaveCount, "saved once landed");
            Assert.AreEqual("cp_z2", cp.LastCheckpoint);
            DateTime written = File.GetLastWriteTimeUtc(CheckpointStore.FilePath);
            string content = File.ReadAllText(CheckpointStore.FilePath);

            // Walking out and back in does not rewrite the file.
            yield return WaitSeconds(0.2f);
            yield return Do(m_Robot.Go(new Vector3(-11.5f, 0f, 14f)));
            Assert.IsNull(cp.InsideCheckpoint);
            yield return Do(m_Robot.Go(GateSpawn));
            yield return WaitSeconds(0.3f);
            Assert.AreEqual("cp_z2", cp.InsideCheckpoint);
            Assert.AreEqual(1, cp.SaveCount, "same checkpoint: no second save");
            Assert.AreEqual(written, File.GetLastWriteTimeUtc(CheckpointStore.FilePath));
            Assert.AreEqual(content, File.ReadAllText(CheckpointStore.FilePath));

            // During a rotation the director is busy (checkpoint rooms never rotate, so no volume can be reached then).
            yield return Do(m_Robot.GateToLab());
            yield return Do(m_Robot.Go(new Vector3(0f, 0f, 15f)));
            yield return Do(m_Robot.CrossInto("Socket_Lab_r1", "Room_CUBE"));
            yield return Do(m_Robot.BeginTurn(RotationAxis.X, +1));
            while (Rotation.Mode == RotateMode.Rotating)
            {
                Assert.IsTrue(cp.Busy, "busy while rotating");
                yield return null;
            }
            yield return WaitSeconds(0.3f);
            Assert.AreEqual(1, cp.SaveCount);
            yield return ReleaseRobot();
        }

        // ---- (3) zone reset ----

        [UnityTest]
        public IEnumerator ZoneReset_RestoresOnlyTheCurrentZone_KeepsDiscoveryAndTime()
        {
            yield return LoadAndSettle();
            CheckpointDirector cp = Checkpoints;
            string startZ2 = WithoutDiscovery(Live().StateText("Z2"));

            // Z3's own changes (another zone; must survive a Z2 reset).
            foreach (string id in new[] { "Socket_Entry_r", "Socket_Beam_r", "Socket_Entry_f", "Socket_Beam_f" }) G.Discover(id);
            Assert.IsTrue(Graph.TryConnect("Socket_Entry_r", "Socket_Beam_r").Succeeded);
            Assert.IsTrue(G.Fold("Socket_Entry_f", "Socket_Beam_f").Succeeded);

            yield return StartRobot();
            yield return Do(m_Robot.ScrambleZ2(boxToPit: true, cp));
            yield return ReleaseRobot();
            yield return WaitSeconds(0.3f);
            Assert.AreEqual("Room_PIT", TheBox.Room.RoomId, "the Z2 box is in Z3");
            Assert.IsTrue(G.IsCut("Socket_Annex_fc") && G.IsCut("Socket_Pit_cc"));

            WorldSnapshot before = Live();
            string beforeZ1 = before.StateText("Z1"), beforeZ3 = before.StateText("Z3");
            Assert.AreNotEqual(startZ2, WithoutDiscovery(before.StateText("Z2")), "Z2 is scrambled");
            HashSet<string> discovered = Discovered();
            Assert.Greater(Puzzle.UndoDepth, 0);
            float elapsed = Puzzle.ElapsedSeconds;
            int resets = Puzzle.ResetCount, zoneResets = Puzzle.ZoneResetCount, saves = cp.SaveCount;
            int undoDepth = Puzzle.UndoDepth;
            bool fullReset = false;
            string zoneEvent = null;
            void OnFull() => fullReset = true;
            void OnZone(string z) => zoneEvent = z;
            Puzzle.PuzzleReset += OnFull;
            Puzzle.ZoneReset += OnZone;
            try
            {
                Assert.AreEqual("Z2", cp.CurrentZone);
                yield return HoldReset();
                yield return WaitUntil(() => Puzzle.ZoneResetCount > zoneResets && Puzzle.State == PuzzleState.Playing, 3f);
            }
            finally
            {
                Puzzle.PuzzleReset -= OnFull;
                Puzzle.ZoneReset -= OnZone;
            }
            Assert.AreEqual(zoneResets + 1, Puzzle.ZoneResetCount);
            Assert.AreEqual("Z2", zoneEvent);
            Assert.IsFalse(fullReset, "a zone reset is not a whole-level reset");
            Assert.AreEqual(resets, Puzzle.ResetCount);
            StringAssert.Contains("[Playtest] zone_reset", Log.LastLine);
            yield return WaitSeconds(0.5f);

            WorldSnapshot after = Live();
            AssertSameLines(startZ2, WithoutDiscovery(after.StateText("Z2")), "Z2 back at the level start");
            AssertSameLines(beforeZ1, after.StateText("Z1"), "Z1 untouched");
            AssertSameLines(beforeZ3, after.StateText("Z3"), "Z3 untouched");
            Assert.IsTrue(Discovered().IsSupersetOf(discovered), "discovery is kept");
            Assert.AreEqual(undoDepth + 1, Puzzle.UndoDepth, "Undo kept, plus the zone reset itself (Reset is undoable)");
            Assert.GreaterOrEqual(Puzzle.ElapsedSeconds, elapsed, "puzzle time keeps running");
            AssertAtSpawn(GateSpawn, Vector3.right);
            Assert.AreEqual("Room_ANNEX", TheBox.Room.RoomId, "the box went home");
            Assert.IsFalse(G.IsCut("Socket_Pit_cc"), "the Z2-owned cut into Z3 closed");

            // The landing checkpoint stores the reset state (else Continue would bring the scramble back).
            yield return WaitUntil(() => cp.SaveCount > saves, 2f);
            Assert.AreEqual(saves + 1, cp.SaveCount);
            Assert.IsTrue(CheckpointStore.TryLoad(cp.LevelId, cp.LayoutHash, out string json));
            WorldSnapshot stored = WorldSnapshot.FromJson(json);
            stored.Bind(cp.Layout);
            AssertSameLines(startZ2, WithoutDiscovery(stored.StateText("Z2")), "stored Z2 after the reset");
            yield return AssertCanMove();
        }

        // ---- (4) reset during a rotation ----

        [UnityTest]
        public IEnumerator ZoneReset_DuringARotation_WaitsForIt()
        {
            yield return LoadAndSettle();
            yield return StartRobot();
            yield return Do(m_Robot.HubToGate(avoidCheckpoint: false));
            yield return Do(m_Robot.GateToLab());
            yield return Do(m_Robot.Go(new Vector3(0f, 0f, 15f)));
            yield return Do(m_Robot.CrossInto("Socket_Lab_r1", "Room_CUBE"));
            RoomShell cube = Graph.Rooms.Single(r => r.RoomId == "Room_CUBE");
            int rotations = Rotation.CompletedRotations, zoneResets = Puzzle.ZoneResetCount;
            yield return Do(m_Robot.BeginTurn(RotationAxis.Z, -1));
            Puzzle.RequestZoneReset();
            Assert.AreEqual("Z2", Puzzle.PendingZone);
            Assert.IsTrue(Puzzle.ResetPending);
            while (Rotation.Mode == RotateMode.Rotating)
            {
                Assert.AreEqual(PuzzleState.Playing, Puzzle.State, "the reset waits for the rotation");
                Assert.AreEqual(zoneResets, Puzzle.ZoneResetCount);
                yield return null;
            }
            Assert.AreEqual(rotations + 1, Rotation.CompletedRotations, "the rotation finished, not cancelled");
            yield return WaitUntil(() => Puzzle.ZoneResetCount > zoneResets && Puzzle.State == PuzzleState.Playing, 3f);
            Assert.AreEqual(zoneResets + 1, Puzzle.ZoneResetCount);
            Assert.AreEqual(cube.InitialPose, cube.Pose, "cube back at its initial pose");
            yield return ReleaseRobot();
            yield return WaitSeconds(0.3f);
            AssertAtSpawn(GateSpawn, Vector3.right);
        }

        // ---- (5) a zone reset drops the power the zone produced ----

        [UnityTest]
        public IEnumerator ZoneReset_DropsThePowerItsPlateGave()
        {
            yield return LoadAndSettle();
            yield return StartRobot();
            yield return Do(m_Robot.HubToGate(avoidCheckpoint: false));
            yield return Do(m_Robot.GateToLab());
            yield return Do(m_Robot.LabCutToAnnex());
            yield return Do(m_Robot.BoxOntoPlate());
            Assert.IsTrue(G.IsPowered("Socket_Annex_p") && G.IsPowered("Socket_Gate_p"), "plate powers its doors");
            Assert.IsTrue(G.IsPowered("Socket_Pit_out"), "and the Z3 door it gates");
            yield return ReleaseRobot();

            int zoneResets = Puzzle.ZoneResetCount;
            yield return HoldReset();
            yield return WaitUntil(() => Puzzle.ZoneResetCount > zoneResets && Puzzle.State == PuzzleState.Playing, 3f);
            yield return WaitSeconds(0.4f);
            Assert.AreEqual(zoneResets + 1, Puzzle.ZoneResetCount);
            Assert.IsFalse(G.IsPowered("Socket_Annex_p"), "Annex_p unpowered");
            Assert.IsFalse(G.IsPowered("Socket_Gate_p"), "Gate_p unpowered");
            Assert.IsFalse(G.IsPowered("Socket_Pit_out"), "the dependent Z3 door closed too");
            Assert.IsFalse(Object.FindObjectsByType<PressurePlate>(FindObjectsSortMode.None).Single().IsActive);
            Assert.Less(Vector3.Distance(TheBox.InitialPosition, TheBox.transform.position), 0.05f, "box home");
            Assert.IsFalse(G.IsCut("Socket_Lab_c"));
            Assert.IsTrue(Graph.IsMembraneSolid("Socket_Gate_p"));
            AssertAtSpawn(GateSpawn, Vector3.right);
        }

        [UnityTest]
        public IEnumerator ZoneResetByKey_IsUndoable_PowerBoxAndPlayerComeBack()
        {
            yield return LoadAndSettle();
            yield return StartRobot();
            yield return Do(m_Robot.HubToGate(avoidCheckpoint: false));
            yield return Do(m_Robot.GateToLab());
            yield return Do(m_Robot.LabCutToAnnex());
            yield return Do(m_Robot.BoxOntoPlate());
            yield return ReleaseRobot();
            yield return WaitSeconds(0.3f);
            Assert.IsTrue(G.IsPowered("Socket_Annex_p"));
            Vector3 box = TheBox.transform.position, player = Motor.transform.position;
            int depth = Puzzle.UndoDepth;

            int zoneResets = Puzzle.ZoneResetCount;
            yield return HoldReset();
            yield return WaitUntil(() => Puzzle.ZoneResetCount > zoneResets && Puzzle.State == PuzzleState.Playing, 3f);
            Assert.AreEqual(zoneResets + 1, Puzzle.ZoneResetCount);
            Assert.IsFalse(G.IsPowered("Socket_Annex_p"));
            Assert.AreEqual(depth + 1, Puzzle.UndoDepth, "the zone reset is pushed, the older history kept");
            Assert.AreEqual(UiText.Get("hud.reset.doneZone", Motor.GetComponent<PlayerInputController>().BindingLabel("Undo")), Hud.ToastText);

            int undos = Puzzle.UndoCount;
            Puzzle.RequestUndo();
            yield return WaitUntil(() => Puzzle.UndoCount > undos && Puzzle.State == PuzzleState.Playing, 3f);
            yield return WaitSeconds(0.4f);
            Assert.AreEqual("resetZone", Puzzle.LastUndoKind);
            Assert.Less(Vector3.Distance(box, TheBox.transform.position), 0.05f, "box back on the plate");
            Assert.Less(Vector3.Distance(player, Motor.transform.position), 0.05f, "player back where they pressed reset");
            Assert.IsTrue(G.IsCut("Socket_Lab_c"));
            Assert.IsTrue(G.IsPowered("Socket_Annex_p") && G.IsPowered("Socket_Gate_p"), "the plate powers its doors again");
            Assert.AreEqual(depth, Puzzle.UndoDepth);
        }

        // ---- (6) stuck hint wording ----

        [UnityTest, AllowStuck("drops into the Pit with the plate off: the Pit's only exit is unpowered")]
        public IEnumerator StuckPrompt_InAZonedLevel_SaysResetThisArea()
        {
            yield return LoadAndSettle();
            yield return StartRobot(allowStuck: true);
            yield return Do(m_Robot.HubToGate(avoidCheckpoint: false));
            yield return Do(m_Robot.GateToLab());
            yield return Do(m_Robot.LabCutToAnnex());
            yield return Do(m_Robot.Go(new Vector3(8.85f, 0f, 15f)));
            yield return Do(m_Robot.CutOpen("Socket_Annex_fc"));
            yield return Do(m_Robot.Drop("Socket_Annex_fc", "Room_PIT", -4f));
            yield return ReleaseRobot();

            yield return WaitUntil(() => Hud.StuckPromptVisible, 5f);
            Assert.IsTrue(Hud.StuckPromptVisible, "stuck in the Pit");
            string key = Motor.GetComponent<PlayerInputController>().BindingLabel("ResetPuzzle");
            Assert.AreEqual(UiText.Get("hud.stuckZone", key), Hud.StuckPromptText);
            Assert.AreNotEqual(UiText.Get("hud.stuck", key), Hud.StuckPromptText);
            Assert.AreEqual("Z3", Checkpoints.CurrentZone, "the Pit is in Z3");

            // Resetting the zone the player is in frees them; Z2's cut stays open (it is Z2's state).
            int zoneResets = Puzzle.ZoneResetCount;
            yield return HoldReset();
            yield return WaitUntil(() => Puzzle.ZoneResetCount > zoneResets && Puzzle.State == PuzzleState.Playing, 3f);
            yield return WaitSeconds(0.4f);
            Assert.AreEqual("Z3", Puzzle.LastZoneReset);
            Assert.IsFalse(Hud.StuckPromptVisible, "prompt cleared by the zone reset");
            AssertAtSpawn(EntrySpawn, Vector3.right);
            Assert.IsTrue(G.IsCut("Socket_Annex_fc"), "a Z3 reset leaves Z2's floor cut open");
        }

        // ---- (7) Continue restores; New Game and completion clear ----

        [UnityTest]
        public IEnumerator Continue_RestoresTheCheckpoint_NewGameClearsIt()
        {
            yield return LoadAndSettle();
            CheckpointDirector cp = Checkpoints;
            yield return StartRobot();
            yield return Do(m_Robot.HubToGate(avoidCheckpoint: false));
            yield return Do(m_Robot.Go(GateSpawn));
            yield return WaitUntil(() => cp.SaveCount == 1, 2f);
            Assert.AreEqual("cp_z2", cp.LastCheckpoint);
            yield return ReleaseRobot();

            yield return SceneManager.LoadSceneAsync(LevelSequence.MainMenuScene, LoadSceneMode.Single);
            yield return WaitSeconds(0.3f);
            Assert.IsTrue(File.Exists(CheckpointStore.FilePath), "the main menu keeps the checkpoint");
            // Continue loads its level through LevelFlow.LoadLevel; the sandbox is not in the sequence, so call it directly.
            LevelFlow.LoadLevel(SceneName, fadeIn: true);
            yield return WaitUntil(() => ActiveScene == SceneName, 5f);
            yield return WaitSeconds(0.5f);
            Assert.AreEqual("cp_z2", Checkpoints.LoadedCheckpoint);
            AssertAtSpawn(GateSpawn, Vector3.right);

            yield return SceneManager.LoadSceneAsync(LevelSequence.MainMenuScene, LoadSceneMode.Single);
            yield return WaitSeconds(0.3f);
            MainMenuView menu = Object.FindAnyObjectByType<MainMenuView>();
            Assert.IsNotNull(menu);
            menu.ChooseNewGame();
            Assert.IsTrue(menu.ConfirmingNewGame);
            Assert.IsTrue(File.Exists(CheckpointStore.FilePath));
            menu.ConfirmNewGame();
            Assert.IsFalse(File.Exists(CheckpointStore.FilePath), "New Game clears the checkpoint");
            yield return WaitUntil(() => ActiveScene == LevelSequence.First, 6f);
            Assert.AreEqual(LevelSequence.First, ActiveScene);
        }

        [UnityTest]
        public IEnumerator Completion_ClearsTheCheckpoint()
        {
            yield return LoadAndSettle();
            CheckpointDirector cp = Checkpoints;
            yield return StartRobot();
            yield return Do(m_Robot.CrossAndStop("Socket_Hub_z3", "Room_E3"));
            yield return Do(m_Robot.Go(EntrySpawn));
            yield return WaitUntil(() => cp.SaveCount == 1, 2f);
            Assert.AreEqual("cp_z3", cp.LastCheckpoint);
            Assert.IsTrue(File.Exists(CheckpointStore.FilePath));
            yield return Do(m_Robot.CrossInto("Socket_Entry_lab", "Room_BEAM"));
            yield return Do(m_Robot.CrossInto("Socket_Beam_x", "Room_X3"));
            yield return Do(m_Robot.Complete());
            Assert.AreNotEqual(PuzzleState.Playing, Puzzle.State);
            Assert.IsFalse(File.Exists(CheckpointStore.FilePath), "completion clears the checkpoint");
            yield return ReleaseRobot();
        }

        // ---- (8) restart level ----

        [UnityTest]
        public IEnumerator RestartLevel_NeedsASecondClick_ReturnsToLevelStart_AndClearsTheFile()
        {
            yield return LoadAndSettle();
            CheckpointDirector cp = Checkpoints;
            string start = WithoutDiscovery(Live().StateText());
            HashSet<string> startDiscovered = Discovered();
            yield return StartRobot();
            yield return Do(m_Robot.HubToGate(avoidCheckpoint: false));
            yield return Do(m_Robot.Go(GateSpawn));
            yield return WaitUntil(() => cp.SaveCount == 1, 2f);
            yield return Do(m_Robot.GateToLab());
            yield return Do(m_Robot.LabCutToAnnex());
            yield return ReleaseRobot();
            Assert.IsTrue(File.Exists(CheckpointStore.FilePath));
            Assert.IsTrue(G.IsCut("Socket_Lab_c"));

            GamePause.Pause();
            yield return null;
            Assert.IsTrue(Menu.RestartVisible, "restart level is offered in a level with zones");
            Assert.AreEqual(UiText.Get("pause.restart"), Menu.RestartText);
            int resets = Puzzle.ResetCount;
            Menu.ChooseRestart();
            Assert.IsTrue(Menu.RestartArmed, "first click only arms it");
            Assert.AreEqual(UiText.Get("pause.restartConfirm"), Menu.RestartText);
            Assert.IsTrue(GamePause.IsPaused);
            Assert.IsTrue(File.Exists(CheckpointStore.FilePath), "nothing happens on the first click");
            Menu.ChooseRestart();
            Assert.IsFalse(File.Exists(CheckpointStore.FilePath), "the second click clears the checkpoint");
            Assert.IsFalse(GamePause.IsPaused);
            yield return WaitUntil(() => Puzzle.ResetCount > resets && Puzzle.State == PuzzleState.Playing, 3f);
            Assert.AreEqual(resets + 1, Puzzle.ResetCount, "restart = the whole-level reset");
            StringAssert.Contains("[Playtest] reset", Log.LastLine);
            yield return WaitSeconds(0.5f);
            AssertSameLines(start, WithoutDiscovery(Live().StateText()), "whole level back at the start");
            // The spawn looks through both windows at Lab_r1 (and the cube door linked behind it): gaze may add those.
            HashSet<string> allowed = new HashSet<string>(startDiscovered) { "Socket_Lab_r1", "Socket_Cube_r1" };
            Assert.IsTrue(allowed.IsSupersetOf(Discovered()), "discovery back to the level start; extra: "
                + string.Join(",", Discovered().Except(allowed)));
            AssertAtSpawn(HubSpawn, Vector3.forward);
            Assert.AreEqual("cp_z1", cp.LastCheckpoint);
            yield return WaitSeconds(1f);
            Assert.IsFalse(File.Exists(CheckpointStore.FilePath), "the spawn checkpoint does not save the level start");

            // Reopening the menu shows the unarmed button again.
            GamePause.Pause();
            yield return null;
            Assert.IsFalse(Menu.RestartArmed);
            GamePause.Resume();

            // The restart (confirmed twice) is still one Undo away: the opened cut comes back.
            int undos = Puzzle.UndoCount;
            Puzzle.RequestUndo();
            yield return WaitUntil(() => Puzzle.UndoCount > undos && Puzzle.State == PuzzleState.Playing, 3f);
            Assert.AreEqual("reset", Puzzle.LastUndoKind);
            Assert.IsTrue(G.IsCut("Socket_Lab_c"), "undoing the restart restores the run");
        }

        // ---- broken files never block the level ----

        [UnityTest]
        public IEnumerator BrokenOrStaleCheckpoint_StartsTheLevelFresh()
        {
            File.WriteAllText(CheckpointStore.FilePath, "{ \"levelId\": \"Sandbox_Zones_01\", \"layoutHash\": ");
            yield return LoadAndSettle();
            CheckpointDirector cp = Checkpoints;
            Assert.IsNull(cp.LoadedCheckpoint, "corrupt file ignored");
            AssertAtSpawn(HubSpawn, Vector3.forward);
            string hash = cp.LayoutHash;

            var stale = new WorldSnapshot { levelId = SceneName, layoutHash = WorldSnapshot.LayoutHash("old data"), checkpointId = "cp_z2" };
            File.WriteAllText(CheckpointStore.FilePath, stale.ToJson());
            yield return LoadAndSettle();
            Assert.IsNull(Checkpoints.LoadedCheckpoint, "stale level data ignored");

            var unknown = new WorldSnapshot { levelId = SceneName, layoutHash = hash, checkpointId = "cp_nope" };
            File.WriteAllText(CheckpointStore.FilePath, unknown.ToJson());
            yield return LoadAndSettle();
            Assert.IsNull(Checkpoints.LoadedCheckpoint, "unknown checkpoint ignored");

            var bad = new WorldSnapshot { levelId = SceneName, layoutHash = hash, checkpointId = "cp_z2" };
            bad.graph.links.Add(new RoomGraph.SnapshotLink { a = "Socket_Lab_r1", b = "Socket_Nope" });
            bad.rooms.Add(new WorldSnapshot.RoomPoseData { roomId = "Room_CUBE", pose = 5, quarterTurns = -1 });
            File.WriteAllText(CheckpointStore.FilePath, bad.ToJson());
            yield return LoadAndSettle();
            Assert.IsNull(Checkpoints.LoadedCheckpoint, "inconsistent snapshot ignored");
            AssertAtSpawn(HubSpawn, Vector3.forward);
            RoomShell cube = Graph.Rooms.Single(r => r.RoomId == "Room_CUBE");
            Assert.AreEqual(cube.InitialPose, cube.Pose, "nothing was half-applied");
            Assert.AreEqual("Socket_Cube_r1", G.PartnerOf("Socket_Lab_r1"));
        }
    }
}
