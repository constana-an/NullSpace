using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    public class LightBeamSolverTests
    {
        sealed class FakeWorld : IBeamWorld
        {
            public readonly Queue<BeamHit> Hits = new Queue<BeamHit>();
            public readonly List<float> Ranges = new List<float>();
            public readonly List<Vector3> Origins = new List<Vector3>();
            public readonly List<Vector3> Directions = new List<Vector3>();
            public readonly List<string> Passed = new List<string>();
            public bool DoorPasses = true;
            public bool Loop;
            public Vector3 OutDirection = Vector3.right;
            public Vector3 OutPoint = new Vector3(10f, 0f, 0f);
            public Func<Vector3, string> FindRoom = p => p.x < 5f ? "Room_A" : "Room_B";

            public bool Raycast(Vector3 origin, Vector3 dir, float maxDistance, out BeamHit hit)
            {
                Origins.Add(origin);
                Directions.Add(dir);
                Ranges.Add(maxDistance);
                if (Loop)
                {
                    hit = new BeamHit { Kind = BeamHitKind.Door, Id = "Loop", Distance = 0f, Point = origin };
                    return true;
                }
                if (Hits.Count == 0 || Hits.Peek().Distance > maxDistance) { hit = default; return false; }
                hit = Hits.Dequeue();
                hit.Point = origin + dir * hit.Distance;
                return true;
            }

            public bool TryPassDoor(string socketId, Vector3 point, Vector3 dir, out Vector3 outPoint, out Vector3 outDir)
            {
                Passed.Add(socketId);
                outPoint = Loop ? point : OutPoint;
                outDir = OutDirection;
                return DoorPasses;
            }

            public string RoomAt(Vector3 p) => FindRoom(p);

            public void Add(BeamHitKind kind, string id = null, float distance = 2f, Vector3 normal = default) =>
                Hits.Enqueue(new BeamHit { Kind = kind, Id = id, Distance = distance, Normal = normal });
        }

        static float Length(BeamTrace trace) => trace.Segments.Sum(s => Vector3.Distance(s.From, s.To));

        [Test]
        public void Constants_MatchContract()
        {
            Assert.AreEqual(4, LightBeamSolver.MaxDoorHops);
            Assert.AreEqual(60f, LightBeamSolver.MaxLength);
            Assert.AreEqual(0.2f, LightBeamSolver.FacingThreshold);
        }

        [Test]
        public void ApertureAdmits_OnlyFacesTowardSunAboveThreshold()
        {
            Assert.IsTrue(LightBeamSolver.ApertureAdmits(Vector3.up, Vector3.down * 10f));
            Assert.IsFalse(LightBeamSolver.ApertureAdmits(Vector3.down, Vector3.down));
            Assert.IsFalse(LightBeamSolver.ApertureAdmits(Vector3.right, Vector3.down));
            Assert.IsFalse(LightBeamSolver.ApertureAdmits(new Vector3(0.98f, 0.199f, 0f), Vector3.down));
            Assert.IsTrue(LightBeamSolver.ApertureAdmits(new Vector3(0.97f, 0.21f, 0f), Vector3.down));
        }

        [Test]
        public void NoHit_EndsAtMaxLength_WithRoomIdAndNormalisedDirection()
        {
            var world = new FakeWorld();
            BeamTrace trace = LightBeamSolver.Trace(Vector3.zero, Vector3.forward * 3f, world);
            Assert.AreEqual(1, trace.Segments.Count);
            Assert.AreEqual(Vector3.forward * 60f, trace.Segments[0].To);
            Assert.AreEqual("Room_A", trace.Segments[0].RoomId);
            Assert.IsNull(trace.LitSensor);
            Assert.AreEqual(Vector3.forward, world.Directions[0]);
        }

        [Test]
        public void Blocker_StopsBeforeLaterHits()
        {
            var world = new FakeWorld();
            world.Add(BeamHitKind.Blocker, distance: 3f);
            world.Add(BeamHitKind.Sensor, "Hidden", normal: Vector3.back);
            BeamTrace trace = LightBeamSolver.Trace(Vector3.zero, Vector3.forward, world);
            Assert.AreEqual(3f, Length(trace), 1e-4f);
            Assert.AreEqual(1, trace.Segments.Count);
            Assert.IsNull(trace.LitSensor);
            Assert.AreEqual(1, world.Hits.Count);
        }

        [TestCase(0f, 0f, -1f, true)]
        [TestCase(0f, 0f, 1f, false)]
        [TestCase(0f, 1f, 0f, false)]
        [TestCase(1f, 0f, -0.1f, false)]
        [TestCase(0.97f, 0f, -0.21f, true)]
        public void Sensor_LightsOnlyWhenFrontFacesBeam_AndAlwaysEndsTrace(float x, float y, float z, bool lit)
        {
            var world = new FakeWorld();
            world.Add(BeamHitKind.Sensor, "Sensor", normal: new Vector3(x, y, z));
            world.Add(BeamHitKind.Door, "Later");
            BeamTrace trace = LightBeamSolver.Trace(Vector3.zero, Vector3.forward, world);
            Assert.AreEqual(lit ? "Sensor" : null, trace.LitSensor);
            Assert.AreEqual(1, trace.Segments.Count);
            Assert.IsEmpty(world.Passed);
        }

        [Test]
        public void UnpassableDoor_IsABlocker()
        {
            var world = new FakeWorld { DoorPasses = false };
            world.Add(BeamHitKind.Door, "Sealed");
            world.Add(BeamHitKind.Sensor, "Behind", normal: Vector3.left);
            BeamTrace trace = LightBeamSolver.Trace(Vector3.zero, Vector3.forward, world);
            Assert.AreEqual(1, trace.Segments.Count);
            Assert.IsNull(trace.LitSensor);
            CollectionAssert.AreEqual(new[] { "Sealed" }, world.Passed);
        }

        [Test]
        public void DoorPass_UsesMappedOriginDirectionAndRoom_AndReducesRemainingLength()
        {
            var world = new FakeWorld { OutDirection = Vector3.right * 5f };
            world.Add(BeamHitKind.Door, "FoldDoor", 3f);
            world.Add(BeamHitKind.Sensor, "Sensor", 4f, Vector3.left);
            BeamTrace trace = LightBeamSolver.Trace(Vector3.zero, Vector3.forward, world);
            Assert.AreEqual("Sensor", trace.LitSensor);
            Assert.AreEqual(2, trace.Segments.Count);
            Assert.AreEqual(world.OutPoint, trace.Segments[1].From);
            Assert.AreEqual(world.OutPoint + Vector3.right * 4f, trace.Segments[1].To);
            CollectionAssert.AreEqual(new[] { "Room_A", "Room_B" }, trace.Segments.Select(s => s.RoomId));
            CollectionAssert.AreEqual(new[] { 60f, 57f }, world.Ranges);
            Assert.AreEqual(Vector3.right, world.Directions[1]);
            Assert.AreEqual(7f, Length(trace), 1e-4f);
        }

        [Test]
        public void FourDoorChain_CanLightSensorAfterFourthPass()
        {
            var world = new FakeWorld();
            for (int i = 0; i < 4; i++) world.Add(BeamHitKind.Door, "Door" + i);
            world.Add(BeamHitKind.Sensor, "Sensor", normal: Vector3.left);
            BeamTrace trace = LightBeamSolver.Trace(Vector3.zero, Vector3.forward, world);
            Assert.AreEqual(4, world.Passed.Count);
            Assert.AreEqual(5, trace.Segments.Count);
            Assert.AreEqual("Sensor", trace.LitSensor);
        }

        [Test]
        public void FifthDoor_IsNotPassed()
        {
            var world = new FakeWorld();
            for (int i = 0; i < 6; i++) world.Add(BeamHitKind.Door, "Door" + i);
            BeamTrace trace = LightBeamSolver.Trace(Vector3.zero, Vector3.forward, world);
            Assert.AreEqual(4, world.Passed.Count);
            Assert.AreEqual(5, trace.Segments.Count);
            Assert.IsNull(trace.LitSensor);
        }

        [Test]
        public void ZeroDistanceSelfLoop_TerminatesAtHopLimit()
        {
            var world = new FakeWorld { Loop = true };
            BeamTrace trace = LightBeamSolver.Trace(Vector3.zero, Vector3.forward, world);
            Assert.AreEqual(4, world.Passed.Count);
            Assert.AreEqual(5, trace.Segments.Count);
            Assert.AreEqual(0f, Length(trace));
        }

        [Test]
        public void LengthCap_AppliesAcrossDoorMappings_AndSupportsUnknownRoom()
        {
            var world = new FakeWorld { FindRoom = _ => null };
            world.Add(BeamHitKind.Door, "Door", 40f);
            world.Add(BeamHitKind.Sensor, "TooFar", 21f, Vector3.left);
            BeamTrace trace = LightBeamSolver.Trace(Vector3.zero, Vector3.forward, world);
            Assert.AreEqual(60f, Length(trace), 1e-4f);
            Assert.AreEqual(20f, world.Ranges[1]);
            Assert.IsNull(trace.LitSensor);
            Assert.IsTrue(trace.Segments.All(s => s.RoomId == null));
        }

        [Test]
        public void SensorAtLengthCap_IsLit_ButDoorAtCapIsNotPassed()
        {
            var world = new FakeWorld();
            world.Add(BeamHitKind.Sensor, "AtLimit", 60f, Vector3.back);
            Assert.AreEqual("AtLimit", LightBeamSolver.Trace(Vector3.zero, Vector3.forward, world).LitSensor);
            world.Add(BeamHitKind.Door, "AtLimit", 60f);
            LightBeamSolver.Trace(Vector3.zero, Vector3.forward, world);
            Assert.IsEmpty(world.Passed);
        }
    }
}
