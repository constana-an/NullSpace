using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// The checked-in wall light of chapter 5's marks (<see cref="DataPath"/>), one record per level and mark, each with
    /// the key of what it was measured from (<see cref="GlyphFillBake"/>). A record is used only while its key is the
    /// current one; otherwise the mark is measured for that scene only (the file is left alone, with a warning), or,
    /// without a graphics device, generation fails. Only <see cref="RemeasureCommand"/> writes the file, all marks of the
    /// level or none.
    /// </summary>
    public static class GlyphFillStore
    {
        public const string DataPath = "Assets/_Project/Data/Styles/GlyphFills.json";
        /// <summary>The command that measures every mark again (under the verify lock, with a graphics device).</summary>
        public const string RemeasureCommand = "NULLSPACE_GLYPH_FILLS=remeasure Tools/verify.sh edit";

        [Serializable]
        public class Record
        {
            public string level = "", glyph = "", room = "";
            /// <summary>Manifest hash of the compiled room(s), "day|night".</summary>
            public string hash = "";
            public string key = "";
            /// <summary>"r g b", each the shortest text that reads back as the same float (<see cref="Format"/>).</summary>
            public string day = "", night = "";
        }

        [Serializable]
        class FileData
        {
            public List<Record> fills = new List<Record>();
        }

        public enum Action { Read, Measure, Fail }

        /// <summary>What to do for one mark; <paramref name="problem"/> names it when the answer is <see cref="Action.Fail"/>.</summary>
        public static Action Decide(Record stored, string level, string glyph, string hash, string key, bool graphics, bool remeasure,
            out string problem)
        {
            problem = null;
            if (!remeasure && stored != null && stored.key == key) return Action.Read;
            if (graphics) return Action.Measure;
            string why = remeasure ? "a re-measure was asked for"
                : stored == null ? "no stored wall light"
                : stored.hash != hash ? $"the stored wall light is out of date (compiled room {stored.hash} -> {hash})"
                : "the stored wall light is out of date (material, texture, shader, mark position, stone tint or measure settings changed)";
            problem = $"{level} {glyph}: {why}";
            return Action.Fail;
        }

        public static List<Record> Load(string path = DataPath) => File.Exists(path) ? Parse(File.ReadAllText(path), path) : new List<Record>();

        public static List<Record> Parse(string json, string path)
        {
            List<Record> records = (JsonUtility.FromJson<FileData>(json) ?? new FileData()).fills ?? new List<Record>();
            var seen = new HashSet<string>();
            foreach (Record r in records)
                if (!seen.Add(r.level + "/" + r.glyph)) throw new FormatException($"{path}: {r.level} {r.glyph} is listed twice.");
            return records;
        }

        public static Record Find(IEnumerable<Record> records, string level, string glyph) =>
            records.FirstOrDefault(r => r.level == level && r.glyph == glyph);

        /// <summary>
        /// The file after a generation of <paramref name="level"/>: <paramref name="measured"/> replace their records, the
        /// level's records of marks it no longer has go, everything else stays (a mark that fell back keeps its record).
        /// </summary>
        public static List<Record> Merge(IEnumerable<Record> old, string level, ICollection<string> glyphs, ICollection<Record> measured) =>
            old.Where(r => r.level != level || (glyphs.Contains(r.glyph) && measured.All(m => m.glyph != r.glyph)))
                .Concat(measured)
                .OrderBy(r => r.level, StringComparer.Ordinal).ThenBy(r => r.glyph, StringComparer.Ordinal).ToList();

        public static string ToJson(List<Record> records) => JsonUtility.ToJson(new FileData { fills = records }, true) + "\n";

        /// <summary>
        /// The end of a level's generation: throws when a mark has a problem (nothing is written), and writes the file
        /// only for a re-measure that measured every one of the level's <paramref name="glyphs"/>. True = it changed.
        /// </summary>
        public static bool Finish(bool remeasure, List<Record> old, string level, ICollection<string> glyphs,
            ICollection<Record> measured, ICollection<string> problems, string path = DataPath)
        {
            if (problems.Count > 0)
                throw new InvalidOperationException($"[GlyphFill] {problems.Count} mark(s) have no usable wall light; {path} was not written:"
                    + Environment.NewLine + string.Join(Environment.NewLine, problems.Select(p => "  " + p)) + Environment.NewLine
                    + $"Measure them on a machine with a graphics device, then commit that file: {RemeasureCommand}");
            if (!remeasure) return false;
            string[] missing = glyphs.Where(g => measured.All(m => m.glyph != g)).ToArray();
            if (missing.Length > 0)
                throw new InvalidOperationException($"[GlyphFill] {level}: not measured: {string.Join(", ", missing)}; {path} was not written.");
            return Save(Merge(old, level, glyphs, measured), path);
        }

        /// <summary>Replaces the file when its text changes: written in full next to it (Unity ignores .tmp files), then
        /// swapped in, so a failed write leaves the old file.</summary>
        static bool Save(List<Record> records, string path)
        {
            string text = ToJson(records);
            if (File.Exists(path) && File.ReadAllText(path) == text) return false;
            string temp = path + ".tmp";
            try
            {
                File.WriteAllText(temp, text, new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
            return true;
        }

        public const string PackagesLock = "Packages/packages-lock.json";
        /// <summary>The packages whose shader code the wall shader includes: not in the shader file's own hash, and a
        /// package can be updated without the Unity version.</summary>
        public static readonly string[] ShaderPackages =
        {
            "com.unity.render-pipelines.core", "com.unity.render-pipelines.universal", "com.unity.render-pipelines.universal-config",
        };

        /// <summary>"name version source hash" of each shader package in a packages-lock.json (a built-in package has no
        /// hash); throws when one is not there.</summary>
        public static string PackageVersions(string lockJson) => string.Join(" ", ShaderPackages.Select(p => PackageVersion(lockJson, p)));

        static string PackageVersion(string lockJson, string package)
        {
            // the package's own entry is an object; as another package's dependency its value is a string
            Match start = Regex.Match(lockJson, "\"" + Regex.Escape(package) + "\"\\s*:\\s*\\{");
            string entry = null;
            if (start.Success)
            {
                int depth = 0;
                for (int i = start.Index + start.Length - 1; i < lockJson.Length && entry == null; i++)
                {
                    if (lockJson[i] == '{') depth++;
                    else if (lockJson[i] == '}' && --depth == 0) entry = lockJson.Substring(start.Index, i + 1 - start.Index);
                }
            }
            string Field(string name) => entry == null ? "" : Regex.Match(entry, "\"" + name + "\"\\s*:\\s*\"([^\"]*)\"").Groups[1].Value;
            string version = Field("version");
            if (version == "") throw new FormatException($"{PackagesLock}: no version of {package}.");
            return $"{package} {version} {Field("source")} {Field("hash")}".TrimEnd();
        }

        public static string Format(Color c) =>
            string.Join(" ", new[] { c.r, c.g, c.b }.Select(v => v.ToString("G9", CultureInfo.InvariantCulture)));

        public static Color ParseColor(Record record, bool night)
        {
            string text = night ? record.night : record.day;
            string[] parts = (text ?? "").Split(' ');
            var v = new float[3];
            bool ok = parts.Length == 3;
            for (int i = 0; ok && i < 3; i++)
                ok = float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v[i]) && float.IsFinite(v[i]);
            if (!ok) throw new FormatException($"{DataPath}: {record.level} {record.glyph}: bad {(night ? "night" : "day")} value '{text}'.");
            return new Color(v[0], v[1], v[2], 1f);
        }
    }
}
