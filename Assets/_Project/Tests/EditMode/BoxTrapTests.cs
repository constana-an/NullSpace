using System;
using System.IO;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Issue #73: level-level <c>boxTraps</c> (authored box dead ends) as data, and the stuck rule they feed: a box at
    /// rest in one makes the player stuck wherever they are.
    /// </summary>
    public class BoxTrapTests
    {
        const string Path = "Assets/_Project/Data/Levels/Level_C6_SnowInn.json";
        const string Trap = "\"id\": \"E2_TF_YARD_FRONT\",";

        static string Json => File.ReadAllText(Path);

        static string With(string from, string to)
        {
            string json = Json;
            Assert.AreEqual(1, json.Split(new[] { from }, StringSplitOptions.None).Length - 1, $"fixture text '{from}' must occur once");
            return json.Replace(from, to);
        }

        static void AssertInvalid(string from, string to, string expected)
        {
            var ex = Assert.Throws<FormatException>(() => LevelLayout.FromJson(With(from, to)));
            StringAssert.Contains(expected, ex.Message);
        }

        [Test]
        public void SnowInn_HasTheE2Trap_AtTheStandingDoorsFront()
        {
            LevelLayout layout = LevelLayout.FromJson(Json);
            Assert.IsTrue(layout.HasBoxTraps);
            BoxTrapLayout trap = layout.boxTraps.Find(t => t.id == "E2_TF_YARD_FRONT");
            Assert.IsNotNull(trap);
            Assert.AreEqual("Room_YARD", trap.roomId);
            // where the robot saw Box_1 park (yard-local centre (0.53, 0.5, 2.0)) and stop when pushed south (z 1.41)
            Assert.IsTrue(trap.Contains(new Vector3(0.53f, 0.5f, 2.0f)));
            Assert.IsTrue(trap.Contains(new Vector3(0.53f, 0.5f, 1.41f)));
            // the main line: on the lane west of the door (behind the back face), and further east on the lane
            Assert.IsFalse(trap.Contains(new Vector3(-0.6f, 0.5f, 2.0f)), "west of the door");
            Assert.IsFalse(trap.Contains(new Vector3(1.5f, 0.5f, 2.0f)), "east, clear of the door");
            Assert.IsFalse(trap.Contains(new Vector3(0.53f, 0.5f, 0.2f)), "south snow");
            Assert.IsFalse(trap.Contains(new Vector3(0.53f, 2.0f, 2.0f)), "above");
        }

        [Test]
        public void PaperWeight_StoreIsABoxTrap_ButUpperFloorAndPlateAreNot()
        {
            LevelLayout layout = LevelLayout.FromJson(File.ReadAllText("Assets/_Project/Data/Levels/Level_C3_C2_PaperWeight.json"));
            BoxTrapLayout trap = layout.boxTraps.Find(t => t.id == "C2_TF_STORE");
            Assert.IsNotNull(trap);
            Assert.AreEqual("Room_S", trap.roomId);
            Assert.IsTrue(trap.Contains(new Vector3(0f, 0.51f, 0f)), "initial box after falling into S");
            Assert.IsTrue(trap.Contains(new Vector3(0.45f, 0.51f, 0f)), "off-centre fall is the same trap");
            Assert.IsFalse(trap.Contains(new Vector3(0f, 4.51f, 0f)), "initial box is still on the upper floor");
            Assert.AreEqual(1, layout.boxTraps.Count, "the good plate in Room_P is not a trap");
        }

        [Test]
        public void LevelsWithoutTraps_HaveNone() =>
            Assert.IsFalse(LevelLayout.FromJson(File.ReadAllText("Assets/_Project/Data/Levels/Sandbox_SnowInn_Acts_01.json")).HasBoxTraps);

        [Test] public void Invalid_UnknownKey() =>
            AssertInvalid(Trap, Trap + " \"act\": \"dusk\",", "box trap 'E2_TF_YARD_FRONT' has unknown key 'act'");

        [Test] public void Invalid_MissingId() =>
            AssertInvalid(Trap, "", "box trap is missing 'id'");

        [Test] public void Invalid_UnknownRoom() =>
            AssertInvalid(Trap + "\n      \"roomId\": \"Room_YARD\"", Trap + "\n      \"roomId\": \"Room_NOPE\"", "unknown room 'Room_NOPE'");

        [Test]
        public void Invalid_OutsideTheRoom()
        {
            LevelLayout layout = LevelLayout.FromJson(Json);
            layout.boxTraps[0].center = new Vector3(30f, 0f, 0f);
            var ex = Assert.Throws<FormatException>(layout.Validate);
            StringAssert.Contains("must be inside room 'Room_YARD'", ex.Message);
        }

        [Test]
        public void Invalid_Duplicate()
        {
            LevelLayout layout = LevelLayout.FromJson(Json);
            BoxTrapLayout t = layout.boxTraps[0];
            layout.boxTraps.Add(new BoxTrapLayout { id = t.id, roomId = t.roomId, center = t.center, size = t.size });
            var ex = Assert.Throws<FormatException>(layout.Validate);
            StringAssert.Contains("Duplicate box trap id", ex.Message);
        }

        [Test]
        public void Invalid_ZeroSize()
        {
            LevelLayout layout = LevelLayout.FromJson(Json);
            layout.boxTraps[0].size = new Vector3(0.6f, 0f, 2f);
            var ex = Assert.Throws<FormatException>(layout.Validate);
            StringAssert.Contains("non-positive size", ex.Message);
        }

        /// <summary>Hall → Goal through a fixed door; the goal is in reach.</summary>
        static StuckWorld Open()
        {
            var w = new StuckWorld { PlayerRoom = "Hall", GoalRoom = "Goal" };
            w.AddRoom("Hall");
            w.AddRoom("Goal");
            w.AddSocket("Hall_x", "Hall");
            w.AddSocket("Goal_x", "Goal");
            w.Link("Hall_x", "Goal_x");
            return w;
        }

        [Test]
        public void LostBox_IsStuck_EvenWithTheGoalInReach()
        {
            Assert.IsFalse(StuckSolver.Evaluate(Open()).Stuck, "control: goal in reach");
            StuckWorld w = Open();
            w.LostBoxes.Add("Box_1 in E2_TF_YARD_FRONT");
            StuckVerdict v = StuckSolver.Evaluate(w);
            Assert.IsTrue(v.Stuck);
            StringAssert.Contains("box lost: Box_1 in E2_TF_YARD_FRONT", v.Reason);
        }

        [Test]
        public void LostBox_IsStuck_InRoomsTheEstimateCannotJudge()
        {
            StuckWorld w = Open();
            w.Rooms["Hall"].Unjudgeable = true; // an open-sky yard
            Assert.IsFalse(StuckSolver.Evaluate(w).Stuck, "control: unjudgeable");
            w.LostBoxes.Add("Box_1 in E2_TF_YARD_FRONT");
            Assert.IsTrue(StuckSolver.Evaluate(w).Stuck);
        }

        [Test]
        public void LostBox_PlayerInTheGoalRoom_IsStillStuck()
        {
            // the level's goal is only the room; finishing needs the box (in chapter 6 the exit door is powered by it)
            StuckWorld w = Open();
            w.PlayerRoom = "Goal";
            w.LostBoxes.Add("Box_1 in E2_TF_YARD_FRONT");
            Assert.IsTrue(StuckSolver.Evaluate(w).Stuck);
        }
    }
}
