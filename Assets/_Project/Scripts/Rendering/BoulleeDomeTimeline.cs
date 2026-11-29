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
        /// <summary>C5M #57 (day look): after the last star the hall's darkness lifts back to the normal day look over
        /// this many seconds (0 = no return phase: the night look, and every caller that does not set it).</summary>
        public float ReturnSeconds;
        /// <summary>True for the Day eclipse reveal (big sun -> heavy stone rings -> artificial star sky -> day return);
        /// false for the Night reveal (real stars &amp; Milky Way -> serene vault closing -> artificial star sky).</summary>
        public bool DayMode;
        /// <summary>Extra seconds beyond <see cref="HoldSeconds"/> that the camera stays aimed up during closing (full
        /// motion only). Day holds through the sun eclipse so the player sees the sun swallowed; Night hands back at
        /// <see cref="HoldSeconds"/> as the vault begins to close.</summary>
        public float ViewHoldExtra;

        /// <summary>Applies distinct timings and motion feel for Day vs Night reveals.</summary>
        public void ConfigureForLook(bool night, float dayReturnSeconds)
        {
            if (night)
            {
                DayMode = false;
                LookSeconds = 2.0f;
                GazeSeconds = 4.5f;
                ReducedWaitSeconds = 5.0f;
                CloseSeconds = 7.5f;
                RingSeconds = 2.6f;
                DarkSeconds = 1.4f;
                StarSeconds = 8.0f;
                ReturnSeconds = 0f;
                ViewHoldExtra = 0f;
            }
            else
            {
                DayMode = true;
                LookSeconds = 1.6f;
                GazeSeconds = 2.0f;
                ReducedWaitSeconds = 3.0f;
                CloseSeconds = 8.4f;
                RingSeconds = 1.5f;
                DarkSeconds = 0.8f;
                StarSeconds = 6.5f;
                ReturnSeconds = Mathf.Max(0f, dayReturnSeconds);
                ViewHoldExtra = CloseSeconds * 0.78f;
            }
        }

        /// <summary>A12: the open sky before anything moves (full: look up + gaze; reduced: a plain wait).</summary>
        public float HoldSeconds => Reduced ? ReducedWaitSeconds : LookSeconds + GazeSeconds;
        /// <summary>When the view hold ends (full motion only; reduced never takes the camera).</summary>
        public float ViewHoldEnd => HoldSeconds + (Reduced ? 0f : Mathf.Max(0f, ViewHoldExtra));
        /// <summary>A12: when the last ring lands (full) / the screen is black (reduced).</summary>
        public float CloseEnd => HoldSeconds + (Reduced ? FadeOutSeconds : CloseSeconds);

        /// <summary>The star clock once the moment is over (every star lit).</summary>
        public const float FinalStarClock = 10000f;

        public float StarPhaseStart => HoldSeconds + (Reduced ? FadeOutSeconds + FadeSeconds * 0.5f : CloseSeconds + DarkSeconds);

        /// <summary>When the last star is lit (the star phase is over).</summary>
        public float StarPhaseEnd => Reduced ? StarPhaseStart + StarSeconds / ReducedStarSpeed : StarPhaseStart + StarSeconds;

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

        /// <summary>0 = folded into the cornice, 1 = in place. Day uses a heavy snap-lock curve; Night glides smoothly.</summary>
        public float RingProgress(int i, float t)
        {
            if (Reduced) return t >= HoldSeconds + FadeOutSeconds ? 1f : 0f;   // snaps while the screen is black
            float u = Mathf.Clamp01((t - RingStart(i)) / Mathf.Max(1e-3f, RingSeconds));
            if (DayMode)
            {
                float inv = 1f - u;
                return 1f - inv * inv * inv;
            }
            return u * u * (3f - 2f * u);
        }

        /// <summary>How closed the dome is: the last ring's progress.</summary>
        public float Closed(float t) => RingProgress(Rings - 1, t);

        /// <summary>Seconds into the star phase (negative before it: no coffer star lit).</summary>
        public float StarClock(float t)
        {
            if (t >= Duration) return FinalStarClock;
            float s = t - StarPhaseStart;
            return Reduced ? s * ReducedStarSpeed : s;
        }

        public bool Finished(float t) => t >= Duration;
    }
}
