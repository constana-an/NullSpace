using System.IO;
using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Rendering;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Playtest 2026-11-08: the EXIT label showed through walls. TextMesh's built-in font material uses the GUI text
    /// shader (ZTest follows unity_GUIZTestMode = Always outside IMGUI). Every generated lettering must depth test.
    /// </summary>
    [PrebuildSetup(typeof(ExteriorArtTests.GeneratedScenesSetup))]
    public class WorldTextDepthTests
    {
        [Test]
        public void Shader_DepthTests_AndNeverDrawsOverWalls()
        {
            string source = File.ReadAllText("Assets/_Project/Art/Shaders/SHD_WorldText.shader");
            StringAssert.Contains("ZTest LEqual", source);
            StringAssert.DoesNotContain("ZTest Always", source);
            Assert.IsNotNull(Shader.Find(WorldTextFont.ShaderName));
        }

        [Test]
        public void EveryGeneratedTextMesh_UsesTheDepthTestedMaterial_WithTheFontAtlas()
        {
            int checkedTexts = 0;
            foreach (string path in Directory.GetFiles(LevelSceneGenerator.ScenesFolder, "*.unity"))
            {
                Scene scene = SceneManager.GetSceneByPath(path);
                bool opened = !scene.IsValid() || !scene.isLoaded;
                if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    foreach (TextMesh text in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<TextMesh>(true)))
                    {
                        Material mat = text.GetComponent<MeshRenderer>().sharedMaterial;
                        string where = $"{scene.name}: {text.name} '{text.text}'";
                        Assert.IsNotNull(mat, where);
                        Assert.AreEqual(WorldTextFont.ShaderName, mat.shader.name, where);
                        Assert.IsNotNull(mat.mainTexture, $"{where}: lettering material has no font atlas");
                        checkedTexts++;
                    }
                }
                finally { if (opened) EditorSceneManager.CloseScene(scene, removeScene: true); }
            }
            Assert.Greater(checkedTexts, 0, "no generated TextMesh found (EXIT labels should exist)");
        }
    }
}
