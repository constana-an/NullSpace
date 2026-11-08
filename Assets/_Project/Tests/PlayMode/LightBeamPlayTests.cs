using System.Collections;
using System.Linq;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LightBeamPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Sandbox_Beam_01";
        static LightBeamSystem Beams => Object.FindAnyObjectByType<LightBeamSystem>();
        static LightSensor Sensor(string id) => Object.FindObjectsByType<LightSensor>(FindObjectsSortMode.None).Single(s => s.Id == id);
        static RoomShell Cube => Graph.Rooms.Single(r => r.RoomId == "Room_B");
        static MovableBody Box => MovableBody.All.Single(b => b.Id == "Box_A");
        static readonly Vector3 BlockPosition = new Vector3(-.8f,.51f,-14.3f);
        UiLanguage m_Language;

        public override void Setup()
        {
            base.Setup();
            m_Language = UiText.Language;
            UiText.Language = UiLanguage.English;
        }
        public override void TearDown()
        {
            UiText.Language = m_Language;
            base.TearDown();
        }

        static void PlaceBox(Vector3 center)
        {
            Box.transform.position = center;
            Physics.SyncTransforms();
        }

        static IEnumerator InCube()
        {
            Motor.Teleport(new Vector3(0,0,-.5f),Quaternion.identity);
            Traversal.ResetState();
            yield return WaitSeconds(.3f);
            Assert.AreEqual("Room_B",RoomName);
        }

        [UnityTest]
        public IEnumerator Start_PowersDoor_ListsLocalSensorsInBothLanguages_VisualsHaveNoCollision()
        {
            yield return LoadAndSettle();
            Assert.IsTrue(Sensor("A_Floor").IsActive);
            Assert.IsFalse(Sensor("B_Pose").IsActive);
            Assert.IsTrue(Sensor("D_Far").IsActive);
            Assert.IsTrue(Graph.IsTraversable("Socket_A_01"));
            Assert.IsFalse(Graph.IsTraversable("Socket_B_02"));
            Assert.AreEqual("A_Floor",Graph.PoweredBy("Socket_A_01"));
            Assert.AreEqual("LightBeams",Beams.name);
            Assert.Greater(Beams.Traces.Count,0);
            Assert.AreEqual(0,Beams.GetComponentsInChildren<Collider>(true).Length);
            Assert.IsNotNull(Beams.transform.Find("LightBeam_Sky_A_0").GetComponent<MeshRenderer>());
            Assert.IsNotNull(Beams.transform.Find("LightBeam_Sky_A_Hit").GetComponent<MeshRenderer>());
            Assert.AreEqual("Universal Render Pipeline/Unlit",Sensor("A_Floor").GetComponent<Renderer>().sharedMaterial.shader.name);
            yield return Tap(m_Keyboard.tabKey);
            yield return WaitSeconds(.2f);
            StringAssert.Contains(UiText.Get("scanner.lightOn","A_Floor","A_01"),Scanner.Text);
            StringAssert.DoesNotContain("B_Pose",Scanner.Text);
            UiText.Language = UiLanguage.Chinese;
            yield return null;
            StringAssert.Contains(UiText.Get("scanner.lightOn","A_Floor","A_01"),Scanner.Text);
        }

        [UnityTest]
        public IEnumerator BoxInBeam_UnpowersWithinPointThreeSeconds_RemovalRepowersAndLogsOnlyEdges()
        {
            yield return LoadAndSettle();
            Assert.IsTrue(Sensor("A_Floor").IsActive, "lit from the first frame (no start-up debounce)");
            int changes = 0;
            Sensor("A_Floor").ActiveChanged += (_, __) => changes++;
            PlaceBox(BlockPosition);
            yield return WaitUntil(() => !Sensor("A_Floor").IsActive,.3f);
            Assert.IsFalse(Sensor("A_Floor").IsActive);
            Assert.IsFalse(Graph.IsTraversable("Socket_A_01"));
            StringAssert.Contains("[Playtest] beam level=Sandbox_Beam_01 sensor=A_Floor lit=0",Log.LastLine);
            yield return WaitSeconds(.2f);
            Assert.AreEqual(1,changes);
            PlaceBox(new Vector3(1,.51f,-14.3f));
            yield return WaitUntil(() => Sensor("A_Floor").IsActive,.3f);
            Assert.IsTrue(Sensor("A_Floor").IsActive);
            Assert.IsTrue(Graph.IsTraversable("Socket_A_01"));
            StringAssert.Contains("sensor=A_Floor lit=1",Log.LastLine);
            Assert.AreEqual(2,changes);
        }

        [UnityTest]
        public IEnumerator RealKeyboardPush_CutsBeamAndThenClearsIt()
        {
            yield return LoadAndSettle();
            Motor.Teleport(new Vector3(-3.4f,0,-14.3f),Quaternion.Euler(0,90,0));
            yield return WaitSeconds(.3f);
            Press(m_Keyboard.wKey);
            yield return WaitUntil(() => !Sensor("A_Floor").IsActive,4f);
            Assert.IsFalse(Sensor("A_Floor").IsActive,"pushing the box across the ray blocks it");
            Assert.IsFalse(G.IsPowered("Socket_A_01"));
            yield return WaitUntil(() => Sensor("A_Floor").IsActive,4f);
            Release(m_Keyboard.wKey);
            yield return null;
            Assert.IsTrue(Sensor("A_Floor").IsActive,"continuing the push takes the box out of the ray");
            Assert.Greater(Box.transform.position.x,0f);
        }

        [UnityTest]
        public IEnumerator RotateByInput_LightsOnlyOnePose_HoldsAllStatesAndTracesUntilCommit()
        {
            yield return LoadAndSettle();
            yield return InCube();
            for (int turn = 0; turn < 4; turn++)
            {
                yield return Tap(m_Keyboard.qKey);
                Assert.AreEqual(RotateMode.Preview,Rotation.Mode);
                if (Rotation.Direction != 1) yield return Tap(m_Keyboard.dKey);
                bool held = Sensor("B_Pose").IsActive;
                bool heldA = Sensor("A_Floor").IsActive;
                int evaluations = 0;
                System.Action count = () => evaluations++;
                Beams.Recomputed += count;
                yield return Tap(m_Keyboard.rKey);
                Assert.AreEqual(RotateMode.Rotating,Rotation.Mode);
                int atBegin = evaluations;
                if (turn == 0) PlaceBox(BlockPosition);
                BeamTrace heldTrace = Beams.Traces.First();
                float end = RobotTime + 3f;
                while (Rotation.Mode == RotateMode.Rotating && RobotTime < end)
                {
                    Assert.AreEqual(held,Sensor("B_Pose").IsActive);
                    Assert.AreEqual(heldA,Sensor("A_Floor").IsActive,"all rooms hold their sensor state");
                    Assert.AreEqual(atBegin,evaluations,"no evaluation during a transaction");
                    Assert.AreSame(heldTrace,Beams.Traces.First());
                    Beams.Recompute(immediate:true); // even explicit/reset-style requests must respect the lock
                    Assert.AreEqual(atBegin,evaluations);
                    yield return null;
                }
                Beams.Recomputed -= count;
                Assert.AreEqual(RotateMode.Idle,Rotation.Mode);
                Assert.Greater(evaluations,atBegin,"commit recomputes");
                yield return WaitSeconds(.2f);
                Assert.AreEqual(turn == 0,Sensor("B_Pose").IsActive);
                Assert.AreEqual(turn == 0,Graph.IsTraversable("Socket_B_02"));
                Assert.IsFalse(Sensor("A_Floor").IsActive,"the new obstruction is evaluated after commit");
            }
        }

        [UnityTest]
        public IEnumerator ConnectedDoor_LightsFarSensorWhileUnpowered_HeldOrSealedDoorBlocks()
        {
            yield return LoadAndSettle();
            Graph.SetHeldClosed("Socket_D_01",true);
            yield return WaitSeconds(.2f);
            Assert.IsFalse(Sensor("D_Far").IsActive);
            Assert.IsFalse(G.IsPowered("Socket_C_02"));
            Graph.SetHeldClosed("Socket_D_01",false);
            Graph.SetForcedSolid("Socket_C_02",true); // body rearming does not block light either
            var world = new PhysicsBeamWorld(Graph,Object.FindObjectsByType<LightSensor>(FindObjectsSortMode.None));
            RoomShell c = Graph.Rooms.Single(r => r.RoomId == "Room_C");
            BeamTrace trace = LightBeamSolver.Trace(c.transform.TransformPoint(c.Apertures[0].LocalCenter),new Vector3(.35f,-1,.2f),world);
            Assert.AreEqual("D_Far",trace.LitSensor,"no power/traversability dependency");
            Assert.AreEqual(2,trace.Segments.Count);
            Assert.AreEqual("Room_C",trace.Segments[0].RoomId); Assert.AreEqual("Room_D",trace.Segments[1].RoomId);
            yield return WaitSeconds(.2f);
            Assert.IsTrue(Sensor("D_Far").IsActive);
            RoomGraph.Snapshot initial = G.TakeSnapshot();
            LevelLayout layout = LevelLayout.FromJson(Graph.LevelJson.text);
            layout.connections.RemoveAll(edge => edge.a == "Socket_C_02" || edge.b == "Socket_C_02");
            Graph.RestoreSnapshot(RoomGraph.FromLayout(layout).TakeSnapshot());
            Beams.Recompute();
            yield return WaitSeconds(.2f);
            Assert.IsFalse(Sensor("D_Far").IsActive,"a sealed membrane blocks");
            Assert.IsFalse(world.TryPassDoor("Socket_C_02",Vector3.zero,Vector3.forward,out _,out _));
            Graph.RestoreSnapshot(initial);
            yield return WaitSeconds(.2f);
            Assert.IsTrue(Sensor("D_Far").IsActive);
        }

        [UnityTest]
        public IEnumerator PlayerInBeam_DoesNotBlock_WhileOrdinaryFixtureDoes()
        {
            yield return LoadAndSettle();
            Motor.Teleport(new Vector3(-.8f,0,-14.3f),Quaternion.identity);
            Traversal.ResetState();
            yield return WaitSeconds(.25f);
            Assert.IsTrue(Sensor("A_Floor").IsActive);
            var blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                blocker.transform.position = BlockPosition + Vector3.up*1.5f;
                blocker.transform.localScale = Vector3.one*.8f;
                Physics.SyncTransforms();
                yield return WaitSeconds(.2f);
                Assert.IsFalse(Sensor("A_Floor").IsActive,"ordinary solid fixtures stop light");
                blocker.AddComponent<WindowGlass>();
                yield return WaitSeconds(.2f);
                Assert.IsTrue(Sensor("A_Floor").IsActive,"WindowGlass is ignored");
                Object.Destroy(blocker.GetComponent<WindowGlass>());
                yield return null;
                blocker.GetComponent<Collider>().isTrigger = true;
                yield return WaitSeconds(.2f);
                Assert.IsTrue(Sensor("A_Floor").IsActive,"triggers are ignored");
            }
            finally { Object.Destroy(blocker); }
        }

        [UnityTest]
        public IEnumerator Reset_RestoresBoxPoseAndPowerOnTheBlackFrame()
        {
            yield return LoadAndSettle();
            PlaceBox(BlockPosition);
            yield return WaitSeconds(.2f);
            yield return InCube();
            yield return RotateByInput(1);
            Assert.IsTrue(Sensor("B_Pose").IsActive); Assert.IsFalse(Sensor("A_Floor").IsActive);
            bool observed = false;
            Puzzle.PuzzleReset += () =>
            {
                observed = true;
                Assert.IsTrue(Sensor("A_Floor").IsActive);
                Assert.IsFalse(Sensor("B_Pose").IsActive);
                Assert.IsTrue(Sensor("D_Far").IsActive);
                Assert.IsTrue(G.IsPowered("Socket_A_01"));
                Assert.IsFalse(G.IsPowered("Socket_B_02"));
                Assert.AreEqual(Cube.InitialPose,Cube.Pose);
            };
            yield return ResetByKey();
            Assert.IsTrue(observed);
            Assert.Less(Vector3.Distance(Box.transform.position,new Vector3(-2.5f,.5f,-14.3f)),.03f);
            AssertAtSpawn(new Vector3(0,0,-16.5f),Vector3.forward);
        }

        [UnityTest]
        public IEnumerator Sandbox_SolvedByWalkingRotatingAndTraversingAllThreePoweredGates()
        {
            yield return LoadAndSettle();
            yield return WalkThrough(new Vector3(0,0,-9),1);
            Assert.AreEqual("Room_B",RoomName);
            yield return WalkTo(new Vector3(0,0,-.5f));
            Assert.IsFalse(G.IsPowered("Socket_B_02"));
            yield return RotateByInput(1);
            Assert.IsTrue(Sensor("B_Pose").IsActive);
            yield return WalkThrough(new Vector3(0,0,5),2);
            Assert.AreEqual("Room_C",RoomName);
            Assert.IsTrue(Sensor("D_Far").IsActive);
            yield return WalkThrough(new Vector3(19,0,0),3);
            Assert.AreEqual("Room_D",RoomName);
            yield return WalkOntoGoal();
            yield return WaitUntil(() => Puzzle.IsComplete,3f);
            Assert.IsTrue(Puzzle.IsComplete);
            Assert.AreEqual(1,Puzzle.Rotations); Assert.AreEqual(3,Puzzle.Traversals);
        }
    }
}
