using System.Collections;
using System.Linq;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    // Chapter 1 + 2 merge (Ch1_Redo_Proposal §1.2, 2026-12-02): main routes of the four merged levels. Each one
    // chains the robots of its source levels; the source geometry is kept, so their waypoints carry over (shifted
    // where a part moved). Solver sidecars: Tools/LevelSolver/levels/Level_C1M_*.solver.json.

    /// <summary>1-05 PARCEL = 2-T3's H / K / X + storeroom S, which lies on its side (impossible space #3, 2026-12-04), one box.</summary>
    public class LevelC1M05Autoplay : C2TAutoplay
    {
        public const string Id = "Level_C1M_05_Parcel";
        public override string LevelId => Id;

        /// <summary>
        /// Axis push without C2T's sideways-drift check: out of the sideways store the box drifts a few cm across its push
        /// line in H, so the legs here only check the distance along the axis and the last one squares it on H's axis.
        /// </summary>
        IEnumerator LoosePush(Vector3 axis, Vector3 center)
        {
            if (Passed == false) yield break;
            yield return Go(ObjectPushRobot.PushStance(m_Motor, Box, axis));
            if (Passed == false) yield break;
            float end = Time.time + 12f;
            try
            {
                while (Vector3.Dot(center - Box.transform.position, axis) > 0.065f && Time.time < end)
                {
                    float angle = TurnToward(axis);
                    m_Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                    yield return null;
                }
            }
            finally { m_Motor.ClearInput(); }
            yield return Wait(0.4f);
            Check(Box.IsGrounded && Mathf.Abs(Vector3.Dot(center - Box.transform.position, axis)) < 0.15f,
                $"push along {axis} to {center}; actual {Box.transform.position}");
        }

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            Step("1. H -> S: S lies on its side (its floor is the glass H's south window looks at); the box is on that floor");
            yield return Cross("Socket_H_store", "Room_S");
            if (Passed == false || !Check(Vector3.Dot(m_Motor.Up, Vector3.back) > 0.99f, $"in S 'up' is world -Z (up {m_Motor.Up})")) yield break;
            Step("2. Get behind the box and push it out of S's door: it comes out of H's south door upright; follow");
            yield return C2AAutoplay.ApproachBox(m_Motor, m_Camera, Box, Vector3.right, (ok, why) => { if (!ok) Check(false, why); });
            yield return Send("Socket_S_store", "Room_H");
            if (Passed == false) yield break;
            yield return Until(() => Box.IsGrounded, 3f);
            if (!Check(Box.IsGrounded && Mathf.Abs(Box.transform.position.y - 0.5f) < 0.05f, $"box upright on H's floor ({Box.transform.position})")) yield break;
            yield return Cross("Socket_S_store", "Room_H");
            if (Passed == false) yield break;
            // It lands where it left S's door, half a metre west of H's axis: up the middle, then square it on H's axis
            // (K's plate needs it there).
            yield return LoosePush(Vector3.forward, new Vector3(Box.transform.position.x, 0.5f, 1.5f));
            for (int i = 0; i < 3 && Passed != false && Mathf.Abs(Box.transform.position.x) > 0.06f; i++)
                yield return LoosePush(Box.transform.position.x < 0f ? Vector3.right : Vector3.left,
                    new Vector3(0f, 0.5f, Box.transform.position.z));
            if (Passed == false || !Check(Mathf.Abs(Box.transform.position.x) < 0.08f && Mathf.Abs(Box.transform.position.z - 1.5f) < 0.3f,
                    $"box on H's axis north of the middle ({Box.transform.position})")) yield break;
            Step("3. Discover K_r and X_r through H's windows; connect H_r -> K_r");
            yield return See(new Vector3(-3.64f, 0f, -1.64f), "Socket_K_r");
            yield return See(new Vector3(-3.14f, 0f, -3.64f), "Socket_X_r");
            yield return Go(new Vector3(2f, 0f, 2f));
            if (Passed == false) yield break;
            yield return ConnectFromAim("Socket_H_r", "Socket_K_r");
            if (Passed == false) yield break;
            Step("4. Send the box north into K, follow, push it onto Plate_K");
            yield return Go(new Vector3(2f, 0f, 0f));
            yield return Go(new Vector3(0f, 0f, 0f));
            yield return Send("Socket_H_r", "Room_K");
            if (Passed == false) yield break;
            int nudges = Box.NudgeCount;
            yield return Cross("Socket_H_r", "Room_K");
            if (Passed == false || !Check(Box.NudgeCount == nudges + 1, "follow nudged box out of K_r")) yield break;
            yield return PushTo(Vector3.back, new Vector3(-12f, 0.5f, 0.5f));
            if (Passed == false || !BoxOnPlate(new Vector3(-12f, 0.5f, 0.5f))) yield break;
            yield return Go(new Vector3(-10f, 0f, 2f));
            yield return SustainedPower("Socket_X_r");
            if (Passed == false) yield break;
            Step("5. Back to H; replace H-K with H-X, the box stays in K powering X_r");
            Vector3 boxPose = Box.transform.position;
            yield return Cross("Socket_K_r", "Room_H");
            yield return Go(new Vector3(0f, 0f, 2f));
            if (Passed == false) yield break;
            yield return ConnectFromAim("Socket_H_r", "Socket_X_r");
            if (Passed == false) yield break;
            if (!Check(m_Graph.Graph.PartnerOf("Socket_K_r") == null && Box.Room.RoomId == "Room_K"
                    && Vector3.Distance(boxPose, Box.transform.position) < 0.02f, "replacement leaves box in sealed K")) yield break;
            yield return SustainedPower("Socket_X_r");
            yield return Go(new Vector3(0f, 0f, 2f));
            yield return Cross("Socket_H_r", "Room_X");
            if (Passed == false) yield break;
            yield return CompleteOnGoal();
            if (Passed != false) Pass();
        }
    }

    /// <summary>
    /// Wing A2 BOX ONLY (Ch1_Wing_Impossible_Beats_v0.1 §1, #2 box version): a 1-09 stairwell whose BOX ONLY door at the
    /// bottom opens back in at the top: a lift for the box alone. The player reaches the top by the PLAYER ONLY way through
    /// maintenance room M, then takes the box out of the top door to the plate room P, which powers the exit to X.
    /// </summary>
    public class LevelC1MA2Autoplay : C2AAutoplay
    {
        public const string Id = "Level_C1M_A2_BoxOnly";
        public override string LevelId => Id;
        /// <summary>Top of the stairwell (4F ledge) and the plate (P's tray centre), world.</summary>
        public const float TopY = 4.5f;
        public static readonly Vector3 PlateCenter = new Vector3(-16.5f, 0f, 2f);

        IEnumerator SendThrough(MovableBody box, string socket, string room)
        {
            int before = box.Traversal.TraversalCount;
            yield return ApproachBox(m_Motor, m_Camera, box, m_Graph.FrameOf(socket).Normal, (ok, why) => Check(ok, why));
            if (Passed == false) yield break;
            ObjectPushRobot.Outcome outcome = ObjectPushRobot.Outcome.TimedOut;
            yield return ObjectPushRobot.PushThrough(m_Motor, m_Camera, m_Graph, box, socket, 15f, o => outcome = o);
            if (!Check(outcome == ObjectPushRobot.Outcome.Traversed && box.Room.RoomId == room && box.Traversal.TraversalCount == before + 1,
                    $"{box.Id} through {socket} into {room} ({outcome}, {box.Traversal.LastRejection})")) yield break;
            yield return Until(() => box.IsGrounded && !box.IsBeingPushed, 5f);
            yield return Wait(0.3f);
        }

        /// <summary>Like <see cref="C2AAutoplay.Cross"/>, for M_up: it arrives on the 4F ledge, not on the room's floor.</summary>
        IEnumerator CrossToTheTop()
        {
            var frame = m_Graph.FrameOf("Socket_M_up");
            yield return Move(frame.Center - frame.Normal * 1.8f);
            if (Passed == false) yield break;
            int before = m_Traversal.TraversalCount;
            float end = Time.time + 10f;
            try
            {
                while (m_Traversal.TraversalCount == before && Time.time < end)
                {
                    float angle = TurnToward(frame.Normal);
                    m_Motor.MoveInput = !m_Traversal.IsTransitioning && Mathf.Abs(angle) < 5f ? Vector2.up : Vector2.zero;
                    yield return null;
                }
                float more = Time.time + 0.5f;
                while (Time.time < more) { m_Motor.MoveInput = Vector2.up; yield return null; }
            }
            finally { m_Motor.ClearInput(); }
            yield return Until(() => !m_Traversal.IsTransitioning && InRoom("Room_S") && m_Motor.IsGrounded, 4f);
            Check(m_Traversal.TraversalCount == before + 1 && InRoom("Room_S") && m_Motor.FeetPosition.y > TopY - 0.2f,
                $"M_up opens on the 4F ledge; feet={m_Motor.FeetPosition}");
        }

        /// <summary>Walks into the box along <paramref name="axis"/> for <paramref name="seconds"/> (an over-eager player).</summary>
        IEnumerator HoldPush(Vector3 axis, float seconds)
        {
            float end = Time.time + seconds;
            try
            {
                while (Time.time < end)
                {
                    float angle = TurnToward(axis);
                    m_Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                    yield return null;
                }
            }
            finally { m_Motor.ClearInput(); }
            yield return Wait(0.4f);
        }

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            MovableBody box = Box("Box_A");
            Step("1. 1F: push Box_A east into BOX ONLY; it comes back in at the top (4F), out of reach");
            yield return SendThrough(box, "Socket_S_box", "Room_S");
            if (Passed == false) yield break;
            if (!Check(box.transform.position.y > TopY + 0.4f && box.transform.position.x < -9f && m_Motor.FeetPosition.y < 0.3f,
                    $"the box rode the loop to the top, the player stayed on 1F; box={box.transform.position}")) yield break;
            Step("2. PLAYER ONLY: through maintenance room M, whose far door also opens at the top");
            yield return Cross("Socket_S_walk", "Room_M");
            if (Passed == false) yield break;
            yield return CrossToTheTop();
            if (Passed == false) yield break;
            Step("3. 4F: box north, then west through the top door into P, onto the plate; P_exit powers");
            Vector3 b = box.transform.position;
            yield return Push(box, Vector3.forward, new Vector3(b.x, b.y, 2f));
            if (Passed == false) yield break;
            // Playtest v2 #3a: over-pushing north used to park the box in the 4F north-west corner for good.
            yield return HoldPush(Vector3.forward, 1.5f);
            if (!Check(box.transform.position.z < 2.65f, $"Curb_4F stops the box in line with the top door; box={box.transform.position}")) yield break;
            yield return SendThrough(box, "Socket_S_p", "Room_P");
            if (Passed == false) yield break;
            yield return Cross("Socket_S_p", "Room_P");
            if (Passed == false) yield break;
            b = box.transform.position;
            if (b.x > PlateCenter.x + 0.3f) // following it through the door may already have pushed it onto the plate
                yield return Push(box, Vector3.left, new Vector3(PlateCenter.x, b.y, b.z));
            if (Passed == false) yield break;
            // Playtest v2 #3b: keeping on pushing used to shove it past the plate against the dead exit door.
            yield return HoldPush(Vector3.left, 1.5f);
            if (!Check(box.transform.position.x > PlateCenter.x - 0.85f, $"Curb_P keeps the box on the plate; box={box.transform.position}")) yield break;
            yield return Power("Plate_P", "Socket_P_exit", "Socket_X_entry");
            if (Passed == false) yield break;
            Step("4. Round the box to the powered exit and onto EXIT");
            yield return Move(new Vector3(m_Motor.FeetPosition.x, 0f, 0.2f));
            if (Passed == false) yield break;
            yield return Cross("Socket_P_exit", "Room_X");
            if (Passed == false) yield break;
            yield return CompleteOnGoal();
            if (Passed != false) Pass();
        }
    }

    /// <summary>Wing B1 DUMP = 2-B1 opened by 2-T2's chute: Box_01 drops from U into E onto Plate_E, which powers E_01.</summary>
    public class LevelC1MB1Autoplay : C2BAutoplay
    {
        public const string Id = "Level_C1M_B1_Dump";
        public override string LevelId => Id;
        /// <summary>Plate_U's tray centre (world): U origin (13, 8, -8.5), tray (0.6, 0, 2.4), in front of U's north window.</summary>
        public static readonly Vector3 PlateU = new Vector3(13.6f, 8f, -6.1f);
        /// <summary>The window's span along world x (U's north wall); the chute's flight must cross it.</summary>
        public const float WindowMinX = 10.4f, WindowMaxX = 16.75f;
        MovableBody Chute => MovableBody.All.Single(b => b.Id == "Box_01");
        PressurePlate PlateE => FindObjectsByType<PressurePlate>(FindObjectsSortMode.None).Single(p => p.Id == "Plate_E");

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            // Wing B beat (Ch1_Wing_Impossible_Beats_v0.1 §2, #14; playtest v2 #2): the box waits on U's closed floor hatch.
            // Standing on Plate_U, in front of U's north window, opens it: the box drops into the sideways chute C behind
            // the glass and falls the chute's length (west), level, in front of the player; C's floor (its west end) drops
            // it on into E, onto Plate_E.
            Step("1. U: stand on Plate_U at the window; the hatch under the box opens and the box flies past the glass");
            MovableBody box = Chute;
            yield return Move(PlateU);
            if (Passed == false) yield break;
            TurnToward(Vector3.forward);
            float minY = float.MaxValue, maxY = float.MinValue, end = Time.time + 8f;
            bool crossedWindow = false, seen = false;
            while (Time.time < end && box.Room.RoomId != "Room_E")
            {
                TurnToward(Vector3.forward);
                if (box.Room.RoomId == "Room_C")
                {
                    Vector3 p = box.transform.position;
                    minY = Mathf.Min(minY, p.y);
                    maxY = Mathf.Max(maxY, p.y);
                    crossedWindow |= p.x > WindowMinX && p.x < WindowMaxX;
                    Vector3 v = m_Camera.GetComponent<Camera>().WorldToViewportPoint(p);
                    seen |= v.z > 0f && v.x > 0.05f && v.x < 0.95f && v.y > 0.05f && v.y < 0.95f;
                }
                yield return null;
            }
            if (!Check(box.Room.RoomId == "Room_E" && crossedWindow && maxY - minY < 0.3f && seen,
                    $"the box fell level through the chute past the window, in view; dy={maxY - minY:F2}, seen={seen}, room={box.Room.RoomId}")) yield break;
            yield return Until(() => box.IsGrounded && PlateE.IsPressed, 5f);
            if (!Check(PlateE.IsPressed && InRoom("Room_U"), $"box landed on Plate_E in E; box={box.transform.position}")) yield break;
            yield return Until(() => m_Graph.Graph.IsPowered("Socket_E_01") && m_Graph.Graph.IsPowered("Socket_R_01"), 2f);
            if (!Check(m_Graph.Graph.IsPowered("Socket_E_01"), "Plate_E powers E_01 <-> R_01")) yield break;
            Step("2. Down to E by the stairs door (U_return -> E_up), round the box");
            yield return Cross("Socket_U_return", "Room_E");
            if (Passed == false) yield break;
            yield return Move(new Vector3(6.5f, 0f, -8.9f));
            if (Passed == false) yield break;
            yield return Move(new Vector3(10f, 0f, -8.9f));
            if (Passed == false) yield break;
            yield return Main(false);
        }
    }

    /// <summary>Wing C1 CONVEYOR = 2-C1's fixed self-loop hall L (20 m south) feeding 2-C2's red self-loop hub H.</summary>
    public class LevelC1MC1Autoplay : C2CAutoplay
    {
        public const string Id = "Level_C1M_C1_Conveyor";
        public override string LevelId => Id;
        static readonly Vector3 L = new Vector3(0f, 0f, -20f);

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            ActiveBox = "Box_L";
            ActivePlate = "Plate_L";
            Step("1. Push Box_L east through the fixed L_E->L_W self-loop; player stays east");
            yield return SendLoop("Socket_L_E", "Socket_L_W", L + new Vector3(-5.49f, 0.5f, 0f), L + new Vector3(-5.49f, 0.5f, 0f));
            if (Passed == false) yield break;
            Step("2. Walk across the ridge south of the box, then side-push north onto Plate_L");
            yield return Go(L + new Vector3(2f, 0f, -2f));
            if (Passed == false) yield break;
            yield return Go(L + new Vector3(-4f, 0f, -2f));
            if (Passed == false) yield break;
            yield return Go(L + new Vector3(-5.49f, 0f, -1.1f), 0.04f);
            if (Passed == false) yield break;
            yield return SidePush(Vector3.forward, L + new Vector3(-5.49f, 0.52f, 2.6f));
            if (Passed == false) yield break;
            yield return Go(L + new Vector3(-4f, 0f, 1.4f));
            if (Passed == false) yield break;
            yield return StablePower("Socket_L_exit", "Socket_H_in");
            if (Passed == false) yield break;
            Step("3. Cross the ridge, take the powered north exit up into H");
            yield return Go(L + new Vector3(1f, 0f, 1.4f));
            if (Passed == false) yield break;
            yield return Go(L + new Vector3(1f, 0f, 4.3f));
            if (Passed == false) yield break;
            yield return Go(L + new Vector3(3f, 0f, 4.3f));
            if (Passed == false) yield break;
            DoorFrame exit = m_Graph.FrameOf("Socket_L_exit");
            int count = m_Traversal.TraversalCount;
            yield return WalkThrough(exit.Center + exit.Normal * 3f, count + 1, 10f);
            yield return Until(() => !m_Traversal.IsTransitioning && m_Motor.IsGrounded, 4f);
            if (!Check(InRoom("Room_H") && m_Traversal.TraversalCount == count + 1, "L_exit -> H_in")) yield break;
            yield return Go(new Vector3(-3f, 4f, -3.5f));
            if (Passed == false) yield break;

            ActiveBox = "Box_H";
            ActivePlate = "Plate_H";
            Step("4. H: discover X_r; connect the low door to H_r2");
            yield return SeeExit();
            if (Passed == false) yield break;
            yield return Go(new Vector3(-4f, 4f, -1.6f));
            if (Passed == false) yield break;
            yield return Go(new Vector3(2f, 4f, -1f));
            if (Passed == false) yield break;
            yield return ConnectFromAim("Socket_H_r", "Socket_H_r2");
            if (Passed == false) yield break;
            Step("5. Push east; the box comes out of the high west door onto Plate_H");
            yield return SendLoop("Socket_H_r", "Socket_H_r2", new Vector3(-5.49f, 7.5f, 0f), new Vector3(-5.49f, 4.52f, 0f));
            if (Passed == false) yield break;
            yield return StablePower("Socket_X_r");
            if (Passed == false) yield break;
            Step("6. Replace H_r's loop with X_r; take the same low door out");
            yield return ConnectFromAim("Socket_H_r", "Socket_X_r");
            if (Passed == false) yield break;
            yield return StablePower("Socket_X_r");
            if (Passed == false) yield break;
            yield return ExitThrough("Socket_H_r");
        }
    }
}
