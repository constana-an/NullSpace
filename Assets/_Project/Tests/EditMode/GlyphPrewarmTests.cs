using NullSpace.Core;
using NullSpace.UI;
using NUnit.Framework;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Issues #23 / #27: the glyph warm-up covers the ROTATE / CONNECT hints in both languages.</summary>
    public class GlyphPrewarmTests
    {
        [TestCase(UiLanguage.Chinese)]
        [TestCase(UiLanguage.English)]
        public void Characters_CoverModeHintsAndAscii(UiLanguage language)
        {
            string chars = GlyphPrewarm.Characters(language);
            foreach (string key in new[] { "rotate.hint", "connect.aimSource", "connect.chooseTarget", "hud.reset.hold" })
                foreach (char c in UiText.Get(language, key))
                    StringAssert.Contains(c.ToString(), chars, $"{language} {key} '{c}'");
            for (char c = ' '; c <= '~'; c++) StringAssert.Contains(c.ToString(), chars);
            Assert.AreEqual(chars.Length, new System.Collections.Generic.HashSet<char>(chars).Count, "each character once");
        }
    }
}
