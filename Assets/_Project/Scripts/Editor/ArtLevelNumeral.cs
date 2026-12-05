using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Rooms;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Step 2D (D1, option A): the level's number painted wall-size in the dusk colour on one wall of one room, so each
    /// level has a mark of its own at a glance. Where it goes is art data (<c>Data/Styles/LevelNumerals.json</c>:
    /// room, wall, offset along the wall as for doors, text, cap height), not level data. Decor only: one renderer
    /// named <see cref="ObjectName"/> under the room's Geometry, no collider, no shadow, not a bake input.
    /// The figures are their own strokes with mitred joints (the sign glyph kit is drawn for 0.2-0.6 m plates and
    /// shows ragged joints at this size).
    /// </summary>
    public static class ArtLevelNumeral
    {
        public const string DataPath = "Assets/_Project/Data/Styles/LevelNumerals.json";
        /// <summary>
        /// Rows that replace (same levelId) or add to <see cref="DataPath"/>: the merged chapter 1 (2026-12-02). A separate
        /// file because the whole of <see cref="DataPath"/> is a chapter-3 compiled-room hash input
        /// (<see cref="ComicCompiledStyle.RoomScripts"/>): any edit there makes every comic room stale.
        /// </summary>
        public const string OverridesPath = "Assets/_Project/Data/Styles/LevelNumerals_C1M.json";
        public const string ObjectName = "LevelNumeral";
        /// <summary>Stroke width, glyph box width and advance, all per cap height.</summary>
        public const float Stroke = 0.15f, BoxWidth = 4f / 6f, Advance = 0.86f;
        /// <summary>Stands this far off the wall plane: clear of the 2 cm panel relief.</summary>
        public const float Lift = 0.03f;
        const float MitreLimit = 1.6f; // sharper joints are blunted: a full mitre pokes out of the figure box

        [Serializable]
        public class Entry
        {
            public string levelId, roomId, wall, text;
            public float offset;
            public float height = 1.7f;
            public float centreY = 2.35f;
        }

        [Serializable]
        class Table { public List<Entry> numerals = new List<Entry>(); }

        /// <summary>The shipped table: <see cref="DataPath"/> with <see cref="OverridesPath"/> applied by levelId.</summary>
        public static List<Entry> Load()
        {
            List<Entry> table = Load(DataPath);
            foreach (Entry e in Load(OverridesPath))
            {
                int at = table.FindIndex(n => n.levelId == e.levelId);
                if (at >= 0) table[at] = e;
                else table.Add(e);
            }
            return table;
        }

        public static List<Entry> Load(string path)
        {
            if (!File.Exists(path)) return new List<Entry>();
            Table t = JsonUtility.FromJson<Table>(File.ReadAllText(path));
            var seen = new HashSet<string>();
            foreach (Entry e in t.numerals)
            {
                string where = $"LevelNumerals.json: level '{e.levelId}'";
                if (string.IsNullOrEmpty(e.levelId) || !seen.Add(e.levelId)) throw new InvalidOperationException($"{where}: missing or duplicate levelId.");
                if (string.IsNullOrEmpty(e.text) || e.text.Any(c => !Glyphs.ContainsKey(c))) throw new InvalidOperationException($"{where}: text '{e.text}' uses a figure that is not drawn ({string.Join("", Glyphs.Keys)}).");
                if (!Enum.TryParse(e.wall, out WallSide side) || !Walls.Contains(side)) throw new InvalidOperationException($"{where}: wall '{e.wall}' must be North, South, East or West.");
                if (e.height <= 0f) e.height = 1.7f;
                if (e.centreY <= 0f) e.centreY = 2.35f;
            }
            return t.numerals;
        }

        static readonly WallSide[] Walls = { WallSide.North, WallSide.South, WallSide.East, WallSide.West };

        /// <summary>Builds the numeral of <paramref name="ctx"/>'s level, if the table has one. Returns it (or null).</summary>
        public static GameObject Build(LevelBuildContext ctx, Material material, IEnumerable<Entry> table = null)
        {
            Entry e = (table ?? Load()).FirstOrDefault(n => n.levelId == ctx.Level.levelId);
            if (e == null) return null;
            RoomLayout room = ctx.Level.rooms.FirstOrDefault(r => r.roomId == e.roomId);
            if (room == null) throw new InvalidOperationException($"LevelNumerals.json: level '{e.levelId}' has no room '{e.roomId}'.");
            if (room.IsRotatable || room.IsExterior) throw new InvalidOperationException($"LevelNumerals.json: level '{e.levelId}': '{e.roomId}' must be a plain room.");
            var side = (WallSide)Enum.Parse(typeof(WallSide), e.wall);
            Frame(room, side, e.offset, e.centreY, out Vector3 origin, out Vector3 right, out Vector3 inward);
            float wallLength = side == WallSide.North || side == WallSide.South ? room.size.x : room.size.z;
            float width = Width(e.text, e.height);
            if (Mathf.Abs(e.offset) + width * 0.5f > wallLength * 0.5f - 0.2f || e.centreY + e.height * 0.5f > room.size.y - 0.3f)
                throw new InvalidOperationException($"LevelNumerals.json: level '{e.levelId}': '{e.text}' ({width:F2} m wide) does not fit on the {e.wall} wall of {e.roomId}.");

            var go = new GameObject(ObjectName);
            go.transform.SetParent(ctx.Rooms[room.roomId].Find(GreyboxRoomBuilder.GeometryName), false);
            go.AddComponent<MeshFilter>().sharedMesh = BuildMesh(e.text, e.height, origin + inward * Lift, right, Vector3.up, inward);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        /// <summary>Room-local frame of a point on a wall's inner face: reading direction for someone facing the wall,
        /// and the normal into the room. <paramref name="offset"/> runs along +X (North / South) or +Z (East / West).</summary>
        public static void Frame(RoomLayout room, WallSide side, float offset, float y, out Vector3 origin, out Vector3 right, out Vector3 inward)
        {
            float hx = room.size.x * 0.5f, hz = room.size.z * 0.5f;
            switch (side)
            {
                case WallSide.North: origin = new Vector3(offset, y, hz); inward = Vector3.back; break;
                case WallSide.South: origin = new Vector3(offset, y, -hz); inward = Vector3.forward; break;
                case WallSide.East: origin = new Vector3(hx, y, offset); inward = Vector3.left; break;
                default: origin = new Vector3(-hx, y, offset); inward = Vector3.right; break;
            }
            right = Vector3.Cross(Vector3.up, -inward); // the viewer looks along -inward
        }

        public static float Width(string text, float height) => ((text.Length - 1) * Advance + BoxWidth) * height;

        /// <summary>The figures centred on <paramref name="centre"/>, facing <paramref name="toViewer"/>.</summary>
        public static Mesh BuildMesh(string text, float height, Vector3 centre, Vector3 right, Vector3 up, Vector3 toViewer)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            float x0 = -Width(text, height) * 0.5f;
            float unit = (1f - Stroke) / 6f, hw = Stroke * 0.5f; // stroke centre lines run in a box inset by half a stroke
            foreach (char ch in text)
            {
                foreach (Vector2[] line in Glyphs[ch])
                {
                    bool closed = line.Length > 2 && line[0] == line[line.Length - 1];
                    int n = closed ? line.Length - 1 : line.Length;
                    var p = new Vector2[n];
                    for (int i = 0; i < n; i++) p[i] = line[i] * unit + new Vector2(hw, hw);
                    int first = verts.Count;
                    for (int i = 0; i < n; i++)
                    {
                        Vector2 dIn = i > 0 || closed ? (p[i] - p[(i - 1 + n) % n]).normalized : (p[1] - p[0]).normalized;
                        Vector2 dOut = i < n - 1 || closed ? (p[(i + 1) % n] - p[i]).normalized : dIn;
                        Vector2 nIn = new Vector2(-dIn.y, dIn.x), nOut = new Vector2(-dOut.y, dOut.x);
                        Vector2 m = (nIn + nOut).normalized;
                        float k = Mathf.Min(1f / Mathf.Max(Vector2.Dot(m, nIn), 1e-3f), MitreLimit) * hw;
                        foreach (float s in new[] { 1f, -1f })
                        {
                            Vector2 q = (p[i] + m * (k * s)) * height;
                            verts.Add(centre + right * (x0 + q.x) + up * (q.y - height * 0.5f));
                        }
                    }
                    int segments = closed ? n : n - 1;
                    for (int i = 0; i < segments; i++)
                    {
                        int a = first + 2 * i, b = first + 2 * ((i + 1) % n);
                        Tri(verts, tris, a, a + 1, b, toViewer);
                        Tri(verts, tris, a + 1, b + 1, b, toViewer);
                    }
                }
                x0 += Advance * height;
            }
            var mesh = new Mesh { name = ObjectName + "_" + text };
            mesh.SetVertices(verts);
            mesh.SetNormals(Enumerable.Repeat(toViewer, verts.Count).ToList());
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static void Tri(List<Vector3> v, List<int> tris, int a, int b, int c, Vector3 toViewer)
        {
            if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), toViewer) < 0f) (b, c) = (c, b);
            tris.Add(a); tris.Add(b); tris.Add(c);
        }

        static Vector2[] L(params float[] xy)
        {
            var p = new Vector2[xy.Length / 2];
            for (int i = 0; i < p.Length; i++) p[i] = new Vector2(xy[2 * i], xy[2 * i + 1]);
            return p;
        }

        /// <summary>Stroke centre lines on a 4 x 6 grid (cap height 6), corners cut at 45 degrees like the door plates.</summary>
        public static readonly Dictionary<char, Vector2[][]> Glyphs = new Dictionary<char, Vector2[][]>
        {
            ['0'] = new[] { L(1, 0, 3, 0, 4, 1, 4, 5, 3, 6, 1, 6, 0, 5, 0, 1, 1, 0) },
            ['1'] = new[] { L(1, 5, 2, 6, 2, 0), L(0.8f, 0, 3.2f, 0) },
            ['2'] = new[] { L(0, 5, 1, 6, 3, 6, 4, 5, 4, 4, 0, 0, 4, 0) },
            ['3'] = new[] { L(0, 5, 1, 6, 3, 6, 4, 5, 4, 4, 3, 3, 4, 2, 4, 1, 3, 0, 1, 0, 0, 1), L(1.6f, 3, 3, 3) },
            ['4'] = new[] { L(3, 0, 3, 6, 0, 2, 4, 2) },
            ['5'] = new[] { L(4, 6, 0, 6, 0, 3.5f, 3, 3.5f, 4, 2.5f, 4, 1, 3, 0, 1, 0, 0, 1) },
            ['6'] = new[] { L(4, 5, 3, 6, 1, 6, 0, 5, 0, 1, 1, 0, 3, 0, 4, 1, 4, 2.5f, 3, 3.5f, 0, 3.5f) },
            ['7'] = new[] { L(0, 6, 4, 6, 1.5f, 0) },
            ['8'] = new[] { L(1, 0, 3, 0, 4, 1, 4, 2, 3, 3, 4, 4, 4, 5, 3, 6, 1, 6, 0, 5, 0, 4, 1, 3, 0, 2, 0, 1, 1, 0), L(1, 3, 3, 3) },
            ['9'] = new[] { L(0, 1, 1, 0, 3, 0, 4, 1, 4, 5, 3, 6, 1, 6, 0, 5, 0, 3.5f, 1, 2.5f, 4, 2.5f) },
            ['A'] = new[] { L(0, 0, 0, 4, 2, 6, 4, 4, 4, 0), L(0, 2.5f, 4, 2.5f) },
            ['B'] = new[] { L(0, 0, 0, 6, 3, 6, 4, 5, 4, 4, 3, 3, 4, 2, 4, 1, 3, 0, 0, 0), L(0, 3, 3, 3) },
            ['C'] = new[] { L(4, 5, 3, 6, 1, 6, 0, 5, 0, 1, 1, 0, 3, 0, 4, 1) },
            ['F'] = new[] { L(4, 6, 0, 6, 0, 0), L(0, 3, 3, 3) },
            ['T'] = new[] { L(0, 6, 4, 6), L(2, 6, 2, 0) },
        };
    }
}
