using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace NullSpace.EditorTools
{
    // Replace only the surveyed stone blocks. Both original FBXs, including collision, stay intact.
    [ScriptedImporter(4, "courtbed")]
    public sealed class CourtBedImporter : ScriptedImporter
    {
        public const string Floor = "SM_PS_Court_Terraces_And_Basin";
        public const string Passage = "SM_PS_Lower_Passage_And_Piers";
        public const string PassageMesh = "Gallery bed";

        [System.Serializable]
        internal class Stone
        {
            public float[] lo, hi;
            public Bounds Envelope()
            {
                var box = new Bounds();
                box.SetMinMax(new Vector3(lo[0], lo[1], lo[2]), new Vector3(hi[0], hi[1], hi[2]));
                return box;
            }
        }

        [System.Serializable]
        class Survey
        {
            public Stone[] stair, lower, upper, gallery;
        }

        public override void OnImportAsset(AssetImportContext ctx)
        {
            string source = Path.GetDirectoryName(ctx.assetPath).Replace('\\', '/') + "/ParadoxV103_Lookdev.fbx";
            ctx.DependsOnArtifact(source);
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(source).transform;
            var survey = JsonUtility.FromJson<Survey>(File.ReadAllText(ctx.assetPath));
            if (survey.stair.Length != 34 || survey.lower.Length != 30 ||
                survey.upper.Length != 30 || survey.gallery.Length != 24)
                throw new InvalidDataException("Unexpected watercourt survey");
            var court = Cut(root.Find(Floor), survey.stair.Concat(survey.lower).Concat(survey.upper).ToArray(),
                survey.stair.Length);
            court.name = "Terraces below the court stair";
            var passage = Cut(root.Find(Passage), survey.gallery, 0);
            passage.name = PassageMesh;
            ctx.AddObjectToAsset("bed", court);
            ctx.AddObjectToAsset("passage", passage);
            ctx.SetMainObject(court);
        }

        internal static Mesh Cut(Transform floor, Stone[] stones, int stairCount, Mesh source = null)
        {
            var bed = Object.Instantiate(source ? source : floor.GetComponent<MeshFilter>().sharedMesh);
            var slots = stones.Select(s => s.Envelope()).ToArray();
            // Weld coincident corners across UV and normal splits for classification only.
            // The footing under the fork partly overlaps a flagstone. Match whole islands.
            var vertices = bed.vertices;
            var parent = new int[vertices.Length];
            var corners = new Dictionary<Vector3,int>();
            int Root(int id)
            {
                while (id != parent[id]) { parent[id] = parent[parent[id]]; id = parent[id]; }
                return id;
            }
            for (int i = 0; i < vertices.Length; i++)
            {
                if (!corners.TryGetValue(vertices[i], out int first)) corners[vertices[i]] = first = i;
                parent[i] = first;
            }
            var triangles = bed.triangles;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int root = Root(triangles[i]);
                parent[Root(triangles[i+1])] = root;
                parent[Root(triangles[i+2])] = root;
            }
            var islands = new Dictionary<int,Bounds>();
            for (int i = 0; i < vertices.Length; i++)
            {
                int root = Root(i);
                var pt = floor.TransformPoint(vertices[i]);
                if (!islands.TryGetValue(root, out var bounds)) bounds = new Bounds(pt, Vector3.zero);
                bounds.Encapsulate(pt);
                islands[root] = bounds;
            }
            var matched = new Dictionary<int,int>();
            foreach (var pair in islands)
            {
                for (int j = 0; j < slots.Length; j++)
                    if ((slots[j].min-pair.Value.min).sqrMagnitude < 1e-6f &&
                        (slots[j].max-pair.Value.max).sqrMagnitude < 1e-6f)
                        matched.Add(pair.Key, j);
            }
            int[] removed = new int[slots.Length];
            for (int sub = 0; sub < bed.subMeshCount; sub++)
            {
                int[] src = bed.GetTriangles(sub);
                int count = 0;
                for (int i = 0; i < src.Length; i += 3)
                {
                    if (matched.TryGetValue(Root(src[i]), out int j)) { removed[j]++; continue; }
                    src[count++] = src[i]; src[count++] = src[i+1]; src[count++] = src[i+2];
                }
                bed.SetTriangles(src, 0, count, sub, false);
            }
            for (int i = 0; i < removed.Length; i++)
                if (removed[i] != (i < stairCount ? 12 : 44))
                    throw new InvalidDataException($"Check source blocks in {floor.name}: " + string.Join(",", removed));
            return bed;
        }
    }
}
