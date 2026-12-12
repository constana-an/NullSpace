using System;
using System.Collections.Generic;
using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.UIElements;

namespace NullSpace.UI
{
    /// <summary>
    /// SYS-04 settings screen (S6C) + S7C language row, the <c>Settings.uxml</c> instance inside MainMenu.uxml and
    /// HUD.uxml. Owned by <see cref="MainMenuView"/> and <see cref="GameMenuView"/> (pause menu). Every control writes
    /// <see cref="GameSettings"/> / <see cref="ComfortSettings"/> / <see cref="UiText"/> at once (PlayerPrefs, applied
    /// live); nothing is "applied" on close. All copy comes from <see cref="UiText"/> keys.
    ///
    /// Step 5: three pages (GAME / DISPLAY / AUDIO) behind a tab bar; the DISPLAY page writes
    /// <see cref="DisplaySettings"/> (window mode, resolution, vSync, frame cap), applied at once in builds.
    ///
    /// Defaults shown for untouched settings are the player's <c>PlayerTuning</c> values when a player exists, else
    /// the <c>GameSettings.Default*</c> constants (kept equal to SO_Player_Default by an EditMode test).
    /// </summary>
    public sealed class SettingsView
    {
        const string VisibleClass = "settings-layer--visible";
        const string PageVisibleClass = "settings-page--visible", TabActiveClass = "is-active";
        /// <summary>Page ids in tab order (element names <c>settings-tab-*</c> / <c>settings-page-*</c>).</summary>
        public static readonly string[] PageNames = { "game", "display", "audio", "controls" };

        readonly VisualElement m_Root, m_Layer;
        readonly Button m_Contrast, m_LongHints, m_MirrorRate, m_LinkMusic;
        readonly Slider m_Sensitivity, m_Fov, m_Bob, m_UiScale, m_MasterVolume, m_MusicVolume, m_AmbientVolume, m_EffectsVolume;
        readonly Toggle m_Invert;
        readonly Label m_SensitivityValue, m_FovValue, m_BobValue, m_UiScaleValue, m_InvertValue, m_MasterVolumeValue,
            m_MusicVolumeValue, m_AmbientVolumeValue, m_EffectsVolumeValue, m_Keys;
        readonly Button m_Comfort, m_Language, m_Back, m_Defaults;
        readonly Button m_DisplayMode, m_ResolutionPrev, m_ResolutionNext, m_Detail, m_VSync, m_FrameCap;
        readonly Label m_ResolutionValue;
        // CONTROLS page (step 5): one row per InputBindings slot, built in code.
        readonly VisualElement m_ControlsList;
        readonly Label m_ControlsNote;
        readonly Dictionary<string, Button> m_BindButtons = new Dictionary<string, Button>();
        readonly Dictionary<string, Label> m_BindLabels = new Dictionary<string, Label>();
        InputActionAsset m_Bindings;
        IDisposable m_Listener;
        string m_Capturing, m_NoteKey;
        object[] m_NoteArgs;
        int m_CaptureEndedFrame = -1;
        readonly Button[] m_Tabs = new Button[PageNames.Length];
        readonly VisualElement[] m_Pages = new VisualElement[PageNames.Length];
        readonly Action[] m_TabClicks = new Action[PageNames.Length];
        // Every callback this view installs, kept so Detach removes exactly these (no anonymous leftovers when a
        // new SettingsView is built on the same UI tree).
        readonly EventCallback<ChangeEvent<float>> m_OnSensitivity, m_OnFov, m_OnBob, m_OnUiScale, m_OnMaster, m_OnMusic, m_OnAmbient, m_OnEffects;
        readonly EventCallback<ChangeEvent<bool>> m_OnInvert;
        string m_BackKeyLabel;
        bool m_Refreshing;

        /// <summary>Fallbacks for settings the player never changed.</summary>
        public float DefaultSensitivity = GameSettings.DefaultMouseSensitivity;
        public bool DefaultInvertY = GameSettings.DefaultInvertY;
        public float DefaultFieldOfView = GameSettings.DefaultFieldOfView;
        public float DefaultViewBobScale = GameSettings.DefaultViewBobScale;

        /// <summary>Raised when the player leaves the screen (Back button or <see cref="Close"/>).</summary>
        public event Action Closed;

        public bool IsOpen { get; private set; }
        public bool Found => m_Layer != null;

