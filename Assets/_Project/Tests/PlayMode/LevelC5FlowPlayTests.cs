using System.Collections;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rendering;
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

        /// <summary>
        /// TEST SWITCH (not game behaviour): turns the real N5 night finale show (<see cref="BoulleeNightFinale"/>) off in
        /// the loaded level, for the cases that test <see cref="NightFinaleShow"/>'s hold / no-hold / time-out rules with
        /// their own holder. Disabling the component releases any hold and unhooks it from the PuzzleDirector; the next
        /// LoadAndSettle brings the show back. Every other night ending here plays the real show.
        /// </summary>
        static void TurnOffNightFinaleShowForTest()
        {
            BoulleeNightFinale show = Object.FindAnyObjectByType<BoulleeNightFinale>(FindObjectsInactive.Include);
            Assert.IsNotNull(show, "Level_C5_Monument has the N5 night finale show");
            show.enabled = false;
            Assert.IsFalse(NightFinaleShow.Busy);
        }

        IEnumerator CompleteAt(Vector3 goal, bool night)
        {
            if (night) Night.SetTimeForTest(TimeOfDay.Night);
            Motor.Teleport(goal, Quaternion.identity);
            // the night ending first plays the N5 finale show (BoulleeNightFinale holds the completion for its Seconds)
            float show = night ? BoulleeNightFinale.Seconds : 0f;
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Complete, show + ChapterOutroDirector.MoveSeconds + 4f);
            if (night) Assert.IsTrue(BoulleeNightFinale.Active != null && BoulleeNightFinale.Active.HasPlayed, "the night finale show played");
            Assert.AreEqual(PuzzleState.Complete, Puzzle.State);
            Assert.AreEqual(night, Puzzle.NightEnding);
            yield return WaitUntil(() => Menu.ChapterCompleteVisible, 2f);
            Assert.IsTrue(Menu.ChapterCompleteVisible);
        }

        static bool CheckpointStored(out string json) =>
            CheckpointStore.TryLoad(Checkpoints.LevelId, Checkpoints.LayoutHash, out json);

        // ------------------------------------------------------------------------------------ return to the hall

        [UnityTest, AllowStuck("teleported to the goal")]
        [Exhaustive] // 42 s (2026-12-03)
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
        [Exhaustive] // 37 s (2026-12-03)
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
        [Exhaustive] // 40 s (2026-12-03)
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
        [Exhaustive] // 46 s (2026-12-03)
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
        [Exhaustive] // 27 s (2026-12-03)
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
        [Exhaustive] // 25 s (2026-12-03)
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
        [Exhaustive] // 20 s (2026-12-03)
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
        [Exhaustive] // 43 s (2026-12-03)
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

        // ------------------------------------------------------------------------------------ night-star map (round 3)

        static NightStarMap Map => NightStarMap.Active;
        static readonly string[] AllStars = { "Star_D", "Star_E", "Star_H", "Star_S", "Star_W" };

        static void AssertMap(params string[] lit)
        {
            Assert.IsNotNull(Map, "the hall's star map");
            bool shown = lit.Length > 0;
            Assert.AreEqual(shown, Map.Shown, $"shown with {lit.Length} star(s)");
            foreach (MeshRenderer r in Map.AllParts) Assert.AreEqual(shown, r.enabled, r.name);
            // the chart and the route to the north door: empty grooves until every star is lit, then all at once
            float goal = AllStars.All(lit.Contains) ? NightStarMap.LitGlow : 0f;
            foreach (MeshRenderer r in Map.Goal) Assert.AreEqual(goal, MonumentGlyphs.GlowOf(r), 1e-4f, $"{r.name} with {lit.Length} star(s)");
            if (!shown) return;
            Assert.AreEqual(NightStarMap.OutlineGlow, Map.OutlineGlowNow, 1e-4f, "outline");
            foreach (string id in AllStars)
                Assert.AreEqual(lit.Contains(id) ? NightStarMap.LitGlow : NightStarMap.EmptyGlow, Map.SlotGlow(id), 1e-4f, id);
        }

        /// <summary>The route: outside every slot and spoke, inside the pilaster, ending at the north door's surround.</summary>
        static void AssertRoute(Vector3 hub)
        {
            CollectionAssert.AreEquivalent(new[] { NightStarMap.ChartName, NightStarMap.ChartInnerName,
                NightStarMap.RouteName }, Map.Goal.Select(r => r.name));
            const float half = NightStarMap.Groove * 0.5f;
            const string name = NightStarMap.RouteName;
            MeshRenderer r = Map.Goal.First(x => x.name == name);
            Vector4 box = r.sharedMaterial.GetVector("_Half"); // groove half width, half box, lower end
            float side = r.sharedMaterial.GetFloat("_Bite");
            Vector3 at = r.transform.position;
            Assert.AreEqual(-1f, side, "on the viewer's left");
            float centre = (at.x - hub.x) * side;
            Assert.Greater(centre, 0f, name);
            float upright = centre + box.y, top = at.y + box.z, bottom = at.y - box.z, end = centre + box.w;
            Assert.Less(upright + half, 3.4f, "inside the pilaster");
            foreach (MeshRenderer slot in Map.Slots)
            {
                Assert.Less(Mathf.Abs(slot.transform.position.x - hub.x) + NightStarMap.SlotRadius, upright - half - 0.1f, $"{name} outside {slot.name}");
                Assert.Less(slot.transform.position.y + NightStarMap.SlotRadius, top - half, $"{name}'s top above {slot.name}");
                Assert.Greater(slot.transform.position.y - NightStarMap.SlotRadius, bottom + half, $"{name}'s foot below {slot.name}");
            }
            Assert.AreEqual(NightStarMap.ChartRadius + half, centre - box.y, 1e-3f, "starts at the double ring");
            // the door: 2.2 m clear, 0.15 m frame, 0.26 m stone surround: its outer edge is 1.51 m from the middle, its
            // head 2.61 m above the sill; the nameplate's bed above it is narrower, so the route passes neither
            Assert.That(end, Is.InRange(1.45f, 1.505f), "the end runs under the surround's outer edge");
            Assert.That(bottom - half, Is.GreaterThan(0.5f), "above the socle");
            Assert.That(bottom + half, Is.LessThan(2.61f), "beside the door, not above it");
        }

        [UnityTest]
        [Exhaustive] // 44 s (2026-12-03)
        public IEnumerator StarMap_ChartAndRoute_LightOnlyWithAllFive_ThroughZoneReset_Load_AndRestart()
        {
            yield return LoadAndSettle();
            yield return WaitSeconds(NightStarMap.SettleSeconds);
            Motor.Teleport(InE1, Quaternion.identity);
            yield return WaitSeconds(0.3f);
            Night.SetTimeForTest(TimeOfDay.Night);
            string[] four = AllStars.Where(s => s != "Star_H").ToArray();
            foreach (string id in four) Night.LightStarForTest(id);
            Map.SnapForTest();
            AssertMap(four);
            Night.LightStarForTest("Star_H");
            yield return WaitSeconds(0.5f);
            foreach (MeshRenderer r in Map.Goal) Assert.AreEqual(0f, MonumentGlyphs.GlowOf(r), 1e-4f, "away from the hall: not yet");
            Motor.Teleport(InH1, Quaternion.identity);
            yield return WaitSeconds(0.4f);
            float[] rising = Map.Goal.Select(MonumentGlyphs.GlowOf).ToArray();
            Assert.That(rising[0], Is.InRange(0.05f, 0.95f), "fades up in front of the player");
            Assert.IsTrue(rising.All(g => Mathf.Abs(g - rising[0]) < 1e-4f), "the chart and the route together");
            yield return WaitSeconds(2.2f);
            AssertMap(AllStars);

            Motor.Teleport(InE1, Quaternion.identity);
            yield return WaitSeconds(0.3f);
            Puzzle.RequestZoneReset();
            yield return WaitUntil(() => Puzzle.ZoneResetCount > 0 && Puzzle.State == PuzzleState.Playing && !Puzzle.ResetPending, 4f);
            Assert.AreEqual(1, Puzzle.ZoneResetCount);
            yield return null;
            AssertMap(AllStars); // kept, with nothing to fade again

            // the day ending stores the hall checkpoint; Continue shows the lit chart at once
            Night.SetTimeForTest(TimeOfDay.Day);
            Motor.Teleport(DayGoal, Quaternion.identity);
            yield return WaitUntil(() => Menu.ReturnToExploreVisible, ChapterOutroDirector.MoveSeconds + 6f);
            Menu.ChooseReturnToExplore();
            yield return WaitUntil(() => Puzzle.ReturnCount == 1 && Puzzle.State == PuzzleState.Playing, 4f);
            yield return LoadAndSettle();
            Assert.AreEqual("cp_h", Checkpoints.LoadedCheckpoint);
            yield return WaitSeconds(0.1f);
            AssertMap(AllStars);

            int resets = Puzzle.ResetCount;
            Puzzle.RequestReset();
            yield return WaitUntil(() => Puzzle.ResetCount > resets && Puzzle.State == PuzzleState.Playing && !Puzzle.ResetPending, 6f);
            yield return null;
            AssertMap();
            foreach (MeshRenderer r in Map.Goal) Assert.AreEqual(0f, MonumentGlyphs.GlowOf(r), 1e-4f, "dark again");
            Night.LightStarForTest("Star_W");
            Map.SnapForTest();
            AssertMap("Star_W");
        }

        [UnityTest]
        [Exhaustive] // 22 s under load (2026-12-03)
        public IEnumerator StarMap_LaidOutLikeTheHall_AboveTheNorthDoor()
        {
            yield return LoadAndSettle();
            Assert.IsNotNull(Map);
            Assert.AreEqual("Room_H1", Map.RoomId);
            CollectionAssert.AreEquivalent(AllStars, Map.Stars, "one slot per night star");
            CollectionAssert.AreEquivalent(new[] { "D", "E", "H", "S", "W" }, Map.Zones);
            Transform hub = Map.Outline.First(r => r.name == NightStarMap.HubName).transform;
            Transform chart = Map.Goal.First(r => r.name == NightStarMap.ChartName).transform;
            Vector3 Slot(string id) => Map.Slot(id).transform.position;
            Vector3 h = hub.position;
            // the north wall, seen from the hall: east (+X) to the right, up the wall = north
            Assert.Greater(h.z, 15.8f, "on the north wall's hall face");
            Assert.Less(Mathf.Abs(h.x), 0.01f, "above the north door");
            Assert.Greater(chart.position.y, h.y + 1f, "the line goes up (north) to the star chart");
            AssertRoute(h);
            Assert.Less(Vector3.Distance(Slot("Star_H"), h), 0.01f, "the hall's own star in the hall ring");
            Assert.Less(Slot("Star_W").x, h.x - 1f, "west on the left");
            Assert.Greater(Slot("Star_E").x, h.x + 1f, "east on the right");
            Assert.Less(Slot("Star_S").y, h.y - 0.4f, "south below");
            Assert.Less(Mathf.Abs(Slot("Star_S").x - h.x), 0.01f);
            Assert.Less(Slot("Star_D").y, h.y - 0.2f, "the crypt door (south wall, east side) below right");
            Assert.Greater(Slot("Star_D").x, h.x + 0.4f);
            foreach (MeshRenderer r in Map.AllParts)
            {
                Assert.IsEmpty(r.GetComponentsInChildren<Collider>(), r.name);
                Assert.AreEqual("NullSpace/SHD_GlyphRecess", r.sharedMaterial.shader.name, r.name);
                Vector3 local = Shell("Room_H1").transform.InverseTransformPoint(r.transform.position);
                // the panel between the nameplate and the cornice, between the pilasters
                Assert.That(local.x, Is.InRange(-3.4f, 3.4f), r.name);
                Assert.That(local.y, Is.InRange(9f + 3.6f, 9f + 6.3f), r.name);
            }
            AssertMap(); // hidden before any star
        }

        [UnityTest, AllowStuck("teleports")]
        [Exhaustive] // 46 s (2026-12-03)
        public IEnumerator StarMap_ShowsFromTheFirstStar_FollowsStars_ThroughZoneReset_Return_Load_AndRestart()
        {
            yield return LoadAndSettle();
            yield return WaitSeconds(NightStarMap.SettleSeconds);
            AssertMap();
            Motor.Teleport(InE1, Quaternion.identity); // away from the hall
            yield return WaitSeconds(0.3f);
            Night.SetTimeForTest(TimeOfDay.Night);
            Night.LightStarForTest("Star_E");
            yield return WaitSeconds(0.5f);
            Assert.IsTrue(Map.Shown, "carved once the first star is lit");
            Assert.AreEqual(0f, Map.SlotGlow("Star_E"), 1e-4f, "not lit yet: the player is not in the hall to see it");
            Motor.Teleport(InH1, Quaternion.identity);
            yield return WaitSeconds(0.4f);
            Assert.Greater(Map.SlotGlow("Star_E"), 0.05f, "fades up once the player is back in the hall");
            yield return WaitSeconds(2.2f);
            AssertMap("Star_E");

            // zone reset (the east wing): stars are kept
            Motor.Teleport(InE1, Quaternion.identity);
            yield return WaitSeconds(0.3f);
            Puzzle.RequestZoneReset();
            yield return WaitUntil(() => Puzzle.ZoneResetCount > 0 && Puzzle.State == PuzzleState.Playing && !Puzzle.ResetPending, 4f);
            Assert.AreEqual(1, Puzzle.ZoneResetCount, "a zone reset, not the full restart");
            Map.SnapForTest();
            AssertMap("Star_E");

            // back to day, a second star (lit at night earlier), then the day ending and the return to the hall
            Night.LightStarForTest("Star_W");
            Night.SetTimeForTest(TimeOfDay.Day);
            Motor.Teleport(DayGoal, Quaternion.identity);
            yield return WaitUntil(() => Menu.ReturnToExploreVisible, ChapterOutroDirector.MoveSeconds + 6f);
            Menu.ChooseReturnToExplore();
            yield return WaitUntil(() => Puzzle.ReturnCount == 1 && Puzzle.State == PuzzleState.Playing, 4f);
            yield return WaitSeconds(2.2f);
            Assert.AreEqual("Room_H1", RoomName);
            Assert.AreEqual(TimeOfDay.Day, Night.Current);
            AssertMap("Star_E", "Star_W");

            // Continue: the stored hall checkpoint brings the map back at once
            yield return LoadAndSettle();
            Assert.AreEqual("cp_h", Checkpoints.LoadedCheckpoint);
            yield return WaitSeconds(0.1f);
            AssertMap("Star_E", "Star_W");

            // the full restart clears the stars: the map is gone
            int resets = Puzzle.ResetCount;
            Puzzle.RequestReset();
            yield return WaitUntil(() => Puzzle.ResetCount > resets && Puzzle.State == PuzzleState.Playing && !Puzzle.ResetPending, 6f);
            yield return null;
            Assert.AreEqual(resets + 1, Puzzle.ResetCount);
            Assert.AreEqual(0, Night.Stars.Count);
            AssertMap();
        }

        // ------------------------------------------------------------------------------------ night finale hold (round 3)

        [UnityTest, AllowStuck("teleported to the goal")]
        [Exhaustive] // 25 s (2026-12-03)
        public IEnumerator NightFinale_HoldKeepsThePlayersView_LookOnly_ThenTheOutro()
        {
            yield return LoadAndSettle();
            // this case drives the hold with its own holder, so the real N5 show is switched off (test switch)
            TurnOffNightFinaleShowForTest();
            var show = new object();
            void Hold(GoalZone _) { if (Puzzle.NightEnding) NightFinaleShow.Hold(show); }
            Puzzle.Completed += Hold;
            try
            {
                Camera playerCamera = Motor.GetComponentInChildren<Camera>();
                Night.SetTimeForTest(TimeOfDay.Night);
                Motor.Teleport(NightGoal, Quaternion.identity);
                yield return WaitUntil(() => Puzzle.State == PuzzleState.Completing, 2f);
                Assert.IsTrue(Puzzle.NightEnding);
                yield return WaitSeconds(ChapterOutroDirector.MoveSeconds + 0.5f); // longer than the outro would take
                Assert.AreEqual(PuzzleState.Completing, Puzzle.State, "no result while the show holds");
                Assert.IsTrue(Puzzle.FinaleWatch);
                Assert.IsFalse(Puzzle.Outro.IsPlaying, "the outro camera waits");
                Assert.AreEqual(0f, Puzzle.FadeAlpha, "no fade");
                Assert.IsTrue(playerCamera.enabled, "the player's own camera");
                Assert.IsFalse(Menu.ChapterCompleteVisible);
                HudCinematicPlayTests.AssertHidden(Hud, true, "during the show");
                var input = Object.FindAnyObjectByType<NullSpace.Player.PlayerInputController>();

                Vector3 feet = Motor.FeetPosition;
                float yaw = Motor.transform.eulerAngles.y;
                Press(m_Keyboard.wKey);
                Set(m_Mouse.delta, new Vector2(100f, 0f), queueEventOnly: true);
                yield return WaitSeconds(0.4f);
                Assert.AreEqual("finale_watch", input.BlockReason);
                Release(m_Keyboard.wKey);
                Assert.Less((Motor.FeetPosition - feet).magnitude, 0.02f, "no walking during the show");
                Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(yaw, Motor.transform.eulerAngles.y)), 5f, "looking round works");

                NightFinaleShow.Release(show);
                yield return null;
                yield return null;
                Assert.IsFalse(Puzzle.FinaleWatch);
                Assert.IsTrue(Puzzle.Outro.IsPlaying, "the outro starts after the show");
                yield return WaitUntil(() => Menu.ChapterCompleteVisible, ChapterOutroDirector.MoveSeconds + 3f);
                Assert.AreEqual(PuzzleState.Complete, Puzzle.State);
            }
            finally
            {
                Puzzle.Completed -= Hold;
                NightFinaleShow.Clear();
            }
        }

        /// <summary>The hold rules without the real show: its night parts switch the N5 finale off first (test switch,
        /// <see cref="TurnOffNightFinaleShowForTest"/>); the real show's own wait is covered by <c>CompleteAt</c>.</summary>
        [UnityTest, AllowStuck("teleported to the goals")]
        [Exhaustive] // 65 s (2026-12-03)
        public IEnumerator NightFinale_NoHoldNoWait_DayEndingNeverWaits_AndAForgottenHoldTimesOut()
        {
            yield return LoadAndSettle();
            NightFinaleShow.Hold(this); // something holds, but this is the day ending
            try
            {
                Motor.Teleport(DayGoal, Quaternion.identity);
                yield return WaitUntil(() => Puzzle.State == PuzzleState.Completing, 2f);
                yield return null;
                Assert.IsFalse(Puzzle.FinaleWatch, "only the night ending waits");
                Assert.IsTrue(Puzzle.Outro.IsPlaying);
            }
            finally { NightFinaleShow.Clear(); }

            // no hold: with the real N5 show switched off (test switch), the night ending goes straight to the outro
            yield return LoadAndSettle();
            TurnOffNightFinaleShowForTest();
            Night.SetTimeForTest(TimeOfDay.Night);
            Motor.Teleport(NightGoal, Quaternion.identity);
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Completing, 2f);
            yield return null;
            Assert.IsFalse(Puzzle.FinaleWatch);
            Assert.IsTrue(Puzzle.Outro.IsPlaying, "no show: no wait");

            // a hold nobody releases: the result still comes up after MaxSeconds (real N5 show switched off, test switch)
            yield return LoadAndSettle();
            TurnOffNightFinaleShowForTest();
            var show = new object();
            void Hold(GoalZone _) { if (Puzzle.NightEnding) NightFinaleShow.Hold(show); }
            Puzzle.Completed += Hold;
            try
            {
                LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Night finale show still holding"));
                Night.SetTimeForTest(TimeOfDay.Night);
                Motor.Teleport(NightGoal, Quaternion.identity);
                yield return WaitUntil(() => Puzzle.FinaleWatch, 2f);
                yield return WaitUntil(() => !Puzzle.FinaleWatch, NightFinaleShow.MaxSeconds + 2f);
                Assert.IsFalse(Puzzle.FinaleWatch, "timed out");
                Assert.IsFalse(NightFinaleShow.Busy, "the forgotten hold is dropped");
                Assert.IsTrue(Puzzle.Outro.IsPlaying);
            }
            finally
            {
                Puzzle.Completed -= Hold;
                NightFinaleShow.Clear();
            }
        }

        // ------------------------------------------------------------------------------------ E1 return cue

        static readonly Vector3 InE2 = new Vector3(56f, 0f, 0f), InE1 = new Vector3(34f, 0f, 0f), InH1 = new Vector3(0f, 0f, -12f);
        static ReturnCue Cue => Object.FindAnyObjectByType<ReturnCue>();
        static RoomShell Shell(string id) => Graph.Rooms.Single(r => r.RoomId == id);

        /// <summary>
        /// Issue #78 (playtest 2026-12-02): the main line leaves N4 at ×2 (its 1.1 m north door is the way on); after the
        /// ending, "return to the hall" kept it there, so N4's 4.4 m south door no longer met N3's 2.2 m one and the player
        /// could neither enter N4 nor scale it from N3. The return now puts a room stranded like that back to its initial
        /// level; E3 at ×2 behind the scalable E2 is the player's to fix and stays.
        /// </summary>
        [UnityTest, AllowStuck("teleported to the goal")]
        [Exhaustive] // 41 s (2026-12-03)
        public IEnumerator ReturnToHall_N4LeftAtDouble_GoesBackToOne_SoTheNorthCorridorLeadsInAgain()
        {
            yield return LoadAndSettle();
            Latch(LevelC5NightAutoplay.Locks);
            Shell("Room_N4").PlaceSavedScale(ScaleLevel.Double);
            Shell("Room_E3").PlaceSavedScale(ScaleLevel.Double);
            Physics.SyncTransforms();
            Assert.IsTrue(Graph.Graph.IsSizeLocked("Socket_N3_N"), "N4 at ×2: N3 → N4 is shut (the playtest state)");
            yield return CompleteAt(DayGoal, night: false);
            Assert.AreEqual(ScaleLevel.Double, Shell("Room_N4").CurrentScale, "the ending itself keeps the world");

            Menu.ChooseReturnToExplore();
            yield return WaitUntil(() => Puzzle.ReturnCount == 1 && Puzzle.State == PuzzleState.Playing, 4f);
            Assert.AreEqual(1, Puzzle.LastRelaxedScales);
            Assert.AreEqual(ScaleLevel.One, Shell("Room_N4").CurrentScale, "N4 back at ×1");
            Assert.IsFalse(Graph.Graph.IsSizeLocked("Socket_N3_N"));
            Assert.IsTrue(Graph.Graph.IsTraversable("Socket_N3_N"), "N3 → N4 open (locks latched)");
            Assert.AreEqual(ScaleLevel.Double, Shell("Room_E3").CurrentScale, "E3 is fixed from E2: kept");
            Assert.IsTrue(Latches.IsLatched("Plate_E5") && Latches.IsLatched("D3_Sensor"), "the latches stay");
            StringAssert.Contains("scale_relax level=Level_C5_Monument room=Room_N4 from=Double to=One", LogTail());

            // Continue (a reload of the hall checkpoint) finds N4 at ×1 and changes nothing more.
            yield return LoadAndSettle();
            Assert.AreEqual("cp_h", Checkpoints.LoadedCheckpoint);
            Assert.AreEqual(ScaleLevel.One, Shell("Room_N4").CurrentScale);
            Assert.AreEqual(ScaleLevel.Double, Shell("Room_E3").CurrentScale);
            Assert.AreEqual(0, Puzzle.LastRelaxedScales);
        }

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
        [Exhaustive] // 22 s (2026-12-03)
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
        [Exhaustive] // 41 s (2026-12-03)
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
        [Exhaustive] // 25 s under load (2026-12-03)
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
        [Exhaustive] // 25 s under load (2026-12-03)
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
        [Exhaustive] // 21 s (2026-12-03)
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
        [Exhaustive] // 22 s (2026-12-03)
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
        [Exhaustive] // 21 s (2026-12-03)
        public IEnumerator Marks_StoneLight_IsTheCompiledWallsOwn_MeasuredAtGeneration()
        {
            yield return LoadAndSettle();
            GlyphFillTable table = GlyphFillTable.Find();
            Assert.IsNotNull(table, "the generator measured the walls");
            NightLockMarkers marks = NightLockMarkers.Active;
            var glyphs = Object.FindAnyObjectByType<EclipseGlyphs>();
            NightStarMap map = NightStarMap.Active;
            Assert.IsNotNull(map, "the hall's star map");
            MeshRenderer[] all = marks.Ticks.Append(marks.Moon).Append(glyphs.WatchGlyph).Append(glyphs.ActGlyph)
                .Concat(map.AllParts)
                .Concat(Object.FindAnyObjectByType<TimeDoorGlyphs>().Marks.Select(m => m.renderer)).ToArray(); // playtest 2026-12-02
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
        [Exhaustive] // 42 s (2026-12-03)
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
            // E3 at ×2 is the east wing's solved state (behind the scalable E2, so the return keeps it). Not E2 at ×2:
            // that shuts E2 off from the fixed-size E1, which no real run can leave behind, and the return would put it
            // back (Issue #78).
            Graph.Rooms.First(r => r.RoomId == "Room_E3").PlaceSavedScale(ScaleLevel.Double);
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
        [Exhaustive] // 23 s (2026-12-03)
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

        /// <summary>
        /// c5-p0 P0-5 (user 2026-11-30): at night the E4 crescent is a steady readout of E1's disc: lit at ×1 and ×½,
        /// dimming while E4 really grows toward ×2 (the scale animation), dark at ×2 (plus the success flash), and lit
        /// again after scaling back to ×1, while the star stays. By day it stays carved. Display only.
        /// </summary>
        [UnityTest]
        [Exhaustive] // 25 s (2026-12-03)
        public IEnumerator EclipseGlyph_E4ReadoutFollowsTheDisc_DimsWhileGrowing()
        {
            yield return LoadAndSettle();
            var glyphs = Object.FindAnyObjectByType<EclipseGlyphs>();
            RoomShell e4 = Graph.Rooms.First(r => r.RoomId == "Room_E4");
            LightSensor disc = Object.FindObjectsByType<LightSensor>(FindObjectsSortMode.None).First(s => s.Id == "Sensor_E1_Moon");
            var scale = Object.FindAnyObjectByType<RoomScaleController>();
            Motor.Teleport(new Vector3(56f, 0f, -23.6f), Quaternion.identity);
            yield return WaitSeconds(0.6f);
            Assert.AreEqual("Room_E4", RoomName);
            Assert.AreEqual(0f, glyphs.ReadoutLevel, 1e-4f, "day: no readout");
            Assert.IsTrue(Carved(glyphs.ActGlyph), "day: carved");

            Night.SetTimeForTest(TimeOfDay.Night);
            yield return WaitSeconds(EclipseGlyphs.ReadoutEaseSeconds + 0.4f);
            Assert.IsTrue(disc.IsActive);
            Assert.AreEqual(EclipseGlyphs.ReadoutLit, glyphs.ReadoutLevel, 1e-3f, "night, ×1: the disc is lit, so is the crescent");
            Assert.AreEqual(EclipseGlyphs.ReadoutLit, MonumentGlyphs.GlowOf(glyphs.ActGlyph), 1e-3f);

            IEnumerator ScaleLive(ScaleLevel level, System.Collections.Generic.List<float> seen)
            {
                Camera.SetPitch(0f);
                Assert.IsTrue(scale.ScaleNow(level), $"E4 to {level} ({scale.LastRejection})");
                for (float end = RobotTime + 5f; RobotTime < end && scale.Mode != RoomScaleMode.Idle;)
                {
                    yield return null;
                    seen.Add(glyphs.ReadoutLevel);
                }
                yield return WaitSeconds(EclipseGlyphs.ReadoutHoldSeconds + EclipseGlyphs.ReadoutEaseSeconds + 0.3f);
                Assert.AreEqual(level, e4.CurrentScale);
            }

            var half = new System.Collections.Generic.List<float>();
            yield return ScaleLive(ScaleLevel.Half, half);
            Assert.IsTrue(disc.IsActive, "×½: the moon still reaches the disc");
            Assert.Greater(half.Min(), EclipseGlyphs.ReadoutLit - 1e-3f, "×½: lit all the way (that is why no star)");
            Assert.AreEqual(EclipseGlyphs.ReadoutLit, glyphs.ReadoutLevel, 1e-3f);
            yield return ScaleLive(ScaleLevel.One, new System.Collections.Generic.List<float>());
            Assert.AreEqual(EclipseGlyphs.ReadoutLit, glyphs.ReadoutLevel, 1e-3f, "×1: lit");

            var grow = new System.Collections.Generic.List<float>();
            yield return ScaleLive(ScaleLevel.Double, grow);
            Assert.IsFalse(disc.IsActive, "×2 eclipses the moon");
            Assert.IsTrue(grow.Any(v => v > 0.05f && v < EclipseGlyphs.ReadoutLit - 0.05f), $"it dims gradually while E4 grows ({string.Join(",", grow.Select(v => v.ToString("F2")))})");
            Assert.AreEqual(0f, glyphs.ReadoutLevel, 1e-3f, "×2: dark");
            Assert.IsTrue(Night.Stars.Contains("Star_E"), "the star");
            yield return WaitSeconds(EclipseGlyphs.FlashSeconds);
            Assert.IsTrue(Carved(glyphs.ActGlyph), "×2 after the flash: carved");

            var shrink = new System.Collections.Generic.List<float>();
            yield return ScaleLive(ScaleLevel.One, shrink);
            Assert.IsTrue(disc.IsActive);
            Assert.AreEqual(EclipseGlyphs.ReadoutLit, glyphs.ReadoutLevel, 1e-3f, "back at ×1: lit again");
            Assert.IsTrue(Night.Stars.Contains("Star_E"), "the star stays");
            Assert.AreEqual(1, glyphs.FlashCount, "one flash, no flash on the way back");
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
