using System.Collections;
using System.Linq;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Chapter 6 exterior walls (expert review v1 §2-1, 2026-12-06). An Exterior room only gets a floor, so the yard and
    /// courtyard walls drawn by the art were walked through; <c>gen_c6_snowinn.py</c> now adds thin <c>Bound_*</c> Blocks on
    /// the edges the art draws as walls. Also checks the exterior safety net after a real door arrival: the review saw no
    /// respawn only because its probe teleported in (no <see cref="ExteriorBounds.PlayerInside"/>).
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC6ExteriorWallsPlayTests : LevelRobotFixture
    {
        protected override string SceneName => LevelC6SnowInnAutoplay.Id;

        static RoomShell Room(string id) => Graph.Rooms.Single(r => r.RoomId == id);

        static void Place(Vector3 feet, Vector3 forward)
        {
            Motor.Teleport(feet, Quaternion.LookRotation(forward, Vector3.up));
            Camera.SetPitch(0f);
        }

        IEnumerator HoldForwardAndAssertInside(RoomShell room, Vector3 localFeet, Vector3 direction, string what)
        {
            Place(room.transform.TransformPoint(localFeet) + Vector3.up * 0.02f, direction);
            yield return WaitSeconds(0.3f);
            yield return PushAgainst(Motor.FeetPosition + direction * 10f, 2f, false);
            Vector3 local = room.InteriorOffset(Motor.transform.position);
            Assert.IsTrue(room.Contains(Motor.transform.position), $"{what}: still inside {room.RoomId} (centre offset {local})");
            Assert.IsTrue(Motor.IsGrounded, $"{what}: still on the floor (feet {Motor.FeetPosition})");
        }

        /// <summary>The yard's east wall (the review walked from (7, 0, -6) to (10.2, 0, -6) in 1.2 s), then the safety net.</summary>
        [UnityTest]
        public IEnumerator YardEastWall_HoldForward_StaysInYard_AndOffTheEdgeRespawnsAtTheDoor()
        {
            yield return LoadAndSettle();
            // The real way in: from the gate steps through GATE_01 into the yard.
            yield return WalkThrough(Graph.FrameOf("Socket_GATE_01").Center + Vector3.forward * 2f, 1);
            Assert.AreEqual("Room_YARD", RoomName);
            RoomShell yard = Room("Room_YARD");
            ExteriorBounds bounds = yard.GetComponent<ExteriorBounds>();
            Assert.IsTrue(bounds.PlayerInside, "arrived in the yard through its door");

            yield return HoldForwardAndAssertInside(yard, new Vector3(7f, 0f, -6f), Vector3.right, "yard east wall");
            Assert.Less(yard.InteriorOffset(Motor.transform.position).x, 10f - 0.3f, "stopped at the wall face");

            // Off the facade anyway (no door, no reset: the arrival still stands): faded back to the door.
            Place(yard.transform.TransformPoint(new Vector3(12f, 0f, -6f)), Vector3.right);
            yield return WaitUntil(() => bounds.RespawnCount == 1 && !bounds.Respawning, 3f);
            Assert.AreEqual(1, bounds.RespawnCount, "ExteriorBounds put the player back");
            Assert.Less(Vector3.Distance(Motor.FeetPosition, bounds.ArrivalFeet), 0.3f, "at the arrival point");
            // The arrival pose is just past the door's centre plane (outside the interior by less than the margin).
            Assert.IsTrue(yard.Contains(Motor.transform.position, ExteriorBounds.Margin), "back in the yard");
        }

        /// <summary>The courtyard's east wall (the review fell off at (92.9, -1.8, 34) and respawned at cp_a1).</summary>
        [UnityTest]
        [Exhaustive] // 149 s (2026-12-06)
        public IEnumerator CourtEastWall_HoldForward_StaysInCourt()
        {
            yield return LoadAndSettle();
            // Teleported, not walked in: the spawn gate's safety net still holds "the player is on the gate steps" and
            // would fade them back there (the review's probe artifact, see the yard test for the real arrival).
            Room("Room_GATE").GetComponent<ExteriorBounds>().enabled = false;
            RoomShell court = Room("Room_COURT");
            yield return HoldForwardAndAssertInside(court, new Vector3(6f, 0f, -6f), Vector3.right, "court east wall");
            Assert.Less(court.InteriorOffset(Motor.transform.position).x, 10f - 0.3f, "stopped at the wall face");
            // And the north wall beside the FLIP door.
            yield return HoldForwardAndAssertInside(court, new Vector3(3.5f, 0f, 6f), Vector3.forward, "court north wall");
        }
    }
}
