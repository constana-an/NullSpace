using System.Collections;
using System.Linq;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>Chapter-2 wing C: motor pushes, real gaze discovery and the player-facing CONNECT controller.</summary>
    public abstract class C2CAutoplay : AutoplayRunner
    {
        /// <summary>The box the current step works on; null = the level's only box (merged 1-C1 switches it).</summary>
        protected string ActiveBox;
        /// <summary>The plate the current step watches; null = the level's only plate.</summary>
        protected string ActivePlate;
        protected MovableBody Box => MovableBody.All.SingleOrDefault(b => b.Id == (ActiveBox ?? (LevelId == LevelC2C1Autoplay.Id ? "Box_L" : "Box_H")));
        protected PressurePlate Plate => ActivePlate == null
            ? FindObjectsByType<PressurePlate>(FindObjectsSortMode.None).Single()
            : FindObjectsByType<PressurePlate>(FindObjectsSortMode.None).Single(p => p.Id == ActivePlate);

        protected IEnumerator Go(Vector3 feet, float tolerance = 0.08f)
        {
            m_Camera.SetPitch(0f);
            yield return WalkTo(feet, tolerance, 12f);
            Check(Vector3.ProjectOnPlane(feet - m_Motor.FeetPosition, m_Motor.Up).magnitude < tolerance + 0.12f,
                $"walked to {feet} (at {m_Motor.FeetPosition})");
        }

        protected IEnumerator SeeExit()
        {
            yield return Go(new Vector3(-4f, 4f, -1.6f));
            if (Passed == false) yield break;
            yield return Go(new Vector3(-5.64f, 4f, -5.14f), 0.04f);
            if (Passed == false) yield break;
            yield return Wait(0.2f);
            var gaze = FindAnyObjectByType<SocketGazeDiscovery>();
            for (int attempt = 0; attempt < 3 && !m_Graph.Graph.Socket("Socket_X_r").IsDiscovered; attempt++)
            {
                Vector3? point = C3CAutoplay.BestGazePoint(gaze, m_Graph.FrameOf("Socket_X_r"), m_Camera.transform.position, "Socket_X_r");
                if (!Check(point.HasValue, $"X_r has a real window sightline from {m_Camera.transform.position}")) yield break;
                // This window patch is narrower than Aim's 0.5-degree yaw tolerance. Keep correcting through dwell.
                float end = Time.time + 2f;
                while (!m_Graph.Graph.Socket("Socket_X_r").IsDiscovered && Time.time < end)
                {
                    Vector3 to = point.Value - m_Camera.transform.position;
                    Vector3 flat = Vector3.ProjectOnPlane(to, m_Motor.Up);
                    TurnToward(flat);
                    m_Camera.SetPitch(-Mathf.Atan2(Vector3.Dot(to, m_Motor.Up), flat.magnitude) * Mathf.Rad2Deg);
                    yield return null;
                }
            }
            m_Camera.SetPitch(0f);
            Check(m_Graph.Graph.Socket("Socket_X_r").IsDiscovered, "X_r discovered by gaze through glass");
        }

        protected IEnumerator SendLoop(string source, string target, Vector3 expectedArrival, Vector3 settled)
        {
            if (!Check(Box != null, "level has its box")) yield break;
            int before = Box.Traversal.TraversalCount, events = 0;
            Vector3 arrival = Vector3.zero;
            bool disarmed = false;
            void Observe(MovableBody body, string from, string to)
            {
                if (body != Box) return;
                events++;
                arrival = body.transform.position;
                disarmed = from == source && to == target && !body.Traversal.IsArmed(target);
            }
            ObjectPushRobot.Outcome outcome = ObjectPushRobot.Outcome.TimedOut;
            ObjectTraversal.Traversed += Observe;
            try
            {
                yield return ObjectPushRobot.PushThrough(m_Motor, m_Camera, m_Graph, Box, source, 15f, o => outcome = o);
                if (!Check(outcome == ObjectPushRobot.Outcome.Traversed && events == 1 && disarmed,
                        $"one self-loop delivery {source}->{target} ({outcome}, rejection {Box.Traversal.LastRejection})")) yield break;
                if (!Check(Vector3.Distance(arrival, expectedArrival) < 0.04f && ObjectTraversal.Fits(m_Graph.FrameOf(target), arrival, Box.Size),
                        $"box arrival in exit opening: {arrival}, expected {expectedArrival}")) yield break;
                yield return Until(() => Box.IsGrounded, 5f);
                yield return Wait(0.4f);
                Check(Box.IsGrounded && Vector3.Distance(Box.transform.position, settled) < 0.05f
                    && Box.Traversal.TraversalCount == before + 1 && InRoom(Box.Room.RoomId),
                    $"box settled at {Box.transform.position}; player stayed in the source room");
            }
            finally { ObjectTraversal.Traversed -= Observe; m_Motor.ClearInput(); }
        }

        protected IEnumerator SidePush(Vector3 axis, Vector3 target)
        {
            yield return Go(ObjectPushRobot.PushStance(m_Motor, Box, axis), 0.04f);
            if (Passed == false) yield break;
            m_Camera.SetPitch(0f);
            float end = Time.time + 12f;
            try
            {
                while (Vector3.Dot(target - Box.transform.position, axis) > 0.065f && Time.time < end)
                {
                    float angle = TurnToward(axis);
                    m_Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                    yield return null;
                }
            }
            finally { m_Motor.ClearInput(); }
            Vector3 released = Box.transform.position;
            yield return Wait(0.4f);
            Check(Box.IsGrounded && Vector3.Distance(target, Box.transform.position) < 0.12f
                // Still sliding after release means it crossed the rim, unless it only settled onto the plate centre
                // (1-C1's copy of the hall releases at 2.57 and drifts 6 cm to 2.63, 3 cm from the centre).
                && (Vector3.Distance(released, Box.transform.position) <= 0.06f || Vector3.Distance(target, Box.transform.position) < 0.05f),
                $"side push crossed the thin tray rim and stopped at {Box.transform.position} (released at {released}, grounded {Box.IsGrounded})");
        }

        protected IEnumerator StablePower(params string[] sockets)
        {
            yield return Until(() => Plate.IsPressed && Box.IsGrounded && sockets.All(s => m_Graph.Graph.IsPowered(s)), 4f);
            float end = Time.time + 1f;
            while (Time.time < end)
            {
                if (!Plate.IsPressed || !Box.IsGrounded || sockets.Any(s => !m_Graph.Graph.IsPowered(s)))
                { Fail("box lost sustained plate power"); yield break; }
                yield return null;
            }
            Check(true, "box continuously powers the exit while the player is off the plate");
        }

        protected IEnumerator ExitThrough(string socket)
        {
            DoorFrame frame = m_Graph.FrameOf(socket);
            yield return Go(frame.Center - frame.Normal * 1.8f);
            if (Passed == false) yield break;
            int count = m_Traversal.TraversalCount;
            yield return WalkThrough(frame.Center + frame.Normal * 3f, count + 1, 10f);
            if (!Check(InRoom("Room_X") && m_Traversal.TraversalCount == count + 1, "player crossed the powered exit into X")) yield break;
            yield return CompleteOnGoal();
            if (Passed != false) Pass();
        }
    }

    public class LevelC2C1Autoplay : C2CAutoplay
    {
        public const string Id = "Level_C2_C1_Conveyor";
        public override string LevelId => Id;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            Step("1. Push Box_L east through the fixed L_E->L_W self-loop; player stays east");
            yield return SendLoop("Socket_L_E", "Socket_L_W", new Vector3(-5.49f, 0.5f, 0f), new Vector3(-5.49f, 0.5f, 0f));
            if (Passed == false) yield break;
            int delivered = Box.Traversal.TraversalCount;

            Step("2. Walk across the ridge south of the box, then side-push north onto Plate_L");
            yield return Go(new Vector3(2f, 0f, -2f));
            if (Passed == false) yield break;
            yield return Go(new Vector3(-4f, 0f, -2f));
            if (Passed == false) yield break;
            yield return Go(new Vector3(-5.49f, 0f, -1.1f), 0.04f);
            if (Passed == false) yield break;
            yield return SidePush(Vector3.forward, new Vector3(-5.49f, 0.52f, 2.6f));
            if (Passed == false) yield break;
            yield return Go(new Vector3(-4f, 0f, 1.4f));
            if (Passed == false) yield break;
            yield return StablePower("Socket_L_exit", "Socket_X_entry");
            if (Passed == false) yield break;
            if (!Check(Box.Traversal.IsArmed("Socket_L_W") && Box.Traversal.TraversalCount == delivered, "side push rearmed L_W without a second traversal")) yield break;

            Step("3. Cross the ridge, take the north exit, walk onto the real EXIT pad");
            yield return Go(new Vector3(1f, 0f, 1.4f));
            if (Passed == false) yield break;
            yield return Go(new Vector3(1f, 0f, 4.3f));
            if (Passed == false) yield break;
            yield return Go(new Vector3(3f, 0f, 4.3f));
            if (Passed == false) yield break;
            yield return ExitThrough("Socket_L_exit");
        }
    }

    public class LevelC2C2Autoplay : C2CAutoplay
    {
        public const string Id = "Level_C2_C2_DoubleBack";
        public override string LevelId => Id;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            Step("1. Discover X_r through the sealed rooms' windows; connect the low door to H_r2");
            yield return SeeExit();
            if (Passed == false) yield break;
            yield return Go(new Vector3(-4f, 4f, -1.6f));
            if (Passed == false) yield break;
            yield return Go(new Vector3(2f, 4f, -1f));
            if (Passed == false) yield break;
            yield return ConnectFromAim("Socket_H_r", "Socket_H_r2");
            if (Passed == false) yield break;

            Step("2. Push east along z=0; box arrives at the high west door and drops 3 m onto Plate_H");
            yield return SendLoop("Socket_H_r", "Socket_H_r2", new Vector3(-5.49f, 7.5f, 0f), new Vector3(-5.49f, 4.52f, 0f));
            if (Passed == false) yield break;
            int delivered = Box.Traversal.TraversalCount;
            yield return StablePower("Socket_X_r");
            if (Passed == false) yield break;
            if (!Check(Box.Traversal.IsArmed("Socket_H_r2"), "the gravity drop rearmed H_r2")) yield break;

            Step("3. Replace H_r's loop with X_r; the box stays on the powered plate");
            Vector3 resting = Box.transform.position;
            yield return ConnectFromAim("Socket_H_r", "Socket_X_r");
            if (Passed == false) yield break;
            yield return StablePower("Socket_X_r");
            if (Passed == false) yield break;
            if (!Check(m_Graph.IsMembraneSolid("Socket_H_r2") && m_Graph.Graph.PartnerOf("Socket_H_r2") == null
                    && Vector3.Distance(resting, Box.transform.position) <= 0.01f && Box.Traversal.TraversalCount == delivered,
                    "old high door sealed; reconnect left the box stationary in H")) yield break;
            Step("4. Take the low door to X, then EXIT");
            yield return ExitThrough("Socket_H_r");
        }
    }
}
