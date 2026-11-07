using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace NullSpace.Audio
{
    /// <summary>One level's ambient-layer mood (S11 §6.3). Unset fields hold the baseline (S8C) values.</summary>
    public readonly struct LevelAudioMood
    {
        public readonly string LevelId;       // null = baseline (level not in the table, main menu, sandboxes)
        public readonly float DroneGain;      // 0..1, base level of the drone (baseline 0.5)
        public readonly float DroneHz;        // 40..70, drone fundamental (baseline 52)
        public readonly float WindGain;       // 0..1, base level of the wind bed (baseline 0.22)
        public readonly float WindCutoffHz;   // 400..2400, wind bed low-pass centre (baseline 420)
        public readonly float FadeInSeconds;  // >= 1, fade-in when the layers (re)start (baseline 2.5)

        public LevelAudioMood(string levelId, float droneGain, float droneHz, float windGain, float windCutoffHz,
            float fadeInSeconds)
        {
            LevelId = levelId;
            DroneGain = droneGain;
            DroneHz = droneHz;
            WindGain = windGain;
            WindCutoffHz = windCutoffHz;
            FadeInSeconds = fadeInSeconds;
        }

        public static LevelAudioMood Baseline => new LevelAudioMood(null, LevelAudioMoods.DefaultDroneGain,
            LevelAudioMoods.DefaultDroneHz, LevelAudioMoods.DefaultWindGain, LevelAudioMoods.DefaultWindCutoffHz,
            LevelAudioMoods.DefaultFadeInSeconds);
    }

    /// <summary>
    /// S11 §6.3 per-level audio mood table: <c>Resources/LevelAudioMoods.json</c>,
    /// <c>{"levels":[{"levelId":..., "droneGain", "droneHz", "windGain", "windCutoffHz", "fadeInSeconds"}]}</c>.
    /// Every field but levelId may be omitted (= baseline). <see cref="Parse"/> is pure and throws
    /// <see cref="FormatException"/> naming the level and key for unknown keys, out-of-range values, missing or
    /// duplicate ids. <see cref="For"/> reads the shipped table once (an invalid file logs an error and falls back to
    /// the baseline for every level).
    /// </summary>
    public static class LevelAudioMoods
    {
        public const string ResourcePath = "LevelAudioMoods";
        public const float DefaultDroneGain = 0.5f, DefaultDroneHz = 52f, DefaultWindGain = 0.22f;
        public const float DefaultWindCutoffHz = 420f, DefaultFadeInSeconds = 2.5f;
        public const float MinDroneHz = 40f, MaxDroneHz = 70f, MinWindCutoffHz = 400f, MaxWindCutoffHz = 2400f;
        public const float MinFadeInSeconds = 1f;

        static readonly string[] s_Keys = { "levels", "levelId", "droneGain", "droneHz", "windGain", "windCutoffHz", "fadeInSeconds" };
        static Dictionary<string, LevelAudioMood> s_Table;

        static readonly Regex s_Entry = new Regex(@"\{([^{}]*)\}");
        static readonly Regex s_Pair = new Regex(@"""(\w+)""\s*:\s*(""[^""]*""|[-+0-9.eE]+|true|false|null)");

        /// <summary>Parse and validate a table; throws <see cref="FormatException"/> with a readable reason.</summary>
        public static Dictionary<string, LevelAudioMood> Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) throw new FormatException("LevelAudioMoods: empty JSON.");
            int levels = json.IndexOf("\"levels\"", StringComparison.Ordinal);
            int open = levels < 0 ? -1 : json.IndexOf('[', levels);
            int close = open < 0 ? -1 : json.LastIndexOf(']');
            if (open < 0 || close < open) throw new FormatException("LevelAudioMoods: missing \"levels\" array.");
            string body = json.Substring(open + 1, close - open - 1);
            // Keys outside the entries (top level): only "levels" is allowed. Keys inside entries are checked per level
            // below so the message can name the level.
            foreach (Match key in Regex.Matches(json.Substring(0, open) + json.Substring(close + 1), "\"([^\"]+)\"\\s*:"))
                if (key.Groups[1].Value != "levels")
                    throw new FormatException($"LevelAudioMoods: unknown top-level key \"{key.Groups[1].Value}\".");

            var table = new Dictionary<string, LevelAudioMood>();
            foreach (Match entry in s_Entry.Matches(body))
            {
                // The table is flat: one object per level, string / number values only.
                var values = new Dictionary<string, string>();
                Match hint = Regex.Match(entry.Groups[1].Value, "\"levelId\"\\s*:\\s*\"([^\"]*)\"");
                string where = hint.Success ? hint.Groups[1].Value : "<entry without levelId>";
                foreach (Match pair in s_Pair.Matches(entry.Groups[1].Value))
                {
                    string name = pair.Groups[1].Value;
                    if (name == "levels" || Array.IndexOf(s_Keys, name) < 0)
                        throw new FormatException($"LevelAudioMoods: {where}: unknown key \"{name}\" (allowed: {string.Join(", ", s_Keys)}).");
                    if (values.ContainsKey(name))
                        throw new FormatException($"LevelAudioMoods: {where}: key \"{name}\" repeated in one entry.");
                    values[name] = pair.Groups[2].Value;
                }
                if (!values.TryGetValue("levelId", out string rawId) || rawId.Length < 3 || rawId[0] != '"')
                    throw new FormatException("LevelAudioMoods: every entry needs a string \"levelId\".");
                string id = rawId.Substring(1, rawId.Length - 2);
                if (id.Length == 0) throw new FormatException("LevelAudioMoods: empty \"levelId\".");
                if (table.ContainsKey(id)) throw new FormatException($"LevelAudioMoods: duplicate levelId \"{id}\".");
                table[id] = new LevelAudioMood(id,
                    Field(id, "droneGain", values, DefaultDroneGain, 0f, 1f),
                    Field(id, "droneHz", values, DefaultDroneHz, MinDroneHz, MaxDroneHz),
                    Field(id, "windGain", values, DefaultWindGain, 0f, 1f),
                    Field(id, "windCutoffHz", values, DefaultWindCutoffHz, MinWindCutoffHz, MaxWindCutoffHz),
                    Field(id, "fadeInSeconds", values, DefaultFadeInSeconds, MinFadeInSeconds, float.PositiveInfinity));
            }
            if (s_Entry.Matches(body).Count == 0 && body.Trim().Length > 0)
                throw new FormatException("LevelAudioMoods: \"levels\" must be an array of objects.");
            return table;
        }

        static float Field(string levelId, string key, Dictionary<string, string> values, float baseline, float min, float max)
        {
            if (!values.TryGetValue(key, out string raw)) return baseline;
            if (!float.TryParse(raw, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float value))
                throw new FormatException($"LevelAudioMoods: {levelId}.{key} = {raw} is not a number.");
            if (float.IsNaN(value) || float.IsInfinity(value) || value < min || value > max)
                throw new FormatException($"LevelAudioMoods: {levelId}.{key} = {value} is out of range " +
                                          (float.IsPositiveInfinity(max) ? $"(>= {min})." : $"[{min}, {max}]."));
            return value;
        }

        /// <summary>The mood for <paramref name="levelId"/>; <see cref="LevelAudioMood.Baseline"/> when not listed.</summary>
        public static LevelAudioMood For(string levelId)
        {
            EnsureLoaded();
            return levelId != null && s_Table.TryGetValue(levelId, out LevelAudioMood mood) ? mood : LevelAudioMood.Baseline;
        }

        /// <summary>Level ids listed in the shipped table (tests).</summary>
        public static IEnumerable<string> LevelIds
        {
            get { EnsureLoaded(); return s_Table.Keys; }
        }

        static void EnsureLoaded()
        {
            if (s_Table != null) return;
            s_Table = new Dictionary<string, LevelAudioMood>();
            var asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset == null) return; // no table = baseline everywhere
            try { s_Table = Parse(asset.text); }
            catch (FormatException e) { Debug.LogError("[Audio] " + e.Message + " Using the baseline mood."); }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Table = null;
    }
}
