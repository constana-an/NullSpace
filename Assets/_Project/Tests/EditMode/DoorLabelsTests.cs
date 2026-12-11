using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.EditorTools;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.EditMode
{
    [PrebuildSetup(typeof(ExteriorArtTests.GeneratedScenesSetup))]
    public class DoorLabelsTests
    {
        static IEnumerable<string> Levels() => Directory.GetFiles(LevelSceneGenerator.LevelsFolder, "*.json").OrderBy(p => p);

        [TestCaseSource(nameof(Levels))]
        public void DisplayNames_AreUniqueSpoilerFreeAndFollowJsonOrder(string path)
        {
            LevelLayout level = LevelLayout.FromJson(File.ReadAllText(path));
            Dictionary<string, string> names = DoorLabels.DisplayNames(level);
            Assert.AreEqual(level.rooms.Sum(r => r.DoorsAndFaces().Count()), names.Count, level.levelId);
            // Ch7 slice: an authored door label may repeat on purpose; the automatic names stay unique.
            var automatic = level.rooms.SelectMany(r => r.DoorsAndFaces()).Where(d => string.IsNullOrEmpty(d.label))
                .Select(d => names[d.socketId]).ToList();
            Assert.AreEqual(automatic.Count, automatic.Distinct().Count(), level.levelId);
            foreach (RoomLayout room in level.rooms)
            {
                var doors = room.DoorsAndFaces().ToList(); // Ch6 §3.3: standing-door faces after the wall doors
                for (int i = 0; i < doors.Count; i++)
                {
                    string name = names[doors[i].socketId];
                    string letter = room.roomId.StartsWith("Room_", StringComparison.Ordinal) ? room.roomId.Substring(5) : room.roomId;
                    if (!string.IsNullOrEmpty(doors[i].label))
                    {
                        Assert.AreEqual(doors[i].label, name, doors[i].socketId);
                        StringAssert.IsMatch("^[A-Z0-9\u00D7-]+$", name, level.levelId); // ASCII (+ × for the ch7 fire door, Latin-1): world plates use the legacy font
                    }
                    else
                    {
                        Assert.AreEqual($"{letter}-{i + 1}", name, doors[i].socketId);
                        StringAssert.IsMatch(@"^[A-Z0-9]+-\d+$", name, level.levelId);
                    }
                    foreach (string hint in new[] { "bad", "good", "exit", "box", "entry", "goal", "return" })
                        StringAssert.DoesNotContain(hint, name.ToLowerInvariant(), doors[i].socketId);
                }
            }
        }

        [Test]
        public void DisplayNames_CountFoldAndCutAndStripOnlyALeadingRoomPrefix()
        {
            var level = new LevelLayout { levelId = "Labels", rooms = new List<RoomLayout>
            {
                new RoomLayout { roomId = "Room_D1", doors = new List<DoorLayout>
                {
                    new DoorLayout { socketId = "Socket_A_bad" },
                    new DoorLayout { socketId = "Socket_H_exit", kind = DoorKinds.Cut },
                    new DoorLayout { socketId = "Socket_A_box", kind = DoorKinds.Fold },
                    new DoorLayout { socketId = "Socket_B_good", kind = DoorKinds.Reconfigurable },
                } },
                new RoomLayout { roomId = "X", doors = new List<DoorLayout> { new DoorLayout { socketId = "Other" } } },
            } };
            CollectionAssert.AreEqual(new[] { "D1-1", "D1-2", "D1-3", "D1-4", "X-1" }, DoorLabels.DisplayNames(level).Values);
        }

        [Test]
        public void DisplayNames_AuthoredLabelReplacesTheAutomaticName_AndMayRepeat()
        {
            var level = new LevelLayout { levelId = "Authored", rooms = new List<RoomLayout>
            {
                new RoomLayout { roomId = "Room_LCORR", doors = new List<DoorLayout>
                {
                    new DoorLayout { socketId = "N", label = "LOGES" },
                    new DoorLayout { socketId = "E" },
                } },
                new RoomLayout { roomId = "Room_LCORRX", doors = new List<DoorLayout>
                {
                    new DoorLayout { socketId = "S", label = "LOGES" },
                    new DoorLayout { socketId = "E13", label = "13" },
                } },
            } };
            CollectionAssert.AreEqual(new[] { "LOGES", "LCORR-2", "LOGES", "13" }, DoorLabels.DisplayNames(level).Values);
        }

        [Test]
        public void DisplayNames_ThrowsWithLevelIdWhenRoomPrefixesCauseACollision()
        {
            var level = new LevelLayout { levelId = "DuplicateLabels", rooms = new List<RoomLayout>
            {
                new RoomLayout { roomId = "Room_A", doors = new List<DoorLayout> { new DoorLayout { socketId = "One" } } },
                new RoomLayout { roomId = "A", doors = new List<DoorLayout> { new DoorLayout { socketId = "Two" } } },
            } };
            StringAssert.Contains(level.levelId, Assert.Throws<InvalidOperationException>(() => DoorLabels.DisplayNames(level)).Message);
        }

        [TestCase("Socket_Unknown_bad", "Unknown_bad")]
        [TestCase("Unknown", "Unknown")]
        [TestCase("", "")]
        [TestCase(null, null)]
        public void ShortName_UnknownIdsKeepTheLegacyFallback(string id, string expected) =>
            Assert.AreEqual(expected, RoomGraphManager.ShortName(id));

        [TestCaseSource(nameof(Levels))]
        public void GeneratedScene_EveryNonCutSocketHasAColliderFreeNameplateAndInitialLink(string path)
        {
            LevelLayout level = LevelLayout.FromJson(File.ReadAllText(path));
            Dictionary<string, string> names = DoorLabels.DisplayNames(level);
            RoomGraph initial = RoomGraph.FromLayout(level);
            string scenePath = $"{LevelSceneGenerator.ScenesFolder}/{level.levelId}.unity";
            Scene scene = SceneManager.GetSceneByPath(scenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            try
            {
                var hiddenLinks = DoorNameplate.HiddenLinkSockets(level);
                var rooms = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RoomShell>(true))
                    .ToDictionary(r => r.RoomId);
                foreach (RoomLayout room in level.rooms)
                    foreach (DoorLayout door in room.doors)
                    {
                        string where = $"{level.levelId}/{room.roomId}/{door.socketId}";
                        Transform socket = rooms[room.roomId].transform.Find($"{GreyboxRoomBuilder.DoorSocketsName}/{door.socketId}");
                        Assert.IsNotNull(socket, where);
                        Transform plate = socket.Find(GreyboxRoomBuilder.NameplateName);
                        if (door.IsCut) { Assert.IsNull(plate, where); continue; }
                        Assert.IsNotNull(plate, where);
                        Assert.IsNotNull(plate.GetComponent<DoorNameplate>(), where);
                        Assert.IsEmpty(plate.GetComponentsInChildren<Collider>(true), where);
                        TextMesh[] text = plate.GetComponentsInChildren<TextMesh>(true);
                        Assert.AreEqual(2, text.Length, where);
                        Assert.AreEqual(names[door.socketId], plate.Find("Name").GetComponent<TextMesh>().text, where);
                        string partner = initial.PartnerOf(door.socketId);
                        if (partner != null && initial.IsConcealed(partner))
                            partner = null; // Ch5 §2.3: a link to a concealed door reads as sealed until it is revealed
                        // Impossible_Spaces_v0.1 Q5: hideFixedDoorLinks levels show no link line on fixed doors
                        string link = hiddenLinks.Contains(door.socketId) ? "" : partner == null ? "—" : "→ " + names[partner];
                        Assert.AreEqual(link, plate.Find("Link").GetComponent<TextMesh>().text, where);
                        foreach (TextMesh line in text)
                        {
                            // Board (greybox look) = Ivory on Navy; link-only under a style's own plate = Navy on the wall;
                            // Opera_v1 walnut plaque (a StylePlate with its own Board) = warm ivory.
                            bool boarded = plate.Find(NameplateDecor.BoardName) != null;
                            Transform stylePlate = plate.Find(NameplateDecor.StylePlateName);
                            bool plaque = stylePlate != null && stylePlate.Find(NameplateDecor.BoardName) != null;
                            Assert.AreEqual(plaque ? OperaLevelStyle.PlaqueText : boarded ? NullSpacePalette.Ivory : NullSpacePalette.Navy, line.color, where);
                            Assert.AreEqual("LegacyRuntime", line.font.name, where);
                        }
                        Assert.AreEqual(Quaternion.identity, plate.localRotation, where);
                        // On the wall's room face, or stood off with a style's plates (Art: on the raised door surround).
                        Assert.That(plate.localPosition.z, Is.InRange(-(room.wallThickness * 0.5f + 0.02f + ArtArchitecture.PlateStandOff) - 1e-5f,
                            -(room.wallThickness * 0.5f + 0.02f) + 1e-5f), where);
                    }
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, removeScene: true); }
        }

        static RoomLayout Room(DoorLayout door, Vector3 size) => new RoomLayout
        {
            roomId = "Room_A", size = size, wallThickness = 0.25f,
            doors = new List<DoorLayout> { door },
        };

        static void CheckPlacement(RoomLayout room, float x, float y)
        {
            GameObject root = GreyboxRoomBuilder.Build(room, default);
            try
            {
                DoorLayout door = room.doors[0];
                Transform plate = root.transform.Find($"DoorSockets/{door.socketId}/{GreyboxRoomBuilder.NameplateName}");
                Assert.AreEqual(x, plate.localPosition.x, 1e-5f);
                Assert.AreEqual(y, plate.localPosition.y, 1e-5f);
                Assert.AreEqual(GreyboxRoomBuilder.NameplateNameSize / 6.4f, plate.Find("Name").GetComponent<TextMesh>().characterSize, 1e-5f);
                Assert.AreEqual(GreyboxRoomBuilder.NameplateLinkSize / 6.4f, plate.Find("Link").GetComponent<TextMesh>().characterSize, 1e-5f);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [TestCase(0f, 4f, 0f, 2.7f)] // above lintel
        [TestCase(1.2f, 4f, 0f, -0.5f)] // high door: below sill
        [TestCase(0f, 2.8f, 2.0f, 1.1f)] // low ceiling, no room below: beside frame
        public void WallPlacement_UsesHeadroomThenBelowThenBeside(float elevation, float roomHeight, float x, float y)
        {
            var door = new DoorLayout { socketId = "Socket_A_bad", wall = "North", elevation = elevation };
            CheckPlacement(Room(door, new Vector3(8f, roomHeight, 8f)), x, y);
        }

        [TestCase(false, 2.82f)]
        [TestCase(true, 2.92f)]
        public void GateSign_StaysInPlaceAndNameplateGoesAboveAllItsLines(bool sizeLimit, float y)
        {
            var door = new DoorLayout { socketId = "Socket_A_box", wall = "North", passes = "ObjectOnly", maxObjectSize = sizeLimit ? 0.5f : 0f };
            CheckPlacement(Room(door, new Vector3(8f, 4f, 8f)), 0f, y);
        }

        [TestCase("Floor", "North", 0f, 2f)]
        [TestCase("Floor", "South", 0f, -2f)]
        [TestCase("Floor", "East", 2f, 0f)]
        [TestCase("Floor", "West", -2f, 0f)]
        [TestCase("Ceiling", "North", 0f, 2f)]
        [TestCase("Ceiling", "South", 0f, -2f)]
        [TestCase("Ceiling", "East", 2f, 0f)]
        [TestCase("Ceiling", "West", -2f, 0f)]
        public void OffsetHatchPlacement_UsesTheDoorUpAxis(string wall, string up, float offset, float offsetZ)
        {
            var door = new DoorLayout { socketId = "Socket_A_fold", wall = wall, up = up, offset = offset, offsetZ = offsetZ, kind = DoorKinds.Fold };
            RoomLayout room = Room(door, new Vector3(8f, 4f, 8f));
            room.ceiling = wall == "Ceiling";
            CheckPlacement(room, 0f, -0.5f);
        }
    }
}
