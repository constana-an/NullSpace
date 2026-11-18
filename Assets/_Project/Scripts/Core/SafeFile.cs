using System.IO;

namespace NullSpace.Core
{
    /// <summary>
    /// Crash-safe replacement of small save files (progress.json, checkpoint.json). The new content is written to
    /// <c>&lt;path&gt;.tmp</c> and then swapped in with one rename (<see cref="File.Replace(string,string,string)"/> when a
    /// file exists, <see cref="File.Move(string,string)"/> otherwise), so at every instant either the old or the new
    /// file is complete on disk; the old file is never deleted first. If the process dies between the write and the
    /// swap, the main file is the old one; if the main file is missing but a complete <c>.tmp</c> is there (a
    /// platform without an atomic replace), <see cref="ReadablePath"/> falls back to it.
    /// </summary>
    public static class SafeFile
    {
        public const string TempSuffix = ".tmp";

        /// <summary>Writes <paramref name="text"/> to <paramref name="path"/>. Throws on failure (the old file is kept).</summary>
        public static void WriteAtomic(string path, string text)
        {
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            string temp = path + TempSuffix;
            File.WriteAllText(temp, text ?? "");
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }

        /// <summary>The file to read: <paramref name="path"/>, or its <c>.tmp</c> when only that one exists; null when neither does.</summary>
        public static string ReadablePath(string path)
        {
            if (File.Exists(path)) return path;
            string temp = path + TempSuffix;
            return File.Exists(temp) ? temp : null;
        }
    }
}
