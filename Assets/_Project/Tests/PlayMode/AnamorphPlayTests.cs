using System.Collections;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Ch5 P2b: <c>Sandbox_Anamorph_02</c> driven by real input. HUB: the concealed east door is painted across a pillar,
    /// a beam, a stub and the wall — off-angle nothing happens, from the ring it becomes a door → DOOR → GAP: a plank
    /// bridge over Pit_1 from the near bank, a timed bridge over Pit_2 from the island (it collapses behind the player)
    /// → ROT: the ceiling hatch is drawn for pose 1 only (dim in pose 0), rotate, reveal, climb through → RX: the red
    /// east door cannot be CONNECTed while concealed; reveal it, CONNECT to END's red door → EXIT.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class AnamorphPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Sandbox_Anamorph_02";

        UiLanguage m_Language;

        public override void Setup()
        {
            base.Setup();
            m_Language = UiText.Language;
            UiText.Language = UiLanguage.English;
        }

        public override void TearDown()
        {
            UiText.Language = m_Language;
            base.TearDown();
        }

        static AnamorphSystem System => AnamorphSystem.Find();
        static AnamorphFigure Figure(string id) => System.Figure(id);
        static RoomShell Shell(string room) => Object.FindObjectsByType<RoomShell>(FindObjectsSortMode.None).First(s => s.RoomId == room);
        static Vector3 Ground(AnamorphFigure f) => f.Eye - Vector3.up * 1.65f;
        static Vector3 Door(string socket) => Graph.FrameOf(socket).Center;

        /// <summary>Walks to the ring, looks along the figure's view and waits for it to become real.</summary>
        IEnumerator Align(string id, bool expectReal = true)
        {
            AnamorphFigure f = Figure(id);
            yield return WalkTo(Ground(f), tolerance: 0.12f);
            yield return AimAt(f.LookPoint);
            yield return WaitUntil(() => f.IsReal, expectReal ? 2f : 1.2f);
            Assert.AreEqual(expectReal, f.IsReal, $"{id} real (distance {f.LastDistance:0.00} m, angle {f.LastAngle:0.0}°)");
        }

        IEnumerator TeleportTo(Vector3 feet, float yaw = 0f)
        {
            Motor.Teleport(feet, Quaternion.Euler(0f, yaw, 0f));
            yield return WaitSeconds(0.4f);
        }

        [UnityTest]
        public IEnumerator MainRoute_RevealsEveryFigure_AndReachesExit()
        {
            yield return LoadAndSettle();
            Assert.IsNotNull(System, "the Anamorph system is generated");
            Assert.AreEqual(5, System.Figures.Count);
            Assert.IsTrue(G.IsConcealed("Socket_H_02"));
            Assert.IsFalse(G.IsTraversable("Socket_H_02"));

            // Off-angle: in the ring but looking 40° away, and in view but 1 m off the ring — nothing.
            AnamorphFigure door = Figure("F_DOOR");
            yield return WalkTo(Ground(door) + new Vector3(0f, 0f, -1f), tolerance: 0.15f);
            yield return AimAt(door.LookPoint);
            yield return WaitSeconds(1.2f);
            Assert.IsFalse(door.IsReal, "1 m off the ring");
            yield return WalkTo(Ground(door), tolerance: 0.12f);
            yield return AimAt(door.Eye + Quaternion.Euler(0f, 40f, 0f) * door.ViewForward * 4f);
            yield return WaitSeconds(1.2f);
            Assert.IsFalse(door.IsReal, "40° off the view");
            Assert.Less(door.Brightness, 0.9f);

            yield return Align("F_DOOR");
            Assert.IsFalse(G.IsConcealed("Socket_H_02"));
            StringAssert.Contains("[Playtest] anamorph level=Sandbox_Anamorph_02 id=F_DOOR real", Log.LastLine);
            yield return WalkTo(Vector3.zero); // around the pillar and the stub the door is painted across
            yield return WalkTo(new Vector3(3.5f, 0f, 0f));
            yield return WalkThrough(Door("Socket_H_02"), 1);
            Assert.AreEqual("Room_DOOR", RoomName);
            yield return WalkThrough(Door("Socket_D_02"), 2);
            Assert.AreEqual("Room_GAP", RoomName);

            // GAP: permanent bridge, then the timed one (cross it before it lapses; it collapses behind).
            yield return Align("F_BRIDGE");
            Assert.IsTrue(Figure("F_BRIDGE").Bridge.activeSelf);
            yield return WalkTo(new Vector3(14f, 0f, 15.5f), timeout: 10f);
            AnamorphFigure timed = Figure("F_TIMED");
            yield return Align("F_TIMED");
            yield return WalkTo(new Vector3(14f, 0f, 24.5f), timeout: 10f);
            Assert.Greater(Motor.FeetPosition.z, 23f, "crossed the timed bridge onto the far bank");
            yield return WaitUntil(() => !timed.IsReal, 4f);
            Assert.IsFalse(timed.IsReal, "the timed bridge lapsed");
            Assert.IsFalse(timed.Bridge.activeSelf);
            StringAssert.Contains("id=F_TIMED gone", Log.LastLine);
            Assert.IsTrue(Figure("F_BRIDGE").IsReal, "the permanent bridge stays");

            // ROT: the hatch figure is pose-bound — dim and never real in pose 0.
            yield return WalkThrough(Door("Socket_G_02"), 3);
            Assert.AreEqual("Room_ROT", RoomName);
            AnamorphFigure rot = Figure("F_ROT");
            yield return Align("F_ROT", expectReal: false);
            Assert.IsFalse(rot.PoseMatches);
            Assert.LessOrEqual(rot.Brightness, 0.25f + 1e-3f, "wrong pose: capped at 25 %");
            yield return RotateByInput(+1);
            Assert.AreEqual(1, Shell("Room_ROT").Pose.Index, "pose 1 after one turn");
            yield return Align("F_ROT");
            Assert.IsFalse(G.IsConcealed("Socket_R_02"));
            yield return WalkThrough(Door("Socket_R_02"), 4);
            Assert.AreEqual("Room_RX", RoomName);

            // RX: the red door is a wall until revealed — CONNECT cannot pick it.
            yield return AimAt(Door("Socket_X_02"));
            yield return Tap(m_Keyboard.cKey);
            Assert.AreEqual(ConnectMode.SelectSource, Connect.Mode);
            Assert.IsNull(Connect.AimedSocket, "a concealed door is not aimable");
            Assert.AreEqual(ConnectRejection.Concealed, G.CheckConnect("Socket_X_02", "Socket_E_01"));
            yield return Tap(m_Keyboard.cKey);
            Assert.AreEqual(ConnectMode.Idle, Connect.Mode);

            yield return Align("F_RED");
            yield return WaitUntil(() => G.Socket("Socket_X_02").IsDiscovered, 1f);
            yield return ConnectByInput("Socket_X_02", "Socket_E_01");
            yield return WalkThrough(Door("Socket_X_02"), 5);
            Assert.AreEqual("Room_END", RoomName);
            yield return WalkOntoGoal();
        }

        [UnityTest]
        public IEnumerator TimedBridge_CollapsesUnderThePlayer_PitReturnsToIsland()
        {
            yield return LoadAndSettle();
            Figure("F_BRIDGE").SetRealImmediate(true); // the near-bank bridge is not under test here
            yield return TeleportTo(new Vector3(14f, 0f, 16f));
            AnamorphFigure timed = Figure("F_TIMED");
            yield return Align("F_TIMED");
            yield return WalkTo(new Vector3(14f, 0f, 20.5f), tolerance: 0.3f);
            Camera.SetPitch(0f);
            FaceToward(new Vector3(30f, 0f, 20.5f)); // look away and stand still on the plank
            yield return WaitUntil(() => !timed.IsReal, 4f);
            Assert.IsFalse(timed.IsReal, "the linger ran out");
            yield return WaitUntil(() => Log.LastLine.Contains("pit_fall"), 3f);
            StringAssert.Contains("pit=Pit_2", Log.LastLine);
            yield return WaitSeconds(0.5f);
            Vector3 feet = Motor.FeetPosition;
            Assert.That(feet.z, Is.InRange(14f, 18f), $"back on the island (at {feet})");
            Assert.AreEqual(0f, feet.y, 0.1f);
            Assert.IsTrue(Motor.IsGrounded);
        }

        [UnityTest]
        public IEnumerator TimedDoor_NeverClosesOnThePlayer()
        {
            yield return LoadAndSettle();
            AnamorphFigure door = Figure("F_DOOR");
            door.Timed = true; // test hook: same door, timed rules
            yield return Align("F_DOOR");

            // Standing in the doorway, looking away: past the linger, it stays (protected). (Teleported: the walk round the
            // pillar takes longer than the linger.)
            Vector3 opening = Door("Socket_H_02");
            yield return TeleportTo(new Vector3(opening.x - 0.4f, 0f, opening.z), 90f);
            Assert.IsTrue(door.IsReal);
            yield return WaitSeconds(3.5f);
            Assert.IsTrue(door.IsReal, "never closes on the player");
            Assert.Greater(door.ProtectedCount, 0);

            // In the room behind it: still open.
            yield return WalkThrough(new Vector3(16f, 0f, 0f), 1);
            Assert.AreEqual("Room_DOOR", RoomName);
            yield return WaitSeconds(3.5f);
            Assert.IsTrue(door.IsReal, "never closes while the player is behind it");

            // Back in the hub, well away from the door: it lapses and the wall returns.
            yield return WalkThrough(new Vector3(-3f, 0f, 0f), 2);
            yield return WalkTo(new Vector3(-3f, 0f, 2f));
            yield return WaitUntil(() => !door.IsReal, 4f);
            Assert.IsFalse(door.IsReal);
            Assert.IsTrue(G.IsConcealed("Socket_H_02"));
            Assert.AreEqual("Room_HUB", RoomName);
        }

        [UnityTest]
        public IEnumerator Reset_RestoresConcealment_Scanner_HidesConcealedDoors()
        {
            yield return LoadAndSettle();
            string name = DoorLabels.DisplayNames(System.Layout)["Socket_H_02"];
            Scanner.Toggle();
            yield return null;
            StringAssert.DoesNotContain(name, Scanner.Text, "a concealed door is not listed");
            Scanner.Toggle();

            yield return Align("F_DOOR");
            Scanner.Toggle();
            yield return WaitSeconds(0.1f);
            StringAssert.Contains(name, Scanner.Text, "listed once revealed");
            Scanner.Toggle();
            GameObject panel = Shell("Room_HUB").transform.Find("Collision/ConcealPanel_Socket_H_02").gameObject;
            Assert.IsFalse(panel.activeInHierarchy, "the wall infill is gone");

            yield return ResetByKey();
            Assert.IsFalse(Figure("F_DOOR").IsReal);
            Assert.IsTrue(G.IsConcealed("Socket_H_02"));
            Assert.IsFalse(G.IsTraversable("Socket_H_02"));
            Assert.IsTrue(panel.activeInHierarchy, "the wall infill is back");
            Assert.AreEqual(0, System.RevealedIds.Count);
        }

        [UnityTest]
        public IEnumerator Undo_KeepsTheReveal_Checkpoint_SavesPermanentFiguresOnly()
        {
            yield return LoadAndSettle();
            yield return TeleportTo(new Vector3(-20f, 0f, -2.5f));
            Assert.AreEqual("Room_ROT", RoomName);
            yield return RotateByInput(+1);
            Assert.AreEqual(1, Shell("Room_ROT").Pose.Index);
            yield return Align("F_ROT");

            yield return Tap(m_Keyboard.zKey);
            yield return WaitUntil(() => Puzzle.UndoCount > 0 && Puzzle.State == PuzzleState.Playing && !Puzzle.ResetPending, 3f);
            Assert.AreEqual(1, Puzzle.UndoCount, "the rotation was undone");
            Assert.AreEqual(0, Shell("Room_ROT").Pose.Index);
            Assert.IsTrue(Figure("F_ROT").IsReal, "revealing is not an undoable step");
            Assert.IsFalse(G.IsConcealed("Socket_R_02"));

            // Checkpoint data: permanent figures only; applying it restores figures and graph.
            Figure("F_TIMED").SetRealImmediate(true);
            CollectionAssert.AreEqual(new[] { "F_ROT" }, System.CaptureRealFigures());
            System.ResetAll();
            Assert.IsTrue(G.IsConcealed("Socket_R_02"));
            Assert.IsFalse(Figure("F_TIMED").IsReal);
            System.ApplyRealFigures(new[] { "F_ROT" });
            Assert.IsTrue(Figure("F_ROT").IsReal);
            Assert.IsFalse(G.IsConcealed("Socket_R_02"));
            Assert.IsTrue(G.IsConcealed("Socket_H_02"));
        }
    }
}
