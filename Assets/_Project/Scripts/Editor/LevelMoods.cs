using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using NullSpace.Rendering;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// S11 W1 per-level visual mood (contract S11_Integration_Plan §6.2): optional overrides of
    /// <see cref="LevelStyleSettings"/> for one level. A field left null keeps the style's value.
    /// </summary>
    public sealed class LevelMood
    {
        public string LevelId;
        public float? SunElevation, SunAzimuthFromEast, SunIntensity, WarmMid, WarmHigh, RoomLampIntensity, SkylightIntensity,
            VistaDensity, SkylightScale, OutlineWidth, AmbientUp, FilmSee;

        /// <summary>Overrides that feed generated materials, the sky or the volume profile (need per-level copies of them).</summary>
        public bool ChangesSharedAssets =>
            SunElevation != null || SunAzimuthFromEast != null || WarmMid != null || WarmHigh != null || AmbientUp != null
            || OutlineWidth != null || FilmSee != null;

        public bool IsEmpty =>
            SunElevation == null && SunAzimuthFromEast == null && SunIntensity == null && WarmMid == null && WarmHigh == null
            && RoomLampIntensity == null && SkylightIntensity == null && VistaDensity == null && SkylightScale == null
            && OutlineWidth == null && AmbientUp == null && FilmSee == null;

        /// <summary>Vista block-count multiplier (1 = unchanged).</summary>
        public float VistaDensityOrDefault => VistaDensity ?? 1f;
        /// <summary>Decorative skylight area multiplier (1 = unchanged).</summary>
        public float SkylightScaleOrDefault => SkylightScale ?? 1f;
        /// <summary>
        /// How much of the partner room an open film shows from a distance (SHD_MembraneView _See; the style's 0.72 when
        /// null). Within 1.6 m of the film it is always clear glass. Ch1 playtest v1 I4: the shed's doors gave the hall away
        /// from across the yard, so 1-02 shows only a faint hint until you are at the door.
        /// </summary>
        public float FilmSeeOrDefault(float styleDefault) => FilmSee ?? styleDefault;

        /// <summary>
        /// A copy of <paramref name="baseline"/> with this mood's overrides (not an asset; generator use only). warmMid /
        /// warmHigh / ambientUp also scale the matching per-material overrides by the same ratio (see body).
        /// </summary>
        public LevelStyleSettings Apply(LevelStyleSettings baseline)
        {
            LevelStyleSettings s = UnityEngine.Object.Instantiate(baseline);
            s.name = baseline.name + "_" + LevelId;
            if (SunElevation != null) s.sunElevation = SunElevation.Value;
            if (SunAzimuthFromEast != null) s.sunAzimuthFromEast = SunAzimuthFromEast.Value;
            if (SunIntensity != null) s.sunIntensity = SunIntensity.Value;
            // Warmth / ambient are level-wide: the per-material overrides of the settings (wall / floor / shade warmth,
            // floor ambient) scale by the same ratio as the base value, so "warmMid 0.3" warms every lit plane.
            float Ratio(float v, float b) => b > 1e-4f ? v / b : 1f;
            float Scale(float field, float k, float max) => field < 0f ? field : Mathf.Clamp(field * k, 0f, max);
            if (WarmMid != null)
            {
                float k = Ratio(WarmMid.Value, baseline.warmMid);
                s.warmMid = WarmMid.Value;
                s.wallWarmMid = Scale(baseline.wallWarmMid, k, 0.6f);
                s.wallWarmShade = Scale(baseline.wallWarmShade, k, 0.6f);
                s.ceilingWarmShade = Scale(baseline.ceilingWarmShade, k, 0.6f);
                s.floorWarmShade = Scale(baseline.floorWarmShade, k, 0.6f);
            }
            if (WarmHigh != null)
            {
                s.warmHigh = WarmHigh.Value;
                s.floorWarmHigh = Scale(baseline.floorWarmHigh, Ratio(WarmHigh.Value, baseline.warmHigh), 0.6f);
            }
            if (RoomLampIntensity != null) s.roomLampIntensity = RoomLampIntensity.Value;
            if (SkylightIntensity != null) s.skylightIntensity = SkylightIntensity.Value;
            if (OutlineWidth != null) s.outlineWidth = OutlineWidth.Value;
            if (AmbientUp != null)
            {
                s.ambientUp = AmbientUp.Value;
                s.floorAmbient = Scale(baseline.floorAmbient, Ratio(AmbientUp.Value, baseline.ambientUp), 1f);
            }
            return s;
        }
    }

    /// <summary>
    /// Loader / validator for <c>Assets/_Project/Data/Styles/LevelMoods.json</c> (S11 §6.2):
    /// <c>{"levels":[{"levelId": "...", "sunElevation": 55, ...}]}</c>. Pure C# (no assets touched), so EditMode tests
    /// can feed it strings. Any problem — unknown key, wrong type, value out of range, missing / duplicate levelId,
    /// malformed JSON — throws <see cref="FormatException"/> naming the level and key; the generator lets it fail the run.
    /// </summary>
    public static class LevelMoods
    {
        public const string DefaultPath = "Assets/_Project/Data/Styles/LevelMoods.json";

        /// <summary>The allowed keys with their inclusive ranges (contract §6.2; ranges not given there are sanity bounds).</summary>
        public static readonly IReadOnlyDictionary<string, Vector2> Ranges = new Dictionary<string, Vector2>
        {
            { "sunElevation", new Vector2(5f, 85f) },
            { "sunAzimuthFromEast", new Vector2(-180f, 360f) },
            { "sunIntensity", new Vector2(0f, 12f) },
            { "warmMid", new Vector2(0f, 0.6f) },
            { "warmHigh", new Vector2(0f, 0.6f) },
            { "roomLampIntensity", new Vector2(0f, 60f) },
            { "skylightIntensity", new Vector2(0f, 40f) },
            { "vistaDensity", new Vector2(0.3f, 1.2f) },
            { "skylightScale", new Vector2(0.8f, 1.5f) },
            { "outlineWidth", new Vector2(0.5f, 4f) },
            { "ambientUp", new Vector2(0f, 1f) },
            { "filmSee", new Vector2(0f, 1f) },
        };

        /// <summary>Reads and validates <paramref name="path"/> (default <see cref="DefaultPath"/>); a missing file = no moods.</summary>
        public static Dictionary<string, LevelMood> Load(string path = DefaultPath)
        {
            if (!File.Exists(path)) return new Dictionary<string, LevelMood>();
            try
            {
                return Parse(File.ReadAllText(path));
            }
            catch (FormatException e)
            {
                throw new FormatException($"{path}: {e.Message}", e);
            }
        }

        /// <summary>Parses and validates a mood table; throws <see cref="FormatException"/> on any problem.</summary>
        public static Dictionary<string, LevelMood> Parse(string json)
        {
            object root = new MiniJson(json).ParseDocument();
            if (!(root is Dictionary<string, object> top)) throw new FormatException("top level must be an object");
            foreach (string key in top.Keys)
                if (key != "levels") throw new FormatException($"unknown top-level key '{key}' (only 'levels')");
            var result = new Dictionary<string, LevelMood>();
            if (!top.TryGetValue("levels", out object levelsObj)) return result;
            if (!(levelsObj is List<object> levels)) throw new FormatException("'levels' must be an array");
            for (int i = 0; i < levels.Count; i++)
            {
                if (!(levels[i] is Dictionary<string, object> entry)) throw new FormatException($"levels[{i}] must be an object");
                if (!entry.TryGetValue("levelId", out object idObj) || !(idObj is string id) || string.IsNullOrWhiteSpace(id))
                    throw new FormatException($"levels[{i}] needs a string 'levelId'");
                if (result.ContainsKey(id)) throw new FormatException($"duplicate levelId '{id}'");
                var mood = new LevelMood { LevelId = id };
                foreach (KeyValuePair<string, object> kv in entry)
                {
                    if (kv.Key == "levelId") continue;
                    if (!Ranges.TryGetValue(kv.Key, out Vector2 range))
                        throw new FormatException($"{id}: unknown key '{kv.Key}' (allowed: {string.Join(", ", Ranges.Keys)})");
                    if (!(kv.Value is double d) || double.IsNaN(d) || double.IsInfinity(d))
                        throw new FormatException($"{id}: '{kv.Key}' must be a number");
                    float v = (float)d;
                    if (v < range.x || v > range.y)
                        throw new FormatException($"{id}: '{kv.Key}' = {v.ToString(CultureInfo.InvariantCulture)} is outside " +
                                                  $"[{range.x.ToString(CultureInfo.InvariantCulture)}, {range.y.ToString(CultureInfo.InvariantCulture)}]");
                    Set(mood, kv.Key, v);
                }
                result[id] = mood;
            }
            return result;
        }

        static void Set(LevelMood m, string key, float v)
        {
            switch (key)
            {
                case "sunElevation": m.SunElevation = v; break;
                case "sunAzimuthFromEast": m.SunAzimuthFromEast = v; break;
                case "sunIntensity": m.SunIntensity = v; break;
                case "warmMid": m.WarmMid = v; break;
                case "warmHigh": m.WarmHigh = v; break;
                case "roomLampIntensity": m.RoomLampIntensity = v; break;
                case "skylightIntensity": m.SkylightIntensity = v; break;
                case "vistaDensity": m.VistaDensity = v; break;
                case "skylightScale": m.SkylightScale = v; break;
                case "outlineWidth": m.OutlineWidth = v; break;
                case "ambientUp": m.AmbientUp = v; break;
                case "filmSee": m.FilmSee = v; break;
                default: throw new FormatException($"unknown key '{key}'");
            }
        }

        /// <summary>Minimal strict JSON reader: objects, arrays, strings, numbers, true / false / null.</summary>
        sealed class MiniJson
        {
            readonly string m_Text;
            int m_Pos;

            public MiniJson(string text) => m_Text = text ?? "";

            public object ParseDocument()
            {
                object value = Value();
                Skip();
                if (m_Pos != m_Text.Length) Fail("trailing characters");
                return value;
            }

            void Fail(string what) => throw new FormatException($"malformed JSON at {m_Pos}: {what}");

            void Skip()
            {
                while (m_Pos < m_Text.Length && char.IsWhiteSpace(m_Text[m_Pos])) m_Pos++;
            }

            char Peek()
            {
                Skip();
                if (m_Pos >= m_Text.Length) Fail("unexpected end");
                return m_Text[m_Pos];
            }

            void Expect(char c)
            {
                if (Peek() != c) Fail($"expected '{c}'");
                m_Pos++;
            }

            object Value()
            {
                char c = Peek();
                if (c == '{') return Object();
                if (c == '[') return Array();
                if (c == '"') return String();
                if (c == '-' || char.IsDigit(c)) return Number();
                if (Word("true")) return true;
                if (Word("false")) return false;
                if (Word("null")) return null;
                Fail($"unexpected '{c}'");
                return null;
            }

            bool Word(string w)
            {
                if (string.CompareOrdinal(m_Text, m_Pos, w, 0, w.Length) != 0) return false;
                m_Pos += w.Length;
                return true;
            }

            Dictionary<string, object> Object()
            {
                var d = new Dictionary<string, object>();
                Expect('{');
                if (Peek() == '}') { m_Pos++; return d; }
                while (true)
                {
                    if (Peek() != '"') Fail("expected a key");
                    string key = String();
                    if (d.ContainsKey(key)) Fail($"duplicate key '{key}'");
                    Expect(':');
                    d[key] = Value();
                    char c = Peek();
                    m_Pos++;
                    if (c == '}') return d;
                    if (c != ',') Fail("expected ',' or '}'");
                }
            }

            List<object> Array()
            {
                var list = new List<object>();
                Expect('[');
                if (Peek() == ']') { m_Pos++; return list; }
                while (true)
                {
                    list.Add(Value());
                    char c = Peek();
                    m_Pos++;
                    if (c == ']') return list;
                    if (c != ',') Fail("expected ',' or ']'");
                }
            }

            string String()
            {
                Expect('"');
                var sb = new StringBuilder();
                while (m_Pos < m_Text.Length)
                {
                    char c = m_Text[m_Pos++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    if (m_Pos >= m_Text.Length) break;
                    char e = m_Text[m_Pos++];
                    switch (e)
                    {
                        case '"': case '\\': case '/': sb.Append(e); break;
                        case 'n': sb.Append('\n'); break;
                        case 't': sb.Append('\t'); break;
                        case 'r': sb.Append('\r'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'u':
                            if (m_Pos + 4 > m_Text.Length) Fail("bad \\u escape");
                            sb.Append((char)int.Parse(m_Text.Substring(m_Pos, 4), NumberStyles.HexNumber));
                            m_Pos += 4;
                            break;
                        default: Fail($"bad escape '\\{e}'"); break;
                    }
                }
                Fail("unterminated string");
                return null;
            }

            double Number()
            {
                int start = m_Pos;
                while (m_Pos < m_Text.Length && "+-0123456789.eE".IndexOf(m_Text[m_Pos]) >= 0) m_Pos++;
                if (!double.TryParse(m_Text.Substring(start, m_Pos - start), NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                    Fail("bad number");
                return d;
            }
        }
    }
}
