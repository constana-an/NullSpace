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
        public const float TickLength = 0.55f, AxisDiscScale = 0.6f;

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
                    if (door.IsCut) continue;
                    Casing(geometry, s, room, door, mat);
                    bool open = !initial.IsSealed(door.socketId) && initial.IsTraversable(door.socketId);
                    Leaves(geometry, s, room, door, mat, open);
                    doors++;
                }
                if (room.IsRotatable) QuietBand(geometry, room);
            }
            return doors;
        }

        // ------------------------------------------------------------------------------------------ frame of a door

        /// <summary>Socket frame in the Geometry's space: origin = threshold midpoint on the wall centre plane, z out.</summary>
        static (Vector3 o, Quaternion r) SocketFrame(Transform geometry, Transform s)
        {
            Vector3 f = geometry.InverseTransformDirection(s.forward), u = geometry.InverseTransformDirection(s.up);
            return (geometry.InverseTransformPoint(s.position), Quaternion.LookRotation(f, u));
        }

        static void Casing(Transform geometry, Transform s, RoomLayout room, DoorLayout door, Func<string, Material> mat)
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
            if (door.IsHatch) return;

            // lintel cap and ink corner blocks (above 2.2 m: no clearance concern)
            float f = door.frameThickness, t = room.wallThickness, w = door.width, h = door.height;
            Box(geometry, prefix + "Cap", o + up * (h + f + 0.04f), r, new Vector3(w + 2f * f + 0.14f, 0.08f, t + 0.16f), casing);
            foreach (int side in new[] { -1, 1 })
                Box(geometry, prefix + (side < 0 ? "CornerL" : "CornerR"), o + up * (h + f * 0.5f) + right * (side * (w * 0.5f + f * 0.5f)),
                    r, new Vector3(f + 0.004f, f + 0.004f, t + 0.12f), mat("Ink"));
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
            Material[] mats = { mat("DoorWood"), mat("Ink") };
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
            anim.SetOpen(open ? 1f : 0f);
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
        }

        // ------------------------------------------------------------------------------------------ safety band

        /// <summary>
        /// The band fill draws nothing until RoomRotationController's rejection flash sets its colour (alpha 1); the
        /// band edge lines keep only ticks where they meet the face edges; the centre lines are dropped. Renderers and
        /// names stay under SafetyBand, so the flash still finds them.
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
            Material tick = GreyboxLevelStyle.GetOrCreateShaderMaterial(ComicLevelStyle.MaterialPrefix + "BandTick", ComicCompiledStyle.BandShader);
            tick.SetColor("_BaseColor", ComicLevelStyle.Navy);
            tick.SetFloat("_Alpha", 0.55f);
            tick.SetFloat("_Spacing", 0.5f);
            tick.SetFloat("_Width", 1f);
            float half = room.size.x * 0.5f;
            Vector3 pivot = room.LocalPivot;
            int fills = 0, ticks = 0, dropped = 0;
            var report = new System.Text.StringBuilder();
            foreach (Renderer r in band.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name.StartsWith("Band_", StringComparison.Ordinal)) { r.sharedMaterial = fill; fills++; continue; }
                if (!r.name.StartsWith("BandLine_", StringComparison.Ordinal)) continue;
                r.sharedMaterial = tick;
                if (r.name.Contains("_Axis")) { Hide(r.transform); dropped++; continue; }
                Transform p = r.transform;
                Vector3 local = band.InverseTransformPoint(p.position) - pivot; // band is at the geometry origin
                Vector3 size = p.localScale;
                int k = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
                float c0 = local[k] - size[k] * 0.5f, c1 = local[k] + size[k] * 0.5f;
                var keep = new List<(float, float)>();
                foreach (var (lo, hi) in new[] { (-half, -half + TickLength), (half - TickLength, half) })
                {
                    float a = Mathf.Max(lo, c0), b2 = Mathf.Min(hi, c1);
                    if (b2 - a > 1e-3f) keep.Add(((a - local[k]) / size[k], (b2 - local[k]) / size[k]));
                }
                if (report.Length < 1500) report.Append($" {r.name}:k{k} [{c0:0.00},{c1:0.00}] keep{keep.Count};");
                if (keep.Count == 0) { Hide(r.transform); dropped++; continue; }
                ticks++;
                var mb = new MeshBuild(1);
                foreach (var (a, b2) in keep)
                {
                    Vector3 c = Vector3.zero; c[k] = (a + b2) * 0.5f;
                    Vector3 sz = Vector3.one; sz[k] = b2 - a;
                    mb.Box(0, c, sz, false);
                }
                r.GetComponent<MeshFilter>().sharedMesh = mb.Build($"Comic_BandTick_{r.name}");
            }
            // the shell lamp tile at the ceiling centre would sit on a ceiling hatch / fold panel there: drop it then
            if (room.doors.Any(d => d.Side == WallSide.Ceiling))
                foreach (Transform lamp in geometry.Cast<Transform>().Where(x => x.name == "Lamp").ToList()) Hide(lamp);
            // the Signal Red axis discs stay (they mark the turning axes) but smaller: one accent, not a red blotch
            foreach (Transform disc in geometry.Cast<Transform>().Where(x => x.name.StartsWith("AxisDisc_", StringComparison.Ordinal)))
                disc.localScale = new Vector3(disc.localScale.x * AxisDiscScale, disc.localScale.y, disc.localScale.z * AxisDiscScale);
            Debug.Log($"[ComicDoorDecor] {room.roomId}: safety band {fills} fills flash-only, {ticks} edge ticks, {dropped} lines dropped;{report}");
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
