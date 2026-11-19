using System.Collections.Generic;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 3 comic cut panel (Comic_v2, Editor/ComicDoorDecor.cs CutSheet): the hold-to-cut progress drawn on the
    /// paper itself (2026-11-19 playtest: "the progress is only the ring round the crosshair; the scissors and the dashes
    /// on the sheet never move"). The dashed cut line is a closed path round the sheet that starts at the red scissors;
    /// while the player holds Interact on this panel, the part already cut (from the scissors onward, in path order) is a
    /// continuous dark slit instead of dashes, and the scissors ride the line at the cut point, snipping. Releasing early
    /// puts everything back; a completed cut keeps the full slit while RoomGraphManager fades the sheet out (the other
    /// side shows only then). Presentation only: reads <see cref="CutInteraction.HeldSocket"/> /
    /// <see cref="CutInteraction.HoldProgress"/> and <see cref="RoomGraph.IsCut"/>, never changes the cut, its timing
    /// or any collider. All geometry is in this object's local space (= the sheet's socket frame: x right, y up, z out
    /// of the room, origin at the opening centre).
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class ComicCutProgress : MonoBehaviour
    {
        public const float DashLength = 0.18f, DashGap = 0.1f, Ink = 0.05f, SlitWidth = 0.04f, SnipHz = 5f, SnipDegrees = 14f;

        public string socketId;
        /// <summary>Half size of the dashed rectangle (sheet space).</summary>
        public Vector2 half;
        /// <summary>Depth of the line (sheet space z; the room face side is negative).</summary>
        public float lineZ;
        /// <summary>Where the path starts (= the scissors' rest point), as a distance along the top edge from its left end.</summary>
        public float startAlongTop;
        public MeshFilter dashes, slit;
        /// <summary>Scissors root (moves and turns along the path); its two halves snip about its local z.</summary>
        public Transform scissors, bladeA, bladeB;

        RoomGraphManager m_Graph;
        CutInteraction m_Cut;
        Mesh m_DashMesh, m_SlitMesh;
        float m_Shown = -1f;

        /// <summary>0 = untouched .. 1 = cut all round (tests, captures).</summary>
        public float Progress { get; private set; }

        /// <summary>Scissors position in sheet space (tests).</summary>
        public Vector3 ScissorsLocal { get; private set; }

        void Start()
        {
            m_Graph = FindAnyObjectByType<RoomGraphManager>();
            m_Cut = FindAnyObjectByType<CutInteraction>();
            Apply(0f, 0f);
        }

        void OnDestroy()
        {
            if (m_DashMesh != null) Destroy(m_DashMesh);
            if (m_SlitMesh != null) Destroy(m_SlitMesh);
        }

        void Update()
        {
            if (m_Cut == null) m_Cut = FindAnyObjectByType<CutInteraction>();
            float p = 0f;
            if (m_Graph != null && m_Graph.Graph != null && !string.IsNullOrEmpty(socketId) && m_Graph.Graph.IsCut(socketId)) p = 1f;
            else if (m_Cut != null && m_Cut.IsHolding && m_Cut.HeldSocket == socketId) p = m_Cut.HoldProgress;
            Apply(p, p > 0f && p < 1f ? Time.time : 0f);
        }

        /// <summary>Poses the sheet for cut progress <paramref name="p"/> (also used by the editor capture tool).</summary>
        public void Apply(float p, float snipClock)
        {
            p = Mathf.Clamp01(p);
            Progress = p;
            float total = Perimeter;
            float cutTo = p * total;
            if (!Mathf.Approximately(p, m_Shown))
            {
                m_Shown = p;
                if (dashes != null) dashes.sharedMesh = Rebuild(ref m_DashMesh, "Comic_CutDashesLive", DashPieces(cutTo, total), Ink);
                if (slit != null) slit.sharedMesh = Rebuild(ref m_SlitMesh, "Comic_CutSlitLive", Pieces(0f, cutTo), SlitWidth);
            }
            if (scissors != null)
            {
                var (pos, dir) = PointAt(cutTo);
                // the scissors are a sibling (a direct Geometry child, so RoomGraphManager hides them with the panel):
                // place them in sheet space through this transform, which sits at the sheet's centre and rotation
                ScissorsLocal = new Vector3(pos.x, pos.y, lineZ - 0.002f);
                Quaternion along = Quaternion.AngleAxis(Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg, Vector3.forward);
                scissors.position = transform.TransformPoint(ScissorsLocal);
                scissors.rotation = transform.rotation * along;
            }
            // the blades snip while the cut runs, rest half open otherwise
            float open = snipClock > 0f ? Mathf.Abs(Mathf.Sin(snipClock * SnipHz * Mathf.PI)) : 1f;
            if (bladeA != null) bladeA.localRotation = Quaternion.AngleAxis((open - 1f) * SnipDegrees, Vector3.forward);
            if (bladeB != null) bladeB.localRotation = Quaternion.AngleAxis((1f - open) * SnipDegrees, Vector3.forward);
        }

        // ------------------------------------------------------------------------------------------ path

        float Perimeter => 4f * (half.x + half.y);

        /// <summary>Corners of the closed path in order (clockwise seen from the room: along the top toward +x first).</summary>
        Vector2[] Loop()
        {
            float s = Mathf.Clamp(startAlongTop, 0f, 2f * half.x);
            var start = new Vector2(-half.x + s, half.y);
            return new[] { start, new Vector2(half.x, half.y), new Vector2(half.x, -half.y), new Vector2(-half.x, -half.y),
                new Vector2(-half.x, half.y), start };
        }

        public (Vector2 pos, Vector2 dir) PointAt(float d)
        {
            Vector2[] c = Loop();
            for (int i = 0; i + 1 < c.Length; i++)
            {
                float len = Vector2.Distance(c[i], c[i + 1]);
                if (len < 1e-5f) continue;
                Vector2 dir = (c[i + 1] - c[i]) / len;
                if (d <= len || i + 2 == c.Length) return (c[i] + dir * Mathf.Min(d, len), dir);
                d -= len;
            }
            return (c[0], Vector2.right);
        }

        /// <summary>Straight pieces of the path between distances d0 and d1 (split at the corners).</summary>
        List<(Vector2 a, Vector2 b)> Pieces(float d0, float d1)
        {
            var o = new List<(Vector2, Vector2)>();
            if (d1 - d0 < 1e-4f) return o;
            Vector2[] c = Loop();
            float at = 0f;
            for (int i = 0; i + 1 < c.Length; i++)
            {
                float len = Vector2.Distance(c[i], c[i + 1]);
                if (len < 1e-5f) continue;
                float lo = Mathf.Max(d0, at), hi = Mathf.Min(d1, at + len);
                if (hi - lo > 1e-4f)
                {
                    Vector2 dir = (c[i + 1] - c[i]) / len;
                    o.Add((c[i] + dir * (lo - at), c[i] + dir * (hi - at)));
                }
                at += len;
            }
            return o;
        }

        /// <summary>The dashes still uncut: a dash every DashLength + DashGap along the path from the scissors, the part
        /// before <paramref name="cutTo"/> removed.</summary>
        List<(Vector2 a, Vector2 b)> DashPieces(float cutTo, float total)
        {
            var o = new List<(Vector2, Vector2)>();
            int n = Mathf.Max(1, Mathf.FloorToInt(total / (DashLength + DashGap)));
            float step = total / n, dash = step * DashLength / (DashLength + DashGap);
            for (int i = 0; i < n; i++)
            {
                float d0 = i * step + (step - dash) * 0.5f, d1 = d0 + dash;
                if (d1 <= cutTo) continue;
                o.AddRange(Pieces(Mathf.Max(d0, cutTo), d1));
            }
            return o;
        }

        Mesh Rebuild(ref Mesh mesh, string meshName, List<(Vector2 a, Vector2 b)> pieces, float width)
        {
            if (mesh == null) { mesh = new Mesh { name = meshName }; mesh.MarkDynamic(); }
            BuildStrips(mesh, pieces, width, lineZ);
            return mesh;
        }

        /// <summary>Flat strips (front faces toward the room, −z), square caps half a width past each end so corners close.</summary>
        public static void BuildStrips(Mesh mesh, List<(Vector2 a, Vector2 b)> pieces, float width, float z)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var col = new List<Color>();
            var t = new List<int>();
            float hw = width * 0.5f;
            foreach (var (a, b) in pieces)
            {
                Vector2 d = (b - a).normalized, s = new Vector2(-d.y, d.x) * hw;
                Vector2 a2 = a - d * hw, b2 = b + d * hw;
                int i = v.Count;
                v.Add(new Vector3(a2.x - s.x, a2.y - s.y, z));
                v.Add(new Vector3(b2.x - s.x, b2.y - s.y, z));
                v.Add(new Vector3(b2.x + s.x, b2.y + s.y, z));
                v.Add(new Vector3(a2.x + s.x, a2.y + s.y, z));
                for (int k = 0; k < 4; k++) { n.Add(Vector3.back); col.Add(new Color(0f, 0f, 0f, 1f)); }
                // wound so the face points at −z (the room)
                bool front = Vector3.Dot(Vector3.Cross(v[i + 1] - v[i], v[i + 2] - v[i]), Vector3.back) > 0f;
                t.AddRange(front ? new[] { i, i + 1, i + 2, i, i + 2, i + 3 } : new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }
            mesh.Clear();
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetColors(col);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
        }

        /// <summary>The path's pieces for an editor-built mesh (no progress): every dash.</summary>
        public List<(Vector2 a, Vector2 b)> RestDashes() => DashPieces(0f, Perimeter);
    }
}
