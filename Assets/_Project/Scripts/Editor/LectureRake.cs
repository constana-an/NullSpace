using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    // V26: the adopted V25 r9 fixed seating (Tools/Visual25/Lecture). Mesh from rake.bytes (export.py of the r9
    // Blender study); the generated Rake.asset is not versioned. No per-frame material or collider changes.
    static class LectureRake
    {
        const string Folder = "Assets/_Project/Art/SchoolLecture/";

        internal static void Install(Transform room)
        {
            var geometry = room.Find(NullSpace.Rooms.GreyboxRoomBuilder.GeometryName);
            var shell = geometry.Find(SchoolLevelStyle.ShellName).GetComponent<MeshRenderer>().sharedMaterial;
            if (!shell.HasProperty("_LTKeep")) throw new InvalidDataException("Missing lecture sweep shader");
            shell.SetFloat("_LTKeep", 1f);
            EditorUtility.SetDirty(shell);
            int seats = 0;
            foreach (var r in geometry.GetComponentsInChildren<Renderer>(true))
            {
                bool block = r.name.StartsWith("Fixture_LT_Seats_", StringComparison.Ordinal);
                if (block) ++seats;
                if (block || r.name == "Tiers_North" || r.name == "Tiers_South") r.enabled = false;
            }
            if (seats != 24) throw new InvalidDataException("Lecture fixture renderers: " + seats);
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"Rake.asset");
            if (!mesh)
            {
                mesh = new Mesh { name = "LT fixed seating" };
                AssetDatabase.CreateAsset(mesh, Folder+"Rake.asset");
            }
            using (var r = new BinaryReader(File.OpenRead(Folder+"rake.bytes")))
            {
                int count = r.ReadInt32(), n = r.ReadInt32();
                if (count <= 0 || count > 65535 || n <= 0 || n % 3 != 0 || r.BaseStream.Length != 8L+40L*count+2L*n)
                    throw new InvalidDataException("Bad lecture mesh");
                var pos = new Vector3[count];
                var normals = new Vector3[count];
                var colors = new Color32[count];
                var uv = new Vector2[count];
                Vector3 Read3() => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                for (int i = 0; i < count; i++)
                {
                    pos[i] = Read3();
                    normals[i] = Read3();
                    var rgb = Read3();
                    colors[i] = new Color(rgb.x,rgb.y,rgb.z,1);
                    uv[i] = new Vector2(r.ReadSingle(), 0);
                }
                int[] indices = new int[n];
                for (int i = 0; i < n; i++) indices[i] = r.ReadUInt16();
                mesh.Clear();
                mesh.vertices = pos;
                mesh.normals = normals;
                mesh.colors32 = colors;
                mesh.uv = uv;
                mesh.triangles = indices;
                mesh.RecalculateBounds();
                if (Mathf.Abs(mesh.bounds.size.z - 7.7f) > .01f || mesh.bounds.max.y > 7.7f)
                    throw new InvalidDataException("Unexpected LT bounds " + mesh.bounds);
            }
            EditorUtility.SetDirty(mesh);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(Folder+"LT.mat");
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(Folder+"Lecture.shader");
            if (!shader) throw new InvalidDataException("Lecture shader missing");
            if (!mat)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, Folder+"LT.mat");
            }
            mat.shader = shader;
            EditorUtility.SetDirty(mat);
            var go = new GameObject("LT Fixed Rake");
            go.transform.SetParent(geometry,false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            Debug.Log($"[LectureRake] {mesh.vertexCount} verts, {mesh.triangles.Length/3} tris, bounds {mesh.bounds}, blocks {seats}");
        }
    }
}
