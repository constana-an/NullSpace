using System;
using System.Collections.Generic;
using System.IO;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NUnit.Framework;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Ch7 carry §4 the checkpoint side of items: <c>WorldSnapshot.items</c> (additive, still v4).</summary>
    public class Ch7CarrySnapshotTests
    {
        const string SandboxPath = "Assets/_Project/Data/Levels/Sandbox_Opera_Carry_01.json";

        static LevelLayout Sandbox() => LevelLayout.FromJson(File.ReadAllText(SandboxPath));

        static WorldSnapshot.ItemData Item(string at, string slot = "", string room = "", string id = "Tag_03") =>
            new WorldSnapshot.ItemData { id = id, at = at, slot = slot, roomId = room };

        [Test]
        public void RecordItems_RoundTripsThroughJson_StillVersion4()
        {
            var snapshot = new WorldSnapshot { levelId = "Sandbox_Opera_Carry_01" };
            snapshot.RecordItems(new[] { Item("slot", "Locker_03", "Room_A"), Item("hand", id: "Ticket_1") });
            WorldSnapshot back = WorldSnapshot.FromJson(snapshot.ToJson());
            Assert.AreEqual(4, back.version);
            Assert.AreEqual(2, back.items.Count);
            Assert.AreEqual("Tag_03", back.items[0].id, "sorted by id");
            Assert.AreEqual("Locker_03", back.items[0].slot);
            Assert.AreEqual("hand", back.items[1].at);
        }

        [Test]
        public void OlderFile_LoadsWithNoItems()
        {
            WorldSnapshot old = WorldSnapshot.FromJson("{\"version\":4,\"levelId\":\"Sandbox_Opera_Carry_01\"}");
            Assert.IsNotNull(old.items);
            CollectionAssert.IsEmpty(old.items);
            StringAssert.DoesNotContain("item ", old.StateText());
        }

        [Test]
        public void StateText_ListsItems()
        {
            var snapshot = new WorldSnapshot();
            snapshot.Bind(Sandbox());
            snapshot.RecordItems(new[] { Item("slot", "Locker_03", "Room_A") });
            StringAssert.Contains("item Tag_03 slot Locker_03", snapshot.StateText());
            snapshot.RecordItems(new[] { Item("hand") });
            StringAssert.Contains("item Tag_03 hand", snapshot.StateText());
        }

        [Test]
        public void ValidateMechanics_ChecksIdPlaceSlotRoom()
        {
            LevelLayout level = Sandbox();
            foreach (WorldSnapshot.ItemData good in new[] { Item("hand"), Item("slot", "Locker_03", "Room_A"), Item("slot", "Shelf_R", "Room_R") })
            {
                var ok = new WorldSnapshot();
                ok.RecordItems(new[] { good });
                Assert.DoesNotThrow(() => ok.ValidateMechanics(level), good.slot);
            }

            void Rejects(WorldSnapshot.ItemData[] data, string part)
            {
                var s = new WorldSnapshot { items = new List<WorldSnapshot.ItemData>(data) };
                var e = Assert.Throws<FormatException>(() => s.ValidateMechanics(level));
                StringAssert.Contains(part, e.Message);
            }
            Rejects(new[] { Item("hand", id: "Tag_99") }, "unknown item 'Tag_99'");
            Rejects(new[] { Item("floor") }, "is at 'floor'");
            Rejects(new[] { Item("slot", "Locker_9", "Room_A") }, "unknown item slot 'Locker_9'");
            Rejects(new[] { Item("slot", "Locker_03", "Room_B") }, "puts item slot 'Locker_03' in room 'Room_B'");
            Rejects(new[] { Item("slot", "Locker_01", "Room_A") }, "which does not take it");
            Rejects(new[] { Item("hand"), Item("hand", id: "Ticket_1") }, "more than one thing in hand");
            Rejects(new[] { Item("slot", "Shelf_R", "Room_R"), Item("slot", "Shelf_R", "Room_R", "Ticket_1") }, "two items in item slot 'Shelf_R'");
            Rejects(new[] { Item("hand"), Item("hand") }, "twice");
        }
    }
}
