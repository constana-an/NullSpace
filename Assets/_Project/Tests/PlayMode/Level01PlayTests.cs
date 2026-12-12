using System.Collections;
using NullSpace.Core;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Level 01 THE ENTRY (Levels_v0.2 §1). A 4×4×20 at x = −2.5 (spawn feet (−2.5,0,−8) facing north, A_01 north
    /// z = 10.125, A_02 south z = −10.125 sealed), B at x = +2.5 (B_01 south, EXIT pad at (2.5,0,7.5)); four aligned
    /// window pairs between them. Abilities: scan only.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class Level01PlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_01_Entry";
        static readonly Vector3 SpawnFeet = new Vector3(-2.5f, 0f, -8f);

        [UnityTest]
        public IEnumerator WindowLight_RespectsReducedMotionAndPause()
        {
            yield return LoadAndSettle();
            var layer = Graph.PlayerRoom.GetComponentInChildren<NullSpace.Rendering.FirstLightAir>();
            Assert.IsNotNull(layer);
            Assert.IsNull(layer.GetComponent<Collider>());
            var mesh = layer.GetComponent<MeshRenderer>();
            var properties = new MaterialPropertyBlock();
            float Breeze()
            {
                mesh.GetPropertyBlock(properties);
                return properties.GetFloat("_Breeze");
            }
            var initial = ComfortSettings.Rotation;
            try
            {
                ComfortSettings.Rotation = RotationComfort.Smooth;
                float t = Breeze();
                yield return WaitSeconds(.3f);
                Assert.Greater(Breeze(), t);
                ComfortSettings.Rotation = RotationComfort.ReducedMotion;
                t = Breeze();
                yield return WaitSeconds(.25f);
                Assert.AreEqual(t, Breeze());
                GamePause.Pause();
                ComfortSettings.Rotation = RotationComfort.Smooth;
                yield return null;
                yield return null;
                Assert.AreEqual(t, Breeze());
            }
            finally
            {
                GamePause.Resume();
                ComfortSettings.Rotation = initial;
            }
        }

        static void AssertStartState()
        {
            Assert.AreEqual("Socket_B_01", G.PartnerOf("Socket_A_01"), "A_01 <-> B_01");
            Assert.IsTrue(G.IsSealed("Socket_A_02"));
            Assert.IsTrue(Graph.IsMembraneSolid("Socket_A_02"), "A_02 grey and solid");
            Assert.IsFalse(Graph.IsMembraneSolid("Socket_A_01"));
            Assert.IsFalse(G.Socket("Socket_B_01").IsDiscovered, "discovery reset");
            Assert.AreEqual("Room_A", RoomName);
            AssertAtSpawn(SpawnFeet, Vector3.forward);
        }

        [UnityTest]
        public IEnumerator MainSolution_ByInput_SpotB01_ThroughA01_ToExit_ThenFadesIntoLevel02()
        {
            yield return LoadAndSettle();
            AssertStartState();
            Assert.IsTrue(G.Socket("Socket_A_01").IsDiscovered && G.Socket("Socket_A_02").IsDiscovered, "§1.4: own room known");
            StringAssert.Contains("MOVE", Hud.TutorialText, "only the move hint at the start");
            StringAssert.Contains("level_start level=Level_01_Entry", Log.LastLine);
            Assert.AreEqual("Level_01_Entry", GameProgress.Current.CurrentLevel, "progress: reached 01");

            // §1.9: rotate and connect are off here: lock icon, nothing happens.
            yield return AssertLocked(m_Keyboard.qKey, PlayerVerb.Rotate);
            yield return AssertLocked(m_Keyboard.cKey, PlayerVerb.Connect);

            // §1.5 step 1 / §1.9: from the spawn, B_01 is visible south-east through the first window pair.
            yield return Discover("Socket_B_01");
            StringAssert.DoesNotContain("SCAN", Hud.TutorialText, "01 hints scan only after the first door");

            // Steps 2–3: through A_01, out of B_01 next to the start, facing north.
            yield return WalkThrough(new Vector3(-2.5f, 0f, 12f), 1, 10f);
            Assert.AreEqual("Room_B", RoomName);
            Assert.IsTrue(Traversal.LastResult.Compatible);
            Assert.Greater(Vector3.Dot(Motor.transform.forward, Vector3.forward), 0.95f, "facing north in B");
            Assert.Less(Motor.FeetPosition.z, -7f, "came out at B's south end, beside the spawn");
            StringAssert.Contains("traverse level=Level_01_Entry source=A_01 target=B_01", Log.LastLine);
            StringAssert.Contains("compatible=true", Log.LastLine);
            StringAssert.Contains("exitSpeed=", Log.LastLine);

            // Step 4: the scan hint appears after the first traversal; the scanner shows the fixed link.
            yield return WaitSeconds(0.2f);
            StringAssert.Contains("SCAN", Hud.TutorialText);
            yield return Tap(m_Keyboard.tabKey);
            yield return WaitSeconds(0.3f);
            Assert.IsTrue(Scanner.IsVisible);
            StringAssert.Contains("B-1   FIXED", Scanner.Text);
            StringAssert.Contains("A-1 <-> B-1", Scanner.Text);
            Assert.AreEqual("", Hud.TutorialText, "scan hint gone once used");
            yield return Tap(m_Keyboard.tabKey);

            // Step 5: EXIT pad → fade out → Level 02 fades in; progress saved.
            yield return WalkOntoGoal();
            StringAssert.Contains("level_complete level=Level_01_Entry", Log.LastLine);
            // 16-level chapter (2026-12-04): 01 -> 1-02 BIGGER INSIDE
            yield return ExpectAdvanceTo("Level_C1M_02_ShedHall");
            GameProgress.Reload();
            Assert.IsTrue(GameProgress.Current.IsCompleted("Level_01_Entry"));
            Assert.AreEqual("Level_C1M_02_ShedHall", GameProgress.Current.CurrentLevel, "Continue would open 1-02");
        }

        [UnityTest]
        public IEnumerator WrongRoute_A02BehindTheSpawn_IsSolidGrey_ThenReset()
        {
            yield return LoadAndSettle();
            yield return PushAgainst(new Vector3(-2.5f, 0f, -14f), 2.5f, jump: false);
            Assert.AreEqual("Room_A", RoomName);
            Assert.Greater(Motor.FeetPosition.z, -10f, "stopped at the sealed film");
            Assert.IsTrue(Graph.IsMembraneSolid("Socket_A_02"));
            yield return Tap(m_Keyboard.tabKey);
            yield return WaitSeconds(0.3f);
            StringAssert.Contains("A-2   FIXED", Scanner.Text);
            StringAssert.Contains("SEALED", Scanner.Text);
            yield return Tap(m_Keyboard.tabKey);

            // Recoverable: the right door still works.
            yield return WalkThrough(new Vector3(-2.5f, 0f, 12f), 1, 12f);
            Assert.AreEqual("Room_B", RoomName);
            yield return ResetByKey();
            AssertStartState();
        }

        [UnityTest]
        public IEnumerator WrongRoute_TheGlassBlocksAndCannotBeJumped_ThenReset()
        {
            yield return LoadAndSettle();
            yield return WalkTo(new Vector3(-1.2f, 0f, -3f));
            yield return PushAgainst(new Vector3(5f, 0f, -3f), 3f, jump: true);
            Assert.AreEqual("Room_A", RoomName);
            Assert.Less(Motor.FeetPosition.x, -0.5f, "still west of the glass");
            FaceToward(Motor.FeetPosition + Vector3.forward * 5f); // away from the glass: not stuck
            yield return AssertCanMove();
            yield return ResetByKey();
            AssertStartState();
        }
    }
}
