using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace NullSpace.Core
{
    /// <summary>
    /// Saved progress (GDD 7.11, SYS-01; chapters per Chapters_Design §3): which sequence levels were reached and
    /// completed, which chapters are completed, the level Continue opens, and best times. A small JSON file in
    /// <see cref="Application.persistentDataPath"/>, written atomically (temp file + move) every time something
    /// changes, so quitting at any moment keeps the last state.
    /// The Editor uses its own file, so play-testing in the Editor never touches a build's save;
    /// tests and <c>-autoplay</c> point <see cref="FilePathOverride"/> somewhere else.
    /// The format is additive-only: v1 files (no <c>chaptersCompleted</c>) load untouched and derive chapter
    /// completion from their completed levels / legacy <c>gameCompleted</c> flag; a v2 file read by old code simply
    /// ignores the new field. <see cref="GameCompleted"/> is derived: every published (playable) chapter completed.
    /// </summary>
    public sealed class GameProgress
    {
        public const string FileName = "progress.json";
        public const string EditorFileName = "progress-editor.json";
        public const int Version = 1;

        [Serializable]
        public class LevelRecord
        {
            public string levelId;
            public bool completed;
            public int completions;
            /// <summary>Best completion time in seconds (time since the level started or was last reset); 0 = none.</summary>
            public float bestSeconds;
            /// <summary>Fewest rotations + connects + folds + cuts; -1 = no recorded move count.</summary>
            public int bestMoves = -1;
        }

        [Serializable]
        class Data
        {
            public int version = Version;
            public bool separateSanctuary;
            /// <summary>The level Continue opens: the last one started or the next one after a completion.</summary>
            public string currentLevel;
            /// <summary>Legacy "the ending has played" flag; kept in sync so old builds reading this file see it too.</summary>
            public bool gameCompleted;
            public List<LevelRecord> levels = new List<LevelRecord>();
            /// <summary>Chapters whose end has been reached (S chapters). Absent in v1 saves; derived on load.</summary>
            public List<string> chaptersCompleted = new List<string>();
            /// <summary>One-shot presentation moments already shown in this save (e.g. ch5's dome closing, A8).
            /// Cleared by a new game (<see cref="ClearSeen"/>); absent in older saves.</summary>
            public List<string> seen = new List<string>();
            /// <summary>Ch5_Night_Amendment §4.6: the chapter 5 night ending has been reached. Absent (false) in older saves.</summary>
            public bool c5NightEnding;
            /// <summary>Ch6 phase 2 §3.2: eggs found (side-quest ids, e.g. "c6.side.bell1"), in the order found. Never
            /// cleared by a new game (kept for achievements later); not part of any completion statistic. Absent in older saves.</summary>
            public List<string> eggs = new List<string>();
        }

        /// <summary>Tests and autoplay: save somewhere other than the player's file. Null = default location.</summary>
        public static string FilePathOverride { get; set; }

        public static string FilePath => !string.IsNullOrEmpty(FilePathOverride)
            ? FilePathOverride
            : Path.Combine(Application.persistentDataPath, Application.isEditor ? EditorFileName : FileName);

        static GameProgress s_Current;

        /// <summary>Progress loaded from <see cref="FilePath"/> on first use.</summary>
        public static GameProgress Current => s_Current ??= Load();

        /// <summary>Drops the cached copy: the next <see cref="Current"/> reads the file again (as after a restart).</summary>
        public static void Reload() => s_Current = null;

        // Returning to the menu must not discard a failed completion. Explicit Reload still simulates a restart.
        readonly string m_Profile = FilePath;
        public static void RefreshForMenu()
        {
            if (s_Current == null || s_Current.m_Profile != FilePath || !s_Current.WriteFailed) Reload();
        }

        public bool RetrySave()
        {
            if (m_Profile != FilePath) return false;
            if (WriteFailed) Save();
            return !WriteFailed;
        }

        Data m_Data = new Data();

        /// <summary>The file on disk parsed when loaded (or was written by us since): safe to keep as the backup.</summary>
        bool m_MainReadable;

        /// <summary>The saved level, resuming at the first unfinished level when the save is inside a finale.</summary>
        public string CurrentLevel
        {
            get
            {
                ChapterInfo chapter = Chapters.Of(m_Data.currentLevel);
                return chapter != null && chapter.IsFinaleLevel(m_Data.currentLevel)
                    ? FirstIncompleteFinale(chapter) ?? m_Data.currentLevel
                    : m_Data.currentLevel;
            }
        }

        internal string FirstIncompleteFinale(ChapterInfo chapter)
        {
            foreach (string levelId in chapter.FinaleLevels)
                if (!IsCompleted(levelId)) return levelId;
            return null;
        }
        /// <summary>Every published chapter is completed (Chapters_Design §3); false while any published chapter is open.</summary>
        public bool GameCompleted
        {
            get
            {
                bool anyPlayable = false;
                foreach (ChapterInfo chapter in Chapters.All)
                {
                    if (!chapter.IsPlayable) continue;
                    anyPlayable = true;
                    if (!m_Data.chaptersCompleted.Contains(chapter.Id)) return false;
                }
                return anyPlayable;
            }
        }
        public IReadOnlyList<LevelRecord> Levels => m_Data.levels;
        /// <summary>Ids of completed chapters (file order of <see cref="Chapters.All"/>, derived on load for old saves).</summary>
        public IReadOnlyList<string> ChaptersCompleted => m_Data.chaptersCompleted;

        /// <summary>Continue is offered when the saved level is still in the sequence.</summary>
        public bool HasContinue => LevelSequence.Contains(CurrentLevel);

        /// <summary>The previous good save, kept beside <see cref="FilePath"/>; read when the main file is unreadable.</summary>
        public const string BackupSuffix = ".bak";

        /// <summary>An unreadable main file is copied here (once per load) before anything can overwrite it.</summary>
        public const string CorruptSuffix = ".corrupt";

        public enum ReadResult { New, Loaded, Backup, Unreadable }
        public ReadResult Source { get; private set; }
        public bool WriteFailed { get; private set; }

        public static GameProgress Load()
        {
            var progress = new GameProgress();
            string path = FilePath;
            string readable = SafeFile.ReadablePath(path);
            // No file = no progress. Deleting the file is how autoplay, tests and players start over, so a
            // leftover backup is deliberately not resurrected here; it only stands in for a file that is unreadable.
            if (readable == null) return progress;

            if (TryRead(readable, out Data data, out string error))
            {
                progress.Source = ReadResult.Loaded;
                progress.m_Data = data;
                progress.m_MainReadable = true;
                return progress;
            }

            // A corrupt save must never block the game. Keep the bad file for inspection, then fall back to the
            // backup (the save before the last one) or, failing that, start fresh and say so.
            try { File.Copy(readable, path + CorruptSuffix, overwrite: true); }
            catch (Exception) { /* best effort */ }
            if (TryRead(path + BackupSuffix, out Data backup, out _))
            {
                progress.Source = ReadResult.Backup;
                progress.m_Data = backup;
                Debug.LogWarning($"[Progress] Could not read {path}: {error}. Restored progress from {path + BackupSuffix}.");
            }
            else
            {
                progress.Source = ReadResult.Unreadable;
                Debug.LogWarning($"[Progress] Could not read {path}: {error}. Starting with no progress.");
            }
            return progress;
        }

        static bool TryRead(string path, out Data result, out string error)
        {
            result = null;
            error = null;
            try
            {
                if (!File.Exists(path)) { error = "no file"; return false; }
                string raw = File.ReadAllText(path);
                // A v1 file (before chapters) has no chaptersCompleted key: only there does the legacy
                // gameCompleted flag mean something (it was the end of 06, i.e. chapter 1).
                bool v1File = !Regex.IsMatch(raw, @"""chaptersCompleted""\s*:");
                // JsonUtility can zero missing nested scalar fields instead of running initializers.
                // Records are flat objects: make absence explicit before deserializing, preserving real zeroes.
                string json = Regex.Replace(raw, @"\{[^{}]*\}", record =>
                    Regex.IsMatch(record.Value, @"""levelId""\s*:")
                    && !Regex.IsMatch(record.Value, @"""bestMoves""\s*:")
                        ? record.Value.Insert(1, "\"bestMoves\":-1,") : record.Value);
                var data = JsonUtility.FromJson<Data>(json);
                if (data == null) { error = "empty file"; return false; }
                data.levels ??= new List<LevelRecord>();
                data.chaptersCompleted ??= new List<string>();
                Migrate(data, v1File);
                result = data;
                return true;
            }
            catch (Exception e)
            {
                error = e.Message;
                return false;
            }
        }

        /// <summary>
        /// v1 → v1+chapters, loss-free (Chapters_Design §3; Chapters_V2_Design §3): in a v1 file (no
        /// <c>chaptersCompleted</c>) the legacy ending flag completes the first published chapter — the whole game was
        /// chapter 1 then; in later files the flag is only a mirror of the derived value and is ignored (it was written
        /// true by builds that had fewer chapters published, and must not complete a chapter added since); a published chapter whose levels are all completed counts as completed (the v1 ch1
        /// case); and a structured chapter whose last finale level is in <c>completed</c> counts as completed too, its
        /// wings staying unplayed optional content. Nothing is rewritten here; the next Save persists the derived state.
        /// </summary>
        static void Migrate(Data data, bool v1File)
        {
            MigrateChapterMerge(data);
            bool first = true;
            foreach (ChapterInfo chapter in Chapters.All)
            {
                if (!chapter.IsPlayable) continue;
                bool legacyEnding = v1File && first && data.gameCompleted;
                first = false;
                if (data.chaptersCompleted.Contains(chapter.Id)) continue;
                if (legacyEnding || AllLevelsCompleted(data, chapter)
                    || (chapter.HasStructure
                        && data.levels.Find(r => r.levelId == chapter.LastFinale)?.completed == true))
                    data.chaptersCompleted.Add(chapter.Id);
            }
            // In combined saves ch7 could only finish at the bell. The old aggregate time
            // cannot be split reliably. Preserve it on the original record, never invent a PB.
            var sanctuary = Chapters.Of(OperaSanctuaryProgress.Street);
            if (!data.separateSanctuary && sanctuary != null && data.chaptersCompleted.Contains("ch7")
                && !data.chaptersCompleted.Contains(sanctuary.Id))
            {
                data.chaptersCompleted.Add(sanctuary.Id);
                var street = data.levels.Find(r => r.levelId == OperaSanctuaryProgress.Street);
                if (street == null) data.levels.Add(street = new LevelRecord { levelId = OperaSanctuaryProgress.Street });
                street.completed = true;
                street.completions = data.levels.Find(r => r.levelId == OperaSanctuaryProgress.Opera)?.completions ?? 0;
            }
            // Keep the legacy flag honest for old builds reading a migrated file: it mirrors the derived value.
            bool anyPlayable = false, allDone = true;
            foreach (ChapterInfo chapter in Chapters.All)
            {
                if (!chapter.IsPlayable) continue;
                anyPlayable = true;
                if (!data.chaptersCompleted.Contains(chapter.Id)) allDone = false;
            }
            data.gameCompleted = anyPlayable && allDone;
        }

        /// <summary>
        /// Chapter 1 + 2 merge (Ch1_Redo_Proposal §1.2, 2026-12-02): four merged levels replace seven old ones, and
        /// four levels left the chapter table (their files stay). Table-driven and idempotent: a rule applies only
        /// while its old level is outside the current table and its new level is inside it, so tests that override the
        /// table, and saves written after the merge, are untouched. Old records stay in the file (additive format).
        /// </summary>
        public static readonly (string Merged, string[] Sources)[] MergedLevels =
        {
            ("Level_C1M_05_Parcel", new[] { "Level_C2_T1_Parcel", "Level_C2_T3_Handoff" }),
            ("Level_C1M_A2_BoxOnly", new[] { "Level_C2_A1_BoxOnly" }),
            ("Level_C1M_B1_Dump", new[] { "Level_C2_T2_Chute", "Level_C2_B1_Dump" }),
            ("Level_C1M_C1_Conveyor", new[] { "Level_C2_C1_Conveyor", "Level_C2_C2_DoubleBack" }),
        };

        /// <summary>Where Continue lands for a saved level that left the table; null = the first level of the chapter
        /// after the merged chapter (the old chapter 2 finale was the last thing before it).</summary>
        public static readonly (string Old, string Landing)[] ContinueRedirects =
        {
            ("Level_C2_T1_Parcel", "Level_C1M_05_Parcel"),
            ("Level_C2_T3_Handoff", "Level_C1M_05_Parcel"),
            ("Level_C2_T2_Chute", "Level_C1M_B1_Dump"),
            ("Level_C2_B1_Dump", "Level_C1M_B1_Dump"),
            ("Level_C2_A1_BoxOnly", "Level_C1M_A2_BoxOnly"),
            ("Level_C2_A2_TwoSizes", "Level_C1M_A2_BoxOnly"),
            ("Level_C2_C1_Conveyor", "Level_C1M_C1_Conveyor"),
            ("Level_C2_C2_DoubleBack", "Level_C1M_C1_Conveyor"),
            // Old chapter 1 wing B ran BurnTheBridge -> TheRelay; the merged wing A runs BurnTheBridge -> BoxOnly.
            ("Level_C1_B2_TheRelay", "Level_C1M_A2_BoxOnly"),
            ("Level_C2_F1_Tipping", null),
            ("Level_C2_F2_SortingOffice", null),
        };

        /// <summary>
        /// Impossible-space short levels inserted into the merged chapter's teaching run (Impossible_Spaces §6.1,
        /// 2026-12-04): a save that completed <see cref="InsertedGate"/> before they existed gets them as completed, so
        /// an old player is not sent back through new teaching levels before the wing selection (the last one, 1-09,
        /// opens the wings). "Before they existed" = none of them has a record: a player on the 16-level table reaches
        /// 1-02 and 1-07 before 05 (a level's record is written when it starts), so their saves are never touched.
        /// </summary>
        public static readonly string[] InsertedLevels = { "Level_C1M_02_ShedHall", "Level_C1M_07_WayBack", "Level_C1M_09_Penrose" };
        internal const string InsertedGate = "Level_05_Recursion";

        /// <summary>The old chapter 2 id; completing it implies the (old) chapter 1, now the merged chapter.</summary>
        internal const string MergedChapterOldId = "ch2";
        internal const string MergedChapterId = "ch1";
        /// <summary>The merged chapter's finale (06): only its record is grandfathered (not any chapter called ch1, e.g. test tables).</summary>
        internal const string MergedFinaleId = "Level_06_Outside";

        static void MigrateChapterMerge(Data data)
        {
            ChapterInfo merged = Chapters.ById(MergedChapterId);
            if (merged == null || Chapters.ById(MergedChapterOldId) != null) return;
            foreach ((string mergedId, string[] sources) in MergedLevels)
            {
                if (Chapters.Of(mergedId) != merged) continue;
                LevelRecord existing = data.levels.Find(r => r.levelId == mergedId);
                if (existing?.completed == true) continue;
                int completions = int.MaxValue;
                bool all = true;
                foreach (string source in sources)
                {
                    LevelRecord record = data.levels.Find(r => r.levelId == source);
                    if (Chapters.Of(source) != null || record?.completed != true) { all = false; break; }
                    completions = Math.Min(completions, Math.Max(1, record.completions));
                }
                if (!all) continue;
                if (existing == null) data.levels.Add(existing = new LevelRecord { levelId = mergedId });
                // Times and move counts belonged to different rooms: completion carries over, records do not.
                existing.completed = true;
                existing.completions = Math.Max(existing.completions, completions);
            }
            if (data.levels.Find(r => r.levelId == InsertedGate)?.completed == true
                && Array.TrueForAll(InsertedLevels, id => Chapters.Of(id) == merged && data.levels.Find(r => r.levelId == id) == null))
            {
                foreach (string id in InsertedLevels)
                    data.levels.Add(new LevelRecord { levelId = id, completed = true, completions = 1 });
            }
            if (data.chaptersCompleted.Contains(MergedChapterOldId) && !data.chaptersCompleted.Contains(merged.Id))
                data.chaptersCompleted.Add(merged.Id);
            foreach ((string old, string landing) in ContinueRedirects)
            {
                if (data.currentLevel != old || Chapters.Of(old) != null) continue;
                if (landing != null)
                {
                    if (Chapters.Of(landing) == merged) data.currentLevel = landing;
                }
                else
                {
                    ChapterInfo next = Chapters.NextChapter(merged);
                    data.currentLevel = next != null && next.Levels.Count > 0 ? next.Levels[0] : merged.LastFinale;
                }
                break;
            }
        }

        static bool AllLevelsCompleted(Data data, ChapterInfo chapter)
        {
            foreach (string levelId in chapter.Levels)
                if (data.levels.Find(r => r.levelId == levelId)?.completed != true) return false;
            return true;
        }

        public LevelRecord Record(string levelId) => m_Data.levels.Find(r => r.levelId == levelId);

        public bool IsCompleted(string levelId) => Record(levelId)?.completed == true;

        public bool IsChapterCompleted(string chapterId) =>
            chapterId != null && m_Data.chaptersCompleted.Contains(chapterId);

        // ---- chapter structure v2 unlock rules (Chapters_V2_Design §3): the single entry point is IsLevelUnlocked ----

        /// <summary>Every level of the wing is completed (Chapters_V2_Design §3); false for an unknown wing.</summary>
        public bool IsWingCompleted(string chapterId, string wingId)
        {
            WingInfo wing = FindWing(chapterId, wingId);
            if (wing == null) return false;
            foreach (string levelId in wing.Levels)
                if (!IsCompleted(levelId)) return false;
            return true;
        }

        /// <summary>How many of the chapter's wings are fully completed (Chapters_V2_Design §3); 0 for an unknown chapter.</summary>
        public int CompletedWingCount(string chapterId)
        {
            ChapterInfo chapter = Chapters.ById(chapterId);
            if (chapter == null) return 0;
            int done = 0;
            foreach (WingInfo wing in chapter.Wings)
                if (WingCompleted(wing)) done++;
            return done;
        }

        /// <summary>
        /// The chapter's finale is enterable (Chapters_V2_Design §3): it already is (or the chapter is complete, the
        /// loss-free old-save reading), or enough wings are complete; with no wings the last teaching level completes
        /// the chapter linearly, exactly as v1. Chapters without a structure have no finale: always false.
        /// </summary>
        public bool IsFinaleUnlocked(string chapterId)
        {
            ChapterInfo chapter = Chapters.ById(chapterId);
            if (chapter == null || !chapter.HasStructure) return false;
            if (IsChapterCompleted(chapter.Id) || IsCompleted(chapter.LastFinale)) return true;
            // The merged chapter's finale, once reached, stays enterable: chapter 1 saves from before the 1 + 2 merge
            // reached 06 with one wing; the merged chapter asks for two (Ch1_Redo_Proposal §1.2). Scoped to that
            // chapter: elsewhere a record alone never opens a finale (ChaptersV2Tests multi-finale gate).
            if (chapter.Id == MergedChapterId && chapter.Finale == MergedFinaleId && Chapters.ById(MergedChapterOldId) == null
                && Record(chapter.Finale) != null)
                return true;
            if (chapter.Wings.Count == 0 || chapter.WingsRequired == 0)
                return chapter.Teaching.Count > 0 && IsCompleted(chapter.Teaching[chapter.Teaching.Count - 1]);
            return CompletedWingCount(chapter.Id) >= chapter.WingsRequired;
        }

        /// <summary>
        /// Every unlock rule's single entry point (Chapters_V2_Design §2; menus and the flow both go through here).
        /// Teaching levels run linearly inside the chapter, the first one following the chapter gate; the last
        /// teaching level opens every wing at once; wings run linearly; finale levels share
        /// <see cref="IsFinaleUnlocked"/> and each successor requires its previous finale level to be completed.
        /// Chapters without a structure keep the exact v1 rules.
        /// </summary>
        public bool IsLevelUnlocked(string levelId)
        {
            ChapterInfo chapter = Chapters.Of(levelId);
            if (chapter == null || !chapter.IsPlayable) return false;
            if (IsChapterCompleted(chapter.Id)) return true;
            if (!chapter.HasStructure) return IsUnlockedLegacy(levelId, chapter);
            switch (Chapters.RoleOf(levelId))
            {
                case LevelRole.Finale:
                {
                    if (!IsFinaleUnlocked(chapter.Id)) return false;
                    for (int i = 0; i < chapter.FinaleLevels.Count; i++)
                        if (chapter.FinaleLevels[i] == levelId)
                            return i == 0 || IsCompleted(chapter.FinaleLevels[i - 1]);
                    return false;
                }
                case LevelRole.Wing:
                {
                    WingInfo wing = Chapters.WingOf(levelId);
                    for (int i = 0; i < wing.Levels.Count; i++)
                    {
                        if (wing.Levels[i] != levelId) continue;
                        return i == 0
                            ? chapter.Teaching.Count > 0 && IsCompleted(chapter.Teaching[chapter.Teaching.Count - 1])
                            : Record(levelId) != null || IsCompleted(wing.Levels[i - 1]);
                    }
                    return false;
                }
                default:
                {
                    for (int i = 0; i < chapter.Teaching.Count; i++)
                    {
                        if (chapter.Teaching[i] != levelId) continue;
                        return i == 0 ? FirstLevelUnlocked(chapter) : Record(levelId) != null || IsCompleted(chapter.Teaching[i - 1]);
                    }
                    return false;
                }
            }
        }

        /// <summary>The v1 level-select rule, verbatim, for chapters without a structure.</summary>
        bool IsUnlockedLegacy(string levelId, ChapterInfo chapter)
        {
            if (LevelSequence.IndexOf(levelId) < 0) return false;
            int inChapter = Chapters.IndexInChapter(levelId);
            if (inChapter == 0) return FirstLevelUnlocked(chapter);
            if (Record(levelId) != null) return true;
            return IsCompleted(chapter.Levels[inChapter - 1]);
        }

        /// <summary>The chapter's first level: always for the first playable chapter, otherwise once the previous
        /// playable chapter is completed (v1 chapter gating).</summary>
        bool FirstLevelUnlocked(ChapterInfo chapter)
        {
            ChapterInfo firstPlayable = FirstPlayableChapter();
            if (firstPlayable == null || chapter.Id == firstPlayable.Id) return true;
            ChapterInfo previous = PreviousPlayableChapter(chapter);
            return previous != null && IsChapterCompleted(previous.Id);
        }

        WingInfo FindWing(string chapterId, string wingId)
        {
            ChapterInfo chapter = Chapters.ById(chapterId);
            if (chapter == null || wingId == null) return null;
            foreach (WingInfo wing in chapter.Wings)
                if (wing.Id == wingId) return wing;
            return null;
        }

        bool WingCompleted(WingInfo wing)
        {
            foreach (string levelId in wing.Levels)
                if (!IsCompleted(levelId)) return false;
            return true;
        }

        /// <summary>
        /// Level select: the first level of the first playable chapter, the first level of a chapter whose previous
        /// playable chapter is completed, any level reached or completed, and the level after a completed one
        /// (Chapters_Design §3: chapter gating, in-chapter rules as before). Kept for v1 callers; delegates to
        /// <see cref="IsLevelUnlocked"/>, which is the single unlock-rule entry point.
        /// </summary>
        public bool IsUnlocked(string levelId) => IsLevelUnlocked(levelId);

        static ChapterInfo FirstPlayableChapter()
        {
            foreach (ChapterInfo chapter in Chapters.All)
                if (chapter.IsPlayable) return chapter;
            return null;
        }

        static ChapterInfo PreviousPlayableChapter(ChapterInfo chapter)
        {
            int at = Chapters.NumberOf(chapter);
            if (at <= 1) return null;
            IReadOnlyList<ChapterInfo> all = Chapters.All;
            for (int i = at - 2; i >= 0; i--)
                if (all[i].IsPlayable) return all[i];
            return null;
        }

        /// <summary>A sequence level was started: Continue now opens it.</summary>
        public void MarkReached(string levelId)
        {
            if (!LevelSequence.Contains(levelId)) return;
            GetOrAdd(levelId);
            m_Data.currentLevel = levelId;
            Save();
        }

        /// <summary>A sequence level was completed in <paramref name="seconds"/>: Continue moves on to the next one.</summary>
        public void MarkCompleted(string levelId, float seconds)
            => MarkCompleted(levelId, seconds, -1);

        /// <summary>Records independent minima for completion time and counted moves (-1 leaves moves unknown).</summary>
        public void MarkCompleted(string levelId, float seconds, int moves) =>
            MarkCompleted(levelId, seconds, moves, advance: true);

        internal void MarkCompleted(string levelId, float seconds, int moves, bool advance)
        {
            if (!LevelSequence.Contains(levelId)) return;
            LevelRecord record = GetOrAdd(levelId);
            record.completed = true;
            record.completions++;
            if (record.bestSeconds <= 0f || seconds < record.bestSeconds) record.bestSeconds = seconds;
            if (moves >= 0 && (record.bestMoves < 0 || moves < record.bestMoves)) record.bestMoves = moves;
            // Structured chapters follow the v2 "next" (teaching end and wing end hand over to the wing select
            // screen, so Continue stays on the finished level until a wing is picked); unstructured chapters keep
            // the v1 global-sequence successor.
            ChapterInfo chapter = Chapters.Of(levelId);
            string next = chapter != null && chapter.HasStructure
                ? Chapters.NextLevel(levelId)
                : LevelSequence.Next(levelId);
            if (advance && next != null)
            {
                GetOrAdd(next);
                m_Data.currentLevel = next;
            }
            else m_Data.currentLevel = levelId;
            m_Data.gameCompleted = GameCompleted;
            Save();
        }

        /// <summary>
        /// A chapter end was reached (Chapters_Design §3): records the chapter; as with the old ending flow, the
        /// teaching levels and the finale count as completed so level select opens them (records already finished
        /// keep their counts and best times). Wing levels keep their real records — an unplayed optional wing stays
        /// unplayed, so the chapter-complete screen keeps true wing progress (Chapters_V2_Design §3). Chapters
        /// without a structure keep the exact v1 behavior: every level is marked complete. Idempotent.
        /// </summary>
        public void MarkChapterCompleted(string chapterId)
        {
            ChapterInfo chapter = Chapters.ById(chapterId);
            if (chapter == null)
            {
                Debug.LogWarning($"[Progress] Unknown chapter '{chapterId}'; nothing recorded.");
                return;
            }
            if (!m_Data.chaptersCompleted.Contains(chapterId)) m_Data.chaptersCompleted.Add(chapterId);
            if (chapter.HasStructure)
            {
                foreach (string levelId in chapter.Teaching) GetOrAdd(levelId).completed = true;
                foreach (string levelId in chapter.FinaleLevels) GetOrAdd(levelId).completed = true;
            }
            else
            {
                foreach (string levelId in chapter.Levels) GetOrAdd(levelId).completed = true;
            }
            m_Data.gameCompleted = GameCompleted;
            Save();
        }

        /// <summary>
        /// Legacy "the ending has played" entry point, kept for old callers: completes every published chapter (and
        /// their levels), so the derived <see cref="GameCompleted"/> turns true.
        /// </summary>
        public void MarkGameCompleted()
        {
            foreach (ChapterInfo chapter in Chapters.All)
                if (chapter.IsPlayable && !m_Data.chaptersCompleted.Contains(chapter.Id))
                    m_Data.chaptersCompleted.Add(chapter.Id);
            foreach (string levelId in LevelSequence.Levels) GetOrAdd(levelId).completed = true;
            m_Data.gameCompleted = true;
            Save();
        }

        /// <summary>Ch5_Night_Amendment §4.6: the chapter 5 night ending has been reached in this save.</summary>
        public bool C5NightEnding => m_Data.c5NightEnding;

        /// <summary>Records the chapter 5 night ending (saved at once; idempotent).</summary>
        public void MarkC5NightEnding()
        {
            if (m_Data.c5NightEnding) return;
            m_Data.c5NightEnding = true;
            Save();
        }

        /// <summary>Ch6 phase 2 §3.2: the egg <paramref name="id"/> has been found (in any game on this save file).</summary>
        public bool HasEgg(string id) => id != null && m_Data.eggs != null && m_Data.eggs.Contains(id);

        public IReadOnlyList<string> Eggs => m_Data.eggs ??= new List<string>();

        /// <summary>Records the egg as found (saved at once). False when it already was.</summary>
        public bool AddEgg(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            m_Data.eggs ??= new List<string>();
            if (m_Data.eggs.Contains(id)) return false;
            m_Data.eggs.Add(id);
            Save();
            return true;
        }

        /// <summary>A one-shot presentation moment (cinematic) has already played in this save.</summary>
        public bool HasSeen(string id) => m_Data.seen != null && m_Data.seen.Contains(id);

        /// <summary>Record a one-shot presentation moment as played (saved at once).</summary>
        public void MarkSeen(string id)
        {
            m_Data.seen ??= new List<string>();
            if (m_Data.seen.Contains(id)) return;
            m_Data.seen.Add(id);
            Save();
        }

        /// <summary>Forget one one-shot moment (tests and shot tools that need it to play again).</summary>
        public void ForgetSeen(string id)
        {
            if (m_Data.seen == null || !m_Data.seen.Remove(id)) return;
            Save();
        }

        internal void ClearOperaRun()
        {
            if (m_Data.seen == null || m_Data.seen.RemoveAll(id =>
                id != null && id.StartsWith("c7.opera.", StringComparison.Ordinal)) == 0) return;
            Save();
        }

        /// <summary>New game: every one-shot moment plays again (level records are kept).</summary>
        public void ClearSeen()
        {
            if (m_Data.seen == null || m_Data.seen.Count == 0) return;
            m_Data.seen.Clear();
            Save();
        }

        /// <summary>Forget everything (tests; a future "erase save" option).</summary>
        public void Clear()
        {
            m_Data = new Data();
            Save();
        }

        LevelRecord GetOrAdd(string levelId)
        {
            LevelRecord record = Record(levelId);
            if (record != null) return record;
            record = new LevelRecord { levelId = levelId };
            m_Data.levels.Add(record);
            return record;
        }

        void Save()
        {
            string path = FilePath;
            try
            {
                // Keep the previous good save one step behind (never copy a file that failed to parse over it).
                if (m_MainReadable && File.Exists(path))
                {
                    try { File.Copy(path, path + BackupSuffix, overwrite: true); }
                    catch (Exception e) { Debug.LogWarning($"[Progress] Could not back up {path}: {e.Message}"); }
                }
                m_Data.separateSanctuary = true;
                SafeFile.WriteAtomic(path, JsonUtility.ToJson(m_Data, prettyPrint: true));
                WriteFailed = false;
                m_MainReadable = true;
            }
            catch (Exception e)
            {
                WriteFailed = true;
                Debug.LogWarning($"[Progress] Could not save {path}: {e.Message}");
            }
        }

        // Domain reload may be off in the Editor.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Current = null;
    }
}
