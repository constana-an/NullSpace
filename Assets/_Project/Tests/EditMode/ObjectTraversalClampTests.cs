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
