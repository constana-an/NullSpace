using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Chapter 4 scanner floor plan, storey switching (2026-12-02 bug: door marks out of place after switching storeys).
    /// Every door mark on every storey must be a door of the current room standing on the shown storey, drawn at the
    /// map position of its world frame; on a storey where the current room is not drawn there are no marks.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SchoolScannerMapPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_C4_School";

        static ScannerView Scanner => Object.FindAnyObjectByType<ScannerView>();

        [UnityTest]
        public IEnumerator List_ReusesUnchangedRows_UpdatesAt401()
        {
            yield return LoadAndSettle();
            var scanner = Scanner;
            scanner.Page = ScannerPage.List;
            scanner.Open = true;
            yield return WaitSeconds(0.5f);
            var body = scanner.GetComponent<UIDocument>().rootVisualElement.Q("scanner-body");
            Assert.Greater(body.childCount, 0);
            var row = body[0];
            yield return WaitSeconds(0.5f);
            Assert.AreSame(row, body[0], "stationary scan kept its UI elements");
            Motor.Teleport(new Vector3(1f, 12.05f, 0.4f), Quaternion.identity);
            yield return WaitSeconds(0.6f);
            Assert.AreNotSame(row, body[0]);
            StringAssert.Contains(NullSpace.Core.UiText.Get("scanner.plate", "401"), scanner.Text);
            StringAssert.DoesNotContain("Plate_401", scanner.Text);
        }

        IEnumerator OpenMap()
        {
            ScannerView scanner = Scanner;
            scanner.Open = true;
            scanner.Page = ScannerPage.Map;
            yield return WaitSeconds(0.3f);
            Assert.IsTrue(scanner.ShowingMap, "floor plan on screen");
        }

        /// <summary>Selects storey <paramref name="index"/> (by cycling) and waits for the plan to repaint.</summary>
        IEnumerator ShowStorey(int index)
        {
            ScannerView scanner = Scanner;
            for (int guard = 0; guard < 12 && scanner.Plan.Storey != index; guard++)
            {
                scanner.OnCycle(index > scanner.Plan.Storey ? 1 : -1);
                yield return WaitSeconds(0.3f);
            }
            Assert.AreEqual(index, scanner.Plan.Storey, "storey selected");
        }

        static FloorPlanModel.RoomInput Input(RoomShell room)
        {
            RoomLayout r = Graph.Layout.rooms.Find(x => x.roomId == room.RoomId);
            return new FloorPlanModel.RoomInput { RoomId = room.RoomId, FloorY = r.position.y, Height = r.size.y };
        }

        /// <summary>Checks the marks of the shown storey against the current room's doors; returns their socket ids.</summary>
        static List<string> AssertMarksMatchWorld(RoomShell current)
        {
            ScannerView scanner = Scanner;
            FloorPlanModel.Plan plan = scanner.Plan;
            bool drawnHere = plan.Rooms.Any(r => r.RoomId == current.RoomId);
            var doors = current.Doors.Select(d => d.socketId).ToHashSet();
            FloorPlanModel.RoomInput room = Input(current);
            var ids = new List<string>();
            foreach (FloorPlanView.DoorMark mark in scanner.DoorMarks)
            {
                Assert.IsTrue(drawnHere, $"storey {plan.Storey + 1}: a door mark ({mark.SocketId}) where {current.RoomId} is not drawn");
                Assert.IsTrue(doors.Contains(mark.SocketId), $"{mark.SocketId} is a door of {current.RoomId}");
                DoorFrame frame = current.GetDoorFrame(mark.SocketId);
                Vector2 expected = FloorPlanModel.ToMap(frame.Center);
                Assert.Less(Vector2.Distance(expected, mark.At), 1e-3f, $"{mark.SocketId} drawn at its world position");
                Assert.AreEqual(plan.Storey, FloorPlanModel.DoorStorey(plan.Storeys, room, frame.LowestPoint.y),
                    $"{mark.SocketId} (y {frame.LowestPoint.y:0.00}) stands on the shown storey {plan.Storey + 1}");
                ids.Add(mark.SocketId);
            }
            foreach (FloorPlanModel.MapLink link in plan.Links)
                Assert.IsTrue(drawnHere, $"storey {plan.Storey + 1}: a link from {link.From} where {current.RoomId} is not drawn");
            return ids;
        }

        [UnityTest]
        public IEnumerator SwitchingStoreys_KeepsEveryDoorMarkOnItsOwnRoomAndStorey()
        {
            yield return LoadAndSettle();
            RoomShell current = Graph.PlayerRoom;
            Assert.IsNotNull(current, "spawn is in a room");
            yield return OpenMap();
            int home = Scanner.Plan.PlayerStorey;
            int storeys = Scanner.Plan.Storeys.Count;
            Assert.Greater(storeys, 2, "the school has several storeys");
            List<string> homeMarks = AssertMarksMatchWorld(current);
            Assert.IsNotEmpty(homeMarks, "the spawn room's doors are marked on its storey");

            for (int s = 0; s < storeys; s++)
            {
                yield return ShowStorey(s);
                List<string> marks = AssertMarksMatchWorld(current);
                if (s != home) Assert.IsEmpty(marks, $"storey {s + 1}: the spawn room is not on it, so no marks");
            }
            yield return ShowStorey(home);
            CollectionAssert.AreEquivalent(homeMarks, AssertMarksMatchWorld(current), "back home: the same marks");
        }

        [UnityTest]
        public IEnumerator InTheShaft_EachStoreyMarksOnlyTheDoorsAtThatStorey()
        {
            yield return LoadAndSettle();
            Motor.Teleport(new Vector3(-6.5f, 0.05f, 2f), Quaternion.identity);
            yield return WaitUntil(() => RoomName == "Room_SHAFT" && Motor.IsGrounded, 3f);
            Assert.AreEqual("Room_SHAFT", RoomName);
            RoomShell shaft = Graph.PlayerRoom;
            yield return OpenMap();
            int storeys = Scanner.Plan.Storeys.Count;
            var seen = new Dictionary<string, int>();
            for (int s = 0; s < storeys; s++)
            {
                yield return ShowStorey(s);
                foreach (string id in AssertMarksMatchWorld(shaft))
                {
                    Assert.IsFalse(seen.ContainsKey(id), $"{id} marked on storey {s + 1} and on storey {(seen.TryGetValue(id, out int o) ? o + 1 : 0)}");
                    seen[id] = s;
                }
            }
            int visible = shaft.Doors.Count(d => !Graph.Graph.IsConcealed(d.socketId));
            Assert.AreEqual(visible, seen.Count, "every shaft door is marked on exactly one storey");
            Assert.Greater(seen.Values.Distinct().Count(), 2, "the shaft's doors spread over several storeys");
        }
    }
}
