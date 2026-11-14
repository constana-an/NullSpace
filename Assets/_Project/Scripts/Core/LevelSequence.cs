using System;
using System.Collections.Generic;

namespace NullSpace.Core
{
    /// <summary>
    /// The player-facing level order (SYS-01, Levels_v0.2 §0.4; chapter-flattened per Chapters_Design §2): every
    /// playable chapter's levels in chapter / in-chapter order. Prototype_01 and the sandboxes are in Build Settings for
    /// tests and <c>-level</c>, but not in this list, so the menu, Continue and level-to-level flow never reach them
    /// (Release players leave the sandboxes out: BuildScript.PlayerScenes; Development players keep them).
    /// The generator writes Build Settings as: MainMenu, these levels in order, then every other level scene.
    /// The API is unchanged from the hardcoded six-level era; the list now comes from <see cref="Chapters"/> and
    /// re-flattens when a test overrides the chapter data. <see cref="Number"/> keeps the global "01"… log numbering;
    /// chapter-aware display uses <see cref="NumberInChapter"/> ("1-03").
    /// </summary>
    public static class LevelSequence
    {
        public const string MainMenuScene = "MainMenu";

        static string[] s_Levels = Flatten(Chapters.All);
        static int s_Version = Chapters.Version;

        static string[] Flatten(IReadOnlyList<ChapterInfo> chapters)
        {
            var list = new List<string>();
            foreach (ChapterInfo chapter in chapters)
                if (chapter.IsPlayable)
                    for (int i = 0; i < chapter.Levels.Count; i++)
                        list.Add(chapter.Levels[i]);
            return list.ToArray();
        }

        static void EnsureFresh()
        {
            if (s_Version == Chapters.Version) return;
            s_Version = Chapters.Version;
            s_Levels = Flatten(Chapters.All);
        }

        public static IReadOnlyList<string> Levels
        {
            get { EnsureFresh(); return s_Levels; }
        }

        public static string First => Levels[0];

        public static int IndexOf(string levelId)
        {
            EnsureFresh();
            return Array.IndexOf(s_Levels, levelId);
        }

        public static bool Contains(string levelId) => IndexOf(levelId) >= 0;

        /// <summary>The level after <paramref name="levelId"/>, or null at the end (or when not in the sequence).</summary>
        public static string Next(string levelId)
        {
            int i = IndexOf(levelId);
            return i >= 0 && i + 1 < s_Levels.Length ? s_Levels[i + 1] : null;
        }

        public static bool IsLast(string levelId) => IndexOf(levelId) == s_Levels.Length - 1;

        /// <summary>"01", "02"… global numbering, kept for logs and tests; "" outside the sequence.</summary>
        public static string Number(string levelId)
        {
            int i = IndexOf(levelId);
            return i >= 0 ? (i + 1).ToString("00") : "";
        }

        /// <summary>
        /// Chapter-aware display number ("1-03" = chapter 1, third level); "" outside every chapter. Menus, the HUD
        /// and the completion screens show this; <see cref="Number"/> stays the global log index.
        /// </summary>
        public static string NumberInChapter(string levelId)
        {
            ChapterInfo chapter = Chapters.Of(levelId);
            int i = Chapters.IndexInChapter(levelId);
            if (chapter == null || i < 0) return "";
            return $"{Chapters.NumberOf(chapter)}-{(i + 1):00}";
        }

        /// <summary>
        /// The player-facing number of <paramref name="levelId"/> (Chapters_V2_Design §2): teaching keeps the
        /// "1-03" form, wing levels use the wing letter ("1-B2"), a single-level finale is "1-F" and a multi-level
        /// finale uses "1-F1", "1-F2", etc. Chapters without a structure
        /// keep the v1 <see cref="NumberInChapter"/> form everywhere; "" outside every chapter.
        /// </summary>
        public static string DisplayNumber(string levelId)
        {
            ChapterInfo chapter = Chapters.Of(levelId);
            if (chapter == null) return "";
            if (!chapter.HasStructure) return NumberInChapter(levelId);
            int n = Chapters.NumberOf(chapter);
            for (int i = 0; i < chapter.FinaleLevels.Count; i++)
                if (chapter.FinaleLevels[i] == levelId)
                    return chapter.FinaleLevels.Count == 1 ? $"{n}-F" : $"{n}-F{i + 1}";
            WingInfo wing = Chapters.WingOf(levelId);
            if (wing != null)
            {
                for (int i = 0; i < wing.Levels.Count; i++)
                    if (wing.Levels[i] == levelId) return $"{n}-{wing.Letter}{i + 1}";
                return "";
            }
            for (int i = 0; i < chapter.Teaching.Count; i++)
                if (chapter.Teaching[i] == levelId) return $"{n}-{(i + 1):00}";
            return "";
        }

        public static string DisplayName(string levelId) => UiText.Get("level." + levelId);
    }
}
