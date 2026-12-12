using System;
using System.IO;
using NullSpace.Rendering;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.Tests.EditMode
{
    public class PsoWarmupTests
    {
        static string PsoFolder => Path.Combine(Application.dataPath, "_Project", "Resources", "PSO");
        static string LevelFolder => Path.Combine(Application.dataPath, "_Project", "Data", "Levels");
        static string SanctuaryScene => Path.Combine(Application.dataPath, "_Project", "Art", "ParadoxSanctuary",
            "Level_ParadoxSanctuary.unity");

        [Serializable]
        sealed class GraphicsStateFile
        {
            public VariantEntry[] m_VariantInfoMap;
        }

        [Serializable]
        sealed class VariantEntry
        {
            public VariantData second;
        }

        [Serializable]
        sealed class VariantData
        {
            public GraphicsState[] graphicsStateInfoSet;
        }

        [Serializable]
        sealed class GraphicsState
        {
            public int subPassIndex;
        }

        [Test]
        public void ResourcePath_UsesPsoFolderLevelIdAndDeviceSuffix()
        {
            Assert.AreEqual(
                $"PSO/Level_C6_SnowInn_{SystemInfo.graphicsDeviceType}",
                PsoWarmup.ResourcePath("Level_C6_SnowInn"));
            Assert.AreEqual(PsoWarmup.DeviceSuffix, SystemInfo.graphicsDeviceType.ToString());
        }

        [Test]
        public void GraphicsStateFiles_MatchLevelsAndDevices_AndContainVariants()
        {
            string[] files = Directory.GetFiles(PsoFolder, "*.graphicsstate", SearchOption.TopDirectoryOnly);
            Assert.IsNotEmpty(files, "At least one recorded PSO collection is required");

            foreach (string file in files)
            {
                string stem = Path.GetFileNameWithoutExtension(file);
                int separator = stem.LastIndexOf('_');
                Assert.Greater(separator, 0, file);
                Assert.Less(separator, stem.Length - 1, file);

                string levelId = stem.Substring(0, separator);
                string device = stem.Substring(separator + 1);
                Assert.IsTrue(Enum.IsDefined(typeof(GraphicsDeviceType), device),
                    $"Unknown GraphicsDeviceType suffix '{device}' in {file}");
                bool generatedLevel = File.Exists(Path.Combine(LevelFolder, levelId + ".json"));
                bool handAuthoredLevel = levelId == "Level_ParadoxSanctuary" && File.Exists(SanctuaryScene);
                Assert.IsTrue(generatedLevel || handAuthoredLevel, $"Missing level source for {file}");

                GraphicsStateFile data = null;
                Assert.DoesNotThrow(() => data = JsonUtility.FromJson<GraphicsStateFile>(File.ReadAllText(file)), file);
                Assert.IsNotNull(data, file);
                Assert.IsNotNull(data.m_VariantInfoMap, file);
                Assert.Greater(data.m_VariantInfoMap.Length, 0, file);

                for (int i = 0; i < data.m_VariantInfoMap.Length; i++)
                {
                    Assert.IsNotNull(data.m_VariantInfoMap[i], $"{file}: variant {i}");
                    VariantData variant = data.m_VariantInfoMap[i].second;
                    Assert.IsNotNull(variant, $"{file}: variant {i}");
                    Assert.IsNotNull(variant.graphicsStateInfoSet, $"{file}: variant {i}");
                }
            }
        }

        [TestCase(null)]
        [TestCase("")]
        public void Prewarm_NullOrEmptyLevelId_DoesNotThrow(string levelId)
        {
            Assert.DoesNotThrow(() => PsoWarmup.Prewarm(levelId));
        }

        [Test]
        public void Disabled_IsTrueInEditor()
        {
            Assert.IsTrue(Application.isEditor);
            Assert.IsTrue(PsoWarmup.Disabled);
        }
    }
}
