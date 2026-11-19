using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Size of chapter 4's compiled meshes (Art/CompiledSchool/**): vertex / triangle counts, vertex layouts and the
    /// sum of Profiler.GetRuntimeMemorySizeLong, plus a collision fingerprint of the generated Level_C4_School (the
    /// "Collision" lines of <see cref="LevelSceneFingerprint"/>), for before / after comparisons of import settings.
    /// CLI: -executeMethod NullSpace.EditorTools.SchoolMeshStats.Batch [-statsOut &lt;dir&gt;] [-noGenerate]
    /// Run under the Unity lock (Logs/.verify.lock), Editor closed.
    /// </summary>
    public static class SchoolMeshStats
    {
        public static void Batch()
        {
            try
            {
                string[] args = Environment.GetCommandLineArgs();
                int i = Array.IndexOf(args, "-statsOut");
                string folder = i >= 0 && i + 1 < args.Length ? args[i + 1] : "TestResults/SchoolMeshStats";
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, "meshes.txt"), Report());
                if (!args.Contains("-noGenerate"))
                {
                    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                    ComicCapture.GenerateOne(SchoolCapture.DefaultLevel, comic: false);
                    LevelSceneFingerprint.DumpScenes(new[] { ArtCapture.ScenePathOf(SchoolCapture.DefaultLevel) }, folder);
                }
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        public static string Report()
        {
            var lines = new List<string>();
            long bytes = 0, verts = 0, tris = 0;
            var layouts = new Dictionary<string, int>();
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { SchoolLevelStyle.CompiledFolder }).OrderBy(g => AssetDatabase.GUIDToAssetPath(g)))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                foreach (Mesh mesh in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>())
                {
                    long size = Profiler.GetRuntimeMemorySizeLong(mesh);
                    long t = 0;
                    for (int s = 0; s < mesh.subMeshCount; s++) t += mesh.GetIndexCount(s) / 3;
                    string layout = string.Join(" ", mesh.GetVertexAttributes().Select(a => $"{a.attribute}:{a.format}x{a.dimension}"));
                    layouts[layout] = layouts.TryGetValue(layout, out int c) ? c + 1 : 1;
                    lines.Add($"{path} {mesh.name} verts={mesh.vertexCount} tris={t} stride={mesh.GetVertexBufferStride(0)} " +
                              $"index={mesh.indexFormat} bytes={size}");
                    bytes += size;
                    verts += mesh.vertexCount;
                    tris += t;
                }
            }
            lines.Sort(StringComparer.Ordinal);
            lines.Add($"~TOTAL meshes={lines.Count} verts={verts} tris={tris} runtimeBytes={bytes} ({bytes / 1048576.0:F1} MB)");
            foreach (var kv in layouts.OrderByDescending(k => k.Value)) lines.Add($"~LAYOUT x{kv.Value}: {kv.Key}");
            string text = string.Join("\n", lines) + "\n";
            Debug.Log($"[SchoolMeshStats] meshes={lines.Count(l => !l.StartsWith("~"))} verts={verts} tris={tris} runtime {bytes / 1048576.0:F1} MB; " +
                      string.Join(" | ", layouts.Keys));
            return text;
        }
    }
}
