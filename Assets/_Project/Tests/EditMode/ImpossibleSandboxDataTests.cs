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
        static readonly string[] Levels = { "Sandbox_Impossible_01", "Sandbox_Impossible_02", "Sandbox_Impossible_03", "Sandbox_Impossible_04", "Sandbox_Impossible_05" };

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

        [Test]
        public void HideFixedDoorLinks_DefaultsOff_ForEveryOtherLevel()
        {
            foreach (string path in Directory.GetFiles(LevelsFolder, "*.json"))
            {
                string id = Path.GetFileNameWithoutExtension(path);
                if (id.StartsWith("Sandbox_Impossible_")) continue;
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
