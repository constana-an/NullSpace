using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// c5-look3 round 3: H1's wing marks (BoulleeRooms.json look2 parts of Room_H1 and Room_H1@Night) stay where they may
    /// be: clear of c5-flow's night star map over the north door (H1 local x -3.00..2.65, y 10.85..15.30, plus 0.3 m),
    /// between the giant pilasters (x -6.4 / +5.1 on the north wall), under the entablature (y 15.6), at most 0.16 m proud
    /// of the wall (no colliders anywhere: the presentation contract), and off the door surrounds (|u| 1.52 round a door
    /// centre, up to the cornice).
    /// </summary>
    public class BoulleeHallWingMarksTests
    {
        const string Path_ = "Assets/_Project/Data/Styles/BoulleeRooms.json";
        const float Half = 16f, Entablature = 15.6f, MaxProud = 0.16f, Margin = 0.3f;
        static readonly Rect StarMap = Rect.MinMaxRect(-3.00f, 10.85f, 2.65f, 15.30f);

        struct Mark { public string Id, Wall; public Rect Face; public float Proud; }

        [TestCase("Room_H1")]
        [TestCase("Room_H1@Night")]
        public void WingMarks_StayInTheirPlaces(string roomId)
        {
            List<Mark> marks = Marks(roomId);
            Assert.That(marks.Count, Is.GreaterThan(10), "the hall has its wing marks");
            var walls = new HashSet<string>();
            foreach (Mark m in marks)
            {
                walls.Add(m.Wall);
                Assert.That(m.Proud, Is.LessThanOrEqualTo(MaxProud + 1e-4f), $"{m.Id}: proud {m.Proud}");
                Assert.That(m.Face.yMax, Is.LessThan(Entablature), $"{m.Id}: under the entablature");
                Assert.That(m.Face.yMin, Is.GreaterThanOrEqualTo(9f - 1e-4f), $"{m.Id}: on the landing's level, not in the pit");
                if (m.Wall == "North")
                {
                    Rect keep = Rect.MinMaxRect(StarMap.xMin - Margin, StarMap.yMin - Margin, StarMap.xMax + Margin, StarMap.yMax + Margin);
                    Assert.That(m.Face.Overlaps(keep), Is.False, $"{m.Id} {m.Face} keeps {Margin} m off the star map {StarMap}");
                    Assert.That(m.Face.xMin, Is.GreaterThan(-6.4f), $"{m.Id}: inside the west pilaster");
                    Assert.That(m.Face.xMax, Is.LessThan(5.1f), $"{m.Id}: inside the east pilaster");
                }
                foreach (float door in Doors(m.Wall))
                {
                    Rect surround = Rect.MinMaxRect(door - 1.52f, 9f, door + 1.52f, 12.37f);
                    Assert.That(m.Face.Overlaps(surround), Is.False, $"{m.Id} {m.Face} off the door surround at {door}");
                }
            }
            Assert.That(walls, Is.SupersetOf(new[] { "North", "East", "South", "West" }), "every wing door has its mark");
        }

        static IEnumerable<float> Doors(string wall) =>
            wall == "South" ? new[] { 0f, 11f } : new[] { 0f };   // Socket_H1_S / _D, else the wall's centre door

        static List<Mark> Marks(string roomId)
        {
            object root = new Json(File.ReadAllText(Path_)).Value();
            var rooms = (List<object>)((Dictionary<string, object>)root)["rooms"];
            foreach (object o in rooms)
            {
                var e = (Dictionary<string, object>)o;
                if ((string)e["roomId"] != roomId) continue;
                var outList = new List<Mark>();
                if (!e.TryGetValue("look2", out object parts)) return outList;
                foreach (object po in (List<object>)parts)
                {
                    var p = (Dictionary<string, object>)po;
                    string id = (string)p["id"];
                    if (!id.StartsWith("H1Wing_") && !id.StartsWith("H1Moon_")) continue;
                    outList.Add(ToMark(id, p));
                }
                return outList;
            }
            throw new AssertionException(roomId + " has no entry");
        }

        static float F(object o) => Convert.ToSingle(o, CultureInfo.InvariantCulture);
        static float[] A(object o) { var l = (List<object>)o; var r = new float[l.Count]; for (int i = 0; i < r.Length; i++) r[i] = F(l[i]); return r; }

        static Mark ToMark(string id, Dictionary<string, object> p)
        {
            string type = (string)p["type"];
            if (type == "box")
            {
                float[] lo = A(p["lo"]), hi = A(p["hi"]);
                string wall; float u0, u1, d;
                if (Mathf.Abs(Mathf.Abs(lo[2]) - Half) < 0.5f || Mathf.Abs(Mathf.Abs(hi[2]) - Half) < 0.5f)
                { wall = lo[2] > 0 ? "North" : "South"; u0 = lo[0]; u1 = hi[0]; d = hi[2] - lo[2]; }
                else { wall = lo[0] > 0 ? "East" : "West"; u0 = lo[2]; u1 = hi[2]; d = hi[0] - lo[0]; }
                return new Mark { Id = id, Wall = wall, Face = Rect.MinMaxRect(u0, lo[1], u1, hi[1]), Proud = d };
            }
            if (type == "carve")
            {
                float w = F(p["width"]) * 0.5f, xMin = 1e9f, xMax = -1e9f, yMin = 1e9f, yMax = -1e9f;
                foreach (object so in (List<object>)p["strokes"])
                {
                    float[] s = A(so);
                    xMin = Mathf.Min(xMin, Mathf.Min(s[0], s[2]) - w); xMax = Mathf.Max(xMax, Mathf.Max(s[0], s[2]) + w);
                    yMin = Mathf.Min(yMin, Mathf.Min(s[1], s[3]) - w); yMax = Mathf.Max(yMax, Mathf.Max(s[1], s[3]) + w);
                }
                return new Mark { Id = id, Wall = (string)p["wall"], Face = Rect.MinMaxRect(xMin, yMin, xMax, yMax), Proud = F(p["proud"]) };
            }
            if (type == "lattice")
            {
                float[] u = A(p["u"]), v = A(p["v"]);
                const float frame = 0.12f;   // blook2.lattice default frame; depth 0.09 + 0.02 (its frame) proud
                return new Mark { Id = id, Wall = (string)p["wall"], Face = Rect.MinMaxRect(u[0] - frame, v[0] - frame, u[1] + frame, v[1] + frame), Proud = 0.11f };
            }
            throw new AssertionException($"{id}: unchecked look2 type {type}");
        }

        /// <summary>A minimal JSON reader (objects, arrays, strings, numbers, true / false / null).</summary>
        sealed class Json
        {
            readonly string m_S; int m_I;
            public Json(string s) { m_S = s; }
            void Ws() { while (m_I < m_S.Length && char.IsWhiteSpace(m_S[m_I])) m_I++; }
            public object Value()
            {
                Ws();
                char c = m_S[m_I];
                if (c == '{')
                {
                    var d = new Dictionary<string, object>(); m_I++; Ws();
                    if (m_S[m_I] == '}') { m_I++; return d; }
                    while (true) { Ws(); string k = (string)Value(); Ws(); m_I++; d[k] = Value(); Ws(); if (m_S[m_I++] == '}') return d; }
                }
                if (c == '[')
                {
                    var l = new List<object>(); m_I++; Ws();
                    if (m_S[m_I] == ']') { m_I++; return l; }
                    while (true) { l.Add(Value()); Ws(); if (m_S[m_I++] == ']') return l; }
                }
                if (c == '"')
                {
                    int j = ++m_I; while (m_S[m_I] != '"') m_I += m_S[m_I] == '\\' ? 2 : 1;
                    return Regex.Unescape(m_S.Substring(j, m_I++ - j));
                }
                if (m_S.Substring(m_I).StartsWith("true")) { m_I += 4; return true; }
                if (m_S.Substring(m_I).StartsWith("false")) { m_I += 5; return false; }
                if (m_S.Substring(m_I).StartsWith("null")) { m_I += 4; return null; }
                int k0 = m_I; while (m_I < m_S.Length && "+-0123456789.eE".IndexOf(m_S[m_I]) >= 0) m_I++;
                return double.Parse(m_S.Substring(k0, m_I - k0), CultureInfo.InvariantCulture);
            }
        }
    }
}
