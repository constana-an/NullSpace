using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// 借景 P8 §3: the bamboo court retaining wall (Blender batch BambooWall) must leave borrowed stair B's envelope
    /// clear. Stair B runs x 15.0-19.8 at |z| &lt; 0.8 with its head against the wall, so inside the stair bay
    /// (|z| &lt; 0.99, the bay out to its jambs), above the plinth and below the coping, nothing may stand proud of x 19.795. The meshes are
    /// not readable at runtime, so this reads the imported model in the Editor.
    /// </summary>
    public class C8BambooWallTests
    {
        const string Model = "Assets/_Project/Art/GardenP8/BambooWall.fbx";

        [Test]
        public void BambooWall_LeavesStairBEnvelopeClear()
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            Assert.IsNotNull(root, Model);
            var filters = root.GetComponentsInChildren<MeshFilter>();
            Assert.Greater(filters.Length, 3);
            // C8ArtLibrary.Load turns a batch 180 degrees about Y when it imports facing the other way; do the same.
            var turn = Quaternion.identity;
            if (filters[0].transform.TransformPoint(filters[0].sharedMesh.bounds.center).x < 0)
                turn = Quaternion.Euler(0, 180, 0);
            int checkedVertices = 0;
            foreach (var filter in filters)
            {
                foreach (var vertex in filter.sharedMesh.vertices)
                {
                    var v = turn * filter.transform.TransformPoint(vertex);
                    if (Mathf.Abs(v.z) < .99f && v.y > .46f && v.y < 3.25f)
                    {
                        checkedVertices++;
                        Assert.GreaterOrEqual(v.x, 19.795f, filter.name + " intrudes into stair B at " + v);
                    }
                }
            }
            Assert.Greater(checkedVertices, 0, "the bay must be modelled (axes or placement changed?)");
        }
    }
}
