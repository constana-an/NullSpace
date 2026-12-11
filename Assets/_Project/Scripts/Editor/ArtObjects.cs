using System.Collections.Generic;
using System.Linq;
using NullSpace.Rooms;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// S7A art kit for the S7B–S10B parts (ArtBible_v0.2 §11): movable box, tray and pressure plate, block fixtures,
    /// power lamps / signs / cable, exterior facade, gatehouse and path. Decor only: renderers, never colliders; nothing
    /// sticks out of a part's collision box by more than 3 cm, and nothing in a rotatable room by more than 2 cm.
    /// Mesh recipes are plain boxes from <see cref="PartMeshBuilder"/> (too simple to be worth FBX modules), so
    /// sub-mesh 0 is the body material and sub-mesh 1 the accent (normally Navy) unless stated otherwise.
    /// </summary>
    public static class ArtObjects
    {
        // ------------------------------------------------------------------------------------------ part recipes

        static int ThinAxis(Vector3 s) => s.y <= s.x && s.y <= s.z ? 1 : s.x <= s.z ? 0 : 2;
        static Vector3 Axis(int i) => i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward;

        /// <summary>
        /// Twelve arris trims around a box (sub-mesh <paramref name="subMesh"/>): each covers <paramref name="width"/> of
        /// both faces at the edge and stands <paramref name="proud"/> off them.
        /// </summary>
        static void Arrises(PartMeshBuilder b, Vector3 size, float width, float proud, int subMesh)
        {
            Vector3 h = size * 0.5f;
            for (int a = 0; a < 3; a++)
            {
                int p = (a + 1) % 3, q = (a + 2) % 3;
                foreach (float sp in new[] { -1f, 1f })
                foreach (float sq in new[] { -1f, 1f })
                {
                    Vector3 c = Vector3.zero, s = Vector3.zero;
                    float cross = width + proud;
                    c[p] = sp * (h[p] - width * 0.5f + proud * 0.5f);
                    c[q] = sq * (h[q] - width * 0.5f + proud * 0.5f);
                    s[a] = size[a] + 2f * proud;
                    s[p] = cross;
                    s[q] = cross;
                    b.Box(c, s, subMesh);
                }
            }
        }

        /// <summary>Gatehouse (SYS-30): Exterior body, Navy arrises 14 cm wide, 3 cm proud.</summary>
        public static void Gatehouse(PartMeshBuilder b, Vector3 size)
        {
            b.Box(Vector3.zero, size, 0);
            Arrises(b, size, 0.14f, 0.03f, 1);
        }

        /// <summary>
        /// Block fixture (SYS-13 ledge / ridge): wall-plaster body, Navy arrises 1 cm proud whose width follows the block
        /// (a fifth of its smallest side, 6–12 cm), so a 30 cm ridge and a 3 m ledge both read as edged volumes.
        /// </summary>
        public static void Block(PartMeshBuilder b, Vector3 size)
        {
            b.Box(Vector3.zero, size, 0);
            float w = Mathf.Clamp(Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.2f, 0.06f, 0.12f);
            Arrises(b, size, w, 0.01f, 1);
        }

        /// <summary>
        /// Path tile (S10B): Peach glow (sub-mesh 0) set in an 8 cm Navy rim (sub-mesh 1), same 2 cm thickness as the
        /// gameplay tile, so it stays something you walk on.
        /// </summary>
        public static void PathTile(PartMeshBuilder b, Vector3 size)
        {
            int k = ThinAxis(size), u = (k + 1) % 3, v = (k + 2) % 3;
            const float rim = 0.08f;
            Vector3 inner = size;
            inner[u] -= 2f * rim;
            inner[v] -= 2f * rim;
            inner[k] *= 0.9f;
            b.Box(Vector3.zero, inner, 0);
            foreach (int along in new[] { u, v })
            {
                int across = along == u ? v : u;
                foreach (float sgn in new[] { -1f, 1f })
                {
                    Vector3 c = Vector3.zero, s = size;
                    c[across] = sgn * (size[across] * 0.5f - rim * 0.5f);
                    s[across] = rim;
                    b.Box(c, s, 1);
                }
            }
        }

        /// <summary>
        /// Pressure plate surface (SYS-14). The gameplay box lies just behind the tray floor (its room-facing face is
        /// flush with the wall), so the pad grows from that face into the room: a Peach pad 4 mm proud (sub-mesh 0), a
        /// Navy square outline the size of a 1 m box and a small Navy centre square 4 mm above the pad (sub-mesh 1) —
        /// "put the box here". <paramref name="center"/> is the part's room-local centre: the room-facing side is the
        /// one towards the room's middle (walls: towards 0; ceiling / floor slab: by the sign of y, as in Panels).
        /// </summary>
        public static void PlatePad(PartMeshBuilder b, Vector3 size, Vector3 center)
        {
            int k = ThinAxis(size), u = (k + 1) % 3, v = (k + 2) % 3;
            float inward = center[k] > 0f ? -1f : 1f;
            float face = inward * size[k] * 0.5f; // the room-facing face, in part space
            void Slab(Vector3 c, Vector3 s, float from, float thickness, int sub)
            {
                c[k] = face + inward * (from + thickness * 0.5f);
                s[k] = thickness;
                b.Box(c, s, sub);
            }
            // The safety band paint is clipped around trays (GreyboxRoomSolver.AddRotationMarkings), so the pad sits
            // directly on the tray floor.
            const float lift = 0f;
            Slab(Vector3.zero, size, 0f, lift + 0.004f, 0);
            const float mark = 1.04f, line = 0.05f;
            foreach (int along in new[] { u, v })
            {
                int across = along == u ? v : u;
                foreach (float sgn in new[] { -1f, 1f })
                {
                    Vector3 c = Vector3.zero, s = Vector3.zero;
                    c[across] = sgn * (mark * 0.5f - line * 0.5f);
                    s[along] = mark;
                    s[across] = line;
                    Slab(c, s, lift + 0.004f, 0.004f, 1);
                }
            }
            Vector3 dot = Vector3.zero;
            dot[u] = 0.18f;
            dot[v] = 0.18f;
            Slab(Vector3.zero, dot, lift + 0.004f, 0.004f, 1);
        }

        /// <summary>
        /// Movable box (SYS-10), unit cube (the object's scale is its size): a Peach crate body recessed 1.5 cm
        /// (sub-mesh 1) inside a Navy edge frame 11 cm wide (sub-mesh 0). Stays inside the collider.
        /// </summary>
        /// <param name="band">The band round the middle (default). The inverted 1-06 crate has none: with a bright frame,
        /// frame + band drew a four-pane window on each face (decision 2026-12-11).</param>
        public static Mesh Crate(string name, bool band = true)
        {
            var b = new PartMeshBuilder();
            const float frame = 0.11f, recess = 0.015f;
            Arrises(b, Vector3.one, frame, 0f, 0);
            b.Box(Vector3.zero, Vector3.one * (1f - 2f * recess), 1);
            // A Navy band round the middle of the four vertical faces: reads as a crate, and shows the box turning.
            if (band) b.Box(Vector3.zero, new Vector3(1f - 2f * recess + 0.008f, 0.07f, 1f - 2f * recess + 0.008f), 0);
            return b.Bake(name);
        }

        // ------------------------------------------------------------------------------------------ trays

        /// <summary>
        /// Re-meshes the four bars of every tray in the room (built as <see cref="ArtPartRenderer.FallbackMeshSuffix"/>
        /// placeholders): light walls (sub-mesh 0) with the big kit bevel on the plate side and a thin Navy band on the
        /// outer edge of the front face (sub-mesh 1). Navy is kept to that band so a 2 m tray never reads as a door frame.
        /// </summary>
        public static void DecorateTrays(Transform roomRoot, RoomLayout room, ArtKit kit, ArtMaterials mats)
        {
            Transform geometry = roomRoot.Find(GreyboxRoomBuilder.GeometryName);
            foreach (FixtureLayout fixture in room.fixtures)
            {
                if (!fixture.IsTray) continue;
                var g = GreyboxRoomSolver.GetTrayGeometry(room, fixture);
                float frameWidth = fixture.inner + 2f * fixture.rim;
                var bars = new (string suffix, Vector3 center, Vector3 open, Vector3 length, float lengthSize)[]
                {
                    ("Top", g.TopCenter, -g.Vertical, g.Tangent, frameWidth),
                    ("Bottom", g.BottomCenter, g.Vertical, g.Tangent, frameWidth),
                    ("Left", g.LeftCenter, g.Tangent, g.Vertical, fixture.inner),
                    ("Right", g.RightCenter, -g.Tangent, g.Vertical, fixture.inner),
                };
                foreach (var bar in bars)
                {
                    Transform part = geometry.Find($"Fixture_{fixture.id}_{bar.suffix}");
                    if (part == null) continue;
                    var b = new PartMeshBuilder();
                    // Part space = room space translated to the bar centre (parts are posed unrotated).
                    b.Add(kit.Get("SM_DoorFrame_Jamb"), Vector3.zero, AxisMap.Fitted(bar.open, fixture.rim, 0.05f),
                        AxisMap.Fitted(bar.length, bar.lengthSize, 0.05f), AxisMap.Fitted(g.InwardNormal, fixture.depth, 0.025f));
                    // Navy only as a thin band on the outer edge of the front face (the outline pass draws the rest).
                    const float band = 0.035f;
                    Vector3 lip = Abs(bar.open) * band + Abs(bar.length) * (bar.lengthSize + 0.004f) + Abs(g.InwardNormal) * 0.012f;
                    b.Box(g.InwardNormal * (fixture.depth * 0.5f - 0.004f) - bar.open * (fixture.rim * 0.5f - band * 0.5f + 0.002f), lip, 1);
                    part.GetComponent<MeshFilter>().sharedMesh = b.Bake(part.name);
                    part.GetComponent<MeshRenderer>().sharedMaterials = new[] { mats.Ceiling, mats.FrameNavy };
                }
            }
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        // ------------------------------------------------------------------------------------------ rotated door frames

        /// <summary>
        /// SYS-24 wall doors whose up is not world +Y (06 O_01 lies on its side, 05 P_02 too): the part renderer's frame
        /// recipe assumes an upright door (jambs along +Y, lintel cap above, threshold strip at the room floor), which
        /// put the cap 1.25 m off the head and the strip at floor level. Re-mesh the three pieces in the socket's own
        /// axes: kit bars with the big bevel towards the opening, the cap on the head's outer side over both jambs,
        /// the threshold strip at the real sill. Same names, materials and boxes; upright doors are untouched.
        /// </summary>
        public static void FixRotatedDoorFrames(Transform roomRoot, RoomLayout room, ArtKit kit)
        {
            Transform geometry = roomRoot.Find(GreyboxRoomBuilder.GeometryName);
            List<BoxSpec> boxes = null;
            List<SocketSpec> sockets = null;
            foreach (DoorLayout door in room.doors)
            {
                if (door.IsHatch || Mathf.Abs(door.LocalUp.y) > 0.5f) continue;
                boxes ??= GreyboxRoomSolver.SolveBoxes(room);
                sockets ??= GreyboxRoomSolver.SolveSockets(room);
                SocketSpec socket = sockets.First(s => s.SocketId == door.socketId);
                Vector3 up = socket.Rotation * Vector3.up, normal = socket.Rotation * Vector3.forward;
                Vector3 across = Vector3.Cross(normal, up).normalized;
                Vector3 opening = GreyboxRoomSolver.OpeningCenter(room, door);
                foreach (BoxSpec piece in boxes.Where(x => x.Name.StartsWith($"DoorFrame_{door.socketId}_")))
                {
                    Transform part = geometry.Find(piece.Name);
                    if (part == null) continue;
                    bool head = piece.Name.EndsWith("_Head");
                    Vector3 length = head ? across : up;
                    Vector3 side = head ? up : across;
                    Vector3 open = Vector3.Dot(opening - piece.Center, side) >= 0f ? side : -side;
                    float L = Vector3.Dot(Abs(piece.Size), Abs(length)), A = Vector3.Dot(Abs(piece.Size), Abs(side));
                    float D = Vector3.Dot(Abs(piece.Size), Abs(normal));
                    var b = new PartMeshBuilder();
                    b.Add(kit.Get(head ? "SM_DoorFrame_Head" : "SM_DoorFrame_Jamb"), Vector3.zero, AxisMap.Fitted(open, A, 0.05f),
                        AxisMap.Fitted(length, L, 0.05f), AxisMap.Fitted(normal, D, 0.025f));
                    if (head)
                    {
                        // Cap: module x = its height (along the door's up), on the side away from the opening.
                        ArtKit.Module cap = kit.Get("SM_DoorFrame_HeadCap");
                        b.Add(cap, -open * (A * 0.5f - cap.Bounds.extents.x), AxisMap.Raw(-open),
                            AxisMap.Fitted(across, L + 2f * A, 0.02f), AxisMap.Fitted(normal, D + 0.05f, 0.02f));
                        ArtKit.Module sill = kit.Get("SM_DoorFrame_Sill");
                        Vector3 sillAt = opening - up * (door.height * 0.5f) + up * sill.Bounds.extents.x - piece.Center;
                        sillAt -= normal * Vector3.Dot(sillAt, normal); // on the head's centre plane
                        b.Add(sill, sillAt, AxisMap.Raw(up), AxisMap.Fitted(across, L, 0.01f), AxisMap.Fitted(normal, D, 0.01f));
                    }
                    part.GetComponent<MeshFilter>().sharedMesh = b.Bake(piece.Name);
                }
            }
        }

        // ------------------------------------------------------------------------------------------ facade

        /// <summary>
        /// Exterior cell (SYS-30): the walkable slab is the building's outer wall. Its panels switch to the Exterior
        /// plaster, and a flat (≤ 1.4 cm) overlay draws the building: a Navy border (parapet / corners), a Navy storey
        /// line every 4 m, and a grid of painted windows (Navy frame, dusk-glass pane, two mullions) that keeps clear
        /// of the path, the door and its gatehouse. Nothing here has a collider; the player walks over it.
        /// </summary>
        public static void BuildFacade(Transform roomRoot, RoomLayout room, ArtMaterials mats)
        {
            Transform geometry = roomRoot.Find(GreyboxRoomBuilder.GeometryName);
            Transform floor = geometry.Find("Floor");
            if (floor == null) return;
            floor.GetComponent<MeshRenderer>().sharedMaterials = new[] { mats.Exterior, mats.Exterior };

            BoxSpec slab = GreyboxRoomSolver.SolveBoxes(room).First(x => x.Name == "Floor");
            int k = ThinAxis(slab.Size);
            Vector3 nK = Axis(k) * (slab.Center[k] > 0f ? -1f : 1f); // into the cell
            float surface = slab.Center[k] + nK[k] * slab.Size[k] * 0.5f;
            // In-plane axes: u horizontal (x or z), v the other one (y for a wall-like slab).
            int u = k == 1 ? 0 : (k == 0 ? 2 : 0), v = k == 1 ? 2 : 1;
            float u0 = -room.size[u] * 0.5f, u1 = room.size[u] * 0.5f;
            // Room-local y runs 0..height (pivot on the floor); x and z are centred.
            float v0 = v == 1 ? 0f : -room.size[v] * 0.5f, v1 = v == 1 ? room.size[v] : room.size[v] * 0.5f;

            var b = new PartMeshBuilder();
            void Paint(float a0, float a1, float c0, float c1, float proud, int sub)
            {
                Vector3 c = Vector3.zero, s = Vector3.zero;
                c[u] = (a0 + a1) * 0.5f;
                c[v] = (c0 + c1) * 0.5f;
                c[k] = surface + nK[k] * proud * 0.5f;
                s[u] = a1 - a0;
                s[v] = c1 - c0;
                s[k] = proud;
                b.Box(c, s, sub);
            }

            // Keep-outs in facade (u, v) coordinates: path tiles, doors (+ gatehouse footprint), with a margin.
            var keepOut = new List<Rect>();
            foreach (PathLayout path in room.paths)
            {
                float hw = path.width * 0.5f + 0.6f;
                keepOut.Add(Rect.MinMaxRect(Mathf.Min(path.from[u], path.to[u]) - hw, Mathf.Min(path.from[v], path.to[v]) - hw,
                    Mathf.Max(path.from[u], path.to[u]) + hw, Mathf.Max(path.from[v], path.to[v]) + hw));
            }
            foreach (DoorLayout door in room.doors)
            {
                Vector3 c = GreyboxRoomSolver.OpeningCenter(room, door);
                float r = GreyboxRoomSolver.GatehouseFace * 0.5f + 1.2f;
                keepOut.Add(Rect.MinMaxRect(c[u] - r, c[v] - r, c[u] + r, c[v] + r));
            }

            const float border = 0.4f, line = 0.22f, storey = 4f, proud = 0.008f;
            Paint(u0, u1, v0, v0 + border, proud, 1);
            Paint(u0, u1, v1 - border, v1, proud, 1);
            Paint(u0, u0 + border, v0 + border, v1 - border, proud, 1);
            Paint(u1 - border, u1, v0 + border, v1 - border, proud, 1);
            for (float y = v0 + storey; y < v1 - 1f; y += storey)
                Paint(u0 + border, u1 - border, y - line * 0.5f, y + line * 0.5f, proud, 1);

            // Windows: 1.4 × 2.2 m, centred in each storey, one every 3 m across.
            const float ww = 1.4f, wh = 2.2f, fr = 0.08f, bay = 3f;
            int bays = Mathf.FloorToInt((u1 - u0 - 2f * border) / bay);
            float firstU = (u0 + u1) * 0.5f - (bays - 1) * bay * 0.5f;
            for (float y = v0; y + storey <= v1 + 0.01f; y += storey)
            {
                float cy = y + storey * 0.5f;
                for (int i = 0; i < bays; i++)
                {
                    float cx = firstU + i * bay;
                    var rect = Rect.MinMaxRect(cx - ww * 0.5f, cy - wh * 0.5f, cx + ww * 0.5f, cy + wh * 0.5f);
                    if (keepOut.Any(r => r.Overlaps(rect))) continue;
                    Paint(rect.xMin + fr, rect.xMax - fr, rect.yMin + fr, rect.yMax - fr, 0.006f, 2);
                    Paint(rect.xMin, rect.xMax, rect.yMin, rect.yMin + fr, 0.014f, 1);
                    Paint(rect.xMin, rect.xMax, rect.yMax - fr, rect.yMax, 0.014f, 1);
                    Paint(rect.xMin, rect.xMin + fr, rect.yMin + fr, rect.yMax - fr, 0.014f, 1);
                    Paint(rect.xMax - fr, rect.xMax, rect.yMin + fr, rect.yMax - fr, 0.014f, 1);
                    foreach (float m in new[] { -1f / 6f, 1f / 6f })
                    {
                        float mx = cx + m * ww;
                        Paint(mx - 0.025f, mx + 0.025f, rect.yMin + fr, rect.yMax - fr, 0.011f, 1);
                    }
                }
            }

            var go = new GameObject("Facade");
            go.transform.SetParent(geometry, false);
            go.AddComponent<MeshFilter>().sharedMesh = b.Bake($"Facade_{room.roomId}");
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new[] { mats.Exterior, mats.FrameNavy, mats.FacadeWindow };
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    /// <summary>
    /// S7A look of the SYS-35 power display (placement stays in <see cref="PowerIndicatorDecor"/>): frame lamps are a
    /// Navy housing with a lens (Peach when powered, Navy→Ivory "dead glass" when not); signs are the room-plate
    /// vocabulary (Navy plate, single-sided) with the powered door drawn as a glyph in its own frame colour (Navy
    /// border on Ivory for Fixed, Signal Red for Reconfigurable) under a lens of the same look. Then a Signal Red cable
    /// (a 6 cm strip on the surfaces, no collider) runs from each tray to the frame it powers — or, when the door is in
    /// another room, to the sign beside the tray.
    /// </summary>
    public sealed class ArtPowerLook : IPowerIndicatorLook
    {
        public const string CablePrefix = "PowerCable_";
        const float CableWidth = 0.06f, CableThickness = 0.004f;
        /// <summary>Lift off the surface: over the safety band paint and its lines (≤ 1.4 cm) in rotatable rooms.</summary>
        const float CableLift = 0.003f, CableLiftRotatable = 0.016f;
        const float ApproachLength = 0.2f;

        readonly ArtKit m_Kit;
        readonly ArtMaterials m_Mats;

        public ArtPowerLook(ArtKit kit, ArtMaterials mats)
        {
            m_Kit = kit;
            m_Mats = mats;
        }

        public Material Lit => m_Mats.PowerLampOn;
        public Material Unlit => m_Mats.PowerLampOff;

        public Renderer BuildLamp(GameObject lamp, DoorLayout door)
        {
            // Lamp space: its back (z = +LampDepth/2) on the inner face of the frame head; y = door up, head centre at 0.
            // Wall door heads carry the kit's lintel cap on their upper half (2.5 cm proud), so the lamp sits on the
            // lower half and stands 1 cm further out than the cap.
            float back = PowerIndicatorDecor.LampDepth * 0.5f;
            float y = door.IsHatch ? 0f : -0.025f;
            var housing = new GameObject("Housing");
            housing.transform.SetParent(lamp.transform, false);
            var hb = new PartMeshBuilder();
            hb.Box(new Vector3(0f, y, back - 0.0175f), new Vector3(0.52f, 0.1f, 0.035f));
            housing.AddComponent<MeshFilter>().sharedMesh = hb.Bake("PowerLampHousing");
            var hr = housing.AddComponent<MeshRenderer>();
            hr.sharedMaterial = m_Mats.FrameNavy;
            hr.shadowCastingMode = ShadowCastingMode.Off;

            var lb = new PartMeshBuilder();
            lb.Box(new Vector3(0f, y, back - 0.035f - 0.005f), new Vector3(0.44f, 0.065f, 0.01f));
            lamp.AddComponent<MeshFilter>().sharedMesh = lb.Bake("PowerLampLens");
            var lens = lamp.AddComponent<MeshRenderer>();
            lens.sharedMaterial = Unlit;
            lens.shadowCastingMode = ShadowCastingMode.Off;
            return lens;
        }

        public Renderer BuildSign(Transform sign, DoorLayout target)
        {
            // Sign space: +z into the surface; the surface is at z = +SignDepth/2. Plate back on the surface.
            float surface = PowerIndicatorDecor.SignDepth * 0.5f;
            ArtKit.Module plate = m_Kit.Get("SM_SignPlate");
            float size = PowerIndicatorDecor.SignSize;
            var board = new GameObject("Board");
            board.transform.SetParent(sign, false);
            var b = new PartMeshBuilder();
            b.Add(plate, Vector3.forward * surface, AxisMap.Fitted(Vector3.right, size, 0.01f), AxisMap.Fitted(Vector3.up, size, 0.01f),
                AxisMap.Raw(Vector3.back));
            board.AddComponent<MeshFilter>().sharedMesh = b.Bake("PowerSignBoard");
            var br = board.AddComponent<MeshRenderer>();
            br.sharedMaterial = m_Mats.SignPlate;
            br.shadowCastingMode = ShadowCastingMode.Off;

            // Door glyph in the indicated door's own frame colour (Ivory stands in for Navy on the Navy plate).
            float front = surface - plate.Bounds.size.z - 0.004f;
            Material glyph = target.IsReconfigurable ? m_Mats.FrameRed : m_Mats.SignLetters;
            // Same child names as the S10B contract (Glyph_JambL / JambR / Head).
            foreach (var (name, center, extent) in new[]
                     {
                         ("Glyph_JambL", new Vector3(-0.15f, -0.08f, front), new Vector3(0.05f, 0.4f, 0.008f)),
                         ("Glyph_JambR", new Vector3(0.15f, -0.08f, front), new Vector3(0.05f, 0.4f, 0.008f)),
                         ("Glyph_Head", new Vector3(0f, 0.145f, front), new Vector3(0.35f, 0.05f, 0.008f)),
                     })
            {
                var gb = new PartMeshBuilder();
                gb.Box(center, extent);
                var glyphGo = new GameObject(name);
                glyphGo.transform.SetParent(sign, false);
                glyphGo.AddComponent<MeshFilter>().sharedMesh = gb.Bake("PowerSign" + name);
                var gr = glyphGo.AddComponent<MeshRenderer>();
                gr.sharedMaterial = glyph;
                gr.shadowCastingMode = ShadowCastingMode.Off;
            }

            var lamp = new GameObject("Lamp");
            lamp.transform.SetParent(sign, false);
            var lb = new PartMeshBuilder();
            lb.Box(new Vector3(0f, 0.215f, front), new Vector3(0.24f, 0.05f, 0.01f));
            lamp.AddComponent<MeshFilter>().sharedMesh = lb.Bake("PowerSignLens");
            var lr = lamp.AddComponent<MeshRenderer>();
            lr.sharedMaterial = Unlit;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            return lr;
        }

        // ------------------------------------------------------------------------------------------ cable

        public void Finish(LevelBuildContext ctx)
        {
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                foreach (FixtureLayout fixture in room.fixtures)
                {
                    if (!fixture.HasPlate || fixture.plate.powers.Count == 0) continue;
                    var points = new List<List<Vector3>>();
                    bool toSign = false;
                    foreach (string socketId in fixture.plate.powers)
                    {
                        DoorLayout door = room.doors.FirstOrDefault(d => d.socketId == socketId);
                        List<Vector3> route = door != null ? RouteToDoor(room, fixture, door) : null;
                        if (route != null) points.Add(route);
                        else toSign = true;
                    }
                    if (toSign) points.Add(RouteToSign(room, fixture));
                    BuildCable(ctx.Rooms[room.roomId], room, fixture, points);
                }
            }
        }

        void BuildCable(Transform roomRoot, RoomLayout room, FixtureLayout fixture, List<List<Vector3>> routes)
        {
            var box = new RoomBox(room);
            float lift = room.IsRotatable ? CableLiftRotatable : CableLift;
            var b = new PartMeshBuilder();
            var pulseVerts = new List<Vector3>();
            var pulseUvs = new List<Vector2>();
            var pulseTris = new List<int>();
            foreach (List<Vector3> route in routes)
            {
                float along = 0f; // metres from the plate end of this route
                for (int i = 0; i + 1 < route.Count; i++)
                {
                    Vector3 p = route[i], q = route[i + 1];
                    Vector3 n = box.FaceOf((p + q) * 0.5f);
                    Vector3 d = q - p;
                    if (d.magnitude < 1e-4f) continue;
                    Vector3 dir = d.normalized, across = Vector3.Cross(n, dir);
                    Vector3 size = Abs(dir) * (d.magnitude + CableWidth) + Abs(across) * CableWidth + Abs(n) * CableThickness;
                    Vector3 centre = (p + q) * 0.5f - n * (lift + CableThickness * 0.5f);
                    b.Box(centre, size);
                    AddPulseBox(pulseVerts, pulseUvs, pulseTris, centre, size, p, dir, along);
                    along += d.magnitude;
                }
            }
            var go = new GameObject($"{CablePrefix}{fixture.plate.id}");
            go.transform.SetParent(roomRoot.Find(GreyboxRoomBuilder.GeometryName), false);
            go.AddComponent<MeshFilter>().sharedMesh = b.Bake(go.name);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m_Mats.PowerCable;
            r.shadowCastingMode = ShadowCastingMode.Off;

            // Step 2D: the same boxes again with uv.x = distance along the route, drawn additively while the plate is
            // pressed (Rendering/CablePulse). A child of the cable, so it turns with a rotatable shell.
            if (m_Mats.PowerCablePulse == null || pulseVerts.Count == 0) return;
            var pulse = new GameObject($"{NullSpace.Rendering.CablePulse.Prefix}{fixture.plate.id}");
            pulse.transform.SetParent(go.transform, false);
            var mesh = new Mesh { name = pulse.name };
            mesh.SetVertices(pulseVerts);
            mesh.SetUVs(0, pulseUvs);
            mesh.SetTriangles(pulseTris, 0);
            mesh.RecalculateBounds();
            pulse.AddComponent<MeshFilter>().sharedMesh = mesh;
            var pr = pulse.AddComponent<MeshRenderer>();
            pr.sharedMaterial = m_Mats.PowerCablePulse;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
            pulse.AddComponent<NullSpace.Rendering.CablePulse>().Configure(fixture.plate.id, pr);
        }

        static readonly int[] s_BoxTris =
        {
            0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5,
        };

        /// <summary>An axis-aligned box (8 corners) whose uv.x is the distance along the cable at each corner.</summary>
        static void AddPulseBox(List<Vector3> verts, List<Vector2> uvs, List<int> tris, Vector3 centre, Vector3 size,
            Vector3 segmentStart, Vector3 dir, float alongAtStart)
        {
            int first = verts.Count;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = centre + Vector3.Scale(size * 0.5f,
                    new Vector3((i & 1) != 0 ? 1f : -1f, (i & 2) != 0 ? 1f : -1f, (i & 4) != 0 ? 1f : -1f));
                verts.Add(corner);
                uvs.Add(new Vector2(alongAtStart + Vector3.Dot(corner - segmentStart, dir), 0f));
            }
            foreach (int t in s_BoxTris) tris.Add(first + t);
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        /// <summary>The cell's inner box (room-local) and its faces (outward normals).</summary>
        readonly struct RoomBox
        {
            readonly Vector3 m_Min, m_Max;

            public RoomBox(RoomLayout room)
            {
                m_Min = new Vector3(-room.size.x * 0.5f, 0f, -room.size.z * 0.5f);
                m_Max = new Vector3(room.size.x * 0.5f, room.size.y, room.size.z * 0.5f);
            }

            public float Surface(Vector3 n) => Vector3.Dot(n, n.x + n.y + n.z > 0f ? m_Max : m_Min);

            /// <summary>The face a surface point lies on (closest plane).</summary>
            public Vector3 FaceOf(Vector3 p)
            {
                Vector3 best = Vector3.up;
                float bestD = float.MaxValue;
                foreach (Vector3 n in Normals)
                {
                    float dist = Mathf.Abs(Vector3.Dot(n, p) - Surface(n));
                    if (dist < bestD) { bestD = dist; best = n; }
                }
                return best;
            }

            public static readonly Vector3[] Normals =
                { Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
        }

        /// <summary>Tray to sign beside it (cross-room power): a short straight run that tucks under both.</summary>
        static List<Vector3> RouteToSign(RoomLayout room, FixtureLayout fixture)
        {
            var g = GreyboxRoomSolver.GetTrayGeometry(room, fixture);
            Vector3 signPos = PowerIndicatorDecor.SignPose(room, fixture).position - g.InwardNormal * (PowerIndicatorDecor.SignDepth * 0.5f);
            Vector3 dir = (signPos - g.InnerCenter).normalized;
            float half = fixture.inner * 0.5f + fixture.rim;
            return new List<Vector3>
            {
                g.InnerCenter + dir * (half - 0.05f),
                signPos - dir * (PowerIndicatorDecor.SignSize * 0.5f - 0.08f),
            };
        }

        /// <summary>
        /// Tray to the head of a frame in the same room, along the cell's surfaces with right-angle turns: leaves the
        /// tray frame towards the door's face, crosses onto it at the shared edge (or stays on the face), then makes an
        /// L to a point <see cref="ApproachLength"/> beyond the middle of the frame head and runs straight into it.
        /// Candidate routes are tried shortest first and rejected if they cross a door / window opening (with frame and
        /// a margin), another tray, a sign, the rotatable room's lamp or axis discs. Null if the faces are opposite or no
        /// candidate is clear (then the cable goes to the sign).
        /// </summary>
        List<Vector3> RouteToDoor(RoomLayout room, FixtureLayout fixture, DoorLayout door)
        {
            var box = new RoomBox(room);
            var g = GreyboxRoomSolver.GetTrayGeometry(room, fixture);
            Vector3 nA = -g.InwardNormal;
            SocketSpec socket = GreyboxRoomSolver.SolveSockets(room).First(s => s.SocketId == door.socketId);
            Vector3 up = socket.Rotation * Vector3.up, outward = socket.Rotation * Vector3.forward;
            Vector3 nB = outward;
            float half = fixture.inner * 0.5f + fixture.rim;
            Vector3 head = socket.Position + up * (door.height + door.frameThickness) - outward * (room.wallThickness * 0.5f);
            Vector3 approach = head + up * ApproachLength;
            List<Bounds> obstacles = Obstacles(room, fixture, door, up, outward);

            var candidates = new List<List<Vector3>>();
            if (Vector3.Dot(nA, nB) > 0.5f)
            {
                foreach (Vector3 d in new[] { g.Tangent, -g.Tangent, g.Vertical, -g.Vertical })
                {
                    Vector3 s = g.InnerCenter + d * (half - 0.05f);
                    Vector3 e = g.InnerCenter + d * half;
                    Vector3 other = Mathf.Abs(Vector3.Dot(d, g.Tangent)) > 0.5f ? g.Vertical : g.Tangent;
                    // Leave along d, then L: first along d to the approach line, or first across.
                    Vector3 c1 = e + d * Vector3.Dot(approach - e, d);
                    Vector3 c2 = e + other * Vector3.Dot(approach - e, other);
                    candidates.Add(new List<Vector3> { s, e, c1, approach, head });
                    candidates.Add(new List<Vector3> { s, e, c2, approach, head });
                }
            }
            else if (Mathf.Abs(Vector3.Dot(nA, nB)) < 0.5f)
            {
                Vector3 s = g.InnerCenter + nB * (half - 0.05f);
                Vector3 edge = s + nB * (box.Surface(nB) - Vector3.Dot(nB, s));
                Vector3 e = Vector3.Cross(nA, nB);
                Vector3 c1 = edge - nA * Vector3.Dot(edge - approach, nA);   // away from the edge first
                Vector3 c2 = edge + e * Vector3.Dot(approach - edge, e);     // along the edge first
                candidates.Add(new List<Vector3> { s, edge, c1, approach, head });
                candidates.Add(new List<Vector3> { s, edge, c2, approach, head });
            }
            else
            {
                Debug.LogWarning($"[ArtPowerLook] {room.roomId}: {fixture.id} and {door.socketId} are on opposite faces; cable goes to the sign.");
                return null;
            }

            foreach (List<Vector3> route in candidates.OrderBy(Length))
                if (IsClear(route, obstacles, box)) return route;
            Debug.LogWarning($"[ArtPowerLook] {room.roomId}: no clear cable route from {fixture.id} to {door.socketId}; cable goes to the sign.");
            return null;
        }

        static float Length(List<Vector3> route)
        {
            float l = 0f;
            for (int i = 0; i + 1 < route.Count; i++) l += Vector3.Distance(route[i], route[i + 1]);
            return l;
        }

        static bool IsClear(List<Vector3> route, List<Bounds> obstacles, RoomBox box)
        {
            for (int i = 0; i + 2 < route.Count; i++) // the final run into the target frame is exempt
            {
                Vector3 p = route[i], q = route[i + 1];
                var seg = new Bounds((p + q) * 0.5f, Abs(q - p) + Vector3.one * CableWidth);
                if (obstacles.Any(o => o.Intersects(seg))) return false;
            }
            return true;
        }

        static List<Bounds> Obstacles(RoomLayout room, FixtureLayout source, DoorLayout target, Vector3 targetUp, Vector3 targetOut)
        {
            var list = new List<Bounds>();
            foreach (SocketSpec s in GreyboxRoomSolver.SolveSockets(room))
            {
                DoorLayout d = room.doors.First(x => x.socketId == s.SocketId);
                Vector3 up = s.Rotation * Vector3.up, outward = s.Rotation * Vector3.forward, across = Vector3.Cross(up, outward);
                bool isTarget = d.socketId == target.socketId;
                float margin = isTarget ? -0.02f : 0.3f;
                // Above wall doors the art style hangs a room plate: keep 1 m clear over the head.
                float above = !isTarget && !d.IsHatch ? 1f : 0f;
                Vector3 c = s.Position + up * (d.height * 0.5f + above * 0.5f);
                Vector3 size = Abs(across) * (d.width + 2f * (d.frameThickness + margin))
                               + Abs(up) * (d.height + 2f * (d.frameThickness + margin) + above)
                               + Abs(outward) * (room.wallThickness + 0.4f);
                list.Add(new Bounds(c, size));
            }
            foreach (WindowLayout w in room.windows)
            {
                Vector3 outward = w.Side == WallSide.East ? Vector3.right : w.Side == WallSide.West ? Vector3.left
                    : w.Side == WallSide.North ? Vector3.forward : Vector3.back;
                Vector3 tangent = Mathf.Abs(outward.x) > 0.5f ? Vector3.forward : Vector3.right;
                float face = Mathf.Abs(outward.x) > 0.5f ? room.size.x * 0.5f : room.size.z * 0.5f;
                Vector3 c = outward * face + tangent * w.offset + Vector3.up * (w.elevation + w.height * 0.5f);
                list.Add(new Bounds(c, Abs(tangent) * (w.width + 0.6f) + Vector3.up * (w.height + 0.6f) + Abs(outward) * 0.6f));
            }
            foreach (FixtureLayout f in room.fixtures)
            {
                if (f == source || !f.IsTray) continue;
                Bounds tb = GreyboxRoomSolver.GetTrayGeometry(room, f).TrayBounds;
                tb.Expand(0.2f);
                list.Add(tb);
            }
            foreach (FixtureLayout f in room.fixtures)
            {
                if (!f.HasPlate || f.plate.powers.Count == 0) continue;
                Vector3 sp = PowerIndicatorDecor.SignPose(room, f).position;
                list.Add(new Bounds(sp, Vector3.one * (PowerIndicatorDecor.SignSize + 0.1f)));
            }
            foreach (BoxSpec part in GreyboxRoomSolver.SolveBoxes(room))
            {
                if (part.Part != GreyboxPart.Lamp && part.Part != GreyboxPart.AxisDisc) continue;
                Bounds pb = part.Bounds;
                pb.Expand(0.2f);
                list.Add(pb);
            }
            return list;
        }
    }
}
