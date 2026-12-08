using System;
using System.IO;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Ch7 carry §3 items / item slots: the sandbox parses; each rule has a failing example naming level + room + entry.</summary>
    public class Ch7CarryValidationTests
    {
        const string Path = "Assets/_Project/Data/Levels/Sandbox_Opera_Carry_01.json";
        const string Level = "Level 'Sandbox_Opera_Carry_01' room 'Room_A' ";

        static string Sandbox => File.ReadAllText(Path);

        static string With(string from, string to)
        {
            string json = Sandbox;
            int first = json.IndexOf(from, StringComparison.Ordinal);
            Assert.GreaterOrEqual(first, 0, $"fixture text '{from}'");
            Assert.AreEqual(-1, json.IndexOf(from, first + 1, StringComparison.Ordinal), $"fixture text '{from}' must occur once");
            return json.Replace(from, to);
        }

        static void AssertInvalid(string json, string expected)
        {
            var ex = Assert.Throws<FormatException>(() => LevelLayout.FromJson(json));
            StringAssert.Contains(expected, ex.Message);
        }

        const string TagLine = @"{ ""id"": ""Tag_03"", ""kind"": ""tag"", ""code"": ""03"", ""slot"": ""Counter_A"" }";
        const string CounterLine = @"""id"": ""Counter_A"", ""position"": { ""x"": 0, ""y"": 1.05, ""z"": 1.5 }";
        const string Locker3 = @"""accepts"": { ""kind"": ""tag"", ""code"": ""03"" }, ""nameKey"": ""c7.slot.locker"", ""powers"": [ ""Socket_A_02"" ]";

        [Test]
        public void Sandbox_ParsesAndValidates()
        {
            LevelLayout level = LevelLayout.FromJson(Sandbox);
            Assert.IsTrue(level.HasCarry);
            (RoomLayout room, ItemLayout tag) = level.FindItem("Tag_03");
            Assert.AreEqual("Room_A", room.roomId);
            Assert.AreEqual("tag", tag.kind);
            Assert.AreEqual("03", tag.code);
            (RoomLayout lockerRoom, ItemSlotLayout locker) = level.FindItemSlot("Locker_03");
            Assert.AreEqual("Room_A", lockerRoom.roomId);
            CollectionAssert.AreEqual(new[] { "Socket_A_02" }, locker.powers);
            Assert.IsTrue(locker.Accepts("tag", "03"));
            Assert.IsFalse(locker.Accepts("tag", "01"));
            Assert.IsFalse(locker.Accepts("ticket", "03"));
            Assert.AreEqual(LevelLayout.DefaultItemSlotSize, locker.Size);
            Assert.IsTrue(level.FindItemSlot("Gate_A").slot.@lock);
            Assert.IsTrue(level.FindItemSlot("Shelf_R").slot.Accepts("baton", "x"), "an empty accepts takes anything");
        }

        [Test]
        public void EveryOtherLevel_HasNoCarry()
        {
            foreach (string path in Directory.GetFiles("Assets/_Project/Data/Levels", "*.json"))
            {
                string name = System.IO.Path.GetFileName(path);
                if (name.StartsWith("Sandbox_Opera_", StringComparison.Ordinal) || name.StartsWith("Level_C7_", StringComparison.Ordinal)) continue;
                Assert.IsFalse(LevelLayout.FromJson(File.ReadAllText(path)).HasCarry, path);
            }
        }

        [Test]
        public void UnknownKeys_NameLevelRoomAndEntry()
        {
            AssertInvalid(With(TagLine, TagLine.Replace(@"""code"": ""03""", @"""code"": ""03"", ""colour"": 1")),
                "Level 'Sandbox_Opera_Carry_01': room 'Room_A' item 'Tag_03' has unknown key 'colour'");
            AssertInvalid(With(CounterLine, CounterLine + @", ""latch"": true"),
                "Level 'Sandbox_Opera_Carry_01': room 'Room_A' item slot 'Counter_A' has unknown key 'latch'");
            AssertInvalid(With(Locker3, Locker3.Replace(@"""code"": ""03"" }", @"""code"": ""03"", ""colour"": ""red"" }")),
                "Level 'Sandbox_Opera_Carry_01': room 'Room_A' item slot 'Locker_03' accepts has unknown key 'colour'");
        }

        [Test]
        public void Items_EachRule()
        {
            AssertInvalid(With(TagLine, TagLine.Replace(@"""kind"": ""tag""", @"""kind"": ""hat""")), Level + "item 'Tag_03': kind 'hat'");
            AssertInvalid(With(TagLine, TagLine.Replace(@", ""slot"": ""Counter_A""", "")), Level + "item 'Tag_03': is missing 'slot'");
            AssertInvalid(With(TagLine, TagLine.Replace(@"""Counter_A""", @"""Nowhere""")), Level + "item 'Tag_03': slot 'Nowhere' is not an item slot");
            AssertInvalid(With(TagLine, TagLine.Replace(@"""Counter_A""", @"""Locker_01""")), Level + "item 'Tag_03': slot 'Locker_01' does not take it");
            AssertInvalid(With(TagLine, TagLine + @", { ""id"": ""Tag_04"", ""kind"": ""tag"", ""code"": ""04"", ""slot"": ""Counter_A"" }"),
                Level + "item 'Tag_04': slot 'Counter_A' already holds item 'Tag_03'");
            AssertInvalid(With(TagLine, TagLine.Replace(@"""Tag_03""", @"""Locker_01""")), Level + "item 'Locker_01': duplicate id");
            AssertInvalid(With(TagLine, TagLine.Replace(@"""id"": ""Tag_03"", ", "")), Level + "item '#0': is missing 'id'");
        }

        [Test]
        public void Slots_EachRule()
        {
            AssertInvalid(With(Locker3, Locker3.Replace(@"""kind"": ""tag"", ", "")), Level + "item slot 'Locker_03': accepts.code '03' needs accepts.kind");
            AssertInvalid(With(Locker3, Locker3.Replace(@"""kind"": ""tag""", @"""kind"": ""hat""")), Level + "item slot 'Locker_03': accepts.kind 'hat'");
            AssertInvalid(With(Locker3, Locker3.Replace("Socket_A_02", "Socket_Q_09")), Level + "item slot 'Locker_03': powers socket 'Socket_Q_09'");
            AssertInvalid(With(Locker3, Locker3.Replace(@"[ ""Socket_A_02"" ]", @"[ ""Socket_A_02"", ""Socket_A_02"" ]")), Level + "item slot 'Locker_03': powers lists socket 'Socket_A_02' twice");
            AssertInvalid(With(CounterLine, CounterLine.Replace(@"""z"": 1.5 }", @"""z"": 3.9 }")), Level + "item slot 'Counter_A': at");
            AssertInvalid(With(CounterLine, CounterLine.Replace(@"""y"": 1.05", @"""y"": 0.5")), Level + "item slot 'Counter_A': overlaps fixture 'COUNTER'");
            AssertInvalid(With(CounterLine, CounterLine.Replace(@"""x"": 0, ""y"": 1.05, ""z"": 1.5", @"""x"": 3.6, ""y"": 0, ""z"": 0")),
                Level + "item slot 'Counter_A': overlaps door 'Socket_A_02'");
            AssertInvalid(With(CounterLine, CounterLine.Replace(@"""x"": 0, ""y"": 1.05", @"""x"": -1.6, ""y"": 1.2").Replace(@"""z"": 1.5", @"""z"": 3.75")),
                "item slot 'Locker_02': overlaps item slot 'Counter_A'");
            AssertInvalid(With(CounterLine, CounterLine + @", ""size"": { ""x"": 0.05, ""y"": 0.3, ""z"": 0.4 }"), Level + "item slot 'Counter_A': size");
            AssertInvalid(With(@"""id"": ""Gate_A""", @"""id"": ""Tag_03"""), Level + "item 'Tag_03': duplicate id");
        }

        [Test]
        public void PlatformMayBeDrivenByASlot()
        {
            string json = With(@"""items"": [
        { ""id"": ""Ticket_1""",
                @"""platforms"": [ { ""id"": ""Plat_R"", ""center"": { ""x"": 2.5, ""y"": 0, ""z"": 2.5 }, ""size"": { ""x"": 2, ""y"": 0.2, ""z"": 2 }, ""axis"": ""Y"", ""stops"": [ 0, 1 ], ""drivenBy"": ""Shelf_R"" } ],
      ""items"": [
        { ""id"": ""Ticket_1""");
            Assert.DoesNotThrow(() => LevelLayout.FromJson(json));
            AssertInvalid(json.Replace(@"""drivenBy"": ""Shelf_R""", @"""drivenBy"": ""Shelf_Q"""), "is not a plate, light sensor or item slot");
        }
    }
}