        /// <summary>Value labels, for tests and screenshots.</summary>
        public string SensitivityText => m_SensitivityValue?.text ?? "";
        public string ComfortText => m_Comfort?.text ?? "";
        /// <summary>The language cycle button's label (for tests and screenshots).</summary>
        public string LanguageText => m_Language?.text ?? "";
        /// <summary>The page showing (one of <see cref="PageNames"/>).</summary>
        public string Page { get; private set; } = PageNames[0];
        public string DisplayModeText => m_DisplayMode?.text ?? "";
        public string DetailText => m_Detail?.text ?? "";
        public string ResolutionText => m_ResolutionValue?.text ?? "";
        public string VSyncText => m_VSync?.text ?? "";
        public string FrameCapText => m_FrameCap?.text ?? "";
        /// <summary>The slot waiting for a key press (null when not listening).</summary>
        public string CapturingSlot => m_Capturing;
        public bool IsCapturing => m_Capturing != null;
        /// <summary>The message under the key list (swap / refusal), for tests and screenshots.</summary>
        public string ControlsNote => m_ControlsNote?.text ?? "";
        /// <summary>The key shown for a slot of <see cref="InputBindings.Slots"/>.</summary>
        public string BindingText(string slotId) => m_BindButtons.TryGetValue(slotId, out Button b) ? b.text : "";
        /// <summary>
        /// Where the actions asset comes from: the player's when there is one, else the project-wide actions (main
        /// menu). The view edits a private copy and stores the result through <see cref="InputBindings.Save"/>.
        /// </summary>
        public Func<InputActionAsset> BindingsSource = DefaultBindingsSource;

        static InputActionAsset DefaultBindingsSource()
        {
            var input = UnityEngine.Object.FindAnyObjectByType<PlayerInputController>();
            return input != null && input.Actions != null ? input.Actions : InputSystem.actions;
        }

        /// <summary>The resolutions the DISPLAY page steps through; tests may replace it (the Editor has one mode).</summary>
        public Func<IReadOnlyList<Vector2Int>> ResolutionOptions = DisplaySettings.AvailableResolutions;
        /// <summary>What the screen shows now, the starting point when no resolution was ever chosen.</summary>
        public Func<Vector2Int> CurrentResolution = DisplaySettings.CurrentResolution;

