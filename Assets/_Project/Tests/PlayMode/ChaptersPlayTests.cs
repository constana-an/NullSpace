using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
    public class ChaptersPlayTests : LevelRobotFixture
    {
        protected override string SceneName => LevelSequence.MainMenuScene;
        static MainMenuView MainMenu => Object.FindAnyObjectByType<MainMenuView>();
        readonly List<string> m_ChapterEvents = new List<string>();

        public override void Setup()
        {
            base.Setup(); // temporary progress file + default English + Fast comfort
            Chapters.OverrideForTests(null);
            m_ChapterEvents.Clear();
            Application.logMessageReceived += CaptureChapterEvent;
        }

        public override void TearDown()
        {
            Application.logMessageReceived -= CaptureChapterEvent;
            Chapters.OverrideForTests(null);
            base.TearDown();
        }

        void CaptureChapterEvent(string message, string stack, LogType type)
        {
            if (message.StartsWith("[Playtest] chapter_")) m_ChapterEvents.Add(message);
        }

        IEnumerator LoadMenu()
        {
            yield return SceneManager.LoadSceneAsync(LevelSequence.MainMenuScene, LoadSceneMode.Single);
            yield return WaitUntil(() => MainMenu != null, 5f);
            Assert.IsNotNull(MainMenu);
            yield return WaitSeconds(0.1f);
        }

        [UnityTest]
        public IEnumerator NewGame_DefaultsToCancel_PreservesStreetUntilConfirmed()
        {
            var progress = GameProgress.Current;
            progress.MarkCompleted(LevelSequence.First, 8f, 3);
            progress.MarkReached(OperaSanctuaryProgress.Opera);
            OperaSanctuaryProgress.Begin(13f, 4);
            yield return LoadMenu();
            var root = Root(MainMenu);
            var pad = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>();
            foreach (var cancel in new UnityEngine.InputSystem.Controls.ButtonControl[] { m_Keyboard.escapeKey, pad.buttonEast })
            {
                MainMenu.ChooseNewGame();
                yield return WaitSeconds(.1f);
                Assert.IsTrue(MainMenu.ConfirmingNewGame);
                Assert.AreSame(root.Q<Button>("menu-cancel-new"), root.focusController.focusedElement);
                yield return Tap(cancel);
                Assert.IsFalse(MainMenu.ConfirmingNewGame);
                Assert.AreSame(root.Q<Button>("menu-new"), root.focusController.focusedElement);
                Assert.AreEqual(OperaSanctuaryProgress.Street, MainMenu.ContinueLevel);
                Assert.AreEqual(0, OperaSanctuaryProgress.Load().moves);
                Assert.AreEqual(4, GameProgress.Current.Record(OperaSanctuaryProgress.Opera).bestMoves);
            }
            MainMenu.ChooseNewGame();
            MainMenu.ConfirmNewGame();
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == LevelSequence.First, 8f);
            Assert.AreEqual(LevelSequence.First, SceneManager.GetActiveScene().name);
            Assert.IsFalse(CheckpointStore.Exists);
            Assert.IsTrue(GameProgress.Current.IsCompleted(LevelSequence.First));
        }

        [UnityTest]
        public IEnumerator CompletionFailure_ReturnToMenu_RetryRestoresContinue()
        {
            GameProgress.Current.MarkReached(LevelSequence.First);
            string temp = GameProgress.FilePath + ".tmp";
            System.IO.Directory.CreateDirectory(temp);
            try
            {
                GameProgress.Current.MarkCompleted(LevelSequence.First, 15f, 3);
                yield return LoadMenu();
                var root = Root(MainMenu);
                var retry = root.Q<Button>("save-failure");
                Assert.AreEqual(DisplayStyle.Flex, retry.resolvedStyle.display);
                StringAssert.Contains(UiText.Get("save.progressError"), retry.text);
                System.IO.Directory.Delete(temp);
                using (var submit = NavigationSubmitEvent.GetPooled())
                {
                    submit.target = retry;
                    retry.SendEvent(submit);
                }
                yield return WaitSeconds(.25f);
                Assert.AreEqual(DisplayStyle.None, retry.resolvedStyle.display);
                GameProgress.Reload();
                Assert.AreEqual(1, GameProgress.Current.Record(LevelSequence.First).completions);
                Assert.AreEqual(LevelSequence.Next(LevelSequence.First), MainMenu.ContinueLevel);
            }
            finally { if (System.IO.Directory.Exists(temp)) System.IO.Directory.Delete(temp); }
        }

        static VisualElement Root(Component view) => view.GetComponent<UIDocument>().rootVisualElement;

        [UnityTest]
        public IEnumerator SavedChapter_FocusAndReturnFollowThePlayer()
        {
            var chapter = Chapters.ById("ch3");
            GameProgress.Current.MarkReached(chapter.Levels[0]);
            yield return LoadMenu();
            var root = Root(MainMenu);
            StringAssert.Contains(UiText.Get(chapter.TitleKey), root.Q<Label>("menu-current").text);
            MainMenu.ShowChapters(true);
            yield return null;
            Assert.AreSame(root.Q<Button>("menu-chapter-ch3"), root.focusController.focusedElement);
            MainMenu.ChooseChapter("ch1");
            yield return WaitSeconds(.1f);
            yield return Tap(m_Keyboard.escapeKey);
            Assert.IsFalse(MainMenu.LevelSelectOpen);
            Assert.IsTrue(MainMenu.ChaptersOpen);
            Assert.AreSame(root.Q<Button>("menu-chapter-ch1"), root.focusController.focusedElement);
            var pad = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>();
            yield return Tap(pad.buttonEast);
            Assert.IsFalse(MainMenu.ChaptersOpen);
            Assert.AreSame(root.Q<Button>("menu-chapters"), root.focusController.focusedElement);
        }

        [UnityTest]
        public IEnumerator Menu_PublishedChapterOpensLevels_UnpublishedChaptersShowComingSoon_AndCannotOpen()
        {
            yield return LoadMenu();
            MainMenu.ShowChapters(true);
            Assert.IsTrue(MainMenu.ChaptersOpen);
            foreach (ChapterInfo chapter in Chapters.All)
            {
                Button button = Root(MainMenu).Q<Button>("menu-chapter-" + chapter.Id);
                Assert.IsNotNull(button, chapter.Id);
                Assert.AreEqual(chapter.IsPlayable, button.enabledSelf, chapter.Id);
                var labels = button.Query<Label>().ToList();
                Assert.IsTrue(labels.Any(l => l.text == UiText.Get(chapter.TitleKey)), chapter.Id + " title");
                if (!chapter.IsPlayable)
                {
                    Assert.IsTrue(labels.Any(l => l.text == "COMING SOON"), chapter.Id);
                    Assert.IsFalse(MainMenu.ChooseChapter(chapter.Id));
                    Assert.IsFalse(MainMenu.LevelSelectOpen, "empty chapter must leave the chapter list open");
                    Assert.IsTrue(MainMenu.ChaptersOpen);
                }
                else Assert.IsTrue(labels.Any(l => l.text.Contains("0/" + chapter.Levels.Count)), "fresh chapter progress");
            }
            Assert.IsFalse(MainMenu.ChooseChapter("unknown"));
            Assert.IsTrue(MainMenu.ChooseChapter("ch1"));
            Assert.IsTrue(MainMenu.LevelSelectOpen);
            Assert.AreEqual(Chapters.ById("ch1").Levels.Count, Root(MainMenu).Q("menu-level-list").Query<Button>().ToList().Count);
            // ch3 was an empty "coming soon" chapter until 2026-11-13; now published, it replaces the list with its own
            Assert.IsTrue(MainMenu.ChooseChapter("ch3"), "ch3 published 2026-11-13");
            Assert.IsTrue(MainMenu.LevelSelectOpen);
            Assert.AreEqual(Chapters.ById("ch3").Levels.Count, Root(MainMenu).Q("menu-level-list").Query<Button>().ToList().Count);
            MainMenu.BackFromLevels();
            Assert.IsFalse(MainMenu.LevelSelectOpen);
            Assert.IsTrue(MainMenu.ChaptersOpen);
            MainMenu.ShowChapters(false);
            Assert.IsFalse(MainMenu.ChaptersOpen);
            Assert.IsFalse(MainMenu.LevelSelectOpen);
            Assert.AreEqual(LevelSequence.MainMenuScene, ActiveScene);
        }

        void AssertLevelButtons(int unlockedThrough)
        {
            for (int i = 0; i < LevelSequence.Levels.Count; i++)
            {
                string id = LevelSequence.Levels[i];
                Button button = Root(MainMenu).Q<Button>("menu-level-" + id);
                Assert.IsNotNull(button, id);
                Assert.AreEqual(i <= unlockedThrough, MainMenu.IsUnlocked(id), id);
                Assert.AreEqual(i <= unlockedThrough, button.enabledSelf, id + " button");
                // Names have no embedded numeric prefix: the menu adds chapter numbering exactly once.
                string number = i == 5 ? "1-F" : $"1-{i + 1:00}";
                StringAssert.StartsWith($"{number}  {LevelSequence.DisplayName(id)}", button.Q<Label>().text);
                if (i > unlockedThrough) StringAssert.Contains(UiText.Get("menu.locked"), button.Q<Label>().text);
            }
        }

        [UnityTest]
        public IEnumerator ChapterLevelSelect_KeepsFirstReachedCompletedAndNextUnlockRules_AfterReload()
        {
            yield return LoadMenu();
            // Fixed no-wing chapter: this regression must not depend on the shipped ch1 wing count.
            const string teaching = "\"Level_01_Entry\",\"Level_02_Rotation\",\"Level_03_Connection\",\"Level_04_Gravity\",\"Level_05_Recursion\"";
            Chapters.OverrideForTests("{\"chapters\":[{\"id\":\"ch1\",\"titleKey\":\"chapter.ch1.title\",\"subtitleKey\":\"chapter.ch1.subtitle\",\"style\":\"Art_v2\",\"levels\":[" + teaching + ",\"Level_06_Outside\"],\"structure\":{\"teaching\":[" + teaching + "],\"wings\":[],\"wingsRequired\":0,\"finale\":\"Level_06_Outside\"}}]}");
            GameProgress.Current.Clear();
            yield return LoadMenu();
            MainMenu.ShowChapters(true);
            Assert.IsTrue(MainMenu.ChooseChapter("ch1"));
            AssertLevelButtons(0);
            Assert.IsFalse(MainMenu.ChooseLevel("Level_02_Rotation"));
            Assert.AreEqual(LevelSequence.MainMenuScene, ActiveScene);

            GameProgress.Current.MarkCompleted("Level_01_Entry", 12f);
            yield return LoadMenu();
            MainMenu.ChooseChapter("ch1");
            AssertLevelButtons(1);
            GameProgress.Current.MarkReached("Level_03_Connection");
            yield return LoadMenu();
            MainMenu.ChooseChapter("ch1");
            AssertLevelButtons(2);
            Assert.IsFalse(MainMenu.ChooseLevel("Level_04_Gravity"));
            Assert.IsTrue(MainMenu.ChooseLevel("Level_03_Connection"), "reached level is selectable without completing 02");
            yield return WaitUntil(() => ActiveScene == "Level_03_Connection" && Puzzle != null, 8f);
            Assert.AreEqual("Level_03_Connection", ActiveScene);
        }

        [UnityTest]
        public IEnumerator Menu_ShowsTheBackdropOfTheSavedChapter_StrippedOfGameplay()
        {
            // no save, and the merged chapter 1 (Art_v2): the built-in hall
            foreach (string level in new[] { null, "Level_C1M_05_Parcel" })
            {
                GameProgress.Current.Clear();
                if (level != null) GameProgress.Current.MarkReached(level);
                yield return LoadMenu();
                var hallSelector = Object.FindAnyObjectByType<NullSpace.Rendering.MenuBackdropSelector>();
                Assert.IsNotNull(hallSelector);
                Assert.IsNull(hallSelector.ActiveBackdrop, level ?? "no save");
                Assert.IsTrue(hallSelector.hall.activeSelf, level ?? "no save");
            }
            foreach ((string level, int chapter, bool night) in new[] { ("Level_C3_T1_FirstCrease", 3, true), ("Level_C4_School", 4, false),
                         ("Level_C5_Monument", 5, false), ("Level_C5_Monument", 5, true),
                         ("Level_C6_SnowInn", 6, false), ("Level_C7_Opera", 7, false) })
            {
                GameProgress.Current.Clear();
                if (night) GameProgress.Current.MarkC5NightEnding();
                bool nightScene = night && chapter == 5; // only chapter 5's own backdrop has a night version
                GameProgress.Current.MarkReached(level);
                yield return LoadMenu();
                yield return WaitSeconds(0.2f);
                var selector = Object.FindAnyObjectByType<NullSpace.Rendering.MenuBackdropSelector>();
                Assert.AreEqual(NullSpace.Rendering.MenuBackdropSelector.SceneName(chapter, nightScene), selector.ActiveBackdrop, level);
                Assert.AreEqual(nightScene ? 1f : 0f, Shader.GetGlobalFloat("_BoulleeNight"), level);
                Assert.IsFalse(selector.hall.activeSelf, "the hall makes way");
                Scene scene = SceneManager.GetSceneByName(selector.ActiveBackdrop);
                Assert.IsTrue(scene.isLoaded);
                Assert.AreEqual(LevelSequence.MainMenuScene, SceneManager.GetActiveScene().name, "the menu stays the active scene");
                GameObject[] roots = scene.GetRootGameObjects();
                Assert.AreEqual(0, roots.SelectMany(r => r.GetComponentsInChildren<Collider>(true)).Count(), "no colliders");
                Assert.AreEqual(0, roots.SelectMany(r => r.GetComponentsInChildren<Camera>(true)).Count(), "no level camera");
                Assert.AreEqual(0, roots.SelectMany(r => r.GetComponentsInChildren<AudioSource>(true)).Count(), "no audio");
                string[] gameplay = roots.SelectMany(r => r.GetComponentsInChildren<MonoBehaviour>(true))
                    .Where(b => b != null && b.GetType().Namespace?.StartsWith("NullSpace") == true
                                && !(b is NullSpace.Rendering.MenuBackdropAnchor) && !(b is NullSpace.Rendering.ComicGlyphText))
                    .Select(b => b.GetType().Name).Distinct().ToArray();
                CollectionAssert.IsEmpty(gameplay, "only presentation is left");
                Assert.Greater(roots.SelectMany(r => r.GetComponentsInChildren<Renderer>(true)).Count(), 50, "the level's rooms render");
                var anchor = roots.Select(r => r.GetComponent<NullSpace.Rendering.MenuBackdropAnchor>()).Single(a => a != null);
                var drift = Object.FindAnyObjectByType<NullSpace.Rendering.MenuCameraDrift>();
                Assert.AreEqual(nightScene, anchor.night, level);
                Assert.AreEqual(nightScene ? 1 : 0, roots.SelectMany(r => r.GetComponentsInChildren<Light>(true)).Count(l => l.name == "MenuNight_MirrorGlint"));
                if (chapter == 5)
                {
                    Assert.AreEqual(new Vector3(9.5f, 2f, -12.5f), anchor.eyePosition, "the same camera by day and night");
                    if (nightScene) Assert.Less(anchor.ambientSky.grayscale, 0.1f, "night ambient");
                }
                Assert.AreEqual(anchor.eyePosition, drift.basePosition);
                Assert.AreEqual(anchor.yaw, drift.baseYaw);
                Assert.IsNull(drift.turning, "the hall's turning cube is not in this backdrop");
                Assert.AreEqual(anchor.scrim, Object.FindAnyObjectByType<NullSpace.Rendering.MenuBackdropLayout>().scrim);
                Assert.IsTrue(MainMenu.ContinueAvailable);
            }
            GameProgress.Current.Clear();
        }

        [UnityTest]
        public IEnumerator FirstLevel_ShowsChapterCard_LogsStart_AndSkipDismissesItBeforeHoldEnds()
        {
            yield return LoadMenu();
            MainMenu.ChooseNewGame();
            yield return WaitUntil(() => Object.FindAnyObjectByType<ChapterView>()?.IsShowing == true, 8f);
            ChapterView card = Object.FindAnyObjectByType<ChapterView>();
            Assert.IsNotNull(card);
            Assert.IsTrue(card.IsShowing);
            StringAssert.Contains("CHAPTER 1", card.CardText);
            StringAssert.Contains("THE TUTORIAL", card.CardText);
            Assert.IsTrue(m_ChapterEvents.Any(line => line.Contains("chapter_start ") && line.Contains("chapter=ch1")));
            Assert.AreEqual(0f, LevelFlowDirector.ChapterSeconds);
            Assert.AreEqual(0, LevelFlowDirector.ChapterRotations);
            Assert.AreEqual(0, LevelFlowDirector.ChapterConnects);
            card.Skip();
            yield return WaitUntil(() => !card.IsShowing, 0.8f);
            Assert.IsFalse(card.IsShowing, "Skip does not wait for the 2 s hold");
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State);

            // global front: the level card follows the chapter card, with the level's number, name and chapter
            LevelCardView levelCard = Object.FindAnyObjectByType<LevelCardView>();
            Assert.IsNotNull(levelCard);
            Assert.IsTrue(levelCard.IsShowing);
            StringAssert.Contains(LevelSequence.DisplayNumber("Level_01_Entry"), levelCard.CardText);
            StringAssert.Contains(LevelSequence.DisplayName("Level_01_Entry"), levelCard.CardText);
            StringAssert.Contains("CHAPTER 1", levelCard.CardText);
            VisualElement element = Root(Menu).Q("level-card");
            yield return WaitUntil(() => element.resolvedStyle.opacity > 0.99f,
                LevelCardView.DelaySeconds + LevelCardView.InSeconds + 1f);
            Assert.IsTrue(element.ClassListContains("level-card--visible"));
            Assert.Greater(element.resolvedStyle.opacity, 0.99f, "the level card fades in after the chapter card");
            levelCard.Hide();
            Assert.IsFalse(levelCard.IsShowing);
        }

        static string SingleLevelChapters(bool nextPlayable) =>
            "{\"chapters\":[" +
            "{\"id\":\"ch1\",\"titleKey\":\"chapter.ch1.title\",\"subtitleKey\":\"chapter.ch1.subtitle\",\"style\":\"Art_v2\",\"levels\":[\"Level_01_Entry\"]}," +
            "{\"id\":\"ch2\",\"titleKey\":\"chapter.ch2.title\",\"subtitleKey\":\"chapter.ch2.subtitle\",\"style\":\"Art_v2\",\"levels\":[" +
            (nextPlayable ? "\"Level_02_Rotation\"" : "") + "]}]}";

        IEnumerator CompleteSingleLevelChapter(bool nextPlayable)
        {
            // Dispose of the previous scene before injecting. Start caches the owning chapter in LevelFlowDirector,
            // so the overridden config must be installed BEFORE reloading the level scene.
            yield return LoadMenu();
            Chapters.OverrideForTests(SingleLevelChapters(nextPlayable));
            GameProgress.Current.Clear();
            yield return SceneManager.LoadSceneAsync("Level_01_Entry", LoadSceneMode.Single);
            yield return WaitSeconds(0.3f);
            Assert.IsNull(Object.FindAnyObjectByType<LevelFlowDirector>().NextLevelInChapter);
            ChapterView card = Object.FindAnyObjectByType<ChapterView>();
            Assert.IsNotNull(card);
            card.Skip();
            AutoplayRunner runner = LevelAutoplays.Create("Level_01_Entry");
            Assert.IsNotNull(runner);
            yield return WaitUntil(() => runner.Passed.HasValue, 90f);
            Assert.IsTrue(runner.Passed == true, runner.FailReason);
            yield return WaitUntil(() => Menu != null && Menu.ChapterCompleteVisible, 5f + ChapterOutroDirector.MoveSeconds);
            // Outside chapter 5 an ending is still the generic overview: no staged shot, no dip to black.
            Assert.IsTrue(Puzzle.Outro.IsPlaying);
            Assert.IsNull(Puzzle.Outro.Shot);
            Assert.Greater(Puzzle.Outro.Radius, 5f);
            Assert.AreEqual(0f, Puzzle.Outro.FadeAlpha);
            Assert.IsTrue(Menu.ChapterCompleteVisible);
            yield return WaitSeconds(0.1f); // GameMenuView.Update populates title/stats/button
            Assert.IsFalse(Menu.CompleteScreenVisible);
            Assert.AreEqual("CHAPTER 1 COMPLETE", Menu.ChapterCompleteTitle);
            Assert.AreEqual("THE TUTORIAL", Root(Menu).Q<Label>("chapter-complete-subtitle").text);
            Assert.IsTrue(Root(Menu).Q("chapter-complete-layer").ClassListContains("menu-layer--visible"));
            Button next = Root(Menu).Q<Button>("chapter-continue");
            Assert.IsNotNull(next);
            Assert.AreEqual(nextPlayable, next.visible);
            if (nextPlayable) Assert.AreEqual("CONTINUE TO CHAPTER 2", next.text);
            Assert.AreEqual(Puzzle.CompletionSeconds, LevelFlowDirector.ChapterSeconds, 0.01f);
            Assert.Greater(LevelFlowDirector.ChapterSeconds, 0f);
            Assert.AreEqual(Puzzle.Rotations, LevelFlowDirector.ChapterRotations);
            Assert.AreEqual(Puzzle.Connects, LevelFlowDirector.ChapterConnects);
            Assert.AreEqual(UiText.Get("complete.stats", (int)(LevelFlowDirector.ChapterSeconds / 60f),
                (int)(LevelFlowDirector.ChapterSeconds % 60f), LevelFlowDirector.ChapterRotations,
                LevelFlowDirector.ChapterConnects), Root(Menu).Q<Label>("chapter-complete-stats").text);
            string complete = m_ChapterEvents.Single(line => line.Contains("chapter_complete "));
            StringAssert.Contains("chapter=ch1", complete);
            StringAssert.Contains("time=", complete);
            StringAssert.Contains("levels=1", complete);
            GameProgress.Reload();
            Assert.IsTrue(GameProgress.Current.IsChapterCompleted("ch1"));
            Assert.AreEqual(!nextPlayable, GameProgress.Current.GameCompleted);
            Assert.AreEqual("Level_01_Entry", ActiveScene, "no automatic cross-chapter load");
        }

        [UnityTest]
        public IEnumerator NonEndingChapterEnd_NextPublishedChapter_ContinueLoadsItsFirstLevel()
        {
            yield return CompleteSingleLevelChapter(nextPlayable: true);
            Assert.IsTrue(GameProgress.Current.IsUnlocked("Level_02_Rotation"));
            var priority = Application.backgroundLoadingPriority;
            var menu = Menu;
            try
            {
                Application.backgroundLoadingPriority = ThreadPriority.BelowNormal;
                menu.ChooseChapterContinue();
                menu.ChooseChapterContinue(); // double submit must not capture the temporary priority again
                yield return WaitUntil(() => ActiveScene == "Level_02_Rotation" && Puzzle != null, 8f);
                Assert.AreEqual(ThreadPriority.BelowNormal, Application.backgroundLoadingPriority);
            }
            finally { Application.backgroundLoadingPriority = priority; }
            Assert.AreEqual("Level_02_Rotation", ActiveScene);
            yield return WaitUntil(() => Object.FindAnyObjectByType<ChapterView>()?.IsShowing == true, 3f);
            Assert.IsTrue(Object.FindAnyObjectByType<ChapterView>().IsShowing);
            StringAssert.Contains("CHAPTER 2", Object.FindAnyObjectByType<ChapterView>().CardText);
            Assert.IsTrue(m_ChapterEvents.Any(line => line.Contains("chapter_start ") && line.Contains("chapter=ch2")));
        }

        [UnityTest]
        public IEnumerator NonEndingChapterEnd_OnlyUnpublishedChapterRemains_ContinueDoesNothing_MainMenuWorks()
        {
            yield return CompleteSingleLevelChapter(nextPlayable: false);
            Menu.ChooseChapterContinue();
            yield return WaitSeconds(0.3f);
            Assert.AreEqual("Level_01_Entry", ActiveScene);
            Assert.IsTrue(Menu.ChapterCompleteVisible);
            Menu.ChooseMainMenu();
            yield return WaitUntil(() => ActiveScene == LevelSequence.MainMenuScene && MainMenu != null, 8f);
            Assert.AreEqual(LevelSequence.MainMenuScene, ActiveScene);
            Assert.IsNotNull(MainMenu);
            Assert.IsTrue(GameProgress.Current.IsChapterCompleted("ch1"));
        }
    }
}
