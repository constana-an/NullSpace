using System;
using UnityEngine;

namespace NullSpace.Core
{
    /// <summary>
    /// SYS-04 player settings (Settings screen in the main menu and the pause menu), persisted in PlayerPrefs and
    /// applied live: every reader asks for the current value each frame or listens to <see cref="Changed"/>.
    ///
    /// A setting the player never touched has no PlayerPrefs key and resolves to the fallback the caller passes in
    /// (the <c>PlayerTuning</c> value, so SO_Player_Default stays the designer's default and play-mode tuning still
    /// works). Screens without a player (main menu) use the <c>Default*</c> constants, which must match
    /// SO_Player_Default (EditMode test). The rotation comfort mode lives in <see cref="ComfortSettings"/>.
    /// </summary>
    public static class GameSettings
    {
        const string SensitivityKey = "NullSpace.Settings.MouseSensitivity";
        const string InvertYKey = "NullSpace.Settings.InvertY";
        const string FovKey = "NullSpace.Settings.FieldOfView";
        const string BobKey = "NullSpace.Settings.ViewBobScale";
        const string UiScaleKey = "NullSpace.Settings.UiScale";
        const string LanguageKey = "NullSpace.Settings.Language";
        const string MasterVolumeKey = "NullSpace.Settings.MasterVolume";
        const string MusicVolumeKey = "NullSpace.Settings.MusicVolume";
        const string AmbientVolumeKey = "NullSpace.Settings.AmbientVolume";
        const string ContrastKey = "NullSpace.Settings.HighContrast";
        const string LongHintsKey = "NullSpace.Settings.LongHints";
        const string MirrorKey = "NullSpace.Settings.AdaptiveReflections";
        const string EffectsVolumeKey = "NullSpace.Settings.EffectsVolume";

        /// <summary>Degrees of turn per mouse count (S6C default, see Issues.md "mouse sensitivity").</summary>
        public const float DefaultMouseSensitivity = 0.22f;
        public const bool DefaultInvertY = false;
        public const float DefaultFieldOfView = 75f;
        public const float DefaultViewBobScale = 1f;

        /// <summary>UI scale (polish 2026-11-19): multiplies every UI Toolkit panel (HUD, menus) on top of the 1080p reference.</summary>
        public const float DefaultUiScale = 1f, MinUiScale = 0.8f, MaxUiScale = 1.5f;

        public static float UiScale => PlayerPrefs.HasKey(UiScaleKey) ? Mathf.Clamp(PlayerPrefs.GetFloat(UiScaleKey), MinUiScale, MaxUiScale) : DefaultUiScale;

        public static void SetUiScale(float scale)
        {
            PlayerPrefs.SetFloat(UiScaleKey, Mathf.Clamp(scale, MinUiScale, MaxUiScale));
            Save();
        }

        public const float MinFieldOfView = 60f;
        public const float MaxFieldOfView = 100f;

        /// <summary>Sensitivity slider: 1..10, 5 = default, every 2 steps doubles (0.055 .. 1.24 deg/count).</summary>
        public const float MinSensitivityScale = 1f;
        public const float MaxSensitivityScale = 10f;
        public const float DefaultSensitivityScale = 5f;

        // --- Volumes (S8C, SYS-06: read through AudioBus.Effective) ----------------------------------------------

        public const float DefaultMasterVolume = 1f;
        public const float DefaultMusicVolume = 0.6f;
        public const float DefaultEffectsVolume = 1f;

        /// <summary>Everything multiplied together first: 0..1.</summary>
        public static float MasterVolume => Volume(MasterVolumeKey, DefaultMasterVolume);
        /// <summary>Existing profiles keep the original linked mix until the player separates ambience.</summary>
        public static float MusicVolume => Volume(MusicVolumeKey, DefaultMusicVolume);
        /// <summary>The Effects setting governs the Sfx + Ui buses.</summary>
        public static float EffectsVolume => Volume(EffectsVolumeKey, DefaultEffectsVolume);

