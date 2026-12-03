using System.Collections;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Ch5 P2a: <c>Sandbox_Shadow_01</c> driven by real input. Near bank → turn Crank_Near to 37.5° (P1's shadow
    /// reaches the island) → walk the shadow → a grab from the bridge is refused → island → turn Crank_Island to
    /// −37.5° (P2's shadow reaches the far bank) → far bank → door → EXIT. Plus Reset / Undo, the pit, boxes as
    /// casters behind a kerb, and the light rule on a runtime surface.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class ShadowBridgePlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Sandbox_Shadow_01";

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

        static MirrorSystem System => MirrorSystem.Find();
        static MirrorController Mirror => System.Mirror("M_1");
        static ShadowSurface Surface => System.Surface("S_Chasm");
        static PitZone Pit => System.Pits[0];
        static PlayerInputController Input => Motor.GetComponent<PlayerInputController>();
        static Vector3 W(float x, float z) => new Vector3(x, 12f, z);
        static MirrorCrank Crank(string id) => Object.FindObjectsByType<MirrorCrank>(FindObjectsSortMode.None).First(c => c.Id == id);

        static readonly Vector3 MidBridge1 = W(0.83f, -3.5f);
        static readonly Vector3 MidBridge2 = W(-0.4f, 5.6f);

        IEnumerator TurnTo(string crank, float targetYaw, float timeout = 8f)
        {
            int turns = Mirror.TurnCount;
            yield return AimAt(Crank(crank).transform.position);
            Assert.AreSame(Crank(crank), Motor.GetComponent<InteractionController>().CurrentTarget, $"crosshair on {crank}");
            yield return Tap(m_Keyboard.eKey);
            Assert.IsTrue(Mirror.IsCranking, $"{crank} grabbed");
            bool up = targetYaw > Mirror.Yaw;
            var key = up ? m_Keyboard.dKey : m_Keyboard.aKey;
            Press(key);
            yield return WaitUntil(() => up ? Mirror.Yaw >= targetYaw - 1e-4f : Mirror.Yaw <= targetYaw + 1e-4f, timeout);
            Release(key);
            yield return null;
            Assert.IsTrue(up ? Mirror.Yaw >= targetYaw - 1e-3f : Mirror.Yaw <= targetYaw + 1e-3f,
                $"{crank} reached {targetYaw} (at {Mirror.Yaw})");
            yield return Tap(m_Keyboard.eKey);
            Assert.IsFalse(Mirror.IsCranking, "E lets go");
            Assert.AreEqual(turns + 1, Mirror.TurnCount);
            Camera.SetPitch(0f);
        }

        void AssertOnSurface(string where)
        {
            Assert.AreEqual(12f, Motor.FeetPosition.y, 0.12f, $"{where}: feet on the shadow plane (at {Motor.FeetPosition})");
            Assert.AreEqual(0, System.FallCount, $"{where}: never fell into the pit");
        }

        [UnityTest]
        public IEnumerator MainRoute_TurnWalkTheShadow_RefusedOnTheBridge_TurnAgain_Exit()
        {
            yield return LoadAndSettle();
            Assert.AreEqual(-37.5f, Mirror.Yaw, 1e-4f);
            Assert.IsFalse(Surface.IsSolidAt(MidBridge1), "no bridge to the island at the start");
            Assert.IsTrue(Surface.IsSolidAt(MidBridge2), "initial -37.5: P2's shadow already spans island → far bank");
            StuckWorld world = Object.FindAnyObjectByType<StuckDetector>().BuildWorld();
            Assert.IsTrue(world.Sockets["Socket_H_01"].Departable, "union of the range reaches the far-bank door (§3.3 estimate)");

            yield return WalkTo(W(3f, -11.3f));
            yield return TurnTo("Crank_Near", 37.5f);
            Assert.IsTrue(Surface.IsSolidAt(MidBridge1), "37.5: P1's shadow spans the chasm to the island");
            Assert.IsFalse(Surface.IsSolidAt(MidBridge2), "and P2's no longer reaches the far bank");
            Assert.Greater(Surface.ColliderCount, 0);
            StringAssert.Contains("mirror level=Sandbox_Shadow_01 id=M_1 yaw=-37.5→37.5 ok", Log.LastLine);

            yield return WalkTo(W(-1.1f, -6.7f));
            yield return WalkTo(MidBridge1);
            AssertOnSurface("mid bridge 1");

            // The bridge spot nearest the island crank (still over the chasm, still shadow).
            Vector3 near = MidBridge1;
            for (float t = 0f; t <= 1f; t += 0.05f)
            {
                Vector3 p = Vector3.Lerp(MidBridge1, W(2.6f, -0.5f), t);
                if (p.z < -1.45f && Surface.IsSolidAt(p) && Surface.Model.IsOverChasm(p)) near = p;
            }
            yield return WalkTo(near, 0.2f);
            AssertOnSurface("bridge by the island");
            Assert.IsTrue(Mirror.PlayerOnBridge());
            yield return AimAt(Crank("Crank_Island").transform.position);
            Assert.AreSame(Crank("Crank_Island"), Motor.GetComponent<InteractionController>().CurrentTarget, "crank in reach from the bridge");
            yield return Tap(m_Keyboard.eKey);
            Assert.AreEqual(1, Mirror.RefusedCount, "turning while standing on the shadow is refused");
            Assert.AreEqual("start", Mirror.LastRefusedAt);
            Assert.AreEqual(37.5f, Mirror.CommittedYaw, 1e-3f);
            Assert.IsFalse(Mirror.IsCranking);
            StringAssert.Contains("rejected reason=on_bridge at=start", Log.LastLine);
            yield return WaitUntil(() => Crank("Crank_Island").ShowingRed, 0.5f);
            Assert.IsTrue(Crank("Crank_Island").ShowingRed, "the crank flashes red");
            StringAssert.Contains("stand on the shadow", Hud.ToastText);

            yield return WalkTo(W(2.6f, -0.4f));
            AssertOnSurface("island");
            yield return WalkTo(W(2.1f, -0.3f), 0.25f);
            yield return TurnTo("Crank_Island", -37.5f);
            Assert.IsFalse(Surface.IsSolidAt(MidBridge1), "-37.5: the first bridge is gone");

            yield return WalkTo(W(2.0f, 2.6f));
            yield return WalkTo(MidBridge2);
            AssertOnSurface("mid bridge 2");
            yield return WalkTo(W(-2.9f, 8.8f));
            yield return WalkTo(W(-6f, 13f));
            AssertOnSurface("far bank");
            yield return WalkThrough(W(-6f, 17f), 1);
            Assert.AreEqual("Room_E", RoomName);
            yield return WalkOntoGoal();
            Assert.AreEqual(0, System.FallCount);
            Assert.AreEqual(2, Mirror.TurnCount);
        }

        [UnityTest]
        public IEnumerator UndoRestoresOneTurn_ResetRestoresTheInitialYaw()
        {
            yield return LoadAndSettle();
            int colliders = Surface.ColliderCount;
            yield return WalkTo(W(3f, -11.3f));
            yield return TurnTo("Crank_Near", -12.5f);
            float first = Mirror.CommittedYaw;
            yield return TurnTo("Crank_Near", 12.5f);

            int undo = Puzzle.UndoCount;
            yield return Tap(m_Keyboard.zKey);
            yield return WaitUntil(() => Puzzle.UndoCount > undo && Puzzle.State == PuzzleState.Playing, 3f);
            Assert.AreEqual(first, Mirror.CommittedYaw, 1e-3f, "one undo = one turn back");
            Assert.AreEqual(first, Surface.Yaw, 1e-3f);

            yield return ResetByKey();
            Assert.AreEqual(-37.5f, Mirror.Yaw, 1e-4f, "Reset: initial yaw");
            Assert.AreEqual(-37.5f, Surface.Yaw, 1e-4f);
            Assert.AreEqual(colliders, Surface.ColliderCount, "the initial floor is back");
            Assert.IsFalse(Surface.IsSolidAt(MidBridge1));
        }

        [UnityTest]
        public IEnumerator FallingIntoThePit_ReturnsToTheLastPlatform()
        {
            yield return LoadAndSettle();
            yield return WalkTo(W(7f, -8f));
            Vector3 lit = W(7f, -3f);
            Assert.IsFalse(Surface.IsSolidAt(lit), "nothing to stand on there");
            Camera.SetPitch(0f);
            FaceToward(lit);
            Press(m_Keyboard.wKey);
            yield return WaitUntil(() => System.FallCount > 0, 5f);
            Release(m_Keyboard.wKey);
            Assert.AreEqual(1, System.FallCount, "fell into the pit");
            StringAssert.Contains("shadow_fall level=Sandbox_Shadow_01 pit=Pit_H surface=S_Chasm", Log.LastLine);
            yield return WaitSeconds(0.5f);
            Assert.AreEqual(12f, Motor.FeetPosition.y, 0.15f, "back up on a platform");
            Assert.Less(Motor.FeetPosition.z, -6.5f, "on the near bank, away from the edge");
            Assert.IsTrue(Motor.IsGrounded);
            yield return AssertCanMove();
        }

        /// <summary>
        /// Issue #79 (playtest 2026-12-02, ~300 falls in a row in ch5 H1): the player stood firmly on a shadow bridge, the
        /// mirror then turned so that spot is over the chasm. One fall, then back on the authored return point: never put
        /// back onto the spot that is now a pit.
        /// </summary>
        [UnityTest]
        public IEnumerator FirmSpotTurnedToChasm_OneFall_BackOnTheReturnPoint()
        {
            // Issue #79 (playtest 2026-12-02: ~100 falls a burst in Pit_S3): standing on shadow that a mirror turn opens
            // gives one fall and one return, never a loop.
            yield return LoadAndSettle();
            global::System.Collections.Generic.Dictionary<string, float> Yaw(float y) =>
                new global::System.Collections.Generic.Dictionary<string, float> { { "M_1", y } };
            bool Footing(Vector3 p) =>
                Surface.IsSolidAt(p) && Surface.IsSolidAt(p + Vector3.right * 0.5f) && Surface.IsSolidAt(p - Vector3.right * 0.5f)
                && Surface.IsSolidAt(p + Vector3.forward * 0.5f) && Surface.IsSolidAt(p - Vector3.forward * 0.5f);
            var yaws = new global::System.Collections.Generic.List<float>();
            for (float y = -37.5f; y <= 37.51f; y += 7.5f) yaws.Add(y);
            float firmYaw = 0f, openYaw = 0f;
            Vector3 spot = Vector3.zero;
            foreach (float a in yaws)
            {
                if (spot != Vector3.zero) break;
                System.ApplyYaws(Yaw(a));
                var firm = new global::System.Collections.Generic.List<Vector3>();
                for (float x = -9f; x <= 9.01f; x += 0.2f)
                    for (float z = -5.4f; z <= 15.41f; z += 0.2f)
                        if (!Pit.IsStable(W(x, z)) && Pit.Box.Contains(new Vector3(x, Pit.Box.center.y, z)) && Footing(W(x, z)))
                            firm.Add(W(x, z));
                foreach (float b in yaws)
                {
                    if (b == a || spot != Vector3.zero || firm.Count == 0) continue;
                    System.ApplyYaws(Yaw(b));
                    foreach (Vector3 p in firm)
                        if (!Surface.IsSolidAt(p) && !Surface.IsSolidAt(p + Vector3.right * 0.4f) && !Surface.IsSolidAt(p - Vector3.right * 0.4f))
                        { spot = p; firmYaw = a; openYaw = b; break; }
                    System.ApplyYaws(Yaw(a));
                }
            }
            Assert.AreNotEqual(Vector3.zero, spot, "some angle puts shadow footing over the pit that another angle opens");
            System.ApplyYaws(Yaw(firmYaw));
            yield return null;
            Motor.Teleport(spot, Quaternion.identity);
            yield return WaitSeconds(0.4f);
            Assert.IsTrue(Motor.IsGrounded, "standing on the shadow");
            Assert.AreEqual(0, System.FallCount);

            System.ApplyYaws(Yaw(openYaw));
            yield return WaitUntil(() => System.FallCount > 0, 4f);
            yield return WaitSeconds(1.5f);
            Assert.AreEqual(1, System.FallCount, "one fall, not a loop");
            Assert.AreEqual(12f, Motor.FeetPosition.y, 0.15f, "back up on a platform");
            Assert.IsTrue(Pit.IsStable(Motor.FeetPosition), "returned to firm ground");
        }

        [UnityTest]
        public IEnumerator Box_CastsAShadow_AndTheKerbKeepsItOffTheSurface()
        {
            yield return LoadAndSettle();
            MovableBody box = MovableBody.All.First(b => b.Id == "Box_Near");
            Transform kerbs = Surface.transform.Find("Kerbs");
            Assert.IsNotNull(kerbs, "levels with boxes get kerbs along the chasm edges");
            yield return WalkTo(W(-7f, -14f));
            int recomputes = Surface.RecomputeCount;
            Camera.SetPitch(0f);
            FaceToward(box.transform.position + Vector3.forward * 3f);
            Press(m_Keyboard.wKey);
            float end = RobotTime + 9f;
            while (RobotTime < end && box.transform.position.z < -6.8f)
            {
                FaceToward(new Vector3(-7f, 12f, box.transform.position.z + 2f));
                yield return null;
            }
            yield return WaitSeconds(1f);
            Release(m_Keyboard.wKey);
            yield return WaitSeconds(0.5f);
            Assert.Greater(Surface.RecomputeCount, recomputes, "a pushed box moves its shadow");
            Assert.AreEqual(12.5f, box.transform.position.y, 0.05f, "the box stays on the bank");
            Assert.Less(box.transform.position.z, -6.5f + 1e-3f, "the kerb stopped it at the edge");
            Assert.Greater(box.transform.position.z, -7.2f, "it did reach the edge");
        }

        [UnityTest]
        public IEnumerator LightRule_LitCellsAreFloor_AndATurnTogglesThem()
        {
            yield return LoadAndSettle();
            LevelLayout level = LevelLayout.FromJson(Graph.LevelJson.text);
            level.shadowSurfaces[0].rule = ShadowSurfaceLayout.LightRule;
            var go = new GameObject("LightRuleProbe");
            var light = go.AddComponent<ShadowSurface>();
            light.Configure("S_Chasm", null, null, null);
            light.Bind(level, Graph);
            Assert.IsTrue(light.Model.LightIsSolid);

            light.SetYaw(37.5f);
            Vector3 lit = W(8f, 12f);
            Assert.IsTrue(light.IsSolidAt(lit), "light rule: a lit spot is floor");
            Assert.IsFalse(light.IsSolidAt(MidBridge1), "and P1's shadow is a hole");
            Assert.IsTrue(HitsProbe(go, lit), "a real collider under the lit spot");
            Assert.IsFalse(HitsProbe(go, MidBridge1), "none in the shadow");

            light.SetYaw(-37.5f);
            Assert.IsTrue(light.IsSolidAt(MidBridge1), "-37.5: the shadow moved away, the same spot is lit floor");
            Assert.IsTrue(HitsProbe(go, MidBridge1));
            Object.Destroy(go);
        }

        static bool HitsProbe(GameObject probe, Vector3 point)
        {
            foreach (RaycastHit hit in Physics.RaycastAll(point + Vector3.up * 2f, Vector3.down, 2.5f, ~0, QueryTriggerInteraction.Ignore))
                if (hit.collider.transform.IsChildOf(probe.transform)) return true;
            return false;
        }
    }
}
