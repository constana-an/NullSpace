using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Text dump of every generated level scene: one sorted line per GameObject (path, pose, components and their
    /// key values) plus the render settings. Two dumps diff cleanly, so refactors of the generator can prove they
    /// produce the same scenes, and presentation changes can prove collision did not move (the "Collision" lines).
    /// CLI: -executeMethod NullSpace.EditorTools.LevelSceneFingerprint.GenerateAndDumpBatch -fingerprintOut &lt;dir&gt;
    /// </summary>
    public static class LevelSceneFingerprint
    {
        public const string DefaultOutputFolder = "TestResults/Fingerprint";

        public static void GenerateAndDumpBatch()
        {
            try
            {
                string[] args = Environment.GetCommandLineArgs();
                int i = Array.IndexOf(args, "-fingerprintOut");
                string folder = i >= 0 && i + 1 < args.Length ? args[i + 1] : DefaultOutputFolder;
                List<string> scenes = LevelSceneGenerator.GenerateAll(force: true); // a refactor check must really generate
                DumpScenes(scenes, folder);
                Debug.Log($"[LevelSceneFingerprint] Wrote {scenes.Count} fingerprint(s) to {folder}");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        public static void DumpScenes(IEnumerable<string> scenePaths, string folder)
        {
            Directory.CreateDirectory(folder);
            foreach (string path in scenePaths)
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                File.WriteAllText(Path.Combine(folder, Path.GetFileNameWithoutExtension(path) + ".txt"), Describe(scene));
            }
        }

        public static string Describe(Scene scene)
        {
            var lines = new List<string>();
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    lines.Add(DescribeObject(t));
            lines.Sort(StringComparer.Ordinal);
            lines.Add($"~RenderSettings ambient={RenderSettings.ambientMode} sky={C(RenderSettings.ambientSkyColor)} " +
                      $"equator={C(RenderSettings.ambientEquatorColor)} ground={C(RenderSettings.ambientGroundColor)}");
            return string.Join("\n", lines) + "\n";
        }

        static string DescribeObject(Transform t)
        {
            var sb = new StringBuilder(PathOf(t));
            sb.Append(t.gameObject.activeSelf ? "" : " [inactive]");
            sb.Append($" p={V(t.localPosition)} r={V(t.localEulerAngles)} s={V(t.localScale)}");
            foreach (Component c in t.GetComponents<Component>())
            {
                if (c == null || c is Transform) continue;
                sb.Append(" | ").Append(c.GetType().Name);
                switch (c)
                {
                    case BoxCollider box: sb.Append($" c={V(box.center)} size={V(box.size)} trig={box.isTrigger}"); break;
                    case CapsuleCollider cap: sb.Append($" h={F(cap.height)} r={F(cap.radius)}"); break;
                    case MeshFilter mf: sb.Append($" mesh={(mf.sharedMesh != null ? mf.sharedMesh.name : "null")}"); break;
                    case Renderer r:
                        sb.Append(" mats=").Append(string.Join(",", r.sharedMaterials.Select(m => m != null ? m.name : "null")));
                        sb.Append($" shadows={r.shadowCastingMode}");
                        break;
                    case Light l: sb.Append($" {l.type} col={C(l.color)} i={F(l.intensity)} range={F(l.range)} shadows={l.shadows}"); break;
                    case Camera cam: sb.Append($" clear={cam.clearFlags} bg={C(cam.backgroundColor)}"); break;
                    case TextMesh tm: sb.Append($" text={tm.text}"); break;
                }
            }
            return sb.ToString();
        }

        static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
        static string F(float f) => f.ToString("0.###", CultureInfo.InvariantCulture);
        static string V(Vector3 v) => $"({F(v.x)},{F(v.y)},{F(v.z)})";
        static string C(Color c) => $"({F(c.r)},{F(c.g)},{F(c.b)},{F(c.a)})";
    }
}
