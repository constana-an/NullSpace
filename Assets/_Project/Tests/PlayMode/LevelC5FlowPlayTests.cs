using System.Collections;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Chapter 5 flow (user 2026-11-29) on <c>Level_C5_Monument</c>:
    /// <list type="bullet">
    /// <item>the day ending's "return to the hall" keeps the world (latches, time), lands on the hall's south platform,
    /// and Continue (a reload) lands there again; "replay from the start" clears it; the night ending offers neither;</item>
    /// <item>the hall's three lock ticks and the crypt door's crescent follow the latches, with the HUD lines;</item>
    /// <item>the east wing's E4 crescent flashes only when E4 eclipses E1's moon disc at night.</item>
    /// </list>
    /// The endings are reached by teleporting onto the goals, and the latches are set directly: earning them is the
    /// robots' job (<c>LevelC5MonumentPlayTests</c>, <c>LevelC5NightPlayTests</c>).
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC5FlowPlayTests : LevelRobotFixture
    {
        protected override string SceneName => LevelC5MonumentAutoplay.Id;

        static readonly Vector3 DayGoal = new Vector3(0f, 8f, 126f), NightGoal = new Vector3(0f, 7.3f, 99.5f);
        /// <summary>cp_h's spawn in the world: Room_H1 at y −9, the spawn 9 m up on the south platform.</summary>
        static readonly Vector3 HallSpawn = new Vector3(0f, 0f, -12f);

        UiLanguage m_Language;
        RotationComfort m_Comfort;

        public override void Setup()
        {
            base.Setup();
            m_Language = UiText.Language;
            m_Comfort = ComfortSettings.Rotation;
            UiText.Language = UiLanguage.English;
            ComfortSettings.Rotation = RotationComfort.Smooth;
            s_Lines.Clear();
            Application.logMessageReceived += OnLog;
        }

        public override void TearDown()
        {
            Application.logMessageReceived -= OnLog;
            UiText.Language = m_Language;
            ComfortSettings.Rotation = m_Comfort;
            base.TearDown();
        }

        static NightDirector Night => NightDirector.Active;
        static PowerLatch Latches => Graph.Latch;
        static CheckpointDirector Checkpoints => Object.FindAnyObjectByType<CheckpointDirector>();

        static void Latch(params string[] ids)
        {
            Graph.RestoreLatches(ids);
            Assert.AreEqual(ids.Length, Latches.LatchedCount);
        }

        IEnumerator CompleteAt(Vector3 goal, bool night)
        {
            if (night) Night.SetTimeForTest(TimeOfDay.Night);
            Motor.Teleport(goal, Quaternion.identity);
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Complete, ChapterOutroDirector.MoveSeconds + 4f);
            Assert.AreEqual(PuzzleState.Complete, Puzzle.State);
            Assert.AreEqual(night, Puzzle.NightEnding);
            yield return WaitUntil(() => Menu.ChapterCompleteVisible, 2f);
            Assert.IsTrue(Menu.ChapterCompleteVisible);
        }

        static bool CheckpointStored(out string json) =>
            CheckpointStore.TryLoad(Checkpoints.LevelId, Checkpoints.LayoutHash, out json);

        // ------------------------------------------------------------------------------------ return to the hall

        [UnityTest, AllowStuck("teleported to the goal")]
        public IEnumerator DayEnding_ReturnToHall_KeepsTheWorld_AndContinueLandsInTheHall()
        {
            yield return LoadAndSettle();
            string start = World();
            ChangeTheWorld();
            yield return null;
            string solved = World();
            Assert.AreNotEqual(start, solved);
            StringAssert.Contains("F_S1,F_S2,F_W1", solved);
            StringAssert.Contains("M_H=30.00", solved);
            Object.FindAnyObjectByType<ScannerView>().Open = true; // must not stay over the outro / completion band
            yield return CompleteAt(DayGoal, night: false);
            HudCinematicPlayTests.AssertHidden(Hud, true, "on the completion band");
            Assert.IsFalse(Object.FindAnyObjectByType<ScannerView>().IsVisible);
            Assert.IsTrue(Menu.ReturnToExploreVisible, "the day ending offers the hall");
            Assert.IsTrue(GameProgress.Current.IsChapterCompleted("ch5"), "the chapter is completed as before");
            Assert.IsTrue(CheckpointStored(out _), "the completed world is kept as the hall checkpoint");

            Menu.ChooseReturnToExplore();
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Playing && !Puzzle.FadingIn, 4f);
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State);
            Assert.AreEqual(1, Puzzle.ReturnCount);
            Assert.IsFalse(Puzzle.Outro.IsPlaying, "the camera is back on the player");
            yield return WaitSeconds(0.3f);
            Assert.AreEqual("Room_H1", RoomName);
            HudCinematicPlayTests.AssertHidden(Hud, false, "back in the hall");
            Assert.Less(Vector3.Distance(Motor.FeetPosition, HallSpawn), 0.6f, $"on the south platform (feet {Motor.FeetPosition})");
            Assert.AreEqual(2, Latches.LatchedCount, "the mechanisms stay");
            Assert.AreEqual(solved, World(), "every solved puzzle stays");
            Assert.IsTrue(Latches.IsLatched("Sensor_W4") && Latches.IsLatched("Plate_E5"));
            Assert.AreEqual(TimeOfDay.Day, Night.Current);
            StringAssert.Contains("Back in the domed hall", Hud.ToastText);
            Assert.AreEqual(LevelC5MonumentAutoplay.Id, GameProgress.Current.CurrentLevel, "Continue opens chapter 5");
            Assert.IsTrue(GameProgress.Current.IsChapterCompleted("ch5"), "still completed");
            Assert.IsTrue(CheckpointStored(out string json));
            StringAssert.Contains("\"cp_h\"", json);
            yield return WaitSeconds(2f);
            Assert.AreEqual(1, Puzzle.CompletionCount, "standing on the platform does not complete again");
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State);
            Assert.AreEqual("Room_H1", RoomName);
            // …and the goal still works a second time, with the choice offered again.
            yield return CompleteAt(DayGoal, night: false);
            Assert.AreEqual(2, Puzzle.CompletionCount);
            Assert.IsTrue(Menu.ReturnToExploreVisible);
            Menu.ChooseReturnToExplore();
            yield return WaitUntil(() => Puzzle.ReturnCount == 2 && Puzzle.State == PuzzleState.Playing, 4f);
            Assert.AreEqual(2, Puzzle.ReturnCount);

            // Continue = the level loaded again: the stored hall checkpoint, the latches with it.
            yield return LoadAndSettle();
            Assert.AreEqual("cp_h", Checkpoints.LoadedCheckpoint);
            Assert.AreEqual("Room_H1", RoomName);
            Assert.AreEqual(2, Latches.LatchedCount, "the latches come back with it");
            Assert.AreEqual(solved, World(), "and every solved puzzle");
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State);
            yield return AssertCanMove();
        }

        [UnityTest, AllowStuck("teleported to the goal")]
        public IEnumerator DayEnding_MainMenuThenContinue_AlsoLandsInTheHall()
        {
            yield return LoadAndSettle();
            Latch(LevelC5NightAutoplay.Locks);
            yield return CompleteAt(DayGoal, night: false);
            // No choice made (Main Menu / quit from the band): the level still continues in the hall.
            yield return LoadAndSettle();
            Assert.AreEqual("cp_h", Checkpoints.LoadedCheckpoint);
            Assert.AreEqual(3, Latches.LatchedCount);
            Assert.AreEqual(LevelC5MonumentAutoplay.Id, GameProgress.Current.CurrentLevel);
        }

        [UnityTest, AllowStuck("teleported to the goal")]
        public IEnumerator DayEnding_ReplayFromStart_ClearsEverything()
        {
            yield return LoadAndSettle();
            string start = World();
            ChangeTheWorld();
            Latch(LevelC5NightAutoplay.Locks);
            yield return CompleteAt(DayGoal, night: false);
            Menu.ChooseReplayFromStart();
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Playing && !Puzzle.FadingIn, 4f);
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State);
            Assert.AreEqual(0, Puzzle.ReturnCount);
            yield return WaitSeconds(0.3f);
            Assert.AreEqual("Room_S1", RoomName, "the level start");
            Assert.AreEqual(0, Latches.LatchedCount, "no latches");
            Assert.AreEqual(start, World(), "the whole world is back at its start");
            Assert.AreEqual(TimeOfDay.Day, Night.Current);
            Assert.IsFalse(File.Exists(CheckpointStore.FilePath), "no checkpoint");
            Assert.IsTrue(GameProgress.Current.IsChapterCompleted("ch5"), "the completion record stays");

            yield return LoadAndSettle();
            Assert.IsNull(Checkpoints.LoadedCheckpoint, "Continue starts from the entrance");
            Assert.AreEqual(0, Latches.LatchedCount);
        }

        [UnityTest, AllowStuck("teleported to the goal")]
        public IEnumerator NightEnding_ReturnToHall_StaysNight_KeepsStars_AndContinueLandsInTheHall()
        {
            yield return LoadAndSettle();
            Latch(LevelC5NightAutoplay.Locks);
            Night.SetTimeForTest(TimeOfDay.Night);
            Night.LightStarForTest("Star_E");
            yield return CompleteAt(NightGoal, night: true);
            Assert.IsTrue(GameProgress.Current.C5NightEnding, "the night ending is recorded as before");
            Assert.IsTrue(GameProgress.Current.IsChapterCompleted("ch5"));
            Assert.IsTrue(Menu.ReturnToExploreVisible, "the night ending offers the hall too");
            Assert.IsTrue(CheckpointStored(out string saved));
            StringAssert.Contains("\"cp_h\"", saved);

            Menu.ChooseReturnToExplore();
            yield return WaitUntil(() => Puzzle.ReturnCount == 1 && Puzzle.State == PuzzleState.Playing, 4f);
            Assert.AreEqual(1, Puzzle.ReturnCount);
            yield return WaitSeconds(0.3f);
            Assert.AreEqual("Room_H1", RoomName);
            Assert.Less(Vector3.Distance(Motor.FeetPosition, HallSpawn), 0.6f);
            Assert.AreEqual(TimeOfDay.Night, Night.Current, "still night");
            CollectionAssert.AreEqual(new[] { "Star_E" }, Night.Stars.Sorted());
            Assert.AreEqual(3, Latches.LatchedCount);
            yield return WaitSeconds(2f);
            Assert.AreEqual(1, Puzzle.CompletionCount, "no second ending from the platform");
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State);

            yield return LoadAndSettle(); // quit + Continue
            Assert.AreEqual("cp_h", Checkpoints.LoadedCheckpoint);
            Assert.AreEqual("Room_H1", RoomName);
            Assert.AreEqual(TimeOfDay.Night, Night.Current);
            CollectionAssert.AreEqual(new[] { "Star_E" }, Night.Stars.Sorted());
            Assert.AreEqual(3, Latches.LatchedCount);
            Assert.IsTrue(GameProgress.Current.C5NightEnding);
        }

        [UnityTest, AllowStuck("teleported to the goals")]
        public IEnumerator NightThenDay_AndDayThenNight_BothEndingsFromTheHall()
        {
            yield return LoadAndSettle();
            Latch(LevelC5NightAutoplay.Locks);
            yield return CompleteAt(NightGoal, night: true);
            Menu.ChooseReturnToExplore();
            yield return WaitUntil(() => Puzzle.ReturnCount == 1 && Puzzle.State == PuzzleState.Playing, 4f);
            // …then the day goal (reached at night here): the day screen, still offering the hall.
            yield return CompleteAt(DayGoal, night: false);
            Assert.AreEqual(2, Puzzle.CompletionCount);
            Assert.IsTrue(GameProgress.Current.C5NightEnding, "the night record stays");
            Assert.IsTrue(Menu.ReturnToExploreVisible);
            Menu.ChooseReturnToExplore();
            yield return WaitUntil(() => Puzzle.ReturnCount == 2 && Puzzle.State == PuzzleState.Playing, 4f);
            Assert.AreEqual(2, Puzzle.ReturnCount);
            Assert.AreEqual(3, Latches.LatchedCount);
            // …and the night one again.
            yield return CompleteAt(NightGoal, night: true);
            Assert.AreEqual(3, Puzzle.CompletionCount);
            Assert.IsTrue(Menu.ReturnToExploreVisible);
            Menu.ChooseReturnToExplore();
            yield return WaitUntil(() => Puzzle.ReturnCount == 3 && Puzzle.State == PuzzleState.Playing, 4f);
            Assert.AreEqual(TimeOfDay.Night, Night.Current);
            Assert.IsTrue(CheckpointStored(out _));
        }

        [UnityTest, AllowStuck("teleported to the goal")]
        public IEnumerator NightEnding_ReplayFromStart_ClearsEverything_ButKeepsTheRecord()
        {
            yield return LoadAndSettle();
            Latch(LevelC5NightAutoplay.Locks);
            Night.SetTimeForTest(TimeOfDay.Night);
            Night.LightStarForTest("Star_E");
            yield return CompleteAt(NightGoal, night: true);
            Menu.ChooseReplayFromStart();
            yield return WaitUntil(() => Puzzle.ResetCount == 1 && Puzzle.State == PuzzleState.Playing, 4f);
            Assert.AreEqual(1, Puzzle.ResetCount);
            Assert.IsFalse(File.Exists(CheckpointStore.FilePath));
            Assert.AreEqual(TimeOfDay.Day, Night.Current);
            Assert.AreEqual(0, Night.Stars.Count);
            Assert.AreEqual(0, Latches.LatchedCount);
            Assert.IsFalse(Puzzle.NightEnding);
            Assert.IsTrue(GameProgress.Current.C5NightEnding, "the ending's record (night menu) is kept");
        }

        [UnityTest, AllowStuck("teleported to the goal")]
        public IEnumerator DayEnding_PlayAgainReset_DoesNotBringTheOldWorldBack()
        {
            yield return LoadAndSettle();
            Latch(LevelC5NightAutoplay.Locks);
            yield return CompleteAt(DayGoal, night: false);
            Assert.IsTrue(CheckpointStored(out _));
            Puzzle.RequestPlayerReset(); // the reset key on the completion screen
            yield return WaitUntil(() => Puzzle.ResetCount == 1 && Puzzle.State == PuzzleState.Playing, 4f);
            Assert.AreEqual(1, Puzzle.ResetCount);
            Assert.IsFalse(File.Exists(CheckpointStore.FilePath));
        }

        [UnityTest, AllowStuck("teleported to the goal")]
        public IEnumerator DayEndingAtNight_KeepsStarsAndNight_AcrossReturnAndContinue()
        {
            yield return LoadAndSettle();
            Latch(LevelC5NightAutoplay.Locks);
            Night.SetTimeForTest(TimeOfDay.Night);
            Night.LightStarForTest("Star_E");
            Motor.Teleport(DayGoal, Quaternion.identity);
            yield return WaitUntil(() => Menu.ReturnToExploreVisible, ChapterOutroDirector.MoveSeconds + 6f);
            Assert.IsFalse(Puzzle.NightEnding, "the day goal, reached at night");
            Menu.ChooseReturnToExplore();
            yield return WaitUntil(() => Puzzle.ReturnCount == 1 && Puzzle.State == PuzzleState.Playing, 4f);
            Assert.AreEqual(TimeOfDay.Night, Night.Current);
            CollectionAssert.AreEqual(new[] { "Star_E" }, Night.Stars.Sorted());

            yield return LoadAndSettle();
            Assert.AreEqual("cp_h", Checkpoints.LoadedCheckpoint);
            Assert.AreEqual(TimeOfDay.Night, Night.Current);
            CollectionAssert.AreEqual(new[] { "Star_E" }, Night.Stars.Sorted());
            Assert.AreEqual(3, Latches.LatchedCount);
        }

        // ------------------------------------------------------------------------------------ E1 return cue

        static readonly Vector3 InE2 = new Vector3(56f, 0f, 0f), InE1 = new Vector3(34f, 0f, 0f), InH1 = new Vector3(0f, 0f, -12f);
        static ReturnCue Cue => Object.FindAnyObjectByType<ReturnCue>();
        static RoomShell Shell(string id) => Graph.Rooms.Single(r => r.RoomId == id);

        IEnumerator Cross(Vector3 from, string fromRoom, Vector3 to, string toRoom)
        {
            Motor.Teleport(from, Quaternion.identity);
            yield return WaitUntil(() => RoomName == fromRoom, 2f);
            Assert.AreEqual(fromRoom, RoomName);
            yield return WaitSeconds(0.1f);
            Motor.Teleport(to, Quaternion.identity);
            yield return WaitUntil(() => RoomName == toRoom, 2f);
            Assert.AreEqual(toRoom, RoomName);
            yield return WaitSeconds(0.2f);
        }

        [UnityTest, AllowStuck("teleported through the east wing")]
        public IEnumerator ReturnCue_OnlyOnTheWayBack_WithE3AtDouble_OncePerRun()
        {
            yield return LoadAndSettle();
            ReturnCue cue = Cue;
            Assert.IsNotNull(cue);
            Assert.IsFalse(cue.Glow.GetComponent<Collider>(), "presentation only");
            Assert.AreEqual(4, cue.Frame.Length);
            Assert.IsTrue(cue.Frame.All(f => !f.enabled && f.GetComponent<Collider>() == null), "hidden, no colliders");
            int cued = 0;
            ReturnCue.Cued += () => cued++;

            // Outbound (from the hall): never, even with everything in place.
            Latch("Plate_E5");
            Shell("Room_E3").PlaceSavedScale(ScaleLevel.Double);
            yield return Cross(InH1, "Room_H1", InE1, "Room_E1");
            Assert.AreEqual(0, cue.CueCount, "outbound");

            // Back from E2 with E3 at ×1: no.
            Shell("Room_E3").PlaceSavedScale(ScaleLevel.One);
            yield return Cross(InE2, "Room_E2", InE1, "Room_E1");
            Assert.AreEqual(0, cue.CueCount, "E3 is not ×2");
            Shell("Room_E3").PlaceSavedScale(ScaleLevel.Half);
            yield return Cross(InE2, "Room_E2", InE1, "Room_E1");
            Assert.AreEqual(0, cue.CueCount, "E3 at ×½");

            // Back from E2 with E3 at ×2 and the wing done: once.
            Shell("Room_E3").PlaceSavedScale(ScaleLevel.Double);
            yield return Cross(InE2, "Room_E2", InE1, "Room_E1");
            Assert.AreEqual(1, cue.CueCount);
            Assert.AreEqual(1, cued);
            Assert.IsTrue(cue.Playing);
            yield return WaitUntil(() => cue.Level > 0.3f, 2f);
            Assert.Greater(cue.Glow.intensity, 0f);
            Assert.IsTrue(cue.Frame.All(f => f.enabled), "the window rim glows");
            Assert.IsTrue(cue.Chime.isPlaying || cue.Chime.time > 0f || !cue.Playing);
            Assert.AreEqual(ScaleLevel.Double, Shell("Room_E3").CurrentScale, "no puzzle state touched");
            Assert.IsTrue(Latches.IsLatched("Plate_E5"));
            yield return WaitUntil(() => !cue.Playing, ReturnCue.Seconds + 1f);
            Assert.IsFalse(cue.Glow.enabled);
            Assert.IsTrue(cue.Frame.All(f => !f.enabled));

            // Not again in the same run.
            yield return Cross(InE2, "Room_E2", InE1, "Room_E1");
            Assert.AreEqual(1, cue.CueCount, "once per run");

            // The reset key resets the zone: still the same run, still spent.
            Puzzle.RequestPlayerReset();
            yield return WaitUntil(() => Puzzle.ZoneResetCount == 1 && Puzzle.State == PuzzleState.Playing, 4f);
            Assert.AreEqual(1, Puzzle.ZoneResetCount);
            Assert.IsTrue(cue.Spent, "a zone reset is the same run");
            Assert.AreEqual(ScaleLevel.One, Shell("Room_E3").CurrentScale, "the zone reset put E3 back");
            Assert.IsFalse(cue.Playing);

            // Restarting the level is a new run: armed again, and it still asks for E3 at ×2.
            Puzzle.RequestRestart();
            yield return WaitUntil(() => Puzzle.ResetCount == 1 && Puzzle.State == PuzzleState.Playing, 4f);
            Assert.IsFalse(cue.Spent);
            yield return Cross(InE2, "Room_E2", InE1, "Room_E1");
            Assert.AreEqual(1, cue.CueCount, "E3 at ×1 after the restart");
            Latch("Plate_E5");
            Shell("Room_E3").PlaceSavedScale(ScaleLevel.Double);
            yield return Cross(InE2, "Room_E2", InE1, "Room_E1");
            Assert.AreEqual(2, cue.CueCount, "a new run cues again");
        }

        [UnityTest, AllowStuck("teleported through the east wing and to the goal")]
        public IEnumerator ReturnCue_NeedsTheWingDone_AndALoadedCheckpointStillNeedsTheCrossing()
        {
            yield return LoadAndSettle();
            Shell("Room_E3").PlaceSavedScale(ScaleLevel.Double);
            yield return Cross(InE2, "Room_E2", InE1, "Room_E1");
            Assert.AreEqual(0, Cue.CueCount, "Plate_E5 not latched");

            // Saved with everything in place, then loaded: standing in E1 does not cue; the crossing does.
            Latch(LevelC5NightAutoplay.Locks);
            yield return CompleteAt(DayGoal, night: false);
            Menu.ChooseReturnToExplore(); // saves cp_h with the world as it is (E3 at ×2)
            yield return WaitUntil(() => Puzzle.ReturnCount == 1 && Puzzle.State == PuzzleState.Playing, 4f);
            Assert.AreEqual(0, Cue.CueCount, "the return to the hall is not an E2 → E1 crossing");
            yield return LoadAndSettle();
            Assert.AreEqual("cp_h", Checkpoints.LoadedCheckpoint);
            Assert.AreEqual(ScaleLevel.Double, Shell("Room_E3").CurrentScale, "restored");
            Assert.AreEqual(0, Cue.CueCount);
            Motor.Teleport(InE1, Quaternion.identity);
            yield return WaitUntil(() => RoomName == "Room_E1", 2f);
            yield return WaitSeconds(0.3f);
            Assert.AreEqual(0, Cue.CueCount, "arriving by teleport / load is not a return");
            yield return Cross(InE2, "Room_E2", InE1, "Room_E1");
            Assert.AreEqual(1, Cue.CueCount);
        }

        [UnityTest, AllowStuck("teleported through the east wing")]
        public IEnumerator ReturnCue_ReducedMotion_IsOneSlowSwell()
        {
            ComfortSettings.Rotation = RotationComfort.ReducedMotion;
            yield return LoadAndSettle();
            Latch("Plate_E5");
            Shell("Room_E3").PlaceSavedScale(ScaleLevel.Double);
            yield return Cross(InE2, "Room_E2", InE1, "Room_E1");
            Assert.AreEqual(1, Cue.CueCount);
            float last = -1f;
            int turns = 0;
            bool rising = true;
            while (Cue.Playing)
            {
                float l = Cue.Level;
                if (last >= 0f && rising && l < last - 1e-4f) { rising = false; turns++; }
                else if (last >= 0f && !rising && l > last + 1e-4f) { rising = true; turns++; }
                last = l;
                yield return null;
            }
            Assert.LessOrEqual(turns, 1, "no flicker: one rise, one fall");
        }

        // ------------------------------------------------------------------------------------ title and scanner

        [UnityTest]
        public IEnumerator Title_SitsInTheLowerLeft_OnItsOwnGround()
        {
            yield return SceneManager.LoadSceneAsync(SceneName);
            yield return WaitUntil(() => Object.FindAnyObjectByType<ChapterView>()?.IsShowing == true, 5f);
            ChapterView card = Object.FindAnyObjectByType<ChapterView>();
            Assert.IsTrue(card.IsShowing);
            yield return WaitSeconds(0.6f);
            VisualElement root = card.GetComponent<UIDocument>().rootVisualElement, layer = root.Q("chapter-card");
            Assert.IsTrue(layer.ClassListContains(ChapterView.CornerClass));
            Rect screen = layer.worldBound, band = layer.Q(className: "chapter-card-band").worldBound;
            Assert.Less(band.xMax, screen.center.x, $"left half ({band} in {screen})");
            Assert.Greater(band.yMin, screen.center.y, $"lower half ({band} in {screen})");
            Assert.Greater(band.width, 100f);
            Assert.AreEqual(0f, layer.resolvedStyle.backgroundColor.a, 1e-3f, "the view is not dimmed");
            Assert.That(layer.Q(className: "chapter-card-band").resolvedStyle.backgroundColor.a, NUnit.Framework.Is.InRange(0.4f, 0.8f));
        }

        [UnityTest, AllowStuck("teleported into the crypt")]
        public IEnumerator Scanner_SaysWhichLevel_AndDrawsTheCryptUnderTheHall()
        {
            yield return LoadAndSettle();
            var scanner = Object.FindAnyObjectByType<ScannerView>();
            Motor.Teleport(HallSpawn, Quaternion.identity);
            yield return WaitUntil(() => RoomName == "Room_H1", 2f);
            scanner.Toggle();
            scanner.Toggle();
            Assert.IsTrue(scanner.ShowingMap);
            yield return WaitSeconds(0.4f);
            Assert.AreEqual(MonumentPlan.Main, scanner.Plan.PlayerStorey);
            StringAssert.Contains("YOU ARE ON · HALL LEVEL", scanner.Text);
            Assert.IsFalse(scanner.Section.Rooms.Any(r => r.RoomId == "Room_D2"), "no crypt before it is known");

            Motor.Teleport(new Vector3(11f, -20f, -12f), Quaternion.identity); // D2, past the well
            yield return WaitUntil(() => RoomName == "Room_D2", 2f);
            yield return WaitSeconds(0.4f);
            Assert.AreEqual(MonumentPlan.Crypt, scanner.Plan.Storey);
            StringAssert.Contains("YOU ARE ON · CRYPT LEVEL, UNDER THE DOMED HALL", scanner.Text);
            MonumentPlan.SectionRoom hall = scanner.Section.Rooms.Single(r => r.RoomId == "Room_H1");
            MonumentPlan.SectionRoom crypt = scanner.Section.Rooms.Single(r => r.RoomId == "Room_D2");
            Assert.IsTrue(crypt.Current);
            Assert.GreaterOrEqual(crypt.Rect.yMin, hall.Rect.yMax);
            Assert.IsTrue(crypt.Rect.Contains(scanner.Section.Player + Vector2.down * 0.5f));
            StringAssert.Contains("cut D2 current", scanner.MapText);

            scanner.OnCycle(1);
            yield return WaitSeconds(0.4f);
            StringAssert.Contains("Showing · HALL LEVEL", scanner.Text);
            StringAssert.Contains("YOU ARE ON · CRYPT LEVEL", scanner.Text, "browsing does not move the player");
        }

        // ------------------------------------------------------------------------------------ hall lock marks

        [UnityTest, AllowStuck("teleported around the hall")]
        public IEnumerator HallMarks_FollowTheLatches_CryptMoonLightsWhenAllThree()
        {
            yield return LoadAndSettle();
            NightLockMarkers marks = NightLockMarkers.Active;
            Assert.IsNotNull(marks);
            Assert.AreEqual("Socket_H1_D", marks.DoorSocketId);
            Assert.AreEqual(3, marks.Ticks.Count);
            CollectionAssert.AreEquivalent(LevelC5NightAutoplay.Locks, marks.Locks);
            CollectionAssert.AreEquivalent(new[] { "W", "E", "D" }, marks.LockZones);
            RoomShell hall = Graph.Rooms.First(r => r.RoomId == "Room_H1");
            foreach (MeshRenderer r in marks.Ticks.Append(marks.Moon))
            {
                Assert.IsTrue(r.transform.IsChildOf(hall.transform), r.name);
                Assert.IsNull(r.GetComponent<Collider>(), $"{r.name}: no collider");
                Assert.IsTrue(r.bounds.center.z > -16.05f && r.bounds.center.z < -15.9f, $"{r.name} on the south wall's hall face ({r.bounds.center})");
                Assert.Less(Mathf.Abs(r.bounds.center.x - 11f), 3f, $"{r.name} by the crypt door");
            }
            Assert.IsEmpty(hall.GetComponentsInChildren<Collider>(true).Where(c => c.name.StartsWith("NightLock")), "renderers only");
            // Geography: the west wing's tick lies west of the east wing's.
            MeshRenderer west = marks.Ticks[marks.Locks.ToList().IndexOf("Sensor_W4")], east = marks.Ticks[marks.Locks.ToList().IndexOf("Plate_E5")];
            Assert.Less(west.bounds.center.x, east.bounds.center.x);
            Assert.IsTrue(marks.Ticks.All(t => Brass(t, false)) && Carved(marks.Moon), "all dark at the start");
            foreach (MeshRenderer r in marks.Ticks.Append(marks.Moon))
            {
                Material m = r.sharedMaterial;
                Assert.AreEqual("NullSpace/SHD_GlyphRecess", m.shader.name, $"{r.name}: cut into the stone, not painted on");
                Assert.That(m.GetFloat("_Depth"), NUnit.Framework.Is.InRange(0.02f, 0.03f), "a 2-3 cm groove");
            }
            Assert.IsTrue(marks.Ticks.All(t => t.sharedMaterial.GetFloat("_Inlay") > 0.5f && t.sharedMaterial.GetFloat("_InlayDepth") > 0f
                && Mathf.Abs(t.sharedMaterial.GetFloat("_Metallic") - 0.9f) < 1e-3f && Mathf.Abs(t.sharedMaterial.GetFloat("_Roughness") - 0.35f) < 1e-3f),
                "brass PBR strips set a little below the face");
            Assert.AreEqual(1f, marks.Moon.sharedMaterial.GetFloat("_Shape"), "the moon is a crescent");

            Latch("Sensor_W4");
            yield return null;
            yield return null;
            Assert.IsTrue(Brass(west, true));
            Assert.IsTrue(Brass(east, false));
            Assert.IsTrue(Carved(marks.Moon));
            Assert.IsFalse(marks.AllLatched);

            // Near the crypt door by day: which wings are still unlit.
            Motor.Teleport(marks.DoorSill + new Vector3(-1.5f, 0f, 2f), Quaternion.identity);
            yield return WaitUntil(() => marks.ApproachCount == 1, 2f);
            Assert.AreEqual(1, marks.ApproachCount);
            StringAssert.StartsWith("Light all three mechanisms, then return to the hall through the crypt door: night will fall. Still unlit: ", Hud.ToastText);
            StringAssert.Contains("EAST SCALE PAVILIONS", Hud.ToastText);
            StringAssert.Contains("LOWER CRYPT", Hud.ToastText);
            StringAssert.DoesNotContain("WEST LIBRARY", Hud.ToastText, "the lit wing is not listed");
            yield return WaitSeconds(0.5f);
            Assert.AreEqual(1, marks.ApproachCount, "once per approach");

            Latch(LevelC5NightAutoplay.Locks); // the last lock latches by day, wherever the player is
            yield return null;
            yield return null;
            Assert.AreEqual(1, marks.AllLitCount);
            Assert.IsTrue(marks.AllLatched);
            Assert.IsTrue(marks.Ticks.All(t => Brass(t, true)));
            Assert.IsTrue(Glowing(marks.Moon), "the crypt door's crescent lights");
            Assert.AreEqual("All three mechanisms are lit. Return to the hall through the crypt door and night will fall.", Hud.ToastText);
            UiText.Language = UiLanguage.Chinese;
            Assert.AreEqual("三处机关都已点亮。从墓室门回到大厅，就会入夜。", Hud.ToastText);
            UiText.Language = UiLanguage.English;

            // Walk off and back: the approach line now says the same.
            Motor.Teleport(HallSpawn, Quaternion.identity);
            yield return WaitSeconds(0.3f);
            Motor.Teleport(marks.DoorSill + new Vector3(-1.5f, 0f, 2f), Quaternion.identity);
            yield return WaitUntil(() => marks.ApproachCount == 2, 2f);
            StringAssert.StartsWith("All three mechanisms are lit", Hud.ToastText);

            // A full restart releases the latches: carved again, and no "all lit" line.
            Puzzle.RequestRestart(); // only queued: still Playing until the next Update
            yield return WaitUntil(() => Puzzle.ResetCount == 1 && Puzzle.State == PuzzleState.Playing, 4f);
            Assert.AreEqual(1, Puzzle.ResetCount);
            yield return null;
            Assert.IsTrue(marks.Ticks.All(t => Brass(t, false)) && Carved(marks.Moon));
            Assert.AreEqual(1, marks.AllLitCount);
        }

        [UnityTest]
        public IEnumerator Marks_StoneLight_IsTheCompiledWallsOwn_MeasuredAtGeneration()
        {
            yield return LoadAndSettle();
            GlyphFillTable table = GlyphFillTable.Find();
            Assert.IsNotNull(table, "the generator measured the walls");
            NightLockMarkers marks = NightLockMarkers.Active;
            var glyphs = Object.FindAnyObjectByType<EclipseGlyphs>();
            MeshRenderer[] all = marks.Ticks.Append(marks.Moon).Append(glyphs.WatchGlyph).Append(glyphs.ActGlyph).ToArray();
            Assert.AreEqual(all.Length, table.Entries.Count);
            foreach (MeshRenderer r in all)
            {
                Assert.IsTrue(table.TryGet(r.name, out GlyphFillTable.Entry e), r.name);
                Assert.IsFalse(e.fallback, $"{r.name}: measured, not the fallback");
                // the compiled room it was measured from is the one in the project now (a recompile re-measures)
                string folder = $"Assets/_Project/Art/CompiledBoullee/Level_C5_Monument/{e.roomId}";
                string expected = Hash($"{folder}/manifest.json");
                // rooms with a night shell (H1, E1, E4) are measured in both looks
                if (Object.FindObjectsByType<NullSpace.Rendering.BoulleeHallVariant>(FindObjectsSortMode.None).Any(h => h.RoomId == e.roomId))
                    expected += "|" + Hash($"{folder}@Night/manifest.json");
                Assert.AreEqual(expected, e.hash, $"{r.name}: measured from the current compiled room");
                Assert.IsTrue(e.day.maxColorComponent > 0.01f && e.day.maxColorComponent < 50f, $"{r.name} day {e.day}");
                Assert.IsTrue(e.night.maxColorComponent > 1e-4f, $"{r.name} night {e.night}");
                Assert.AreEqual(e.day, MonumentGlyphs.FillOf(r, false), $"{r.name}: the groove uses it");
                Assert.AreEqual(e.night, MonumentGlyphs.FillOf(r, true));
            }
            table.TryGet(NightLockMarkers.MoonName, out GlyphFillTable.Entry moon);
            Assert.Less(moon.night.maxColorComponent, moon.day.maxColorComponent * 0.7f, "the hall's night shell is darker than its day");

            // The hall's night shell switches the marks to the night light.
            var hall = Object.FindObjectsByType<NullSpace.Rendering.BoulleeHallVariant>(FindObjectsSortMode.None).First(h => h.RoomId == "Room_H1");
            Assert.AreEqual(0f, marks.Moon.sharedMaterial.GetFloat("_NightMix"));
            Night.SetTimeForTest(TimeOfDay.Night);
            yield return null;
            yield return null;
            Assert.IsTrue(hall.Night);
            Assert.AreEqual(1f, marks.Moon.sharedMaterial.GetFloat("_NightMix"));
            Assert.IsTrue(marks.Ticks.All(t => t.sharedMaterial.GetFloat("_NightMix") == 1f));
            Assert.AreEqual(1f, glyphs.ActGlyph.sharedMaterial.GetFloat("_NightMix"), "no hall look: the level's night");
            Night.SetTimeForTest(TimeOfDay.Day);
            yield return null;
            yield return null;
            Assert.AreEqual(0f, marks.Moon.sharedMaterial.GetFloat("_NightMix"));
        }

        static string Hash(string manifest)
        {
            string text = File.ReadAllText(manifest);
            var m = System.Text.RegularExpressions.Regex.Match(text, "\"hash\":\\s*\"([0-9a-f]+)\"");
            Assert.IsTrue(m.Success, manifest);
            return m.Groups[1].Value;
        }

        [UnityTest, AllowStuck("teleported to the goal")]
        public IEnumerator HallMarks_LoadedLatches_LightTheMarksWithoutTheLine()
        {
            yield return LoadAndSettle();
            Latch(LevelC5NightAutoplay.Locks);
            yield return CompleteAt(DayGoal, night: false); // saves the hall checkpoint with all three
            yield return LoadAndSettle();
            NightLockMarkers marks = NightLockMarkers.Active;
            Assert.AreEqual("cp_h", Checkpoints.LoadedCheckpoint);
            Assert.IsTrue(marks.AllLatched);
            Assert.IsTrue(Glowing(marks.Moon));
            Assert.AreEqual(0, marks.AllLitCount, "a load lights the marks but is not 'the last one just latched'");
        }

        /// <summary>A strip's brass and glow (colours within rounding: gamma / linear on the way in and out).</summary>
        static bool Brass(Renderer r, bool lit)
        {
            Color c = MonumentGlyphs.BrassOf(r), expected = lit ? MonumentGlyphs.BrassLit : MonumentGlyphs.BrassDark;
            return Mathf.Abs(c.r - expected.r) < 1e-3f && Mathf.Abs(c.g - expected.g) < 1e-3f && Mathf.Abs(c.b - expected.b) < 1e-3f
                && Mathf.Abs(MonumentGlyphs.GlowOf(r) - (lit ? 1f : 0f)) < 1e-3f;
        }

        static bool Carved(Renderer r) => MonumentGlyphs.GlowOf(r) < 1e-3f;
        static bool Glowing(Renderer r) => MonumentGlyphs.GlowOf(r) > 0.999f;

        /// <summary>Solved puzzles off their start state: a real figure, a turned mirror, a scaled room, two locks.</summary>
        static void ChangeTheWorld()
        {
            Latch("Sensor_W4", "Plate_E5");
            AnamorphSystem.Find().ApplyRealFigures(new[] { "F_S1", "F_S2", "F_W1" });
            MirrorSystem.Find().ApplyYaws(new System.Collections.Generic.Dictionary<string, float> { { "M_H", 30f } });
            Graph.Rooms.First(r => r.RoomId == "Room_E2").PlaceSavedScale(ScaleLevel.Double);
            Physics.SyncTransforms();
        }

        /// <summary>Everything a checkpoint keeps (the solved state), without the player.</summary>
        static string World()
        {
            CheckpointDirector cp = Checkpoints;
            WorldSnapshot s = WorldSnapshot.Capture(Graph, MovableBody.All, cp.Layout, cp.LevelId, cp.LayoutHash, null, null, 0f, default);
            string yaws = string.Join(",", MirrorSystem.Find().CaptureYaws().OrderBy(p => p.Key).Select(p => $"{p.Key}={p.Value:F2}"));
            // Discovery also grows by standing in a room, so it is not part of "kept".
            return string.Join("\n", s.StateText().Split('\n').Where(l => !l.StartsWith("discovered ")))
                   + "\nmirrors " + yaws + "\nfigures " + string.Join(",", AnamorphSystem.Find().CaptureRealFigures())
                   + "\nlatched " + string.Join(",", Latches.Sorted()) + "\ntime " + Night.Current;
        }

        // ------------------------------------------------------------------------------------ eclipse glyphs

        [UnityTest]
        public IEnumerator EclipseGlyph_E4FlashesOnlyWhenE4EclipsesTheMoonAtNight()
        {
            yield return LoadAndSettle();
            var glyphs = Object.FindAnyObjectByType<EclipseGlyphs>();
            Assert.IsNotNull(glyphs);
            RoomShell e1 = Graph.Rooms.First(r => r.RoomId == "Room_E1"), e4 = Graph.Rooms.First(r => r.RoomId == "Room_E4");
            Assert.IsTrue(glyphs.WatchGlyph.transform.IsChildOf(e1.transform), "beside E1's moon disc");
            Assert.IsTrue(glyphs.ActGlyph.transform.IsChildOf(e4.transform), "on E4's wall (scales with the room)");
            Assert.IsTrue(new[] { glyphs.WatchGlyph, glyphs.ActGlyph }.All(g => g.sharedMaterial.shader.name == "NullSpace/SHD_GlyphRecess"
                && g.sharedMaterial.GetFloat("_Shape") == 1f), "the same crescent, cut into the stone");
            Assert.IsNull(glyphs.WatchGlyph.GetComponent<Collider>());
            Assert.IsNull(glyphs.ActGlyph.GetComponent<Collider>());
            Assert.AreEqual(e1.transform.TransformPoint(10f, 0.75f, -2.4f).x, glyphs.WatchGlyph.bounds.center.x, 0.05f, "on E1's east wall face");
            Assert.AreEqual(e4.transform.TransformPoint(-4f, 3.1f, 2f).x, glyphs.ActGlyph.bounds.center.x, 0.05f, "on E4's west wall face");
            LightSensor disc = Object.FindObjectsByType<LightSensor>(FindObjectsSortMode.None).First(s => s.Id == "Sensor_E1_Moon");
            var beams = Object.FindAnyObjectByType<LightBeamSystem>();

            // By day ×2 changes nothing on the glyph.
            yield return ScaleE4(e4, beams, ScaleLevel.Double);
            Assert.AreEqual(0, glyphs.FlashCount, "day: no flash");
            yield return ScaleE4(e4, beams, ScaleLevel.One);

            // Nightfall (immediate recompute) lights the disc, no flash.
            Night.SetTimeForTest(TimeOfDay.Night);
            yield return WaitSeconds(0.6f);
            Assert.IsTrue(disc.IsActive, "the moon reaches E1's disc at ×1");
            Assert.AreEqual(0, glyphs.FlashCount);

            // ×½ leaves the moon on the disc: no flash.
            yield return ScaleE4(e4, beams, ScaleLevel.Half);
            Assert.IsTrue(disc.IsActive);
            Assert.AreEqual(0, glyphs.FlashCount);

            // ×2 eclipses it: the E4 crescent flashes, then settles back to carved.
            yield return ScaleE4(e4, beams, ScaleLevel.Double);
            Assert.IsFalse(disc.IsActive, "×2 blocks the moon");
            Assert.AreEqual(1, glyphs.FlashCount);
            Assert.IsTrue(Carved(glyphs.WatchGlyph), "E1's stays carved");
            yield return WaitSeconds(EclipseGlyphs.FlashSeconds + 0.2f);
            Assert.IsFalse(glyphs.Flashing);
            Assert.IsTrue(Carved(glyphs.ActGlyph));
            StringAssert.Contains("eclipse_glyph", LogTail());
        }

        static IEnumerator ScaleE4(RoomShell e4, LightBeamSystem beams, ScaleLevel level)
        {
            e4.PlaceSavedScale(level);
            Physics.SyncTransforms();
            beams.Recompute();
            float peak = 0f;
            var glyphs = Object.FindAnyObjectByType<EclipseGlyphs>();
            for (float end = RobotTime + 1f; RobotTime < end;)
            {
                yield return null;
                peak = Mathf.Max(peak, glyphs.FlashLevel);
            }
            if (glyphs.FlashCount > 0 && level == ScaleLevel.Double) Assert.Greater(peak, 0.5f, "it visibly flashes");
        }

        static readonly System.Collections.Generic.List<string> s_Lines = new System.Collections.Generic.List<string>();
        static void OnLog(string message, string stack, LogType type)
        {
            if (message != null && message.StartsWith(PlaytestLog.Prefix)) s_Lines.Add(message);
        }
        static string LogTail() => string.Join("\n", s_Lines);
    }
}