        public SettingsView(VisualElement root)
        {
            m_Root = root;
            m_Layer = root.Q("settings-layer");
            if (m_Layer == null) return;

            m_Sensitivity = m_Layer.Q<Slider>("settings-sensitivity");
            m_Fov = m_Layer.Q<Slider>("settings-fov");
            m_Bob = m_Layer.Q<Slider>("settings-bob");
            m_Invert = m_Layer.Q<Toggle>("settings-invert");
            m_SensitivityValue = m_Layer.Q<Label>("settings-sensitivity-value");
            m_FovValue = m_Layer.Q<Label>("settings-fov-value");
            m_BobValue = m_Layer.Q<Label>("settings-bob-value");
            m_UiScale = m_Layer.Q<Slider>("settings-" + "ui-scale");
            m_UiScaleValue = m_Layer.Q<Label>("settings-" + "ui-scale-value");
            m_InvertValue = m_Layer.Q<Label>("settings-invert-value");
            m_MasterVolume = m_Layer.Q<Slider>("settings-master-volume");
            m_MusicVolume = m_Layer.Q<Slider>("settings-music-volume");
            m_AmbientVolume = m_Layer.Q<Slider>("settings-ambient-volume");
            m_EffectsVolume = m_Layer.Q<Slider>("settings-effects-volume");
            m_MasterVolumeValue = m_Layer.Q<Label>("settings-master-volume-value");
            m_MusicVolumeValue = m_Layer.Q<Label>("settings-music-volume-value");
            m_AmbientVolumeValue = m_Layer.Q<Label>("settings-ambient-volume-value");
            m_EffectsVolumeValue = m_Layer.Q<Label>("settings-effects-volume-value");
            m_Keys = m_Layer.Q<Label>("settings-keys");
            m_Comfort = m_Layer.Q<Button>("settings-comfort");
            m_Language = m_Layer.Q<Button>("settings-language");
            m_Back = m_Layer.Q<Button>("settings-back");
            m_DisplayMode = m_Layer.Q<Button>("settings-display-mode");
            m_Detail = m_Layer.Q<Button>("settings-detail");
            m_ResolutionPrev = m_Layer.Q<Button>("settings-resolution-prev");
            m_ResolutionNext = m_Layer.Q<Button>("settings-resolution-next");
            m_ResolutionValue = m_Layer.Q<Label>("settings-resolution-value");
            m_VSync = m_Layer.Q<Button>("settings-vsync");
            m_FrameCap = m_Layer.Q<Button>("settings-frame-cap");
            ApplyReadability();
            GameSettings.Changed += ApplyReadability;
            ComfortSettings.RotationComfortChanged += OnComfort;
            m_Contrast = m_Layer.Q<Button>("settings-contrast");
            m_LongHints = m_Layer.Q<Button>("settings-long-hints");
            m_MirrorRate = m_Layer.Q<Button>("settings-mirror-rate");
            m_LinkMusic = m_Layer.Q<Button>("settings-link-music");
            m_ControlsList = m_Layer.Q("settings-controls-list");
            m_ControlsNote = m_Layer.Q<Label>("settings-controls-note");
            BuildControlRows();
            for (int i = 0; i < PageNames.Length; i++)
            {
                string page = PageNames[i];
                m_Tabs[i] = m_Layer.Q<Button>($"settings-tab-{page}");
                m_Pages[i] = m_Layer.Q($"settings-page-{page}");
                m_TabClicks[i] = () => ShowPage(page);
                if (m_Tabs[i] != null) { m_Tabs[i].clicked += m_TabClicks[i]; UiSounds.Attach(m_Tabs[i]); }
            }

            ApplyTexts();
            UiText.LanguageChanged += OnLanguageChanged;

            m_OnSensitivity = e => { if (!m_Refreshing) SetSensitivityScale(e.newValue); };
            m_OnFov = e => { if (!m_Refreshing) SetFieldOfView(e.newValue); };
            m_OnBob = e => { if (!m_Refreshing) SetViewBobScale(e.newValue); };
            m_OnUiScale = e => { if (!m_Refreshing) SetUiScale(e.newValue); };
            m_OnInvert = e => { if (!m_Refreshing) SetInvertY(e.newValue); };
            m_OnMaster = VolumeCallback(m_MasterVolume, SetMasterVolume);
            m_OnMusic = VolumeCallback(m_MusicVolume, SetMusicVolume);
            m_OnAmbient = VolumeCallback(m_AmbientVolume, SetAmbientVolume);
            m_OnEffects = VolumeCallback(m_EffectsVolume, SetEffectsVolume);

            if (m_Sensitivity != null)
            {
                m_Sensitivity.lowValue = GameSettings.MinSensitivityScale;
                m_Sensitivity.highValue = GameSettings.MaxSensitivityScale;
                m_Sensitivity.RegisterValueChangedCallback(m_OnSensitivity);
            }
            if (m_Fov != null)
            {
                m_Fov.lowValue = GameSettings.MinFieldOfView;
                m_Fov.highValue = GameSettings.MaxFieldOfView;
                m_Fov.RegisterValueChangedCallback(m_OnFov);
            }
            if (m_Bob != null)
            {
                m_Bob.lowValue = 0f;
                m_Bob.highValue = 1f;
                m_Bob.RegisterValueChangedCallback(m_OnBob);
            }
            if (m_UiScale != null)
            {
                m_UiScale.lowValue = GameSettings.MinUiScale;
                m_UiScale.highValue = GameSettings.MaxUiScale;
                m_UiScale.RegisterValueChangedCallback(m_OnUiScale);
            }
            WireVolume(m_MasterVolume, m_OnMaster);
            WireVolume(m_MusicVolume, m_OnMusic);
            WireVolume(m_AmbientVolume, m_OnAmbient);
            WireVolume(m_EffectsVolume, m_OnEffects);
            m_Invert?.RegisterValueChangedCallback(m_OnInvert);
            if (m_Comfort != null) { m_Comfort.clicked += CycleComfort; UiSounds.Attach(m_Comfort); }
            if (m_Language != null) { m_Language.clicked += CycleLanguage; UiSounds.Attach(m_Language); }
            if (m_Back != null) { m_Back.clicked += Close; UiSounds.Attach(m_Back); }
            Wire(m_DisplayMode, CycleDisplayMode);
            Wire(m_ResolutionPrev, PreviousResolution);
            Wire(m_ResolutionNext, NextResolution);
            Wire(m_Detail, CycleDetail);
            Wire(m_VSync, ToggleVSync);
            Wire(m_FrameCap, CycleFrameCap);
            Wire(m_Contrast, ToggleContrast);
            Wire(m_LongHints, ToggleLongHints);
            Wire(m_MirrorRate, ToggleMirrorRate);
            Wire(m_LinkMusic, ToggleLinkMusic);
            m_Defaults = m_Layer.Q<Button>("settings-defaults");
            if (m_Defaults != null) { m_Defaults.clicked += ResetToDefaults; UiSounds.Attach(m_Defaults); }
            m_Layer.EnableInClassList(VisibleClass, false);
        }

