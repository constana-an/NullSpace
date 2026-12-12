using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NullSpace.Core
{
    /// <summary>
    /// Ch4 §1: the one in-level checkpoint file, <c>checkpoint.json</c> next to <c>progress.json</c> (the Editor uses
    /// <c>checkpoint-editor.json</c>). Kept out of the progress file because <see cref="GameProgress.Load"/> patches flat
    /// records with a regex. When <see cref="GameProgress.FilePathOverride"/> is set (tests, <c>-autoplay</c>) the path is
    /// derived from it (<c>&lt;progress name&gt;.checkpoint.json</c>), so each test and autoplay run gets its own file and
    /// never touches the player's. Writes are atomic (temp file + move, as in <see cref="GameProgress"/>).
    /// A wrong level, a stale layout hash, an empty, unreadable or corrupt file all make <see cref="TryLoad"/> return
    /// false with one warning: the level then starts from the beginning. Nothing here ever throws into the game.
    /// </summary>
    public static class CheckpointStore
    {
        public const string FileName = "checkpoint.json";
        public const string EditorFileName = "checkpoint-editor.json";
        public const string OverrideSuffix = ".checkpoint.json";

        [Serializable]
        class Header
        {
            public string levelId;
            public string layoutHash;
        }

        static readonly HashSet<string> s_Warned = new HashSet<string>();

        public static string FilePath
        {
            get
            {
                string progress = GameProgress.FilePathOverride;
                if (!string.IsNullOrEmpty(progress))
                {
                    string directory = Path.GetDirectoryName(progress) ?? "";
                    return Path.Combine(directory, Path.GetFileNameWithoutExtension(progress) + OverrideSuffix);
                }
                return Path.Combine(Application.persistentDataPath, Application.isEditor ? EditorFileName : FileName);
            }
        }

        /// <summary>A checkpoint file exists (any level).</summary>
        public static bool Exists => SafeFile.ReadablePath(FilePath) != null;

        /// <summary>
        /// The stored snapshot JSON when the file belongs to <paramref name="levelId"/> and was written for the same
        /// level data (<paramref name="layoutHash"/>). No file: false, silently. Anything else wrong: false and a warning.
        /// </summary>
        public static bool TryLoad(string levelId, string layoutHash, out string json, bool quietOtherLevel = false)
        {
            json = null;
            string path = FilePath;
            try
            {
                string readable = SafeFile.ReadablePath(path);
                if (readable == null) return false;
                string text = File.ReadAllText(readable);
                if (string.IsNullOrWhiteSpace(text)) return Warn(path, "the file is empty");
                Header header;
                try { header = JsonUtility.FromJson<Header>(text); }
                catch (Exception e) { return Warn(path, "the file is not valid JSON: " + e.Message); }
                if (header == null || string.IsNullOrEmpty(header.levelId) || string.IsNullOrEmpty(header.layoutHash))
                    return Warn(path, "the file has no level id or layout hash");
                if (header.levelId != levelId)
                    return !quietOtherLevel && Warn(path, $"it belongs to level '{header.levelId}', not '{levelId}'");
                if (header.layoutHash != layoutHash)
                    return Warn(path, $"level '{levelId}' data changed since it was saved");
                json = text;
                return true;
            }
            catch (Exception e)
            {
                return Warn(path, "the file could not be read: " + e.Message);
            }
        }

        /// <summary>
        /// Atomically replaces the checkpoint file (<see cref="SafeFile"/>). Failures are logged, never thrown; returns
        /// false then (the previous file is untouched), so the caller does not count the checkpoint as saved.
        /// </summary>
        static string s_FailedPath, s_PendingJson;
        static bool s_DeletePending;

        public static bool Retry()
        {
            if (!WriteFailed) return true;
            return s_DeletePending ? TryClear() : Save(s_PendingJson);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ForgetFailure()
        {
            s_FailedPath = s_PendingJson = null;
            s_DeletePending = false;
        }
        public static bool WriteFailed => s_FailedPath != null && s_FailedPath == FilePath;

        public static bool Save(string json)
        {
            string path = FilePath;
            try
            {
                SafeFile.WriteAtomic(path, json);
                ForgetFailure();
                s_Warned.Remove(path);
                return true;
            }
            catch (Exception e)
            {
                s_FailedPath = path;
                s_PendingJson = json;
                s_DeletePending = false;
                Debug.LogWarning($"[Checkpoint] Could not save {path}: {e.Message}");
                return false;
            }
        }

        /// <summary>Removes the checkpoint (level completed, New Game, restart level). Failures are logged.</summary>
        public static void Clear() => TryClear();

        public static bool TryClear()
        {
            string path = FilePath;
            try
            {
                if (File.Exists(path)) File.Delete(path);
                if (File.Exists(path + ".tmp")) File.Delete(path + ".tmp");
                if (s_FailedPath == path) ForgetFailure();
            }
            catch (Exception e)
            {
                s_FailedPath = path;
                s_PendingJson = null;
                s_DeletePending = true;
                Debug.LogWarning($"[Checkpoint] Could not delete {path}: {e.Message}");
                return false;
            }
            s_Warned.Remove(path);
            return true;
        }

        /// <summary>One warning per file and reason; the caller starts the level from the beginning.</summary>
        static bool Warn(string path, string reason)
        {
            if (s_Warned.Add(path + "|" + reason))
                Debug.LogWarning($"[Checkpoint] Ignoring {path}: {reason}. Starting from the beginning of the level.");
            return false;
        }

        // Domain reload may be off in the Editor.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_Warned.Clear(); s_FailedPath = null; }
    }
}
