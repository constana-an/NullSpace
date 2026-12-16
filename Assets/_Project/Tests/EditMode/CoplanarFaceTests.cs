using System.Collections.Generic;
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

        [Test]
        public void Opera_NoCoplanarRuntimeFaces()
        {
            const string path = LevelSceneGenerator.ScenesFolder + "/Level_C7_Opera.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var hits = CoplanarFaceCheck.Find(scene);
                Assert.IsEmpty(hits, $"{hits.Count} coplanar face pair(s) (z-fighting):\n  " + string.Join("\n  ", hits));
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, removeScene: true); }
        }
    }
}
