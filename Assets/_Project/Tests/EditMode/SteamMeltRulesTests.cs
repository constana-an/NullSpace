using System;
using System.Collections.Generic;
using NullSpace.Puzzles;
using NUnit.Framework;

namespace NullSpace.Tests.EditMode
{
    public class SteamMeltRulesTests
    {
        static SteamMeltRules MakeSandboxRules(float meltSeconds = 1.5f) => new SteamMeltRules(
            new[] { "Socket_P_01" },
            new (string, IEnumerable<string>)[]
            {
                ("Ice_R_1", new[] { "Socket_R_01" }),
                ("Ice_R_2", new[] { "Socket_R_01" })
            },
            meltSeconds);

        [Test]
        public void MeltsOnlyAfterContinuousDuration_AndReturnsOnce()
        {
            SteamMeltRules rules = MakeSandboxRules(1.5f);
            Assert.IsTrue(rules.Refresh(s => s == "Socket_P_01" ? "Socket_R_01" : null));
            Assert.IsFalse(rules.Refresh(s => s == "Socket_P_01" ? "Socket_R_01" : null), "unchanged");
            Assert.IsTrue(rules.IsSteamed("Ice_R_1"));

            CollectionAssert.IsEmpty(rules.Tick(1.49f));
            Assert.IsFalse(rules.IsMelted("Ice_R_1"));
            Assert.AreEqual(1.49f, rules.Progress("Ice_R_1"), 1e-4f);
            Assert.AreEqual(1.49f / 1.5f, rules.Progress01("Ice_R_1"), 1e-4f);

            List<string> melted = rules.Tick(0.02f);
            CollectionAssert.AreEqual(new[] { "Ice_R_1", "Ice_R_2" }, melted, "in IceIds order");
            Assert.IsTrue(rules.IsMelted("Ice_R_1"));
            Assert.IsTrue(rules.IsMelted("Ice_R_2"));
            Assert.IsFalse(rules.IsSteamed("Ice_R_1"), "melted ice is no longer steamed");
            Assert.AreEqual(0f, rules.Progress("Ice_R_1"), "0 for melted");
            Assert.AreEqual(1f, rules.Progress01("Ice_R_1"));

            CollectionAssert.IsEmpty(rules.Tick(1f), "returned once only");
        }

        [Test]
        public void InterruptionClearsProgress()
        {
            SteamMeltRules rules = MakeSandboxRules(1.5f);
            rules.Refresh(s => s == "Socket_P_01" ? "Socket_R_01" : null);
            rules.Tick(1.0f);
            Assert.AreEqual(1.0f, rules.Progress("Ice_R_1"), 1e-4f);

            Assert.IsTrue(rules.Refresh(_ => null));
            Assert.IsFalse(rules.IsSteamed("Ice_R_1"));
            Assert.AreEqual(0f, rules.Progress("Ice_R_1"));
            Assert.AreEqual(0f, rules.Progress01("Ice_R_1"));

            rules.Refresh(s => s == "Socket_P_01" ? "Socket_R_01" : null);
            CollectionAssert.IsEmpty(rules.Tick(1.0f), "must restart from 0");
            CollectionAssert.AreEqual(new[] { "Ice_R_1", "Ice_R_2" }, rules.Tick(0.5f));
        }

        [Test]
        public void RerouteToDecoy_DoesNotMeltAndClearsProgress()
        {
            SteamMeltRules rules = MakeSandboxRules(1.5f);
            rules.Refresh(s => s == "Socket_P_01" ? "Socket_R_01" : null);
            rules.Tick(1.2f);

            Assert.IsTrue(rules.Refresh(s => s == "Socket_P_01" ? "Socket_R_03" : null));
            CollectionAssert.AreEqual(new[] { "Socket_R_03" }, rules.FlowingExits);
            Assert.IsFalse(rules.IsSteamed("Ice_R_1"));
            Assert.AreEqual(0f, rules.Progress("Ice_R_1"));
            CollectionAssert.IsEmpty(rules.Tick(2.0f));
            Assert.IsFalse(rules.IsMelted("Ice_R_1"));
        }

        [Test]
        public void OnlyMeltFromDoorsCount()
        {
            var rules = new SteamMeltRules(
                new[] { "S1" },
                new (string, IEnumerable<string>)[]
                {
                    ("Ice_A", new[] { "D1", "D2" }),
                    ("Ice_B", new[] { "D3" })
                },
                1.0f);
            rules.Refresh(s => s == "S1" ? "D2" : null);
            Assert.IsTrue(rules.IsSteamed("Ice_A"));
            Assert.IsFalse(rules.IsSteamed("Ice_B"));

            CollectionAssert.AreEqual(new[] { "Ice_A" }, rules.Tick(1.0f));
            Assert.IsTrue(rules.IsMelted("Ice_A"));
            Assert.IsFalse(rules.IsMelted("Ice_B"));
        }

        [Test]
        public void SteamFromEitherEnd_WhenBothEndsAreSteamDoors()
        {
            var rules = new SteamMeltRules(
                new[] { "S_A", "S_B" },
                new (string, IEnumerable<string>)[]
                {
                    ("Ice_At_A", new[] { "S_A" }),
                    ("Ice_At_B", new[] { "S_B" })
                },
                0.5f);

            rules.Refresh(s => s == "S_A" ? "S_B" : s == "S_B" ? "S_A" : null);
            Assert.IsTrue(rules.IsSteamed("Ice_At_A"));
            Assert.IsTrue(rules.IsSteamed("Ice_At_B"));
            CollectionAssert.AreEqual(new[] { "Ice_At_A", "Ice_At_B" }, rules.Tick(0.5f));
        }

