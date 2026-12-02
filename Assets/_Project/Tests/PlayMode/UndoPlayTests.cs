using System.Collections;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace NullSpace.Tests.PlayMode
{
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class UndoPlayTests : LevelRobotFixture
    {
        string m_Scene = "Sandbox_Rotation_01";
        protected override string SceneName => m_Scene;
        static PlayerInputController Input => Motor.GetComponent<PlayerInputController>();

        public override void TearDown()
        {
            TestRunClock.Restore();
            base.TearDown();
        }

        IEnumerator Load(string scene = "Sandbox_Rotation_01")
        {
            m_Scene = scene;
            yield return LoadAndSettle();
        }

        static IEnumerator Turn(int direction = 1)
        {
            Assert.IsTrue(Rotation.RotateNow(direction), "rotation accepted");
            yield return WaitUntil(() => Rotation.Mode == RotateMode.Idle, 3f);
            Assert.AreEqual(RotateMode.Idle, Rotation.Mode);
        }

        static IEnumerator Undo()
        {
            int before = Puzzle.UndoCount;
            Puzzle.RequestUndo();
            yield return WaitUntil(() => Puzzle.UndoCount == before + 1 && Puzzle.State == PuzzleState.Playing, 3f);
            Assert.AreEqual(before + 1, Puzzle.UndoCount);
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State);
        }

        static void Near(Vector3 expected, Vector3 actual, string message) =>
            Assert.Less(Vector3.Distance(expected, actual), 0.025f, message);

        [UnityTest]
        public IEnumerator RotateUndoRestoresShellPlayerGravityPitchAndCounters_WhileTimeContinues()
        {
            yield return Load();
            RoomShell room = Graph.Rooms[0];
            Vector3 shell = room.transform.position, player = Motor.transform.position;
            Quaternion shellRotation = room.transform.rotation;
            Motor.Place(player, Quaternion.Euler(0f, 37f, 0f), Vector3.zero);
            Quaternion playerRotation = Motor.transform.rotation;
            Camera.SetPitch(19f);
            yield return Turn();
            Assert.AreEqual(1, Puzzle.UndoDepth);
            Assert.AreEqual(1, Puzzle.Rotations);
            Motor.Place(player + Vector3.right, Quaternion.identity, Vector3.zero);
            Motor.GetComponent<PlayerGravity>().SetDown(Vector3.left);
            Camera.SetPitch(-23f);
            float seconds = Puzzle.ElapsedSeconds;
            int undone = 0;
            Puzzle.Undone += () =>
            {
                undone++;
                Assert.AreEqual(Vector3.zero, Motor.Velocity, "undo releases the player at rest");
                Near(player, Motor.transform.position, "player restored on black frame");
            };
            yield return Undo();
            Assert.AreEqual(1, undone);
            Near(shell, room.transform.position, "shell position");
            Assert.Less(Quaternion.Angle(shellRotation, room.transform.rotation), 0.01f);
            Near(player, Motor.transform.position, "player position");
            Assert.Less(Quaternion.Angle(playerRotation, Motor.transform.rotation), 0.01f);
            Assert.AreEqual(Vector3.down, Motor.GetComponent<PlayerGravity>().Down);
            Assert.AreEqual(19f, Camera.Pitch, 0.01f);
            Assert.IsTrue(Motor.IsGrounded, "ground re-probed after undo");
            Assert.AreEqual(0, Puzzle.Rotations);
            Assert.AreEqual(0, Puzzle.ResetCount);
            Assert.Greater(Puzzle.ElapsedSeconds - seconds, 0.35f, "both undo fades count toward elapsed time");
            Assert.AreEqual(UiText.Get("hud.undo.done"), Hud.ToastText);
            StringAssert.Contains("undo level=Sandbox_Rotation_01 depth=0 kind=rotate", Log.LastLine);
        }

        [UnityTest]
        public IEnumerator ConnectUndoRestoresBothOldPartnersSealedStateAndMembranes()
        {
            yield return Load("Sandbox_Connect_01");
            foreach (DoorSocketInfo socket in G.Sockets) G.Discover(socket.SocketId);
            Assert.IsTrue(Graph.TryConnect("Socket_A_01", "Socket_A_02").Succeeded);
            Assert.IsTrue(G.IsSealed("Socket_C_01"));
            Assert.IsTrue(G.IsSealed("Socket_D_02"));
            Assert.IsTrue(Graph.IsMembraneSolid("Socket_C_01"));
            Graph.SetForcedSolid("Socket_A_01", true);
            Assert.AreEqual(1, Puzzle.Connects);
            yield return Undo();
            Assert.AreEqual("Socket_C_01", G.PartnerOf("Socket_A_01"));
            Assert.AreEqual("Socket_D_02", G.PartnerOf("Socket_A_02"));
            Assert.AreEqual("Socket_A_01", G.PartnerOf("Socket_C_01"));
            Assert.AreEqual("Socket_A_02", G.PartnerOf("Socket_D_02"));
            Assert.IsTrue(G.IsSealed("Socket_C_02"));
            foreach (string id in new[] { "Socket_A_01", "Socket_A_02", "Socket_C_01", "Socket_D_02" })
                Assert.IsFalse(Graph.IsMembraneSolid(id), id + " membrane reopened");
            Assert.IsTrue(Graph.IsMembraneSolid("Socket_C_02"));
            Assert.AreEqual(0, Puzzle.Connects);
            Assert.AreEqual(0, Traversal.Arming.Disarmed.Count);
            StringAssert.Contains("kind=connect", Log.LastLine);
        }

        [UnityTest]
        public IEnumerator BoxFallsWhenItsSupportingRidgeRotates_UndoRestoresItsPoseAndRoom()
        {
            yield return Load("Sandbox_Objects_01");
            MovableBody box = Object.FindAnyObjectByType<MovableBody>();
            Motor.Teleport(new Vector3(-1.5f, 0f, 14.5f), Quaternion.identity);
            Traversal.ResetState();
            box.EnterStasis();
            box.transform.position = new Vector3(-2.5f, 1.1f, 13.5f); // on the 0.6 m ridge
            box.ExitStasis();
            Physics.SyncTransforms();
            yield return WaitSeconds(0.3f);
            Assert.IsTrue(box.IsGrounded);
            Vector3 before = box.transform.position;
            Quaternion orientation = box.transform.rotation;
            RoomShell room = box.Room;
            yield return Turn();
            yield return WaitSeconds(0.6f);
            Assert.Greater(before.y - box.transform.position.y, 0.5f, "box fell off the rotated ridge");
            yield return Undo();
            Near(before, box.transform.position, "box back on restored ridge");
            Assert.Less(Quaternion.Angle(orientation, box.transform.rotation), 0.01f);
            Assert.AreSame(room, box.Room);
            Assert.IsTrue(box.IsGrounded);
            Assert.IsFalse(box.InStasis);
            yield return WaitSeconds(0.3f);
            Near(before, box.transform.position, "restored box remains supported");
        }

        [UnityTest]
        public IEnumerator TwoActionsUndoInReverseOrder()
        {
            yield return Load();
            RoomShell room = Graph.Rooms[0];
            yield return Turn();
            Quaternion first = room.transform.rotation;
            yield return Turn();
            Assert.AreEqual(2, Puzzle.UndoDepth);
            yield return Undo();
            Assert.Less(Quaternion.Angle(first, room.transform.rotation), 0.01f);
            Assert.AreEqual(1, Puzzle.Rotations);
            Assert.AreEqual(1, Puzzle.UndoDepth);
            yield return Undo();
            Assert.AreEqual(0, room.QuarterTurns);
            Assert.AreEqual(0, Puzzle.Rotations);
            Assert.AreEqual(0, Puzzle.UndoDepth);
            Assert.AreEqual(2, Puzzle.UndoCount);
            Assert.IsFalse(Puzzle.CanUndo);
        }

        [UnityTest]
        public IEnumerator EmptyUndoRejectsWithToastCueAndLog_WithoutChangingState()
        {
            yield return Load();
            Vector3 before = Motor.transform.position;
            Puzzle.RequestUndo();
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State);
            Assert.IsFalse(Puzzle.ResetPending);
            Assert.AreEqual(0, Puzzle.UndoCount);
            Assert.AreEqual(0, Puzzle.UndoDepth);
            Assert.AreEqual(before, Motor.transform.position);
            Assert.AreEqual(UiText.Get("hud.undo.none"), Hud.ToastText);
            Assert.AreEqual(SpatialCue.Reject, Puzzle.FeedbackAudio.LastCue);
            Assert.AreEqual("[Playtest] undo rejected reason=empty", Log.LastLine);
        }

        // ---- Reset is undoable; the reset key must be held ----

        [UnityTest]
        public IEnumerator ShortPressesOfTheResetKey_DoNotReset_ShowTheHoldRingWhileDown()
        {
            yield return Load();
            yield return Turn();
            int resets = Puzzle.ResetCount;
            yield return Tap(m_Keyboard.backspaceKey); // a brush of the key
            yield return WaitSeconds(0.3f);
            Assert.AreEqual(resets, Puzzle.ResetCount, "a tap never resets");
            Assert.IsFalse(Puzzle.ResetPending);

            Press(m_Keyboard.backspaceKey); // held, but let go before ResetHoldSeconds
            yield return GameClock.WaitUnscaled(PlayerInputController.ResetHoldSeconds * 0.5f);
            Assert.Greater(Input.ResetHoldProgress, 0.3f, "the hold is filling");
            Assert.Less(Input.ResetHoldProgress, 1f);
            Assert.IsTrue(Hud.ResetHoldVisible, "ring + prompt while held");
            Assert.AreEqual(UiText.Get("hud.reset.hold", Input.BindingLabel("ResetPuzzle")), Hud.PromptText);
            Release(m_Keyboard.backspaceKey);
            yield return null;
            yield return null;
            Assert.AreEqual(0f, Input.ResetHoldProgress, "letting go empties the ring");
            Assert.IsFalse(Hud.ResetHoldVisible);
            yield return WaitSeconds(0.3f);
            Assert.AreEqual(resets, Puzzle.ResetCount, "a short hold never resets");
            Assert.AreEqual(1, Puzzle.Rotations, "the run is untouched");
            Assert.AreEqual(1, Graph.Rooms[0].QuarterTurns);
        }

        [UnityTest]
        public IEnumerator HoldingTheResetKey_Resets_OncePerPress()
        {
            yield return Load();
            yield return Turn();
            int resets = Puzzle.ResetCount;
            Press(m_Keyboard.backspaceKey);
            yield return WaitUntil(() => Puzzle.ResetCount > resets && Puzzle.State == PuzzleState.Playing,
                PlayerInputController.ResetHoldSeconds + 2f);
            Assert.AreEqual(resets + 1, Puzzle.ResetCount, "held long enough: reset");
            Assert.AreEqual(0, Graph.Rooms[0].QuarterTurns);
            yield return GameClock.WaitUnscaled(PlayerInputController.ResetHoldSeconds + 0.3f); // still held
            Assert.AreEqual(resets + 1, Puzzle.ResetCount, "one reset per press, however long it is held");
            Release(m_Keyboard.backspaceKey);
            yield return null;
            Assert.IsTrue(Puzzle.LastResetUndoable);
            Assert.AreEqual(UiText.Get("hud.reset.done", Input.BindingLabel("Undo")), Hud.ToastText, "the HUD says it can be undone");
        }

        [UnityTest]
        public IEnumerator ResetByKey_ThenUndo_RestoresTheWholeRun_AndKeepsTheOlderHistory()
        {
            yield return Load();
            RoomShell room = Graph.Rooms[0];
            yield return Turn();
            yield return Turn();
            Assert.AreEqual(2, Puzzle.UndoDepth);
            Vector3 player = Motor.transform.position + Motor.transform.right * 0.6f;
            Motor.Place(player, Quaternion.Euler(0f, 53f, 0f), Vector3.zero);
            Quaternion playerRotation = Motor.transform.rotation;
            Camera.SetPitch(14f);
            yield return WaitSeconds(0.2f);
            player = Motor.transform.position;
            Quaternion shellRotation = room.transform.rotation;
            int turns = room.QuarterTurns;
            float seconds = Puzzle.ElapsedSeconds;

            yield return ResetByKey();
            Assert.AreEqual(1, Puzzle.ResetCount);
            Assert.AreEqual(0, room.QuarterTurns, "reset put the room back");
            Assert.AreEqual(0, Puzzle.Rotations);
            Assert.AreEqual(3, Puzzle.UndoDepth, "the reset is one more Undo step; nothing was dropped");
            Assert.IsTrue(Puzzle.CanUndo);
            Assert.IsTrue(Puzzle.UndoWouldRevertReset);

            yield return Undo();
            Assert.AreEqual(turns, room.QuarterTurns, "undo of the reset: the room's pose");
            Assert.Less(Quaternion.Angle(shellRotation, room.transform.rotation), 0.01f);
            Near(player, Motor.transform.position, "player position");
            Assert.Less(Quaternion.Angle(playerRotation, Motor.transform.rotation), 0.01f);
            Assert.AreEqual(14f, Camera.Pitch, 0.01f);
            Assert.AreEqual(2, Puzzle.Rotations, "counters");
            Assert.GreaterOrEqual(Puzzle.ElapsedSeconds, seconds, "the time before the reset comes back");
            Assert.AreEqual("reset", Puzzle.LastUndoKind);
            Assert.AreEqual(UiText.Get("hud.undo.reset"), Hud.ToastText);
            StringAssert.Contains("kind=reset", Log.LastLine);
            Assert.AreEqual(2, Puzzle.UndoDepth, "the older history is still there");
            Assert.IsFalse(Puzzle.UndoWouldRevertReset);

            yield return Undo(); // the second rotation, from before the reset
            Assert.AreEqual(turns - 1, room.QuarterTurns);
            Assert.AreEqual(1, Puzzle.Rotations);
            Assert.AreEqual(1, Puzzle.UndoDepth);
        }

        [UnityTest]
        public IEnumerator PauseMenuReset_StaysOneClick_AndIsUndoable()
        {
            yield return Load();
            yield return Turn();
            GamePause.Pause();
            Menu.ChooseReset();
            Assert.IsFalse(GamePause.IsPaused);
            yield return WaitUntil(() => Puzzle.ResetCount == 1 && Puzzle.State == PuzzleState.Playing, 3f);
            Assert.AreEqual(0, Graph.Rooms[0].QuarterTurns);
            Assert.AreEqual(2, Puzzle.UndoDepth);
            GamePause.Pause();
            yield return null;
            Assert.AreEqual(UiText.Get("pause.undoReset"), Menu.PauseUndoText, "the undo button names what it brings back");
            Menu.ChooseUndo();
            yield return WaitUntil(() => Puzzle.UndoCount == 1 && Puzzle.State == PuzzleState.Playing, 3f);
            Assert.AreEqual(1, Graph.Rooms[0].QuarterTurns);
            Assert.AreEqual(1, Puzzle.Rotations);
        }

        [UnityTest]
        public IEnumerator ZRoutesThroughInputAndClearsMoveAndBufferedJump()
        {
            yield return Load();
            yield return Turn();
            Motor.MoveInput = Vector2.one;
            Motor.RequestJump();
            yield return Tap(m_Keyboard.zKey);
            Assert.AreEqual(Vector2.zero, Motor.MoveInput);
            Assert.IsFalse(Motor.JumpBuffered);
            yield return WaitUntil(() => Puzzle.UndoCount == 1 && Puzzle.State == PuzzleState.Playing, 3f);
            Assert.AreEqual(1, Puzzle.UndoCount);
            Assert.AreEqual(0, Graph.Rooms[0].QuarterTurns);
        }

        [UnityTest]
        public IEnumerator ZIsIgnoredInPreviewAndDuringRotation()
        {
            yield return Load();
            yield return Turn();
            Time.captureDeltaTime = 1f / 60f;
            Assert.IsTrue(Rotation.TryEnterPreview());
            yield return Tap(m_Keyboard.zKey);
            Assert.AreEqual(RotateMode.Preview, Rotation.Mode);
            Assert.AreEqual(0, Puzzle.UndoCount);
            Assert.IsFalse(Puzzle.ResetPending);
            Assert.IsTrue(Rotation.Confirm());
            yield return Tap(m_Keyboard.zKey);
            Assert.AreEqual(RotateMode.Rotating, Rotation.Mode);
            Assert.IsFalse(Puzzle.CanUndo);
            Assert.IsFalse(Puzzle.ResetPending, "blocked key is never queued for later");
            yield return WaitUntil(() => Rotation.Mode == RotateMode.Idle, 3f);
            Assert.AreEqual(0, Puzzle.UndoCount);
            Assert.AreEqual(2, Puzzle.UndoDepth);
        }

        [UnityTest]
        public IEnumerator ZIsIgnoredInConnectSelection()
        {
            yield return Load("Sandbox_Connect_01");
            Assert.IsTrue(Graph.TryConnect("Socket_A_01", "Socket_A_02").Succeeded);
            Assert.IsTrue(Connect.Enter());
            yield return Tap(m_Keyboard.zKey);
            Assert.AreNotEqual(ConnectMode.Idle, Connect.Mode);
            Assert.IsFalse(Puzzle.ResetPending);
            Assert.AreEqual(0, Puzzle.UndoCount);
            Assert.AreEqual(1, Puzzle.UndoDepth);
        }

        [UnityTest]
        public IEnumerator RolledBackRotationNeverEntersHistory()
        {
            yield return Load();
            Assert.IsTrue(Rotation.RotateNow(1));
            Rotation.enabled = false;
            yield return WaitSeconds(0.1f);
            Assert.AreEqual(0, Puzzle.UndoDepth);
            Assert.AreEqual(0, Puzzle.Rotations);
            Puzzle.RequestUndo();
            Assert.AreEqual(UiText.Get("hud.undo.none"), Hud.ToastText);
        }

        [UnityTest]
        public IEnumerator DirectUndoRequestWaitsForAnInFlightRotationToCommit()
        {
            yield return Load();
            Time.captureDeltaTime = 1f / 60f;
            Assert.IsTrue(Rotation.RotateNow(1));
            Puzzle.RequestUndo();
            Assert.IsTrue(Puzzle.ResetPending);
            yield return WaitUntil(() => Graph.Rooms[0].ActiveTransaction != null
                && Graph.Rooms[0].ActiveTransaction.Progress > 0.1f, 1f);
            Assert.AreEqual(RotateMode.Rotating, Rotation.Mode);
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State);
            Assert.AreEqual(0, Puzzle.UndoCount);
            yield return WaitUntil(() => Puzzle.UndoCount == 1 && Puzzle.State == PuzzleState.Playing, 3f);
            Assert.AreEqual(1, Puzzle.UndoCount);
            Assert.AreEqual(0, Graph.Rooms[0].QuarterTurns);
            Assert.IsFalse(Motor.InStasis);
        }

        [UnityTest]
        public IEnumerator ResetRequestedDuringRotation_KeepsTheRotationAndTheResetInTheHistory()
        {
            yield return Load();
            Assert.IsTrue(Rotation.RotateNow(1));
            Puzzle.RequestReset();
            yield return WaitUntil(() => Puzzle.ResetCount == 1 && Puzzle.State == PuzzleState.Playing, 3f);
            Assert.AreEqual(1, Puzzle.ResetCount);
            Assert.AreEqual(0, Graph.Rooms[0].QuarterTurns);
            Assert.AreEqual(2, Puzzle.UndoDepth, "the rotation that finished first, then the reset");
            yield return Undo();
            Assert.AreEqual(1, Graph.Rooms[0].QuarterTurns, "undoing the reset: the rotated pose it interrupted");
            yield return Undo();
            Assert.AreEqual(0, Graph.Rooms[0].QuarterTurns);
            Assert.AreEqual(0, Puzzle.UndoDepth);
        }

        [UnityTest]
        public IEnumerator LevelCompletionDisablesUndo()
        {
            yield return Load("Prototype_01");
            Motor.Teleport(new Vector3(0f, 0f, 20f), Quaternion.identity);
            Traversal.ResetState();
            yield return WaitSeconds(0.3f);
            yield return Turn();
            Assert.IsTrue(Puzzle.CanUndo);
            Motor.Teleport(new Vector3(9f, 0f, 0f), Quaternion.identity);
            Traversal.ResetState();
            yield return WaitUntil(() => Puzzle.State != PuzzleState.Playing, 1f);
            Assert.AreNotEqual(PuzzleState.Playing, Puzzle.State);
            Assert.IsFalse(Puzzle.CanUndo);
            Assert.AreEqual(0, Puzzle.UndoDepth);
            Puzzle.RequestUndo();
            Assert.AreEqual(0, Puzzle.UndoCount);
            Assert.IsFalse(Puzzle.ResetPending);
            // "Play again" starts a fresh run: not an Undo step (the finished run is not brought back).
            yield return WaitUntil(() => Puzzle.IsComplete, 4f);
            Puzzle.RequestReset();
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Playing, 3f);
            Assert.AreEqual(1, Puzzle.ResetCount);
            Assert.AreEqual(0, Puzzle.UndoDepth);
            Assert.IsFalse(Puzzle.LastResetUndoable);
        }

        [UnityTest]
        public IEnumerator PauseUndoButtonTracksAvailabilityAndBindingLegend_AndResumesToUndo()
        {
            yield return Load();
            var root = Menu.GetComponent<UIDocument>().rootVisualElement;
            GamePause.Pause();
            yield return null;
            Assert.IsFalse(root.Q<Button>("pause-undo").enabledSelf);
            StringAssert.Contains(Input.BindingLabel("Undo"), root.Q<Label>("pause-keys").text);
            GamePause.Resume();
            yield return Turn();
            GamePause.Pause();
            yield return null;
            Assert.IsTrue(root.Q<Button>("pause-undo").enabledSelf);
            Menu.ChooseUndo();
            Assert.IsFalse(GamePause.IsPaused);
            yield return WaitUntil(() => Puzzle.UndoCount == 1 && Puzzle.State == PuzzleState.Playing, 3f);
            Assert.AreEqual(1, Puzzle.UndoCount);
        }

        [UnityTest]
        public IEnumerator LeftTriggerRoutesUndoAndUpdatesBindingScheme()
        {
            yield return Load();
            yield return Turn();
            Gamepad pad = InputSystem.AddDevice<Gamepad>();
            Press(pad.leftTrigger);
            yield return null;
            Release(pad.leftTrigger);
            yield return null;
            Assert.AreEqual(PlayerInputController.GamepadScheme, Input.ActiveScheme);
            yield return WaitUntil(() => Puzzle.UndoCount == 1 && Puzzle.State == PuzzleState.Playing, 3f);
            Assert.AreEqual(1, Puzzle.UndoCount);
        }
    }
}
