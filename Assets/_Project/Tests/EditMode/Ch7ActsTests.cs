using System;
using System.Collections.Generic;
using System.IO;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NUnit.Framework;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Ch7 stage machinery §5: the act table's <c>items</c>, <c>platforms</c>, <c>spots</c> and <c>sockets[].revealed</c>
    /// (<c>Sandbox_Opera_Acts_01</c>): reading, one case per validation rule, unknown keys naming level and act, the act's
    /// default cue stage and the act-start graph snapshot.
    /// </summary>
    public class Ch7ActsTests
    {
        const string Path = "Assets/_Project/Data/Levels/Sandbox_Opera_Acts_01.json";
        const string Level = "Sandbox_Opera_Acts_01";

        static string Json => File.ReadAllText(Path);

        static string With(string json, string from, string to)
        {
            Assert.AreEqual(1, json.Split(new[] { from }, StringSplitOptions.None).Length - 1, $"fixture text '{from}' must occur once");
            return json.Replace(from, to);
        }

        static void AssertInvalid(string from, string to, string expected)
        {
            var ex = Assert.Throws<FormatException>(() => LevelLayout.FromJson(With(Json, from, to)));
            StringAssert.Contains(expected, ex.Message);
            StringAssert.Contains(Level, ex.Message, "errors name the level");
            StringAssert.Contains("'two'", ex.Message, "errors name the act");
        }

        const string ItemEntry = "\"items\": [ { \"id\": \"Gel_Amber\", \"slot\": \"Shelf_2\" } ]";
        const string PlatformEntry = "\"platforms\": [ { \"id\": \"Lift_B\", \"stop\": 1 } ]";
        const string SpotEntry = "\"spots\": [ { \"id\": \"Spot_A\", \"aim\": \"up\" } ]";
        const string SocketEntry = "\"sockets\": [ { \"id\": \"B_Paint\", \"revealed\": true } ]";

        [Test]
        public void Sandbox_Parses_TheActStageTable()
        {
            LevelLayout layout = LevelLayout.FromJson(Json);
            ActLayout two = layout.acts[1];
            Assert.IsTrue(two.HasTable);
            Assert.AreEqual("Shelf_2", two.Item("Gel_Amber").slot);
            Assert.AreEqual(1, two.Platform("Lift_B").stop);
            Assert.AreEqual("up", two.Spot("Spot_A").aim);
            Assert.AreEqual(1, layout.ActSpotAimIndex(two.Spot("Spot_A")));
            Assert.AreEqual(true, two.Socket("B_Paint").revealed);
            Assert.IsNull(two.Socket("B_Paint").enabled);
            Assert.IsNull(two.Socket("B_Paint").powered);
            Assert.IsNull(two.Socket("B_Paint").discovered);
            Assert.IsNull(two.Item("Nope"));
            Assert.IsNull(layout.acts[0].Platform("Lift_B"), "act 0 is the level itself");
        }

        [Test]
        public void RevealedFalse_IsRead_AndUnwrittenStaysNull()
        {
            LevelLayout layout = LevelLayout.FromJson(With(Json, SocketEntry,
                "\"sockets\": [ { \"id\": \"B_Paint\", \"revealed\": false }, { \"id\": \"A_X\", \"enabled\": false } ]"));
            Assert.AreEqual(false, layout.acts[1].Socket("B_Paint").revealed);
            Assert.IsNull(layout.acts[1].Socket("A_X").revealed);
        }

        // ---------------------------------------------------------------- validation (one case per rule)

        [Test] public void Invalid_FirstActWithItems() =>
            AssertInvalidAct0("{ \"id\": \"one\", \"nameKey\": \"c6.act.dusk\" }",
                "{ \"id\": \"one\", \"nameKey\": \"c6.act.dusk\", \"items\": [ { \"id\": \"Gel_Amber\", \"slot\": \"Shelf_2\" } ] }");

        static void AssertInvalidAct0(string from, string to)
        {
            var ex = Assert.Throws<FormatException>(() => LevelLayout.FromJson(With(Json, from, to)));
            StringAssert.Contains("is the first act", ex.Message);
            StringAssert.Contains("'items'", ex.Message);
        }

        [Test] public void Invalid_UnknownItem() =>
            AssertInvalid(ItemEntry, "\"items\": [ { \"id\": \"Gel_Blue\", \"slot\": \"Shelf_2\" } ]", "items names unknown item 'Gel_Blue'");

        [Test] public void Invalid_ItemTwice() =>
            AssertInvalid(ItemEntry, "\"items\": [ { \"id\": \"Gel_Amber\", \"slot\": \"Shelf_2\" }, { \"id\": \"Gel_Amber\", \"slot\": \"Shelf_1\" } ]",
                "item 'Gel_Amber' is listed twice");

        [Test] public void Invalid_ItemWithoutSlot() =>
            AssertInvalid(ItemEntry, "\"items\": [ { \"id\": \"Gel_Amber\" } ]", "item 'Gel_Amber' is missing 'slot'");

        [Test] public void Invalid_ItemUnknownSlot() =>
            AssertInvalid(ItemEntry, "\"items\": [ { \"id\": \"Gel_Amber\", \"slot\": \"Shelf_9\" } ]", "names unknown item slot 'Shelf_9'");

        [Test] public void Invalid_ItemSlotDoesNotTakeIt() =>
            AssertInvalid(ItemEntry, "\"items\": [ { \"id\": \"Gel_Amber\", \"slot\": \"CueSlot_1\" } ]", "slot 'CueSlot_1' does not take it (kind score)");

        [Test]
        public void Invalid_TwoItemsInOneSlotAtTheActStart()
        {
            // a second gel that stays on shelf 2 (its level slot) while the act puts the amber gel there too
            string json = With(Json, "{ \"id\": \"Gel_Amber\", \"kind\": \"gel\", \"code\": \"amber\", \"slot\": \"Shelf_1\" }",
                "{ \"id\": \"Gel_Amber\", \"kind\": \"gel\", \"code\": \"amber\", \"slot\": \"Shelf_1\" }, { \"id\": \"Gel_Blue\", \"kind\": \"gel\", \"code\": \"moonblue\", \"slot\": \"Shelf_2\" }");
            var ex = Assert.Throws<FormatException>(() => LevelLayout.FromJson(json));
            StringAssert.Contains("item 'Gel_Amber' starts in slot 'Shelf_2', which item 'Gel_Blue' also starts in this act", ex.Message);
            StringAssert.Contains("Act 'two'", ex.Message);
            // swapping the two in the act is fine
            LevelLayout.FromJson(With(json, ItemEntry,
                "\"items\": [ { \"id\": \"Gel_Amber\", \"slot\": \"Shelf_2\" }, { \"id\": \"Gel_Blue\", \"slot\": \"Shelf_1\" } ]"));
        }

        [Test] public void Invalid_UnknownPlatform() =>
            AssertInvalid(PlatformEntry, "\"platforms\": [ { \"id\": \"Lift_X\", \"stop\": 1 } ]", "platforms names unknown platform 'Lift_X'");

        [Test] public void Invalid_PlatformTwice() =>
            AssertInvalid(PlatformEntry, "\"platforms\": [ { \"id\": \"Lift_B\", \"stop\": 1 }, { \"id\": \"Lift_B\", \"stop\": 0 } ]", "platform 'Lift_B' is listed twice");

        [Test] public void Invalid_PlatformStopOutOfRange() =>
            AssertInvalid(PlatformEntry, "\"platforms\": [ { \"id\": \"Lift_B\", \"stop\": 2 } ]", "platform 'Lift_B' stop 2 (it has 2 stops)");

        [Test] public void Invalid_PlatformNegativeStop() =>
            AssertInvalid(PlatformEntry, "\"platforms\": [ { \"id\": \"Lift_B\", \"stop\": -1 } ]", "platform 'Lift_B' stop -1");

        [Test]
        public void Invalid_DrivenPlatform()
        {
            // drive the lift by the cue slot instead of the cue (a cue may not move a driven platform: drop the cue too)
            string json = With(Json, "\"initialStop\": 0, \"speed\": 1.5 }", "\"initialStop\": 0, \"speed\": 1.5, \"drivenBy\": \"Shelf_1\" }");
            json = With(json, "{ \"platform\": \"Lift_B\", \"stop\": 1 }, ", "");
            var ex = Assert.Throws<FormatException>(() => LevelLayout.FromJson(json));
            StringAssert.Contains("platform 'Lift_B' is drivenBy 'Shelf_1'; an act cannot set its stop", ex.Message);
            StringAssert.Contains("Act 'two'", ex.Message);
        }

        [Test] public void Invalid_UnknownSpot() =>
            AssertInvalid(SpotEntry, "\"spots\": [ { \"id\": \"Spot_X\", \"aim\": \"up\" } ]", "spots names unknown follow spot 'Spot_X'");

        [Test] public void Invalid_SpotTwice() =>
            AssertInvalid(SpotEntry, "\"spots\": [ { \"id\": \"Spot_A\", \"aim\": \"up\" }, { \"id\": \"Spot_A\", \"aim\": \"rest\" } ]", "spot 'Spot_A' is listed twice");

        [Test] public void Invalid_SpotWithoutAim() =>
            AssertInvalid(SpotEntry, "\"spots\": [ { \"id\": \"Spot_A\" } ]", "spot 'Spot_A' is missing 'aim'");

        [Test] public void Invalid_SpotUnknownAim() =>
            AssertInvalid(SpotEntry, "\"spots\": [ { \"id\": \"Spot_A\", \"aim\": \"moon\" } ]", "spot 'Spot_A' names unknown aim 'moon'");

        [Test] public void Invalid_RevealedOnAPlainDoor() =>
            AssertInvalid(SocketEntry, "\"sockets\": [ { \"id\": \"A_X\", \"revealed\": true } ]", "socket 'A_X' sets revealed but is not a concealed door");

        [Test] public void Invalid_SocketEntrySetsNothing() =>
            AssertInvalid(SocketEntry, "\"sockets\": [ { \"id\": \"B_Paint\" } ]", "sets none of enabled / powered / discovered / revealed");

        // ---------------------------------------------------------------- unknown keys name the level and the act

        [Test] public void UnknownKey_ActItem() =>
            AssertUnknownKey(ItemEntry, "\"items\": [ { \"id\": \"Gel_Amber\", \"slot\": \"Shelf_2\", \"hand\": true } ]",
                $"Level '{Level}': act 'two' item 'Gel_Amber' has unknown key 'hand'");

        [Test] public void UnknownKey_ActPlatform() =>
            AssertUnknownKey(PlatformEntry, "\"platforms\": [ { \"id\": \"Lift_B\", \"stop\": 1, \"speed\": 2 } ]",
                $"Level '{Level}': act 'two' platform 'Lift_B' has unknown key 'speed'");

        [Test] public void UnknownKey_ActSpot() =>
            AssertUnknownKey(SpotEntry, "\"spots\": [ { \"id\": \"Spot_A\", \"aim\": \"up\", \"yaw\": 0 } ]",
                $"Level '{Level}': act 'two' spot 'Spot_A' has unknown key 'yaw'");

        [Test] public void DuplicateKey_ActSpot() =>
            AssertUnknownKey(SpotEntry, "\"spots\": [ { \"id\": \"Spot_A\", \"aim\": \"up\", \"aim\": \"rest\" } ]",
                $"Level '{Level}': act 'two' spot 'Spot_A' has duplicate key 'aim'");

        [Test] public void UnknownKey_ActSocket() =>
            AssertUnknownKey(SocketEntry, "\"sockets\": [ { \"id\": \"B_Paint\", \"revealed\": true, \"shown\": true } ]",
                $"Level '{Level}': act 'two' socket 'B_Paint' has unknown key 'shown'");

        static void AssertUnknownKey(string from, string to, string expected)
        {
            var ex = Assert.Throws<FormatException>(() => LevelLayout.FromJson(With(Json, from, to)));
            StringAssert.Contains(expected, ex.Message);
        }

        // ---------------------------------------------------------------- runtime data

        [Test]
        public void CueDefaults_FollowTheAct()
        {
            LevelLayout layout = LevelLayout.FromJson(Json);
            CueStage level = CueSystem.Defaults(layout);
            Assert.AreEqual(0, level.Platforms["Lift_B"]);
            Assert.IsTrue(level.Concealed["B_Paint"]);
            CueStage two = CueSystem.Defaults(layout, layout.acts[1], null);
            Assert.AreEqual(1, two.Platforms["Lift_B"], "the act's stop is the default an empty book returns to");
            Assert.IsFalse(two.Concealed["B_Paint"], "revealed in the act");
            CueStage zero = CueSystem.Defaults(layout, layout.acts[0], null);
            Assert.AreEqual(0, zero.Platforms["Lift_B"]);
            Assert.IsTrue(zero.Concealed["B_Paint"]);
        }

        [Test]
        public void ActStartSnapshot_RevealedOverride()
        {
            RoomGraph graph = RoomGraph.FromLayout(LevelLayout.FromJson(Json));
            RoomGraph.Snapshot start = graph.TakeSnapshot();
            Assert.IsTrue(graph.IsConcealed("B_Paint"));
            var links = new List<(string, string)> { ("A_X", "B_01") };

            graph.Restore(graph.ActStartSnapshot(start, links, null, new Dictionary<string, bool> { ["B_Paint"] = false }));
            Assert.IsFalse(graph.IsConcealed("B_Paint"), "revealed at the act start");
            Assert.AreEqual("B_01", graph.PartnerOf("A_X"));

            Assert.IsTrue(graph.Discover("B_Paint"));
            graph.Restore(graph.ActStartSnapshot(start, links, null, new Dictionary<string, bool> { ["B_Paint"] = true }));
            Assert.IsTrue(graph.IsConcealed("B_Paint"), "concealed again");
            Assert.IsFalse(graph.Socket("B_Paint").IsDiscovered, "a concealed door is never discovered");

            graph.Restore(graph.ActStartSnapshot(start, links, null));
            Assert.IsTrue(graph.IsConcealed("B_Paint"), "no override = the level start");
        }
    }
}
