using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Chapter 3 framed pictures (2026-11-19, Data/Styles/ComicPictures.json, Tools/Blender/comic/cpictures.py): each
    /// listed room exists, each picture is used once in the chapter, and the compiled room (if any) hangs that picture.
    /// </summary>
    public class ComicPicturesTests
    {
        const string TablePath = "Assets/_Project/Data/Styles/ComicPictures.json";

        [Serializable] sealed class Row { public string levelId, roomId, picture; }
        [Serializable] sealed class Table { public Row[] pictures; }
        [Serializable] sealed class PictureAt { public string name; }
        [Serializable] sealed class Manifest { public string[] props; public PictureAt picture; }

        static Row[] Rows() => JsonUtility.FromJson<Table>(File.ReadAllText(TablePath)).pictures;

        [Test]
        public void EveryPictureOnce_EveryRoomExists()
        {
            Row[] rows = Rows();
            Assert.GreaterOrEqual(rows.Length, 10);
            var dup = rows.GroupBy(r => r.picture).Where(g => g.Count() > 1).Select(g => g.Key).ToArray();
            Assert.IsEmpty(dup, "a composition appears once in the chapter");
            Assert.AreEqual(rows.Length, rows.Select(r => r.levelId + "/" + r.roomId).Distinct().Count(), "one picture per room");
            foreach (Row r in rows)
            {
                LevelLayout level = LevelLayout.FromJson(File.ReadAllText($"Assets/_Project/Data/Levels/{r.levelId}.json"));
                Assert.IsTrue(level.rooms.Any(x => x.roomId == r.roomId), $"{r.levelId}/{r.roomId} exists");
            }
        }

        [Test]
        public void CompiledRooms_HangTheirListedPicture_OthersNone()
        {
            var listed = Rows().ToDictionary(r => r.levelId + "/" + r.roomId, r => r.picture);
            string root = "Assets/_Project/Art/CompiledComic";
            int checkedRooms = 0;
            foreach (string manifestPath in Directory.GetFiles(root, "manifest.json", SearchOption.AllDirectories))
            {
                string room = Path.GetFileName(Path.GetDirectoryName(manifestPath));
                string level = Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(manifestPath)));
                if (room == "Exterior" || !level.StartsWith("Level_C3_", StringComparison.Ordinal)) continue;
                var m = JsonUtility.FromJson<Manifest>(File.ReadAllText(manifestPath));
                if (m.props == null) continue;
                checkedRooms++;
                var pictures = m.props.Where(p => p.StartsWith("picture:", StringComparison.Ordinal)).ToList();
                if (listed.TryGetValue(level + "/" + room, out string want))
                    CollectionAssert.AreEqual(new List<string> { "picture:" + want }, pictures, $"{level}/{room}");
                else
                    Assert.IsEmpty(pictures, $"{level}/{room}: not listed, no picture");
            }
            Assert.Greater(checkedRooms, 40);
        }
    }
}
