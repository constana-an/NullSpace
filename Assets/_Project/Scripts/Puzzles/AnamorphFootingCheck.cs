using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Player;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch5 §2 footing checks for anamorph figures against the real colliders of a built scene (generator warnings and
    /// tests; no gameplay use):
    /// <list type="number">
    /// <item><b>Eye stand spot</b>: a standing player capsule dropped onto the support under the eye must rest on the
    /// support's top; if something nearby holds it higher (a kerb, a lip) by more than <see cref="StandTolerance"/>,
    /// the authored eye height cannot be reached — warning, naming the collider.</item>
    /// <item><b>Bridge ends</b>: along each plank end's centre line (plank top from its BoxCollider, support from
    /// raycasts), a jump of more than <see cref="StepTolerance"/> in the walked surface where the support is the
    /// higher side (its edge proud of the plank) is a step — warning; where the plank is the higher side (the
    /// overhang's tip above the support) it is a ridge — info only; a step onto a shadow-chasm platform kerb is by
    /// design — info only.</item>
    /// </list>
    /// Only stand rooms with gravity −Y are checked (as the accidental-alignment check). Pose-bound figures are checked
    /// with their room in the figure's pose (restored afterwards).
    /// </summary>
    public static class AnamorphFootingCheck
    {
        public const float StandTolerance = 0.03f, StepTolerance = 0.05f;
        /// <summary>Half-length (m, horizontal) of the sampled stretch around each plank end, and the sample spacing.</summary>
        public const float EndWindow = 0.8f, EndStep = 0.02f;

        public readonly struct Finding
        {
            public readonly string FigureId, Kind, Message;
            public readonly bool Warn;
            public Finding(string figureId, string kind, bool warn, string message)
            {
                FigureId = figureId; Kind = kind; Warn = warn; Message = message;
            }
            public override string ToString() => $"{FigureId} {Kind}: {Message}";
        }

        /// <summary>
        /// Checks every figure of <paramref name="figures"/> in the current physics scene.
        /// <paramref name="eyeHeight"/> = authored eye above the feet; <paramref name="plankOverhang"/> = the generator's
        /// total plank overhang (both ends) beyond from → to; the capsule is the player's standing capsule.
        /// </summary>
        public static List<Finding> CheckAll(IEnumerable<AnamorphFigure> figures, float eyeHeight, float plankOverhang,
            float capsuleRadius, float capsuleHeight)
        {
            var findings = new List<Finding>();
            var shells = UnityEngine.Object.FindObjectsByType<RoomShell>(FindObjectsSortMode.None).ToList();
            foreach (AnamorphFigure f in figures)
            {
                if (f == null) continue;
                RoomShell stand = shells.FirstOrDefault(s => s.RoomId == f.RoomId);
                if (stand != null && Vector3.Dot(stand.CellGravity.normalized, Vector3.down) < 0.99f) continue;
                RoomShell pose = f.PoseRoom;
                Vector3 savedPos = default;
                Quaternion savedRot = default;
                if (pose != null)
                {
                    savedPos = pose.transform.position;
                    savedRot = pose.transform.rotation;
                    Quaternion rot = RoomPose.All24[f.PoseIndex].Rotation;
                    pose.transform.SetPositionAndRotation(RoomRotationMath.RootPositionFor(pose.PivotWorld, pose.LocalPivot, rot), rot);
                }
                Physics.SyncTransforms();
                try
                {
                    CheckStand(f, eyeHeight, capsuleRadius, capsuleHeight, findings);
                    if (f.IsBridge && f.Bridge != null) CheckBridgeEnds(f, plankOverhang, findings);
                }
                finally
                {
                    if (pose != null)
                    {
                        pose.transform.SetPositionAndRotation(savedPos, savedRot);
                        Physics.SyncTransforms();
                    }
                }
            }
            return findings;
        }

        /// <summary>A shadow-chasm platform kerb (ShadowBridgeGameplayBuilder §3.1.8: stops pushed boxes, a step for the
        /// player): a step onto it at a bridge end is by design.</summary>
        static bool IsKerb(Collider c) => c != null && c.name.StartsWith("Kerb_") && c.transform.parent != null && c.transform.parent.name == "Kerbs";

        static bool Ignored(Collider c) => c == null || c.isTrigger || c.GetComponentInParent<PlayerMotor>() != null;

        static bool Support(Vector3 from, float length, out RaycastHit best)
        {
            best = default;
            float bestDistance = float.MaxValue;
            foreach (RaycastHit h in Physics.RaycastAll(from, Vector3.down, length, ~0, QueryTriggerInteraction.Ignore))
            {
                if (Ignored(h.collider) || h.distance >= bestDistance) continue;
                best = h;
                bestDistance = h.distance;
            }
            return bestDistance < float.MaxValue;
        }

        static void CheckStand(AnamorphFigure f, float eyeHeight, float r, float h, List<Finding> findings)
        {
            if (!Support(f.Eye, eyeHeight + 0.6f, out RaycastHit support))
            {
                findings.Add(new Finding(f.Id, "eye", false, $"no support within {eyeHeight + 0.6f:0.00} m under the eye {f.Eye}"));
                return;
            }
            // drop a standing capsule from 0.4 m above the support top
            Vector3 feet0 = support.point + Vector3.up * 0.4f;
            Vector3 p1 = feet0 + Vector3.up * r, p2 = feet0 + Vector3.up * (h - r);
            float best = float.MaxValue;
            Collider holder = null;
            foreach (RaycastHit hit in Physics.CapsuleCastAll(p1, p2, r, Vector3.down, 1.0f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (Ignored(hit.collider) || hit.distance <= 0f || hit.distance >= best) continue; // 0 = overlapping at the start
                best = hit.distance;
                holder = hit.collider;
            }
            if (holder == null)
            {
                findings.Add(new Finding(f.Id, "eye", false, $"the capsule found no ground under {f.Eye}"));
                return;
            }
            float lift = (feet0.y - best) - support.point.y;
            string where = $"eye {f.Eye}, support {support.collider.name} top {support.point.y:0.000}, capsule rests at {support.point.y + lift:0.000} on {holder.name}";
            if (lift > StandTolerance)
                findings.Add(new Finding(f.Id, "eye", true,
                    $"stand spot perched on {holder.name}, +{lift:0.000} m (eye reachable only at {f.Eye.y + lift:0.00}, not {f.Eye.y:0.00}); {where}"));
        }

        static void CheckBridgeEnds(AnamorphFigure f, float overhang, List<Finding> findings)
        {
            var box = f.Bridge.GetComponent<BoxCollider>();
            if (box == null) return;
            Transform t = f.Bridge.transform;
            Vector3 size = Vector3.Scale(box.size, t.lossyScale);
            float half = size.z * 0.5f, inner = Mathf.Max(0f, (size.z - overhang) * 0.5f);
            Vector3 c = t.TransformPoint(box.center), axis = t.forward, top = t.up * (size.y * 0.5f);
            Vector3 flat = Vector3.ProjectOnPlane(axis, Vector3.up);
            float cos = flat.magnitude;
            if (cos < 1e-3f) return;
            flat /= cos;
            // plank top on the centre line at horizontal offset u (from the box centre, along flat); NaN off the plank
            float PlankAt(float u)
            {
                float s = u / cos;
                return Mathf.Abs(s) <= half ? (c + top + axis * s).y : float.NaN;
            }
            foreach (int sign in new[] { -1, 1 })
            {
                string end = sign < 0 ? "from" : "to";
                Vector3 endPoint = c + top + axis * (sign * inner);
                float uEnd = sign * inner * cos;
                float castFrom = endPoint.y + 0.8f;
                float prev = float.NaN;
                bool prevPlank = false;
                float worstStep = 0f, worstRidge = 0f;
                string stepAt = "", stepOn = "", ridgeAt = "";
                bool stepIsKerb = false;
                for (float d = -EndWindow; d <= EndWindow + 1e-4f; d += EndStep)
                {
                    float u = uEnd + sign * d; // d < 0: on the bridge, d > 0: beyond the end
                    Vector3 xz = c + flat * u;
                    float p = PlankAt(u);
                    float s = Support(new Vector3(xz.x, castFrom, xz.z), 2.0f, out RaycastHit hit) ? hit.point.y : float.NaN;
                    if (float.IsNaN(p) && float.IsNaN(s)) { prev = float.NaN; continue; }
                    bool plank = !float.IsNaN(p) && (float.IsNaN(s) || p >= s);
                    float surface = plank ? p : s;
                    if (!float.IsNaN(prev) && plank != prevPlank)
                    {
                        float jump = Mathf.Abs(surface - prev);
                        bool supportHigher = plank ? prev > surface : surface > prev;
                        if (jump > StepTolerance)
                        {
                            if (supportHigher && jump > worstStep)
                            {
                                worstStep = jump;
                                stepAt = $"{d:+0.00;-0.00} m from the {end} end ({xz.x:0.00}, {xz.z:0.00})";
                                stepOn = hit.collider != null ? hit.collider.name : "?";
                                stepIsKerb = IsKerb(hit.collider);
                            }
                            else if (!supportHigher && jump > worstRidge)
                            {
                                worstRidge = jump;
                                ridgeAt = $"{d:+0.00;-0.00} m from the {end} end ({xz.x:0.00}, {xz.z:0.00})";
                            }
                        }
                    }
                    prev = surface;
                    prevPlank = plank;
                }
                if (worstStep > 0f && stepIsKerb)
                    findings.Add(new Finding(f.Id, end, false, $"kerb step {worstStep:0.000} m ({stepOn}, by design: shadow-chasm platform kerb) at {stepAt}"));
                else if (worstStep > 0f)
                    findings.Add(new Finding(f.Id, end, true, $"support edge ({stepOn}) {worstStep:0.000} m proud of the plank at {stepAt}"));
                if (worstRidge > 0f)
                    findings.Add(new Finding(f.Id, end, false, $"overhang ridge {worstRidge:0.000} m above the support at {ridgeAt}"));
            }
        }
    }
}
