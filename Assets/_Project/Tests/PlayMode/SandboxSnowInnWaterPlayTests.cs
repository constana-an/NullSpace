using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Ch6 P2 §9 water levels and reflections on <c>Sandbox_SnowInn_Water_01</c>: the autoplay (main solution), the valve
    /// refused mid-transfer, riding the float, the gallery out of reach without it, deep water (walking, bunny hops, boxes),
    /// rising water that waits for the player / a box, the drowned hatch, reflections with the inlet open and closed,
    /// Undo, Reset and the checkpoint. World: H at the origin, decks top 0.9, pool A x −8…−3 z −3…4 (full at the start),
    /// pool B x 3…8 z 0.5…4.5 with the float (top 0.9 / 1.6), gallery top 2.5 at z 4.5…7 behind it.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SandboxSnowInnWaterPlayTests : LevelRobotFixture
    {
        protected override string SceneName => SandboxSnowInnWaterAutoplay.Id;

        const string A = SandboxSnowInnWaterAutoplay.PoolA, B = SandboxSnowInnWaterAutoplay.PoolB,
            Valve = SandboxSnowInnWaterAutoplay.Valve, Inlet = SandboxSnowInnWaterAutoplay.Inlet,
            Hatch = SandboxSnowInnWaterAutoplay.Hatch, Upper = SandboxSnowInnWaterAutoplay.Upper;
        static readonly Vector3 Lookout = SandboxSnowInnWaterAutoplay.Lookout, Bounce = SandboxSnowInnWaterAutoplay.Bounce;

        static WaterSystem Water => WaterSystem.Find();
        static WaterRules Rules => Water.Rules;
        static IWaterLooks Looks => Water.Presenter as IWaterLooks;
        static MovingPlatform Float => MovingPlatform.All.First(p => p.Id == SandboxSnowInnWaterAutoplay.Float);
        static float Deck => Float.Box.bounds.max.y;

        IEnumerator Begin()
        {
            yield return LoadAndSettle();
            Assert.IsNotNull(Water, "Water system in the scene");
            Assert.IsNotNull(Looks, "a water presenter with the IWaterLooks probe");
            Assert.IsTrue(Rules.IsFull(A));
            Assert.AreEqual(0f, Rules.Level(B));
            Assert.AreEqual(0.9f, Deck, 0.005f);
            Assert.IsFalse(G.Socket(Upper).IsDiscovered);
        }

        /// <summary>A world state: where the water is and whether the inlet runs (the float snaps along).</summary>
        static void Put(string full, bool inletOpen)
        {
            PlatformSystem.Find().RestoreState(new Dictionary<string, int> { [Float.Id] = full == B ? 1 : 0 });
            var state = new WaterRules.State();
            state.Valves[Valve] = (full, full == B ? 1f : 0f);
            state.Inlets[Inlet] = inletOpen;
            Water.RestoreState(state);
        }

        static void Place(Vector3 feet) => Motor.Teleport(feet, Motor.transform.rotation);

        IEnumerator PlaceAndSettle(Vector3 feet)
        {
            Place(feet);
            yield return WaitSeconds(0.4f);
            Assert.IsTrue(Motor.IsGrounded, $"stands at {feet}");
        }

        // ---------------------------------------------------------------- valve and float

        [UnityTest]
        public IEnumerator Valve_ByInput_RefusedWhileMoving_OneUndoStep_NoMoveCounted()
        {
            yield return Begin();
            yield return WalkTo(SandboxSnowInnWaterAutoplay.AtValve, 0.25f);
            yield return AimAt(SandboxSnowInnWaterAutoplay.ValveWheel);
            int depth = Puzzle.UndoDepth, moves = Puzzle.Moves;
            yield return Tap(m_Keyboard.eKey);
            Assert.IsTrue(Rules.IsMoving(Valve), "turned");
            Assert.AreEqual(depth + 1, Puzzle.UndoDepth, "one Undo step");
            Assert.AreEqual(moves, Puzzle.Moves, "not a counted move");
            Assert.IsTrue(WaterSystem.AnyBusy, "busy while the water moves");
            yield return WaitSeconds(1f);
            yield return Tap(m_Keyboard.eKey);
            Assert.AreEqual(UiText.Get("toast.valveBusy"), Hud.ToastText);
            Assert.AreEqual(B, Rules.FullPool(Valve), "the refused turn changed nothing");
            Assert.AreEqual(depth + 1, Puzzle.UndoDepth, "no Undo step for a refusal");
            Assert.AreEqual(Rules.Level(A), Looks.SurfaceHeight(A), 0.02f, "the drawn surface follows");
            Assert.IsTrue(Looks.RipplesOn(B), "moving water ripples");
            yield return WaitUntil(() => !Rules.AnyMoving, 4f);
            Assert.IsTrue(Rules.IsFull(B));
            yield return WaitUntil(() => !Float.IsMoving, 2f);
            Assert.AreEqual(1.6f, Deck, 1e-3f, "float up");
            Assert.IsFalse(WaterSystem.AnyBusy);
        }

        [UnityTest]
        public IEnumerator Float_CarriesTheRider_UpAndDown()
        {
            yield return Begin();
            yield return PlaceAndSettle(new Vector3(4.5f, 0.93f, 3.1f));
            Assert.AreSame(Float, Motor.GroundSurface);
            foreach (float top in new[] { 1.6f, 0.9f })
            {
                Assert.IsTrue(Water.Turn(Valve));
                yield return null;
                yield return null;
                while (Float.IsMoving || Rules.AnyMoving)
                {
                    yield return null;
                    Assert.IsTrue(Motor.IsGrounded, $"grounded at {Deck:F3}");
                    Assert.AreEqual(Deck, Motor.FeetPosition.y, 0.03f);
                }
                Assert.AreEqual(top, Deck, 1e-3f);
            }
            Assert.AreEqual(0, Water.ReturnCount, "a rider is never in the water");
        }

        // Playtest 2026-12-07 (POND): the float shows the valve step worked: a rim flashes when it comes to rest up top
        // and stays lit while it is up; dark at the start (down) and again once it goes back down.
        [UnityTest]
        public IEnumerator Float_RimLightsWhenUp_FlashOnArrival_DarkWhenDown()
        {
            yield return Begin();
            var cue = Float.GetComponent<FloatArrivalCue>();
            Assert.IsNotNull(cue, "WaterSystem gives every pool float an arrival cue");
            Assert.IsNotNull(cue.Rim, "rim built");
            Assert.IsEmpty(cue.Rim.GetComponentsInChildren<Collider>(true), "renderers only");
            Assert.IsFalse(cue.IsLit, "down at the start: dark");
            Assert.IsTrue(Water.Turn(Valve));
            yield return WaitUntil(() => cue.IsLit, 12f);
            Assert.AreEqual(1, cue.FlashCount);
            Assert.IsTrue(cue.IsFlashing, "flashes on arrival");
            Assert.IsTrue(cue.Rim.GetComponentsInChildren<Renderer>().All(r => r.enabled));
            yield return WaitSeconds(FloatArrivalCue.FlashSeconds + 0.2f);
            Assert.IsTrue(cue.IsLit && !cue.IsFlashing, "steady glow while up");
            Assert.IsTrue(Water.Turn(Valve));
            yield return WaitUntil(() => Float.IsMoving, 6f);
            Assert.IsFalse(cue.IsLit, "dark as soon as it moves off");
            yield return WaitUntil(() => !Float.IsMoving && !Rules.AnyMoving, 12f);
            Assert.IsFalse(cue.IsLit, "dark when down");
            Assert.AreEqual(1, cue.FlashCount);
        }

        [UnityTest]
        public IEnumerator Gallery_OutOfReach_FromDeckAndLoweredFloat()
        {
            yield return Begin();
            yield return PlaceAndSettle(new Vector3(2.4f, 0.92f, 5.6f)); // the deck beside the gallery
            yield return PushAgainst(new Vector3(6f, 0.9f, 5.6f), 4f, jump: true);
            Assert.Less(Motor.FeetPosition.y, 1.0f, "not from the deck");
            yield return PlaceAndSettle(new Vector3(4.5f, 0.92f, 3.4f)); // the lowered float
            yield return PushAgainst(new Vector3(4.5f, 0.9f, 7f), 4f, jump: true);
            Assert.Less(Motor.FeetPosition.y, 1.0f, "not from the lowered float: 1.6 m (measured limit 1.40 m up, 1.45 m not)");
        }

        [UnityTest]
        public IEnumerator InletSwitch_NotOffered_FromThePoolOrTheLoweredFloat()
        {
            yield return Begin();
            var interaction = Motor.GetComponent<InteractionController>();
            foreach (Vector3 feet in new[]
                     {
                         new Vector3(7.4f, 1.1f, 4.1f), new Vector3(7.4f, 2.0f, 4.1f), new Vector3(5.8f, 2.0f, 4.1f), new Vector3(5.0f, 2.0f, 4.1f)
                     })
            {
                Motor.EnterStasis(); // held at a point of a jump
                Place(feet);
                yield return AimAt(SandboxSnowInnWaterAutoplay.InletSwitch);
                interaction.RefreshTarget();
                Assert.IsNotInstanceOf<PoolInlet>(interaction.CurrentTarget, $"in reach from {feet}");
                Motor.ExitStasis();
            }
            Put(B, true);
            yield return PlaceAndSettle(new Vector3(6.4f, 2.52f, 6.25f));
            yield return AimAt(SandboxSnowInnWaterAutoplay.InletSwitch);
            yield return Tap(m_Keyboard.eKey);
            Assert.IsFalse(Rules.IsOpen(Inlet), "closed from the gallery");
            Camera.SetPitch(0f);
        }

        // ---------------------------------------------------------------- deep water

        [UnityTest]
        public IEnumerator DeepWater_SetsThePlayerBack_InputHeld_NeverAcross()
        {
            yield return Begin();
            yield return PlaceAndSettle(new Vector3(-2.2f, 0.92f, 0.5f));
            FaceToward(new Vector3(-8f, 0.9f, 0.5f));
            Press(m_Keyboard.wKey);
            yield return WaitUntil(() => Water.IsReturning, 3f);
            Assert.IsTrue(Water.IsReturning, "walked onto the water");
            Assert.AreEqual(UiText.Get("toast.waterTooDeep"), Hud.ToastText);
            Assert.IsTrue(Motor.InStasis);
            yield return null;
            StringAssert.EndsWith(WaterSystem.HoldReason, Motor.GetComponent<PlayerInputController>().BlockReason);
            Assert.AreEqual(Vector2.zero, Motor.MoveInput, "input cleared");
            Release(m_Keyboard.wKey);
            yield return WaitUntil(() => !Water.IsReturning, 2f);
            yield return WaitSeconds(0.4f);
            Assert.IsFalse(Motor.InStasis);
            Assert.AreEqual(0.9f, Motor.FeetPosition.y, 0.03f, "back on the deck");
            Assert.Greater(Motor.FeetPosition.x, -3.3f);
            int once = Water.ReturnCount;
            FaceToward(new Vector3(2f, 0.9f, 0.5f)); // away from the pool: walking on would only end in the water again
            yield return AssertCanMove();
            Assert.AreEqual(once, Water.ReturnCount);

            // Bunny-hopping (jump held down every frame it can) never carries anyone across.
            yield return PlaceAndSettle(new Vector3(-1.5f, 0.92f, 0.5f));
            int returns = Water.ReturnCount;
            FaceToward(new Vector3(-8f, 0.9f, 0.5f));
            float westmost = 0f;
            Press(m_Keyboard.wKey);
            float end = RobotTime + 5f;
            while (RobotTime < end)
            {
                Motor.RequestJump();
                yield return null;
                if (!Water.IsReturning && Motor.IsGrounded && Motor.GroundSurface == null) westmost = Mathf.Min(westmost, Motor.FeetPosition.x);
            }
            Release(m_Keyboard.wKey);
            yield return WaitSeconds(1f);
            Assert.Greater(Water.ReturnCount, returns, "every hop ended back on the deck");
            Assert.Greater(westmost, -3.5f, "never stood on anything beyond the rim");
            Assert.IsFalse(WaterSystem.AnyBusy);
        }

        [UnityTest]
        public IEnumerator DeepWater_JumpInTheLandingFrame_IsCaught()
        {
            yield return Begin();
            yield return PlaceAndSettle(new Vector3(-2.2f, 0.92f, 0.5f));
            // Lands on the solid top and jumps again inside one frame: the next Update only sees a rising body.
            Place(new Vector3(-5f, 0.78f, 0.5f));
            Motor.Simulate(1f / 60f);
            Motor.Simulate(1f / 60f);
            Motor.RequestJump();
            Motor.Simulate(1f / 60f);
            Assert.IsFalse(Motor.IsGrounded, "jumped off the water");
            Assert.IsNull(Motor.GroundSurface);
            yield return null;
            Assert.IsTrue(Water.IsReturning, "caught although it is in the air again");
            yield return WaitUntil(() => !Water.IsReturning, 2f);
            yield return WaitSeconds(0.3f);
            Assert.Greater(Motor.FeetPosition.x, -3.3f, "back on the deck");
        }

        [UnityTest]
        public IEnumerator RisingWater_WaitsForThePlayer_ThenGoesOn()
        {
            yield return Begin();
            Put(B, false);
            yield return PlaceAndSettle(new Vector3(-4f, 0.02f, -2f)); // on pool A's bottom
            Assert.IsTrue(Water.Turn(Valve));
            yield return WaitUntil(() => Rules.BlockedBy(Valve) != null, 5f);
            Assert.AreEqual("player", Rules.BlockedBy(Valve));
            Assert.That(Rules.Level(A), Is.InRange(0.5f, 0.6f), "waits before the water turns solid");
            float level = Rules.Level(A);
            yield return WaitSeconds(0.5f);
            Assert.AreEqual(level, Rules.Level(A), "and holds");
            Assert.IsFalse(Water.SolidOf(A).gameObject.activeSelf);
            Assert.IsTrue(Motor.IsGrounded && Motor.FeetPosition.y < 0.1f, "still standing on the bottom");
            Assert.AreEqual(0, Water.ReturnCount);
            yield return PlaceAndSettle(new Vector3(0f, 0.92f, 0f));
            yield return WaitUntil(() => Rules.IsFull(A), 3f);
            Assert.IsTrue(Rules.IsFull(A), "out of the pool: the water goes on");
            Assert.IsTrue(Water.SolidOf(A).gameObject.activeSelf);
            Assert.AreEqual(0.75f, Water.SolidOf(A).Top, 1e-3f, "solid 5 cm under the surface");
        }

        static MovableBody SpawnBox(Vector3 bottom, float size)
        {
            var go = new GameObject("Box_Test");
            go.SetActive(false);
            go.transform.position = bottom + Vector3.up * (size * 0.5f);
            go.transform.localScale = Vector3.one * size;
            go.AddComponent<BoxCollider>();
            go.AddComponent<Rigidbody>().isKinematic = true;
            var box = go.AddComponent<MovableBody>();
            box.Configure("Box_Test", size, Graph);
            go.SetActive(true);
            Physics.SyncTransforms();
            return box;
        }

        [UnityTest]
        public IEnumerator DeepWater_SetsABoxBack()
        {
            yield return Begin();
            MovableBody box = SpawnBox(new Vector3(-2.2f, 0.91f, 0.5f), 0.8f);
            yield return WaitSeconds(0.5f);
            Assert.IsTrue(box.IsGrounded);
            float end = RobotTime + 4f;
            while (Water.BoxReturnCount == 0 && RobotTime < end)
            {
                box.TryPush(Vector3.left, Time.deltaTime);
                yield return null;
            }
            Assert.AreEqual(1, Water.BoxReturnCount, "pushed off the rim onto the water, and set back");
            yield return WaitSeconds(0.4f);
            Assert.AreEqual(0.9f + 0.4f, box.transform.position.y, 0.03f, "on the deck again");
            Assert.AreEqual(1, Water.BoxReturnCount, "and stays there");
        }

        [UnityTest]
        public IEnumerator RisingWater_WaitsForABox_AndTheValveTurnsBack()
        {
            yield return Begin();
            Put(B, false);
            MovableBody box = SpawnBox(new Vector3(-4f, 0.02f, -2f), 0.8f);
            yield return WaitSeconds(0.4f);
            Assert.IsTrue(Water.Turn(Valve));
            yield return WaitUntil(() => Rules.BlockedBy(Valve) != null, 5f);
            Assert.AreEqual("box:Box_Test", Rules.BlockedBy(Valve));
            Assert.Less(box.transform.position.y, 0.45f, "the box did not move");
            Assert.IsTrue(Water.Turn(Valve), "a waiting transfer can be sent back");
            yield return WaitUntil(() => Rules.IsFull(B), 5f);
            Assert.IsTrue(Rules.IsFull(B));
        }

        // ---------------------------------------------------------------- the drowned hatch

        [UnityTest]
        public IEnumerator DrownedHatch_Connects_ButShutAtBothEnds_UntilDry()
        {
            yield return Begin();
            G.Discover(Upper);
            yield return PlaceAndSettle(Lookout);
            yield return ConnectByInput(Hatch, Upper); // the crosshair goes through the water
            Assert.IsTrue(G.IsTraversable(Hatch), "linked in the graph");
            foreach (string end in new[] { Hatch, Upper })
            {
                Assert.IsFalse(Graph.IsTraversable(end), end + " shut");
                Assert.IsTrue(Graph.IsMembraneSolid(end), end + " solid");
            }
            // From the dry end: pushing at U_01 goes nowhere.
            yield return PlaceAndSettle(new Vector3(-12.5f, 1.62f, 0.5f));
            yield return PushAgainst(new Vector3(-9f, 1.6f, 0.5f), 1.5f, jump: false);
            Assert.AreEqual("Room_U", RoomName);

            yield return PlaceAndSettle(new Vector3(0f, 0.92f, 0f));
            Assert.IsTrue(Water.Turn(Valve));
            yield return WaitUntil(() => Rules.Level(A) < 0.4f, 4f);
            Assert.IsFalse(Graph.IsTraversable(Hatch), "still under water");
            yield return WaitUntil(() => !Rules.AnyMoving, 4f);
            Assert.IsTrue(Graph.IsTraversable(Hatch) && Graph.IsTraversable(Upper), "dry: open");
            Assert.IsFalse(Graph.IsMembraneSolid(Hatch));
            Assert.IsTrue(Water.Turn(Valve));
            yield return WaitUntil(() => Rules.Level(A) > LevelLayout.SubmergedDepth, 1f);
            Assert.IsTrue(Graph.IsMembraneSolid(Hatch) && Graph.IsMembraneSolid(Upper), "filling again: shut");
        }

        // ---------------------------------------------------------------- reflections

        [UnityTest]
        public IEnumerator Reflection_NotWhileRippling_DiscoversOnceCalm()
        {
            yield return Begin();
            yield return PlaceAndSettle(Lookout);
            yield return AimAt(Bounce);
            yield return WaitSeconds(1f);
            Assert.IsNull(Water.Reflected, "rippling water shows nothing");
            Assert.IsFalse(G.Socket(Upper).IsDiscovered);
            Assert.IsTrue(Looks.RipplesOn(A));
            Assert.IsFalse(Looks.MirrorOn(A));
            Assert.IsTrue(Water.Toggle(Inlet));
            yield return WaitSeconds(1.2f);
            Assert.IsNull(Water.Reflected, "the ripples are still dying down");
            yield return WaitUntil(() => Water.Reflected == Upper, 1f);
            Assert.AreEqual(Upper, Water.Reflected);
            Assert.IsTrue(Looks.MirrorOn(A), "the calm surface is a mirror");
            Assert.IsFalse(G.Socket(Upper).IsDiscovered, "needs 0.3 s");
            yield return WaitUntil(() => G.Socket(Upper).IsDiscovered, 1f);
            Assert.AreEqual(DiscoverySource.Reflection, Graph.SourceOf(Upper));
            Assert.AreEqual(UiText.Get("toast.discovered", RoomGraphManager.ShortName(Upper)), Hud.ToastText);
            yield return Tap(m_Keyboard.tabKey);
            yield return null;
            StringAssert.Contains(UiText.Get("scanner.source.reflection"), Scanner.Text);
            Camera.SetPitch(0f);
        }

        /// <summary>
        /// Art r7 (ArtBible §17): the SnowInn look draws the reflection readable exactly when the reflection rule can see
        /// a door in it - broken while the inlet runs and all through the calm wait, sharp before the 0.3 s gaze can
        /// discover, broken again within a quarter second when the inlet reopens - and its planar reflection renders.
        /// </summary>
        [UnityTest]
        public IEnumerator SnowInnLook_ReadableReflection_MatchesTheDiscoveryRule()
        {
            yield return Begin();
            var looks = Water.Presenter as NullSpace.Rendering.SnowInnWaterPresenter;
            Assert.IsNotNull(looks, "Sandbox_SnowInn_Water_01 draws its water with the SnowInn presenter");
            yield return PlaceAndSettle(Lookout);
            yield return AimAt(Bounce);
            float end = Time.time + 1f;
            while (Time.time < end)
            {
                Assert.IsFalse(looks.ReflectionReadable(A), "inlet running: broken");
                Assert.IsNull(Water.Reflected);
                yield return null;
            }
            Assert.IsTrue(Water.Toggle(Inlet));
            float calmSince = -1f, firstReadable = -1f, discovered = -1f;
            end = Time.time + 4f;
            while (Time.time < end && discovered < 0f)
            {
                yield return null;
                bool calm = Rules.IsCalm(A), readable = looks.ReflectionReadable(A);
                if (!calm)
                {
                    calmSince = -1f;
                    Assert.IsFalse(readable, $"not calm yet: still broken (disturbance {looks.Disturbance(A):F2})");
                    Assert.IsNull(Water.Reflected);
                    continue;
                }
                if (calmSince < 0f) calmSince = Time.time;
                if (readable && firstReadable < 0f) firstReadable = Time.time;
                if (Time.time - calmSince > 0.2f) Assert.IsTrue(readable, "calm for 0.2 s: the reflection is sharp");
                if (G.Socket(Upper).IsDiscovered) discovered = Time.time;
            }
            Assert.GreaterOrEqual(discovered, 0f, "discovered in the calm water");
            Assert.GreaterOrEqual(firstReadable, 0f);
            Assert.LessOrEqual(firstReadable, discovered, "the door was drawn readable before the rule discovered it");
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Greater(looks.MirrorOf(A).RenderCount, 0, "the planar reflection renders while the pool is in view");
            Assert.IsTrue(Water.Toggle(Inlet));
            yield return WaitSeconds(NullSpace.Rendering.SnowInnWaterPresenter.BreakSeconds + 0.1f);
            Assert.IsFalse(looks.ReflectionReadable(A), "inlet reopened: broken again");
            Assert.AreEqual(0, Object.FindObjectsByType<NullSpace.Rendering.SnowInnWaterPresenter>(FindObjectsSortMode.None)
                .Sum(p => p.GetComponentsInChildren<Collider>(true).Length), "the presenter adds no collider");
            Camera.SetPitch(0f);
        }

        /// <summary>Scans eye positions on the decks, the float and the gallery: U_01 is never seen directly (window gaze),
        /// never in pool B, and never in an empty pool A.</summary>
        [UnityTest]
        public IEnumerator UpperDoor_OnlyInCalmPoolA()
        {
            yield return Begin();
            var gaze = Object.FindAnyObjectByType<SocketGazeDiscovery>();
            var frame = Graph.FrameOf(Upper);
            var targets = new List<Vector3>();
            for (float x = -1.2f; x <= 1.21f; x += 0.4f)
                for (float y = -1.2f; y <= 1.21f; y += 0.4f) targets.Add(frame.Center + frame.Right * x + frame.Up * y);

            int Direct(Vector3 eye) => targets.Count(t => gaze.FindGazedSocket(eye, (t - eye).normalized) == Upper);
            int Mirrored(Vector3 eye)
            {
                Vector3 virtualEye = Spatial.WaterReflection.VirtualEye(eye, 0.8f);
                return targets.Count(t => Water.FindReflected(eye, Spatial.WaterReflection.Reflect((t - virtualEye).normalized)) == Upper);
            }
            IEnumerable<Vector3> Eyes()
            {
                foreach (float jump in new[] { 0f, 0.55f, 1.1f })
                    for (float x = -7.6f; x <= 7.61f; x += 0.8f)
                        for (float z = -6.6f; z <= 6.61f; z += 0.8f)
                        {
                            bool inA = x < -3f && z > -3f && z < 4f;
                            bool overFloat = x > 3f && z > 0.5f && z < 4.5f;
                            float ground = inA ? 0f : overFloat ? 1.6f : x > 3f && z > 4.5f ? 2.5f : 0.9f;
                            yield return new Vector3(x, ground + 1.65f + jump, z);
                        }
            }

            Put(A, false);
            yield return null;
            int direct = 0, mirrored = 0;
            foreach (Vector3 eye in Eyes())
            {
                direct += Direct(eye);
                if (eye.y > 2.5f) mirrored += Mirrored(eye);
            }
            Assert.AreEqual(0, direct, "never seen directly");
            Assert.Greater(mirrored, 0, "seen in calm pool A");
            Put(B, false);
            yield return null;
            Assert.IsTrue(Rules.IsCalm(B));
            foreach (Vector3 eye in Eyes())
                Assert.AreEqual(0, Direct(eye) + Mirrored(eye), $"pool A empty, pool B calm: nothing from {eye}");
        }

        // ---------------------------------------------------------------- state

        [UnityTest]
        public IEnumerator Undo_Reset_Checkpoint()
        {
            yield return Begin();
            yield return PlaceAndSettle(new Vector3(0f, 0.92f, 0f));
            Assert.IsTrue(Water.Toggle(Inlet));
            Assert.IsTrue(Water.Turn(Valve));
            yield return WaitUntil(() => !WaterSystem.AnyBusy && !Float.IsMoving, 6f);
            List<WorldSnapshot.PoolValveData> valves = Water.CaptureSavedValves();
            List<WorldSnapshot.PoolInletData> inlets = Water.CaptureSavedInlets();
            List<WorldSnapshot.PlatformData> platforms = PlatformSystem.Find().CaptureSaved();
            Assert.AreEqual(B, valves.Single().full);
            Assert.IsFalse(valves.Single().moving);
            Assert.IsFalse(inlets.Single().open);

            int undos = Puzzle.UndoCount;
            Puzzle.RequestUndo();
            yield return WaitUntil(() => Puzzle.UndoCount > undos && Puzzle.State == PuzzleState.Playing, 3f);
            Assert.IsTrue(Rules.IsFull(A), "Undo: the water is back in A");
            Assert.IsFalse(Rules.IsOpen(Inlet), "the inlet was a step of its own");
            Assert.AreEqual(0.9f, Deck, 1e-3f, "float down with it");
            Assert.IsTrue(Graph.IsSubmerged(Hatch));
            undos = Puzzle.UndoCount;
            Puzzle.RequestUndo();
            yield return WaitUntil(() => Puzzle.UndoCount > undos && Puzzle.State == PuzzleState.Playing, 3f);
            Assert.IsTrue(Rules.IsOpen(Inlet), "second Undo: the inlet runs again");

            PlatformSystem.Find().ApplySaved(platforms);
            Water.ApplySaved(valves, inlets);
            yield return null;
            Assert.IsTrue(Rules.IsFull(B) && !Rules.IsOpen(Inlet), "checkpoint");
            Assert.AreEqual(1.6f, Deck, 1e-3f);
            Assert.IsFalse(Graph.IsSubmerged(Hatch) || WaterSystem.AnyBusy || PlatformSystem.AnyMoving);

            // Reset in the middle of a transfer and of a slide back: everything lets go.
            Assert.IsTrue(Water.Turn(Valve));
            yield return WaitSeconds(1f);
            yield return ResetByKey();
            Assert.IsTrue(Rules.IsFull(A) && Rules.IsOpen(Inlet) && !Rules.AnyMoving, "Reset: level start");
            Assert.AreEqual(0.9f, Deck, 1e-3f);
            Place(new Vector3(-5f, 0.9f, 0.5f));
            yield return WaitUntil(() => Water.IsReturning, 1f);
            Water.ResetAll();
            Assert.IsFalse(Water.IsReturning || Motor.InStasis || Motor.GetComponent<PlayerInputController>().IsHeld,
                "a reset during the slide gives control back");
        }

        /// <summary>
        /// Lead review: an Undo point taken halfway through a transfer, with the player on the rising float. The water,
        /// the float and its rider all come back from that same moment (the float is not snapped to its target stop), and
        /// the transfer then goes on to the end with the rider still on the deck.
        /// </summary>
        [UnityTest]
        public IEnumerator Undo_HalfwayTransfer_WaterFloatAndRiderFromTheSameMoment()
        {
            yield return Begin();
            yield return PlaceAndSettle(new Vector3(4.5f, 0.93f, 3.1f));
            Assert.AreSame(Float, Motor.GroundSurface);
            Assert.IsTrue(Water.Turn(Valve));
            yield return WaitUntil(() => Deck > 1.2f, 3f);
            Assert.IsTrue(Float.IsMoving && Rules.IsMoving(Valve), "both still on their way");
            Puzzle.PushRestorePoint("test");
            float levelA = Rules.Level(A), levelB = Rules.Level(B), half = Float.Motion.Offset;
            float riderRel = Motor.FeetPosition.y - Deck;
            Assert.That(levelB, Is.InRange(0.05f, 0.75f), "the water is halfway too");
            yield return WaitUntil(() => !WaterSystem.AnyBusy && !Float.IsMoving, 6f);
            Assert.IsTrue(Rules.IsFull(B));
            Assert.AreEqual(1.6f, Deck, 1e-3f);

            float atA = float.NaN, atB = float.NaN, atOffset = float.NaN, atRider = float.NaN;
            System.Action seen = () =>
            {
                atA = Rules.Level(A);
                atB = Rules.Level(B);
                atOffset = Float.Motion.Offset;
                atRider = Motor.FeetPosition.y - Deck;
            };
            Puzzle.Undone += seen;
            try
            {
                int undos = Puzzle.UndoCount;
                Puzzle.RequestUndo();
                yield return WaitUntil(() => Puzzle.UndoCount > undos, 3f);
            }
            finally { Puzzle.Undone -= seen; }
            Assert.AreEqual(levelA, atA, 0.02f, "Undo: pool A at the level of the point");
            Assert.AreEqual(levelB, atB, 0.02f, "Undo: pool B at the level of the point");
            Assert.AreEqual(half, atOffset, 1e-3f, "Undo: the float where it was at the point, not on its target stop");
            Assert.AreEqual(riderRel, atRider, 0.02f, "Undo: the rider on the deck");

            yield return WaitUntil(() => Puzzle.State == PuzzleState.Playing && !WaterSystem.AnyBusy && !Float.IsMoving, 6f);
            yield return WaitSeconds(0.3f);
            Assert.IsTrue(Rules.IsFull(B), "the transfer goes on to the end");
            Assert.AreEqual(1.6f, Deck, 1e-3f, "the float goes on to its stop");
            Assert.IsTrue(Motor.IsGrounded);
            Assert.AreSame(Float, Motor.GroundSurface, "rode it up");
            Assert.AreEqual(Deck, Motor.FeetPosition.y, 0.03f);
            Assert.AreEqual(0, Water.ReturnCount, "never in the water");
        }

        [UnityTest]
        public IEnumerator Autoplay_MainSolution_Passes()
        {
            yield return LoadAndSettle();
            AutoplayRunner run = LevelAutoplays.Create(SandboxSnowInnWaterAutoplay.Id);
            Assert.IsNotNull(run);
            yield return WaitUntil(() => run.Passed.HasValue, 120f);
            Assert.IsTrue(run.Passed == true, run.FailReason);
        }
    }
}
