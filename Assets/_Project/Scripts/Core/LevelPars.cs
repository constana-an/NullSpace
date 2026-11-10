using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;

namespace NullSpace.Core
{
    /// <summary>Minimum counted moves per level, loaded once from Resources/LevelPars.json.</summary>
    public static class LevelPars
    {
        static Dictionary<string, int> s_Pars;
        static readonly Regex s_Entry = new Regex(@"\{[^{}]*\}");
        static readonly Regex s_Pair = new Regex(@"""(?<key>[^""]+)""\s*:\s*(?<value>""[^""]*""|-?\d+)");

        public static bool TryGetPar(string levelId, out int par)
        {
            if (s_Pars == null)
            {
                s_Pars = new Dictionary<string, int>();
                var asset = Resources.Load<TextAsset>("LevelPars");
                if (asset == null) Debug.LogError($"LevelPars: {levelId}: missing Resources/LevelPars.json.");
                else
                {
                    try { s_Pars = Parse(asset.text); }
                    catch (FormatException error) { Debug.LogError(error.Message); }
                }
            }
            par = -1;
            return levelId != null && s_Pars.TryGetValue(levelId, out par);
        }

        /// <summary>Pure parser for the flat table. Invalid entries throw with their levelId in the message.</summary>
        public static Dictionary<string, int> Parse(string json)
        {
            Match outer = Regex.Match(json ?? "", @"^\s*\{\s*""levels""\s*:\s*\[(?<body>[\s\S]*)\]\s*\}\s*$");
            if (!outer.Success)
            {
                Match hint = Regex.Match(json ?? "", @"""levelId""\s*:\s*""([^""]*)""");
                throw Invalid(hint.Success ? hint.Groups[1].Value : "<table>", "expected a levels array");
            }
            string body = outer.Groups["body"].Value;
            var pars = new Dictionary<string, int>(StringComparer.Ordinal);
            int end = 0;
            string where = "<entry without levelId>";
            foreach (Match entry in s_Entry.Matches(body))
            {
                Match id = Regex.Match(entry.Value, @"""levelId""\s*:\s*""([^""]*)""");
                where = id.Success ? id.Groups[1].Value : "<entry without levelId>";
                string gap = body.Substring(end, entry.Index - end).Trim();
                if (gap != (pars.Count == 0 ? "" : ",")) throw Invalid(where, "invalid entry separator");
                end = entry.Index + entry.Length;
                string fields = entry.Value.Substring(1, entry.Length - 2);
                var values = new Dictionary<string, string>();
                int fieldEnd = 0;
                foreach (Match pair in s_Pair.Matches(fields))
                {
                    string key = pair.Groups["key"].Value;
                    if (key != "levelId" && key != "parMoves" && key != "source")
                        throw Invalid(where, $"unknown key '{key}'");
                    if (values.ContainsKey(key)) throw Invalid(where, $"duplicate key '{key}'");
                    if (fields.Substring(fieldEnd, pair.Index - fieldEnd).Trim() != (values.Count == 0 ? "" : ","))
                        throw Invalid(where, $"invalid value before '{key}'");
                    fieldEnd = pair.Index + pair.Length;
                    values.Add(key, pair.Groups["value"].Value);
                }
                if (fields.Substring(fieldEnd).Trim().Length != 0) throw Invalid(where, "invalid entry value");
                if (!id.Success || where.Length == 0) throw Invalid(where, "missing levelId");
                if (!values.TryGetValue("parMoves", out string raw)
                    || !int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out int par))
                    throw Invalid(where, "parMoves must be a nonnegative integer");
                if (!values.TryGetValue("source", out string source) || (source != "\"solver\"" && source != "\"autoplay\""))
                    throw Invalid(where, "source must be solver or autoplay");
                if (pars.ContainsKey(where)) throw Invalid(where, "duplicate levelId");
                pars.Add(where, par);
            }
            if (body.Substring(end).Trim().Length != 0) throw Invalid(where, "invalid levels entry");
            return pars;
        }

        static FormatException Invalid(string levelId, string reason) => new FormatException($"LevelPars: {levelId}: {reason}.");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Pars = null;
    }
}