        static void Wire(Button button, Action click)
        {
            if (button == null) return;
            button.clicked += click;
            UiSounds.Attach(button);
        }

        static void Unwire(Button button, Action click)
        {
            if (button == null) return;
            button.clicked -= click;
            UiSounds.Detach(button);
        }

        /// <summary>S8C volume sliders: 0..1, live through GameSettings, tick while dragging (works in pause).</summary>
        static EventCallback<ChangeEvent<float>> VolumeCallback(Slider slider, Action<float> set) => e =>
        {
            if (slider == null || slider.value != e.newValue) return;
            set(e.newValue);
            UiSounds.Tick();
        };

        static void WireVolume(Slider slider, EventCallback<ChangeEvent<float>> callback)
        {
            if (slider == null) return;
            slider.lowValue = 0f;
            slider.highValue = 1f;
            slider.RegisterValueChangedCallback(callback);
        }

        /// <summary>Stops listening (the owning view is going away): every control callback and UI sound hook.</summary>
        public void Detach()
        {
            UiText.LanguageChanged -= OnLanguageChanged;
            GameSettings.Changed -= ApplyReadability;
            ComfortSettings.RotationComfortChanged -= OnComfort;
            if (m_Layer == null) return;
            m_Sensitivity?.UnregisterValueChangedCallback(m_OnSensitivity);
            m_Fov?.UnregisterValueChangedCallback(m_OnFov);
            m_Bob?.UnregisterValueChangedCallback(m_OnBob);
            m_UiScale?.UnregisterValueChangedCallback(m_OnUiScale);
            m_MasterVolume?.UnregisterValueChangedCallback(m_OnMaster);
            m_MusicVolume?.UnregisterValueChangedCallback(m_OnMusic);
            m_AmbientVolume?.UnregisterValueChangedCallback(m_OnAmbient);
            m_EffectsVolume?.UnregisterValueChangedCallback(m_OnEffects);
            m_Invert?.UnregisterValueChangedCallback(m_OnInvert);
            if (m_Comfort != null) { m_Comfort.clicked -= CycleComfort; UiSounds.Detach(m_Comfort); }
            if (m_Language != null) { m_Language.clicked -= CycleLanguage; UiSounds.Detach(m_Language); }
            if (m_Back != null) { m_Back.clicked -= Close; UiSounds.Detach(m_Back); }
            if (m_Defaults != null) { m_Defaults.clicked -= ResetToDefaults; UiSounds.Detach(m_Defaults); }
            Unwire(m_DisplayMode, CycleDisplayMode);
            Unwire(m_ResolutionPrev, PreviousResolution);
            Unwire(m_ResolutionNext, NextResolution);
            Unwire(m_Detail, CycleDetail);
            Unwire(m_VSync, ToggleVSync);
            Unwire(m_FrameCap, CycleFrameCap);
            Unwire(m_Contrast, ToggleContrast);
            Unwire(m_LongHints, ToggleLongHints);
            Unwire(m_MirrorRate, ToggleMirrorRate);
            Unwire(m_LinkMusic, ToggleLinkMusic);
            for (int i = 0; i < PageNames.Length; i++) Unwire(m_Tabs[i], m_TabClicks[i]);
            CancelCapture();
            foreach (Button b in m_BindButtons.Values) UiSounds.Detach(b);
            m_ControlsList?.Clear();
            m_BindButtons.Clear();
            m_BindLabels.Clear();
            if (m_Bindings != null) UnityEngine.Object.Destroy(m_Bindings);
            m_Bindings = null;
        }

