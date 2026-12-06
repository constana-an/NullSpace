using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
        public IEnumerator Main_MaintenanceRoomShowsD1_BoxOnlySend_GoalCompletes() { yield return MainRun(); }

        [UnityTest, Timeout(900000)]
        public IEnumerator D1IsOnlyOfferedAfterVisitingMaintenance_PlayerOnlyDoorCarriesThePlayer()
        {
            yield return LoadAndSettle();
            Assert.IsFalse(G.Socket("Socket_D1_r").IsDiscovered);
            yield return See(new Vector3(-4.64f, 0f, -4.64f), "Socket_D2_r");
            yield return WalkTo(new Vector3(-4.64f, 0f, -2.64f), 0.1f);
            yield return AimAt(Graph.FrameOf("Socket_D1_r").Center);
            yield return WaitSeconds(1f);
            Assert.IsFalse(G.Socket("Socket_D1_r").IsDiscovered, "H has no west window: D1_r cannot be seen from H");
            yield return WalkTo(new Vector3(0f, 0f, -3.5f), 0.15f);
            yield return AimAt(Graph.FrameOf("Socket_H_r").Center);
            Assert.IsTrue(Connect.Enter());
            yield return null;
            Connect.Confirm();
            CollectionAssert.DoesNotContain(Connect.Targets.ToList(), "Socket_D1_r");
            Assert.IsFalse(Connect.SelectTarget("Socket_D1_r"));
            Connect.Exit();
            yield return null;
            Assert.AreEqual(ConnectMode.Idle, Connect.Mode);
            Camera.SetPitch(0f);
            yield return Cross("Socket_H_walk", "Room_M");
            yield return See(new Vector3(-10.64f, 0f, 6.64f), "Socket_D1_r");
            yield return Cross("Socket_M_walk", "Room_H");
            Assert.AreEqual("Room_H", Body("Box_A").Room.RoomId, "the box never left H");
        }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC1MB1PlayTests : LevelC1MPlayTests
    {
        protected override string SceneName => LevelC1MB1Autoplay.Id;

        [UnityTest, Timeout(900000)]
        public IEnumerator Main_ChuteDropsBoxOntoPlateE_ThenTumbler_GoalCompletes() { yield return MainRun(); }

        const float CurbX = LevelC1MB1Autoplay.CurbX;

        IEnumerator HopTheCurb()
        {
            yield return WalkTo(new Vector3(CurbX + 1f, 8f, -7.5f), 0.15f);
            yield return PushAgainst(new Vector3(CurbX - 6f, 8f, -7.5f), 0.6f, jump: true);
            Assert.Less(Motor.FeetPosition.x, CurbX - 0.3f, "the player hops the 0.6 m curb");
        }

        [UnityTest]
        public IEnumerator TheCurbStopsTheBox_NotThePlayer()
        {
            yield return LoadAndSettle();
            MovableBody box = Body("Box_01");
            Vector3 b = box.transform.position;
            yield return WalkTo(new Vector3(Motor.FeetPosition.x, 8f, -12f), 0.15f); // round the box's south side
            yield return WalkTo(new Vector3(b.x + 1.2f, 8f, -12f), 0.15f);
            yield return WalkTo(new Vector3(b.x + 1.2f, 8f, b.z), 0.1f);
            yield return PushAgainst(new Vector3(CurbX - 6f, 8f, box.transform.position.z), 5f, jump: false);
            Assert.Greater(box.transform.position.x, CurbX + 0.5f, $"the curb stops the box ({box.transform.position})");
            Assert.AreEqual("Room_U", box.Room.RoomId);
            yield return WalkTo(new Vector3(CurbX + 1f, 8f, -7.5f), 0.15f);
            yield return PushAgainst(new Vector3(CurbX - 6f, 8f, -7.5f), 0.6f, jump: true);
            Assert.Less(Motor.FeetPosition.x, CurbX - 0.3f, "the player hops it");
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator PlayerDropsFirst_E01Offline_ReturnDoorLeadsBackToU_BoxStillThere()
        {
            yield return LoadAndSettle();
            MovableBody box = Body("Box_01");
            Vector3 boxStart = box.transform.position;
            Assert.AreEqual("Room_U", box.Room.RoomId);
            Assert.IsFalse(G.IsPowered("Socket_E_01"));
            // Over the curb (the box cannot follow) and onto the hatch in U's west half.
            yield return HopTheCurb();
            yield return WalkTo(new Vector3(11f, 8f, -7.5f), 0.15f);
            int count = Traversal.TraversalCount;
            yield return WalkThrough(new Vector3(9f, 8f, -7.5f), count + 1, 10f);
            yield return WaitUntil(() => !Traversal.IsTransitioning && Motor.IsGrounded, 4f);
            Assert.AreEqual("Room_E", RoomName, "dropped through U_h1 into E");
            // The hatch is above Tray_E, so the player lands on Plate_E and holds it down; stepping off releases it.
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