        public static bool AmbientLinked => !PlayerPrefs.HasKey(AmbientVolumeKey);
        public static float AmbientVolume => Volume(AmbientVolumeKey, MusicVolume);
        public static void SetAmbientVolume(float volume) => SetVolume(AmbientVolumeKey, volume);

        public static void SetAmbientLinked(bool linked)
        {
            if (linked == AmbientLinked) return;
            if (linked) PlayerPrefs.DeleteKey(AmbientVolumeKey);
            else PlayerPrefs.SetFloat(AmbientVolumeKey, MusicVolume);
            Save();
        }

        internal static bool TourHighContrast { get; set; }
        public static bool HighContrast => TourHighContrast || PlayerPrefs.GetInt(ContrastKey, 0) == 1;
        public static bool LongHints => PlayerPrefs.GetInt(LongHintsKey, 0) == 1;
        public static float MessageDuration(float seconds) => LongHints ? seconds * 2f : seconds;
        public static bool AdaptiveReflections => PlayerPrefs.GetInt(MirrorKey, 0) == 1;
        public static void SetHighContrast(bool on) => SetFlag(ContrastKey, on);
        public static void SetLongHints(bool on) => SetFlag(LongHintsKey, on);
        public static void SetAdaptiveReflections(bool on) => SetFlag(MirrorKey, on);

        static void SetFlag(string key, bool on)
        {
            PlayerPrefs.SetInt(key, on ? 1 : 0);
            Save();
        }

        public static bool HasMasterVolume => PlayerPrefs.HasKey(MasterVolumeKey);
        public static bool HasMusicVolume => PlayerPrefs.HasKey(MusicVolumeKey);
        public static bool HasEffectsVolume => PlayerPrefs.HasKey(EffectsVolumeKey);

        public static void SetMasterVolume(float volume) => SetVolume(MasterVolumeKey, volume);
        public static void SetMusicVolume(float volume) => SetVolume(MusicVolumeKey, volume);
        public static void SetEffectsVolume(float volume) => SetVolume(EffectsVolumeKey, volume);

        static float Volume(string key, float fallback) =>
            PlayerPrefs.HasKey(key) ? Mathf.Clamp01(PlayerPrefs.GetFloat(key)) : fallback;

        static void SetVolume(string key, float volume)
        {
            PlayerPrefs.SetFloat(key, Mathf.Clamp01(volume));
            Save();
        }

        /// <summary>Raised after any setting changed (live apply).</summary>
        public static event Action Changed;

        // --- UI language (S7C, surfaced through UiText.Language) ---------------------------------------------------

        /// <summary>Default UI language: English.</summary>
        public const UiLanguage DefaultLanguage = UiLanguage.English;

        /// <summary>UI language persisted in PlayerPrefs. Not part of <see cref="ResetToDefaults"/>: it is a player
        /// preference, not a tuning value, and survives "reset to defaults" and scene restarts. Set through
        /// <see cref="UiText.Language"/> so views retranslate; the event is raised there, not here.</summary>
        public static UiLanguage Language
        {
            get
            {
                int stored = PlayerPrefs.GetInt(LanguageKey, (int)DefaultLanguage);
                return Enum.IsDefined(typeof(UiLanguage), stored) ? (UiLanguage)stored : DefaultLanguage;
            }
            set
            {
                PlayerPrefs.SetInt(LanguageKey, (int)value);
                PlayerPrefs.Save();
            }
        }

        /// <summary>Slider position (1..10) to degrees per count: exponential, so the range is wide and even.</summary>
        public static float ScaleToSensitivity(float scale) =>
            DefaultMouseSensitivity * Mathf.Pow(2f, (Mathf.Clamp(scale, MinSensitivityScale, MaxSensitivityScale) - DefaultSensitivityScale) * 0.5f);

        public static float SensitivityToScale(float degreesPerCount) =>
            Mathf.Clamp(DefaultSensitivityScale + 2f * Mathf.Log(Mathf.Max(1e-4f, degreesPerCount) / DefaultMouseSensitivity, 2f),
                MinSensitivityScale, MaxSensitivityScale);

