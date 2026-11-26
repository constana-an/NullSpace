using System;
using NullSpace.Rooms;

namespace NullSpace.Core
{
    /// <summary>Ch5_Night_Amendment §1.1: the level-wide time. Only levels with <c>sun.night</c> ever leave Day.</summary>
    public enum TimeOfDay
    {
        Day,
        Night
    }

    /// <summary>
    /// Ch5_Night_Amendment §1: the level's global time (pure C#, no MonoBehaviour). Starts at Day. The only switch is
    /// arriving in <see cref="TimeSwitchLayout.roomId"/> through a door (<see cref="TimeAfterArrival"/>); teleports,
    /// respawns, pit returns, zone resets, checkpoint loads, rotations, scaling and Undo never change it (the runtime
    /// simply does not call <see cref="Set"/> for them). "Restart the level" calls <see cref="ResetToDay"/>.
    /// Art readers subscribe to <see cref="Changed"/> (§1.7).
    /// </summary>
    public sealed class LevelTime
    {
        public TimeOfDay Current { get; private set; } = TimeOfDay.Day;
        public bool IsNight => Current == TimeOfDay.Night;

        /// <summary>Raised only on an actual change, with the new time.</summary>
        public event Action<TimeOfDay> Changed;

        /// <summary>Sets the time; raises <see cref="Changed"/> only when it differs. Returns whether it changed.</summary>
        public bool Set(TimeOfDay time)
        {
            if (time == Current) return false;
            Current = time;
            Changed?.Invoke(time);
            return true;
        }

        /// <summary>§1.4 full restart: back to Day (raises <see cref="Changed"/> only if it was Night).</summary>
        public bool ResetToDay() => Set(TimeOfDay.Day);

        /// <summary>
        /// §1.2 (check_ch5 / ch5_model.time_after_arrival): the time after the player arrives in
        /// <paramref name="arrivalRoomId"/> through its socket <paramref name="arrivalSocketId"/> (the exit socket of the
        /// traversal). Arriving in the time-switch room: Night when the socket is one of its night doors, otherwise Day.
        /// Arriving anywhere else, or a level without a time switch: unchanged.
        /// </summary>
        public static TimeOfDay TimeAfterArrival(TimeOfDay current, string arrivalRoomId, string arrivalSocketId, TimeSwitchLayout ts)
        {
            if (ts == null || !ts.IsPresent || !string.Equals(arrivalRoomId, ts.roomId, StringComparison.Ordinal)) return current;
            return ts.IsNightDoor(arrivalSocketId) ? TimeOfDay.Night : TimeOfDay.Day;
        }

        /// <summary>The saved spelling (<see cref="TimeOfDay"/> name).</summary>
        public static string ToText(TimeOfDay time) => time == TimeOfDay.Night ? nameof(TimeOfDay.Night) : nameof(TimeOfDay.Day);

        /// <summary>Parses a saved time; null / empty (older saves) = Day. Case-insensitive.</summary>
        public static bool TryParse(string text, out TimeOfDay time)
        {
            time = TimeOfDay.Day;
            if (string.IsNullOrEmpty(text)) return true;
            if (string.Equals(text, nameof(TimeOfDay.Day), StringComparison.OrdinalIgnoreCase)) return true;
            if (string.Equals(text, nameof(TimeOfDay.Night), StringComparison.OrdinalIgnoreCase)) { time = TimeOfDay.Night; return true; }
            return false;
        }
    }
}
