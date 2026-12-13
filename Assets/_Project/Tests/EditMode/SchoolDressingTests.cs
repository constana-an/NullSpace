using System.IO;
using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Chapter 4 interior dressing (Editor/SchoolDressing.cs): presentation only, hung under each room's
    /// Geometry (so room culling hides it), and the lecture theatre's axis colours follow the world axes.</summary>
    public class SchoolDressingTests
    {
        const string ScenePath = "Assets/_Project/Scenes/Level_C4_School.unity";

        [TestCase("Band_Floor_A", 0)]
        [TestCase("Band_Floor_B_01", 2)]
        [TestCase("Band_North_A", 1)]
        [TestCase("Band_North_B", 0)]
        [TestCase("Band_East_B_02", 2)]
        [TestCase("BandLine_Ceiling_A_Axis", 0)]
        [TestCase("BandLine_South_B_Neg_01", 0)]
        [TestCase("Aperture_Hole_LTE_BandLine_East_A_Pos", 1)]
        [TestCase("Lamp", -1)]
        public void StripAxis_FollowsTheDualAxisPaintNames(string name, int axis) =>
            Assert.AreEqual(axis, SchoolDressing.StripAxis(name));

        [Test]
        public void WorldAxisOf_MapsSnappedPosesAndRejectsMidTurn()
        {
            Assert.AreEqual(0, SchoolAxisMarkings.WorldAxisOf(Quaternion.identity, 0));
            Quaternion aboutZ = Quaternion.AngleAxis(90f, Vector3.forward);
            Assert.AreEqual(1, SchoolAxisMarkings.WorldAxisOf(aboutZ, 0), "local X stands up after a quarter turn about Z");
            Assert.AreEqual(0, SchoolAxisMarkings.WorldAxisOf(aboutZ, 1));
            Assert.AreEqual(2, SchoolAxisMarkings.WorldAxisOf(aboutZ, 2));
            Assert.AreEqual(-1, SchoolAxisMarkings.WorldAxisOf(Quaternion.AngleAxis(40f, Vector3.right), 1));
        }

        [Test]
        public void GeneratedScene_DressingIsRenderersOnlyUnderRoomGeometry()
        {
            Assume.That(File.Exists(ScenePath), "scene not generated");
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                var dressing = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Where(t => t.name == SchoolDressing.RootName).ToList();
                Assume.That(dressing, Is.Not.Empty, "no dressing in the scene (School_v1 not applied?)");
                foreach (Transform d in dressing)
                {
                    Assert.IsEmpty(d.GetComponentsInChildren<Collider>(true), d.parent.parent.name);
                    Assert.AreEqual(GreyboxRoomBuilder.GeometryName, d.parent.name);
                    Assert.IsNotNull(d.GetComponentInParent<RoomShell>(), $"{d.parent.parent.name}: dressing outside a room");
                }
                string[] expected = { "Room_501", "Room_301", "Room_503", "Room_G3", "Room_T5", "Room_LT", "Room_403" };
                CollectionAssert.IsSubsetOf(expected, dressing.Select(d => d.parent.parent.name).ToList());
                Transform t5 = dressing.First(d => d.parent.parent.name == "Room_T5");
                Assert.IsNotNull(t5.Find($"{SchoolDressing.WashroomName}/Tap_1"), "washroom taps keep their names (faucet interaction)");
                var mirror = t5.GetComponentsInChildren<PlanarMirror>(true).Single();
                Assert.IsNotNull(mirror.Pane, "mirror pane");
                Transform washroom = t5.Find(SchoolDressing.WashroomName);
                foreach (string name in new[] { "BasinEnamel", "BasinRecess", "BasinOpal" })
                {
                    var part = washroom.Find(name);
                    Assert.IsNotNull(part, name);
                    var mesh = part.GetComponent<MeshFilter>().sharedMesh;
                    Assert.AreEqual(1, mesh.subMeshCount);
                    Assert.Less(mesh.vertexCount, 512, name);
                    Assert.Less(mesh.bounds.max.z, -.93f, "trim must remain over the trough");
                }
                Assert.LessOrEqual(washroom.Find("Mirror/FrameEdge").GetComponent<Renderer>()
                    .sharedMaterial.GetFloat("_Smoothness"), .7f);
                var pipe = washroom.Find("Pipe").GetComponent<Renderer>().sharedMaterial;
                Assert.LessOrEqual(pipe.GetFloat("_Smoothness"), .45f);
                Assert.AreSame(pipe, washroom.Find("Tap_2/Spout").GetComponent<Renderer>().sharedMaterial);
                Assert.AreEqual(SchoolDressing.PlanarMirrorShader, mirror.Pane.sharedMaterial.shader.name);
                Assert.Greater(Vector3.Dot(mirror.PlaneNormal, Vector3.forward), 0.99f, "T5 mirror on the south wall faces north into the room");
                // the hoarding block keeps its collider; only its plain renderer is hidden
                Transform g3 = dressing.First(d => d.parent.parent.name == "Room_G3").parent.parent;
                Assert.IsTrue(g3.GetComponentsInChildren<BoxCollider>(true).Any(c => c.name == "Fixture_Hoarding_G3" || c.name.Contains("Hoarding")));
                var markings = roots.SelectMany(r => r.GetComponentsInChildren<SchoolAxisMarkings>(true)).Single();
                Assert.Greater(markings.StripCount, 20);
                var preview = roots.SelectMany(r => r.GetComponentsInChildren<RoomRotationPreview>(true)).Single();
                Assert.IsTrue(preview.TryGetAxisColour(NullSpace.Spatial.RotationAxis.X, out Color x));
                Assert.IsTrue(preview.TryGetAxisColour(NullSpace.Spatial.RotationAxis.Z, out Color z));
                Assert.Greater(Vector4.Distance(x, z), 0.5f, "the two axes read apart");
                RoomShell lecture = markings.GetComponent<RoomShell>();
                var upper = lecture.transform.Find($"{GreyboxRoomBuilder.DoorSocketsName}/Socket_LT_u/{GreyboxRoomBuilder.NameplateName}");
                Assert.IsNotNull(upper);
                Assert.That(upper.localPosition.x, Is.InRange(.25f, .50f), "keep LT-1 clear of the handrail within the header");
                float plateY = lecture.transform.InverseTransformPoint(upper.position).y;
                Assert.Greater(plateY - GreyboxRoomBuilder.NameplateHeight * .5f, 2.35f, "above the seating rail");
                Assert.Less(plateY + GreyboxRoomBuilder.NameplateHeight * .5f, 3.82f, "below the horizontal X stripe");
                Transform north = lecture.GetComponentsInChildren<Transform>(true).Single(t => t.name == "AxisMark_North");
                Assert.Greater(north.localPosition.y - 3.85f, .36f + .6f * SchoolAxisMarkings.RestDiscScale,
                    "the dial clears the fluorescent fitting at the larger resting scale");
                Assert.IsTrue(preview.UsesLandingPreview(lecture));
                Assert.IsFalse(preview.UsesLandingPreview(roots.SelectMany(r => r.GetComponentsInChildren<RoomShell>(true))
                    .First(r => r.RoomId == "Room_SHAFT")), "the theatre's visual simplification cannot leak into other rooms");
                var player = new RotationOccupant(lecture.PivotWorld + new Vector3(0f, -1f, -1f), Vector3.up,
                    1.8f, .32f, 1.65f);
                preview.SetAxes(lecture.Axes, RotationAxis.Z);
                preview.Show(lecture, 1, true, true, player);
                Assert.AreEqual(1, preview.LandingCueCount, "there is one floor indication, even when both turns are allowed");
                Assert.AreEqual(0, preview.FixtureOutlineCount, "the selected landing replaces the old fixture wireframes");
                preview.Show(lecture, 1, false, true, player);
                Assert.IsFalse(preview.IsShowing, "a blocked selected direction never promises a landing");
                Assert.AreEqual(0, preview.LandingCueCount);
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        [Test]
        public void RefreshInEveryPose_EachStripShowsTheWorldAxisItRunsAlong()
        {
            var go = new GameObject("Markings");
            try
            {
                var renderers = new Renderer[3];
                for (int i = 0; i < 3; i++) renderers[i] = new GameObject($"S{i}", typeof(MeshRenderer)).GetComponent<Renderer>();
                foreach (Renderer r in renderers) r.transform.SetParent(go.transform);
                var mats = Enumerable.Range(0, 3).Select(i => new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = $"F{i}" }).ToArray();
                var lines = Enumerable.Range(0, 3).Select(i => new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = $"L{i}" }).ToArray();
                var m = go.AddComponent<SchoolAxisMarkings>();
                m.Configure(renderers, new[] { 0, 1, 2 }, new[] { false, false, true }, mats, lines, new Transform[6],
                    new Renderer[0], new int[0], new Renderer[0], new int[0], 0b101);
                m.Refresh();
                Assert.AreSame(mats[0], renderers[0].sharedMaterial);
                Assert.AreSame(mats[1], renderers[1].sharedMaterial);
                Assert.AreSame(lines[2], renderers[2].sharedMaterial);
                go.transform.rotation = Quaternion.AngleAxis(90f, Vector3.forward);    // local X → world Y (neutral), local Y → world X
                m.Refresh();
                Assert.AreSame(mats[1], renderers[0].sharedMaterial);
                Assert.AreSame(mats[0], renderers[1].sharedMaterial);
                go.transform.rotation = Quaternion.AngleAxis(30f, Vector3.right);        // mid-turn: unchanged
                m.Refresh();
                Assert.AreSame(mats[1], renderers[0].sharedMaterial);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
