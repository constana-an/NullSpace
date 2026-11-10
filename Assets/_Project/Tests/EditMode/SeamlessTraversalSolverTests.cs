using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Step 1 seamless doors: the eye-plane / centre-opening trigger (<see cref="DoorTraversalSolver.HasCrossed(in DoorFrame,
    /// Vector3, Vector3, Vector3, float, Vector3)"/>) and the camera placement it guarantees through the rigid map.
    /// Frames: 2.2 m square openings, 0.25 m walls, gravity down. Player: radius 0.35, height 1.8, eye 1.65 (centre → eye
    /// 0.75 m).
    /// </summary>
    public class SeamlessTraversalSolverTests
    {
        const float Radius = 0.35f;
        static readonly Vector3 Eye = Vector3.up * 0.75f;

        static DoorFrame Frame(Vector3 center, Vector3 normal, Vector3 up) =>
            new DoorFrame(center, Quaternion.LookRotation(normal, up), 2.2f, 2.2f, 0.25f, Vector3.down, Vector3.zero);

        static readonly DoorFrame WallNorth = Frame(new Vector3(0f, 1.1f, 5.125f), Vector3.forward, Vector3.up);
        static readonly DoorFrame WallWestFar = Frame(new Vector3(19.875f, 1.1f, 0f), Vector3.left, Vector3.up);
        static readonly DoorFrame FloorHatch = Frame(new Vector3(0f, -0.125f, 0f), Vector3.down, Vector3.forward);
        static readonly DoorFrame CeilingHatchFar = Frame(new Vector3(30f, 10.125f, 0f), Vector3.up, Vector3.forward);

        [Test]
        public void ZeroOffset_MatchesTheOriginalTest()
        {
            var cases = new[]
            {
                (new Vector3(0f, 0.9f, 5.0f), new Vector3(0f, 0.9f, 5.2f)),
                (new Vector3(0.9f, 0.9f, 5.0f), new Vector3(0.9f, 0.9f, 5.2f)),
                (new Vector3(0f, 0.9f, 5.2f), new Vector3(0f, 0.9f, 5.3f)),
            };
            foreach (var (a, b) in cases)
                Assert.AreEqual(DoorTraversalSolver.HasCrossed(WallNorth, a, b, Vector3.forward, Radius),
                    DoorTraversalSolver.HasCrossed(WallNorth, a, b, Vector3.forward, Radius, Vector3.zero), $"{a} → {b}");
        }

        [Test]
        public void WallDoor_EyeAndCentreCrossTogether()
        {
            Vector3 a = new Vector3(0f, 0.9f, 5.1f), b = new Vector3(0f, 0.9f, 5.15f);
            Assert.IsTrue(DoorTraversalSolver.HasCrossed(WallNorth, a + Eye, b + Eye, Vector3.forward, Radius, -Eye));
            Assert.IsTrue(DoorTraversalSolver.HasCrossed(WallNorth, a, b, Vector3.forward, Radius));
            Vector3 c = new Vector3(0f, 0.9f, 5.0f), d = new Vector3(0f, 0.9f, 5.1f);
            Assert.IsFalse(DoorTraversalSolver.HasCrossed(WallNorth, c + Eye, d + Eye, Vector3.forward, Radius, -Eye), "neither crossed");
        }

        [Test]
        public void JumpThroughWallDoor_EyeHighInTheOpening_StillCrosses()
        {
            // Highest centre that still fits the 2.2 m opening: capsule top at 2.19 → centre 1.29 m above the sill; the eye
            // is then at 2.04, above the radius-shrunk square (≤ 1.85).
            Vector3 a = new Vector3(0f, 1.29f, 5.1f), b = new Vector3(0f, 1.29f, 5.15f);
            Assert.IsFalse(DoorTraversalSolver.HasCrossed(WallNorth, a + Eye, b + Eye, Vector3.forward, Radius),
                "testing the opening on the eye would refuse it");
            Assert.IsTrue(DoorTraversalSolver.HasCrossed(WallNorth, a + Eye, b + Eye, Vector3.forward, Radius, -Eye),
                "the opening is tested on the centre");
        }

        [Test]
        public void FloorHatch_TriggersOnlyWhenTheTrailingEyeCrosses()
        {
            Vector3 down = Vector3.down * 0.3f;
            // Centre already 0.4 m under the hatch plane, eye still 0.35 m above it: not yet.
            Vector3 c0 = new Vector3(0.2f, -0.525f, 0.1f);
            Assert.IsFalse(DoorTraversalSolver.HasCrossed(FloorHatch, c0 - down + Eye, c0 + Eye, down * 60f, Radius, -Eye));
            // One step later the eye crosses.
            Vector3 c1 = c0 + down + down;
            Assert.IsTrue(DoorTraversalSolver.HasCrossed(FloorHatch, c1 - down + Eye, c1 + Eye, down * 60f, Radius, -Eye));
        }

        [Test]
        public void SeamlessWallPass_PutsTheEyeOnTheTargetsRoomSide()
        {
            Assert.IsTrue(DoorTraversalSolver.IsCompatible(WallNorth, WallWestFar));
            // Eye (= centre depth for a wall door) 1 mm past the source plane.
            Vector3 centre = new Vector3(0.4f, 0.9f, 5.126f);
            var body = new TraversalBody
            {
                Position = centre, Up = Vector3.up, Forward = Vector3.forward, Velocity = Vector3.forward * 4f,
                Radius = Radius, Height = 1.8f,
            };
            TraversalResult r = DoorTraversalSolver.Solve(WallNorth, WallWestFar, body);
            Assert.IsTrue(r.Compatible);
            Vector3 eye = r.Position + r.Up * 0.75f;
            float depth = Vector3.Dot(eye - WallWestFar.Center, WallWestFar.Normal);
            Assert.LessOrEqual(depth, 0f, "eye on the room side of the target plane");
            Assert.Greater(depth, -0.01f, "and right at it (rigid: no jump forward)");
            Assert.Greater(Vector3.Dot(Vector3.right, r.Forward), 0.9999f, "heading +X into the target");
            Assert.AreEqual(4f, Vector3.Dot(r.Velocity, Vector3.right), 1e-4f);
        }

        [Test]
        public void SeamlessHatchPass_EyeTriggered_KeepsTheEyeUnderTheTargetCeiling()
        {
            Assert.IsTrue(DoorTraversalSolver.IsCompatible(FloorHatch, CeilingHatchFar));
            // Eye 2 cm below the floor hatch plane (it just crossed), centre 0.75 m below that.
            Vector3 eyeWorld = new Vector3(0.1f, -0.145f, 0.2f);
            var body = new TraversalBody
            {
                Position = eyeWorld - Eye, Up = Vector3.up, Forward = Vector3.forward, Velocity = Vector3.down * 9f,
                Radius = Radius, Height = 1.8f,
            };
            TraversalResult r = DoorTraversalSolver.Solve(FloorHatch, CeilingHatchFar, body);
            Assert.IsTrue(r.Compatible);
            Vector3 eye = r.Position + r.Up * 0.75f;
            float depth = Vector3.Dot(eye - CeilingHatchFar.Center, CeilingHatchFar.Normal);
            Assert.Less(depth, 0f, "the camera is below the target ceiling plane, inside the room");
            Assert.AreEqual(-9f, r.Velocity.y, 1e-4f, "the fall keeps its speed");
        }
    }
}
