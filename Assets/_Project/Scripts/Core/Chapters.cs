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
            : this(id, titleKey, subtitleKey, style, levels, null, null, 0, null)
        {
        }

        /// <summary>Structure-aware constructor (Chapters_V2_Design §1–2); a null <paramref name="finale"/> means no structure.</summary>
        public ChapterInfo(string id, string titleKey, string subtitleKey, string style,
            IReadOnlyList<string> levels,
            IReadOnlyList<string> teaching, IReadOnlyList<WingInfo> wings, int wingsRequired, string finale)
            : this(id, titleKey, subtitleKey, style, levels, teaching, wings,
                string.IsNullOrEmpty(finale) ? Array.Empty<string>() : new[] { finale }, wingsRequired)
        {
        }

        internal ChapterInfo(string id, string titleKey, string subtitleKey, string style,
            IReadOnlyList<string> levels, IReadOnlyList<string> teaching, IReadOnlyList<WingInfo> wings,
            IReadOnlyList<string> finaleLevels, int wingsRequired)
        {
            Id = id;
            TitleKey = titleKey;
            SubtitleKey = subtitleKey;
            Style = style;
            Levels = levels ?? Array.Empty<string>();
            Teaching = teaching ?? Array.Empty<string>();
            Wings = wings ?? Array.Empty<WingInfo>();
            WingsRequired = wingsRequired;
            FinaleLevels = finaleLevels ?? Array.Empty<string>();
            if (HasStructure)
            {
                var flattened = new List<string>(Teaching);
                foreach (WingInfo wing in Wings) flattened.AddRange(wing.Levels);
                flattened.AddRange(FinaleLevels);
                Levels = flattened.ToArray();
            }
        }

        public string Id { get; }
        /// <summary>UiText key of the chapter name ("THE TUTORIAL").</summary>
        public string TitleKey { get; }
        /// <summary>UiText key of the chapter subtitle.</summary>
        public string SubtitleKey { get; }
        /// <summary>Level style name (resolved by the editor's LevelStyleResolver; the runtime only carries it).</summary>
        public string Style { get; }
        /// <summary>Every level of the chapter, flattened: teaching, then each wing in declaration order, then the finale.</summary>
        public IReadOnlyList<string> Levels { get; }
        /// <summary>False while the chapter lists no levels: not published, not enterable (contract §1).</summary>
        public bool IsPlayable => Levels.Count > 0;

        // ---- chapter structure v2 (Chapters_V2_Design §1): teaching → parallel wings → finale ----
        /// <summary>True when the chapter declares a <c>structure</c> block (teaching / wings / finale).</summary>
        public bool HasStructure => FinaleLevels.Count > 0;
        /// <summary>The linear teaching levels; empty without structure.</summary>
        public IReadOnlyList<string> Teaching { get; }
        /// <summary>The parallel wings; empty without structure (or when none are declared yet).</summary>
        public IReadOnlyList<WingInfo> Wings { get; }
        /// <summary>How many wings must be completed to unlock the finale (0 = straight after teaching).</summary>
        public int WingsRequired { get; }
        /// <summary>The ordered finale sequence; empty without structure.</summary>
        public IReadOnlyList<string> FinaleLevels { get; }
        /// <summary>The finale entry point (its first level); null without structure.</summary>
        public string Finale => HasStructure ? FinaleLevels[0] : null;
        /// <summary>The level that completes the chapter; null without structure.</summary>
        public string LastFinale => HasStructure ? FinaleLevels[FinaleLevels.Count - 1] : null;

        public bool IsFinaleLevel(string levelId)
        {
            foreach (string finale in FinaleLevels)
                if (finale == levelId) return true;
            return false;
        }
    }

    /// <summary>The role a level plays inside its chapter (Chapters_V2_Design §2). Chapters without a structure
    /// treat every level as <see cref="Teaching"/>; their last level is never a <see cref="Finale"/>.</summary>
    public enum LevelRole
    {
        Teaching,
        Wing,
        Finale,
    }

    /// <summary>
    /// One wing of a structured chapter (Chapters_V2_Design §1): a named, lettered sequence of challenge levels that
    /// unlocks once the teaching is done. The letter drives the display number ("1-B2").
    /// </summary>
    public sealed class WingInfo
    {
        public WingInfo(string id, string letter, string titleKey, string subtitleKey, IReadOnlyList<string> levels)
        {
            Id = id;
            Letter = letter;
            TitleKey = titleKey;
            SubtitleKey = subtitleKey;
            Levels = levels ?? Array.Empty<string>();
        }

        public string Id { get; }
        /// <summary>"A" / "B" / "C": unique inside the chapter, part of the wing levels' display number.</summary>
        public string Letter { get; }
        /// <summary>UiText key of the wing name.</summary>
        public string TitleKey { get; }
        /// <summary>UiText key of the wing subtitle.</summary>
        public string SubtitleKey { get; }
        /// <summary>The wing's levels in linear order.</summary>
        public IReadOnlyList<string> Levels { get; }
    }

    /// <summary>
    /// Chapter table (Chapters_Design contract §1–2, structure per Chapters_V2_Design §1–3):
    /// <c>Resources/Chapters.json</c> at runtime, editable JSON in the editor. <see cref="All"/> is the file order.
    /// Everything here is data-only: a missing or invalid file logs an error and falls back to the shipped v0.2
    /// six-level chapter, so a bad config can never keep the game from starting (contract §2). Tests replace the
    /// data with <see cref="OverrideForTests"/>; <see cref="Parse"/> and <see cref="ParseTable"/> are the pure entry
    /// points, throwing <see cref="FormatException"/> that names the offending chapter and key.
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
        class WingDto
        {
            public string id;
            public string letter;
            public string titleKey;
            public string subtitleKey;
            public List<string> levels = new List<string>();
        }

        [Serializable]
        class StructureDto
        {
            public List<string> teaching = new List<string>();
            public List<WingDto> wings = new List<WingDto>();
            public int wingsRequired;
            // The JSON walker reads the string-or-array finale field; JsonUtility cannot represent that union.
        }

        [Serializable]
        class ChapterDto
        {
            public string id;
            public string titleKey;
            public string subtitleKey;
            public string style;
            public List<string> levels = new List<string>();
            public StructureDto structure;
        }

        [Serializable]
        class TableDto
        {
            public List<ChapterDto> chapters = new List<ChapterDto>();
        }

        /// <summary>The known keys of a chapter object; anything else in the JSON is a FormatException.</summary>
        static readonly string[] ChapterKeys = { "id", "titleKey", "subtitleKey", "style", "levels", "structure" };
        /// <summary>The known keys of a chapter's structure object (Chapters_V2_Design §1).</summary>
        static readonly string[] StructureKeys = { "teaching", "wings", "wingsRequired", "finale" };
        /// <summary>The known keys of a wing object.</summary>
        static readonly string[] WingKeys = { "id", "letter", "titleKey", "subtitleKey", "levels" };
        /// <summary>The letters a wing may use; unique per chapter, they form the display number ("1-B2").</summary>
        static readonly string[] WingLetters = { "A", "B", "C" };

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

        /// <summary>
        /// The number in the chapter's id ("ch3" -> 3; 0 when the id has none). Ids are stable while positions shift
        /// (chapters 1 + 2 merged on 2026-12-02, so "ch3" is now shown as chapter 2): per-chapter looks (accent colour,
        /// menu backdrop, outro framing, lower thirds) key on this; displayed numbers use <see cref="NumberOf"/>.
        /// </summary>
        public static int LookNumberOf(ChapterInfo chapter) =>
            chapter?.Id == "chSanctuary" ? 7 :
            chapter != null && chapter.Id != null && chapter.Id.StartsWith("ch")
            && int.TryParse(chapter.Id.Substring(2), out int n) ? n : 0;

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

        // ---- chapter structure v2 (Chapters_V2_Design §2–3) ----

        /// <summary>
        /// The role <paramref name="levelId"/> plays in its chapter. Chapters without a structure report
        /// <see cref="LevelRole.Teaching"/> for every level; their last level is not a <see cref="LevelRole.Finale"/>.
        /// </summary>
        public static LevelRole RoleOf(string levelId)
        {
            ChapterInfo chapter = Of(levelId);
            if (chapter == null || !chapter.HasStructure) return LevelRole.Teaching;
            if (chapter.IsFinaleLevel(levelId)) return LevelRole.Finale;
            return WingOf(levelId) != null ? LevelRole.Wing : LevelRole.Teaching;
        }

        /// <summary>The wing owning <paramref name="levelId"/>; null when the level is in no wing (or no structure).</summary>
        public static WingInfo WingOf(string levelId)
        {
            ChapterInfo chapter = Of(levelId);
            if (chapter == null) return null;
            foreach (WingInfo wing in chapter.Wings)
                if (IndexIn(wing.Levels, levelId) >= 0) return wing;
            return null;
        }

        /// <summary>
        /// The v2 "next level" (Chapters_V2_Design §2): teaching runs linearly and hands the teaching end to the wing
        /// select screen (null when wings exist, the finale when none do); wings run linearly and a wing end is null;
        /// finale levels run linearly, ending at null. Chapters without a structure keep the v1 in-chapter next.
        /// </summary>
        public static string NextLevel(string levelId)
        {
            ChapterInfo chapter = Of(levelId);
            if (chapter == null) return null;
            if (!chapter.HasStructure) return NextLevelInChapter(levelId);
            if (chapter.IsFinaleLevel(levelId)) return NextLevelInChapter(levelId);
            int teaching = IndexIn(chapter.Teaching, levelId);
            if (teaching >= 0)
                return teaching + 1 < chapter.Teaching.Count ? chapter.Teaching[teaching + 1]
                    : chapter.Wings.Count > 0 ? null : chapter.Finale;
            WingInfo wing = WingOf(levelId);
            if (wing == null) return null;
            int i = IndexIn(wing.Levels, levelId);
            return i >= 0 && i + 1 < wing.Levels.Count ? wing.Levels[i + 1] : null;
        }

        /// <summary>
        /// True when completing <paramref name="levelId"/> leads to the wing select screen: the chapter has wings and
        /// the level is the last teaching level or the last level of a wing (Chapters_V2_Design §2).
        /// </summary>
        public static bool NeedsWingSelect(string levelId)
        {
            ChapterInfo chapter = Of(levelId);
            if (chapter == null || !chapter.HasStructure || chapter.Wings.Count == 0) return false;
            if (chapter.Teaching.Count > 0 && chapter.Teaching[chapter.Teaching.Count - 1] == levelId) return true;
            WingInfo wing = WingOf(levelId);
            return wing != null && wing.Levels.Count > 0 && wing.Levels[wing.Levels.Count - 1] == levelId;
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
        /// chapter, known keys only (including the v2 <c>structure</c> block), non-empty title/subtitle/style, and the
        /// full structure consistency rules of Chapters_V2_Design §1. Throws <see cref="FormatException"/> naming the
        /// chapter and key. The editor's fuller checks (level files exist, style names, bilingual copy keys) live in
        /// <see cref="ParseTable"/>.
        /// </summary>
        public static Dictionary<string, ChapterInfo> Parse(string json) => ParseTable(json, null, null, null);

        /// <summary>
        /// <see cref="Parse"/> plus, for every non-null argument, the external table checks: chapter levels must exist
        /// in <paramref name="knownLevelIds"/>, styles must be in <paramref name="knownStyleNames"/> and both copy
        /// keys (chapter and wing title/subtitle) must be listed in <paramref name="knownCopyKeys"/> (bilingual
        /// non-emptiness is the caller's check). Keyed by chapter id; <see cref="All"/> order is preserved by the
        /// internal ordered parse.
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

            var keys = RejectUnknownKeys(json);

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
                    if (levelOwner.TryGetValue(levelId, out string owner))
                        throw new FormatException(
                            $"Chapters: level '{levelId}' is in both '{owner}' and '{dto.id}' (a level belongs to one chapter).");
                    levelOwner[levelId] = dto.id;
                }

                // Structure consistency (levels vs teaching/wings/finale) is checked before the on-disk level
                // lookup, so a level missing from the structure is reported as the structure error it is
                // (naming 'levels' and the level), not as a missing Data/Levels file.
                keys.Structures.TryGetValue(list.Count, out JsonObjectKeys.StructureKeys structureKeys);
                StructureParts structure = ValidateStructure(dto, knownCopyKeys, structureKeys?.FinaleJson);
                if (knownLevelIds != null)
                    foreach (string levelId in dto.levels)
                        if (!Contains(knownLevelIds, levelId))
                            throw new FormatException(
                                $"Chapters: chapter '{dto.id}' level '{levelId}' has no Data/Levels/{levelId}.json.");
                var info = new ChapterInfo(dto.id, dto.titleKey, dto.subtitleKey, dto.style, dto.levels.ToArray(),
                    structure.Teaching, structure.Wings, structure.FinaleLevels, structure.WingsRequired);
                list.Add(info);
            }
            return list;
        }

        sealed class StructureParts
        {
            public string[] Teaching = Array.Empty<string>();
            public WingInfo[] Wings = Array.Empty<WingInfo>();
            public int WingsRequired;
            public string[] FinaleLevels = Array.Empty<string>();
        }

        /// <summary>
        /// The v2 structure rules (Chapters_V2_Design §1), every error naming the chapter and the wing id / key:
        /// disjoint teaching / wings / finale covering exactly <c>levels</c>, unique non-empty wing ids and letters
        /// ("A"/"B"/"C"), at least one level per wing, <c>wingsRequired</c> within 0..wings.Count, teaching required
        /// when wings exist, and the finale inside <c>levels</c> but in no other part.
        /// </summary>
        static StructureParts ValidateStructure(ChapterDto dto, IReadOnlyCollection<string> knownCopyKeys, string finaleJson)
        {
            var parts = new StructureParts();
            StructureDto s = dto.structure;
            if (s == null) return parts;

            s.teaching ??= new List<string>();
            s.wings ??= new List<WingDto>();
            // JsonUtility instantiates an all-default StructureDto even for chapters without a "structure" key, so
            // "no structure" arrives looking like an empty one; only a block that actually declares something counts.
            if (s.teaching.Count == 0 && s.wings.Count == 0 && s.wingsRequired == 0 && finaleJson == null)
                return parts;
            parts.FinaleLevels = JsonObjectKeys.ReadFinale(finaleJson, dto.id);
            parts.WingsRequired = s.wingsRequired;

            var structureLevels = new HashSet<string>();
            // levelId -> owning place ("teaching" or a wing id), so a clash can name both places in the error.
            var ownerByLevel = new Dictionary<string, string>();

            foreach (string levelId in s.teaching)
            {
                if (string.IsNullOrWhiteSpace(levelId))
                    throw new FormatException($"Chapters: chapter '{dto.id}' structure 'teaching' lists an empty level id.");
                if (!structureLevels.Add(levelId))
                    throw new FormatException(
                        $"Chapters: chapter '{dto.id}' structure 'teaching' level '{levelId}' is listed twice.");
                ownerByLevel[levelId] = "teaching";
            }
            foreach (string levelId in s.teaching)
                if (!Contains(dto.levels, levelId))
                    throw new FormatException(
                        $"Chapters: chapter '{dto.id}' structure 'teaching' level '{levelId}' is not in the chapter's 'levels'.");

            var wingIds = new HashSet<string>();
            var letters = new HashSet<string>();
            var wings = new List<WingInfo>();
            foreach (WingDto wing in s.wings)
            {
                string at = string.IsNullOrWhiteSpace(wing.id) ? "a wing without an id" : $"wing '{wing.id}'";
                if (string.IsNullOrWhiteSpace(wing.id))
                    throw new FormatException($"Chapters: chapter '{dto.id}' has a wing with an empty 'id'.");
                if (!wingIds.Add(wing.id))
                    throw new FormatException($"Chapters: chapter '{dto.id}' wing '{wing.id}' is listed twice (ids must be unique).");
                if (string.IsNullOrWhiteSpace(wing.letter))
                    throw new FormatException($"Chapters: chapter '{dto.id}' {at} 'letter' is required (A, B or C).");
                if (Array.IndexOf(WingLetters, wing.letter) < 0)
                    throw new FormatException(
                        $"Chapters: chapter '{dto.id}' {at} letter '{wing.letter}' is not one of {string.Join("/", WingLetters)}.");
                if (!letters.Add(wing.letter))
                    throw new FormatException($"Chapters: chapter '{dto.id}' {at} letter '{wing.letter}' is used twice (letters must be unique).");
                if (string.IsNullOrWhiteSpace(wing.titleKey))
                    throw new FormatException($"Chapters: chapter '{dto.id}' {at} 'titleKey' is required.");
                if (string.IsNullOrWhiteSpace(wing.subtitleKey))
                    throw new FormatException($"Chapters: chapter '{dto.id}' {at} 'subtitleKey' is required.");
                if (knownCopyKeys != null && !Contains(knownCopyKeys, wing.titleKey))
                    throw new FormatException($"Chapters: chapter '{dto.id}' {at} titleKey '{wing.titleKey}' is not in UiStrings.json.");
                if (knownCopyKeys != null && !Contains(knownCopyKeys, wing.subtitleKey))
                    throw new FormatException($"Chapters: chapter '{dto.id}' {at} subtitleKey '{wing.subtitleKey}' is not in UiStrings.json.");

                wing.levels ??= new List<string>();
                if (wing.levels.Count == 0)
                    throw new FormatException($"Chapters: chapter '{dto.id}' {at} must list at least one level.");
                foreach (string levelId in wing.levels)
                {
                    if (string.IsNullOrWhiteSpace(levelId))
                        throw new FormatException($"Chapters: chapter '{dto.id}' {at} lists an empty level id.");
                    if (ownerByLevel.TryGetValue(levelId, out string owner))
                    {
                        if (owner == wing.id)
                            throw new FormatException(
                                $"Chapters: chapter '{dto.id}' {at} level '{levelId}' is listed twice.");
                        string where = owner == "teaching" ? "'teaching'" : $"wing '{owner}'";
                        throw new FormatException(
                            $"Chapters: chapter '{dto.id}' {at} level '{levelId}' is also in {where} (a level belongs to one place).");
                    }
                    ownerByLevel[levelId] = wing.id;
                    structureLevels.Add(levelId);
                    if (!Contains(dto.levels, levelId))
                        throw new FormatException(
                            $"Chapters: chapter '{dto.id}' {at} level '{levelId}' is not in the chapter's 'levels'.");
                }
                wings.Add(new WingInfo(wing.id, wing.letter, wing.titleKey, wing.subtitleKey, wing.levels.ToArray()));
            }

            if (s.wingsRequired < 0 || s.wingsRequired > s.wings.Count)
                throw new FormatException(
                    $"Chapters: chapter '{dto.id}' 'wingsRequired' is {s.wingsRequired} but must be between 0 and the number of wings ({s.wings.Count}).");
            if (s.wings.Count > 0 && s.teaching.Count == 0)
                throw new FormatException($"Chapters: chapter '{dto.id}' has wings, so structure 'teaching' needs at least one level.");
            foreach (string finale in parts.FinaleLevels)
            {
                if (!Contains(dto.levels, finale))
                    throw new FormatException($"Chapters: chapter '{dto.id}' structure finale '{finale}' is not in the chapter's 'levels'.");
                if (s.teaching.Contains(finale))
                    throw new FormatException($"Chapters: chapter '{dto.id}' structure finale '{finale}' is also in 'teaching'.");
                foreach (WingDto wing in s.wings)
                    if (wing.levels.Contains(finale))
                        throw new FormatException($"Chapters: chapter '{dto.id}' structure finale '{finale}' is also in wing '{wing.id}'.");
                if (!structureLevels.Add(finale))
                    throw new FormatException($"Chapters: chapter '{dto.id}' structure finale '{finale}' is listed twice.");
            }

            foreach (string levelId in dto.levels)
                if (!structureLevels.Contains(levelId))
                    throw new FormatException(
                        $"Chapters: chapter '{dto.id}' level '{levelId}' is in 'levels' but not in the structure (teaching, wings or finale).");

            parts.Teaching = s.teaching.ToArray();
            parts.Wings = wings.ToArray();
            return parts;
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

        static int IndexIn(IReadOnlyList<string> list, string value)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] == value) return i;
            return -1;
        }

        static string ChapterName(ChapterDto dto) =>
            string.IsNullOrWhiteSpace(dto.id) ? "a chapter without an id" : $"chapter '{dto.id}'";

        /// <summary>"chapter 'ch1'" when the i-th chapter object has a readable id, otherwise "chapter #n".</summary>
        static string ChapterLabel(IReadOnlyList<string> chapterIds, int index) =>
            index < chapterIds.Count && chapterIds[index].Length > 0
                ? $"chapter '{chapterIds[index]}' (#{index + 1})"
                : $"chapter #{index + 1}";

        /// <summary>"wing 'w_b'" when the w-th wing object has a readable id, otherwise "wing #n".</summary>
        static string WingLabel(IReadOnlyList<string> wingIds, int index) =>
            index < wingIds.Count && wingIds[index].Length > 0
                ? $"wing '{wingIds[index]}'"
                : $"wing #{index + 1}";

        // JsonUtility silently ignores unknown keys; the contract wants them reported. Chapters.json is a flat
        // object with per-chapter objects and one nested structure (teaching/wings/finale), so a small string-aware
        // walker collects every key and rejects anything outside the schema.
        static JsonObjectKeys.Result RejectUnknownKeys(string json)
        {
            var keys = JsonObjectKeys.TopLevelKeys(json);
            foreach (string key in keys.Top)
                if (key != "chapters")
                    throw new FormatException($"Chapters: unknown key '{key}' in the root object.");
            for (int i = 0; i < keys.Chapters.Count; i++)
            {
                foreach (string key in keys.Chapters[i])
                    if (System.Array.IndexOf(ChapterKeys, key) < 0)
                        throw new FormatException(
                            $"Chapters: {ChapterLabel(keys.ChapterIds, i)} has unknown key '{key}' (expected only: {string.Join(", ", ChapterKeys)}).");
                if (keys.Structures.TryGetValue(i, out JsonObjectKeys.StructureKeys structure))
                {
                    foreach (string key in structure.Structure)
                        if (System.Array.IndexOf(StructureKeys, key) < 0)
                            throw new FormatException(
                                $"Chapters: {ChapterLabel(keys.ChapterIds, i)} structure has unknown key '{key}' (expected only: {string.Join(", ", StructureKeys)}).");
                    for (int w = 0; w < structure.Wings.Count; w++)
                        foreach (string key in structure.Wings[w])
                            if (System.Array.IndexOf(WingKeys, key) < 0)
                                throw new FormatException(
                                    $"Chapters: {ChapterLabel(keys.ChapterIds, i)} structure {WingLabel(structure.WingIds, w)} " +
                                    $"has unknown key '{key}' (expected only: {string.Join(", ", WingKeys)}).");
                }
            }
            return keys;
        }

        /// <summary>Minimal JSON walker: the root object's keys, one key list per chapter, and the keys of each
        /// chapter's structure object and its wing objects.</summary>
        static class JsonObjectKeys
        {
            public struct Result
            {
                public List<string> Top;
                public List<List<string>> Chapters;
                public List<string> ChapterIds;
                public Dictionary<int, StructureKeys> Structures;
            }

            public class StructureKeys
            {
                public List<string> Structure = new List<string>();
                public List<List<string>> Wings = new List<List<string>>();
                public List<string> WingIds = new List<string>();
                public string FinaleJson;
            }

            public static string[] ReadFinale(string json, string chapterId)
            {
                try
                {
                    if (json == null) throw new FormatException("is required once 'structure' is used.");
                    int i = SkipWs(json, 0);
                    var levels = new List<string>();
                    if (Peek(json, i) == '"') levels.Add(ReadString(json, ref i));
                    else
                    {
                        Expect(json, ref i, '[');
                        i = SkipWs(json, i);
                        if (Peek(json, i) != ']')
                            while (true)
                            {
                                levels.Add(ReadString(json, ref i));
                                i = SkipWs(json, i);
                                if (Peek(json, i) != ',') break;
                                i++;
                            }
                        Expect(json, ref i, ']');
                    }
                    if (levels.Count < 1 || levels.Count > 4)
                        throw new FormatException("must contain 1..4 level ids.");
                    foreach (string level in levels)
                        if (string.IsNullOrWhiteSpace(level)) throw new FormatException("lists an empty level id.");
                    return levels.ToArray();
                }
                catch (FormatException e)
                {
                    throw new FormatException($"Chapters: chapter '{chapterId}' structure 'finale' {e.Message}");
                }
            }

            public static Result TopLevelKeys(string json)
            {
                var result = new Result
                {
                    Top = new List<string>(),
                    Chapters = new List<List<string>>(),
                    ChapterIds = new List<string>(),
                    Structures = new Dictionary<int, StructureKeys>(),
                };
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
                        int index = 0;
                        i++;
                        while (Peek(json, i) != ']')
                        {
                            var capture = new StructureKeys();
                            result.Chapters.Add(ReadObjectKeys(json, ref i, capture, ref result.Structures, index,
                                result.ChapterIds, null));
                            index++;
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

            static List<string> ReadObjectKeys(string json, ref int i,
                StructureKeys capture, ref Dictionary<int, StructureKeys> structures, int chapterIndex,
                List<string> chapterIds, List<string> wingIds)
            {
                var keys = new List<string>();
                i = SkipWs(json, i);
                Expect(json, ref i, '{');
                if (Peek(json, i) == '}') return keys;
                while (true)
                {
                    string key = ReadString(json, ref i);
                    keys.Add(key);
                    i = SkipWs(json, i);
                    Expect(json, ref i, ':');
                    i = SkipWs(json, i);
                    if (key == "structure" && capture != null && Peek(json, i) == '{')
                    {
                        ReadStructureKeys(json, ref i, capture);
                        structures[chapterIndex] = capture;
                    }
                    else if (key == "id" && Peek(json, i) == '"' && (chapterIds != null || wingIds != null))
                    {
                        string id = ReadString(json, ref i);
                        if (chapterIds != null) chapterIds.Add(id);
                        else wingIds.Add(id);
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
                return keys;
            }

            static void ReadStructureKeys(string json, ref int i, StructureKeys capture)
            {
                Expect(json, ref i, '{');
                if (Peek(json, i) == '}') { i++; return; }
                while (true)
                {
                    string key = ReadString(json, ref i);
                    capture.Structure.Add(key);
                    i = SkipWs(json, i);
                    Expect(json, ref i, ':');
                    i = SkipWs(json, i);
                    if (key == "wings" && Peek(json, i) == '[')
                    {
                        i++;
                        while (Peek(json, i) != ']')
                        {
                            int before = capture.WingIds.Count;
                            capture.Wings.Add(ReadObjectKeys(json, ref i, null, ref s_DummyStructures, -1, null,
                                capture.WingIds));
                            if (capture.WingIds.Count == before) capture.WingIds.Add("");
                            i = SkipWs(json, i);
                            if (Peek(json, i) == ',') i++;
                        }
                        Expect(json, ref i, ']');
                    }
                    else if (key == "finale")
                    {
                        int start = i;
                        i = SkipValue(json, i);
                        capture.FinaleJson = json.Substring(start, i - start);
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
            }

            // ReadObjectKeys with no capture target still wants a structures dictionary to (not) write into.
            static Dictionary<int, StructureKeys> s_DummyStructures = new Dictionary<int, StructureKeys>();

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
