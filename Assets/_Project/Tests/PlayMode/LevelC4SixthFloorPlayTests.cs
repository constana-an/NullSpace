using System.Collections;
using System.Linq;
using NullSpace.Puzzles;
using NullSpace.Spatial;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Chapter 4's sixth floor (Impossible_Spaces_v0.1.md §11; Tools/LevelSolver/c4_school/sixth_floor.py), migrated from
    /// the sandboxes 11 (#12 + #8) and 07 (#17) into Level_C4_School:
    ///  - the shaft goes one floor too far: seamlessly into 601, physically 1 km east; the plan says "storey 6 / 5" only
    ///    once the player is in 601 (not at the top of the shaft), drawing 601 right over 504;
    ///  - the sun on 601's floor hatch reaches the storeroom 504 under it only through the hatch link, and wakes 504's
    ///    east door (the way into zone S);
    ///  - the three twin classrooms look the same from their doors (the doors turn you), but only 604 faces the real
    ///    south: pushing its box lights its sensor, pushing the others' does nothing.
    /// The main line through both zones is in <see cref="LevelC4SchoolAutoplay"/> (zones R, S; LevelC4SchoolPlayTests).
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC4SixthFloorPlayTests : ImpossibleBatch3Fixture
    {
        protected override string SceneName => LevelC4SchoolAutoplay.Id;

        static LightSensor Sensor(string id) =>
            Object.FindObjectsByType<LightSensor>(FindObjectsSortMode.None).First(s => s.Id == id);

        /// <summary>Twin -> (world direction its window wall faces, canonical -> room-local rotation about +Y).</summary>
        static readonly (string room, Vector3 facing, Quaternion rot)[] Twins =
        {
            ("Room_602", Vector3.right, Quaternion.Euler(0f, -90f, 0f)),
            ("Room_603", Vector3.forward, Quaternion.Euler(0f, 180f, 0f)),
            ("Room_604", Vector3.back, Quaternion.identity),
        };

        Vector3 RoomPos(string id) => Graph.Rooms.Single(r => r.RoomId == id).transform.position;

        IEnumerator ShowMap()
        {
            Scanner.Toggle();
            yield return null;
            Scanner.Toggle();
            yield return WaitSeconds(0.3f);
            Assert.IsTrue(Scanner.ShowingMap, "scanner on its plan page");
        }

        IEnumerator HideMap()
        {
            Scanner.Toggle();
            yield return WaitSeconds(0.2f);
        }

        [UnityTest]
        public IEnumerator SixthFloor_TopOfTheShaftSaysFive_601SaysSixOfFive_DrawnOver504()
        {
            yield return Load();
            Motor.Teleport(new Vector3(-7.25f, 17.5f, 5.6f), Quaternion.Euler(0f, 180f, 0f));
            yield return WaitUntil(() => Motor.IsGrounded && RoomName == "Room_Q5", 3f);
            yield return CrossDoor(Vector3.back);
            Assert.AreEqual("Room_SHAFT", RoomName);
            Assert.Greater(Vector3.Dot(Motor.Up, Vector3.right), 0.9f, "standing on the shaft's west wall");
            yield return Drive(new Vector3(-8.5f, 19.0f, 2.0f));

            yield return ShowMap();
            StringAssert.Contains("storey 5/5", Scanner.MapText, "at the top of the stair the plan has not said anything yet");
            yield return HideMap();

            int seamless = Traversal.SeamlessPassCount;
            yield return CrossDoor(Vector3.up);
            Assert.AreEqual("Room_601", RoomName, "the shaft goes one floor too far");
            Assert.AreEqual(seamless + 1, Traversal.SeamlessPassCount, "no veil");
            Assert.Greater(Vector3.Dot(Motor.Up, Vector3.up), 0.9f, "upright in 601");
            Assert.Greater(Motor.FeetPosition.x, 900f, "601 really stands far away");
            yield return WaitSeconds(1f);
            Assert.AreEqual("Room_601", RoomName, "not treated as falling out of the level");

            yield return ShowMap();
            StringAssert.Contains("storey 6/5", Scanner.MapText, "#8: the plan lets it slip");
            FloorPlanModel.MapRoom here = Scanner.Plan.Rooms.Single(r => r.RoomId == "Room_601");
            Assert.IsTrue(here.Current);
            Assert.AreEqual(21.5f, here.Rect.xMin, 0.01f, "drawn where 504 is (x)");
            Assert.AreEqual(-4f, here.Rect.yMin, 0.01f, "drawn where 504 is (z)");
            yield return HideMap();
        }

        [UnityTest]
        public IEnumerator SixthFloor_TheSunFallsThroughTheFloorInto504_AndWakesItsEastDoor()
        {
            yield return Load();
            G.DiscoverRoom("Room_601");
            G.DiscoverRoom("Room_504");
            yield return WaitSeconds(0.3f);
            Assert.IsFalse(Sensor("Sensor_504").IsActive, "the sun stops on 601's sealed floor hatch");
            Assert.IsFalse(G.IsPowered("Socket_504_e"));
            Assert.IsTrue(Graph.TryConnect("Socket_601_rF", "Socket_504_rC").Succeeded, "601's floor hatch to 504's ceiling hatch");
            yield return WaitUntil(() => Sensor("Sensor_504").IsActive, 3f);
            Assert.IsTrue(Sensor("Sensor_504").IsActive, "the light falls through a floor that does not exist");
            Assert.IsTrue(G.IsPowered("Socket_504_e") && G.IsPowered("Socket_H6_w"), "504's east door wakes up");

            Motor.Teleport(RoomPos("Room_504") + new Vector3(2.0f, 0f, 2.0f), Quaternion.Euler(0f, 90f, 0f));
            yield return WaitUntil(() => Motor.IsGrounded && RoomName == "Room_504", 3f);
            yield return CrossDoor(Vector3.right);
            Assert.AreEqual("Room_H6", RoomName, "the storeroom's east door opens onto the sixth-floor corridor");
            yield return ShowMap();
            StringAssert.Contains("storey 6/5", Scanner.MapText);
            yield return HideMap();
        }

        /// <summary>From each corridor door the twin looks the same (window wall straight ahead), though the three
        /// window walls face east, north and south.</summary>
        [UnityTest]
        public IEnumerator SunDisagrees_TheDoorsTurnYou_TheTwinsLookTheSameFromTheDoor()
        {
            yield return Load();
            Vector3 h6 = RoomPos("Room_H6");
            float[] doors = { -3f, 3f, 9f };
            for (int i = 0; i < Twins.Length; i++)
            {
                Motor.Teleport(h6 + new Vector3(doors[i], 0f, 0.3f), Quaternion.Euler(0f, 180f, 0f));
                yield return WaitUntil(() => Motor.IsGrounded && RoomName == "Room_H6", 3f);
                yield return CrossDoor(Vector3.back);
                Assert.AreEqual(Twins[i].room, RoomName);
                Vector3 look = Vector3.ProjectOnPlane(Camera.transform.forward, Vector3.up).normalized;
                Assert.Greater(Vector3.Dot(look, Twins[i].facing), 0.9f,
                    $"{Twins[i].room}: walking in, the window wall is straight ahead (look {look}, wall faces {Twins[i].facing})");
            }
        }

        [UnityTest]
        public IEnumerator SunDisagrees_OnlyTheTwinFacingSouthLightsUp_ThenTheWayOnOpens()
        {
            yield return Load();
            foreach ((string room, Vector3 facing, Quaternion rot) in Twins)
            {
                string shortId = room.Substring("Room_".Length);
                MovableBody box = BoxById("Box_S" + shortId);
                Vector3 axis = rot * Vector3.right;
                Motor.Teleport(RoomPos(room) + rot * new Vector3(-1.05f, 0f, -3.29f), Quaternion.LookRotation(axis));
                yield return WaitUntil(() => Motor.IsGrounded && RoomName == room, 3f);
                Assert.IsFalse(Sensor("Sensor_" + shortId).IsActive, $"{room}: the box plugs the vent");
                // teleported right behind it on the push axis (the side-step approach would aim into the wall)
                yield return PushStraight(box, axis, Vector3.Dot(box.transform.position, axis) + 1.5f);
                yield return WaitSeconds(0.6f);
                bool sunny = room == "Room_604";
                Assert.AreEqual(sunny, Sensor("Sensor_" + shortId).IsActive,
                    $"{room} (window wall faces {facing}): sensor lit = {sunny}");
                Assert.AreEqual(sunny, G.IsPowered("Socket_H6_x"), $"after {room}: the corridor's east door");
                Assert.AreEqual(sunny, G.IsPowered("Socket_Q2_e") && G.IsPowered("Socket_Q1_e"), $"after {room}: the landings' doors");
                yield return ShowMap();
                StringAssert.Contains("storey 6/5", Scanner.MapText, $"{room} is drawn on the sixth floor");
                yield return HideMap();
            }
        }
    }
}
