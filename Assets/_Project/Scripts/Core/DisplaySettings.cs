using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NullSpace.Core
{
    public enum DisplayMode { Fullscreen, Windowed }

    /// <summary>
    /// Step 5 display settings (Settings screen, DISPLAY tab): window mode, resolution, vSync and a frame-rate cap.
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

        /// <summary>Forgets every choice: fullscreen at the display's own resolution, vSync on, no cap.</summary>
        public static void ResetToDefaults()
        {
            bool hadScreen = HasMode || HasResolution;
            PlayerPrefs.DeleteKey(ModeKey);
            PlayerPrefs.DeleteKey(WidthKey);
            PlayerPrefs.DeleteKey(HeightKey);
            PlayerPrefs.DeleteKey(VSyncKey);
            PlayerPrefs.DeleteKey(FrameCapKey);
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

        // --- pure helpers (EditMode tests) --------------------------------------------------------------------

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
            $"vsync={VSync} cap={(FrameCap == 0 ? "off" : FrameCap.ToString())}";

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
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            Application.targetFrameRate = FrameCap == 0 ? -1 : FrameCap;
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
            ApplyTiming();
            bool launchChoseScreen = Environment.GetCommandLineArgs().Any(a => a.StartsWith("-screen-", StringComparison.Ordinal));
            if (!launchChoseScreen && (HasMode || HasResolution)) ApplyScreen(Resolution(NativeResolution()), Mode);
            Debug.Log($"[Settings] display start {Describe()}");
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Changed = null;
    }
}
