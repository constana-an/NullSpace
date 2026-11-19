using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Per-class chalk on the chapter 4 blackboards (Issue #48). The compiled rooms all carry the same front-board chalk
    /// and the same 黑板报 title (compile_school_room.py FRONT_CHALK / "学习园地"); re-compiling them costs a full
    /// 41-room bake. Instead this layer covers the compiled chalk with a patch of the board's own surface (the shell's
    /// board triangles re-sampled: same texture coordinates, same light-map texels, same material, 1.35 cm further out)
    /// and draws each room's lines (Tools/Blender/school/boards/&lt;level&gt;.json, compiled by compile_school_boards.py into
    /// Art/CompiledSchool/&lt;level&gt;/_Boards/Boards.json) on it, in the shell's own vertex format: tint = chalk colour,
    /// no texture, light-map UV of the board under each corner (as the compiler's transfer_light_uv).
    /// One extra renderer per room (child of the compiled shell, its material); presentation only, never a collider.
    /// A missing or stale Boards.json, or a room it does not list, keeps the compiled chalk (warning when stale).
    /// </summary>
    public static class SchoolBoards
    {
        public const string ObjectName = "SchoolBoardChalk";
        public const string SourceFolder = "Tools/Blender/school/boards";
        public const int BlackboardTexture = 6;      // spalette.TEX["Blackboard"]
        public const int FlatTexture = 7;            // spalette.FLAT
        /// <summary>Compiled board surface: 1.4 cm proud; compiled chalk: 2.55 cm; aluminium frame front: 2.6 cm.</summary>
        public const float PatchLift = 0.0135f;      // patch at 2.75 cm
        public const float ChalkLift = 0.015f;       // new chalk at 2.9 cm
        /// <summary>Back board (黑板报): the title corner the patch covers, from the board's top-left (m), clear of the
        /// chalk-ruled panels (compile_school_room.back_board).</summary>
        public static readonly Rect BackTitlePatch = new Rect(0.06f, 0.03f, 1.11f, 0.315f);   // x from the left, y down from the top
        public const float BackTitleCentre = 0.6f, BackTitleBaseline = 0.27f;

        static readonly Dictionary<string, Color32> Inks = new Dictionary<string, Color32>
        {
            { "chalk", Hex(0xE8E6DE) }, { "chalk_yellow", Hex(0xF1DB7A) }, { "chalk_pink", Hex(0xE9A6B4) }, { "chalk_blue", Hex(0x9CC8E4) },
        };

        static Color32 Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        public static string CompiledPath(string levelId) => $"{SchoolLevelStyle.CompiledFolder}/{levelId}/_Boards/Boards.json";
        public static string SourcePath(string levelId) => $"{SourceFolder}/{levelId}.json";

        [Serializable] public sealed class Line { public string t; public float cap; public float u; public float v; public string ink; public float w; public float[] v2; public int[] tri; }
        [Serializable] public sealed class Room { public string roomId; public Line[] front; public Line back; }
        [Serializable] public sealed class Set { public string levelId; public string source; public Room[] rooms; }

        /// <summary>The level's compiled board set, or null (none, or stale against the content file: warns).</summary>
        public static Set Load(string levelId)
        {
            string path = CompiledPath(levelId);
            if (!File.Exists(path)) return null;
            var set = JsonUtility.FromJson<Set>(File.ReadAllText(path));
            string src = SourcePath(levelId);
            if (File.Exists(src) && set.source != SourceHash(src))
            {
                Debug.LogWarning($"[SchoolBoards] {levelId}: {path} is older than {src}; compiled chalk kept. Re-run Blender -b --factory-startup -P Tools/Blender/school/compile_school_boards.py -- {levelId}");
                return null;
            }
            return set;
        }

        public static string SourceHash(string path)
        {
            byte[] b = File.ReadAllBytes(path);
            var lf = new List<byte>(b.Length);
            for (int i = 0; i < b.Length; i++)
                if (!(b[i] == (byte)'\r' && i + 1 < b.Length && b[i + 1] == (byte)'\n')) lf.Add(b[i]);
            using var sha = SHA256.Create();
            return string.Concat(sha.ComputeHash(lf.ToArray()).Select(x => x.ToString("x2")));
        }

        /// <summary>Room-local inward normal of a wall key (manifest "blackboard" / "backBoard": W = −X wall, ...).</summary>
        public static Vector3 Inward(string wallKey)
        {
            switch (wallKey)
            {
                case "W": return Vector3.right;
                case "E": return Vector3.left;
                case "S": return Vector3.forward;
                case "N": return Vector3.back;
                default: return Vector3.zero;
            }
        }

        /// <summary>Draws one room's board lines under the compiled shell object; returns a log fragment (null = nothing).</summary>
        public static string Apply(Set set, string roomId, GameObject shell, Mesh shellMesh, string frontWall, string backWall)
        {
            Room room = set?.rooms?.FirstOrDefault(r => r.roomId == roomId);
            if (room == null) return null;
            var src = MeshSource.Of(shellMesh);
            // shell mesh space -> room geometry space (the shell's local transform; the Geometry node is room-local)
            Matrix4x4 toGeo = Matrix4x4.TRS(shell.transform.localPosition, shell.transform.localRotation, shell.transform.localScale);
            var b = new Builder(src, toGeo.inverse);
            var notes = new List<string>();
            if (room.front != null && room.front.Length > 0)
            {
                Board board = Board.Find(src, toGeo, Inward(frontWall));
                if (board == null) throw new InvalidOperationException($"[SchoolBoards] {roomId}: no front board on wall {frontWall} in the compiled shell");
                b.Patch(board, board.U0, board.U1, board.V0, board.V1);
                foreach (Line l in room.front)
                {
                    float cap = l.cap, left = board.C + l.u * board.Width;
                    float room_ = board.U1 - 0.05f - left;
                    if (l.w * cap > room_)
                    {
                        Debug.LogWarning($"[SchoolBoards] {roomId}: '{l.t}' is {l.w * cap:F2} m wide, {room_:F2} m left on the board; set smaller");
                        cap = room_ / l.w;
                    }
                    b.Text(board, l, left, board.V0 + l.v * board.Height, cap);
                }
                notes.Add($"front {frontWall} {board.Width:F2}x{board.Height:F2} m, {room.front.Length} lines");
            }
            if (room.back != null && !string.IsNullOrEmpty(room.back.t) && !string.IsNullOrEmpty(backWall))
            {
                Board board = Board.Find(src, toGeo, Inward(backWall));
                if (board == null) throw new InvalidOperationException($"[SchoolBoards] {roomId}: no back board on wall {backWall} in the compiled shell");
                Rect r = BackTitlePatch;
                b.Patch(board, board.U0 + r.xMin, board.U0 + r.xMax, board.V1 - r.yMax, board.V1 - r.yMin);
                b.Text(board, room.back, board.U0 + BackTitleCentre - room.back.w * room.back.cap * 0.5f, board.V1 - BackTitleBaseline, room.back.cap);
                notes.Add($"back {backWall} '{room.back.t}'");
            }
            if (notes.Count == 0) return null;
            var go = new GameObject(ObjectName);
            go.transform.SetParent(shell.transform, false);
            Mesh mesh = b.Build($"{ObjectName}_{roomId}");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = shell.GetComponent<MeshRenderer>().sharedMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return $"{roomId}: {string.Join(", ", notes)} ({mesh.triangles.Length / 3} tris)";
        }

        /// <summary>The shell mesh's vertex streams (the compiled format: colour, UV0 metric texture, UV1 light map,
        /// UV2 (texture id, mode), UV3 vertex light blue).</summary>
        public sealed class MeshSource
        {
            public Vector3[] P, N;
            public Color32[] Col;
            public Vector2[] Uv0, Uv1, Uv2, Uv3;
            public int[] Tri;

            public static MeshSource Of(Mesh m)
            {
                var s = new MeshSource { P = m.vertices, N = m.normals, Col = m.colors32, Tri = m.triangles };
                s.Uv0 = Uv(m, 0); s.Uv1 = Uv(m, 1); s.Uv2 = Uv(m, 2); s.Uv3 = Uv(m, 3);
                return s;
            }

            static Vector2[] Uv(Mesh m, int ch)
            {
                var l = new List<Vector2>();
                m.GetUVs(ch, l);
                return l.Count == m.vertexCount ? l.ToArray() : new Vector2[m.vertexCount];
            }
        }

        /// <summary>A board's writing surface in room space: the shell triangles with the blackboard texture on one wall.</summary>
        public sealed class Board
        {
            public Vector3 Origin, Right, Up, In;       // room space: point (u, v) = Origin + Right u + Up v; In = into the room
            public float U0, U1, V0, V1;                 // the surface's bounds (u, v)
            public readonly List<(int a, int b, int c)> Tris = new List<(int, int, int)>();
            public Vector2[] UvOf;                      // (u, v) of every shell vertex used by Tris
            public Matrix4x4 ToGeo;
            public float Width => U1 - U0;
            public float Height => V1 - V0;
            public float C => (U0 + U1) * 0.5f;

            public static Board Find(MeshSource s, Matrix4x4 toGeo, Vector3 inward)
            {
                if (inward == Vector3.zero) return null;
                // a viewer faces the board looking along -inward: writing runs to the viewer's right
                Vector3 right = Vector3.Cross(Vector3.up, -inward);
                var groups = new Dictionary<int, Board>();
                for (int i = 0; i + 2 < s.Tri.Length; i += 3)
                {
                    int a = s.Tri[i], b = s.Tri[i + 1], c = s.Tri[i + 2];
                    if (Mathf.RoundToInt(s.Uv2[a].x) != BlackboardTexture) continue;
                    Vector3 pa = toGeo.MultiplyPoint3x4(s.P[a]), pb = toGeo.MultiplyPoint3x4(s.P[b]), pc = toGeo.MultiplyPoint3x4(s.P[c]);
                    Vector3 n = Vector3.Cross(pb - pa, pc - pa);
                    if (n.sqrMagnitude < 1e-10f || Mathf.Abs(Vector3.Dot(n.normalized, inward)) < 0.99f) continue;
                    int key = Mathf.RoundToInt(Vector3.Dot(pa, inward) * 100f);      // plane depth, cm
                    if (!groups.TryGetValue(key, out Board g)) groups[key] = g = new Board();
                    g.Tris.Add((a, b, c));
                }
                // the board on that wall is the plane nearest the wall (furthest against the inward direction)
                Board best = groups.OrderBy(kv => kv.Key).Select(kv => kv.Value).FirstOrDefault();
                if (best == null) return null;
                best.ToGeo = toGeo;
                best.In = inward;
                best.Right = right;
                best.Up = Vector3.up;
                Vector3 p0 = toGeo.MultiplyPoint3x4(s.P[best.Tris[0].a]);
                best.Origin = Vector3.Dot(p0, inward) * inward;
                best.UvOf = new Vector2[s.P.Length];
                best.U0 = best.V0 = float.MaxValue;
                best.U1 = best.V1 = float.MinValue;
                foreach (var (a, b, c) in best.Tris)
                    foreach (int k in new[] { a, b, c })
                    {
                        Vector3 p = toGeo.MultiplyPoint3x4(s.P[k]);
                        var uv = new Vector2(Vector3.Dot(p, right), p.y);
                        best.UvOf[k] = uv;
                        best.U0 = Mathf.Min(best.U0, uv.x); best.U1 = Mathf.Max(best.U1, uv.x);
                        best.V0 = Mathf.Min(best.V0, uv.y); best.V1 = Mathf.Max(best.V1, uv.y);
                    }
                // the light-mapped quad overlaps the frame by 5 mm each side (compile_school_room.board_box)
                best.U0 += 0.005f; best.U1 -= 0.005f; best.V0 += 0.005f; best.V1 -= 0.005f;
                return best;
            }

            public Vector3 Point(float u, float v, float lift) => Origin + Right * u + Up * v + In * lift;

            /// <summary>Barycentric weights of (u, v) in the board triangle that holds it (nearest when outside).</summary>
            public (int a, int b, int c, Vector3 w) Locate(Vector2 q)
            {
                (int, int, int, Vector3) best = default;
                float bestOut = float.MaxValue;
                foreach (var (a, b, c) in Tris)
                {
                    Vector3 w = Bary(q, UvOf[a], UvOf[b], UvOf[c]);
                    float outside = -Mathf.Min(0f, Mathf.Min(w.x, Mathf.Min(w.y, w.z)));
                    if (outside < bestOut) { bestOut = outside; best = (a, b, c, w); }
                    if (outside <= 0f) break;
                }
                return best;
            }

            static Vector3 Bary(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
            {
                Vector2 v0 = b - a, v1 = c - a, v2 = p - a;
                float d = v0.x * v1.y - v1.x * v0.y;
                if (Mathf.Abs(d) < 1e-12f) return new Vector3(1f, 0f, 0f);
                float y = (v2.x * v1.y - v1.x * v2.y) / d, z = (v0.x * v2.y - v2.x * v0.y) / d;
                return new Vector3(1f - y - z, y, z);
            }
        }

        /// <summary>Collects patch and chalk triangles in the shell's vertex format (shell mesh space).</summary>
        sealed class Builder
        {
            readonly MeshSource m_Src;
            readonly Matrix4x4 m_ToMesh;
            readonly List<Vector3> m_P = new List<Vector3>(), m_N = new List<Vector3>();
            readonly List<Color32> m_Col = new List<Color32>();
            readonly List<Vector2> m_Uv0 = new List<Vector2>(), m_Uv1 = new List<Vector2>(), m_Uv2 = new List<Vector2>(), m_Uv3 = new List<Vector2>();
            readonly List<int> m_Tri = new List<int>();

            public Builder(MeshSource src, Matrix4x4 toMesh) { m_Src = src; m_ToMesh = toMesh; }

            int Vertex(Board board, float u, float v, float lift, Color32? ink)
            {
                var (a, b, c, w) = board.Locate(new Vector2(u, v));
                Vector2 Mix(Vector2[] s) => s[a] * w.x + s[b] * w.y + s[c] * w.z;
                m_P.Add(m_ToMesh.MultiplyPoint3x4(board.Point(u, v, lift)));
                m_N.Add((m_Src.N[a] * w.x + m_Src.N[b] * w.y + m_Src.N[c] * w.z).normalized);
                m_Uv1.Add(Mix(m_Src.Uv1));
                if (ink.HasValue)
                {
                    m_Col.Add(ink.Value);
                    m_Uv0.Add(Vector2.zero);
                    m_Uv2.Add(new Vector2(FlatTexture, m_Src.Uv2[a].y));
                    m_Uv3.Add(Vector2.zero);
                }
                else
                {
                    m_Col.Add(m_Src.Col[a]);
                    m_Uv0.Add(Mix(m_Src.Uv0));
                    m_Uv2.Add(m_Src.Uv2[a]);
                    m_Uv3.Add(Mix(m_Src.Uv3));
                }
                return m_P.Count - 1;
            }

            /// <summary>A triangle facing into the room (winding as the shell's board triangles).</summary>
            void Tri(Board board, int i, int j, int k)
            {
                var (a, b, c) = board.Tris[0];
                Vector3 want = Vector3.Cross(m_Src.P[b] - m_Src.P[a], m_Src.P[c] - m_Src.P[a]);
                Vector3 got = Vector3.Cross(m_P[j] - m_P[i], m_P[k] - m_P[i]);
                if (Vector3.Dot(want, got) < 0f) { int t = j; j = k; k = t; }
                m_Tri.Add(i); m_Tri.Add(j); m_Tri.Add(k);
            }

            public void Patch(Board board, float u0, float u1, float v0, float v1)
            {
                // split at the board's own vertices' u / v so every piece sits inside one shell triangle pair (affine)
                int a = Vertex(board, u0, v0, PatchLift, null), b = Vertex(board, u1, v0, PatchLift, null);
                int c = Vertex(board, u1, v1, PatchLift, null), d = Vertex(board, u0, v1, PatchLift, null);
                Tri(board, a, b, c);
                Tri(board, a, c, d);
            }

            public void Text(Board board, Line l, float left, float baseline, float cap)
            {
                if (l.v2 == null || l.tri == null) return;
                Color32 ink = Inks.TryGetValue(l.ink ?? "chalk", out Color32 c) ? c : Inks["chalk"];
                int start = m_P.Count;
                for (int i = 0; i + 1 < l.v2.Length; i += 2)
                    Vertex(board, left + l.v2[i] * cap, baseline + l.v2[i + 1] * cap, ChalkLift, ink);
                for (int i = 0; i + 2 < l.tri.Length; i += 3)
                    Tri(board, start + l.tri[i], start + l.tri[i + 1], start + l.tri[i + 2]);
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name, indexFormat = m_P.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(m_P);
                mesh.SetNormals(m_N);
                mesh.SetColors(m_Col);
                mesh.SetUVs(0, m_Uv0); mesh.SetUVs(1, m_Uv1); mesh.SetUVs(2, m_Uv2); mesh.SetUVs(3, m_Uv3);
                mesh.SetTriangles(m_Tri, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
