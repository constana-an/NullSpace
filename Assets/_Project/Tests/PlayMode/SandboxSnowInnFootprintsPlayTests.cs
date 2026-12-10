using System.Collections;
using NullSpace.Player;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Ch6 P2 §6 footprints on <c>Sandbox_SnowInn_Footprints_01</c> (contract §6.2 / §6.7): the main solution, the wrong
    /// route over the veranda (incomplete trail, gate stays shut) then a good re-recording, standing on the plate
    /// yourself, ringing with no trail, ringing again mid-replay, Reset and Undo. World: court Y at the origin (lantern
    /// (−5, 0, −4), plate (5, 0, 2.8), veranda z 4–6, gate Y_02 in the south wall at x 4), exit room E at (4, 0, −14).
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SandboxSnowInnFootprintsPlayTests : LevelRobotFixture
    {
        protected override string SceneName => SandboxSnowInnFootprintsAutoplay.Id;

        const string Trail = SandboxSnowInnFootprintsAutoplay.Trail, Gate = SandboxSnowInnFootprintsAutoplay.Gate;
        static readonly Vector3 Lantern = SandboxSnowInnFootprintsAutoplay.Lantern, InCircle = SandboxSnowInnFootprintsAutoplay.InCircle,
            OnPlate = SandboxSnowInnFootprintsAutoplay.OnPlate, BeforeGate = SandboxSnowInnFootprintsAutoplay.BeforeGate,
            BeyondGate = SandboxSnowInnFootprintsAutoplay.BeyondGate;

        static FootprintSystem Fp => FootprintSystem.Find();
        static FootprintRules Rules => Fp.Rules(Trail);
        static FootprintPhase Phase => Fp.Phase(Trail);
        static PressurePlate Plate => Fp.PlateOf(Trail);
        static IFootprintPresenterStats Looks => Fp.Presenter as IFootprintPresenterStats;

        IEnumerator Begin()
        {
            yield return LoadAndSettle();
            Assert.IsNotNull(Fp, "Footprints system in the scene");
            Assert.AreEqual(FootprintPhase.Empty, Phase);
            Assert.IsFalse(G.IsPowered(Gate), "gate shut at the start");
            Assert.IsNotNull(Fp.BellOf(Trail), "the lantern has its bell");
            Assert.IsNotNull(Looks, "greybox presenter");
        }

        /// <summary>The sandbox is registered SnowInn_v1 (Data/Styles/LevelStyles.json): its footprints must be the art
        /// line's presenter, never a silent fall-back to the greybox one.</summary>
        [UnityTest]
        public IEnumerator Presenter_IsSnowInn_NotGreybox()
        {
            yield return Begin();
            Assert.IsNotInstanceOf<GreyboxFootprintPresenter>(Fp.Presenter);
            Assert.IsInstanceOf<NullSpace.Rendering.SnowInnFootprintPresenter>(Fp.Presenter);
        }

        IEnumerator RecordToPlate()
        {
            yield return WalkTo(OnPlate, 0.4f, 10f);
            yield return WaitUntil(() => Phase == FootprintPhase.Recorded, 1f);
            Assert.AreEqual(FootprintPhase.Recorded, Phase, $"recorded (break {Rules.LastBreak})");
            Assert.GreaterOrEqual(Rules.Prints.Count, 10);
            Assert.AreEqual(Rules.Prints.Count, Looks.PrintCount(Trail), "a print drawn for each");
            Assert.AreEqual(0, Looks.SunkPrints(Trail));
        }

        /// <summary>Back into the start circle, crosshair on the lantern, press the interact key.</summary>
        IEnumerator RingByKey()
        {
            yield return WalkTo(InCircle, 0.3f, 15f);
            yield return AimAt(Lantern + Vector3.up * 0.8f);
            yield return Tap(m_Keyboard.eKey);
            Camera.SetPitch(0f);
        }

        IEnumerator WaitReplayEnd()
        {
            yield return WaitUntil(() => Phase != FootprintPhase.Replaying, Rules.ReplayDuration + 2f);
            Assert.AreNotEqual(FootprintPhase.Replaying, Phase, "replay ended");
            yield return WaitSeconds(0.3f); // plate debounce + power
        }

        [UnityTest]
        public IEnumerator MainSolution_RecordRingGhostHoldsPlate_WalkThroughGate()
        {
            yield return Begin();
            yield return RecordToPlate();

            yield return WaitSeconds(0.3f);
            Assert.IsTrue(G.IsPowered(Gate), "standing on the plate yourself opens the gate");
            yield return RingByKey();
            Assert.AreEqual(FootprintPhase.Replaying, Phase, "the interact key rings the bell");
            Assert.AreEqual(1, Looks.BellCount);
            Assert.IsFalse(G.IsPowered(Gate), "off the plate: the gate is shut until the ghost arrives");

            yield return WaitSeconds(FootprintRules.RingDelay + 0.5f);
            Assert.Greater(Looks.SunkPrints(Trail), 0, "prints sink one by one");
            Assert.Less(Looks.SunkPrints(Trail), Rules.Prints.Count);
            Assert.IsFalse(G.IsPowered(Gate));

            yield return WaitReplayEnd();
            Assert.AreEqual(FootprintPhase.Held, Phase);
            Assert.AreEqual(Rules.Prints.Count, Looks.SunkPrints(Trail));
            Assert.AreEqual(Rules.Prints.Count, Looks.SinkCount, "one crunch per print");
            Assert.IsTrue(Plate.GhostPressed && Plate.IsPressed, "the ghost holds the plate");
            Assert.IsTrue(G.IsPowered(Gate), "the ghost opens the gate");

            yield return WalkTo(BeforeGate, 0.35f, 10f);
            Assert.IsTrue(G.IsPowered(Gate), "still held while the player is away");
            yield return WalkThrough(BeyondGate, Traversal.TraversalCount + 1, 10f);
            Assert.AreEqual("Room_E", RoomName);
            yield return WalkOntoGoal();
        }

        [UnityTest]
        public IEnumerator WrongRoute_OverTheVeranda_BreaksTrail_GhostStopsShort_ThenReRecord()
        {
            yield return Begin();
            // Review v2 §2-10: the break is said (HUD line) and heard (a knock) the moment it happens.
            int said = 0;
            bool knocked = false;
            void OnBroken(string trail, FootprintBreak why)
            {
                said++;
                knocked = NullSpace.Audio.SoundPlayer.LastId == NullSpace.Audio.SoundId.Reject;
            }
            FootprintSystem.TrailBroken += OnBroken;
            try { yield return WalkTo(SandboxSnowInnFootprintsAutoplay.VerandaWest, 0.4f, 10f); }
            finally { FootprintSystem.TrailBroken -= OnBroken; }
            Assert.AreEqual(FootprintPhase.Broken, Phase);
            Assert.AreEqual(FootprintBreak.LeftSnow, Rules.LastBreak);
            Assert.AreEqual(1, said, "one TrailBroken for the step onto the veranda");
            Assert.IsTrue(knocked, "the break knocks (WorldFeedbackAudio)");
            Assert.AreEqual(NullSpace.Core.UiText.Get("toast.trailBroken"), Hud.ToastText, "the HUD says the trail broke");
            int brokenPrints = Rules.Prints.Count;
            Assert.Greater(brokenPrints, 3);
            Assert.Less(Rules.Prints[brokenPrints - 1].Position.y, 4f, "the trail ends at the veranda's edge");

            yield return WalkTo(SandboxSnowInnFootprintsAutoplay.VerandaEast, 0.4f, 10f);
            yield return WalkTo(OnPlate, 0.4f, 8f);
            Assert.AreEqual(FootprintPhase.Broken, Phase, "the plate does not finish a broken trail");
            Assert.AreEqual(brokenPrints, Rules.Prints.Count);

            yield return RingByKey();
            Assert.AreEqual(FootprintPhase.Replaying, Phase, "an incomplete trail replays too");
            Assert.IsFalse(Rules.ReplayComplete);
            yield return WaitReplayEnd();
            Assert.AreEqual(FootprintPhase.Broken, Phase);
            Assert.AreEqual(brokenPrints, Looks.SunkPrints(Trail), "sunk up to the veranda");
            Assert.IsFalse(Plate.GhostPressed);
            Assert.IsFalse(G.IsPowered(Gate), "the ghost stopped short: the gate stays shut");

            // not stuck: walk out of the circle again across the snow
            yield return RecordToPlate();
            Assert.Greater(Rules.Prints[0].Position.y, -4.5f, "a fresh trail from the circle");
            yield return RingByKey();
            yield return WaitReplayEnd();
            Assert.AreEqual(FootprintPhase.Held, Phase);
            Assert.IsTrue(G.IsPowered(Gate));
        }

        [UnityTest]
        public IEnumerator StandingOnThePlateYourself_OpensOnlyWhileThere()
        {
            yield return Begin();
            yield return RecordToPlate();
            yield return WaitSeconds(0.3f);
            Assert.IsTrue(G.IsPowered(Gate));
            yield return WalkTo(BeforeGate, 0.35f, 10f);
            Assert.IsFalse(G.IsPowered(Gate), "the gate shuts as soon as the player steps off");
            Assert.IsFalse(Plate.GhostPressed);
        }

        [UnityTest]
        public IEnumerator RingWithNoTrail_DullClank_NothingChanges()
        {
            yield return Begin();
            yield return AimAt(Lantern + Vector3.up * 0.8f);
            var interaction = Motor.GetComponent<InteractionController>();
            interaction.RefreshTarget();
            Assert.IsInstanceOf<FootprintBell>(interaction.CurrentTarget, "the bell is offered at the spawn (in the circle)");
            yield return Tap(m_Keyboard.eKey);
            Assert.AreEqual(1, Looks.ClankCount);
            Assert.AreEqual(0, Looks.BellCount);
            Assert.AreEqual(FootprintPhase.Empty, Phase);
            Assert.AreEqual(0, Puzzle.UndoDepth, "a refused ring is not an Undo step");
        }

        [UnityTest]
        public IEnumerator RingAgainMidReplay_NotOffered_ReplayCarriesOn()
        {
            yield return Begin();
            yield return RecordToPlate();
            yield return RingByKey();
            Assert.AreEqual(FootprintPhase.Replaying, Phase);
            yield return WaitSeconds(1f);
            int sunk = Looks.SunkPrints(Trail);
            yield return AimAt(Lantern + Vector3.up * 0.8f);
            var interaction = Motor.GetComponent<InteractionController>();
            interaction.RefreshTarget();
            Assert.IsNull(interaction.CurrentTarget, "no bell prompt while replaying");
            yield return Tap(m_Keyboard.eKey);
            Assert.AreEqual(1, Looks.BellCount + Looks.ClankCount, "nothing rang");
            Assert.AreEqual(FootprintRingResult.Busy, Fp.Ring(Trail), "a direct ring is refused");
            Assert.GreaterOrEqual(Looks.SunkPrints(Trail), sunk, "not restarted");
            yield return WaitReplayEnd();
            Assert.AreEqual(FootprintPhase.Held, Phase);
            interaction.RefreshTarget();
            Assert.IsNull(interaction.CurrentTarget, "no bell prompt once the plate is held");
        }

        [UnityTest]
        public IEnumerator Reset_ClearsPrints_ReleasesPlate()
        {
            yield return Begin();
            yield return RecordToPlate();
            yield return RingByKey();
            yield return WaitReplayEnd();
            Assert.IsTrue(G.IsPowered(Gate));
            yield return ResetByKey();
            Assert.AreEqual(FootprintPhase.Empty, Phase);
            Assert.AreEqual(0, Looks.PrintCount(Trail));
            Assert.IsFalse(Plate.GhostPressed);
            Assert.IsFalse(G.IsPowered(Gate), "gate shut again");
            // recording works again from the spawn
            yield return RecordToPlate();
        }

        [UnityTest]
        public IEnumerator ResetMidReplay_StopsIt()
        {
            yield return Begin();
            yield return RecordToPlate();
            yield return RingByKey();
            yield return WaitSeconds(1f);
            yield return ResetByKey();
            Assert.AreEqual(FootprintPhase.Empty, Phase);
            yield return WaitSeconds(Rules.ReplayDuration + 0.5f);
            Assert.IsFalse(G.IsPowered(Gate), "the interrupted replay never presses the plate");
        }

        [UnityTest]
        public IEnumerator UndoTheRing_TrailBackUnsunk_PlateFree_RingAgain()
        {
            yield return Begin();
            yield return RecordToPlate();
            yield return RingByKey();
            yield return WaitReplayEnd();
            Assert.AreEqual(FootprintPhase.Held, Phase);
            Assert.AreEqual(1, Puzzle.UndoDepth, "the ring pushed one restore point");
            int prints = Rules.Prints.Count;

            int undos = Puzzle.UndoCount;
            Puzzle.RequestUndo();
            yield return WaitUntil(() => Puzzle.UndoCount > undos && Puzzle.State == PuzzleState.Playing, 3f);
            Assert.AreEqual(FootprintPhase.Recorded, Phase);
            Assert.AreEqual(prints, Rules.Prints.Count);
            Assert.AreEqual(0, Looks.SunkPrints(Trail), "prints shallow again");
            Assert.IsFalse(Plate.GhostPressed);
            yield return WaitSeconds(0.3f);
            Assert.IsFalse(G.IsPowered(Gate));
            Assert.AreEqual(0, Puzzle.Moves, "ringing is not a counted move");

            yield return RingByKey();
            yield return WaitReplayEnd();
            Assert.AreEqual(FootprintPhase.Held, Phase);
            Assert.IsTrue(G.IsPowered(Gate));
        }

        [UnityTest]
        public IEnumerator Autoplay_MainSolution_Passes()
        {
            yield return LoadAndSettle();
            AutoplayRunner run = LevelAutoplays.Create(SandboxSnowInnFootprintsAutoplay.Id);
            Assert.IsNotNull(run);
            yield return WaitUntil(() => run.Passed.HasValue, 90f);
            Assert.IsTrue(run.Passed == true, run.FailReason);
        }
    }
}
