using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NullSpace.Core
{
    /// <summary>
    /// Saved progress (GDD 7.11, SYS-01): which sequence levels were reached and completed, the level Continue opens,
    /// and best times. A small JSON file in <see cref="Application.persistentDataPath"/>, written atomically
    /// (temp file + move) every time something changes, so quitting at any moment keeps the last state.
    /// The Editor uses its own file, so play-testing in the Editor never touches a build's save;
    /// tests and <c>-autoplay</c> point <see cref="FilePathOverride"/> somewhere else.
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
        }

        [Serializable]
        class Data
        {
            public int version = Version;
            /// <summary>The level Continue opens: the last one started or the next one after a completion.</summary>
            public string currentLevel;
            /// <summary>The ending (SYS-33) has played: every level counts as completed.</summary>
            public bool gameCompleted;
            public List<LevelRecord> levels = new List<LevelRecord>();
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

        Data m_Data = new Data();

        public string CurrentLevel => m_Data.currentLevel;
        /// <summary>The ending (SYS-33) has played at least once.</summary>
        public bool GameCompleted => m_Data.gameCompleted;
        public IReadOnlyList<LevelRecord> Levels => m_Data.levels;

        /// <summary>Continue is offered when the saved level is still in the sequence.</summary>
        public bool HasContinue => LevelSequence.Contains(m_Data.currentLevel);

        public static GameProgress Load()
        {
            var progress = new GameProgress();
            string path = FilePath;
            try
            {
                if (File.Exists(path))
                {
                    var data = JsonUtility.FromJson<Data>(File.ReadAllText(path));
                    if (data != null)
                    {
                        data.levels ??= new List<LevelRecord>();
                        progress.m_Data = data;
                    }
                }
            }
            catch (Exception e)
            {
                // A corrupt save must never block the game: start fresh and say so.
                Debug.LogWarning($"[Progress] Could not read {path}: {e.Message}. Starting with no progress.");
            }
            return progress;
        }

        public LevelRecord Record(string levelId) => m_Data.levels.Find(r => r.levelId == levelId);

        public bool IsCompleted(string levelId) => Record(levelId)?.completed == true;

        /// <summary>Level select: the first level, any level reached or completed, and the one after a completed level.</summary>
        public bool IsUnlocked(string levelId)
        {
            int i = LevelSequence.IndexOf(levelId);
            if (i < 0) return false;
            if (i == 0 || Record(levelId) != null) return true;
            return IsCompleted(LevelSequence.Levels[i - 1]);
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
        {
            if (!LevelSequence.Contains(levelId)) return;
            LevelRecord record = GetOrAdd(levelId);
            record.completed = true;
            record.completions++;
            if (record.bestSeconds <= 0f || seconds < record.bestSeconds) record.bestSeconds = seconds;
            string next = LevelSequence.Next(levelId);
            if (next != null)
            {
                GetOrAdd(next);
                m_Data.currentLevel = next;
            }
            else m_Data.currentLevel = levelId;
            Save();
        }

        /// <summary>
        /// The ending finished (SYS-33): the game counts as cleared, so every sequence level is recorded as completed
        /// (level select opens them all). Levels already recorded keep their counts and best times; a level never
        /// finished in this save (e.g. reached through level select) is marked completed without a time.
        /// </summary>
        public void MarkGameCompleted()
        {
            m_Data.gameCompleted = true;
            foreach (string levelId in LevelSequence.Levels) GetOrAdd(levelId).completed = true;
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
                string directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                string temp = path + ".tmp";
                File.WriteAllText(temp, JsonUtility.ToJson(m_Data, prettyPrint: true));
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Progress] Could not save {path}: {e.Message}");
            }
        }

        // Domain reload may be off in the Editor.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Current = null;
    }
}
