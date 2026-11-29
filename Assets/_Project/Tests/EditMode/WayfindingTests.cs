using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.EditorTools;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Ch4 S5 (Big-level systems §3 / §5): floor-plan model on hand-computed layouts, room / zone display names,
    /// progress-lamp data rules, and the door labels of the 60-room scale sandbox.
    /// </summary>
    public class WayfindingTests
    {
        static FloorPlanModel.RoomInput Room(string id, string zone, float x, float y, float z, float w, float h, float d) =>
            new FloorPlanModel.RoomInput
            {
                RoomId = id, Label = LevelNames.ShortRoomId(id), ZoneId = zone,
                MinX = x - w / 2, MaxX = x + w / 2, MinZ = z - d / 2, MaxZ = z + d / 2, FloorY = y, Height = h
            };

        // Storey 0 (y 0): A (0,0) 4×4, B (6,0) 4×4 (zone Z2), C (0,8) 4×4 never seen. Storey 1 (y 4.2): D (0,0).
        // Cube at y 0, 8 m tall: on storeys y 0 and 4.2, not on y 8. E (0,0) on storey y 8.
        static List<FloorPlanModel.RoomInput> Rooms() => new List<FloorPlanModel.RoomInput>
        {
            Room("Room_A", "Z1", 0f, 0f, 0f, 4f, 3.5f, 4f),
            Room("Room_B", "Z2", 6f, 0.3f, 0f, 4f, 3.5f, 4f),
            Room("Room_C", "Z1", 0f, 0f, 8f, 4f, 3.5f, 4f),
            Room("Room_D", "Z2", 0f, 4.2f, 0f, 4f, 3.5f, 4f),
            Room("Room_CUBE", "Z1", 10f, 0f, 10f, 8f, 8f, 8f),
            Room("Room_E", "Z2", 0f, 8f, 0f, 4f, 3.5f, 4f),
        };

        static readonly string[] Zones = { "Z1", "Z2" };

        [Test]
        public void Storeys_ClusterFloorsWithinHalfAMetre_FromTheLowest()
        {
            CollectionAssert.AreEqual(new[] { 0f, 4.2f, 8f }, FloorPlanModel.Storeys(Rooms()));
            // 0.5 above a storey's lowest floor still joins it; 0.51 starts the next one.
            CollectionAssert.AreEqual(new[] { -4f, 0f, 4f }, FloorPlanModel.Storeys(new[]
            {
                Room("Room_P", null, 0f, 0f, 0f, 1f, 3f, 1f), Room("Room_Q", null, 0f, 0.5f, 0f, 1f, 3f, 1f),
                Room("Room_R", null, 0f, -4f, 0f, 1f, 3f, 1f), Room("Room_S", null, 0f, 4f, 0f, 1f, 3f, 1f)
            }));
            CollectionAssert.AreEqual(new[] { -4f, 0f, 0.51f, 4f }, FloorPlanModel.Storeys(new[]
            {
                Room("Room_P", null, 0f, 0f, 0f, 1f, 3f, 1f), Room("Room_T", null, 0f, 0.51f, 0f, 1f, 3f, 1f),
                Room("Room_R", null, 0f, -4f, 0f, 1f, 3f, 1f), Room("Room_S", null, 0f, 4f, 0f, 1f, 3f, 1f)
            }));
        }

        [Test]
        public void TallCube_IsOnEveryStoreyItsInteriorSpans_NotTheOneAtItsCeiling()
        {
            FloorPlanModel.RoomInput cube = Rooms().Single(r => r.RoomId == "Room_CUBE");
            Assert.IsTrue(FloorPlanModel.OnStorey(cube, 0f));
            Assert.IsTrue(FloorPlanModel.OnStorey(cube, 4.2f));
            Assert.IsFalse(FloorPlanModel.OnStorey(cube, 8f), "the storey starting at the cube's ceiling");
            Assert.IsFalse(FloorPlanModel.OnStorey(cube, -4f));

            var all = new HashSet<string>(Rooms().Select(r => r.RoomId));
            FloorPlanModel.Plan upper = FloorPlanModel.Build(Rooms(), Zones, all, null, null, 0f, 1, null);
            CollectionAssert.AreEquivalent(new[] { "D", "CUBE" }, upper.Rooms.Select(r => r.Label));
            FloorPlanModel.Plan top = FloorPlanModel.Build(Rooms(), Zones, all, null, null, 0f, 2, null);
            CollectionAssert.AreEquivalent(new[] { "E" }, top.Rooms.Select(r => r.Label));
        }

        [Test]
        public void OnlyVisitedOrDiscoveredRooms_AreDrawn_AndRectanglesAreInMapSpace()
        {
            var visited = new HashSet<string> { "Room_A" };
            var discovered = new HashSet<string> { "Room_B", "Room_D" };
            FloorPlanModel.Plan plan = FloorPlanModel.Build(Rooms(), Zones, visited, discovered, "Room_A", 0.1f, -1, null);
            Assert.AreEqual(0, plan.Storey, "default = the player's storey");
            Assert.AreEqual(0, plan.PlayerStorey);
            CollectionAssert.AreEqual(new[] { "A", "B" }, plan.Rooms.Select(r => r.Label), "C never seen; D upstairs");

            FloorPlanModel.MapRoom a = plan.Rooms[0], b = plan.Rooms[1];
            // x = world X, y = −world Z: A spans X [−2, 2], Z [−2, 2] → (−2, −2, 4, 4).
            Assert.AreEqual(new Rect(-2f, -2f, 4f, 4f), a.Rect);
            Assert.AreEqual(new Rect(4f, -2f, 4f, 4f), b.Rect);
            Assert.IsTrue(a.Visited && a.Current);
            Assert.IsFalse(b.Visited || b.Current, "B is only seen through a door");
            Assert.AreEqual(0, a.ZoneIndex);
            Assert.AreEqual(1, b.ZoneIndex);
            // Bounds cover every drawn room on every storey (D is upstairs, same footprint as A).
            Assert.AreEqual(Rect.MinMaxRect(-2f, -2f, 8f, 2f), plan.Bounds);
            Assert.AreEqual("storey 1/3 y=0.0\nroom A zone=Z1 current\nroom B zone=Z2 seen", plan.Text);
        }

        [Test]
        public void SelectedStorey_OverridesThePlayersStorey_OutOfRangeFallsBack()
        {
            var all = new HashSet<string>(Rooms().Select(r => r.RoomId));
            Assert.AreEqual(1, FloorPlanModel.Build(Rooms(), Zones, all, null, "Room_D", 4.25f, -1, null).Storey);
            Assert.AreEqual(2, FloorPlanModel.Build(Rooms(), Zones, all, null, "Room_D", 4.25f, 2, null).Storey);
            Assert.AreEqual(1, FloorPlanModel.Build(Rooms(), Zones, all, null, "Room_D", 4.25f, 7, null).Storey);
            Assert.AreEqual(0, FloorPlanModel.StoreyAt(new[] { 0f, 4.2f }, -3f), "below every storey → lowest");
            Assert.AreEqual(1, FloorPlanModel.StoreyAt(new[] { 0f, 4.2f }, 3.8f), "within the tolerance");
            Assert.AreEqual(-1, FloorPlanModel.StoreyAt(new float[0], 0f));
        }

        [Test]
        public void Links_ConnectDrawnPartners_StubOtherwise()
        {
            var visited = new HashSet<string> { "Room_A", "Room_D" };
            var discovered = new HashSet<string> { "Room_B" };
            var doors = new List<FloorPlanModel.DoorInput>
            {
                // East door of A → west door of B (B drawn on this storey): a segment.
                new FloorPlanModel.DoorInput { Label = "A-1", RoomId = "Room_A", Position = new Vector3(2f, 1.1f, 0f), Outward = Vector3.right,
                    PartnerLabel = "B-1", PartnerRoomId = "Room_B", PartnerPosition = new Vector3(4f, 1.4f, 0f) },
                // North door of A → D (drawn, but upstairs): a stub named after the partner door.
                new FloorPlanModel.DoorInput { Label = "A-2", RoomId = "Room_A", Position = new Vector3(0f, 1.1f, 2f), Outward = Vector3.forward,
                    PartnerLabel = "D-1", PartnerRoomId = "Room_D", PartnerPosition = new Vector3(0f, 5.3f, 2f) },
                // Ceiling hatch of A → C (never seen): a diagonal stub with "?".
                new FloorPlanModel.DoorInput { Label = "A-3", RoomId = "Room_A", Position = new Vector3(1f, 3.6f, 1f), Outward = Vector3.up,
                    PartnerLabel = "C-1", PartnerRoomId = "Room_C", PartnerPosition = new Vector3(0f, 1.1f, 6f) },
                // Not linked: skipped.
                new FloorPlanModel.DoorInput { Label = "A-4", RoomId = "Room_A", Position = Vector3.zero, Outward = Vector3.left },
            };
            FloorPlanModel.Plan plan = FloorPlanModel.Build(Rooms(), Zones, visited, discovered, "Room_A", 0f, -1, doors);
            Assert.AreEqual(3, plan.Links.Count);
            FloorPlanModel.MapLink toB = plan.Links[0], toD = plan.Links[1], up = plan.Links[2];
            Assert.IsFalse(toB.Stub);
            Assert.AreEqual(new Vector2(2f, 0f), toB.A);
            Assert.AreEqual(new Vector2(4f, 0f), toB.B);
            Assert.IsTrue(toD.Stub);
            Assert.AreEqual("D-1", toD.To);
            Assert.AreEqual(new Vector2(0f, -2f), toD.A, "north is up: world z 2 → map y −2");
            Assert.That(Vector2.Distance(new Vector2(0f, -3.6f), toD.B), Is.LessThan(1e-4f), "stub runs north (map −y), 1.6 m");
            Assert.IsTrue(up.Stub);
            Assert.AreEqual("?", up.To);
            Assert.Greater(up.B.x, up.A.x);
            Assert.Less(up.B.y, up.A.y);
            StringAssert.EndsWith("link A-1 -> B-1\nlink A-2 -> D-1\nlink A-3 -> ?", plan.Text);

            // On another storey the current room is not shown, so neither are its links.
            Assert.IsEmpty(FloorPlanModel.Build(Rooms(), Zones, visited, discovered, "Room_A", 0f, 1, doors).Links);
        }

        [Test]
        public void ScaleSandbox_DoorLabelsAreUnique()
        {
            LevelLayout level = LevelLayout.FromJson(File.ReadAllText(LevelSceneGenerator.LevelsFolder + "/Sandbox_Scale_01.json"));
            Dictionary<string, string> names = DoorLabels.DisplayNames(level);
            Assert.AreEqual(60, level.rooms.Count);
            Assert.AreEqual(level.rooms.Sum(r => r.doors.Count), names.Count);
            Assert.AreEqual(names.Count, names.Values.Distinct().Count());
            Assert.Greater(names.Count, 170);
        }

        [Test]
        public void EveryZoneAndRoomNameKeyInLevelData_IsInTheStringTable_InBothLanguages()
        {
            int keys = 0;
            foreach (string path in Directory.GetFiles(LevelSceneGenerator.LevelsFolder, "*.json"))
            {
                LevelLayout level = LevelLayout.FromJson(File.ReadAllText(path));
                var used = level.rooms.Select(r => r.nameKey).Concat(level.zones.Select(z => z.nameKey)).Where(k => !string.IsNullOrEmpty(k));
                foreach (string key in used)
                {
                    keys++;
                    Assert.IsTrue(UiText.Has(key), $"{level.levelId}: {key}");
                    Assert.AreNotEqual(UiText.Get(UiLanguage.English, key), UiText.Get(UiLanguage.Chinese, key), key);
                }
            }
            Assert.Greater(keys, 20, "both sandboxes name their zones and some rooms");
        }

        [Test]
        public void LevelNames_UseNameKeys_ElseShortIds()
        {
            LevelLayout level = LevelLayout.FromJson(File.ReadAllText(LevelSceneGenerator.LevelsFolder + "/Sandbox_Zones_01.json"));
            var names = new LevelNames(level);
            CollectionAssert.AreEqual(new[] { "Z1", "Z2", "Z3" }, names.Zones);
            Assert.AreEqual("Z2", names.ZoneOf("Room_LAB"));
            Assert.AreEqual(UiText.Get("room.sandbox.lab"), names.RoomName("Room_LAB"));
            Assert.AreEqual("GATE", names.RoomName("Room_GATE"));
            Assert.AreEqual(UiText.Get("zone.sandbox.z3"), names.ZoneName("Z3"));
            Assert.AreEqual("Z9", names.ZoneName("Z9"));
            Assert.AreEqual("Laboratory", UiText.Get(UiLanguage.English, "room.sandbox.lab"));
            Assert.AreEqual("实验室", UiText.Get(UiLanguage.Chinese, "room.sandbox.lab"));
            Assert.AreEqual("401", LevelNames.ShortRoomId("Room_401"));
        }

        [Test]
        public void LevelNames_FallBackToTheLevelAndZoneKey()
        {
            LevelLayout level = LevelLayout.FromJson(File.ReadAllText(LevelSceneGenerator.LevelsFolder + "/Level_C5_Monument.json"));
            Assert.IsTrue(level.zones.TrueForAll(z => string.IsNullOrEmpty(z.nameKey)), "its JSON names no zone");
            var names = new LevelNames(level);
            foreach (string zone in names.Zones)
            {
                Assert.IsTrue(UiText.Has($"zone.Level_C5_Monument.{zone}"), zone);
                Assert.AreEqual(UiText.Get($"zone.Level_C5_Monument.{zone}"), names.ZoneName(zone));
            }
            Assert.AreEqual("中央星穹大厅", UiText.Get(UiLanguage.Chinese, "zone.Level_C5_Monument.H"));
            level.levelId = "Level_Without_Keys";
            Assert.AreEqual("H", new LevelNames(level).ZoneName("H"));
        }

        [Test]
        public void ProgressLamps_AreValidated()
        {
            LevelLayout zoned = LevelLayout.FromJson(File.ReadAllText(LevelSceneGenerator.LevelsFolder + "/Sandbox_Zones_01.json"));
            Assert.AreEqual(1, zoned.progressLamps.Count);
            Assert.AreEqual(WallSide.East, zoned.progressLamps[0].Side);

            Assert.IsEmpty(ZoneTestLevels.Level().progressLamps, "default: none");
            Expect(l => l.progressLamps.Add(new ProgressLampLayout { roomId = "Room_A1", face = "North", center = new Vector3(0f, 3f, 0f) }), null);
            Expect(l => l.progressLamps.Add(new ProgressLampLayout { roomId = "Room_X", face = "North" }), "unknown room");
            Expect(l => l.progressLamps.Add(new ProgressLampLayout { roomId = "Room_A1", face = "Ceiling", center = Vector3.up }), "face");
            Expect(l => l.progressLamps.Add(new ProgressLampLayout { roomId = "Room_A1", face = "North", center = new Vector3(5f, 1f, 0f) }), "outside");
            Expect(l =>
            {
                l.zones.Clear();
                l.cuts[0].zone = null;
                l.connections.RemoveAll(c => c.a.EndsWith("_F", StringComparison.Ordinal)); // level-wide fold cap 1
                l.progressLamps.Add(new ProgressLampLayout { roomId = "Room_A1", face = "North", center = Vector3.up });
            }, "need zones");
        }

        [Test]
        public void ProgressLamps_OptionalZoneList_IsValidated()
        {
            ProgressLampLayout Lamp(params string[] zones) => new ProgressLampLayout
                { roomId = "Room_A1", face = "North", center = Vector3.up, zones = new List<string>(zones) };
            Expect(l => l.progressLamps.Add(Lamp()), null);
            Expect(l => l.progressLamps.Add(Lamp("B")), null);
            Expect(l => l.progressLamps.Add(Lamp("B", "A")), null);
            Expect(l => { l.progressLamps.Add(Lamp()); l.progressLamps.Add(Lamp("Q")); },
                $"Level '{ZoneTestLevels.LevelId}': progress lamp 1 (room 'Room_A1') names unknown zone 'Q'");
            Expect(l => l.progressLamps.Add(Lamp("A", "A")), "progress lamp 0 (room 'Room_A1') lists zone 'A' twice");

            LevelLayout json = LevelLayout.FromJson(File.ReadAllText(LevelSceneGenerator.LevelsFolder + "/Sandbox_Zones_01.json"));
            Assert.IsEmpty(json.progressLamps[0].zones, "absent key = every zone");
            LevelLayout school = LevelLayout.FromJson(File.ReadAllText(LevelSceneGenerator.LevelsFolder + "/Level_C4_School.json"));
            Assert.IsTrue(school.progressLamps.Count > 0);
            foreach (ProgressLampLayout lamp in school.progressLamps)
                CollectionAssert.AreEqual(new[] { "A", "B", "E", "C", "L" }, lamp.zones, "the shaft (D) never gets light");
        }

        [Test]
        public void ZoneProgress_CreditsEveryRoomAlongASegment()
        {
            // Three stacked rooms (y 0-4 = R1 / zone Z1, 4-8 = R2 / Z2, 8-12 = R3 / Z3) and one off to the side (R4 / Z4).
            string RoomAt(Vector3 p) => Mathf.Abs(p.x) > 2f ? (p.x > 6f && p.x < 10f ? "R4" : null)
                : p.y < 0f ? null : p.y < 4f ? "R1" : p.y < 8f ? "R2" : p.y < 12f ? "R3" : null;
            string ZoneOf(string room) => room == null ? null : "Z" + room.Substring(1);
            var zones = new HashSet<string>();
            // A segment starting high in R3 that runs down through grilles to R1's floor: one segment, three rooms.
            ZoneProgress.AddZonesAlong(new BeamSegment { From = new Vector3(0f, 11f, 0f), To = new Vector3(0.5f, 0.1f, 0.5f), RoomId = "R3" },
                RoomAt, ZoneOf, zones);
            CollectionAssert.AreEquivalent(new[] { "Z1", "Z2", "Z3" }, zones);

            // A room crossed for just over one sample step is still credited; the origin room always counts.
            zones.Clear();
            ZoneProgress.AddZonesAlong(new BeamSegment { From = new Vector3(5.9f, 4f, 0f), To = new Vector3(6.3f, 4f, 0f), RoomId = "R2" },
                RoomAt, ZoneOf, zones);
            CollectionAssert.AreEquivalent(new[] { "Z2", "Z4" }, zones);

            // Outside every room / zero-length segments add only the origin room's zone.
            zones.Clear();
            ZoneProgress.AddZonesAlong(new BeamSegment { From = new Vector3(20f, 1f, 0f), To = new Vector3(20f, 1f, 0f), RoomId = null },
                RoomAt, ZoneOf, zones);
            Assert.IsEmpty(zones);
            Assert.LessOrEqual(ZoneProgress.SampleStep, 0.25f);
        }

        static void Expect(Action<LevelLayout> change, string message)
        {
            LevelLayout level = ZoneTestLevels.Level();
            change(level);
            if (message == null) { Assert.DoesNotThrow(level.Validate); return; }
            var e = Assert.Throws<FormatException>(level.Validate);
            StringAssert.Contains(message, e.Message);
        }
    }
}
