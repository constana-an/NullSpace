using System;
using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.EditMode
{
    /// <summary>The Boullée scenes' main light: the generated scene's own, whatever other scenes are open. (An unsorted
    /// search over all open scenes left the night menu backdrop in the day's light, and the level's night rig with a null
    /// light, in some generations but not others.)</summary>
    [PrebuildSetup(typeof(ExteriorArtTests.GeneratedScenesSetup))]
    public class BoulleeMainLightTests
    {
        static readonly Color Sun = new Color(1f, 0.93f, 0.82f), Moon = new Color(0.70f, 0.78f, 1f);

        static void InScene(string name, Action<Scene> check)
        {
            string path = $"{LevelSceneGenerator.ScenesFolder}/{name}.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try { check(scene); }
            finally { if (opened) EditorSceneManager.CloseScene(scene, removeScene: true); }
        }

        static void AssertLight(Light l, Color colour, float intensity, Vector3 travel)
        {
            Assert.IsTrue(l.isActiveAndEnabled, "on");
            Assert.That(Mathf.Abs(l.color.r - colour.r) + Mathf.Abs(l.color.g - colour.g) + Mathf.Abs(l.color.b - colour.b),
                Is.LessThan(0.01f), $"colour {l.color}, expected {colour}");
            Assert.That(l.intensity, Is.EqualTo(intensity).Within(1e-3f), "intensity");
            Assert.That(Vector3.Angle(l.transform.forward, travel), Is.LessThan(0.1f), $"direction {l.transform.forward}, expected {travel}");
        }

        static LevelLayout Monument() => LevelLayout.FromJson(System.IO.File.ReadAllText($"{LevelSceneGenerator.LevelsFolder}/Level_C5_Monument.json"));

        [Test]
        public void Backdrop_Day_HasTheSun()
        {
            InScene("MenuBackdrop_ch5", s => AssertLight(BoulleeLevelStyle.MainLight(s), Sun, BoulleeLevelStyle.SunIntensity, Monument().sun.direction));
        }

        [Test]
        public void Backdrop_Night_HasTheMoon()
        {
            InScene("MenuBackdrop_ch5_night", s => AssertLight(BoulleeLevelStyle.MainLight(s), Moon,
                BoulleeLevelStyle.TimeMoonIntensity, Monument().sun.night.direction));
        }

        static T[] All<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();

        static Object Reference(Component c, string field) => new SerializedObject(c).FindProperty(field).objectReferenceValue;

        /// <summary>Every Boullée level scene (Sandbox_Boullee_01 has neither rig): the night rig (ordinary rooms) and each
        /// mirror hall's light both refer to the main light of their own scene in the saved file.</summary>
        [TestCase("Level_C5_Monument", 1, 3)]
        [TestCase("Sandbox_Boullee_01", 0, 0)]
        [TestCase("Sandbox_Boullee_02", 1, 1)]
        public void Level_NightRigAndMirrorLights_ReferToTheirOwnScenesLight(string level, int nightRigs, int mirrorLights)
        {
            InScene(level, scene =>
            {
                Light main = BoulleeLevelStyle.MainLight(scene);
                BoulleeNightLight[] rigs = All<BoulleeNightLight>(scene);
                BoulleeMirrorLight[] mirrors = All<BoulleeMirrorLight>(scene);
                Assert.AreEqual(nightRigs, rigs.Length, "night rigs");
                Assert.AreEqual(mirrorLights, mirrors.Length, "mirror lights");
                foreach (Component c in rigs.Cast<Component>().Concat(mirrors))
                {
                    Object light = Reference(c, "mainLight");
                    Assert.IsTrue(light != null, $"{c.name}: saved without a main light (a reference into another scene is saved as null)");
                    Assert.AreSame(main, light, c.name);
                }
            });
        }

        /// <summary>#64, the saved scenes: every mirror light drives this scene's main light, the through-view rig
        /// evaluates all of them (Level_C5_Monument: the three mirror halls H1, D2, N5), and only halls with a mirror
        /// light leave the night's main light to it (S1, W1, W2, E1, D3 take the moon).</summary>
        [TestCase("Level_C5_Monument", 3, 13, 3)]
        [TestCase("Sandbox_Boullee_02", 1, 0, 0)]
        public void Level_MirrorLights_ThroughViewAndHallVariants_PassTheBuildCheck(string level, int mirrors, int variants, int ambientOnly)
        {
            InScene(level, scene =>
            {
                CollectionAssert.IsEmpty(BuildSceneGuard.CheckMirrorLights(scene, level));
                BoulleeThroughViewRig[] rigs = All<BoulleeThroughViewRig>(scene);
                Assert.AreEqual(1, rigs.Length, "through-view rig");
                Assert.AreEqual(mirrors, rigs[0].MirrorLights.Length, "the rig's mirror lights");
                BoulleeHallVariant[] halls = All<BoulleeHallVariant>(scene);
                Assert.AreEqual(variants, halls.Length, "halls with a day and a night look");
                Assert.AreEqual(ambientOnly, halls.Count(h => h.AmbientOnlyNight), "halls that leave the night's main light to their mirror");
                foreach (BoulleeHallVariant h in halls)
                    Assert.AreEqual(h.MirrorLight != null, new SerializedObject(h).FindProperty("ambientOnlyNight").boolValue,
                        $"{h.RoomId}: ambient-only at night exactly when it has a mirror light");
            });
        }

        [Test]
        public void SandboxBoulleeScenes_AreAllCovered()
        {
            CollectionAssert.AreEquivalent(new[] { "Sandbox_Boullee_01", "Sandbox_Boullee_02" },
                System.IO.Directory.GetFiles(LevelSceneGenerator.LevelsFolder, "Sandbox_Boullee_*.json")
                    .Select(System.IO.Path.GetFileNameWithoutExtension), "add a new Boullée sandbox to the test above");
        }

        /// <summary>The failing set-up itself, deterministic: directional lights of other open scenes, made before and
        /// after the scene's own, must never be taken.</summary>
        [Test]
        public void MainLight_IgnoresOtherOpenScenes_AndRefusesNoneOrTwo()
        {
            Scene active = SceneManager.GetActiveScene();
            Scene a = EditorSceneManager.NewPreviewScene(), b = EditorSceneManager.NewPreviewScene();
            GameObject before = null, after = null;
            try
            {
                before = Directional("DecoyBefore", active);
                Light own = Directional("Own", a).GetComponent<Light>();
                Light other = Directional("Other", b).GetComponent<Light>();
                after = Directional("DecoyAfter", active);
                Assert.AreSame(own, BoulleeLevelStyle.MainLight(a));
                Assert.AreSame(other, BoulleeLevelStyle.MainLight(b));

                Object.DestroyImmediate(own.gameObject);
                Assert.Throws<InvalidOperationException>(() => BoulleeLevelStyle.MainLight(a), "none: never another scene's");
                Directional("One", a);
                Directional("Two", a);
                Assert.Throws<InvalidOperationException>(() => BoulleeLevelStyle.MainLight(a), "two: no guessing");
            }
            finally
            {
                if (before != null) Object.DestroyImmediate(before);
                if (after != null) Object.DestroyImmediate(after);
                EditorSceneManager.ClosePreviewScene(a);
                EditorSceneManager.ClosePreviewScene(b);
            }
        }

        static GameObject Directional(string name, Scene scene)
        {
            var go = new GameObject(name);
            go.AddComponent<Light>().type = LightType.Directional;
            SceneManager.MoveGameObjectToScene(go, scene);
            return go;
        }
    }
}
