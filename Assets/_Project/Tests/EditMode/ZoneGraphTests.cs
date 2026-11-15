using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using static NullSpace.Tests.EditMode.ZoneTestLevels;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Ch4 §0 / §2: RoomGraph zone rules, per-zone fold caps, ResetSockets and Export / Import.</summary>
    public class ZoneGraphTests
    {
        static string[] Edges(RoomGraph g) =>
            g.Connections.Select(c => string.CompareOrdinal(c.SourceSocketId, c.TargetSocketId) < 0
                ? $"{c.SourceSocketId}|{c.TargetSocketId}" : $"{c.TargetSocketId}|{c.SourceSocketId}").OrderBy(e => e).ToArray();

        static string[] Folds(RoomGraph g) => g.ActiveFolds.Select(f => $"{f.SourceSocketId}|{f.TargetSocketId}").ToArray();

        static string[] EdgesTouching(RoomGraph g, ICollection<string> ids) =>
            Edges(g).Where(e => e.Split('|').Any(ids.Contains)).ToArray();

        /// <summary>A text dump of everything a reset may or may not touch.</summary>
        static string State(RoomGraph g, IEnumerable<string> ids) => string.Join("\n", ids.OrderBy(id => id, StringComparer.Ordinal)
            .Select(id => $"{id} partner={g.PartnerOf(id)} cut={g.IsCut(id)} powered={g.IsPowered(id)} discovered={g.Socket(id).IsDiscovered}"));

        sealed class EventCounts
        {
            public int Connections, Folds, Cuts, Powered, Discovered, Applying;
            public EventCounts(RoomGraph g)
            {
                g.ConnectionsChanged += _ => Connections++;
                g.FoldsChanged += _ => Folds++;
                g.CutsChanged += (_, __) => Cuts++;
                g.PoweredChanged += (_, __) => Powered++;
                g.SocketDiscovered += _ => Discovered++;
                g.ActionApplying += _ => Applying++;
            }
        }

        // ---- zone of a socket ----

        [Test]
        public void ZoneOf_FollowsRooms_CutSocketsFollowTheirPair()
        {
            RoomGraph g = DiscoveredGraph();
            Assert.IsTrue(g.HasZones);
            Assert.AreEqual("A", g.ZoneOf("A2_F2"));
            Assert.AreEqual("B", g.ZoneOf("B1_R"));
            Assert.AreEqual("A", g.ZoneOf("A1_Cut"));
            Assert.AreEqual("A", g.ZoneOf("B1_Cut"), "the cross-zone cut pair belongs to zone A");
            Assert.IsNull(g.ZoneOf("Nope"));
            Assert.IsNull(g.ZoneOf(null));
            Assert.AreEqual(1, g.MaxActiveFoldsIn("A"));
            Assert.AreEqual(2, g.MaxActiveFoldsIn("B"));
            CollectionAssert.Contains(g.SocketsInZone("A"), "B1_Cut");
            CollectionAssert.DoesNotContain(g.SocketsInZone("B"), "B1_Cut");
            Assert.AreEqual(g.Sockets.Count, g.SocketsInZone("A").Count + g.SocketsInZone("B").Count);
        }

        [Test]
        public void WithoutZones_ZoneOfIsNull_AndTheLevelCapApplies()
        {
            LevelLayout level = Level();
            level.zones.Clear();
            level.cuts[0].zone = null;
            level.connections.RemoveAt(3);
            RoomGraph g = DiscoveredGraph(level);
            Assert.IsFalse(g.HasZones);
            Assert.IsNull(g.ZoneOf("A1_R"));
            Assert.AreEqual(1, g.MaxActiveFoldsIn("A"));
            Assert.AreEqual(ConnectRejection.None, g.CheckConnect("A1_R", "B1_R"), "no zones: red doors link anywhere");
            Assert.AreEqual(FoldRejection.None, g.CheckFold("A1_F", "B1_F2"));
            // Level-wide oldest-first eviction, exactly as before.
            Assert.IsTrue(g.Fold("A1_F2", "A2_F2").Succeeded);
            CollectionAssert.AreEqual(new[] { "A1_F2|A2_F2" }, Folds(g));
        }

        // ---- same-zone rules ----

        [Test]
        public void CrossZoneConnect_IsRejected_GraphUnchanged_NoEvents()
        {
            RoomGraph g = DiscoveredGraph();
            string[] before = Edges(g);
            var events = new EventCounts(g);
            Assert.AreEqual(ConnectRejection.OtherZone, g.CheckConnect("A1_R2", "B1_R"));
            ConnectResult result = g.Connect("A1_R2", "B1_R");
            Assert.AreEqual(ConnectRejection.OtherZone, result.Rejection);
            Assert.AreEqual(ConnectRejection.OtherZone, g.Connect("B2_R", "A1_R").Rejection);
            CollectionAssert.AreEqual(before, Edges(g));
            Assert.AreEqual(0, events.Connections + events.Applying);
            Assert.IsTrue(g.Connect("A1_R2", "A2_R2").Succeeded, "same zone still links");
            Assert.IsTrue(g.Connect("B1_R", "B2_R").Succeeded);
        }

        [Test]
        public void CrossZoneFold_IsRejected_GraphUnchanged_NoEvents()
        {
            RoomGraph g = DiscoveredGraph();
            string[] before = Edges(g), folds = Folds(g);
            var events = new EventCounts(g);
            Assert.AreEqual(FoldRejection.OtherZone, g.CheckFold("A1_F2", "B1_F2"));
            Assert.AreEqual(FoldRejection.OtherZone, g.Fold("A1_F2", "B1_F2").Rejection);
            CollectionAssert.AreEqual(before, Edges(g));
            CollectionAssert.AreEqual(folds, Folds(g));
            Assert.AreEqual(0, events.Connections + events.Folds + events.Applying);
        }

        [Test]
        public void OtherZone_IsAppendedLast_AndHasUiText()
        {
            Assert.AreEqual(9, (int)ConnectRejection.OtherZone);
            Assert.AreEqual(7, (int)FoldRejection.OtherZone);
            Assert.AreEqual((int)ConnectRejection.AlreadyConnected + 1, (int)ConnectRejection.OtherZone);
            Assert.AreEqual((int)FoldRejection.Occupied + 1, (int)FoldRejection.OtherZone);
            var keys = new HashSet<string>(UiStringsTests.ReadEntries().Select(e => e.key));
            CollectionAssert.Contains(keys, ConnectController.RejectionKey(ConnectRejection.OtherZone));
            Assert.AreEqual("connect.reject.otherZone", ConnectController.RejectionKey(ConnectRejection.OtherZone));
            CollectionAssert.Contains(keys, FoldController.RejectionKey(FoldRejection.OtherZone));
        }

        // ---- per-zone fold cap ----

        [Test]
        public void FoldCap_CountsPerZone_AndEvictsTheOldestFoldOfThatZoneOnly()
        {
            RoomGraph g = DiscoveredGraph();
            Assert.AreEqual(1, g.MaxActiveFolds, "the level-wide cap is unused with zones");
            CollectionAssert.AreEqual(new[] { "B1_F|B2_F", "A1_F|A2_F" }, Folds(g), "initial folds keep JSON order");

            // Zone B (cap 2): a second fold evicts nothing, though the level now has three.
            FoldResult second = g.Fold("B1_F2", "B2_F2");
            Assert.IsTrue(second.Succeeded);
            Assert.IsEmpty(second.Unfolded);
            CollectionAssert.AreEqual(new[] { "B1_F|B2_F", "A1_F|A2_F", "B1_F2|B2_F2" }, Folds(g));

            // Zone A (cap 1): evicts A's fold, not the level's oldest (B1_F|B2_F).
            CollectionAssert.AreEqual(new[] { new DoorConnection("A1_F", "A2_F") }, g.PlanFold("A1_F2", "A2_F2"));
            FoldResult inA = g.Fold("A1_F2", "A2_F2");
            Assert.IsTrue(inA.Succeeded);
            CollectionAssert.AreEqual(new[] { new DoorConnection("A1_F", "A2_F") }, inA.Unfolded);
            CollectionAssert.AreEqual(new[] { "B1_F|B2_F", "B1_F2|B2_F2", "A1_F2|A2_F2" }, Folds(g));
            Assert.IsTrue(g.IsSealed("A1_F"));
            Assert.AreEqual("B2_F", g.PartnerOf("B1_F"));
        }

        [Test]
        public void FoldCap_InAFullZone_EvictsOldestOfThatZone()
        {
            LevelLayout level = Level();
            level.zones[1].maxActiveFolds = 1;
            RoomGraph g = DiscoveredGraph(level);
            // Zone B full (1/1): replacing B's fold evicts B1_F|B2_F, A's fold stays.
            FoldResult result = g.Fold("B1_F2", "B2_F2");
            CollectionAssert.AreEqual(new[] { new DoorConnection("B1_F", "B2_F") }, result.Unfolded);
            CollectionAssert.AreEqual(new[] { "A1_F|A2_F", "B1_F2|B2_F2" }, Folds(g));
        }

        // ---- ResetSockets ----

        static RoomGraph Scrambled(out RoomGraph.Snapshot initial)
        {
            LevelLayout level = Level();
            level.Validate();
            RoomGraph g = RoomGraph.FromLayout(level);
            initial = g.TakeSnapshot(); // nothing discovered yet
            foreach (RoomNode room in g.Rooms) g.DiscoverRoom(room.RoomId);

            // Zone A: relink red, fold over the initial fold, cut the shared pair, cut power to A1_X.
            Assert.IsTrue(g.Connect("A1_R", "A2_R2").Succeeded);
            Assert.IsTrue(g.Fold("A1_F2", "A2_F2").Succeeded);
            Assert.AreEqual(CutRejection.None, g.Cut("A1_Cut"));
            g.SetPowered("A1_X", false);
            // Zone B: relink red, add a fold, cut power to B1_R.
            Assert.IsTrue(g.Connect("B1_R", "B2_R").Succeeded);
            Assert.IsTrue(g.Fold("B1_F2", "B2_F2").Succeeded);
            g.SetPowered("B1_R", false);
            return g;
        }

        [Test]
        public void ResetSockets_RestoresTheZone_LeavesTheOtherZoneAndDiscovery()
        {
            RoomGraph g = Scrambled(out RoomGraph.Snapshot initial);
            List<string> zoneA = g.SocketsInZone("A"), zoneB = g.SocketsInZone("B");
            string bBefore = State(g, zoneB);
            string[] bEdgesBefore = EdgesTouching(g, zoneB.Where(id => id != "B1_X").ToList());

            // Reference: the same zone after a full Restore (minus discovery, which zone reset keeps).
            RoomGraph reference = Scrambled(out RoomGraph.Snapshot referenceInitial);
            reference.Restore(referenceInitial);

            var events = new EventCounts(g);
            g.ResetSockets(zoneA, initial);

            CollectionAssert.AreEqual(EdgesTouching(reference, zoneA), EdgesTouching(g, zoneA), "zone A links back to initial");
            Assert.AreEqual("A2_R", g.PartnerOf("A1_R"));
            Assert.IsTrue(g.IsSealed("A2_R2"));
            Assert.AreEqual("B1_X", g.PartnerOf("A1_X"), "the fixed link across zones is untouched");
            Assert.IsFalse(g.IsCut("A1_Cut"));
            Assert.IsFalse(g.IsCut("B1_Cut"), "the cut pair belongs to zone A");
            Assert.IsTrue(g.IsSealed("B1_Cut"));
            Assert.IsTrue(g.IsPowered("A1_X"));

            Assert.AreEqual(bBefore, State(g, zoneB), "zone B is exactly as it was");
            CollectionAssert.AreEqual(bEdgesBefore, EdgesTouching(g, zoneB.Where(id => id != "B1_X").ToList()));
            Assert.IsTrue(g.Sockets.All(s => s.IsDiscovered), "discovery is kept");

            // Fold order: A's restored fold first (it is from the level start), then B's untouched folds in order.
            CollectionAssert.AreEqual(new[] { "A1_F|A2_F", "B1_F|B2_F", "B1_F2|B2_F2" }, Folds(g));

            // The same events a full Restore raises: power per changed socket, then one empty ConnectionsChanged.
            Assert.AreEqual(1, events.Connections);
            Assert.AreEqual(1, events.Powered, "only A1_X changed power");
            Assert.AreEqual(0, events.Folds + events.Cuts + events.Discovered + events.Applying);
        }

        [Test]
        public void ResetSockets_RaisesTheSameEventKindsAsRestore()
        {
            RoomGraph full = Scrambled(out RoomGraph.Snapshot fullInitial);
            var fullEvents = new EventCounts(full);
            ConnectResult fullResult = null;
            full.ConnectionsChanged += r => fullResult = r;
            full.Restore(fullInitial);

            RoomGraph zoned = Scrambled(out RoomGraph.Snapshot zonedInitial);
            var zonedEvents = new EventCounts(zoned);
            ConnectResult zonedResult = null;
            zoned.ConnectionsChanged += r => zonedResult = r;
            zoned.ResetSockets(zoned.Sockets.Select(s => s.SocketId), zonedInitial);

            Assert.AreEqual(fullEvents.Connections, zonedEvents.Connections);
            Assert.AreEqual(fullEvents.Powered, zonedEvents.Powered);
            Assert.AreEqual(0, zonedEvents.Folds + zonedEvents.Cuts + zonedEvents.Applying);
            Assert.IsTrue(zonedResult.Succeeded);
            Assert.IsEmpty(zonedResult.Removed);
            Assert.AreEqual(fullResult.Rejection, zonedResult.Rejection);

            // Resetting every socket equals a full Restore except discovery.
            CollectionAssert.AreEqual(Edges(full), Edges(zoned));
            CollectionAssert.AreEqual(Folds(full), Folds(zoned));
            Assert.AreEqual(State(full, full.Sockets.Select(s => s.SocketId)).Replace("discovered=False", "discovered=True"),
                State(zoned, zoned.Sockets.Select(s => s.SocketId)));
            Assert.IsTrue(zoned.Sockets.All(s => s.IsDiscovered));
        }

        [Test]
        public void ResetSockets_EmptySetChangesNothing_ButStillRaisesConnectionsChanged()
        {
            RoomGraph g = Scrambled(out RoomGraph.Snapshot initial);
            string before = State(g, g.Sockets.Select(s => s.SocketId));
            string[] folds = Folds(g);
            var events = new EventCounts(g);
            g.ResetSockets(new string[0], initial);
            Assert.AreEqual(before, State(g, g.Sockets.Select(s => s.SocketId)));
            CollectionAssert.AreEqual(folds, Folds(g));
            Assert.AreEqual(1, events.Connections);
            Assert.AreEqual(0, events.Powered);
            Assert.Throws<ArgumentNullException>(() => g.ResetSockets(null, initial));
            Assert.Throws<ArgumentNullException>(() => g.ResetSockets(new string[0], null));
        }

        [Test]
        public void ResetSockets_ThenFoldInThatZone_UsesTheRestoredFoldAsOldest()
        {
            RoomGraph g = Scrambled(out RoomGraph.Snapshot initial);
            g.ResetSockets(g.SocketsInZone("A"), initial);
            // Discovery survived, so a new fold in A works at once and evicts A's restored fold.
            FoldResult result = g.Fold("A1_F2", "A2_F2");
            Assert.IsTrue(result.Succeeded);
            CollectionAssert.AreEqual(new[] { new DoorConnection("A1_F", "A2_F") }, result.Unfolded);
        }

        // ---- Export / Import ----

        [Test]
        public void ExportImport_RoundTripsThroughJsonUtility()
        {
            RoomGraph g = Scrambled(out _);
            RoomGraph.Snapshot snapshot = g.TakeSnapshot();
            RoomGraph.SnapshotData data = g.Export(snapshot);
            string json = JsonUtility.ToJson(data);

            RoomGraph.SnapshotData parsed = JsonUtility.FromJson<RoomGraph.SnapshotData>(json);
            Assert.AreEqual(json, JsonUtility.ToJson(parsed));
            RoomGraph.Snapshot imported = g.Import(parsed);
            Assert.AreEqual(json, JsonUtility.ToJson(g.Export(imported)), "export -> json -> import -> export is stable");

            // Applying it to a fresh graph reproduces the state, fold order included.
            RoomGraph fresh = RoomGraph.FromLayout(Level());
            fresh.Restore(fresh.Import(JsonUtility.FromJson<RoomGraph.SnapshotData>(json)));
            CollectionAssert.AreEqual(Edges(g), Edges(fresh));
            CollectionAssert.AreEqual(Folds(g), Folds(fresh));
            var all = g.Sockets.Select(s => s.SocketId).ToList();
            Assert.AreEqual(State(g, all), State(fresh, all));
            Assert.IsTrue(fresh.IsCut("B1_Cut"));
            CollectionAssert.AreEqual(new[] { "A1_Cut", "B1_Cut" }, data.cut);
        }

        [Test]
        public void Export_IsStablySorted()
        {
            RoomGraph g = Scrambled(out _);
            RoomGraph.SnapshotData data = g.Export(g.TakeSnapshot());
            CollectionAssert.IsOrdered(data.discovered, StringComparer.Ordinal);
            CollectionAssert.IsOrdered(data.powered, StringComparer.Ordinal);
            CollectionAssert.IsOrdered(data.links.Select(l => l.a), StringComparer.Ordinal);
            Assert.IsTrue(data.links.All(l => string.CompareOrdinal(l.a, l.b) < 0));
            CollectionAssert.AreEqual(Folds(g), data.folds.Select(f => $"{f.a}|{f.b}"), "folds keep eviction order");
        }

        [Test]
        public void Import_RejectsBadData()
        {
            RoomGraph g = DiscoveredGraph();
            RoomGraph.SnapshotData Good() => g.Export(g.TakeSnapshot());

            RoomGraph.SnapshotData unknown = Good();
            unknown.discovered.Add("Socket_Gone");
            Assert.Throws<FormatException>(() => g.Import(unknown));

            RoomGraph.SnapshotData reused = Good();
            reused.links.Add(new RoomGraph.SnapshotLink { a = "A1_R", b = "A2_R2" });
            Assert.Throws<FormatException>(() => g.Import(reused));

            RoomGraph.SnapshotData looseFold = Good();
            looseFold.folds.Add(new RoomGraph.SnapshotLink { a = "A1_F2", b = "A2_F2" });
            Assert.Throws<FormatException>(() => g.Import(looseFold));

            RoomGraph.SnapshotData halfCut = Good();
            halfCut.cut.Add("A1_Cut");
            Assert.Throws<FormatException>(() => g.Import(halfCut));

            Assert.Throws<ArgumentNullException>(() => g.Import(null));
            Assert.DoesNotThrow(() => g.Import(new RoomGraph.SnapshotData()));
        }
    }
}
