using System.Collections;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class CutPlayTests : LevelRobotFixture
    {
        const string A1 = "Socket_A_01", A2 = "Socket_A_02", B1 = "Socket_B_01", B2 = "Socket_B_02", C1 = "Socket_C_01";
        protected override string SceneName => "Sandbox_Cut_01";
        static CutInteraction Cut => Motor.GetComponent<CutInteraction>();
        static PlayerInputController Input => Motor.GetComponent<PlayerInputController>();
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

        static Collider PanelCollider(string id) => Graph.RoomOf(id).transform.Find("Collision/CutPanel_" + id).GetComponent<Collider>();
        static Renderer[] Panels(string id) => Graph.RoomOf(id).transform.Find("Geometry").GetComponentsInChildren<Renderer>()
            .Where(r => r.name == "CutPanel_" + id || r.name.StartsWith("CutPanel_" + id + "_")).ToArray();
        static Renderer[] Edges(string id) => Graph.RoomOf(id).transform.Find("Geometry").GetComponentsInChildren<Renderer>()
            .Where(r => r.name.StartsWith("CutEdge_" + id + "_")).ToArray();
        static IEnumerator GameSeconds(float seconds)
        {
            float until = Time.time + seconds;
            while (Time.time < until) yield return null;
        }

        IEnumerator CutByInput(string id)
        {
            yield return AimAt(Graph.FrameOf(id).Center);
            Assert.AreEqual(id, Cut.AimedCut);
            Press(m_Keyboard.eKey);
            yield return null;
            yield return WaitUntil(() => G.IsCut(id), 1.5f);
            Assert.IsTrue(G.IsCut(id));
            Release(m_Keyboard.eKey);
            yield return null;
        }

        IEnumerator ResetByInput()
        {
            int count = Puzzle.ResetCount;
            yield return HoldReset();
            yield return WaitUntil(() => Puzzle.ResetCount > count && Puzzle.State == PuzzleState.Playing, 3f);
            Assert.AreEqual(count + 1, Puzzle.ResetCount);
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State);
        }

        [UnityTest]
        public IEnumerator HoldInteract_CommitsBothPanels_CollidersLogProgressAndMovement()
        {
            yield return LoadAndSettle();
            yield return AimAt(Graph.FrameOf(A1).Center);
            Press(m_Keyboard.wKey);
            yield return null;
            Press(m_Keyboard.eKey);
            yield return null;
            Assert.IsTrue(Cut.IsHolding);
            Assert.AreEqual("cut_hold", Input.BlockReason);
            Assert.AreEqual(Vector2.zero, Motor.MoveInput);
            Press(m_Keyboard.spaceKey);
            yield return null;
            Assert.IsFalse(Motor.JumpBuffered);
            Release(m_Keyboard.spaceKey);
            yield return null;
            yield return GameSeconds(.25f);
            Assert.Greater(Cut.HoldProgress, 0f);
            Assert.Less(Cut.HoldProgress, 1f);
            Assert.IsTrue(PanelCollider(A1).gameObject.activeSelf && PanelCollider(B1).gameObject.activeSelf);
            Assert.IsNotNull(Hud.GetComponent<UIDocument>().rootVisualElement.Q("cut-progress"));
            StringAssert.Contains(UiText.Get("cut.hold", Input.InteractLabel),
                Hud.GetComponent<UIDocument>().rootVisualElement.Q<Label>("prompt").text);
            yield return WaitUntil(() => G.IsCut(A1), 1.5f);
            Assert.IsTrue(G.IsPhysical(A1) && G.IsCut(B1));
            Assert.IsFalse(PanelCollider(A1).gameObject.activeSelf || PanelCollider(B1).gameObject.activeSelf);
            Assert.IsFalse(PanelCollider(A1).enabled || PanelCollider(B1).enabled);
            StringAssert.Contains("[Playtest] cut level=Sandbox_Cut_01 a=" + A1 + " b=" + B1, Log.LastLine);
            Assert.AreEqual(1, Puzzle.Cuts);
            Assert.IsFalse(Cut.IsHolding);
            Assert.AreEqual(Vector2.up, Motor.MoveInput, "movement resumes when the hold finishes");
            Release(m_Keyboard.wKey);
            yield return null;
            Release(m_Keyboard.eKey);
            yield return null;
            yield return GameSeconds(.7f);
            Assert.IsTrue(Panels(A1).All(r => !r.enabled) && Panels(B1).All(r => !r.enabled));
            Assert.IsTrue(Edges(A1).All(r => r.enabled) && Edges(B1).All(r => r.enabled));
        }

        [UnityTest]
        public IEnumerator ReleaseAtPointFour_Cancels_AndNewPressRestartsTimer()
        {
            yield return LoadAndSettle();
            yield return AimAt(Graph.FrameOf(A1).Center);
            Press(m_Keyboard.eKey);
            yield return null;
            yield return WaitUntil(() => Cut.HoldProgress >= .5f, 1f);
            Assert.IsTrue(Cut.HoldProgress >= .5f && Cut.HoldProgress < 1f);
            Release(m_Keyboard.eKey);
            yield return null;
            Assert.AreEqual(0f, Cut.HoldProgress);
            Assert.IsFalse(Cut.IsHolding || G.IsCut(A1));
            Assert.IsTrue(PanelCollider(A1).gameObject.activeSelf && PanelCollider(B1).gameObject.activeSelf);
            Press(m_Keyboard.wKey);
            yield return null;
            Assert.AreEqual(Vector2.up, Motor.MoveInput);
            Release(m_Keyboard.wKey);
            yield return null;
            yield return GameSeconds(.4f);
            Assert.IsFalse(G.IsCut(A1));
            yield return CutByInput(A1);
        }

        [UnityTest]
        public IEnumerator WalkTunnel_ChangesMembershipAndDiscovery_WithoutTraversalOrFade()
        {
            yield return LoadAndSettle();
            yield return CutByInput(A1);
            yield return GameSeconds(.7f);
            int traversals = Traversal.TraversalCount;
            yield return WalkTo(new Vector3(8.5f, 0f, 0f));
            Assert.AreEqual("Room_B", RoomName);
            Assert.IsTrue(G.Socket(B2).IsDiscovered);
            Assert.AreEqual(traversals, Traversal.TraversalCount);
            Assert.IsFalse(Traversal.IsTransitioning);
            Assert.AreEqual(0f, Traversal.FadeAlpha);
            Assert.AreEqual("Room_B", Graph.FindRoomContaining(new Vector3(4.55f, 1f, 0f), .6f).RoomId,
                "actual interior wins over A's overlapping margin");
            Assert.AreEqual("Room_A", Graph.FindRoomContaining(new Vector3(4.1f, 1f, 0f), .6f).RoomId);
            Assert.AreEqual("Room_B", Graph.FindRoomContaining(new Vector3(4.4f, 1f, 0f), .6f).RoomId);
        }

        [UnityTest]
        public IEnumerator OtherSide_CutsPairAndCanWalkBack()
        {
            yield return LoadAndSettle();
            Motor.Teleport(new Vector3(6.5f, .02f, 0f), Quaternion.identity);
            yield return GameSeconds(.2f);
            yield return CutByInput(B1);
            Assert.AreEqual(B1, G.PartnerOf(A1));
            StringAssert.Contains("a=" + B1 + " b=" + A1, Log.LastLine);
            yield return GameSeconds(.7f);
            yield return WalkTo(new Vector3(1.5f, 0f, 0f));
            Assert.AreEqual("Room_A", RoomName);
            Assert.AreEqual(0, Traversal.TraversalCount);
        }

        [UnityTest]
        public IEnumerator CutDisabled_ShowsLockOnPress_WithoutHoldingOrCutting()
        {
            yield return LoadAndSettle();
            LevelInfo.Find().Abilities.cut = false;
            PlayerVerb? locked = null;
            Input.VerbLocked += verb => locked = verb;
            yield return AimAt(Graph.FrameOf(A1).Center);
            Press(m_Keyboard.eKey);
            yield return null;
            Assert.AreEqual(PlayerVerb.Cut, locked);
            Assert.IsTrue(Hud.LockIconVisible);
            Assert.IsFalse(Cut.IsHolding);
            yield return GameSeconds(.9f);
            Release(m_Keyboard.eKey);
            yield return null;
            Assert.IsFalse(G.IsCut(A1));
            Assert.AreEqual(0f, Cut.HoldProgress);
        }

        [UnityTest]
        public IEnumerator NearerInteractable_WinsOnFirstPress_ThenPanelBecomesAimable()
        {
            yield return LoadAndSettle();
            yield return AimAt(Graph.FrameOf(A1).Center);
            var device = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                device.name = "NearCutDevice";
                device.transform.position = Camera.transform.position + Camera.transform.forward * 1.25f;
                device.transform.localScale = Vector3.one * .3f;
                var toggle = device.AddComponent<DebugToggleInteractable>();
                Physics.SyncTransforms();
                // No idle frame after creation: arbitration must probe the current physics state on this press.
                Press(m_Keyboard.eKey);
                yield return null;
                Assert.IsTrue(toggle.IsOn);
                Assert.IsFalse(Cut.IsHolding);
                Assert.IsNull(Cut.AimedCut);
                yield return GameSeconds(.9f);
                Release(m_Keyboard.eKey);
                yield return null;
                Assert.IsFalse(G.IsCut(A1));
            }
            finally { Object.Destroy(device); }
            yield return null;
            yield return CutByInput(A1);
        }

        [UnityTest]
        public IEnumerator Reset_DuringFade_RestoresBothSides_AndAllowsCutAgain()
        {
            yield return LoadAndSettle();
            Material original = Panels(A1).First().sharedMaterial;
            yield return CutByInput(A1);
            yield return ResetByInput();
            Assert.IsFalse(G.IsCut(A1) || G.IsCut(B1));
            Assert.AreEqual(0, Puzzle.Cuts);
            Assert.IsTrue(PanelCollider(A1).gameObject.activeSelf && PanelCollider(B1).gameObject.activeSelf);
            Assert.IsTrue(Panels(A1).All(r => r.enabled) && Panels(B1).All(r => r.enabled));
            Assert.AreSame(original, Panels(A1).First().sharedMaterial);
            Assert.IsTrue(Edges(A1).All(r => !r.enabled) && Edges(B1).All(r => !r.enabled));
            yield return GameSeconds(.7f); // the cancelled animation must not hide restored panels later
            Assert.IsTrue(Panels(A1).All(r => r.enabled));
            yield return CutByInput(A1);
            Assert.AreEqual(1, Puzzle.Cuts);
        }

        [UnityTest]
        public IEnumerator ResetDuringHold_AndPauseAndFocusLoss_CancelWithoutCarryingInput()
        {
            yield return LoadAndSettle();
            yield return AimAt(Graph.FrameOf(A1).Center);
            Press(m_Keyboard.eKey);
            yield return null;
            yield return GameSeconds(.2f);
            yield return ResetByInput(); // E remains down across reset
            yield return GameSeconds(.9f);
            Assert.IsFalse(Cut.IsHolding || G.IsCut(A1));
            Release(m_Keyboard.eKey);
            yield return null;
            yield return AimAt(Graph.FrameOf(A1).Center);
            Press(m_Keyboard.eKey);
            yield return null;
            yield return GameSeconds(.2f);
            GamePause.Pause();
            yield return null;
            Assert.IsFalse(Cut.IsHolding);
            GamePause.Resume();
            yield return GameSeconds(.9f);
            Assert.IsFalse(G.IsCut(A1));
            Release(m_Keyboard.eKey);
            yield return null;
            Press(m_Keyboard.eKey);
            yield return null;
            Input.NotifyFocusChanged(false);
            yield return null;
            Assert.IsFalse(Cut.IsHolding);
            Assert.AreEqual(Vector2.zero, Motor.MoveInput);
            Input.NotifyFocusChanged(true);
            yield return null;
            Assert.IsFalse(G.IsCut(A1));
        }

        [UnityTest]
        public IEnumerator ReducedMotion_InstantPanels_ScannerAndHintAreBilingual()
        {
            yield return LoadAndSettle();
            // The cut hint waits until a cuttable panel is actually in view (playtest 2026-11-19).
            Vector3 eye = Camera.transform.position, panel = Graph.FrameOf(A1).Center;
            yield return AimAt(eye - (panel - eye));
            yield return GameSeconds(.1f);
            Assert.IsFalse(Hud.CutLineInView(), "facing away from the only cut panel: not in view");
            yield return AimAt(panel);
            yield return GameSeconds(.1f);
            Assert.IsTrue(Hud.CutLineInView(), "facing the cut panel: in view");
            StringAssert.Contains(UiText.Get("hint.cut", Input.InteractLabel), Hud.TutorialText);
            Assert.IsEmpty(Hud.PromptText, "The first cut lesson already names the key and the hold time.");
            yield return Tap(m_Keyboard.tabKey);
            StringAssert.Contains("CUT", Scanner.Text);
            ComfortSettings.Rotation = RotationComfort.ReducedMotion;
            yield return CutByInput(A1);
            Assert.IsTrue(Panels(A1).All(r => !r.enabled) && Panels(B1).All(r => !r.enabled));
            Assert.IsTrue(Edges(A1).All(r => r.enabled));
            yield return GameSeconds(.2f);
            StringAssert.Contains("CUT ✓", Scanner.Text);
            UiText.Language = UiLanguage.Chinese;
            yield return null;
            yield return GameSeconds(.2f);
            StringAssert.Contains(UiText.Get("scanner.cutDone"), Scanner.Text);
            Assert.AreEqual("按住 [" + Input.InteractLabel + "] — 剪开（不可撤销）", UiText.Get("cut.hold", Input.InteractLabel));
        }

        [UnityTest]
        public IEnumerator BusyConnect_PreventsCutHold_AndFixedRoomsRejectRotation()
        {
            yield return LoadAndSettle();
            LevelInfo.Find().Abilities.connect = true;
            yield return AimAt(Graph.FrameOf(A1).Center);
            yield return Tap(m_Keyboard.cKey);
            Assert.AreNotEqual(ConnectMode.Idle, Connect.Mode);
            Press(m_Keyboard.eKey);
            yield return null;
            yield return GameSeconds(.9f);
            Release(m_Keyboard.eKey);
            yield return null;
            Assert.IsFalse(Cut.IsHolding || G.IsCut(A1));
            yield return Tap(m_Keyboard.cKey);
            Assert.AreEqual(ConnectMode.Idle, Connect.Mode);
            Assert.IsTrue(Rotation == null || Rotation.FindPlayerRoom() == null);
            yield return CutByInput(A1);
        }

        [UnityTest]
        public IEnumerator GamepadInteract_HoldsExistingButtonWestBinding()
        {
            yield return LoadAndSettle();
            var gamepad = InputSystem.AddDevice<Gamepad>();
            yield return AimAt(Graph.FrameOf(A1).Center);
            Press(gamepad.buttonWest);
            yield return null;
            Assert.AreEqual(PlayerInputController.GamepadScheme, Input.ActiveScheme);
            Assert.IsTrue(Cut.IsHolding);
            yield return WaitUntil(() => G.IsCut(A1), 1.5f);
            Assert.IsTrue(G.IsCut(A1));
            Release(gamepad.buttonWest);
            yield return null;
        }

        [UnityTest]
        public IEnumerator BoxCrossesPhysicalOpening_WithoutObjectTraversalTeleport()
        {
            yield return LoadAndSettle();
            yield return CutByInput(A1);
            yield return GameSeconds(.7f);
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                go.name = "PhysicalCutBox";
                go.transform.position = new Vector3(3.3f, .41f, 0f);
                go.transform.localScale = Vector3.one * .8f;
                go.AddComponent<Rigidbody>().isKinematic = true;
                var body = go.AddComponent<MovableBody>();
                body.Configure("PhysicalCutBox", .8f, Graph);
                yield return GameSeconds(.2f);
                Assert.IsTrue(body.Traversal.IsOpen(A1));
                Assert.IsFalse(body.Traversal.TryCross(Graph.RoomOf(A1), new Vector3(4f,.41f,0f),
                    new Vector3(4.3f,.41f,0f), out _, out _));
                yield return WalkTo(new Vector3(5.2f, 0f, 0f), .35f, 8f);
                Assert.Greater(body.transform.position.x, 5f);
                Assert.AreEqual("Room_B", body.Room.RoomId);
                Assert.AreEqual(0, body.Traversal.TraversalCount);
                Assert.AreEqual(0, Traversal.TraversalCount);
            }
            finally { Object.Destroy(go); }
        }

        [UnityTest]
        public IEnumerator SandboxSolvedEndToEnd_WithOnlyTwoCuts_AndNoTraversals()
        {
            yield return LoadAndSettle();
            yield return CutByInput(A1);
            yield return GameSeconds(.7f);
            yield return WalkTo(new Vector3(8.5f, 0f, 0f));
            yield return WalkTo(new Vector3(8.5f, 0f, 1.5f));
            yield return CutByInput(B2);
            yield return GameSeconds(.7f);
            yield return WalkTo(new Vector3(8.5f, 0f, 8.5f));
            Assert.AreEqual("Room_C", RoomName);
            Assert.IsTrue(G.IsCut(C1));
            Assert.IsFalse(G.IsCut(A2), "the view detour is optional");
            yield return WalkOntoGoal();
            yield return WaitUntil(() => Puzzle.CompletionCount == 1, 3f);
            Assert.AreEqual(1, Puzzle.CompletionCount);
            Assert.AreEqual(2, Puzzle.Cuts);
            Assert.AreEqual(0, Traversal.TraversalCount);
            StringAssert.Contains("level_complete level=Sandbox_Cut_01", Log.LastLine);
            StringAssert.Contains("cuts=2", Log.LastLine);
        }
    }
}
