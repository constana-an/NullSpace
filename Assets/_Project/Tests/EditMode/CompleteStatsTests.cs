using NullSpace.Core;
using NullSpace.UI;
using NUnit.Framework;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Completion / chapter-complete stats line: FOLD and CUT totals appear only when used (ch3 review 2026-12-09:
    /// the fold-and-cut chapter's screen listed only rotations and links).
    /// </summary>
    public class CompleteStatsTests
    {
        [SetUp] public void SetUp() => UiText.UseInMemoryLanguage(UiLanguage.English);
        [TearDown] public void TearDown() => UiText.ReleaseInMemoryLanguage();

        [Test]
        public void VerbCounts_EmptyWhenNoFoldOrCut() => Assert.AreEqual("", GameMenuView.VerbCounts(0, 0));

        [Test]
        public void VerbCounts_ListsOnlyTheUsedVerbs()
        {
            Assert.AreEqual("    FOLDS 3", GameMenuView.VerbCounts(3, 0));
            Assert.AreEqual("    CUTS 2", GameMenuView.VerbCounts(0, 2));
            Assert.AreEqual("    FOLDS 3    CUTS 2", GameMenuView.VerbCounts(3, 2));
        }

        [Test]
        public void VerbCounts_Chinese()
        {
            UiText.UseInMemoryLanguage(UiLanguage.Chinese);
            Assert.AreEqual("    折叠 1    剪开 4", GameMenuView.VerbCounts(1, 4));
        }
    }
}
