using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// <c>-autoplay</c> build verification (GDD 9.5, S6B; wings per Chapters_V2_Design §5). Without <c>-level</c>:
    /// from the main menu "New Game", play every published chapter's levels in order and let the level flow carry the
    /// run to the next level (chapter title cards are dismissed, wing select screens are picked through, chapter ends
    /// are confirmed). The shortest mandatory path of a structured chapter is its teaching levels, then the first
    /// <c>wingsRequired</c> wings in declaration order, then the finale; <c>-allwings</c> runs every wing. The run
    /// ends with Prototype_01 (main solution + Reset). With <c>-level X</c>: only X.
    /// Uses its own save file so a test run never touches the player's progress. Writes <c>[Autoplay] PASS/FAIL</c>
    /// lines to Player.log and quits with exit code 0 / 1. Tests start it with <see cref="Begin"/>.
    /// </summary>
    public class AutoplaySession : MonoBehaviour
    {
        public const string Argument = "-autoplay";
        // -autoplay -openingTour [ -tourReduced ]: a fresh menu-to-first-connection run.
        internal static bool OpeningTour { get; private set; }
        public const string AllWingsArgument = "-allwings";
        /// <summary>
        /// Ch5 night §6: with <c>-autoplay</c>, play only the chapter 5 night line (<see cref="LevelC5NightAutoplay"/>:
        /// the day line through D, then the night tasks). Never part of the default chain.
        /// </summary>
        public const string NightArgument = "-night";
        /// <summary>True for a <c>-autoplay -night</c> session: <see cref="LevelAutoplays.Create"/> picks the night runner
        /// for <see cref="LevelC5MonumentAutoplay.Id"/>.</summary>
        public static bool NightLine { get; set; }
        public const string ProgressFileName = "progress-autoplay.json";
        const float LoadTimeout = 20f;
        const float RunTimeout = 150f;

        public bool? Passed { get; private set; }
        public string FailReason { get; private set; }
        public bool QuitWhenDone { get; set; }
        public IReadOnlyList<string> Plan => m_Plan;
        /// <summary>Levels whose run has passed, in order.</summary>
        public IReadOnlyList<string> PassedLevels => m_PassedLevels;

        List<string> m_Plan = new List<string>();
        readonly List<string> m_PassedLevels = new List<string>();
        bool m_StartFromMenu;
        AutoplayRunner m_FinishedRunner;
        bool m_EndingSeen;
        float m_Started;

#if !C8_PUBLIC_TRIAL
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
#endif
        static void Install()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (Application.isEditor || Array.IndexOf(args, Argument) < 0) return;
            OpeningTour = Array.IndexOf(args, "-openingTour") >= 0 && LevelCommandLine.Find(args) == null
                && Array.IndexOf(args, NightArgument) < 0;
            string directory = Application.persistentDataPath;
            if (OpeningTour || Array.IndexOf(args, "-operaChapterRoute") >= 0 || LevelCommandLine.Find(args) is OperaSanctuaryProgress.Opera or OperaSanctuaryProgress.Street)
            {
                // A concurrent rehearsal must not advance this run's sanctuary landings.
                int record = Array.IndexOf(args, FrameRecorder.Argument);
                directory = record >= 0 && record + 1 < args.Length ? Path.GetFullPath(args[record + 1])
                    : Path.Combine(Application.temporaryCachePath, "opera-autoplay", Guid.NewGuid().ToString("N"));
            }
            GameProgress.FilePathOverride = Path.Combine(directory, ProgressFileName);
            string requested = LevelCommandLine.Find(args);
            NightLine = Array.IndexOf(args, NightArgument) >= 0;
            if (NightLine)
            {
                // the night line is one level; -level (if any) must name it
                if (requested != null && requested != LevelC5MonumentAutoplay.Id)
                    Debug.LogWarning($"[Autoplay] {NightArgument} plays {LevelC5MonumentAutoplay.Id}, not {requested}");
                Begin(new List<string> { LevelC5MonumentAutoplay.Id }, startFromMenu: false, freshProgress: true).QuitWhenDone = true;
                return;
            }
            List<string> plan = requested != null
                ? new List<string> { requested }
                : OpeningTour ? Chapters.All.First(c => c.Id == "ch1").Teaching.Take(4).ToList()
                : BuildPlan(Array.IndexOf(args, AllWingsArgument) >= 0);
            Begin(plan, startFromMenu: requested == null, freshProgress: true).QuitWhenDone = true;
        }

        /// <summary>
        /// The full-run plan (Chapters_V2_Design §5): every published chapter in order — teaching levels, then the
        /// first <c>wingsRequired</c> wings of structured chapters (<paramref name="allWings"/> takes every wing),
        /// then the finale — and Prototype_01 last. Chapters without a structure keep their v1 flattened order, so
        /// with no wings anywhere the plan is identical to the v1 one.
        /// </summary>
        public static List<string> BuildPlan(bool allWings)
        {
            var plan = new List<string>();
            foreach (ChapterInfo chapter in Chapters.All)
            {
                if (!chapter.IsPlayable) continue;
                if (!chapter.HasStructure)
                {
                    plan.AddRange(chapter.Levels);
                    continue;
                }
                plan.AddRange(chapter.Teaching);
                int wingRuns = allWings ? chapter.Wings.Count : Math.Min(chapter.WingsRequired, chapter.Wings.Count);
                for (int i = 0; i < wingRuns; i++)
                    plan.AddRange(chapter.Wings[i].Levels);
                plan.AddRange(chapter.FinaleLevels);
            }
            plan.Add(PrototypeAutoplay.PrototypeLevelId);
            return plan;
        }

        /// <summary>
        /// Starts a run over <paramref name="plan"/>. With <paramref name="startFromMenu"/> the first level is opened
        /// from the main menu's New Game (the main menu must be the active scene); otherwise the run waits for it to be
        /// loaded (e.g. by <c>-level</c>) and loads it itself if nobody does.
        /// </summary>
        public static AutoplaySession Begin(IEnumerable<string> plan, bool startFromMenu, bool freshProgress)
        {
            if (freshProgress)
            {
                try
                {
                    if (File.Exists(GameProgress.FilePath)) File.Delete(GameProgress.FilePath);
                    CheckpointStore.Clear(); // Ch4: a fresh run never resumes a checkpoint
                }
                catch (IOException e)
                {
                    Debug.LogWarning($"[Autoplay] Could not clear {GameProgress.FilePath}: {e.Message}");
                }
                GameProgress.Reload();
            }
            var go = new GameObject("AutoplaySession");
            DontDestroyOnLoad(go);
            var session = go.AddComponent<AutoplaySession>();
            session.m_Plan = plan.ToList();
            session.m_StartFromMenu = startFromMenu;
            Debug.Log($"[Autoplay] Session: {string.Join(" -> ", session.m_Plan)}");
            return session;
        }

        void OnEnable() => AutoplayRunner.Finished += OnRunnerFinished;
        void OnDisable() => AutoplayRunner.Finished -= OnRunnerFinished;
        void OnRunnerFinished(AutoplayRunner runner) => m_FinishedRunner = runner;

        IEnumerator Start()
        {
            m_Started = Time.realtimeSinceStartup;
            yield return null;
            var previous = ComfortSettings.Rotation;
            if (OpeningTour)
            {
                ComfortSettings.Rotation = Array.IndexOf(Environment.GetCommandLineArgs(), "-tourReduced") >= 0
                    ? RotationComfort.ReducedMotion : RotationComfort.Smooth;
                Debug.Log($"[Autoplay] Opening tour: {ComfortSettings.Rotation}");
            }
            try { yield return RunPlan(); }
            finally { if (OpeningTour) ComfortSettings.Rotation = previous; }
            if (!Passed.HasValue) Passed = true;
            if (Passed == true)
                Debug.Log($"[Autoplay] PASS all {m_PassedLevels.Count} level run(s) " +
                          $"({string.Join(", ", m_PassedLevels)}) in {Time.realtimeSinceStartup - m_Started:F1}s");
            else Debug.LogError($"[Autoplay] FAIL: {FailReason}");
            if (QuitWhenDone)
            {
                yield return NullSpace.Core.GameClock.WaitUnscaled(1f);
                Application.Quit(Passed == true ? 0 : 1);
            }
        }

        static string ActiveScene => SceneManager.GetActiveScene().name;

        static IEnumerator UntilRealtime(Func<bool> condition, float timeout)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
        }

        static IEnumerator UntilGameClock(Func<bool> condition, float timeout)
        {
            float end = NullSpace.Core.GameClock.UnscaledTime + timeout;
            while (!condition() && NullSpace.Core.GameClock.UnscaledTime < end) yield return null;
        }

        bool Fail(string reason)
        {
            FailReason = reason;
            Passed = false;
            return false;
        }

        IEnumerator RunPlan()
        {
            for (int i = 0; i < m_Plan.Count; i++)
            {
                string level = m_Plan[i];
                string previous = i > 0 ? m_Plan[i - 1] : null;
                if (i == 0 && m_StartFromMenu)
                {
                    yield return UntilRealtime(() => FindAnyObjectByType<MainMenuView>() != null, LoadTimeout);
                    var menu = FindAnyObjectByType<MainMenuView>();
                    if (menu == null)
                    {
                        Fail($"main menu not found (active scene {ActiveScene})");
                        yield break;
                    }
                    Debug.Log($"[Autoplay] Main menu: continue={(menu.ContinueAvailable ? menu.ContinueLevel : "none")} -> New Game");
                    if (level != LevelSequence.First)
                    {
                        Fail($"a menu start must begin with {LevelSequence.First}, not {level}");
                        yield break;
                    }
                    menu.ChooseNewGame();
                }
                else if (i == 0)
                {
                    // A grace period for -level to load it, in game frames (GameClock): on wall-clock time a fixed-step
                    // test run (captureFramerate) played ~150 game seconds while waiting here and timed out before
                    // the level was even loaded. The load / run timeouts below are hang guards and stay on real time.
                    yield return UntilGameClock(() => ActiveScene == level, 3f);
                    if (ActiveScene != level) LevelFlow.LoadLevel(level, fadeIn: false);
                }
                else if (level == TideCampaign.LevelId && previous == Playtests.C8Trial.LevelId)
                {
                    if (!TideCampaign.Enter()) { Fail("Tide chapter entry failed"); yield break; }
                }
                else if (previous != null && Chapters.NextLevel(previous) == level)
                {
                    Debug.Log($"[Autoplay] Waiting for the level flow to move on to {level}");
                }
                else
                {
                    // A wing-select point (teaching end / wing end) stops the flow: the wing select screen must
                    // appear, and the wing holding the next planned level (or the finale) is picked through it.
                    if (previous != null && Chapters.NeedsWingSelect(previous))
                    {
                        yield return UntilRealtime(() =>
                        {
                            var v = FindAnyObjectByType<WingSelectView>();
                            return v != null && v.Visible;
                        }, 10f);
                        var wingSelect = FindAnyObjectByType<WingSelectView>();
                        if (wingSelect == null || !wingSelect.Visible)
                        {
                            Fail($"{previous}: the wing select screen did not appear");
                            yield break;
                        }
                        if (!wingSelect.ChooseLevel(level))
                        {
                            Fail($"{level}: the wing select screen cannot start it");
                            yield break;
                        }
                        Debug.Log($"[Autoplay]    ok: wing select -> {level}");
                    }
                    else if (ActiveScene != level) LevelFlow.LoadLevel(level, fadeIn: false);
                }

                if (level == Playtests.C8Trial.LevelId)
                {
                    yield return UntilRealtime(() => ActiveScene == level && FindAnyObjectByType<Playtests.C8Trial>(),LoadTimeout);
                    var garden = FindAnyObjectByType<Playtests.C8Trial>();
                    if (!garden || ActiveScene != level) { Fail("Garden did not load"); yield break; }
                    yield return null;
                    yield return garden.AutoplayGarden();
                    if (!garden.AutoplayPassed) { Fail("Garden route or tower checkpoint failed"); yield break; }
                    m_PassedLevels.Add(level);
                    continue;
                }
                if (level == TideCampaign.LevelId)
                {
                    yield return UntilRealtime(() => ActiveScene == level, LoadTimeout);
                    yield return null;
                    var tide = FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).OfType<ITideRoute>().FirstOrDefault();
                    if (tide == null) { Fail("Tide chapter did not load"); yield break; }
                    yield return tide.PlayRoute();
                    if (!tide.RoutePassed) { Fail("Tide chapter route or checkpoint failed"); yield break; }
                    m_PassedLevels.Add(level);
                    continue;
                }
                bool sanctuaryOnly = level == OperaSanctuaryProgress.Street;
                yield return UntilRealtime(() => ActiveScene == level && (sanctuaryOnly
                    ? FindAnyObjectByType<Playtests.ParadoxStreetArrival>() != null
                    : FindAnyObjectByType<PuzzleDirector>() != null), LoadTimeout);
                if (ActiveScene != level)
                {
                    Fail($"{level} was not loaded (active scene {ActiveScene})");
                    yield break;
                }
                Debug.Log($"[Autoplay] Level {level} loaded");
                yield return null;

                // A chapter's first level shows the title card; it never blocks input, but dismiss it so the run
                // is deterministic (Chapters_Design §6).
                var card = FindAnyObjectByType<ChapterView>();
                if (card != null && card.IsShowing)
                {
                    Debug.Log($"[Autoplay]    ok: chapter card \"{card.CardText}\" skipped");
                    card.Skip();
                }

                m_FinishedRunner = null;
                AutoplayRunner runner = LevelAutoplays.Create(level);
                if (runner == null)
                {
                    Fail($"no autoplay run for {level}");
                    yield break;
                }
                yield return UntilRealtime(() => m_FinishedRunner != null, Mathf.Max(RunTimeout, runner.TimeoutSeconds));
                if (m_FinishedRunner == null)
                {
                    Fail($"{level}: run timed out");
                    yield break;
                }
                if (m_FinishedRunner.Passed != true)
                {
                    Fail($"{level}: {m_FinishedRunner.FailReason}");
                    yield break;
                }
                m_PassedLevels.Add(level);
                if (NightLine)
                {
                    // Ch5 night §4.6: the night line completes the level on nightGoal (the night ending); the
                    // chapter-complete screen below is confirmed like the day finale's.
                    var puzzle = FindAnyObjectByType<PuzzleDirector>();
                    if (puzzle == null || !puzzle.NightEnding || !GameProgress.Current.C5NightEnding)
                    {
                        Fail($"{level}: the night line did not end on the night goal");
                        yield break;
                    }
                    Debug.Log("[Autoplay]    ok: night ending (c5NightEnding saved)");
                }

                if (level == OperaSanctuaryProgress.Opera || sanctuaryOnly)
                {
                    var opera = m_FinishedRunner as LevelC7OperaAutoplay;
                    if (opera != null && !string.IsNullOrEmpty(opera.Segment)) continue;
                    var summit = FindAnyObjectByType<NullSpace.Playtests.ParadoxStreetArrival>();
                    if (ActiveScene != OperaSanctuaryProgress.Street || summit == null || !summit.ReachedSummit)
                    {
                        Fail("the opera run ended before the summit");
                        yield break;
                    }
#if !NULLSPACE_OPERA_REVIEW
                    if ((!sanctuaryOnly && !GameProgress.Current.IsChapterCompleted("ch7")) ||
                        !GameProgress.Current.IsChapterCompleted("chSanctuary") || OperaSanctuaryProgress.Load()?.Finished != true)
                    {
                        Fail("the summit did not save chapter completion");
                        yield break;
                    }
#endif
                    // The continuous theatre runner also walked the sanctuary and rang its bell.
                    if (i+1 < m_Plan.Count && m_Plan[i+1] == OperaSanctuaryProgress.Street)
                        m_PassedLevels.Add(m_Plan[++i]);
                    if (i+1 < m_Plan.Count && m_Plan[i+1] == Playtests.C8Trial.LevelId)
                    {
                        yield return UntilGameClock(() => summit.ChoicesVisible,5);
                        summit.EnterGarden();
                        yield return UntilRealtime(() => ActiveScene == Playtests.C8Trial.LevelId,LoadTimeout);
                        if (ActiveScene != Playtests.C8Trial.LevelId) { Fail("Garden handoff failed"); yield break; }
                    }
                    else if (i + 1 < m_Plan.Count) LevelFlow.LoadMainMenu();
                    continue;
                }

                var ending = FindAnyObjectByType<EndingDirector>();
                if (ending != null && ending.IsActive)
                {
                    m_EndingSeen = true;
                    // The title offers the next chapter (2026-11-18): when the plan goes on with it, take that button
                    // (the level flow loads it, the loop below finds it loaded); otherwise choose the main menu.
                    string nextPlanned = i + 1 < m_Plan.Count ? m_Plan[i + 1] : null;
                    if (ending.OffersNextChapter)
                    {
                        yield return UntilRealtime(() => ending == null || ending.AcceptsChoice, 20f);
                        if (ending == null || !ending.AcceptsChoice)
                        {
                            Fail($"{level}: the ending title never offered its choice");
                            yield break;
                        }
                        var endingView = FindAnyObjectByType<EndingView>();
                        yield return UntilRealtime(() => endingView == null || endingView.ChoiceVisible, 3f);
                        if (endingView != null && !endingView.ChoiceVisible)
                        {
                            Fail($"{level}: the ending title shows no \"continue to chapter\" button");
                            yield break;
                        }
                        Debug.Log($"[Autoplay]    ok: ending offers \"{endingView?.NextChapterButtonText}\"");
                        if (nextPlanned == ending.NextChapter.Levels[0])
                        {
                            string target = nextPlanned;
                            ending.ChooseNextChapter();
                            yield return UntilRealtime(() => ActiveScene == target, LoadTimeout);
                            if (ActiveScene != target)
                            {
                                Fail($"{level}: \"continue to chapter\" did not load {target} (active scene {ActiveScene})");
                                yield break;
                            }
                            Debug.Log($"[Autoplay]    ok: ending -> {target}");
                            continue;
                        }
                        ending.ChooseMainMenu();
                    }
                    yield return UntilRealtime(() => ActiveScene == LevelSequence.MainMenuScene
                                                     && FindAnyObjectByType<MainMenuView>() != null, LoadTimeout);
                    if (ActiveScene != LevelSequence.MainMenuScene)
                    {
                        Fail($"{level}: the ending did not return to the main menu (active scene {ActiveScene})");
                        yield break;
                    }
                    Debug.Log("[Autoplay]    ok: ending finished, main menu loaded");
                }
                else if (LevelSequence.Contains(level) && Chapters.Of(level) != null
                         && Chapters.NextLevelInChapter(level) == null)
                {
                    // Chapter end without an ending goal: the chapter-complete screen; confirm it so the run moves on.
                    yield return UntilRealtime(() =>
                    {
                        var v = FindAnyObjectByType<GameMenuView>();
                        return v != null && v.ChapterCompleteVisible;
                    }, 5f + ChapterOutroDirector.MoveSeconds);
                    var chapterView = FindAnyObjectByType<GameMenuView>();
                    if (chapterView == null || !chapterView.ChapterCompleteVisible)
                    {
                        Fail($"{level}: chapter-complete screen not shown at the chapter end");
                        yield break;
                    }
                    // ChapterCompleteVisible is a state predicate. GameMenuView.Update paints the title next.
                    yield return null;
                    string expectedTitle = NightLine ? UiText.Get("ending.night.title")
                        : UiText.Get("chapter.complete", Chapters.NumberOf(Chapters.Of(level)));
                    if (chapterView == null || !chapterView.ChapterCompleteVisible ||
                        chapterView.ChapterCompleteTitle != expectedTitle)
                    {
                        Fail($"{level}: wrong chapter completion title after UI update");
                        yield break;
                    }
                    Debug.Log($"[Autoplay]    ok: chapter complete \"{chapterView.ChapterCompleteTitle}\"");
                    ChapterInfo nextChapter = Chapters.NextChapter(Chapters.Of(level));
                    if (nextChapter != null)
                    {
                        chapterView.ChooseChapterContinue();
                    }
                    else
                    {
                        chapterView.ChooseMainMenu();
                        yield return UntilRealtime(() => ActiveScene == LevelSequence.MainMenuScene
                                                         && FindAnyObjectByType<MainMenuView>() != null, LoadTimeout);
                        if (ActiveScene != LevelSequence.MainMenuScene)
                        {
                            Fail($"{level}: the chapter end did not return to the main menu (active scene {ActiveScene})");
                            yield break;
                        }
                    }
                }
                else if (LevelSequence.Contains(level) && LevelSequence.Next(level) == null)
                {
                    // The last level keeps its completion screen.
                    yield return UntilRealtime(() => FindAnyObjectByType<PuzzleDirector>()?.IsComplete == true, 5f);
                    var view = FindAnyObjectByType<GameMenuView>();
                    if (view == null || !view.CompleteScreenVisible)
                    {
                        Fail($"{level}: completion screen not shown at the end of the sequence");
                        yield break;
                    }
                    Debug.Log($"[Autoplay]    ok: completion screen \"{view.CompleteTitle}\"");
                }
            }

            if (OpeningTour)
            {
                // A partial chapter must advance naturally and offer Continue
                // on the fifth lesson without marking the chapter complete.
                string next = Chapters.NextLevelInChapter(m_Plan.Last());
                yield return UntilRealtime(() => ActiveScene == next && GameProgress.Current.CurrentLevel == next, LoadTimeout);
                if (ActiveScene != next)
                {
                    Fail($"expected transition to {next}, got {ActiveScene}");
                    yield break;
                }
            }
            if (m_StartFromMenu && !CheckProgress()) yield break;
        }

        /// <summary>After the full run: every level completed on disk, the last level's chapter marked complete,
        /// and Continue opens the last level.</summary>
        bool CheckProgress()
        {
            GameProgress.Reload();
            GameProgress progress = GameProgress.Current;
            foreach (string level in m_Plan.Where(LevelSequence.Contains))
                if (!progress.IsCompleted(level)) return Fail($"progress file does not record {level} as completed");
            string last = m_Plan.Last(LevelSequence.Contains);
            if (OpeningTour)
            {
                string next = Chapters.NextLevelInChapter(last);
                if (progress.CurrentLevel != next || progress.IsChapterCompleted("ch1"))
                    return Fail($"expected unfinished ch1 at {next}, got {progress.CurrentLevel}");
                Debug.Log($"[Autoplay]    ok: opening saved, Continue -> {next}");
                return true;
            }
            if (progress.CurrentLevel != last) return Fail($"Continue would open {progress.CurrentLevel}, expected {last}");
            ChapterInfo lastChapter = Chapters.Of(last);
            if (lastChapter != null && !progress.IsChapterCompleted(lastChapter.Id))
                return Fail($"progress file does not record chapter {lastChapter.Id} as completed");
            if (m_EndingSeen && !progress.GameCompleted) return Fail("the ending ran but the progress file does not record the game as completed");
            Debug.Log($"[Autoplay]    ok: progress saved ({GameProgress.FilePath}), Continue -> {progress.CurrentLevel}" +
                      (lastChapter != null ? $", chapter {lastChapter.Id} completed" : "") +
                      (m_EndingSeen ? ", game completed" : ""));
            return true;
        }
    }
}
