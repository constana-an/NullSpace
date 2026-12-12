using System.Collections;
using System.Linq;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    // Chapter 1, 16 levels (Impossible_Spaces_v0.1 §6.1, 2026-12-04): main routes of the four impossible-space levels.
    // Each one is the sandbox robot (Tests/PlayMode/SandboxImpossiblePlayTests.cs) on the formal level's coordinates.
    // The room-level solver cannot model in-room heights and box pushes here (see Tools/LevelSolver/export_pars.py
    // FALLBACK), so these robots are the proof of the main route; the PlayMode tests walk the wrong routes.

    /// <summary>Motor-driven helpers shared by the impossible-space mains (box pushes along room axes, door crossings).</summary>
    public abstract class ImpossibleAutoplay : AutoplayRunner
    {
        protected static MovableBody BoxById(string id) => MovableBody.All.FirstOrDefault(b => b.Id == id);

        protected void CheckStep(bool ok, string why) { if (!ok && Passed != false) Fail(why); }

        protected IEnumerator Drive(Vector3 feet)
        {
            if (Passed == false) yield break;
            m_Camera.SetPitch(0f);
            yield return ObjectPushRobot.WalkTo(m_Motor, m_Camera, feet, 0.05f, Time.time + 12f);
            Check(Vector3.ProjectOnPlane(feet - m_Motor.FeetPosition, m_Motor.Up).magnitude < 0.2f,
                $"walk to {feet}; actual {m_Motor.FeetPosition}");
        }

        /// <summary>Faces <paramref name="direction"/> and walks (optionally jumping) until one door is crossed.</summary>
        protected IEnumerator CrossDoor(Vector3 direction, string room, bool jump = false, float timeout = 8f)
        {
            if (Passed == false) yield break;
            int count = m_Traversal.TraversalCount;
            float end = Time.time + timeout, nextJump = 0f;
            try
            {
                while (m_Traversal.TraversalCount == count && Time.time < end)
                {
                    if (!m_Traversal.IsTransitioning)
                    {
                        float angle = TurnToward(direction);
                        m_Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                        if (jump && Time.time >= nextJump && m_Motor.IsGrounded) { m_Motor.RequestJump(); nextJump = Time.time + 0.5f; }
                    }
                    yield return null;
                }
                float more = Time.time + 0.35f;
                while (Time.time < more) yield return null;
            }
            finally { m_Motor.ClearInput(); }
            yield return Wait(0.4f);
            Check(m_Traversal.TraversalCount == count + 1 && InRoom(room),
                $"one door crossed toward {direction} into {room}; actual {PlayerRoomId}, feet {m_Motor.FeetPosition}");
        }

        protected IEnumerator PushAlong(MovableBody box, Vector3 axis, Vector3 target)
        {
            if (Passed == false) yield break;
            yield return C2AAutoplay.PushTo(m_Motor, m_Camera, box, axis, target, CheckStep);
        }

        /// <summary>Gets behind <paramref name="box"/> and pushes it alone through <paramref name="socket"/> into <paramref name="room"/>.</summary>
        protected IEnumerator PushOut(MovableBody box, string socket, string room)
        {
            if (Passed == false) yield break;
            Vector3 axis = Vector3.ProjectOnPlane(m_Graph.FrameOf(socket).Normal, m_Motor.Up).normalized;
            yield return C2AAutoplay.ApproachBox(m_Motor, m_Camera, box, axis, CheckStep);
            if (Passed == false) yield break;
            var outcome = ObjectPushRobot.Outcome.TimedOut;
            yield return ObjectPushRobot.PushThrough(m_Motor, m_Camera, m_Graph, box, socket, 15f, o => outcome = o);
            Check(outcome == ObjectPushRobot.Outcome.Traversed && box.Room.RoomId == room,
                $"{box.Id} through {socket} into {room}: {outcome}, rejection={box.Traversal.LastRejection}, now in {box.Room.RoomId}");
        }

        protected IEnumerator Finish()
        {
            if (Passed == false) yield break;
            yield return CompleteOnGoal();
            if (Passed != false) Pass();
        }
    }

    /// <summary>
    /// Level 2 BIGGER INSIDE (#1 shed hall + #18 each inside the other, walk only): round the shed, in at its back = the
    /// hall's north end beyond the barrier; the hall's pillar opens onto the yard's garden gate, facing the shed; the EXIT is in the garden.
    /// </summary>
    public class LevelC1M02Autoplay : ImpossibleAutoplay
    {
        public const string Id = "Level_C1M_02_ShedHall";
        public override string LevelId => Id;
        /// <summary>The hall sits 30 m under the yard (out of sight over the yard wall; the yard has no roof).</summary>
        public const float HallY = -30f;
        /// <summary>The garden gate stands free in the yard's walled garden, facing west (the shed); the garden's 1.3 m
        /// fences (west at <see cref="FenceX"/>, south at z = 0) can be seen over and not climbed (playtest v1 B1).</summary>
        public const float GateX = 8.0f, FenceX = 5.0f;

        /// <summary>Degrees between the view and the shed's centre (yard origin, 1.5 m up), flattened on the ground.</summary>
        public static float ShedAngleFromView(Transform view)
        {
            Vector3 toShed = Vector3.ProjectOnPlane(new Vector3(0f, 1.5f, 0f) - view.position, Vector3.up);
            return Vector3.Angle(Vector3.ProjectOnPlane(view.forward, Vector3.up), toShed);
        }

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            Step("1. Round the shed (outside, a few metres) and in at its back: the hall's north end");
            yield return Drive(new Vector3(3.2f, 0f, -3.6f));
            if (AutoplaySession.OpeningTour)
            {
                yield return Aim(new Vector3(0f, 1.85f, 0f));
                yield return Wait(1.2f);
                m_Camera.SetPitch(0f);
            }
            yield return Drive(new Vector3(3.2f, 0f, 3.6f));
            yield return Drive(new Vector3(0f, 0f, 3.6f));
            yield return CrossDoor(Vector3.back, "Room_HALL");
            if (!Check(m_Motor.FeetPosition.z > 10f, $"past the barrier (feet {m_Motor.FeetPosition})")) yield break;
            if (AutoplaySession.OpeningTour)
            {
                yield return Aim(new Vector3(0f, HallY + 6.4f, -9f));
                yield return Wait(1.35f);
                m_Camera.SetPitch(0f);
            }
            Step("2. The pillar's door: out of the garden gate, facing the yard and the shed over the low fence");
            yield return Drive(new Vector3(3.6f, HallY, 13f));
            yield return CrossDoor(Vector3.right, "Room_Y");
            if (!Check(m_Motor.FeetPosition.x < GateX && m_Motor.FeetPosition.x > FenceX && m_Motor.transform.forward.x < -0.7f,
                    $"out of the gate's front into the garden, facing west (feet {m_Motor.FeetPosition})")) yield break;
            // #18's reveal (ch1 playtest v1 B1): the shed is in the picture the moment you step out, no turning round.
            float shedAngle = ShedAngleFromView(m_Camera.transform);
            if (!Check(shedAngle < 40f, $"the shed is in view on the way out of the gate ({shedAngle:F0} deg off the view)")) yield break;
            yield return Finish();
        }
    }

    /// <summary>
    /// Level 7 THE WAY BACK (#5, box version): through the gate into twin K, back through the plain gap to the box, then
    /// the box goes home the way the player came (gap, then the gate's front) and is the step to C's high exit.
    /// </summary>
    public class LevelC1M07Autoplay : ImpossibleAutoplay
    {
        public const string Id = "Level_C1M_07_WayBack";
        public override string LevelId => Id;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            MovableBody box = BoxById("Box_K");
            if (!Check(box != null, "Box_K exists")) yield break;
            Step("1. Through the gate (K's south half), turn round, back through the plain gap: K's far half");
            yield return Drive(new Vector3(1.75f, 0f, -1f));
            yield return CrossDoor(Vector3.forward, "Room_K");
            yield return Drive(new Vector3(31.75f, 0f, -2f));
            yield return Drive(new Vector3(28.25f, 0f, 0f));
            yield return Drive(new Vector3(28.25f, 0f, 3.2f));
            Step("2. The box: south through the gap, east to the gate's line, north through the gate's front");
            yield return PushAlong(box, Vector3.back, new Vector3(box.transform.position.x, box.transform.position.y, -1.5f));
            yield return PushAlong(box, Vector3.right, new Vector3(31.75f, box.transform.position.y, box.transform.position.z));
            yield return PushOut(box, "Socket_K_01", "Room_C");
            if (Passed == false || !Check(box.transform.position.z < 2f, "box on C's spawn side")) yield break;
            yield return CrossDoor(Vector3.forward, "Room_C");
            Step("3. Against the south wall under the exit, then up onto the box and through");
            yield return PushAlong(box, Vector3.back, new Vector3(box.transform.position.x, box.transform.position.y, -7.45f));
            if (Passed == false) yield break;
            Vector3 b = box.transform.position;
            yield return Drive(new Vector3(b.x, 0f, b.z + 1.5f));
            yield return CrossDoor(Vector3.back, "Room_G", jump: true);
            yield return Finish();
        }
    }

    /// <summary>Level 9 PENROSE STAIRS (#2): away from the exit, down and out of the bottom door, in at the top.</summary>
    public class LevelC1M09Autoplay : ImpossibleAutoplay
    {
        public const string Id = "Level_C1M_09_Penrose";
        public override string LevelId => Id;
        /// <summary>The exit door stands on 3F against the north wall, front to the east (the spawn); the south lane
        /// (z below -0.55) stays clear for walking down the stair.</summary>
        public const float ExitDoorX = -2.5f, ExitDoorZ = 0.7f;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            Step("1. Turn away from the exit and walk out of the bottom (east) door: in at the top ledge, looking down the stair");
            yield return Drive(new Vector3(10.5f, 0f, 0f));
            yield return CrossDoor(Vector3.right, "Room_S");
            if (!Check(m_Motor.FeetPosition.y > 4.3f && m_Motor.FeetPosition.x < -9f, $"on the 4F ledge (feet {m_Motor.FeetPosition})")) yield break;
            // Ch1 playtest v1 I1: the exit is a door standing on 3F facing the spawn (seen from the start, out of reach);
            // from the top you look down the whole stair, then go down one more flight and round to its front.
            Step("2. Down from the top onto 3F by the south lane, round to the front of the exit door standing there");
            yield return Drive(new Vector3(-7f, 4.5f, -1.3f));
            yield return Drive(new Vector3(-0.8f, 3f, -1.3f));
            yield return Drive(new Vector3(-0.8f, 3f, ExitDoorZ));
            yield return CrossDoor(Vector3.left, "Room_G");
            yield return Finish();
        }
    }

    /// <summary>
    /// Wing C2 THREE CORNERS (#4): the box cannot climb E's landing back to N, so it goes round the "square" that has only
    /// three sides: out of E's south end into W's south end, out of W's north end into N's west end, under the high exit.
    /// </summary>
    public class LevelC1MC2Autoplay : ImpossibleAutoplay
    {
        public const string Id = "Level_C1M_C2_ThreeCorners";
        public override string LevelId => Id;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            MovableBody box = BoxById("Box_E");
            if (!Check(box != null, "Box_E exists")) yield break;
            Step("1. N -> E (onto the landing)");
            yield return Drive(new Vector3(4.6f, 0f, 8f));
            yield return CrossDoor(Vector3.right, "Room_E");
            yield return Drive(new Vector3(8f, 0f, 2.2f));
            Step("2. Box out of E's south end: in at W's south end, travelling north; follow");
            yield return PushOut(box, "Socket_E_02", "Room_W");
            yield return CrossDoor(m_Graph.FrameOf("Socket_E_02").Normal, "Room_W");
            Step("3. Box out of W's north end: in at N's west end, travelling east; follow");
            yield return PushOut(box, "Socket_W_01", "Room_N");
            yield return CrossDoor(m_Graph.FrameOf("Socket_W_01").Normal, "Room_N");
            Step("4. Under the high exit against the north wall, then up");
            yield return PushAlong(box, Vector3.right, new Vector3(-2f, box.transform.position.y, box.transform.position.z));
            yield return PushAlong(box, Vector3.forward, new Vector3(box.transform.position.x, box.transform.position.y, 9.45f));
            if (Passed == false) yield break;
            Vector3 b = box.transform.position;
            yield return Drive(new Vector3(b.x, 0f, b.z - 1.5f));
            yield return CrossDoor(Vector3.forward, "Room_G", jump: true);
            yield return Finish();
        }
    }
}
