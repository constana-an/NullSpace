using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Robot for <c>Sandbox_Shaft_01</c> (Documentation/GDD/c4/Sandbox_Shaft_01_notes.md): the player's verb controllers,
    /// motor and box pushes, driven step by step by the test.
    /// </summary>
    public class ShaftRobot : C3CAutoplay
    {
        public const string Level = "Sandbox_Shaft_01";
        public override string LevelId => Level;
        public bool Ready { get; private set; }
        public bool Released { get; set; }
        public bool Failed => Passed == false;

        protected override IEnumerator Run()
        {
            Ready = true;
            while (!Released) yield return null;
            Pass();
        }

        public MovableBody TheBox => Box("Box_Ante");
        public IEnumerator Go(Vector3 feet, float tolerance = 0.12f) => MoveTo(feet, tolerance);
        public IEnumerator CrossInto(string socket, string room) => Cross(socket, room);
        public IEnumerator CutOpen(string socket) => CutPanel(socket, m_Graph.FrameOf(socket).Center);
        public IEnumerator Push(MovableBody box, Vector3 axis, Vector3 target) => PushBoxTo(box, axis, target);
    }

    /// <summary>
    /// Ch4 S6 rule extensions (Big-level systems design §6) on <c>Sandbox_Shaft_01</c>: X1 open doorway, X2 sun
    /// occlusion, a beam threading a rotatable cube's two small apertures, a sideways-gravity shaft, the zoned fall-out
    /// respawn, and no checkpoint save while not settled.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class ShaftSandboxPlayTests : LevelRobotFixture
    {
        protected override string SceneName => ShaftRobot.Level;

        // World coordinates (the notes): ANTE at the origin, SHAFT cell at (−12, 0, 0) (floor = its west wall, x = −14).
        static readonly Vector3 TopSpawn = new Vector3(-24f, 0f, -2.25f);
        static readonly Vector3 AboveSpawn = new Vector3(-6f, 6.5f, 19f);

        ShaftRobot m_Robot;
        readonly List<string> m_UnsettledSaves = new List<string>();

        static CheckpointDirector Checkpoints => Object.FindAnyObjectByType<CheckpointDirector>();
        static LightBeamSystem Beams => Object.FindAnyObjectByType<LightBeamSystem>();
        static LightSensor Sensor(string id) => Object.FindObjectsByType<LightSensor>(FindObjectsSortMode.None).Single(s => s.Id == id);
        static RoomShell Shell(string id) => Graph.Rooms.Single(r => r.RoomId == id);
        static PlayerGravity Gravity => Motor.GetComponent<PlayerGravity>();

        public override void TearDown()
        {
            if (m_Robot != null) Object.Destroy(m_Robot.gameObject);
            base.TearDown();
        }

        IEnumerator Begin(bool robot = true)
        {
            yield return LoadAndSettle();
            m_UnsettledSaves.Clear();
            // (f) Every save, whenever it happens in these tests, must come from a settled player.
            Checkpoints.Saved += id =>
            {
                if (Traversal.IsTransitioning || !Motor.IsGrounded || Motor.InStasis)
                    m_UnsettledSaves.Add($"{id} (transitioning {Traversal.IsTransitioning}, grounded {Motor.IsGrounded}, stasis {Motor.InStasis})");
            };
            if (!robot) yield break;
            var go = new GameObject("ShaftRobot");
            m_Robot = go.AddComponent<ShaftRobot>();
            yield return WaitUntil(() => m_Robot.Ready || m_Robot.Passed.HasValue, 3f);
            Assert.IsTrue(m_Robot.Ready, "robot started");
        }

        IEnumerator Do(IEnumerator step)
        {
            yield return step;
            Assert.IsFalse(m_Robot.Failed, "robot: " + m_Robot.FailReason);
        }

        /// <summary>Ends the robot's run (PASS) before the test ends, so its verdict never lands in the next test.</summary>
        IEnumerator ReleaseRobot()
        {
            m_Robot.Released = true;
            yield return WaitUntil(() => m_Robot.Passed.HasValue, 2f);
            Assert.AreEqual(true, m_Robot.Passed, "robot: " + m_Robot.FailReason);
            Object.Destroy(m_Robot.gameObject);
            m_Robot = null;
        }

        void AssertSettledSaves() => Assert.IsEmpty(m_UnsettledSaves, "saves while not settled: " + string.Join("; ", m_UnsettledSaves));

        static BeamTrace TraceFrom(string apertureId)
        {
            foreach (RoomShell room in Graph.Rooms)
                foreach (RoomAperture aperture in room.Apertures)
                {
                    if (aperture.Id != apertureId) continue;
                    Vector3 origin = room.transform.TransformPoint(aperture.LocalCenter);
                    return Beams.Traces.FirstOrDefault(t => t.Segments.Count > 0 && (t.Segments[0].From - origin).sqrMagnitude < 1e-4f);
                }
            return null;
        }

        static string StateText()
        {
            CheckpointDirector cp = Checkpoints;
            // Discovery is the player's knowledge (entering a room discovers its doors), not world state.
            string text = WorldSnapshot.Capture(Graph, MovableBody.All, cp.Layout, cp.LevelId, cp.LayoutHash, null, null, 0f, default)
                .StateText();
            return string.Join("\n", text.Split('\n').Where(l => !l.StartsWith("discovered ", System.StringComparison.Ordinal)));
        }

        // ---------------- Issue #46: walking over a 0.6 m floor grille ----------------

        [UnityTest]
        [AllowStuck("teleports into ABOVE for a walk test; the room's exits are not the point")]
        public IEnumerator FloorGrille_PlayerWalksStraightOverIt()
        {
            yield return Begin();
            RoomShell above = Shell("Room_ABOVE");
            Transform grate = above.CollisionRoot.Find(ApertureGrate.NamePrefix + "Gap_Above");
            Assert.IsNotNull(grate, "a player-only plate fills the 0.6 m grille");
            Assert.IsNotNull(grate.GetComponent<ApertureGrate>());
            Assert.IsFalse(grate.GetComponentInChildren<Renderer>(), "collider only");
            Assert.IsNull(Shell("Room_ANTE").CollisionRoot.Find(ApertureGrate.NamePrefix + "Sky_Ante"),
                "a 1.2 m aperture stays open");

            // Straight over the grille's centre line, west to east (Room_ABOVE floor at y 6.5, grille centre x -1.25, z 20.5).
            Motor.Teleport(new Vector3(-3.5f, 6.5f, 20.5f), Quaternion.LookRotation(Vector3.right));
            yield return WaitSeconds(0.4f);
            yield return Do(m_Robot.Go(new Vector3(1.0f, 6.5f, 20.5f)));
            Assert.AreEqual("Room_ABOVE", RoomName);
            Assert.AreEqual(6.5f, Motor.FeetPosition.y, 0.05f, "stayed on the floor");
            yield return ReleaseRobot();
        }

        // ---------------- (a) X1 ----------------

        [UnityTest]
        public IEnumerator OpenDoorway_CarriesPlayerBoxAndLight()
        {
            yield return Begin();
            Assert.IsTrue(G.IsOpenDoorway("Socket_Ante_o") && G.IsCut("Socket_Ante_o") && G.PartnerOf("Socket_Ante_o") == "Socket_Side_o");
            Assert.IsNull(GameObject.Find("CutPanel_Socket_Ante_o"), "an open doorway has no panel");
            Assert.IsNull(Graph.Rooms.Single(r => r.RoomId == "Room_ANTE").CollisionRoot.Find("CutPanel_Socket_Ante_o"));
            Assert.IsTrue(Sensor("Sensor_Side").IsActive, "the ANTE skylight lights SIDE's sensor through the doorway");
            Assert.AreEqual("Sensor_Side", TraceFrom("Sky_Ante")?.LitSensor);
            Assert.IsTrue(G.IsPowered("Socket_Top_e"));

            MovableBody box = m_Robot.TheBox;
            int traversals = Traversal.TraversalCount;
            yield return Do(m_Robot.Go(new Vector3(-0.8f, 0f, -1.2f)));
            yield return Do(m_Robot.Go(new Vector3(-0.3f, 0f, 0f), 0.08f));
            bool blocked = false;
            void Watch() { if (TraceFrom("Sky_Ante")?.LitSensor == null) blocked = true; }
            Beams.Recomputed += Watch;
            yield return Do(m_Robot.Push(box, Vector3.right, new Vector3(7f, box.transform.position.y, 0f)));
            Beams.Recomputed -= Watch;
            Assert.IsTrue(blocked, "the box in the doorway blocked the light on its way through");
            Assert.AreEqual("Room_SIDE", box.Room?.RoomId, "box pushed through the doorway");
            Assert.AreEqual("Room_SIDE", RoomName, "player walked through behind it");
            Assert.AreEqual(traversals, Traversal.TraversalCount, "no teleport traversal: a real opening");
            yield return WaitSeconds(0.4f);
            Assert.IsTrue(Sensor("Sensor_Side").IsActive, "light back on the sensor once the box is past it");
            Assert.IsTrue(G.IsOpenDoorway("Socket_Side_o"));
            yield return ReleaseRobot();
        }

        // ---------------- (b) X2 ----------------

        [UnityTest]
        public IEnumerator Occlusion_SkylightUnderARoom_IsDark_UntilThePathIsCutOpen()
        {
            yield return Begin();
            Assert.IsTrue(Beams.OcclusionEnabled);
            CollectionAssert.Contains(Beams.OccludedApertures, "Sky_Under", "OVER and OVERW sit on the sky line");
            Assert.IsNull(TraceFrom("Sky_Under"));
            Assert.IsFalse(Sensor("Sensor_Under").IsActive);
            Assert.IsFalse(G.IsPowered("Socket_Under_e"));
            Assert.IsNotNull(TraceFrom("Sky_OverW"), "OVERW's own skylight shines (nothing above it)");
            Assert.IsNull(TraceFrom("Sky_OverW").LitSensor, "its beam stops on the uncut wall panel");

            yield return Do(m_Robot.CrossInto("Socket_Ante_u", "Room_UNDER"));
            yield return Do(m_Robot.Go(new Vector3(-2.5f, 0f, -20f)));
            yield return Do(m_Robot.CrossInto("Socket_Under_w", "Room_OVERW"));
            yield return Do(m_Robot.Go(new Vector3(-6.5f, 4.5f, -20f)));
            yield return Do(m_Robot.CutOpen("Socket_OverW_c"));
            yield return WaitSeconds(0.4f);
            CollectionAssert.DoesNotContain(Beams.OccludedApertures, "Sky_Under", "cut wall opens the sky line");
            Assert.AreEqual("Sensor_Under", TraceFrom("Sky_Under")?.LitSensor);
            Assert.AreEqual("Sensor_Under", TraceFrom("Sky_OverW")?.LitSensor, "the real light now runs the same line");
            Assert.IsTrue(Sensor("Sensor_Under").IsActive);
            Assert.IsTrue(G.IsPowered("Socket_Under_e"));
            yield return ReleaseRobot();
        }

        // ---------------- (c) aperture pass-through ----------------

        [UnityTest]
        public IEnumerator Beam_ThreadsTheCubesTwoApertures_InExactlyOnePose()
        {
            yield return Begin(robot: false);
            RoomShell cube = Shell("Room_CUBE");
            Assert.AreNotEqual(RoomPose.Identity.Index, cube.Pose.Index, "starts in a pose that does not thread");
            float eastFace = cube.PivotWorld.x + cube.Edge * 0.5f + cube.WallThickness;
            var threading = new List<int>();
            foreach (RoomPose pose in RoomPose.All24)
            {
                cube.PlaceSavedPose(pose.Index, 0);
                Beams.Recompute(immediate: true);
                BeamTrace trace = TraceFrom("Sky_Above");
                Assert.IsNotNull(trace, "ABOVE's skylight always shines");
                Assert.AreEqual(1, trace.Segments.Count, "no door hops: the light goes straight through real holes");
                if (trace.Segments[0].To.x > eastFace) threading.Add(pose.Index);
                else Assert.Greater(trace.Segments[0].To.y, cube.PivotWorld.y - cube.Edge * 0.5f - cube.WallThickness - 0.01f,
                    $"pose {pose.Index}: blocked by the cube");
            }
            CollectionAssert.AreEqual(new[] { RoomPose.Identity.Index }, threading,
                "the line enters the top aperture and leaves the east one only in the authored pose");
            Assert.IsTrue(cube.ResetPose());
            Beams.Recompute(immediate: true);
        }

        // ---------------- (d) sideways-gravity shaft + (f) during traversal ----------------

        [UnityTest]
        public IEnumerator Shaft_SidewaysGravity_InAndOut_BothDoors_BothWays()
        {
            yield return Begin();
            CheckpointDirector cp = Checkpoints;
            Assert.AreEqual("cp_ante", cp.LastCheckpoint, "spawn stands on the anteroom checkpoint");

            // ANTE west door → shaft south door (side-lying, sill on the shaft floor): compatible, seamless.
            yield return Do(m_Robot.Go(new Vector3(-2.6f, 0f, 2f)));
            yield return Do(m_Robot.CrossInto("Socket_Ante_s", "Room_SHAFT"));
            Assert.IsTrue(Traversal.LastTraversalSeamless, "rigid map carries -Y onto the shaft's -X");
            Assert.Greater(Vector3.Dot(Motor.Up, Vector3.right), 0.99f, "standing on the shaft's west wall");
            Assert.Greater(Vector3.Dot(Gravity.Down, Vector3.left), 0.99f);
            yield return WaitUntil(() => Motor.IsGrounded, 2f);
            Assert.IsTrue(Motor.IsGrounded);

            // Along the shaft to its north door (upright): incompatible, gravity-first transition into TOP (−Y).
            yield return Do(m_Robot.Go(new Vector3(-14f, 9.6f, 0.6f)));
            bool sawBusyInside = false;
            int saves = cp.SaveCount;
            void Watch()
            {
                if (cp.InsideCheckpoint == "cp_top" && cp.Busy)
                {
                    sawBusyInside = true;
                    Assert.AreEqual(saves, cp.SaveCount, "no save on the checkpoint while the transition / landing runs");
                }
            }
            var watcher = m_Robot.StartCoroutine(WatchEveryFrame(Watch));
            yield return Do(m_Robot.CrossInto("Socket_Shaft_b", "Room_TOP"));
            Assert.IsFalse(Traversal.LastTraversalSeamless, "gravity changes: transition");
            Assert.Greater(Vector3.Dot(Motor.Up, Vector3.up), 0.99f);
            yield return WaitUntil(() => cp.SaveCount > saves, 3f);
            m_Robot.StopCoroutine(watcher);
            Assert.IsTrue(sawBusyInside, "the arrival put the feet in cp_top before the player was settled");
            Assert.AreEqual(saves + 1, cp.SaveCount);
            Assert.AreEqual("cp_top", cp.LastCheckpoint);

            // And back: TOP → shaft (transition, −X) → ANTE (seamless, −Y).
            yield return Do(m_Robot.CrossInto("Socket_Top_s", "Room_SHAFT"));
            Assert.Greater(Vector3.Dot(Motor.Up, Vector3.right), 0.99f);
            yield return Do(m_Robot.Go(new Vector3(-14f, 2.1f, -0.6f)));
            yield return Do(m_Robot.CrossInto("Socket_Shaft_a", "Room_ANTE"));
            Assert.IsTrue(Traversal.LastTraversalSeamless);
            Assert.Greater(Vector3.Dot(Motor.Up, Vector3.up), 0.99f);
            yield return Do(m_Robot.Go(new Vector3(0f, 0f, -2.5f)));
            yield return WaitUntil(() => cp.LastCheckpoint == "cp_ante", 2f);
            Assert.AreEqual("cp_ante", cp.LastCheckpoint, "the anteroom checkpoint saves on the way back");
            AssertSettledSaves();
            yield return ReleaseRobot();
        }

        static IEnumerator WatchEveryFrame(System.Action check)
        {
            while (true)
            {
                check();
                yield return null;
            }
        }

        // ---------------- (e) fall-out respawn ----------------

        [UnityTest]
        public IEnumerator FallOut_ReturnsToTheZonesCheckpoint_WithoutTouchingTheWorld()
        {
            yield return Begin(robot: false);
            CheckpointDirector cp = Checkpoints;
            // Reach cp_top (zone Z1) and change some world state.
            Motor.Teleport(TopSpawn, Quaternion.identity);
            yield return WaitUntil(() => cp.LastCheckpoint == "cp_top", 2f);
            Assert.AreEqual("cp_top", cp.ReachedIn("Z1"));
            Assert.AreEqual(CutRejection.None, G.Cut("Socket_OverW_c"));
            yield return WaitSeconds(0.2f);
            string before = StateText();
            int saves = cp.SaveCount;

            // 25 m below the level: inside the 60 m spawn rule, outside the level box by more than the margin.
            Motor.Teleport(new Vector3(-10f, -26f, 0f), Quaternion.identity);
            yield return WaitUntil(() => cp.FallOutCount == 1, 1f);
            Assert.AreEqual(1, cp.FallOutCount);
            Assert.AreEqual("cp_top", cp.LastFallOutCheckpoint, "last checkpoint reached in the zone, not the level spawn");
            Assert.Less(Vector3.Distance(Motor.FeetPosition, TopSpawn), 0.1f);
            Assert.Greater(Vector3.Dot(Motor.Up, Vector3.up), 0.99f);
            yield return WaitSeconds(0.6f);
            Assert.AreEqual(before, StateText(), "no world state reset");
            Assert.AreEqual(saves, cp.SaveCount, "nothing saved: cp_top is already the saved checkpoint");

            // A zone whose checkpoint was never reached: its first checkpoint.
            Motor.Teleport(new Vector3(1f, 6.5f, 22f), Quaternion.identity); // ABOVE (Z2), off cp_above
            yield return WaitUntil(() => cp.CurrentZone == "Z2" && Motor.IsGrounded, 2f);
            Assert.AreEqual("Z2", cp.CurrentZone);
            Assert.IsNull(cp.ReachedIn("Z2"));
            Motor.Teleport(new Vector3(1f, -30f, 22f), Quaternion.identity);
            yield return WaitUntil(() => cp.FallOutCount == 2, 1f);
            Assert.AreEqual("cp_above", cp.LastFallOutCheckpoint);
            Assert.Less(Vector3.Distance(Motor.FeetPosition, AboveSpawn), 0.1f);
            yield return WaitUntil(() => cp.LastCheckpoint == "cp_above", 2f);
            Assert.AreEqual(saves + 1, cp.SaveCount, "standing settled on a new checkpoint saves once");
            Assert.AreEqual(before, StateText(), "still no world state change");
            AssertSettledSaves();
        }

        // ---------------- (f) airborne ----------------

        [UnityTest]
        public IEnumerator Checkpoint_NoSaveWhileAirborne_SavesOnceLanded()
        {
            yield return Begin(robot: false);
            CheckpointDirector cp = Checkpoints;
            int saves = cp.SaveCount;
            Motor.Teleport(TopSpawn + Vector3.up * 1.2f, Quaternion.identity); // feet inside cp_top's 2.5 m volume
            yield return null;
            bool sawAirborneInside = false;
            float end = RobotTime + 2f;
            while (!Motor.IsGrounded && RobotTime < end)
            {
                if (cp.InsideCheckpoint == "cp_top") sawAirborneInside = true;
                Assert.AreEqual(saves, cp.SaveCount, "no save in mid-air");
                yield return null;
            }
            Assert.IsTrue(sawAirborneInside, "the feet were in the volume while falling");
            yield return WaitUntil(() => cp.SaveCount > saves, 1f);
            Assert.AreEqual(saves + 1, cp.SaveCount);
            Assert.AreEqual("cp_top", cp.LastCheckpoint);
            AssertSettledSaves();
        }
    }
}
