using System;
using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Rendering;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// c5-look2: chapter 5's far silhouette (three masses over S1's facade) is drawn only by BoulleeFarSilhouette. The
    /// level saves its renderers off, and the menu backdrops (which strip every NullSpace behaviour) hold none of them.
    /// </summary>
    [PrebuildSetup(typeof(ExteriorArtTests.GeneratedScenesSetup))]
    public class BoulleeFarSilhouetteTests
    {
        static readonly string[] Masses = { "Far_Plinth", "Far_Wall", "Far_Sphere" };

        static void InScene(string name, Action<Scene> check)
        {
            string path = $"{LevelSceneGenerator.ScenesFolder}/{name}.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try { check(scene); }
            finally { if (opened) EditorSceneManager.CloseScene(scene, removeScene: true); }
        }

        static Transform[] All(Scene scene) =>
            scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();

        [Test]
        public void Level_SavesTheThreeMassesOff()
        {
            InScene("Level_C5_Monument", scene =>
            {
                BoulleeFarSilhouette far = scene.GetRootGameObjects()
                    .SelectMany(g => g.GetComponentsInChildren<BoulleeFarSilhouette>(true)).Single();
                Assert.AreEqual(3, far.PartCount);
                var parts = new SerializedObject(far).FindProperty("parts");
                var names = new System.Collections.Generic.List<string>();
                for (int i = 0; i < parts.arraySize; i++)
                {
                    var r = (Renderer)parts.GetArrayElementAtIndex(i).FindPropertyRelative("renderer").objectReferenceValue;
                    Assert.IsNotNull(r, $"part {i}");
                    Assert.IsFalse(r.enabled, $"{r.name} saved on: it would show wherever the behaviour is missing");
                    names.Add(r.name);
                }
                CollectionAssert.AreEquivalent(Masses, names);
            });
        }

        [TestCase("MenuBackdrop_ch5")]
        [TestCase("MenuBackdrop_ch5_night")]
        public void Backdrop_HoldsNoFarMass(string backdrop)
        {
            InScene(backdrop, scene =>
            {
                Transform[] all = All(scene);
                Assert.That(all.Length, Is.GreaterThan(100), "the backdrop scene is generated");
                string[] left = all.Where(t => t.name == "Look2_FarSilhouette" || Masses.Contains(t.name)).Select(t => t.name).ToArray();
                CollectionAssert.IsEmpty(left, "the far masses are stripped from the menu backdrop");
            });
        }
    }
}
