using System.IO;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>The <c>-tour shots</c> step lists (Tools/BuildTour/*.json) parse, and bad steps are caught before a build
    /// run is wasted on them.</summary>
    public class BuildTourShotsTests
    {
        static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Tools", "BuildTour"));

        [Test]
        public void ShippedStepFiles_AreValid()
        {
            string[] files = Directory.GetFiles(Folder, "*.json");
            Assert.IsNotEmpty(files);
            foreach (string file in files)
            {
                var shots = JsonUtility.FromJson<BuildTour.ShotsFile>(File.ReadAllText(file));
                Assert.IsNull(BuildTour.ValidateSteps(shots.steps), Path.GetFileName(file));
            }
        }

        [TestCase("endmeter", "no open meter")]
        [TestCase("monumentlocks 1", "arguments")]
        [TestCase("operaAct missing", "unsupported opera act")]
        [TestCase("jump 1", "unknown step")]
        [TestCase("feet 1 2", "arguments")]
        [TestCase("feet 1 2 x 0", "not a number")]
        [TestCase("tap NoSuchKey", "unknown key")]
        [TestCase("roompose Room_LT X", "pairs")]
        [TestCase("roompose Room_LT W 1", "axis")]
        [TestCase("frames p soon", "seconds")]
        public void BadStep_IsReported(string step, string expected)
        {
            StringAssert.Contains(expected, BuildTour.ValidateSteps(new[] { "settle", step }));
            StringAssert.Contains("step 2", BuildTour.ValidateSteps(new[] { "settle", step }));
        }

        [Test]
        public void GoodSteps_Pass()
        {
            Assert.IsNull(BuildTour.ValidateSteps(new[]
            {
                "feet 1 0.05 -2.5 180 -10", "settle", "face Socket_A_01 2", "lookat 0 1.5 0", "look 90 5", "wait 0.4",
                "monumentlocks", "meter night", "tap W", "endmeter",
                "shot a", "frames p 8", "probe x", "tap Q", "press E", "release E", "connect A B", "fold A B",
                "roompose Room_LT identity", "roompose Room_LT X -1 Z 1",
            }));
            Assert.AreEqual("unclosed meter", BuildTour.ValidateSteps(new[] { "meter a" }));
            StringAssert.Contains("nested meter", BuildTour.ValidateSteps(new[] { "meter a", "frames b 1" }));
            Assert.AreEqual("no steps", BuildTour.ValidateSteps(new string[0]));
        }
    }
}
