using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NullSpace.Core;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>S7C frozen contract: inspect the source rows before a dictionary can hide duplicates.</summary>
    public class UiStringsTests
    {
        internal const string TablePath = "Assets/_Project/Resources/UiStrings.json";

        [Serializable]
        internal class Entry
        {
            public string key;
            public string en;
            public string zh;
        }

        [Serializable]
        class Table
        {
            public Entry[] entries;
        }

        internal static Entry[] ReadEntries()
        {
            Assert.IsTrue(File.Exists(TablePath), "S7C requires the Resources/UiStrings.json table");
            var table = JsonUtility.FromJson<Table>(File.ReadAllText(TablePath));
            Assert.IsNotNull(table?.entries, "expected {\"entries\":[{\"key\",\"en\",\"zh\"}]}");
            Assert.IsNotEmpty(table.entries);
            return table.entries;
        }

        [Test]
        public void EveryRow_HasAKey_AndNonEmptyEnglishAndChinese()
        {
            foreach (Entry entry in ReadEntries())
            {
                Assert.IsNotNull(entry);
                Assert.IsFalse(string.IsNullOrWhiteSpace(entry.key), "empty key");
                Assert.IsFalse(string.IsNullOrWhiteSpace(entry.en), $"{entry.key}: empty en");
                Assert.IsFalse(string.IsNullOrWhiteSpace(entry.zh), $"{entry.key}: empty zh");
            }
        }

        [Test]
        public void EveryRow_HasTheSamePlaceholderIndexSet_InBothLanguages()
        {
            foreach (Entry entry in ReadEntries())
                CollectionAssert.AreEquivalent(PlaceholderIndices(entry.en), PlaceholderIndices(entry.zh), entry.key);
        }

        // Ignore escaped braces; alignment and format specifiers do not change an argument's index.
        static HashSet<int> PlaceholderIndices(string text)
        {
            Assert.IsNotNull(text);
            string unescaped = text.Replace("{{", "").Replace("}}", "");
            return new HashSet<int>(Regex.Matches(unescaped, @"\{(\d+)(?:\s*,\s*-?\d+)?(?:\:[^{}]*)?\}")
                .Cast<Match>().Select(m => int.Parse(m.Groups[1].Value)));
        }

        [Test]
        public void SourceRows_HaveNoDuplicateKeys_AndMatchTheRuntimeKeySet()
        {
            Entry[] entries = ReadEntries();
            string[] duplicates = entries.GroupBy(e => e.key, StringComparer.Ordinal)
                .Where(g => g.Count() > 1).Select(g => g.Key).ToArray();
            Assert.IsEmpty(duplicates, "duplicate JSON keys: " + string.Join(", ", duplicates));
            CollectionAssert.AreEquivalent(entries.Select(e => e.key).ToArray(), UiText.Keys.ToArray());
        }

        [Test]
        public void UnknownKey_ReturnsHashPrefixedKey_InBothLanguagesAndTheCurrentLanguage()
        {
            const string key = "test.s7c.unknown.key";
            Assert.IsFalse(UiText.Keys.Contains(key));
            Assert.AreEqual("#" + key, UiText.Get(UiLanguage.English, key));
            Assert.AreEqual("#" + key, UiText.Get(UiLanguage.Chinese, key));
            Assert.AreEqual("#" + key, UiText.Get(key));
        }

        [Test]
        public void MissingChinese_FallsBackToEnglish_AndFormatsArguments()
        {
            Entry row = ReadEntries().Single(e => e.key == "settings.fovValue");
            // Load first, then temporarily remove only this translation. Never edit the shipped table.
            UiText.Get(UiLanguage.Chinese, row.key, 83);
            Action restore = RemoveChinese(row);
            try
            {
                Assert.AreEqual(string.Format(row.en, 83), UiText.Get(UiLanguage.Chinese, row.key, 83));
            }
            finally
            {
                restore();
            }
            Assert.AreEqual(string.Format(row.zh, 83), UiText.Get(UiLanguage.Chinese, row.key, 83), "translation restored");
        }

        static Action RemoveChinese(Entry row)
        {
            foreach (FieldInfo field in typeof(UiText).GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
            {
                if (!(field.GetValue(null) is IDictionary dictionary) || !dictionary.Contains(row.key)) continue;
                object value = dictionary[row.key];
                if (value is string translation && translation == row.zh && translation != row.en)
                {
                    dictionary.Remove(row.key);
                    return () => dictionary[row.key] = value;
                }
                // Also support a key -> JSON entry table, including value-type entries.
                FieldInfo zh = value?.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                    .SingleOrDefault(f => f.FieldType == typeof(string) && (string)f.GetValue(value) == row.zh);
                if (zh == null) continue;
                object original = zh.GetValue(value);
                zh.SetValue(value, null);
                dictionary[row.key] = value;
                return () => { zh.SetValue(value, original); dictionary[row.key] = value; };
            }
            Assert.Fail("Cannot locate the Chinese translation cache; update this test's reflection adapter after a UiText storage change.");
            return null;
        }

        [Test]
        public void EveryLevelInTheSequence_HasABilingualDisplayName()
        {
            var entries = ReadEntries().ToDictionary(e => e.key, StringComparer.Ordinal);
            Assert.IsNotEmpty(LevelSequence.Levels);
            foreach (string level in LevelSequence.Levels)
            {
                string key = "level." + level;
                Assert.IsTrue(entries.ContainsKey(key), $"missing {key}");
                Assert.IsFalse(string.IsNullOrWhiteSpace(entries[key].en), key + " en");
                Assert.IsFalse(string.IsNullOrWhiteSpace(entries[key].zh), key + " zh");
                Assert.AreEqual(entries[key].en, UiText.Get(UiLanguage.English, key));
                Assert.AreEqual(entries[key].zh, UiText.Get(UiLanguage.Chinese, key));
            }
        }
    }
}
