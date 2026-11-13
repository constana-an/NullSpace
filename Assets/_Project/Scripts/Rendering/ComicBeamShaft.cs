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
        public const float PatchLift = 0.006f;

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
            if (m_Graph != null)
                foreach (BeamTrace trace in m_System.Traces)
                    if (TryAperture(trace, out RoomShell room, out RoomAperture aperture))
                        Draw(ref used, trace, room, aperture);
            for (int i = used; i < m_Pool.Count; i++) m_Pool[i].SetActive(false);
            ShaftCount = used;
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
                }
                if (last)
                {
                    Vector3 lift = planeNormal.normalized * PatchLift;
                    if (Vector3.Dot(lift, d) > 0f) lift = -lift;
                    int i = patch.Count;
                    for (int k = 0; k < 4; k++) patch.Add(ends[k] + lift);
                    bool up = Vector3.Dot(Vector3.Cross(ends[1] - ends[0], ends[2] - ends[0]), lift) > 0f;
                    patchTris.AddRange(up ? new[] { i, i + 1, i + 2, i, i + 2, i + 3 } : new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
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
            if (patch.Count > 0) Submit(ref used, $"ComicShaft_{aperture.Id}_Patch", patch, patchTris, patchMaterial);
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
