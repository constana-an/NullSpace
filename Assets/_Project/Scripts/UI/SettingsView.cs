using System;
using NullSpace.Audio;
using NullSpace.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace NullSpace.UI
{
    /// <summary>
    /// SYS-04 settings screen (S6C) + S7C language row, the <c>Settings.uxml</c> instance inside MainMenu.uxml and
    /// HUD.uxml. Owned by <see cref="MainMenuView"/> and <see cref="GameMenuView"/> (pause menu). Every control writes
    /// <see cref="GameSettings"/> / <see cref="ComfortSettings"/> / <see cref="UiText"/> at once (PlayerPrefs, applied
    /// live); nothing is "applied" on close. All copy comes from <see cref="UiText"/> keys.
    ///
    /// Defaults shown for untouched settings are the player's <c>PlayerTuning</c> values when a player exists, else
    /// the <c>GameSettings.Default*</c> constants (kept equal to SO_Player_Default by an EditMode test).
    /// </summary>
    public sealed class SettingsView
    {
        const string VisibleClass = "settings-layer--visible";

        readonly VisualElement m_Layer;
        readonly Slider m_Sensitivity, m_Fov, m_Bob, m_MasterVolume, m_MusicVolume, m_EffectsVolume;
        readonly Toggle m_Invert;
        readonly Label m_SensitivityValue, m_FovValue, m_BobValue, m_InvertValue, m_MasterVolumeValue,
            m_MusicVolumeValue, m_EffectsVolumeValue, m_Keys;
        readonly Button m_Comfort, m_Language, m_Back, m_Defaults;
        // Every callback this view installs, kept so Detach removes exactly these (no anonymous leftovers when a
        // new SettingsView is built on the same UI tree).
        readonly EventCallback<ChangeEvent<float>> m_OnSensitivity, m_OnFov, m_OnBob, m_OnMaster, m_OnMusic, m_OnEffects;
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

        public SettingsView(VisualElement root)
        {
            m_Layer = root.Q("settings-layer");
            if (m_Layer == null) return;

            m_Sensitivity = m_Layer.Q<Slider>("settings-sensitivity");
            m_Fov = m_Layer.Q<Slider>("settings-fov");
            m_Bob = m_Layer.Q<Slider>("settings-bob");
            m_Invert = m_Layer.Q<Toggle>("settings-invert");
            m_SensitivityValue = m_Layer.Q<Label>("settings-sensitivity-value");
            m_FovValue = m_Layer.Q<Label>("settings-fov-value");
            m_BobValue = m_Layer.Q<Label>("settings-bob-value");
            m_InvertValue = m_Layer.Q<Label>("settings-invert-value");
            m_MasterVolume = m_Layer.Q<Slider>("settings-master-volume");
            m_MusicVolume = m_Layer.Q<Slider>("settings-music-volume");
            m_EffectsVolume = m_Layer.Q<Slider>("settings-effects-volume");
            m_MasterVolumeValue = m_Layer.Q<Label>("settings-master-volume-value");
            m_MusicVolumeValue = m_Layer.Q<Label>("settings-music-volume-value");
            m_EffectsVolumeValue = m_Layer.Q<Label>("settings-effects-volume-value");
            m_Keys = m_Layer.Q<Label>("settings-keys");
            m_Comfort = m_Layer.Q<Button>("settings-comfort");
            m_Language = m_Layer.Q<Button>("settings-language");
            m_Back = m_Layer.Q<Button>("settings-back");

            ApplyTexts();
            UiText.LanguageChanged += OnLanguageChanged;

            m_OnSensitivity = e => { if (!m_Refreshing) SetSensitivityScale(e.newValue); };
            m_OnFov = e => { if (!m_Refreshing) SetFieldOfView(e.newValue); };
            m_OnBob = e => { if (!m_Refreshing) SetViewBobScale(e.newValue); };
            m_OnInvert = e => { if (!m_Refreshing) SetInvertY(e.newValue); };
            m_OnMaster = VolumeCallback(m_MasterVolume, SetMasterVolume);
            m_OnMusic = VolumeCallback(m_MusicVolume, SetMusicVolume);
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
            WireVolume(m_MasterVolume, m_OnMaster);
            WireVolume(m_MusicVolume, m_OnMusic);
            WireVolume(m_EffectsVolume, m_OnEffects);
            m_Invert?.RegisterValueChangedCallback(m_OnInvert);
            if (m_Comfort != null) { m_Comfort.clicked += CycleComfort; UiSounds.Attach(m_Comfort); }
            if (m_Language != null) { m_Language.clicked += CycleLanguage; UiSounds.Attach(m_Language); }
            if (m_Back != null) { m_Back.clicked += Close; UiSounds.Attach(m_Back); }
            m_Defaults = m_Layer.Q<Button>("settings-defaults");
            if (m_Defaults != null) { m_Defaults.clicked += ResetToDefaults; UiSounds.Attach(m_Defaults); }
            m_Layer.EnableInClassList(VisibleClass, false);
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
            if (m_Layer == null) return;
            m_Sensitivity?.UnregisterValueChangedCallback(m_OnSensitivity);
            m_Fov?.UnregisterValueChangedCallback(m_OnFov);
            m_Bob?.UnregisterValueChangedCallback(m_OnBob);
            m_MasterVolume?.UnregisterValueChangedCallback(m_OnMaster);
            m_MusicVolume?.UnregisterValueChangedCallback(m_OnMusic);
            m_EffectsVolume?.UnregisterValueChangedCallback(m_OnEffects);
            m_Invert?.UnregisterValueChangedCallback(m_OnInvert);
            if (m_Comfort != null) { m_Comfort.clicked -= CycleComfort; UiSounds.Detach(m_Comfort); }
            if (m_Language != null) { m_Language.clicked -= CycleLanguage; UiSounds.Detach(m_Language); }
            if (m_Back != null) { m_Back.clicked -= Close; UiSounds.Detach(m_Back); }
            if (m_Defaults != null) { m_Defaults.clicked -= ResetToDefaults; UiSounds.Detach(m_Defaults); }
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
            SetText("settings-effects-volume-label", "settings.effectsVolume");
            SetText("settings-comfort-label", "settings.comfort");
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
            Refresh();
            m_Layer.EnableInClassList(VisibleClass, true);
            m_Sensitivity?.Focus();
            Debug.Log($"[Settings] open {Describe()}");
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            m_Layer?.EnableInClassList(VisibleClass, false);
            m_Layer?.focusController?.focusedElement?.Blur();
            Debug.Log($"[Settings] close {Describe()}");
            Closed?.Invoke();
        }

        public string Describe() => GameSettings.Describe(DefaultSensitivity, DefaultInvertY, DefaultFieldOfView, DefaultViewBobScale);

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

        public void ResetToDefaults()
        {
            GameSettings.ResetToDefaults();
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

                m_MasterVolume?.SetValueWithoutNotify(GameSettings.MasterVolume);
                if (m_MasterVolumeValue != null)
                    m_MasterVolumeValue.text = UiText.Get("settings.volumeValue", GameSettings.MasterVolume * 100f);
                m_MusicVolume?.SetValueWithoutNotify(GameSettings.MusicVolume);
                if (m_MusicVolumeValue != null)
                    m_MusicVolumeValue.text = UiText.Get("settings.volumeValue", GameSettings.MusicVolume * 100f);
                m_EffectsVolume?.SetValueWithoutNotify(GameSettings.EffectsVolume);
                if (m_EffectsVolumeValue != null)
                    m_EffectsVolumeValue.text = UiText.Get("settings.volumeValue", GameSettings.EffectsVolume * 100f);

                if (m_Comfort != null) m_Comfort.text = UiText.Get("settings.comfort." + ComfortSettings.Rotation);
                if (m_Language != null) m_Language.text = UiText.Get("settings.lang." + UiText.Language);
            }
            finally
            {
                m_Refreshing = false;
            }
        }
    }
}
