using System.Linq;
using NullSpace.Core;
using NullSpace.UI;
using NUnit.Framework;

namespace NullSpace.Tests.EditMode
{
    /// <summary>HUD verb row rules (playtest 2026-12-02): hidden / dim / lit per verb.</summary>
    public class VerbAvailabilityTests
    {
        static VerbFacts Ch5Hall() => new VerbFacts
        {
            LevelHasRotatable = true, LevelHasRedDoor = true, LevelHasScalable = true, LevelHasFold = false,
            RoomRotatable = false, RoomHasRedDoor = false, RoomScalable = false
        };

        [Test]
        public void VerbTheLevelTurnsOff_HasNoChip()
        {
            var abilities = new LevelAbilities { rotate = true, connect = false, scale = true };
            Assert.AreEqual(VerbChipState.Hidden, VerbAvailability.StateOf(PlayerVerb.Connect, abilities, Ch5Hall()));
            Assert.AreEqual(VerbChipState.Hidden, VerbAvailability.StateOf(PlayerVerb.Fold, abilities, Ch5Hall()),
                "fold defaults off");
        }

        [Test]
        public void VerbNothingInTheLevelSupports_HasNoChip()
        {
            var abilities = new LevelAbilities { rotate = true, connect = true, scale = true, fold = true };
            VerbFacts f = Ch5Hall();
            f.LevelHasRotatable = false;
            Assert.AreEqual(VerbChipState.Hidden, VerbAvailability.StateOf(PlayerVerb.Rotate, abilities, f));
            Assert.AreEqual(VerbChipState.Hidden, VerbAvailability.StateOf(PlayerVerb.Fold, abilities, f));
        }

        [Test]
        public void LitOnlyInTheRoomThatSupportsIt()
        {
            var abilities = new LevelAbilities { rotate = true, connect = true, scale = true };
            VerbFacts f = Ch5Hall();
            Assert.AreEqual(VerbChipState.Dim, VerbAvailability.StateOf(PlayerVerb.Rotate, abilities, f));
            Assert.AreEqual(VerbChipState.Dim, VerbAvailability.StateOf(PlayerVerb.Scale, abilities, f));
            f.RoomScalable = true;
            f.RoomHasRedDoor = true;
            Assert.AreEqual(VerbChipState.Lit, VerbAvailability.StateOf(PlayerVerb.Scale, abilities, f));
            Assert.AreEqual(VerbChipState.Lit, VerbAvailability.StateOf(PlayerVerb.Connect, abilities, f));
            Assert.AreEqual(VerbChipState.Dim, VerbAvailability.StateOf(PlayerVerb.Rotate, abilities, f));
        }

        [Test]
        public void Row_KeepsOrder_AndDropsHidden()
        {
            var abilities = new LevelAbilities { rotate = true, connect = true, scale = true };
            VerbFacts f = Ch5Hall();
            f.RoomRotatable = true;
            var row = VerbAvailability.Row(abilities, f);
            CollectionAssert.AreEqual(new[] { PlayerVerb.Rotate, PlayerVerb.Connect, PlayerVerb.Scale }, row.Select(r => r.verb).ToArray());
            CollectionAssert.AreEqual(new[] { VerbChipState.Lit, VerbChipState.Dim, VerbChipState.Dim }, row.Select(r => r.state).ToArray());
            Assert.IsEmpty(VerbAvailability.Row(new LevelAbilities { rotate = false, connect = false }, new VerbFacts()));
        }
    }
}
