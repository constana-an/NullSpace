using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// The Blender art kit (Tools/Blender/build_kit.py) as seen from the generator: loads the module meshes and
    /// assembles per-part meshes from them. Modules are copied vertex by vertex into a <see cref="PartMeshBuilder"/>
    /// with an axis mapping and a "slice fit": only the flat middle of a module stretches, the outer
    /// <see cref="Module.Margin"/> keeps its size, so bevels and seams stay exactly as modelled at any part size.
    /// </summary>
    public sealed class ArtKit
    {
        public const string ModelsFolder = "Assets/_Project/Art/Models";
        public const float PanelGrid = 2f;
        public const float PanelDepth = 0.007f;

        public sealed class Module
        {
            public string Name;
            public Vector3[] Vertices;
            public Vector3[] Normals;
            public int[][] SubMeshes;
            public Bounds Bounds;
            public int Triangles;
        }

        readonly Dictionary<string, Module> m_Modules = new Dictionary<string, Module>();

        /// <summary>True if the kit has a module of this name (<see cref="Get"/> would not throw).</summary>
        public bool Has(string name) =>
            m_Modules.ContainsKey(name) || AssetDatabase.LoadAllAssetsAtPath($"{ModelsFolder}/{name}.fbx").OfType<Mesh>().Any();

        public Module Get(string name)
        {
            if (m_Modules.TryGetValue(name, out Module m)) return m;
            string path = $"{ModelsFolder}/{name}.fbx";
            Mesh mesh = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault();
            if (mesh == null)
                throw new InvalidOperationException($"Art kit module '{path}' is missing; run Tools/Blender/build_kit.py.");
            m = new Module
            {
                Name = name,
                Vertices = mesh.vertices,
                Normals = mesh.normals,
                SubMeshes = Enumerable.Range(0, mesh.subMeshCount).Select(mesh.GetTriangles).ToArray(),
                Bounds = mesh.bounds,
            };
            m.Triangles = m.SubMeshes.Sum(s => s.Length) / 3;
            m_Modules[name] = m;
            return m;
        }

        /// <summary>
        /// Checks the Blender → FBX → Unity axis chain once: panels must have their front at z = 0 facing +Z with the
        /// body behind, and glyphs must read left to right along +X facing +Z.
        /// </summary>
        public void Validate()
        {
            Module panel = Get("SM_Panel_2x2");
            if (Mathf.Abs(panel.Bounds.max.z) > 1e-3f || Mathf.Abs(panel.Bounds.min.z + PanelDepth) > 1e-3f)
                throw new InvalidOperationException($"SM_Panel_2x2 bounds {panel.Bounds}: expected z in [-{PanelDepth}, 0].");
            if (!FacesAlong(panel, Vector3.forward))
                throw new InvalidOperationException("SM_Panel_2x2 front face does not face +Z (winding / normals flipped).");
            Module one = Get("SM_Glyph_1");
            Module l = Get("SM_Glyph_Less");
            // "<" has its point on the left: its leftmost vertex is at mid height.
            Vector3 leftmost = l.Vertices.OrderBy(v => v.x).First();
            if (one.Bounds.min.x < -1e-3f || leftmost.y < 0.35f || leftmost.y > 0.65f)
                throw new InvalidOperationException("Glyph modules are mirrored or offset; check U2B in build_kit.py.");
            if (!FacesAlong(l, Vector3.forward))
                throw new InvalidOperationException("Glyph modules do not face +Z.");
        }

        /// <summary>Largest triangle's geometric normal (Unity winding) agrees with its vertex normal and with dir.</summary>
        static bool FacesAlong(Module m, Vector3 dir)
        {
            int[] tris = m.SubMeshes[0];
            float best = -1f;
            Vector3 n = Vector3.zero, vn = Vector3.zero;
            for (int i = 0; i < tris.Length; i += 3)
            {
                Vector3 a = m.Vertices[tris[i]], b = m.Vertices[tris[i + 1]], c = m.Vertices[tris[i + 2]];
                Vector3 cross = Vector3.Cross(b - a, c - a);
                if (cross.magnitude > best)
                {
                    best = cross.magnitude;
                    n = cross.normalized;
                    vn = m.Normals[tris[i]];
                }
            }
            return Vector3.Dot(n, dir) > 0.9f && Vector3.Dot(vn, dir) > 0.9f;
        }
    }

    /// <summary>
    /// How one module axis lands in the part: direction in part space (any signed axis), and whether it is slice-fitted
    /// to a target size or copied raw (offset only).
    /// </summary>
    public struct AxisMap
    {
        public Vector3 Direction;
        public bool Fit;
        public float Size;
        public float Margin;

        public static AxisMap Fitted(Vector3 direction, float size, float margin) =>
            new AxisMap { Direction = direction, Fit = true, Size = size, Margin = margin };

        public static AxisMap Raw(Vector3 direction) => new AxisMap { Direction = direction, Fit = false };
    }

    /// <summary>Accumulates triangles (per sub-mesh) for one part, then bakes a <see cref="Mesh"/>.</summary>
    public sealed class PartMeshBuilder
    {
        readonly List<Vector3> m_Vertices = new List<Vector3>();
        readonly List<Vector3> m_Normals = new List<Vector3>();
        readonly List<List<int>> m_SubMeshes = new List<List<int>>();

        public int Triangles => m_SubMeshes.Sum(s => s.Count) / 3;

        List<int> Sub(int index)
        {
            while (m_SubMeshes.Count <= index) m_SubMeshes.Add(new List<int>());
            return m_SubMeshes[index];
        }

        /// <summary>
        /// Copies a module. <paramref name="origin"/> is where the module's bounds centre (fitted axes) or origin
        /// (raw axes) lands; module sub-mesh i goes to part sub-mesh <paramref name="subMeshMap"/>[i] (default i).
        /// </summary>
        public void Add(ArtKit.Module module, Vector3 origin, AxisMap x, AxisMap y, AxisMap z, int[] subMeshMap = null, bool panel = false)
        {
            var axes = new[] { x, y, z };
            var m = new Matrix4x4(x.Direction, y.Direction, z.Direction, new Vector4(0, 0, 0, 1));
            bool mirrored = m.determinant < 0f;
            int baseIndex = m_Vertices.Count;
            Vector3 c = module.Bounds.center, e = module.Bounds.extents;
            for (int i = 0; i < module.Vertices.Length; i++)
            {
                Vector3 v = module.Vertices[i];
                Vector3 local = Vector3.zero;
                for (int k = 0; k < 3; k++)
                {
                    AxisMap a = axes[k];
                    local[k] = a.Fit ? SliceFit(v[k] - c[k], e[k], a.Size * 0.5f, a.Margin) : v[k];
                }
                m_Vertices.Add(origin + (Vector3)(m * local));
                // On the panel kit, +Z faces the room. A subpixel return must stay in the
                // face's light band even when its geometric normal points at the sky fill.
                Vector3 normal = module.Normals[i];
                if (panel && normal.z >= -.001f && normal.z < .82f)
                    normal = new Vector3(normal.x * .55f, normal.y * .55f, 1f);
                m_Normals.Add(((Vector3)(m * normal)).normalized);
            }
            for (int s = 0; s < module.SubMeshes.Length; s++)
            {
                List<int> target = Sub(subMeshMap != null ? subMeshMap[s] : s);
                int[] tris = module.SubMeshes[s];
                for (int t = 0; t < tris.Length; t += 3)
                {
                    target.Add(baseIndex + tris[t]);
                    if (mirrored)
                    {
                        target.Add(baseIndex + tris[t + 2]);
                        target.Add(baseIndex + tris[t + 1]);
                    }
                    else
                    {
                        target.Add(baseIndex + tris[t + 1]);
                        target.Add(baseIndex + tris[t + 2]);
                    }
                }
            }
        }

        /// <summary>Piecewise-linear stretch that keeps the outer <paramref name="margin"/> at its modelled size.</summary>
        public static float SliceFit(float v, float halfNominal, float halfTarget, float margin)
        {
            if (halfNominal < 1e-6f) return v;
            if (halfTarget < margin * 1.5f || halfNominal <= margin * 1.01f) return v * halfTarget / halfNominal;
            if (v > halfNominal - margin) return halfTarget - (halfNominal - v);
            if (v < -halfNominal + margin) return -halfTarget + (v + halfNominal);
            return v * (halfTarget - margin) / (halfNominal - margin);
        }

        /// <summary>A flat quad; vertices in any order around the outline, oriented to face <paramref name="normal"/>.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, int subMesh = 0)
        {
            int i = m_Vertices.Count;
            m_Vertices.AddRange(new[] { a, b, c, d });
            m_Normals.AddRange(new[] { normal, normal, normal, normal });
            bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f;
            List<int> s = Sub(subMesh);
            if (!flip) s.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            else s.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
        }

        /// <summary>
        /// A triangle whose winding faces <paramref name="front"/> (geometric side) and whose three vertices carry the
        /// shading normal <paramref name="normal"/> (S14 Paper_v1: flat faces shaded as tilted paper facets).
        /// </summary>
        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 front, Vector3 normal, int subMesh = 0)
        {
            int i = m_Vertices.Count;
            m_Vertices.AddRange(new[] { a, b, c });
            m_Normals.AddRange(new[] { normal, normal, normal });
            bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), front) < 0f;
            List<int> s = Sub(subMesh);
            if (!flip) s.AddRange(new[] { i, i + 1, i + 2 });
            else s.AddRange(new[] { i, i + 2, i + 1 });
        }

        /// <summary>Axis-aligned box, optionally without some faces (Vector3 directions like Vector3.up).</summary>
        public void Box(Vector3 center, Vector3 size, int subMesh = 0, params Vector3[] skip)
        {
            Vector3 h = size * 0.5f;
            foreach (Vector3 n in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
            {
                if (skip.Contains(n)) continue;
                Vector3 u = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 w = Vector3.Cross(n, u);
                Vector3 fc = center + Vector3.Scale(n, h);
                Vector3 hu = Vector3.Scale(u, h), hw = Vector3.Scale(w, h);
                hu = new Vector3(Mathf.Abs(hu.x), Mathf.Abs(hu.y), Mathf.Abs(hu.z));
                hw = new Vector3(Mathf.Abs(hw.x), Mathf.Abs(hw.y), Mathf.Abs(hw.z));
                Quad(fc - hu - hw, fc + hu - hw, fc + hu + hw, fc - hu + hw, n, subMesh);
            }
        }

        public Mesh Bake(string name)
        {
            var mesh = new Mesh { name = name };
            if (m_Vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(m_Vertices);
            mesh.SetNormals(m_Normals);
            mesh.subMeshCount = Mathf.Max(1, m_SubMeshes.Count);
            for (int s = 0; s < m_SubMeshes.Count; s++) mesh.SetTriangles(m_SubMeshes[s], s);
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    /// <summary>Lays out glyph modules (SM_Glyph_*) into a single-sided text mesh.</summary>
    public static class GlyphText
    {
        public const float Advance = 0.86f;   // per cap height (glyph box is 4/6 wide + spacing)
        public const float SpaceAdvance = 0.5f;

        static string ModuleName(char ch)
        {
            switch (ch)
            {
                case '-': return "SM_Glyph_Dash";
                case '>': return "SM_Glyph_Greater";
                case '<': return "SM_Glyph_Less";
                case '/': return "SM_Glyph_Slash";
                case '[': return "SM_Glyph_BracketL";
                case ']': return "SM_Glyph_BracketR";
                case '.': return "SM_Glyph_Period";
                default: return $"SM_Glyph_{char.ToUpperInvariant(ch)}";
            }
        }

        /// <summary>Distance between baselines of a multi-line text, per cap height.</summary>
        public const float LinePitch = 1.7f;

        /// <summary>
        /// True if every character of <paramref name="text"/> is a space, a line break or has a glyph module in the kit.
        /// </summary>
        public static bool Supports(ArtKit kit, string text)
        {
            foreach (char ch in text)
                if (ch != ' ' && ch != '\n' && (char.IsControl(ch) || ch == '\\' || !kit.Has(ModuleName(ch)))) return false;
            return true;
        }

        public static string[] Lines(string text) => text.Split('\n');

        /// <summary>Width of the widest line.</summary>
        public static float Width(string text, float height)
        {
            float widest = 0f;
            foreach (string line in Lines(text))
            {
                float w = 0f;
                foreach (char ch in line) w += (ch == ' ' ? SpaceAdvance : Advance) * height;
                widest = Mathf.Max(widest, w - (Advance - 4f / 6f) * height);
            }
            return Mathf.Max(0f, widest);
        }

        /// <summary>Height from the top of the first line's capitals to the last line's baseline.</summary>
        public static float Height(string text, float height) => height * (1f + (Lines(text).Length - 1) * LinePitch);

        /// <summary>
        /// Adds <paramref name="text"/> centred on <paramref name="center"/>, reading along <paramref name="right"/>
        /// with letters standing along <paramref name="up"/> and facing <paramref name="towardViewer"/>.
        /// </summary>
        public static void Add(PartMeshBuilder builder, ArtKit kit, string text, Vector3 center, Vector3 right, Vector3 up,
            Vector3 towardViewer, float height, int subMesh = 0)
        {
            string[] lines = Lines(text);
            if (lines.Length > 1)
            {
                // Each line centred on its own; the block centred on center.
                float first = (lines.Length - 1) * LinePitch * height * 0.5f;
                for (int i = 0; i < lines.Length; i++)
                    Add(builder, kit, lines[i], center + up * (first - i * LinePitch * height), right, up, towardViewer, height, subMesh);
                return;
            }
            float x = -Width(text, height) * 0.5f;
            foreach (char ch in text)
            {
                if (ch == ' ')
                {
                    x += SpaceAdvance * height;
                    continue;
                }
                ArtKit.Module glyph = kit.Get(ModuleName(ch));
                Vector3 origin = center + right * x - up * (height * 0.5f);
                builder.Add(glyph, origin, AxisMap.Raw(right * height), AxisMap.Raw(up * height), AxisMap.Raw(towardViewer),
                    new[] { subMesh });
                x += Advance * height;
            }
        }
    }
}
