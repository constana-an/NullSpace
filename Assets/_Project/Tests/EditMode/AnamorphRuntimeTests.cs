using System.Collections.Generic;
using System.Linq;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Ch5 P2b pure parts: paint baking, the accidental-alignment sampler, figure timing, concealment and snapshots.</summary>
    public class AnamorphRuntimeTests
    {
        /// <summary>A quad facing −Z at depth <paramref name="z"/>, x ∈ [x0, x1], y ∈ [y0, y1].</summary>
        static AnamorphPaintBaker.Target Quad(int id, float z, float x0, float x1, float y0, float y1) =>
            new AnamorphPaintBaker.Target(id,
                new[] { new Vector3(x0, y0, z), new Vector3(x1, y0, z), new Vector3(x1, y1, z), new Vector3(x0, y1, z) },
                new[] { 0, 2, 1, 0, 3, 2 });

        static readonly Vector3 Eye = Vector3.zero;

        // ------------------------------------------------------------------ baking

        [Test]
        public void Bake_SplitsAcrossDepths_AndEveryCornerProjectsBackOntoTheStroke()
        {
            // Wall at z = 10, an occluder at z = 5 covering the left half of the view (x < 0).
            var targets = new List<AnamorphPaintBaker.Target> { Quad(0, 10f, -20f, 20f, -20f, 20f), Quad(1, 5f, -10f, 0f, -10f, 10f) };
            Vector3 origin = new Vector3(-1f, -0.1f, 8f), along = new Vector3(2f, 0f, 0f), across = new Vector3(0f, 0.2f, 0f);
            var quads = new List<AnamorphPaintBaker.Quad>();
            int n = AnamorphPaintBaker.PaintStroke(targets, origin, along, across, p => (Eye, p - Eye), quads);

            Assert.Greater(n, 0);
            Assert.IsTrue(quads.Any(q => q.Target == 0) && quads.Any(q => q.Target == 1), "paint lands at both depths");
            foreach (var q in quads)
            {
                float z = q.Target == 0 ? 10f : 5f;
                foreach (Vector3 c in new[] { q.A, q.B, q.C, q.D })
                {
                    Assert.AreEqual(z - AnamorphPaintBaker.DefaultLift, c.z, 1e-3f, "lifted towards the eye");
                    Vector3 onPlane = c * (8f / c.z); // back along the eye ray to the stroke plane z = 8
                    Assert.That(onPlane.x, Is.InRange(-1.02f, 1.02f));
                    Assert.That(onPlane.y, Is.InRange(-0.12f, 0.12f));
                }
                Assert.AreEqual(-1f, q.Normal.z, 1e-4f, "normal faces the eye");
            }
            // The occluder edge is at x = 0 on the z = 5 plane: occluder paint only left of it, wall paint only right.
            Assert.IsTrue(quads.Where(q => q.Target == 1).All(q => q.Centre.x < 0f));
            Assert.IsTrue(quads.Where(q => q.Target == 0).All(q => q.Centre.x > -0.05f));
            float area = quads.Sum(q => q.SourceArea);
            Assert.AreEqual(0.4f, area, 0.02f, "source cells tile the stroke (minus the split-out sliver at the edge)");
        }

        [Test]
        public void Bake_NothingInView_PaintsNothing()
        {
            var targets = new List<AnamorphPaintBaker.Target> { Quad(0, -10f, -5f, 5f, -5f, 5f) }; // behind the eye
            var quads = new List<AnamorphPaintBaker.Quad>();
            Assert.AreEqual(0, AnamorphPaintBaker.PaintStroke(targets, new Vector3(0f, 0f, 3f), Vector3.right, Vector3.up,
                p => (Eye, p - Eye), quads));
        }

        [Test]
        public void Cast_FindsNearest_BothSides()
        {
            var targets = new List<AnamorphPaintBaker.Target> { Quad(0, 10f, -5f, 5f, -5f, 5f), Quad(1, 4f, -5f, 5f, -5f, 5f) };
            Assert.IsTrue(AnamorphPaintBaker.Cast(targets, Eye, Vector3.forward, 100f, out var hit));
            Assert.AreEqual(1, hit.Target);
            Assert.AreEqual(4f, hit.Distance, 1e-4f);
            Assert.IsTrue(AnamorphPaintBaker.Cast(targets, new Vector3(0f, 0f, 20f), Vector3.back, 100f, out hit));
            Assert.AreEqual(0, hit.Target);
            Assert.AreEqual(1f, hit.Normal.z, 1e-4f, "back face: normal still faces the ray");
            Assert.IsFalse(AnamorphPaintBaker.Cast(targets, Eye, Vector3.forward, 3f, out _), "max distance");
        }

        // ------------------------------------------------------------------ accidental alignment

        static List<(Vector3, Vector3, Vector3)> OneStroke => new List<(Vector3, Vector3, Vector3)>
            { (new Vector3(-1f, 0f, 8f), new Vector3(2f, 0f, 0f), new Vector3(0f, 0.5f, 0f)) };

        [Test]
        public void Alignment_PaintInTheOutlinePlane_IsLegibleFromEverywhere()
        {
            var samples = new List<(Vector3, float)>();
            for (float x = -0.9f; x <= 0.9f; x += 0.2f) samples.Add((new Vector3(x, 0.25f, 8f), 1f));
            Assert.AreEqual(1f, AnamorphAlignmentCheck.Coverage(new Vector3(3f, 1f, 0f), OneStroke, samples), 1e-4f);
            var findings = AnamorphAlignmentCheck.Check(new[] { new Vector3(3f, 1.65f, 0f), new Vector3(0.2f, 1.65f, 0f) },
                new Vector3(0f, 1.65f, 0f), Vector3.zero, Vector3.up, 0.35f, 0.5f, OneStroke, samples);
            Assert.AreEqual(1, findings.Count, "the spot inside the ring is skipped");
            Assert.IsFalse(findings[0].Gameplay);
            StringAssert.Contains("(3.00, 1.65, 0.00)", findings[0].ToString());
        }

        [Test]
        public void Alignment_PaintAtOtherDepths_OnlyAssemblesFromTheEye()
        {
            // Paint spread over depths 12..20 along the eye rays through the stroke: real anamorphic paint.
            var samples = new List<(Vector3, float)>();
            int i = 0;
            for (float x = -0.9f; x <= 0.9f; x += 0.2f, i++)
            {
                Vector3 onStroke = new Vector3(x, 0.25f, 8f);
                samples.Add((onStroke * ((12f + i) / 8f), 1f));
            }
            Assert.AreEqual(1f, AnamorphAlignmentCheck.Coverage(Eye, OneStroke, samples), 1e-4f);
            Assert.Less(AnamorphAlignmentCheck.Coverage(new Vector3(2f, 0f, 0f), OneStroke, samples), AnamorphAlignmentCheck.DefaultCoverage);
            var findings = AnamorphAlignmentCheck.Check(new[] { new Vector3(2f, 0f, 0f) }, Eye, Eye, Vector3.up, 0.35f, 0.5f,
                OneStroke, samples);
            Assert.IsEmpty(findings);
        }

        /// <summary>The reported other direction: paint that fills the stroke covers it; paint bunched at one end of the
        /// stroke still lands on it (paint-on-strokes 100 %) but covers only that end.</summary>
        [Test]
        public void StrokeCoverage_CountsHowMuchOfTheOutlineThePaintFills()
        {
            var full = new List<(Vector3, float)>();
            for (float x = -0.95f; x <= 0.95f; x += 0.1f)
                for (float y = 0.05f; y <= 0.45f; y += 0.1f) full.Add((new Vector3(x, y, 8f), 1f));
            Assert.AreEqual(1f, AnamorphAlignmentCheck.StrokeCoverage(Eye, OneStroke, full), 1e-4f);

            var bunched = new List<(Vector3, float)>();
            for (float x = -0.95f; x <= -0.55f; x += 0.1f)
                for (float y = 0.05f; y <= 0.45f; y += 0.1f) bunched.Add((new Vector3(x, y, 8f), 1f));
            Assert.AreEqual(1f, AnamorphAlignmentCheck.Coverage(Eye, OneStroke, bunched), 1e-4f, "every point is on the stroke");
            float covered = AnamorphAlignmentCheck.StrokeCoverage(Eye, OneStroke, bunched);
            Assert.Greater(covered, 0.2f);
            Assert.Less(covered, 0.35f, "…but it fills only the stroke's left end");
            Assert.AreEqual(0f, AnamorphAlignmentCheck.StrokeCoverage(Eye, OneStroke, new List<(Vector3, float)>()));
        }

        [Test]
        public void Alignment_SpotWithinPositionTolerance_IsAGameplayFinding()
        {
            // A ledge above the stand point: outside the (floor) ring test only if horizontally away — use a tiny ring.
            var findings = AnamorphAlignmentCheck.Check(new[] { new Vector3(0.25f, 1.65f, 0f) }, new Vector3(0f, 1.65f, 0f),
                Vector3.zero, Vector3.up, 0.35f, 0.1f, OneStroke, new List<(Vector3, float)>());
            Assert.AreEqual(1, findings.Count);
            Assert.IsTrue(findings[0].Gameplay);
            StringAssert.Contains("within 0.25 m", findings[0].ToString());
        }

        [Test]
        public void Thin_KeepsAtMostMax()
        {
            var samples = Enumerable.Range(0, 1000).Select(k => (new Vector3(k, 0f, 0f), 1f)).ToList();
            Assert.LessOrEqual(AnamorphAlignmentCheck.Thin(samples, 100).Count, 100);
            Assert.AreEqual(10, AnamorphAlignmentCheck.Thin(samples.Take(10).ToList(), 100).Count);
        }

        // ------------------------------------------------------------------ timing

        [Test]
        public void Figure_HoldMustBeUnbroken()
        {
            var s = new AnamorphFigureState(0.5f, timed: false);
            Assert.AreEqual(AnamorphFigureState.Change.None, s.Step(0.3f, true, true));
            Assert.AreEqual(0.6f, s.HoldProgress, 1e-4f);
            s.Step(0.1f, false, true);
            Assert.AreEqual(0f, s.HoldProgress, "a break restarts the hold");
            s.Step(0.3f, true, true);
            Assert.AreEqual(AnamorphFigureState.Change.BecameReal, s.Step(0.25f, true, true));
            Assert.IsTrue(s.IsReal);
            Assert.AreEqual(AnamorphFigureState.Change.None, s.Step(100f, false, true), "permanent: stays real");
            Assert.IsTrue(s.IsReal);
            s.Set(false);
            Assert.IsFalse(s.IsReal);
        }

        [Test]
        public void Timed_LingersBlinksAndVanishes_RealignRefills()
        {
            var s = new AnamorphFigureState(0.5f, timed: true);
            s.Step(0.6f, true, true);
            Assert.IsTrue(s.IsReal);
            s.Step(1.0f, false, true);
            Assert.IsTrue(s.IsReal);
            Assert.IsFalse(s.Blinking, "1.5 s left > 1.2 s blink");
            s.Step(0.5f, false, true);
            Assert.IsTrue(s.Blinking);
            s.Step(0.1f, true, true);
            Assert.AreEqual(AnamorphMath.TimedLinger, s.LingerLeft, 1e-4f, "re-aligning refills the linger");
            s.Step(2.0f, false, true);
            Assert.IsTrue(s.IsReal);
            Assert.AreEqual(AnamorphFigureState.Change.Vanished, s.Step(0.6f, false, true));
            Assert.IsFalse(s.IsReal);
        }

        [Test]
        public void Timed_ProtectionHoldsItUntilAllowed()
        {
            var s = new AnamorphFigureState(0.5f, timed: true);
            s.Step(0.6f, true, true);
            Assert.AreEqual(AnamorphFigureState.Change.None, s.Step(5f, false, mayVanish: false));
            Assert.IsTrue(s.IsReal);
            Assert.IsTrue(s.HeldByProtection);
            Assert.AreEqual(AnamorphFigureState.Change.Vanished, s.Step(0.01f, false, mayVanish: true));
        }

        // ------------------------------------------------------------------ concealment and snapshots

        static LevelLayout GraphLevel()
        {
            RoomLayout Room(string id) => new RoomLayout { roomId = id, size = new Vector3(8f, 4f, 8f) };
            RoomLayout a = Room("Room_A"), b = Room("Room_B");
            a.doors.Add(new DoorLayout { socketId = "A_1", wall = "North", kind = DoorKinds.Fixed, concealed = true });
            a.doors.Add(new DoorLayout { socketId = "A_2", wall = "South", kind = DoorKinds.Fixed, discovered = true });
            b.doors.Add(new DoorLayout { socketId = "B_1", wall = "South", kind = DoorKinds.Fixed, discovered = true });
            var level = new LevelLayout { levelId = "G", rooms = new List<RoomLayout> { a, b } };
            level.connections.Add(new ConnectionLayout { a = "A_1", b = "B_1" });
            return level;
        }

        [Test]
        public void Conceal_UndoesAReveal_AndOnlyForConcealableSockets()
        {
            RoomGraph g = RoomGraph.FromLayout(GraphLevel());
            var events = new List<(string, bool)>();
            g.ConcealedChanged += (id, c) => events.Add((id, c));
            Assert.IsFalse(g.Conceal("A_1"), "already concealed");
            Assert.IsTrue(g.Reveal("A_1"));
            g.Discover("A_1");
            Assert.IsTrue(g.IsTraversable("A_1"));
            Assert.IsTrue(g.Conceal("A_1"));
            Assert.IsTrue(g.IsConcealed("A_1"));
            Assert.IsFalse(g.Socket("A_1").IsDiscovered, "a wall again: undiscovered");
            Assert.IsFalse(g.IsTraversable("A_1"));
            Assert.AreEqual("B_1", g.PartnerOf("A_1"), "the link survives concealment");
            Assert.IsFalse(g.Conceal("A_2"), "never authored concealed");
            Assert.IsFalse(g.Conceal("Nope"));
            CollectionAssert.AreEqual(new[] { ("A_1", false), ("A_1", true) }, events);
        }

        [Test]
        public void Snapshot_RealFigures_RoundTrip()
        {
            var snapshot = new WorldSnapshot { levelId = "Sandbox_Anamorph_02" };
            snapshot.RecordRealFigures(new[] { "F_ROT", "F_DOOR" });
            CollectionAssert.AreEqual(new[] { "F_DOOR", "F_ROT" }, snapshot.figures, "sorted");
            WorldSnapshot back = WorldSnapshot.FromJson(snapshot.ToJson());
            CollectionAssert.AreEqual(new[] { "F_DOOR", "F_ROT" }, back.figures);
            snapshot.RecordRealFigures(null);
            CollectionAssert.IsEmpty(snapshot.figures);
        }

        [Test]
        public void Solver_ConcealedDoor_GetsAWallInfillWithCollider()
        {
            var room = new RoomLayout { roomId = "Room_A", size = new Vector3(8f, 4f, 8f), wallThickness = 0.25f };
            room.doors.Add(new DoorLayout { socketId = "A_1", wall = "East", offset = 1f, concealed = true });
            room.doors.Add(new DoorLayout { socketId = "A_2", wall = "West" });
            List<BoxSpec> boxes = GreyboxRoomSolver.SolveBoxes(room);
            var panels = boxes.Where(b => b.Part == GreyboxPart.ConcealPanel).ToList();
            Assert.AreEqual(1, panels.Count, "only the concealed door");
            BoxSpec panel = panels[0];
            Assert.AreEqual(GreyboxRoomSolver.ConcealPanelPrefix + "A_1", panel.Name);
            Assert.IsTrue(panel.HasCollider);
            Assert.AreEqual(4.125f, panel.Center.x, 1e-3f, "in the wall's centre plane");
            Assert.AreEqual(1f, panel.Center.z, 1e-3f);
            float f = room.doors[0].frameThickness;
            Assert.AreEqual(1.1f + f * 0.5f, panel.Center.y, 1e-3f, "covers the head bar too");
            Vector3 size = panel.Rotation * panel.Size;
            Assert.AreEqual(0.25f, Mathf.Abs(size.x), 1e-3f);
            Assert.AreEqual(2.2f + f, Mathf.Abs(size.y), 1e-3f, "opening + head (no sill bar)");
            Assert.AreEqual(2.2f + 2f * f, Mathf.Abs(size.z), 1e-3f, "opening + both jambs: no gap where the frame was");
        }
    }
}
