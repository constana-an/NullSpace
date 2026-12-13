using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Build acceptance tour (polish line, 2026-11-18): only active with <c>-tour &lt;menu|outro|ending|shots&gt;</c>. It saves
    /// screenshots and frame-time summaries from inside a player build, so the menus, chapter outro and the 06 ending
    /// choice can be checked without capturing the desktop or driving the real keyboard.
    /// <list type="bullet">
    /// <item><c>-tour menu -tourChapter N</c>: a save whose Continue is chapter N's first level → main menu backdrop.</item>
    /// <item><c>-tour outro -level X [-tourReduced]</c>: teleports onto X's goal → chapter outro and complete band.</item>
    /// <item><c>-tour ending -tourInput mouse|key</c>: starts the 06 ending, then clicks "continue to chapter 2" with a
    /// queued mouse event (or presses Enter) through the Input System; logs which scene loads next.</item>
    /// <item><c>-tour shots -level X -tourShots file.json</c>: poses, setups, screenshots and frame times from a step
    /// list (BuildTourShots.cs).</item>
    /// </list>
    /// Always uses its own save file (<c>progress-tour.json</c>); <c>-tourOut &lt;dir&gt;</c> is where the PNGs go.
    /// Log lines start with <c>[Tour]</c>; the player quits when the tour ends (exit code 0 / 1).
    /// </summary>
    public sealed partial class BuildTour : MonoBehaviour
    {
        public const string Argument = "-tour";
        const string ProgressFileName = "progress-tour.json";

        string m_Mode, m_Out, m_Input, m_ShotsPath;
        int m_Chapter;
        bool m_Reduced;
        RotationComfort m_ComfortBefore;
        bool m_Failed;
        readonly Dictionary<string, List<float>> m_Frames = new Dictionary<string, List<float>>();
        string m_Phase;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, Argument);
            if (Application.isEditor || i < 0 || i + 1 >= args.Length) return;
            string profile = Arg(args, "-operaCandidateProfile") ?? Application.persistentDataPath;
            GameProgress.FilePathOverride = Path.Combine(profile, ProgressFileName);
            GameProgress.Reload();
            var go = new GameObject(nameof(BuildTour));
            DontDestroyOnLoad(go);
            var tour = go.AddComponent<BuildTour>();
            tour.m_Mode = args[i + 1];
            tour.m_Out = Arg(args, "-tourOut") ?? Path.Combine(Application.persistentDataPath, "tour");
            tour.m_Input = Arg(args, "-tourInput") ?? "mouse";
            int.TryParse(Arg(args, "-tourChapter") ?? "1", out tour.m_Chapter);
            tour.m_Reduced = Array.IndexOf(args, "-tourReduced") >= 0;
            GameSettings.TourHighContrast = Array.IndexOf(args, "-tourContrast") >= 0;
            tour.m_ShotsPath = Arg(args, "-tourShots");
            if (tour.m_Mode == "shots" || tour.m_Mode == "opera") CheckpointStore.Clear();   // the tour's own checkpoint file: start at the spawn
            Directory.CreateDirectory(tour.m_Out);

            GameProgress progress = GameProgress.Current;
            progress.Clear();
            string mirrors = Arg(args, "-tourMirrors");
            if (mirrors == "adaptive" || mirrors == "full")
                Rendering.BoulleeMirrorReflection.TourAdaptive = mirrors == "adaptive";
            // Language overrides for in-game captures must never write PlayerPrefs.
            if (tour.m_Mode == "shots" && Arg(args, "-tourLanguage") is string language)
                UiText.UseInMemoryLanguage(language == "en" ? UiLanguage.English : UiLanguage.Chinese);
            if (tour.m_Mode == "frontend")
            {
                UiText.UseInMemoryLanguage(Arg(args, "-tourLanguage") == "en" ? UiLanguage.English : UiLanguage.Chinese);
                if (tour.m_Chapter > 0) progress.MarkCompleted(LevelSequence.First, 72f, 3);
            }
            if (tour.m_Mode == "menu" || tour.m_Mode == "frontend")
            {
                ChapterInfo chapter = Chapters.All.Where(c => c.IsPlayable).ElementAtOrDefault(tour.m_Chapter - 1);
                if (chapter != null) progress.MarkReached(chapter.Levels[0]);
            }
            Debug.Log($"[Tour] install mode={tour.m_Mode} chapter={tour.m_Chapter} input={tour.m_Input} out={tour.m_Out} " +
                      $"current={progress.CurrentLevel}");
        }

        static string Arg(string[] args, string name)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        IEnumerator Start()
        {
            m_ComfortBefore = ComfortSettings.Rotation;
            if (m_Reduced) ComfortSettings.Rotation = RotationComfort.ReducedMotion;
            else if (m_Mode == "opera") ComfortSettings.Rotation = RotationComfort.Smooth;
            Debug.Log($"[Tour] start {Screen.width}x{Screen.height} vSync={QualitySettings.vSyncCount} " +
                      $"target={Application.targetFrameRate} scene={SceneManager.GetActiveScene().name} contrast={GameSettings.HighContrast} rotation={ComfortSettings.Rotation}");
            IEnumerator run = m_Mode switch
            {
                "menu" => Menu(),
                "frontend" => Frontend(),
                "outro" => Outro(),
                "transition" => Transition(),
                "ending" => Ending(),
                "shots" => Shots(),
                "opera" => OperaTakes(),
                _ => Fail("unknown mode " + m_Mode),
            };
            yield return run;
            Report();
            foreach (var mirror in FindObjectsByType<Rendering.BoulleeMirrorReflection>(FindObjectsSortMode.None))
                Debug.Log($"[Tour] mirror renders={mirror.RenderCount} reused={mirror.ReuseCount}");
            if (m_Mode == "frontend") UiText.ReleaseInMemoryLanguage();
            GameSettings.TourHighContrast = false;
            if (m_Reduced || m_Mode == "opera") ComfortSettings.Rotation = m_ComfortBefore;
            PlayerPrefs.Save();
            Debug.Log(m_Failed ? "[Tour] FAIL" : "[Tour] PASS");
            Application.Quit(m_Failed ? 1 : 0);
        }

        void Update()
        {
            if (m_Mode == "opera" && Time.frameCount % 12 == 0) SampleMemory();
            if (m_Phase == null) return;
            if (!m_Frames.TryGetValue(m_Phase, out List<float> list)) m_Frames[m_Phase] = list = new List<float>();
            list.Add(Time.unscaledDeltaTime);
        }

        IEnumerator Fail(string why)
        {
            Debug.LogError("[Tour] " + why);
            m_Failed = true;
            yield break;
        }

        IEnumerator Wait(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(m_Out, name + ".png");
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log($"[Tour] shot {path} t={Time.realtimeSinceStartup:F1}");
        }

        // --- main menu ------------------------------------------------------------------------------------------

        IEnumerator Frontend()
        {
            yield return Wait(3f);
            var menu = FindAnyObjectByType<MainMenuView>();
            if (menu == null || menu.ContinueAvailable != (m_Chapter > 0))
            {
                yield return Fail("menu progress did not survive reload");
                yield break;
            }
            var root = menu.GetComponent<UIDocument>().rootVisualElement;
            // Exercise the panel at maximum zoom without changing the user's preferences.
            if (Arg(Environment.GetCommandLineArgs(), "-tourZoom") == "150")
            {
                var document = menu.GetComponent<UIDocument>();
                document.panelSettings.scale *= 1.5f;
                yield return Wait(.5f);
            }
            yield return Shot("main");
            if (menu.ContinueAvailable)
            {
                menu.ChooseNewGame();
                yield return Wait(.25f);
                if (!menu.ConfirmingNewGame || root.focusController?.focusedElement != root.Q<Button>("menu-cancel-new"))
                    yield return Fail("cancel did not receive focus");
                yield return Shot("new-confirm");
                menu.CancelNewGame();
                yield return Wait(.2f);
                if (!menu.ContinueAvailable || root.focusController?.focusedElement != root.Q<Button>("menu-new"))
                    yield return Fail("cancel lost the saved entry or focus");
            }
            menu.ShowChapters(true);
            yield return Wait(.55f);
            yield return Shot("chapters");
            var chapter = Chapters.Of(LevelSequence.First);
            menu.ChooseChapter(chapter.Id);
            yield return Wait(.55f);
            yield return Shot("levels");
            menu.BackFromLevels();
            yield return Wait(.4f);
            if (root.focusController?.focusedElement != root.Q<Button>("menu-chapter-" + chapter.Id))
                yield return Fail("chapter focus was lost");
            menu.ShowChapters(false);
            menu.OpenSettings();
            foreach (string page in SettingsView.PageNames)
            {
                menu.Settings.ShowPage(page);
                yield return Wait(.45f);
                yield return Shot(page);
            }
            menu.Settings.Back();
            yield return Wait(.5f);
            if (menu.SettingsOpen || menu.LevelSelectOpen || menu.ChaptersOpen) yield return Fail("menu not restored");
        }

        IEnumerator Menu()
        {
            yield return Wait(4f);
            var selector = FindAnyObjectByType<Rendering.MenuBackdropSelector>();
            Debug.Log($"[Tour] menu scene={SceneManager.GetActiveScene().name} backdrop={selector?.ActiveBackdrop ?? "hall"} " +
                      $"renderers={FindObjectsByType<Renderer>(FindObjectsSortMode.None).Count(r => r.enabled && r.gameObject.activeInHierarchy)}");
            yield return Shot($"menu_ch{m_Chapter}");
            m_Phase = $"menu_ch{m_Chapter}";
            yield return Wait(10f);
            m_Phase = null;
        }

        // --- chapter outro --------------------------------------------------------------------------------------

        // Time the normal completion and chapter button separately, with no screenshot encoding in either sample.
        IEnumerator Transition()
        {
            yield return WaitForLevel();
            var player = FindAnyObjectByType<PlayerMotor>();
            var goal = FindObjectsByType<GoalZone>(FindObjectsSortMode.None).FirstOrDefault(g => g.GoalId != NightDirector.NightGoalId);
            var view = FindAnyObjectByType<GameMenuView>();
            var level = SceneManager.GetActiveScene().name;
            var chapter = Chapters.Of(level);
            var next = chapter == null ? null : Chapters.NextChapter(chapter);
            if (player == null || goal == null || view == null || next == null || next.Levels.Count == 0)
            {
                yield return Fail("need a day goal and a following chapter");
                yield break;
            }
            player.Teleport(goal.transform.position, player.transform.rotation);
            m_Phase = "goal";
            float start = Time.realtimeSinceStartup;
            while (!view.ChapterCompleteVisible && Time.realtimeSinceStartup - start < 15f) yield return null;
            yield return null;
            m_Phase = null;
            if (!view.ChapterCompleteVisible || view.ChapterCompleteTitle != UiText.Get("chapter.complete", Chapters.NumberOf(chapter)))
            {
                yield return Fail("chapter title after day goal: " + view.ChapterCompleteTitle);
                yield break;
            }
            yield return Wait(.3f);
            m_Phase = "advance";
            start = Time.realtimeSinceStartup;
            view.ChooseChapterContinue();
            string target = next.Levels[0];
            while (SceneManager.GetActiveScene().name != target && Time.realtimeSinceStartup - start < 30f) yield return null;
            yield return new WaitForEndOfFrame();
            float elapsed = Time.realtimeSinceStartup - start;
            yield return null;
            m_Phase = null;
            if (SceneManager.GetActiveScene().name != target) yield return Fail("did not load " + target);
            Debug.Log($"[Tour] transition from={level} to={target} firstFrameMs={elapsed * 1000:F1}");
            if (target == "Level_C6_SnowInn" && Environment.GetCommandLineArgs().Contains("-tourCheckInn"))
                yield return CheckInnArrival();
            else yield return Wait(1f);
        }

        // Separate from timed runs. Observe the actual deck and steam objects rather
        // than inferring their readiness from sceneLoaded or the last loading frame.
        IEnumerator CheckInnArrival()
        {
            var steam = SteamSystem.Find();
            var music = NullSpace.Audio.SnowInnMusicDirector.Active;
            if (steam == null || steam.Presenter == null || music == null)
            {
                yield return Fail("missing steam presenter or inn music at arrival");
                yield break;
            }
            var blocks = steam.Blocks.ToArray();
            var beds = music.GetComponentsInChildren<AudioSource>(true)
                .Where(s => s.name.StartsWith("SnowInnMusic_", StringComparison.Ordinal) && s.loop).ToArray();
            float start = Time.realtimeSinceStartup;
            int first = Time.frameCount;
            bool sound = false, effects = false;
            while (Time.realtimeSinceStartup - start < 4f && !(sound && effects))
            {
                if (!sound && beds.Any(s => s.isPlaying && s.volume > .002f))
                {
                    sound = true;
                    Debug.Log($"[Tour] inn bed frame={Time.frameCount - first} ms={(Time.realtimeSinceStartup - start) * 1000:F1}");
                }
                if (!effects && blocks.Length > 0 && blocks.All(b => b.IsSolid && b.transform.Find("Drips") != null))
                {
                    effects = true;
                    Debug.Log($"[Tour] inn ice count={blocks.Length} frame={Time.frameCount - first} ms={(Time.realtimeSinceStartup - start) * 1000:F1}");
                }
                yield return null;
            }
            if (!sound || !effects)
            {
                yield return Fail($"inn bed={sound} effects={effects}");
                yield break;
            }
            yield return Wait(1f);
            var texture = blocks.First().transform.Find("Vapour").GetComponent<ParticleSystemRenderer>()
                .sharedMaterial.GetTexture("_BaseMap");
            Debug.Log($"[Tour] inn vapour texture={texture.name} size={texture.width}x{texture.height}");
            yield return Shot("arrival");
            yield return Wait(.35f);
        }

        IEnumerator Outro()
        {
            yield return WaitForLevel();
            var player = FindAnyObjectByType<PlayerMotor>();
            var goal = FindAnyObjectByType<GoalZone>();
            if (player == null || goal == null) { yield return Fail("no player or goal"); yield break; }
            string level = SceneManager.GetActiveScene().name;
            m_Phase = "play";
            yield return Wait(3f);
            yield return Shot($"outro_{level}_0play");
            player.Teleport(goal.transform.position, player.transform.rotation);
            float t0 = Time.realtimeSinceStartup;
            var outro = FindAnyObjectByType<ChapterOutroDirector>();
            float[] at = { 0.6f, 1.3f, 2.2f, 3.2f, 4.5f, 6.5f, 9f, 12f };
            int k = 1;
            while (Time.realtimeSinceStartup - t0 < 13f)
            {
                outro ??= FindAnyObjectByType<ChapterOutroDirector>();
                float s = Time.realtimeSinceStartup - t0;
                m_Phase = outro != null && outro.IsPlaying ? (outro.MoveDone ? "outro_orbit" : "outro_move") : "outro_other";
                if (k - 1 < at.Length && s >= at[k - 1])
                {
                    yield return Shot($"outro_{level}_{k}");
                    k++;
                }
                yield return null;
            }
            m_Phase = null;
            Debug.Log($"[Tour] outro level={level} played={(outro != null)} reduced={m_Reduced}");
        }

        IEnumerator WaitForLevel()
        {
            float end = Time.realtimeSinceStartup + 30f;
            while (FindAnyObjectByType<PlayerMotor>() == null && Time.realtimeSinceStartup < end) yield return null;
            yield return Wait(1f);
            var card = FindAnyObjectByType<ChapterView>();
            if (card != null && card.IsShowing) card.Skip();
            yield return Wait(1f);
        }

        // --- 06 ending choice -----------------------------------------------------------------------------------

        IEnumerator Ending()
        {
            yield return WaitForLevel();
            var ending = FindAnyObjectByType<EndingDirector>();
            var view = FindAnyObjectByType<EndingView>();
            if (ending == null || view == null) { yield return Fail("no ending"); yield break; }
            string startScene = SceneManager.GetActiveScene().name;
            // Walk onto the goal like a player would (the ending starts from the roof, not from the spawn room).
            var player = FindAnyObjectByType<PlayerMotor>();
            var goal = FindAnyObjectByType<GoalZone>();
            if (player != null && goal != null) player.Teleport(goal.transform.position, player.transform.rotation);
            yield return Wait(3f);
            if (!ending.IsActive) Debug.Log($"[Tour] goal did not start the ending; begin={ending.Begin()}");
            yield return Wait(4f);
            yield return Shot("ending_pull");
            float end = Time.realtimeSinceStartup + 40f;
            while (!(view.ChoiceVisible && ending.AcceptsChoice) && Time.realtimeSinceStartup < end) yield return null;
            if (!view.ChoiceVisible) { yield return Fail("ending choice never showed"); yield break; }
            yield return Wait(0.6f);
            yield return Shot("ending_choice");
            Debug.Log($"[Tour] ending choice next='{view.NextChapterButtonText}' cursor={UnityEngine.Cursor.lockState}/{UnityEngine.Cursor.visible}");

            // Unfocused tour window: keep keyboard / mouse enabled so the queued events reach the game.
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            yield return null;
            if (m_Input == "key")
            {
                Keyboard kb = Keyboard.current;
                InputSystem.QueueStateEvent(kb, new KeyboardState(Key.Enter));
                yield return null; yield return null;
                InputSystem.QueueStateEvent(kb, new KeyboardState());
                Debug.Log("[Tour] pressed Enter");
            }
            else
            {
                var root = view.GetComponent<UIDocument>().rootVisualElement;
                Button button = root.Q<Button>("ending-next-chapter");
                Rect r = button.worldBound;
                float scale = Screen.width / Mathf.Max(1f, root.panel.visualTree.layout.width);
                var pos = new Vector2(r.center.x * scale, Screen.height - r.center.y * scale);
                Mouse mouse = Mouse.current;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = pos });
                yield return null; yield return null;
                yield return Shot("ending_hover");
                InputSystem.QueueStateEvent(mouse, new MouseState { position = pos }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left));
                yield return null; yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = pos });
                Debug.Log($"[Tour] clicked {pos} (panel {r.center}, scale {scale:F2})");
            }
            end = Time.realtimeSinceStartup + 15f;
            while (SceneManager.GetActiveScene().name == startScene && Time.realtimeSinceStartup < end) yield return null;
            string next = SceneManager.GetActiveScene().name;
            Debug.Log($"[Tour] ending chose={(ending != null && ending.ChoseNextChapter)} next={next}");
            ChapterInfo chapter2 = Chapters.All.Where(c => c.IsPlayable).ElementAtOrDefault(1);
            if (chapter2 == null || next != chapter2.Levels[0]) yield return Fail($"expected {chapter2?.Levels[0]} after the ending, got {next}");
            yield return Wait(2.5f);
            yield return Shot($"ending_next_{m_Input}");
        }

        void Report()
        {
            foreach (KeyValuePair<string, List<float>> pair in m_Frames)
            {
                List<float> s = pair.Value.OrderBy(v => v).ToList();
                if (s.Count == 0) continue;
                float avg = s.Average();
                int last = Math.Min(s.Count-1,(int)(s.Count*.99f));
                int slow = s.Count(frame => frame > 1f/30f);
                Debug.Log($"[Tour] frames phase={pair.Key} n={s.Count} avgMs={avg * 1000f:F2} medMs={s[s.Count / 2] * 1000f:F2} " +
                          $"p95Ms={s[(int)(s.Count * 0.95f)] * 1000f:F2} maxMs={s[s.Count - 1] * 1000f:F2} " +
                          $"p99Ms={s[last]*1000f:F2} over33={slow}");
            }
        }
    }
}
