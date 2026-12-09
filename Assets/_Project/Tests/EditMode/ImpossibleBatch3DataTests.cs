using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Geometry of the batch-3 impossible-space sandboxes (Documentation/GDD/Impossible_Spaces_v0.1.md §8, sandboxes
    /// 08-13, written by Tools/LevelSolver/gen_impossible_batch3.py) and the two data fields they added: room
    /// <c>planOffset</c> (the scanner plan draws a room elsewhere, #8 / #12) and door <c>cutCover</c> (#11).
    /// </summary>
    public class ImpossibleBatch3DataTests
    {
        const string LevelsFolder = "Assets/_Project/Data/Levels/";
        const string TuningPath = "Assets/_Project/ScriptableObjects/SO_Player_Default.asset";

        static LevelLayout Load(string id) => LevelLayout.FromJson(File.ReadAllText(LevelsFolder + id + ".json"));
        static RoomLayout Room(LevelLayout level, string id) => level.rooms.Single(r => r.roomId == id);
        static DoorLayout Door(RoomLayout room, string id) => room.doors.Single(d => d.socketId == id);
        static PlayerTuning Tuning => AssetDatabase.LoadAssetAtPath<PlayerTuning>(TuningPath);

        static bool Joined(LevelLayout level, string a, string b) =>
            level.connections.Exists(c => (c.a == a && c.b == b) || (c.a == b && c.b == a));

        static float Top(FixtureLayout block) => block.center.y + block.size.y * 0.5f;

        // ------------------------------------------------------------------ #9 Between the Panels (08)

        [Test]
        public void BetweenThePanels_ThreeIdenticalRooms_DifferOnlyInTheirMoment()
        {
            LevelLayout level = Load("Sandbox_Impossible_08");
            RoomLayout[] p = { Room(level, "Room_P1"), Room(level, "Room_P2"), Room(level, "Room_P3") };
            for (int i = 0; i < 3; i++)
            {
                Assert.IsTrue(Joined(level, $"Socket_W_0{i + 1}", $"Socket_P{i + 1}_01"), $"panel {i + 1} opens into P{i + 1}");
                Assert.AreEqual(p[0].size, p[i].size, "same room");
                DoorLayout d = Door(p[i], $"Socket_P{i + 1}_01");
                Assert.AreEqual("South", d.wall);
                Assert.AreEqual(1.75f, d.offset, 1e-4f, "same door");
                Assert.AreEqual(1, p[i].fixtures.Count);
                Assert.AreEqual(p[0].fixtures[0].center, p[i].fixtures[0].center, "same desk");
                Assert.AreEqual(p[0].fixtures[0].size, p[i].fixtures[0].size);
            }
            Assert.AreEqual(1, p[0].doors.Count, "P1: empty");
            Assert.AreEqual(1, p[1].doors.Count);
            Assert.AreEqual(2, p[2].doors.Count, "P3: the hole");
            Assert.AreEqual(1.5f, Door(p[2], "Socket_P3_02").elevation, 1e-4f);
            Assert.Greater(Door(p[2], "Socket_P3_02").elevation, Tuning.jumpHeight, "the hole needs the box");

            ObjectLayout box = level.objects.Single();
            Assert.AreEqual("Room_P2", box.roomId, "only 'before' has the box");
            Assert.GreaterOrEqual(box.position.x + box.size * 0.5f, p[1].size.x * 0.5f - 0.3f, "against the side wall (§8.10)");
            DoorLayout p2 = Door(p[1], "Socket_P2_01");
            Assert.LessOrEqual(Mathf.Abs(box.position.x - p2.offset) + box.size * 0.5f, p2.width * 0.5f,
                "straight out of its door when pushed");
            // Panel 3 lines up with P3's exit: the box goes in and straight on to the hole.
            Assert.AreEqual(Door(p[2], "Socket_P3_01").offset, Door(p[2], "Socket_P3_02").offset, 1e-4f);
        }

        // ------------------------------------------------------------------ #10 Sun through the floor (09)

        [Test]
        public void SunThroughTheFloor_StackedRooms_LightOnlyHatches_FlowerOverTheRisingBeam()
        {
            LevelLayout level = Load("Sandbox_Impossible_09");
            RoomLayout a = Room(level, "Room_A"), b = Room(level, "Room_B");
            var lightOnly = LightOnlyHatch.Find(level).Select(f => f.door.socketId).ToList();
            CollectionAssert.IsSupersetOf(lightOnly, new[] { "Socket_A_F", "Socket_B_F" },
                "A sits on B, B on a crawlspace: nobody drops through either floor panel");

            Assert.IsEmpty(b.apertures, "the basement has no sky");
            Assert.IsEmpty(b.windows);
            Assert.AreEqual(Vector3.down, level.sun.direction.normalized);
            ApertureLayout sky = a.apertures.Single();
            DoorLayout af = Door(a, "Socket_A_F");
            Assert.AreEqual(af.offset, sky.offset, 1e-4f, "the skylight is right over A's floor panel");
            Assert.AreEqual(af.offsetZ, sky.elevation == 0f ? sky.offsetZ : sky.offsetZ, 1e-4f);

            DoorLayout bf = Door(b, "Socket_B_F");
            FixtureLayout flower = b.fixtures.Single(f => f.IsSensor);
            Assert.AreEqual(WallSide.Ceiling, flower.FaceSide, "the flower faces down");
            Assert.AreEqual(bf.offset, flower.center.x, 1e-4f, "right over B's floor panel");
            Assert.AreEqual(bf.offsetZ, flower.center.z, 1e-4f);
            CollectionAssert.AreEqual(new[] { "Socket_B_02" }, flower.powers);

            ObjectLayout box = level.objects.Single();
            Assert.AreEqual("Room_A", box.roomId);
            Assert.LessOrEqual(Mathf.Abs(box.position.x - sky.offset), box.size * 0.5f, "the box stands in the visible beam");
            Assert.Greater(Door(b, "Socket_B_W").elevation, Tuning.jumpHeight, "nobody walks into the wall panel");
        }

        // ------------------------------------------------------------------ #11 Next door all along (10)

        [Test]
        public void NextDoor_SAndDTouch_TheCutIsCoveredOnSOnly()
        {
            LevelLayout level = Load("Sandbox_Impossible_10");
            RoomLayout s = Room(level, "Room_S"), d = Room(level, "Room_D");
            ConnectionLayout pair = level.cuts.Single();
            CollectionAssert.AreEquivalent(new[] { "Socket_S_C", "Socket_D_C" }, new[] { pair.a, pair.b });
            Assert.IsTrue(Door(s, "Socket_S_C").cutCover);
            Assert.IsFalse(Door(d, "Socket_D_C").cutCover);

            string coverName = GreyboxRoomSolver.CutCoverName("Socket_S_C");
            BoxSpec cover = GreyboxRoomSolver.SolveBoxes(s).Single(x => x.Name == coverName);
            Assert.AreEqual(GreyboxPart.CutCover, cover.Part);
            Assert.IsTrue(cover.HasCollider, "the board stops the aim ray");
            Assert.Less(cover.Bounds.max.x, s.size.x * 0.5f, "standing inside S, in front of the wall");
            Assert.GreaterOrEqual(cover.Size.z, 2.2f + 0.2f, "wider than the opening");
            Assert.GreaterOrEqual(cover.Bounds.min.y, -1e-4f, "on the floor, not in it");
            Assert.GreaterOrEqual(cover.Bounds.max.y, 2.2f, "covers the opening's height");
            Assert.IsFalse(GreyboxRoomSolver.SolveBoxes(d).Any(x => x.Part == GreyboxPart.CutCover), "D's side is a plain panel");

            // The long way: four seamless doors; D's door lands on a dais the box cannot climb.
            FixtureLayout dais = d.fixtures.Single(f => f.id == "Dais_D");
            Assert.Greater(Top(dais), MovableBody.MaxStepOver);
            Assert.Less(Top(dais), Tuning.jumpHeight);
            Assert.AreEqual(4, level.connections.Count(c => c.a.StartsWith("Socket_R") || c.b.StartsWith("Socket_R")));
            Assert.Greater(Door(s, "Socket_S_02").elevation, Tuning.jumpHeight, "S's exit needs the box");
        }

        [Test]
        public void CutCover_OnlyOnOneSideOfACutPanel()
        {
            string Level(string coverA, string coverB, string kindA = "Cut") => @"{""levelId"":""T"",""rooms"":[
                {""roomId"":""Room_A"",""position"":{""x"":0,""y"":0,""z"":0},""size"":{""x"":8,""y"":4,""z"":8},""ceiling"":true,
                 ""doors"":[{""socketId"":""Socket_A_C"",""wall"":""East"",""kind"":""" + kindA + @""",""cutCover"":" + coverA + @"}]},
                {""roomId"":""Room_B"",""position"":{""x"":8.5,""y"":0,""z"":0},""size"":{""x"":8,""y"":4,""z"":8},""ceiling"":true,
                 ""doors"":[{""socketId"":""Socket_B_C"",""wall"":""West"",""kind"":""Cut"",""cutCover"":" + coverB + @"}]}],
                ""cuts"":[{""a"":""Socket_A_C"",""b"":""Socket_B_C""}]}";
            Assert.DoesNotThrow(() => LevelLayout.FromJson(Level("true", "false")));
            var both = Assert.Throws<FormatException>(() => LevelLayout.FromJson(Level("true", "true")));
            StringAssert.Contains("cutCover", both.Message);
            var fixedDoor = Assert.Throws<FormatException>(() => LevelLayout.FromJson(Level("true", "false", "Fixed")));
            StringAssert.Contains("cutCover", fixedDoor.Message);
        }

        // ------------------------------------------------------------------ #12 + #8 The Sixth Floor (11)

        static List<FloorPlanModel.RoomInput> PlanInputs(LevelLayout level) =>
            level.rooms.Select(r => FloorPlanModel.Relocate(new FloorPlanModel.RoomInput
            {
                RoomId = r.roomId, Label = LevelNames.ShortRoomId(r.roomId), ZoneId = level.ZoneOf(r.roomId),
                MinX = r.position.x - r.size.x * 0.5f, MaxX = r.position.x + r.size.x * 0.5f,
                MinZ = r.position.z - r.size.z * 0.5f, MaxZ = r.position.z + r.size.z * 0.5f,
                FloorY = r.position.y, Height = r.size.y
            }, r.planOffset)).ToList();

        [Test]
        public void SixthFloor_IsDrawnOver501_AndTheBlockCountsFiveStoreys()
        {
            LevelLayout level = Load("Sandbox_Impossible_11");
            RoomLayout r501 = Room(level, "Room_501"), r601 = Room(level, "Room_601");
            Assert.AreEqual(r501.size, r601.size, "the same classroom");
            Assert.Greater((r601.position - r501.position).magnitude, 40f, "really far away");
            Vector3 drawn = r601.position + r601.planOffset;
            Assert.AreEqual(r501.position + Vector3.up * 4f, drawn, "drawn one storey over 501");

            // The tower's top door is one storey over its 501 door: "the roof" is the sixth floor.
            RoomLayout tower = Room(level, "Room_ST");
            Assert.AreEqual(Door(tower, "Socket_ST_5").elevation + 4f, Door(tower, "Socket_ST_R").elevation, 1e-4f);
            Assert.IsTrue(Joined(level, "Socket_ST_R", "Socket_601_E"));
            Assert.AreEqual(Door(r501, "Socket_501_E").offset, Door(r601, "Socket_601_E").offset, 1e-4f);
            float roof = r501.position.y + r501.size.y + r501.wallThickness;
            Assert.GreaterOrEqual(tower.position.y + Door(tower, "Socket_ST_R").elevation, roof, "the door is above the roof");

            List<FloorPlanModel.RoomInput> rooms = PlanInputs(level);
            var all = new HashSet<string>(level.rooms.Select(r => r.roomId));
            FloorPlanModel.Plan plan = FloorPlanModel.Build(rooms, level.zones.Select(z => z.id).ToList(), all, all,
                "Room_601", r601.position.y + r601.planOffset.y, -1, null);
            Assert.AreEqual(6, plan.Storeys.Count);
            Assert.AreEqual(5, plan.BuildingStoreys, "from the yard the block has five storeys");
            Assert.AreEqual(5, plan.Storey, "you are on the sixth");
            StringAssert.StartsWith("storey 6/5", plan.Text);
            Rect over = plan.Rooms.Single(r => r.RoomId == "Room_601").Rect;
            Assert.AreEqual(FloorPlanModel.RectOf(rooms.Single(r => r.RoomId == "Room_501")), over, "right over 501");

            FloorPlanModel.Plan fifth = FloorPlanModel.Build(rooms, null, all, all, "Room_501", r501.position.y, -1, null);
            StringAssert.StartsWith("storey 5/5", fifth.Text);
        }

        [Test]
        public void SixthFloor_TheSetIsTheYardOneStoreyFurtherDown()
        {
            LevelLayout level = Load("Sandbox_Impossible_11");
            RoomLayout yard = Room(level, "Room_YARD"), set = Room(level, "Room_SETYARD");
            RoomLayout r501 = Room(level, "Room_501"), r601 = Room(level, "Room_601");
            Vector3 shift = set.position - yard.position;
            Assert.AreEqual(-r601.planOffset, shift, "the set sits where the yard is, seen from 601");
            Assert.AreEqual(-shift, set.planOffset, "drawn (if ever) where the yard is");
            Assert.AreEqual(yard.size, set.size);
            Assert.AreEqual(yard.fixtures.Count, set.fixtures.Count);
            for (int i = 0; i < yard.fixtures.Count; i++)
            {
                Assert.AreEqual(yard.fixtures[i].center, set.fixtures[i].center, yard.fixtures[i].id);
                Assert.AreEqual(yard.fixtures[i].size, set.fixtures[i].size, yard.fixtures[i].id);
            }
            float from501 = r501.position.y - yard.position.y, from601 = r601.position.y - set.position.y;
            Assert.AreEqual(from501 + 4f, from601, 1e-4f, "601's window looks one storey further down");
        }

        [Test]
        public void PlanOffset_IsZeroInEveryOtherLevel()
        {
            foreach (string path in Directory.GetFiles(LevelsFolder, "*.json"))
            {
                string id = Path.GetFileNameWithoutExtension(path);
                if (id == "Sandbox_Impossible_11" || id == "Level_C4_School" || id == "Level_C7_Opera") continue;   // C4: the sixth floor (§11); C7: LCORRX / box 13
                LevelLayout level = LevelLayout.FromJson(File.ReadAllText(path));
                foreach (RoomLayout room in level.rooms)
                    Assert.IsFalse(room.HasPlanOffset, $"{id}/{room.roomId}");
            }
        }

        /// <summary>§11 (user 2026-12-04): a relocated room adds its storey only once visited, so chapter 4's plan says
        /// "storey 6 / 5" in 601, never at the top of the stair before it.</summary>
        [Test]
        public void FloorPlan_RelocatedStorey_ShowsOnlyAfterTheVisit()
        {
            var fifth = new FloorPlanModel.RoomInput { RoomId = "Room_504", MinX = 21.5f, MaxX = 29.5f, MinZ = -4, MaxZ = 4, FloorY = 16f, Height = 4f };
            var ground = new FloorPlanModel.RoomInput { RoomId = "Room_101", MinX = 0, MaxX = 8, MinZ = -4, MaxZ = 4, FloorY = 0f, Height = 3.5f };
            FloorPlanModel.RoomInput sixth = FloorPlanModel.Relocate(
                new FloorPlanModel.RoomInput { RoomId = "Room_601", MinX = 1021.5f, MaxX = 1029.5f, MinZ = -4, MaxZ = 4, FloorY = 20.5f, Height = 3.5f },
                new Vector3(-1000f, 0f, 0f));
            var rooms = new[] { ground, fifth, sixth };
            var visited = new HashSet<string> { "Room_101", "Room_504" };
            FloorPlanModel.Plan before = FloorPlanModel.Build(rooms, new string[0], visited, null, "Room_504", 16f, -1, new FloorPlanModel.DoorInput[0]);
            Assert.AreEqual(2, before.Storeys.Count, "601 not visited: no sixth storey yet");
            StringAssert.StartsWith("storey 2/2", before.Text);
            visited.Add("Room_601");
            FloorPlanModel.Plan after = FloorPlanModel.Build(rooms, new string[0], visited, null, "Room_601", 20.5f, -1, new FloorPlanModel.DoorInput[0]);
            Assert.AreEqual(3, after.Storeys.Count);
            StringAssert.StartsWith("storey 3/2", after.Text, "in 601: one storey more than the building has");
        }

        [Test]
        public void FloorPlan_Relocate_MovesOnlyTheDrawing_AndLeavesTheBuildingCount()
        {
            var room = new FloorPlanModel.RoomInput { RoomId = "Room_A", MinX = 0, MaxX = 4, MinZ = 0, MaxZ = 4, FloorY = 0, Height = 3.5f };
            FloorPlanModel.RoomInput same = FloorPlanModel.Relocate(room, Vector3.zero);
            Assert.IsFalse(same.Relocated, "zero offset = drawn where it is");
            Assert.AreEqual(room.MinX, same.MinX);

            FloorPlanModel.RoomInput moved = FloorPlanModel.Relocate(room, new Vector3(-10f, 8f, 2f));
            Assert.IsTrue(moved.Relocated);
            Assert.AreEqual(-10f, moved.MinX); Assert.AreEqual(-6f, moved.MaxX);
            Assert.AreEqual(2f, moved.MinZ); Assert.AreEqual(6f, moved.MaxZ);
            Assert.AreEqual(8f, moved.FloorY);
            Assert.AreEqual(3.5f, moved.Height);

            var lower = new FloorPlanModel.RoomInput { RoomId = "Room_B", FloorY = 4f, Height = 3.5f, MaxX = 1, MaxZ = 1 };
            Assert.AreEqual(2, FloorPlanModel.BuildingStoreyCount(new[] { room, lower }), "nothing relocated: every storey");
            Assert.AreEqual(2, FloorPlanModel.BuildingStoreyCount(new[] { room, lower, moved }), "the relocated room's storey is not counted");
            Assert.AreEqual(1, FloorPlanModel.BuildingStoreyCount(new[] { moved }), "all relocated: count them");
        }

        // ------------------------------------------------------------------ #13 Every door faces north (12)

        [Test]
        public void EveryDoorNorth_FourHallDoors_FourYardDoors_LanesHoldTheBox()
        {
            LevelLayout level = Load("Sandbox_Impossible_12");
            RoomLayout x = Room(level, "Room_X"), y = Room(level, "Room_Y");
            string[] walls = { "North", "East", "South", "West" };
            string[] hall = { "Socket_X_N", "Socket_X_E", "Socket_X_S", "Socket_X_W" };
            float lastOffset = float.NegativeInfinity;
            for (int i = 0; i < 4; i++)
            {
                Assert.AreEqual(walls[i], Door(x, hall[i]).wall);
                DoorLayout yard = Door(y, $"Socket_Y_{i + 1}");
                Assert.AreEqual("South", yard.wall, "every yard door faces north into the yard");
                Assert.Greater(yard.offset, lastOffset, "side by side, west to east");
                lastOffset = yard.offset;
                Assert.IsTrue(Joined(level, hall[i], yard.socketId), $"{hall[i]} comes out of yard door {i + 1}");
            }

            var curbs = y.fixtures.Where(f => f.IsBlock).ToList();
            Assert.AreEqual(3, curbs.Count, "four lanes");
            foreach (FixtureLayout curb in curbs)
            {
                Assert.Greater(Top(curb), MovableBody.MaxStepOver, "the box stays in its lane");
                Assert.Less(Top(curb), Tuning.jumpHeight, "the player hops it");
            }
            FixtureLayout tray = y.fixtures.Single(f => f.IsTray);
            Assert.AreEqual(Door(y, "Socket_Y_2").offset, tray.center.x, 1e-4f, "the plate is at the end of lane 2");
            Assert.AreEqual(Door(y, "Socket_Y_4").offset, level.objects.Single().position.x, 1e-4f, "the box starts in lane 4");
        }

        // ------------------------------------------------------------------ #14 The sideways chute (13)

        [Test]
        public void SidewaysChute_TheBoxFallsAcrossTheCurbLine()
        {
            LevelLayout level = Load("Sandbox_Impossible_13");
            RoomLayout a = Room(level, "Room_A"), b = Room(level, "Room_B");
            Assert.AreEqual(Vector3.left, b.gravity, "B lies on its side: its floor is its west end");
            DoorLayout high = Door(b, "Socket_B_1"), low = Door(b, "Socket_B_2");
            Assert.AreEqual(Vector3.right, high.LocalUp);
            Assert.AreEqual(Vector3.right, low.LocalUp, "both doors are upright in B");
            float floorX = -b.size.x * 0.5f;
            float highSill = high.offset - high.height * 0.5f, lowSill = low.offset - low.height * 0.5f;
            Assert.AreEqual(floorX, lowSill, 1e-3f, "B's low door is on its floor");
            Assert.Greater(highSill - floorX, 10f, "the high door is a long fall 'up' B");
            Assert.AreEqual(high.elevation, low.elevation, 1e-4f, "same band: the box falls straight from one to the other");

            FixtureLayout curb = a.fixtures.Single();
            Assert.Greater(Top(curb), MovableBody.MaxStepOver);
            Assert.Less(Top(curb), Tuning.jumpHeight);
            Assert.Less(Door(a, "Socket_A_W").offset, curb.center.x);
            Assert.Greater(Door(a, "Socket_A_N").offset, curb.center.x, "the fall crosses the curb's line");
            WindowLayout glass = a.windows.Single();
            Assert.Less(glass.offset - glass.width * 0.5f, curb.center.x);
            Assert.Greater(glass.offset + glass.width * 0.5f, curb.center.x, "seen through A's window");
            Assert.IsTrue(Joined(level, "Socket_A_N", "Socket_B_1") && Joined(level, "Socket_A_W", "Socket_B_2"));
        }
    }
}
