using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Core;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Editorial validation of Resources/Chapters.json (Chapters_Design §1): beyond the pure
    /// <see cref="Chapters.Parse"/> checks, each level needs a layout or the authored sanctuary scene, every style must
    /// be a name <see cref="LevelPresentationBuilder"/> can build, and both copy keys of every chapter must exist in
    /// UiStrings.json with non-empty English and Chinese. Runs at the start of scene generation, so a bad chapter
    /// config fails the build loudly instead of shipping a silently fallen-back game. The runtime never runs this:
    /// a broken file there logs and falls back to the v0.2 six levels.
    /// </summary>
    public static class ChaptersValidation
    {
        public const string ChaptersPath = "Assets/_Project/Resources/Chapters.json";
        public const string LevelsFolder = "Assets/_Project/Data/Levels";
        public const string UiStringsPath = "Assets/_Project/Resources/UiStrings.json";

        [Serializable]
        class CopyEntry
        {
            public string key;
            public string en;
            public string zh;
        }

        [Serializable]
        class CopyTable
        {
            public List<CopyEntry> entries;
        }

        /// <summary>Throws <see cref="FormatException"/> (or an I/O exception) naming the chapter and key when invalid.</summary>
        public static void Validate()
        {
            if (!File.Exists(ChaptersPath))
                throw new FileNotFoundException($"Chapters.json is missing: {ChaptersPath}");
            string json = File.ReadAllText(ChaptersPath);

            var levelIds = Directory.GetFiles(LevelsFolder, "*.json")
                .Select(Path.GetFileNameWithoutExtension)
                .ToList();

            if (File.Exists(OperaFinaleLook.StreetScene)) levelIds.Add(OperaSanctuaryProgress.Street);
            if (File.Exists(TideCampaign.ScenePath)) levelIds.Add(TideCampaign.LevelId);
            Dictionary<string, CopyEntry> copy = ReadCopyTable();
            Chapters.ParseTable(json, levelIds, LevelStyleResolver.StyleNames, copy.Keys.ToList());

            // Bilingual copy: ParseTable checks existence only, both texts must be non-empty (S7C table rules);
            // wing title/subtitle keys too (Chapters_V2_Design §1).
            try
            {
                Chapters.OverrideForTests(json);
                foreach (ChapterInfo chapter in Chapters.All)
                {
                    CheckCopy(chapter.TitleKey, $"chapter '{chapter.Id}'", copy);
                    CheckCopy(chapter.SubtitleKey, $"chapter '{chapter.Id}'", copy);
                    foreach (WingInfo wing in chapter.Wings)
                    {
                        CheckCopy(wing.TitleKey, $"chapter '{chapter.Id}' wing '{wing.Id}'", copy);
                        CheckCopy(wing.SubtitleKey, $"chapter '{chapter.Id}' wing '{wing.Id}'", copy);
                    }
                }
            }
            finally
            {
                Chapters.OverrideForTests(null);
            }

            if (Chapters.All.Count(c => c.IsPlayable) == 0)
                throw new FormatException("Chapters.json declares no playable chapter; the game would have no levels.");
        }

        static Dictionary<string, CopyEntry> ReadCopyTable()
        {
            var table = JsonUtility.FromJson<CopyTable>(File.ReadAllText(UiStringsPath));
            if (table?.entries == null)
                throw new FormatException($"{UiStringsPath} is not {{\"entries\":[...]}}.");
            var map = new Dictionary<string, CopyEntry>();
            foreach (CopyEntry entry in table.entries)
                if (!string.IsNullOrEmpty(entry.key) && !map.ContainsKey(entry.key))
                    map[entry.key] = entry;
            return map;
        }

        static void CheckCopy(string key, string context, Dictionary<string, CopyEntry> copy)
        {
            if (!copy.TryGetValue(key, out CopyEntry entry))
                throw new FormatException($"Chapters: {context} key '{key}' is not in UiStrings.json.");
            if (string.IsNullOrWhiteSpace(entry.en))
                throw new FormatException($"Chapters: {context} key '{key}' has an empty English text.");
            if (string.IsNullOrWhiteSpace(entry.zh))
                throw new FormatException($"Chapters: {context} key '{key}' has an empty Chinese text.");
        }
    }
}
