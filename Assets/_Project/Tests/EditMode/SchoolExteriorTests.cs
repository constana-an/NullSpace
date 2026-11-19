using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Rendering;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Chapter 4 exterior polish (Editor/SchoolExterior.cs): meshes face out, the synthesized prop sounds are
    /// real sounds, the goal net catches a ball, and the shaft's floor numbers follow the main block's floors.</summary>
    public class SchoolExteriorTests
    {
        static void AssertOutward(Mesh mesh, Vector3 centre)
        {
            Vector3[] v = mesh.vertices;
            int[] t = mesh.triangles;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a);
                Assert.Greater(Vector3.Dot(n, (a + b + c) / 3f - centre), 0f, $"{mesh.name}: triangle {i / 3} faces inward");
            }
        }

        [Test]
        public void BallAndBoxMeshes_FaceOutward_BallHasDarkPentagons()
        {
            Mesh ball = SchoolExterior.BallMesh(0.11f);
            AssertOutward(ball, Vector3.zero);
            Assert.AreEqual(0.11f, ball.bounds.extents.x, 0.002f);
            Color[] cols = ball.colors;
            float dark = cols.Count(c => c.r < 0.3f) / (float)cols.Length;
            Assert.That(dark, Is.InRange(0.08f, 0.45f), "dark pentagon share");
            AssertOutward(SchoolExterior.Box(new Vector3(0.3f, 0.1f, 0.05f)), Vector3.zero);
        }

        [Test]
        public void NetMesh_PinnedAtTheFrame_FreeInTheMiddle_BehindTheGoalLine()
        {
            Vector3 mouth = new Vector3(36.5f, -0.15f, -22.5f);
            Mesh net = SchoolExterior.NetMesh(mouth, Vector3.right);
            Color[] cols = net.colors;
            Vector3[] v = net.vertices;
            Assert.AreEqual(0f, cols.Min(c => c.a), 1e-4f, "edges pinned");
            Assert.Greater(cols.Max(c => c.a), 0.9f, "middles free");
            foreach (Vector3 p in v)
            {
                Assert.GreaterOrEqual(p.x, mouth.x - 1e-3f, "the net is behind the goal line");
                Assert.LessOrEqual(Mathf.Abs(p.z - mouth.z), SchoolExterior.GoalWidth * 0.5f + 0.1f);
                Assert.LessOrEqual(p.y, mouth.y + SchoolExterior.GoalHeight + 0.01f);
            }
        }

        [Test]
        public void GoalNet_CatchesABallRunningIntoTheBack()
        {
            var go = new GameObject("net");
            try
            {
                var net = go.AddComponent<SchoolGoalNet>();
                Vector3 mouth = new Vector3(0f, 0f, 0f);
                net.Configure(mouth, Vector3.right, 3f, 2f, 1.25f, 0.75f, null);
                Vector3 v = new Vector3(10f, 0f, 0f);
                Assert.IsFalse(net.Catch(new Vector3(-1f, 0.3f, 0f), 0.11f, ref v), "in front of the goal: nothing");
                Assert.IsTrue(net.Catch(new Vector3(1.2f, 0.3f, 0f), 0.11f, ref v), "at the back of the net: caught");
                Assert.LessOrEqual(v.x, 0f, "no longer moving out through the net");
                Assert.AreEqual(1, net.Catches);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void PropSounds_AreShortAudibleAndNeverClip()
        {
            foreach (SchoolPropAudio.Kind kind in System.Enum.GetValues(typeof(SchoolPropAudio.Kind)))
            {
                float[] d = SchoolPropAudio.Synth(kind);
                Assert.That(d.Length / (float)SchoolPropAudio.SampleRate, Is.InRange(0.05f, 0.6f), $"{kind} length");
                float peak = d.Max(Mathf.Abs);
                Assert.That(peak, Is.InRange(0.1f, 0.96f), $"{kind} peak");
                Assert.Less(Mathf.Abs(d[d.Length - 1]), 0.01f, $"{kind} ends at silence (no click)");
            }
        }

        [Test]
        public void ShaftFloorNumbers_FollowTheFourMetreFloors()
        {
            Assert.AreEqual(1, SchoolExterior.FloorOf(1.2f));
            Assert.AreEqual(2, SchoolExterior.FloorOf(5.25f));
            Assert.AreEqual(3, SchoolExterior.FloorOf(9.25f));
            Assert.AreEqual(4, SchoolExterior.FloorOf(13.25f));
            Assert.AreEqual(5, SchoolExterior.FloorOf(18.75f));
        }

        [Test]
        public void FacadePatch_FacesOutOfTheWall_UnlitFacadeTile()
        {
            Vector3 c = new Vector3(-7.2f, 1.25f, -0.27f);
            Mesh m = SchoolExterior.FacadePatch(c, Vector3.back, Vector3.right, 2.6f, 2.6f);
            AssertOutward(m, c + Vector3.forward);
            Assert.AreEqual(2.6f, m.bounds.size.x, 1e-3f);
            Assert.AreEqual(2.6f, m.bounds.size.y, 1e-3f);
            Assert.IsTrue(m.uv3.All(u => u == new Vector2(3f, 2f)), "texture 3 (facade tile), mode 2 (unlit)");
        }

        [Test]
        public void FlagRope_Gust_StaysInRange()
        {
            for (float t = 0f; t < 120f; t += 0.37f) Assert.That(SchoolFlagRope.Gust(t), Is.InRange(0f, 1f));
        }
    }
}
