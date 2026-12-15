using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Core;
using NullSpace.EditorTools;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NullSpace.Tests.EditMode
{
    public class BuildScriptTests
    {
        [Test]
        public void ReleaseBuilds_AreLz4HC_DevelopmentBuildsAreUncompressed()
        {
            Assert.AreEqual(BuildOptions.CompressWithLz4HC, BuildScript.PlayerOptions(development: false));
            Assert.AreEqual(BuildOptions.Development, BuildScript.PlayerOptions(development: true));
        }

        [Test]
        public void ReleaseBuilds_LeaveOutSandboxes_KeepMenuSequenceAndPrototype()
        {
            string Scene(string id) => id == TideCampaign.LevelId ? TideCampaign.ScenePath : id == OperaSanctuaryProgress.Street ? OperaFinaleLook.StreetScene
                : $"{LevelSceneGenerator.ScenesFolder}/{id}.unity";
            string[] all = LevelSceneGenerator.BuildOrder(new[] { LevelSceneGenerator.MainMenuScenePath, Scene("Prototype_01"),
                    Scene("Sandbox_Rotation_01"), Scene("Sandbox_Paper_01") }
                .Concat(LevelSequence.Levels.Select(Scene))).ToArray();

            string[] release = BuildScript.PlayerScenes(all, development: false);
            CollectionAssert.AreEqual(all.Where(p => !p.Contains("/Sandbox_")).ToArray(), release, "order kept, sandboxes out");
            Assert.AreEqual(LevelSceneGenerator.MainMenuScenePath, release[0]);
            Assert.Contains(Scene("Prototype_01"), release, "the chained -autoplay ends with Prototype_01");
            foreach (string level in LevelSequence.Levels) Assert.Contains(Scene(level), release);

            CollectionAssert.AreEqual(all, BuildScript.PlayerScenes(all, development: true), "Development keeps every scene");
        }

        [Test]
        public void ReleaseChecksEachLateChapterIndependently()
        {
            var all = new[] { "Level_C7_Opera.unity", OperaFinaleLook.StreetScene, "Level_C8_BorrowedScenery.unity" };
            try
            {
                Chapters.OverrideForTests("{\"chapters\":[{\"id\":\"test\",\"titleKey\":\"a\",\"subtitleKey\":\"b\",\"style\":\"Greybox\",\"levels\":[\"Level_C7_Opera\"]}]}");
                CollectionAssert.AreEqual(new[] { all[0] }, BuildScript.PlayerScenes(all, false));
                CollectionAssert.AreEqual(all, BuildScript.PlayerScenes(all, true));
            }
            finally { Chapters.OverrideForTests(null); }
        }

        /// <summary>The line the 02:37 Release build logged on 2026-11-30 (its source scene is unsaved, so unnamed).</summary>
        const string LostReference = "Cross scene references are not supported: 'BoulleeNightLight' in scene  has an invalid " +
            "reference to 'Sun' in scene Level_01_Entry. This reference will not be saved in the scene.";

        [Test]
        public void SceneGuard_RecognisesUnitysLostReferenceMessage()
        {
            Assert.IsTrue(BuildSceneGuard.IsCrossSceneMessage(LostReference));
            Assert.IsFalse(BuildSceneGuard.IsCrossSceneMessage("'Sun' in scene Level_01_Entry (click to ping it)"));
            Assert.IsFalse(BuildSceneGuard.IsCrossSceneMessage(null));
        }

        [Test]
        public void SceneGuard_NamesTheComponentAndField_AndFailsANullOrForeignNightLight()
        {
            Scene level = EditorSceneManager.NewPreviewScene(), other = EditorSceneManager.NewPreviewScene();
            try
            {
                Light Sun(Scene scene)
                {
                    var go = new GameObject("Sun");
                    SceneManager.MoveGameObjectToScene(go, scene);
                    return go.AddComponent<Light>();
                }

                StringAssert.Contains("no BoulleeNightLight", BuildSceneGuard.CheckNightLight(level, "L").Single());

                var nightGo = new GameObject("BoulleeNightLight");
                SceneManager.MoveGameObjectToScene(nightGo, level);
                var night = nightGo.AddComponent<BoulleeNightLight>();
                StringAssert.Contains("L: BoulleeNightLight/BoulleeNightLight.mainLight is null",
                    BuildSceneGuard.CheckNightLight(level, "L").Single());

                night.Configure(Sun(other), new Bounds[0]);
                StringAssert.Contains("is not in this scene", BuildSceneGuard.CheckNightLight(level, "L").Single());
                StringAssert.Contains("BoulleeNightLight/BoulleeNightLight.mainLight -> 'Sun'",
                    BuildSceneGuard.CrossSceneFields(level, "BoulleeNightLight").Single());
                StringAssert.Contains("BoulleeNightLight.mainLight", BuildSceneGuard.DescribeCrossScene(LostReference, level));

                night.Configure(Sun(level), new Bounds[0]);
                Assert.IsEmpty(BuildSceneGuard.CheckNightLight(level, "L"));
                Assert.IsEmpty(BuildSceneGuard.CrossSceneFields(level, "BoulleeNightLight"));
                StringAssert.Contains(LostReference, BuildSceneGuard.DescribeCrossScene(LostReference, level),
                    "nothing found on the object: the original message is kept");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(level);
                EditorSceneManager.ClosePreviewScene(other);
            }
        }

        /// <summary>#64: the mirror-light check fails a mirror light without this scene's main light, a through-view rig
        /// that misses a hall's mirror light, and a hall variant that leaves the night's main light to a mirror light it
        /// does not have; passes once each is put right.</summary>
        [Test]
        public void SceneGuard_MirrorLights_FailMissingOrForeignReferences()
        {
            Scene level = EditorSceneManager.NewPreviewScene(), other = EditorSceneManager.NewPreviewScene();
            try
            {
                T Make<T>(string name, Scene scene) where T : Component
                {
                    var go = new GameObject(name);
                    SceneManager.MoveGameObjectToScene(go, scene);
                    return go.AddComponent<T>();
                }
                Light sun = Make<Light>("Sun", level);
                Make<BoulleeNightLight>("BoulleeNightLight", level).Configure(sun, new Bounds[0]);
                var hallA = new Bounds(new Vector3(0f, 4f, 0f), Vector3.one * 8f);
                var hallB = new Bounds(new Vector3(40f, 4f, 0f), Vector3.one * 8f);
                BoulleeMirrorLight a = Make<BoulleeMirrorLight>("Mirror_A", level), b = Make<BoulleeMirrorLight>("Mirror_B", level);
                a.Configure(sun, null, hallA, Color.white, 1f);
                b.Configure(null, null, hallB, Color.white, 1f);
                BoulleeThroughViewRig rig = Make<BoulleeThroughViewRig>(BoulleeThroughViewRig.ObjectName, level);
                rig.Configure(null, new string[0], new float[0], new float[0], new Bounds[0], null, new[] { a }, new BoulleeDomeReveal[0]);
                BoulleeHallVariant hall = Make<BoulleeHallVariant>(BoulleeHallVariant.ObjectName, level);
                hall.Configure(null, hallB, new Renderer[0], new Renderer[0], null, null, Vector4.zero, new Vector3[0], new bool[0]);
                hall.ConfigureAmbientOnly(true);

                List<string> problems = BuildSceneGuard.CheckMirrorLights(level, "L");
                Assert.That(problems, Has.Some.Contains("Mirror_B/BoulleeMirrorLight.mainLight is null"));
                Assert.That(problems, Has.Some.Contains("mirrorLights misses the mirror light of the hall at"));
                Assert.That(problems, Has.Some.Contains("leaves the night's main light to a mirror light it does not have"));
                Assert.AreEqual(3, problems.Count, string.Join("\n", problems));

                b.Configure(Make<Light>("OtherSun", other), null, hallB, Color.white, 1f);
                StringAssert.Contains("is not in this scene", BuildSceneGuard.CheckMirrorLights(level, "L")[0]);
                b.Configure(Make<Light>("SecondSun", level), null, hallB, Color.white, 1f);
                StringAssert.Contains("is not the night light's main light", BuildSceneGuard.CheckMirrorLights(level, "L")[0]);
                b.Configure(sun, null, hallB, Color.white, 1f);
                hall.ConfigureLights(a, Color.white, 1f, null, null);
                Assert.That(BuildSceneGuard.CheckMirrorLights(level, "L"), Has.Some.Contains("belongs to the hall at"));

                rig.Configure(null, new string[0], new float[0], new float[0], new Bounds[0], null, new[] { a, b }, new BoulleeDomeReveal[0]);
                hall.ConfigureLights(b, Color.white, 1f, null, null);
                Assert.IsEmpty(BuildSceneGuard.CheckMirrorLights(level, "L"));
                hall.ConfigureLights(null, Color.white, 1f, null, null);
                hall.ConfigureAmbientOnly(false);
                Assert.IsEmpty(BuildSceneGuard.CheckMirrorLights(level, "L"), "a hall without a mirror light that keeps the moon");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(level);
                EditorSceneManager.ClosePreviewScene(other);
            }
        }

        [Test]
        public void SceneGuard_GlyphFills_OnlyStoredWithHashAndKeyPass()
        {
            Assert.IsNull(BuildSceneGuard.GlyphFillProblem(2, "day|night", "key"), "stored");
            StringAssert.Contains("MEASURED", BuildSceneGuard.GlyphFillProblem(1, "day", "key"));
            StringAssert.Contains("FALLBACK", BuildSceneGuard.GlyphFillProblem(0, "day", "key"));
            StringAssert.Contains("no 'source'", BuildSceneGuard.GlyphFillProblem(null, "day", "key"));
            StringAssert.Contains("unknown source 3", BuildSceneGuard.GlyphFillProblem(3, "day", "key"));
            Assert.AreEqual("no hash", BuildSceneGuard.GlyphFillProblem(2, "", "key"));
            Assert.AreEqual("no key", BuildSceneGuard.GlyphFillProblem(2, "day", null));
        }

        static BuildSceneGuard.GlyphFillRow Row(string glyph, int? source = 2, string hash = "d|n", string key = "k") =>
            new BuildSceneGuard.GlyphFillRow { Glyph = glyph, Source = source, Hash = hash, Key = key };

        [Test]
        public void SceneGuard_GlyphFills_NameLevelAndMark_ForMissingDuplicateAndUnstoredMarks()
        {
            string[] expected = { "NightLock_Moon", "EclipseGlyph_Watch", "EclipseGlyph_Act" };
            Assert.IsEmpty(BuildSceneGuard.GlyphFillProblems("L", expected.Select(g => Row(g)).ToList(), expected), "all stored");

            var problems = BuildSceneGuard.GlyphFillProblems("L", new[]
            {
                Row("NightLock_Moon"), Row("EclipseGlyph_Watch", source: 1), Row("NightLock_Moon"), Row("Star_A", source: 0, hash: "", key: ""),
            }, expected);
            CollectionAssert.AreEquivalent(new[]
            {
                "L GlyphFillTable: mark 'EclipseGlyph_Watch': MEASURED in this generation, not read from the checked-in file",
                "L GlyphFillTable: mark 'NightLock_Moon' appears twice",
                "L GlyphFillTable: mark 'Star_A' is not one of this level's marks",
                "L GlyphFillTable: mark 'Star_A': FALLBACK wall light",
                "L GlyphFillTable: mark 'EclipseGlyph_Act' is missing",
                "L GlyphFillTable: " + BuildSceneGuard.RemeasureHint,
            }, problems);

            var empty = BuildSceneGuard.GlyphFillProblems("L", new BuildSceneGuard.GlyphFillRow[0], expected);
            Assert.Contains("L GlyphFillTable is empty", empty);
            Assert.AreEqual(3, empty.Count(p => p.EndsWith("is missing")), "an empty table names every mark");
            StringAssert.Contains("gives no marks", BuildSceneGuard.GlyphFillProblems("L", new[] { Row("A") }, new string[0])[0]);
        }

        [Test]
        public void SceneGuard_GlyphFillTable_MissingOrWithoutSourceFails()
        {
            Scene level = EditorSceneManager.NewPreviewScene();
            try
            {
                StringAssert.Contains("L GlyphFillTable: 0 tables", BuildSceneGuard.CheckGlyphFills(level, "L", new[] { "A" }).Single());
                var go = new GameObject(GlyphFillTable.ObjectName);
                SceneManager.MoveGameObjectToScene(go, level);
                go.AddComponent<GlyphFillTable>().Set(new[] { new GlyphFillTable.Entry { glyph = "A" } });
                // before c5-flow's merge the entry has no 'source'; after it an unset entry is Fallback (0): both fail
                StringAssert.Contains("mark 'A': ", BuildSceneGuard.CheckGlyphFills(level, "L", new[] { "A" })[0]);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(level);
            }
        }

        [Test]
        public void SceneGuard_NightBackdrop_MainLightMustBeThisScenesMoon()
        {
            Color moon = BuildSceneGuard.NightMoonColour();
            float intensity = BoulleeLevelStyle.TimeMoonIntensity;
            Vector3 travel = new Vector3(0.3f, -0.6f, 0.7f);
            Scene backdrop = EditorSceneManager.NewPreviewScene(), other = EditorSceneManager.NewPreviewScene();
            try
            {
                List<string> Check() => BuildSceneGuard.CheckNightBackdrop(backdrop, "B", moon, intensity, travel);
                Light Directional(Scene scene, string name)
                {
                    var go = new GameObject(name);
                    SceneManager.MoveGameObjectToScene(go, scene);
                    var l = go.AddComponent<Light>();
                    l.type = LightType.Directional;
                    return l;
                }

                Directional(other, "Sun"); // another open scene's light never counts
                StringAssert.Contains("found 0", Check().Single());

                Light main = Directional(backdrop, "Main");
                main.color = moon;
                main.intensity = intensity;
                main.transform.rotation = Quaternion.LookRotation(travel, Vector3.forward);
                Assert.IsEmpty(Check(), "the moon");

                main.color = new Color(1f, 0.93f, 0.82f); // the day sun's colour
                StringAssert.Contains("colour", Check().Single());
                main.color = moon;
                main.intensity = 0.25f; // the day sun's intensity
                StringAssert.Contains("intensity", Check().Single());
                main.intensity = intensity;
                main.transform.rotation = Quaternion.LookRotation(Vector3.down + Vector3.forward * 0.2f, Vector3.forward);
                StringAssert.Contains("degrees off", Check().Single());
                main.transform.rotation = Quaternion.LookRotation(travel, Vector3.forward);
                main.enabled = false;
                StringAssert.Contains("is off", Check().Single());
                main.enabled = true;

                Directional(backdrop, "Second");
                StringAssert.Contains("found 2", Check().Single());
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(backdrop);
                EditorSceneManager.ClosePreviewScene(other);
            }
        }

        [Test]
        public void SceneGuard_DayBackdrop_MainLightIsTheSunNotTheMoon()
        {
            Color sun = BoulleeLevelStyle.SunColour, moon = BuildSceneGuard.NightMoonColour();
            float moonIntensity = BoulleeLevelStyle.TimeMoonIntensity;
            Scene backdrop = EditorSceneManager.NewPreviewScene();
            try
            {
                List<string> Check() => BuildSceneGuard.CheckDayBackdrop(backdrop, "D", sun, BoulleeLevelStyle.SunIntensity, moonIntensity);
                StringAssert.Contains("found 0", Check().Single());

                var go = new GameObject("Main");
                SceneManager.MoveGameObjectToScene(go, backdrop);
                Light main = go.AddComponent<Light>();
                main.type = LightType.Directional;
                main.color = sun;
                main.intensity = BoulleeLevelStyle.SunIntensity;
                Assert.IsEmpty(Check(), "the day sun");
                main.intensity = BoulleeLevelStyle.SunIntensity * 1.2f;
                StringAssert.Contains("the day sun is", Check().Single());
                main.intensity = BoulleeLevelStyle.SunIntensity;

                main.color = moon;
                StringAssert.Contains("colour", Check().Single());
                main.color = sun;
                main.intensity = moonIntensity;
                StringAssert.Contains("is the moon's", Check().Single());
                main.intensity = 0f;
                StringAssert.Contains("is off", Check().Single());
                main.intensity = BoulleeLevelStyle.SunIntensity;
                main.enabled = false;
                StringAssert.Contains("is off", Check().Single());
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(backdrop);
            }
        }

        [Test]
        public void SceneGuard_MissingScene_AndAnyProblem_StopTheBuild()
        {
            StringAssert.Contains("not generated", BuildSceneGuard.CheckSavedMonument("Assets/NoSuchScene.unity").Single());
            Assert.DoesNotThrow(() => BuildSceneGuard.ThrowIfAny(new string[0]));
            var e = Assert.Throws<InvalidOperationException>(() => BuildSceneGuard.ThrowIfAny(new[] { "a", "b" }));
            StringAssert.Contains("- a\n- b", e.Message);
        }
    }
}
