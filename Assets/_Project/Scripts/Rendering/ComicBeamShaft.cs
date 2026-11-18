using System.Collections.Generic;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 3 comic light beam (Comic_v4, ArtBible/Chapter3_Comic_Direction.md rule 4: "light shaft = flat pale-yellow
    /// wedge with its own outline, its floor patch a flat yellow shape; the clearest thing in the room"). Draws, for every
    /// trace <see cref="LightBeamSystem"/> computed, the aperture's square extruded along the beam: each segment a prism
    /// whose ends lie on the planes the beam really crosses (the aperture, every door it passes, mapped through the door's
    /// rigid map, and the surface it lands on), plus the landing patch. Rebuilt on <see cref="LightBeamSystem.Recomputed"/>
    /// from the system's own traces; the system's thin default prisms are not drawn. Presentation only: no collider,
    /// never changes tracing, sensors or power.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public sealed class ComicBeamShaft : MonoBehaviour
    {
        public Material shaftMaterial;
        public Material patchMaterial;
        /// <summary>Optional near-white inner prism (2026-11-17 polish: "the beam must be the clearest thing in the
        /// room"; the pale wedge alone vanished against cream walls). Null = no core.</summary>
        public Material coreMaterial;
        public const float PatchLift = 0.006f;
        /// <summary>Core prism size as a fraction of the aperture square.</summary>
        public const float CoreFraction = 0.42f;
        /// <summary>Flat ray strokes round the landing patch: count, length and width as fractions of the patch side.</summary>
        public const int RayCount = 12;
        public const float RayLength = 0.32f, RayWidth = 0.05f, RayGap = 0.1f;

        LightBeamSystem m_System;
        RoomGraphManager m_Graph;
        readonly List<GameObject> m_Pool = new List<GameObject>();
        readonly List<Mesh> m_Meshes = new List<Mesh>();

        /// <summary>Shafts drawn by the last rebuild (for tests and captures).</summary>
        public int ShaftCount { get; private set; }

        void Start()
        {
            m_System = GetComponent<LightBeamSystem>();
            m_Graph = FindAnyObjectByType<RoomGraphManager>();
            if (m_System == null) return;
            m_System.Recomputed += Rebuild;
            Rebuild();
        }

        void OnDestroy()
        {
            if (m_System != null) m_System.Recomputed -= Rebuild;
            foreach (Mesh m in m_Meshes) if (m != null) Destroy(m);
        }

        void Rebuild()
        {
            // the system's own visuals (pooled children named LightBeam_*) stay, but are not drawn
            foreach (Transform child in m_System.transform)
                if (child.name.StartsWith("LightBeam_") && child.TryGetComponent(out Renderer r)) r.forceRenderingOff = true;
            int used = 0;
            ShaftCount = 0;
            if (m_Graph != null)
                foreach (BeamTrace trace in m_System.Traces)
                    if (TryAperture(trace, out RoomShell room, out RoomAperture aperture))
                        Draw(ref used, trace, room, aperture);
            for (int i = used; i < m_Pool.Count; i++) m_Pool[i].SetActive(false);
        }

        /// <summary>The aperture a trace starts from (its first segment starts at the aperture centre).</summary>
        bool TryAperture(BeamTrace trace, out RoomShell room, out RoomAperture aperture)
        {
            room = null;
            aperture = default;
            if (trace.Segments.Count == 0) return false;
            Vector3 start = trace.Segments[0].From;
            float best = 0.05f;
            foreach (RoomShell r in m_Graph.Rooms)
                foreach (RoomAperture a in r.Apertures)
                {
                    float d = Vector3.Distance(r.transform.TransformPoint(a.LocalCenter), start);
                    if (d < best) { best = d; room = r; aperture = a; }
                }
            return room != null;
        }

        void Draw(ref int used, BeamTrace trace, RoomShell room, RoomAperture aperture)
        {
            // aperture square (world): two in-plane axes of the room perpendicular to its outward normal
            Vector3 n = aperture.LocalOutwardNormal;
            Vector3 a = Mathf.Abs(n.x) > 0.5f ? Vector3.forward : Vector3.right;
            Vector3 b = Vector3.Cross(n, a).normalized;
            float h = aperture.Size * 0.5f;
            Vector3 c0 = room.transform.TransformPoint(aperture.LocalCenter);
            Vector3 wa = room.transform.TransformDirection(a) * h, wb = room.transform.TransformDirection(b) * h;
            var corners = new[] { c0 - wa - wb, c0 + wa - wb, c0 + wa + wb, c0 - wa + wb };

            var shaft = new List<Vector3>();
            var shaftTris = new List<int>();
            var core = new List<Vector3>();
            var coreTris = new List<int>();
            var patch = new List<Vector3>();
            var patchTris = new List<int>();
            for (int s = 0; s < trace.Segments.Count; s++)
            {
                BeamSegment seg = trace.Segments[s];
                Vector3 d = seg.To - seg.From;
                if (d.sqrMagnitude < 1e-8f) break;
                d.Normalize();
                bool last = s == trace.Segments.Count - 1;
                Vector3 planePoint = seg.To, planeNormal = -d;
                string door = null;
                if (!last && TryDoorAt(seg.To, out door, out DoorFrame frame)) planeNormal = frame.Rotation * Vector3.forward;
                else if (last && TryLanding(trace, out Vector3 p, out Vector3 nn)) { planePoint = p; planeNormal = nn; }
                var ends = new Vector3[4];
                for (int k = 0; k < 4; k++)
                {
                    float den = Vector3.Dot(d, planeNormal);
                    float t = Mathf.Abs(den) < 1e-5f ? Vector3.Dot(seg.To - corners[k], d) : Vector3.Dot(planePoint - corners[k], planeNormal) / den;
                    ends[k] = corners[k] + d * t;
                }
                Vector3 mid = Vector3.zero;
                for (int k = 0; k < 4; k++) mid += (corners[k] + ends[k]) * 0.125f;
                for (int k = 0; k < 4; k++)
                {
                    // one side face, wound to face outward (the shader culls back faces: one blend per covered pixel)
                    Vector3 p0 = corners[k], p1 = corners[(k + 1) % 4], p2 = ends[(k + 1) % 4], p3 = ends[k];
                    bool outward = Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), (p0 + p1 + p2 + p3) * 0.25f - mid) > 0f;
                    int i = shaft.Count;
                    shaft.AddRange(new[] { p0, p1, p2, p3 });
                    shaftTris.AddRange(outward ? new[] { i, i + 1, i + 2, i, i + 2, i + 3 } : new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
                    if (coreMaterial == null) continue;
                    // the inner prism: the same faces pulled toward the segment's axis (a linear prism stays a prism)
                    Vector3 cs = (corners[0] + corners[1] + corners[2] + corners[3]) * 0.25f;
                    Vector3 ce = (ends[0] + ends[1] + ends[2] + ends[3]) * 0.25f;
                    int j = core.Count;
                    core.AddRange(new[] { Vector3.LerpUnclamped(cs, p0, CoreFraction), Vector3.LerpUnclamped(cs, p1, CoreFraction),
                        Vector3.LerpUnclamped(ce, p2, CoreFraction), Vector3.LerpUnclamped(ce, p3, CoreFraction) });
                    coreTris.AddRange(outward ? new[] { j, j + 1, j + 2, j, j + 2, j + 3 } : new[] { j, j + 2, j + 1, j, j + 3, j + 2 });
                }
                if (last)
                {
                    Vector3 lift = planeNormal.normalized * PatchLift;
                    if (Vector3.Dot(lift, d) > 0f) lift = -lift;
                    int i = patch.Count;
                    for (int k = 0; k < 4; k++) patch.Add(ends[k] + lift);
                    bool up = Vector3.Dot(Vector3.Cross(ends[1] - ends[0], ends[2] - ends[0]), lift) > 0f;
                    patchTris.AddRange(up ? new[] { i, i + 1, i + 2, i, i + 2, i + 3 } : new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
                    AddRays(patch, patchTris, ends, lift, up);
                    break;
                }
                // through the door: the partner's rigid map (a physical opening keeps the points)
                string partner = door != null ? m_Graph.Graph.PartnerOf(door) : null;
                for (int k = 0; k < 4; k++)
                    corners[k] = door != null && partner != null && !m_Graph.Graph.IsPhysical(door)
                        ? DoorTraversalSolver.RigidPoint(m_Graph.FrameOf(door), m_Graph.FrameOf(partner), ends[k])
                        : ends[k];
            }
            Submit(ref used, $"ComicShaft_{aperture.Id}", shaft, shaftTris, shaftMaterial);
            ShaftCount++;
            if (core.Count > 0) Submit(ref used, $"ComicShaft_{aperture.Id}_Core", core, coreTris, coreMaterial);
            if (patch.Count > 0) Submit(ref used, $"ComicShaft_{aperture.Id}_Patch", patch, patchTris, patchMaterial);
        }

        /// <summary>
        /// Comic "sun burst" strokes round the landing patch (flat, in the patch plane, same material): short tapered
        /// quads pointing away from the patch centre, a gap off the patch edge. The patch is a parallelogram on a
        /// slanted landing, so directions come from the patch's own two axes.
        /// </summary>
        static void AddRays(List<Vector3> verts, List<int> tris, Vector3[] q, Vector3 lift, bool up)
        {
            Vector3 c = (q[0] + q[1] + q[2] + q[3]) * 0.25f + lift;
            Vector3 ax = (q[1] - q[0] + q[2] - q[3]) * 0.5f, ay = (q[3] - q[0] + q[2] - q[1]) * 0.5f;   // patch side vectors
            float side = Mathf.Sqrt(ax.magnitude * ay.magnitude);
            for (int k = 0; k < RayCount; k++)
            {
                float t = (k + 0.5f) / RayCount * Mathf.PI * 2f;
                Vector2 u = new Vector2(Mathf.Cos(t), Mathf.Sin(t));
                // where the direction leaves the patch (square in patch coordinates): scale to the box edge
                float edge = 0.5f / Mathf.Max(Mathf.Abs(u.x), Mathf.Abs(u.y));
                Vector3 dir = ax * u.x + ay * u.y;                    // patch-space direction mapped to world
                Vector3 perp = ax * -u.y + ay * u.x;
                Vector3 a = c + dir * (edge + RayGap * 0.5f), b = c + dir * (edge + RayGap * 0.5f) + dir.normalized * side * RayLength;
                Vector3 w = perp.normalized * side * RayWidth * 0.5f;
                int i = verts.Count;
                verts.AddRange(new[] { a - w, a + w, b + w * 0.35f, b - w * 0.35f });
                bool face = Vector3.Dot(Vector3.Cross(verts[i + 1] - verts[i], verts[i + 2] - verts[i]), lift) > 0f;
                tris.AddRange(face ? new[] { i, i + 1, i + 2, i, i + 2, i + 3 } : new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }
        }

        /// <summary>The door whose centre plane holds <paramref name="point"/> (within its opening).</summary>
        bool TryDoorAt(Vector3 point, out string socketId, out DoorFrame frame)
        {
            socketId = null;
            frame = default;
            float best = 0.05f;
            foreach (DoorSocketInfo info in m_Graph.Graph.Sockets)
            {
                DoorFrame f;
                try { f = m_Graph.FrameOf(info.SocketId); } catch { continue; }
                Vector3 local = Quaternion.Inverse(f.Rotation) * (point - f.Center);
                if (Mathf.Abs(local.z) < best && Mathf.Abs(local.x) <= f.Width * 0.5f + 0.05f && Mathf.Abs(local.y) <= f.Height * 0.5f + 0.05f)
                {
                    best = Mathf.Abs(local.z);
                    socketId = info.SocketId;
                    frame = f;
                }
            }
            return socketId != null;
        }

        /// <summary>Where the beam lands: the system's hit marker (position on the surface, forward = surface normal).</summary>
        bool TryLanding(BeamTrace trace, out Vector3 point, out Vector3 normal)
        {
            point = trace.Segments[trace.Segments.Count - 1].To;
            normal = Vector3.up;
            Transform best = null;
            float bestD = 0.25f;
            foreach (Transform child in m_System.transform)
            {
                if (!child.gameObject.activeSelf || !child.name.EndsWith("_Hit")) continue;
                float dd = Vector3.Distance(child.position, point);
                if (dd < bestD) { bestD = dd; best = child; }
            }
            if (best == null) return false;
            normal = best.forward;
            point = best.position - normal * 0.012f;
            return true;
        }

        void Submit(ref int used, string objectName, List<Vector3> verts, List<int> tris, Material mat)
        {
            if (used == m_Pool.Count)
            {
                var go = new GameObject(objectName);
                go.transform.SetParent(transform, false);
                var mesh = new Mesh { name = "ComicShaftMesh" };
                mesh.MarkDynamic();
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                m_Pool.Add(go);
                m_Meshes.Add(mesh);
            }
            GameObject g = m_Pool[used];
            Mesh m = m_Meshes[used];
            used++;
            g.name = objectName;
            g.SetActive(true);
            g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            g.transform.localScale = Vector3.one;
            if (g.transform.parent != null && g.transform.parent.lossyScale != Vector3.one) g.transform.SetParent(null, true);
            g.GetComponent<MeshRenderer>().sharedMaterial = mat;
            m.Clear();
            var local = new List<Vector3>(verts.Count);
            foreach (Vector3 v in verts) local.Add(g.transform.InverseTransformPoint(v));
            m.SetVertices(local);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
        }
    }
}
