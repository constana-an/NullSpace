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
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class FoldPlayTests : LevelRobotFixture
    {
        const string A1 = "Socket_A_01", A2 = "Socket_A_02", B1 = "Socket_B_01", B2 = "Socket_B_02", C1 = "Socket_C_01";
        protected override string SceneName => "Sandbox_Fold_01";
        static FoldController Fold => Object.FindAnyObjectByType<FoldController>();
        static MovableBody Box => MovableBody.All.First(b => b.Id == "Box_A");
        static PlayerInputController Input => Motor.GetComponent<PlayerInputController>();
        UiLanguage m_Language;

        public override void Setup()
        {
            base.Setup(); // includes GameSettings.ResetToDefaults(includeComfort: false), RobotClock timeouts
            m_Language = UiText.Language;
            UiText.Language = UiLanguage.English;
        }

        public override void TearDown()
        {
            UiText.Language = m_Language;
            base.TearDown();
        }

        static void MoveBox(Vector3 center)
        {
            Box.EnterStasis();
            Box.transform.position = center;
            Physics.SyncTransforms();
            Box.ExitStasis();
        }

        static void ClearBox() => MoveBox(new Vector3(-2f, 0.41f, 2.5f));

        IEnumerator Choose(string source, string target)
        {
            yield return AimAt(Graph.FrameOf(source).Center);
            yield return Tap(m_Keyboard.fKey);
            Assert.AreEqual(FoldMode.SelectSource, Fold.Mode);
            Assert.AreEqual(source, Fold.AimedPanel);
            Assert.IsTrue(Scanner.IsVisible);
            yield return Tap(m_Keyboard.rKey);
            Assert.AreEqual(FoldMode.SelectTarget, Fold.Mode);
            for (int i = 0; i < Fold.Targets.Count && Fold.Target != target; i++) yield return Tap(m_Keyboard.dKey);
            Assert.AreEqual(target, Fold.Target, "target selected by cycling discovered panels");
        }

        IEnumerator MakeFold(string source, string target)
        {
            yield return Choose(source, target);
            yield return Tap(m_Keyboard.rKey);
            yield return WaitUntil(() => Fold.Mode == FoldMode.Idle, 2f);
            Assert.AreEqual(FoldMode.Idle, Fold.Mode);
            Assert.IsTrue(Fold.LastResult.Succeeded);
            Assert.AreEqual(target, G.PartnerOf(source));
            Assert.IsFalse(Graph.IsHeldClosed(source));
            Assert.IsFalse(Graph.IsMembraneSolid(source));
        }

        [UnityTest]
        public IEnumerator AimCycleFold_HoldsThenOpens_WalksToPartner_AndSolves()
        {
            yield return LoadAndSettle();
            ClearBox();
            StringAssert.Contains(UiText.Get("hint.fold", Input.BindingLabel("FoldMode")), Hud.TutorialText);
            yield return Discover(B1);
            yield return Choose(A1, B1);
            // One keyboard event per frame: queued keyboard events are whole-device snapshots, so two in one frame
            // overwrite each other (a released W came back as held and cancelled the S below).
            Press(m_Keyboard.wKey);
            yield return null;
            Press(m_Keyboard.spaceKey);
            yield return null;
            Assert.AreEqual(Vector2.zero, Motor.MoveInput);
            Assert.IsFalse(Motor.JumpBuffered);
            StringAssert.StartsWith("fold_", Input.BlockReason);
            Release(m_Keyboard.wKey);
            yield return null;
            Release(m_Keyboard.spaceKey);
            yield return null;
            yield return Tap(m_Keyboard.rKey);
            Assert.AreEqual(FoldMode.Folding, Fold.Mode);
            Assert.AreEqual(B1, G.PartnerOf(A1), "graph changes at confirmation");
            Assert.IsTrue(Graph.IsMembraneSolid(A1) && Graph.IsMembraneSolid(B1));
            Assert.IsFalse(Graph.IsTraversable(A1));
            Assert.IsFalse(Box.Traversal.IsOpen(A1), "objects must also respect the hold");
            Assert.IsTrue(Graph.IsMembraneSolid(B2) && Graph.IsMembraneSolid(C1), "old fold sealed at frame zero");
            Press(m_Keyboard.sKey);
            yield return null;
            Assert.AreNotEqual(Vector2.zero, Motor.MoveInput, "Folding allows movement");
            Release(m_Keyboard.sKey);
            yield return WaitUntil(() => Fold.Mode == FoldMode.Idle, 2f);
            Assert.IsFalse(Graph.IsMembraneSolid(A1));
            Assert.IsTrue(Graph.IsTraversable(A1));
            Assert.AreEqual(1, Puzzle.Folds);
            StringAssert.Contains("result=ok unfolded=Socket_B_02-Socket_C_01", Log.LastLine);
            yield return WalkTo(new Vector3(0f, 0f, -2f));
            yield return WalkThrough(new Vector3(-5f, 0f, -2f), 1);
            Assert.AreEqual("Room_B", RoomName);
            yield return WalkTo(new Vector3(0f, 0f, 14f));
            yield return Discover(C1);
            yield return MakeFold(B2, C1);
            yield return WalkThrough(new Vector3(-5f, 0f, 14f), 2);
            Assert.AreEqual("Room_C", RoomName);
            yield return WalkOntoGoal();
            StringAssert.Contains("folds=2", Log.LastLine);
        }

        [UnityTest]
        public IEnumerator TargetGaze_SelectsCurrentRoomPanel_AndCyclingRemainsSticky()
        {
            yield return LoadAndSettle();
            ClearBox();
            yield return Discover(B1);
            yield return Choose(A1, B1);
            CollectionAssert.DoesNotContain(Fold.Targets, A1);
            CollectionAssert.DoesNotContain(Fold.Targets, C1);
            yield return AimAt(Graph.FrameOf(A2).Center);
            yield return null;
            Assert.AreEqual(A2, Fold.Target);
            yield return Tap(m_Keyboard.dKey);
            Assert.AreEqual(B1, Fold.Target);
            yield return WaitSeconds(0.2f);
            Assert.AreEqual(B1, Fold.Target, "stationary gaze does not undo cycling");
        }

        [UnityTest]
        public IEnumerator SameRoomFold_WalksOntoHighLedge()
        {
            yield return LoadAndSettle();
            ClearBox();
            yield return MakeFold(A1, A2);
            Assert.IsTrue(Graph.IsSeamlessLink(A1, A2));
            int before = Traversal.TraversalCount;
            Camera.SetPitch(0f);
            FaceToward(new Vector3(-5f, 0f, -2f));
            Press(m_Keyboard.wKey);
            yield return WaitUntil(() => Traversal.TraversalCount > before, 5f);
            Release(m_Keyboard.wKey);
            Assert.AreEqual(before + 1, Traversal.TraversalCount);
            Assert.IsTrue(Traversal.LastTraversalSeamless);
            Assert.AreEqual("Room_A", Graph.RoomOf(A2).RoomId);
            Assert.Greater(Motor.FeetPosition.y, 1.3f, "exit onto the high ledge");
            Assert.AreEqual(1f, Motor.FeetPosition.z, 0.5f);
        }

        [UnityTest]
        public IEnumerator LimitOne_NewDisjointPairFlattensOldPairImmediately()
        {
            yield return LoadAndSettle();
            ClearBox();
            yield return MakeFold(A1, A2);
            // Place the robot in B to isolate FIFO eviction from traversal and replacement of shared endpoints.
            Motor.Teleport(new Vector3(0f, 0.02f, 14f), Quaternion.identity);
            yield return WaitSeconds(0.2f);
            yield return Choose(B1, B2);
            yield return Tap(m_Keyboard.rKey);
            Assert.IsTrue(G.IsSealed(A1) && G.IsSealed(A2));
            Assert.IsTrue(Graph.IsMembraneSolid(A1) && Graph.IsMembraneSolid(A2));
            Assert.AreEqual(1, G.ActiveFolds.Count);
            Assert.AreEqual(1, Fold.LastResult.Unfolded.Count);
            yield return WaitUntil(() => Fold.Mode == FoldMode.Idle, 2f);
            Assert.AreEqual(B2, G.PartnerOf(B1));
        }

        [UnityTest]
        public IEnumerator BoxInOldDoorway_RejectsAtomically_WithEventToastAndFlash()
        {
            yield return LoadAndSettle();
            yield return Discover(B1);
            yield return MakeFold(A1, A2);
            Assert.IsTrue(Fold.IsOccupied(A1), "authored box touches the expanded panel volume");
            yield return AssertOccupiedRejection();
        }

        [UnityTest]
        public IEnumerator PlayerCapsuleInOldDoorway_RejectsAtomically()
        {
            yield return LoadAndSettle();
            ClearBox();
            yield return Discover(B1);
            yield return MakeFold(A1, A2);
            var frame = Graph.FrameOf(A1);
            Motor.Teleport(new Vector3(frame.Center.x + 0.2f, 0.02f, frame.Center.z), Quaternion.identity);
            Traversal.ResetState();
            yield return null;
            Assert.IsTrue(Fold.IsOccupied(A1));
            yield return AssertOccupiedRejection();
        }

        IEnumerator AssertOccupiedRejection()
        {
            var before = G.Connections.ToArray();
            FoldRejection observed = FoldRejection.None;
            System.Action<FoldRejection> handler = reason => observed = reason;
            Fold.Rejected += handler;
            yield return Choose(A2, B1);
            yield return Tap(m_Keyboard.rKey);
            Fold.Rejected -= handler;
            Assert.AreEqual(FoldRejection.Occupied, observed);
            Assert.AreEqual(FoldRejection.Occupied, Fold.LastResult.Rejection);
            CollectionAssert.AreEquivalent(before, G.Connections);
            Assert.AreEqual(FoldMode.SelectTarget, Fold.Mode);
            Assert.IsFalse(Graph.IsHeldClosed(A2) || Graph.IsHeldClosed(B1));
            Assert.AreEqual(UiText.Get("fold.reject.Occupied"), Hud.ToastText);
            StringAssert.Contains("result=rejected reason=Occupied", Log.LastLine);
            var block = new MaterialPropertyBlock();
            bool flashed = false;
            float end = RobotTime + 0.7f;
            while (!flashed && RobotTime < end)
            {
                foreach (Renderer r in Graph.FoldRenderers(A1))
                {
                    r.GetPropertyBlock(block);
                    if (!block.isEmpty) flashed = true;
                }
                yield return null;
            }
            Assert.IsTrue(flashed, "the occupied old panel flashes");
        }

        [UnityTest]
        public IEnumerator FoldDisabled_PressF_RaisesVerbLocked()
        {
            yield return SceneManager.LoadSceneAsync("Level_01_Entry", LoadSceneMode.Single);
            yield return WaitSeconds(0.3f);
            Assert.IsNull(Fold, "no Fold object added to an existing level");
            bool locked = false;
            Input.VerbLocked += verb => locked |= verb == PlayerVerb.Fold;
            yield return AssertLocked(m_Keyboard.fKey, PlayerVerb.Fold);
            Assert.IsTrue(locked);
        }

        [UnityTest]
        public IEnumerator ResetDuringFold_CancelsModeAndRestoresInitialFoldOrderAndDiscovery()
        {
            yield return LoadAndSettle();
            var initial = G.ActiveFolds.ToArray();
            Vector3 boxStart = Box.transform.position;
            ClearBox();
            yield return Discover(B1);
            yield return Choose(A1, B1);
            yield return Tap(m_Keyboard.rKey);
            Assert.AreEqual(FoldMode.Folding, Fold.Mode);
            bool rediscoveredAfterReset = false;
            bool resetDone = false;
            System.Action<DoorSocketInfo> onDiscovered = info => { if (resetDone && info.SocketId == B1) rediscoveredAfterReset = true; };
            Puzzle.PuzzleReset += () => resetDone = true;
            G.SocketDiscovered += onDiscovered;
            yield return ResetByKey();
            G.SocketDiscovered -= onDiscovered;
            CollectionAssert.AreEqual(initial, G.ActiveFolds);
            Assert.AreEqual(C1, G.PartnerOf(B2));
            Assert.IsTrue(G.IsSealed(A1) && G.IsSealed(A2));
            Assert.AreEqual(FoldMode.Idle, Fold.Mode);
            Assert.IsTrue(G.Sockets.All(s => !Graph.IsHeldClosed(s.SocketId)));
            // Restored to undiscovered; the spawn view may legitimately re-discover B1 by gaze during the fade-in.
            Assert.IsTrue(!G.Socket(B1).IsDiscovered || rediscoveredAfterReset, "B1 discovery restored by Reset");
            Assert.Less(Vector3.Distance(boxStart, Box.transform.position), 0.05f);
            Assert.AreEqual(0, Puzzle.Folds);
            AssertAtSpawn(new Vector3(0f, 0f, -2f), Vector3.forward);
        }

        [UnityTest]
        public IEnumerator ReducedMotion_IsInstant_AndFoldToggleBackAndModeExclusionWork()
        {
            yield return LoadAndSettle();
            ClearBox();
            // Enable CONNECT only for this input-priority check; Fold panels still cannot be connected by it.
            Input.Level.Abilities.connect = true;
            yield return Tap(m_Keyboard.cKey);
            Assert.AreEqual(ConnectMode.SelectSource, Connect.Mode);
            yield return Tap(m_Keyboard.fKey);
            Assert.AreEqual(ConnectMode.Idle, Connect.Mode);
            Assert.AreEqual(FoldMode.SelectSource, Fold.Mode);
            yield return Tap(m_Keyboard.fKey);
            Assert.AreEqual(FoldMode.Idle, Fold.Mode, "F toggles off without re-entering on the same frame");
            yield return Choose(A1, A2);
            yield return Tap(m_Keyboard.escapeKey);
            Assert.AreEqual(FoldMode.SelectSource, Fold.Mode);
            yield return Tap(m_Keyboard.cKey);
            Assert.AreEqual(FoldMode.Idle, Fold.Mode);
            Assert.AreEqual(ConnectMode.SelectSource, Connect.Mode);
            yield return Tap(m_Keyboard.cKey);
            ComfortSettings.Rotation = RotationComfort.ReducedMotion;
            yield return MakeFold(A1, A2);
            Assert.AreEqual(FoldMode.Idle, Fold.Mode);
            Assert.IsFalse(Graph.IsHeldClosed(A1) || Graph.IsMembraneSolid(A1));
        }
    }
}