        [Test]
        public void SnapshotAndRestore_RoundTripIncludesProgress()
        {
            var rules = new SteamMeltRules(
                new[] { "S1", "S2" },
                new (string, IEnumerable<string>)[]
                {
                    ("Ice_1", new[] { "D1" }),
                    ("Ice_2", new[] { "D2" })
                },
                2.0f);

            rules.Refresh(s => s == "S1" ? "D1" : null);
            rules.Tick(2.0f); // Ice_1 melted
            rules.Refresh(s => s == "S2" ? "D2" : null);
            rules.Tick(0.75f); // Ice_2 at 0.75 s

            SteamMeltRules.State snap = rules.Snapshot();
            Assert.IsTrue(snap.Melted.Contains("Ice_1"));
            Assert.IsFalse(snap.Melted.Contains("Ice_2"));
            Assert.AreEqual(0.75f, snap.Progress["Ice_2"], 1e-4f);

            // Mutate rules further, then restore
            rules.Tick(2.0f);
            Assert.IsTrue(rules.IsMelted("Ice_2"));
            rules.Refreeze();
            Assert.IsEmpty(rules.Melted);

            rules.Restore(snap);
            Assert.IsTrue(rules.IsMelted("Ice_1"));
            Assert.IsFalse(rules.IsMelted("Ice_2"));
            Assert.AreEqual(0.75f, rules.Progress("Ice_2"), 1e-4f);
            CollectionAssert.AreEqual(new[] { "Ice_2" }, rules.Tick(1.25f));
        }

        [Test]
        public void SetMelted_ReplacesMeltedAndClearsProgress_IgnoresUnknown()
        {
            SteamMeltRules rules = MakeSandboxRules(1.5f);
            rules.Refresh(s => s == "Socket_P_01" ? "Socket_R_01" : null);
            rules.Tick(0.8f);

            rules.SetMelted(new[] { "Ice_R_2", "Unknown_Ice" });
            Assert.IsFalse(rules.IsMelted("Ice_R_1"));
            Assert.IsTrue(rules.IsMelted("Ice_R_2"));
            Assert.AreEqual(0f, rules.Progress("Ice_R_1"), "SetMelted clears progress");
            CollectionAssert.AreEqual(new[] { "Ice_R_2" }, rules.Melted);
        }

        [Test]
        public void Refreeze_AllAndFiltered_ReturnPreviouslyMeltedOnly()
        {
            SteamMeltRules rules = MakeSandboxRules(1.0f);
            rules.SetMelted(new[] { "Ice_R_1", "Ice_R_2" });

            List<string> filtered = rules.Refreeze(id => id == "Ice_R_1");
            CollectionAssert.AreEqual(new[] { "Ice_R_1" }, filtered);
            Assert.IsFalse(rules.IsMelted("Ice_R_1"));
            Assert.IsTrue(rules.IsMelted("Ice_R_2"));

            CollectionAssert.IsEmpty(rules.Refreeze(id => id == "Ice_R_1"), "already unmelted");

            rules.SetMelted(new[] { "Ice_R_1", "Ice_R_2" });
            List<string> all = rules.Refreeze();
            CollectionAssert.AreEqual(new[] { "Ice_R_1", "Ice_R_2" }, all);
            CollectionAssert.IsEmpty(rules.Melted);
        }

        [Test]
        public void MeltingIsMonotone_RefreshWithoutSteamKeepsMelted()
        {
            SteamMeltRules rules = MakeSandboxRules(1.0f);
            rules.Refresh(s => s == "Socket_P_01" ? "Socket_R_01" : null);
            rules.Tick(1.0f);
            Assert.IsTrue(rules.IsMelted("Ice_R_1"));

            rules.Refresh(_ => null);
            Assert.IsTrue(rules.IsMelted("Ice_R_1"));
            Assert.IsFalse(rules.IsSteamed("Ice_R_1"));
            Assert.AreEqual(1f, rules.Progress01("Ice_R_1"));
        }

        [Test]
        public void MeltSecondsClamped_DtNonPositiveNoOp_UnknownSafe_DuplicateThrows()
        {
            var low = new SteamMeltRules(null, null, 0.01f);
            Assert.AreEqual(SteamMeltRules.MinMeltSeconds, low.MeltSeconds);
            var high = new SteamMeltRules(null, null, 99f);
            Assert.AreEqual(SteamMeltRules.MaxMeltSeconds, high.MeltSeconds);

            SteamMeltRules rules = MakeSandboxRules(1.5f);
            rules.Refresh(s => s == "Socket_P_01" ? "Socket_R_01" : null);
            CollectionAssert.IsEmpty(rules.Tick(0f));
            CollectionAssert.IsEmpty(rules.Tick(-0.5f));
            Assert.AreEqual(0f, rules.Progress("Ice_R_1"));

            Assert.IsFalse(rules.IsMelted("Nope"));
            Assert.IsFalse(rules.IsSteamed("Nope"));
            Assert.AreEqual(0f, rules.Progress("Nope"));
            Assert.AreEqual(0f, rules.Progress01("Nope"));

            var ex = Assert.Throws<ArgumentException>(() => new SteamMeltRules(
                new[] { "S1" },
                new (string, IEnumerable<string>)[]
                {
                    ("Ice_Dup", new[] { "D1" }),
                    ("Ice_Dup", new[] { "D1" })
                },
                1.5f));
            StringAssert.Contains("Ice_Dup", ex.Message);
        }
    }
}
