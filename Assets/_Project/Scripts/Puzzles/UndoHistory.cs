using System.Collections.Generic;
using NullSpace.Player;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>Per-level restore points, newest first on pop. Only committed actions enter the history.</summary>
    public sealed class UndoHistory
    {
        public const int Capacity = 32;
        readonly List<RestorePoint> m_Points = new List<RestorePoint>();
        public int Count => m_Points.Count;

        public void Push(RestorePoint point)
        {
            if (m_Points.Count == Capacity) m_Points.RemoveAt(0);
            m_Points.Add(point);
        }

        public bool TryPop(out RestorePoint point)
        {
            point = null;
            if (m_Points.Count == 0) return false;
            int last = m_Points.Count - 1;
            point = m_Points[last];
            m_Points.RemoveAt(last);
            return true;
        }

        public void Clear() => m_Points.Clear();

        /// <summary>The <see cref="RestorePoint.Kind"/> of the newest point (null when empty).</summary>
        public string PeekKind() => m_Points.Count > 0 ? m_Points[m_Points.Count - 1].Kind : null;

        public readonly struct ActionCounters
        {
            public readonly int Rotations, Connects, Folds, Cuts, Traversals;
            /// <summary>Ch5 (M4, user 2026-11-22): committed SCALEs and mirror turns are counted moves too.</summary>
            public readonly int Scales, MirrorTurns;
            public ActionCounters(int rotations, int connects, int folds, int cuts, int traversals, int scales = 0, int mirrorTurns = 0)
            {
                Rotations = rotations; Connects = connects; Folds = folds; Cuts = cuts; Traversals = traversals;
                Scales = scales; MirrorTurns = mirrorTurns;
            }
        }

        public sealed class RestorePoint
        {
            public string Kind;
            public RoomGraph.Snapshot Graph;
            public readonly Dictionary<RoomShell, RoomShell.Snapshot> Rooms = new Dictionary<RoomShell, RoomShell.Snapshot>();
            public readonly Dictionary<MovableBody, MovableBody.Snapshot> Bodies = new Dictionary<MovableBody, MovableBody.Snapshot>();
            public Vector3 PlayerPosition, GravityDown;
            public Quaternion PlayerRotation;
            public float Pitch;
            public ActionCounters Counters;
            /// <summary>Ch5 §3: every mirror's step (null in levels without mirrors).</summary>
            public Dictionary<string, float> MirrorYaws;
            /// <summary>Ch6 §1.4: melted ice + melting progress (null in levels without ice).</summary>
            public SteamMeltRules.State Steam;
            /// <summary>Ch6 P2 §6.5: every footprint trail, settled (null in levels without footprints).</summary>
            public Dictionary<string, FootprintRules.State> Footprints;
            /// <summary>Ch6 P2 §7.4: every shoji lantern's place (null = the level has no lanterns).</summary>
            public Dictionary<string, LampLocation> Lamps;
            public Dictionary<string, ItemLocation> Items; // Ch7 carry §4
            public Dictionary<string, int> Spots; // Ch7 stage machinery §3: follow-spot aims
            /// <summary>Ch6 P2 §8.0.7: every moving platform's offset and target (null = the level has no platforms).</summary>
            public Dictionary<string, PlatformSystem.Pose> Platforms;
            /// <summary>Ch6 P2 §8.6: the snow buckets (null = the level has no snow).</summary>
            public SnowRules.State Snow;
            /// <summary>Ch6 P2 §9.6: valves and inlets (null = the level has no pools).</summary>
            public WaterRules.State Water;

            // Reset as an undoable step (Issue: a mistaken Reset lost the run). Only a reset point fills these; an ordinary
            // action point leaves them null / false and Undo keeps today's behaviour for them.
            /// <summary>The point was captured on a Reset's black frame (whole level or one zone).</summary>
            public bool IsReset;
            /// <summary>Whole-level reset (puzzle time and the full-reset-only state below go back too).</summary>
            public bool FullReset;
            /// <summary>Puzzle time when the reset was applied (a whole reset zeroes it; Undo adds it back).</summary>
            public float ElapsedSeconds;
            /// <summary>Ch5 §2.3: permanent real figures (a reset makes them unreal; ordinary Undo keeps figures).</summary>
            public List<string> RealFigures;
            /// <summary>Ch5 night §4.8: time, lit stars, latches (a whole reset is Day / none / none).</summary>
            public WorldSnapshot Night;
            /// <summary>Ch7 §8: latched sources of a level that latches without a night (null = none / a night level).</summary>
            public List<string> Latched;
            /// <summary>Ch4: campus stars earned and rooms visited (a whole reset clears both).</summary>
            public List<string> SchoolStars, VisitedRooms;
            public bool? SchoolBellRung;

            public static RestorePoint Capture(string kind, RoomGraphManager graph, PlayerMotor player,
                PlayerCamera camera, ActionCounters counters)
            {
                var point = new RestorePoint
                {
                    Kind = kind, Graph = graph.Graph.TakeSnapshot(), Counters = counters,
                    PlayerPosition = player.transform.position, PlayerRotation = player.transform.rotation,
                    GravityDown = player.GetComponent<PlayerGravity>().Down,
                    Pitch = camera != null ? camera.Pitch : 0f
                };
                foreach (RoomShell room in graph.Rooms)
                    if (room != null) point.Rooms.Add(room, room.TakeSnapshot());
                foreach (MovableBody body in MovableBody.All)
                    if (body != null) point.Bodies.Add(body, body.TakeSnapshot());
                point.MirrorYaws = MirrorSystem.Find()?.CaptureYaws();
                point.Steam = SteamSystem.Find()?.CaptureState();
                point.Footprints = FootprintSystem.Find()?.CaptureState();
                point.Lamps = ShojiSystem.Find()?.CaptureState();
                point.Items = CarrySystem.Find()?.CaptureState();
                if (FollowSpot.All.Count > 0) point.Spots = FollowSpot.CaptureAll();
                point.Platforms = PlatformSystem.Find()?.CaptureState();
                point.Snow = SnowSystem.Find()?.CaptureState();
                point.Water = WaterSystem.Find()?.CaptureState();
                return point;
            }

            /// <summary>
            /// A Reset's restore point: everything <see cref="Capture"/> keeps plus the state a reset changes that an
            /// ordinary action never does (figures, night, puzzle time; for a whole reset campus stars and visited rooms).
            /// </summary>
            public static RestorePoint CaptureReset(bool fullReset, float elapsedSeconds, RoomGraphManager graph,
                PlayerMotor player, PlayerCamera camera, ActionCounters counters)
            {
                RestorePoint point = Capture(fullReset ? "reset" : "resetZone", graph, player, camera, counters);
                point.IsReset = true;
                point.FullReset = fullReset;
                point.ElapsedSeconds = elapsedSeconds;
                point.RealFigures = AnamorphSystem.Find()?.CaptureRealFigures();
                if (NightDirector.Active != null)
                {
                    point.Night = new WorldSnapshot();
                    NightDirector.Active.Record(point.Night);
                }
                else if (graph.Latch != null)
                    point.Latched = graph.Latch.Sorted(); // Ch7 §8: latches without a night
                if (fullReset)
                {
                    point.SchoolBellRung = Object.FindAnyObjectByType<SchoolDismissalBell>()?.HasRung;
                    point.SchoolStars = Object.FindAnyObjectByType<SchoolCampusStarsDirector>()?.CaptureEarned();
                    point.VisitedRooms = Object.FindAnyObjectByType<RoomVisitLog>()?.Export();
                }
                return point;
            }
        }
    }
}
