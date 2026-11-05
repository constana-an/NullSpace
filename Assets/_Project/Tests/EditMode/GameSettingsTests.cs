using System.IO;
using System.Text.RegularExpressions;
using NullSpace.Core;
using NullSpace.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>S6C / SYS-04 settings: persistence, slider mapping, defaults, copy keys; F3 binding in the Debug map.</summary>
    public class GameSettingsTests
    {
        const string TuningPath = "Assets/_Project/ScriptableObjects/SO_Player_Default.asset";

        // Settings live in the Editor's PlayerPrefs: keep whatever the developer had.
        bool m_HadSensitivity;
        float m_Sensitivity;
        RotationComfort m_Comfort;

        [SetUp]
        public void SetUp()
        {
            m_HadSensitivity = GameSettings.HasMouseSensitivity;
            m_Sensitivity = GameSettings.MouseSensitivity(0f);
            m_Comfort = ComfortSettings.Rotation;
            GameSettings.ResetToDefaults();
        }

        [TearDown]
        public void TearDown()
        {
            GameSettings.ResetToDefaults();
            if (m_HadSensitivity) GameSettings.SetMouseSensitivity(m_Sensitivity);
            ComfortSettings.Rotation = m_Comfort;
        }

        [Test]
        public void UntouchedSettings_FallBackToTheTuningValues()
        {
            Assert.IsFalse(GameSettings.HasMouseSensitivity);
            Assert.AreEqual(0.37f, GameSettings.MouseSensitivity(0.37f));
            Assert.AreEqual(true, GameSettings.InvertY(true));
            Assert.AreEqual(81f, GameSettings.FieldOfView(81f));
            Assert.AreEqual(0.4f, GameSettings.ViewBobScale(0.4f));
        }

        [Test]
        public void ChangedSettings_ArePersistedInPlayerPrefs_AndRaiseChanged()
        {
            int changes = 0;
            void Count() => changes++;
            GameSettings.Changed += Count;
            try
            {
                GameSettings.SetMouseSensitivity(0.5f);
                GameSettings.SetInvertY(true);
                GameSettings.SetFieldOfView(95f);
                GameSettings.SetViewBobScale(0.25f);
            }
            finally
            {
                GameSettings.Changed -= Count;
            }
            Assert.AreEqual(4, changes, "every change is applied live");
            // Nothing is cached: the values are what PlayerPrefs (i.e. the next launch) reads.
            Assert.AreEqual(0.5f, PlayerPrefs.GetFloat("NullSpace.Settings.MouseSensitivity"), 1e-5f);
            Assert.AreEqual(0.5f, GameSettings.MouseSensitivity(0.22f), 1e-5f);
            Assert.IsTrue(GameSettings.InvertY(false));
            Assert.AreEqual(95f, GameSettings.FieldOfView(75f));
            Assert.AreEqual(0.25f, GameSettings.ViewBobScale(1f), 1e-5f);

            GameSettings.ResetToDefaults();
            Assert.AreEqual(0.22f, GameSettings.MouseSensitivity(0.22f));
            Assert.AreEqual(75f, GameSettings.FieldOfView(75f));
        }

        [Test]
        public void Values_AreClampedToTheirRanges()
        {
            GameSettings.SetFieldOfView(140f);
            Assert.AreEqual(GameSettings.MaxFieldOfView, GameSettings.FieldOfView(75f));
            GameSettings.SetFieldOfView(10f);
            Assert.AreEqual(GameSettings.MinFieldOfView, GameSettings.FieldOfView(75f));
            GameSettings.SetViewBobScale(3f);
            Assert.AreEqual(1f, GameSettings.ViewBobScale(0f));
            GameSettings.SetMouseSensitivity(50f);
            Assert.AreEqual(GameSettings.ScaleToSensitivity(GameSettings.MaxSensitivityScale), GameSettings.MouseSensitivity(0f), 1e-4f);
        }

        [Test]
        public void SensitivitySlider_IsExponential_WithTheDefaultInTheMiddle()
        {
            Assert.AreEqual(GameSettings.DefaultMouseSensitivity, GameSettings.ScaleToSensitivity(5f), 1e-5f);
            Assert.AreEqual(GameSettings.DefaultMouseSensitivity * 2f, GameSettings.ScaleToSensitivity(7f), 1e-5f, "two steps double it");
            Assert.AreEqual(GameSettings.DefaultMouseSensitivity / 4f, GameSettings.ScaleToSensitivity(1f), 1e-5f);
            Assert.Greater(GameSettings.ScaleToSensitivity(10f), 1.2f, "wide range: >1.2 deg/count at the top");
            for (float s = 1f; s <= 10f; s += 0.5f)
                Assert.AreEqual(s, GameSettings.SensitivityToScale(GameSettings.ScaleToSensitivity(s)), 1e-4f, "round trip");
            // The pre-S6C value is still reachable.
            Assert.Less(GameSettings.ScaleToSensitivity(1f), 0.11f);
        }

        [Test]
        public void SettingsDefaults_MatchSO_Player_Default()
        {
            var tuning = AssetDatabase.LoadAssetAtPath<PlayerTuning>(TuningPath);
            Assert.IsNotNull(tuning);
            Assert.AreEqual(GameSettings.DefaultMouseSensitivity, tuning.mouseSensitivity, 1e-5f);
            Assert.AreEqual(GameSettings.DefaultInvertY, tuning.invertY);
            Assert.AreEqual(GameSettings.DefaultFieldOfView, tuning.fieldOfView, 1e-5f);
            Assert.AreEqual(GameSettings.DefaultViewBobScale, tuning.viewBobScale, 1e-5f);
            Assert.GreaterOrEqual(tuning.groundDeceleration, 40f, "S6C crisper stop");
        }

        [Test]
        public void SettingsScreen_EveryNamedElementExists_AndEveryCopyKeyIsInUiText()
        {
            string view = File.ReadAllText("Assets/_Project/Scripts/UI/SettingsView.cs");
            string uxml = File.ReadAllText("Assets/_Project/UI/Settings.uxml");
            foreach (Match m in Regex.Matches(view, "\"(settings-[a-z-]+)\""))
            {
                string name = m.Groups[1].Value;
                if (name.EndsWith("--visible")) continue;
                StringAssert.Contains($"name=\"{name}\"", uxml, $"Settings.uxml has {name}");
            }
            foreach (Match m in Regex.Matches(view, "\"(settings\\.[A-Za-z.]+)\""))
            {
                string key = m.Groups[1].Value;
                if (key.EndsWith(".")) continue; // "settings.comfort." + mode
                Assert.IsTrue(UiText.Has(key), $"UiText has {key}");
            }
            foreach (RotationComfort c in System.Enum.GetValues(typeof(RotationComfort)))
                Assert.IsTrue(UiText.Has("settings.comfort." + c), $"UiText has the {c} label");
            Assert.IsTrue(UiText.Has("menu.settings") && UiText.Has("pause.settings"));
            StringAssert.Contains("template=\"Settings\"", File.ReadAllText("Assets/_Project/UI/MainMenu.uxml"));
            StringAssert.Contains("template=\"Settings\"", File.ReadAllText("Assets/_Project/UI/HUD.uxml"));
        }

        [Test]
        public void DebugOverlay_IsBoundToF3_InTheDebugMapOnly()
        {
            string json = File.ReadAllText("Assets/Settings/NullSpaceControls.inputactions");
            int debug = json.IndexOf("\"name\": \"Debug\"", System.StringComparison.Ordinal);
            int ui = json.IndexOf("\"name\": \"UI\"", System.StringComparison.Ordinal);
            Assert.Greater(debug, 0);
            int action = json.IndexOf("\"name\": \"DebugOverlay\"", System.StringComparison.Ordinal);
            int binding = json.IndexOf("\"path\": \"<Keyboard>/f3\"", System.StringComparison.Ordinal);
            Assert.Greater(action, debug, "DebugOverlay is a Debug-map action");
            Assert.Greater(binding, debug, "F3 binding in the Debug map");
            if (ui > debug) Assert.Less(binding, ui);
        }
    }
}
