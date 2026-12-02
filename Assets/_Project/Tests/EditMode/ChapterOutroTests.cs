using System.Reflection;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rooms;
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
        public void OverviewBoundsIgnoreDisabledRendererAndFallBackWhenNoneAreVisible()
        {
            var room = new GameObject("Room");
            try
            {
                var shell = room.AddComponent<RoomShell>();
                var nearCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                nearCube.transform.SetParent(room.transform, false);
                var farCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                farCube.transform.SetParent(room.transform, false);
                farCube.transform.localPosition = Vector3.right * 100f;
                var nearRenderer = nearCube.GetComponent<Renderer>();
                var farRenderer = farCube.GetComponent<Renderer>();
                farRenderer.enabled = false;
                var method = typeof(ChapterOutroDirector).GetMethod("CalculateLevelBounds", BindingFlags.Static | BindingFlags.NonPublic);
                var args = new object[] { new[] { shell }, Vector3.zero };

                Assert.AreEqual(nearRenderer.bounds, (Bounds)method.Invoke(null, args));

                nearRenderer.enabled = false;
                Bounds both = nearRenderer.bounds;
                both.Encapsulate(farRenderer.bounds);
                Assert.AreEqual(both, (Bounds)method.Invoke(null, args));
            }
            finally
            {
                Object.DestroyImmediate(room);
            }
        }

        [Test]
        public void ChapterThreeOverviewIsPulledIn_OthersUnchanged()
        {
            Assert.AreEqual(0.75f, ChapterOutroDirector.ChapterFraming(3), 1e-6f);
            foreach (int chapter in new[] { 0, 1, 2, 4 })
                Assert.AreEqual(1f, ChapterOutroDirector.ChapterFraming(chapter), 1e-6f);
        }

        [Test]
        public void StagedOutroChapters_HaveTheirOwnShots()
        {
            Assert.AreSame(StagedOutroShot.MonumentDay, StagedOutroShot.For("Level_C5_Monument", night: false));
            Assert.AreSame(StagedOutroShot.MonumentNight, StagedOutroShot.For("Level_C5_Monument", night: true));
            Assert.AreSame(StagedOutroShot.School, StagedOutroShot.For("Level_C4_School", night: false));
            Assert.AreSame(StagedOutroShot.School, StagedOutroShot.For("Level_C4_School", night: true));
            foreach (string id in new[] { "Level_06_Outside", "Level_C3_F3_Origami", "Prototype_01", null })
                foreach (bool night in new[] { false, true })
                    Assert.IsNull(StagedOutroShot.For(id, night), id);
        }

        [Test]
        public void StagedShot_CutsOnBlack_ThenGlidesAndHolds_WithThePictureUpBeforeTheBand()
        {
            Assert.AreEqual(0f, StagedOutroShot.FadeAt(0f));
            Assert.AreEqual(1f, StagedOutroShot.FadeAt(StagedOutroShot.CutSeconds), 1e-5f);
            Assert.AreEqual(0f, StagedOutroShot.FadeAt(ChapterOutroDirector.MoveSeconds));
            foreach (StagedOutroShot shot in new[] { StagedOutroShot.MonumentDay, StagedOutroShot.MonumentNight, StagedOutroShot.School })
            {
                float end = shot.EndSeconds;
                Assert.Less(Vector3.Distance(shot.Last.EyeTo, shot.PoseAt(end).position), 1e-4f);
                Assert.Less(Quaternion.Angle(shot.PoseAt(end).rotation, shot.PoseAt(end + 5f).rotation), 0.01f);
                for (float t = StagedOutroShot.CutSeconds; t < end; t += 1f / 60f)
                {
                    if (shot.Coda != null && t < shot.CodaCutAt && t + 1f / 60f >= shot.CodaCutAt) continue; // the coda's cut (on black)
                    Assert.Less(Quaternion.Angle(shot.PoseAt(t).rotation, shot.PoseAt(t + 1f / 60f).rotation), 0.2f, shot.Name);
                }
            }
        }

        /// <summary>c5-p0 P1-1: the night ending is N5 (glide, then held under the band), then a dip to black and the
        /// short hall coda; the day ending is unchanged (one shot in the hall).</summary>
        [Test]
        public void NightEnding_N5ThenAShortHallCoda_CutOnBlack_DayUnchanged()
        {
            StagedOutroShot night = StagedOutroShot.MonumentNight, day = StagedOutroShot.MonumentDay;
            Assert.AreEqual("Room_N5", night.RoomId);
            Assert.IsTrue(night.IsNight);
            Assert.AreSame(StagedOutroShot.MonumentNightHall, night.Coda);
            Assert.AreEqual("Room_H1", night.Coda.RoomId);
            Assert.Less(night.Coda.Glide, night.Glide, "the hall is only a coda");
            Assert.GreaterOrEqual(night.CodaCutAt - StagedOutroShot.CodaDipSeconds, StagedOutroShot.CutSeconds + night.Glide - 1e-4f,
                "N5's glide plays out before the dip");
            Assert.AreEqual(1f, night.Fade(night.CodaCutAt), 1e-5f, "black at the coda's cut");
            Assert.AreEqual(0f, night.Fade(ChapterOutroDirector.MoveSeconds), 1e-5f, "the picture is up when the band comes");
            Assert.AreEqual(0f, night.Fade(night.CodaCutAt + StagedOutroShot.FadeInSeconds + 0.01f), 1e-5f);
            Assert.AreSame(night, night.ShotAt(night.CodaCutAt - 0.01f));
            Assert.AreSame(night.Coda, night.ShotAt(night.CodaCutAt));
            Assert.Less(Vector3.Distance(night.Coda.EyeFrom, night.PoseAt(night.CodaCutAt).position), 1e-4f);
            Assert.AreEqual(night.Coda.FieldOfView, night.FieldOfViewAt(night.CodaCutAt + 1f));
            Assert.IsNull(day.Coda);
            Assert.IsFalse(day.IsNight);
            Assert.AreEqual(StagedOutroShot.CutSeconds + StagedOutroShot.GlideSeconds, day.EndSeconds, 1e-5f);
            for (float t = 0f; t < 20f; t += 0.05f) Assert.AreEqual(StagedOutroShot.FadeAt(t), day.Fade(t), 1e-6f);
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
                Assert.IsFalse(ChapterOutroDirector.ShouldPlay("Level_06_Outside", endingGoal: true), "06 has its crane ending");
                Assert.IsFalse(ChapterOutroDirector.ShouldPlay("Level_C3_T1_FirstCrease", endingGoal: false));
                Assert.IsFalse(ChapterOutroDirector.ShouldPlay("Prototype_01", endingGoal: false));
                ComfortSettings.Rotation = RotationComfort.ReducedMotion;
                Assert.IsFalse(ChapterOutroDirector.ShouldPlay("Level_C3_F3_Origami", endingGoal: false));
            }
            finally { ComfortSettings.Rotation = saved; }
        }
    }
}
