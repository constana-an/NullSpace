using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Polish 2026-11-19: way lights (Data/Styles/WayLights.json, chapter 1 level 04) and door picture boards
    /// (Data/Styles/DoorDiagrams.json, chapter 2 F1). Art data must name real doors / rooms / signs and fit the wall.
    /// </summary>
    public class WayDecorTests
    {
        static LevelLayout Level(string id)
        {
            string path = $"Assets/_Project/Data/Levels/{id}.json";
            Assert.IsTrue(File.Exists(path), id);
            return LevelLayout.FromJson(File.ReadAllText(path));
        }

        [Test]
        public void WayLights_NameRealDoorsAndRooms_ShaftsOnlyOverOpenRoofedFixedRooms()
        {
            List<ArtWayLights.Entry> table = ArtWayLights.Load();
            Assert.IsNotEmpty(table);
            foreach (ArtWayLights.Entry e in table)
            {
                LevelLayout level = Level(e.levelId);
                foreach (ArtWayLights.Spill s in e.spills)
                {
                    Assert.IsTrue(level.rooms.Any(r => r.doors.Any(d => d.socketId == s.socketId)), $"{e.levelId}: door {s.socketId}");
                    Assert.GreaterOrEqual(s.open, s.closed, $"{e.levelId}: {s.socketId} is brighter when the door opens");
                }
                foreach (ArtWayLights.Shaft s in e.shafts)
                {
                    RoomLayout room = level.rooms.FirstOrDefault(r => r.roomId == s.roomId);
                    Assert.IsNotNull(room, $"{e.levelId}: room {s.roomId}");
                    Assert.IsFalse(room.ceiling || room.IsRotatable, $"{e.levelId}: {s.roomId} is open-roofed and fixed");
                }
                foreach (ArtWayLights.Shade s in e.shades)
                {
                    RoomLayout room = level.rooms.FirstOrDefault(r => r.roomId == s.roomId);
                    Assert.IsNotNull(room, $"{e.levelId}: room {s.roomId}");
                    Assert.IsFalse(room.ceiling || room.IsRotatable, $"{e.levelId}: {s.roomId} is open-roofed and fixed");
                    Assert.Less(s.bar, s.pitch, $"{e.levelId}: {s.roomId} keeps sun slits");
                }
            }
        }

        [Test]
        public void Diagrams_NameRealWallDoors_ReplaceRealSigns_AndFitBesideTheDoor()
        {
            List<ArtDoorDiagram.Entry> table = ArtDoorDiagram.Load();
            Assert.IsNotEmpty(table);
            foreach (ArtDoorDiagram.Entry e in table)
            {
                LevelLayout level = Level(e.levelId);
                RoomLayout room = level.rooms.FirstOrDefault(r => r.doors.Any(d => d.socketId == e.socketId));
                Assert.IsNotNull(room, $"{e.levelId}: door {e.socketId}");
                DoorLayout door = room.doors.First(d => d.socketId == e.socketId);
                Assert.IsFalse(door.IsHatch, $"{e.levelId}: {e.socketId} is a wall door");
                if (!string.IsNullOrEmpty(e.poweredSocketId))
                    Assert.IsTrue(level.rooms.Any(r => r.doors.Any(d => d.socketId == e.poweredSocketId)), $"{e.levelId}: {e.poweredSocketId}");
                foreach (string text in e.replacesSigns)
                    Assert.IsTrue(level.signs.Any(s => s.text == text), $"{e.levelId}: sign '{text}'");

                // The board stays on the wall: inside its length and between floor and ceiling.
                float wallLength = door.Side == WallSide.North || door.Side == WallSide.South ? room.size.x : room.size.z;
                float sign = e.side == "Left" ? -1f : 1f;
                // The viewer looks out through the door; their left on a North wall is -X (the offset axis), etc.
                float centre = door.offset + (door.Side == WallSide.North || door.Side == WallSide.West ? sign : -sign)
                    * (door.width * 0.5f + door.frameThickness + e.gap + ArtDoorDiagram.Width * e.scale * 0.5f);
                Assert.LessOrEqual(Mathf.Abs(centre) + ArtDoorDiagram.Width * e.scale * 0.5f, wallLength * 0.5f - 0.1f, $"{e.levelId}: board inside the wall");
                float footer = string.IsNullOrEmpty(e.footer) ? 0f : ArtDoorDiagram.FooterHeight;
                Assert.Greater(e.centreY - (ArtDoorDiagram.Height * 0.5f + footer) * e.scale, 0.2f, $"{e.levelId}: above the floor");
                Assert.Less(e.centreY + ArtDoorDiagram.Height * 0.5f * e.scale, room.size.y - 0.2f, $"{e.levelId}: below the ceiling");
                // Clear of windows on the same wall.
                foreach (WindowLayout w in room.windows.Where(w => w.Side == door.Side))
                    Assert.Greater(Mathf.Abs(w.offset - centre), ArtDoorDiagram.Width * e.scale * 0.5f + w.width * 0.5f + 0.2f, $"{e.levelId}: clear of a window");
            }
        }

        [Test]
        public void DiagramMesh_FacesTheViewer_AndIsFlatOnTheWall()
        {
            var kit = new ArtKit();
            Mesh mesh = ArtDoorDiagram.BuildMesh(kit, "A-2", "P / [BOX] / PLATE", "test");
            Assert.AreEqual(5, mesh.subMeshCount, "board, ink, crate, red, glow");
            Bounds b = mesh.bounds;
            Assert.LessOrEqual(b.max.z, 0.0001f, "nothing behind the board's back (the wall side)");
            Assert.Greater(b.min.z, -0.1f, "a flat board");
            Assert.LessOrEqual(b.size.x, ArtDoorDiagram.Width + 0.001f);
            int front = mesh.normals.Count(n => n.z < -0.9f), back = mesh.normals.Count(n => n.z > 0.9f);
            Assert.Greater(front, back * 10, "pictures and letters face the viewer (-Z)");
            Object.DestroyImmediate(mesh);
        }
    }
}
