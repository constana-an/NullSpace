using NullSpace.Puzzles;
using NUnit.Framework;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Ch7 carry §2.2 pure rules: what a slot takes and why it refuses.</summary>
    public class CarryRulesTests
    {
        [Test]
        public void CanPlace_EachReason()
        {
            Assert.AreEqual(ItemPlaceRejection.None, CarryRules.CanPlace("", "", "tag", "03", null, false));
            Assert.AreEqual(ItemPlaceRejection.None, CarryRules.CanPlace("tag", "", "tag", "03", null, false));
            Assert.AreEqual(ItemPlaceRejection.None, CarryRules.CanPlace("tag", "03", "tag", "03", null, false));
            Assert.AreEqual(ItemPlaceRejection.WrongKind, CarryRules.CanPlace("ticket", "", "tag", "03", null, false));
            Assert.AreEqual(ItemPlaceRejection.WrongCode, CarryRules.CanPlace("tag", "01", "tag", "03", null, false));
            Assert.AreEqual(ItemPlaceRejection.Occupied, CarryRules.CanPlace("tag", "", "tag", "03", "Tag_01", false));
            Assert.AreEqual(ItemPlaceRejection.Locked, CarryRules.CanPlace("tag", "", "tag", "03", "Tag_01", true));
            Assert.AreEqual(ItemPlaceRejection.NothingHeld, CarryRules.CanPlace("tag", "", null, null, null, false));
        }

        [Test]
        public void Location_LogForm()
        {
            Assert.AreEqual("hand", ItemLocation.Hand.ToString());
            Assert.AreEqual("slot:Locker_03", ItemLocation.InSlot("Locker_03").ToString());
            Assert.AreEqual(ItemLocation.InSlot("A"), ItemLocation.InSlot("A"));
            Assert.AreNotEqual(ItemLocation.InSlot("A"), ItemLocation.Hand);
            Assert.AreEqual("hand", CarryRules.AtText(ItemPlace.Hand));
            Assert.AreEqual("slot", CarryRules.AtText(ItemPlace.Slot));
        }

        [Test]
        public void PlayerHands_OneHolder()
        {
            object a = new object(), b = new object();
            try
            {
                Assert.IsTrue(PlayerHands.Free);
                PlayerHands.Set(a, true);
                Assert.IsFalse(PlayerHands.FreeFor(b));
                Assert.IsTrue(PlayerHands.FreeFor(a));
                PlayerHands.Set(b, false); // not b's hold: no change
                Assert.IsFalse(PlayerHands.Free);
                PlayerHands.Set(a, false);
                Assert.IsTrue(PlayerHands.Free);
            }
            finally
            {
                PlayerHands.Set(a, false);
                PlayerHands.Set(b, false);
            }
        }
    }
}
