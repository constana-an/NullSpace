using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NullSpace.EditorTools
{
    // Read-only art survey: lists every renderer and collider whose bounds touch a world box in the generated
    // ch8 scene, so blockouts can be placed against real geometry. Nothing is saved.
    // CLI: -executeMethod NullSpace.EditorTools.C8ArtProbe.Dump -probeBox "x0,y0,z0,x1,y1,z1" -probeOut <file.tsv>
    public static class C8ArtProbe
    {
        public static void Dump()
        {
            var args = System.Environment.GetCommandLineArgs();
            string Arg(string k) { int i = System.Array.IndexOf(args, k); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
            var v = (Arg("-probeBox") ?? "19,6,6,32,14,24").Split(',').Select(float.Parse).ToArray();
            var box = new Bounds(); box.SetMinMax(new Vector3(v[0], v[1], v[2]), new Vector3(v[3], v[4], v[5]));
            string outFile = Arg("-probeOut") ?? "Logs/c8-probe.tsv";
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Level_C8_BorrowedScenery.unity", OpenSceneMode.Single);
            var sb = new StringBuilder("kind\tpath\tmaterial\tcenter\tsize\tactive\n");
            static string P(Transform t) => t.parent ? P(t.parent) + "/" + t.name : t.name;
            static string V(Vector3 a) => $"{a.x:F2},{a.y:F2},{a.z:F2}";
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (r.bounds.Intersects(box))
                    sb.Append($"R\t{P(r.transform)}\t{(r.sharedMaterial ? r.sharedMaterial.name : "-")}\t{V(r.bounds.center)}\t{V(r.bounds.size)}\t{r.gameObject.activeInHierarchy}\n");
            foreach (var c in Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (c.bounds.Intersects(box))
                    sb.Append($"C\t{P(c.transform)}\t{c.GetType().Name}\t{V(c.bounds.center)}\t{V(c.bounds.size)}\t{c.enabled && c.gameObject.activeInHierarchy}\n");
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (box.Contains(l.transform.position))
                    sb.Append($"L\t{P(l.transform)}\t{l.type}/{l.intensity:F2}/{l.range:F1}\t{V(l.transform.position)}\t-\t{l.enabled}\n");
            Directory.CreateDirectory(Path.GetDirectoryName(outFile));
            File.WriteAllText(outFile, sb.ToString());
            Debug.Log($"[C8ArtProbe] wrote {outFile}");
        }
    }
}
