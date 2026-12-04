using System.Collections;
using System.Linq;
using NullSpace.Core;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Chapter 6 side quests (concept v0.2 §3.4; layouts in Tools/LevelSolver/gen_c6_snowinn.py): one robot per side
    /// zone, started on the zone's checkpoint (just inside its entrance) after the act switch to its act. Each ends on
    /// the egg (<see cref="SideQuestDirector"/>). Not part of -autoplay's main line.
    /// </summary>
    public partial class LevelC6SnowInnAutoplay
    {
        /// <summary>Side zone to play instead of the main line (A1S, A2S7, A2S4, A3S1, A3S6); null = main line.</summary>
        public string Side { get; set; }

        public static readonly string[] SideZones = { "A1S", "A2S7", "A2S4", "A3S1", "A3S6" };

        IEnumerator RunSide()
        {
            ZoneLayout zone = m_Graph.Layout.zones.FirstOrDefault(z => z.id == Side);
            if (!Check(zone != null && zone.checkpoints.Count > 0, $"side zone {Side} with a checkpoint")) yield break;
            CheckpointLayout cp = zone.checkpoints[0];
            int act = m_Graph.Layout.acts.FindIndex(a => a.id == cp.act);
            if (act > 0)
            {
                yield return SwitchTo(act);
                if (Passed == false) yield break;
            }
            m_Puzzle.PlaceAtCheckpoint(cp);
            yield return Until(() => m_Motor.IsGrounded, 2f);
            yield return Wait(0.4f);
            if (!Check(m_Graph.ZoneOfRoom(PlayerRoomId) == Side, $"in side zone {Side} (room {PlayerRoomId})")) yield break;
            Step("== side " + Side);
            switch (Side)
            {
                case "A3S6": yield return SideBellB(); break;
                default: Fail("no robot for side zone " + Side); yield break;
            }
            if (Passed == false) yield break;
            SideQuestLayout quest = m_Graph.Layout.sideQuests.FirstOrDefault(q => q.zone == Side);
            if (!Check(quest != null, $"side quest of zone {Side}")) yield break;
            yield return Until(() => GameProgress.Current.HasEgg(quest.id), 4f);
            Check(GameProgress.Current.HasEgg(quest.id), $"egg {quest.id} found (feet {m_Motor.FeetPosition}, room {PlayerRoomId})");
        }

        // ------------------------------------------------------------------------------------------- 石灯之铃（下）

        /// <summary>Walks into the start circle and rings the bell of <paramref name="trail"/>.</summary>
        IEnumerator Ring(string room, string trail, Vector3 standLocal)
        {
            FootprintSystem fp = FootprintSystem.Find();
            yield return Nav(W(room, standLocal.x, 0f, standLocal.z), 0.2f);
            if (Passed == false) yield break;
            yield return Use(fp.BellOf(trail).BellPart.position, "bell " + trail);
            if (Passed == false) yield break;
            yield return Until(() => fp.Phase(trail) == FootprintPhase.Held || fp.Phase(trail) == FootprintPhase.Broken, 20f);
            Check(fp.Phase(trail) == FootprintPhase.Held, $"{trail}: the ghost holds the plate ({fp.Phase(trail)})");
        }

        /// <summary>Walks a recorded route (room-local x / z waypoints, Nav between them) ending on the trail's plate.</summary>
        IEnumerator Record(string room, string trail, params Vector2[] route)
        {
            FootprintSystem fp = FootprintSystem.Find();
            foreach (Vector2 p in route)
            {
                yield return WalkTo(W(room, p.x, 0f, p.y), 0.25f, 10f);
                if (fp.Phase(trail) == FootprintPhase.Broken) break;
            }
            yield return Until(() => fp.Phase(trail) != FootprintPhase.Recording, 1f);
            Check(fp.Phase(trail) == FootprintPhase.Recorded, $"{trail} recorded ({fp.Phase(trail)}, last break {fp.Rules(trail).LastBreak})");
        }

        /// <summary>
        /// A3S6 「石灯之铃（下）」: ① the front yard (ice between lantern and plate: the straight line breaks, the walk round
        /// records); ② the back yard (two lanterns, two plates, the gates in series).
        /// </summary>
        IEnumerator SideBellB()
        {
            FootprintSystem fp = FootprintSystem.Find();
            const string front = "Room_BFRONT", t1 = "FP_BFRONT_1";

            Step("① front yard: straight at the plate across the ice — the trail breaks at the ice");
            yield return Nav(W(front, -4.0f, 0f, -4.6f), 0.2f);   // in the start circle
            if (Passed == false) yield break;
            yield return WalkTo(W(front, 0f, 0f, 0f), 0.4f, 6f, () => m_Motor.OnIce);
            yield return IceStop();
            if (!Check(fp.Phase(t1) == FootprintPhase.Broken && fp.Rules(t1).LastBreak == FootprintBreak.LeftSnow,
                    $"trail broken on the ice ({fp.Phase(t1)}, {fp.Rules(t1).LastBreak})")) yield break;
            yield return IceWalk(W(front, -3.0f, 0f, -4.6f), 0.3f);

            Step("① round the ice: south, then up the east side onto the plate");
            yield return Nav(W(front, -4.0f, 0f, -4.6f), 0.2f);
            if (Passed == false) yield break;
            yield return Record(front, t1, new Vector2(-2.5f, -4.8f), new Vector2(4.6f, -4.8f), new Vector2(5f, 4f));
            if (Passed == false) yield break;

            Step("① back to the lantern, ring: the ghost holds the plate, the far gate opens");
            yield return Nav(W(front, 5f, 0f, -4.6f), 0.3f);
            if (Passed == false) yield break;
            yield return Ring(front, t1, new Vector3(-4.0f, 0f, -4.6f));
            if (Passed == false) yield break;
            yield return WaitForPower("Socket_BFRONT_02", true);
            if (Passed == false) yield break;
            yield return Nav(W(front, -5.5f, 0f, 3.5f), 0.25f);
            if (Passed == false) yield break;
            yield return Cross("Socket_BFRONT_02", "Room_BYARD");
            if (Passed == false) yield break;

            Step("② back yard: record and ring the west lantern, then the east one");
            const string yard = "Room_BYARD";
            yield return Nav(W(yard, -5.0f, 0f, -4.5f), 0.2f);
            if (Passed == false) yield break;
            yield return Record(yard, "FP_BYARD_1", new Vector2(-5f, 2.5f));
            if (Passed == false) yield break;
            yield return Ring(yard, "FP_BYARD_1", new Vector3(-5.0f, 0f, -4.5f));
            if (Passed == false) yield break;
            yield return Nav(W(yard, 5.0f, 0f, -4.5f), 0.2f);
            if (Passed == false) yield break;
            yield return Record(yard, "FP_BYARD_2", new Vector2(5f, 2.5f));
            if (Passed == false) yield break;
            yield return Ring(yard, "FP_BYARD_2", new Vector3(5.0f, 0f, -4.5f));
            if (Passed == false) yield break;

            Step("② through both gates to the hut");
            yield return WaitForPower("Socket_BYARD_02", true);
            if (Passed == false) yield break;
            yield return Door("Socket_BYARD_02", "Room_BVEST");
            if (Passed == false) yield break;
            yield return Door("Socket_BVEST_02", "Room_BHUT");
            if (Passed == false) yield break;
            yield return WalkTo(W("Room_BHUT", 0f, 0f, 0f), 0.3f, 6f);
        }
    }
}
