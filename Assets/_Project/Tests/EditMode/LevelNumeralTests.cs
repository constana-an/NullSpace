using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Step 2D (D1): the wall-size level numerals of the Art style (Data/Styles/LevelNumerals.json).</summary>
    public class LevelNumeralTests
    {
        [Test]
        public void Table_NamesExistingLevelsAndPlainRooms_AndEveryNumeralFitsItsWall()
        {
            List<ArtLevelNumeral.Entry> table = ArtLevelNumeral.Load();
            Assert.IsNotEmpty(table);
            foreach (ArtLevelNumeral.Entry e in table)
            {
                string path = $"Assets/_Project/Data/Levels/{e.levelId}.json";
                Assert.IsTrue(File.Exists(path), e.levelId);
                LevelLayout level = LevelLayout.FromJson(File.ReadAllText(path));
                RoomLayout room = level.rooms.FirstOrDefault(r => r.roomId == e.roomId);
                Assert.IsNotNull(room, $"{e.levelId}: room {e.roomId}");
                Assert.IsFalse(room.IsRotatable || room.IsExterior, $"{e.levelId}: {e.roomId} is a plain room");
                var side = (WallSide)System.Enum.Parse(typeof(WallSide), e.wall);
                float length = side == WallSide.North || side == WallSide.South ? room.size.x : room.size.z;
                float half = ArtLevelNumeral.Width(e.text, e.height) * 0.5f;
                Assert.LessOrEqual(Mathf.Abs(e.offset) + half, length * 0.5f - 0.2f, $"{e.levelId}: inside the wall");
                // clear of every door and window of that wall (with their frames and surrounds)
                foreach (DoorLayout d in room.doors.Where(d => d.wall == e.wall))
                    Assert.Greater(Mathf.Abs(d.offset - e.offset), half + d.width * 0.5f + 0.4f, $"{e.levelId}: clear of {d.socketId}");
                foreach (WindowLayout w in room.windows.Where(w => w.Side == side))
                    Assert.Greater(Mathf.Abs(w.offset - e.offset), half + w.width * 0.5f + 0.4f, $"{e.levelId}: clear of a window");
            }
        }

        [Test]
        public void MergedChapterOverrides_ReplaceByLevelId_AndLeaveTheComicHashInputAlone()
        {
            // 2026-12-02: LevelNumerals.json is a chapter-3 compiled-room hash input, so the merged chapter 1 rows live apart
            List<ArtLevelNumeral.Entry> baseTable = ArtLevelNumeral.Load(ArtLevelNumeral.DataPath);
            List<ArtLevelNumeral.Entry> overrides = ArtLevelNumeral.Load(ArtLevelNumeral.OverridesPath);
            List<ArtLevelNumeral.Entry> table = ArtLevelNumeral.Load();
            Assert.IsNotEmpty(overrides);
            Assert.AreEqual("05", baseTable.Single(e => e.levelId == "Level_05_Recursion").text);
            Assert.AreEqual("08", table.Single(e => e.levelId == "Level_05_Recursion").text, "05 RECURSION is shown as 1-08 (16-level chapter)");
            Assert.AreEqual("F", table.Single(e => e.levelId == "Level_06_Outside").text);
            Assert.IsTrue(table.Any(e => e.levelId == "Level_C1M_05_Parcel"));
            Assert.AreEqual(table.Count, table.Select(e => e.levelId).Distinct().Count());
            Assert.IsFalse(baseTable.Any(e => e.levelId.StartsWith("Level_C1M_")), "merged-chapter rows stay out of the hashed file");
        }

        [Test]
        public void Mesh_FacesTheViewer_AndStaysInsideItsBox()
        {
            foreach (char ch in ArtLevelNumeral.Glyphs.Keys)
            {
                Mesh m = ArtLevelNumeral.BuildMesh(ch.ToString(), 2f, Vector3.zero, Vector3.right, Vector3.up, Vector3.back);
                Vector3[] v = m.vertices;
                int[] t = m.triangles;
                Assert.Greater(t.Length, 0, ch.ToString());
                for (int i = 0; i < t.Length; i += 3)
                    Assert.GreaterOrEqual(Vector3.Dot(Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]), Vector3.back), 0f, $"{ch}: winding");
                float halfW = ArtLevelNumeral.BoxWidth * 2f * 0.5f;
                Assert.LessOrEqual(m.bounds.max.y, 1f + 0.1f, $"{ch}: top");
                Assert.GreaterOrEqual(m.bounds.min.y, -1f - 0.1f, $"{ch}: bottom");
                Assert.LessOrEqual(m.bounds.max.x, halfW + 0.2f, $"{ch}: right");
                Assert.GreaterOrEqual(m.bounds.min.x, -halfW - 0.2f, $"{ch}: left");
            }
        }

        [Test]
        public void Frame_ReadsLeftToRight_ForSomeoneFacingTheWall()
        {
            var room = new RoomLayout { size = new Vector3(8f, 4f, 6f) };
            ArtLevelNumeral.Frame(room, WallSide.West, 1.5f, 2f, out Vector3 o, out Vector3 right, out Vector3 inward);
            Assert.AreEqual(new Vector3(-4f, 2f, 1.5f), o);
            Assert.AreEqual(Vector3.right, inward);
            Assert.AreEqual(Vector3.forward, right, "facing west, the reader's right hand is north");
            ArtLevelNumeral.Frame(room, WallSide.South, 0f, 2f, out _, out right, out inward);
            Assert.AreEqual(Vector3.forward, inward);
            Assert.AreEqual(Vector3.left, right, "facing south, the reader's right hand is west");
        }
    }
}
