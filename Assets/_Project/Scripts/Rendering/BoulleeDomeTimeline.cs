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

        /// <summary>A12: the open sky before anything moves (full: look up + gaze; reduced: a plain wait).</summary>
        public float HoldSeconds => Reduced ? ReducedWaitSeconds : LookSeconds + GazeSeconds;
        /// <summary>A12: when the last ring lands (full) / the screen is black (reduced).</summary>
        public float CloseEnd => HoldSeconds + (Reduced ? FadeOutSeconds : CloseSeconds);

        /// <summary>The star clock once the moment is over (every star lit).</summary>
        public const float FinalStarClock = 10000f;

        public float StarPhaseStart => HoldSeconds + (Reduced ? FadeOutSeconds + FadeSeconds * 0.5f : CloseSeconds + DarkSeconds);

        public float Duration => Reduced ? StarPhaseStart + StarSeconds / ReducedStarSpeed : StarPhaseStart + StarSeconds;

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
            return Reduced ? s * ReducedStarSpeed : s;
        }

        public bool Finished(float t) => t >= Duration;
    }
}
