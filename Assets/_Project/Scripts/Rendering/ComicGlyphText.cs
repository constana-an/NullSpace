using System;
using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 3 comic lettering (Comic_v2): draws a TextMesh's text as a flat mesh of bold glyph outlines
    /// (Art/CompiledComic/_Glyphs/ComicGlyphs.json, made by Tools/Blender/comic/compile_comic_glyphs.py from a system
    /// bold sans), so plate letters stay crisp and heavy at any distance. The TextMesh stays the source of the text
    /// (gameplay sets it, e.g. a nameplate's link line after a FOLD); its own renderer is switched off.
    /// Presentation only: one MeshFilter / MeshRenderer on this object, rebuilt when the text changes.
    /// Characters the set lacks are drawn as spaces; letters are upper-cased.
    /// </summary>
    [DefaultExecutionOrder(110)] // after DoorNameplate (100) changes the text
    public sealed class ComicGlyphText : MonoBehaviour
    {
        [SerializeField] TextAsset glyphs;
        [SerializeField] TextMesh source;
        [SerializeField] float capHeight = 0.24f;
        [SerializeField] float tracking = 0.02f;

        string m_Built;
        MeshFilter m_Filter;

        public string Text => source != null ? source.text : null;
        public float Width { get; private set; }

        public void Configure(TextAsset set, TextMesh text, float cap)
        {
            glyphs = set;
            source = text;
            capHeight = cap;
            m_Built = null;
            Rebuild();
        }

        void OnEnable() => m_Built = null;

        void LateUpdate()
        {
            if (source != null && source.text != m_Built) Rebuild();
        }

        public void Rebuild()
        {
            if (source == null || glyphs == null) return;
            if (m_Filter == null && !TryGetComponent(out m_Filter)) m_Filter = gameObject.AddComponent<MeshFilter>();
            Mesh mesh = m_Filter.sharedMesh;
            if (mesh == null || mesh.name != "ComicGlyphText")
            {
                mesh = new Mesh { name = "ComicGlyphText" };
                m_Filter.sharedMesh = mesh;
            }
            Build(Set.Of(glyphs), source.text ?? "", capHeight, tracking, mesh, out float width);
            Width = width;
            m_Built = source.text;
        }

        /// <summary>Centred on the origin (middle-centre, like the nameplate TextMeshes), facing -Z, x to the right.</summary>
        public static void Build(Set set, string text, float cap, float tracking, Mesh mesh, out float width)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            float x = 0f;
            string upper = text.ToUpperInvariant();
            for (int i = 0; i < upper.Length; i++)
            {
                char c = upper[i];
                if (!set.Glyphs.TryGetValue(c, out Glyph g)) { x += set.Space; continue; }
                int start = verts.Count;
                for (int k = 0; k + 1 < g.v.Length; k += 2) verts.Add(new Vector3((x + g.v[k]) * cap, g.v[k + 1] * cap, 0f));
                for (int k = 0; k + 2 < g.t.Length; k += 3)
                {
                    Vector3 a = verts[start + g.t[k]], b = verts[start + g.t[k + 1]], d = verts[start + g.t[k + 2]];
                    // facing -Z (towards a viewer looking along +Z): Unity front faces wind clockwise as seen
                    bool ccw = (b.x - a.x) * (d.y - a.y) - (b.y - a.y) * (d.x - a.x) > 0f;
                    if (ccw) tris.AddRange(new[] { start + g.t[k], start + g.t[k + 2], start + g.t[k + 1] });
                    else tris.AddRange(new[] { start + g.t[k], start + g.t[k + 1], start + g.t[k + 2] });
                }
                x += g.adv + tracking;
            }
            width = Mathf.Max(0f, x - tracking) * cap;
            var offset = new Vector3(-width * 0.5f, -cap * 0.5f, 0f);
            for (int i = 0; i < verts.Count; i++) verts[i] += offset;
            mesh.Clear();
            mesh.SetVertices(verts);
            var normals = new Vector3[verts.Count];
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.back;
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
        }

        [Serializable]
        public sealed class Glyph
        {
            public string c;
            public float adv;
            public float[] v;
            public int[] t;
        }

        [Serializable]
        sealed class SetData
        {
            public float space;
            public Glyph[] glyphs;
        }

        /// <summary>A parsed glyph set (cached per TextAsset).</summary>
        public sealed class Set
        {
            public readonly Dictionary<char, Glyph> Glyphs = new Dictionary<char, Glyph>();
            public float Space;
            static readonly Dictionary<TextAsset, Set> s_Cache = new Dictionary<TextAsset, Set>();

            public static Set Of(TextAsset asset)
            {
                if (s_Cache.TryGetValue(asset, out Set set)) return set;
                var data = JsonUtility.FromJson<SetData>(asset.text);
                set = new Set { Space = data.space > 0f ? data.space : 0.5f };
                foreach (Glyph g in data.glyphs)
                    if (!string.IsNullOrEmpty(g.c)) set.Glyphs[g.c[0]] = g;
                s_Cache[asset] = set;
                return set;
            }
        }
    }
}
