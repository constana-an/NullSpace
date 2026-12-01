using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Chapter 5 night finale (lead 2026-11-30): a presentation that plays when the night line's last step succeeds (the
    /// night goal, <see cref="PuzzleDirector.NightEnding"/>) can keep the completion screen back until it has finished.
    /// The show calls <see cref="Hold"/> (best from <see cref="PuzzleDirector.Completed"/>, same frame) and
    /// <see cref="Release"/> when done; while anything holds, <see cref="PuzzleDirector"/> stays in
    /// <see cref="PuzzleState.Completing"/>: the chapter outro keeps circling (or, without an outro, the black fade waits
    /// at clear) and the chapter-complete screen does not come up. Default: nothing holds, nothing waits.
    /// A hold never outlives <see cref="MaxSeconds"/> (warning, then the screen comes up), and a reset, a level load or
    /// leaving the completion clears every hold, so a show that forgets to release cannot strand the player.
    /// Only the night ending waits; every other completion ignores this.
    /// </summary>
    public static class NightFinaleShow
    {
        /// <summary>Longest wait for any show (seconds of game time spent waiting).</summary>
        public const float MaxSeconds = 15f;

        static readonly HashSet<object> s_Holders = new HashSet<object>();

        /// <summary>Something holds the completion screen back right now.</summary>
        public static bool Busy => s_Holders.Count > 0;

        /// <summary>The show <paramref name="owner"/> starts: keep the completion screen back until <see cref="Release"/>.</summary>
        public static void Hold(object owner)
        {
            if (owner != null) s_Holders.Add(owner);
        }

        /// <summary>The show <paramref name="owner"/> has finished (no-op if it did not hold).</summary>
        public static void Release(object owner)
        {
            if (owner != null) s_Holders.Remove(owner);
        }

        /// <summary>Drops every hold (reset, level load, timeout).</summary>
        public static void Clear() => s_Holders.Clear();

        // Domain reload may be off in the Editor.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Holders.Clear();
    }
}
