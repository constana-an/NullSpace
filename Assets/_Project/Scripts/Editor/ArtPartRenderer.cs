using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>Materials of the art style, per role (all on SHD_Stylized_Flat except glass).</summary>
    public sealed class ArtMaterials
    {
        public Material Floor, Wall, Ceiling, Exterior, FrameRed, FrameNavy, Glass, Membrane, MembraneOpen, MembraneOffline;
        public Material Band, BandLine, AxisDisc, LampHousing, LampGlow, ExitGlow, SignPlate, SignLetters;
        /// <summary>Art_v2 exterior vista (null in Art_v1).</summary>
        public Material VistaNear, VistaMid, VistaMidBand, VistaFar, VistaGround;
        /// <summary>S7A parts: movable box, tray / plate, power lamps and cable, exterior path and facade windows.</summary>
        public Material Crate, PlatePad, PowerLampOn, PowerLampOff, PowerCable, PathGlow, FacadeWindow;
        /// <summary>Step 2D: additive travelling-dash overlay of a powered cable (null = the style has none).</summary>
        public Material PowerCablePulse;
    }

    /// <summary>
    /// Art style v1 part renderer (Sprint 6A). Same contract as <see cref="GreyboxPartRenderer"/>: one GameObject named
    /// after the part, posed at the box centre and rotation (scale 1), with a MeshRenderer on itself and no collider.
    /// Each part gets its own mesh assembled from the Blender kit (see <see cref="ArtKit"/>):
    /// - walls / floor / ceiling: 2 × 2 m bevelled panels on a room-centred 2 m grid (cut into 1 m / 0.5 m fillers at
    ///   edges and openings, so seams line up across a wall split by doors) over a backing slab;
    /// - door / window frames: bevelled bars with the big bevel on the opening side; door heads add the lintel cap and
    ///   the threshold strip (so the strip flashes with the frame); hatch rings stay flush with the slab;
    /// - glass gets its mullions as a second sub-mesh; axis discs and the lamp are modules; paint and membranes are
    ///   plain boxes (membranes are on the outline exclusion rendering layer).
    /// </summary>
    public sealed class ArtPartRenderer : IRoomPartRenderer
    {
        const float FrameMargin = 0.05f;
        const float PanelMargin = 0.015f;

        readonly ArtKit m_Kit;
        readonly ArtMaterials m_Mats;

        public int TrianglesRendered { get; private set; }

        public ArtPartRenderer(ArtKit kit, ArtMaterials materials)
        {
            m_Kit = kit;
            m_Mats = materials;
        }

        public void ResetCounter() => TrianglesRendered = 0;

        public GameObject RenderPart(BoxSpec box, Transform parent, bool openMembrane)
        {
            var go = new GameObject(box.Name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = box.Center;
            go.transform.localRotation = box.Rotation;

            var b = new PartMeshBuilder();
            Material[] mats;
            bool fallback = false;
            switch (box.Part)
            {
                case GreyboxPart.Floor:
                    // S10B: an exterior room's slab lies on its gravity face, which may be a side face; the slab's
                    // thinnest axis is its normal (always y for ordinary floors, so they are unchanged).
                    Panels(b, box, ThinAxis(box.Size));
                    mats = new[] { m_Mats.Floor, m_Mats.Exterior };
                    break;
                case GreyboxPart.Ceiling:
                    Panels(b, box, 1);
                    mats = new[] { m_Mats.Ceiling, m_Mats.Exterior };
                    break;
                case GreyboxPart.Wall:
                    Panels(b, box, box.Size.x < box.Size.z ? 0 : 2);
                    mats = new[] { m_Mats.Wall, m_Mats.Exterior };
                    break;
                case GreyboxPart.DoorFrame:
                case GreyboxPart.DoorFrameFixed:
                    Frame(b, box, isWindow: false);
                    mats = new[] { box.Part == GreyboxPart.DoorFrame ? m_Mats.FrameRed : m_Mats.FrameNavy };
                    break;
                case GreyboxPart.WindowFrame:
                    Frame(b, box, isWindow: true);
                    mats = new[] { m_Mats.FrameNavy };
                    break;
                case GreyboxPart.Glass:
                    Glass(b, box);
                    mats = new[] { m_Mats.Glass, m_Mats.FrameNavy };
                    break;
                case GreyboxPart.AxisDisc:
                    b.Add(m_Kit.Get("SM_AxisDisc"), Vector3.zero, AxisMap.Raw(Vector3.right), AxisMap.Raw(Vector3.up),
                        AxisMap.Raw(Vector3.forward));
                    mats = new[] { m_Mats.AxisDisc };
                    break;
                case GreyboxPart.Lamp:
                    b.Add(m_Kit.Get("SM_Lamp"), Vector3.zero, AxisMap.Fitted(Vector3.right, box.Size.x, FrameMargin),
                        AxisMap.Raw(Vector3.up), AxisMap.Fitted(Vector3.forward, box.Size.z, FrameMargin));
                    mats = new[] { m_Mats.LampHousing, m_Mats.LampGlow };
                    break;
                case GreyboxPart.Membrane:
                    b.Box(Vector3.zero, box.Size);
                    mats = new[] { openMembrane ? m_Mats.MembraneOpen : m_Mats.Membrane };
                    break;
                case GreyboxPart.SafetyBand:
                    b.Box(Vector3.zero, box.Size);
                    mats = new[] { m_Mats.Band };
                    break;
                case GreyboxPart.BandLine:
                    b.Box(Vector3.zero, box.Size);
                    mats = new[] { m_Mats.BandLine };
                    break;
                case GreyboxPart.Gatehouse:
                    // S10B SYS-30 / S7A: a plastered porch block with Navy arrises (no orientation needed).
                    ArtObjects.Gatehouse(b, box.Size);
                    mats = new[] { m_Mats.Exterior, m_Mats.FrameNavy };
                    break;
                case GreyboxPart.PathTile:
                    // S7A: a glowing Peach slab set in a Navy rim, flush (2 cm) so it can be walked on.
                    ArtObjects.PathTile(b, box.Size);
                    mats = new[] { m_Mats.PathGlow, m_Mats.FrameNavy };
                    break;
                case GreyboxPart.Fixture when IsTrayBar(box.Name):
                    // Tray bars need the tray's orientation: ArtLevelStyle re-meshes them (ArtObjects.DecorateTrays).
                    // Until then a plain box, marked so ArtMaterialAudit can tell if one was left behind.
                    b.Box(Vector3.zero, box.Size);
                    mats = new[] { m_Mats.FrameNavy };
                    fallback = true;
                    break;
                case GreyboxPart.Fixture:
                    // S7A: a Block (ledge / ridge) is a plastered volume with Navy arrises (C-6 platforms).
                    ArtObjects.Block(b, box.Size);
                    mats = new[] { m_Mats.Wall, m_Mats.FrameNavy };
                    break;
                case GreyboxPart.PlateSurface:
                    // S7A: Peach pad, slightly proud of the tray floor, with a Navy box-sized target mark.
                    ArtObjects.PlatePad(b, box.Size, box.Center);
                    mats = new[] { m_Mats.PlatePad, m_Mats.FrameNavy };
                    break;
                default:
                    b.Box(Vector3.zero, box.Size);
                    mats = new[] { m_Mats.Wall };
                    break;
            }

            go.AddComponent<MeshFilter>().sharedMesh = b.Bake(fallback ? box.Name + FallbackMeshSuffix : box.Name);
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = mats;
            TrianglesRendered += b.Triangles;
            if (box.Part == GreyboxPart.Membrane)
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.renderingLayerMask |= OutlineRendererFeature.ExcludeRenderingLayer;
            }
            if (box.Part == GreyboxPart.SafetyBand || box.Part == GreyboxPart.BandLine || box.Part == GreyboxPart.PathTile
                || box.Part == GreyboxPart.PlateSurface)
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        /// <summary>Mesh-name suffix of a placeholder that a later step must replace (audited).</summary>
        public const string FallbackMeshSuffix = "_Fallback";

        static bool IsTrayBar(string name) =>
            name.EndsWith("_Top") || name.EndsWith("_Bottom") || name.EndsWith("_Left") || name.EndsWith("_Right");

        // ---------------------------------------------------------------------------------------------- panels

        static int ThinAxis(Vector3 size) => size.y <= size.x && size.y <= size.z ? 1 : size.x <= size.z ? 0 : 2;

        /// <summary>
        /// Rebuilds a slab part's mesh with rectangular openings (room-local x/z rects) — the art style's skylights.
        /// Visual only: the part's collider is untouched (the generator builds collision from the solver, not from this).
        /// </summary>
        public Mesh BuildSlabWithHoles(BoxSpec box, IList<Rect> holesXZ)
        {
            var b = new PartMeshBuilder();
            Panels(b, box, 1, holesXZ);
            return b.Bake(box.Name);
        }

        /// <summary>
        /// Panels on the inner face of a structural box, normal axis k. Inner face: walls face the room centre (x/z = 0),
        /// the floor faces up and the ceiling down. Optional holes are rects in room-local (u, v) coordinates.
        /// </summary>
        void Panels(PartMeshBuilder b, BoxSpec box, int k, IList<Rect> holes = null)
        {
            Vector3 c = box.Center, s = box.Size;
            float inward = k == 1 ? (c.y < 0f ? 1f : -1f) : (c[k] > 0f ? -1f : 1f);
            int u = k == 1 ? 0 : (k == 0 ? 2 : 0);
            int v = k == 1 ? 2 : 1;
            Vector3 nU = Axis(u), nV = Axis(v), nK = Axis(k) * inward;
            holes ??= Array.Empty<Rect>();

            float faceLocal = s[k] * 0.5f * inward;
            float u0 = c[u] - s[u] * 0.5f, u1 = c[u] + s[u] * 0.5f;
            float v0 = c[v] - s[v] * 0.5f, v1 = c[v] + s[v] * 0.5f;
            var uCuts = holes.SelectMany(h => new[] { h.xMin, h.xMax }).ToList();
            var vCuts = holes.SelectMany(h => new[] { h.yMin, h.yMax }).ToList();

            foreach (var (a0, a1) in Cells(u0, u1, uCuts))
            foreach (var (b0, b1) in Cells(v0, v1, vCuts))
            {
                var mid = new Vector2((a0 + a1) * 0.5f, (b0 + b1) * 0.5f);
                if (holes.Any(h => h.Contains(mid))) continue;
                float w = a1 - a0, h = b1 - b0;
                ArtKit.Module panel = m_Kit.Get($"SM_Panel_{Nominal(w)}x{Nominal(h)}");
                Vector3 origin = Vector3.zero;
                origin[u] = mid.x - c[u];
                origin[v] = mid.y - c[v];
                origin[k] = faceLocal;
                // Panel x along U, y along V, front (+Z) facing into the room; its body (z < 0) sits behind the face.
                b.Add(panel, origin, AxisMap.Fitted(nU, w, PanelMargin), AxisMap.Fitted(nV, h, PanelMargin), AxisMap.Raw(nK), panel: true);
            }

            // Backing slab: the box minus the panel layer (and minus the holes). Its inner face sits behind the panels
            // and closes the hairline cracks between them (without it the sky shows through as light lines); its outer
            // face is the room's exterior (sub-mesh 1), seen through other rooms' windows.
            var pieces = new List<Rect> { Rect.MinMaxRect(u0, v0, u1, v1) };
            foreach (Rect hole in holes)
            {
                var next = new List<Rect>();
                foreach (Rect r in pieces) Subtract(r, hole, next);
                pieces = next;
            }
            foreach (Rect r in pieces)
            {
                if (r.width < 1e-4f || r.height < 1e-4f) continue;
                Vector3 size = Vector3.zero, center = Vector3.zero;
                size[u] = r.width;
                size[v] = r.height;
                size[k] = s[k] - ArtKit.PanelDepth;
                center[u] = r.center.x - c[u];
                center[v] = r.center.y - c[v];
                center[k] = -inward * ArtKit.PanelDepth * 0.5f;
                b.Box(center, size, 0, -nK);
                Vector3 outer = center - nK * (size[k] * 0.5f);
                Vector3 hu = nU * (r.width * 0.5f), hv = nV * (r.height * 0.5f);
                b.Quad(outer - hu - hv, outer + hu - hv, outer + hu + hv, outer - hu + hv, -nK, 1);
            }
        }

        static void Subtract(Rect r, Rect hole, List<Rect> result)
        {
            if (!r.Overlaps(hole))
            {
                result.Add(r);
                return;
            }
            float yMin = Mathf.Max(r.yMin, hole.yMin), yMax = Mathf.Min(r.yMax, hole.yMax);
            if (hole.yMin > r.yMin) result.Add(Rect.MinMaxRect(r.xMin, r.yMin, r.xMax, hole.yMin));
            if (hole.yMax < r.yMax) result.Add(Rect.MinMaxRect(r.xMin, hole.yMax, r.xMax, r.yMax));
            if (hole.xMin > r.xMin) result.Add(Rect.MinMaxRect(r.xMin, yMin, hole.xMin, yMax));
            if (hole.xMax < r.xMax) result.Add(Rect.MinMaxRect(hole.xMax, yMin, r.xMax, yMax));
        }

        /// <summary>Splits [from, to] at multiples of the panel grid (room-centred) and at extra cut positions.</summary>
        static IEnumerable<(float, float)> Cells(float from, float to, IList<float> cuts = null)
        {
            float g = ArtKit.PanelGrid;
            var points = new List<float> { from, to };
            for (float x = (Mathf.Floor(from / g) + 1f) * g; x < to - 1e-4f; x += g) points.Add(x);
            if (cuts != null) points.AddRange(cuts.Where(x => x > from + 1e-4f && x < to - 1e-4f));
            points = points.Distinct().OrderBy(x => x).ToList();
            for (int i = 0; i + 1 < points.Count; i++)
                if (points[i + 1] - points[i] > 1e-4f) yield return (points[i], points[i + 1]);
        }

        static string Nominal(float size) => size > 1.01f ? "2" : size > 0.51f ? "1" : "05";

        static Vector3 Axis(int i) => i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward;

        // ---------------------------------------------------------------------------------------------- frames

        void Frame(PartMeshBuilder b, BoxSpec box, bool isWindow)
        {
            string name = box.Name;
            Vector3 s = box.Size;
            if (!isWindow && (name.EndsWith("_South") || name.EndsWith("_North") || name.EndsWith("_West") || name.EndsWith("_East")))
            {
                // Hatch ring (flush with the slab): long axis, opening side towards the hole.
                bool alongX = name.EndsWith("_South") || name.EndsWith("_North");
                Vector3 open = name.EndsWith("_South") ? Vector3.forward : name.EndsWith("_North") ? Vector3.back
                    : name.EndsWith("_West") ? Vector3.right : Vector3.left;
                Vector3 length = alongX ? Vector3.right : Vector3.forward;
                float across = alongX ? s.z : s.x;
                Bar(b, m_Kit.Get("SM_HatchRing_Bar"), Vector3.zero, open, across, length, alongX ? s.x : s.z, Vector3.up, s.y);
                return;
            }

            // Wall frame: tangent = the horizontal axis that is not the wall normal.
            bool vertical = name.EndsWith("_JambL") || name.EndsWith("_JambR") || name.EndsWith("_FrameL") || name.EndsWith("_FrameR");
            ArtKit.Module bar = m_Kit.Get(isWindow ? "SM_WindowFrame_Bar" : (vertical ? "SM_DoorFrame_Jamb" : "SM_DoorFrame_Head"));
            if (vertical)
            {
                // Jambs are deeper than wide: the wall normal is the larger horizontal size.
                int tangent = s.x < s.z ? 0 : 2, normal = 2 - tangent;
                bool left = name.EndsWith("L");
                Vector3 open = Axis(tangent) * (left ? 1f : -1f);
                Bar(b, bar, Vector3.zero, open, s[tangent], Vector3.up, s.y, Axis(normal), s[normal]);
                return;
            }

            // Heads / window top and bottom: long along the tangent, the wall normal is the smaller horizontal size.
            int t = s.x > s.z ? 0 : 2, n = 2 - t;
            bool bottom = name.EndsWith("_FrameBottom");
            Vector3 openDir = bottom ? Vector3.up : Vector3.down;
            Bar(b, bar, Vector3.zero, openDir, s.y, Axis(t), s[t], Axis(n), s[n]);
            if (isWindow || !name.EndsWith("_Head")) return;

            // Lintel cap over both jambs (frame thickness f = head height) and the threshold strip at the floor.
            float f = s.y;
            ArtKit.Module cap = m_Kit.Get("SM_DoorFrame_HeadCap");
            b.Add(cap, Vector3.up * (f * 0.5f - cap.Bounds.extents.x),
                AxisMap.Raw(Vector3.up), AxisMap.Fitted(Axis(t), s[t] + 2f * f, 0.02f),
                AxisMap.Fitted(Axis(n), s[n] + 0.05f, 0.02f));
            ArtKit.Module sill = m_Kit.Get("SM_DoorFrame_Sill");
            b.Add(sill, Vector3.up * (-box.Center.y + sill.Bounds.extents.x),
                AxisMap.Raw(Vector3.up), AxisMap.Fitted(Axis(t), s[t], 0.01f), AxisMap.Fitted(Axis(n), s[n], 0.01f));
        }

        /// <summary>A kit bar: module x (opening side +x) → <paramref name="open"/>, y (length) → <paramref name="length"/>, z → depth.</summary>
        static void Bar(PartMeshBuilder b, ArtKit.Module bar, Vector3 origin, Vector3 open, float across, Vector3 length,
            float lengthSize, Vector3 depth, float depthSize)
        {
            b.Add(bar, origin, AxisMap.Fitted(open, across, FrameMargin), AxisMap.Fitted(length, lengthSize, FrameMargin),
                AxisMap.Fitted(depth, depthSize, FrameMargin * 0.5f));
        }

        // ---------------------------------------------------------------------------------------------- glass

        void Glass(PartMeshBuilder b, BoxSpec box)
        {
            Vector3 s = box.Size;
            b.Box(Vector3.zero, s, 0);
            // Two vertical glazing bars at the thirds (sub-mesh 1, Navy).
            int normal = s.x < s.z ? 0 : 2, tangent = 2 - normal;
            ArtKit.Module mullion = m_Kit.Get("SM_WindowFrame_Mullion");
            foreach (float third in new[] { -1f / 6f, 1f / 6f })
            {
                Vector3 origin = Axis(tangent) * (s[tangent] * third);
                b.Add(mullion, origin, AxisMap.Raw(Axis(tangent)), AxisMap.Fitted(Vector3.up, s.y, 0.02f),
                    AxisMap.Raw(Axis(normal)), new[] { 1 });
            }
        }
    }
}
