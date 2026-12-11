using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Z-fighting finder (playtest 2026-12-11, ch7 ticket gate / locker 07): two visible faces of different renderers in
    /// one plane, facing the same way and overlapping, flicker and break into triangles as the camera moves. Checks every
    /// enabled mesh renderer that the generator builds at run time (a built-in or code-made mesh: slot plates, dressing
    /// boxes, greybox fixtures) against every enabled mesh renderer in the scene (including compiled / imported art).
    /// Pairs of imported meshes are the Blender line's business (its own QA) and are not looked at. Back-to-back faces
    /// (opposite normals) are fine: one of them is always culled; so are two faces with the same material (the fight
    /// cannot be seen: mitred rims, frame corners).
    /// </summary>
    public static class CoplanarFaceCheck
    {
        /// <summary>Faces closer than this along their normal count as one plane (0.5 mm; 1 mm and more resolve fine with
        /// the 0.05 m near plane and reversed-Z float depth).</summary>
        public const float PlaneEpsilon = 0.0005f;
        /// <summary>Smaller shared areas are ignored (1 cm²: touching edges, slivers).</summary>
        public const float MinArea = 1e-4f;

        public struct Hit
        {
            public Renderer A, B;
            public float Area;
            public Vector3 Point, Normal;
            public override string ToString() =>
                $"{PathOf(A.transform)} x {PathOf(B.transform)}: {Area * 1e4f:0.#} cm² at {Fmt(Point)} facing {Fmt(Normal)}" +
                $" (in {A.transform.parent?.name}: {Fmt4(A.transform.parent != null ? A.transform.parent.InverseTransformPoint(Point) : Point)})";
        }

        static string Fmt(Vector3 v) => $"({v.x:0.###}, {v.y:0.###}, {v.z:0.###})";
        static string Fmt4(Vector3 v) => $"({v.x:0.0000}, {v.y:0.0000}, {v.z:0.0000})";

        public static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (int i = 0; t != null && i < 5; t = t.parent, i++) parts.Add(t.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        /// <summary>A mesh made by code or Unity's built-in primitive (what the generator places), not an imported model.</summary>
        public static bool IsRuntimeMesh(Mesh mesh)
        {
            if (mesh == null) return false;
            string path = AssetDatabase.GetAssetPath(mesh);
            return string.IsNullOrEmpty(path) || path.StartsWith("Library/", StringComparison.Ordinal) || path.EndsWith(".asset", StringComparison.Ordinal);
        }

        struct Tri
        {
            public int Owner;
            public Vector3 A, B, C, N;
            public float D;
            public Material Mat;
        }

        static bool Visible(Renderer r) =>
            r.enabled && r.gameObject.activeInHierarchy && r is MeshRenderer && r.GetComponent<TextMesh>() == null &&
            r.TryGetComponent(out MeshFilter f) && f.sharedMesh != null && r.sharedMaterials.Any(m => m != null);

        public static List<Hit> Find(Scene scene) =>
            Find(scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(false)));

        public static List<Hit> Find(IEnumerable<Renderer> all)
        {
            List<Renderer> renderers = all.Where(Visible).ToList();
            var runtime = renderers.Select(r => IsRuntimeMesh(r.GetComponent<MeshFilter>().sharedMesh)).ToArray();
            // runtime triangles, bucketed by dominant normal axis / sign and plane offset (1 cm bins): a coplanar
            // candidate shares a bucket or a neighbour. Imported meshes (large compiled shells) are streamed past them.
            var tris = new List<Tri>();
            var buckets = new Dictionary<(int axis, long bin), List<int>>();
            for (int i = 0; i < renderers.Count; i++)
            {
                if (!runtime[i]) continue;
                foreach (Tri t in Triangles(renderers[i], i))
                {
                    tris.Add(t);
                    var key = (Axis(t.N), Bin(t.D));
                    if (!buckets.TryGetValue(key, out List<int> list)) buckets[key] = list = new List<int>();
                    list.Add(tris.Count - 1);
                }
            }

            var found = new Dictionary<(int, int), Hit>();
            for (int i = 0; i < renderers.Count; i++)
                foreach (Tri o in Triangles(renderers[i], i))
                {
                    int axis = Axis(o.N);
                    long bin = Bin(o.D);
                    for (long b = bin - 1; b <= bin + 1; b++)
                    {
                        if (!buckets.TryGetValue((axis, b), out List<int> list)) continue;
                        foreach (int si in list)
                        {
                            Tri s = tris[si];
                            if (o.Owner == s.Owner) continue;
                            if (runtime[o.Owner] && o.Owner < s.Owner) continue; // each runtime pair once
                            if (s.Mat == o.Mat) continue; // one material on both: the fight cannot be seen
                            if (Vector3.Dot(s.N, o.N) < 0.9995f) continue;
                            if (Mathf.Abs(Vector3.Dot(s.N, o.A) - s.D) > PlaneEpsilon ||
                                Mathf.Abs(Vector3.Dot(s.N, o.B) - s.D) > PlaneEpsilon ||
                                Mathf.Abs(Vector3.Dot(s.N, o.C) - s.D) > PlaneEpsilon) continue;
                            float area = OverlapArea(s, o, out Vector3 at);
                            if (area <= 0f) continue;
                            int lo = Mathf.Min(s.Owner, o.Owner), hi = Mathf.Max(s.Owner, o.Owner);
                            found.TryGetValue((lo, hi), out Hit h);
                            if (h.A == null) h = new Hit { A = renderers[s.Owner], B = renderers[o.Owner], Point = at, Normal = s.N };
                            h.Area += area;
                            found[(lo, hi)] = h;
                        }
                    }
                }
            return found.Values.Where(h => h.Area >= MinArea).OrderBy(h => PathOf(h.A.transform)).ThenBy(h => PathOf(h.B.transform)).ToList();
        }

        static long Bin(float d) => (long)Mathf.Floor(d / 0.01f);

        static IEnumerable<Tri> Triangles(Renderer r, int owner)
        {
            Mesh mesh = r.GetComponent<MeshFilter>().sharedMesh;
            Matrix4x4 m = r.localToWorldMatrix;
            Vector3[] v = mesh.vertices;
            Material[] mats = r.sharedMaterials;
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                if (mesh.GetTopology(sub) != MeshTopology.Triangles) continue;
                Material mat = mats.Length == 0 ? null : mats[Mathf.Min(sub, mats.Length - 1)];
                int[] idx = mesh.GetTriangles(sub);
                for (int k = 0; k + 2 < idx.Length; k += 3)
                {
                    Vector3 a = m.MultiplyPoint3x4(v[idx[k]]), b = m.MultiplyPoint3x4(v[idx[k + 1]]), c = m.MultiplyPoint3x4(v[idx[k + 2]]);
                    Vector3 n = Vector3.Cross(b - a, c - a);
                    float len = n.magnitude;
                    if (len < 1e-8f) continue;
                    n /= len;
                    yield return new Tri { Owner = owner, A = a, B = b, C = c, N = n, D = Vector3.Dot(n, a), Mat = mat };
                }
            }
        }

        static int Axis(Vector3 n)
        {
            float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
            int i = ax >= ay && ax >= az ? 0 : ay >= az ? 1 : 2;
            return i * 2 + (n[i] >= 0f ? 0 : 1);
        }

        /// <summary>Shared area of two coplanar triangles (convex clip in the plane), and its centroid.</summary>
        static float OverlapArea(Tri s, Tri o, out Vector3 centroid)
        {
            Vector3 u = Vector3.Cross(s.N, Mathf.Abs(s.N.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 w = Vector3.Cross(s.N, u);
            Vector2 P(Vector3 p) => new Vector2(Vector3.Dot(p, u), Vector3.Dot(p, w));
            var poly = new List<Vector2> { P(s.A), P(s.B), P(s.C) };
            var clip = new[] { P(o.A), P(o.B), P(o.C) };
            if (Cross(clip[1] - clip[0], clip[2] - clip[0]) < 0f) (clip[1], clip[2]) = (clip[2], clip[1]);
            for (int e = 0; e < 3 && poly.Count > 0; e++)
            {
                Vector2 c0 = clip[e], c1 = clip[(e + 1) % 3];
                var next = new List<Vector2>();
                for (int i = 0; i < poly.Count; i++)
                {
                    Vector2 p0 = poly[i], p1 = poly[(i + 1) % poly.Count];
                    float d0 = Cross(c1 - c0, p0 - c0), d1 = Cross(c1 - c0, p1 - c0);
                    if (d0 >= 0f) next.Add(p0);
                    if ((d0 >= 0f) != (d1 >= 0f)) next.Add(p0 + (p1 - p0) * (d0 / (d0 - d1)));
                }
                poly = next;
            }
            centroid = (s.A + s.B + s.C) / 3f;
            if (poly.Count < 3) return 0f;
            float area = 0f;
            Vector2 sum = Vector2.zero;
            for (int i = 0; i < poly.Count; i++)
            {
                area += Cross(poly[i], poly[(i + 1) % poly.Count]);
                sum += poly[i];
            }
            area = Mathf.Abs(area) * 0.5f;
            Vector2 c = sum / poly.Count;
            centroid = u * c.x + w * c.y + s.N * s.D;
            return area;
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        /// <summary>Batch / script entry: list the hits of generated scenes (<c>-coplanarLevels A,B</c>, default
        /// Level_C7_Opera) into the log, one <c>[CoplanarFaceCheck]</c> line each; <c>-coplanarGenerate</c> regenerates each
        /// level first (GenerateOne, outside the generation cache).</summary>
        public static void DumpBatch()
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-coplanarLevels");
            string[] levels = at >= 0 && at + 1 < args.Length ? args[at + 1].Split(',') : new[] { "Level_C7_Opera" };
            bool generate = Array.IndexOf(args, "-coplanarGenerate") >= 0;
            foreach (string level in levels)
            {
                if (generate) LevelSceneGenerator.GenerateOne(level);
                Dump(level);
            }
        }

        public static int Dump(string levelId)
        {
            string path = $"{LevelSceneGenerator.ScenesFolder}/{levelId}.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Additive);
            try
            {
                List<Hit> hits = Find(scene);
                foreach (Hit h in hits) Debug.Log("[CoplanarFaceCheck] " + levelId + " " + h);
                Debug.Log($"[CoplanarFaceCheck] {levelId}: {hits.Count} coplanar pair(s)");
                return hits.Count;
            }
            finally { if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
