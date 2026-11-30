using System;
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
            string Scene(string id) => $"{LevelSceneGenerator.ScenesFolder}/{id}.unity";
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

        [Test]
        public void SceneGuard_GlyphFills_OnlyMeasuredOrStoredWithHashAndKeyPass()
        {
            Assert.IsNull(BuildSceneGuard.GlyphFillProblem(1, "day|night", "key"), "measured");
            Assert.IsNull(BuildSceneGuard.GlyphFillProblem(2, "day", "key"), "stored");
            StringAssert.Contains("FALLBACK", BuildSceneGuard.GlyphFillProblem(0, "day", "key"));
            StringAssert.Contains("no 'source'", BuildSceneGuard.GlyphFillProblem(null, "day", "key"));
            StringAssert.Contains("unknown source 3", BuildSceneGuard.GlyphFillProblem(3, "day", "key"));
            Assert.AreEqual("no hash", BuildSceneGuard.GlyphFillProblem(1, "", "key"));
            Assert.AreEqual("no key", BuildSceneGuard.GlyphFillProblem(2, "day", null));
        }

        [Test]
        public void SceneGuard_GlyphFillTable_MissingEmptyOrUnsetEntriesFail()
        {
            Scene level = EditorSceneManager.NewPreviewScene();
            try
            {
                StringAssert.Contains("0 GlyphFillTables", BuildSceneGuard.CheckGlyphFills(level, "L").Single());

                var go = new GameObject(GlyphFillTable.ObjectName);
                SceneManager.MoveGameObjectToScene(go, level);
                var table = go.AddComponent<GlyphFillTable>();
                StringAssert.Contains("is empty", BuildSceneGuard.CheckGlyphFills(level, "L").Single());

                table.Set(new[] { new GlyphFillTable.Entry { glyph = "Moon" }, new GlyphFillTable.Entry { glyph = "Watch" } });
                var problems = BuildSceneGuard.CheckGlyphFills(level, "L");
                Assert.AreEqual(2, problems.Count, "every bad entry is listed");
                StringAssert.Contains("'Moon'", problems[0]);
                StringAssert.Contains("'Watch'", problems[1]);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(level);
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
