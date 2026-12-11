using System.Collections.Generic;
using System.Linq;
using NullSpace.EditorTools;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Z-fighting (ch7 playtest 2026-12-11: the ticket gate's slot plate and locker 07's tag plate flickered into
    /// triangles): in the generated chapter-7 level no runtime-built renderer (slot plates, dressing boxes, greybox
    /// fixtures) may share a plane with another visible renderer facing the same way (<see cref="CoplanarFaceCheck"/>).
    /// </summary>
    [PrebuildSetup(typeof(ExteriorArtTests.GeneratedScenesSetup))]
    public class CoplanarFaceTests
    {
        [Test]
        public void CheckFindsAPlateFlushWithItsStand()
        {
            var root = new GameObject("CoplanarProbe");
            try
            {
                GameObject Box(string name, Vector3 centre, Vector3 size)
                {
                    var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.DestroyImmediate(go.GetComponent<Collider>());
                    go.name = name;
                    go.transform.SetParent(root.transform, false);
                    go.transform.localPosition = centre;
                    go.transform.localScale = size;
                    return go;
                }
                Box("Stand", new Vector3(0f, 0.475f, 0f), new Vector3(0.9f, 0.95f, 0.6f));
                GameObject plate = Box("Plate", new Vector3(0f, 0.944f, 0f), new Vector3(0.5f, 0.012f, 0.4f)); // top 0.95
                Renderer plateRenderer = plate.GetComponent<Renderer>();
                Material stand = plateRenderer.sharedMaterial;
                Assert.That(CoplanarFaceCheck.Find(root.GetComponentsInChildren<Renderer>()), Is.Empty,
                    "one material on both: the fight cannot be seen");
                plateRenderer.sharedMaterial = new Material(stand) { name = "Brass" };
                List<CoplanarFaceCheck.Hit> hits = CoplanarFaceCheck.Find(root.GetComponentsInChildren<Renderer>());
                Assert.That(hits.Count, Is.EqualTo(1), string.Join("\n", hits));
                Assert.That(hits[0].Area, Is.EqualTo(0.2f).Within(0.001f), "the plate's whole top");
                Assert.That(hits[0].Normal.y, Is.GreaterThan(0.99f));

                plate.transform.localPosition = new Vector3(0f, 0.945f, 0f); // top 1 mm proud
                Assert.That(CoplanarFaceCheck.Find(root.GetComponentsInChildren<Renderer>()), Is.Empty);
            }
            finally
            {
                foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
                    if (r.sharedMaterial != null && r.sharedMaterial.name == "Brass") Object.DestroyImmediate(r.sharedMaterial);
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// Known pairs waiting on a layout fix (the test fails once a listed pair is clean, so the list cannot go stale).
        /// LCORR1's north door frame: its right jamb reaches past the corridor wall over box 3 (LOGE03), and its
        /// underside lies in the plane of box 3's ceiling; seen only from inside box 3 looking up into that corner. A
        /// data change (door offset / box ceiling), not a presentation one.
        /// </summary>
        static readonly string[] Pending =
        {
            "Level/Room_LCORR1/Geometry/DoorFrame_Socket_LC1_N_JambR x Level/Room_LOGE03/Geometry/OperaShell/Shell",
        };

        [Test]
        public void Opera_NoCoplanarRuntimeFaces()
        {
            const string path = LevelSceneGenerator.ScenesFolder + "/Level_C7_Opera.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                List<string> hits = CoplanarFaceCheck.Find(scene).Select(h => h.ToString()).ToList();
                string Pair(string hit) => hit.Substring(0, hit.IndexOf(": ", System.StringComparison.Ordinal));
                List<string> fresh = hits.Where(h => !Pending.Contains(Pair(h))).ToList();
                List<string> fixedPending = Pending.Where(p => !hits.Any(h => Pair(h) == p)).ToList();
                Assert.IsEmpty(fresh, $"{fresh.Count} coplanar face pair(s) (z-fighting):\n  " + string.Join("\n  ", fresh));
                Assert.IsEmpty(fixedPending, "clean now, remove from Pending:\n  " + string.Join("\n  ", fixedPending));
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, removeScene: true); }
        }
    }
}
