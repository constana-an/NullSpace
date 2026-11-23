using NullSpace.EditorTools;
using NullSpace.Rendering;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Ch5 A9 (ArtBible/Ch5_A9_Plan.md P0): the grade each Boullée room's through-view is shown in matches the per-room
    /// volumes the style sets up (BoulleeLevelStyle), and the through-view's chapter 5 hooks are off by default
    /// (chapters 1-4 unchanged).
    /// </summary>
    public class BoulleeThroughViewTests
    {
        static BoulleeCompiledRoom.ManifestData Room(bool night, bool realtimeSun = false, bool hall = false)
        {
            var m = new BoulleeCompiledRoom.ManifestData { night = night, realtimeSun = realtimeSun };
            if (hall)
            {
                m.sunTravel = new Vector3(0.06f, -1f, -0.12f);
                m.report.oculus.r = 2f;
            }
            return m;
        }

        [Test]
        public void NightLevel_EachRoomInItsOwnGrade()
        {
            Assert.AreEqual(BoulleeLevelStyle.NightHallExposure, BoulleeThroughViewSetup.ExposureOf(Room(true, hall: true), true));
            Assert.AreEqual(BoulleeLevelStyle.NightRoomExposure, BoulleeThroughViewSetup.ExposureOf(Room(true), true));
            Assert.AreEqual(BoulleeLevelStyle.DuskExposure, BoulleeThroughViewSetup.ExposureOf(Room(false, realtimeSun: true), true),
                "the sunlit shadow hall of a night level: dusk");
            Assert.AreEqual(1f + BoulleeLevelStyle.NightSaturation / 100f, BoulleeThroughViewSetup.SaturationOf(Room(true), true), 1e-6f);
            Assert.AreEqual(1f, BoulleeThroughViewSetup.SaturationOf(Room(false, realtimeSun: true), true));
        }

        [Test]
        public void DayLevel_OnlyTheHallHasItsOwnExposure()
        {
            Assert.AreEqual(BoulleeLevelStyle.DayHallExposure, BoulleeThroughViewSetup.ExposureOf(Room(false, hall: true), false));
            Assert.AreEqual(0f, BoulleeThroughViewSetup.ExposureOf(Room(false), false));
            Assert.AreEqual(0f, BoulleeThroughViewSetup.ExposureOf(Room(false, realtimeSun: true), false), "no dusk grade in a day level");
            Assert.AreEqual(1f, BoulleeThroughViewSetup.SaturationOf(Room(false), false));
        }

        [Test]
        public void ThroughView_ChapterHooks_AreOffByDefault()
        {
            var go = new GameObject("tv");
            try
            {
                var view = go.AddComponent<MembraneThroughView>();
                Assert.IsNull(view.ViewGradeOf, "no grade hook: films keep the shader's default grade");
                Assert.IsNull(view.ViewBoxOf, "no box hook: the gameplay box");
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
