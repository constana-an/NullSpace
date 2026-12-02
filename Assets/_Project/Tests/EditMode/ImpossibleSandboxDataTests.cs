using System.IO;
using NullSpace.EditorTools;
using NullSpace.Player;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Data checks for the impossible-space sandboxes (Documentation/GDD/Impossible_Spaces_v0.1.md): they parse, get
    /// see-through films, stay inside the fall-out radius, and the Penrose drops really are too high to climb.
    /// </summary>
    public class ImpossibleSandboxDataTests
    {
        const string LevelsFolder = "Assets/_Project/Data/Levels/";
        const string TuningPath = "Assets/_Project/ScriptableObjects/SO_Player_Default.asset";
        static readonly string[] Levels = { "Sandbox_Impossible_01", "Sandbox_Impossible_02", "Sandbox_Impossible_03" };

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
    }
}
