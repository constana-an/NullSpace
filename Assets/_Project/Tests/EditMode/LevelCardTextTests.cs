using NullSpace.Core;
using NullSpace.UI;
using NUnit.Framework;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Ch1 playtest review v1 (2026-12-06): the level card's second line names the wing in wing levels and says FINALE
    /// in the finale (I3); the four impossible-space levels open with neutral names that do not give the trick away (I2).
    /// Uses the shipped chapter table.
    /// </summary>
    public class LevelCardTextTests
    {
        UiLanguage m_Language;

        [SetUp] public void SetUp() { Chapters.OverrideForTests(null); m_Language = UiText.Language; }
        [TearDown] public void TearDown() => UiText.Language = m_Language;

        static string Line(string levelId) => LevelCardView.ChapterLine(Chapters.Of(levelId), levelId);

        [Test]
        public void ChapterLine_TeachingWingAndFinale_ReadDifferently()
        {
            UiText.Language = UiLanguage.English;
            Assert.AreEqual("CHAPTER 1  ·  THE TUTORIAL", Line("Level_01_Entry"));
            Assert.AreEqual("CHAPTER 1  ·  WING A · DOOR RULES", Line("Level_C1M_A2_BoxOnly"));
            Assert.AreEqual("CHAPTER 1  ·  WING C · LOOP", Line("Level_C1M_C2_ThreeCorners"));
            Assert.AreEqual("CHAPTER 1  ·  FINALE", Line("Level_06_Outside"));

            UiText.Language = UiLanguage.Chinese;
            Assert.AreEqual("第 1 章  ·  翼 B · 翻斗", Line("Level_C1M_B1_Dump"));
            Assert.AreEqual("第 1 章  ·  终章", Line("Level_06_Outside"));
        }

        [Test]
        public void ImpossibleSpaceLevels_OpenWithNeutralNames()
        {
            UiText.Language = UiLanguage.Chinese;
            Assert.AreEqual("小屋", LevelSequence.DisplayName("Level_C1M_02_ShedHall"));
            Assert.AreEqual("过道", LevelSequence.DisplayName("Level_C1M_07_WayBack"));
            Assert.AreEqual("楼梯间", LevelSequence.DisplayName("Level_C1M_09_Penrose"));
            Assert.AreEqual("回廊", LevelSequence.DisplayName("Level_C1M_C2_ThreeCorners"));
        }
    }
}
