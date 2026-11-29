using NullSpace.Core;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    public class ChapterOutroTests
    {
        static readonly Vector3 Eye = new Vector3(2f, 1.6f, 3f), Feet = new Vector3(2f, 0f, 3f), Focus = new Vector3(10f, 4f, 10f);
        static readonly Quaternion EyeRotation = Quaternion.LookRotation(Vector3.forward);
        const float Radius = 20f;

        static Pose At(float t) => ChapterOutroDirector.PoseAt(Eye, EyeRotation, Feet, Focus, Radius, Vector3.forward, t, out _);

        [Test]
        public void ChapterThreeOverviewIsPulledIn_OthersUnchanged()
        {
            Assert.AreEqual(0.75f, ChapterOutroDirector.ChapterFraming(3), 1e-6f);
            foreach (int chapter in new[] { 0, 1, 2, 4 })
                Assert.AreEqual(1f, ChapterOutroDirector.ChapterFraming(chapter), 1e-6f);
        }

        [Test]
        public void StartsExactlyAtTheEye()
        {
            Pose p = At(0f);
            Assert.Less(Vector3.Distance(Eye, p.position), 1e-4f);
            Assert.Less(Quaternion.Angle(EyeRotation, p.rotation), 0.01f);
        }

        [Test]
        public void FirstGoesUp_LookingDown()
        {
            Pose p = At(ChapterOutroDirector.RiseSeconds);
            Vector3 d = p.position - Eye;
            Assert.Greater(d.y, 1.5f, "rises");
            Assert.Greater(d.y, new Vector2(d.x, d.z).magnitude, "mostly upwards");
            Assert.Less(Vector3.Dot(p.rotation * Vector3.forward, Vector3.up), -0.5f, "looks down");
        }

        [Test]
        public void EndsOnAHighThreeQuarterOverview_LookingAtTheLevel_ThenCircles()
        {
            Pose p = At(ChapterOutroDirector.MoveSeconds);
            Vector3 fromFocus = p.position - Focus;
            Assert.AreEqual(ChapterOutroDirector.OverviewDistance(Radius), fromFocus.magnitude, 0.01f);
            float elevation = Mathf.Asin(fromFocus.y / fromFocus.magnitude) * Mathf.Rad2Deg;
            Assert.AreEqual(ChapterOutroDirector.Elevation, elevation, 0.1f);
            Assert.Greater(Vector3.Dot(p.rotation * Vector3.forward, -fromFocus.normalized), 0.9999f);
            Assert.Greater(Vector3.Dot(p.rotation * Vector3.up, Vector3.up), 0.5f, "upright");
            Pose later = At(ChapterOutroDirector.MoveSeconds + 4f);
            Assert.AreEqual(fromFocus.magnitude, (later.position - Focus).magnitude, 0.01f, "keeps its distance");
            Assert.Greater(Vector3.Distance(p.position, later.position), 1f, "keeps circling");
        }

        [Test]
        public void MovesSmoothly()
        {
            Pose previous = At(0f);
            const float dt = 1f / 60f;
            for (float t = dt; t < ChapterOutroDirector.MoveSeconds + 1f; t += dt)
            {
                Pose p = At(t);
                Assert.Less(Vector3.Distance(previous.position, p.position), 2f, $"jump at {t:F2}s");
                Assert.Less(Quaternion.Angle(previous.rotation, p.rotation), 6f, $"snap at {t:F2}s");
                previous = p;
            }
        }

        [Test]
        public void PlaysOnlyAtAChapterEnd_WithoutAnEndingGoal_OutsideReducedMotion()
        {
            RotationComfort saved = ComfortSettings.Rotation;
            try
            {
                ComfortSettings.Rotation = RotationComfort.Smooth;
                Assert.IsTrue(ChapterOutroDirector.ShouldPlay("Level_C3_F3_Origami", endingGoal: false));
                Assert.IsTrue(ChapterOutroDirector.ShouldPlay("Level_C4_School", endingGoal: false));
                Assert.IsTrue(ChapterOutroDirector.ShouldPlay("Level_C5_Monument", endingGoal: false));
                Assert.IsFalse(ChapterOutroDirector.ShouldPlay("Level_06_Outside", endingGoal: true), "06 has its crane ending");
                Assert.IsFalse(ChapterOutroDirector.ShouldPlay("Level_C3_T1_FirstCrease", endingGoal: false));
                Assert.IsFalse(ChapterOutroDirector.ShouldPlay("Prototype_01", endingGoal: false));
                ComfortSettings.Rotation = RotationComfort.ReducedMotion;
                Assert.IsFalse(ChapterOutroDirector.ShouldPlay("Level_C3_F3_Origami", endingGoal: false));
            }
            finally { ComfortSettings.Rotation = saved; }
        }

        [Test]
        public void MonumentOutro_StaysInsideCenotaphSphere_DayAndNight()
        {
            Vector3 sphereCenter = new Vector3(0f, 8f, 100f);
            Vector3 nightStart = new Vector3(0f, 8.9f, 99.5f);
            const float dt = 1f / 60f;
            for (float t = 0f; t <= ChapterOutroDirector.MoveSeconds + 2f; t += dt)
            {
                Pose night = ChapterOutroDirector.MonumentPoseAt(nightStart, Quaternion.identity, sphereCenter,
                    ChapterOutroDirector.MonumentInteriorRadius, Vector3.forward, t, crossRoom: false, out _, out float nightFade);
                Assert.AreEqual(0f, nightFade, 1e-6f);
                Assert.Less(Vector3.Distance(night.position, sphereCenter), 16f, $"night stays inside N5 sphere at t={t:F2}");

                Pose day = ChapterOutroDirector.MonumentPoseAt(new Vector3(0f, 9.6f, 126f), Quaternion.LookRotation(Vector3.forward),
                    sphereCenter, ChapterOutroDirector.MonumentInteriorRadius, Vector3.forward, t, crossRoom: true, out _, out float dayFade);
                if (t >= ChapterOutroDirector.MonumentCutAt)
                    Assert.Less(Vector3.Distance(day.position, sphereCenter), 16f, $"day stays inside N5 sphere at t={t:F2}");
                if (t >= ChapterOutroDirector.MonumentCutAt + ChapterOutroDirector.MonumentFadeSeconds + 0.05f)
                    Assert.AreEqual(0f, dayFade, 1e-4f);
            }
        }
    }
}
