using System;
using System.Collections.Generic;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    public class IceSlideMathTests
    {
        const float Tol = 1e-3f;

        static void AssertNear(float expected, float actual, string message = null) =>
            Assert.Less(Mathf.Abs(expected - actual), Tol, message ?? $"expected {expected}, got {actual}");

        static void AssertVec2(Vector2 expected, Vector2 actual, string message = null) =>
            Assert.Less(Vector2.Distance(expected, actual), Tol, message ?? $"expected {expected}, got {actual}");

        static void AssertVec3(Vector3 expected, Vector3 actual, string message = null) =>
            Assert.Less(Vector3.Distance(expected, actual), Tol, message ?? $"expected {expected}, got {actual}");

        // ---------------------------------------------------------------- FootprintOverlaps

        [Test]
        public void FootprintOverlaps_CoversOverlapEdgeTouchAndSeparated()
        {
            var rect = new IceSlideMath.Rect2(Vector2.zero, new Vector2(2f, 0.6f));
            var half = new Vector2(0.5f, 0.5f);

            Assert.IsTrue(IceSlideMath.FootprintOverlaps(Vector2.zero, half, rect), "centred inside");
            Assert.IsTrue(IceSlideMath.FootprintOverlaps(new Vector2(2.4f, 0f), half, rect), "0.1 m inside xMax=2");
            Assert.IsFalse(IceSlideMath.FootprintOverlaps(new Vector2(2.5f, 0f), half, rect), "edge-touching on x must not count");
            Assert.IsFalse(IceSlideMath.FootprintOverlaps(new Vector2(0f, 1.1f), half, rect), "edge-touching on z must not count");
            Assert.IsFalse(IceSlideMath.FootprintOverlaps(new Vector2(3.5f, 0f), half, rect), "separated");
        }

        // ---------------------------------------------------------------- DistanceOnIce / StopDistance

        [Test]
        public void DistanceOnIce_SingleRect_ExactDistancesInBothDirections()
        {
            var rect = new IceSlideMath.Rect2(Vector2.zero, new Vector2(2f, 0.6f));
            var rects = new[] { rect };
            var center = new Vector2(-1f, 0f);
            var half = new Vector2(0.5f, 0.5f);

            // Far edge in +x is +2.0 -> stop centre = 2.0 + 0.5 = +2.5 -> distance = 2.5 - (-1) = 3.5.
            float dPos = IceSlideMath.DistanceOnIce(center, half, Vector2.right, rects);
            AssertNear(3.5f, dPos, "dir +x distance");
            AssertVec2(new Vector2(2.5f, 0f), center + Vector2.right * dPos, "dir +x stop centre");

            // Far edge in -x is -2.0 -> stop centre = -2.0 - 0.5 = -2.5 -> distance = (-1) - (-2.5) = 1.5.
            float dNeg = IceSlideMath.DistanceOnIce(center, half, Vector2.left, rects);
            AssertNear(1.5f, dNeg, "dir -x distance");
            AssertVec2(new Vector2(-2.5f, 0f), center + Vector2.left * dNeg, "dir -x stop centre");
        }

        [Test]
        public void DistanceOnIce_ChainedGapNotOnIceAndMaxDistance()
        {
            var main = new IceSlideMath.Rect2(Vector2.zero, new Vector2(2f, 0.6f)); // x in [-2, 2]
            var threshold = new IceSlideMath.Rect2(new Vector2(2.0625f, 0f), new Vector2(0.0625f, 0.6f)); // x in [2, 2.125]
            var half = new Vector2(0.5f, 0.5f);
            var center = new Vector2(-1f, 0f);

            // Touching rects continue across the seam at x=2 up to x=2.125 -> stop centre 2.625 -> distance 3.625.
            float chained = IceSlideMath.DistanceOnIce(center, half, Vector2.right, new[] { main, threshold });
            AssertNear(3.625f, chained, "chained touching rects");

            // A gap larger than box length (1.0 m): [2, 3.5] has width 1.5 m -> stops at first rect (distance 3.5).
            var separated = new IceSlideMath.Rect2(new Vector2(4.5f, 0f), new Vector2(1f, 0.6f)); // x in [3.5, 5.5]
            float gapped = IceSlideMath.DistanceOnIce(center, half, Vector2.right, new[] { main, separated });
            AssertNear(3.5f, gapped, "gap larger than box stops at first");

            // Not on ice -> 0 (both separated and edge-touching).
            AssertNear(0f, IceSlideMath.DistanceOnIce(new Vector2(-3f, 0f), half, Vector2.right, new[] { main }), "off ice");
            AssertNear(0f, IceSlideMath.DistanceOnIce(new Vector2(-2.5f, 0f), half, Vector2.right, new[] { main }), "edge touching");

            // maxDistance caps travel.
            float capped = IceSlideMath.DistanceOnIce(center, half, Vector2.right, new[] { main, threshold }, 1.2f);
            AssertNear(1.2f, capped, "maxDistance cap");
        }

        [Test]
        public void StopDistance_IceEdgePlusBoxLength_AndFiniteForChainedRects()
        {
            var r1 = new IceSlideMath.Rect2(new Vector2(2f, 0f), new Vector2(2f, 0.6f)); // x in [0, 4]
            var half = new Vector2(0.5f, 0.5f);

            // Box leading edge already at ice edge (centre 3.5, spans [3, 4]): travels one box length (1.0 m) to centre 4.5.
            AssertNear(1f, IceSlideMath.StopDistance(new Vector2(3.5f, 0f), half, Vector2.right, new[] { r1 }));

            // Overlapping + touching finite chain must return a finite distance, never +inf.
            var r2 = new IceSlideMath.Rect2(new Vector2(3.5f, 0f), new Vector2(1f, 0.6f)); // x in [2.5, 4.5]
            var r3 = new IceSlideMath.Rect2(new Vector2(5f, 0f), new Vector2(0.5f, 0.6f)); // x in [4.5, 5.5]
            float stop = IceSlideMath.StopDistance(new Vector2(1f, 0f), half, Vector2.right, new[] { r1, r2, r3 });
            Assert.IsFalse(float.IsInfinity(stop), "finite rects must never yield infinite StopDistance");
            AssertNear(5f, stop, "stops at x = 5.5 + 0.5 = 6.0 -> distance 5.0 from x = 1.0");
        }

        // ---------------------------------------------------------------- SnapAxis / Project

        [Test]
        public void SnapAxis_IdentityRotatedAndVertical()
        {
            var v = new Vector3(0.9f, 0.3f, 0.2f);

            Vector3 id = IceSlideMath.SnapAxis(v, Quaternion.identity, Vector3.up);
            AssertVec3(Vector3.right, id, "identity room snaps to +X");

            Quaternion rotY = Quaternion.AngleAxis(90f, Vector3.up);
            Vector3 rotated = IceSlideMath.SnapAxis(v, rotY, Vector3.up);
            AssertNear(1f, rotated.magnitude, "unit length");
            AssertNear(0f, Vector3.Dot(rotated, Vector3.up), "perpendicular to up");
            AssertVec3(Vector3.right, rotated, "rotated 90 deg about Y still snaps to world +X room axis");

            // Room rotated 90 deg about X: local +Y becomes +Z (horizontal), local +Z becomes -Y (vertical).
            Quaternion rotX = Quaternion.AngleAxis(90f, Vector3.right);
            Vector3 onRotX = IceSlideMath.SnapAxis(new Vector3(0.2f, 0.3f, -0.9f), rotX, Vector3.up);
            AssertVec3(Vector3.back, onRotX, "90 deg about X maps local +Y to +Z; snaps to -Z");

            AssertVec3(Vector3.zero, IceSlideMath.SnapAxis(new Vector3(0f, 5f, 0f), Quaternion.identity, Vector3.up), "vertical -> zero");
            AssertVec3(Vector3.zero, IceSlideMath.SnapAxis(Vector3.zero, rotY, Vector3.up), "zero vector -> zero");
        }

        [Test]
        public void Project_Rotated90AboutY_SwapsHalfExtents()
        {
            IceSlideMath.Rect2 projected = IceSlideMath.Project(
                new Vector3(1f, 0f, 2f),
                Quaternion.AngleAxis(90f, Vector3.up),
                new Vector2(2f, 0.5f),
                Vector3.zero,
                Vector3.right,
                Vector3.forward);

            AssertVec2(new Vector2(1f, 2f), projected.Center);
            AssertVec2(new Vector2(0.5f, 2f), projected.Half);
        }

        // ---------------------------------------------------------------- IceFloorLayout.Thresholds

        const string ThresholdTemplate = @"{
  ""levelId"": ""Ch6_Thresh"",
  ""playerSpawn"": { ""position"": { ""x"": 0, ""y"": 0, ""z"": 0 } },
  ""rooms"": [
    { ""roomId"": ""Room_T"", ""position"": { ""x"": 0, ""y"": 0, ""z"": 0 }, ""size"": { ""x"": 6, ""y"": 4, ""z"": 6 }, ""wallThickness"": 0.25,
      ""doors"": [ { ""socketId"": ""D_E"", ""wall"": ""East"", ""offset"": 0, ""kind"": ""Fixed"" } ],
      ""iceFloors"": [ { ""id"": ""IceF_1"", ""face"": ""Floor"", ""center"": { ""x"": 1.5, ""y"": 0, ""z"": 0 }, ""size"": { ""x"": 3.0, ""y"": 0, ""z"": 1.2 } } ] }
  ]
}";

        [Test]
        public void Thresholds_TouchingNotTouchingAndPartialOverlap()
        {
            // Touching East wall (x=3.0) at D_E (z in [-1.1, 1.1]) -> threshold of width 1.2, depth wallThickness/2 = 0.125.
            LevelLayout full = LevelLayout.FromJson(ThresholdTemplate);
            RoomLayout roomFull = full.rooms[0];
            List<(string socketId, Vector3 center, Vector3 size)> tFull = roomFull.iceFloors[0].Thresholds(roomFull);
            Assert.AreEqual(1, tFull.Count);
            Assert.AreEqual("D_E", tFull[0].socketId);
            AssertVec3(new Vector3(3.0625f, 0f, 0f), tFull[0].center, "centred between inner x=3.0 and wall centre x=3.125");
            AssertVec3(new Vector3(roomFull.wallThickness * 0.5f, 0f, 1.2f), tFull[0].size);

            // Not touching East wall (x in [-0.5, 2.5]) -> none.
            LevelLayout gap = LevelLayout.FromJson(ThresholdTemplate.Replace(@"""x"": 1.5", @"""x"": 1.0"));
            Assert.IsEmpty(gap.rooms[0].iceFloors[0].Thresholds(gap.rooms[0]));

            // Partially spanning D_E: ice z in [0.0, 2.0] vs door z in [-1.1, 1.1] -> overlap [0.0, 1.1] (width 1.1, mid z=0.55).
            LevelLayout partial = LevelLayout.FromJson(
                ThresholdTemplate.Replace(@"""center"": { ""x"": 1.5, ""y"": 0, ""z"": 0 }, ""size"": { ""x"": 3.0, ""y"": 0, ""z"": 1.2 }",
                                          @"""center"": { ""x"": 1.5, ""y"": 0, ""z"": 1.0 }, ""size"": { ""x"": 3.0, ""y"": 0, ""z"": 2.0 }"));
            RoomLayout roomPartial = partial.rooms[0];
            List<(string socketId, Vector3 center, Vector3 size)> tPartial = roomPartial.iceFloors[0].Thresholds(roomPartial);
            Assert.AreEqual(1, tPartial.Count);
            Assert.AreEqual("D_E", tPartial[0].socketId);
            AssertVec3(new Vector3(3.0625f, 0f, 0.55f), tPartial[0].center);
            AssertVec3(new Vector3(roomPartial.wallThickness * 0.5f, 0f, 1.1f), tPartial[0].size);
        }

        // ---------------------------------------------------------------- ValidateIceFloors

        const string ValBase = @"{
  ""levelId"": ""Ch6_IceFVal"",
  ""playerSpawn"": { ""position"": { ""x"": 0, ""y"": 0, ""z"": 0 } },
  ""slideSpeed"": 3.0,
  ""rooms"": [
    { ""roomId"": ""Room_V"", ""position"": { ""x"": 0, ""y"": 0, ""z"": 0 }, ""size"": { ""x"": 6, ""y"": 4, ""z"": 6 },
      ""doors"": [ { ""socketId"": ""D_E"", ""wall"": ""East"", ""offset"": 0, ""kind"": ""Fixed"" } ],
      ""iceFloors"": [
        { ""id"": ""IceF_1"", ""face"": ""Floor"", ""center"": { ""x"": 1.5, ""y"": 0, ""z"": 0 }, ""size"": { ""x"": 3.0, ""y"": 0, ""z"": 1.2 } }
      ] }
  ]
}";

        static void AssertInvalid(string json, params string[] expected)
        {
            var ex = Assert.Throws<FormatException>(() => LevelLayout.FromJson(json));
            foreach (string part in expected)
                StringAssert.Contains(part, ex.Message);
        }

        [Test]
        public void ValidateIceFloors_PositiveTouchingWallSill_AndNegativeCases()
        {
            // Positive: sandbox-like rect touching East wall door sill is accepted.
            LevelLayout valid = LevelLayout.FromJson(ValBase);
            Assert.AreEqual(3f, valid.slideSpeed);
            Assert.IsTrue(valid.HasCh6Data);

            // Duplicate id.
            string dup = ValBase.Replace(
                @"{ ""id"": ""IceF_1"", ""face"": ""Floor"", ""center"": { ""x"": 1.5, ""y"": 0, ""z"": 0 }, ""size"": { ""x"": 3.0, ""y"": 0, ""z"": 1.2 } }",
                @"{ ""id"": ""IceF_1"", ""face"": ""Floor"", ""center"": { ""x"": 1.5, ""y"": 0, ""z"": 0 }, ""size"": { ""x"": 3.0, ""y"": 0, ""z"": 1.2 } },
                  { ""id"": ""IceF_1"", ""face"": ""Floor"", ""center"": { ""x"": -1.5, ""y"": 0, ""z"": 0 }, ""size"": { ""x"": 1.0, ""y"": 0, ""z"": 1.0 } }");
            AssertInvalid(dup, "Ch6_IceFVal", "Room_V", "IceF_1");

            // Rect outside the face (xMax = 3.5 > 3.0).
            AssertInvalid(ValBase.Replace(@"""x"": 1.5", @"""x"": 2.0"), "Ch6_IceFVal", "Room_V", "IceF_1");

            // North-face ice in a non-rotatable room.
            AssertInvalid(
                ValBase.Replace(@"""face"": ""Floor"", ""center"": { ""x"": 1.5, ""y"": 0, ""z"": 0 }, ""size"": { ""x"": 3.0, ""y"": 0, ""z"": 1.2 }",
                                @"""face"": ""North"", ""center"": { ""x"": 0, ""y"": 2.0, ""z"": 0 }, ""size"": { ""x"": 2.0, ""y"": 1.0, ""z"": 0 }"),
                "Ch6_IceFVal", "Room_V", "IceF_1");

            // Overlapping a Floor hatch opening.
            string withHatch = ValBase
                .Replace(@"""wall"": ""East"", ""offset"": 0, ""kind"": ""Fixed""",
                         @"""wall"": ""Floor"", ""offset"": 0, ""offsetZ"": 0, ""up"": ""North"", ""kind"": ""Fixed""")
                .Replace(@"""x"": 1.5", @"""x"": 0.0");
            AssertInvalid(withHatch, "Ch6_IceFVal", "Room_V", "IceF_1");

            // Two overlapping ice floors on the same face.
            string overlap = ValBase.Replace(
                @"{ ""id"": ""IceF_1"", ""face"": ""Floor"", ""center"": { ""x"": 1.5, ""y"": 0, ""z"": 0 }, ""size"": { ""x"": 3.0, ""y"": 0, ""z"": 1.2 } }",
                @"{ ""id"": ""IceF_1"", ""face"": ""Floor"", ""center"": { ""x"": 1.5, ""y"": 0, ""z"": 0 }, ""size"": { ""x"": 3.0, ""y"": 0, ""z"": 1.2 } },
                  { ""id"": ""IceF_2"", ""face"": ""Floor"", ""center"": { ""x"": 0.5, ""y"": 0, ""z"": 0 }, ""size"": { ""x"": 1.0, ""y"": 0, ""z"": 1.0 } }");
            AssertInvalid(overlap, "Ch6_IceFVal", "Room_V", "IceF_2");

            // slideSpeed out of range [1, 6] (level id only).
            AssertInvalid(ValBase.Replace(@"""slideSpeed"": 3.0", @"""slideSpeed"": 0.5"), "Ch6_IceFVal", "slideSpeed");
            AssertInvalid(ValBase.Replace(@"""slideSpeed"": 3.0", @"""slideSpeed"": 7"), "Ch6_IceFVal", "slideSpeed");
        }
    }
}