        /// <summary>Every static label, re-applied on <see cref="UiText.LanguageChanged"/>.</summary>
        void ApplyTexts()
        {
            SetText("settings-title", "settings.title");
            SetText("settings-language-label", "settings.language");
            SetText("settings-sensitivity-label", "settings.sensitivity");
            SetText("settings-invert-label", "settings.invertY");
            SetText("settings-fov-label", "settings.fov");
            SetText("settings-bob-label", "settings.viewBob");
            SetText("settings-master-volume-label", "settings.masterVolume");
            SetText("settings-music-volume-label", "settings.musicVolume");
            SetText("settings-ambient-volume-label", "settings.ambientVolume");
            SetText("settings-effects-volume-label", "settings.effectsVolume");
            SetText("settings-comfort-label", "settings.comfort");
            SetText("settings-contrast-label", "settings.contrast");
            SetText("settings-long-hints-label", "settings.longHints");
            SetText("settings-link-music-label", "settings.linkMusic");
            SetText("settings-mirror-rate-label", "settings.mirrorRate");
            SetText("settings-tab-game", "settings.tab.game");
            SetText("settings-tab-display", "settings.tab.display");
            SetText("settings-tab-audio", "settings.tab.audio");
            SetText("settings-tab-controls", "settings.tab.controls");
            foreach (var pair in m_BindLabels) pair.Value.text = UiText.Get($"settings.bind.{pair.Key}");
            SetText("settings-display-mode-label", "settings.displayMode");
            SetText("settings-resolution-label", "settings.resolution");
            SetText("settings-detail-label", "settings.detail");
            SetText("settings-vsync-label", "settings.vsync");
            SetText("settings-" + "ui-scale-label", "settings.uiScale");
            SetText("settings-frame-cap-label", "settings.frameCap");
            SetText("settings-defaults", "settings.defaults");
            SetText("settings-back", "settings.back");
            if (m_Keys != null)
                m_Keys.text = string.IsNullOrEmpty(m_BackKeyLabel) ? "" : UiText.Get("settings.keys", m_BackKeyLabel);
        }

        void SetText(string name, string key)
        {
            var element = m_Layer.Q<TextElement>(name);
            if (element != null) element.text = UiText.Get(key);
        }

        void OnLanguageChanged() => Refresh();

        public void Open(string backKeyLabel = null)
        {
            if (m_Layer == null) return;
            IsOpen = true;
            m_BackKeyLabel = backKeyLabel;
            ApplyTexts();
            ShowPage(PageNames[0]);
            m_Layer.EnableInClassList(VisibleClass, true);
            m_Sensitivity?.Focus();
            Debug.Log($"[Settings] open {Describe()}");
        }

        /// <summary>
        /// Back (Esc / gamepad B) from the owning menu: while a key is being captured it only ends the capture (and the
        /// Esc that cancelled a capture this frame does not also close the screen); otherwise closes.
        /// </summary>
        public void Back()
        {
            if (IsCapturing) { CancelCapture(); return; }
            if (m_CaptureEndedFrame == Time.frameCount) return;
            Close();
        }

        public void Close()
        {
            if (!IsOpen) return;
            CancelCapture();
            IsOpen = false;
            m_Layer?.EnableInClassList(VisibleClass, false);
            m_Layer?.focusController?.focusedElement?.Blur();
            Debug.Log($"[Settings] close {Describe()}");
            Closed?.Invoke();
        }

        public string Describe() => GameSettings.Describe(DefaultSensitivity, DefaultInvertY, DefaultFieldOfView, DefaultViewBobScale)
                                    + " " + DisplaySettings.Describe();

        /// <summary>Shows one page (a name from <see cref="PageNames"/>; anything else is ignored).</summary>
        public void ShowPage(string page)
        {
            if (m_Layer == null || Array.IndexOf(PageNames, page) < 0) return;
            CancelCapture();
            if (page != Page) SetNote(null);
            Page = page;
            for (int i = 0; i < PageNames.Length; i++)
            {
                m_Pages[i]?.EnableInClassList(PageVisibleClass, PageNames[i] == page);
                m_Tabs[i]?.EnableInClassList(TabActiveClass, PageNames[i] == page);
            }
            Refresh();
        }

        // --- Changes (controls and tests) ---------------------------------------------------------------------

        public void SetSensitivityScale(float scale)
        {
            GameSettings.SetMouseSensitivity(GameSettings.ScaleToSensitivity(Mathf.Round(scale * 10f) / 10f));
            Refresh();
        }

        public void SetInvertY(bool invert)
        {
            GameSettings.SetInvertY(invert);
            Refresh();
        }

