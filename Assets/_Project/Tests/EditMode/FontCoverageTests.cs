using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace NullSpace.Tests.EditMode
{
    public class FontCoverageTests
    {
        const string FontPath = "Assets/ThirdParty/NotoSansSC/NullSpaceSansSC-Regular.ttf";

        [Test]
        public void BundledFont_CoversEveryChineseTableCodePoint_AndPrintableAscii()
        {
            var required = new HashSet<int>(Enumerable.Range(0x20, 0x7f - 0x20));
            foreach (UiStringsTests.Entry row in UiStringsTests.ReadEntries())
            {
                Assert.IsNotNull(row.zh, row.key);
                for (int i = 0; i < row.zh.Length; i++)
                {
                    int codePoint = char.ConvertToUtf32(row.zh, i);
                    if (codePoint > 0xffff) i++;
                    // Layout controls have no printable glyph; include punctuation, spaces and symbols.
                    if (!char.IsControl(char.ConvertFromUtf32(codePoint), 0)) required.Add(codePoint);
                }
            }

            Assert.IsTrue(File.Exists(FontPath), FontPath);
            byte[] font = File.ReadAllBytes(FontPath);
            int[] maps = UnicodeCmaps(font).ToArray();
            Assert.IsNotEmpty(maps, "font needs a Unicode cmap format 4 or 12");
            string[] missing = required.OrderBy(c => c).Where(c => !maps.Any(map => HasGlyph(font, map, c)))
                .Select(c => $"U+{c:X4} ({char.ConvertFromUtf32(c)})").ToArray();
            Assert.IsEmpty(missing, "missing from bundled TTF (no OS/font fallback): " + string.Join(", ", missing));
        }

        // Read the actual TTF cmap, rather than accepting a glyph supplied by a runtime fallback font.
        static IEnumerable<int> UnicodeCmaps(byte[] font)
        {
            for (int i = 0; i < U16(font, 4); i++)
            {
                int record = 12 + i * 16;
                if (U32(font, record) != 0x636d6170) continue; // cmap
                int cmap = checked((int)U32(font, record + 8));
                for (int j = 0; j < U16(font, cmap + 2); j++)
                {
                    int encoding = cmap + 4 + j * 8;
                    int platform = U16(font, encoding), id = U16(font, encoding + 2);
                    if (platform != 0 && !(platform == 3 && (id == 1 || id == 10))) continue;
                    int map = checked(cmap + (int)U32(font, encoding + 4));
                    int format = U16(font, map);
                    if (format == 4 || format == 12) yield return map;
                }
                yield break;
            }
        }

        static bool HasGlyph(byte[] font, int map, int codePoint)
        {
            if (U16(font, map) == 12)
            {
                int groups = checked((int)U32(font, map + 12));
                for (int i = 0; i < groups; i++)
                {
                    int group = map + 16 + i * 12;
                    uint start = U32(font, group), end = U32(font, group + 4);
                    if (codePoint >= start && codePoint <= end)
                        return U32(font, group + 8) + codePoint - start != 0;
                }
                return false;
            }

            if (codePoint > 0xffff) return false;
            int count = U16(font, map + 6) / 2;
            int ends = map + 14, starts = ends + count * 2 + 2;
            int deltas = starts + count * 2, offsets = deltas + count * 2;
            for (int i = 0; i < count; i++)
            {
                if (codePoint > U16(font, ends + i * 2)) continue;
                int start = U16(font, starts + i * 2);
                if (codePoint < start) return false;
                int delta = U16(font, deltas + i * 2), range = U16(font, offsets + i * 2);
                if (range == 0) return ((codePoint + delta) & 0xffff) != 0;
                int glyph = U16(font, offsets + i * 2 + range + (codePoint - start) * 2);
                return glyph != 0 && ((glyph + delta) & 0xffff) != 0;
            }
            return false;
        }

        static int U16(byte[] data, int offset) => (data[offset] << 8) | data[offset + 1];
        static uint U32(byte[] data, int offset) => ((uint)U16(data, offset) << 16) | (uint)U16(data, offset + 2);
    }
}
