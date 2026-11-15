using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Issues #39: running at full speed into a floor hatch must traverse, at any frame timing and approach angle.
    /// The body's rounded top may overhang the hatch edge while it drops, so at the instant the trigger point crosses
    /// the plane the capsule centre can be up to ~1 m from the hatch centre (legitimately inside the clear opening),
    /// beyond the old W/2 − radius opening test. A run that only skims the slab outside the opening must not traverse.
    /// </summary>
    public abstract class FloorHatchFastEntryFixture : LevelRobotFixture
    {
        protected static readonly float[] Steps = { 1f / 60f, 1f / 20f, -1f }; // -1 = jittered 1/120 .. 1/18

        public override void TearDown()
        {
            Time.captureDeltaTime = 0f;
            TestRunClock.Restore();
            base.TearDown();
        }

        protected IEnumerator Load()
        {
            yield return LoadAndSettle();
            Motor.GetComponent<PlayerInputController>().enabled = false;
        }

        protected IEnumerator Rotate(RoomShell room, RotationAxis axis, int direction, Vector3 safeFeet)
        {
            Motor.Teleport(safeFeet, Quaternion.identity);
            yield return WaitSeconds(0.3f);
            RoomPose expected = room.Pose.Turn(axis, direction);
            Assert.IsTrue(Rotation.TryEnterPreview(), "preview: " + Rotation.LastRejection);
            if (Rotation.SelectedAxis != axis) Rotation.CycleAxis();
            Rotation.SelectDirection(direction);
            Assert.IsTrue(Rotation.Confirm(), "turn: " + Rotation.LastRejection);
            yield return WaitUntil(() => Rotation.Mode == RotateMode.Idle, 5f);
            yield return WaitSeconds(0.3f);
            Assert.AreEqual(expected, room.Pose);
        }

        /// <summary>
        /// Teleports to <paramref name="start"/> (floor point), then runs at full input toward <paramref name="aim"/>
        /// at the given frame step until a traversal (or 4 s). Returns whether it traversed into
        /// <paramref name="expectRoom"/>; a fall out of the level fails the test outright.
        /// </summary>
        protected IEnumerator RunIn(string label, Vector3 start, Vector3 aim, float step, string expectRoom, bool expectTraverse)
        {
            Time.captureDeltaTime = 0f;
            TestRunClock.Restore();
            PlayerMotor m = Motor;
            Vector3 flat = Vector3.ProjectOnPlane(aim - start, Vector3.up);
            m.Teleport(start, Quaternion.LookRotation(flat.normalized, Vector3.up));
            Camera.SetPitch(0f);
            yield return WaitSeconds(0.4f);
            Assert.IsTrue(m.IsGrounded, label + ": grounded at the start " + start);
            int before = Traversal.TraversalCount;
            string startRoom = RoomName;
            var rng = new System.Random(label.GetHashCode());
            float end = RobotTime + 4f;
            bool fellOut = false;
            float lowest = m.FeetPosition.y;
            while (RobotTime < end && Traversal.TraversalCount == before)
            {
                Time.captureDeltaTime = step > 0f ? step : (float)(1.0 / 120.0 + rng.NextDouble() * (1.0 / 18.0 - 1.0 / 120.0));
                m.MoveInput = Vector2.up;
                lowest = Mathf.Min(lowest, m.FeetPosition.y);
                if (m.FeetPosition.y < start.y - 6f) { fellOut = true; break; }
                yield return null;
            }
            m.ClearInput();
            Time.captureDeltaTime = 0f;
            TestRunClock.Restore();
            yield return WaitSeconds(0.5f);
            Assert.IsFalse(fellOut, $"{label}: fell out of the level below the hatch (no traversal)");
            if (expectTraverse)
            {
                Assert.AreEqual(before + 1, Traversal.TraversalCount, $"{label}: traversed (now in {RoomName})");
                yield return WaitUntil(() => !Traversal.IsTransitioning && m.IsGrounded, 4f);
                Assert.AreEqual(expectRoom, RoomName, label + ": arrival room");
            }
            else
            {
                Assert.AreEqual(before, Traversal.TraversalCount, $"{label}: must not traverse");
                Assert.AreEqual(startRoom, RoomName, label + ": stayed in the room");
                Assert.Greater(lowest, start.y - 0.3f, label + ": never dropped below the floor");
            }
        }

        /// <summary>Straight, 45° diagonal, and a diagonal aimed past the far edge (crossing near a corner).</summary>
        protected static IEnumerable<(string name, Vector3 start, Vector3 aim)> Approaches(DoorFrame hatch, Vector3 towardStart)
        {
            Vector3 c = hatch.Center;
            c.y = hatch.FloorPoint.y;
            Vector3 a = Vector3.ProjectOnPlane(towardStart, Vector3.up).normalized;
            Vector3 b = Vector3.Cross(Vector3.up, a);
            yield return ("straight", c + a * 2.6f, c);
            yield return ("diagonal", c + (a + b).normalized * 2.6f, c);
            yield return ("far-edge", c + a * 2.6f + b * 0.55f, c - a * 1.5f + b * 0.55f);
        }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class FloorHatchFastEntryPlayTests : FloorHatchFastEntryFixture
    {
        protected override string SceneName => LevelC3F3Autoplay.Id;

        RoomShell T => Graph.Rooms.Single(r => r.RoomId == "Room_T");
        // The cube root moves when it turns (it rotates about its centre): use the authored origin.
        static readonly Vector3 CubeOrigin = new Vector3(0f, 8f, 0f);
        static readonly Vector3 Safe = CubeOrigin + new Vector3(1.9f, 0f, 1.9f);

        IEnumerator FoldIntoCube(int pose)
        {
            yield return Load();
            Assert.Less(Vector3.Distance(CubeOrigin, T.transform.position), 1e-3f, "authored cube origin");
            Vector3 safe = Safe;
            Motor.Teleport(safe, Quaternion.identity);
            yield return WaitSeconds(0.5f);
            Assert.AreEqual("Room_T", RoomName);
            var turns = pose == 4 ? new[] { (RotationAxis.X, 1), (RotationAxis.X, 1) }
                : new[] { (RotationAxis.X, 1), (RotationAxis.Z, -1), (RotationAxis.X, 1) };
            foreach (var (axis, dir) in turns) yield return Rotate(T, axis, dir, safe);
            Assert.AreEqual(pose, T.Pose.Index);
            G.DiscoverRoom("Room_R");
            FoldResult fold = G.Fold("Socket_T_f", "Socket_R_f");
            Assert.IsTrue(fold.Succeeded, "fold " + fold.Rejection);
            yield return WaitSeconds(0.3f);
            Assert.AreEqual(DoorClass.FloorHatch, Graph.FrameOf("Socket_T_f").Class);
            Assert.IsTrue(Graph.IsTraversable("Socket_T_f"));
        }

        // Seamless fold floor hatch (rotated cube -> ceiling panel): the original repro (pose 4) and the main pose (12).
        [UnityTest, Timeout(900000)]
        public IEnumerator FoldFloorHatch_InRotatedCube_FullSpeed_AllAnglesAndFrameSteps([Values(4, 12)] int pose)
        {
            yield return FoldIntoCube(pose);
            DoorFrame hatch = Graph.FrameOf("Socket_T_f");
            Vector3 cubeCentre = CubeOrigin;
            foreach (Vector3 side in new[] { Vector3.right, Vector3.left + Vector3.back })
            foreach (var (name, start, aim) in Approaches(hatch, side))
            {
                // keep the start inside the 8 m cube
                Vector3 s = start;
                Vector3 local = s - cubeCentre;
                if (Mathf.Abs(local.x) > 3.4f || Mathf.Abs(local.z) > 3.4f) continue;
                foreach (float step in Steps)
                {
                    string label = $"pose{pose} {name} from {side} step={(step > 0 ? (1f / step).ToString("F0") + "fps" : "jitter")}";
                    yield return RunIn(label, s, aim, step, "Room_R", true);
                    Motor.Teleport(Safe, Quaternion.identity);
                    yield return WaitSeconds(0.4f);
                    Assert.AreEqual("Room_T", RoomName, "back in T for the next run");
                }
            }
        }

        // A plain (red, non-fold) floor hatch in a fixed room, seamless to a ceiling hatch: R_r -> Q_r.
        [UnityTest, Timeout(900000), AllowStuck("drops into F3's Q with no light chain (no beam can reach the hall)")]
        public IEnumerator RedFloorHatch_FixedRoom_FullSpeed_AllAnglesAndFrameSteps()
        {
            yield return Load();
            G.DiscoverRoom("Room_R");
            G.DiscoverRoom("Room_Q");
            Assert.IsTrue(Graph.TryConnect("Socket_R_r", "Socket_Q_r").Succeeded);
            RoomShell r = Graph.Rooms.Single(x => x.RoomId == "Room_R");
            DoorFrame hatch = Graph.FrameOf("Socket_R_r");
            foreach (Vector3 side in new[] { Vector3.left, Vector3.back })
            foreach (var (name, start, aim) in Approaches(hatch, side))
            foreach (float step in Steps)
            {
                string label = $"R_r {name} from {side} step={(step > 0 ? (1f / step).ToString("F0") + "fps" : "jitter")}";
                yield return RunIn(label, start, aim, step, "Room_Q", true);
            }
        }

        // Skimming past the hatch with the body outside the opening (axis 1.5 m off centre) must never traverse.
        [UnityTest, Timeout(900000)]
        public IEnumerator FoldFloorHatch_SkimOutsideOpening_NeverTraverses()
        {
            yield return FoldIntoCube(12);
            DoorFrame hatch = Graph.FrameOf("Socket_T_f");
            Vector3 c = hatch.Center;
            c.y = hatch.FloorPoint.y;
            Vector3 a = hatch.Right, b = hatch.Up;
            a.y = 0f; b.y = 0f;
            foreach (float step in Steps)
            {
                string label = $"skim step={(step > 0 ? (1f / step).ToString("F0") + "fps" : "jitter")}";
                yield return RunIn(label, c - a.normalized * 2.4f + b.normalized * 1.5f, c + a.normalized * 2.4f + b.normalized * 1.5f,
                    step, "Room_T", false);
            }
        }
    }

    // A fixed (non-fold) floor hatch in a rotated cube with a gravity change (Transitioning path): A1's T_02 after Z-.
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class FloorHatchFastEntryA1PlayTests : FloorHatchFastEntryFixture
    {
        protected override string SceneName => LevelC3A1Autoplay.Id;

        [UnityTest, Timeout(900000)]
        public IEnumerator FixedFloorHatch_GravityChange_FullSpeed_AllAnglesAndFrameSteps()
        {
            yield return Load();
            RoomShell t = Graph.Rooms.Single(r => r.RoomId == "Room_T");
            Vector3 safe = t.transform.position + new Vector3(1.9f, 0f, 1.9f);
            Motor.Teleport(safe, Quaternion.identity);
            yield return WaitSeconds(0.5f);
            yield return Rotate(t, RotationAxis.Z, -1, safe);
            DoorFrame hatch = Graph.FrameOf("Socket_T_02");
            Assert.AreEqual(DoorClass.FloorHatch, hatch.Class);
            foreach (Vector3 side in new[] { Vector3.right, Vector3.back })
            foreach (var (name, start, aim) in Approaches(hatch, side))
            foreach (float step in Steps)
            {
                string label = $"A1 T_02 {name} from {side} step={(step > 0 ? (1f / step).ToString("F0") + "fps" : "jitter")}";
                yield return RunIn(label, start, aim, step, "Room_P", true);
                Motor.Teleport(safe, Quaternion.identity);
                yield return WaitSeconds(0.4f);
                Assert.AreEqual("Room_T", RoomName);
            }
        }
    }
}