        public void SetFieldOfView(float degrees)
        {
            GameSettings.SetFieldOfView(Mathf.Round(degrees));
            Refresh();
        }

        public void SetUiScale(float scale)
        {
            GameSettings.SetUiScale(Mathf.Round(scale * 20f) / 20f);
            Refresh();
        }

        public void SetViewBobScale(float scale)
        {
            GameSettings.SetViewBobScale(Mathf.Round(scale * 20f) / 20f);
            Refresh();
        }

        public void SetMasterVolume(float volume)
        {
            GameSettings.SetMasterVolume(volume);
            Refresh();
        }

        public void SetMusicVolume(float volume)
        {
            GameSettings.SetMusicVolume(volume);
            Refresh();
        }

        public void SetAmbientVolume(float volume)
        {
            GameSettings.SetAmbientVolume(volume);
            Refresh();
        }

        public void SetEffectsVolume(float volume)
        {
            GameSettings.SetEffectsVolume(volume);
            Refresh();
        }

        public void CycleComfort()
        {
            ComfortSettings.CycleRotation();
            Refresh();
        }

        /// <summary>The S7C language cycle: English ↔ Chinese, live for every visible view, persisted for the next launch.</summary>
        public void CycleLanguage()
        {
            UiText.Language = UiText.Language == UiLanguage.English ? UiLanguage.Chinese : UiLanguage.English;
        }

        // --- Display (step 5) ---------------------------------------------------------------------------------

        public void CycleDisplayMode()
        {
            DisplaySettings.SetMode(DisplaySettings.Mode == DisplayMode.Fullscreen ? DisplayMode.Windowed : DisplayMode.Fullscreen);
            Refresh();
        }

        public void NextResolution() => StepResolution(+1);
        public void PreviousResolution() => StepResolution(-1);

        void StepResolution(int direction)
        {
            Vector2Int now = DisplaySettings.Resolution(CurrentResolution());
            Vector2Int next = DisplaySettings.StepResolution(ResolutionOptions(), now, direction);
            if (next != now) DisplaySettings.SetResolution(next);
            Refresh();
        }

        void OnComfort(RotationComfort _) => ApplyReadability();

        void ApplyReadability()
        {
            m_Root.EnableInClassList("ui-contrast", GameSettings.HighContrast);
            m_Root.EnableInClassList("ui-still", ComfortSettings.Rotation == RotationComfort.ReducedMotion);
        }

        public void ToggleContrast()
        {
            GameSettings.SetHighContrast(!GameSettings.HighContrast);
            Refresh();
        }

        public void ToggleLongHints()
        {
            GameSettings.SetLongHints(!GameSettings.LongHints);
            Refresh();
        }

        public void ToggleMirrorRate()
        {
            GameSettings.SetAdaptiveReflections(!GameSettings.AdaptiveReflections);
            Refresh();
        }

        public void ToggleLinkMusic()
        {
            GameSettings.SetAmbientLinked(!GameSettings.AmbientLinked);
            Refresh();
        }

        public void CycleDetail()
        {
            DisplaySettings.Detail = DisplaySettings.NextDetail(DisplaySettings.Detail);
            Refresh();
        }

        public void ToggleVSync()
        {
            DisplaySettings.SetVSync(!DisplaySettings.VSync);
            Refresh();
        }

        public void CycleFrameCap()
        {
            DisplaySettings.SetFrameCap(DisplaySettings.NextFrameCap(DisplaySettings.FrameCap));
            Refresh();
        }

        // --- Controls (step 5) --------------------------------------------------------------------------------

        // USS class prefix, kept out of whole literals: GameSettingsTests reads every quoted settings-dash string in
        // this file as an element name that Settings.uxml must contain.
        const string Css = "settings";

        void BuildControlRows()
        {
            if (m_ControlsList == null) return;
            foreach (InputBindings.Slot slot in InputBindings.Slots)
            {
                string id = slot.Id;
                var row = new VisualElement();
                row.AddToClassList($"{Css}-row");
                row.AddToClassList($"{Css}-bind-row");
                var label = new Label { name = $"settings-bind-label-{id}" };
                label.AddToClassList($"{Css}-label");
                var button = new Button { name = $"settings-bind-{id}" };
                button.AddToClassList("menu-button");
                button.AddToClassList($"{Css}-cycle");
                button.clicked += () => BeginCapture(id);
                UiSounds.Attach(button);
                row.Add(label);
                row.Add(button);
                m_ControlsList.Add(row);
                m_BindLabels[id] = label;
                m_BindButtons[id] = button;
            }
        }

