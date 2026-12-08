using System.IO;
using NullSpace.Rooms;
using NUnit.Framework;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Ch7 stage machinery §2: Stage doors in the room graph (CONNECT refuses them; only SetStageLink links them).</summary>
    public class StageSocketGraphTests
    {
        static RoomGraph Graph() =>
            RoomGraph.FromLayout(LevelLayout.FromJson(File.ReadAllText("Assets/_Project/Data/Levels/Sandbox_Opera_Slice_01.json")));

        [Test]
        public void StageDoors_ParseAsStageKind_StartUnlinked()
        {
            RoomGraph g = Graph();
            Assert.AreEqual(SocketKind.Stage, g.Socket("Socket_STAGE_Paint").Kind);
            Assert.AreEqual(SocketKind.Stage, g.Socket("Socket_FOY_Main").Kind);
            Assert.IsFalse(g.Socket("Socket_STAGE_Paint").IsReconfigurable);
            Assert.IsNull(g.PartnerOf("Socket_STAGE_Paint"));
        }

        [Test]
        public void Connect_RefusesStageDoors_StageOnly()
        {
            RoomGraph g = Graph();
            foreach (string id in new[] { "Socket_STAGE_Paint", "Socket_FOY_Main", "Socket_STAGE_R", "Socket_L13_R" }) g.Discover(id);
            g.SetEnabled("Socket_STAGE_Paint", true);
            Assert.AreEqual(ConnectRejection.StageOnly, g.CheckConnect("Socket_STAGE_R", "Socket_FOY_Main"));
            Assert.AreEqual(ConnectRejection.StageOnly, g.CheckConnect("Socket_STAGE_Paint", "Socket_FOY_Main"));
            Assert.AreEqual(ConnectRejection.None, g.CheckConnect("Socket_L13_R", "Socket_STAGE_R"), "red doors as before");
        }

        [Test]
        public void SetStageLink_ReplaceSemantics_AndSeal()
        {
            RoomGraph g = Graph();
            ConnectResult seen = null;
            g.ConnectionsChanged += r => seen = r;
            Assert.IsTrue(g.SetStageLink("Socket_STAGE_Paint", "Socket_FOY_Main"));
            Assert.AreEqual("Socket_FOY_Main", g.PartnerOf("Socket_STAGE_Paint"));
            Assert.AreEqual("Socket_STAGE_Paint", g.PartnerOf("Socket_FOY_Main"));
            Assert.IsNotNull(seen, "raises ConnectionsChanged like CONNECT");
            Assert.IsFalse(g.SetStageLink("Socket_STAGE_Paint", "Socket_FOY_Main"), "already so: no change");
            Assert.IsFalse(g.SetStageLink("Socket_STAGE_Paint", "Socket_STAGE_R"), "not a Stage door");
            Assert.IsFalse(g.SetStageLink("Socket_STAGE_R", null), "not a Stage door");
            RoomGraph.Snapshot snap = g.TakeSnapshot();
            Assert.IsTrue(g.SetStageLink("Socket_STAGE_Paint", null));
            Assert.IsNull(g.PartnerOf("Socket_STAGE_Paint"));
            Assert.IsNull(g.PartnerOf("Socket_FOY_Main"));
            g.Restore(snap);
            Assert.AreEqual("Socket_FOY_Main", g.PartnerOf("Socket_STAGE_Paint"), "snapshots carry Stage links");
        }
    }
}
