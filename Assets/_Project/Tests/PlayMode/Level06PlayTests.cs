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
    /// <summary>Levels_v0.2 §6.6–6.10 + the chapter 1 + 2 merge box beat (2026-12-02): real input routes, remote power, exterior safety and the ending.</summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class Level06PlayTests : LevelRobotFixture
    {
        const string H01 = "Socket_H_01", Z01 = "Socket_Z_01", Z02 = "Socket_Z_02",
            Z03 = "Socket_Z_03", Z04 = "Socket_Z_04", V01 = "Socket_V_01", O01 = "Socket_O_01";
        const float Skin = 0.01f;
        static Vector3 Z(float x, float y, float z) => new Vector3(-40f + x, y, z);
        /// <summary>Chapter 1 + 2 merge (2026-12-02): the box waits in V (local (-1, 0, -1.6)).</summary>
        static readonly Vector3 InitialBox = new Vector3(8f, 0.5f, -1.6f);
        /// <summary>Where the box settles on the flat tray at 180 after dropping out of Z_04 (solver sidecar Z_plate).</summary>
        static readonly Vector3 TrayTarget = Z(0f, 0.52f, 3.49f);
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
            string partner = G.PartnerOf(O01);
            // An unlinked socket is sealed (solid membrane) whatever its power; the box beat powers O_01 before V_01 links to it.
            Assert.AreEqual(!powered || partner == null, Graph.IsMembraneSolid(O01), "O_01 membrane");
            if (partner != null)
            {
                Assert.AreEqual(powered, G.IsTraversable(partner), "both linked ends must have power");
                Assert.AreEqual(!powered, Graph.IsMembraneSolid(partner),
                    "regression: remote power must also refresh the partner's membrane");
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
            Assert.AreEqual(2, G.Connections.Count(), "only the initial H_01 <-> Z_01 and the fixed roof door O_02 <-> FY_05 remain");
            Assert.AreEqual("Socket_FY_05", G.PartnerOf("Socket_O_02"));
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

        /// <summary>H -> Z, CONNECT Z_03 -> V_01, ROTATE to 180, drop into V, discover the offline O_01.</summary>
        IEnumerator MainRouteToV()
        {
            yield return EnterZ();
            yield return ConnectByInput(Z03, V01);
            yield return RotateByInput(+1);
            yield return RotateByInput(+1);
            Assert.AreEqual(2, RoomZ.QuarterTurns);
            Assert.AreEqual(DoorClass.FloorHatch, Graph.FrameOf(Z03).Class);
            Assert.AreEqual(DoorClass.HighWall, Graph.FrameOf(Z04).Class, "at 180 Z_04 is high on the north wall");
            AssertPower(false);
            int count = Traversal.TraversalCount;
            yield return WalkThrough(Z(0f, 0f, 0f), count + 1, 12f);
            Assert.AreEqual("Room_V", RoomName);
            yield return WalkTo(new Vector3(10f, 0f, 1.5f), 0.3f);
            yield return Discover(O01);
            AssertPower(false);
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
            Vector3 off = Vector3.ProjectOnPlane(Box.transform.position - start, axis);
            Assert.Less(Vector3.ProjectOnPlane(off, Vector3.up).magnitude, 0.1f, "push follows one world axis");
        }

        /// <summary>V: CONNECT V_01 -> Z_04, push the box north onto the door axis, then east through V_01 alone.</summary>
        IEnumerator SendBoxToZ()
        {
            yield return ConnectByInput(V01, Z04);
            yield return WalkTo(new Vector3(10f, 0f, -2.6f), 0.08f);
            yield return WalkTo(new Vector3(8f, 0f, -2.6f), 0.08f);
            yield return PushBox(Vector3.forward, new Vector3(8f, 0.5f, 0f));
            yield return WalkTo(new Vector3(6.85f, 0f, Motor.FeetPosition.z), 0.08f);
            yield return WalkTo(new Vector3(6.85f, 0f, 0f), 0.08f);
            ObjectPushRobot.Outcome outcome = ObjectPushRobot.Outcome.TimedOut;
            // The push robot drives the motor directly; with the input controller on, the (released) keyboard would
            // overwrite MoveInput every frame and the box never moves.
            var input = Motor.GetComponent<PlayerInputController>();
            input.enabled = false;
            try { yield return ObjectPushRobot.PushThrough(Motor, Camera, Graph, Box, V01, 15f, o => outcome = o); }
            finally { Motor.ClearInput(); input.enabled = true; }
            Assert.AreEqual(ObjectPushRobot.Outcome.Traversed, outcome, "box through V_01: " + Box.Traversal.LastRejection);
            Assert.AreSame(RoomZ, Box.Room);
            Assert.AreEqual("Room_V", RoomName, "the player stays in V");
        }

        IEnumerator LandTray()
        {
            yield return WaitUntil(() => Box.IsGrounded && Plate.IsPressed, 4f);
            yield return WaitSeconds(0.15f); // pressure-plate debounce is 0.1 s; no frame-count assumptions
            AssertPower(true);
            Assert.Less(Vector3.Distance(TrayTarget, Box.transform.position), 0.15f, "box rests in the tray");
            Assert.AreEqual(2, RoomZ.QuarterTurns);
        }

        IEnumerator ReachOutside()
        {
            int before = Traversal.TraversalCount;
            string source = null, target = null;
            void Arrived(string a, string b, TraversalResult _) { source = a; target = b; }
            Traversal.Traversed += Arrived;
            try
            {
                yield return WalkThrough(new Vector3(14f, 0f, 0f), before + 1, 12f);
            }
            finally { Traversal.Traversed -= Arrived; }
            yield return WaitUntil(() => !Traversal.IsTransitioning && Motor.IsGrounded, 3f);
            Assert.AreEqual(V01, source);
            Assert.AreEqual(O01, target);
            Assert.AreEqual("Room_O", RoomName);
            Assert.Greater(Vector3.Dot(Motor.Up, Vector3.right), 0.999f, "arrival up = +X");
            Assert.AreEqual(Vector3.left, Motor.GetComponent<PlayerGravity>().Down);
            Assert.IsTrue(Motor.IsGrounded);
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State, "facade remains controllable before the goal");
        }

        IEnumerator MainRouteToOutside()
        {
            yield return MainRouteToV();
            yield return SendBoxToZ();
            yield return LandTray();
            yield return WalkTo(new Vector3(10f, 0f, 0f), 0.15f);
            yield return ConnectByInput(V01, O01);
            AssertPower(true);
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
                yield return WalkOntoGoal(Level06Autoplay.YardRoute);
                Assert.AreEqual(PuzzleState.Ending, Puzzle.State);
                Assert.IsTrue(Motor.InStasis);
                Assert.IsTrue(Puzzle.BlocksInput);
                Assert.AreEqual(reduced, ending.UsedReducedMotionPath);
                Assert.Greater(Vector3.Dot(ending.PullDirection, Vector3.right), 0.999f);
                Assert.IsNull(ending.EndingCamera.transform.parent, "camera detached from player");
                // The ending now starts in the roof yard (Ch1_Wing_Impossible_Beats_v0.1 §3): the camera rises first.
                Assert.IsTrue(ending.RisesFirst, "level ground beside a facade: rise first, then the crane");
                float expected = reduced ? EndingDirector.ReducedFadeSeconds : ending.CameraSeconds;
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
                yield return WalkOntoGoal(Level06Autoplay.YardRoute);
                Assert.AreEqual(PuzzleState.Ending, Puzzle.State);
                Assert.IsFalse(GameProgress.Current.IsChapterCompleted("ch1"), "goal alone must not complete the chapter");
                yield return WaitUntil(() => Ending != null && Ending.State == EndingState.Title, Ending.CameraSeconds + 2f);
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
        public IEnumerator WrongRoute_EmptyTray_O01StaysOffline_DoorOutCannotBeWalked_ThenReset()
        {
            // The pre-merge route ended at Z_03 -> O_01 with the box already in Z; now the box starts in V and
            // the tray is empty when the player first reaches V. Going out without the box must not work.
            yield return MainRouteToV();
            yield return WalkTo(new Vector3(10f, 0f, 0f), 0.15f);
            yield return ConnectByInput(V01, O01);
            AssertPower(false);
            Assert.IsFalse(G.IsTraversable(V01));
            Assert.IsTrue(Graph.IsMembraneSolid(V01), "offline partner seals V_01");
            int count = Traversal.TraversalCount;
            FaceToward(new Vector3(14f, 0f, 0f));
            Press(m_Keyboard.wKey);
            yield return WaitSeconds(1.5f);
            Release(m_Keyboard.wKey);
            Assert.AreEqual(count, Traversal.TraversalCount, "walking into the sealed door goes nowhere");
            Assert.AreEqual("Room_V", RoomName);
            yield return ResetAndAssertInitial();
        }

        [UnityTest]
        public IEnumerator BoxBeat_BoxThroughV01DropsOntoTray_ThenReset_ReturnsBoxToV()
        {
            yield return MainRouteToV();
            yield return SendBoxToZ();
            yield return LandTray();
            yield return ResetAndAssertInitial();
        }

        /// <summary>
        /// Decision 2026-12-11 (ch1 finale review v2): the shed's two doors in the roof yard are not connected; their films
        /// read as the warm-lit hall of 1-02 behind them (WayLights.json glows): a lit-room box over each front film and a
        /// warm spill in front, generated disabled (no bake input) and on at runtime. Presentation only: no collider of its
        /// own, the films stay sealed and solid.
        /// </summary>
        [UnityTest]
        public IEnumerator ShedDoors_ReadAsALitRoom_PresentationOnly()
        {
            yield return LoadAndSettle();
            var glows = Object.FindObjectsByType<NullSpace.Rendering.WayDoorGlow>(FindObjectsSortMode.None)
                .ToDictionary(g => g.name);
            foreach (string socket in new[] { "Socket_FY_01", "Socket_FY_03" })
            {
                Assert.IsTrue(glows.TryGetValue(NullSpace.Rendering.WayDoorGlow.Prefix + socket, out var g), socket + " glows");
                Transform film = g.transform.parent.Find(GreyboxRoomBuilder.MembranePrefix + socket);
                Assert.IsNotNull(film, socket + " film beside it");
                Assert.IsTrue(g.Glow.enabled, socket + ": the lit room is shown at runtime");
                Assert.AreEqual("NullSpace/SHD_DoorGlow", g.Glow.sharedMaterial.shader.name);
                Assert.IsTrue(g.Spill.enabled && g.Spill.type == LightType.Spot, socket + ": warm spill on");
                Assert.IsTrue(g.Pool != null && g.Pool.enabled, socket + ": light pool on the paving");
                Assert.Less(g.Pool.bounds.min.y, film.GetComponent<Renderer>().bounds.min.y + 0.05f, socket + ": pool on the ground");
                Assert.IsEmpty(g.GetComponentsInChildren<Collider>(true), socket + ": no collider");
                Assert.IsTrue(G.IsSealed(socket), socket + " is still a sealed door");
                Assert.IsTrue(film.GetComponent<Renderer>().bounds.size.magnitude > 0f);
                Assert.Less(Vector3.Distance(g.Glow.bounds.center, film.GetComponent<Renderer>().bounds.center), 0.05f,
                    socket + ": over its film");
                Assert.Less(g.Spill.transform.forward.y, -0.3f, socket + ": the spill falls onto the paving");
            }
            Assert.AreEqual(2, glows.Count, "only the shed's two front doors");
        }

        [UnityTest]
        public IEnumerator Sightlines_HCannotDiscoverOutside_VNorthWindowDiscoversOfflineDoor_ThenReset()
        {
            yield return MainRouteToV(); // asserts H occlusion, V_01 through glass, O_01 from V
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
        public IEnumerator RemotePower_BoxOnTrayLightsOutsideLamp_ConnectingOpensBothMembranes_ThenReset()
        {
            yield return MainRouteToV();
            yield return SendBoxToZ();
            yield return LandTray(); // O_01 powered while unconnected: lamp lit, its membrane open
            yield return WalkTo(new Vector3(10f, 0f, 0f), 0.15f);
            yield return ConnectByInput(V01, O01);
            AssertPower(true); // partner V_01 traversable and open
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
