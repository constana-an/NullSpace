using System.IO;
using NullSpace.Core;
using NullSpace.Rendering;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Ch5 A8 (ArtBible/Ch5_A8_Plan.md P0): the dome-closing moment's pure logic: timeline, play-once rule,
    /// reduced-motion branch, ring fold, and the save flag a new game clears.</summary>
    public class BoulleeDomeRevealTests
    {
        // the A8 phases from the start of the closing (the A12 hold is tested on its own)
        static BoulleeDomeTimeline Tl(bool reduced = false) =>
            new BoulleeDomeTimeline { Rings = 11, Reduced = reduced, LookSeconds = 0f, GazeSeconds = 0f, ReducedWaitSeconds = 0f };

        [Test]
        public void DomeShaft_AuthoredSamplesAndQualityTiers()
        {
            var shader = Shader.Find("NullSpace/SHD_Boullee_Shaft");
            Assert.IsNotNull(shader);
            int property = shader.FindPropertyIndex("_ShaftSamples");
            Assert.GreaterOrEqual(property, 0);
            Assert.AreEqual(14f, shader.GetPropertyDefaultFloatValue(property));
            Assert.AreEqual(10, BoulleeDomeReveal.ShaftSamples(DisplaySettings.DetailMode.Performance));
            Assert.AreEqual(14, BoulleeDomeReveal.ShaftSamples(DisplaySettings.DetailMode.Default));
            Assert.AreEqual(20, BoulleeDomeReveal.ShaftSamples(DisplaySettings.DetailMode.High));
        }

        [Test]
        public void A12_TheOpenSkyIsHeld_BeforeAnythingMoves()
        {
            var full = new BoulleeDomeTimeline { Rings = 11 };
            Assert.AreEqual(10.5f, full.HoldSeconds, 1e-4f, "look up 2.5 s + gaze 8 s");
            for (int i = 0; i < full.Rings; i++)
                Assert.AreEqual(0f, full.RingProgress(i, full.HoldSeconds - 0.01f), $"ring {i} still folded during the gaze");
            Assert.AreEqual(full.HoldSeconds, full.RingStart(0), 1e-4f, "the closing starts when the gaze ends");
            Assert.AreEqual(full.HoldSeconds + full.CloseSeconds, full.CloseEnd, 1e-4f);
            Assert.AreEqual(1f, full.Closed(full.CloseEnd), 1e-5f);
            Assert.Less(full.StarClock(full.HoldSeconds + full.CloseSeconds + full.DarkSeconds * 0.5f), 0f);
            Assert.AreEqual(full.HoldSeconds + full.CloseSeconds + full.DarkSeconds + full.StarSeconds, full.Duration, 1e-4f);

            var red = new BoulleeDomeTimeline { Rings = 11, Reduced = true };
            Assert.AreEqual(8f, red.HoldSeconds, 1e-4f, "reduced motion: a plain wait, no look-up");
            Assert.AreEqual(0f, red.Closed(red.HoldSeconds + red.FadeOutSeconds - 0.01f));
            Assert.AreEqual(1f, red.Closed(red.HoldSeconds + red.FadeOutSeconds));
        }

        [Test]
        public void Rings_RiseOutsideIn_LastLandsAtCloseSeconds()
        {
            BoulleeDomeTimeline tl = Tl();
            for (int i = 1; i < tl.Rings; i++) Assert.Greater(tl.RingStart(i), tl.RingStart(i - 1));
            Assert.AreEqual(0f, tl.RingStart(0), 1e-5f);
            Assert.AreEqual(tl.CloseSeconds, tl.RingStart(tl.Rings - 1) + tl.RingSeconds, 1e-4f);
            for (int i = 0; i < tl.Rings; i++)
            {
                Assert.AreEqual(0f, tl.RingProgress(i, tl.RingStart(i) - 0.01f), 1e-5f, $"ring {i} before its start");
                Assert.AreEqual(1f, tl.RingProgress(i, tl.RingStart(i) + tl.RingSeconds + 0.01f), 1e-5f, $"ring {i} after");
            }
            Assert.AreEqual(0f, tl.Closed(tl.CloseSeconds * 0.5f), 1e-5f, "the last ring waits for the others");
            Assert.AreEqual(1f, tl.Closed(tl.CloseSeconds), 1e-5f);
        }

        [Test]
        public void Stars_WaitForTheDarkBeat_ThenRun_ThenFinal()
        {
            BoulleeDomeTimeline tl = Tl();
            Assert.Less(tl.StarClock(tl.CloseSeconds + tl.DarkSeconds * 0.5f), 0f, "no star while the dome is dark");
            Assert.AreEqual(0f, tl.StarClock(tl.StarPhaseStart), 1e-5f);
            Assert.AreEqual(3f, tl.StarClock(tl.StarPhaseStart + 3f), 1e-4f);
            Assert.AreEqual(BoulleeDomeTimeline.FinalStarClock, tl.StarClock(tl.Duration));
            Assert.IsTrue(tl.Finished(tl.Duration));
            Assert.AreEqual(tl.CloseSeconds + tl.DarkSeconds + tl.StarSeconds, tl.Duration, 1e-4f);
        }

        [Test]
        public void C5M57_DayDark_DeepensWithTheClosing_HoldsThroughTheStars_ThenLifts()
        {
            BoulleeDomeTimeline tl = Tl();
            tl.ReturnSeconds = 2.5f;
            Assert.AreEqual(tl.StarPhaseEnd + 2.5f, tl.Duration, 1e-4f, "the lift is added after the last star");
            Assert.AreEqual(0f, tl.Dark(-1f), "waiting: the hall's own look");
            Assert.AreEqual(0f, tl.Dark(0f), 1e-5f);
            float prev = 0f;
            for (float t = 0f; t <= tl.CloseSeconds; t += 0.05f)
            {
                float d = tl.Dark(t);
                Assert.GreaterOrEqual(d, prev - 1e-5f, $"never lighter while closing (t={t})");
                prev = d;
            }
            Assert.AreEqual(1f, tl.Dark(tl.CloseSeconds), 1e-4f, "dark once closed");
            Assert.AreEqual(1f, tl.Dark(tl.StarPhaseStart + 4f), 1e-5f, "the stars light in the dark");
            Assert.AreEqual(1f, tl.Dark(tl.StarPhaseEnd), 1e-5f);
            Assert.AreEqual(0.5f, tl.Dark(tl.StarPhaseEnd + 1.25f), 1e-3f, "lifts over the return seconds");
            Assert.AreEqual(BoulleeDomeTimeline.FinalStarClock, tl.StarClock(tl.Duration));
            Assert.Greater(tl.StarClock(tl.StarPhaseEnd + 0.1f), tl.StarSeconds - 1e-3f, "every star lit while it lifts");
            Assert.AreEqual(0f, tl.Dark(tl.Duration), "the normal day look at the end");

            BoulleeDomeTimeline red = Tl(true);
            red.ReturnSeconds = 2.5f;
            Assert.AreEqual(0f, red.Dark(red.FadeOutSeconds - 0.01f), "reduced: not before the screen is black");
            Assert.AreEqual(1f, red.Dark(red.FadeOutSeconds), "reduced: dark from the black screen");
            Assert.AreEqual(0f, red.Dark(red.Duration));

            BoulleeDomeTimeline night = Tl();
            Assert.AreEqual(night.StarPhaseEnd, night.Duration, 1e-5f, "no return phase unless asked (night look)");
        }

        // C5M I1 (Playtest_Ch5_ExpertReview_v1 §2): the day look is 18-22 s, the open sky 3-4 s, the order kept, the
        // camera locked through the whole closing until the star ceiling is mostly lit (I1b), the hall readable then
        [Test]
        public void I1_DayTimeline_Within18To22s_ShortOpenSky_LockUntilCeilingLit()
        {
            BoulleeDomeTimeline day = BoulleeDomeTimeline.Day(10);
            day.ReturnSeconds = BoulleeDomeReveal.DayReturnSeconds;
            Assert.That(day.Duration, Is.InRange(18f, 22f), $"day total {day.Duration:F2} s");
            Assert.That(day.HoldSeconds, Is.InRange(3f, 4f), "open sky (look up + hold) before anything moves");
            for (int i = 0; i < day.Rings; i++)
                Assert.AreEqual(0f, day.RingProgress(i, day.HoldSeconds - 0.01f), $"ring {i} still folded during the open sky");
            Assert.AreEqual(1f, day.Closed(day.CloseEnd), 1e-5f, "closed at the end of the close");
            // order: open sky < close < dark < stars < return
            Assert.Less(day.HoldSeconds, day.CloseEnd);
            Assert.Less(day.CloseEnd, day.StarPhaseStart, "a dark beat between the close and the first star");
            Assert.Less(day.StarClock(day.StarPhaseStart - 0.01f), 0f, "no star in the dark beat");
            Assert.AreEqual(1f, day.Dark(day.CloseEnd), 1e-4f, "truly dark once closed");
            Assert.AreEqual(1f, day.Dark(day.StarPhaseStart + 2f), 1e-5f, "dark while the first stars light");
            Assert.Less(day.ReturnStart, day.LockEnd, "the dark grade is lifting before the hand-back (I1b)");
            Assert.Greater(day.StarClock(day.StarPhaseEnd), day.StarSeconds - 1e-3f, "every authored star reveal is reached");
            Assert.Less(day.StarPhaseEnd, day.Duration, "then the return to the day look");
            Assert.LessOrEqual(day.Duration, 22f, "total <= 22 s");
            Assert.AreEqual(0f, day.Dark(day.Duration), "the normal day look at the end");
            // the lock (I1b): through the whole close and the stars, until the star ceiling is mostly lit
            Assert.IsTrue(day.LockUntilCeilingLit);
            Assert.Greater(day.LockEnd, day.CloseEnd, "locked through the whole closing");
            Assert.AreEqual(BoulleeDomeTimeline.CeilingLitClock, day.StarClock(day.LockEnd), 1e-4f, "released when the ceiling is mostly lit");
            Assert.Greater(day.StarClock(day.LockEnd), BoulleeDomeTimeline.FirstStarsClock * 4f, "not at the first stars");
            Assert.That(day.LockEnd, Is.InRange(16.5f, 17.5f), "released about 17 s");
            Assert.That(day.Dark(day.LockEnd), Is.InRange(0.2f, 0.85f), "the hall is lifting out of the dark at the hand-back");
            Assert.Less(day.LockEnd, day.Duration, "the return finishes after the hand-back");
            Assert.That(day.SettleStart, Is.InRange(day.StarPhaseStart + 1f, day.LockEnd - 1f), "the view settles to the hall over the end of the lock");
            // the night look keeps A12's timing (hand-back when the closing starts, 34 s with no return)
            var night = new BoulleeDomeTimeline { Rings = 10 };
            Assert.IsFalse(night.LockUntilCeilingLit);
            Assert.AreEqual(0f, night.SettleSeconds);
            Assert.AreEqual(night.StarPhaseEnd, night.ReturnStart, 1e-5f);
            Assert.AreEqual(night.HoldSeconds, night.LockEnd, 1e-5f);
            Assert.AreEqual(10.5f, night.HoldSeconds, 1e-4f);
            Assert.AreEqual(34f - 2.5f, night.Duration, 1e-3f);
        }

        [Test]
        public void I1_DayTimeline_ReducedMotion_Short_NoLock()
        {
            BoulleeDomeTimeline red = BoulleeDomeTimeline.Day(10);
            red.Reduced = true;
            red.ReturnSeconds = BoulleeDomeReveal.DayReturnSeconds;
            Assert.AreEqual(0f, red.LockEnd, "reduced motion never takes the camera");
            Assert.Less(red.Duration, 10f, $"short version ({red.Duration:F2} s)");
            Assert.AreEqual(0f, red.Closed(red.HoldSeconds + red.FadeOutSeconds - 0.01f), "open until the screen is black");
            Assert.AreEqual(1f, red.Closed(red.HoldSeconds + red.FadeOutSeconds), "closed while black");
            Assert.AreEqual(0f, red.Dark(red.Duration), "ends in the normal day look");
            Assert.AreEqual(BoulleeDomeTimeline.FinalStarClock, red.StarClock(red.Duration));
        }

        [Test]
        public void ReducedMotion_NoRingMotion_ShorterStarPhase()
        {
            BoulleeDomeTimeline full = Tl(), red = Tl(true);
            for (int i = 0; i < red.Rings; i++)
            {
                Assert.AreEqual(0f, red.RingProgress(i, red.FadeOutSeconds - 0.01f), "still open while the screen darkens");
                Assert.AreEqual(1f, red.RingProgress(i, red.FadeOutSeconds), "closed while black");
            }
            Assert.AreEqual(1f, red.Closed(red.FadeOutSeconds));
            Assert.LessOrEqual(red.FadeOutSeconds + red.FadeSeconds, 1.2f, "about a 1 s fade");
            Assert.Less(red.Duration, full.Duration * 0.5f);
            Assert.AreEqual(red.ReducedStarSpeed, red.StarClock(red.StarPhaseStart + 1f), 1e-4f, "stars run faster");
        }

        [Test]
        public void Opening_NeverWidens_WhileTheRingsClose()
        {
            // A8 review: the light pumped each time a ring launched because the hole was read off the front-most ring.
            BoulleeDomeTimeline tl = Tl();
            var phiHi = new float[tl.Rings];
            for (int i = 0; i < phiHi.Length; i++) phiHi[i] = 5f + 7f * (i + 1);   // 12..82 deg, like the compiled dome
            var u = new float[tl.Rings];
            float last = float.MaxValue;
            for (float t = 0f; t <= tl.CloseSeconds + 0.5f; t += 0.01f)
            {
                for (int i = 0; i < u.Length; i++) u[i] = tl.RingProgress(i, t);
                BoulleeDomeReveal.Opening(phiHi, u, 20f, out float r, out _);
                Assert.LessOrEqual(r, last + 1e-4f, $"the opening widened at t={t:F2}");
                last = r;
            }
            Assert.AreEqual(20f * Mathf.Cos(phiHi[phiHi.Length - 1] * Mathf.Deg2Rad), last, 1e-3f, "ends at the oculus");
        }

        [Test]
        public void C5M_ClosedCrown_IsACap_ThatClosesTheOpening()
        {
            // H1 (domeMoat): 9 coffer rows up to 66 deg, then the plain band and the closed crown (upper edge 90 deg)
            BoulleeDomeTimeline tl = Tl();
            tl.Rings = 10;
            var phiHi = new float[] { 9.45f, 18.77f, 27.72f, 36.08f, 43.72f, 50.55f, 56.56f, 61.76f, 66.23f, 90f };
            Vector2 capFolded = BoulleeDomeReveal.RingScale(90f, 0f);
            Assert.Less(capFolded.x, 0.01f, "the folded cap is a speck on the axis (never a disc spread over the hall)");
            Assert.AreEqual(1f, capFolded.y, 1e-6f, "at its own height");
            Assert.AreEqual(Vector2.one, BoulleeDomeReveal.RingScale(90f, 1f), "exact when closed");
            var u = new float[tl.Rings];
            float last = float.MaxValue;
            for (float t = 0f; t <= tl.CloseSeconds + 0.5f; t += 0.01f)
            {
                for (int i = 0; i < u.Length; i++) u[i] = tl.RingProgress(i, t);
                BoulleeDomeReveal.Opening(phiHi, u, 15.4f, out float r, out _);
                Assert.LessOrEqual(r, last + 1e-4f, $"the opening widened at t={t:F2}");
                last = r;
            }
            Assert.AreEqual(0f, last, 1e-4f, "the crown closes the dome (no oculus)");
            Assert.AreEqual(1f, BoulleeDomeReveal.HoleClock(-500f), 1e-6f, "before the stars: the holes are dark, never 'no reveal' (0)");
            Assert.Greater(BoulleeDomeReveal.HoleClock(BoulleeDomeTimeline.FinalStarClock), 9000f, "end state: every hole lit");
        }

        [Test]
        public void PlaysOnce_UnlessReplayed()
        {
            Assert.IsTrue(BoulleeDomeReveal.ShouldPlay(false, false));
            Assert.IsFalse(BoulleeDomeReveal.ShouldPlay(true, false));
            Assert.IsTrue(BoulleeDomeReveal.ShouldPlay(true, true));
        }

        [Test]
        public void RingFold_FlatInTheCornice_ExactWhenClosed()
        {
            Vector2 closed = BoulleeDomeReveal.RingScale(40f, 1f);
            Assert.AreEqual(1f, closed.x, 1e-6f);
            Assert.AreEqual(1f, closed.y, 1e-6f);
            Vector2 folded = BoulleeDomeReveal.RingScale(60f, 0f);
            Assert.AreEqual(BoulleeDomeReveal.FoldOut / Mathf.Cos(60f * Mathf.Deg2Rad), folded.x, 1e-4f,
                "the ring's upper edge lies just outside the dome radius");
            Assert.AreEqual(BoulleeDomeReveal.FoldFlat, folded.y, 1e-6f);
        }

        [Test]
        public void SeenFlag_Saved_AndClearedByNewGame()
        {
            string path = Path.Combine(Path.GetTempPath(), $"ns-dome-{System.Guid.NewGuid():N}.json");
            string old = GameProgress.FilePathOverride;
            try
            {
                GameProgress.FilePathOverride = path;
                GameProgress.Reload();
                Assert.IsFalse(GameProgress.Current.HasSeen("dome:Test"));
                GameProgress.Current.MarkSeen("dome:Test");
                GameProgress.Reload();
                Assert.IsTrue(GameProgress.Current.HasSeen("dome:Test"), "kept across a reload");
                GameProgress.Current.ClearSeen();     // what LevelFlow.NewGame does
                GameProgress.Reload();
                Assert.IsFalse(GameProgress.Current.HasSeen("dome:Test"));
            }
            finally
            {
                GameProgress.FilePathOverride = old;
                GameProgress.Reload();
                if (File.Exists(path)) File.Delete(path);
            }
        }

        // Ch5 review (user 2026-11-29): the first night in a hall with both looks plays a short night moment once; the
        // day and night moments are remembered separately; single-look halls keep one flag and the full A12 night.
        [Test]
        public void NightShort_FirstNightPlays_SecondDoesNot_DaySeenDoesNotCount()
        {
            const string level = "Level_C5_Monument";
            Assert.AreEqual("dome:Level_C5_Monument", BoulleeDomeReveal.SeenIdFor(true, false, level));
            Assert.AreEqual("dome:Level_C5_Monument:night", BoulleeDomeReveal.SeenIdFor(true, true, level));
            Assert.AreEqual("dome:Level_C5_Monument", BoulleeDomeReveal.SeenIdFor(false, true, level), "one look, one flag");

            // first night after the day moment: plays
            Assert.IsTrue(BoulleeDomeReveal.ShouldPlayLook(true, night: true, daySeen: true, nightSeen: false, replay: false));
            // second night: does not
            Assert.IsFalse(BoulleeDomeReveal.ShouldPlayLook(true, night: true, daySeen: true, nightSeen: true, replay: false));
            // back to day after both: does not; the day moment is not replayed by the night one
            Assert.IsFalse(BoulleeDomeReveal.ShouldPlayLook(true, night: false, daySeen: true, nightSeen: true, replay: false));
            Assert.IsTrue(BoulleeDomeReveal.ShouldPlayLook(true, night: false, daySeen: false, nightSeen: true, replay: false));
            // a single-look (night) hall: its one flag
            Assert.IsFalse(BoulleeDomeReveal.ShouldPlayLook(false, night: true, daySeen: true, nightSeen: false, replay: false));
            Assert.IsTrue(BoulleeDomeReveal.ShouldPlayLook(true, night: true, daySeen: true, nightSeen: true, replay: true), "replay");
        }

        [Test]
        public void NightShort_SeenFlags_AreSeparateInTheSave()
        {
            string path = Path.Combine(Path.GetTempPath(), $"ns-dome-{System.Guid.NewGuid():N}.json");
            string old = GameProgress.FilePathOverride;
            try
            {
                GameProgress.FilePathOverride = path;
                GameProgress.Reload();
                string day = BoulleeDomeReveal.SeenIdFor(true, false, "Test"), night = BoulleeDomeReveal.SeenIdFor(true, true, "Test");
                GameProgress.Current.MarkSeen(day);
                GameProgress.Reload();
                Assert.IsTrue(BoulleeDomeReveal.ShouldPlayLook(true, true, GameProgress.Current.HasSeen(day),
                    GameProgress.Current.HasSeen(night), false), "the day moment seen: the first night still plays");
                GameProgress.Current.MarkSeen(night);
                GameProgress.Reload();
                Assert.IsFalse(BoulleeDomeReveal.ShouldPlayLook(true, true, GameProgress.Current.HasSeen(day),
                    GameProgress.Current.HasSeen(night), false), "the second night does not");
            }
            finally
            {
                GameProgress.FilePathOverride = old;
                GameProgress.Reload();
                if (File.Exists(path)) File.Delete(path);
            }
        }

        [Test]
        public void NightShort_IsEightToTenSeconds_Skippable_ReducedShorter_FullNightKept()
        {
            BoulleeDomeTimeline full = BoulleeDomeReveal.TimingFor(bothLooks: true, night: true, rings: 11);
            Assert.That(full.Duration, Is.InRange(8f, 10f), $"short night {full.Duration:F2} s");
            Assert.AreEqual(0f, full.ReturnSeconds, "no return phase at night");
            Assert.Greater(full.LockEnd, BoulleeDomeTimeline.SkipDelaySeconds + 1f, "the view is held long enough to skip");
            Assert.LessOrEqual(full.LockEnd, full.Duration);
            Assert.Less(full.CloseEnd, full.StarPhaseStart);

            BoulleeDomeTimeline reduced = BoulleeDomeReveal.TimingFor(true, true, 11);
            reduced.Reduced = true;
            Assert.Less(reduced.Duration, full.Duration, "reduced motion is shorter");
            Assert.Less(reduced.Duration, 5f);
            Assert.AreEqual(0f, reduced.LockEnd, "reduced motion never takes the view");

            BoulleeDomeTimeline single = BoulleeDomeReveal.TimingFor(bothLooks: false, night: true, rings: 11);
            Assert.Greater(single.Duration, 30f, "a single-look night hall keeps the full A12 moment");
            BoulleeDomeTimeline day = BoulleeDomeReveal.TimingFor(true, false, 11);
            Assert.AreEqual(BoulleeDomeTimeline.Day(11).Duration, day.Duration, 1e-4f, "the day look keeps its I1 preset");
        }

        [Test]
        public void C5Look3_OpenDomeLight_OnlyForCamerasInTheHall()
        {
            Assert.IsTrue(BoulleeDomeReveal.DomeLightsCamera(false, false, false), "a hall without bounds (sandbox) keeps it global");
            Assert.IsTrue(BoulleeDomeReveal.DomeLightsCamera(true, true, false), "a camera in the hall");
            Assert.IsTrue(BoulleeDomeReveal.DomeLightsCamera(true, false, true), "a capture of the hall from its door");
            Assert.IsFalse(BoulleeDomeReveal.DomeLightsCamera(true, false, false), "any other room (D3, E2, S1, their probes)");
        }
    }
}
