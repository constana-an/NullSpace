using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NullSpace.Core
{
    public enum DisplayMode { Fullscreen, Windowed }

    /// <summary>
    /// Display settings: window mode, resolution, detail, vSync and a frame-rate cap.
    /// Persisted in PlayerPrefs like <see cref="GameSettings"/> and applied at once.
    ///
    /// Applying is a no-op in the Editor and in batch mode (tests, -nographics autoplay), so nothing here can change a
    /// test run's timing; the stored values and the pure option helpers are what the tests check. At start-up the
    /// stored window mode / resolution are applied only if the player ever chose one (an untouched install keeps
    /// Unity's own choice: native resolution, fullscreen window) and not when the launch passes <c>-screen-*</c>
    /// arguments; vSync and the cap are left alone under <c>-novsync</c> (FrameTimeProbe owns them then).
    /// </summary>
    public static class DisplaySettings
    {
        // Persistent values. Keep the default at 1 when an older profile has no key.
        public enum DetailMode { Performance = 0, Default = 1, High = 2 }

        const string DetailKey = "NullSpace.Settings.Detail";
        const string ModeKey = "NullSpace.Settings.DisplayMode";
        const string WidthKey = "NullSpace.Settings.ResolutionWidth";
        const string HeightKey = "NullSpace.Settings.ResolutionHeight";
        const string VSyncKey = "NullSpace.Settings.VSync";
        const string FrameCapKey = "NullSpace.Settings.FrameCap";

        public const DisplayMode DefaultMode = DisplayMode.Fullscreen;
        public const bool DefaultVSync = true;
        /// <summary>0 = no cap.</summary>
        public const int DefaultFrameCap = 0;
        /// <summary>The caps the screen cycles through (0 = unlimited).</summary>
        public static readonly int[] FrameCaps = { 0, 30, 60, 90, 120, 144 };
        /// <summary>
        /// A15 (user: "it should not run flat out all the time"): the rate while nothing needs full frames — the pause
        /// menu, the main menu, an unfocused window. Never above the player's own cap.
        /// </summary>
        public const int IdleFrameRate = 30;
        /// <summary>Resolutions below this are not offered (the HUD is laid out for 720p and up).</summary>
        public static readonly Vector2Int MinResolution = new Vector2Int(1280, 720);

        /// <summary>Raised after any display setting changed.</summary>
        public static event Action Changed;

        // --- stored values ------------------------------------------------------------------------------------

        public static bool HasMode => PlayerPrefs.HasKey(ModeKey);
        public static bool HasResolution => PlayerPrefs.HasKey(WidthKey) && PlayerPrefs.HasKey(HeightKey);

        public static DisplayMode Mode
        {
            get
            {
                int stored = PlayerPrefs.GetInt(ModeKey, (int)DefaultMode);
                return Enum.IsDefined(typeof(DisplayMode), stored) ? (DisplayMode)stored : DefaultMode;
            }
        }

        /// <summary>The chosen resolution, or <paramref name="fallback"/> (what the screen has now) if never chosen.</summary>
        public static Vector2Int Resolution(Vector2Int fallback) =>
            HasResolution ? new Vector2Int(PlayerPrefs.GetInt(WidthKey), PlayerPrefs.GetInt(HeightKey)) : fallback;

        public static bool VSync => PlayerPrefs.GetInt(VSyncKey, DefaultVSync ? 1 : 0) != 0;

        public static int FrameCap => SnapFrameCap(PlayerPrefs.GetInt(FrameCapKey, DefaultFrameCap));

        // Renderers may read this every frame. Avoid a native preference lookup and
        // reflection on that path. Reset the cache when entering a new play session.
        static DetailMode? s_Detail;
        public static DetailMode Detail
        {
            get
            {
                if (!s_Detail.HasValue)
                    s_Detail = ValidDetail(PlayerPrefs.GetInt(DetailKey, (int)DetailMode.Default));
                return s_Detail.Value;
            }
            set => SetDetail(value);
        }

        static DetailMode ValidDetail(int value) => value >= (int)DetailMode.Performance && value <= (int)DetailMode.High
            ? (DetailMode)value : DetailMode.Default;

        public static void SetDetail(DetailMode value)
        {
            s_Detail = ValidDetail((int)value);
            PlayerPrefs.SetInt(DetailKey, (int)s_Detail.Value);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static DetailMode NextDetail(DetailMode current) => current switch
        {
            DetailMode.Default => DetailMode.High,
            DetailMode.High => DetailMode.Performance,
            _ => DetailMode.Default
        };

        public static void SetMode(DisplayMode mode)
        {
            PlayerPrefs.SetInt(ModeKey, (int)mode);
            Save(screen: true);
        }

        public static void SetResolution(Vector2Int size)
        {
            PlayerPrefs.SetInt(WidthKey, Mathf.Max(1, size.x));
            PlayerPrefs.SetInt(HeightKey, Mathf.Max(1, size.y));
            Save(screen: true);
        }

        public static void SetVSync(bool on)
        {
            PlayerPrefs.SetInt(VSyncKey, on ? 1 : 0);
            Save(screen: false);
        }

        public static void SetFrameCap(int fps)
        {
            PlayerPrefs.SetInt(FrameCapKey, SnapFrameCap(fps));
            Save(screen: false);
        }

        /// <summary>Fullscreen at native resolution, default detail, vSync on, no cap.</summary>
        public static void ResetToDefaults()
        {
            bool hadScreen = HasMode || HasResolution;
            PlayerPrefs.DeleteKey(ModeKey);
            PlayerPrefs.DeleteKey(WidthKey);
            PlayerPrefs.DeleteKey(HeightKey);
            PlayerPrefs.DeleteKey(VSyncKey);
            PlayerPrefs.DeleteKey(FrameCapKey);
            PlayerPrefs.DeleteKey(DetailKey);
            s_Detail = null;
            PlayerPrefs.Save();
            ApplyTiming();
            if (hadScreen) ApplyScreen(NativeResolution(), DefaultMode);
            Changed?.Invoke();
        }

        static void Save(bool screen)
        {
            PlayerPrefs.Save();
            if (screen) ApplyScreen(Resolution(CurrentResolution()), Mode);
            else ApplyTiming();
            Changed?.Invoke();
        }

        // --- idle (no full frames needed) ------------------------------------------------------------------------

        static readonly HashSet<string> s_IdleReasons = new HashSet<string>();

        /// <summary>True while some reason (pause, menu, focus) asked for the idle frame rate.</summary>
        public static bool Idle => s_IdleReasons.Count > 0;

        /// <summary>Asks for (or releases) the idle frame rate for <paramref name="reason"/>; applied at once.</summary>
        public static void SetIdle(string reason, bool idle)
        {
            if (!(idle ? s_IdleReasons.Add(reason) : s_IdleReasons.Remove(reason))) return;
            ApplyTiming();
        }

        // --- pure helpers (EditMode tests) --------------------------------------------------------------------

        /// <summary>
        /// The (vSyncCount, targetFrameRate) pair for these settings. Idle turns vSync off (a target frame rate is
        /// ignored while vSync is on) and caps at <see cref="IdleFrameRate"/>, or the player's lower cap.
        /// </summary>
        public static (int vSyncCount, int targetFrameRate) Timing(bool vSync, int frameCap, bool idle)
        {
            int cap = SnapFrameCap(frameCap);
            if (idle) return (0, cap > 0 ? Mathf.Min(cap, IdleFrameRate) : IdleFrameRate);
            return (vSync ? 1 : 0, cap == 0 ? -1 : cap);
        }


        /// <summary>The nearest entry of <see cref="FrameCaps"/> (0 and negatives = unlimited).</summary>
        public static int SnapFrameCap(int fps)
        {
            if (fps <= 0) return 0;
            int best = FrameCaps[1];
            foreach (int cap in FrameCaps)
                if (cap > 0 && Mathf.Abs(cap - fps) < Mathf.Abs(best - fps)) best = cap;
            return best;
        }

        /// <summary>The cap after <paramref name="current"/> in <see cref="FrameCaps"/> (wraps), or before it.</summary>
        public static int NextFrameCap(int current, int direction = 1)
        {
            int i = Array.IndexOf(FrameCaps, SnapFrameCap(current));
            return FrameCaps[((i + direction) % FrameCaps.Length + FrameCaps.Length) % FrameCaps.Length];
        }

        /// <summary>
        /// The resolutions to offer, smallest first: the display's modes without duplicates (refresh rates collapse)
        /// and without anything under <see cref="MinResolution"/>, plus <paramref name="native"/> and
        /// <paramref name="current"/> whatever they are, so the list always holds what the screen shows now.
        /// </summary>
        public static List<Vector2Int> ResolutionOptions(IEnumerable<Vector2Int> available, Vector2Int native, Vector2Int current)
        {
            var set = new HashSet<Vector2Int>();
            foreach (Vector2Int r in available ?? Enumerable.Empty<Vector2Int>())
                if (r.x >= MinResolution.x && r.y >= MinResolution.y) set.Add(r);
            if (native.x > 0 && native.y > 0) set.Add(native);
            if (current.x > 0 && current.y > 0) set.Add(current);
            return set.OrderBy(r => r.x * (long)r.y).ThenBy(r => r.x).ToList();
        }

        /// <summary>The option next to <paramref name="current"/> (clamped at the ends; nearest by area if absent).</summary>
        public static Vector2Int StepResolution(IReadOnlyList<Vector2Int> options, Vector2Int current, int direction)
        {
            if (options == null || options.Count == 0) return current;
            int index = 0;
            long best = long.MaxValue, area = current.x * (long)current.y;
            for (int i = 0; i < options.Count; i++)
            {
                if (options[i] == current) { index = i; best = -1; break; }
                long d = Math.Abs(options[i].x * (long)options[i].y - area);
                if (d < best) { best = d; index = i; }
            }
            return options[Mathf.Clamp(index + direction, 0, options.Count - 1)];
        }

        public static string Describe() =>
            $"mode={Mode} resolution={(HasResolution ? Resolution(Vector2Int.zero).x + "x" + Resolution(Vector2Int.zero).y : "native")} " +
            $"vsync={VSync} cap={(FrameCap == 0 ? "off" : FrameCap.ToString())} detail={Detail}";

        // --- applying -----------------------------------------------------------------------------------------

        /// <summary>False in the Editor and in batch mode: nothing is applied there.</summary>
        public static bool CanApply => !Application.isEditor && !Application.isBatchMode;

        public static Vector2Int CurrentResolution() => new Vector2Int(Screen.width, Screen.height);

        public static Vector2Int NativeResolution()
        {
            Resolution r = Screen.currentResolution; // the desktop's mode while windowed, the display's in fullscreen
            DisplayInfo info = Screen.mainWindowDisplayInfo;
            return info.width > 0 && info.height > 0 ? new Vector2Int(info.width, info.height) : new Vector2Int(r.width, r.height);
        }

        public static List<Vector2Int> AvailableResolutions() =>
            ResolutionOptions(Screen.resolutions.Select(r => new Vector2Int(r.width, r.height)), NativeResolution(), CurrentResolution());

        static void ApplyTiming()
        {
            if (!CanApply || HasArg("-novsync")) return;
            (int vSyncCount, int target) = Timing(VSync, FrameCap, Idle);
            if (QualitySettings.vSyncCount == vSyncCount && Application.targetFrameRate == target) return;
            QualitySettings.vSyncCount = vSyncCount;
            Application.targetFrameRate = target;
            Debug.Log($"[Settings] timing vSync={vSyncCount} target={target} idle={string.Join(",", s_IdleReasons)}");
        }

        static void ApplyScreen(Vector2Int size, DisplayMode mode)
        {
            if (!CanApply || size.x <= 0 || size.y <= 0) return;
            Screen.SetResolution(size.x, size.y, mode == DisplayMode.Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
            Debug.Log($"[Settings] display {size.x}x{size.y} {mode}");
        }

        static bool HasArg(string name) => Environment.GetCommandLineArgs().Contains(name);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ApplyAtStartup()
        {
            if (!CanApply) return;
            // A tour can sample the actual performance preset without writing the user's preference.
            if (HasArg("-tour") && HasArg("-tourPerformance")) s_Detail = DetailMode.Performance;
            // idle reasons: the pause menu, the main menu scene, an unfocused window. Not in robot / measurement runs
            // (build tours run in a background window, autoplay walks the main menu, frame-time runs measure)
            if (!HasArg("-tour") && !HasArg("-autoplay") && !HasArg("-frametimes"))
            {
                GamePause.Changed += paused => SetIdle("pause", paused);
                Application.focusChanged += focused => SetIdle("focus", !focused);
                UnityEngine.SceneManagement.SceneManager.activeSceneChanged +=
                    (_, scene) => SetIdle("menu", scene.name == LevelSequence.MainMenuScene);
            }
            ApplyTiming();
            bool launchChoseScreen = Environment.GetCommandLineArgs().Any(a => a.StartsWith("-screen-", StringComparison.Ordinal));
            if (!launchChoseScreen && (HasMode || HasResolution)) ApplyScreen(Resolution(NativeResolution()), Mode);
            Debug.Log($"[Settings] display start {Describe()}");
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Detail = null;
            Changed = null;
            s_IdleReasons.Clear();
        }
    }
}