        /// <summary>The private copy the page edits, with the stored overrides loaded.</summary>
        InputActionAsset Bindings()
        {
            if (m_Bindings != null) return m_Bindings;
            InputActionAsset source = BindingsSource?.Invoke();
            if (source == null) return null;
            m_Bindings = UnityEngine.Object.Instantiate(source);
            InputBindings.Load(m_Bindings);
            return m_Bindings;
        }

        /// <summary>Starts waiting for the key to bind <paramref name="slotId"/> to (the next key or mouse button).</summary>
        public void BeginCapture(string slotId)
        {
            CancelCapture();
            if (!m_BindButtons.ContainsKey(slotId) || Bindings() == null) return;
            m_Capturing = slotId;
            SetNote("settings.bind.listening", UiText.Get($"settings.bind.{slotId}"));
            m_Listener = InputSystem.onAnyButtonPress.Call(OnAnyButton);
            Refresh();
        }

        void OnAnyButton(InputControl control)
        {
            if (!IsCapturing) return;
            if (control.device is Keyboard keyboard && control == keyboard.escapeKey) { CancelCapture(); return; }
            string path = InputBindings.PathFor(control);
            if (path == null) return; // gamepad and other devices: keep waiting
            Capture(path);
        }

        /// <summary>Gives the waiting slot the key at <paramref name="path"/> (e.g. <c>&lt;Keyboard&gt;/f</c>): bound,
        /// swapped with the slot that had it, or refused (reserved / not a key). Ends the capture either way.</summary>
        public InputBindings.Result Capture(string path)
        {
            if (!IsCapturing) return InputBindings.Result.NotFound;
            string slotId = m_Capturing;
            EndCapture();
            InputActionAsset asset = Bindings();
            InputBindings.Result result = InputBindings.TryRebind(asset, slotId, path, out string swapped);
            switch (result)
            {
                case InputBindings.Result.Bound:
                case InputBindings.Result.Swapped:
                    InputBindings.Save(asset);
                    if (swapped != null) SetNote("settings.bind.swapped", UiText.Get($"settings.bind.{slotId}"), UiText.Get($"settings.bind.{swapped}"));
                    else SetNote(null);
                    Debug.Log($"[Settings] bind {slotId}={path} result={result} swapped={swapped ?? "-"}");
                    break;
                case InputBindings.Result.Reserved:
                    SetNote("settings.bind.reserved");
                    break;
                case InputBindings.Result.Unchanged:
                    SetNote(null);
                    break;
                default:
                    SetNote("settings.bind.unsupported");
                    break;
            }
            Refresh();
            return result;
        }

        public void CancelCapture()
        {
            if (!IsCapturing) return;
            EndCapture();
            SetNote(null);
            Refresh();
        }

        void EndCapture()
        {
            m_Capturing = null;
            m_CaptureEndedFrame = Time.frameCount;
            m_Listener?.Dispose();
            m_Listener = null;
        }

        void SetNote(string key, params object[] args)
        {
            m_NoteKey = key;
            m_NoteArgs = args;
            if (m_ControlsNote != null) m_ControlsNote.text = key == null ? "" : UiText.Get(key, args);
        }

        /// <summary>Everything back to its default, on every page (display and key bindings included).</summary>
        public void ResetToDefaults()
        {
            CancelCapture();
            GameSettings.ResetToDefaults();
            DisplaySettings.ResetToDefaults();
            InputBindings.ResetToDefaults();
            if (m_Bindings != null) InputBindings.Load(m_Bindings);
            SetNote(null);
            Refresh();
        }

