using System;
using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Core
{
    public enum UiLanguage
    {
        English,
        Chinese
    }

    /// <summary>
    /// S7C bilingual UI copy (frozen contract): every player-visible string lives in
    /// <c>Assets/_Project/Resources/UiStrings.json</c> (<c>{"entries":[{"key","en","zh"}]}</c>), keyed so callers never
    /// hold copy. <see cref="Get(string)"/> resolves the current <see cref="Language"/>; a missing Chinese translation
    /// falls back to English; an unknown key renders as "#key" (loud in screenshots and tests). Placeholders follow
    /// <see cref="string.Format(string, object[])"/>. Key labels ("[Tab]") are never part of the copy: callers pass
    /// them in from the active binding (v1.1 B7). Room / Socket IDs and numbers are not translated.
    /// </summary>
    public static class UiText
    {
        [Serializable]
        class Entry
        {
            public string key;
            public string en;
            public string zh;
        }

        [Serializable]
        class Table
        {
            public List<Entry> entries;
        }

        static readonly Dictionary<string, string> s_English = new Dictionary<string, string>();
        static readonly Dictionary<string, string> s_Chinese = new Dictionary<string, string>();

        /// <summary>The current UI language; persisted in <see cref="GameSettings"/> (PlayerPrefs), raised as
        /// <see cref="LanguageChanged"/> on every change so visible UI retranslates at once.</summary>
        public static UiLanguage Language
        {
            get => s_InMemory ? s_MemoryLanguage : GameSettings.Language;
            set
            {
                if (Language == value) return;
                if (s_InMemory) s_MemoryLanguage = value;
                else GameSettings.Language = value;
                LanguageChanged?.Invoke();
            }
        }

        static bool s_InMemory;
        static UiLanguage s_MemoryLanguage;

        /// <summary>True while <see cref="UseInMemoryLanguage"/> holds the language.</summary>
        public static bool LanguageInMemory => s_InMemory;

        /// <summary>
        /// Tests (2026-11-29): from now on <see cref="Language"/> lives in memory only, starting at
        /// <paramref name="language"/>; PlayerPrefs (the player's own choice, shared by every Editor of this product)
        /// is neither read nor written until <see cref="ReleaseInMemoryLanguage"/>.
        /// </summary>
        public static void UseInMemoryLanguage(UiLanguage language)
        {
            UiLanguage before = Language;
            s_InMemory = true;
            s_MemoryLanguage = language;
            if (before != language) LanguageChanged?.Invoke();
        }

        /// <summary>Back to the persisted language.</summary>
        public static void ReleaseInMemoryLanguage()
        {
            if (!s_InMemory) return;
            UiLanguage before = s_MemoryLanguage;
            s_InMemory = false;
            if (before != Language) LanguageChanged?.Invoke();
        }

        /// <summary>Raised after <see cref="Language"/> changed; every visible view re-renders its copy.</summary>
        public static event Action LanguageChanged;

        /// <summary>Every key in the shipped table (frozen by an EditMode test against the JSON rows).</summary>
        public static IReadOnlyCollection<string> Keys => s_English.Keys;

        static UiText()
        {
            var table = Resources.Load<TextAsset>("UiStrings");
            if (table == null)
            {
                Debug.LogError("[UiText] Resources/UiStrings.json is missing; all copy resolves to '#key'.");
                return;
            }
            var parsed = JsonUtility.FromJson<Table>(table.text);
            if (parsed?.entries == null)
            {
                Debug.LogError("[UiText] Resources/UiStrings.json is not {\"entries\":[...]}; all copy resolves to '#key'.");
                return;
            }
            foreach (Entry entry in parsed.entries)
            {
                if (string.IsNullOrEmpty(entry.key) || s_English.ContainsKey(entry.key)) continue; // duplicates are a test failure
                s_English.Add(entry.key, entry.en);
                s_Chinese.Add(entry.key, entry.zh);
            }
        }

        /// <summary>Text for <paramref name="key"/> in the current <see cref="Language"/>.</summary>
        public static string Get(string key, params object[] args) => Get(Language, key, args);

        /// <summary>Text for <paramref name="key"/> in <paramref name="lang"/>; missing Chinese falls back to English;
        /// an unknown key becomes "#key" (visible in screenshots and tests). For tests and tooling.</summary>
        public static string Get(UiLanguage lang, string key, params object[] args)
        {
            string text = null;
            if (lang == UiLanguage.Chinese)
            {
                if (!s_Chinese.TryGetValue(key, out text) || string.IsNullOrEmpty(text))
                    s_English.TryGetValue(key, out text);
            }
            else
            {
                s_English.TryGetValue(key, out text);
            }
            if (text == null) return "#" + key;
            return args != null && args.Length > 0 ? string.Format(text, args) : text;
        }

        /// <summary>The key is in the shipped table (EditMode tests check every copy key against this).</summary>
        public static bool Has(string key) => s_English.ContainsKey(key);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => LanguageChanged = null;
    }
}
