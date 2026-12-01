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
        // ------------------------------------------------------------------ the loaded level's time (§1.7, art API)

        /// <summary>
        /// The time of the loaded level, installed by the night director (<c>NightDirector</c>) only in levels with
        /// <c>sun.night</c>; null everywhere else. Art readers use <see cref="LevelCurrent"/> and
        /// <see cref="LevelChanged"/> instead of judging the time themselves.
        /// </summary>
        public static LevelTime Level { get; private set; }

        /// <summary>The loaded level's time; Day in levels without a night (and between scenes).</summary>
        public static TimeOfDay LevelCurrent => Level != null ? Level.Current : TimeOfDay.Day;

        /// <summary>
        /// The loaded level's time changed (a time-switch arrival, a checkpoint load restoring the other time, a full
        /// restart back to Day). Raised after the gameplay (mirrors, surfaces, figures, beams) has already followed.
        /// </summary>
        public static event Action<TimeOfDay> LevelChanged;

        /// <summary>Makes <paramref name="time"/> the loaded level's time (the previous one is dropped).</summary>
        public static void Install(LevelTime time)
        {
            if (Level != null) Level.Changed -= RaiseLevelChanged;
            Level = time;
            if (Level != null) Level.Changed += RaiseLevelChanged;
        }

        /// <summary>Drops <paramref name="time"/> if it is the installed one (scene teardown).</summary>
        public static void Uninstall(LevelTime time)
        {
            if (time == null || Level != time) return;
            Level.Changed -= RaiseLevelChanged;
            Level = null;
        }

        static void RaiseLevelChanged(TimeOfDay time) => LevelChanged?.Invoke(time);

        // Domain reload may be off in the Editor.
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Level = null;
            LevelChanged = null;
        }

        // ------------------------------------------------------------------ instance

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
        /// traversal). Arriving in the time-switch room: Night when the socket is one of its night doors and (§10 rule C)
        /// every source in <c>timeSwitch.requires.latched</c> is latched (<paramref name="isLatched"/>; null = none
        /// latched); through a keep door (<see cref="TimeSwitchLayout.keepDoors"/>, c5-p0 P0-1): unchanged; otherwise
        /// Day. Arriving anywhere else, or a level without a time switch: unchanged. Without
        /// <c>requires</c> the latch state is not read (behaviour as before rule C).
        /// </summary>
        public static TimeOfDay TimeAfterArrival(TimeOfDay current, string arrivalRoomId, string arrivalSocketId, TimeSwitchLayout ts,
            Func<string, bool> isLatched = null)
        {
            if (ts == null || !ts.IsPresent || !string.Equals(arrivalRoomId, ts.roomId, StringComparison.Ordinal)) return current;
            if (ts.IsKeepDoor(arrivalSocketId)) return current;
            return ts.IsNightDoor(arrivalSocketId) && ts.NightAllowed(isLatched) ? TimeOfDay.Night : TimeOfDay.Day;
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
