using System.Collections;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Ch5 P2c: <c>Sandbox_Scale_02</c> driven by real input (X / A·D / R). Main route: A → S; ×½; push the box east
    /// through the ×½ small door (1.1 m, box only) into closet B; jump onto the 0.95 m ledge; ×1 carries the player up to
    /// 1.9 m; S_02 → G → B; push the box onto the plate (powers G_03) → G → X → EXIT. Plus every rejection the room can
    /// produce, riding a box, the size lock (membranes, scanner, nameplate), Undo / Reset, the log, comfort cut.
    /// Room_S: 8 × 6 × 8 at (0, 0, 22); ledge z 23.5–26 at ×1.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class RoomScalePlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Sandbox_Scale_02";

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

        static RoomScaleController Scale => RoomScaleController.Find();
        static RoomShell S => Graph.Rooms.First(r => r.RoomId == "Room_S");
        static MovableBody Box => Object.FindObjectsByType<MovableBody>(FindObjectsSortMode.None).First(b => b.Id == "Box_S");
        static Vector3 W(float x, float z) => new Vector3(x, 0f, z);

        IEnumerator EnterS()
        {
            yield return WalkThrough(W(0f, 10f), 1);
            Assert.AreEqual("Room_S", RoomName);
            yield return WalkTo(W(0f, 19.2f), 0.3f);
        }

        IEnumerator ScaleByInput(ScaleLevel level)
        {
            Camera.SetPitch(0f);
            int before = Scale.CompletedScales;
            yield return Tap(m_Keyboard.xKey);
            Assert.AreEqual(RoomScaleMode.Preview, Scale.Mode, $"preview opened ({Scale.LastRejection})");
            Assert.IsTrue(Scale.Preview.IsShowing, "outline drawn");
            for (int i = 0; i < 3 && Scale.Target != level; i++) yield return Tap(m_Keyboard.dKey);
            Assert.AreEqual(level, Scale.Target);
            yield return null;
            StringAssert.Contains($"SCALE {RoomScaleController.LevelLabel(S.CurrentScale)} \u2192 {RoomScaleController.LevelLabel(level)}", Hud.ModeHintText);
            yield return Tap(m_Keyboard.rKey);
            yield return WaitUntil(() => Scale.Mode == RoomScaleMode.Idle, 3f);
            Assert.AreEqual(before + 1, Scale.CompletedScales, "scale committed");
            Assert.AreEqual(level, S.CurrentScale);
            yield return WaitSeconds(0.3f);
        }

        /// <summary>Holds W toward <paramref name="toward"/> until <paramref name="done"/> (pushing a box).</summary>
        IEnumerator HoldToward(Vector3 toward, System.Func<bool> done, float timeout)
        {
            Camera.SetPitch(0f);
            Press(m_Keyboard.wKey);
            float end = RobotTime + timeout;
            while (!done() && RobotTime < end)
            {
                FaceToward(toward);
                yield return null;
            }
            Release(m_Keyboard.wKey);
            yield return WaitSeconds(0.4f);
        }

        IEnumerator JumpOnto(Vector3 toward, float topHeight)
        {
            Camera.SetPitch(0f);
            FaceToward(toward);
            Press(m_Keyboard.wKey);
            yield return Tap(m_Keyboard.spaceKey);
            yield return WaitUntil(() => Motor.IsGrounded && Motor.FeetPosition.y > topHeight - 0.1f, 1.5f);
            Release(m_Keyboard.wKey);
            yield return WaitSeconds(0.4f);
            Assert.AreEqual(topHeight, Motor.FeetPosition.y, 0.06f, $"standing on the {topHeight} m top");
        }

        [UnityTest]
        public IEnumerator MainRoute_ByInput()
        {
            yield return LoadAndSettle();
            yield return EnterS();
            yield return WaitSeconds(0.2f);
            StringAssert.Contains("[X] SCALE THE ROOM", Hud.TutorialText);

            // Line up west of the box on the small door's axis (z = 20.5 at ×1 → 21.25 at ×½), then ×½.
            yield return WalkTo(W(-1f, 20.5f), 0.15f);
            yield return ScaleByInput(ScaleLevel.Half);
            Assert.AreEqual(21.25f, Motor.FeetPosition.z, 0.1f, "carried by the feet toward the floor centre");
            Assert.AreEqual(0.75f, Box.transform.position.x, 0.02f, "box carried by its base");
            Assert.AreEqual(0.4f, Box.transform.position.y, 0.02f, "box keeps its size");
            StringAssert.Contains("[Playtest] scale level=Sandbox_Scale_02 room=Room_S from=One to=Half comfort=Fast result=ok", Log.LastLine);
            Assert.IsFalse(Graph.IsTraversable("Socket_S_01"), "1.1 vs 2.2: size locked");
            Assert.IsTrue(Graph.IsTraversable("Socket_S_03"), "1.1 = 1.1: the closet door opens");

            // Push the box through the 1.1 m door; the player does not fit.
            int traversals = Traversal.TraversalCount;
            yield return HoldToward(W(5f, 21.25f), () => Box.Room != null && Box.Room.RoomId == "Room_B", 8f);
            Assert.AreEqual("Room_B", Box.Room.RoomId, "the box went through the small door");
            yield return PushAgainst(W(5f, 21.25f), 1f, jump: false);
            Assert.AreEqual(traversals, Traversal.TraversalCount);
            Assert.AreEqual("Room_S", RoomName, "1.1 m is too low for the player");

            // ×½ ledge (0.95 m) → jump on → ×1 carries the player to 1.9 m.
            yield return WalkTo(W(1.4f, 22.2f), 0.15f);
            yield return JumpOnto(W(1.4f, 23.6f), 0.95f);
            yield return WalkTo(W(1.4f, 23.35f), 0.15f);
            yield return ScaleByInput(ScaleLevel.One);
            Assert.AreEqual(1.9f, Motor.FeetPosition.y, 0.05f, "carried up to the ×1 ledge top");
            Assert.IsTrue(Graph.IsTraversable("Socket_S_02"));

            yield return WalkThrough(W(0f, 32f), traversals + 1);
            Assert.AreEqual("Room_G", RoomName);
            yield return WalkTo(W(1.8f, 38f), 0.2f); // square on to G_02 (no frame-grazing diagonals)
            yield return WalkThrough(W(10f, 38f), traversals + 2);
            Assert.AreEqual("Room_B", RoomName);

            // Box arrived by the west door; get north of it and push it south onto the plate.
            Vector3 box = Box.transform.position;
            yield return WalkTo(new Vector3(17.5f, 0f, 24.3f), 0.2f);
            yield return WalkTo(new Vector3(box.x + 0.1f, 0f, 24.3f), 0.15f);
            Assert.IsFalse(G.IsPowered("Socket_G_03"));
            yield return HoldToward(new Vector3(box.x + 0.1f, 0f, 18f), () => G.IsPowered("Socket_G_03"), 6f);
            Assert.IsTrue(G.IsPowered("Socket_G_03"), "box on the plate powers G's exit");

            yield return WalkTo(new Vector3(17.5f, 0f, 23.5f), 0.3f);
            yield return WalkThrough(new Vector3(17.5f, 0f, 32f), traversals + 3);
            Assert.AreEqual("Room_G", RoomName);
            yield return WalkTo(W(0f, 39.8f), 0.2f);
            yield return WalkThrough(W(0f, 48f), traversals + 4);
            Assert.AreEqual("Room_X", RoomName);
            yield return WalkOntoGoal();
        }

        [UnityTest]
        public IEnumerator OutsideTheRoom_IsRefused()
        {
            yield return LoadAndSettle();
            yield return Tap(m_Keyboard.xKey);
            Assert.AreEqual(RoomScaleMode.Idle, Scale.Mode);
            Assert.AreEqual(ScaleRejection.NotInRoom, Scale.LastRejection);
            StringAssert.Contains("NOT IN A SCALABLE ROOM", Hud.ToastText);
            StringAssert.Contains("result=rejected reason=NotInRoom", Log.LastLine);
            yield return AssertCanMove();
        }

        [UnityTest]
        public IEnumerator Rejections_WallDoorwayAirborneBox()
        {
            yield return LoadAndSettle();
            yield return WalkThrough(W(0f, 10f), 1);

            // In the doorway.
            yield return WalkTo(W(0f, 18.5f), 0.12f);
            yield return Tap(m_Keyboard.xKey);
            Assert.AreEqual(ScaleRejection.InDoorway, Scale.LastRejection);
            Assert.AreEqual(RoomScaleMode.Idle, Scale.Mode);
            StringAssert.Contains("LEAVE THE DOORWAY TO SCALE", Hud.ToastText);

            // Airborne.
            yield return WalkTo(W(-1f, 21f), 0.2f);
            Press(m_Keyboard.spaceKey);
            yield return WaitSeconds(0.15f);
            Release(m_Keyboard.spaceKey);
            Assert.IsFalse(Motor.IsGrounded);
            yield return Tap(m_Keyboard.xKey);
            Assert.AreEqual(ScaleRejection.Airborne, Scale.LastRejection);
            yield return WaitSeconds(1f);

            // Near the west wall: ×½ would put the wall into the player; the preview falls back to ×2.
            yield return WalkTo(W(-3.55f, 21f), 0.08f, 10f);
            yield return Tap(m_Keyboard.xKey);
            Assert.AreEqual(RoomScaleMode.Preview, Scale.Mode);
            Assert.AreEqual(ScaleLevel.Double, Scale.Target, "the only clear level");
            Assert.AreEqual(ScaleRejection.PlayerBlocked, Scale.CheckOf(ScaleLevel.Half));
            yield return Tap(m_Keyboard.aKey);
            Assert.AreEqual(ScaleRejection.PlayerBlocked, Scale.LastRejection);
            Assert.AreEqual(ScaleLevel.Double, Scale.Target, "a blocked level is not selected");
            StringAssert.Contains("TOO CLOSE TO A WALL", Hud.ToastText);
            yield return Tap(m_Keyboard.escapeKey);
            Assert.AreEqual(RoomScaleMode.Idle, Scale.Mode);
            Assert.AreEqual(ScaleLevel.One, S.CurrentScale);

            // Beside the box: ×½ would push them together.
            yield return WalkTo(W(0.3f, 20.5f), 0.08f, 10f);
            yield return Tap(m_Keyboard.xKey);
            Assert.AreEqual(ScaleRejection.BoxHitsPlayer, Scale.CheckOf(ScaleLevel.Half));
            yield return Tap(m_Keyboard.aKey);
            Assert.AreEqual(ScaleRejection.BoxHitsPlayer, Scale.LastRejection);
            Assert.AreSame(Box, Scale.LastBlocker as MovableBody);
            StringAssert.Contains("THE BOX WOULD HIT YOU", Hud.ToastText);
            StringAssert.Contains("box=Box_S", Log.LastLine);
            yield return Tap(m_Keyboard.xKey);
            Assert.AreEqual(RoomScaleMode.Idle, Scale.Mode, "X closes the preview");
            Assert.AreEqual(0, Scale.CompletedScales);
        }

        [UnityTest]
        public IEnumerator RidingTheBox_KeepsThePlayerOnTop()
        {
            yield return LoadAndSettle();
            yield return EnterS();
            Vector3 top = Box.transform.position + Vector3.up * 0.4f;
            Motor.Teleport(top + new Vector3(0.1f, 0f, 0.05f), Motor.transform.rotation);
            yield return WaitSeconds(0.4f);
            Assert.IsTrue(Motor.IsGrounded);
            Assert.AreEqual(0.8f, Motor.FeetPosition.y, 0.05f);

            yield return Tap(m_Keyboard.xKey);
            Assert.AreEqual(ScaleLevel.Half, Scale.Target);
            yield return Tap(m_Keyboard.rKey);
            Assert.IsTrue(Scale.Transaction.PlayerRides, "the box is the player's support");
            yield return WaitUntil(() => Scale.Mode == RoomScaleMode.Idle, 3f);
            yield return WaitSeconds(0.3f);
            Vector3 boxNow = Box.transform.position;
            Assert.AreEqual(0.75f, boxNow.x, 0.02f);
            Assert.AreEqual(0.8f, Motor.FeetPosition.y, 0.05f, "still on the box top (not the ×½ floor ratio)");
            Assert.AreEqual(boxNow.x + 0.1f, Motor.FeetPosition.x, 0.05f, "kept the offset to the box");
            Assert.AreEqual(boxNow.z + 0.05f, Motor.FeetPosition.z, 0.05f);
            StringAssert.Contains("ride=1", Log.LastLine);
        }

        [UnityTest]
        public IEnumerator SizeLock_MembranesScannerNameplate()
        {
            yield return LoadAndSettle();
            yield return EnterS();
            yield return WalkTo(W(-1f, 21f), 0.2f);
            yield return ScaleByInput(ScaleLevel.Half);
            Assert.IsFalse(Graph.IsTraversable("Socket_A_01"), "both ends closed");
            yield return Tap(m_Keyboard.tabKey);
            yield return WaitSeconds(0.1f);
            StringAssert.Contains("SIZE MISMATCH 1.1/2.2 m", Scanner.Text);
            StringAssert.Contains("1.1 m", Scanner.Text);
            yield return Tap(m_Keyboard.tabKey);
            yield return WaitSeconds(0.1f);
            TextMesh plate = Object.FindObjectsByType<DoorNameplate>(FindObjectsSortMode.None)
                .SelectMany(p => p.GetComponentsInChildren<TextMesh>(true)).FirstOrDefault(t => t.text.Contains("1.1 \u2260 2.2 m"));
            Assert.IsNotNull(plate, "a nameplate shows the size-lock line");

            // Walking into the closed doorway: solid.
            int traversals = Traversal.TraversalCount;
            yield return WalkTo(W(0f, 20.6f), 0.2f);
            yield return PushAgainst(W(0f, 12f), 1.2f, jump: false);
            Assert.AreEqual("Room_S", RoomName);

            yield return WalkTo(W(-1f, 22.2f), 0.3f);
            yield return ScaleByInput(ScaleLevel.One);
            Assert.IsTrue(Graph.IsTraversable("Socket_S_01"), "back at ×1 the link reopens by itself");
            Assert.AreEqual(traversals, Traversal.TraversalCount);
        }

        [UnityTest]
        public IEnumerator UndoAndReset_RestoreTheSize()
        {
            yield return LoadAndSettle();
            yield return EnterS();
            yield return WalkTo(W(-1f, 21f), 0.2f);
            Vector3 before = Motor.FeetPosition;
            yield return ScaleByInput(ScaleLevel.Half);
            Assert.AreEqual(1, Puzzle.UndoDepth, "one scale = one undo step");

            yield return Tap(m_Keyboard.zKey);
            yield return WaitUntil(() => S.CurrentScale == ScaleLevel.One && Puzzle.State == PuzzleState.Playing && !Motor.InStasis, 3f);
            yield return WaitSeconds(0.3f);
            Assert.AreEqual(ScaleLevel.One, S.CurrentScale);
            Assert.AreEqual(Vector3.one, S.transform.localScale);
            Assert.Less(Vector3.Distance(before, Motor.FeetPosition), 0.15f, "player back where the scale started");
            Assert.IsTrue(Graph.IsTraversable("Socket_S_01"));

            yield return ScaleByInput(ScaleLevel.Double);
            Assert.AreEqual(4.4f, S.WorldOpening(0).width, 1e-3f);
            yield return ResetByKey();
            Assert.AreEqual(ScaleLevel.One, S.CurrentScale);
            Assert.AreEqual(2.2f, S.WorldOpening(0).width, 1e-3f);
            Assert.AreEqual(new Vector3(1.5f, 0.4f, 20.5f), Box.transform.position);
            Assert.IsTrue(Graph.IsTraversable("Socket_A_01"));
        }

        /// <summary>§5: gamepad LB is SCALE in a scalable room; D-pad chooses, B cancels, RB confirms.</summary>
        [UnityTest]
        public IEnumerator Gamepad_LeftShoulderScalesInAScalableRoom()
        {
            yield return LoadAndSettle();
            yield return EnterS();
            yield return WalkTo(W(-1f, 21f), 0.2f);
            Camera.SetPitch(0f);
            var gamepad = InputSystem.AddDevice<Gamepad>();
            yield return Tap(gamepad.leftShoulder);
            Assert.AreEqual(RoomScaleMode.Preview, Scale.Mode, $"LB opens SCALE here ({Scale.LastRejection})");
            Assert.AreEqual(PlayerInputController.GamepadScheme, Motor.GetComponent<PlayerInputController>().ActiveScheme);
            Assert.AreEqual(ScaleLevel.Half, Scale.Target);
            Assert.AreEqual("1.1 m = 1.1", Scale.Preview.LabelTexts["Socket_S_03"], "×½ opens the closet door");
            Assert.AreEqual("1.1 m \u2260 2.2", Scale.Preview.LabelTexts["Socket_S_01"], "×½ size-locks the entrance");
            foreach (TextMesh label in Scale.Preview.Labels.Where(l => l.gameObject.activeSelf))
                Assert.Greater(Vector3.Distance(label.transform.position, Camera.transform.position), 1.5f, $"label '{label.text}' kept off the camera");
            yield return Tap(gamepad.dpad.right);
            Assert.AreEqual(ScaleLevel.Double, Scale.Target, "D-pad right: next level");
            yield return Tap(gamepad.buttonEast);
            Assert.AreEqual(RoomScaleMode.Idle, Scale.Mode, "B cancels");
            Assert.AreEqual(ScaleLevel.One, S.CurrentScale);

            yield return Tap(gamepad.leftShoulder);
            Assert.AreEqual(RoomScaleMode.Preview, Scale.Mode);
            yield return Tap(gamepad.rightShoulder);
            yield return WaitUntil(() => Scale.Mode == RoomScaleMode.Idle, 3f);
            Assert.AreEqual(ScaleLevel.Half, S.CurrentScale, "RB confirms");
        }

        [UnityTest]
        public IEnumerator ReducedMotion_FadesCutsAndFadesIn()
        {
            ComfortSettings.Rotation = RotationComfort.ReducedMotion;
            yield return LoadAndSettle();
            yield return EnterS();
            yield return WalkTo(W(-1f, 21f), 0.2f);
            yield return Tap(m_Keyboard.xKey);
            yield return Tap(m_Keyboard.rKey);
            yield return WaitUntil(() => Scale.FadeAlpha > 0.5f, 1f);
            Assert.AreEqual(ScaleLevel.One, S.CurrentScale, "still ×1 while fading out");
            yield return WaitUntil(() => Scale.Mode == RoomScaleMode.Idle, 2f);
            Assert.AreEqual(ScaleLevel.Half, S.CurrentScale);
            Assert.AreEqual(0f, Scale.FadeAlpha);
            StringAssert.Contains("comfort=ReducedMotion", Log.LastLine);
        }
    }

    /// <summary>Ch5 §5: a level without <c>abilities.scale</c> shows the lock icon for X (and has no SCALE controller).</summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class RoomScaleLockedPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Sandbox_Greybox_01";

        [UnityTest]
        public IEnumerator ScaleKey_ShowsTheLockIcon()
        {
            yield return LoadAndSettle();
            Assert.IsNull(RoomScaleController.Find(), "no scalable room, no controller");
            yield return AssertLocked(m_Keyboard.xKey, PlayerVerb.Scale);
        }
    }
}
