using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>Levels_v0.2 §6.6–6.10: real input routes, remote power, exterior safety and the ending.</summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class Level06PlayTests : LevelRobotFixture
    {
        const string H01 = "Socket_H_01", Z01 = "Socket_Z_01", Z02 = "Socket_Z_02",
            Z03 = "Socket_Z_03", Z04 = "Socket_Z_04", V01 = "Socket_V_01", O01 = "Socket_O_01";
        const float Skin = 0.01f;
        static Vector3 Z(float x, float y, float z) => new Vector3(-40f + x, y, z);
        static readonly Vector3 InitialBox = Z(2.5f, 0.5f, 2f);
        static readonly Vector3 TrayTarget = Z(-2.5f, 0.5f, -2f);
        static MovableBody Box => GameObject.Find("Objects/Box_01").GetComponent<MovableBody>();
        static RoomShell RoomZ => Graph.RoomOf(Z02);
        static PressurePlate Plate => RoomZ.transform.Find("InteractionPoints/Plate_Z_01").GetComponent<PressurePlate>();
        static PowerIndicator Lamp => Graph.RoomOf(O01).transform.Find("DoorSockets/PowerLamp_Socket_O_01")
            .GetComponent<PowerIndicator>();
        static EndingDirector Ending => Object.FindAnyObjectByType<EndingDirector>();
        protected override string SceneName => "Level_06_Outside";

        static void AssertPower(bool powered)
        {
            Assert.AreEqual(powered, Plate.IsPressed, "tray pressure plate");
            Assert.AreEqual(powered, G.IsPowered(O01), "remote O_01 power");
            Assert.AreEqual(powered, Lamp.IsLit, "PowerLamp_Socket_O_01");
            Assert.AreEqual(!powered, Graph.IsMembraneSolid(O01), "O_01 membrane");
            if (G.PartnerOf(O01) == Z03)
            {
                Assert.AreEqual(powered, G.IsTraversable(Z03), "both linked ends must have power");
                Assert.AreEqual(!powered, Graph.IsMembraneSolid(Z03),
                    "regression: remote power must also refresh the partner Z_03 membrane");
            }
        }

        IEnumerator ResetAndAssertInitial()
        {
            int before = Puzzle.ResetCount;
            Puzzle.RequestReset();
            yield return WaitUntil(() => Puzzle.ResetCount > before && Puzzle.State == PuzzleState.Playing, 3f);
            yield return WaitSeconds(0.3f);
            Assert.AreEqual(before + 1, Puzzle.ResetCount, "RequestReset applied exactly once");
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State);
            Assert.AreEqual(0, RoomZ.QuarterTurns);
            Assert.Less(Quaternion.Angle(Quaternion.identity, RoomZ.transform.rotation), 0.01f);
            Assert.LessOrEqual(Vector3.Distance(Z(0f, 0f, 0f), RoomZ.transform.position), Skin);
            Assert.LessOrEqual(Vector3.Distance(InitialBox, Box.transform.position), Skin);
            Assert.Less(Quaternion.Angle(Quaternion.identity, Box.transform.rotation), 0.01f);
            Assert.IsTrue(Box.IsGrounded);
            Assert.IsFalse(Box.InStasis);
            Assert.IsFalse(Box.Visuals.IsPhased);
            Assert.IsNull(RoomZ.ActiveTransaction);
            AssertPower(false);
            Assert.AreEqual(Z01, G.PartnerOf(H01));
            Assert.AreEqual(H01, G.PartnerOf(Z01));
            Assert.AreEqual(1, G.Connections.Count(), "only the initial H_01 <-> Z_01 connection remains");
            foreach (string socket in new[] { Z02, Z03, Z04, V01, O01 })
            {
                Assert.IsTrue(G.IsSealed(socket), socket);
                Assert.IsTrue(Graph.IsMembraneSolid(socket), socket + " sealed membrane");
            }
            Assert.IsFalse(G.Socket(O01).IsDiscovered, "Reset restores discovery too");
            Assert.AreEqual(EndingState.Idle, Ending.State);
            Assert.AreEqual("Room_H", RoomName);
            AssertAtSpawn(new Vector3(-1.5f, 0f, -1.5f), Quaternion.Euler(0f, 45f, 0f) * Vector3.forward);
        }

        IEnumerator EnterZ()
        {
            yield return LoadAndSettle();
            AssertPower(false);
            Assert.LessOrEqual(Vector3.Distance(InitialBox, Box.transform.position), Skin);
            // Gaze uses the real occlusion/discovery system, through H's east and V's west panes.
            yield return WalkTo(new Vector3(2f, 0f, 0f), 0.3f);
            yield return AimAt(Graph.FrameOf(O01).Center);
            yield return WaitSeconds(1f);
            Assert.IsFalse(G.Socket(O01).IsDiscovered, "O_01 cannot be discovered from H");
            yield return Discover(V01);
            yield return WalkThrough(new Vector3(0f, 0f, 6f), 1, 12f);
            Assert.AreEqual("Room_Z", RoomName);
            yield return WalkTo(Z(0f, 0f, -2f), 0.15f);
        }

        IEnumerator VisitVAndReturn(bool boxAlreadyAligned = false)
        {
            int count = Traversal.TraversalCount;
            yield return WalkThrough(Z(0f, 0f, 0f), count + 1, 12f);
            Assert.AreEqual("Room_V", RoomName);
            yield return WalkTo(new Vector3(9f, 0f, 1.5f), 0.3f);
            yield return Discover(O01);
            AssertPower(false);
            yield return WalkThrough(new Vector3(14f, 0f, 0f), count + 2, 12f);
            Assert.AreEqual("Room_Z", RoomName);
            // West -> south -> east, never diagonally across the re-armed floor hatch (autoplay step 8).
            // At 0° pre-push, use the gap between the hatch and the already aligned box's east face.
            float west = boxAlreadyAligned ? -1.6f : -2.3f;
            yield return WalkTo(Z(west, 0f, Motor.FeetPosition.z), 0.08f);
            yield return WalkTo(Z(west, 0f, -2.3f), 0.08f);
            yield return WalkTo(Z(0f, 0f, -2.3f), 0.15f);
        }

        IEnumerator MainRouteToReturn()
        {
            yield return EnterZ();
            yield return ConnectByInput(Z02, V01);
            yield return RotateByInput(+1);
            Assert.AreEqual(1, RoomZ.QuarterTurns);
            Assert.AreEqual(DoorClass.FloorHatch, Graph.FrameOf(Z02).Class);
            yield return VisitVAndReturn();
        }

        IEnumerator PushBox(Vector3 axis, Vector3 target)
        {
            Vector3 start = Box.transform.position;
            Camera.SetPitch(0f);
            FaceToward(Motor.FeetPosition + axis);
            Press(m_Keyboard.wKey);
            float stop = RobotTime + 12f;
            while (Vector3.Dot(target - Box.transform.position, axis) > 0.065f && RobotTime < stop)
            {
                Assert.IsTrue(Box.IsGrounded, "real collision push stays grounded");
                yield return null;
            }
            Release(m_Keyboard.wKey);
            yield return WaitSeconds(0.4f);
            Assert.Less(Mathf.Abs(Vector3.Dot(target - Box.transform.position, axis)), 0.12f,
                $"push reached {target:F3}; box={Box.transform.position:F3}, feet={Motor.FeetPosition:F3}");
            // Off-axis drift is measured in the floor plane; riding over a door-frame lip (<= MaxStepOver) is allowed.
            Vector3 up = -RoomZ.CellGravity.normalized;
            Vector3 off = Vector3.ProjectOnPlane(Box.transform.position - start, axis);
            // Re-aiming against the box face can nudge it a few cm sideways; the tray leaves +-0.3 m, so 0.1 m is still exact.
            Assert.Less(Vector3.ProjectOnPlane(off, up).magnitude, 0.1f, "push follows one world axis");
            Assert.LessOrEqual(Mathf.Abs(Vector3.Dot(off, up)), MovableBody.MaxStepOver + 0.01f, "push never climbs more than a lip");
        }

        IEnumerator AlignBox(float x = -2.5f, float z = -2f, bool clearTray = true)
        {
            // South first along x = +2.5 (east of the floor hatch, x <= 1.25 with its frame), then west along z.
            // The reverse order (west along z = 2, then south) needs the player north of the box at x = -2.5, i.e. in
            // the 0.9 m strip between the box's north face (z 2.5) and the +90 tray rims (z 3.4) for a 0.7 m capsule;
            // the robot snagged on the rim corner there (S10B run: stuck 8 s at Z-relative (-1.71, 3.05)).
            // Same final box pose, same real-input pushes, and the capsule never enters that strip.
            Vector3 box = Box.transform.position;
            yield return WalkTo(Z(3.55f, 0f, -2.3f), 0.08f);       // east of the box (east face x 3.0, wall x 4.0)
            yield return WalkTo(Z(3.55f, 0f, 3.2f), 0.08f);        // north past it; tray rims are only at x -3.5..-1.5
            yield return WalkTo(new Vector3(box.x, 0f, Z(0f, 0f, 3.2f).z), 0.08f);
            yield return PushBox(Vector3.back, new Vector3(box.x, 0.5f, z));
            // Step back north off the box face before going round its east side, rather than sliding along that face.
            float backZ = Box.transform.position.z + 1.25f;
            yield return WalkTo(new Vector3(box.x, 0f, backZ), 0.08f);
            yield return WalkTo(Z(3.55f, 0f, backZ), 0.08f);
            yield return WalkTo(Z(3.55f, 0f, Box.transform.position.z), 0.08f);
            yield return PushBox(Vector3.left, Z(x, 0.5f, z));
            if (!clearTray) yield break;
            // Back east, out of the tray's landing volume (x -3.5..-1.5) and clear of both central hatches.
            yield return WalkTo(Z(1.5f, 0f, -2.4f), 0.1f);
        }

        IEnumerator LandTray()
        {
            yield return RotateByInput(+1);
            Assert.AreEqual(2, RoomZ.QuarterTurns);
            yield return WaitUntil(() => Box.IsGrounded && Plate.IsPressed, 3f);
            yield return WaitSeconds(0.15f); // pressure-plate debounce is 0.1 s; no frame-count assumptions
            AssertPower(true);
            Assert.Less(Vector3.Distance(TrayTarget, Box.transform.position), 0.15f, "box stays in the tray");
            Assert.AreEqual(DoorClass.FloorHatch, Graph.FrameOf(Z03).Class);
        }

        IEnumerator ReachOutside()
        {
            int before = Traversal.TraversalCount;
            string source = null, target = null;
            void Arrived(string a, string b, TraversalResult _) { source = a; target = b; }
            Traversal.Traversed += Arrived;
            try
            {
                yield return WalkThrough(Z(0f, 0f, 0f), before + 1, 12f);
            }
            finally { Traversal.Traversed -= Arrived; }
            Assert.AreEqual(Z03, source);
            Assert.AreEqual(O01, target);
            Assert.AreEqual("Room_O", RoomName);
            Assert.Greater(Vector3.Dot(Motor.Up, Vector3.right), 0.999f, "arrival up = +X");
            Assert.AreEqual(Vector3.left, Motor.GetComponent<PlayerGravity>().Down);
            Assert.IsTrue(Motor.IsGrounded);
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State, "facade remains controllable before the goal");
        }

        IEnumerator MainRouteToOutside()
        {
            yield return MainRouteToReturn();
            yield return ConnectByInput(Z03, O01);
            yield return AlignBox();
            yield return LandTray();
            yield return ReachOutside();
        }

        IEnumerator FinishEnding(bool reduced)
        {
            EndingDirector ending = Ending;
            ChapterInfo chapter = Chapters.Of(SceneName);
            var wingRecords = chapter.Wings.SelectMany(w => w.Levels)
                .ToDictionary(id => id, id => GameProgress.Current.IsCompleted(id));
            ending.LoadMainMenuWhenDone = false;
            var states = new List<EndingState>();
            int finished = 0;
            float began = -1f, title = -1f, done = -1f;
            void Changed(EndingState state)
            {
                states.Add(state);
                if (state == EndingState.Detaching) began = Time.time;
                if (state == EndingState.Title) title = Time.time;
                if (state == EndingState.Done) done = Time.time;
            }
            void Finished() { finished++; }
            ending.StateChanged += Changed;
            ending.Finished += Finished;
            try
            {
                // WalkOntoGoal keeps walking until Playing ends, rather than stopping short of y=19.95.
                yield return WalkOntoGoal();
                Assert.AreEqual(PuzzleState.Ending, Puzzle.State);
                Assert.IsTrue(Motor.InStasis);
                Assert.IsTrue(Puzzle.BlocksInput);
                Assert.AreEqual(reduced, ending.UsedReducedMotionPath);
                Assert.Greater(Vector3.Dot(ending.PullDirection, Vector3.right), 0.999f);
                Assert.IsNull(ending.EndingCamera.transform.parent, "camera detached from player");
                float expected = reduced ? EndingDirector.ReducedFadeSeconds
                    : EndingDirector.DetachSeconds + EndingDirector.PullBackSeconds;
                float longestUpdate = Time.deltaTime;
                yield return WaitUntil(() =>
                {
                    longestUpdate = Mathf.Max(longestUpdate, Time.deltaTime);
                    return ending.State == EndingState.Title;
                }, expected + 2f);
                Assert.AreEqual(EndingState.Title, ending.State);
                // Reduced motion must reach Title at 0.5 s, allowing only the observed Update sampling interval.
                float scheduling = longestUpdate + 0.001f;
                Assert.That(title - began, Is.InRange(expected - scheduling, expected + (reduced ? 1f : 2f) * scheduling));
                if (reduced) Assert.IsFalse(states.Contains(EndingState.PullingBack), "reduced motion skips the crane shot");
                else Assert.IsTrue(states.Contains(EndingState.PullingBack));
                Assert.AreEqual(1f, ending.Progress, 0.001f);
                Assert.AreEqual(EndingDirector.PullBackDistance, ending.PullDistance, 0.01f);
                Assert.AreEqual(0f, Vector3.Dot(ending.EndingCamera.transform.right, Vector3.up), 0.01f,
                    "title shot has no roll");
                Assert.Greater(Vector3.Dot(ending.EndingCamera.transform.up, Vector3.up), 0.8f,
                    "title shot is not inverted");
                yield return WaitSeconds(0.05f);
                Assert.AreEqual(EndingState.Title, ending.State);
                Assert.AreEqual(EndingDirector.CraneFinalFieldOfView, ending.EndingCamera.fieldOfView, 0.01f,
                    "title holds the final crane lens on both motion paths");
                EndingView view = Object.FindAnyObjectByType<EndingView>();
                Assert.IsNotNull(view);
                Assert.IsTrue(view.TitleVisible);
                Assert.AreEqual("NULL SPACE", view.TitleText);
                Assert.AreEqual(ending.StatsText, view.StatsText);
                Assert.IsFalse(Menu.CompleteScreenVisible, "ending replaces the completion screen");
                // Chapter 2 is published: the title offers it and waits for the choice (no time-out to the menu).
                ChapterInfo next = Chapters.NextChapter(chapter);
                Assert.IsNotNull(next);
                Assert.IsTrue(ending.OffersNextChapter);
                yield return WaitUntil(() => view.ChoiceVisible, 2f);
                Assert.IsTrue(view.ChoiceVisible, "continue-to-chapter button shown on the title");
                Assert.AreEqual(UiText.Get("chapter.continueNext", Chapters.NumberOf(next)), view.NextChapterButtonText);
                // The exploration HUD stays off over the title (build check 2026-11-18: the chapter-outro view used
                // to reset the crosshair every frame, and the tutorial hint's visible class beat the hidden parent).
                yield return null;
                var hudRoot = view.GetComponent<UnityEngine.UIElements.UIDocument>().rootVisualElement;
                foreach (string name in new[] { "crosshair", "tutorial-hint" })
                {
                    var element = UnityEngine.UIElements.UQueryExtensions.Q(hudRoot, name);
                    if (element == null) continue;
                    bool shown = element.resolvedStyle.visibility == UnityEngine.UIElements.Visibility.Visible;
                    for (var e = element; e != null && shown; e = e.parent)
                        if (e.resolvedStyle.display == UnityEngine.UIElements.DisplayStyle.None) shown = false;
                    Assert.IsFalse(shown, $"{name} is hidden under the ending title");
                }
                yield return WaitSeconds(EndingDirector.TitleSeconds + 0.5f);
                Assert.AreEqual(EndingState.Title, ending.State, "the title waits for the player's choice");
                Assert.AreEqual(0, finished);
                ending.ChooseNextChapter();
                yield return WaitUntil(() => ending.State == EndingState.Done, 1f);
                Assert.AreEqual(EndingState.Done, ending.State);
                Assert.IsTrue(ending.ChoseNextChapter);
                Assert.AreEqual(1, finished, "Finished fires once");
                CollectionAssert.AreEqual(reduced
                    ? new[] { EndingState.Detaching, EndingState.Title, EndingState.Done }
                    : new[] { EndingState.Detaching, EndingState.PullingBack, EndingState.Title, EndingState.Done }, states);
                GameProgress.Reload();
                // 06 ends chapter 1 only (Chapters_Design §3): the game is complete only when every published chapter is.
                Assert.IsTrue(GameProgress.Current.IsChapterCompleted(chapter.Id));
                Assert.AreEqual(Chapters.All.Where(c => c.IsPlayable).All(c => GameProgress.Current.IsChapterCompleted(c.Id)),
                    GameProgress.Current.GameCompleted);
                foreach (string level in chapter.Teaching.Concat(new[] { chapter.Finale }))
                    Assert.IsTrue(GameProgress.Current.IsCompleted(level), level);
                foreach (var record in wingRecords)
                    Assert.AreEqual(record.Value, GameProgress.Current.IsCompleted(record.Key),
                        record.Key + " ending preserves actual wing completion");
                foreach (string level in chapter.Levels)
                    Assert.IsTrue(GameProgress.Current.IsUnlocked(level), level);
                // Continue now points at chapter 2 (the main menu must not offer the finished 06).
                Assert.AreEqual(next.Levels[0], GameProgress.Current.CurrentLevel);
                Assert.AreEqual(1, Puzzle.CompletionCount);
            }
            finally
            {
                ending.StateChanged -= Changed;
                ending.Finished -= Finished;
            }
        }

        [UnityTest]
        public IEnumerator ChapterEnd_MarksCh1OnlyAfterEndingFinished_LogsCompletion_AndReturnsToMenu()
        {
            Chapters.OverrideForTests(null);
            var chapterEvents = new List<string>();
            void Capture(string message, string stack, LogType type)
            {
                if (message.StartsWith("[Playtest] chapter_complete ")) chapterEvents.Add(message);
            }
            Application.logMessageReceived += Capture;
            try
            {
                yield return MainRouteToOutside(); // existing Level06 real-input robot, including scene reload
                EndingDirector ending = Ending;
                ending.LoadMainMenuWhenDone = true;
                int finished = 0;
                ending.Finished += () => finished++;
                Assert.IsFalse(GameProgress.Current.IsChapterCompleted("ch1"));
                yield return WalkOntoGoal();
                Assert.AreEqual(PuzzleState.Ending, Puzzle.State);
                Assert.IsFalse(GameProgress.Current.IsChapterCompleted("ch1"), "goal alone must not complete the chapter");
                yield return WaitUntil(() => Ending != null && Ending.State == EndingState.Title, 12f);
                Assert.IsNotNull(Ending);
                Assert.AreEqual(EndingState.Title, Ending.State);
                Assert.IsFalse(GameProgress.Current.IsChapterCompleted("ch1"), "wait for Finished, including title");
                Assert.IsEmpty(chapterEvents);
                yield return WaitUntil(() => Ending.AcceptsChoice, 3f);
                Ending.ChooseMainMenu(); // the title waits for a choice while chapter 2 is published
                yield return WaitUntil(() => ActiveScene == LevelSequence.MainMenuScene
                    && Object.FindAnyObjectByType<MainMenuView>() != null, 10f);
                Assert.AreEqual(LevelSequence.MainMenuScene, ActiveScene);
                Assert.IsNotNull(Object.FindAnyObjectByType<MainMenuView>());
                Assert.AreEqual(1, finished);
                GameProgress.Reload();
                Assert.IsTrue(GameProgress.Current.IsChapterCompleted("ch1"));
                CollectionAssert.AreEqual(new[] { "ch1" }, GameProgress.Current.ChaptersCompleted);
                Assert.IsFalse(GameProgress.Current.GameCompleted, "ch2 is published (2026-11-11); only ch1 is completed");
                Assert.AreEqual(Chapters.NextChapter(Chapters.ById("ch1")).Levels[0], GameProgress.Current.CurrentLevel,
                    "main menu Continue offers chapter 2");
                Assert.IsTrue(Object.FindAnyObjectByType<MainMenuView>().ContinueAvailable);
                Assert.AreEqual(1, chapterEvents.Count);
                StringAssert.Contains("chapter=ch1", chapterEvents[0]);
                StringAssert.Contains("time=", chapterEvents[0]);
                StringAssert.Contains($"levels={Chapters.ById("ch1").Levels.Count}", chapterEvents[0]);
            }
            finally
            {
                Application.logMessageReceived -= Capture;
                Chapters.OverrideForTests(null);
            }
        }

        [UnityTest]
        public IEnumerator MainSolution_KeyboardRoute_ArrivesUpX_EndsAfterCraneAndTitle()
        {
            yield return MainRouteToOutside();
            yield return FinishEnding(reduced: false);
        }

        [UnityTest]
        public IEnumerator ReducedMotion_SkipsPullingBack_ReachesTitleAfterHalfASecond_ThenDone()
        {
            yield return MainRouteToOutside();
            RotationComfort saved = ComfortSettings.Rotation;
            try
            {
                ComfortSettings.Rotation = RotationComfort.ReducedMotion;
                yield return FinishEnding(reduced: true);
            }
            finally { ComfortSettings.Rotation = saved; }
        }

        [UnityTest]
        public IEnumerator Alternative1_PushAtZero_ThenPlus90And180_ReachesOutside_ThenReset()
        {
            yield return EnterZ();
            yield return AlignBox();
            Assert.AreEqual(0, RoomZ.QuarterTurns, "box pushed before any rotation");
            AssertPower(false);
            yield return ConnectByInput(Z02, V01);
            yield return RotateByInput(+1);
            AssertPower(false);
            yield return VisitVAndReturn(boxAlreadyAligned: true);
            yield return ConnectByInput(Z03, O01);
            yield return LandTray();
            yield return ReachOutside();
            yield return ResetAndAssertInitial();
        }

        [UnityTest]
        public IEnumerator Alternative2_ConnectZ04ToV_VisitAtMinus90_RejoinsMainRoute_ThenReset()
        {
            yield return EnterZ();
            yield return ConnectByInput(Z04, V01);
            yield return RotateByInput(-1);
            Assert.AreEqual(3, RoomZ.QuarterTurns);
            Assert.AreEqual(DoorClass.FloorHatch, Graph.FrameOf(Z04).Class);
            yield return VisitVAndReturn();
            yield return RotateByInput(+1);
            yield return RotateByInput(+1);
            Assert.AreEqual(1, RoomZ.QuarterTurns);
            yield return ConnectByInput(Z03, O01);
            yield return AlignBox();
            yield return LandTray();
            yield return ReachOutside();
            yield return ResetAndAssertInitial();
        }

        [UnityTest]
        public IEnumerator Trap1_ReusingZ02_IsOfflineAt90_AndHighWallWhenPoweredAt180_ThenReset()
        {
            yield return MainRouteToReturn();
            yield return ConnectByInput(Z02, O01);
            Assert.AreEqual(DoorClass.FloorHatch, Graph.FrameOf(Z02).Class);
            AssertPower(false);
            Assert.IsFalse(G.IsTraversable(Z02));
            Assert.IsTrue(Graph.IsMembraneSolid(Z02), "offline partner seals the source hatch");
            yield return WalkTo(Z(0f, 0f, 0f), 0.1f);
            yield return Tap(m_Keyboard.spaceKey);
            yield return WaitSeconds(1.2f);
            Assert.AreEqual(3, Traversal.TraversalCount, "standing/jumping on the offline hatch cannot depart");
            Assert.AreEqual("Room_Z", RoomName);
            yield return WalkTo(Z(0f, 0f, -2.3f), 0.15f);
            yield return AlignBox();
            yield return LandTray();
            Assert.AreEqual(DoorClass.HighWall, Graph.FrameOf(Z02).Class, "powered but no longer reachable for departure");
            Assert.Greater(Graph.FrameOf(Z02).Threshold, DoorTraversalSolver.MaxReachableThreshold);
            Assert.AreEqual(3, Traversal.TraversalCount);
            yield return ResetAndAssertInitial();
        }

        [UnityTest]
        public IEnumerator Trap2_MisalignedBox_Rejects180WithObjectBlocked_ThenReset()
        {
            yield return EnterZ();
            yield return RotateByInput(+1);
            yield return AlignBox(x: -1.8f); // overlaps the future tray's east rim
            Vector3 boxPosition = Box.transform.position, roomPosition = RoomZ.transform.position;
            Quaternion boxRotation = Box.transform.rotation, roomRotation = RoomZ.transform.rotation;
            int turns = Rotation.CompletedRotations;
            var transaction = RoomRotationTransaction.Begin(RoomZ, RotationAxis.X, +1);
            Assert.AreEqual(RotationTransactionState.Rejected, transaction.State);
            Assert.AreEqual(RotationRejection.ObjectBlocked, transaction.Rejection);
            Assert.AreSame(Box, transaction.BlockingPassenger);
            yield return Tap(m_Keyboard.qKey);
            Assert.AreEqual(RotateMode.Preview, Rotation.Mode);
            Assert.AreEqual(-1, Rotation.Direction, "preview only permits returning to zero");
            yield return Tap(m_Keyboard.dKey);
            Assert.AreEqual(RotationRejection.ObjectBlocked, Rotation.LastRejection);
            Assert.AreSame(Box, Rotation.LastBlocker);
            Assert.AreEqual(turns, Rotation.CompletedRotations);
            Assert.AreEqual(1, RoomZ.QuarterTurns);
            Assert.AreEqual(roomPosition, RoomZ.transform.position);
            Assert.Less(Quaternion.Angle(roomRotation, RoomZ.transform.rotation), 0.01f);
            Assert.LessOrEqual(Vector3.Distance(boxPosition, Box.transform.position), Skin);
            Assert.Less(Quaternion.Angle(boxRotation, Box.transform.rotation), 0.01f);
            Assert.IsNull(RoomZ.ActiveTransaction);
            Assert.IsFalse(Box.InStasis);
            AssertPower(false);
            yield return ResetAndAssertInitial();
        }

        [UnityTest]
        public IEnumerator Trap4_PushBoxIntoZ01Exit_H01ReportsExitBlocked_ThenReset()
        {
            yield return EnterZ();
            yield return AlignBox(x: 0f, z: -3.3f, clearTray: false);
            Assert.AreEqual(0, RoomZ.QuarterTurns);
            Assert.That(Box.transform.position.x + 40f, Is.InRange(-0.12f, 0.12f));
            Assert.That(Box.transform.position.z, Is.InRange(-4f, -3f));
            // Arrange the return attempt in H; the box was pushed with real input. Only the H->Z crossing
            // is under test here, so no synthetic move is used to bypass its exit-volume validation.
            Motor.Teleport(new Vector3(0f, 0f, 2.5f), Quaternion.identity);
            Traversal.ResetState();
            yield return WaitSeconds(0.2f);
            Assert.AreEqual("Room_H", RoomName, $"after teleport: center={Motor.transform.position:F2} up={Motor.transform.up:F2}");
            string blockedAt = null;
            void Blocked(string id) { blockedAt = id; }
            int before = Traversal.TraversalCount;
            Traversal.Blocked += Blocked;
            try
            {
                FaceToward(new Vector3(0f, 0f, 6f));
                Press(m_Keyboard.wKey);
                yield return WaitUntil(() => blockedAt != null, 3f);
                Release(m_Keyboard.wKey);
                Assert.AreEqual(Z01, blockedAt, "Blocked event is emitted only for ExitBlocked");
                Assert.AreEqual(before, Traversal.TraversalCount);
                Assert.IsFalse(Traversal.IsTransitioning);
                // At the moment of the rejection the capsule centre is in the doorway (inside the wall), where
                // PlayerRoom is none; the traversal's own lookup uses a 0.6 m margin. Give the push-back a moment.
                yield return WaitSeconds(0.5f);
                Assert.AreEqual("Room_H", Graph.FindRoomContaining(Motor.transform.position, 0.6f)?.RoomId);
                StringAssert.Contains("EXIT BLOCKED BY A BOX AT Z-1", Hud.ToastText); // the pushed box (2026-11-19)
                StringAssert.Contains("target=Z_01 result=blocked", Log.LastLine);
            }
            finally
            {
                Release(m_Keyboard.wKey);
                Traversal.Blocked -= Blocked;
            }
            yield return ResetAndAssertInitial();
        }

        [UnityTest]
        public IEnumerator Sightlines_HCannotDiscoverOutside_VNorthWindowDiscoversOfflineDoor_ThenReset()
        {
            yield return MainRouteToReturn(); // asserts H occlusion, V_01 through glass, O_01 from V
            Assert.IsTrue(G.Socket(O01).IsDiscovered);
            AssertPower(false);
            yield return Tap(m_Keyboard.tabKey);
            yield return WaitSeconds(0.2f);
            string outsideRow = Scanner.Text.Split('\n').Single(line => line.Contains("O-1") && line.Contains("RED"));
            StringAssert.Contains("OFFLINE", outsideRow);
            StringAssert.Contains("PLATE Z_01", outsideRow);
            yield return ResetAndAssertInitial();
        }

        [UnityTest]
        public IEnumerator RemotePower_LightsOutsideLamp_OpensPartnerZ03Membrane_ThenReset()
        {
            yield return MainRouteToReturn();
            yield return ConnectByInput(Z03, O01);
            AssertPower(false);
            Assert.IsTrue(Graph.IsMembraneSolid(Z03));
            yield return AlignBox();
            yield return LandTray(); // waits >=0.15 s; asserts lamp and both membranes in addition to graph power
            yield return ResetAndAssertInitial();
        }

        [UnityTest]
        public IEnumerator ExteriorBounds_OutsideByMoreThanOneMetre_RespawnsAtArrivalWithUpX_ThenReset()
        {
            yield return MainRouteToOutside();
            ExteriorBounds bounds = Graph.RoomOf(O01).GetComponent<ExteriorBounds>();
            Assert.IsTrue(bounds.PlayerInside);
            Vector3 feet = bounds.ArrivalFeet;
            Quaternion rotation = bounds.ArrivalRotation;
            float pitch = bounds.ArrivalPitch;
            int count = bounds.RespawnCount;
            Vector3 outside = Motor.FeetPosition;
            outside.z = bounds.Room.transform.position.z - bounds.Room.Size.z * 0.5f - ExteriorBounds.Margin - 2f;
            Motor.Teleport(outside, Motor.transform.rotation);
            Assert.IsFalse(bounds.Room.Contains(Motor.transform.position, ExteriorBounds.Margin));
            yield return WaitUntil(() => bounds.RespawnCount == count + 1, 2f);
            Assert.AreEqual(count + 1, bounds.RespawnCount);
            Assert.LessOrEqual(Vector3.Distance(feet, Motor.FeetPosition), Skin);
            Assert.Less(Quaternion.Angle(rotation, Motor.transform.rotation), 0.01f);
            Assert.AreEqual(pitch, Camera.Pitch, 0.01f);
            Assert.Greater(Vector3.Dot(Motor.Up, Vector3.right), 0.999f);
            Assert.AreEqual(Vector3.left, Motor.GetComponent<PlayerGravity>().Down);
            Assert.Less(Motor.Velocity.magnitude, 0.05f, "respawn clears velocity");
            yield return WaitUntil(() => !bounds.Respawning, 2f);
            Assert.IsFalse(bounds.Respawning);
            Assert.AreEqual(0f, bounds.FadeAlpha, 0.001f);
            Assert.AreEqual(count + 1, bounds.RespawnCount, "no repeated respawn");
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State);
            yield return ResetAndAssertInitial();
            Assert.IsFalse(bounds.PlayerInside);
        }
    }
}
