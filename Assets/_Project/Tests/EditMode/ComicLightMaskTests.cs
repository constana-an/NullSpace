using System.IO;
using System.Linq;
using NullSpace.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Compiled comic light masks: R (key) and G (lamp) folded into one BC4 channel by the importer.</summary>
    public class ComicLightMaskTests
    {
        [Test]
        public void Fold_IsLitAboveHalf_ExactlyWhenKeyOrLampIsAboveItsThreshold()
        {
            for (int r = 0; r < 256; r++)
            for (int g = 0; g < 256; g++)
            {
                bool expected = r / 255f > ComicCompiledImport.KeyThreshold || g / 255f > ComicCompiledImport.LampThreshold;
                bool folded = ComicCompiledImport.FoldLightMask((byte)r, (byte)g) / 255f > 0.5f;
                Assert.AreEqual(expected, folded, $"key {r}, lamp {g}");
            }
        }

        [Test]
        public void Fold_IsMonotonicInEachChannel()
        {
            for (int g = 0; g < 256; g += 17)
            for (int r = 1; r < 256; r++)
                Assert.GreaterOrEqual(ComicCompiledImport.FoldLightMask((byte)r, (byte)g),
                    ComicCompiledImport.FoldLightMask((byte)(r - 1), (byte)g));
        }

        [Test]
        public void CompiledLightMasks_AreImportedAsLinearBC4()
        {
            string[] masks = Directory.GetFiles(ComicCompiledStyle.CompiledFolder, "Light.png", SearchOption.AllDirectories)
                .Select(p => p.Replace('\\', '/')).ToArray();
            Assert.IsNotEmpty(masks);
            foreach (string path in masks)
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.IsFalse(importer.sRGBTexture, path);
                Assert.AreEqual(TextureImporterFormat.BC4, importer.GetPlatformTextureSettings("Standalone").format, path);
                Assert.AreEqual(TextureFormat.BC4, AssetDatabase.LoadAssetAtPath<Texture2D>(path).format, path);
            }
        }
    }
}
