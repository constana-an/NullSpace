using System.Collections.Generic;
using System.Linq;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Art_v2 architectural relief (S6D, ArtBible_v0.2 §10): presentation-only meshes added under a room's Geometry,
    /// never a collider. What makes the references read rich is architecture, not shading (plan §0), so every walkable
    /// room gets the same vocabulary, laid out from its own doors and windows:
    /// - Navy pilasters on the 2 m panel grid (corners always, then every ≥ 3.5 m where the wall is free), on plinths;
    /// - a Navy stepped cornice under the ceiling and a belt course just below the window sills (chair rail at 1 m in
    ///   rooms without windows), Navy sill ledges under the windows;
    /// - raised wall-coloured surrounds round doors and windows (deeper reveals, C-6 / C-11); door surrounds stand on Navy
    ///   plinths and carry Navy corner blocks (2026-12-15);
    /// - Navy ceiling beams on the 2 m grid (coffers when the room is wide enough), hanging under the skylight;
    /// - outside: a Navy parapet, a base band and pilasters on the facade seen through other rooms' windows (C-1).
    /// Hard limits: nothing protrudes more than <see cref="MaxRelief"/> into a room; rotatable rooms (every rotating face
    /// can become the floor) get only <see cref="SM_Trim"/> edge trims, ≤ <see cref="MaxRotatableRelief"/>, the same on
    /// all faces, and nothing outside (the cube's outer bounds must not change with a turn).
    /// </summary>
    public sealed class ArtArchitecture
    {
        public const float MaxRelief = 0.10f;
        public const float MaxRotatableRelief = 0.03f;
        public const string ReliefName = "Arch_Relief";
        public const string SurroundsName = "Arch_Surrounds";
        public const string FacadeName = "Arch_Facade";
        public const string TrimName = "Arch_Trim";

        const string SM_Pilaster = "SM_Arch_Pilaster";
        const string SM_PilasterBase = "SM_Arch_PilasterBase";
        const string SM_Cornice = "SM_Arch_Cornice";
        const string SM_Belt = "SM_Arch_Belt";
        const string SM_Beam = "SM_Arch_Beam";
        const string SM_Architrave = "SM_Arch_Architrave";
        const string SM_Sill = "SM_Arch_Sill";
        const string SM_Trim = "SM_Arch_Trim";
        const string SM_DoorCornerBlock = "SM_Arch_DoorCornerBlock";

        const float PilasterWidth = 0.36f;
        const float PilasterMinSpacing = 3.5f;
        const float PilasterClearance = 0.2f;
        const float CorniceHeight = 0.30f;
        const float BeltHeight = 0.12f;
        const float DoorSurround = 0.30f;
        const float WindowSurround = 0.20f;
        const float SurroundDepth = 0.06f;
        const float BlockOverlap = 0.01f;
        const float SillThickness = 0.05f;
        const float TrimWidth = 0.34f;
        const float AxisFrameWidth = 0.24f;
        const float FacadeDepth = 0.06f;

        /// <summary>How far room-ID plates must stand off the wall to sit on a door surround.</summary>
        public const float PlateStandOff = SurroundDepth;

        readonly ArtKit m_Kit;
        readonly ArtMaterials m_Mats;

        public ArtArchitecture(ArtKit kit, ArtMaterials mats)
        {
            m_Kit = kit;
            m_Mats = mats;
        }

        /// <summary>One wall's inner face: tangent (u), up, inward normal (n), the face point at u = 0, y = 0.</summary>
        struct Wall
        {
            public WallSide Side;
            public Vector3 Tangent, Inward, Face;
            public float Length;
            public List<Rect> Blocked; // (u, y) rects pilasters and rails must keep clear of
        }

        // ------------------------------------------------------------------------------------------------- entry

        public void Build(Transform roomRoot, RoomLayout room, IEnumerable<SignLayout> signs, Rect? skylightHole)
        {
            Transform geometry = roomRoot.Find(GreyboxRoomBuilder.GeometryName);
            if (room.IsRotatable)
            {
                Emit(geometry, TrimName, RotatableTrims(room), m_Mats.FrameNavy, castShadows: false);
                return;
            }

            List<Wall> walls = Walls(room, signs, roomRoot.position);
            var relief = new PartMeshBuilder();
            var surrounds = new PartMeshBuilder();
            float beltTop = room.windows.Count > 0 ? room.windows.Min(w => w.Bottom) - SillThickness : 1.0f;
            beltTop = Mathf.Max(beltTop, BeltHeight + 0.35f);

            foreach (Wall wall in walls)
            {
                Pilasters(relief, room, wall, beltTop);
                Rail(relief, wall, SM_Cornice, room.size.y - CorniceHeight * 0.5f, CorniceHeight, true);
                Rail(relief, wall, SM_Belt, beltTop - BeltHeight * 0.5f, BeltHeight, false);
                foreach (DoorLayout door in room.doors.Where(d => d.Side == wall.Side)) DoorSurroundMesh(surrounds, relief, wall, door);
                foreach (WindowLayout window in room.windows.Where(w => w.Side == wall.Side)) WindowSurroundMesh(surrounds, relief, wall, window);
            }
            if (room.ceiling) Beams(relief, room, skylightHole);

            Emit(geometry, ReliefName, relief, m_Mats.FrameNavy, castShadows: true);
            Emit(geometry, SurroundsName, surrounds, m_Mats.Wall, castShadows: true);
            Emit(geometry, FacadeName, Facade(room), m_Mats.FrameNavy, castShadows: false);
        }

        void Emit(Transform geometry, string name, PartMeshBuilder b, Material mat, bool castShadows)
        {
            if (b.Triangles == 0) return;
            var go = new GameObject(name);
            go.transform.SetParent(geometry, false);
            go.AddComponent<MeshFilter>().sharedMesh = b.Bake($"{name}_{geometry.parent.name}");
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }

        // ------------------------------------------------------------------------------------------------- walls

        List<Wall> Walls(RoomLayout room, IEnumerable<SignLayout> signs, Vector3 roomPosition)
        {
            var result = new List<Wall>();
            Vector3 s = room.size;
            foreach (WallSide side in new[] { WallSide.North, WallSide.South, WallSide.East, WallSide.West })
            {
                var w = new Wall { Side = side, Blocked = new List<Rect>() };
                switch (side)
                {
                    case WallSide.North: w.Tangent = Vector3.right; w.Inward = Vector3.back; w.Face = Vector3.forward * (s.z * 0.5f); w.Length = s.x; break;
                    case WallSide.South: w.Tangent = Vector3.right; w.Inward = Vector3.forward; w.Face = Vector3.back * (s.z * 0.5f); w.Length = s.x; break;
                    case WallSide.East: w.Tangent = Vector3.forward; w.Inward = Vector3.left; w.Face = Vector3.right * (s.x * 0.5f); w.Length = s.z; break;
                    default: w.Tangent = Vector3.forward; w.Inward = Vector3.right; w.Face = Vector3.left * (s.x * 0.5f); w.Length = s.z; break;
                }
                foreach (DoorLayout d in room.doors.Where(d => d.Side == side))
                {
                    float half = d.width * 0.5f + d.frameThickness + DoorSurround;
                    w.Blocked.Add(Rect.MinMaxRect(d.offset - half, 0f, d.offset + half, d.height + d.frameThickness + DoorSurround + 0.6f));
                }
                foreach (WindowLayout win in room.windows.Where(x => x.Side == side))
                    w.Blocked.Add(Rect.MinMaxRect(win.Min - WindowSurround, win.Bottom - SillThickness, win.Max + WindowSurround, win.Top + WindowSurround));
                foreach (SignLayout sign in signs ?? Enumerable.Empty<SignLayout>())
                    if (SignOnWall(sign, roomPosition, w, out Rect local)) w.Blocked.Add(local);
                result.Add(w);
            }
            return result;
        }

        /// <summary>A sign plate hanging on this wall (within 0.25 m of its face, facing into the room) as a (u, y) rect.</summary>
        static bool SignOnWall(SignLayout sign, Vector3 roomPosition, Wall w, out Rect local)
        {
            local = default;
            Vector3 p = sign.position - roomPosition;
            float off = Vector3.Dot(p - w.Face, w.Inward);
            float u = Vector3.Dot(p, w.Tangent);
            if (off < -0.05f || off > 0.25f || Mathf.Abs(u) > w.Length * 0.5f) return false;
            float margin = sign.letterHeight * 0.7f;
            float hw = (GlyphText.Width(sign.text, sign.letterHeight) + 2f * margin) * 0.5f + 0.1f;
            float hh = (sign.letterHeight + 2f * margin) * 0.5f + 0.1f;
            local = Rect.MinMaxRect(u - hw, p.y - hh, u + hw, p.y + hh);
            return true;
        }

        /// <summary>Wall-local (u along the tangent, y up) point → room-local position, standing <paramref name="proud"/> off the face.</summary>
        static Vector3 P(Wall w, float u, float y, float proud = 0f) => w.Face + w.Tangent * u + Vector3.up * y + w.Inward * proud;

        static bool Free(Wall w, float u0, float u1, float y0, float y1)
        {
            var r = Rect.MinMaxRect(u0, y0, u1, y1);
            return !w.Blocked.Any(b => b.Overlaps(r));
        }

        void Pilasters(PartMeshBuilder b, RoomLayout room, Wall w, float beltTop)
        {
            float half = w.Length * 0.5f, ph = PilasterWidth * 0.5f, need = ph + PilasterClearance;
            float y1 = room.size.y - CorniceHeight;
            var corners = new List<float>();
            foreach (float u in new[] { -half + ph, half - ph })
                if (Free(w, u - ph, u + need, 0f, y1) && Free(w, u - need, u + ph, 0f, y1)) corners.Add(u);
            // Between two neighbouring openings (the columns between windows, C-7), then the 2 m grid from the middle out.
            var spans = w.Blocked.Where(r => r.yMin < y1 && r.yMax > 0f).OrderBy(r => r.xMin).ToList();
            var candidates = new List<float>();
            for (int i = 0; i + 1 < spans.Count; i++)
            {
                float g0 = spans[i].xMax, g1 = spans[i + 1].xMin;
                if (g1 - g0 >= 2f * need) candidates.Add((g0 + g1) * 0.5f);
            }
            var grid = new List<float>();
            for (float u = Mathf.Ceil((-half + 1f) / ArtKit.PanelGrid) * ArtKit.PanelGrid; u < half - 1f + 1e-3f; u += ArtKit.PanelGrid) grid.Add(u);
            candidates.AddRange(grid.OrderBy(Mathf.Abs));

            var accepted = new List<float>();
            foreach (float u in candidates)
            {
                if (!Free(w, u - need, u + need, 0f, y1)) continue;
                if (corners.Any(c => Mathf.Abs(c - u) < 1.8f)) continue;
                if (accepted.Any(a => Mathf.Abs(a - u) < PilasterMinSpacing - 1e-3f)) continue;
                accepted.Add(u);
            }
            accepted.AddRange(corners);

            ArtKit.Module shaft = m_Kit.Get(SM_Pilaster), plinth = m_Kit.Get(SM_PilasterBase);
            float plinthH = plinth.Bounds.size.y;
            foreach (float u in accepted)
            {
                b.Add(shaft, P(w, u, (plinthH + y1) * 0.5f), AxisMap.Raw(w.Tangent), AxisMap.Fitted(Vector3.up, y1 - plinthH, 0f),
                    AxisMap.Raw(w.Inward));
                b.Add(plinth, P(w, u, plinthH * 0.5f), AxisMap.Raw(w.Tangent), AxisMap.Raw(Vector3.up), AxisMap.Raw(w.Inward));
            }
        }

        /// <summary>A horizontal rail (cornice, belt) along the whole wall, cut where an opening or sign is in the way.</summary>
        void Rail(PartMeshBuilder b, Wall w, string module, float yCentre, float height, bool fullLength)
        {
            ArtKit.Module m = m_Kit.Get(module);
            float half = w.Length * 0.5f;
            float y0 = yCentre - height * 0.5f, y1 = yCentre + height * 0.5f;
            var cuts = w.Blocked.Where(r => r.yMin < y1 && r.yMax > y0).Select(r => (r.xMin, r.xMax)).OrderBy(c => c.xMin).ToList();
            float cursor = -half;
            var spans = new List<(float, float)>();
            foreach (var (c0, c1) in cuts)
            {
                if (c0 > cursor) spans.Add((cursor, Mathf.Min(c0, half)));
                cursor = Mathf.Max(cursor, c1);
            }
            if (cursor < half) spans.Add((cursor, half));
            foreach (var (u0, u1) in spans)
            {
                if (u1 - u0 < 0.05f) continue;
                // Module x = up, y = along the wall, z = proud.
                b.Add(m, P(w, (u0 + u1) * 0.5f, yCentre), AxisMap.Raw(Vector3.up), AxisMap.Fitted(w.Tangent, u1 - u0, 0f),
                    AxisMap.Raw(w.Inward));
            }
        }

        /// <summary>
        /// Door casing (2026-12-15 ch1 door pass): wall-coloured architrave legs and head between Navy blocks that tie
        /// the door to the room's pilaster system: a pilaster plinth at the foot of each leg and a corner block with a
        /// square boss at each top corner. Blocks overlap the legs / head by <see cref="BlockOverlap"/> and the frame
        /// by the same, so every abutting end dies inside a block (no coplanar faces).
        /// </summary>
        void DoorSurroundMesh(PartMeshBuilder b, PartMeshBuilder navy, Wall w, DoorLayout d)
        {
            ArtKit.Module m = m_Kit.Get(SM_Architrave);
            ArtKit.Module plinth = m_Kit.Get(SM_PilasterBase), corner = m_Kit.Get(SM_DoorCornerBlock);
            float inner = d.width * 0.5f + d.frameThickness, top = d.height + d.frameThickness;
            float plinthH = plinth.Bounds.size.y, blockW = DoorSurround + 2f * BlockOverlap;
            float legY0 = plinthH - BlockOverlap, legY1 = top + BlockOverlap;
            foreach (float sign in new[] { -1f, 1f })
            {
                float u = d.offset + sign * (inner + DoorSurround * 0.5f);
                // Opening side (+x of the module) towards the door.
                b.Add(m, P(w, u, (legY0 + legY1) * 0.5f), AxisMap.Fitted(-sign * w.Tangent, DoorSurround, 0.03f),
                    AxisMap.Fitted(Vector3.up, legY1 - legY0, 0f), AxisMap.Raw(w.Inward));
                navy.Add(plinth, P(w, u, plinthH * 0.5f), AxisMap.Fitted(w.Tangent, blockW, 0.03f), AxisMap.Raw(Vector3.up),
                    AxisMap.Raw(w.Inward));
                navy.Add(corner, P(w, u, top + DoorSurround * 0.5f), AxisMap.Fitted(w.Tangent, blockW, 0.03f),
                    AxisMap.Fitted(Vector3.up, blockW, 0.03f), AxisMap.Raw(w.Inward));
            }
            b.Add(m, P(w, d.offset, top + DoorSurround * 0.5f), AxisMap.Fitted(Vector3.down, DoorSurround, 0.03f),
                AxisMap.Fitted(w.Tangent, 2f * inner, 0f), AxisMap.Raw(w.Inward));
        }

        void WindowSurroundMesh(PartMeshBuilder surround, PartMeshBuilder relief, Wall w, WindowLayout win)
        {
            ArtKit.Module m = m_Kit.Get(SM_Architrave);
            float y0 = win.Bottom, y1 = win.Top;
            foreach (float sign in new[] { -1f, 1f })
            {
                float u = sign < 0f ? win.Min - WindowSurround * 0.5f : win.Max + WindowSurround * 0.5f;
                surround.Add(m, P(w, u, (y0 + y1) * 0.5f), AxisMap.Fitted(-sign * w.Tangent, WindowSurround, 0.03f),
                    AxisMap.Fitted(Vector3.up, y1 - y0, 0f), AxisMap.Raw(w.Inward));
            }
            surround.Add(m, P(w, win.offset, y1 + WindowSurround * 0.5f), AxisMap.Fitted(Vector3.down, WindowSurround, 0.03f),
                AxisMap.Fitted(w.Tangent, win.Max - win.Min + 2f * WindowSurround, 0f), AxisMap.Raw(w.Inward));
            // Navy ledge under the window, as wide as the surround.
            relief.Add(m_Kit.Get(SM_Sill), P(w, win.offset, y0 - SillThickness * 0.5f), AxisMap.Raw(Vector3.up),
                AxisMap.Fitted(w.Tangent, win.Max - win.Min + 2f * WindowSurround, 0f), AxisMap.Raw(w.Inward));
        }

        // ------------------------------------------------------------------------------------------------- ceiling

        void Beams(PartMeshBuilder b, RoomLayout room, Rect? skylight)
        {
            ArtKit.Module beam = m_Kit.Get(SM_Beam);
            Vector3 s = room.size;
            var hatches = room.doors.Where(d => d.Side == WallSide.Ceiling).Select(d =>
            {
                float hx = d.width * 0.5f + d.frameThickness + 0.1f;
                return Rect.MinMaxRect(d.offset - hx, d.offsetZ - hx, d.offset + hx, d.offsetZ + hx);
            }).ToList();
            bool alongX = s.x >= s.z; // the long axis; transverse beams cross the short span
            float longHalf = (alongX ? s.x : s.z) * 0.5f, shortHalf = (alongX ? s.z : s.x) * 0.5f;
            Vector3 longDir = alongX ? Vector3.right : Vector3.forward, shortDir = alongX ? Vector3.forward : Vector3.right;
            float y = s.y;

            void Span(float at, bool transverse)
            {
                float half = transverse ? shortHalf : longHalf;
                Vector3 runDir = transverse ? shortDir : longDir, acrossDir = transverse ? longDir : shortDir;
                // Cut round hatches (beams must never hang over a hole the player looks through).
                float cursor = -half;
                var cuts = new List<(float, float)>();
                foreach (Rect h in hatches)
                {
                    float a0 = transverse ? (alongX ? h.xMin : h.yMin) : (alongX ? h.yMin : h.xMin);
                    float a1 = transverse ? (alongX ? h.xMax : h.yMax) : (alongX ? h.yMax : h.xMax);
                    if (at < a0 || at > a1) continue;
                    float r0 = transverse ? (alongX ? h.yMin : h.xMin) : (alongX ? h.xMin : h.yMin);
                    float r1 = transverse ? (alongX ? h.yMax : h.xMax) : (alongX ? h.xMax : h.yMax);
                    cuts.Add((r0, r1));
                }
                foreach (var (c0, c1) in cuts.OrderBy(c => c.Item1).Append((half, half)))
                {
                    if (c0 - cursor > 0.05f)
                    {
                        Vector3 centre = acrossDir * at + runDir * ((cursor + c0) * 0.5f) + Vector3.up * y;
                        // Secondary (longitudinal) beams are 80 % as deep: no coplanar bottoms where beams cross.
                        b.Add(beam, centre, AxisMap.Raw(acrossDir), AxisMap.Fitted(runDir, c0 - cursor, 0f),
                            AxisMap.Raw(Vector3.down * (transverse ? 1f : 0.8f)));
                    }
                    cursor = Mathf.Max(cursor, c1);
                }
            }

            for (float a = Mathf.Ceil((-longHalf + 0.9f) / ArtKit.PanelGrid) * ArtKit.PanelGrid; a < longHalf - 0.9f + 1e-3f; a += ArtKit.PanelGrid)
                Span(a, true);
            // Longitudinal beams make coffers in rooms at least 6 m across.
            if (shortHalf * 2f >= 5.9f)
                for (float a = Mathf.Ceil((-shortHalf + 0.9f) / ArtKit.PanelGrid) * ArtKit.PanelGrid; a < shortHalf - 0.9f + 1e-3f; a += ArtKit.PanelGrid)
                    Span(a, false);
        }

        // ------------------------------------------------------------------------------------------------- outside

        /// <summary>Navy parapet, base band and pilasters on the outer faces, kept off the windows.</summary>
        PartMeshBuilder Facade(RoomLayout room)
        {
            var b = new PartMeshBuilder();
            float t = room.wallThickness;
            Vector3 s = room.size;
            float top = s.y + (room.ceiling ? t : 0f);
            foreach (WallSide side in new[] { WallSide.North, WallSide.South, WallSide.East, WallSide.West })
            {
                Vector3 outward, tangent;
                float dist, length;
                switch (side)
                {
                    case WallSide.North: outward = Vector3.forward; tangent = Vector3.right; dist = s.z * 0.5f + t; length = s.x + 2f * t; break;
                    case WallSide.South: outward = Vector3.back; tangent = Vector3.right; dist = s.z * 0.5f + t; length = s.x + 2f * t; break;
                    case WallSide.East: outward = Vector3.right; tangent = Vector3.forward; dist = s.x * 0.5f + t; length = s.z + 2f * t; break;
                    default: outward = Vector3.left; tangent = Vector3.forward; dist = s.x * 0.5f + t; length = s.z + 2f * t; break;
                }
                // N/S bands run the full outer width; E/W ones stop at the N/S bands' inner faces (no z-fighting).
                float runLength = side == WallSide.North || side == WallSide.South ? length + 2f * FacadeDepth : length;
                Vector3 face = outward * (dist + FacadeDepth * 0.5f);
                var holes = room.windows.Where(w => w.Side == side).Select(w => Rect.MinMaxRect(w.Min - 0.15f, w.Bottom - 0.15f, w.Max + 0.15f, w.Top + 0.15f))
                    .Concat(room.doors.Where(d => d.Side == side).Select(d =>
                        Rect.MinMaxRect(d.offset - d.width * 0.5f - d.frameThickness - 0.1f, -t, d.offset + d.width * 0.5f + d.frameThickness + 0.1f,
                            d.height + d.frameThickness + 0.1f))).ToList();

                void Band(float y0, float y1)
                {
                    float cursor = -runLength * 0.5f;
                    foreach (Rect h in holes.Where(h => h.yMin < y1 && h.yMax > y0).OrderBy(h => h.xMin).Append(Rect.MinMaxRect(runLength * 0.5f, 0, runLength * 0.5f, 0)))
                    {
                        if (h.xMin - cursor > 0.05f)
                            b.Box(face + tangent * ((cursor + h.xMin) * 0.5f) + Vector3.up * ((y0 + y1) * 0.5f),
                                Abs(tangent * (h.xMin - cursor) + Vector3.up * (y1 - y0) + outward * FacadeDepth));
                        cursor = Mathf.Max(cursor, h.xMax);
                    }
                }
                Band(top - 0.35f, top + 0.06f);   // parapet cap, a touch above the roof
                Band(-t, 0.45f);                   // base band over the floor slab edge
                for (float u = -length * 0.5f + 0.2f; u < length * 0.5f; u += 4f)
                {
                    var r = Rect.MinMaxRect(u - 0.2f, 0.45f, u + 0.2f, top - 0.35f);
                    if (holes.Any(h => h.Overlaps(r))) continue;
                    b.Box(face + tangent * u + Vector3.up * r.center.y, Abs(tangent * 0.4f + Vector3.up * r.height + outward * FacadeDepth));
                }
            }
            return b;
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        // ------------------------------------------------------------------------------------------------- rotatable

        /// <summary>
        /// Flush edge trims (≤ 3 cm) round every inner face of a rotatable cube, clipped round door openings, identical
        /// on all six faces so whichever face becomes the floor looks the same.
        /// </summary>
        PartMeshBuilder RotatableTrims(RoomLayout room)
        {
            var b = new PartMeshBuilder();
            ArtKit.Module trim = m_Kit.Get(SM_Trim);
            Vector3 s = room.size, pivot = room.LocalPivot;
            Vector3 axis = RoomRotationMath.AxisVector(room.rotation.Axis);
            // Inner frame line: halfway between the safety band's edge line and the edge trim, never over the band
            // (its lines flash Signal Red when a turn is refused and must stay visible).
            float edgeHalf = s.x * 0.5f;
            float bandHalf = RoomRotationMath.BandHalfWidth(s.x, room.rotation.safetyMargin, GreyboxRoomSolver.DefaultBandEyeHeight)
                             - RoomRotationMath.BandPaintInset;
            float lineLo = bandHalf + 0.1f, lineHi = edgeHalf - TrimWidth;
            bool innerLines = lineHi - lineLo >= AxisFrameWidth + 0.1f;
            float innerAt = (lineLo + lineHi) * 0.5f;
            foreach (Vector3 n in new[] { Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
            {
                // Face basis: u, v span the face; inward = -n.
                Vector3 u = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 v = Vector3.Cross(n, u);
                float hn = Mathf.Abs(Vector3.Dot(s, n)) * 0.5f, hu = Mathf.Abs(Vector3.Dot(s, u)) * 0.5f, hv = Mathf.Abs(Vector3.Dot(s, v)) * 0.5f;
                Vector3 face = pivot + n * hn;
                var holes = new List<Rect>();
                foreach (DoorLayout d in room.doors)
                {
                    Bounds cut = DoorCutInner(room, d);
                    if (Vector3.Dot(OutwardOf(d), n) < 0.5f) continue;
                    Vector3 c = cut.center - pivot;
                    float cu = Vector3.Dot(c, u), cv = Vector3.Dot(c, v);
                    float eu = Mathf.Abs(Vector3.Dot(cut.extents, Abs(u))), ev = Mathf.Abs(Vector3.Dot(cut.extents, Abs(v)));
                    holes.Add(Rect.MinMaxRect(cu - eu - 0.02f, cv - ev - 0.02f, cu + eu + 0.02f, cv + ev + 0.02f));
                }
                float w = TrimWidth;
                // Edges along u run full length; edges along v stop short of the u-trims (no coplanar overlap).
                foreach (float sv in new[] { -1f, 1f })
                    Strip(b, trim, face, -n, u, v, -hu, hu, sv * (hv - w * 0.5f), holes, alongU: true);
                foreach (float su in new[] { -1f, 1f })
                    Strip(b, trim, face, -n, u, v, -hv + w, hv - w, su * (hu - w * 0.5f), holes, alongU: false);
                // The two faces the axis pierces never turn into floor or ceiling, and a square centred on the axis looks the
                // same after every quarter turn: an inner frame round the axis disc (C-11's nested frames).
                if (!innerLines) continue;
                if (Mathf.Abs(Vector3.Dot(n, axis)) < 0.5f)
                {
                    // Rotating faces: two lines parallel to the axis at the same inset, continuing the axis-face frames
                    // round the room (a quarter turn maps them onto each other); clear of the safety band.
                    float r = innerAt + AxisFrameWidth * 0.5f, fw = AxisFrameWidth;
                    bool axisAlongU = Mathf.Abs(Vector3.Dot(u, axis)) > 0.5f;
                    foreach (float sd in new[] { -1f, 1f })
                        if (axisAlongU) Strip(b, trim, face, -n, u, v, -hu + w, hu - w, sd * (r - fw * 0.5f), holes, alongU: true, width: fw);
                        else Strip(b, trim, face, -n, u, v, -hv + w, hv - w, sd * (r - fw * 0.5f), holes, alongU: false, width: fw);
                }
                else
                {
                    float r = innerAt + AxisFrameWidth * 0.5f, fw = AxisFrameWidth;
                    foreach (float sv in new[] { -1f, 1f })
                        Strip(b, trim, face, -n, u, v, -r, r, sv * (r - fw * 0.5f), holes, alongU: true, width: fw);
                    foreach (float su in new[] { -1f, 1f })
                        Strip(b, trim, face, -n, u, v, -r + fw, r - fw, su * (r - fw * 0.5f), holes, alongU: false, width: fw);
                }
            }
            return b;
        }

        static void Strip(PartMeshBuilder b, ArtKit.Module trim, Vector3 face, Vector3 inward, Vector3 u, Vector3 v,
            float from, float to, float at, List<Rect> holes, bool alongU, float width = TrimWidth)
        {
            float w = width * 0.5f;
            var cuts = holes.Where(h => alongU ? (h.yMin < at + w && h.yMax > at - w) : (h.xMin < at + w && h.xMax > at - w))
                .Select(h => alongU ? (h.xMin, h.xMax) : (h.yMin, h.yMax)).OrderBy(c => c.Item1).ToList();
            float cursor = from;
            foreach (var (c0, c1) in cuts.Append((to, to)))
            {
                float end = Mathf.Min(c0, to);
                if (end - cursor > 0.05f)
                {
                    Vector3 runDir = alongU ? u : v, acrossDir = alongU ? v : u;
                    Vector3 centre = face + acrossDir * at + runDir * ((cursor + end) * 0.5f);
                    b.Add(trim, centre, AxisMap.Fitted(acrossDir, width, 0.01f), AxisMap.Fitted(runDir, end - cursor, 0f), AxisMap.Raw(inward));
                }
                cursor = Mathf.Max(cursor, c1);
            }
        }

        static Vector3 OutwardOf(DoorLayout d)
        {
            switch (d.Side)
            {
                case WallSide.North: return Vector3.forward;
                case WallSide.South: return Vector3.back;
                case WallSide.East: return Vector3.right;
                case WallSide.West: return Vector3.left;
                case WallSide.Ceiling: return Vector3.up;
                default: return Vector3.down;
            }
        }

        /// <summary>The opening plus its frame, as a room-local box (the solver's door cut, SYS-24 aware).</summary>
        static Bounds DoorCutInner(RoomLayout room, DoorLayout d) => GreyboxRoomSolver.DoorCut(room, d);
    }
}
