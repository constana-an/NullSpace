using System.Collections;
using UnityEngine;

namespace NullSpace.Core
{
    /// <summary>
    /// "Unscaled" time for presentation that must keep running while the pause menu holds the game (timeScale 0):
    /// audio easing, UI throttles, menu drift. In the game it is exactly <see cref="Time.unscaledTime"/> /
    /// <see cref="Time.unscaledDeltaTime"/>. In a fixed-step run (<see cref="Time.captureFramerate"/> &gt; 0: the
    /// PlayMode suite, Issue #35) Unity's unscaled time stays wall-clock while game time advances one fixed step per
    /// frame, many times faster; there this clock advances by the same fixed step per frame, so "0.3 s" means the same
    /// number of frames to the game and to the code that only wants to ignore pause.
    /// Use Time.realtimeSinceStartup directly only for measuring the machine (frame-time probes, hang guards).
    /// </summary>
    public static class GameClock
    {
        static double s_Stepped;
        static int s_Frame = -1;

        public static bool FixedStep => Time.captureFramerate > 0;

        public static float UnscaledDeltaTime => FixedStep ? 1f / Time.captureFramerate : Time.unscaledDeltaTime;

        public static float UnscaledTime
        {
            get
            {
                if (!FixedStep) return Time.unscaledTime;
                Advance();
                return (float)s_Stepped;
            }
        }

        /// <summary>Like WaitForSecondsRealtime, on this clock.</summary>
        public static IEnumerator WaitUnscaled(float seconds)
        {
            float end = UnscaledTime + seconds;
            while (UnscaledTime < end) yield return null;
        }

        static void Advance()
        {
            int frame = Time.frameCount;
            if (frame == s_Frame) return;
            // First read, or frames passed without a read: start from / catch up with Unity's clock so the value never
            // runs backwards when a run switches into fixed step.
            if (s_Frame < 0) s_Stepped = Time.unscaledTime;
            else s_Stepped += (frame - s_Frame) * (1.0 / Time.captureFramerate);
            s_Frame = frame;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_Stepped = 0; s_Frame = -1; }
    }
}
