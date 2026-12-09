using System.Collections.Generic;
using System.IO;
using NullSpace.EditorTools;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Data checks for the impossible-space sandboxes (Documentation/GDD/Impossible_Spaces_v0.1.md): they parse, get
    /// see-through films, stay inside the fall-out radius, and the Penrose drops really are too high to climb. Also the
    /// two shared pieces the moments needed: fixed-door nameplates without a link line (Q5) and the stuck check's
    /// self-joined wall doors (Issue #83).
    /// </summary>
    public class ImpossibleSandboxDataTests
    {
        const string LevelsFolder = "Assets/_Project/Data/Levels/";
        const string TuningPath = "Assets/_Project/ScriptableObjects/SO_Player_Default.asset";
        static readonly string[] Levels = { "Sandbox_Impossible_01", "Sandbox_Impossible_02", "Sandbox_Impossible_03", "Sandbox_Impossible_04", "Sandbox_Impossible_05", "Sandbox_Impossible_06", "Sandbox_Impossible_07",
            "Sandbox_Impossible_08", "Sandbox_Impossible_09", "Sandbox_Impossible_10", "Sandbox_Impossible_11",
            "Sandbox_Impossible_12", "Sandbox_Impossible_13" };

        static LevelLayout Load(string id) => LevelLayout.FromJson(File.ReadAllText(LevelsFolder + id + ".json"));

        [Test]
        public void EverySandboxParses_AndIsOptedIntoGreyboxThroughView([ValueSource(nameof(Levels))] string id)
        {
            LevelLayout level = Load(id);
            Assert.AreEqual(id, level.levelId);
            Assert.IsTrue(level.HasGoal, "each moment is a puzzle with an EXIT");
            Assert.IsTrue(StandingDoorThroughView.IsOptedIn(id), $"{id} listed in {StandingDoorThroughView.OptInPath}");
        }

        [Test]
        public void OtherLevelsAreNotOptedIn()
        {
            Assert.IsFalse(StandingDoorThroughView.IsOptedIn("Level_05_Recursion"), "05 keeps its recursive shaft film");
            Assert.IsFalse(StandingDoorThroughView.IsOptedIn("Sandbox_SnowInn_TwoFace_01"));
            Assert.IsFalse(StandingDoorThroughView.IsOptedIn(null));
        }

        /// <summary>PlayerRespawn treats > respawnDistance from the spawn as falling out (the first hall at x = 100 did).</summary>
        [Test]
        public void EveryRoomIsInsideTheFallOutRadius([ValueSource(nameof(Levels))] string id)
        {
            var tuning = AssetDatabase.LoadAssetAtPath<PlayerTuning>(TuningPath);
            LevelLayout level = Load(id);
            if (level.HasZones) Assert.Pass($"{id} has zones: CheckpointDirector measures falling out against the level's box");
            Vector3 spawn = level.playerSpawn.position;
            foreach (RoomLayout room in level.rooms)
            {
                var box = new Bounds(room.CellCenter, room.size);
                float far = 0f;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = new Vector3((i & 1) == 0 ? box.min.x : box.max.x, (i & 2) == 0 ? box.min.y : box.max.y,
                        (i & 4) == 0 ? box.min.z : box.max.z);
                    far = Mathf.Max(far, Vector3.Distance(spawn, c));
                }
                Assert.Less(far, tuning.respawnDistance, $"{id}/{room.roomId}: farthest corner {far:0.0} m from the spawn");
            }
        }

        [Test]
        public void PenroseDropsAreTooHighToClimb()
        {
            var tuning = AssetDatabase.LoadAssetAtPath<PlayerTuning>(TuningPath);
            float reach = tuning.jumpHeight + tuning.stepHeight; // 1.2 m drops were climbed in the robot test
            RoomLayout corridor = Load("Sandbox_Impossible_02").rooms.Find(r => r.roomId == "Room_S");
            float previous = 0f;
            foreach (string ledge in new[] { "Ledge_1", "Ledge_2", "Ledge_3" })
            {
                FixtureLayout f = corridor.fixtures.Find(x => x.id == ledge);
                float top = f.center.y + f.size.y * 0.5f;
                Assert.Greater(top - previous, reach, $"{ledge} rises {top - previous:0.00} m");
                previous = top;
            }
            DoorLayout top4 = corridor.doors.Find(d => d.socketId == "Socket_S_02");
            Assert.LessOrEqual(top4.elevation - previous, tuning.stepHeight, "the loop lands on the top ledge (a step)");
        }

        [Test]
        public void SidewaysRoomDoorIsUprightInItsOwnGravity()
        {
            LevelLayout level = Load("Sandbox_Impossible_03");
            RoomLayout b = level.rooms.Find(r => r.roomId == "Room_B");
            DoorLayout door = b.doors.Find(d => d.socketId == "Socket_B_01");
            Assert.AreEqual(Vector3.left, b.GravityAxisDirection, "B lies on its side");
            Assert.AreEqual(-b.GravityAxisDirection, door.LocalUp, "door up = −gravity: the A ↔ B crossing is compatible");
        }
        [Test]
        public void ThreeCorners_EastEndOpensIntoWest_AndTheLandingStopsOnlyTheBox()
        {
            var tuning = AssetDatabase.LoadAssetAtPath<PlayerTuning>(TuningPath);
            LevelLayout level = Load("Sandbox_Impossible_04");
            Assert.IsTrue(level.connections.Exists(c => (c.a == "Socket_E_02" && c.b == "Socket_W_02") || (c.a == "Socket_W_02" && c.b == "Socket_E_02")),
                "E's south end is joined to W's south end: the ring skips S");
            Assert.IsEmpty(level.rooms.Find(r => r.roomId == "Room_S").doors, "S is only ever seen through the yard");

            RoomLayout e = level.rooms.Find(r => r.roomId == "Room_E");
            FixtureLayout landing = e.fixtures.Find(f => f.id == "Landing_E");
            float top = landing.center.y + landing.size.y * 0.5f;
            Assert.Greater(top, MovableBody.MaxStepOver, "a box cannot be pushed up the landing");
            Assert.Greater(top, tuning.stepHeight, "the player has to jump it (it reads as a step up, not a slope)");
            Assert.Less(top, tuning.jumpHeight, "but can jump it: no trap in E");
            DoorLayout door = e.doors.Find(d => d.socketId == "Socket_E_01");
            Assert.LessOrEqual(door.elevation - top, tuning.stepHeight, "the N door lands on the landing (a step)");
        }

        [Test]
        public void WayBack_TwinHasASecondOpening_HomeHasOne()
        {
            LevelLayout level = Load("Sandbox_Impossible_05");
            RoomLayout c = level.rooms.Find(r => r.roomId == "Room_C"), k = level.rooms.Find(r => r.roomId == "Room_K");
            Assert.AreEqual(1, c.fixtures.FindAll(f => f.id.StartsWith("C_Top_")).Count, "C's partition: the gate only");
            Assert.AreEqual(2, k.fixtures.FindAll(f => f.id.StartsWith("K_Top_")).Count, "K's partition: the gate and a plain gap");
            Assert.AreEqual(c.standingDoors[0].center, k.standingDoors[0].center, "the gates sit at the same place in both corridors");
            Assert.AreEqual(c.size, k.size, "twins");

            // Box version (§6.1): the box starts in K's far half, the exit is high on C's south wall, in line with the gate.
            ObjectLayout box = level.objects.Find(o => o.id == "Box_K");
            Assert.AreEqual("Room_K", box.roomId);
            Assert.Greater(box.position.z, c.standingDoors[0].center.z, "behind K's partition");
            DoorLayout exit = c.doors.Find(d => d.socketId == "Socket_C_03");
            Assert.AreEqual("South", exit.wall);
            Assert.AreEqual(1.5f, exit.elevation, 1e-4f, "needs the box");
            Assert.AreEqual(c.standingDoors[0].center.x, exit.offset, 1e-4f, "a box out of the gate rolls straight to it");
        }

        /// <summary>#18 (§9.2): the hall's pillar opens onto the yard's gate; the box can leave the hall only that way.</summary>
        [Test]
        public void EachInsideTheOther_PillarOpensOntoTheYard_AndOnlyTheBoxNeedsIt()
        {
            var tuning = AssetDatabase.LoadAssetAtPath<PlayerTuning>(TuningPath);
            LevelLayout level = Load("Sandbox_Impossible_06");
            RoomLayout yard = level.rooms.Find(r => r.roomId == "Room_Y"), hall = level.rooms.Find(r => r.roomId == "Room_HALL");
            Assert.IsTrue(level.connections.Exists(c => (c.a == "Socket_HALL_03" && c.b == "Socket_Y_05") || (c.a == "Socket_Y_05" && c.b == "Socket_HALL_03")),
                "the pillar's front face is the yard gate's front face");
            Assert.AreEqual("PILLAR", hall.standingDoors[0].id);

            // The hall's south door (the shed's front) lands on a dais: the player steps down, the box cannot go up.
            FixtureLayout dais = hall.fixtures.Find(f => f.id == "Dais_S");
            float top = dais.center.y + dais.size.y * 0.5f;
            Assert.Greater(top, MovableBody.MaxStepOver, "a box cannot be pushed up the dais");
            Assert.Less(top, tuning.jumpHeight, "the player can jump it");
            Assert.LessOrEqual(hall.doors.Find(d => d.socketId == "Socket_HALL_01").elevation - top, tuning.stepHeight);

            // The EXIT is on a pedestal too high to climb without the box (1.0 m box + a 0.5 m step is fine).
            FixtureLayout pedestal = yard.fixtures.Find(f => f.id == "Pedestal");
            float high = pedestal.center.y + pedestal.size.y * 0.5f;
            Assert.Greater(high, tuning.jumpHeight + tuning.stepHeight, "pedestal out of reach from the ground");
            Assert.AreEqual("Room_Y", level.goal.roomId);
            Assert.AreEqual(high, level.goal.center.y, 1e-4f, "EXIT on top of the pedestal");

            // The box starts in the hall's south half, lined up with the pillar door.
            ObjectLayout box = level.objects.Find(o => o.id == "Box_HALL");
            Assert.AreEqual("Room_HALL", box.roomId);
            Assert.AreEqual(hall.standingDoors[0].center.z, box.position.z, 1e-4f);
            Assert.Less(box.position.x, hall.standingDoors[0].center.x, "west of the pillar's front face (it faces west)");
        }

        /// <summary>
        /// #17 (§9.1): L and R look the same from their doors (R is L turned 180°), but the sun is the world's: in L the
        /// shaft leans away from the door, in R it leans back toward it, onto R's sensor (the only one it can ever reach).
        /// </summary>
        [Test]
        public void SunDisagrees_TwinRoomsMirrorEachOtherByTheDoor_AndOnlyRsSensorIsInTheSun()
        {
            LevelLayout level = Load("Sandbox_Impossible_07");
            Vector3 sun = level.sun.direction.normalized;
            RoomLayout l = level.rooms.Find(r => r.roomId == "Room_L"), rr = level.rooms.Find(r => r.roomId == "Room_R");
            Assert.AreEqual(l.size, rr.size, "twins");

            // In each room, "forward" = into the room from its entry door; R's layout is L's turned 180° about Y.
            Vector3 fwdL = Vector3.forward, fwdR = Vector3.back; // entry on the south / north wall, walking in
            Assert.AreEqual("South", l.doors.Find(d => d.socketId == "Socket_L_01").wall);
            Assert.AreEqual("North", rr.doors.Find(d => d.socketId == "Socket_R_01").wall);
            float PerceivedZ(Vector3 local, Vector3 fwd) => Vector3.Dot(local, fwd);
            Assert.AreEqual(PerceivedZ(new Vector3(0, 0, l.apertures[0].offsetZ), fwdL), PerceivedZ(new Vector3(0, 0, rr.apertures[0].offsetZ), fwdR), 1e-4f, "skylights in the same place");
            Assert.AreEqual(PerceivedZ(l.fixtures[0].center, fwdL), PerceivedZ(rr.fixtures[0].center, fwdR), 1e-4f, "sensors in the same place");
            Assert.Greater(Vector3.Dot(sun, fwdL), 0.3f, "in L the shaft leans away from the door");
            Assert.Less(Vector3.Dot(sun, fwdR), -0.3f, "in R the shaft leans back toward the door");

            // Where each shaft's centre ray meets the floor (ceiling plane at size.y + t/2).
            foreach (RoomLayout room in new[] { l, rr })
            {
                float drop = room.size.y + room.wallThickness * 0.5f;
                Vector3 hit = new Vector3(room.apertures[0].offset, 0f, room.apertures[0].offsetZ) + sun / -sun.y * drop;
                float miss = Vector3.Distance(new Vector3(hit.x, 0f, hit.z), room.fixtures[0].center);
                if (room == rr) Assert.Less(miss, FixtureLayout.SensorDiameter * 0.5f, "R's shaft lands on R's sensor");
                else Assert.Greater(miss, 3f, "L's shaft lands nowhere near L's sensor");
            }
        }

        [Test]
        public void HideFixedDoorLinks_CoversFixedWallAndStandingDoorFaces_Only()
        {
            LevelLayout shed = Load("Sandbox_Impossible_01");
            Assert.IsTrue(shed.hideFixedDoorLinks);
            var hidden = DoorNameplate.HiddenLinkSockets(shed);
            CollectionAssert.IsSubsetOf(new[] { "Socket_Y_01", "Socket_Y_02", "Socket_Y_03", "Socket_Y_04", "Socket_HALL_01" }, hidden);

            var level = LevelLayout.FromJson(@"{""levelId"":""T"",""hideFixedDoorLinks"":true,""rooms"":[{""roomId"":""Room_A"",
                ""size"":{""x"":6,""y"":4,""z"":6},""doors"":[{""socketId"":""Socket_A_01"",""wall"":""North""},
                {""socketId"":""Socket_A_02"",""wall"":""South"",""kind"":""Reconfigurable""}]}]}");
            hidden = DoorNameplate.HiddenLinkSockets(level);
            CollectionAssert.Contains(hidden, "Socket_A_01");
            CollectionAssert.DoesNotContain(hidden, "Socket_A_02", "red doors keep their link line");
        }

        static readonly string[] ImpossibleLevels =
            { "Level_C1M_02_ShedHall", "Level_C1M_07_WayBack", "Level_C1M_09_Penrose", "Level_C1M_C2_ThreeCorners" };

        [Test]
        public void HideFixedDoorLinks_OnForTheChapterOneImpossibleLevels()
        {
            foreach (string id in ImpossibleLevels)
                Assert.IsTrue(LevelLayout.FromJson(File.ReadAllText(Path.Combine(LevelsFolder, id + ".json"))).hideFixedDoorLinks,
                    id + ": the scanner must not give the trick away");
        }

        [Test]
        public void HideFixedDoorLinks_DefaultsOff_ForEveryOtherLevel()
        {
            foreach (string path in Directory.GetFiles(LevelsFolder, "*.json"))
            {
                string id = Path.GetFileNameWithoutExtension(path);
                if (id.StartsWith("Sandbox_Impossible_") || System.Array.IndexOf(ImpossibleLevels, id) >= 0) continue; // the impossible-space levels of chapter 1 (2026-12-04)
                if (id == "Sandbox_Opera_Slice_01" || id == "Level_C7_Opera") continue; // ch7 concept v0.2 §4.3: the second-lap corridor (LCORRX) must not be named on a plate
                LevelLayout level = LevelLayout.FromJson(File.ReadAllText(path));
                Assert.IsFalse(level.hideFixedDoorLinks, id);
                Assert.IsEmpty(DoorNameplate.HiddenLinkSockets(level), id);
            }
        }

        [Test]
        public void SelfLoopStand_LowDoorJoinedToHighDoorLiftsTheStand()
        {
            // Penrose: floor door (0) ↔ top door (4.65), both directions.
            var penrose = new List<(float, float)> { (0f, 4.65f), (4.65f, 0f) };
            Assert.AreEqual(4.65f, StuckDetector.SelfLoopStand(0f, penrose), 1e-4f);
            Assert.LessOrEqual(4.65f, StuckDetector.SelfLoopStand(0f, penrose) + StuckDetector.WallReach, "the exit at 4.65 is in reach");
        }

        [Test]
        public void SelfLoopStand_OutOfReachOrNoPairs_KeepsTheStand()
        {
            Assert.AreEqual(0f, StuckDetector.SelfLoopStand(0f, null));
            Assert.AreEqual(0f, StuckDetector.SelfLoopStand(0f, new List<(float, float)>()));
            Assert.AreEqual(0f, StuckDetector.SelfLoopStand(0f, new List<(float, float)> { (2f, 6f) }), "entry sill out of reach");
            Assert.AreEqual(1f, StuckDetector.SelfLoopStand(1f, new List<(float, float)> { (0f, 0.5f) }), "never lowers");
        }

        [Test]
        public void SelfLoopStand_Chains()
        {
            var chain = new List<(float, float)> { (0f, 3f), (4f, 7f), (8f, 11f) };
            Assert.AreEqual(11f, StuckDetector.SelfLoopStand(0f, chain), 1e-4f);
        }
    }
}