        // --- Mouse sensitivity (degrees per count) ----------------------------------------------------------------

        public static bool HasMouseSensitivity => PlayerPrefs.HasKey(SensitivityKey);

        public static float MouseSensitivity(float fallback) =>
            HasMouseSensitivity ? PlayerPrefs.GetFloat(SensitivityKey, fallback) : fallback;

        public static void SetMouseSensitivity(float degreesPerCount)
        {
            PlayerPrefs.SetFloat(SensitivityKey, Mathf.Clamp(degreesPerCount, ScaleToSensitivity(MinSensitivityScale),
                ScaleToSensitivity(MaxSensitivityScale)));
            Save();
        }

        // --- Invert Y ---------------------------------------------------------------------------------------------

        public static bool InvertY(bool fallback) => PlayerPrefs.HasKey(InvertYKey) ? PlayerPrefs.GetInt(InvertYKey) != 0 : fallback;

        public static void SetInvertY(bool invert)
        {
            PlayerPrefs.SetInt(InvertYKey, invert ? 1 : 0);
            Save();
        }

        // --- Field of view (vertical, degrees) --------------------------------------------------------------------

        public static float FieldOfView(float fallback) =>
            PlayerPrefs.HasKey(FovKey) ? Mathf.Clamp(PlayerPrefs.GetFloat(FovKey), MinFieldOfView, MaxFieldOfView) : fallback;

        public static void SetFieldOfView(float degrees)
        {
            PlayerPrefs.SetFloat(FovKey, Mathf.Clamp(degrees, MinFieldOfView, MaxFieldOfView));
            Save();
        }

        // --- View bob scale (0 = off, GDD 6.2 comfort) ------------------------------------------------------------

        public static float ViewBobScale(float fallback) =>
            PlayerPrefs.HasKey(BobKey) ? Mathf.Clamp01(PlayerPrefs.GetFloat(BobKey)) : fallback;

        public static void SetViewBobScale(float scale)
        {
            PlayerPrefs.SetFloat(BobKey, Mathf.Clamp01(scale));
            Save();
        }

        /// <summary>Forgets every override (back to SO_Player_Default); rotation comfort back to Smooth unless told not to.</summary>
        public static void ResetToDefaults(bool includeComfort = true)
        {
            PlayerPrefs.DeleteKey(SensitivityKey);
            PlayerPrefs.DeleteKey(InvertYKey);
            PlayerPrefs.DeleteKey(FovKey);
            PlayerPrefs.DeleteKey(BobKey);
            PlayerPrefs.DeleteKey(UiScaleKey);
            PlayerPrefs.DeleteKey(MasterVolumeKey);
            PlayerPrefs.DeleteKey(MusicVolumeKey);
            PlayerPrefs.DeleteKey(AmbientVolumeKey);
            PlayerPrefs.DeleteKey(ContrastKey);
            PlayerPrefs.DeleteKey(LongHintsKey);
            PlayerPrefs.DeleteKey(MirrorKey);
            PlayerPrefs.DeleteKey(EffectsVolumeKey);
            if (includeComfort) ComfortSettings.Rotation = RotationComfort.Smooth;
            Save();
        }

        static void Save()
        {
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        /// <summary>One line for Player.log / the F3 overlay.</summary>
        public static string Describe(float fallbackSensitivity, bool fallbackInvert, float fallbackFov, float fallbackBob) =>
            $"sensitivity={MouseSensitivity(fallbackSensitivity):0.###} invertY={InvertY(fallbackInvert)} " +
            $"fov={FieldOfView(fallbackFov):0} bob={ViewBobScale(fallbackBob):0.##} ui={UiScale:0.##} comfort={ComfortSettings.Rotation} " +
            $"master={MasterVolume:0.##} music={MusicVolume:0.##} effects={EffectsVolume:0.##}";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Changed = null;
    }
}
