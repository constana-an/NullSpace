using System;
using UnityEngine;

namespace NullSpace.Core
{
    /// <summary>
    /// Pause menu state (Esc). Pausing stops game time (<see cref="Time.timeScale"/> = 0) so the motor, ROTATE and
    /// fades all hold; UI Toolkit keeps working. Static so player input, menus and tests agree on one flag.
    /// </summary>
    public static class GamePause
    {
        public static bool IsPaused { get; private set; }

        /// <summary>Raised with the new state.</summary>
        public static event Action<bool> Changed;

        /// <summary>
        /// A sub-screen of the pause menu (Settings) that takes the Back key first: returns true when it consumed it.
        /// </summary>
        public static Func<bool> BackHandler;

        /// <summary>
        /// True while a sub-screen of the pause menu is open (Settings): the pause menu's own shortcuts (Reset Puzzle,
        /// Undo) are then off, so Backspace / Z in the settings never resume and reset the game.
        /// </summary>
        public static Func<bool> SubScreenOpen;

        public static bool HasSubScreen => SubScreenOpen != null && SubScreenOpen();

        /// <summary>Pause key while paused: closes the open sub-screen, else resumes.</summary>
        public static void Back()
        {
            if (BackHandler != null && BackHandler()) return;
            Resume();
        }

        public static void Pause() => Set(true);
        public static void Resume() => Set(false);
        public static void Toggle() => Set(!IsPaused);

        static void Set(bool paused)
        {
            if (IsPaused == paused) return;
            IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
            Changed?.Invoke(paused);
        }

        // Domain reload may be off in the Editor: start every play session unpaused.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            IsPaused = false;
            Changed = null;
            BackHandler = null;
            SubScreenOpen = null;
            Time.timeScale = 1f;
        }
    }
}
