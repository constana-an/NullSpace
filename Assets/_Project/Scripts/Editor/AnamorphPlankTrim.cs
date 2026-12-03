using System.Collections.Generic;
using NullSpace.Player;
using NullSpace.Puzzles;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Ch5 bridge ends (user playtest 2026-12-02: "the bridge has bumps at both ends, it doesn't sit flush with the
    /// ground"). The plank's collider is <see cref="AnamorphGameplayBuilder.PlankOverhang"/> longer than the figure
    /// (0.3 m resting on each landing) and its renderer a copy of that box lifted
    /// <see cref="AnamorphGameplayBuilder.PlankVisualLift"/>: on a flat bridge the overhang is a 5 mm plate with a visible
    /// edge on the floor, on a sloped one the upper overhang (and the slab's thickness at its end) stands proud of the
    /// upper landing.
    /// <para>This trims only the renderer (<c>AnamorphBridge_&lt;id&gt;_Visual</c>): each end of its box is cut by a
    /// vertical plane where the plank meets its support (sampled with raycasts against the built colliders, the way
    /// <see cref="AnamorphFootingCheck"/> walks a plank end): the first point, walking out from the bridge, where the
    /// support meets the visual top (within <see cref="Cover"/>, or above it) or where the walk has just crossed from
    /// the pit onto a bank (a support no more than <see cref="Reach"/> below), sampled along both long edges, so a
    /// bank edge that crosses the plank at an angle is followed. Beyond it the box would only stand above the
    /// floor (a ridge) or lie inside the bank (hidden), so the slab now ends in a vertical face flush with the bank's
    /// edge and its tread meets the floor without a step. An end with no such support keeps its overhang.</para>
    /// The mesh keeps the unit cube's 24 vertices and face planes (top, bottom and sides are unchanged planes, so the
    /// Boullée bridge shader's object-space face logic still holds): only the end corners move and the end faces get
    /// their new normals. Same transform, material and shadow mode; the BoxCollider is not touched (fingerprint
    /// <c>Collision/</c> lines unchanged).
    /// </summary>
    public static class AnamorphPlankTrim
    {
        /// <summary>The first support (walking out from the bridge) whose top is no more than this below the visual top is
        /// the bank (anything lower is the pit floor): the plank's renderer ends there.</summary>
        public const float Reach = 0.3f;
        /// <summary>The plank meets its support where the support's top is within this of the visual top (or above it).</summary>
        public const float Cover = 0.012f;
        /// <summary>The two side sampling lines run this far in from the plank's long edges.</summary>
        public const float SideInset = 0.02f;
        /// <summary>Sampling: from this far in from each figure end (horizontal m) out to the overhang's tip, in steps.</summary>
        public const float Inset = 0.4f, Step = 0.01f;
        /// <summary>An end whose top sinks outward into its bank is cut where the top is within <see cref="Flush"/> of the
        /// support (refined in <see cref="Fine"/> steps after the <see cref="Cover"/> band is met).</summary>
        public const float Flush = 0.002f, Fine = 0.002f;
        /// <summary>An end whose top rises outward and is cut at a bank's edge (the plank crosses the pit and meets the bank
        /// above its floor) has its two top corners lowered onto the bank, by at most this (planar: the tread tilts by a
        /// few mm over its length, the collider does not move).</summary>
        public const float MaxDrop = 0.08f;

        public readonly struct Cut
        {
            /// <summary>Horizontal distance of the cut from the figure's end point (positive = beyond the end, over the landing).</summary>
            public readonly float Beyond;
            public readonly bool Trimmed;
            public readonly string Support;
            /// <summary>How far the visual top stands above the bank at the cut (an end cut at the bank's edge).</summary>
            public readonly float Proud;
            public Cut(float beyond, bool trimmed, string support, float proud = 0f)
            {
                Beyond = beyond; Trimmed = trimmed; Support = support; Proud = proud;
            }
        }

        /// <summary>Trims every bridge figure's plank renderer; returns one log line per bridge.</summary>
        public static List<string> TrimAll(IEnumerable<AnamorphFigure> figures)
        {
            var lines = new List<string>();
            foreach (AnamorphFigure f in figures)
            {
                if (!f.IsBridge || f.Bridge == null) continue;
                string line = Trim(f);
                if (line != null) lines.Add(line);
            }
            return lines;
        }

        static string Trim(AnamorphFigure f)
        {
            var box = f.Bridge.GetComponent<BoxCollider>();
            Transform visual = f.Bridge.transform.Find(f.Bridge.name + "_Visual");
            var filter = visual != null ? visual.GetComponent<MeshFilter>() : null;
            if (box == null || filter == null || filter.sharedMesh == null) return null;
            Transform t = f.Bridge.transform;
            Vector3 size = Vector3.Scale(box.size, t.lossyScale);
            float half = size.z * 0.5f;
            Vector3 axis = t.forward;
            Vector3 flat = Vector3.ProjectOnPlane(axis, Vector3.up);
            float cos = flat.magnitude;
            if (cos < 1e-3f) return null;
            flat /= cos;
            // the visual's top on the centre line at horizontal offset u from the box centre
            Vector3 topCentre = visual.TransformPoint(new Vector3(0f, 0.5f, 0f));
            float slope = axis.y / cos; // rise per horizontal metre
            float TopAt(float u) => topCentre.y + slope * u;
            float inner = (half - AnamorphGameplayBuilder.PlankOverhang * 0.5f) * cos; // the figure end, horizontal from the centre
            float outer = half * cos;

            // one cut per end and side (the bank's edge may cross the plank at an angle: W1 / W2 meet their terraces
            // obliquely); the end face is the vertical plane through the two side cuts
            float halfWidth = size.x * 0.5f;
            var cuts = new Cut[2, 3]; // [end, side]: 0 = left edge, 1 = right edge, 2 = centre line
            for (int e = 0; e < 2; e++)
            for (int sd = 0; sd < 3; sd++)
            {
                int sign = e == 0 ? -1 : 1;
                Vector3 lateral = sd == 2 ? Vector3.zero : t.right * ((sd == 0 ? -1f : 1f) * Mathf.Max(0f, halfWidth - SideInset));
                cuts[e, sd] = new Cut(outer - inner, false, null);
                bool overPit = false;
                // an end whose top sinks outward (the low end of a ramp) always reaches its bank's floor: cut it there,
                // never at the bank's edge (F_S3 starts on the pit floor itself, which the edge rule read as a bank)
                bool sinks = sign * slope < -1e-3f;
                for (float u = inner - Inset; u <= outer + 1e-4f; u += Step)
                {
                    Vector3 xz = topCentre + lateral + flat * (sign * u);
                    float top = TopAt(sign * u);
                    bool near = Support(new Vector3(xz.x, top + 0.8f, xz.z), 0.8f + Reach + 0.2f, f.Bridge.transform, out RaycastHit hit)
                                && hit.point.y >= top - Reach; // a floor far below is the pit, not a bank
                    // the plank meets (or sinks into) its support, or has just crossed from the pit onto a bank
                    bool covered = near && hit.point.y >= top - Cover;
                    if (covered || (near && overPit && !sinks))
                    {
                        // a steep end sinking into its bank (F_W4: 0.6 rise per m) meets the Cover band up to a step
                        // early: walk on in fine steps until the top is down on the support, so no corner stands proud
                        float cut = u;
                        if (sinks)
                        {
                            for (float v = u + Fine; v <= outer + 1e-4f && TopAt(sign * cut) - hit.point.y > Flush; v += Fine)
                            {
                                Vector3 p = topCentre + lateral + flat * (sign * v);
                                float tv = TopAt(sign * v);
                                if (!Support(new Vector3(p.x, tv + 0.8f, p.z), 0.8f + Reach + 0.2f, f.Bridge.transform, out RaycastHit h2)
                                    || h2.point.y < tv - Reach) break;
                                cut = v;
                                hit = h2;
                            }
                        }
                        float proud = covered ? 0f : Mathf.Max(0f, TopAt(sign * cut) - hit.point.y);
                        cuts[e, sd] = new Cut(cut - inner, true, hit.collider.name, proud);
                        break;
                    }
                    overPit = !near;
                }
            }
            // an edge line that found no bank (a narrow or round support): the centre line's cut, else the other edge's
            for (int e = 0; e < 2; e++)
            for (int sd = 0; sd < 2; sd++)
                if (!cuts[e, sd].Trimmed)
                    cuts[e, sd] = cuts[e, 2].Trimmed ? cuts[e, 2] : cuts[e, 1 - sd];

            Mesh source = filter.sharedMesh;
            var vertices = source.vertices;
            var normals = source.normals;
            Vector3 localSize = visual.localScale; // the unit cube is scaled to the box (the shader reads this scale)
            // both top corners of an end drop by the same amount (the top face stays a plane)
            var drop = new float[2];
            for (int e = 0; e < 2; e++)
                drop[e] = Mathf.Min(MaxDrop, Mathf.Max(cuts[e, 0].Proud, cuts[e, 1].Proud));
            Vector3 Corner(int e, int sd)
            {
                float u = (e == 0 ? -1f : 1f) * (inner + cuts[e, sd].Beyond);
                return topCentre + flat * u + Vector3.up * (slope * u) + t.right * ((sd == 0 ? -0.5f : 0.5f) * localSize.x);
            }
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 v = vertices[i];
                if (Mathf.Abs(Mathf.Abs(v.z) - 0.5f) > 1e-4f) continue;
                int e = v.z < 0f ? 0 : 1, sd = v.x < 0f ? 0 : 1;
                if (!cuts[e, 0].Trimmed) continue;
                // the top corner on the visual's top plane above the cut, the bottom corner straight below it on the bottom plane
                Vector3 topWorld = Corner(e, sd);
                Vector3 local = visual.InverseTransformPoint(v.y < 0f ? topWorld - Vector3.up * (size.y / cos) : topWorld - Vector3.up * drop[e]);
                vertices[i] = v.y < 0f ? new Vector3(v.x, v.y, local.z) : new Vector3(v.x, local.y, local.z);
                if (Mathf.Abs(normals[i].z) > 0.5f)
                {
                    // the end face is the vertical plane through both side cuts: its world normal is horizontal, outward.
                    // Normals go object -> world by M^-T, so the object normal is M^T n = S R^T n
                    Vector3 edge = Corner(e, 1) - Corner(e, 0);
                    Vector3 n = Vector3.Cross(Vector3.up, edge).normalized;
                    if (Vector3.Dot(n, flat * (e == 0 ? -1f : 1f)) < 0f) n = -n;
                    normals[i] = Vector3.Scale(visual.InverseTransformDirection(n), localSize).normalized;
                }
            }
            var mesh = new Mesh { name = f.Bridge.name + "_Trimmed" };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = source.uv;
            mesh.triangles = source.triangles;
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            filter.sharedMesh = mesh;
            return $"[AnamorphPlankTrim] {f.Id}: from end {Describe(cuts[0, 0])} / {Describe(cuts[0, 1])}{DropNote(drop[0])}, " +
                   $"to end {Describe(cuts[1, 0])} / {Describe(cuts[1, 1])}{DropNote(drop[1])} (collider unchanged)";
        }

        static string Describe(Cut c) => c.Trimmed
            ? $"cut {c.Beyond:+0.00;-0.00} m from the figure end at {c.Support}"
            : "no support, overhang kept";

        static string DropNote(float d) => d > 1e-4f ? $", top lowered {d:0.000} m onto the bank" : "";

        static bool Support(Vector3 from, float length, Transform ignore, out RaycastHit best)
        {
            best = default;
            float bestDistance = float.MaxValue;
            foreach (RaycastHit h in Physics.RaycastAll(from, Vector3.down, length, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider == null || h.collider.isTrigger || h.collider.GetComponentInParent<PlayerMotor>() != null) continue;
                if (h.collider.transform.IsChildOf(ignore)) continue; // the plank itself (a bridge already real)
                if (h.distance >= bestDistance) continue;
                bestDistance = h.distance;
                best = h;
            }
            return bestDistance < float.MaxValue;
        }
    }
}
