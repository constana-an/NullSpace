using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Skips <see cref="LevelSceneGenerator.GenerateAll()"/> when nothing it reads has changed since the last run
    /// (testing policy 2026-12-03: one verify run used to generate all scenes five times — verify itself, the EditMode
    /// prebuild of ExteriorArtTests and each of three PlayMode shards).
    /// The fingerprint is deliberately wide: the content (SHA-256) of every file under Assets (except test code, the
    /// test runner's InitTestScene and Finder litter), Packages/manifest.json and its lock, ProjectSettings (except
    /// EditorBuildSettings, which the generator itself writes and the test runner edits), plus the Unity version, the
    /// graphics device, and every NULLSPACE_* environment variable that is not a test or cache knob.
    /// Content, not modification time: EditMode tests re-save about 50 assets (volume profiles, materials) with the same
    /// bytes, and a time-based stamp missed in every PlayMode shard after them (2026-12-03). A file's hash is reused
    /// while its size and time match the last record, so a check costs a directory walk plus the changed files.
    /// The stamp is taken after a generation, so the files the generator writes (scenes, PF_Player, materials, sound
    /// bank) are part of it: editing or deleting a generated scene also means a regeneration. A false miss only costs
    /// time; a false hit would test stale scenes, so when in doubt the fingerprint includes a file.
    /// Force a generation with <c>NULLSPACE_GENERATE_FORCE=1</c> or <c>-forceGenerate</c>; the menu item, builds and
    /// the scene fingerprint dump always generate. A miss logs the first input that changed (<c>[GenerateCache] miss</c>).
    /// </summary>
    public static class GenerateCache
    {
        public const string StampPath = "Library/NullSpace/generate-stamp.txt";
        public const string ForceEnvVar = "NULLSPACE_GENERATE_FORCE";
        const string InputsPath = "Library/NullSpace/generate-stamp-inputs.txt"; // path \t size \t ticks \t sha per line

        public static bool ForcedByEnvironment =>
            Environment.GetEnvironmentVariable(ForceEnvVar) == "1"
            || Environment.GetCommandLineArgs().Contains("-forceGenerate");

        /// <summary>True, with the scene list of the last generation, when its fingerprint still holds and every scene
        /// it wrote still exists.</summary>
        public static bool TryHit(out List<string> scenes)
        {
            scenes = null;
            if (!File.Exists(StampPath)) return false;
            string[] lines = File.ReadAllLines(StampPath);
            List<Entry> now = Inputs(LoadRecord());
            if (lines.Length < 2 || lines[0] != Hash(now))
            {
                ReportMiss(now);
                return false;
            }
            var list = lines.Skip(1).Where(l => l.Length > 0).ToList();
            if (list.Count == 0 || list.Any(p => !File.Exists(p))) return false;
            scenes = list;
            return true;
        }

        public static void Save(IEnumerable<string> scenes)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(StampPath));
            List<Entry> now = Inputs(LoadRecord());
            File.WriteAllLines(InputsPath, now.Select(e => $"{e.Path}\t{e.Size}\t{e.Ticks}\t{e.Sha}"));
            File.WriteAllLines(StampPath, new[] { Hash(now) }.Concat(scenes));
        }

        public static void Clear()
        {
            if (File.Exists(StampPath)) File.Delete(StampPath);
        }

        public static string Fingerprint() => Hash(Inputs(LoadRecord()));

        struct Entry
        {
            public string Path, Sha;
            public long Size, Ticks;
        }

        static Dictionary<string, Entry> LoadRecord()
        {
            var record = new Dictionary<string, Entry>(StringComparer.Ordinal);
            if (!File.Exists(InputsPath)) return record;
            foreach (string line in File.ReadAllLines(InputsPath))
            {
                string[] f = line.Split('\t');
                if (f.Length == 4 && long.TryParse(f[1], out long size) && long.TryParse(f[2], out long ticks))
                    record[f[0]] = new Entry { Path = f[0], Size = size, Ticks = ticks, Sha = f[3] };
            }
            return record;
        }

        static List<Entry> Inputs(Dictionary<string, Entry> record)
        {
            var entries = new List<Entry>();
            using var sha = SHA256.Create();
            foreach (string path in InputPaths())
            {
                var info = new FileInfo(path);
                long size = info.Length, ticks = info.LastWriteTimeUtc.Ticks;
                string hash = record.TryGetValue(path, out Entry old) && old.Size == size && old.Ticks == ticks
                    ? old.Sha
                    : HashFile(sha, path);
                entries.Add(new Entry { Path = path, Size = size, Ticks = ticks, Sha = hash });
            }
            return entries;
        }

        static string HashFile(SHA256 sha, string path)
        {
            using FileStream stream = File.OpenRead(path);
            return Hex(sha.ComputeHash(stream));
        }

        static string Hex(byte[] bytes) => BitConverter.ToString(bytes).Replace("-", "");

        static string Header()
        {
            var sb = new StringBuilder();
            sb.Append("unity\t").Append(Application.unityVersion).Append('\n');
            sb.Append("gfx\t").Append(SystemInfo.graphicsDeviceType).Append('\n');
            foreach (DictionaryEntry e in Environment.GetEnvironmentVariables().Cast<DictionaryEntry>()
                         .OrderBy(e => (string)e.Key, StringComparer.Ordinal))
            {
                string key = (string)e.Key;
                if (!key.StartsWith("NULLSPACE_", StringComparison.Ordinal)) continue;
                if (key.StartsWith("NULLSPACE_TEST_", StringComparison.Ordinal) || key == ForceEnvVar) continue;
                sb.Append("env\t").Append(key).Append('=').Append(e.Value).Append('\n');
            }
            return sb.ToString();
        }

        static string Hash(List<Entry> entries)
        {
            var sb = new StringBuilder(Header());
            foreach (Entry e in entries) sb.Append(e.Path).Append('\t').Append(e.Sha).Append('\n');
            using var sha = SHA256.Create();
            return Hex(sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString())));
        }

        /// <summary>Logs what differs from the stamped generation, so a cache that keeps missing can be traced to the
        /// file that changes under it.</summary>
        static void ReportMiss(List<Entry> now)
        {
            Dictionary<string, Entry> before = LoadRecord();
            var changed = now.Where(e => !before.TryGetValue(e.Path, out Entry b) || b.Sha != e.Sha).Select(e => e.Path).ToList();
            var gone = before.Keys.Except(now.Select(e => e.Path)).ToList();
            Debug.Log($"[GenerateCache] miss: {changed.Count} file(s) changed or new, {gone.Count} gone"
                      + (changed.Count > 0 ? $"; first changed: {changed[0]}" : "")
                      + (gone.Count > 0 ? $"; first gone: {gone[0]}" : "")
                      + (changed.Count == 0 && gone.Count == 0 ? " (the Unity version, graphics device or a NULLSPACE_* variable differs)" : ""));
        }

        static IEnumerable<string> InputPaths()
        {
            var files = new List<string>();
            foreach (string f in Directory.EnumerateFiles("Assets", "*", SearchOption.AllDirectories))
            {
                string p = f.Replace('\\', '/');
                if (p.StartsWith("Assets/_Project/Tests/", StringComparison.Ordinal)) continue;
                string name = Path.GetFileName(p);
                if (name.StartsWith("InitTestScene", StringComparison.Ordinal) || name == ".DS_Store") continue;
                files.Add(p);
            }
            foreach (string f in Directory.EnumerateFiles("ProjectSettings", "*", SearchOption.AllDirectories))
            {
                string p = f.Replace('\\', '/');
                if (p == "ProjectSettings/EditorBuildSettings.asset" || Path.GetFileName(p) == ".DS_Store") continue;
                files.Add(p);
            }
            foreach (string p in new[] { "Packages/manifest.json", "Packages/packages-lock.json" })
                if (File.Exists(p)) files.Add(p);
            // Room manifests also read authoring inputs outside Assets. A changed .blend
            // must invalidate scene generation as well as the compiled-room input hash.
            string inn = SnowInnLevelStyle.ScriptsFolder;
            if (Directory.Exists(inn))
            {
                files.AddRange(Directory.EnumerateFiles(inn, "*.py", SearchOption.TopDirectoryOnly)
                    .Select(f => f.Replace('\\', '/')));
                string props = $"{inn}/props";
                if (Directory.Exists(props))
                    files.AddRange(Directory.EnumerateFiles(props, "*.blend", SearchOption.TopDirectoryOnly)
                        .Select(f => f.Replace('\\', '/')));
            }
            // ch7 opera compiled rooms (OperaLevelStyle): ohash.py, the compiler scripts and the per-room configs decide
            // freshness. The frozen OperaReference .blend is part of ohash.py's hash but not listed here (146 MB, read-only).
            string opera = OperaLevelStyle.ScriptsFolder;
            if (Directory.Exists(opera))
            {
                files.AddRange(Directory.EnumerateFiles(opera, "*.py", SearchOption.TopDirectoryOnly).Select(f => f.Replace('\\', '/')));
                if (Directory.Exists($"{opera}/rooms"))
                    files.AddRange(Directory.EnumerateFiles($"{opera}/rooms", "*.json", SearchOption.TopDirectoryOnly).Select(f => f.Replace('\\', '/')));
            }
            files.Sort(StringComparer.Ordinal);
            return files;
        }
    }
}
