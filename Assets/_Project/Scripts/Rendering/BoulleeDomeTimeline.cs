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
    /// (<see cref="LockEnd"/>) runs through the whole closing until the coffer star ceiling is mostly lit
    /// (<see cref="LockUntilCeilingLit"/>). The night look keeps the defaults (lock = the open-sky hold).
    /// C5M I1b (lead, 2026-11-28): the first-stars hand-back (12.75 s) left the player in a black hall beside the pit.
    /// The lock now lasts until the ceiling is lit (<see cref="CeilingLitClock"/>, 17 s); in its last
    /// <see cref="SettleSeconds"/> the view lowers back to the hall, and the dark grade starts lifting
    /// <see cref="ReturnLead"/> before the last star, so the pit rim and the bridges read at the hand-back.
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
        /// <summary>C5M I1b: the camera stays locked until the star ceiling is mostly lit (<see cref="LockEnd"/>); false =
        /// it is handed back when the closing starts (the night look, A12).</summary>
        public bool LockUntilCeilingLit;
        /// <summary>C5M I1b: the last part of the lock (s) in which the held view eases from the gaze down to the hall
        /// (<see cref="SettlePitch"/>), coming to rest exactly at <see cref="LockEnd"/>; 0 = no settle (the night look).</summary>
        public float SettleSeconds;
        /// <summary>C5M I1b: the settled view's pitch (degrees, positive = down: PlayerCamera's sign).</summary>
        public float SettlePitch = 20f;
        /// <summary>C5M I1b: full motion: the dark grade starts lifting this long before the star phase ends (0 = after
        /// the last star, A12 / #57).</summary>
        public float ReturnLead;
        /// <summary>C5M I1b: the star clock at which the coffer ceiling reads as mostly lit (the authored reveal places
        /// its last star at 8 s; bshapes.py reveal_sky).</summary>
        public const float CeilingLitClock = 8f;
        /// <summary>C5M I1: the star clock at which the "first batch" of stars reads as lit (the brightest stars reveal
        /// from clock 0, brightest first, each fading in over 0.3 s; bshapes.py reveal_sky).</summary>
        public const float FirstStarsClock = 1.2f;
        /// <summary>C5M I1: a skip press is ignored for this long after the moment starts (no accidental skip with the
        /// jump that carried the player in).</summary>
        public const float SkipDelaySeconds = 0.75f;

        /// <summary>C5M I1: the day look's preset (H1 in Level_C5_Monument; Playtest_Ch5_ExpertReview_v1 I1). Phases at
        /// full motion: look up 0-1.5, open sky to 3.5, close 3.5-10.5, dark to 12, stars 12-17.3 (lock ends at 12.75,
        /// first stars), return to the day look 17.3-19.8. Reduced motion: 2 s open sky, fade, stars, return (~8.6 s).
        /// I1b: the lock lasts to 17.0 s (ceiling lit), the view lowering to the hall over its last 2 s; the dark grade
        /// lifts from 15.6 s (ReturnLead 1.7 s before the last star) over the return; total 18.1 s.</summary>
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
            LockUntilCeilingLit = true,
            SettleSeconds = 2f,
            SettlePitch = 20f,
            ReturnLead = 1.7f,
        };

        /// <summary>Ch5 review (user 2026-11-29): the short night moment, played once the first time a hall with both
        /// looks (H1) turns to night. Full motion: look up 0-1.2, open sky (real stars) to 3.0, close 3.0-6.5, dark to
        /// 7.0, the coffer stars at 3x to 9.83 (the lock, skippable, settles to the hall by 9.67). Reduced motion: a 1 s
        /// wait, the fade, stars at 4x (~3.9 s). No return phase (the night look is dark already).</summary>
        public static BoulleeDomeTimeline NightShort(int rings) => new BoulleeDomeTimeline
        {
            Rings = Mathf.Max(1, rings),
            LookSeconds = 1.2f,
            GazeSeconds = 1.8f,
            CloseSeconds = 3.5f,
            RingSeconds = 1.4f,
            DarkSeconds = 0.5f,
            StarSpeed = 3f,
            ReducedWaitSeconds = 1f,
            ReducedStarSpeed = 4f,
            AnchorLead = 2.4f,
            LockUntilCeilingLit = true,
            SettleSeconds = 1.2f,
            SettlePitch = 20f,
        };

        /// <summary>C5M I1: copies the timing (not the reduced flag) from <paramref name="o"/>.</summary>
        public void CopyTiming(BoulleeDomeTimeline o)
        {
            Rings = o.Rings; RingSeconds = o.RingSeconds; CloseSeconds = o.CloseSeconds; DarkSeconds = o.DarkSeconds;
            StarSeconds = o.StarSeconds; FadeOutSeconds = o.FadeOutSeconds; FadeSeconds = o.FadeSeconds;
            ReducedStarSpeed = o.ReducedStarSpeed; LookSeconds = o.LookSeconds; GazeSeconds = o.GazeSeconds;
            ReducedWaitSeconds = o.ReducedWaitSeconds; ReturnSeconds = o.ReturnSeconds; StarSpeed = o.StarSpeed;
            LockUntilCeilingLit = o.LockUntilCeilingLit; SettleSeconds = o.SettleSeconds; SettlePitch = o.SettlePitch;
            ReturnLead = o.ReturnLead; AnchorLead = o.AnchorLead;
        }

        /// <summary>C5M I1: when the camera lock ends (full motion; reduced motion never locks: 0). The night look (A12):
        /// the end of the open-sky hold; the day look (I1b): the star ceiling is mostly lit.</summary>
        public float LockEnd => Reduced ? 0f
            : LockUntilCeilingLit ? StarPhaseStart + CeilingLitClock / Mathf.Max(1e-3f, StarSpeed) : HoldSeconds;

        /// <summary>C5M I1b: when the held view starts lowering to the hall (= <see cref="LockEnd"/> without a settle).</summary>
        public float SettleStart => Mathf.Max(LookSeconds, LockEnd - (Reduced ? 0f : Mathf.Max(0f, SettleSeconds)));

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

        /// <summary>C5M I1b: when the dark grade starts lifting back to the day look (full motion: <see cref="ReturnLead"/>
        /// before the last star; reduced motion: after it).</summary>
        public float ReturnStart => StarPhaseEnd - (Reduced ? 0f : Mathf.Clamp(ReturnLead, 0f, StarPhaseEnd - StarPhaseStart));

        public float Duration => Mathf.Max(StarPhaseEnd, ReturnStart + Mathf.Max(0f, ReturnSeconds));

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
            if (t > ReturnStart && ReturnSeconds > 0f)
            {
                float r = Mathf.Clamp01((t - ReturnStart) / ReturnSeconds);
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

        /// <summary>c5-look3: the star anchors (the sky's bright stars set into the coffers, <see cref="BoulleeStarAnchors"/>)
        /// light at star clock 0; every other star hole waits for this much of the star clock (0 = none wait). The wait
        /// comes out of the holes' own reveal, so no phase moves.</summary>
        public float AnchorLead;

        /// <summary>The star clock the coffers' holes follow: none before <see cref="AnchorLead"/>, then their whole
        /// reveal in what is left of the star phase (the end is the same moment).</summary>
        public float HoleStarClock(float clock)
        {
            if (AnchorLead <= 0f || clock < 0f || clock >= StarSeconds) return clock;
            return clock < AnchorLead ? -1f : (clock - AnchorLead) * StarSeconds / Mathf.Max(1e-3f, StarSeconds - AnchorLead);
        }

        /// <summary>c5-look3: the last ring takes its seat: how long the light in its joint takes to run out along the
        /// circumference after it lands (inside the dark phase, so no phase moves).</summary>
        public float SeatSeconds => Reduced ? 0f : Mathf.Min(0.4f, DarkSeconds * 0.8f);

        /// <summary>When the last ring's rim is close enough for the light left in the joint to be a line.</summary>
        public float SeatStart => CloseEnd - (Reduced ? 0f : RingSeconds * 0.06f);

        /// <summary>The joint is drawn (lit, then dark) from here on; reduced motion: once the dome has closed.</summary>
        public bool SeatShown(float t) => t >= SeatStart;

        /// <summary>The share of the joint's circumference still lit: 1 until the ring lands, then down to 0.</summary>
        public float SeatArc(float t)
        {
            if (Reduced || t < SeatStart || t >= CloseEnd + SeatSeconds) return 0f;
            if (t <= CloseEnd) return 1f;
            float u = (t - CloseEnd) / SeatSeconds;
            return 1f - u * u * (3f - 2f * u);
        }

        public bool Finished(float t) => t >= Duration;
    }
}
