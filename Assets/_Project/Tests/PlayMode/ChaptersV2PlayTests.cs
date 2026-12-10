using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class ChaptersV2PlayTests : LevelRobotFixture
    {
        const string Teaching = "Level_01_Entry";
        const string B1 = "Level_03_Connection";
        const string B2 = "Level_04_Gravity";
        const string C1 = "Level_05_Recursion";
        const string Finale = "Level_06_Outside";
        protected override string SceneName => LevelSequence.MainMenuScene;
        static MainMenuView MainMenu => Object.FindAnyObjectByType<MainMenuView>();
        static WingSelectView Wings => Object.FindAnyObjectByType<WingSelectView>();
        static LevelFlowDirector Flow => Object.FindAnyObjectByType<LevelFlowDirector>();
        static VisualElement Root(Component view) => view.GetComponent<UIDocument>().rootVisualElement;
        readonly List<string> m_Events = new List<string>();
        UiLanguage m_Language;
        string m_PreviousPath;

        static string Config(int required) => "{\"chapters\":[{\"id\":\"ch1\",\"titleKey\":\"chapter.ch1.title\",\"subtitleKey\":\"chapter.ch1.subtitle\",\"style\":\"Art_v2\"," +
            "\"levels\":[\"" + string.Join("\",\"", Teaching, B1, B2, C1, Finale) + "\"],\"structure\":{\"teaching\":[\"" + Teaching + "\"],\"wings\":[" +
            "{\"id\":\"w_b\",\"letter\":\"B\",\"titleKey\":\"chapter.ch1.title\",\"subtitleKey\":\"chapter.ch1.subtitle\",\"levels\":[\"" + B1 + "\",\"" + B2 + "\"]}," +
            "{\"id\":\"w_c\",\"letter\":\"C\",\"titleKey\":\"chapter.ch1.title\",\"subtitleKey\":\"chapter.ch1.subtitle\",\"levels\":[\"" + C1 + "\"]}],\"wingsRequired\":" + required + ",\"finale\":\"" + Finale + "\"}}]}";

        public override void Setup()
        {
            m_PreviousPath = GameProgress.FilePathOverride;
            m_Language = UiText.Language;
            base.Setup(); // FilePathOverride points to a unique temporary file, never player progress.
            UiText.Language = UiLanguage.English;
            // SubsystemRegistration runs once per PlayMode session, not between test cases.
            typeof(LevelFlowDirector).GetMethod("ResetStatics", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
            m_Events.Clear();
            Application.logMessageReceived += Capture;
        }

        public override void TearDown()
        {
            Application.logMessageReceived -= Capture;
            Chapters.OverrideForTests(null);
            UiText.Language = m_Language;
            base.TearDown();
            GameProgress.FilePathOverride = m_PreviousPath;
            GameProgress.Reload();
        }

        void Capture(string message, string stack, LogType type)
        {
            if (message.StartsWith("[Playtest] wing_")) m_Events.Add(message);
        }

        IEnumerator LoadMenu()
        {
            yield return SceneManager.LoadSceneAsync(LevelSequence.MainMenuScene, LoadSceneMode.Single);
            yield return WaitUntil(() => MainMenu != null, 5f);
            Assert.IsNotNull(MainMenu);
            yield return WaitSeconds(0.1f);
        }

        IEnumerator BeginTeaching(int required = 1)
        {
            // Unload old flow listeners before changing the table; Start caches the owning chapter.
            yield return LoadMenu();
            Chapters.OverrideForTests(Config(required));
            GameProgress.Current.Clear();
            yield return LoadLevel(Teaching);
        }

        IEnumerator LoadLevel(string id)
        {
            yield return SceneManager.LoadSceneAsync(id, LoadSceneMode.Single);
            yield return SettleLevel(id);
        }

        IEnumerator SettleLevel(string id)
        {
            yield return WaitUntil(() => ActiveScene == id && Puzzle != null && Flow != null && Motor != null, 8f);
            Assert.AreEqual(id, ActiveScene);
            Assert.IsNotNull(Puzzle);
            Assert.IsNotNull(Flow);
            yield return WaitSeconds(0.3f);
            ChapterView card = Object.FindAnyObjectByType<ChapterView>();
            if (card != null && card.IsShowing) card.Skip();
            yield return WaitUntil(() => (card == null || !card.IsShowing) && !Puzzle.FadingIn, 4f);
            Assert.IsFalse(Puzzle.FadingIn);
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State);
        }

        IEnumerator CompleteCurrent()
        {
            // Exercise real goal detection, save, fade and flow callbacks; puzzle solutions have their own robots.
            PuzzleDirector puzzle = Puzzle;
            Assert.AreEqual(PuzzleState.Playing, puzzle.State);
            GoalZone goal = puzzle.Goals.First(g => !g.IsEnding);
            Motor.Teleport(goal.Center, goal.transform.rotation);
            yield return WaitUntil(() => puzzle == null || puzzle.State != PuzzleState.Playing, 3f);
            Assert.IsTrue(puzzle == null || puzzle.CompletionCount == 1, "goal was detected");
        }

        IEnumerator ExpectWingSelect()
        {
            yield return WaitUntil(() => Wings != null && Wings.Visible, 5f);
            Assert.IsNotNull(Wings);
            Assert.IsTrue(Wings.Visible);
            Assert.AreEqual("ch1", Wings.Chapter.Id);
            Assert.IsFalse(Menu.CompleteScreenVisible);
            Assert.IsFalse(Menu.ChapterCompleteVisible);
            Assert.IsFalse(Flow.Advancing);
            Assert.IsTrue(Flow.WingSelectPoint);
            Assert.IsNull(Flow.AdvanceTarget);
        }

        static void AssertCardText(Button card, string text) =>
            Assert.IsTrue(card.Query<Label>().ToList().Any(label => label.text == text), text);

        [UnityTest]
        public IEnumerator TeachingEnd_ShowsBothWingsAndLockedFinale_FocusAndMainMenuWork_WithReducedMotion()
        {
            ComfortSettings.Rotation = RotationComfort.ReducedMotion;
            yield return BeginTeaching(required: 2);
            Assert.IsTrue(Flow.WingSelectPoint);
            Assert.IsNull(Flow.AdvanceTarget);
            yield return CompleteCurrent();
            yield return ExpectWingSelect();
            Assert.AreEqual(Teaching, ActiveScene);
            Assert.AreEqual(Teaching, GameProgress.Current.CurrentLevel);
            VisualElement root = Root(Wings);
            AssertCardText(root.Q<Button>("wing-card-w_b"), "0/2");
            AssertCardText(root.Q<Button>("wing-card-w_c"), "0/1");
            Button finale = root.Q<Button>("wing-card-finale");
            Assert.IsNotNull(finale, "FINALE is always rendered");
            Assert.IsTrue(finale.visible);
            Assert.IsFalse(finale.enabledSelf);
            AssertCardText(finale, "FINALE");
            AssertCardText(finale, "COMPLETE 2 MORE WING(S)");
            AssertCardText(finale, "LOCKED");
            Assert.IsFalse(Wings.ChooseFinale());
            Assert.IsFalse(Wings.ChooseLevel(Finale));
            Assert.IsFalse(Wings.ChooseWing("unknown"));
            Assert.IsFalse(Wings.ChooseLevel(Teaching));
            Assert.IsTrue(root.Q("wing-select-layer").ClassListContains("menu-layer--visible"));
            Assert.AreEqual(1f, root.Q("wing-select-layer").resolvedStyle.opacity, 0.001f, "reduced motion has no fade wait");
            foreach (string name in new[] { "wing-card-w_b", "wing-card-w_c", "wing-select-mainmenu" })
            {
                Button button = root.Q<Button>(name);
                Assert.IsTrue(button.focusable && button.enabledInHierarchy, name);
                button.Focus();
                yield return WaitSeconds(0.05f);
                Assert.AreSame(button, root.focusController.focusedElement, name + " keyboard/controller focus");
            }
            Assert.IsTrue(m_Events.Any(e => e.Contains("wing_select ") && e.Contains("chapter=ch1")));
            Wings.ChooseMainMenu();
            yield return WaitUntil(() => ActiveScene == LevelSequence.MainMenuScene && MainMenu != null, 8f);
            Assert.AreEqual(LevelSequence.MainMenuScene, ActiveScene);
            Assert.IsTrue(GameProgress.Current.IsCompleted(Teaching));
        }

        [UnityTest]
        public IEnumerator WingRunsLinearly_ReturnsToSelection_UnlocksFinale_AndLogsWholeWingTime()
        {
            yield return BeginTeaching();
            yield return CompleteCurrent();
            yield return ExpectWingSelect();
            Assert.IsTrue(Wings.ChooseWing("w_b"));
            yield return SettleLevel(B1);
            Assert.AreEqual(B1, GameProgress.Current.CurrentLevel);
            Assert.AreEqual(B2, Flow.AdvanceTarget);
            Assert.IsFalse(Flow.WingSelectPoint);
            Assert.IsFalse(Wings.Visible);
            yield return WaitSeconds(0.4f);
            PuzzleDirector first = Puzzle;
            yield return CompleteCurrent();
            float firstSeconds = first.CompletionSeconds;
            yield return WaitUntil(() => ActiveScene == B2, 8f);
            yield return SettleLevel(B2);
            Assert.IsTrue(GameProgress.Current.IsCompleted(B1));
            Assert.IsFalse(GameProgress.Current.IsCompleted(B2));
            Assert.IsNull(Flow.AdvanceTarget);
            Assert.IsTrue(Flow.WingSelectPoint);
            yield return CompleteCurrent();
            float secondSeconds = Puzzle.CompletionSeconds;
            yield return ExpectWingSelect();
            Assert.AreEqual(B2, ActiveScene);
            Assert.AreEqual(B2, GameProgress.Current.CurrentLevel);
            Assert.IsTrue(GameProgress.Current.IsWingCompleted("ch1", "w_b"));
            Assert.AreEqual(1, GameProgress.Current.CompletedWingCount("ch1"));
            Assert.IsFalse(GameProgress.Current.IsChapterCompleted("ch1"));
            float wingSeconds = LevelFlowDirector.WingSeconds;
            Button done = Root(Wings).Q<Button>("wing-card-w_b");
            AssertCardText(done, "2/2");
            Assert.IsTrue(done.ClassListContains("wing-card--done"));
            Button finale = Root(Wings).Q<Button>("wing-card-finale");
            Assert.IsTrue(finale.visible && finale.enabledSelf);
            // Unlocked, not played: level progress, never "COMPLETE" (ch3 review 2026-12-09).
            AssertCardText(finale, "0/1");
            Assert.IsFalse(finale.Query<Label>().ToList().Any(label => label.text == "COMPLETE"));
            Assert.IsFalse(finale.ClassListContains("wing-card--done"));
            finale.Focus();
            yield return WaitSeconds(0.05f);
            Assert.AreSame(finale, Root(Wings).focusController.focusedElement);
            Assert.IsTrue(m_Events.Any(e => e.Contains("wing_start ") && e.Contains("wing=w_b")));
            string complete = m_Events.Single(e => e.Contains("wing_complete ") && e.Contains("wing=w_b"));
            StringAssert.Contains("time=", complete);
            StringAssert.Contains("levels=2", complete);
            Assert.AreEqual(2, m_Events.Count(e => e.Contains("wing_select ") && e.Contains("chapter=ch1")));
            Assert.IsTrue(Wings.ChooseFinale());
            yield return SettleLevel(Finale);
            Assert.AreEqual(Finale, GameProgress.Current.CurrentLevel);
            Assert.IsFalse(Wings.Visible);
            Assert.AreEqual(firstSeconds + secondSeconds, wingSeconds, 0.02f, "wing time includes every level");
        }

        [UnityTest]
        [Exhaustive] // 39 s (2026-12-07)
        public IEnumerator ChooseWing_ResumesFirstUnfinishedLevel_AndCompletedWingReplaysFromFirst()
        {
            yield return BeginTeaching();
            GameProgress.Current.MarkCompleted(B1, 10f);
            yield return CompleteCurrent();
            yield return ExpectWingSelect();
            Assert.IsTrue(Wings.ChooseLevel(B1), "ChooseLevel routes to the owning wing's unfinished level");
            yield return SettleLevel(B2);
            Assert.AreEqual(B2, GameProgress.Current.CurrentLevel);
            yield return CompleteCurrent();
            yield return ExpectWingSelect();
            Assert.IsTrue(Wings.ChooseWing("w_b"));
            yield return SettleLevel(B1);
            Assert.IsTrue(GameProgress.Current.IsCompleted(B1));
            Assert.AreEqual(B1, GameProgress.Current.CurrentLevel);
        }

        [UnityTest]
        [Exhaustive] // 55 s under load (2026-12-07 audit)
        public IEnumerator MainMenu_GroupsTeachingWingsAndFinale_UsesDisplayNumbersAndCentralUnlockRules()
        {
            yield return LoadMenu();
            Chapters.OverrideForTests(Config(1));
            GameProgress.Current.Clear();
            yield return LoadMenu();
            MainMenu.ShowChapters(true);
            Assert.IsTrue(MainMenu.ChooseChapter("ch1"));
            VisualElement list = Root(MainMenu).Q("menu-level-list");
            var headers = list.Query<Label>("menu-level-group").ToList();
            Assert.AreEqual(4, headers.Count);
            Assert.AreEqual("TEACHING", headers[0].text);
            StringAssert.StartsWith("WING B", headers[1].text);
            StringAssert.StartsWith("WING C", headers[2].text);
            Assert.AreEqual("FINALE", headers[3].text);
            CollectionAssert.AreEqual(new[] { Teaching, B1, B2, C1, Finale }.Select(id => "menu-level-" + id), list.Query<Button>().ToList().Select(b => b.name));
            string[] ids = { Teaching, B1, B2, C1, Finale };
            string[] numbers = { "1-01", "1-B1", "1-B2", "1-C1", "1-F" };
            for (int i = 0; i < ids.Length; i++)
            {
                Button button = list.Q<Button>("menu-level-" + ids[i]);
                StringAssert.StartsWith(numbers[i] + "  " + LevelSequence.DisplayName(ids[i]), button.Q<Label>().text);
                Assert.AreEqual(i == 0, button.enabledSelf, ids[i]);
                Assert.AreEqual(GameProgress.Current.IsLevelUnlocked(ids[i]), MainMenu.IsUnlocked(ids[i]));
                if (i != 0) StringAssert.Contains("LOCKED", button.Q<Label>().text);
            }
            Assert.IsFalse(MainMenu.ChooseLevel(Finale));
            GameProgress.Current.MarkCompleted(Teaching, 1f);
            MainMenu.ChooseChapter("ch1");
            Assert.IsTrue(list.Q<Button>("menu-level-" + B1).enabledSelf);
            Assert.IsTrue(list.Q<Button>("menu-level-" + C1).enabledSelf);
            Assert.IsFalse(list.Q<Button>("menu-level-" + B2).enabledSelf);
            Assert.IsFalse(list.Q<Button>("menu-level-" + Finale).enabledSelf);
            GameProgress.Current.MarkCompleted(C1, 1f);
            MainMenu.ChooseChapter("ch1");
            Assert.IsTrue(list.Q<Button>("menu-level-" + Finale).enabledSelf);
            Assert.IsTrue(MainMenu.ChooseLevel(Finale));
            yield return SettleLevel(Finale);
        }

        [UnityTest]
        public IEnumerator AutoplayBuildPlan_UsesDeclarationOrderAndRequiredWings_OrAllWings()
        {
            yield return LoadMenu();
            Assert.AreEqual("-allwings", AutoplaySession.AllWingsArgument);
            Chapters.OverrideForTests(Config(1));
            CollectionAssert.AreEqual(new[] { Teaching, B1, B2, Finale, "Prototype_01" }, AutoplaySession.BuildPlan(false));
            CollectionAssert.AreEqual(new[] { Teaching, B1, B2, C1, Finale, "Prototype_01" }, AutoplaySession.BuildPlan(true));
            Chapters.OverrideForTests(Config(0));
            CollectionAssert.AreEqual(new[] { Teaching, Finale, "Prototype_01" }, AutoplaySession.BuildPlan(false));
            CollectionAssert.AreEqual(new[] { Teaching, B1, B2, C1, Finale, "Prototype_01" }, AutoplaySession.BuildPlan(true));
            Chapters.OverrideForTests(Config(2));
            CollectionAssert.AreEqual(AutoplaySession.BuildPlan(true), AutoplaySession.BuildPlan(false));
        }
    }
}
