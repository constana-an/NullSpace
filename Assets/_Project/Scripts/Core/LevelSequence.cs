using System;
using System.Collections.Generic;

namespace NullSpace.Core
{
    /// <summary>
    /// The player-facing level order (SYS-01, Levels_v0.2 §0.4). Prototype_01 and the sandboxes are in the build for
    /// tests and <c>-level</c>, but not in this list, so the menu, Continue and level-to-level flow never reach them.
    /// The generator writes Build Settings as: MainMenu, these levels in order, then every other level scene.
    /// </summary>
    public static class LevelSequence
    {
        public const string MainMenuScene = "MainMenu";

        static readonly string[] s_Levels =
        {
            "Level_01_Entry",
            "Level_02_Rotation",
            "Level_03_Connection",
            "Level_04_Gravity",
            "Level_05_Recursion",
            "Level_06_Outside",
        };

        public static IReadOnlyList<string> Levels => s_Levels;

        public static string First => s_Levels[0];

        public static int IndexOf(string levelId) => Array.IndexOf(s_Levels, levelId);

        public static bool Contains(string levelId) => IndexOf(levelId) >= 0;

        /// <summary>The level after <paramref name="levelId"/>, or null at the end (or when not in the sequence).</summary>
        public static string Next(string levelId)
        {
            int i = IndexOf(levelId);
            return i >= 0 && i + 1 < s_Levels.Length ? s_Levels[i + 1] : null;
        }

        public static bool IsLast(string levelId) => IndexOf(levelId) == s_Levels.Length - 1;

        /// <summary>"01", "02"… for display; "" outside the sequence.</summary>
        public static string Number(string levelId)
        {
            int i = IndexOf(levelId);
            return i >= 0 ? (i + 1).ToString("00") : "";
        }

        public static string DisplayName(string levelId) => UiText.Get("level." + levelId);
    }
}
