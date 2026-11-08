using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.EditMode
{
    public class LightBeamRuntimeTests
    {
        static Vector3 Normal(string side) => side == "North" ? Vector3.forward : side == "South" ? Vector3.back
            : side == "East" ? Vector3.right : side == "West" ? Vector3.left : side == "Ceiling" ? Vector3.up : Vector3.down;

        static bool Inside(BoxSpec box, Vector3 p)
        {
            Vector3 d = p - box.Center, h = box.Size * 0.5f;
            return Mathf.Abs(d.x) <= h.x && Mathf.Abs(d.y) <= h.y && Mathf.Abs(d.z) <= h.z;
        }

        static RoomLayout Room() => new RoomLayout { roomId = "Room_Test", size = new Vector3(8, 8, 8), ceiling = true };

        [TestCase("North")][TestCase("South")][TestCase("East")][TestCase("West")][TestCase("Floor")][TestCase("Ceiling")]
        public void Aperture_CutsFullThickness_RimIsNamedDecor(string side)
        {
            RoomLayout room = Room();
            var aperture = new ApertureLayout { id = "Sky", wall = side, elevation = 4f, size = 1.2f };
            room.apertures.Add(aperture);
            var boxes = GreyboxRoomSolver.SolveBoxes(room);
            Vector3 c = GreyboxRoomSolver.ApertureCenter(room, aperture), n = Normal(side);
            Vector3 tangent = Mathf.Abs(n.x) > 0.5f ? Vector3.forward : Vector3.right;
            var rim = boxes.Where(b => b.Part == GreyboxPart.ApertureFrame).ToArray();
            Assert.AreEqual(4, rim.Length);
            Assert.IsTrue(rim.All(b => b.Name.StartsWith("ApertureFrame_Sky_", StringComparison.Ordinal) && !b.HasCollider));
            Assert.IsTrue(boxes.Any(b => b.Name.StartsWith("Aperture_Sky_", StringComparison.Ordinal)));
            for (int depth = -5; depth <= 5; depth++)
            {
                Vector3 p = c + n * (depth * room.wallThickness / 10f);
                Assert.IsFalse(boxes.Any(b => b.HasCollider && Inside(b, p)), "no collision anywhere in the hole");
                Assert.IsTrue(boxes.Any(b => b.HasCollider && Inside(b, p + tangent * 0.8f)), "wall beside hole stays solid");
            }
        }

        [Test]
        public void SeveralSlabAperturesAndHatch_DoNotRemoveWallBetweenOpenings()
        {
            RoomLayout room = Room();
            room.apertures.Add(new ApertureLayout { id = "Left", wall = "Ceiling", offset = -2.5f });
            room.apertures.Add(new ApertureLayout { id = "Right", wall = "Ceiling", offset = 2.5f });
            room.doors.Add(new DoorLayout { socketId = "Socket_Test", wall = "Ceiling", offsetZ = 2.6f, up = "North" });
            var boxes = GreyboxRoomSolver.SolveBoxes(room);
            Assert.IsFalse(boxes.Any(b => b.HasCollider && Inside(b, new Vector3(-2.5f, 8.125f, 0))));
            Assert.IsFalse(boxes.Any(b => b.HasCollider && Inside(b, new Vector3(2.5f, 8.125f, 0))));
            Assert.IsTrue(boxes.Any(b => b.Part == GreyboxPart.Ceiling && Inside(b, new Vector3(0, 8.125f, 0))));
        }

        [TestCase("North")][TestCase("South")][TestCase("East")][TestCase("West")][TestCase("Floor")][TestCase("Ceiling")]
        public void Sensor_IsFlushNamedDecor_WithShellLocalData(string side)
        {
            RoomLayout room = Room();
            Vector3 n = Normal(side), center = room.LocalPivot + Vector3.Scale(n, room.size) * 0.5f;
            room.fixtures.Add(new FixtureLayout { id = "Face", type = FixtureLayout.SensorType, face = side, center = center,
                powers = new List<string> { "Socket_Target" } });
            BoxSpec spec = GreyboxRoomSolver.SolveBoxes(room).Single(b => b.Part == GreyboxPart.SensorSurface);
            Assert.AreEqual("Sensor_Face", spec.Name);
            Assert.IsFalse(spec.HasCollider);
            Assert.Less(Vector3.Distance(center, spec.Center), 0.01f);
            Assert.AreEqual(0.8f, Mathf.Max(spec.Size.x, spec.Size.y, spec.Size.z));
            GameObject go = GreyboxRoomBuilder.Build(room, default);
            try
            {
                RoomShell shell = go.GetComponent<RoomShell>();
                Assert.AreEqual(center, shell.Sensors.Single().LocalCenter);
                Assert.AreEqual(-n, shell.Sensors.Single().LocalNormal);
                CollectionAssert.AreEqual(new[] { "Socket_Target" }, shell.Sensors.Single().Powers);
                Assert.IsNotNull(go.transform.Find("Geometry/Sensor_Face").GetComponent<Renderer>());
                Assert.IsNull(go.transform.Find("Collision/Sensor_Face"));
                Assert.AreEqual(0, go.transform.Find("Geometry").GetComponentsInChildren<Collider>(true).Length);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void BeamFreeRoom_KeepsFrozenBoxSpecBytesAndEnumValues()
        {
            var room = new RoomLayout { roomId = "Room_Plain", size = new Vector3(8, 4, 8), ceiling = true };
            var boxes = GreyboxRoomSolver.SolveBoxes(room);
            Assert.AreEqual(6, boxes.Count);
            string[] names = { "Floor", "Ceiling", "Wall_North_00", "Wall_South_00", "Wall_East_00", "Wall_West_00" };
            Vector3[] centers = { new Vector3(0,-.125f,0),new Vector3(0,4.125f,0),new Vector3(0,2,4.125f),
                new Vector3(0,2,-4.125f),new Vector3(4.125f,2,0),new Vector3(-4.125f,2,0) };
            Vector3[] sizes = { new Vector3(8.5f,.25f,8.5f),new Vector3(8.5f,.25f,8.5f),new Vector3(8.5f,4,.25f),
                new Vector3(8.5f,4,.25f),new Vector3(.25f,4,8),new Vector3(.25f,4,8) };
            for (int i = 0; i < boxes.Count; i++)
            {
                Assert.AreEqual(names[i], boxes[i].Name);
                AssertBytes(centers[i], boxes[i].Center); AssertBytes(sizes[i], boxes[i].Size);
                AssertBytes(sizes[i], boxes[i].CollisionSize);
                Assert.AreEqual(Quaternion.identity, boxes[i].Rotation);
                Assert.IsTrue(boxes[i].HasCollider);
            }
            Assert.AreEqual(17, (int)GreyboxPart.FoldFrame);
            Assert.AreEqual(18, (int)GreyboxPart.ApertureFrame);
            Assert.AreEqual(19, (int)GreyboxPart.SensorSurface);
        }

        static void AssertBytes(Vector3 a, Vector3 b)
        {
            CollectionAssert.AreEqual(BitConverter.GetBytes(a.x), BitConverter.GetBytes(b.x));
            CollectionAssert.AreEqual(BitConverter.GetBytes(a.y), BitConverter.GetBytes(b.y));
            CollectionAssert.AreEqual(BitConverter.GetBytes(a.z), BitConverter.GetBytes(b.z));
        }

        [TestCase("North", "West")][TestCase("Floor", "Ceiling")][TestCase("East", "North")]
        public void DoorMap_IsRigidPointAndDirection_WithNoGravityRedirection(string from, string to)
        {
            DoorFrame Frame(Vector3 c, string face) => new DoorFrame(c, Quaternion.LookRotation(Normal(face),
                face == "Floor" || face == "Ceiling" ? Vector3.forward : Vector3.up), 2.2f,2.2f,.25f,Vector3.down,Vector3.zero);
            DoorFrame source = Frame(new Vector3(2,3,4), from), target = Frame(new Vector3(15,5,-8), to);
            Vector3 point = source.Center + source.Right * .3f - source.Up * .2f;
            Vector3 dir = (source.Normal + source.Right * .2f - source.Up * .4f).normalized;
            PhysicsBeamWorld.MapDoorRay(source, target, point, dir, out Vector3 p, out Vector3 d);
            Vector3 expected = (DoorTraversalSolver.RigidRotation(source, target) * dir).normalized;
            Assert.Less(Vector3.Distance(d, expected), 1e-5f);
            Assert.Less(Vector3.Distance(p, DoorTraversalSolver.RigidPoint(source,target,point) + expected * .001f), 1e-5f);
            Assert.Less(Vector3.Dot(d,target.Normal), 0f);
        }

        [Test]
        public void DiscRay_UsesRadiusAndDistance_AndSolverChecksTheFrontFace()
        {
            Assert.IsTrue(PhysicsBeamWorld.DiscHit(new Vector3(.399f,2,0),Vector3.down,Vector3.zero,Vector3.up,.4f,3,out float t));
            Assert.AreEqual(2f,t);
            Assert.IsFalse(PhysicsBeamWorld.DiscHit(new Vector3(.401f,2,0),Vector3.down,Vector3.zero,Vector3.up,.4f,3,out _));
            Assert.IsFalse(PhysicsBeamWorld.DiscHit(Vector3.up,Vector3.right,Vector3.zero,Vector3.up,.4f,3,out _));
            Assert.IsFalse(PhysicsBeamWorld.DiscHit(Vector3.up,Vector3.up,Vector3.zero,Vector3.up,.4f,3,out _));
            Assert.IsFalse(PhysicsBeamWorld.DiscHit(Vector3.up*2,Vector3.down,Vector3.zero,Vector3.up,.4f,1,out _));
        }

        [Test]
        public void Sensor_DebouncesBothEdges_ResetsInterruptedCandidate_ImmediateResetRaisesOnlyChanges()
        {
            var go = new GameObject("Sensor_Test");
            try
            {
                LightSensor sensor = go.AddComponent<LightSensor>();
                int changes = 0; sensor.ActiveChanged += (_, __) => changes++;
                sensor.Sample(true,.06f); Assert.IsFalse(sensor.IsActive);
                sensor.Sample(false,.02f); sensor.Sample(true,.06f); Assert.IsFalse(sensor.IsActive);
                sensor.Sample(true,.041f); Assert.IsTrue(sensor.IsActive); Assert.AreEqual(1,changes);
                sensor.Sample(false,.099f); Assert.IsTrue(sensor.IsActive);
                sensor.Sample(false,.002f); Assert.IsFalse(sensor.IsActive); Assert.AreEqual(2,changes);
                sensor.Sample(true,0f,true); Assert.IsTrue(sensor.IsActive);
                sensor.Sample(true,0f,true); Assert.AreEqual(3,changes);
                sensor.Sample(false,0f,true); Assert.AreEqual(4,changes);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Sandbox_ValidatesAndKeepsItsThreeSensorGates()
        {
            LevelLayout level = LevelLayout.FromJson(File.ReadAllText("Assets/_Project/Data/Levels/Sandbox_Beam_01.json"));
            Assert.AreEqual(4,level.rooms.Count); Assert.AreEqual(4,level.rooms.Sum(r => r.apertures.Count));
            Assert.AreEqual(3,level.rooms.Sum(r => r.fixtures.Count(f => f.IsSensor)));
            Assert.AreEqual(3,level.connections.Count);
            Assert.IsTrue(level.abilities.scan && level.abilities.rotate);
            Assert.IsFalse(level.abilities.connect || level.abilities.fold);
            foreach (RoomLayout room in level.rooms)
                Assert.DoesNotThrow(() => GreyboxRoomSolver.SolveBoxes(room), room.roomId);
        }
    }
}
