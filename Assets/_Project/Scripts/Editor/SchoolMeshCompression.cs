using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Chapter 4's compiled meshes (Art/CompiledSchool/** only) get a smaller vertex layout on import, without touching
    /// the FBX files (no Blender recompile). What SHD_School_Compiled reads, and how it is stored:
    ///   position  f32 × 3        (unchanged)
    ///   normal    SNorm8 × 4     (was f32 × 3; lighting / fog only, 1/127 steps)
    ///   (tangent  dropped: the shader has no tangent input; SchoolCompiledImport already imports none)
    ///   colour    UNorm8 × 4     (unchanged)
    ///   uv0       f32 × 2        (unchanged: metric texture coordinates, tens of repeats)
    ///   uv1       UNorm16 × 2    when every value is in [0, 1] (light-map atlas only); f32 × 2 otherwise (the mesh
    ///                            also has per-vertex light, mode 4, with HDR red / green in uv1). Half was tried for
    ///                            these (2026-11-19): it rounds the atlas coordinates enough to show along light-map
    ///                            chart edges (pixel diff up to 121/255 on ledges and cornices), so uv1 stays f32 here
    ///   uv2       f16 × 2        (texture id / surface mode: small integers, exact in half)
    ///   uv3       f16 × 2        (blue of the per-vertex light, HDR)
    /// Index buffers, sub-meshes and bounds are kept. Every Editor reader uses the Mesh API (vertices, normals,
    /// GetUVs, colors), which converts from these formats.
    /// </summary>
    public sealed class SchoolMeshCompression : AssetPostprocessor
    {
        public override uint GetVersion() => 3;
        // after SchoolCompiledImport and the default import
        public override int GetPostprocessOrder() => 100;

        bool Compiled => assetPath.StartsWith(SchoolLevelStyle.CompiledFolder + "/", StringComparison.Ordinal);

        void OnPostprocessModel(GameObject root)
        {
            if (!Compiled) return;
            var done = new HashSet<Mesh>();
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null && done.Add(mf.sharedMesh)) Compress(mf.sharedMesh);
        }

        /// <summary>Rewrites <paramref name="mesh"/> in the compact layout; returns the new vertex stride.</summary>
        public static int Compress(Mesh mesh)
        {
            int n = mesh.vertexCount;
            if (n == 0) return 0;
            Vector3[] p = mesh.vertices;
            Vector3[] nrm = mesh.HasVertexAttribute(VertexAttribute.Normal) ? mesh.normals : null;
            Color32[] col = mesh.HasVertexAttribute(VertexAttribute.Color) ? mesh.colors32 : null;
            var uv = new List<Vector2>[4];
            for (int c = 0; c < 4; c++)
            {
                if (!mesh.HasVertexAttribute(VertexAttribute.TexCoord0 + c)) continue;
                uv[c] = new List<Vector2>(n);
                mesh.GetUVs(c, uv[c]);
            }
            bool uv1Unorm = uv[1] != null && uv[1].TrueForAll(v => v.x >= 0f && v.x <= 1f && v.y >= 0f && v.y <= 1f);

            // indices and sub-meshes (absolute indices, re-applied after the vertex buffer changes)
            Bounds bounds = mesh.bounds;
            IndexFormat indexFormat = mesh.indexFormat;
            int subCount = mesh.subMeshCount;
            var subs = new SubMeshDescriptor[subCount];
            var indices = new List<int>[subCount];
            int total = 0;
            for (int s = 0; s < subCount; s++)
            {
                subs[s] = mesh.GetSubMesh(s);
                indices[s] = new List<int>();
                mesh.GetIndices(indices[s], s, true);
                total += indices[s].Count;
            }

            var attrs = new List<VertexAttributeDescriptor> { new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3) };
            if (nrm != null) attrs.Add(new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4));
            if (col != null) attrs.Add(new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4));
            if (uv[0] != null) attrs.Add(new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2));
            if (uv[1] != null) attrs.Add(new VertexAttributeDescriptor(VertexAttribute.TexCoord1, uv1Unorm ? VertexAttributeFormat.UNorm16 : VertexAttributeFormat.Float32, 2));
            if (uv[2] != null) attrs.Add(new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.Float16, 2));
            if (uv[3] != null) attrs.Add(new VertexAttributeDescriptor(VertexAttribute.TexCoord3, VertexAttributeFormat.Float16, 2));
            int stride = 12 + (nrm != null ? 4 : 0) + (col != null ? 4 : 0) + (uv[0] != null ? 8 : 0)
                         + (uv[1] != null ? (uv1Unorm ? 4 : 8) : 0) + (uv[2] != null ? 4 : 0) + (uv[3] != null ? 4 : 0);

            var data = new NativeArray<byte>(n * stride, Allocator.Temp, NativeArrayOptions.ClearMemory);
            try
            {
                Span<byte> span = data.AsSpan();
                for (int i = 0; i < n; i++)
                {
                    int o = i * stride;
                    F(span, ref o, p[i].x); F(span, ref o, p[i].y); F(span, ref o, p[i].z);
                    if (nrm != null) { Vector3 v = nrm[i]; S8(span, ref o, v.x); S8(span, ref o, v.y); S8(span, ref o, v.z); span[o++] = 0; }
                    if (col != null) { Color32 c = col[i]; span[o++] = c.r; span[o++] = c.g; span[o++] = c.b; span[o++] = c.a; }
                    if (uv[0] != null) { F(span, ref o, uv[0][i].x); F(span, ref o, uv[0][i].y); }
                    if (uv[1] != null)
                    {
                        if (uv1Unorm) { U16(span, ref o, uv[1][i].x); U16(span, ref o, uv[1][i].y); }
                        else { F(span, ref o, uv[1][i].x); F(span, ref o, uv[1][i].y); }
                    }
                    if (uv[2] != null) { H(span, ref o, uv[2][i].x); H(span, ref o, uv[2][i].y); }
                    if (uv[3] != null) { H(span, ref o, uv[3][i].x); H(span, ref o, uv[3][i].y); }
                }
                const MeshUpdateFlags flags = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
                mesh.SetVertexBufferParams(n, attrs.ToArray());
                mesh.SetVertexBufferData(data, 0, 0, data.Length, 0, flags);
            }
            finally { data.Dispose(); }

            mesh.SetIndexBufferParams(total, indexFormat);
            const MeshUpdateFlags indexFlags = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
            if (indexFormat == IndexFormat.UInt16)
            {
                var all = new ushort[total];
                int at = 0;
                for (int s = 0; s < subCount; s++)
                    foreach (int k in indices[s]) all[at++] = (ushort)k;
                mesh.SetIndexBufferData(all, 0, 0, total, indexFlags);
            }
            else
            {
                var all = new int[total];
                int at = 0;
                for (int s = 0; s < subCount; s++) { indices[s].CopyTo(all, at); at += indices[s].Count; }
                mesh.SetIndexBufferData(all, 0, 0, total, indexFlags);
            }
            int start = 0;
            mesh.subMeshCount = subCount;
            for (int s = 0; s < subCount; s++)
            {
                var d = new SubMeshDescriptor(start, indices[s].Count, subs[s].topology) { baseVertex = 0 };
                mesh.SetSubMesh(s, d, MeshUpdateFlags.DontRecalculateBounds);
                start += indices[s].Count;
            }
            mesh.bounds = bounds;
            return stride;
        }

        static void F(Span<byte> s, ref int o, float v) { MemoryMarshal.Write(s.Slice(o, 4), ref v); o += 4; }
        static void H(Span<byte> s, ref int o, float v) { ushort h = Mathf.FloatToHalf(v); MemoryMarshal.Write(s.Slice(o, 2), ref h); o += 2; }
        static void U16(Span<byte> s, ref int o, float v)
        {
            ushort u = (ushort)Mathf.Clamp(Mathf.RoundToInt(v * 65535f), 0, 65535);
            MemoryMarshal.Write(s.Slice(o, 2), ref u);
            o += 2;
        }
        static void S8(Span<byte> s, ref int o, float v) => s[o++] = unchecked((byte)(sbyte)Mathf.Clamp(Mathf.RoundToInt(v * 127f), -127, 127));
    }
}
