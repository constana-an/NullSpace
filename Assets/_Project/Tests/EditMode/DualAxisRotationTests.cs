using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.EditMode
{
    public class DualAxisRotationTests
    {
        const string Sandbox = "Assets/_Project/Data/Levels/Sandbox_DualAxis_01.json";
        readonly List<GameObject> m_Created = new List<GameObject>();
        readonly List<IRotationPassenger> m_Passengers = new List<IRotationPassenger>();

        [TearDown]
        public void TearDown()
        {
            foreach (var passenger in m_Passengers) RotationPassengers.Unregister(passenger);
            foreach (GameObject go in m_Created) if (go != null) Object.DestroyImmediate(go);
            m_Passengers.Clear();
            m_Created.Clear();
        }

        static RoomLayout Cube() => new RoomLayout
        {
            roomId = "DualTest", size = Vector3.one * 8f, ceiling = true,
            rotation = new RotationLayout { allowedAxes = new List<string> { "X", "Z" } }
        };

        RoomShell Build(RoomLayout layout)
        {
            GameObject go = GreyboxRoomBuilder.Build(layout, default);
            m_Created.Add(go);
            Physics.SyncTransforms();
            return go.GetComponent<RoomShell>();
        }

        static List<string> StepsTo(RoomPose target)
        {
            var paths = new Dictionary<RoomPose, List<string>> { [RoomPose.Identity] = new List<string>() };
            var queue = new Queue<RoomPose>();
            queue.Enqueue(RoomPose.Identity);
            while (queue.Count > 0)
            {
                RoomPose pose = queue.Dequeue();
                if (pose == target) return paths[pose];
                foreach (RotationAxis axis in new[] { RotationAxis.X, RotationAxis.Z })
                {
                    RoomPose next = pose.Turn(axis, 1);
                    if (paths.ContainsKey(next)) continue;
                    paths[next] = new List<string>(paths[pose]) { axis + "+" };
                    queue.Enqueue(next);
                }
            }
            Assert.Fail("X and Z must reach every cube pose");
            return null;
        }

        static RoomLayout DoorCube()
        {
            RoomLayout room = Cube();
            room.doors.AddRange(new[]
            {
                new DoorLayout { socketId = "N", wall = "North", offset = -2.75f, elevation = 2.9f },
                new DoorLayout { socketId = "S", wall = "South" },
                new DoorLayout { socketId = "E", wall = "East" },
                new DoorLayout { socketId = "W", wall = "West" },
                new DoorLayout { socketId = "C", wall = "Ceiling", offsetZ = 2.75f, up = "South" },
                new DoorLayout { socketId = "F", wall = "Floor", up = "North" }
            });
            return room;
        }

        // Independent signed-permutation table, indexed by P1's stable BFS (+X,+Y,+Z) numbering.
        // Columns: N,S,E,W,Ceiling,Floor; L/H = low/high wall, F/C = floor/ceiling hatch.
        static readonly string[] DoorClasses =
        {
            "HLLLCF", "FCHHLH", "HLLLCF", "LHCFHH", "HHHHFC", "FCHHLH",
            "LHCFHH", "HLLLCF", "CFHHHH", "FCHHLH", "HHHHFC", "CFHHHH",
            "HHHHFC", "LHCFHH", "FCHHLH", "HHHHFC", "CFHHHH", "HLLLCF",
            "HHFCHH", "HHFCHH", "LHCFHH", "CFHHHH", "HHFCHH", "HHFCHH"
        };

        [Test]
        public void All24_DoorClassesMatchTable_AndPlacementMatchesStepwiseWorldTurns()
        {
            RoomLayout layout = DoorCube();
            layout.position = new Vector3(12f, -3f, 19f);
            RoomShell shell = Build(layout);
            SocketSpec[] sockets = GreyboxRoomSolver.SolveSockets(layout).ToArray();
            foreach (RoomPose pose in RoomPose.All24)
            {
                layout.rotation.initialTurns = StepsTo(pose);
                var placed = new GameObject("PlacedPose");
                m_Created.Add(placed);
                RoomShell direct = placed.AddComponent<RoomShell>();
                direct.Configure(layout, layout.CellCenter, null, new List<DoorOpening>());
                Assert.AreEqual(pose, direct.Pose);
                Assert.AreEqual(pose, direct.InitialPose);
                shell.ResetPose();
                foreach (string step in layout.rotation.initialTurns)
                    RoomRotationTransaction.Begin(shell, step[0] == 'X' ? RotationAxis.X : RotationAxis.Z, 1).Commit();
                Assert.AreEqual(pose, shell.Pose);
                Assert.Less(Vector3.Distance(direct.transform.position, shell.transform.position), 1e-4f);
                Assert.Less(Quaternion.Angle(direct.transform.rotation, shell.transform.rotation), 0.01f);
                Assert.AreEqual(-1, shell.QuarterTurns);
                for (int i = 0; i < sockets.Length; i++)
                {
                    DoorFrame actual = shell.GetDoorFrame(sockets[i].SocketId);
                    var expected = new DoorFrame(
                        direct.transform.TransformPoint(sockets[i].Position + sockets[i].Rotation * Vector3.up * 1.1f),
                        pose.Rotation * sockets[i].Rotation, 2.2f, 2.2f, layout.wallThickness, Vector3.down,
                        layout.position);
                    char code = DoorClasses[pose.Index][i];
                    DoorClass tableClass = code == 'L' ? DoorClass.LowWall : code == 'H' ? DoorClass.HighWall
                        : code == 'F' ? DoorClass.FloorHatch : DoorClass.CeilingHatch;
                    Assert.AreEqual(tableClass, expected.Class, $"table pose={pose.Index} door={sockets[i].SocketId}");
                    Assert.AreEqual(expected.Class, actual.Class);
                    Assert.Less(Vector3.Distance(expected.Center, actual.Center), 1e-4f);
                    Assert.AreEqual(expected.Threshold, actual.Threshold, 1e-4f);
                }
            }
        }

        [Test]
        public void HundredRandomTurns_SnapWithoutDrift_AndRollbackAndResetKeepPose()
        {
            RoomLayout layout = Cube();
            layout.position = new Vector3(13.25f, -4.5f, 21.75f);
            layout.rotation.initialTurns.AddRange(new[] { "X+", "Z-" });
            RoomShell room = Build(layout);
            RoomPose expected = room.InitialPose;
            var random = new System.Random(203);
            for (int i = 0; i < 100; i++)
            {
                RotationAxis axis = random.Next(2) == 0 ? RotationAxis.X : RotationAxis.Z;
                int dir = random.Next(2) == 0 ? -1 : 1;
                RoomRotationTransaction.Predict(room, axis, dir, out Vector3 predictedPosition, out Quaternion predictedRotation);
                var tx = RoomRotationTransaction.Begin(room, axis, dir);
                Assert.AreEqual(RotationRejection.None, tx.Rejection);
                tx.SetProgress(0.37f);
                Assert.IsFalse(room.ResetPose(), "an open turn keeps its lock");
                tx.Commit();
                expected = expected.Turn(axis, dir);
                Assert.AreEqual(expected, room.Pose);
                Assert.AreEqual(expected, tx.TargetPose);
                Assert.AreEqual(-1, tx.TargetQuarterTurns);
                Assert.Less(Vector3.Distance(predictedPosition, room.transform.position), 1e-4f);
                Assert.Less(Quaternion.Angle(predictedRotation, room.transform.rotation), 0.01f);
                foreach (Vector3 corner in new[] { Vector3.zero, new Vector3(4f, 8f, -4f), room.LocalPivot })
                {
                    Vector3 exact = room.PivotWorld + expected.Rotation * (corner - room.LocalPivot);
                    Assert.Less(Vector3.Distance(exact, room.transform.TransformPoint(corner)), 1e-4f, $"step {i}");
                }
            }
            var rollback = RoomRotationTransaction.Begin(room, RotationAxis.Z, -1);
            rollback.SetProgress(0.7f);
            rollback.Rollback();
            Assert.AreEqual(expected, room.Pose);
            Assert.IsTrue(room.ResetPose());
            Assert.AreEqual(layout.rotation.InitialPose, room.Pose);
            Assert.Less(Vector3.Distance(layout.CellCenter, room.transform.TransformPoint(room.LocalPivot)), 1e-4f);
        }

        static RotationOccupant Standing(float x, float z) =>
            new RotationOccupant(new Vector3(x, 0.91f, z), Vector3.up, 1.8f, 0.35f, 1.65f);

        [Test]
        public void BandAndTargetOverlap_UseTheRequestedWorldAxis()
        {
            RoomShell shell = Build(Cube());
            Assert.AreEqual(RotationRejection.None, RoomRotationTransaction.Check(shell, RotationAxis.X, 1, new[] { Standing(3.2f, 0f) }));
            Assert.AreEqual(RotationRejection.OutsideSafetyBand, RoomRotationTransaction.Check(shell, RotationAxis.Z, 1, new[] { Standing(3.2f, 0f) }));
            Assert.AreEqual(RotationRejection.None, RoomRotationTransaction.Check(shell, RotationAxis.Z, 1, new[] { Standing(0f, 3.2f) }));
            Assert.AreEqual(RotationRejection.OutsideSafetyBand, RoomRotationTransaction.Check(shell, RotationAxis.X, 1, new[] { Standing(0f, 3.2f) }));
            Assert.AreEqual(RotationRejection.AxisNotAllowed, RoomRotationTransaction.Check(shell, RotationAxis.Y, 1, null));

            RoomLayout fixtureRoom = Cube();
            fixtureRoom.position = new Vector3(30f, 0f, 0f);
            fixtureRoom.fixtures.Add(new FixtureLayout { id = "Block", type = "Block", center = new Vector3(2.5f, 4f, 1.5f), size = Vector3.one * 0.8f });
            RoomShell withFixture = Build(fixtureRoom);
            var occupant = new[] { new RotationOccupant(new Vector3(30f, 6.5f, 1.5f), Vector3.up, 1.8f, 0.35f, 1.65f) };
            Assert.AreEqual(RotationRejection.None, RoomRotationTransaction.Check(withFixture, RotationAxis.X, 1, occupant));
            Assert.AreEqual(RotationRejection.TargetPoseBlocked, RoomRotationTransaction.Check(withFixture, RotationAxis.Z, 1, occupant));
        }

        sealed class Passenger : IRotationPassenger
        {
            public RoomShell Room { get; set; }
            public Vector3 Center { get; set; }
            public Quaternion Orientation => Quaternion.identity;
            public Vector3 HalfExtents => Vector3.one * 0.4f;
            public bool InStasis { get; private set; }
            public void EnterStasis() => InStasis = true;
            public void ExitStasis() => InStasis = false;
            public void ShowRotationBlocked() { }
        }

        [Test]
        public void BoxPassenger_RejectsSelectedAxisFixture_AndKeepsWorldPoseDuringCommitAndRollback()
        {
            RoomLayout layout = Cube();
            layout.fixtures.Add(new FixtureLayout { id = "Block", type = "Block", center = new Vector3(2.5f, 4f, 1.5f), size = Vector3.one * 0.8f });
            RoomShell shell = Build(layout);
            var passenger = new Passenger { Room = shell, Center = new Vector3(0f, 6.5f, 1.5f) };
            RotationPassengers.Register(passenger);
            m_Passengers.Add(passenger);
            Assert.AreEqual(RotationRejection.ObjectBlocked,
                RoomRotationTransaction.Check(shell, RotationAxis.Z, 1, null, out IRotationPassenger blocker));
            Assert.AreSame(passenger, blocker);
            Assert.IsFalse(passenger.InStasis);
            foreach (bool commit in new[] { false, true })
            {
                var tx = RoomRotationTransaction.Begin(shell, RotationAxis.X, 1);
                Assert.AreEqual(RotationRejection.None, tx.Rejection);
                Assert.IsTrue(passenger.InStasis);
                tx.SetProgress(0.5f);
                if (commit) tx.Commit(); else tx.Rollback();
                Assert.IsFalse(passenger.InStasis);
                Assert.AreEqual(new Vector3(0f, 6.5f, 1.5f), passenger.Center);
                Assert.AreEqual(Quaternion.identity, passenger.Orientation);
            }
        }

        [Test]
        public void InitialTurns_FromLayoutReachTheShell_AndSingleAxisRetainsExactLegacyValues()
        {
            string json = File.ReadAllText(Sandbox).Replace("\"initialTurns\": []", "\"initialTurns\": [\"X+\", \"Z-\", \"X-\"]");
            LevelLayout level = LevelLayout.FromJson(json);
            Assert.AreEqual(3, level.rooms.Count);
            Assert.IsTrue(level.HasGoal && level.abilities.rotate && level.abilities.scan);
            Assert.IsFalse(level.abilities.connect);
            RoomLayout layout = level.rooms.Single(r => r.IsRotatable);
            RoomShell room = Build(layout);
            Assert.AreEqual(RoomPose.Identity.Turn(RotationAxis.X, 1).Turn(RotationAxis.Z, -1).Turn(RotationAxis.X, -1), room.InitialPose);
            Assert.AreEqual(room.InitialPose, room.Pose);
            CollectionAssert.AreEqual(new[] { RotationAxis.X, RotationAxis.Z }, room.Axes);
            Assert.AreEqual(-1, room.InitialQuarterTurns);

            foreach (RotationAxis axis in new[] { RotationAxis.X, RotationAxis.Z }) // Y is never valid with gravity -Y (§1.3.1)
                for (int turns = -5; turns <= 5; turns++)
                {
                    RoomLayout legacy = Cube();
                    legacy.rotation.allowedAxes = new List<string> { axis.ToString() };
                    legacy.rotation.initialQuarterTurns = turns;
                    RoomShell single = Build(legacy);
                    int wrapped = RoomRotationMath.WrapQuarterTurns(turns);
                    Quaternion q = Quaternion.identity;
                    for (int i = 0; i < wrapped; i++) q = RoomRotationMath.QuarterTurn(axis, 1) * q;
                    q = RoomRotationMath.SnapToAxisAligned(q);
                    Assert.AreEqual(wrapped, single.QuarterTurns);
                    Assert.AreEqual(wrapped, single.InitialQuarterTurns);
                    Assert.AreEqual(q, single.transform.rotation);
                    Assert.AreEqual(RoomRotationMath.RootPositionFor(legacy.CellCenter, legacy.LocalPivot, q), single.transform.position);
                    RoomRotationTransaction.Begin(single, axis, -1).Commit();
                    Assert.AreEqual(RoomRotationMath.WrapQuarterTurns(turns - 1), single.QuarterTurns);
                    single.ResetPose();
                    Assert.AreEqual(wrapped, single.QuarterTurns);
                }
            RoomLayout initialSteps = Cube();
            initialSteps.rotation.allowedAxes.Remove("Z");
            initialSteps.rotation.initialTurns.AddRange(new[] { "X-", "X-", "X+" });
            Assert.AreEqual(3, Build(initialSteps).QuarterTurns);
        }

        static IEnumerable<Vector3> Corners(BoxSpec box)
        {
            foreach (float x in new[] { -0.5f, 0.5f })
                foreach (float y in new[] { -0.5f, 0.5f })
                    foreach (float z in new[] { -0.5f, 0.5f })
                        yield return box.Center + box.Rotation * Vector3.Scale(box.Size, new Vector3(x, y, z));
        }

        [Test]
        public void Markings_EveryFaceHasCrossInEveryPose_AndEnvelopeIsUnchanged()
        {
            RoomLayout layout = Cube();
            var boxes = GreyboxRoomSolver.SolveBoxes(layout);
            Assert.AreEqual(4, boxes.Count(b => b.Part == GreyboxPart.AxisDisc));
            foreach (RoomPose pose in RoomPose.All24)
            {
                Bounds envelope = new Bounds(Vector3.zero, Vector3.zero);
                foreach (BoxSpec b in boxes)
                    foreach (Vector3 corner in Corners(b)) envelope.Encapsulate(pose.Rotation * (corner - layout.LocalPivot));
                Assert.Less(Vector3.Distance(Vector3.one * 8.5f, envelope.size), 1e-4f);
                Assert.Less(envelope.center.magnitude, 1e-4f);
                foreach (Vector3 normal in new[] { Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
                {
                    Vector3 a = Mathf.Abs(normal.y) > 0.5f ? Vector3.right : Vector3.up;
                    Vector3 d = Vector3.Cross(normal, a);
                    foreach (Vector3 offset in new[] { a * 3.4f + d * 0.5f, a * -3.4f + d * 0.5f, d * 3.4f + a * 0.5f, d * -3.4f + a * 0.5f })
                    {
                        Vector3 local = layout.LocalPivot + Quaternion.Inverse(pose.Rotation) * (normal * 3.995f + offset);
                        Assert.IsTrue(boxes.Any(b => b.Part == GreyboxPart.SafetyBand && b.Bounds.Contains(local)), $"cross pose={pose.Index} face={normal} offset={offset}");
                    }
                }
            }
        }

        [Test]
        public void CrossPaint_ClipsDoorAndTrayHoles_WithoutDuplicatePaintAtIntersection()
        {
            RoomLayout layout = DoorCube();
            layout.fixtures.Add(new FixtureLayout { id = "Tray", type = "Tray", face = "Floor", center = new Vector3(2.9f, 0f, -2.9f) }); // clear of the floor hatch F and its 0.8 m trigger zone, still under both bands
            var boxes = GreyboxRoomSolver.SolveBoxes(layout);
            var holes = layout.doors.Select(d => (d.wall, GreyboxRoomSolver.OutwardNormal(d), GreyboxRoomSolver.DoorCut(layout, d))).ToList();
            holes.Add(("Floor", Vector3.down, GreyboxRoomSolver.GetTrayGeometry(layout, layout.fixtures[0]).TrayBounds));
            foreach (var (face, normal, hole) in holes)
                foreach (BoxSpec paint in boxes.Where(b => b.Name.StartsWith("Band_" + face + "_") || b.Name.StartsWith("BandLine_" + face + "_")))
                {
                    Vector3 a = Mathf.Abs(normal.y) > 0.5f ? Vector3.right : Vector3.up;
                    Vector3 d = Vector3.Cross(normal, a);
                    Vector3 lo = Vector3.Max(paint.Bounds.min, hole.min);
                    Vector3 hi = Vector3.Min(paint.Bounds.max, hole.max);
                    Vector3 overlap = hi - lo;
                    Vector3 absA = new Vector3(Mathf.Abs(a.x), Mathf.Abs(a.y), Mathf.Abs(a.z));
                    Vector3 absD = new Vector3(Mathf.Abs(d.x), Mathf.Abs(d.y), Mathf.Abs(d.z));
                    Assert.IsFalse(Vector3.Dot(overlap, absA) > 1e-4f && Vector3.Dot(overlap, absD) > 1e-4f, paint.Name);
                }
            var floorCenter = new Vector3(-1.6f, 0.005f, -1.6f); // inside both bands, outside the centre floor hatch F
            Assert.AreEqual(1, boxes.Count(b => b.Part == GreyboxPart.SafetyBand && b.Bounds.Contains(floorCenter)));
        }

        [Test]
        public void FoldDoorway_RejectsRotationBeforeBandCheck_AndReclassifiesAfterEitherAxis()
        {
            RoomLayout layout = Cube();
            layout.doors.Add(new DoorLayout { socketId = "Fold", kind = DoorKinds.Fold, wall = "North" });
            RoomShell shell = Build(layout);
            foreach (RotationAxis axis in shell.Axes)
                Assert.AreEqual(RotationRejection.InDoorway,
                    RoomRotationTransaction.Check(shell, axis, 1, new[] { Standing(0f, 3.4f) }));
            RoomRotationTransaction.Begin(shell, RotationAxis.X, 1).Commit();
            Assert.AreEqual(DoorClass.FloorHatch, shell.GetDoorFrame("Fold").Class);
            RoomRotationTransaction.Begin(shell, RotationAxis.Z, 1).Commit();
            Assert.AreEqual(DoorCategory.Wall, shell.GetDoorFrame("Fold").Category);
        }


        // Single-axis byte identity is proven by the scene fingerprints of every level with a rotatable room
        // (Level_02/04/06, Prototype_01, Sandbox_Rotation_01); a re-derived expected list differed by 1 ULP under Mono.
    }
}
