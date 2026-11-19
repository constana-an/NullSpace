using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// v1.1 §2.4 DoorTraversalSolver: one test per row of the §2.5 table plus the §2.6 list
    /// (rigid map, shaft speed kept, hatch exit at rest, up = −g_tgt, yaw fallback, re-arming, blocked exit).
    /// Frames: 2.2 m square openings, 0.25 m walls, gravity down, floor at y = 0 unless noted.
    /// </summary>
    public class DoorTraversalSolverTests
    {
        const float Eps = 1e-3f;
        const float Radius = 0.35f;
        const float Height = 1.8f;

        static DoorFrame Frame(Vector3 center, Vector3 normal, Vector3 up, Vector3? gravity = null, Vector3? floorPoint = null)
        {
            return new DoorFrame(center, Quaternion.LookRotation(normal, up), 2.2f, 2.2f, 0.25f,
                gravity ?? Vector3.down, floorPoint ?? Vector3.zero);
        }

        // Room at the origin: north wall door, sill on the floor.
        static readonly DoorFrame WallNorth = Frame(new Vector3(0f, 1.1f, 5.125f), Vector3.forward, Vector3.up);
        // Another room far away: upright door in its south wall (you enter it heading +Z).
        static readonly DoorFrame WallSouthFar = Frame(new Vector3(100f, 1.1f, 49.875f), Vector3.back, Vector3.up);
        // Shaft room: floor hatch and ceiling hatch (ceiling inner face y = 6), both with u = +Z.
        static readonly DoorFrame FloorHatch = Frame(new Vector3(0f, -0.125f, 0f), Vector3.down, Vector3.forward);
        static readonly DoorFrame CeilingHatch = Frame(new Vector3(0f, 6.125f, 0f), Vector3.up, Vector3.forward);

        static TraversalBody Body(Vector3 position, Vector3 velocity, Vector3 forward, float pitch = 0f)
        {
            return new TraversalBody
            {
                Position = position, Velocity = velocity, Up = Vector3.up, Forward = forward.normalized,
                PitchDegrees = pitch, Radius = Radius, Height = Height
            };
        }

        static void AssertVector(Vector3 expected, Vector3 actual, string message = null, float eps = Eps)
        {
            Assert.Less((expected - actual).magnitude, eps, $"{message}: expected {expected} got {actual}");
        }

        static void AssertUpIsMinusTargetGravity(TraversalResult r, DoorFrame target)
        {
            AssertVector(-target.Gravity, r.Up, "up = −g_tgt");
            Assert.Less(Mathf.Abs(Vector3.Dot(r.Forward, r.Up)), Eps, "heading is horizontal");
            Assert.AreEqual(1f, r.Forward.magnitude, Eps);
        }

        static float FeetAbove(TraversalResult r, float floorY) => r.Position.y - Height * 0.5f - floorY;

        // --- §2.5 row 1: upright wall → upright wall, compatible, rigid map keeps a jump arc -------------------------

        [Test]
        public void UprightToUpright_IsRigidAndKeepsJumpArc()
        {
            var body = Body(new Vector3(0.3f, 0.95f, 5.13f), new Vector3(0f, 2f, 4f), Vector3.forward, pitch: 10f);
            TraversalResult r = DoorTraversalSolver.Solve(WallNorth, WallSouthFar, body);

            Assert.IsTrue(r.Compatible);
            AssertVector(new Vector3(100.3f, 0.95f, 49.88f), r.Position, "position");
            AssertVector(new Vector3(0f, 2f, 4f), r.Velocity, "velocity incl. rising speed");
            AssertVector(Vector3.forward, r.Forward, "heading");
            Assert.AreEqual(10f, r.PitchDegrees, 0.01f, "pitch kept");
            AssertUpIsMinusTargetGravity(r, WallSouthFar);
        }

        [Test]
        public void UprightToTurnedWall_RotatesHeadingAndVelocityIntoTarget()
        {
            // West wall of a room at x = 200: you come out heading +X.
            DoorFrame west = Frame(new Vector3(195.875f, 1.1f, 0f), Vector3.left, Vector3.up);
            var body = Body(new Vector3(-0.4f, 0.95f, 5.2f), new Vector3(0f, 0f, 4f), Vector3.forward);
            TraversalResult r = DoorTraversalSolver.Solve(WallNorth, west, body);

            Assert.IsTrue(r.Compatible);
            AssertVector(new Vector3(4f, 0f, 0f), r.Velocity);
            AssertVector(Vector3.right, r.Forward);
            Assert.Greater(r.Position.x, 195.875f - 0.1f, "at the target plane");
            // Your left (−X at the source) stays your left (+Z after turning to face +X).
            Assert.AreEqual(0.4f, r.Position.z, Eps);
        }

        // --- §2.5 row 2 (SYS-25): wall door lying on its side → upright wall: incompatible, ≤ 8 m/s ------------------

        [Test]
        public void SidewaysWallToUpright_IsRedirectedAndCapped()
        {
            DoorFrame sideways = Frame(new Vector3(0f, 1.1f, 5.125f), Vector3.forward, Vector3.right);
            var body = Body(new Vector3(0.2f, 0.95f, 5.2f), new Vector3(0f, 0f, 9f), Vector3.forward);
            TraversalResult r = DoorTraversalSolver.Solve(sideways, WallSouthFar, body);

            Assert.IsFalse(r.Compatible);
            Assert.AreEqual(DoorCategory.Wall, r.ExitCategory);
            AssertVector(new Vector3(0f, 0f, 8f), r.Velocity, "speed along n capped, into the room");
            Assert.AreEqual(0f, r.PitchDegrees);
            Assert.GreaterOrEqual(FeetAbove(r, 0f), 0f, "feet not below the sill");
            Assert.LessOrEqual(FeetAbove(r, 0f) + Height, 2.2f + Eps, "head inside the opening");
            Assert.Greater(r.Position.z, 50f, "inside the target room");
            AssertUpIsMinusTargetGravity(r, WallSouthFar);
        }

        // --- §2.5 row 3 (SYS-25): falling through a floor hatch → wall door: fall speed becomes walking out, ≤ 8 m/s --

        [Test]
        public void FloorHatchToWall_FallSpeedBecomesHorizontal()
        {
            var body = Body(new Vector3(0.2f, -0.2f, 0.1f), new Vector3(0f, -8f, 0f), Vector3.forward, pitch: 30f);
            TraversalResult r = DoorTraversalSolver.Solve(FloorHatch, WallSouthFar, body);

            Assert.IsFalse(r.Compatible);
            AssertVector(new Vector3(0f, 0f, 8f), r.Velocity);
            Assert.AreEqual(0f, r.PitchDegrees, "wall exit: level view");
            Assert.GreaterOrEqual(FeetAbove(r, 0f), 0f);
            AssertUpIsMinusTargetGravity(r, WallSouthFar);
        }

        // --- §2.5 row 4: floor hatch → ceiling hatch: compatible, the endless shaft keeps its speed ------------------

        [Test]
        public void FloorHatchToCeilingHatch_KeepsFallSpeed()
        {
            var body = Body(new Vector3(0.2f, -0.2f, 0.1f), new Vector3(0.5f, -15f, 0f), Vector3.forward, pitch: 30f);
            TraversalResult r = DoorTraversalSolver.Solve(FloorHatch, CeilingHatch, body);

            Assert.IsTrue(r.Compatible);
            AssertVector(new Vector3(0.5f, -15f, 0f), r.Velocity, "speed kept (> 6 m/s is fine here)");
            AssertVector(new Vector3(0.2f, 6.05f, 0.1f), r.Position, "just below the ceiling plane");
            Assert.AreEqual(30f, r.PitchDegrees, 0.01f);
            AssertUpIsMinusTargetGravity(r, CeilingHatch);
        }

        // --- §2.5 row 5: wall → ceiling hatch: drop in from the ceiling, looking down 35° ----------------------------

        [Test]
        public void WallToCeilingHatch_DropsInLookingDown()
        {
            var body = Body(new Vector3(1.5f, 0.95f, 5.2f), new Vector3(0f, 0f, 4f), Vector3.forward);
            TraversalResult r = DoorTraversalSolver.Solve(WallNorth, CeilingHatch, body);

            Assert.IsFalse(r.Compatible);
            Assert.AreEqual(DoorCategory.Ceiling, r.ExitCategory);
            Assert.AreEqual(DoorTraversalSolver.CeilingExitPitch, r.PitchDegrees);
            AssertVector(new Vector3(0f, -4f, 0f), r.Velocity, "speed along n becomes falling speed");
            Assert.AreEqual(6f - 0.15f - Height * 0.5f, r.Position.y, Eps, "capsule top 0.15 m under the ceiling");
            Assert.LessOrEqual(Mathf.Abs(r.Position.x), 1.1f - Radius + Eps, "kept inside the opening");
            Assert.LessOrEqual(Mathf.Abs(r.Position.z), 1.1f - Radius + Eps);
            AssertUpIsMinusTargetGravity(r, CeilingHatch);
        }

        [Test]
        public void CeilingExitSpeed_IsCappedAtTerminal()
        {
            var body = Body(new Vector3(0f, -0.2f, 0f), new Vector3(0f, -30f, 0f), Vector3.forward);
            DoorFrame sideways = Frame(new Vector3(0f, 1.1f, 5.125f), Vector3.forward, Vector3.right);
            body.Position = new Vector3(0f, 1f, 5.2f);
            body.Velocity = new Vector3(0f, 0f, 30f);
            TraversalResult r = DoorTraversalSolver.Solve(sideways, CeilingHatch, body);
            AssertVector(new Vector3(0f, -20f, 0f), r.Velocity);
        }

        // --- §2.5 row 6: wall → floor hatch: stand on the hatch at rest; yaw falls back to u_tgt -------------------

        [Test]
        public void WallToFloorHatch_StandsOnHatchAtRest_YawFallsBackToHatchUp()
        {
            DoorFrame hatch = Frame(new Vector3(0f, -0.125f, 0f), Vector3.down, Vector3.right);
            var body = Body(new Vector3(0f, 0.95f, 5.2f), new Vector3(0f, 0f, 4f), Vector3.forward);
            TraversalResult r = DoorTraversalSolver.Solve(WallNorth, hatch, body);

            Assert.IsFalse(r.Compatible);
            Assert.AreEqual(DoorCategory.Floor, r.ExitCategory);
            AssertVector(Vector3.zero, r.Velocity);
            // The rigid map turns "walking in" into "looking straight up": too short to give a yaw → hatch u.
            AssertVector(Vector3.right, r.Forward, "fallback heading");
            Assert.AreEqual(0f, r.PitchDegrees);
            Assert.AreEqual(Height * 0.5f + 0.01f, r.Position.y, Eps, "feet on the hatch membrane");
            AssertUpIsMinusTargetGravity(r, hatch);
        }

        // --- §2.5 row 7: high wall door is arrival only; you come out at its sill -----------------------------------

        [Test]
        public void HighWallDoor_IsArrivalOnly_ExitAtSill()
        {
            DoorFrame high = Frame(new Vector3(100f, 6.9f, 49.875f), Vector3.back, Vector3.up);
            Assert.AreEqual(5.8f, high.Threshold, Eps);
            Assert.AreEqual(DoorClass.HighWall, high.Class);
            Assert.AreEqual(DoorClass.LowWall, WallNorth.Class);

            var body = Body(new Vector3(0f, 0.95f, 5.2f), new Vector3(0f, 0f, 4f), Vector3.forward);
            TraversalResult r = DoorTraversalSolver.Solve(WallNorth, high, body);
            Assert.GreaterOrEqual(FeetAbove(r, 5.8f), -Eps, "out at the sill, then gravity takes over");
            Assert.Greater(Vector3.Dot(r.Velocity, Vector3.forward), 0f, "heading out of the doorway");
        }

        [Test]
        public void Classes_FromNormalAndGravity()
        {
            Assert.AreEqual(DoorClass.FloorHatch, FloorHatch.Class);
            Assert.AreEqual(DoorClass.CeilingHatch, CeilingHatch.Class);
            Assert.AreEqual(DoorCategory.Wall, DoorTraversalSolver.Categorize(Vector3.forward, Vector3.down));
            // Same door, sideways gravity: the "wall" becomes a floor.
            Assert.AreEqual(DoorCategory.Floor, DoorTraversalSolver.Categorize(Vector3.forward, Vector3.forward));
        }

        // --- §2.6.4: any exit's up is −g_tgt, also for a non-down cell ---------------------------------------------

        [Test]
        public void UpAlwaysMinusTargetGravity_SidewaysCell()
        {
            Vector3 g = Vector3.right; // east is down in this cell
            DoorFrame compatible = Frame(new Vector3(50f, 0f, 0f), Vector3.forward, Vector3.left, g, new Vector3(51.1f, 0f, 0f));
            DoorFrame incompatible = Frame(new Vector3(50f, 0f, 0f), Vector3.forward, Vector3.up, g, new Vector3(51.1f, 0f, 0f));
            var body = Body(new Vector3(0f, 0.95f, 5.2f), new Vector3(0f, 0f, 4f), Vector3.forward);

            TraversalResult a = DoorTraversalSolver.Solve(WallNorth, compatible, body);
            TraversalResult b = DoorTraversalSolver.Solve(WallNorth, incompatible, body);

            Assert.IsTrue(a.Compatible, "door upright relative to its own gravity");
            Assert.IsFalse(b.Compatible);
            AssertUpIsMinusTargetGravity(a, compatible);
            AssertUpIsMinusTargetGravity(b, incompatible);
        }

        // --- §2.3 trigger, re-arming, blocked exit -----------------------------------------------------------------

        [Test]
        public void HasCrossed_OnlyOutwardThroughTheOpening()
        {
            Vector3 before = new Vector3(0f, 0.95f, 5.0f), after = new Vector3(0f, 0.95f, 5.2f);
            Assert.IsTrue(DoorTraversalSolver.HasCrossed(WallNorth, before, after, Vector3.forward, Radius));
            Assert.IsFalse(DoorTraversalSolver.HasCrossed(WallNorth, before, after, Vector3.back, Radius), "moving in");
            Assert.IsFalse(DoorTraversalSolver.HasCrossed(WallNorth, after, before, Vector3.forward, Radius), "wrong side");
            Assert.IsFalse(DoorTraversalSolver.HasCrossed(WallNorth, before, before + Vector3.forward * 0.1f, Vector3.forward, Radius),
                "not across yet");
            Vector3 side = Vector3.right * 0.9f; // 0.9 > 1.1 − 0.35
            Assert.IsFalse(DoorTraversalSolver.HasCrossed(WallNorth, before + side, after + side, Vector3.forward, Radius),
                "through the frame, not the opening");
            Assert.IsTrue(DoorTraversalSolver.HasCrossed(FloorHatch, new Vector3(0f, 0.1f, 0f), new Vector3(0f, -0.2f, 0f),
                Vector3.down * 5f, Radius), "falling into a hatch");
            // Chapter 4 Q1 (2026-11-19): sliding along the jamb, the motor's capsule (half a skin thinner) lets the
            // centre reach 1.1 − 0.35 + 0.01 m; that must still count, or the body walks out through the linked film.
            Vector3 jamb = Vector3.right * (1.1f - Radius + 0.01f);
            Assert.IsTrue(DoorTraversalSolver.HasCrossed(WallNorth, before + jamb, after + jamb, Vector3.forward, Radius),
                "hugging the jamb");
            Assert.IsTrue(DoorTraversalSolver.HasCrossed(WallNorth, before - jamb, after - jamb, new Vector3(-0.7f, 0f, 0.7f), Radius),
                "diagonally along the other jamb");
        }

        [Test]
        public void Arming_SocketRearmsOnlyBeyondOneMetre()
        {
            var arming = new DoorArming();
            arming.Disarm("Socket_C_01");
            Assert.IsFalse(arming.IsArmed("Socket_C_01"));

            arming.Update(_ => 0.6f);
            Assert.IsFalse(arming.IsArmed("Socket_C_01"), "still near the door");
            arming.Update(_ => 1.2f);
            Assert.IsTrue(arming.IsArmed("Socket_C_01"));
            Assert.IsTrue(arming.IsArmed("Socket_Other"));
        }

        [Test]
        public void DistanceToOpening_MeasuresFromTheHatchNotItsCentre()
        {
            // Capsule axis of a body standing on the floor-hatch membrane (feet at −0.1).
            Vector3 Bottom(float x) => new Vector3(x, -0.1f + Radius, 0f);
            Vector3 Top(float x) => new Vector3(x, -0.1f + Height - Radius, 0f);

            Assert.Less(DoorTraversalSolver.DistanceToOpening(FloorHatch, Bottom(0f), Top(0f)), DoorArming.RearmDistance, "on it");
            Assert.Less(DoorTraversalSolver.DistanceToOpening(FloorHatch, Bottom(1.05f), Top(1.05f)), DoorArming.RearmDistance,
                "1 m from the centre is still over the edge of a 2.2 m hatch");
            Assert.Greater(DoorTraversalSolver.DistanceToOpening(FloorHatch, Bottom(2.2f), Top(2.2f)), DoorArming.RearmDistance,
                "clear of it");
        }

        [Test]
        public void BlockedExitBox_RejectsTraversal()
        {
            var body = Body(new Vector3(0f, 0.95f, 5.2f), new Vector3(0f, 0f, 4f), Vector3.forward);
            Vector3 boxCenter = default, boxHalf = default;

            TraversalRejection rejection = DoorTraversalSolver.TrySolve(WallNorth, WallSouthFar, body,
                (c, h, _) => { boxCenter = c; boxHalf = h; return true; }, out TraversalResult result);

            Assert.AreEqual(TraversalRejection.ExitBlocked, rejection);
            AssertVector(new Vector3(100f, 1.1f, 50.5f), boxCenter, "1 m deep box just inside the target door");
            AssertVector(new Vector3(1.1f, 1.1f, 0.5f), boxHalf);
            AssertVector(Vector3.zero, result.Position);

            Assert.AreEqual(TraversalRejection.None,
                DoorTraversalSolver.TrySolve(WallNorth, WallSouthFar, body, (c, h, q) => false, out result));
            Assert.IsTrue(result.Compatible);
        }
    }
}
