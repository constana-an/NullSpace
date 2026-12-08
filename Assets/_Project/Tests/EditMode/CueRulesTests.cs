using System.Collections.Generic;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NUnit.Framework;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Ch7 stage machinery §1.1: declarative prompt book: defaults + pages in slot order, overrides, blocks, blanks.</summary>
    public class CueRulesTests
    {
        static CueLayout Cue(string code, params CueEffectLayout[] effects) => new CueLayout { code = code, effects = new List<CueEffectLayout>(effects) };
        static CueEffectLayout Plat(string id, int stop) => new CueEffectLayout { platform = id, stop = stop };
        static CueEffectLayout Link(string a, string b) => new CueEffectLayout { connect = new List<string> { a, b } };
        static CueEffectLayout Enable(string id) => new CueEffectLayout { enable = id };

        static CueStage Defaults()
        {
            var s = new CueStage();
            s.Platforms["Fly"] = 1;
            s.Enabled["Paint"] = false;
            s.Links["Paint"] = null;
            s.Links["Foyer"] = null;
            s.Links["Street"] = null;
            return s;
        }

        static readonly Dictionary<string, CueLayout> Cues = new Dictionary<string, CueLayout>
        {
            { "moon", Cue("moon", Plat("Fly", 0), Enable("Paint")) },
            { "door", Cue("door", Link("Paint", "Foyer")) },
            { "street", Cue("street", Link("Paint", "Street")) },
            { "lock", new CueLayout { code = "lock", effects = new List<CueEffectLayout> { Plat("Fly", 1) },
                requires = new List<CueRequireLayout> { new CueRequireLayout { active = "Winch" } } } },
        };

        static CueResolution Read(bool winch, params string[] codes) =>
            CueRules.Resolve(codes, c => Cues.TryGetValue(c, out CueLayout cue) ? cue : null, Defaults(), (r, _) => winch);

        [Test]
        public void NoPages_IsTheDefaultStage()
        {
            CueResolution r = Read(false, null, null);
            Assert.AreEqual(1, r.Stage.Platforms["Fly"]);
            Assert.IsFalse(r.Stage.Enabled["Paint"]);
            Assert.IsNull(r.Stage.Links["Paint"]);
            CollectionAssert.AreEqual(new[] { CuePageState.Empty, CuePageState.Empty }, r.Slots);
            Assert.IsFalse(r.Blocked);
        }

        [Test]
        public void Pages_ApplyTheirEffects_AndPullingOneRestoresItsPart()
        {
            CueResolution both = Read(false, "moon", "door");
            Assert.AreEqual(0, both.Stage.Platforms["Fly"]);
            Assert.IsTrue(both.Stage.Enabled["Paint"]);
            Assert.AreEqual("Foyer", both.Stage.Links["Paint"]);
            Assert.AreEqual("Paint", both.Stage.Links["Foyer"]);
            CuePageState[] active = { CuePageState.Active, CuePageState.Active };
            CollectionAssert.AreEqual(active, both.Slots);

            CueResolution doorOnly = Read(false, null, "door");
            Assert.AreEqual(1, doorOnly.Stage.Platforms["Fly"], "without the moon page the flats go back up");
            Assert.IsFalse(doorOnly.Stage.Enabled["Paint"]);
            Assert.AreEqual("Foyer", doorOnly.Stage.Links["Paint"]);
        }

        [Test]
        public void LaterSlotOverrides_ReplaceSemantics_OnLinks()
        {
            CueResolution r = Read(false, "door", "street");
            Assert.AreEqual("Street", r.Stage.Links["Paint"]);
            Assert.IsNull(r.Stage.Links["Foyer"], "the old partner is sealed");
            CollectionAssert.AreEqual(new[] { CuePageState.Overridden, CuePageState.Active }, r.Slots);

            CueResolution reversed = Read(false, "street", "door");
            Assert.AreEqual("Foyer", reversed.Stage.Links["Paint"], "order matters when two pages set the same door");
            Assert.IsNull(reversed.Stage.Links["Street"]);
        }

        [Test]
        public void BlankPage_DoesNothing_BlockedPage_Blocks()
        {
            CueResolution blank = Read(false, "rain", "moon");
            CollectionAssert.AreEqual(new[] { CuePageState.Blank, CuePageState.Active }, blank.Slots);
            Assert.IsFalse(blank.Blocked);

            CueResolution blocked = Read(false, "moon", "lock");
            Assert.AreEqual(CuePageState.Blocked, blocked.Slots[1]);
            Assert.AreEqual("lock", blocked.BlockedCode);
            Assert.AreEqual(0, blocked.Stage.Platforms["Fly"], "a blocked page sets nothing");

            CueResolution met = Read(true, "moon", "lock");
            Assert.IsFalse(met.Blocked);
            Assert.AreEqual(1, met.Stage.Platforms["Fly"]);
            CollectionAssert.AreEqual(new[] { CuePageState.Active, CuePageState.Active }, met.Slots, "moon still sets Paint enabled");
        }

        [Test]
        public void Reveal_ShowsAHiddenDoor_PullingThePageHidesItAgain()
        {
            CueStage d = Defaults();
            d.Concealed["Paint"] = true;
            var cues = new Dictionary<string, CueLayout> { { "show", Cue("show", new CueEffectLayout { reveal = "Paint" }) } };
            CueResolution on = CueRules.Resolve(new[] { "show" }, c => cues.TryGetValue(c, out CueLayout x) ? x : null, d, (r, _) => true);
            Assert.IsFalse(on.Stage.Concealed["Paint"]);
            CueResolution off = CueRules.Resolve(new string[] { null }, c => cues.TryGetValue(c, out CueLayout x) ? x : null, d, (r, _) => true);
            Assert.IsTrue(off.Stage.Concealed["Paint"]);
        }

        /// <summary>Batch 1: "door" needs the painted door revealed: an earlier page of the same GO counts; a later one does not.</summary>
        [Test]
        public void Revealed_CountsAnEarlierPageOfTheSameGo_ElseTheLiveState()
        {
            CueStage d = Defaults();
            d.Concealed["Paint"] = true;
            var cues = new Dictionary<string, CueLayout>
            {
                { "moon", Cue("moon", new CueEffectLayout { reveal = "Paint" }) },
                { "door", new CueLayout { code = "door", effects = new List<CueEffectLayout> { Link("Paint", "Foyer") },
                    requires = new List<CueRequireLayout> { new CueRequireLayout { revealed = "Paint" } } } },
                { "far", new CueLayout { code = "far", effects = new List<CueEffectLayout> { Plat("Fly", 0) },
                    requires = new List<CueRequireLayout> { new CueRequireLayout { revealed = "Hidden" } } } },
            };
            bool liveConcealed = true;
            CueResolution Run(params string[] codes) => CueRules.Resolve(codes, c => cues.TryGetValue(c, out CueLayout x) ? x : null, d,
                (r, soFar) => r.revealed == null || CueRules.Revealed(r.revealed, soFar, _ => liveConcealed));

            CueResolution alone = Run(null, "door");
            Assert.IsTrue(alone.Blocked, "the door page alone: the painted door is still wall");
            Assert.AreEqual("door", alone.BlockedCode);
            Assert.AreEqual("Paint", alone.BlockedRequire.revealed);

            CueResolution moonFirst = Run("moon", "door");
            Assert.IsFalse(moonFirst.Blocked, "the moon page in an earlier slot reveals it in the same GO");
            Assert.AreEqual("Foyer", moonFirst.Stage.Links["Paint"]);

            Assert.IsTrue(Run("door", "moon").Blocked, "a later slot does not count");

            // a door no cue reveals has no entry in the declared stage: the live state decides
            Assert.IsTrue(Run("far").Blocked);
            liveConcealed = false;
            Assert.IsFalse(Run("far").Blocked);
        }

        [Test]
        public void Resolve_DoesNotChangeTheDefaults()
        {
            CueStage d = Defaults();
            CueRules.Resolve(new[] { "moon", "door" }, c => Cues.TryGetValue(c, out CueLayout cue) ? cue : null, d, (r, _) => true);
            Assert.AreEqual(1, d.Platforms["Fly"]);
            Assert.IsNull(d.Links["Paint"]);
        }
    }
}
