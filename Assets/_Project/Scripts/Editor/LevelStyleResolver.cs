using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Core;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Chapter-aware style resolution (Chapters_Design §5): the <c>style</c> of the chapter a level belongs to wins;
    /// levels outside every chapter (Prototype_01, the sandboxes) keep using Data/Styles/LevelStyles.json, falling
    /// back to its <c>defaultStyle</c> and then to Greybox. Pure file-in/file-out (no scene or AssetDatabase state)
    /// so EditMode tests can exercise it. LevelPresentationBuilder.LoadStyles asks here for the name and builds the
    /// style object exactly as before, so generated scenes stay byte-identical.
    /// </summary>
    public static class LevelStyleResolver
    {
        public const string StylesPath = "Assets/_Project/Data/Styles/LevelStyles.json";
        public const string GreyboxStyleName = "Greybox";

        static readonly string[] KnownStyleNames =
        {
            GreyboxStyleName, ArtLevelStyle.StyleName, ArtLevelStyle.StyleNameV2,
            // chapter 3 comic (ArtBible/Chapter3_Comic_Direction.md): Comic_v2 = Comic_v1 + Blender-compiled rooms;
            // a room whose compiled asset is missing or stale falls back to Comic_v1 with a warning
            ComicLevelStyle.StyleName, ComicCompiledStyle.StyleName,
            // chapter 4 school (ArtBible/Chapter4_School_Direction.md): Greybox + Blender-compiled, light-baked rooms
            SchoolLevelStyle.StyleName,
            // chapter 5 Boullée (ArtBible/Chapter5_Boullee_Direction.md): Greybox + Blender-compiled, light-baked rooms
            BoulleeLevelStyle.StyleName,
            SnowInnLevelStyle.StyleName,
            // chapter 7 opera (Architecture/C7_Opera_Compiled_Contract.md): Greybox + Blender-compiled opera rooms
            OperaLevelStyle.StyleName,
        };

        /// <summary>The style names LevelPresentationBuilder can build (Chapters.json validation, contract §1).</summary>
        public static IReadOnlyList<string> StyleNames => KnownStyleNames;

        [Serializable]
        class StyleTable
        {
            public string defaultStyle = GreyboxStyleName;
            public List<Entry> levels = new List<Entry>();

            [Serializable]
            public class Entry
            {
                public string levelId;
                public string style;
            }
        }

        /// <summary>The style name for <paramref name="levelId"/>: chapter style first, then the per-level table
        /// entry, then the table default, then Greybox.</summary>
        public static string StyleNameFor(string levelId)
        {
#if CHAPTERS_BASELINE_DUMP
            // Fingerprint baseline only: the pre-chapter table logic (per-level entry, default, Greybox).
            StyleTable table0 = ReadTable();
            StyleTable.Entry entry0 = table0.levels.FirstOrDefault(e => e.levelId == levelId);
            if (entry0 != null && !string.IsNullOrEmpty(entry0.style)) return entry0.style;
            return string.IsNullOrEmpty(table0.defaultStyle) ? GreyboxStyleName : table0.defaultStyle;
#else
            ChapterInfo chapter = Chapters.Of(levelId);
            if (chapter != null && !string.IsNullOrEmpty(chapter.Style))
                return chapter.Style;
            StyleTable table = ReadTable();
            StyleTable.Entry entry = table.levels.FirstOrDefault(e => e.levelId == levelId);
            if (entry != null && !string.IsNullOrEmpty(entry.style)) return entry.style;
            return string.IsNullOrEmpty(table.defaultStyle) ? GreyboxStyleName : table.defaultStyle;
#endif
        }

        static StyleTable ReadTable()
        {
            if (!File.Exists(StylesPath)) return new StyleTable();
            try
            {
                return JsonUtility.FromJson<StyleTable>(File.ReadAllText(StylesPath)) ?? new StyleTable();
            }
            catch (Exception e)
            {
                throw new InvalidOperationException($"{StylesPath}: not a valid style table ({e.Message}).");
            }
        }
    }
}