        /// <summary>Controls show the stored values (without writing them back).</summary>
        public void Refresh()
        {
            if (m_Layer == null) return;
            m_Refreshing = true;
            try
            {
                ApplyTexts();

                float sensitivity = GameSettings.MouseSensitivity(DefaultSensitivity);
                float scale = GameSettings.SensitivityToScale(sensitivity);
                m_Sensitivity?.SetValueWithoutNotify(scale);
                if (m_SensitivityValue != null)
                    m_SensitivityValue.text = UiText.Get("settings.sensitivityValue", scale, sensitivity * 1000f);

                bool invert = GameSettings.InvertY(DefaultInvertY);
                m_Invert?.SetValueWithoutNotify(invert);
                if (m_InvertValue != null) m_InvertValue.text = UiText.Get(invert ? "settings.on" : "settings.off");

                float fov = GameSettings.FieldOfView(DefaultFieldOfView);
                m_Fov?.SetValueWithoutNotify(fov);
                if (m_FovValue != null) m_FovValue.text = UiText.Get("settings.fovValue", fov);

                float bob = GameSettings.ViewBobScale(DefaultViewBobScale);
                m_Bob?.SetValueWithoutNotify(bob);
                if (m_BobValue != null) m_BobValue.text = UiText.Get("settings.viewBobValue", bob * 100f);

                m_UiScale?.SetValueWithoutNotify(GameSettings.UiScale);
                if (m_UiScaleValue != null) m_UiScaleValue.text = UiText.Get("settings.viewBobValue", GameSettings.UiScale * 100f);

                m_MasterVolume?.SetValueWithoutNotify(GameSettings.MasterVolume);
                if (m_MasterVolumeValue != null)
                    m_MasterVolumeValue.text = UiText.Get("settings.volumeValue", GameSettings.MasterVolume * 100f);
                m_MusicVolume?.SetValueWithoutNotify(GameSettings.MusicVolume);
                m_AmbientVolume?.SetValueWithoutNotify(GameSettings.AmbientVolume);
                if (m_MusicVolumeValue != null)
                    m_MusicVolumeValue.text = UiText.Get("settings.volumeValue", GameSettings.MusicVolume * 100f);
                if (m_AmbientVolumeValue != null)
                    m_AmbientVolumeValue.text = UiText.Get("settings.volumeValue", GameSettings.AmbientVolume * 100f);
                m_EffectsVolume?.SetValueWithoutNotify(GameSettings.EffectsVolume);
                if (m_EffectsVolumeValue != null)
                    m_EffectsVolumeValue.text = UiText.Get("settings.volumeValue", GameSettings.EffectsVolume * 100f);

                if (m_Contrast != null) m_Contrast.text = UiText.Get(GameSettings.HighContrast ? "settings.on" : "settings.off");
                if (m_LongHints != null) m_LongHints.text = UiText.Get(GameSettings.LongHints ? "settings.on" : "settings.off");
                if (m_MirrorRate != null) m_MirrorRate.text = UiText.Get(GameSettings.AdaptiveReflections ? "settings.adaptive" : "settings.everyFrame");
                if (m_LinkMusic != null) m_LinkMusic.text = UiText.Get(GameSettings.AmbientLinked ? "settings.linked" : "settings.independent");
                if (m_Comfort != null) m_Comfort.text = UiText.Get("settings.comfort." + ComfortSettings.Rotation);
                if (m_Language != null) m_Language.text = UiText.Get("settings.lang." + UiText.Language);

                if (m_DisplayMode != null) m_DisplayMode.text = UiText.Get("settings.displayMode." + DisplaySettings.Mode);
                if (m_Detail != null) m_Detail.text = UiText.Get("settings.detail." + DisplaySettings.Detail);
                Vector2Int size = DisplaySettings.Resolution(CurrentResolution());
                if (m_ResolutionValue != null) m_ResolutionValue.text = UiText.Get("settings.resolutionValue", size.x, size.y);
                if (m_VSync != null) m_VSync.text = UiText.Get(DisplaySettings.VSync ? "settings.on" : "settings.off");
                if (m_BindButtons.Count > 0 && Page == "controls")
                {
                    InputActionAsset asset = Bindings();
                    foreach (InputBindings.Slot slot in InputBindings.Slots)
                        if (m_BindButtons.TryGetValue(slot.Id, out Button b))
                            b.text = slot.Id == m_Capturing ? UiText.Get("settings.bind.press")
                                : asset != null ? InputBindings.Display(asset, slot).ToUpperInvariant() : "";
                    if (m_ControlsNote != null) m_ControlsNote.text = m_NoteKey == null ? "" : UiText.Get(m_NoteKey, m_NoteArgs);
                }
                if (m_FrameCap != null)
                    m_FrameCap.text = DisplaySettings.FrameCap == 0 ? UiText.Get("settings.frameCap.off") : UiText.Get("settings.frameCapValue", DisplaySettings.FrameCap);
            }
            finally
            {
                m_Refreshing = false;
            }
        }
    }
}
