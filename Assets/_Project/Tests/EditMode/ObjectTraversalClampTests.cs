using System;
using System.Collections.Generic;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.EditMode
{
    public class ObjectTraversalClampTests
    {
        [TestCase(90f)]
        [TestCase(-90f)]
        [TestCase(180f)]
        public void Clamp_BoxRestingOnFloorOfRotatedRoom_NoLateralDrift(float angle)
        {
            var shell = new GameObject("ClampDriftRoom");
            var box = new GameObject("ClampDriftBox");
            try
            {
                var room = shell.AddComponent<RoomShell>();
                room.Configure(new RoomLayout
                {
                    roomId = "ClampDriftRoom", size = Vector3.one * 8f,
                    gravity = Vector3.down, wallThickness = 0.25f
                }, new Vector3(0f, 4f, 14f), shell.transform, new List<DoorOpening>());
                Quaternion rotation = Quaternion.AngleAxis(angle, Vector3.right);
                shell.transform.SetPositionAndRotation(
                    RoomRotationMath.RootPositionFor(room.PivotWorld, room.LocalPivot, rotation), rotation);
                var body = box.AddComponent<MovableBody>();
                body.Configure("ClampDriftBox", 1f, null);
                Vector3 start = new Vector3(-2f, 0.5f, 14f); // Resting on the floor: exactly on the clamp boundary.
                Vector3 c = start;
                for (int step = 0; step < 10000; step++)
                {
                    Vector3 pressed = c + Vector3.down * 0.01f; // Gravity pushes it into the floor every step.
                    c = body.Traversal.Clamp(room, pressed, c, out string refused);
                    Assert.IsNull(refused);
                }
                Assert.Less(Mathf.Abs(c.x - start.x), 1e-5f, $"angle={angle}: x drift, c={c:F7}");
                Assert.Less(Mathf.Abs(c.z - start.z), 1e-5f, $"angle={angle}: z drift, c={c:F7}");
                Assert.Less(Mathf.Abs(c.y - start.y), 1e-4f, $"angle={angle}: rests on the floor, c={c:F7}");
            }
            finally
            {
                Object.DestroyImmediate(box);
                Object.DestroyImmediate(shell);
            }
        }

        [TestCase(90f)]
        [TestCase(-90f)]
        [TestCase(180f)]
        public void Clamp_InsideRotatedRoom_ReturnsWorldCenterBitForBit(float angle)
        {
            var shell = new GameObject("ClampTestRoom");
            var box = new GameObject("ClampTestBox");
            try
            {
                var room = shell.AddComponent<RoomShell>();
                room.Configure(new RoomLayout
                {
                    roomId = "ClampTestRoom", size = Vector3.one * 8f,
                    gravity = Vector3.down, wallThickness = 0.25f
                }, new Vector3(0f, 4f, 14f), shell.transform, new List<DoorOpening>());
                Quaternion rotation = Quaternion.AngleAxis(angle, Vector3.right);
                shell.transform.SetPositionAndRotation(
                    RoomRotationMath.RootPositionFor(room.PivotWorld, room.LocalPivot, rotation), rotation);
                var body = box.AddComponent<MovableBody>();
                body.Configure("ClampTestBox", 1f, null); // No graph, doors, physics steps or scene dependency.
                var centers = new[]
                {
                    new Vector3(-2.5f, 0.512345f, 16f),
                    new Vector3(1.234567f, 0.523456f, 11.98765f),
                    new Vector3(-0.1234567f, 4.123456f, 14.234567f)
                };
                foreach (Vector3 center in centers)
                {
                    Vector3 local = shell.transform.InverseTransformPoint(center) - room.LocalPivot;
                    for (int axis = 0; axis < 3; axis++)
                        Assert.Less(Mathf.Abs(local[axis]), 3.5f, "precondition: no axis needs clamping");
                    Vector3 actual = body.Traversal.Clamp(room, center, center, out string refused);
                    Assert.IsNull(refused);
                    for (int axis = 0; axis < 3; axis++)
                        Assert.AreEqual(BitConverter.SingleToInt32Bits(center[axis]),
                            BitConverter.SingleToInt32Bits(actual[axis]),
                            $"angle={angle}, center={center:F7}, axis={axis}: an unclamped point must not round-trip");
                }
            }
            finally
            {
                Object.DestroyImmediate(box);
                Object.DestroyImmediate(shell);
            }
        }
    }
}
