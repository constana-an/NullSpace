using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// The checked-in wall light of chapter 5's marks (<see cref="DataPath"/>), one record per level and mark, each with
    /// the key of what it was measured from (<see cref="GlyphFillBake"/>). A record is used only while its key is the
    /// current one; otherwise the mark is measured again, or, without a graphics device, generation fails.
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

        /// <summary>Writes the file when its text changes.</summary>
        public static bool Save(List<Record> records, string path = DataPath)
        {
            string text = ToJson(records);
            if (File.Exists(path) && File.ReadAllText(path) == text) return false;
            File.WriteAllText(path, text, new UTF8Encoding(false));
            return true;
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
