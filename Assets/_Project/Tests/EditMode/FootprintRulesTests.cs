using System.Collections.Generic;
using System.Linq;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Ch6 P2 §6.1 / §6.7 <see cref="FootprintRules"/>: recording, breaks, replay timeline, bell, snapshots.</summary>
    public class FootprintRulesTests
    {
        // the sandbox court: lantern (−5, −4), snow x −7..7 / z −6..4, plate centred (5, 2.8), 1.6 m
        static readonly Vector2 Lantern = new Vector2(-5f, -4f);
        static readonly Rect Snow = Rect.MinMaxRect(-7f, -6f, 7f, 4f);
        static readonly Rect Plate = new Rect(4.2f, 2.0f, 1.6f, 1.6f);
        const float Dt = 1f / 60f, Speed = 3f;

        static FootprintRules New() => new FootprintRules("FP", Lantern, Snow, Plate, Speed, 1.5f);

        /// <summary>Walks the feet in a straight line at 4 m/s, sampling every frame.</summary>
        static void Walk(FootprintRules rules, ref Vector2 feet, Vector2 to, List<FootprintEvent> events = null,
            bool grounded = true, bool snowLevel = true, bool inRoom = true, bool stopWhenSettled = true)
        {
            while (true)
            {
                Vector2 step = Vector2.MoveTowards(feet, to, 4f * Dt);
                feet = step;
                rules.Sample(feet, grounded, snowLevel, inRoom, events);
                if ((feet - to).sqrMagnitude < 1e-8f) return;
                if (stopWhenSettled && rules.Phase != FootprintPhase.Recording && rules.Phase != FootprintPhase.Empty
                    && rules.Phase != FootprintPhase.Broken) return;
            }
        }

        static FootprintRules Recorded(out Vector2 feet)
        {
            FootprintRules rules = New();
            feet = new Vector2(-4.5f, -3.5f);
            rules.Sample(feet, true, true, true, null); // at the lantern
            Walk(rules, ref feet, new Vector2(5f, 2.8f));
            Assert.AreEqual(FootprintPhase.Recorded, rules.Phase);
            return rules;
        }

        static void RunReplay(FootprintRules rules, List<int> sunk = null)
        {
            for (int i = 0; i < 100000 && rules.Phase == FootprintPhase.Replaying; i++) rules.Tick(Dt, sunk);
        }

        [Test]
        public void StandingInTheCircle_RecordsNothing()
        {
            FootprintRules rules = New();
            var feet = new Vector2(-4.5f, -3.5f);
            Walk(rules, ref feet, new Vector2(-5.5f, -4.5f));
            Assert.AreEqual(FootprintPhase.Empty, rules.Phase);
            Assert.AreEqual(0, rules.Prints.Count);
        }

        [Test]
        public void WalkingOut_StartsWithAPrintAtTheEdge_ThenOneEveryStride()
        {
            FootprintRules rules = New();
            var events = new List<FootprintEvent>();
            var feet = new Vector2(-5f, -4f);
            rules.Sample(feet, true, true, true, events);
            Walk(rules, ref feet, new Vector2(1f, -4f), events);
            Assert.AreEqual(FootprintPhase.Recording, rules.Phase);
            Assert.AreEqual(FootprintEventKind.Started, events[0].Kind);
            Assert.Greater(rules.Prints[0].Position.x, -5f + 1.5f - 1e-3f, "first print just outside the circle");
            Assert.Less(rules.Prints[0].Position.x, -5f + 1.5f + 4f * Dt + 1e-3f);
            for (int i = 1; i < rules.Prints.Count; i++)
                Assert.AreEqual(FootprintRules.Stride, Vector2.Distance(rules.Prints[i - 1].Position, rules.Prints[i].Position), 1e-3f,
                    $"print {i} one stride after the previous (arc length, frame-rate independent)");
            int expected = 1 + Mathf.FloorToInt((1f - rules.Prints[0].Position.x) / FootprintRules.Stride);
            Assert.AreEqual(expected, rules.Prints.Count);
        }

        [Test]
        public void Prints_AlternateFeet_FaceTheWalk()
        {
            FootprintRules rules = Recorded(out _);
            for (int i = 0; i < rules.Prints.Count; i++)
            {
                Assert.AreEqual(i % 2 == 0, rules.Prints[i].Left, $"print {i} foot");
                Assert.AreEqual(1f, rules.Prints[i].Forward.magnitude, 1e-4f);
            }
            Vector2 walk = (new Vector2(5f, 2.8f) - new Vector2(-4.5f, -3.5f)).normalized;
            Assert.Greater(Vector2.Dot(rules.Prints[3].Forward, walk), 0.999f);
            Vector2 left = FootprintRules.DrawPosition(rules.Prints[0]), right = FootprintRules.DrawPosition(rules.Prints[1]);
            Vector2 side = new Vector2(-rules.Prints[0].Forward.y, rules.Prints[0].Forward.x); // left of the print
            Assert.Greater(Vector2.Dot(left - rules.Prints[0].Position, side), FootprintRules.SideOffset - 1e-4f);
            Vector2 side1 = new Vector2(-rules.Prints[1].Forward.y, rules.Prints[1].Forward.x);
            Assert.Less(Vector2.Dot(right - rules.Prints[1].Position, side1), -FootprintRules.SideOffset + 1e-4f);
        }

        [Test]
        public void SteppingOnThePlate_CompletesWithTheLastPrintOnIt()
        {
            FootprintRules rules = Recorded(out _);
            Assert.IsTrue(Plate.Contains(rules.Prints[rules.Prints.Count - 1].Position));
            Assert.AreEqual(FootprintBreak.None, rules.LastBreak);
            Assert.AreEqual(rules.Prints.Count, rules.Timeline.Count);
        }

        [Test]
        public void CompleteTrail_IsKept_WalkingOutAgainDoesNotRerecord()
        {
            FootprintRules rules = Recorded(out Vector2 feet);
            int count = rules.Prints.Count;
            Walk(rules, ref feet, new Vector2(-4.5f, -3.5f), stopWhenSettled: false);
            Walk(rules, ref feet, new Vector2(0f, 0f), stopWhenSettled: false);
            Assert.AreEqual(new Vector2(0f, 0f), feet);
            Assert.AreEqual(FootprintPhase.Recorded, rules.Phase);
            Assert.AreEqual(count, rules.Prints.Count);
        }

        [Test]
        public void TouchingGroundOffTheSnow_Breaks()
        {
            FootprintRules rules = New();
            var feet = new Vector2(-4.5f, -3.5f);
            rules.Sample(feet, true, true, true, null);
            var events = new List<FootprintEvent>();
            Walk(rules, ref feet, new Vector2(-4.5f, 5f), events); // onto the veranda (z > 4)
            Assert.AreEqual(FootprintPhase.Broken, rules.Phase);
            Assert.AreEqual(FootprintBreak.LeftSnow, rules.LastBreak);
            Assert.AreEqual(FootprintEventKind.Broken, events[events.Count - 1].Kind);
            Assert.Less(rules.Prints[rules.Prints.Count - 1].Position.y, 4f);
        }

        /// <summary>Ch6 §6.1 (2026-12-04): ice inside the snow rectangle takes no prints; walking round it records.</summary>
        [Test]
        public void StepOnIce_Breaks_WalkingRoundItRecords()
        {
            var ice = new[] { Rect.MinMaxRect(-2f, -5f, 2f, 3f) };
            var straight = new FootprintRules("FP", Lantern, Snow, Plate, Speed, 1.5f, ice);
            var feet = new Vector2(-4.5f, -3.5f);
            straight.Sample(feet, true, true, true, null);
            Walk(straight, ref feet, new Vector2(5f, 2.8f));
            Assert.AreEqual(FootprintPhase.Broken, straight.Phase, "across the ice");
            Assert.AreEqual(FootprintBreak.LeftSnow, straight.LastBreak);
            Assert.Less(straight.Prints[straight.Prints.Count - 1].Position.x, -2f, "the last print is before the ice");

            var round = new FootprintRules("FP", Lantern, Snow, Plate, Speed, 1.5f, ice);
            feet = new Vector2(-4.5f, -3.5f);
            round.Sample(feet, true, true, true, null);
            Walk(round, ref feet, new Vector2(-3f, -5.5f));
            Walk(round, ref feet, new Vector2(3f, -5.5f));
            Walk(round, ref feet, new Vector2(5f, 2.8f));
            Assert.AreEqual(FootprintPhase.Recorded, round.Phase, "round the ice");
            Assert.IsFalse(round.InSnow(new Vector2(0f, 0f)));
            Assert.IsTrue(round.InSnow(new Vector2(0f, -5.5f)));
        }

        [Test]
        public void StandingOnABoxTop_Breaks_LeavingTheRoomBreaks_ComingBackBreaks()
        {
            FootprintRules a = New();
            var feet = new Vector2(-4.5f, -3.5f);
            a.Sample(feet, true, true, true, null);
            Walk(a, ref feet, new Vector2(0f, -3.5f));
            a.Sample(feet, true, false, true, null);
            Assert.AreEqual(FootprintBreak.LeftSnow, a.LastBreak);

            FootprintRules b = New();
            feet = new Vector2(-4.5f, -3.5f);
            b.Sample(feet, true, true, true, null);
            Walk(b, ref feet, new Vector2(0f, -3.5f));
            b.Sample(feet, true, true, false, null);
            Assert.AreEqual(FootprintBreak.LeftRoom, b.LastBreak);

            FootprintRules c = New();
            feet = new Vector2(-4.5f, -3.5f);
            c.Sample(feet, true, true, true, null);
            Walk(c, ref feet, new Vector2(0f, -3.5f));
            Walk(c, ref feet, new Vector2(-4.8f, -3.9f));
            Assert.AreEqual(FootprintBreak.BackAtLantern, c.LastBreak);
        }

        [Test]
        public void Jump_NoPrintsInTheAir_ALandingPrint()
        {
            FootprintRules rules = New();
            var feet = new Vector2(-4.5f, -3.5f);
            rules.Sample(feet, true, true, true, null);
            Walk(rules, ref feet, new Vector2(-1f, -3.5f));
            int before = rules.Prints.Count;
            Walk(rules, ref feet, new Vector2(1.5f, -3.5f), grounded: false);
            Assert.AreEqual(before, rules.Prints.Count, "nothing while airborne");
            rules.Sample(feet, true, true, true, null);
            Assert.AreEqual(before + 1, rules.Prints.Count, "a print where it lands");
            Assert.AreEqual(1.5f, rules.Prints[rules.Prints.Count - 1].Position.x, 1e-4f);
            Assert.AreEqual(FootprintPhase.Recording, rules.Phase);
        }

        [Test]
        public void TooLong_Breaks()
        {
            FootprintRules rules = New();
            var feet = new Vector2(-4.5f, -3.5f);
            rules.Sample(feet, true, true, true, null);
            for (int lap = 0; lap < 40 && (lap == 0 || rules.Phase == FootprintPhase.Recording); lap++)
            {
                Walk(rules, ref feet, new Vector2(6f, -5f));
                Walk(rules, ref feet, new Vector2(-2f, -5f));
            }
            Assert.AreEqual(FootprintPhase.Broken, rules.Phase);
            Assert.AreEqual(FootprintBreak.TooLong, rules.LastBreak);
            Assert.LessOrEqual(rules.Prints.Count, FootprintRules.MaxPrints);
        }

        [Test]
        public void BrokenTrail_RerecordedByWalkingOutOfTheCircleAgain()
        {
            FootprintRules rules = New();
            var feet = new Vector2(-4.5f, -3.5f);
            rules.Sample(feet, true, true, true, null);
            Walk(rules, ref feet, new Vector2(-4.5f, 5f));
            Assert.AreEqual(FootprintPhase.Broken, rules.Phase);
            Walk(rules, ref feet, new Vector2(2f, 0f)); // wandering outside the circle: nothing
            Assert.AreEqual(FootprintPhase.Broken, rules.Phase);
            Walk(rules, ref feet, new Vector2(-4.6f, -3.6f));
            Walk(rules, ref feet, new Vector2(5f, 2.8f));
            Assert.AreEqual(FootprintPhase.Recorded, rules.Phase);
            Assert.Greater(rules.Prints[0].Position.y, -4f, "the old prints are gone; the new trail starts at the circle");
        }

        [Test]
        public void ReplayTimes_ConstantPace_FromTheBell()
        {
            var positions = new[] { Vector2.zero, new Vector2(0.7f, 0f), new Vector2(1.4f, 0f), new Vector2(1.4f, 2.1f) };
            float[] t = FootprintRules.ReplayTimes(positions, 3f);
            Assert.AreEqual(FootprintRules.RingDelay, t[0], 1e-5f);
            Assert.AreEqual(FootprintRules.RingDelay + 0.7f / 3f, t[1], 1e-5f);
            Assert.AreEqual(FootprintRules.RingDelay + 3.5f / 3f, t[3], 1e-5f);
        }

        [Test]
        public void Ring_Complete_SinksInOrder_EndsHeld()
        {
            FootprintRules rules = Recorded(out _);
            Assert.AreEqual(FootprintRingResult.Replaying, rules.WouldRing());
            Assert.AreEqual(FootprintRingResult.Replaying, rules.Ring());
            Assert.AreEqual(FootprintPhase.Replaying, rules.Phase);
            Assert.IsTrue(rules.Active);
            Assert.IsFalse(rules.Pressing);
            var sunk = new List<int>();
            rules.Tick(FootprintRules.RingDelay - 0.01f, sunk);
            Assert.AreEqual(0, sunk.Count, "nothing before the delay");
            RunReplay(rules, sunk);
            CollectionAssert.AreEqual(Enumerable.Range(0, rules.Prints.Count).ToList(), sunk);
            Assert.AreEqual(FootprintPhase.Held, rules.Phase);
            Assert.IsTrue(rules.Pressing);
            Assert.IsTrue(rules.Prints.All(p => p.Sunk));
            Assert.GreaterOrEqual(rules.ReplayTime, rules.ReplayDuration - 1e-4f);
        }

        [Test]
        public void Ring_Busy_Held_NoTrail_Recording_ChangeNothing()
        {
            FootprintRules empty = New();
            Assert.AreEqual(FootprintRingResult.NoTrail, empty.Ring());
            Assert.AreEqual(FootprintPhase.Empty, empty.Phase);

            FootprintRules recording = New();
            var feet = new Vector2(-4.5f, -3.5f);
            recording.Sample(feet, true, true, true, null);
            Walk(recording, ref feet, new Vector2(0f, -3.5f));
            Assert.AreEqual(FootprintRingResult.Recording, recording.Ring());

            FootprintRules rules = Recorded(out _);
            rules.Ring();
            rules.Tick(1f, null);
            int sunk = rules.SunkCount;
            Assert.AreEqual(FootprintRingResult.Busy, rules.Ring());
            Assert.AreEqual(sunk, rules.SunkCount, "ringing again mid-replay does not restart it");
            RunReplay(rules);
            Assert.AreEqual(FootprintRingResult.Held, rules.Ring());
            Assert.AreEqual(FootprintPhase.Held, rules.Phase);
        }

        [Test]
        public void BrokenTrail_Replays_ToItsEnd_PressesNothing_CanBeRungAgain()
        {
            FootprintRules rules = New();
            var feet = new Vector2(-4.5f, -3.5f);
            rules.Sample(feet, true, true, true, null);
            Walk(rules, ref feet, new Vector2(-4.5f, 5f));
            Assert.AreEqual(FootprintRingResult.Replaying, rules.Ring());
            Assert.IsFalse(rules.ReplayComplete);
            RunReplay(rules);
            Assert.AreEqual(FootprintPhase.Broken, rules.Phase);
            Assert.IsFalse(rules.Pressing);
            Assert.AreEqual(rules.Prints.Count, rules.SunkCount);
            Assert.AreEqual(FootprintRingResult.Replaying, rules.Ring(), "an incomplete trail can be replayed again");
            Assert.AreEqual(0, rules.SunkCount);
        }

        [Test]
        public void Snapshot_SettlesReplayAndRecording_RestoreRoundTrips()
        {
            FootprintRules rules = Recorded(out _);
            FootprintRules.State recorded = rules.Snapshot();
            rules.Ring();
            rules.Tick(1f, null);
            FootprintRules.State mid = rules.Snapshot();
            Assert.AreEqual(FootprintPhase.Held, mid.Phase, "a complete replay snapshots as its outcome");
            Assert.IsTrue(mid.Prints.All(p => p.Sunk));

            rules.Restore(recorded);
            Assert.AreEqual(FootprintPhase.Recorded, rules.Phase);
            Assert.IsFalse(rules.Pressing);
            Assert.AreEqual(0, rules.SunkCount);
            Assert.AreEqual(FootprintRingResult.Replaying, rules.Ring());

            rules.Restore(mid);
            Assert.AreEqual(FootprintPhase.Held, rules.Phase);
            Assert.IsTrue(rules.Pressing);

            FootprintRules rec = New();
            var feet = new Vector2(-4.5f, -3.5f);
            rec.Sample(feet, true, true, true, null);
            Walk(rec, ref feet, new Vector2(0f, -3.5f));
            FootprintRules.State interrupted = rec.Snapshot();
            Assert.AreEqual(FootprintPhase.Broken, interrupted.Phase);
            Assert.AreEqual(FootprintBreak.Interrupted, interrupted.LastBreak);

            rules.Restore(null);
            Assert.AreEqual(FootprintPhase.Empty, rules.Phase);
            Assert.AreEqual(0, rules.Prints.Count);
        }

        [Test]
        public void Clear_ForgetsEverything()
        {
            FootprintRules rules = Recorded(out _);
            rules.Ring();
            RunReplay(rules);
            rules.Clear();
            Assert.AreEqual(FootprintPhase.Empty, rules.Phase);
            Assert.IsFalse(rules.Pressing);
            Assert.AreEqual(0, rules.Prints.Count);
            Assert.AreEqual(FootprintRingResult.NoTrail, rules.Ring());
        }

        [Test]
        public void FromPositions_AlternatesAndFacesTheNextPrint()
        {
            var positions = new List<Vector2> { Vector2.zero, new Vector2(0f, 0.7f), new Vector2(0.7f, 0.7f) };
            List<FootprintPrint> prints = FootprintRules.FromPositions(positions, sunk: true);
            Assert.AreEqual(3, prints.Count);
            Assert.IsTrue(prints[0].Left && !prints[1].Left && prints[2].Left);
            Assert.AreEqual(Vector2.up, prints[0].Forward);
            Assert.AreEqual(Vector2.right, prints[2].Forward);
            Assert.IsTrue(prints.All(p => p.Sunk));
        }

        [Test]
        public void SandboxLayout_MatchesTheseRules()
        {
            LevelLayout level = LevelLayout.FromJson(System.IO.File.ReadAllText("Assets/_Project/Data/Levels/Sandbox_SnowInn_Footprints_01.json"));
            (RoomLayout room, FootprintLayout trail) = level.FindFootprints("FP_Y_1");
            Assert.AreEqual(Lantern, trail.LanternXZ);
            Assert.AreEqual(Snow, trail.SnowRect(room));
            FixtureLayout tray = room.fixtures.Find(f => f.HasPlate && f.plate.id == trail.plate);
            Rect plate = FootprintLayout.PlateRect(tray);
            Assert.AreEqual(Plate.xMin, plate.xMin, 1e-5f);
            Assert.AreEqual(Plate.yMin, plate.yMin, 1e-5f);
            Assert.AreEqual(Plate.width, plate.width, 1e-5f);
        }
    }
}
