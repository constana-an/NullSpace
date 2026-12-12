using System.Collections;
using System.Collections.Generic;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Autoplay base for big furnished levels (chapter 4's school, chapter 5's monument): <see cref="Nav"/> walks around
    /// the real colliders (a grid search) instead of straight lines, and <see cref="Door"/> walks to a door and through.
    /// Moved out of <see cref="LevelC4SchoolAutoplay"/> unchanged (2026-11-24).
    /// </summary>
    public abstract class NavAutoplay : C3FAutoplay
    {
        /// <summary>Walks (around furniture) to the front of a connected door and through it.</summary>
        protected IEnumerator Door(string source, string room)
        {
            DoorFrame frame = m_Graph.FrameOf(source);
            if (frame.Class == DoorClass.LowWall)
            {
                Vector3 approach = frame.Center - frame.Normal * 1.5f;
                approach += m_Motor.Up * Vector3.Dot(frame.FloorPoint - approach, m_Motor.Up);
                yield return Nav(approach);
                if (Passed == false) yield break;
            }
            yield return Cross(source, room);
        }

        // ------------------------------------------------------------------------------------------- navigation

        const float Cell = 0.2f;
        /// <summary>
        /// When above 0, a cell also needs floor this far out along both grid axes (bridges of light or shadow with a
        /// pit beside them: the capsule's whole footprint stays over the floor, not just its centre).
        /// </summary>
        protected float NavFloorMargin { get; set; }
        static readonly Collider[] s_Hits = new Collider[16];

        /// <summary>
        /// Walks to <paramref name="feet"/> around furniture: A* over a 0.2 m grid in the plane across the player's up,
        /// a cell being free when the player's capsule fits there (real colliders, boxes included) and there is floor
        /// under it. Stays on the level the player stands on.
        /// </summary>
        protected IEnumerator Nav(Vector3 feet, float tolerance = 0.12f)
        {
            m_Camera.SetPitch(0f);
            double started = Time.realtimeSinceStartupAsDouble;
            List<Vector3> path = PlanPath(feet, out string problem);
            double elapsedMs = (Time.realtimeSinceStartupAsDouble - started) * 1000;
            if (elapsedMs >= 5 || PlayerRoomId == "Room_E3")
                Debug.Log($"[AutoplayTiming] path room={PlayerRoomId} ms={elapsedMs:F2} frame={Time.frameCount}");
            if (!Check(path != null, $"path from {m_Motor.FeetPosition} ({PlayerRoomId}) to {feet}: {problem}")) yield break;
            for (int i = 0; i < path.Count; i++)
            {
                bool last = i == path.Count - 1;
                float leg = Vector3.ProjectOnPlane(path[i] - m_Motor.FeetPosition, m_Motor.Up).magnitude;
                yield return WalkTo(path[i], last ? tolerance : 0.18f, Mathf.Max(10f, leg / 3f));   // 4 m/s walking
            }
            Vector3 miss = Vector3.ProjectOnPlane(path[path.Count - 1] - m_Motor.FeetPosition, m_Motor.Up);
            Check(miss.magnitude < tolerance + 0.2f, $"walked to {feet} (at {m_Motor.FeetPosition}, room {PlayerRoomId})");
        }

        List<Vector3> PlanPath(Vector3 target, out string problem)
        {
            problem = null;
            Vector3 up = m_Motor.Up, origin = m_Motor.FeetPosition;
            Vector3 a = Mathf.Abs(up.x) > 0.5f ? Vector3.forward : Vector3.right;
            Vector3 b = Vector3.Cross(up, a).normalized;
            var capsule = m_Motor.GetComponent<CapsuleCollider>();
            float r = capsule.radius, h = capsule.height;
            var free = new Dictionary<(int, int), bool>();
            Vector3 P((int i, int j) c) => origin + a * (c.Item1 * Cell) + b * (c.Item2 * Cell);
            Vector3[] offsets = { a, -a, b, -b };
            bool Free((int, int) c)
            {
                if (free.TryGetValue(c, out bool f)) return f;
                Vector3 p = P(c);
                f = Physics.Raycast(p + up * 0.45f, -up, 1.0f, ~0, QueryTriggerInteraction.Ignore);
                if (f && NavFloorMargin > 0f)
                    foreach (Vector3 o in offsets)
                        if (f) f = Physics.Raycast(p + o * NavFloorMargin + up * 0.45f, -up, 1.0f, ~0, QueryTriggerInteraction.Ignore);
                if (f)
                {
                    int n = Physics.OverlapCapsuleNonAlloc(p + up * (r + 0.34f), p + up * (h - r - 0.02f), r + 0.03f, s_Hits, ~0,
                        QueryTriggerInteraction.Ignore);
                    for (int k = 0; k < n && f; k++)
                        if (s_Hits[k] != capsule && !s_Hits[k].transform.IsChildOf(m_Motor.transform)) f = false;
                }
                free[c] = f;
                return f;
            }
            Vector3 d = target - origin;
            var goal = (Mathf.RoundToInt(Vector3.Dot(d, a) / Cell), Mathf.RoundToInt(Vector3.Dot(d, b) / Cell));
            if (!Free(goal))
            {
                // nearest free cell within 1 m of the requested point
                (int, int)? best = null;
                float bestD = float.MaxValue;
                for (int di = -5; di <= 5; di++)
                    for (int dj = -5; dj <= 5; dj++)
                    {
                        var c = (goal.Item1 + di, goal.Item2 + dj);
                        float dd = di * di + dj * dj;
                        if (dd < bestD && Free(c)) { best = c; bestD = dd; }
                    }
                if (best == null) { problem = "no free cell near the target"; return null; }
                goal = best.Value;
            }
            var start = (0, 0);
            var open = new SortedSet<(float f, int i, int j)>();
            var g = new Dictionary<(int, int), float> { [start] = 0f };
            var from = new Dictionary<(int, int), (int, int)>();
            float H((int, int) c) => Mathf.Sqrt((c.Item1 - goal.Item1) * (c.Item1 - goal.Item1) + (c.Item2 - goal.Item2) * (c.Item2 - goal.Item2));
            open.Add((H(start), 0, 0));
            int expanded = 0;
            bool found = false;
            while (open.Count > 0 && expanded++ < 60000)
            {
                var top = open.Min;
                open.Remove(top);
                var c = (top.i, top.j);
                if (c == goal) { found = true; break; }
                float gc = g[c];
                for (int di = -1; di <= 1; di++)
                    for (int dj = -1; dj <= 1; dj++)
                    {
                        if (di == 0 && dj == 0) continue;
                        var nb = (c.Item1 + di, c.Item2 + dj);
                        if (!Free(nb)) continue;
                        if (di != 0 && dj != 0 && (!Free((c.Item1 + di, c.Item2)) || !Free((c.Item1, c.Item2 + dj)))) continue;
                        float ng = gc + (di != 0 && dj != 0 ? 1.4142f : 1f);
                        if (g.TryGetValue(nb, out float old) && old <= ng) continue;
                        g[nb] = ng;
                        from[nb] = c;
                        open.Add((ng + H(nb), nb.Item1, nb.Item2));
                    }
            }
            if (!found) { problem = $"no route ({expanded} cells searched)"; return null; }
            var cells = new List<(int, int)> { goal };
            while (cells[cells.Count - 1] != start) cells.Add(from[cells[cells.Count - 1]]);
            cells.Reverse();
            // string-pull: keep a waypoint only where the straight line from the last kept one is not free
            bool Clear((int, int) p, (int, int) q)
            {
                int steps = Mathf.Max(Mathf.Abs(q.Item1 - p.Item1), Mathf.Abs(q.Item2 - p.Item2)) * 2;
                for (int s = 1; s < steps; s++)
                {
                    float t = s / (float)steps;
                    float x = Mathf.Lerp(p.Item1, q.Item1, t), y = Mathf.Lerp(p.Item2, q.Item2, t);
                    if (!Free((Mathf.FloorToInt(x), Mathf.FloorToInt(y))) || !Free((Mathf.CeilToInt(x), Mathf.CeilToInt(y)))
                        || !Free((Mathf.FloorToInt(x), Mathf.CeilToInt(y))) || !Free((Mathf.CeilToInt(x), Mathf.FloorToInt(y)))) return false;
                }
                return true;
            }
            var path = new List<Vector3>();
            int anchor = 0;
            for (int i = 2; i < cells.Count; i++)
                if (!Clear(cells[anchor], cells[i])) { path.Add(P(cells[i - 1])); anchor = i - 1; }
            // end on the requested point when its own cell was free, else on the cell centre
            Vector3 end = P(goal);
            Vector3 exact = origin + Vector3.ProjectOnPlane(target - origin, up);
            path.Add((exact - end).magnitude < Cell ? exact : end);
            return path;
        }
    }
}
