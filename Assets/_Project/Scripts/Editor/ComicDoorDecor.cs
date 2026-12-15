using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Comic_v3 doors and panels for chapter 3 (user 2026-11-13: "doors don't read as doors"; ArtBible
    /// Chapter3_Comic_Direction.md). Presentation only (renderers and one animator, never a collider); every gameplay
    /// object and name stays.
    /// <list type="bullet">
    /// <item>Fixed / Reconfigurable doors: the solver's frame pieces (<c>DoorFrame_&lt;socket&gt;_*</c>, the CONNECT flash
    /// targets) become a casing, Navy (Fixed) or Signal Red (Reconfigurable), with a wooden lining facing the opening;
    /// wall doors also get a lintel cap and two ink corner blocks (named <c>DoorFrame_&lt;socket&gt;_Cap / _Corner*</c>, so they
    /// flash with the casing). Two wooden leaves with raised panels, a handle and hinges fill the 2.2 m opening while
    /// the door is closed (sealed, or connected but unpowered); while it is passable they swing outward beyond the
    /// wall plane (<see cref="ComicDoorLeaves"/>), so nothing stands in the room and the bright membrane fills the
    /// opening. Floor / ceiling hatches: the same with planked trapdoor leaves.</item>
    /// <item>Fold panels: a sheet of paper with one diagonal crease (the folded half a shade darker, a Signal-red folded
    /// corner) instead of the dashed vertical crease that read as a double door. Named <c>FoldPanel_&lt;socket&gt;_*</c>, so
    /// RoomGraphManager shows it exactly while the panel is sealed and the FOLD selection flash reaches it.</item>
    /// <item>Rotating rooms: the safety band is invisible until a rejected turn flashes it red; its edge lines are
    /// reduced to short ticks where they meet the face edges; the centre lines are gone.</item>
    /// </list>
    /// </summary>
    public static class ComicDoorDecor
    {
        public const string LeavesPrefix = "ComicDoor_";
        public const float LeafThickness = 0.045f, LeafRecess = 0.03f, OpenDegrees = 90f;
        /// <summary>Leaf swing (s): the membrane is drawn once the leaves are fully open (user 2026-11-13: ~0.4 s).</summary>
        public const float SwingSeconds = 0.4f, VestibuleDepth = 1.3f;
        /// <summary>Safety band edge stripe: width on each of the two faces at a cube edge, lift off the face (m).</summary>
        public const float EdgeStripeWidth = 0.06f, EdgeStripeLift = 0.004f;
        public const string EdgeStripePrefix = "BandEdge_";

        public static int Apply(LevelBuildContext ctx, Func<string, Material> mat)
        {
            RoomGraph initial = RoomGraph.FromLayout(ctx.Level);
            int doors = 0;
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                if (room.IsExterior || !ctx.Rooms.TryGetValue(room.roomId, out Transform root)) continue;
                Transform geometry = root.Find(GreyboxRoomBuilder.GeometryName);
                Transform sockets = root.Find(GreyboxRoomBuilder.DoorSocketsName);
                if (geometry == null || sockets == null) continue;
                foreach (DoorLayout door in room.doors)
                {
                    Transform s = sockets.Find(door.socketId);
                    if (s == null) continue;
                    if (door.IsFold) { FoldSheet(geometry, s, room, door, mat); continue; }
                    if (door.IsCut) { CutSheet(geometry, s, room, door, mat); continue; }
                    Casing(geometry, s, room, door, mat, ctx.Level);
                    bool open = !initial.IsSealed(door.socketId) && initial.IsTraversable(door.socketId);
                    Leaves(geometry, s, room, door, mat, open);
                    doors++;
                }
                if (room.IsRotatable) QuietBand(geometry, room);
            }
            return doors;
        }

        /// <summary>Another room's shell overlaps the space just above a roof point (stacked rooms): no roof marker there.</summary>
        static bool RoomAbove(LevelLayout level, RoomLayout self, Vector3 roofWorld, float halfSpan, float height)
        {
            var region = new Bounds(roofWorld + Vector3.up * (height * 0.5f), new Vector3(2f * halfSpan, height, 2f * halfSpan));
            foreach (RoomLayout other in level.rooms)
            {
                if (other == self || other.IsExterior) continue;
                float t = other.wallThickness;
                Vector3 p = other.position, sz = other.size;
                var b = new Bounds(p + Vector3.up * (sz.y * 0.5f), new Vector3(sz.x + 2f * t, sz.y + 2f * t, sz.z + 2f * t));
                if (b.Intersects(region)) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------------------------------ frame of a door

        /// <summary>Socket frame in the Geometry's space: origin = threshold midpoint on the wall centre plane, z out.</summary>
        static (Vector3 o, Quaternion r) SocketFrame(Transform geometry, Transform s)
        {
            Vector3 f = geometry.InverseTransformDirection(s.forward), u = geometry.InverseTransformDirection(s.up);
            return (geometry.InverseTransformPoint(s.position), Quaternion.LookRotation(f, u));
        }

        static void Casing(Transform geometry, Transform s, RoomLayout room, DoorLayout door, Func<string, Material> mat, LevelLayout level)
        {
            var (o, r) = SocketFrame(geometry, s);
            Vector3 up = r * Vector3.up, outward = r * Vector3.forward, right = r * Vector3.right;
            Vector3 openingCentre = o + up * (door.height * 0.5f);
            Material casing = mat(door.IsReconfigurable ? "CasingRed" : "CasingNavy");
            string prefix = $"DoorFrame_{door.socketId}_";
            int normalAxis = Dominant(outward);
            foreach (Transform piece in geometry.Cast<Transform>().Where(t => t.name.StartsWith(prefix, StringComparison.Ordinal)).ToList())
            {
                if (!piece.TryGetComponent(out MeshFilter mf) || !piece.TryGetComponent(out MeshRenderer mr)) continue;
                Vector3 d = openingCentre - piece.localPosition;
                int k = -1;
                float best = -1f;
                for (int a = 0; a < 3; a++)
                    if (a != normalAxis && Mathf.Abs(d[a]) > best) { best = Mathf.Abs(d[a]); k = a; }
                mf.sharedMesh = LinedCube(k, d[k] >= 0f ? 1 : -1, piece.localScale[k]);
                mr.sharedMaterial = casing;
            }
            if (door.IsHatch)
            {
                // Playtest 2026-12-07 ("the far Q-1 red mark is easy to miss"): seen from above (ch3 F3: Q's roof from E's
                // window, ~33 m), a red ceiling hatch was a dark notch with a hairline of red. A broad red collar on the
                // roof's outer face makes it read as a red door from afar. Fixed rooms only (a rotating cube keeps its
                // flush hatch frames); no collider.
                if (door.IsReconfigurable && !room.IsRotatable && s.forward.y > 0.9f)
                {
                    const float collar = 0.4f, proud = 0.05f, post = 0.3f, postHeight = 1.2f;
                    float tt = room.wallThickness, ww = door.width, hh = door.height;
                    Vector3 roof = o + outward * (tt * 0.5f + proud * 0.5f) + up * (hh * 0.5f);
                    if (RoomAbove(level, room, geometry.TransformPoint(roof), ww * 0.5f + collar + 0.5f, postHeight + 0.3f)) return;
                    string name = $"HatchRoofCollar_{door.socketId}_";
                    foreach (int side in new[] { -1, 1 })
                    {
                        Box(geometry, name + (side < 0 ? "A" : "B"), roof + up * (side * (hh * 0.5f + collar * 0.5f)), r,
                            new Vector3(ww + 2f * collar, collar, proud), casing);
                        Box(geometry, name + (side < 0 ? "L" : "R"), roof + right * (side * (ww * 0.5f + collar * 0.5f)), r,
                            new Vector3(collar, hh, proud), casing);
                    }
                    // ...and a red post at one corner (away from the open leaves): the collar is foreshortened at a shallow view, the post is not
                    Box(geometry, name + "Post", roof + outward * (postHeight * 0.5f - proud * 0.5f)
                        - right * (ww * 0.5f + collar * 0.5f) - up * (hh * 0.5f + collar * 0.5f), r,
                        new Vector3(post, post, postHeight), casing);
                }
                return;
            }

            // Casing details (2026-12-15 ch2 door pass, ligne claire): plinth blocks at the foot, casing-coloured corner
            // blocks with a cream diamond boss (the ink blocks read as holes), a cream frieze between the head and a
            // deeper cap. All above 2.2 m or outside the opening (no clearance concern). Every piece keeps the
            // DoorFrame_<socket>_ prefix, so it flashes with the casing and hides with a concealed door. Depths (proud
            // of each wall face) all differ, and every abutting end dies inside a larger piece: no coplanar faces.
            float f = door.frameThickness, t = room.wallThickness, w = door.width, h = door.height;
            Material cream = mat("Plate");
            const float gap = 0.004f, plinthH = 0.30f, plinthOut = 0.05f, block = 0.06f;
            const float friezeH = 0.06f, capH = 0.09f, capOver = 0.10f;
            foreach (int side in new[] { -1, 1 })
            {
                string lr = side < 0 ? "L" : "R";
                float x0 = w * 0.5f + gap;                         // opening-side face, 4 mm behind the jamb's
                float px1 = w * 0.5f + f + plinthOut;
                Box(geometry, prefix + "Plinth" + lr, o + up * (plinthH * 0.5f) + right * (side * (x0 + px1) * 0.5f), r,
                    new Vector3(px1 - x0, plinthH, t + 0.14f), casing);
                float bx1 = w * 0.5f + f + block + gap, by0 = h + gap, by1 = h + f + block + gap;
                Vector3 bc = o + up * ((by0 + by1) * 0.5f) + right * (side * (x0 + bx1) * 0.5f);
                Box(geometry, prefix + "Corner" + lr, bc, r, new Vector3(bx1 - x0, by1 - by0, t + 0.15f), casing);
                Box(geometry, prefix + "Corner" + lr + "_Boss", bc, r * Quaternion.Euler(0f, 0f, 45f),
                    new Vector3(0.085f, 0.085f, t + 0.18f), cream);
            }
            float fy0 = h + f - gap, fy1 = h + f + friezeH + 0.005f;
            Box(geometry, prefix + "Frieze", o + up * ((fy0 + fy1) * 0.5f), r, new Vector3(w + 0.04f, fy1 - fy0, t + 0.11f), cream);
            Box(geometry, prefix + "Cap", o + up * (h + f + friezeH + capH * 0.5f), r,
                new Vector3(w + 2f * (f + capOver), capH, t + 0.19f), casing);
        }

        static int Dominant(Vector3 v)
        {
            Vector3 a = new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
            return a.x >= a.y && a.x >= a.z ? 0 : a.y >= a.z ? 1 : 2;
        }

        static readonly Dictionary<string, Mesh> s_Lined = new Dictionary<string, Mesh>();

        /// <summary>A unit cube whose face (axis k, sign) is the wooden lining (vertex colour R = alt), moved 2 mm toward
        /// the opening so it never z-fights the compiled reveal.</summary>
        static Mesh LinedCube(int k, int sign, float scaleK)
        {
            float push = 0.002f / Mathf.Max(scaleK, 1e-3f);
            string key = $"{k}{sign}{push:0.00000}";
            if (s_Lined.TryGetValue(key, out Mesh cached) && cached != null) return cached;
            var b = new MeshBuild(1);
            Vector3 lo = -0.5f * Vector3.one, hi = 0.5f * Vector3.one;
            if (sign > 0) hi[k] += push; else lo[k] -= push;
            b.BoxBounds(0, lo, hi, k, sign);
            Mesh mesh = b.Build($"Comic_Casing_{key}");
            s_Lined[key] = mesh;
            return mesh;
        }

        // ------------------------------------------------------------------------------------------ leaves

        static void Leaves(Transform geometry, Transform s, RoomLayout room, DoorLayout door, Func<string, Material> mat, bool open)
        {
            var (o, r) = SocketFrame(geometry, s);
            var root = new GameObject(LeavesPrefix + door.socketId);
            root.transform.SetParent(geometry, false);
            root.transform.localPosition = o;
            root.transform.localRotation = r;
            float t = room.wallThickness, w = door.width, h = door.height;
            float hingeZ = -t * 0.5f + LeafRecess + LeafThickness;   // the leaves' outer face (z out of the room)
            float leafW = w * 0.5f - 0.006f, leafH = h - 0.012f;
            var hinges = new List<Transform>();
            var angles = new List<float>();
            Material[] mats = { mat("DoorWood"), mat(door.IsHatch ? "Ink" : "DoorBrass") };
            foreach (int side in new[] { -1, 1 })
            {
                var hinge = new GameObject($"{LeavesPrefix}{door.socketId}_Hinge{(side < 0 ? "L" : "R")}").transform;
                hinge.SetParent(root.transform, false);
                hinge.localPosition = new Vector3(side * (w * 0.5f - 0.002f), 0.006f, hingeZ);
                var leaf = new GameObject($"{LeavesPrefix}{door.socketId}_Leaf{(side < 0 ? "L" : "R")}");
                leaf.transform.SetParent(hinge, false);
                leaf.AddComponent<MeshFilter>().sharedMesh = LeafMesh(-side, leafW, leafH, door.IsHatch);
                var mr = leaf.AddComponent<MeshRenderer>();
                mr.sharedMaterials = mats;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                hinges.Add(hinge);
                angles.Add(side < 0 ? -OpenDegrees : OpenDegrees);
            }
            var anim = root.AddComponent<ComicDoorLeaves>();
            anim.socketId = door.socketId;
            anim.hinges = hinges.ToArray();
            anim.openDegrees = angles.ToArray();
            anim.seconds = SwingSeconds;
            Transform film = geometry.Find(GreyboxRoomBuilder.MembranePrefix + door.socketId);
            anim.membrane = film != null ? film.GetComponent<Renderer>() : null;
            anim.vestibule = Vestibule(root.transform, door, room, mat("MembraneOffline"), mat("Vestibule"));
            anim.SetOpen(open ? 1f : 0f);
        }

        /// <summary>
        /// The dark passage the leaves swing into (socket space, beyond the wall's outer face): five inward-facing
        /// flat navy faces, a little larger than the opening so the open leaves lie along its sides. Drawn only while
        /// the leaves move (<see cref="ComicDoorLeaves"/>): closed, the leaves hide it; open, the membrane does.
        /// Three outline ids so every inner corner is inked: back = <paramref name="back"/> (submesh 0), sides =
        /// <paramref name="walls"/>' base id, floor / ceiling = its alt id (submesh 1).
        /// </summary>
        static Renderer Vestibule(Transform root, DoorLayout door, RoomLayout room, Material back, Material walls)
        {
            float t = room.wallThickness, hw = door.width * 0.5f + 0.06f, h = door.height + 0.04f;
            float z0 = t * 0.5f + 0.002f, z1 = z0 + VestibuleDepth;
            var b = new MeshBuild(2);
            Vector3 c = new Vector3(0f, h * 0.5f - 0.02f, (z0 + z1) * 0.5f);
            float d = (z1 - z0) * 0.5f;
            b.Quad(0, new Vector3(0f, c.y, z1), new Vector3(hw, 0f, 0f), new Vector3(0f, h * 0.5f, 0f), Vector3.back, false);
            b.Quad(1, new Vector3(-hw, c.y, c.z), new Vector3(0f, 0f, d), new Vector3(0f, h * 0.5f, 0f), Vector3.right, false);
            b.Quad(1, new Vector3(hw, c.y, c.z), new Vector3(0f, 0f, d), new Vector3(0f, h * 0.5f, 0f), Vector3.left, false);
            b.Quad(1, new Vector3(0f, -0.02f, c.z), new Vector3(hw, 0f, 0f), new Vector3(0f, 0f, d), Vector3.up, true);
            b.Quad(1, new Vector3(0f, h - 0.02f, c.z), new Vector3(hw, 0f, 0f), new Vector3(0f, 0f, d), Vector3.down, true);
            var go = new GameObject($"{LeavesPrefix}{door.socketId}_Vestibule");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = b.Build($"Comic_Vestibule_{door.socketId}");
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = new[] { back, walls };
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        static readonly Dictionary<string, Mesh> s_Leaves = new Dictionary<string, Mesh>();

        /// <summary>
        /// One leaf in hinge space: x from the hinge toward the opening centre (dir = ±1), y up from the threshold, z out of
        /// the room (the leaf body is z ∈ [−thickness, 0], its room face at −thickness). Submesh 0 = wood (alt = raised
        /// panels / battens), 1 = iron (handle, hinges).
        /// </summary>
        static Mesh LeafMesh(int dir, float lw, float lh, bool hatch)
        {
            string key = $"{dir}_{lw:0.000}_{lh:0.000}_{hatch}";
            if (s_Leaves.TryGetValue(key, out Mesh cached) && cached != null) return cached;
            var b = new MeshBuild(2);
            float T = LeafThickness;
            Vector3 X(float x, float y, float z) => new Vector3(dir * x, y, z);
            void Slab(int sub, float x0, float x1, float y0, float y1, float z0, float z1, bool alt)
                => b.Box(sub, X((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, y1 - y0, z1 - z0), alt);

            Slab(0, 0f, lw, 0f, lh, -T, 0f, false);
            const float relief = 0.014f;
            if (!hatch)
            {
                // two raised panels on the room face, a slim one at the top
                float m = 0.17f;
                Slab(0, m, lw - m, 0.22f, lh * 0.47f, -T - relief, -T, true);
                Slab(0, m, lw - m, lh * 0.47f + 0.16f, lh - 0.22f, -T - relief, -T, true);
                // handle near the meeting edge (standoff + grip), hinges at the hinge edge
                float hx = lw - 0.12f;
                Slab(1, hx - 0.02f, hx + 0.02f, 1.02f, 1.06f, -T - 0.035f, -T, false);
                Slab(1, hx - 0.02f, hx + 0.02f, 0.86f, 1.06f, -T - 0.055f, -T - 0.035f, false);
                foreach (float y in new[] { 0.32f, lh - 0.42f })
                    Slab(1, 0.0f, 0.05f, y, y + 0.16f, -T - 0.012f, -T + 0.002f, false);
                // brass kick plate under the lower panel (2026-12-15)
                Slab(1, 0.07f, lw - 0.05f, 0.04f, 0.17f, -T - 0.006f, -T, false);
            }
            else
            {
                // trapdoor: planks (thin alt grooves) and two cross battens, a ring pull
                for (int i = 1; i < 4; i++)
                {
                    float x = lw * i / 4f;
                    Slab(0, x - 0.008f, x + 0.008f, 0.02f, lh - 0.02f, -T - 0.002f, -T, true);
                }
                foreach (float y in new[] { 0.32f, lh - 0.48f })
                    Slab(0, 0.06f, lw - 0.06f, y, y + 0.16f, -T - relief, -T, true);
                float hx = lw - 0.2f;
                Slab(1, hx - 0.09f, hx + 0.09f, lh * 0.5f - 0.015f, lh * 0.5f + 0.015f, -T - 0.02f, -T, false);
                Slab(1, hx - 0.015f, hx + 0.015f, lh * 0.5f - 0.09f, lh * 0.5f + 0.09f, -T - 0.02f, -T, false);
                foreach (float y in new[] { 0.36f, lh - 0.44f })
                    Slab(1, 0.0f, 0.18f, y + 0.04f, y + 0.08f, -T - relief - 0.006f, -T - relief, false);
            }
            Mesh mesh = b.Build($"Comic_Leaf_{key}");
            s_Leaves[key] = mesh;
            return mesh;
        }

        // ------------------------------------------------------------------------------------------ fold sheet

        static void FoldSheet(Transform geometry, Transform s, RoomLayout room, DoorLayout door, Func<string, Material> mat)
        {
            string id = door.socketId;
            // the solver's panel box and dashed crease stay (names, toggling, flash) but no longer draw
            foreach (Transform piece in geometry.Cast<Transform>())
                if (piece.name == $"FoldPanel_{id}" || piece.name.StartsWith($"FoldPanel_{id}_Crease_", StringComparison.Ordinal))
                    Hide(piece);

            var (o, r) = SocketFrame(geometry, s);
            float t = room.wallThickness, w = door.width, h = door.height;
            Vector3 centre = o + (r * Vector3.up) * (h * 0.5f);
            // a sheet filling the opening (room face 1 cm behind the inner wall face) folded along the diagonal from
            // the bottom-left to the top-right corner: the lower-right half tilts 6 cm into the wall (the alt tone)
            var b = new MeshBuild(1);
            float zf = -t * 0.5f + 0.01f, zb = t * 0.5f - 0.01f, dip = 0.06f;
            Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
            Vector3 bl = P(-w * 0.5f, -h * 0.5f, zf), tr = P(w * 0.5f, h * 0.5f, zf), tl = P(-w * 0.5f, h * 0.5f, zf);
            Vector3 br = P(w * 0.5f, -h * 0.5f, zf + dip);
            b.Tri(0, bl, tl, tr, Vector3.back, false);
            b.Tri(0, bl, tr, br, Vector3.Cross(tr - bl, br - bl).normalized, true);
            // back of the sheet (the outside face) and its edges
            b.Quad(0, P(0f, 0f, zb), new Vector3(w * 0.5f, 0f, 0f), new Vector3(0f, h * 0.5f, 0f), Vector3.forward, false);
            var sheet = new GameObject($"FoldPanel_{id}_Sheet");
            sheet.transform.SetParent(geometry, false);
            sheet.transform.localPosition = centre;
            sheet.transform.localRotation = r;
            sheet.AddComponent<MeshFilter>().sharedMesh = b.Build($"Comic_FoldSheet_{id}");
            var mr = sheet.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat("Paper");
            mr.shadowCastingMode = ShadowCastingMode.Off;

            // the folded-back top-left corner, red underside showing (the panel is a thing you act on)
            var cb = new MeshBuild(1);
            float c = 0.42f;
            Vector3 a0 = P(-w * 0.5f, h * 0.5f - c, zf - 0.006f), a1 = P(-w * 0.5f + c, h * 0.5f, zf - 0.006f);
            Vector3 a2 = P(-w * 0.5f + c, h * 0.5f - c, zf - 0.012f);
            cb.Tri(0, a0, a1, a2, Vector3.back, false);
            var corner = new GameObject($"FoldPanel_{id}_Corner");
            corner.transform.SetParent(geometry, false);
            corner.transform.localPosition = centre;
            corner.transform.localRotation = r;
            corner.AddComponent<MeshFilter>().sharedMesh = cb.Build($"Comic_FoldCorner_{id}");
            var cr = corner.AddComponent<MeshRenderer>();
            cr.sharedMaterial = mat("FrameRed");
            cr.shadowCastingMode = ShadowCastingMode.Off;

            var edge = new GameObject($"FoldPanel_{id}_Relief");
            edge.transform.SetParent(geometry, false);
            edge.transform.localPosition = centre;
            edge.transform.localRotation = r;
            var relief = edge.AddComponent<ComicPaperEdge>();
            edge.GetComponent<MeshRenderer>().sharedMaterial =
                GreyboxLevelStyle.GetOrCreateShaderMaterial(ComicLevelStyle.MaterialPrefix + "Crease", "NullSpace/Opening/Enamel");
            edge.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            relief.Configure(id, w, h, zf);
            FoldOpenLook(geometry, id, centre, r, t, w, h, mat);
            FoldGlow(geometry, id, centre, r, t, w, h, corner.transform);
        }

        public const float FoldEar = 0.42f, FoldEarLift = 0.07f, FoldCreaseDash = 0.12f, FoldCreaseGap = 0.08f, FoldCreaseInk = 0.024f;
        public const string FoldGlowPrefix = "ComicFoldGlow_";

        /// <summary>
        /// 2026-11-19 playtest (finale F3): a folded (open) panel read as a red door: the player tried CONNECT on it
        /// three times. The open state now stays paper: the frame bars (<c>FoldFrame_&lt;socket&gt;_Left / Right / Top /
        /// Bottom</c>, shown only while folded) are the sheet's cream instead of Signal Red, a dashed ink crease runs along
        /// them, and the four corners of the sheet stay folded back into the opening as dog-ears (the paper's darker back
        /// showing, the top-left one red like the sealed sheet's corner), their tips curled a few centimetres into the room.
        /// Named <c>FoldFrame_&lt;socket&gt;_*</c>, so RoomGraphManager shows them exactly while the panel is folded and the
        /// FOLD selection flash reaches them. Renderers only, no collider.
        /// </summary>
        static void FoldOpenLook(Transform geometry, string id, Vector3 centre, Quaternion r, float t, float w, float h, Func<string, Material> mat)
        {
            Material paper = mat("Paper");
            foreach (Transform piece in geometry.Cast<Transform>().ToList())
                if (piece.name.StartsWith($"FoldFrame_{id}_", StringComparison.Ordinal) && piece.TryGetComponent(out MeshRenderer pr))
                    pr.sharedMaterial = paper;

            float zf = -t * 0.5f;
            // dashed crease along the middle of the 8 cm frame bars, on the room face
            var crease = new MeshBuild(1);
            float cx = w * 0.5f - 0.04f, cy = h * 0.5f - 0.04f, zc = zf - 0.003f;
            void Side(Vector2 a, Vector2 b)
            {
                float len = (b - a).magnitude;
                int n = Mathf.Max(1, Mathf.FloorToInt((len + FoldCreaseGap) / (FoldCreaseDash + FoldCreaseGap)));
                float used = n * FoldCreaseDash + (n - 1) * FoldCreaseGap, start = (len - used) * 0.5f;
                Vector2 dir = (b - a) / len;
                for (int i = 0; i < n; i++)
                {
                    Vector2 c = a + dir * (start + i * (FoldCreaseDash + FoldCreaseGap) + FoldCreaseDash * 0.5f);
                    var size = new Vector3(Mathf.Abs(dir.x) > 0.5f ? FoldCreaseDash : FoldCreaseInk, Mathf.Abs(dir.y) > 0.5f ? FoldCreaseDash : FoldCreaseInk, 0.004f);
                    crease.Box(0, new Vector3(c.x, c.y, zc), size, false);
                }
            }
            Side(new Vector2(-cx, cy), new Vector2(cx, cy));
            Side(new Vector2(-cx, -cy), new Vector2(cx, -cy));
            Side(new Vector2(-cx, -cy), new Vector2(-cx, cy));
            Side(new Vector2(cx, -cy), new Vector2(cx, cy));
            Part(geometry, $"FoldFrame_{id}_Crease", centre, r, crease.Build($"Comic_FoldCrease_{id}"), mat("Ink"));

            // dog-ears: each sheet corner K folded over the line between the points FoldEar from it along both edges; the
            // folded triangle (the paper's back, alt tone) points into the opening, its tip curled toward the room
            var ears = new MeshBuild(1);
            var redEar = new MeshBuild(1);
            float ze = zf - 0.006f;
            foreach (int sx in new[] { -1, 1 })
            foreach (int sy in new[] { -1, 1 })
            {
                var k = new Vector3(sx * w * 0.5f, sy * h * 0.5f, ze);
                Vector3 a = k - new Vector3(sx * FoldEar, 0f, 0f), b = k - new Vector3(0f, sy * FoldEar, 0f);
                Vector3 tip = a + b - k;
                tip.z -= FoldEarLift;
                // two facets: a flat band at the fold, then the curled tip (one shade step via alt)
                Vector3 a2 = Vector3.Lerp(a, tip, 0.45f), b2 = Vector3.Lerp(b, tip, 0.45f);
                a2.z = b2.z = ze - FoldEarLift * 0.25f;
                MeshBuild target = sx < 0 && sy > 0 ? redEar : ears;
                Vector3 n1 = Vector3.Cross(b - a, a2 - a).normalized;
                if (n1.z > 0f) n1 = -n1;
                target.Tri(0, a, b, b2, n1, true);
                target.Tri(0, a, b2, a2, n1, true);
                Vector3 n2 = Vector3.Cross(b2 - a2, tip - a2).normalized;
                if (n2.z > 0f) n2 = -n2;
                target.Tri(0, a2, b2, tip, n2, false);
            }
            Part(geometry, $"FoldFrame_{id}_Ears", centre, r, ears.Build($"Comic_FoldEars_{id}"), paper);
            Part(geometry, $"FoldFrame_{id}_EarRed", centre, r, redEar.Build($"Comic_FoldEarRed_{id}"), mat("FrameRed"));
        }

        /// <summary>
        /// The beam rim (<see cref="ComicFoldGlow"/>): a sun-yellow band round the opening on the room face, drawn only
        /// while a light beam touches the panel (and as a flash when it arrives). Not a FoldPanel / FoldFrame part:
        /// it shows whether the panel is folded or not.
        /// </summary>
        static void FoldGlow(Transform geometry, string id, Vector3 centre, Quaternion r, float t, float w, float h, Transform corner)
        {
            Material glow = GreyboxLevelStyle.GetOrCreateShaderMaterial(ComicLevelStyle.MaterialPrefix + "FoldGlow", ComicLevelStyle.ShaftShader);
            glow.SetColor("_Color", new Color(ComicBeamDecor.CoreTint.r, ComicBeamDecor.CoreTint.g, ComicBeamDecor.CoreTint.b, 1f));
            glow.SetShaderPassEnabled("NullSpaceInkMask", false);
            var band = new MeshBuild(1);
            float z = -t * 0.5f - 0.012f, o = 0.16f, i = 0.02f;
            float ox = w * 0.5f + o, oy = h * 0.5f + o, ix = w * 0.5f - i, iy = h * 0.5f - i;
            // four quads: top and bottom full width, sides between them
            band.Quad(0, new Vector3(0f, (oy + iy) * 0.5f, z), new Vector3(ox, 0f, 0f), new Vector3(0f, (oy - iy) * 0.5f, 0f), Vector3.back, false);
            band.Quad(0, new Vector3(0f, -(oy + iy) * 0.5f, z), new Vector3(ox, 0f, 0f), new Vector3(0f, (oy - iy) * 0.5f, 0f), Vector3.back, false);
            band.Quad(0, new Vector3((ox + ix) * 0.5f, 0f, z), new Vector3((ox - ix) * 0.5f, 0f, 0f), new Vector3(0f, iy, 0f), Vector3.back, false);
            band.Quad(0, new Vector3(-(ox + ix) * 0.5f, 0f, z), new Vector3((ox - ix) * 0.5f, 0f, 0f), new Vector3(0f, iy, 0f), Vector3.back, false);
            var go = new GameObject(FoldGlowPrefix + id);
            go.transform.SetParent(geometry, false);
            go.transform.localPosition = centre;
            go.transform.localRotation = r;
            go.AddComponent<MeshFilter>().sharedMesh = band.Build($"Comic_FoldGlow_{id}");
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = glow;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.enabled = false;
            var c = go.AddComponent<ComicFoldGlow>();
            c.socketId = id;
            c.rim = mr;
            c.corner = corner;
            c.tint = ComicBeamDecor.BeamTint;
        }

        // ------------------------------------------------------------------------------------------ cut sheet

        public const float CutDashLength = 0.18f, CutDashGap = 0.1f, CutDashInset = 0.16f, CutInk = 0.05f;

        /// <summary>
        /// Comic_v4 cut panels: a paper sheet over the opening (room face) with a dashed ink cut line round it and a
        /// Signal-red pair of scissors on the line (the panel is a thing you act on, as the fold sheet's red corner).
        /// Named <c>CutPanel_&lt;socket&gt;_*</c>, so RoomGraphManager hides them with the panel once it is cut; the
        /// solver's panel box, dashes and scissors keep their names but no longer draw. The opened edge
        /// (<c>CutEdge_&lt;socket&gt;_*</c>, shown once cut) becomes cut paper: the sheet's cream, inked.
        /// </summary>
        static void CutSheet(Transform geometry, Transform s, RoomLayout room, DoorLayout door, Func<string, Material> mat)
        {
            string id = door.socketId;
            foreach (Transform piece in geometry.Cast<Transform>().ToList())
            {
                if (piece.name == $"CutPanel_{id}" || piece.name.StartsWith($"CutPanel_{id}_", StringComparison.Ordinal)) Hide(piece);
                else if (piece.name.StartsWith($"CutEdge_{id}_", StringComparison.Ordinal) && piece.TryGetComponent(out Renderer er))
                    er.sharedMaterial = PaperUnlit(mat);
            }
            var (o, r) = SocketFrame(geometry, s);
            float t = room.wallThickness, w = door.width, h = door.height;
            Vector3 centre = o + (r * Vector3.up) * (h * 0.5f);
            float zf = -t * 0.5f - 0.004f;

            var sheet = new MeshBuild(1);
            // A shallow return along the lower and right edges shows the paper stack.
            // Use the sheet's second ink, well outside the live cut. The three faces
            // share their edges, so no floating decal or coplanar shadow can shimmer.
            const float rim = .055f, recess = .018f;
            float right = w * .5f, top = h * .5f;
            sheet.Quad(0, new Vector3(-rim * .5f, rim * .5f, zf), new Vector3(right - rim*.5f, 0, 0),
                new Vector3(0, top - rim*.5f, 0), Vector3.back, false);
            Vector3 outer = new Vector3(right, -top, zf + recess);
            Vector3 inner = new Vector3(right-rim, -top+rim, zf);
            void Return(Vector3 a, Vector3 b)
            {
                Vector3 normal = Vector3.Cross(b-a, inner-a).normalized;
                if (normal.z > 0) normal = -normal;
                sheet.Tri(0, a, b, inner, normal, true);
                sheet.Tri(0, inner, b, outer, normal, true);
            }
            Return(new Vector3(right-rim, top, zf), new Vector3(right, top, zf + recess));
            Return(new Vector3(-right, -top+rim, zf), new Vector3(-right, -top, zf + recess));
            Part(geometry, $"CutPanel_{id}_Sheet", centre, r, sheet.Build($"Comic_CutSheet_{id}"), PaperUnlit(mat));

            // 2026-11-19 playtest: the hold progress is drawn on the paper (ComicCutProgress): the dashed line is one
            // closed path starting at the scissors; while held, the cut part becomes a dark slit and the scissors ride it
            float zl = zf - 0.003f, hx = w * 0.5f - CutDashInset, hy = h * 0.5f - CutDashInset;
            const float scissorsAlong = 0.78f;   // Comic_v4 gap 5: from the top-left corner of the line
            var progress = new GameObject($"CutProgress_{id}").AddComponent<ComicCutProgress>();
            progress.transform.SetParent(geometry, false);
            progress.transform.localPosition = centre;
            progress.transform.localRotation = r;
            progress.socketId = id;
            progress.half = new Vector2(hx, hy);
            progress.lineZ = zl;
            progress.startAlongTop = scissorsAlong;

            var dashMesh = new Mesh { name = $"Comic_CutDashes_{id}" };
            ComicCutProgress.BuildStrips(dashMesh, progress.RestDashes(), CutInk, zl);
            GameObject dashes = Part(geometry, $"CutPanel_{id}_Dashes", centre, r, dashMesh, mat("Ink"));
            var slitMesh = new Mesh { name = $"Comic_CutSlit_{id}" };
            ComicCutProgress.BuildStrips(slitMesh, new List<(Vector2, Vector2)>(), ComicCutProgress.SlitWidth, zl);
            GameObject slit = Part(geometry, $"CutPanel_{id}_Slit", centre, r, slitMesh, mat("MembraneOffline"));
            progress.dashes = dashes.GetComponent<MeshFilter>();
            progress.slit = slit.GetComponent<MeshFilter>();

            // scissors (about 1 m long, so it reads from across the room): a root on the line at the cut point, +x =
            // the cutting direction, and two halves (blade + ring handle) that snip about the pivot
            var root = new GameObject($"CutPanel_{id}_Scissors").transform;
            root.SetParent(geometry, false);
            root.localPosition = centre;
            root.localRotation = r;
            var halves = new Transform[2];
            foreach (int side in new[] { -1, 1 })
            {
                var sc = new MeshBuild(1);
                Vector3 pivot = Vector3.zero;
                // blade: a long thin triangle from the pivot toward +x, opening by ±12°
                float ang = side * 12f * Mathf.Deg2Rad;
                Vector3 along = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f), across = new Vector3(-along.y, along.x, 0f);
                sc.Tri(0, pivot - along * 0.08f + across * 0.06f, pivot - along * 0.08f - across * 0.06f, pivot + along * 0.6f, Vector3.back, false);
                // handle ring behind the pivot (an octagon ring of quads)
                Vector3 hc = pivot - along * 0.3f + across * (side * 0.05f);
                const int seg = 10;
                for (int i = 0; i < seg; i++)
                {
                    float a0 = 2f * Mathf.PI * i / seg, a1 = 2f * Mathf.PI * (i + 1) / seg;
                    Vector3 Ring(float rr, float aa) => hc + new Vector3(Mathf.Cos(aa) * rr, Mathf.Sin(aa) * rr * 0.8f, 0f);
                    Vector3 p0 = Ring(0.17f, a0), p1 = Ring(0.17f, a1), p2 = Ring(0.1f, a1), p3 = Ring(0.1f, a0);
                    sc.Tri(0, p0, p1, p2, Vector3.back, false);
                    sc.Tri(0, p0, p2, p3, Vector3.back, false);
                }
                GameObject half = Part(root, $"CutPanel_{id}_Scissors{(side < 0 ? "B" : "A")}", Vector3.zero, Quaternion.identity,
                    sc.Build($"Comic_CutScissors{(side < 0 ? "B" : "A")}_{id}"), mat("FrameRed"));
                halves[side < 0 ? 1 : 0] = half.transform;
            }
            progress.scissors = root;
            progress.bladeA = halves[0];
            progress.bladeB = halves[1];
            progress.Apply(0f, 0f);   // poses the scissors at the start of the line (also the saved pose)
        }

        /// <summary>Comic_v4 gap 4: paper is always the lit cream (a cut sheet in a ceiling read grey-lavender in shade).</summary>
        static Material PaperUnlit(Func<string, Material> mat)
        {
            Material paper = mat("Paper");
            Material m = GreyboxLevelStyle.GetOrCreateShaderMaterial(ComicLevelStyle.MaterialPrefix + "PaperUnlit", ComicLevelStyle.ToonShader);
            m.CopyPropertiesFromMaterial(paper);
            m.SetFloat("_Unlit", 1f);
            return m;
        }

        static GameObject Part(Transform geometry, string name, Vector3 position, Quaternion rotation, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(geometry, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        // ------------------------------------------------------------------------------------------ safety band

        /// <summary>
        /// Comic_v4 (user 2026-11-13): the band fill draws nothing until RoomRotationController's rejection flash sets
        /// its colour (alpha 1); every solver band line (edges and centre) is gone; instead a thin continuous stripe
        /// runs along the twelve cube edges (on both faces at each edge, interrupted at door / panel / aperture
        /// openings), quiet translucent navy. The stripes live under SafetyBand, so the same lookup flashes them red.
        /// The Signal Red axis discs are not drawn (kept as empty stubs: names unchanged).
        /// </summary>
        static void QuietBand(Transform geometry, RoomLayout room)
        {
            Transform band = geometry.Find(GreyboxRoomBuilder.SafetyBandName);
            if (band == null) return;
            Material fill = GreyboxLevelStyle.GetOrCreateShaderMaterial(ComicLevelStyle.MaterialPrefix + "BandFlashOnly", ComicCompiledStyle.BandShader);
            fill.SetColor("_BaseColor", new Color(ComicLevelStyle.Navy.r, ComicLevelStyle.Navy.g, ComicLevelStyle.Navy.b, 0f));
            fill.SetFloat("_Alpha", 0.45f);
            fill.SetFloat("_Spacing", 0.5f);
            fill.SetFloat("_Width", 1f);
            Material stripe = GreyboxLevelStyle.GetOrCreateShaderMaterial(ComicLevelStyle.MaterialPrefix + "BandEdge", ComicCompiledStyle.BandShader);
            stripe.SetColor("_BaseColor", ComicLevelStyle.Navy);
            stripe.SetFloat("_Alpha", 0.9f);
            stripe.SetFloat("_Spacing", 1000f);   // one solid stripe: no hatch period
            stripe.SetFloat("_Width", 1f);
            int fills = 0, dropped = 0;
            foreach (Renderer r in band.GetComponentsInChildren<Renderer>(true))
            {
                // band paint split round an aperture is named Aperture_<id>_Band_* / Aperture_<id>_BandLine_*
                if (r.name.Contains("Band_")) { r.sharedMaterial = fill; fills++; continue; }
                if (!r.name.Contains("BandLine_")) continue;
                r.sharedMaterial = stripe;
                Hide(r.transform);
                dropped++;
            }

            // openings on the cube faces (geometry space, room at its initial pose): door / fold / cut frames,
            // membranes, aperture frames, expanded a little
            var holes = new List<Bounds>();
            foreach (Renderer r in geometry.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                if (n.Contains("Band")) continue;   // band paint, not an opening
                if (!(n.StartsWith("DoorFrame_", StringComparison.Ordinal) || n.StartsWith("FoldFrame_", StringComparison.Ordinal)
                      || n.StartsWith("CutFrame_", StringComparison.Ordinal) || n.StartsWith(GreyboxRoomBuilder.MembranePrefix, StringComparison.Ordinal)
                      || (n.StartsWith("Aperture_", StringComparison.Ordinal) && !n.Contains("_Wall_") && !n.Contains("_Floor") && !n.Contains("_Ceiling"))))
                    continue;
                if (!r.TryGetComponent(out MeshFilter mf) || mf.sharedMesh == null) continue;
                Bounds lb = mf.sharedMesh.bounds;
                var hb = new Bounds(geometry.InverseTransformPoint(r.transform.TransformPoint(lb.center)), Vector3.zero);
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    hb.Encapsulate(geometry.InverseTransformPoint(r.transform.TransformPoint(corner)));
                }
                hb.Expand(0.12f);
                holes.Add(hb);
            }

            float half = room.size.x * 0.5f;
            Vector3 pivot = room.LocalPivot;
            int stripes = 0;
            var report = new System.Text.StringBuilder();
            for (int c = 0; c < 3; c++)                    // the edge runs along axis c
            {
                int a = (c + 1) % 3, b2 = (c + 2) % 3;
                foreach (int sa in new[] { -1, 1 })
                foreach (int sb in new[] { -1, 1 })
                {
                    // two flat strips: one on the face normal to a, one on the face normal to b2
                    foreach (var (face, faceSign, across, acrossSign) in new[] { (a, sa, b2, sb), (b2, sb, a, sa) })
                    {
                        var spans = new List<(float, float)> { (-half, half) };
                        Vector3 probe = pivot;
                        probe[face] += faceSign * half;
                        probe[across] += acrossSign * (half - EdgeStripeWidth * 0.5f);
                        foreach (Bounds hb in holes)
                        {
                            if (Mathf.Abs(probe[face] - hb.center[face]) > hb.extents[face] + 0.05f) continue;
                            if (Mathf.Abs(probe[across] - hb.center[across]) > hb.extents[across] + EdgeStripeWidth) continue;
                            spans = Subtract(spans, hb.min[c] - pivot[c], hb.max[c] - pivot[c]);
                        }
                        var mb = new MeshBuild(1);
                        int pieces = 0;
                        foreach (var (lo, hi) in spans)
                        {
                            if (hi - lo < 0.05f) continue;
                            Vector3 centre = pivot, size = Vector3.zero;
                            centre[face] += faceSign * (half - EdgeStripeLift);
                            centre[across] += acrossSign * (half - EdgeStripeLift - EdgeStripeWidth * 0.5f);
                            centre[c] += (lo + hi) * 0.5f;
                            size[face] = 0.002f;
                            size[across] = EdgeStripeWidth;
                            size[c] = hi - lo;
                            mb.Box(0, centre, size, false);
                            pieces++;
                        }
                        if (report.Length < 2000) report.Append($" {"XYZ"[c]}{sa}{sb}@{"XYZ"[face]}:{spans.Sum(x => x.Item2 - x.Item1):0.0}m/{pieces}");
                        if (pieces == 0) continue;
                        string axisName = "XYZ"[c].ToString();
                        var go = new GameObject($"{EdgeStripePrefix}{axisName}_{(sa < 0 ? "N" : "P")}{(sb < 0 ? "N" : "P")}_{"XYZ"[face]}");
                        go.transform.SetParent(geometry, false);   // built in geometry space,
                        go.transform.SetParent(band, true);        // then kept under SafetyBand (the flash lookup)
                        go.AddComponent<MeshFilter>().sharedMesh = mb.Build($"Comic_BandEdge_{room.roomId}_{go.name}");
                        var mr = go.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = stripe;
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                        mr.receiveShadows = false;
                        stripes++;
                    }
                }
            }
            // the shell lamp tile at the ceiling centre would sit on a ceiling hatch / fold panel there: drop it then
            if (room.doors.Any(d => d.Side == WallSide.Ceiling))
                foreach (Transform lamp in geometry.Cast<Transform>().Where(x => x.name == "Lamp").ToList()) Hide(lamp);
            int discs = 0;
            foreach (Transform disc in geometry.Cast<Transform>().Where(x => x.name.StartsWith("AxisDisc_", StringComparison.Ordinal)))
            {
                Hide(disc);
                discs++;
            }
            Debug.Log($"[ComicDoorDecor] {room.roomId}: safety band {fills} fills flash-only, {dropped} lines dropped, {stripes} edge stripes ({holes.Count} openings cut), {discs} axis discs hidden;{report}");
        }

        static List<(float, float)> Subtract(List<(float, float)> spans, float lo, float hi)
        {
            var o = new List<(float, float)>();
            foreach (var (a, b) in spans)
            {
                if (hi <= a || lo >= b) { o.Add((a, b)); continue; }
                if (lo > a) o.Add((a, lo));
                if (hi < b) o.Add((hi, b));
            }
            return o;
        }

        // ------------------------------------------------------------------------------------------ helpers

        static Mesh s_Empty;

        /// <summary>Stops a renderer drawing while keeping it (name, enabled toggling, flash): an empty mesh. (Renderer
        /// .forceRenderingOff is not saved with the generated scene.)</summary>
        static void Hide(Transform t)
        {
            if (!t.TryGetComponent(out MeshFilter mf)) return;
            if (s_Empty == null) s_Empty = new Mesh { name = "Comic_Hidden" };
            mf.sharedMesh = s_Empty;
        }

        static GameObject Box(Transform parent, string name, Vector3 localPosition, Quaternion rotation, Vector3 size, Material m)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = rotation;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        /// <summary>Flat-shaded mesh with vertex colour R = alt region (SHD_Comic_Toon) and submeshes.</summary>
        sealed class MeshBuild
        {
            readonly List<Vector3> m_V = new List<Vector3>(), m_N = new List<Vector3>();
            readonly List<Color> m_C = new List<Color>();
            readonly List<int>[] m_T;

            public MeshBuild(int submeshes)
            {
                m_T = new List<int>[submeshes];
                for (int i = 0; i < submeshes; i++) m_T[i] = new List<int>();
            }

            static Color Col(bool alt) => alt ? new Color(1f, 0f, 0f, 1f) : new Color(0f, 0f, 0f, 1f);

            /// <summary>Quad centred at c spanning ±e1, ±e2, facing n.</summary>
            public void Quad(int sub, Vector3 c, Vector3 e1, Vector3 e2, Vector3 n, bool alt)
            {
                Vector3 p0 = c - e1 - e2, p1 = c + e1 - e2, p2 = c + e1 + e2, p3 = c - e1 + e2;
                int s = m_V.Count;
                m_V.AddRange(new[] { p0, p1, p2, p3 });
                for (int i = 0; i < 4; i++) { m_N.Add(n.normalized); m_C.Add(Col(alt)); }
                bool front = Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), n) > 0f;
                m_T[sub].AddRange(front ? new[] { s, s + 1, s + 2, s, s + 2, s + 3 } : new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
            }

            public void Tri(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 n, bool alt)
            {
                int s = m_V.Count;
                m_V.AddRange(new[] { a, b, c });
                for (int i = 0; i < 3; i++) { m_N.Add(n.normalized); m_C.Add(Col(alt)); }
                bool front = Vector3.Dot(Vector3.Cross(b - a, c - a), n) > 0f;
                m_T[sub].AddRange(front ? new[] { s, s + 1, s + 2 } : new[] { s, s + 2, s + 1 });
            }

            public void Box(int sub, Vector3 c, Vector3 size, bool alt)
            {
                Vector3 h = size * 0.5f;
                for (int a = 0; a < 3; a++)
                    foreach (int sg in new[] { -1, 1 })
                    {
                        Vector3 n = Vector3.zero; n[a] = sg;
                        Vector3 e1 = Vector3.zero, e2 = Vector3.zero;
                        e1[(a + 1) % 3] = h[(a + 1) % 3];
                        e2[(a + 2) % 3] = h[(a + 2) % 3];
                        Quad(sub, c + n * h[a], e1, e2, n, alt);
                    }
            }

            /// <summary>Box from bounds; the face (altAxis, altSign) carries the alt colour.</summary>
            public void BoxBounds(int sub, Vector3 lo, Vector3 hi, int altAxis, int altSign)
            {
                Vector3 c = (lo + hi) * 0.5f, h = (hi - lo) * 0.5f;
                for (int a = 0; a < 3; a++)
                    foreach (int sg in new[] { -1, 1 })
                    {
                        Vector3 n = Vector3.zero; n[a] = sg;
                        Vector3 e1 = Vector3.zero, e2 = Vector3.zero;
                        e1[(a + 1) % 3] = h[(a + 1) % 3];
                        e2[(a + 2) % 3] = h[(a + 2) % 3];
                        Quad(sub, c + n * h[a], e1, e2, n, a == altAxis && sg == altSign);
                    }
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name, subMeshCount = m_T.Length };
                mesh.SetVertices(m_V);
                mesh.SetNormals(m_N);
                mesh.SetColors(m_C);
                for (int i = 0; i < m_T.Length; i++) mesh.SetTriangles(m_T[i], i);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
