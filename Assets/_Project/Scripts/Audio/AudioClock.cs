using NullSpace.Core;

namespace NullSpace.Audio
{
    /// <summary>
    /// Music and ambient frame delta capped at <see cref="MaxDeltaSeconds"/> (0.1 s) so a scene load
    /// or stall frame never jumps fade-ins to 1 or releases queued notes all at once.
    /// Gameplay clocks continue reading <see cref="GameClock.UnscaledDeltaTime"/> unchanged.
    /// </summary>
    public static class AudioClock
    {
        public const float MaxDeltaSeconds = 0.1f;

        public static float Clamp(float rawDelta) =>
            rawDelta <= 0f ? 0f : (rawDelta > MaxDeltaSeconds ? MaxDeltaSeconds : rawDelta);

        public static float Delta => Clamp(GameClock.UnscaledDeltaTime);
    }
}
