using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 5 A8 (ArtBible/Ch5_A8_Plan.md P0): the timeline of the dome closing over the hall, pure logic (EditMode
    /// tested). Phases: CLOSE (the rings rise one after another from the springing to the oculus, each over
    /// <see cref="RingSeconds"/>, the last one landing at <see cref="CloseSeconds"/>), DARK (<see cref="DarkSeconds"/>:
    /// the closed stone dome, only the oculus beam), STARS (the coffer stars light one by one; the star clock runs from
    /// 0). Reduced motion: no ring motion; the screen fades to black over <see cref="FadeOutSeconds"/>,
    /// the dome is closed while black, then it fades in over <see cref="FadeSeconds"/> (no one-frame cut), and the star phase runs <see cref="ReducedStarSpeed"/> times faster.
    /// A12 (ArtBible/Ch5_A12_Plan.md P0, the user: "look at the whole real sky first, then the dome closes"): every phase
    /// starts after <see cref="HoldSeconds"/>: the camera looks up (<see cref="LookSeconds"/>) and holds on the open sky
    /// (<see cref="GazeSeconds"/>) with the dome still; reduced motion takes no camera and just waits
    /// <see cref="ReducedWaitSeconds"/> before its fade.
    /// C5M I1 (Playtest_Ch5_ExpertReview_v1 §2, the day look in Level_C5_Monument H1): <see cref="Day"/> is a shorter
    /// preset (about 20 s instead of 34 s: a 3.5 s open sky, a 7 s close, faster stars) whose camera lock
    /// (<see cref="LockEnd"/>) runs through the whole closing until the first coffer stars are lit
    /// (<see cref="LockUntilStars"/>). The night look keeps the defaults (lock = the open-sky hold).
    /// </summary>
    public sealed class BoulleeDomeTimeline
    {
        public int Rings = 11;
        public float RingSeconds = 3.2f;
        public float CloseSeconds = 11f;
        public float DarkSeconds = 1.5f;
        public float StarSeconds = 8.5f;     // the last star's reveal (8 s) + its fade
        public bool Reduced;
        public float FadeOutSeconds = 0.5f;
        public float FadeSeconds = 0.6f;
        public float ReducedStarSpeed = 2.5f;
        public float LookSeconds = 2.5f;
        public float GazeSeconds = 8f;
        public float ReducedWaitSeconds = 8f;
        /// <summary>C5M I1: full motion's star clock speed (1 = the stars' authored 8 s reveal).</summary>
        public float StarSpeed = 1f;
        /// <summary>C5M I1: the camera stays locked until the first stars are lit (<see cref="LockEnd"/>); false = it is
        /// handed back when the closing starts (the night look, A12).</summary>
        public bool LockUntilStars;
        /// <summary>C5M I1: the star clock at which the "first batch" of stars reads as lit (the brightest stars reveal
        /// from clock 0, brightest first, each fading in over 0.3 s; bshapes.py reveal_sky).</summary>
        public const float FirstStarsClock = 1.2f;
        /// <summary>C5M I1: a skip press is ignored for this long after the moment starts (no accidental skip with the
        /// jump that carried the player in).</summary>
        public const float SkipDelaySeconds = 0.75f;

        /// <summary>C5M I1: the day look's preset (H1 in Level_C5_Monument; Playtest_Ch5_ExpertReview_v1 I1). Phases at
        /// full motion: look up 0-1.5, open sky to 3.5, close 3.5-10.5, dark to 12, stars 12-17.3 (lock ends at 12.75,
        /// first stars), return to the day look 17.3-19.8. Reduced motion: 2 s open sky, fade, stars, return (~8.6 s).</summary>
        public static BoulleeDomeTimeline Day(int rings) => new BoulleeDomeTimeline
        {
            Rings = Mathf.Max(1, rings),
            LookSeconds = 1.5f,
            GazeSeconds = 2f,
            CloseSeconds = 7f,
            RingSeconds = 2.4f,
            DarkSeconds = 1.5f,
            StarSpeed = 1.6f,
            ReducedWaitSeconds = 2f,
            LockUntilStars = true,
        };

        /// <summary>C5M I1: copies the timing (not the reduced flag) from <paramref name="o"/>.</summary>
        public void CopyTiming(BoulleeDomeTimeline o)
        {
            Rings = o.Rings; RingSeconds = o.RingSeconds; CloseSeconds = o.CloseSeconds; DarkSeconds = o.DarkSeconds;
            StarSeconds = o.StarSeconds; FadeOutSeconds = o.FadeOutSeconds; FadeSeconds = o.FadeSeconds;
            ReducedStarSpeed = o.ReducedStarSpeed; LookSeconds = o.LookSeconds; GazeSeconds = o.GazeSeconds;
            ReducedWaitSeconds = o.ReducedWaitSeconds; ReturnSeconds = o.ReturnSeconds; StarSpeed = o.StarSpeed;
            LockUntilStars = o.LockUntilStars;
        }

        /// <summary>C5M I1: when the camera lock ends (full motion; reduced motion never locks: 0). The night look (A12):
        /// the end of the open-sky hold; the day look: the first stars are lit.</summary>
        public float LockEnd => Reduced ? 0f
            : LockUntilStars ? StarPhaseStart + FirstStarsClock / Mathf.Max(1e-3f, StarSpeed) : HoldSeconds;

        /// <summary>C5M #57 (day look): after the last star the hall's darkness lifts back to the normal day look over
        /// this many seconds (0 = no return phase: the night look, and every caller that does not set it).</summary>
        public float ReturnSeconds;

        /// <summary>A12: the open sky before anything moves (full: look up + gaze; reduced: a plain wait).</summary>
        public float HoldSeconds => Reduced ? ReducedWaitSeconds : LookSeconds + GazeSeconds;
        /// <summary>A12: when the last ring lands (full) / the screen is black (reduced).</summary>
        public float CloseEnd => HoldSeconds + (Reduced ? FadeOutSeconds : CloseSeconds);

        /// <summary>The star clock once the moment is over (every star lit).</summary>
        public const float FinalStarClock = 10000f;

        public float StarPhaseStart => HoldSeconds + (Reduced ? FadeOutSeconds + FadeSeconds * 0.5f : CloseSeconds + DarkSeconds);

        /// <summary>When the last star is lit (the star phase is over).</summary>
        public float StarPhaseEnd => StarPhaseStart + StarSeconds / Mathf.Max(1e-3f, Reduced ? ReducedStarSpeed : StarSpeed);

        public float Duration => StarPhaseEnd + Mathf.Max(0f, ReturnSeconds);

        /// <summary>
        /// C5M #57: how dark the hall is (0 = its baked look, 1 = the closed dome's dark). Full motion: it darkens with
        /// the closing (eased, mostly at the end), stays dark through DARK and STARS (the stars light in the dark), then
        /// lifts over <see cref="ReturnSeconds"/>. Reduced motion: dark from the black screen on, the same lift.
        /// </summary>
        public float Dark(float t)
        {
            if (t < 0f || t >= Duration) return 0f;
            float d;
            if (Reduced) d = t >= HoldSeconds + FadeOutSeconds ? 1f : 0f;
            else
            {
                float p = Mathf.Clamp01((t - HoldSeconds) / Mathf.Max(1e-3f, CloseSeconds));
                d = p * p * (3f - 2f * p);
                d *= d;
            }
            if (t > StarPhaseEnd)
            {
                float r = Mathf.Clamp01((t - StarPhaseEnd) / Mathf.Max(1e-3f, ReturnSeconds));
                d *= 1f - r * r * (3f - 2f * r);
            }
            return d;
        }

        /// <summary>When ring <paramref name="i"/> (0 = the springing) starts to rise.</summary>
        public float RingStart(int i) =>
            HoldSeconds + (Rings <= 1 ? 0f : i * Mathf.Max(0f, CloseSeconds - RingSeconds) / (Rings - 1));

        /// <summary>0 = folded into the cornice, 1 = in place (eased).</summary>
        public float RingProgress(int i, float t)
        {
            if (Reduced) return t >= HoldSeconds + FadeOutSeconds ? 1f : 0f;   // snaps while the screen is black
            float u = Mathf.Clamp01((t - RingStart(i)) / Mathf.Max(1e-3f, RingSeconds));
            return u * u * (3f - 2f * u);
        }

        /// <summary>How closed the dome is: the last ring's progress.</summary>
        public float Closed(float t) => RingProgress(Rings - 1, t);

        /// <summary>Seconds into the star phase (negative before it: no coffer star lit).</summary>
        public float StarClock(float t)
        {
            if (t >= Duration) return FinalStarClock;
            float s = t - StarPhaseStart;
            return s * (Reduced ? ReducedStarSpeed : StarSpeed);
        }

        public bool Finished(float t) => t >= Duration;
    }
}
