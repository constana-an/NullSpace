using System;
using System.IO;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// <c>C7_SideQuests_Plan_v0.1</c> Q0 data: zone-less side quests found through an item (<c>eggSlot</c> /
    /// <c>eggItem</c>), the quest's own <c>items</c> / <c>cues</c>, and kept side items (<c>keep</c> / <c>spare</c>).
    /// Messages match <c>Tools/LevelSolver/check_ch7.py</c>.
    /// </summary>
    public class Ch7SideQuestsTests
    {
        const string SandboxPath = "Assets/_Project/Data/Levels/Sandbox_Opera_Sides_01.json";

        static LevelLayout Sandbox() => LevelLayout.FromJson(File.ReadAllText(SandboxPath));

        static ItemLayout Tag(LevelLayout l) => l.FindItem("Tag_13").item;

        static void AssertInvalid(Action<LevelLayout> change, string message)
        {
            LevelLayout layout = Sandbox();
            change(layout);
            var ex = Assert.Throws<FormatException>(layout.Validate);
            StringAssert.Contains(message, ex.Message);
        }

        [Test]
        public void Sandbox_Parses_ZonelessQuests_AndAKeptItem()
        {
            LevelLayout layout = Sandbox();
            layout.Validate();
            SideQuestLayout take = layout.SideQuest("c7.side.sandtake");
            Assert.IsTrue(string.IsNullOrEmpty(take.zone));
            Assert.AreEqual("Tag_13", take.eggItem);
            Assert.IsFalse(take.HasEggBox);
            CollectionAssert.AreEqual(new[] { "Tag_13" }, take.items);
            Assert.AreEqual("Locker_S", layout.SideQuest("c7.side.sandtag").eggSlot);
            SideQuestLayout box = layout.SideQuest("c7.side.sandbox");
            Assert.IsTrue(box.HasEggBox);
            CollectionAssert.AreEqual(new[] { "show" }, box.cues);
            Assert.IsTrue(Tag(layout).keep);
            Assert.AreEqual("Clip_S", Tag(layout).SpareSlot);
            Assert.IsFalse(layout.FindItem("Gel_Amber").item.keep);
            Assert.AreEqual("Shelf_1", layout.FindItem("Gel_Amber").item.SpareSlot, "no spare = its own slot");
        }

        [Test] public void Invalid_NoEggForm() =>
            AssertInvalid(l => l.SideQuest("c7.side.sandtake").eggItem = null, "is missing 'egg' (or 'eggSlot' / 'eggItem')");

        [Test] public void Invalid_TwoEggForms() =>
            AssertInvalid(l => l.SideQuest("c7.side.sandtake").eggSlot = "Locker_S", "has more than one of 'egg', 'eggSlot' and 'eggItem'");

        [Test] public void Invalid_UnknownEggSlot() =>
            AssertInvalid(l => l.SideQuest("c7.side.sandtag").eggSlot = "Locker_X", "eggSlot names unknown item slot 'Locker_X'");

        [Test] public void Invalid_UnknownEggItem() =>
            AssertInvalid(l => l.SideQuest("c7.side.sandtake").eggItem = "Tag_99", "eggItem names unknown item 'Tag_99'");

        [Test] public void Invalid_UnknownQuestItem() =>
            AssertInvalid(l => l.SideQuest("c7.side.sandtake").items.Add("Tag_99"), "items names unknown item 'Tag_99'");

        [Test] public void Invalid_UnknownQuestCue() =>
            AssertInvalid(l => l.SideQuest("c7.side.sandbox").cues.Add("bell"), "cues names unknown cue 'bell'");

        [Test] public void Invalid_UnknownZoneStillChecked() =>
            AssertInvalid(l => l.SideQuest("c7.side.sandbox").zone = "NOPE", "names unknown zone 'NOPE'");

        [Test] public void Invalid_SpareWithoutKeep() =>
            AssertInvalid(l => Tag(l).keep = false, "item 'Tag_13': 'spare' needs \"keep\": true.");

        [Test] public void Invalid_UnknownSpare() =>
            AssertInvalid(l => Tag(l).spare = "Clip_X", "item 'Tag_13': spare 'Clip_X' is not an item slot of this level.");

        [Test] public void Invalid_SpareDoesNotTakeIt() =>
            AssertInvalid(l => Tag(l).spare = "Shelf_1", "item 'Tag_13': spare 'Shelf_1' does not take it (kind gel).");

        [Test] public void Invalid_SpareHoldsAnotherItem() =>
            AssertInvalid(l =>
            {
                RoomLayout a = l.Room("Room_A");
                a.items.Add(new ItemLayout { id = "Tag_01", kind = "tag", code = "01", slot = "Clip_S" });
            }, "item 'Tag_13': spare 'Clip_S' already holds item 'Tag_01'.");

        [Test] public void Invalid_ActPlacesAKeptItem() =>
            AssertInvalid(l => l.acts[1].items.Add(new ActItemLayout { id = "Tag_13", slot = "Clip_S" }),
                "Act 'two': item 'Tag_13' keeps its place across acts (\"keep\": true); an act cannot place it.");

        [Test] public void Invalid_ActItemInAKeptItemsSpare() =>
            AssertInvalid(l =>
            {
                RoomLayout a = l.Room("Room_A");
                a.itemSlots.Add(new ItemSlotLayout
                {
                    id = "Shelf_4", position = new Vector3(-2f, 0f, -3f), accepts = new ItemAcceptsLayout { kind = "tag" },
                    nameKey = "c7.slot.shelf",
                });
                a.items.Add(new ItemLayout { id = "Tag_01", kind = "tag", code = "01", slot = "Shelf_4" });
                l.acts[1].items.Add(new ActItemLayout { id = "Tag_01", slot = "Clip_S" });
            }, "Act 'two': item 'Tag_01' starts in slot 'Clip_S', the spare of kept item 'Tag_13'.");

        [Test]
        public void JsonKeys_KnowTheNewFields_AndNameTheQuest()
        {
            string json = File.ReadAllText(SandboxPath);
            Assert.DoesNotThrow(() => LevelLayout.FromJson(json));
            string bad = json.Replace("\"eggItem\": \"Tag_13\"", "\"eggItem\": \"Tag_13\", \"eggBox\": 1");
            Assert.AreNotEqual(json, bad);
            var ex = Assert.Throws<FormatException>(() => LevelLayout.FromJson(bad));
            StringAssert.Contains("side quest 'c7.side.sandtake' has unknown key 'eggBox'", ex.Message);
        }
    }
}
