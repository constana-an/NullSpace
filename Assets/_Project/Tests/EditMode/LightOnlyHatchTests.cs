using System.Collections.Generic;
using System.IO;
using NullSpace.Rooms;
using NUnit.Framework;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// <see cref="LightOnlyHatch.Find"/> over every level: the only floor hatch with a shell right under it is chapter
    /// 4's 403_rF (= Tools/LevelSolver/check_level_json.py PORTAL_CLEARANCE_ACCEPTED "light-only"). A new one is a
    /// design decision (it gets a glass plate and can never be dropped through), so it has to be added here.
    /// </summary>
    public class LightOnlyHatchTests
    {
        static readonly string[] Expected =
        {
            "Level_C4_School/Socket_403_rF",
            // Impossible #10 (Impossible_Spaces_v0.1 §10.2): A sits on B, B on a crawlspace; both fold panels carry only light.
            "Sandbox_Impossible_09/Socket_A_F", "Sandbox_Impossible_09/Socket_B_F"
        };

        [Test]
        public void OnlyChapter4s403FloorHatch_IsLightOnly()
        {
            var found = new List<string>();
            foreach (string path in Directory.GetFiles("Assets/_Project/Data/Levels", "*.json"))
            {
                LevelLayout level = LevelLayout.FromJson(File.ReadAllText(path));
                foreach (var (_, door) in LightOnlyHatch.Find(level)) found.Add($"{level.levelId}/{door.socketId}");
            }
            found.Sort();
            CollectionAssert.AreEqual(Expected, found);
        }

        [Test]
        public void StackedHatches_AreNotLightOnly_ButASolidCeilingBelowIs()
        {
            const string Rooms = @"{""roomId"":""Room_U"",""position"":{""x"":0,""y"":4.5,""z"":0},""size"":{""x"":8,""y"":4,""z"":8},
                ""doors"":[{""socketId"":""Socket_U_f"",""wall"":""Floor"",""kind"":""Reconfigurable"",""up"":""North""}]},
              {""roomId"":""Room_D"",""position"":{""x"":0,""y"":0,""z"":0},""size"":{""x"":8,""y"":4,""z"":8},""ceiling"":true,
                ""doors"":[DOORS]}";
            string Level(string lowerDoors) => @"{""levelId"":""LightOnlyProbe"",""rooms"":[" + Rooms.Replace("DOORS", lowerDoors) + "]}";

            Assert.AreEqual(1, LightOnlyHatch.Find(LevelLayout.FromJson(Level(""))).Count, "solid ceiling 0.25 m under the hatch");
            string hatchBelow = @"{""socketId"":""Socket_D_c"",""wall"":""Ceiling"",""kind"":""Reconfigurable"",""up"":""North""}";
            Assert.AreEqual(0, LightOnlyHatch.Find(LevelLayout.FromJson(Level(hatchBelow))).Count, "a hatch right below");
        }
    }
}
