using System.Collections.Generic;
using NullSpace.Core;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Step 5: display settings (stored values and the pure option helpers; applying is off in the Editor).</summary>
    public class DisplaySettingsTests
    {
        [SetUp] public void SetUp() => DisplaySettings.ResetToDefaults();
        [TearDown] public void TearDown() => DisplaySettings.ResetToDefaults();

        static Vector2Int R(int w, int h) => new Vector2Int(w, h);

        [Test]
        public void Untouched_ResolvesToDefaults_AndTheFallbackResolution()
        {
            Assert.IsFalse(DisplaySettings.HasMode);
            Assert.IsFalse(DisplaySettings.HasResolution);
            Assert.AreEqual(DisplayMode.Fullscreen, DisplaySettings.Mode);
            Assert.AreEqual(DisplaySettings.DetailMode.Default, DisplaySettings.Detail);
            Assert.IsTrue(DisplaySettings.VSync);
            Assert.AreEqual(0, DisplaySettings.FrameCap);
            Assert.AreEqual(R(2880, 1864), DisplaySettings.Resolution(R(2880, 1864)));
            Assert.IsFalse(DisplaySettings.CanApply, "never applied in the Editor / tests");
        }

        [Test]
        public void Choices_AreStored_RaiseChanged_AndResetForgetsThem()
        {
            int changed = 0;
            System.Action on = () => changed++;
            DisplaySettings.Changed += on;
            try
            {
                DisplaySettings.SetMode(DisplayMode.Windowed);
                DisplaySettings.SetResolution(R(1920, 1080));
                DisplaySettings.SetVSync(false);
                DisplaySettings.SetFrameCap(61);
                Assert.AreEqual(4, changed);
                Assert.AreEqual(DisplayMode.Windowed, DisplaySettings.Mode);
                Assert.AreEqual(R(1920, 1080), DisplaySettings.Resolution(R(1, 1)));
                Assert.IsFalse(DisplaySettings.VSync);
                Assert.AreEqual(60, DisplaySettings.FrameCap, "snapped to the list");
                StringAssert.Contains("1920x1080", DisplaySettings.Describe());

                DisplaySettings.ResetToDefaults();
                Assert.AreEqual(5, changed);
                Assert.IsFalse(DisplaySettings.HasMode || DisplaySettings.HasResolution);
                Assert.IsTrue(DisplaySettings.VSync);
                Assert.AreEqual(0, DisplaySettings.FrameCap);
            }
            finally { DisplaySettings.Changed -= on; }
        }

        [Test]
        public void Detail_ReadsSavedValue_CyclesAndResetsWithoutChangingTiming()
        {
            const string key = "NullSpace.Settings.Detail";
            PlayerPrefs.SetInt(key, (int)DisplaySettings.DetailMode.Performance);
            Assert.AreEqual(DisplaySettings.DetailMode.Performance, DisplaySettings.Detail);
            DisplaySettings.SetFrameCap(90);
            DisplaySettings.SetVSync(false);
            int changes = 0;
            System.Action onChanged = () => changes++;
            DisplaySettings.Changed += onChanged;
            try
            {
                DisplaySettings.Detail = DisplaySettings.NextDetail(DisplaySettings.Detail);
                Assert.AreEqual(DisplaySettings.DetailMode.Default, DisplaySettings.Detail);
                DisplaySettings.SetDetail(DisplaySettings.NextDetail(DisplaySettings.Detail));
                Assert.AreEqual(DisplaySettings.DetailMode.High, DisplaySettings.Detail);
                Assert.AreEqual(2, PlayerPrefs.GetInt(key));
                StringAssert.Contains("detail=High", DisplaySettings.Describe());
                Assert.AreEqual(DisplaySettings.DetailMode.Performance, DisplaySettings.NextDetail(DisplaySettings.Detail));
                Assert.AreEqual(2, changes);
                Assert.AreEqual(90, DisplaySettings.FrameCap);
                Assert.IsFalse(DisplaySettings.VSync);
                DisplaySettings.ResetToDefaults();
                Assert.IsFalse(PlayerPrefs.HasKey(key));
                Assert.AreEqual(3, changes);
                PlayerPrefs.SetInt(key, 99);
                Assert.AreEqual(DisplaySettings.DetailMode.Default, DisplaySettings.Detail);
            }
            finally { DisplaySettings.Changed -= onChanged; }
        }

        [TestCase(DisplaySettings.DetailMode.Performance, "PERFORMANCE", "性能")]
        [TestCase(DisplaySettings.DetailMode.Default, "DEFAULT", "默认")]
        [TestCase(DisplaySettings.DetailMode.High, "HIGH", "精细")]
        public void Detail_HasBothLabels(DisplaySettings.DetailMode mode, string en, string zh)
        {
            Assert.AreEqual(en, UiText.Get(UiLanguage.English, "settings.detail." + mode));
            Assert.AreEqual(zh, UiText.Get(UiLanguage.Chinese, "settings.detail." + mode));
        }

        [Test]
        public void FrameCap_SnapsAndCyclesThroughTheList()
        {
            Assert.AreEqual(0, DisplaySettings.SnapFrameCap(-5));
            Assert.AreEqual(30, DisplaySettings.SnapFrameCap(10));
            Assert.AreEqual(144, DisplaySettings.SnapFrameCap(500));
            Assert.AreEqual(30, DisplaySettings.NextFrameCap(0));
            Assert.AreEqual(0, DisplaySettings.NextFrameCap(144), "wraps to unlimited");
            Assert.AreEqual(144, DisplaySettings.NextFrameCap(0, -1));
        }

        [Test]
        public void ResolutionOptions_AreUniqueSortedAboveTheMinimum_AndAlwaysHoldNativeAndCurrent()
        {
            var available = new List<Vector2Int> { R(1920, 1080), R(640, 480), R(1920, 1080), R(1280, 720), R(2560, 1440) };
            List<Vector2Int> options = DisplaySettings.ResolutionOptions(available, R(2880, 1864), R(1024, 640));
            CollectionAssert.AreEqual(new[] { R(1024, 640), R(1280, 720), R(1920, 1080), R(2560, 1440), R(2880, 1864) }, options);
            Assert.AreEqual(0, DisplaySettings.ResolutionOptions(null, Vector2Int.zero, Vector2Int.zero).Count);
        }

        [Test]
        public void StepResolution_MovesOneOption_ClampsAtTheEnds_AndStartsFromTheNearestIfAbsent()
        {
            var options = new List<Vector2Int> { R(1280, 720), R(1920, 1080), R(2560, 1440) };
            Assert.AreEqual(R(2560, 1440), DisplaySettings.StepResolution(options, R(1920, 1080), +1));
            Assert.AreEqual(R(1280, 720), DisplaySettings.StepResolution(options, R(1920, 1080), -1));
            Assert.AreEqual(R(2560, 1440), DisplaySettings.StepResolution(options, R(2560, 1440), +1));
            Assert.AreEqual(R(1280, 720), DisplaySettings.StepResolution(options, R(1280, 720), -1));
            Assert.AreEqual(R(2560, 1440), DisplaySettings.StepResolution(options, R(1900, 1000), +1), "nearest is 1920x1080");
            Assert.AreEqual(R(7, 7), DisplaySettings.StepResolution(new List<Vector2Int>(), R(7, 7), +1));
        }

        [Test]
        public void Timing_IdleDropsToThirtyWithoutVSync_NeverAboveThePlayersCap()
        {
            Assert.AreEqual((1, -1), DisplaySettings.Timing(vSync: true, frameCap: 0, idle: false));
            Assert.AreEqual((0, 90), DisplaySettings.Timing(vSync: false, frameCap: 90, idle: false));
            Assert.AreEqual((0, DisplaySettings.IdleFrameRate), DisplaySettings.Timing(vSync: true, frameCap: 0, idle: true),
                "a target frame rate is ignored under vSync, so idle turns it off");
            Assert.AreEqual((0, 30), DisplaySettings.Timing(vSync: true, frameCap: 144, idle: true));
            Assert.AreEqual(30, DisplaySettings.IdleFrameRate);
        }
    }
}
