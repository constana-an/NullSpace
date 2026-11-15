using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Ch4 §4 room culling on the 60-room <c>Sandbox_Scale_01</c> (<c>"culling": true</c>): hidden rooms only stop
    /// rendering (colliders, sensors, beams keep working), the set follows the player through doors, zone reset and
    /// checkpoint load, and <c>-noroomcull</c> renders everything.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class RoomVisibilityPlayTests : LevelRobotFixture
    {
        const string Level = "Sandbox_Scale_01";
        protected override string SceneName => Level;

        static RoomVisibility Cull => Object.FindAnyObjectByType<RoomVisibility>();
        static LevelLayout Layout => LevelLayout.FromJson(Graph.LevelJson.text);
        static CheckpointDirector Checkpoints => Object.FindAnyObjectByType<CheckpointDirector>();

        public override void TearDown()
        {
            RoomVisibility.ArgsOverride = null;
            base.TearDown();
        }

        static RoomShell Shell(string id) => Graph.Rooms.Single(r => r.RoomId == id);

        /// <summary>Every room renders iff it is in the visible set; boxes follow the room they are in.</summary>
        static void AssertConsistent(string context)
        {
            RoomVisibility cull = Cull;
            string room = RoomName;
            Assert.IsTrue(cull.VisibleIds.Contains(room), $"{context}: the player's room {room} renders");
            foreach (RoomShell shell in Graph.Rooms)
            {
                bool visible = cull.VisibleIds.Contains(shell.RoomId);
                foreach (Renderer r in shell.GetComponentsInChildren<Renderer>(true))
                    Assert.AreEqual(!visible, r.forceRenderingOff, $"{context}: {shell.RoomId}/{r.name} visible={visible}");
                foreach (Light l in shell.GetComponentsInChildren<Light>(true))
                    Assert.AreEqual(visible, l.enabled, $"{context}: light {shell.RoomId}/{l.name}");
            }
            foreach (MovableBody body in Object.FindObjectsByType<MovableBody>(FindObjectsSortMode.None))
            {
                RoomShell bodyRoom = body.Room;
                bool visible = bodyRoom == null || cull.VisibleIds.Contains(bodyRoom.RoomId);
                foreach (Renderer r in body.GetComponentsInChildren<Renderer>(true))
                    Assert.AreEqual(!visible, r.forceRenderingOff, $"{context}: box {body.name} in {bodyRoom?.RoomId}");
            }
        }

        static IEnumerator TeleportInto(string roomId)
        {
            RoomLayout room = Layout.Room(roomId);
            Motor.Teleport(room.position + new Vector3(0.6f, 0f, room.size.z > 6f ? -2.5f : -0.6f), Quaternion.identity);
            yield return WaitUntil(() => Graph.PlayerRoom != null && Graph.PlayerRoom.RoomId == roomId, 1f);
            yield return null;
            Assert.AreEqual(roomId, RoomName);
        }

        /// <summary>Scene path of every collider → "enabled and active" count / total (same-named siblings pooled).</summary>
        static Dictionary<string, string> ColliderState()
        {
            var on = new Dictionary<string, int>();
            var all = new Dictionary<string, int>();
            foreach (Collider c in Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                string path = c.name;
                for (Transform t = c.transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
                path += "#" + c.GetType().Name;
                all[path] = all.TryGetValue(path, out int n) ? n + 1 : 1;
                on[path] = (on.TryGetValue(path, out int k) ? k : 0) + (c.enabled && c.gameObject.activeInHierarchy ? 1 : 0);
            }
            return all.ToDictionary(p => p.Key, p => $"{on[p.Key]}/{p.Value}");
        }

        static Dictionary<string, bool> PowerState() => G.Sockets.ToDictionary(s => s.SocketId, s => G.IsPowered(s.SocketId));

        static List<string> BeamSegments() => Object.FindAnyObjectByType<LightBeamSystem>().Traces
            .Select(t => $"{t.LitSensor}:" + string.Join(";", t.Segments.Select(seg => $"{seg.RoomId}|{seg.From:F3}|{seg.To:F3}")))
            .ToList();

        [UnityTest]
        public IEnumerator HiddenRooms_StopRendering_ButKeepEveryCollider()
        {
            RoomVisibility.ArgsOverride = new[] { RoomVisibility.DisableArgument };
            yield return LoadAndSettle();
            Assert.IsFalse(Cull.Enabled);
            Dictionary<string, string> collidersOff = ColliderState();
            RoomVisibility.ArgsOverride = null;

            yield return LoadAndSettle();
            RoomVisibility cull = Cull;
            Assert.IsNotNull(cull, "culling: true bakes a RoomVisibility table");
            Assert.IsTrue(cull.Enabled);
            Assert.AreEqual(60, cull.Entries.Count);
            Assert.Greater(cull.HiddenRoomCount, 0, $"something is hidden from {RoomName}: {cull.Describe()}");
            AssertConsistent("start");
            CollectionAssert.AreEquivalent(collidersOff, ColliderState(),
                "every collider (enabled and active) is the same with and without culling");
            foreach (RoomShell shell in Graph.Rooms.Where(r => !cull.VisibleIds.Contains(r.RoomId)))
                Assert.IsTrue(shell.gameObject.activeInHierarchy, shell.RoomId);
        }

        [UnityTest]
        public IEnumerator WalkingThroughADoor_SwitchesTheSetOnTheSameFrame()
        {
            yield return LoadAndSettle();
            RoomVisibility cull = Cull;
            Assert.AreEqual("Room_F1COR", RoomName);
            var sameFrame = new List<string>();
            void OnTraversed(string a, string b, TraversalResult r)
            {
                RoomShell exit = Graph.RoomOf(b);
                sameFrame.Add($"{exit.RoomId}:{cull.VisibleIds.Contains(exit.RoomId)}");
            }
            Traversal.Traversed += OnTraversed;
            try
            {
                yield return WalkThrough(new Vector3(17f, 0f, 0f), 1);
            }
            finally { Traversal.Traversed -= OnTraversed; }
            CollectionAssert.AreEqual(new[] { "Room_F1C2:True" }, sameFrame,
                "the room behind the door renders on the traversal frame (seamless pass)");
            Assert.AreEqual("Room_F1C2", RoomName);
            CollectionAssert.IsSubsetOf(cull.SetOf("Room_F1C2"), cull.VisibleIds.ToList());
            CollectionAssert.AreEquivalent(RoomVisibility.VisibleFor(SetsOf(cull), Graph.Rooms.Select(r => r.RoomId), true,
                "Room_F1C2", "Room_F1C2"), cull.VisibleIds);
            AssertConsistent("after the door");
        }

        static Dictionary<string, HashSet<string>> SetsOf(RoomVisibility cull) =>
            cull.Entries.ToDictionary(e => e.roomId, e => new HashSet<string>(e.visible) { e.roomId });

        [UnityTest]
        public IEnumerator SensorInAHiddenRoom_StillPowersItsDoor_AndBeamsMatchUnculled()
        {
            RoomVisibility.ArgsOverride = new[] { RoomVisibility.DisableArgument };
            yield return LoadAndSettle();
            yield return TeleportInto("Room_F1C0");
            yield return WaitSeconds(0.3f);
            Dictionary<string, bool> powerOff = PowerState();
            List<string> beamsOff = BeamSegments();
            Assert.IsTrue(G.IsPowered("Socket_F6_C0_n"), "the sun lights Sensor_F6_C0 through its skylight");
            RoomVisibility.ArgsOverride = null;

            yield return LoadAndSettle();
            yield return TeleportInto("Room_F1C0");
            yield return WaitSeconds(0.3f);
            Assert.IsFalse(Cull.VisibleIds.Contains("Room_F6C0"), $"F6C0 hidden from F1C0 ({Cull.Describe()})");
            Assert.IsTrue(Shell("Room_F6C0").GetComponentsInChildren<Renderer>(true).All(r => r.forceRenderingOff));
            Assert.IsTrue(G.IsPowered("Socket_F6_C0_n") && G.IsPowered("Socket_F6_Cor_s0"),
                "a sensor in a hidden room still powers its doors");
            CollectionAssert.AreEquivalent(powerOff, PowerState(), "power is the same with culling on and off");
            CollectionAssert.AreEquivalent(beamsOff, BeamSegments(), "beam traces are the same with culling on and off");

            // keeps simulating while hidden: a full reset recomputes power from the beams
            int resets = Puzzle.ResetCount;
            Puzzle.RequestReset();
            yield return WaitUntil(() => Puzzle.ResetCount > resets && Puzzle.State == PuzzleState.Playing, 3f);
            yield return TeleportInto("Room_F1C0");
            yield return WaitSeconds(0.3f);
            Assert.IsFalse(Cull.VisibleIds.Contains("Room_F6C0"));
            Assert.IsTrue(G.IsPowered("Socket_F6_C0_n"), "powered again after a reset while hidden");
            AssertConsistent("after reset");
        }

        [UnityTest]
        public IEnumerator ZoneReset_AndCheckpointLoad_LeaveAConsistentSet()
        {
            yield return LoadAndSettle();
            yield return TeleportInto("Room_F1C4");
            AssertConsistent("F1C4");
            int zoneResets = Puzzle.ZoneResetCount;
            Puzzle.RequestZoneReset();
            yield return WaitUntil(() => Puzzle.ZoneResetCount > zoneResets && Puzzle.State == PuzzleState.Playing, 3f);
            yield return WaitSeconds(0.2f);
            Assert.AreEqual("Room_F1COR", RoomName, "zone reset lands on cp_z1");
            AssertConsistent("after zone reset");

            // save at cp_z2 (second floor corridor), reload: the checkpoint load puts the player there
            CheckpointLayout cp2 = Layout.Zone("Z2").checkpoints[0];
            RoomLayout cpRoom = Layout.Room(cp2.roomId);
            int saves = Checkpoints.SaveCount;
            Motor.Teleport(cpRoom.position + cp2.spawn, Quaternion.identity);
            yield return WaitUntil(() => Checkpoints.SaveCount > saves, 3f);
            Assert.AreEqual("cp_z2", Checkpoints.LastCheckpoint, "saved at cp_z2");
            yield return LoadAndSettle();
            Assert.AreEqual("cp_z2", Checkpoints.LoadedCheckpoint);
            Assert.AreEqual(cp2.roomId, RoomName);
            AssertConsistent("after checkpoint load");
            Assert.IsTrue(Cull.VisibleIds.Contains(cp2.roomId));
            CollectionAssert.AreEquivalent(RoomVisibility.VisibleFor(SetsOf(Cull), Graph.Rooms.Select(r => r.RoomId), true,
                cp2.roomId, cp2.roomId), Cull.VisibleIds, "the set of the checkpoint's room, not of the room before");
        }

        [UnityTest]
        public IEnumerator NoRoomCull_RendersEverything()
        {
            RoomVisibility.ArgsOverride = new[] { RoomVisibility.DisableArgument };
            yield return LoadAndSettle();
            Assert.IsFalse(Cull.Enabled);
            Assert.AreEqual(0, Cull.HiddenRoomCount);
            Assert.AreEqual(60, Cull.VisibleIds.Count);
            yield return TeleportInto("Room_F1C0");
            Assert.AreEqual(0, Cull.HiddenRoomCount);
            Assert.IsFalse(Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Any(r => r.forceRenderingOff
                && r.GetComponentInParent<RoomShell>() != null), "no room renderer is hidden");

            Cull.Enabled = true; // switching on at runtime applies at once
            Assert.Greater(Cull.HiddenRoomCount, 0);
            AssertConsistent("switched on");
            Cull.Enabled = false;
            Assert.AreEqual(0, Cull.HiddenRoomCount);
        }
    }
}
