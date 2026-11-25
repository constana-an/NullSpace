using System.Collections;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Ch5 art sample <c>Sandbox_Boullee_02</c> (Boullee_v1, compiled rooms) driven by real input: anteroom → dome hall
    /// → bridge hall (raised door onto the near bank) → one turn at Crank_B (grab, hold D to 4°: the pillar's shadow
    /// spans the chasm; the merge with main made M_B a continuous mirror, yawRange [-60, 52], bridge window
    /// [-50.25, 42.5] in the Python model, so the old step 1 yaw 4° is inside it) → walk the shadow → far-bank door → EXIT.
    /// No fall, no stuck (fixture TearDown).
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class BoulleeSamplePlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Sandbox_Boullee_02";

        static readonly Vector3 BRoom = new Vector3(-34f, 0f, -40f);
        static Vector3 B(float x, float z) => BRoom + new Vector3(x, 8f, z);

        static MirrorSystem System => MirrorSystem.Find();
        static MirrorController Mirror => System.Mirror("M_B");
        static ShadowSurface Surface => System.Surface("S_B");
        static MirrorCrank Crank => Object.FindObjectsByType<MirrorCrank>(FindObjectsSortMode.None).First(c => c.Id == "Crank_B");

        const float BridgeYaw = 4f; // the old step 1, inside the bridge window [-50.25, 42.5]

        static readonly Vector3[] Bridge = { B(1.4f, -5.6f), B(1.5f, -2.5f), B(1.5f, 0f), B(1.5f, 2.5f), B(1.5f, 5f) };

        void AssertOnSheet(string where)
        {
            Assert.AreEqual(8f, Motor.FeetPosition.y, 0.12f, $"{where}: feet on the bridge level (at {Motor.FeetPosition})");
            Assert.AreEqual(0, System.FallCount, $"{where}: never fell into the pit");
        }

        [UnityTest]
        public IEnumerator SampleRoute_AnteroomHallCrankBridgeExit()
        {
            yield return LoadAndSettle();
            Assert.AreEqual("Room_A", RoomName);
            Assert.IsTrue(Mirror.IsContinuous);
            Assert.AreEqual(-60f, Mirror.Yaw, 1e-3f);
            Assert.IsFalse(Surface.IsSolidAt(B(1.5f, 0f)), "no bridge over the chasm at the start");

            // anteroom → dome hall (H_01), across the hall floor → H_02
            yield return WalkThrough(new Vector3(-34f, 0f, 6f), 1);
            Assert.AreEqual("Room_H", RoomName);
            yield return WalkTo(new Vector3(-1.5f, 0f, 7.5f));
            yield return WalkTo(new Vector3(2.6f, 0f, 8.2f));
            yield return WalkThrough(new Vector3(2.6f, 0f, 14f), 2);
            Assert.AreEqual("Room_B", RoomName);
            AssertOnSheet("near bank");

            // the crank by the mirror pedestal: one turn
            yield return WalkTo(B(-1.5f, -7.1f), 0.25f);
            yield return AimAt(Crank.transform.position);
            Assert.AreSame(Crank, Motor.GetComponent<InteractionController>().CurrentTarget, "crosshair on Crank_B");
            yield return Tap(m_Keyboard.eKey);
            Assert.IsTrue(Mirror.IsCranking, "Crank_B grabbed");
            Press(m_Keyboard.dKey);
            yield return WaitUntil(() => Mirror.Yaw >= BridgeYaw, 8f);
            Release(m_Keyboard.dKey);
            yield return null;
            yield return Tap(m_Keyboard.eKey);
            Assert.IsFalse(Mirror.IsCranking, "E lets go");
            Assert.AreEqual(BridgeYaw, Mirror.CommittedYaw, 1.5f, "one turn to the old step 1 yaw");
            Camera.SetPitch(0f);
            foreach (Vector3 p in Bridge)
                Assert.IsTrue(Surface.IsSolidAt(p), $"bridge yaw: shadow solid at {p}");

            // over the shadow bridge to the far bank
            for (int k = 0; k < Bridge.Length; k++)
            {
                yield return WalkTo(Bridge[k], 0.3f);
                AssertOnSheet($"bridge {k}");
            }
            yield return WalkTo(B(1.5f, 9f));
            AssertOnSheet("far bank");
            yield return WalkThrough(B(1.5f, 16f), 3);
            Assert.AreEqual("Room_E", RoomName);
            yield return WalkOntoGoal();
            Assert.AreEqual(0, System.FallCount);
            Assert.AreEqual(1, Mirror.TurnCount);
        }
    }
}
