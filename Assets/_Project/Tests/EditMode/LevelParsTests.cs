using System;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    public class LevelParsTests
    {
        [Test]
        public void EveryPublishedAndChapterTwoThreeLevel_HasNonnegativePar()
        {
            var pars = LevelPars.Parse(Resources.Load<TextAsset>("LevelPars").text);
            string folder = Path.Combine(Application.dataPath, "_Project/Data/Levels");
            var ids = Chapters.All.SelectMany(chapter => chapter.Levels)
                .Concat(Directory.GetFiles(folder, "Level_C2_*.json").Select(Path.GetFileNameWithoutExtension))
                .Concat(Directory.GetFiles(folder, "Level_C3_*.json").Select(Path.GetFileNameWithoutExtension)).Distinct().ToArray();
            CollectionAssert.AreEquivalent(ids, pars.Keys);
            foreach (string id in ids)
            {
                Assert.IsTrue(LevelPars.TryGetPar(id, out int par), id);
                Assert.GreaterOrEqual(par, 0, id);
                Assert.AreEqual(pars[id], par, id);
            }
            Assert.IsFalse(LevelPars.TryGetPar("unknown-level", out _));
            Assert.IsFalse(LevelPars.TryGetPar(null, out _));
        }

        [Test]
        public void ZeroIsARealPar_AndSourceCanBeAutoplay()
        {
            var pars = LevelPars.Parse("{\"levels\":[{\"levelId\":\"Level_Zero\",\"parMoves\":0,\"source\":\"autoplay\"}]}");
            Assert.AreEqual(0, pars["Level_Zero"]);
        }

        [TestCase("\"parMoves\":-1,\"source\":\"solver\"")]
        [TestCase("\"source\":\"solver\"")]
        [TestCase("\"parMoves\":1.5,\"source\":\"solver\"")]
        [TestCase("\"parMoves\":\"0\",\"source\":\"solver\"")]
        [TestCase("\"parMoves\":0,\"source\":\"other\"")]
        [TestCase("\"parMoves\":0")]
        [TestCase("\"parMoves\":0,\"source\":\"solver\",\"typo\":1")]
        [TestCase("\"parMoves\":0,\"parMoves\":1,\"source\":\"solver\"")]
        public void InvalidEntry_NamesItsLevel(string fields)
        {
            var error = Assert.Throws<FormatException>(() => LevelPars.Parse(
                "{\"levels\":[{" + fields + ",\"levelId\":\"Level_Bad\"}]}"));
            StringAssert.Contains("Level_Bad", error.Message);
        }

        [Test]
        public void DuplicateLevel_NamesItsLevel()
        {
            const string entry = "{\"levelId\":\"Level_Duplicate\",\"parMoves\":0,\"source\":\"solver\"}";
            var error = Assert.Throws<FormatException>(() => LevelPars.Parse("{\"levels\":[" + entry + "," + entry + "]}"));
            StringAssert.Contains("Level_Duplicate", error.Message);
        }
    }
}
