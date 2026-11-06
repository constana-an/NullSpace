using System;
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
        readonly Slider m_Sensitivity, m_Fov, m_Bob;
        readonly Toggle m_Invert;
        readonly Label m_SensitivityValue, m_FovValue, m_BobValue, m_InvertValue, m_Keys;
        readonly Button m_Comfort, m_Language, m_Back;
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
            m_Keys = m_Layer.Q<Label>("settings-keys");
            m_Comfort = m_Layer.Q<Button>("settings-comfort");
            m_Language = m_Layer.Q<Button>("settings-language");
            m_Back = m_Layer.Q<Button>("settings-back");

            ApplyTexts();
            UiText.LanguageChanged += OnLanguageChanged;

            if (m_Sensitivity != null)
            {
                m_Sensitivity.lowValue = GameSettings.MinSensitivityScale;
                m_Sensitivity.highValue = GameSettings.MaxSensitivityScale;
                m_Sensitivity.RegisterValueChangedCallback(e => { if (!m_Refreshing) SetSensitivityScale(e.newValue); });
            }
            if (m_Fov != null)
            {
                m_Fov.lowValue = GameSettings.MinFieldOfView;
                m_Fov.highValue = GameSettings.MaxFieldOfView;
                m_Fov.RegisterValueChangedCallback(e => { if (!m_Refreshing) SetFieldOfView(e.newValue); });
            }
            if (m_Bob != null)
            {
                m_Bob.lowValue = 0f;
                m_Bob.highValue = 1f;
                m_Bob.RegisterValueChangedCallback(e => { if (!m_Refreshing) SetViewBobScale(e.newValue); });
            }
            m_Invert?.RegisterValueChangedCallback(e => { if (!m_Refreshing) SetInvertY(e.newValue); });
            if (m_Comfort != null) m_Comfort.clicked += CycleComfort;
            if (m_Language != null) m_Language.clicked += CycleLanguage;
            if (m_Back != null) m_Back.clicked += Close;
            Button defaults = m_Layer.Q<Button>("settings-defaults");
            if (defaults != null) defaults.clicked += ResetToDefaults;
            m_Layer.EnableInClassList(VisibleClass, false);
        }

        /// <summary>Stops listening (the owning view is going away).</summary>
        public void Detach() => UiText.LanguageChanged -= OnLanguageChanged;

        /// <summary>Every static label, re-applied on <see cref="UiText.LanguageChanged"/>.</summary>
        void ApplyTexts()
        {
            SetText("settings-title", "settings.title");
            SetText("settings-language-label", "settings.language");
            SetText("settings-sensitivity-label", "settings.sensitivity");
            SetText("settings-invert-label", "settings.invertY");
            SetText("settings-fov-label", "settings.fov");
            SetText("settings-bob-label", "settings.viewBob");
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
