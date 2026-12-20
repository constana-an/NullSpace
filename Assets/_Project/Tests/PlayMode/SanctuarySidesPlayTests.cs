using System.Collections;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Playtests;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>C7_Sanctuary_Sides_Plan_v0.1 §3: every optional egg of the Paradox Sanctuary, played with real input.</summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public sealed class SanctuarySidesPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_ParadoxSanctuary";

        static SanctuarySides Sides => SanctuarySides.Active;
        static Vector3 Down => Motor.GetComponent<PlayerGravity>().Down;
        static bool Has(string id) => GameProgress.Current.HasEgg(id);

        static void Put(Vector3 feet, Vector3 facing)
        {
            Motor.GetComponent<PlayerGravity>().SetDown(Vector3.down);
            Motor.Teleport(feet + Vector3.up * .03f, Quaternion.LookRotation(Vector3.ProjectOnPlane(facing, Vector3.up)));
            Camera.SetPitch(0f);
        }

        IEnumerator LookFinds(string id, Vector3 feet, Vector3 target)
        {
            Put(feet, feet - target);
            yield return WaitSeconds(.6f);
            Assert.IsTrue(Motor.IsGrounded, id + ": the spot is on the floor");
            Assert.Less((Motor.FeetPosition - feet).magnitude, .15f, $"{id}: the player can stand there (at {Motor.FeetPosition:F2})");
            Assert.IsFalse(Has(id), id + " must not be found with the back turned");
            yield return AimAt(target);
            yield return WaitSeconds(.4f);
            Assert.IsTrue(Has(id), id + " found by looking");
        }

        [UnityTest]
        public IEnumerator Looks_FindGaugeMoonValveAndBorrowedView()
        {
            yield return LoadAndSettle();
            Assert.IsNotNull(Sides);
            yield return LookFinds(SanctuarySides.Gauge, new Vector3(-62f, 7.5f, -8.3f), SanctuarySides.ChannelStaff + Vector3.up * 2f);
            yield return LookFinds(SanctuarySides.Valve, new Vector3(-25f, -4.5f, .6f), SanctuarySides.ValvePlate);
            yield return LookFinds(SanctuarySides.Borrow, SanctuarySides.BorrowSpot, SanctuarySides.PavilionCentre);
            // The crescent closes only from its mark.
            Put(new Vector3(-31f, 10.5f, -34.03f), SanctuarySides.MoonLook - SanctuarySides.MoonEye);
            yield return null;
            yield return AimAt(SanctuarySides.MoonLook);
            yield return WaitSeconds(.4f);
            Assert.IsFalse(Has(SanctuarySides.Moon), "three metres off the mark there is no moon");
            yield return LookFinds(SanctuarySides.Moon, SanctuarySides.MoonEye + Vector3.down * 1.65f, SanctuarySides.MoonLook);
            Assert.AreEqual(4, Sides.FoundThisSession);
            Assert.AreEqual(Vector3.down, Down);
        }

        [UnityTest]
        public IEnumerator Handwheel_FourTurnsStopTheCascadeAndOpenTheNiche()
        {
            yield return LoadAndSettle();
            var water = GameObject.Find("SM_PS_Court_Water_Slab_And_Spill").GetComponent<Renderer>();
            Assert.AreEqual(2, water.sharedMaterials.Length);
            Vector3 outside = SanctuarySides.NicheGate + Vector3.forward * 1.3f, inside = SanctuarySides.NicheGate + Vector3.back * 1.4f;

            // Closed: walking at the gate goes nowhere.
            Put(outside, Vector3.back);
            Press(m_Keyboard.wKey);
            yield return WaitSeconds(1.2f);
            Release(m_Keyboard.wKey);
            Assert.Greater(Motor.FeetPosition.z, SanctuarySides.NicheGate.z, "the closed gate holds");

            Put(SanctuarySides.Handwheel + Vector3.left * 1.3f, Vector3.right);
            yield return WaitSeconds(.3f);
            for (int turn = 1; turn <= SanctuarySides.CurtainTurns; turn++)
            {
                Assert.IsFalse(Sides.CurtainOpen);
                Assert.AreEqual(2, water.sharedMaterials.Length, "the cascade still falls");
                yield return AimAt(Sides.HandwheelTarget.transform.position);
                yield return null;
                StringAssert.Contains(UiText.Get("verb.turnValve"), Sides.PromptText);
                yield return Tap(m_Keyboard.eKey);
                Assert.AreEqual(turn, Sides.CurtainQuarterTurns);
                yield return WaitSeconds(.3f);
            }
            Assert.IsTrue(Sides.CurtainOpen);
            Assert.IsFalse(Sides.HandwheelTarget.CanInteract);
            Assert.IsEmpty(Sides.PromptText);
            Assert.AreEqual(1, water.sharedMaterials.Length, "the cascade stopped");
            yield return WaitSeconds(3f);
            Put(outside, Vector3.back);
            yield return WalkTo(inside);
            yield return WaitSeconds(.2f);
            Assert.IsTrue(Has(SanctuarySides.Curtain));
            yield return WalkTo(outside);   // and out again
        }

        [UnityTest]
        public IEnumerator OldFloor_WalkOn_FindInlay_WalkBack_AndJumpOut()
        {
            yield return LoadAndSettle();
            // Outside the brass seam the wall stays a wall.
            Put(new Vector3(-71.5f, 7.12f, -31.5f), Vector3.right);
            Press(m_Keyboard.wKey);
            yield return WaitSeconds(1f);
            Release(m_Keyboard.wKey);
            Assert.AreEqual(Vector3.down, Down);

            Put(new Vector3(-72f, 7.12f, -27f), Vector3.right);
            yield return WaitSeconds(.2f);
            Press(m_Keyboard.wKey);
            yield return WaitUntil(() => Sides.OnOldFloor, 3f);
            Release(m_Keyboard.wKey);
            Assert.IsTrue(Sides.OnOldFloor);
            yield return WaitSeconds(.5f);
            Assert.IsTrue(Motor.IsGrounded);
            Assert.Less(Vector3.Angle(Motor.Up, Vector3.left), 1f);
            Assert.That(Motor.FeetPosition.x, Is.EqualTo(SanctuarySides.OldFloorX).Within(.1f));
            Assert.IsFalse(Has(SanctuarySides.OldFloor));
            yield return WalkTo(SanctuarySides.Medallion.center);
            Assert.IsTrue(Has(SanctuarySides.OldFloor));

            FaceToward(new Vector3(-69.46f, 7f, -27f));
            Press(m_Keyboard.wKey);
            yield return WaitUntil(() => !Sides.OnOldFloor, 5f);
            Release(m_Keyboard.wKey);
            Assert.AreEqual(Vector3.down, Down);
            yield return WaitSeconds(.5f);
            Assert.IsTrue(Motor.IsGrounded);
            Assert.Less(Vector3.Angle(Motor.Up, Vector3.up), 1f);
            Assert.That(Motor.FeetPosition.y, Is.EqualTo(7.12f).Within(.1f));
            // The tread leads back to the nave paving without a jump.
            yield return WalkTo(new Vector3(-72.3f, 7.2f, -24.2f));
            yield return WalkTo(new Vector3(-74.6f, 7.5f, -24.2f));
            Assert.That(Motor.FeetPosition.y, Is.EqualTo(7.5f).Within(.1f));
        }

        [UnityTest]
        public IEnumerator OldFloor_DoorwayAndRespawn_ReturnToOrdinaryGravity()
        {
            yield return LoadAndSettle();
            var gravity = Motor.GetComponent<PlayerGravity>();
            // Dropped over the doorway (as after a jump over its rail): upright on the arcade floor.
            gravity.SetDown(Vector3.right);
            Motor.Teleport(new Vector3(-70.2f, 12.2f, -34.03f), Quaternion.LookRotation(Vector3.up, Vector3.left));
            yield return WaitUntil(() => Down == Vector3.down, 3f);
            yield return WaitSeconds(1.2f);
            Assert.AreEqual(Vector3.down, Down);
            Assert.IsTrue(Motor.IsGrounded);
            Assert.That(Motor.FeetPosition.y, Is.EqualTo(10.5f).Within(.15f), $"at {Motor.FeetPosition}");

            gravity.SetDown(Vector3.right);
            Motor.Teleport(new Vector3(-69.5f, 14f, -27f), Quaternion.LookRotation(Vector3.up, Vector3.left));
            yield return WaitSeconds(.3f);
            Assert.IsTrue(Sides.OnOldFloor);
            Motor.GetComponent<PlayerRespawn>().Respawn();
            yield return WaitSeconds(.5f);
            Assert.AreEqual(Vector3.down, Down);
            Assert.IsTrue(Motor.IsGrounded);
            // The main way through that doorway is as wide as before.
            Put(new Vector3(-72.5f, 10.5f, -34.03f), Vector3.right);
            yield return WalkTo(new Vector3(-66.5f, 10.5f, -34.03f));
            Assert.AreEqual(Vector3.down, Down);
        }

        [UnityTest]
        public IEnumerator Window13_LightsOneLampPerOperaSideQuest()
        {
            yield return LoadAndSettle();
            var progress = GameProgress.Current;
            int Lit() { Sides.RefreshWindow(); return Sides.LitWindowLamps; }
            Assert.AreEqual(0, Lit());
            progress.MarkSeen(OperaChandelierControl.RiddenKey);
            Assert.AreEqual(1, Lit());
            progress.MarkSeen("c7.opera.dressing.mask");
            Assert.AreEqual(2, Lit());
            progress.MarkSeen("c7.opera.flyline.Left.2");
            Assert.AreEqual(2, Lit(), "one of the two lines is not the whole cloth");
            progress.MarkSeen("c7.opera.flyline.Right.1");
            Assert.AreEqual(3, Lit());
            progress.AddEgg("c7.side.page13");
            Assert.AreEqual(4, Lit());
            progress.AddEgg("c7.side.sandbox");
            progress.AddEgg(SanctuarySides.Gauge);
            Assert.AreEqual(4, Lit(), "sandbox and sanctuary eggs do not light the opera's window");
            progress.AddEgg("c7.side.a");
            progress.AddEgg("c7.side.b");
            Assert.AreEqual(SanctuarySides.WindowLamps, Lit());
        }
    }
}
