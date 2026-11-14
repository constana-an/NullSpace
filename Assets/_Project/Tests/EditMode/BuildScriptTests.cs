using System.Linq;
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
    }
}
