using System;
using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Core
{
    /// <summary>
    /// One chapter of the level sequence (Chapters_Design contract §1): a titled, styled group of levels.
    /// An empty <see cref="Levels"/> list means the chapter is not published yet (the menu shows COMING SOON and
    /// the chapter is not playable). Instances are immutable; tests build expectations through
    /// <see cref="Chapters.Parse"/> or <see cref="Chapters.OverrideForTests"/>.
    /// </summary>
    public sealed class ChapterInfo
    {
        public ChapterInfo(string id, string titleKey, string subtitleKey, string style,
            IReadOnlyList<string> levels)
        {
            Id = id;
            TitleKey = titleKey;
            SubtitleKey = subtitleKey;
            Style = style;
            Levels = levels ?? Array.Empty<string>();
        }

        public string Id { get; }
        /// <summary>UiText key of the chapter name ("THE TUTORIAL").</summary>
        public string TitleKey { get; }
        /// <summary>UiText key of the chapter subtitle.</summary>
        public string SubtitleKey { get; }
        /// <summary>Level style name (resolved by the editor's LevelStyleResolver; the runtime only carries it).</summary>
        public string Style { get; }
        public IReadOnlyList<string> Levels { get; }
        /// <summary>False while the chapter lists no levels: not published, not enterable (contract §1).</summary>
        public bool IsPlayable => Levels.Count > 0;
    }

    /// <summary>
    /// Chapter table (Chapters_Design contract §1–2): <c>Resources/Chapters.json</c> at runtime, editable JSON in the
    /// editor. <see cref="All"/> is the file order. Everything here is data-only: a missing or invalid file logs an
    /// error and falls back to the shipped v0.2 six-level chapter, so a bad config can never keep the game from
    /// starting (contract §2). Tests replace the data with <see cref="OverrideForTests"/>; <see cref="Parse"/> and
    /// <see cref="ParseTable"/> are the pure entry points, throwing <see cref="FormatException"/> that names the
    /// offending chapter and key.
    /// </summary>
    public static class Chapters
    {
        /// <summary>The v0.2 levels, in order: the fallback chapter and the sanity floor for every chapter rule.</summary>
        static readonly string[] FallbackLevels =
        {
            "Level_01_Entry",
            "Level_02_Rotation",
            "Level_03_Connection",
            "Level_04_Gravity",
            "Level_05_Recursion",
            "Level_06_Outside",
        };

        [Serializable]
        class ChapterDto
        {
            public string id;
            public string titleKey;
            public string subtitleKey;
            public string style;
            public List<string> levels = new List<string>();
        }

        [Serializable]
        class TableDto
        {
            public List<ChapterDto> chapters = new List<ChapterDto>();
        }

        /// <summary>The known keys of a chapter object; anything else in the JSON is a FormatException.</summary>
        static readonly string[] ChapterKeys = { "id", "titleKey", "subtitleKey", "style", "levels" };

        static IReadOnlyList<ChapterInfo> s_All;
        static Dictionary<string, ChapterInfo> s_ById = new Dictionary<string, ChapterInfo>();
        static Dictionary<string, ChapterInfo> s_ByLevel = new Dictionary<string, ChapterInfo>();
        static int s_Version;

        /// <summary>Bumped on every (re)load; <see cref="LevelSequence"/> watches it to re-flatten its cache.</summary>
        internal static int Version => s_Version;

        static Chapters() => LoadFromResources();

        /// <summary>All chapters in file order, playable or not.</summary>
        public static IReadOnlyList<ChapterInfo> All => s_All;

        /// <summary>The chapter owning <paramref name="levelId"/>; null when the level is in no chapter.</summary>
        public static ChapterInfo Of(string levelId) =>
            levelId != null && s_ByLevel.TryGetValue(levelId, out ChapterInfo chapter) ? chapter : null;

        public static ChapterInfo ById(string id) =>
            id != null && s_ById.TryGetValue(id, out ChapterInfo chapter) ? chapter : null;

        /// <summary>The chapter's position in <see cref="All"/> + 1 (the "1" of a "1-03" level number).</summary>
        public static int NumberOf(ChapterInfo chapter)
        {
            if (chapter == null) return 0;
            for (int i = 0; i < s_All.Count; i++)
                if (ReferenceEquals(s_All[i], chapter) || s_All[i].Id == chapter.Id) return i + 1;
            return 0;
        }

        /// <summary>0-based position of <paramref name="levelId"/> inside its chapter; -1 outside every chapter.</summary>
        public static int IndexInChapter(string levelId)
        {
            ChapterInfo chapter = Of(levelId);
            if (chapter == null) return -1;
            for (int i = 0; i < chapter.Levels.Count; i++)
                if (chapter.Levels[i] == levelId) return i;
            return -1;
        }

        /// <summary>The level after <paramref name="levelId"/> inside its chapter; null at a chapter end.</summary>
        public static string NextLevelInChapter(string levelId)
        {
            ChapterInfo chapter = Of(levelId);
            int i = IndexInChapter(levelId);
            return chapter != null && i >= 0 && i + 1 < chapter.Levels.Count ? chapter.Levels[i + 1] : null;
        }

        /// <summary>The next published chapter after <paramref name="chapter"/> in file order; null when none remains.</summary>
        public static ChapterInfo NextChapter(ChapterInfo chapter)
        {
            if (chapter == null) return null;
            int start = NumberOf(chapter);
            if (start <= 0) return null;
            for (int i = start; i < s_All.Count; i++)
                if (s_All[i].IsPlayable) return s_All[i];
            return null;
        }

        /// <summary>
        /// Pure structural validation and parse (no external data): unique non-empty ids, every level in exactly one
        /// chapter, known keys only, non-empty title/subtitle/style. Throws <see cref="FormatException"/> naming the
        /// chapter and key. The editor's fuller checks (level files exist, style names, bilingual copy keys) live in
        /// <see cref="ParseTable"/>.
        /// </summary>
        public static Dictionary<string, ChapterInfo> Parse(string json) => ParseTable(json, null, null, null);

        /// <summary>
        /// <see cref="Parse"/> plus, for every non-null argument, the external table checks: chapter levels must exist
        /// in <paramref name="knownLevelIds"/>, styles must be in <paramref name="knownStyleNames"/> and both copy
        /// keys must be listed in <paramref name="knownCopyKeys"/> (bilingual non-emptiness is the caller's check).
        /// Keyed by chapter id; <see cref="All"/> order is preserved by the internal ordered parse.
        /// </summary>
        public static Dictionary<string, ChapterInfo> ParseTable(string json,
            IReadOnlyCollection<string> knownLevelIds,
            IReadOnlyCollection<string> knownStyleNames,
            IReadOnlyCollection<string> knownCopyKeys)
        {
            var list = ParseOrdered(json, knownLevelIds, knownStyleNames, knownCopyKeys);
            var byId = new Dictionary<string, ChapterInfo>();
            foreach (ChapterInfo chapter in list) byId[chapter.Id] = chapter;
            return byId;
        }

        static List<ChapterInfo> ParseOrdered(string json,
            IReadOnlyCollection<string> knownLevelIds,
            IReadOnlyCollection<string> knownStyleNames,
            IReadOnlyCollection<string> knownCopyKeys)
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new FormatException("Chapters: the JSON is empty.");
            TableDto table;
            try
            {
                table = JsonUtility.FromJson<TableDto>(json);
            }
            catch (Exception e)
            {
                throw new FormatException($"Chapters: not a JSON object ({e.Message}).");
            }
            if (table == null || table.chapters == null)
                throw new FormatException("Chapters: expected {{\"chapters\":[...]}}.");

            RejectUnknownKeys(json);

            var list = new List<ChapterInfo>();
            var levelOwner = new Dictionary<string, string>();
            var seenIds = new HashSet<string>();
            foreach (ChapterDto dto in table.chapters)
            {
                string at = ChapterName(dto);
                if (string.IsNullOrWhiteSpace(dto.id))
                    throw new FormatException($"Chapters: {at} 'id' is required and must be non-empty.");
                if (!seenIds.Add(dto.id))
                    throw new FormatException($"Chapters: chapter '{dto.id}' is listed twice (ids must be unique).");
                if (string.IsNullOrWhiteSpace(dto.titleKey))
                    throw new FormatException($"Chapters: chapter '{dto.id}' 'titleKey' is required.");
                if (string.IsNullOrWhiteSpace(dto.subtitleKey))
                    throw new FormatException($"Chapters: chapter '{dto.id}' 'subtitleKey' is required.");
                if (string.IsNullOrWhiteSpace(dto.style))
                    throw new FormatException($"Chapters: chapter '{dto.id}' 'style' is required.");
                if (knownCopyKeys != null && !Contains(knownCopyKeys, dto.titleKey))
                    throw new FormatException($"Chapters: chapter '{dto.id}' titleKey '{dto.titleKey}' is not in UiStrings.json.");
                if (knownCopyKeys != null && !Contains(knownCopyKeys, dto.subtitleKey))
                    throw new FormatException($"Chapters: chapter '{dto.id}' subtitleKey '{dto.subtitleKey}' is not in UiStrings.json.");
                if (knownStyleNames != null && !Contains(knownStyleNames, dto.style))
                    throw new FormatException($"Chapters: chapter '{dto.id}' style '{dto.style}' is not a known level style.");

                dto.levels ??= new List<string>();
                foreach (string levelId in dto.levels)
                {
                    if (string.IsNullOrWhiteSpace(levelId))
                        throw new FormatException($"Chapters: chapter '{dto.id}' lists an empty level id.");
                    if (knownLevelIds != null && !Contains(knownLevelIds, levelId))
                        throw new FormatException(
                            $"Chapters: chapter '{dto.id}' level '{levelId}' has no Data/Levels/{levelId}.json.");
                    if (levelOwner.TryGetValue(levelId, out string owner))
                        throw new FormatException(
                            $"Chapters: level '{levelId}' is in both '{owner}' and '{dto.id}' (a level belongs to one chapter).");
                    levelOwner[levelId] = dto.id;
                }

                var info = new ChapterInfo(dto.id, dto.titleKey, dto.subtitleKey, dto.style, dto.levels.ToArray());
                list.Add(info);
            }
            return list;
        }

        /// <summary>
        /// Test injection point (contract §8): replaces the chapter data parsed from <paramref name="json"/>; pass null
        /// (or empty) to restore the shipped Resources/Chapters.json. Throws <see cref="FormatException"/> on bad JSON
        /// so tests see the same errors as the editor validation.
        /// </summary>
        public static void OverrideForTests(string json)
        {
            if (string.IsNullOrEmpty(json)) LoadFromResources();
            else Apply(ParseOrdered(json, null, null, null));
        }

        static void LoadFromResources()
        {
            var asset = Resources.Load<TextAsset>("Chapters");
            if (asset == null)
            {
                Debug.LogError("[Chapters] Resources/Chapters.json is missing; falling back to the v0.2 six levels.");
                Apply(FallbackChapter());
                return;
            }
            try
            {
                Apply(ParseOrdered(asset.text, null, null, null));
                bool anyPlayable = false;
                foreach (ChapterInfo chapter in s_All)
                    if (chapter.IsPlayable) { anyPlayable = true; break; }
                if (!anyPlayable)
                {
                    Debug.LogError("[Chapters] Chapters.json declares no playable chapter; falling back to the v0.2 six levels.");
                    Apply(FallbackChapter());
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[Chapters] {e.Message} Falling back to the v0.2 six levels.");
                Apply(FallbackChapter());
            }
        }

        static void Apply(IReadOnlyList<ChapterInfo> chapters)
        {
            s_All = chapters;
            s_ById = new Dictionary<string, ChapterInfo>();
            s_ByLevel = new Dictionary<string, ChapterInfo>();
            foreach (ChapterInfo chapter in chapters)
            {
                s_ById[chapter.Id] = chapter;
                foreach (string levelId in chapter.Levels)
                    s_ByLevel[levelId] = chapter;
            }
            s_Version++;
        }

        static IReadOnlyList<ChapterInfo> FallbackChapter() => new[]
        {
            new ChapterInfo("ch1", "chapter.ch1.title", "chapter.ch1.subtitle", "Art_v2", (string[])FallbackLevels.Clone()),
        };

        static bool Contains(IReadOnlyCollection<string> set, string value)
        {
            if (set is ICollection<string> generic) return generic.Contains(value);
            foreach (string item in set)
                if (item == value) return true;
            return false;
        }

        static string ChapterName(ChapterDto dto) =>
            string.IsNullOrWhiteSpace(dto.id) ? "a chapter without an id" : $"chapter '{dto.id}'";

        /// <summary>"chapter 'ch1'" when the i-th chapter object has a readable id, otherwise "chapter #n".</summary>
        static string ChapterLabel(string json, int index)
        {
            var ids = System.Text.RegularExpressions.Regex.Matches(json, "\"id\"\\s*:\\s*\"([^\"]*)\"");
            return index < ids.Count && ids[index].Groups[1].Value.Length > 0
                ? $"chapter '{ids[index].Groups[1].Value}' (#{index + 1})"
                : $"chapter #{index + 1}";
        }

        // JsonUtility silently ignores unknown keys; the contract wants them reported. Chapters.json is a flat
        // object inside a flat object, so a small string-aware walker is enough to collect every key and reject
        // anything outside the schema.
        static void RejectUnknownKeys(string json)
        {
            var keys = JsonObjectKeys.TopLevelKeys(json);
            foreach (string key in keys.Top)
                if (key != "chapters")
                    throw new FormatException($"Chapters: unknown key '{key}' in the root object.");
            for (int i = 0; i < keys.Chapters.Count; i++)
                foreach (string key in keys.Chapters[i])
                    if (System.Array.IndexOf(ChapterKeys, key) < 0)
                        throw new FormatException(
                            $"Chapters: {ChapterLabel(json, i)} has unknown key '{key}' (expected only: {string.Join(", ", ChapterKeys)}).");
        }

        /// <summary>Minimal JSON walker: the root object's keys and one key list per array element of "chapters".</summary>
        static class JsonObjectKeys
        {
            public struct Result
            {
                public List<string> Top;
                public List<List<string>> Chapters;
            }

            public static Result TopLevelKeys(string json)
            {
                var result = new Result { Top = new List<string>(), Chapters = new List<List<string>>() };
                int i = SkipWs(json, 0);
                Expect(json, ref i, '{');
                if (Peek(json, i) == '}') return result;
                while (true)
                {
                    string key = ReadString(json, ref i);
                    result.Top.Add(key);
                    i = SkipWs(json, i);
                    Expect(json, ref i, ':');
                    i = SkipWs(json, i);
                    if (key == "chapters" && Peek(json, i) == '[')
                    {
                        i++;
                        while (Peek(json, i) != ']')
                        {
                            result.Chapters.Add(ReadObjectKeys(json, ref i));
                            i = SkipWs(json, i);
                            if (Peek(json, i) == ',') i++;
                        }
                        Expect(json, ref i, ']');
                    }
                    else
                    {
                        i = SkipValue(json, i);
                    }
                    i = SkipWs(json, i);
                    if (Peek(json, i) == ',') { i++; continue; }
                    break;
                }
                Expect(json, ref i, '}');
                return result;
            }

            static List<string> ReadObjectKeys(string json, ref int i)
            {
                var keys = new List<string>();
                i = SkipWs(json, i);
                Expect(json, ref i, '{');
                if (Peek(json, i) == '}') return keys;
                while (true)
                {
                    keys.Add(ReadString(json, ref i));
                    i = SkipWs(json, i);
                    Expect(json, ref i, ':');
                    i = SkipWs(json, i);
                    i = SkipValue(json, i);
                    i = SkipWs(json, i);
                    if (Peek(json, i) == ',') { i++; continue; }
                    break;
                }
                Expect(json, ref i, '}');
                return keys;
            }

            static int SkipValue(string json, int i)
            {
                i = SkipWs(json, i);
                char c = json[i];
                if (c == '"') { ReadString(json, ref i); return i; }
                if (c == '{') { i = SkipBalanced(json, i, '{', '}'); return i; }
                if (c == '[') { i = SkipBalanced(json, i, '[', ']'); return i; }
                while (i < json.Length && ",}]".IndexOf(json[i]) < 0) i++; // number / true / false / null
                return i;
            }

            static int SkipBalanced(string json, int i, char open, char close)
            {
                int depth = 0;
                while (i < json.Length)
                {
                    char c = json[i];
                    if (c == '"') { ReadString(json, ref i); continue; }
                    if (c == open) depth++;
                    else if (c == close && --depth == 0) return i + 1;
                    i++;
                }
                throw new FormatException("Chapters: unbalanced JSON brackets.");
            }

            static string ReadString(string json, ref int i)
            {
                i = SkipWs(json, i);
                Expect(json, ref i, '"');
                var sb = new System.Text.StringBuilder();
                while (i < json.Length)
                {
                    char c = json[i++];
                    if (c == '"') return sb.ToString();
                    if (c == '\\' && i < json.Length)
                    {
                        char e = json[i++];
                        sb.Append(e == 'n' ? '\n' : e == 't' ? '\t' : e == 'u' && i + 4 <= json.Length
                            ? (char)Convert.ToInt32(json.Substring(i, 4), 16) : e);
                        if (e == 'u') i += 4;
                    }
                    else sb.Append(c);
                }
                throw new FormatException("Chapters: unterminated JSON string.");
            }

            static void Expect(string json, ref int i, char c)
            {
                i = SkipWs(json, i);
                if (i >= json.Length || json[i] != c)
                    throw new FormatException($"Chapters: expected '{c}' at offset {i}.");
                i++;
            }

            static char Peek(string json, int i) => i < json.Length ? json[i] : '\0';

            static int SkipWs(string json, int i)
            {
                while (i < json.Length && " \t\r\n".IndexOf(json[i]) >= 0) i++;
                return i;
            }
        }

        // Domain reload may be off in the Editor.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => LoadFromResources();
    }
}
