using System;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>Outcome of a mirror turn request (§3.3 <c>TryTurn() → Result</c>).</summary>
    public enum MirrorTurnResult
    {
        /// <summary>The turn started (TryTurn) or was applied (commit).</summary>
        Ok,
        /// <summary>§3.1.4: the player stands on a shadow surface the mirror lights.</summary>
        OnBridge,
        /// <summary>A turn of this mirror is already running.</summary>
        Busy,
        /// <summary>Puzzle not playing (reset, completion, pause).</summary>
        Unavailable
    }

    /// <summary>
    /// Ch5 §3.1.4–5 one mirror turn, pure: the step it goes to, its progress over <see cref="Seconds"/>, the light
    /// dimming curve and the two "on the bridge" checks (at the start and again just before the commit, since the
    /// player can walk onto the bridge during the 0.45 s). No GameObjects; <see cref="MirrorController"/> drives it.
    /// </summary>
    public sealed class MirrorTurn
    {
        public const float Seconds = 0.45f;
        /// <summary>Light intensity at the middle of the turn, as a fraction of normal.</summary>
        public const float DimmedTo = 0.25f;

        public int From { get; }
        public int To { get; }
        public float Elapsed { get; private set; }
        public float Progress => Mathf.Clamp01(Elapsed / Seconds);
        public bool Done => Elapsed >= Seconds;

        MirrorTurn(int from, int to) { From = from; To = to; }

        /// <summary>The step after <paramref name="step"/> (cyclic).</summary>
        public static int Next(int step, int stepCount)
        {
            if (stepCount < 2) throw new ArgumentOutOfRangeException(nameof(stepCount));
            return (step + 1) % stepCount;
        }

        /// <summary>
        /// Start check (§3.1.4): refused while the player is on the bridge, otherwise a running turn to the next step.
        /// </summary>
        public static MirrorTurnResult Begin(int step, int stepCount, bool playerOnBridge, out MirrorTurn turn)
        {
            turn = null;
            if (playerOnBridge) return MirrorTurnResult.OnBridge;
            turn = new MirrorTurn(step, Next(step, stepCount));
            return MirrorTurnResult.Ok;
        }

        /// <summary>Advances the animation; true once it reached the end.</summary>
        public bool Tick(float dt)
        {
            Elapsed += Mathf.Max(0f, dt);
            return Done;
        }

        /// <summary>Smoothed animation fraction for the mirror plate.</summary>
        public float Eased => Mathf.SmoothStep(0f, 1f, Progress);

        /// <summary>§3.1.5: the light dips in the middle of the turn (1 → <see cref="DimmedTo"/> → 1).</summary>
        public float LightFactor => 1f - (1f - DimmedTo) * Mathf.Sin(Progress * Mathf.PI);

        /// <summary>Commit check (§3.1.4, second time): refused if the player walked onto the bridge meanwhile.</summary>
        public static MirrorTurnResult Commit(bool playerOnBridge) => playerOnBridge ? MirrorTurnResult.OnBridge : MirrorTurnResult.Ok;
    }
}
