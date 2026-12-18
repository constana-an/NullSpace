using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Cinematic v2 review aid: render-only grey proxies for structure proposals, loaded at run time so the tracked
    /// campaign scene is untouched. Off unless the player is started with -sanctuaryCourtGraybox [json].
    /// No colliders are created.
    /// </summary>
    public static class SanctuaryGraybox
    {
        public const string Argument = "-sanctuaryCourtGraybox";
        public const string DataPath = "Sanctuary/CourtGraybox";

        [Serializable] public sealed class Box { public string name; public float[] min, max; }
        [Serializable] public sealed class Data { public string note; public Box[] boxes; }

        public static GameObject Install(Scene scene)
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, Argument);
            if (at < 0) return null;
            string json, source;
            if (at + 1 < args.Length && !args[at + 1].StartsWith("-", StringComparison.Ordinal))
            { source = args[at + 1]; json = File.ReadAllText(source); }
            else { source = "Resources/" + DataPath; json = Resources.Load<TextAsset>(DataPath).text; }
            return Build(scene, JsonUtility.FromJson<Data>(json), source);
        }

        public static GameObject Build(Scene scene, Data data, string source)
        {
            var root = new GameObject("Cinematic v2 court graybox (proxy)");
            SceneManager.MoveGameObjectToScene(root, scene);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var grey = new Material(shader) { name = "V2 graybox proxy" };
            grey.SetColor("_BaseColor", new Color(.62f, .6f, .57f));
            grey.SetFloat("_Smoothness", .25f);
            var cube = CubeMesh();
            foreach (var b in data.boxes)
            {
                var go = new GameObject(b.name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(root.transform, false);
                var min = new Vector3(b.min[0], b.min[1], b.min[2]);
                var max = new Vector3(b.max[0], b.max[1], b.max[2]);
                go.transform.position = (min + max) * .5f;
                go.transform.localScale = max - min;
                go.GetComponent<MeshFilter>().sharedMesh = cube;
                go.GetComponent<MeshRenderer>().sharedMaterial = grey;
            }
            Debug.Log($"[SanctuaryGraybox] {data.boxes.Length} proxies from {source}");
            return root;
        }

        static Mesh CubeMesh() => Resources.GetBuiltinResource<Mesh>("Cube.fbx");
    }
}
