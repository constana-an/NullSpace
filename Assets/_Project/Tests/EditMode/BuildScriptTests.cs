using System.Linq;
using NullSpace.Core;
using NullSpace.EditorTools;
using NUnit.Framework;
using UnityEditor;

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
    }
}
