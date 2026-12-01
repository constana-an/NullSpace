using System.Collections;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using A = NullSpace.Puzzles.SandboxSnowInnShojiAutoplay;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Ch6 P2 §7 warm-lit shoji on <c>Sandbox_SnowInn_Shoji_01</c> (contract §7.2 / §7.7): the main solution by keys,
    /// the wrong stand (a box, no door), outlines following a moved box, carrying through a seamless door, ROTATE with
    /// the lantern in hand and on a stand, a re-orienting (Transitioning) crossing in hand, floor drop and its refusals,
    /// refused pushes, Reset, Undo, checkpoint data, and the window gaze keeping its old behaviour (source = Window).
    /// World: A 8×4×8 at the origin (lantern (−1.5, 0, −2), stands E (2.9, 0, −2.4) / N (−1.6, 0, 2.9)), B east (red
    /// B_01 behind the east shoji), C north (box C_1 behind the north shoji), R an 8 m cube at x −20 (axis Z, stand R_1).
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SandboxSnowInnShojiPlayTests : LevelRobotFixture
    {
        protected override string SceneName => A.Id;

        static ShojiSystem S => ShojiSystem.Find();
        static IShojiPresenterStats Looks => S.Presenter as IShojiPresenterStats;
        static Transform LampT => S.LampView(A.Lamp).transform;
        static readonly Vector3 RCenter = new Vector3(-20f, 0f, 0f), RStand = new Vector3(-22f, 0f, 2f),
            NearRStand = new Vector3(-21.2f, 0f, 1.2f), InA = new Vector3(-2.5f, 0f, 0f), IntoR = new Vector3(-17f, 0f, 0f),
            BeforeA02 = new Vector3(-3.2f, 0f, 0f), BeyondA02 = new Vector3(-6f, 0f, 0f);

        IEnumerator Begin()
        {
            yield return LoadAndSettle();
            Assert.IsNotNull(S, "Shoji system in the scene");
            Assert.IsNotNull(Looks, "greybox presenter");
            Assert.IsFalse(S.Carrying);
            Assert.AreEqual(LampPlace.Floor, S.Location(A.Lamp).Place);
            Assert.IsFalse(S.IsLit(A.ShojiEast));
            Assert.IsFalse(G.Socket(A.Target).IsDiscovered, "B_01 cannot be seen at the start");
        }

        /// <summary>The sandbox is registered SnowInn_v1: its shoji must be the art line's presenter, never a silent
        /// fall-back to the greybox one.</summary>
        [UnityTest]
        public IEnumerator Presenter_IsSnowInn_NotGreybox()
        {
            yield return Begin();
            Assert.IsNotInstanceOf<GreyboxShojiPresenter>(S.Presenter);
            Assert.IsInstanceOf<NullSpace.Rendering.SnowInnShojiPresenter>(S.Presenter);
        }

        /// <summary>Walk to <paramref name="from"/>, crosshair on <paramref name="aim"/>, press E.</summary>
        IEnumerator UseByKey(Vector3 from, Vector3 aim)
        {
            yield return WalkTo(from, 0.25f, 10f);
            yield return AimAt(aim);
            yield return Tap(m_Keyboard.eKey);
            yield return null;
        }

        IEnumerator PickUpLamp()
        {
            yield return UseByKey(A.NearLamp, A.LampBody(A.LampFloor));
            Assert.IsTrue(S.Carrying, "E on the lantern picks it up");
            Assert.AreEqual(Camera.transform, LampT.parent, "held in front of the camera");
            Assert.IsFalse(LampT.GetComponent<Collider>().enabled, "no collider while held");
            Assert.IsTrue(MovableBody.PlayerPushBlocked);
            Camera.SetPitch(0f);
        }

        IEnumerator SetOnEast()
        {
            yield return UseByKey(A.NearStandE, A.StandTop(A.StandE));
            Assert.AreEqual(LampLocation.OnSocket(A.StandEast), S.Location(A.Lamp), "E on the empty stand sets it there");
            Assert.IsFalse(S.Carrying);
            Assert.IsFalse(MovableBody.PlayerPushBlocked);
            Camera.SetPitch(0f);
        }

        [UnityTest]
        public IEnumerator MainSolution_ByKeys_LampOnEastStand_FrameOnPaper_Discover_Connect_Exit()
        {
            yield return Begin();
            yield return PickUpLamp();
            yield return SetOnEast();
            Assert.IsTrue(S.IsLit(A.ShojiEast));
            Assert.IsFalse(S.IsLit(A.ShojiNorth));
            ShojiOutline door = S.Outlines(A.ShojiEast).Single(o => o.TargetId == A.Target);
            Assert.AreEqual(ShojiOutlineKind.Door, door.Kind);
            Assert.AreEqual(2.2f, door.Rect.width, 0.02f, "the 2.2 m opening, seen face-on");
            Assert.AreEqual(1.125f, door.Distance, 0.02f, "B_01's frame (wall centre plane x 5.125) is 1.125 m behind the paper (x 4)");
            Assert.IsFalse(S.Outlines(A.ShojiEast).Any(o => o.Kind == ShojiOutlineKind.Box), "no box behind the east shoji");
            Assert.Greater(Looks.InkCount(A.ShojiEast), 0, "the frame is drawn");

            yield return WalkTo(A.ViewEast, 0.3f);
            yield return AimAt(A.DoorOnEastPaper);
            yield return WaitUntil(() => G.Socket(A.Target).IsDiscovered, 2f);
            Assert.IsTrue(G.Socket(A.Target).IsDiscovered, "looking at the frame on the paper discovers B_01");
            Assert.AreEqual(DiscoverySource.Shoji, Graph.SourceOf(A.Target));
            Assert.AreEqual(1, S.ShojiDiscoveries);
            Assert.AreEqual(1, Looks.DiscoverFlashes);
            Assert.AreEqual(UiText.Get("toast.discovered", RoomGraphManager.ShortName(A.Target)), Hud.ToastText);
            Camera.SetPitch(0f);

            yield return ConnectByInput(A.Source, A.Target);
            yield return WalkTo(A.BeforeA01, 0.3f);
            yield return WalkThrough(A.BeyondA01, Traversal.TraversalCount + 1, 10f);
            Assert.AreEqual("Room_B", RoomName);
            yield return WalkOntoGoal();
        }

        [UnityTest]
        public IEnumerator WrongStand_ShowsTheBoxNotADoor_NoDiscovery_AndOutlineFollowsTheBox()
        {
            yield return Begin();
            yield return PickUpLamp();
            yield return UseByKey(A.NearStandN, A.StandTop(A.StandN));
            Assert.AreEqual(LampLocation.OnSocket(A.StandNorth), S.Location(A.Lamp));
            Assert.IsTrue(S.IsLit(A.ShojiNorth));
            Assert.IsFalse(S.IsLit(A.ShojiEast));
            Assert.AreEqual(1, S.Outlines(A.ShojiNorth).Count, "only the box");
            ShojiOutline box = S.Outlines(A.ShojiNorth)[0];
            Assert.AreEqual(ShojiOutlineKind.Box, box.Kind);
            Assert.AreEqual(A.BoxBehind, box.TargetId);

            yield return WalkTo(A.ViewNorth, 0.3f);
            yield return AimAt(A.BoxOnNorthPaper);
            yield return WaitSeconds(1f);
            Assert.AreEqual(0, S.ShojiDiscoveries, "a box outline discovers nothing");
            Assert.IsFalse(G.Socket(A.Target).IsDiscovered);
            Camera.SetPitch(0f);

            // live: the box moves → the silhouette moves with it (the north paper's right is +X seen from inside)
            MovableBody boxBody = MovableBody.All.First(b => b.Id == A.BoxBehind);
            float before = box.Rect.center.x;
            boxBody.transform.position += Vector3.right * 1f;
            Physics.SyncTransforms();
            yield return null;
            yield return null;
            ShojiOutline moved = S.Outlines(A.ShojiNorth).Single(o => o.TargetId == A.BoxBehind);
            Assert.AreEqual(before + 1f, moved.Rect.center.x, 0.05f, "the outline follows the box");

            // CONNECT from A_01 does not offer B_01
            yield return AimAt(Graph.FrameOf(A.Source).Center);
            yield return Tap(m_Keyboard.cKey);
            yield return Tap(m_Keyboard.rKey);
            Assert.IsFalse(Connect.Targets.Contains(A.Target), "B_01 is not a target");
            yield return Tap(m_Keyboard.cKey);
        }

        [UnityTest]
        public IEnumerator TakingTheLampAway_DarkensThePaper()
        {
            yield return Begin();
            yield return PickUpLamp();
            yield return SetOnEast();
            Assert.IsTrue(S.IsLit(A.ShojiEast));
            yield return AimAt(A.LampBody(A.StandE + Vector3.up * LampSocket.TopHeight));
            yield return Tap(m_Keyboard.eKey);
            Assert.IsTrue(S.Carrying, "picked up from the stand");
            Assert.IsFalse(S.IsLit(A.ShojiEast));
            Assert.AreEqual(0, S.Outlines(A.ShojiEast).Count);
            Assert.AreEqual(0, Looks.InkCount(A.ShojiEast));
        }

        [UnityTest]
        public IEnumerator HandsFull_PushRefused_WithOneHint_ThenPushWorksAfterPuttingDown()
        {
            yield return Begin();
            yield return PickUpLamp();
            MovableBody box = MovableBody.All.First(b => b.Id == A.BoxHere);
            Vector3 start = box.transform.position;
            yield return WalkTo(new Vector3(-2f, 0f, 0.2f), 0.25f);
            yield return PushAgainst(new Vector3(-2f, 0f, 5f), 1.5f, jump: false);
            Assert.Less((box.transform.position - start).magnitude, 0.01f, "the box does not move");
            Assert.Greater(S.PushRefusals, 0);
            Assert.AreEqual(UiText.Get("toast.lampNoPush"), Hud.ToastText, "one hint");

            // put it down on the floor behind (aim at the floor 1.2 m south) and push again
            yield return AimAt(new Vector3(-2f, 0f, -1.2f));
            yield return Tap(m_Keyboard.eKey);
            Assert.IsFalse(S.Carrying, "dropped");
            Assert.AreEqual(LampPlace.Floor, S.Location(A.Lamp).Place);
            yield return PushAgainst(new Vector3(-2f, 0f, 5f), 1.0f, jump: false);
            Assert.Greater(box.transform.position.z - start.z, 0.3f, "empty-handed the push works again");
        }

        [UnityTest]
        public IEnumerator FloorDrop_AtCrosshair_AndRefusals()
        {
            yield return Begin();
            yield return PickUpLamp();
            yield return WalkTo(new Vector3(0f, 0f, -1f), 0.25f);
            // at the wall: nothing offered, E says why
            yield return AimAt(new Vector3(0f, 1.6f, -4f));
            Interaction().RefreshTarget();
            Assert.IsNull(Interaction().CurrentTarget, "no prompt on a wall");
            yield return Tap(m_Keyboard.eKey);
            Assert.IsTrue(S.Carrying);
            Assert.AreEqual(LampPlaceRejection.NoFloor, S.LastRejection);
            Assert.AreEqual(UiText.Get("toast.lampNoRoom"), Hud.ToastText);
            // on the floor 1.4 m ahead: offered and put there
            yield return AimAt(new Vector3(0f, 0f, -2.4f));
            Interaction().RefreshTarget();
            Assert.AreEqual(UiText.Get("verb.lampPutDown"), Interaction().CurrentTarget?.Verb);
            yield return Tap(m_Keyboard.eKey);
            LampLocation at = S.Location(A.Lamp);
            Assert.AreEqual(LampPlace.Floor, at.Place);
            Assert.AreEqual("Room_A", at.RoomId);
            Assert.AreEqual(-2.4f, at.Position.z, 0.1f);
            Assert.IsTrue(LampT.GetComponent<Collider>().enabled);
            Assert.AreEqual(0f, LampT.position.y, 0.02f, "on the floor");
        }

        InteractionController Interaction() => Motor.GetComponent<InteractionController>();

        [UnityTest]
        public IEnumerator CarryThroughSeamlessDoor_RotateInHand_DropThroughHatch_Transitioning()
        {
            yield return Begin();
            yield return PickUpLamp();
            yield return WalkTo(BeforeA02, 0.3f);
            yield return WalkThrough(BeyondA02, Traversal.TraversalCount + 1);
            Assert.AreEqual("Room_R", RoomName);
            Assert.IsTrue(Traversal.LastTraversalSeamless);
            Assert.IsTrue(S.Carrying, "still in hand after a seamless door");
            Assert.AreEqual(Camera.transform, LampT.parent);

            // no floor drop in a rotatable room
            yield return WalkTo(RCenter, 0.3f);
            yield return AimAt(RCenter + new Vector3(-1.5f, 0f, 0f));
            yield return Tap(m_Keyboard.eKey);
            Assert.IsTrue(S.Carrying);
            Assert.AreEqual(LampPlaceRejection.RotatableRoom, S.LastRejection);
            Camera.SetPitch(0f);

            yield return RotateByInput(-1);
            Assert.IsTrue(S.Carrying, "ROTATE with the lantern in hand");
            Assert.AreEqual(Camera.transform, LampT.parent);

            // R_01 (east wall) is now a floor hatch at x ≈ −22.9: walk onto it, fall through, come out of A_02's wall door
            int before = Traversal.TraversalCount;
            yield return WalkThrough(new Vector3(-23.5f, 0f, 0f), before + 1, 10f);
            yield return WaitUntil(() => !Traversal.IsTransitioning, 2f);
            Assert.IsFalse(Traversal.LastTraversalSeamless, "a re-orienting (Transitioning) crossing");
            Assert.AreEqual("Room_A", RoomName);
            Assert.IsTrue(S.Carrying, "still in hand after Transitioning");
            Assert.AreEqual(Camera.transform, LampT.parent);
            Assert.Less(Vector3.Distance(LampT.position, Camera.transform.TransformPoint(ShojiSystem.HeldOffset)), 0.01f);
        }

        [UnityTest]
        public IEnumerator LampOnStand_TurnsWithTheShell()
        {
            yield return Begin();
            yield return PickUpLamp();
            yield return WalkTo(BeforeA02, 0.3f);
            yield return WalkThrough(BeyondA02, Traversal.TraversalCount + 1);
            yield return UseByKey(NearRStand, A.StandTop(RStand));
            Assert.AreEqual(LampLocation.OnSocket(A.StandRotating), S.Location(A.Lamp));
            Vector3 lampLocal = Graph.Rooms.First(r => r.RoomId == "Room_R").transform.InverseTransformPoint(LampT.position);
            yield return WalkTo(RCenter, 0.3f);
            yield return RotateByInput(-1);
            Transform room = Graph.Rooms.First(r => r.RoomId == "Room_R").transform;
            Assert.AreEqual(S.SocketView(A.StandRotating).transform, LampT.parent, "still on its stand");
            Assert.Less(Vector3.Distance(room.TransformPoint(lampLocal), LampT.position), 0.01f, "moved with the shell");
            Assert.Greater(LampT.position.y, 3f, "the stand is on a wall now");
        }

        [UnityTest]
        public IEnumerator Reset_LampHome_PaperDark_DiscoveryUndone()
        {
            yield return Begin();
            yield return PickUpLamp();
            yield return SetOnEast();
            yield return WalkTo(A.ViewEast, 0.3f);
            yield return AimAt(A.DoorOnEastPaper);
            yield return WaitUntil(() => G.Socket(A.Target).IsDiscovered, 2f);
            Camera.SetPitch(0f);
            yield return ResetByKey();
            Assert.AreEqual(LampPlace.Floor, S.Location(A.Lamp).Place);
            Assert.AreEqual(-1.5f, LampT.position.x, 0.01f);
            Assert.IsFalse(S.IsLit(A.ShojiEast));
            Assert.IsFalse(G.Socket(A.Target).IsDiscovered, "Reset forgets the discovery");
            Assert.IsNull(Graph.SourceOf(A.Target));
            // and from in hand too
            yield return PickUpLamp();
            yield return ResetByKey();
            Assert.IsFalse(S.Carrying);
            Assert.IsFalse(MovableBody.PlayerPushBlocked);
        }

        [UnityTest]
        public IEnumerator Undo_PickUpAndSetOn_AreRestorePoints_NotMoves()
        {
            yield return Begin();
            yield return PickUpLamp();
            Assert.AreEqual(1, Puzzle.UndoDepth);
            yield return SetOnEast();
            Assert.AreEqual(2, Puzzle.UndoDepth);
            Assert.AreEqual(0, Puzzle.Moves, "not counted moves");

            int undos = Puzzle.UndoCount;
            Puzzle.RequestUndo();
            yield return WaitUntil(() => Puzzle.UndoCount > undos && Puzzle.State == PuzzleState.Playing, 3f);
            Assert.IsTrue(S.Carrying, "undo the set-on: back in hand");
            Assert.IsFalse(S.IsLit(A.ShojiEast));
            Assert.AreEqual(Camera.transform, LampT.parent);

            undos = Puzzle.UndoCount;
            Puzzle.RequestUndo();
            yield return WaitUntil(() => Puzzle.UndoCount > undos && Puzzle.State == PuzzleState.Playing, 3f);
            Assert.IsFalse(S.Carrying, "undo the pick-up: back on the floor");
            Assert.AreEqual(LampPlace.Floor, S.Location(A.Lamp).Place);
            Assert.AreEqual(-2f, LampT.position.z, 0.01f);
        }

        [UnityTest]
        public IEnumerator CheckpointData_RoundTrip_InHandAndOnStand()
        {
            yield return Begin();
            yield return PickUpLamp();
            var snap = new WorldSnapshot();
            snap.RecordLamps(S.CaptureSaved());
            string json = JsonUtility.ToJson(snap);
            S.ResetAll();
            Assert.IsFalse(S.Carrying);
            S.ApplySaved(JsonUtility.FromJson<WorldSnapshot>(json).lamps);
            Assert.IsTrue(S.Carrying, "a save written with the lantern in hand loads it in hand");
            Assert.AreEqual(Camera.transform, LampT.parent);

            yield return SetOnEast();
            snap.RecordLamps(S.CaptureSaved());
            json = JsonUtility.ToJson(snap);
            S.ResetAll();
            S.ApplySaved(JsonUtility.FromJson<WorldSnapshot>(json).lamps);
            Assert.AreEqual(LampLocation.OnSocket(A.StandEast), S.Location(A.Lamp));
            Assert.IsTrue(S.IsLit(A.ShojiEast));

            S.ApplySaved(null); // an older file: no lamps field
            Assert.AreEqual(LampPlace.Floor, S.Location(A.Lamp).Place);
        }

        [UnityTest]
        public IEnumerator WindowGaze_Unchanged_SourceIsWindow_NoShojiNote()
        {
            yield return SceneManager.LoadSceneAsync("Level_03_Connection", LoadSceneMode.Single);
            yield return WaitSeconds(0.3f);
            Assert.IsNull(ShojiSystem.Find(), "no shoji system in older levels");
            yield return WalkTo(new Vector3(1.5f, 0f, 0f));
            yield return Discover("Socket_L_01");
            Assert.AreEqual(DiscoverySource.Window, Graph.SourceOf("Socket_L_01"));
            yield return Tap(m_Keyboard.tabKey);
            yield return null;
            StringAssert.Contains(RoomGraphManager.ShortName("Socket_L_01"), Scanner.Text, "listed as before");
            StringAssert.DoesNotContain("(" + UiText.Get("scanner.source.shoji") + ")", Scanner.Text);
        }

        [UnityTest]
        public IEnumerator Autoplay_MainSolution_Passes()
        {
            yield return LoadAndSettle();
            AutoplayRunner run = LevelAutoplays.Create(A.Id);
            Assert.IsNotNull(run);
            yield return WaitUntil(() => run.Passed.HasValue, 90f);
            Assert.IsTrue(run.Passed == true, run.FailReason);
        }
    }
}
