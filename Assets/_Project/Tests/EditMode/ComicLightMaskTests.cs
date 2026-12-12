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
        public void PaperPrint_UsesTheCorrectedMeshAxes_AndLeavesExteriorDisabled()
        {
            var mat = new Material(Shader.Find(ComicCompiledStyle.ShellShader));
            try
            {
                Assert.AreEqual(0f, mat.GetVector("_PrintBox").w);
                var correction = Matrix4x4.TRS(new Vector3(.12f, -.36f, 1.5f),
                    Quaternion.Euler(-90, 180, 0), new Vector3(.01f, .01f, .01f));
                ComicCompiledStyle.BindPrint(mat, correction, new Vector3(10, 4, 6));
                Assert.AreEqual(new Vector4(5, 4, 3, 1), mat.GetVector("_PrintBox"));
                Vector4 vertex = new Vector4(241, 57, -73, 1);
                Vector4 expected = correction * vertex;
                for (int i = 0; i < 3; ++i)
                    Assert.AreEqual(expected[i], Vector4.Dot(mat.GetVector("_Print" + "XYZ"[i]), vertex), 1e-5f);
            }
            finally { Object.DestroyImmediate(mat); }
        }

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
