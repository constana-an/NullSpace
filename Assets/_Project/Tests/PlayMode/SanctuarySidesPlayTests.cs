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

        /// <summary>R2 batch 1 (Review_SanctSides_R2_Graybox.md): every model is in, the greybox boxes it replaces no longer
        /// draw, and their colliders still stand (pure art: no collision change).</summary>
        [UnityTest]
        public IEnumerator Art_AllPiecesDressed_GreyboxHidden_CollidersKept()
        {
            yield return LoadAndSettle();
            Assert.AreEqual(SanctuarySides.ArtExpected, Sides.ArtPieces, "every R2 model loaded");
            foreach (var name in new[] { "Post", "Gate leaf", "Jamb W", "Room back", "Window post" })
            {
                var box = FindUnder(Sides.transform, name);
                Assert.IsNotNull(box, name);
                Assert.IsFalse(box.GetComponent<Renderer>().enabled, name + " greybox still draws");
                Assert.IsTrue(box.GetComponent<Collider>() && box.GetComponent<Collider>().enabled, name + " lost its collider");
            }
            foreach (var name in new[] { "Window 1", "Label 13", "Label 113", "Label 114", "Channel flood line 13", "Fragment 1" })
                Assert.IsTrue(FindUnder(Sides.transform, name).GetComponent<Renderer>().enabled, name + " must keep drawing");
            // The gate leaf model rides with the leaf at its true size (the greybox cube is scaled).
            var leaf = FindUnder(Sides.transform, "SM_PS_Side_GateLeaf").GetComponentInChildren<Renderer>();
            Assert.AreEqual(2.4f, leaf.bounds.size.x, .05f, "gate leaf model width");
            Assert.AreEqual(2.78f, leaf.bounds.size.y, .05f, "gate leaf model height");
            // Each piece keeps its slots (a lost material index once merged them all into stone): the painting has three.
            var painting = FindUnder(Sides.transform, "SM_PS_Side_StagePainting").GetComponentInChildren<Renderer>();
            Assert.AreEqual(3, painting.sharedMaterials.Length, "painting slots: gilt, stretcher, canvas");
            Assert.IsTrue(System.Array.Exists(painting.sharedMaterials, m => m.GetTexture("_BaseMap") && m.GetTexture("_BaseMap").name == "T_PS_Side_StagePainting"), "the canvas shows the stage painting");
            Assert.AreEqual(3, FindUnder(Sides.transform, "SM_PS_Side_GaugeCistern").GetComponentInChildren<Renderer>().sharedMaterials.Length, "staff slots");
            // Batch 2 (G): the guide line and the skylight bars use the modelled link and bar, the medallion its inlay ring.
            Assert.IsFalse(FindUnder(FindUnder(Sides.transform, "Medallion ring"), "Ring 0").GetComponent<Renderer>().enabled, "medallion greybox ring still draws");
            foreach (var (name, mesh) in new[] { ("Guide line", "SM_PS_Side_GuideLink"), ("Lower skylights bar", "SM_PS_Side_GrilleBar") })
            {
                var t = FindUnder(Sides.transform, name);
                Assert.IsNotNull(t, name);
                StringAssert.StartsWith(mesh, t.GetComponent<MeshFilter>().sharedMesh.name, name + " mesh");
                Assert.AreEqual(Vector3.one, t.localScale, name + " is modelled at size");
            }
            foreach (var r in Sides.GetComponentsInChildren<Renderer>())
                foreach (var m in r.sharedMaterials)
                    Assert.IsFalse(m && m.name.StartsWith("M_PS_Side_"), $"{r.name} still has the imported slot {m?.name}");
        }

        static Transform FindUnder(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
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
            // Agent playtest 12-21: pressed against the leaf the eye was 27 cm from it and the screen went black.
            Assert.Greater(Camera.ViewCamera.transform.position.z - (SanctuarySides.NicheGate.z + .11f), .5f, "eye stays clear of the leaf");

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

        static float UpAngle => Vector3.Angle(Motor.Up, Vector3.up);

        IEnumerator HoldForward(System.Func<bool> until, float timeout, string what)
        {
            Press(m_Keyboard.wKey);
            yield return WaitUntil(until, timeout);
            Release(m_Keyboard.wKey);
            Assert.IsTrue(until(), $"{what}: feet {Motor.FeetPosition} up {Motor.Up} grounded {Motor.IsGrounded} attached {Sides.Vault.Attached}");
        }

        /// <summary>G: straight ahead from the paving, forward key only, all the way round and back to the floor.</summary>
        [UnityTest]
        public IEnumerator Vault_WalkUpOverTheCeilingDownTheOldFloor_AndBack()
        {
            yield return LoadAndSettle();
            Put(new Vector3(-80f, 7.6f, -26.2f), Vector3.left);
            yield return WaitSeconds(.3f);
            Assert.AreEqual(Vector3.down, Down, "the foot of the vault on the main route keeps ordinary gravity");
            // The eye rides the curve: its easing over steps must not read the turning up as a step.
            var view = Motor.GetComponentInChildren<PlayerViewMotion>();
            float worst = 0f, before = view.Offset.y;
            yield return HoldForward(() =>
            {
                worst = Mathf.Max(worst, Mathf.Abs(view.Offset.y - before));
                before = view.Offset.y;
                return UpAngle > 80f;
            }, 8f, "up the curved wall");
            Assert.Less(worst, .08f, "eye height jump in one frame on the curve");
            Assert.Less(Motor.FeetPosition.x, -92.2f, "past the old fall-out line");
            yield return HoldForward(() => UpAngle > 165f, 8f, "onto the ceiling");
            yield return WaitSeconds(1f);
            Assert.IsTrue(Motor.IsGrounded && Sides.Vault.Attached, "hangs on with the key released");
            Assert.Greater(Motor.FeetPosition.y, 20f);
            Motor.RequestJump();
            yield return WaitSeconds(.3f);
            Assert.IsFalse(Motor.IsGrounded);
            yield return WaitUntil(() => Motor.IsGrounded, 2f);
            Assert.Greater(Motor.FeetPosition.y, 20f, "a jump on the ceiling lands on the ceiling");

            yield return HoldForward(() => Sides.OnOldFloor, 12f, "down onto the old floor");
            Assert.IsFalse(Has(SanctuarySides.OldFloor));
            yield return WalkTo(SanctuarySides.Medallion.center);
            Assert.IsTrue(Has(SanctuarySides.OldFloor));
            FaceToward(new Vector3(SanctuarySides.OldFloorX, 7f, Motor.FeetPosition.z));
            yield return HoldForward(() => UpAngle < 2f && Motor.IsGrounded, 8f, "round the foot cove to the floor");
            Assert.That(Motor.FeetPosition.y, Is.EqualTo(7.12f).Within(.15f));
            // The tread leads back to the nave paving without a jump.
            yield return WalkTo(new Vector3(-72.3f, 7.2f, -24.2f));
            yield return WalkTo(new Vector3(-74.6f, 7.5f, -24.2f));
            Assert.That(Motor.FeetPosition.y, Is.EqualTo(7.5f).Within(.1f));
        }

        /// <summary>Agent playtest 2026-12-21: holding forward along the brass line went over the medallion without the egg
        /// (the trigger stopped 6 cm short of the line), and back on the floor stopped at the drain below the paving.</summary>
        [UnityTest]
        public IEnumerator Vault_ForwardAlongTheGuideLine_FindsTheMedallion_AndClimbsBackToThePaving()
        {
            yield return LoadAndSettle();
            Put(new Vector3(-80f, 7.6f, SanctuaryVaultWalk.GuideZ), Vector3.left);
            yield return WaitSeconds(.3f);
            yield return HoldForward(() => Sides.OnOldFloor, 20f, "up, over and onto the old floor");
            yield return HoldForward(() => Has(SanctuarySides.OldFloor), 6f, "down the old floor past the medallion");
            yield return HoldForward(() => Motor.IsGrounded && UpAngle < 2f && Motor.FeetPosition.x < -78f, 14f,
                "round the foot cove, across the drain and up onto the paving");
            Assert.That(Motor.FeetPosition.y, Is.EqualTo(7.5f).Within(.1f), "on the nave paving");
            Assert.That(Motor.FeetPosition.z, Is.EqualTo(SanctuaryVaultWalk.GuideZ).Within(.5f), "stayed on the line");
        }

        /// <summary>Agent playtest 12-21 #6: upside down on the ceiling, walking along the nave ran into a rib (.35–.45 m, more
        /// than a step). Each rib now has a ramp each side: over the rib at -28.5 heading north, over -24.1 heading south.</summary>
        [UnityTest]
        public IEnumerator Vault_AlongTheCeiling_WalksOverTheRibs()
        {
            yield return LoadAndSettle();
            foreach (var (from, heading, past) in new[] { (-26.2f, Vector3.back, -30.5f), (-26.2f, Vector3.forward, -22.2f) })
            {
                var feet = new Vector3(-78f, 22.2f, from);
                Motor.GetComponent<PlayerGravity>().SetDown(Vector3.up);
                Motor.Teleport(feet, Quaternion.LookRotation(heading, Vector3.down));
                yield return WaitUntil(() => Sides.Vault.Attached && Motor.IsGrounded, 2f);
                Assert.IsTrue(Sides.Vault.Attached, "on the ceiling");
                yield return HoldForward(() => (Motor.FeetPosition.z - past) * heading.z > 0f, 8f, $"over the rib towards z {past}");
                Assert.IsTrue(Sides.Vault.Attached, "still on the stone");
                Assert.Greater(Motor.FeetPosition.y, 21.5f, "still on the ceiling");
            }
        }

        /// <summary>The lettering depth-tests: the font's own material (GUI text shader) drew 10–13 through the cistern vault.</summary>
        [UnityTest]
        public IEnumerator Labels_UseTheDepthTestedTextShader()
        {
            yield return LoadAndSettle();
            int n = 0;
            foreach (var text in Sides.GetComponentsInChildren<TextMesh>(true))
            {
                Assert.AreEqual(NullSpace.Rendering.WorldTextFont.ShaderName, text.GetComponent<MeshRenderer>().sharedMaterial.shader.name, text.name);
                n++;
            }
            Assert.Greater(n, 10, "staff figures, 13, 113, 114");
        }

        /// <summary>The user's two walks of 2026-12-20: both ended on the street. The wall is in the level; a real fall
        /// comes back to the last landing.</summary>
        [UnityTest]
        public IEnumerator Vault_IsInsideTheLevel_AndTheOpenEndReturnsUpright()
        {
            yield return LoadAndSettle();
            foreach (var start in new[] { new Vector3(-82f, 7.9f, -27.2f), new Vector3(-88.5f, 10.2f, -34.9f) })
            {
                Put(start, Vector3.left);
                yield return HoldForward(() => Motor.FeetPosition.x < -92.8f, 6f, "west wall");
                yield return WaitSeconds(1f);
                Assert.Less(Motor.FeetPosition.x, -92f, "still on the wall, not respawned");
            }
            // The pews on the old floor are solid, the aisle between them is open.
            foreach (var (z, blocked) in new[] { (-34f, true), (-23f, true), (-28.2f, false) })
            {
                Motor.GetComponent<PlayerGravity>().SetDown(Vector3.right);
                Motor.Teleport(new Vector3(-69.5f, 17.7f, z), Quaternion.LookRotation(Vector3.up, Vector3.left));
                yield return WaitUntil(() => Sides.Vault.Attached && Motor.IsGrounded, 2f);
                Press(m_Keyboard.wKey);
                yield return WaitSeconds(1f);
                Release(m_Keyboard.wKey);
                Assert.AreEqual(blocked, Motor.FeetPosition.y < 18.6f, $"pews at z {z}: {Motor.FeetPosition}");
            }
            // Off the open south end of the ceiling: gravity lets go and turns the player upright.
            SanctuaryVaultWalk.OnVault(.9f, -21f, out Vector3 p, out Vector3 n);
            Motor.GetComponent<PlayerGravity>().SetSurfaceDown(-n);
            Motor.Teleport(p + n * .1f, Quaternion.LookRotation(Vector3.forward, n));
            yield return WaitUntil(() => Sides.Vault.Attached, 2f);
            Assert.IsTrue(Sides.Vault.Attached);
            yield return HoldForward(() => !Sides.Vault.Attached, 5f, "off the end");
            yield return WaitUntil(() => Motor.IsGrounded && UpAngle < 1f, 8f);
            Assert.IsTrue(Motor.IsGrounded);
            Assert.AreEqual(Vector3.down, Down);
        }

        [UnityTest]
        public IEnumerator ServiceStair_RailsStopTheWalker()
        {
            yield return LoadAndSettle();
            // Inside each open edge, then held straight at it (the first two are where the playtester fell).
            foreach (var (feet, out_) in new[] {
                (new Vector3(-54.2f, -2.2f, 5.8f), Vector3.left), (new Vector3(-56.4f, -.5f, 1.7f), Vector3.left),
                (new Vector3(-55.7f, 1.2f, 5.4f), Vector3.right), (new Vector3(-56.4f, 1.3f, 5.6f), Vector3.left),
                (new Vector3(-58.2f, 5.8f, 5.4f), Vector3.right), (new Vector3(-55.8f, 3.5f, 10.2f), Vector3.right),
                (new Vector3(-56.8f, 7.5f, 1.4f), Vector3.forward) })
            {
                Put(feet + Vector3.up * .15f, out_);
                yield return WaitSeconds(.3f);
                float y = Motor.FeetPosition.y;
                Press(m_Keyboard.wKey);
                yield return WaitSeconds(1f);
                Release(m_Keyboard.wKey);
                Assert.That(Motor.FeetPosition.y, Is.EqualTo(y).Within(.35f), $"held at the rail from {feet}: now {Motor.FeetPosition}");
                Assert.Less(Vector3.Dot(Motor.FeetPosition - feet, out_), 1.3f);
            }
        }

        [UnityTest]
        public IEnumerator OldFloor_DoorwayAndRespawn_ReturnToOrdinaryGravity()
        {
            yield return LoadAndSettle();
            var gravity = Motor.GetComponent<PlayerGravity>();
            // Dropped over the doorway (as after a jump over its rail): upright on the arcade floor.
            gravity.SetDown(Vector3.right);
            Motor.Teleport(new Vector3(-69.2f, 12.2f, -34.03f), Quaternion.LookRotation(Vector3.up, Vector3.left));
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
